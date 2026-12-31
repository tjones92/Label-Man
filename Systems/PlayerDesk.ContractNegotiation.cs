using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

// ============================================================================================
// CONTRACT NEGOTIATION -- Part 2 of the directive, plus deliverables, renewal, and mid-contract
// managers. Owns everything the negotiation scene reads and writes: posture, the reservation
// package, the objection/counter loop, and the sign/renew-or-walk resolution. Entirely
// player-turn-local -- no GD.Rand* call anywhere in this file touches the AI economy's RNG stream
// or call order. Acceptance is a deterministic threshold check; the one fogged read uses a stable
// hash (same discipline as ScoutingPerception); the manager-pickup roll and the royalty/deliverables
// asks use GameRandom.Randf()/GameRandom.RandRange() exactly like the rest of the player-only desk (RolodexVerbs.cs
// does the same) -- safe because none of it runs inside population generation or the AI's weekly tick.
// ============================================================================================
public partial class PlayerDesk : Node {

	public const int NegotiationRoundMinutes = 45;   // to table, sweeten, promise, or hold firm
	private const int ForcedWalkCooldownDays = 10;                       // patience exhausted on a NEW signing -- give it time

	/// <summary>The live renewal in progress, if any -- held here (not the UI) so it survives a
	/// panel refresh, same as <see cref="ActiveCall"/> and a Prospect's own <see cref="ContractTalk"/>.</summary>
	public RenewalOffer PendingRenewal { get; private set; }

	// Contracts already nagged about this "up for renewal" spell, so the monthly check speaks once,
	// not every month it stays unrenewed. Cleared the moment the artist renews, leaves, or is dropped.
	private readonly HashSet<string> maturedNotified = new(StringComparer.Ordinal);

	// ========================================================================================
	// POSTURE -- most signings (and renewals) stay one click
	// ========================================================================================

	/// <summary>What kind of interaction this signing needs. Difficulty comes off the manager
	/// lookup, drama off the lineup's already-computed GetDramaRisk, heat off the act's own public
	/// standing. All three are real reads, none are invented -- and for a renewal these are all
	/// CURRENT values, so a Star who broke out since signing negotiates like one even if they were
	/// a Pushover bar band on the way in.</summary>
	public static NegotiationPosture PostureOf(SimulatedArtist artist) {
		if (artist == null) return NegotiationPosture.Pushover;
		float difficulty = ManagerProfile.Of(artist.manager).NegotiationDifficulty;
		float drama = DramaOf(artist);
		bool heatLow = artist.reputation < 0.20f && artist.momentum < 0.20f;
		if (difficulty < 0.25f && drama < 0.55f && heatLow) return NegotiationPosture.Pushover;
		if (difficulty < 0.60f || drama < 0.75f) return NegotiationPosture.Firm;
		return NegotiationPosture.Hardball;
	}

	private static float DramaOf(SimulatedArtist artist) {
		List<Musician> active = artist.members?.Where(m => m.isActive).ToList() ?? new List<Musician>();
		return active.Count > 0 ? active.Average(m => m.GetDramaRisk()) : 0.30f;
	}

	// ========================================================================================
	// THE PUSHOVER FLOOR -- easy to sign, not free to sign
	// ========================================================================================

	/// <summary>Where a one-click offer fell short of what an easy act will take. Flags say which terms
	/// are under the floor; the floor itself rides along so the counter can name it.</summary>
	public readonly struct PushoverShortfall {
		public readonly bool Advance, Royalty, Term, Singles, FarBelow;
		public readonly float MinAdvance, MinRoyalty;
		public readonly int MaxTerm, MaxSingles;
		public PushoverShortfall(bool advance, bool royalty, bool term, bool singles, bool farBelow,
				float minAdvance, float minRoyalty, int maxTerm, int maxSingles) {
			Advance = advance; Royalty = royalty; Term = term; Singles = singles; FarBelow = farBelow;
			MinAdvance = minAdvance; MinRoyalty = minRoyalty; MaxTerm = maxTerm; MaxSingles = maxSingles;
		}
	}

	/// <summary>The floor an easy act will sign above: 40% of the advance ask and 70% of the royalty
	/// ask, a term no more than two years past theirs and no more than four extra sides. A Local
	/// Hustler, eager to close, takes 30% / 60%. Control and publishing are not floored here -- an easy
	/// act has no stake in them; the managers who do are the ones that get the full negotiation.
	/// Deterministic on the offer and the manager, so a player can learn what each kind will take. The outlook moves
	/// the floor: an act glad of any label takes a little less, one with something to lose holds a little more.</summary>
	private static bool ClearsPushoverFloor(ContractTermSheet ask, ContractTermSheet offer, out PushoverShortfall shortfall, float outlookCredit = 0f) {
		bool eager = ask.Manager == ManagerArchetype.LocalHustler;
		float shift = -Mathf.Clamp(outlookCredit, -0.10f, 0.10f);
		float minAdvance = Mathf.Ceil(ask.Advance * Mathf.Clamp((eager ? 0.30f : 0.40f) + shift, 0.20f, 0.60f));
		float minRoyalty = Mathf.Min(ask.RoyaltyRate, Mathf.Ceil(ask.RoyaltyRate * Mathf.Clamp((eager ? 0.60f : 0.70f) + shift, 0.50f, 0.85f) * 400f) / 400f);
		int maxTerm = Mathf.Min(7, ask.TermYears + 2);
		int maxSingles = Mathf.Min(30, ask.SinglesObligation + 4);

		bool advance = offer.Advance < minAdvance;
		bool royalty = offer.RoyaltyRate < minRoyalty - 0.00001f;
		bool term = offer.TermYears > maxTerm;
		bool singles = offer.SinglesObligation > maxSingles;
		bool farBelow = (ask.Advance > 0f && offer.Advance < ask.Advance * 0.15f)
			|| (ask.RoyaltyRate > 0f && offer.RoyaltyRate < ask.RoyaltyRate * 0.40f);
		shortfall = new PushoverShortfall(advance, royalty, term, singles, farBelow, minAdvance, minRoyalty, maxTerm, maxSingles);
		return !(advance || royalty || term || singles);
	}

	/// <summary>Fixture access to the easy-act floor. Never rendered.</summary>
	internal static bool ClearsPushoverFloorOf(ContractTermSheet ask, ContractTermSheet offer, float outlookCredit) =>
		ClearsPushoverFloor(ask, offer, out _, outlookCredit);

	/// <summary>The one mild counter: the player's own offer with every short term lifted to the floor.
	/// The advance is fogged by scouting -- a good ear hears nearly the exact number, a poor one hears a
	/// figure up to ~15% high -- but never below the floor, so taking the counter always signs.</summary>
	private ContractTermSheet PushoverCounter(Prospect prospect, ContractTermSheet offer, PushoverShortfall s) {
		ContractTermSheet ask = prospect.Baseline;
		float advance = offer.Advance;
		if (s.Advance) {
			float unit = StableNegotiationUnit(Label?.labelId ?? "", prospect.Artist.artistId, 0);
			float fogged = s.MinAdvance * (1f + unit * NegotiationFogBand() * 0.5f);
			advance = Mathf.Min(Mathf.Max(ask.Advance, s.MinAdvance), Mathf.Ceil(fogged / 5f) * 5f);
			advance = Mathf.Max(advance, s.MinAdvance);
		}
		return new ContractTermSheet(advance, s.Royalty ? s.MinRoyalty : offer.RoyaltyRate,
			s.Term ? s.MaxTerm : offer.TermYears, s.Singles ? s.MaxSingles : offer.SinglesObligation,
			offer.LabelOwnsPublishing, offer.ArtistCreativeControl,
			ask.NegotiationDifficulty, ask.Manager, ask.ManagerName, ask.DemandSummary);
	}

	private static string PushoverCounterLine(string name, ContractTermSheet counter, PushoverShortfall s) {
		var parts = new List<string>();
		if (s.Advance) parts.Add($"around ${counter.Advance:N0} up front");
		if (s.Royalty) parts.Add($"{counter.RoyaltyRate:P2} on the records");
		if (s.Term) parts.Add($"no more than {counter.TermYears} years");
		if (s.Singles) parts.Add($"no more than {counter.SinglesObligation} sides owed");
		return $"{name}'s side shakes their head. \"We'd come to terms at {string.Join(", ", parts)}.\" The form is set to that -- one more try.";
	}

	// ========================================================================================
	// THE RESERVATION PACKAGE
	// ========================================================================================

	/// <summary>Which axis this act actually weighs, and how much. Cash axes track commercial
	/// pragmatism; the control axes track artistic ambition and whatever the manager themselves
	/// demands (a Svengali wants label control, a Visionary wants both back); deliverables tracks
	/// artistic ambition too -- a heavier release quota is the label milking the act for product,
	/// and an ambitious act resents that more than a pragmatic one does. No new fields -- this reads
	/// ArtistEvolutionProfile and ManagerProfile, both already live.</summary>
	private static Dictionary<ContractAxis, float> NegotiationWeights(SimulatedArtist artist) {
		float ambition = artist?.evolution?.artisticAmbition ?? 0.5f;
		float pragmatism = artist?.evolution?.commercialPragmatism ?? 0.5f;
		ManagerProfile.Modifiers mods = ManagerProfile.Of(artist?.manager ?? ManagerArchetype.None);
		// What each manager digs in on: a Shark holds the money lines, a Svengali wants a long leash.
		ManagerArchetype kind = artist?.manager ?? ManagerArchetype.None;
		var w = new Dictionary<ContractAxis, float> {
			[ContractAxis.Advance] = 0.20f + pragmatism * 0.28f + (kind == ManagerArchetype.Shark ? 0.14f : 0f),
			[ContractAxis.Royalty] = 0.18f + pragmatism * 0.20f + (kind == ManagerArchetype.Shark ? 0.14f : 0f),
			[ContractAxis.Term] = 0.09f + (kind == ManagerArchetype.Svengali ? 0.12f : 0f),
			[ContractAxis.Deliverables] = 0.08f + ambition * 0.10f,
			[ContractAxis.Publishing] = 0.13f + ambition * 0.24f + (mods.DemandsArtistPublishing ? 0.12f : 0f),
			[ContractAxis.CreativeControl] = 0.13f + ambition * 0.28f + (mods.DemandsArtistControl ? 0.12f : 0f),
		};
		float total = w.Values.Sum();
		if (total <= 0f) return w;
		foreach (ContractAxis axis in w.Keys.ToList()) w[axis] /= total;
		return w;
	}

	/// <summary>How well one axis of the offer reads against the ask, 1.0 at the ask itself. Royalty
	/// uses the exact convex shortfall the directive specifies (shallow near the ask, steep as you
	/// cut). The rest use the same shape by construction: neutral at the ask, a real bonus for giving
	/// more, a harsher penalty for taking something away than the bonus for matching it.</summary>
	private static float AxisTerm(ContractAxis axis, ContractTermSheet offer, ContractTermSheet ask) => axis switch {
		ContractAxis.Advance => ask.Advance > 0f ? Mathf.Clamp(offer.Advance / ask.Advance, 0f, 1.5f) : 1f,
		ContractAxis.Royalty => RoyaltyTerm(offer.RoyaltyRate, ask.RoyaltyRate),
		ContractAxis.Term => Mathf.Clamp(ask.TermYears / (float)Mathf.Max(1, offer.TermYears), 0.4f, 1.6f),
		ContractAxis.Deliverables => DeliverablesTerm(offer.SinglesObligation, ask.SinglesObligation),
		ContractAxis.Publishing => offer.LabelOwnsPublishing == ask.LabelOwnsPublishing ? 1f
			: (!offer.LabelOwnsPublishing ? 1.25f : 0.65f),
		ContractAxis.CreativeControl => offer.ArtistCreativeControl == ask.ArtistCreativeControl ? 1f
			: (offer.ArtistCreativeControl ? 1.25f : 0.65f),
		_ => 1f,
	};

	/// <summary>shortfall = 0 at the ask, 1 at zero points; royaltyTerm = 1 - shortfall^1.5. Exact
	/// formula from the directive -- shallow near the ask, steep as you cut.</summary>
	private static float RoyaltyTerm(float offered, float baseline) {
		if (baseline <= 0f) return 1f;
		float shortfall = Mathf.Clamp((baseline - offered) / baseline, 0f, 1f);
		return 1f - Mathf.Pow(shortfall, 1.5f);
	}

	/// <summary>Same shape as Term: fewer sides asked of them than they expected is a concession
	/// (ratio above 1), more is a heavier workload (ratio below 1). An act that expected NO quota
	/// (established enough that CalculateContractSinglesObligation retires it) reads a demanded one
	/// as a straight imposition rather than a ratio, since there's no baseline to divide against.</summary>
	private static float DeliverablesTerm(int offered, int asked) {
		if (asked <= 0) return offered <= 0 ? 1f : Mathf.Clamp(1f - offered * 0.05f, 0.4f, 1f);
		return Mathf.Clamp(asked / (float)Mathf.Max(1, offered), 0.4f, 1.6f);
	}

	/// <summary>The weighted sum. Value(ask) is always exactly 1.0 by construction, which is what
	/// makes the reservation a clean fraction of it.</summary>
	private static float PackageValue(ContractTermSheet offer, ContractTermSheet ask, Dictionary<ContractAxis, float> weights) {
		float value = 0f;
		foreach (KeyValuePair<ContractAxis, float> kv in weights) value += kv.Value * AxisTerm(kv.Key, offer, ask);
		return value;
	}

	/// <summary>Fixture access to the acceptance arithmetic. Never rendered.</summary>
	internal static float PackageValueOf(ContractTalk talk, ContractTermSheet offer) => PackageValue(offer, talk.ask, talk.weights);

	/// <summary>The objection he raises: the axis contributing the most to the shortfall, weighted
	/// by how much he actually cares about it -- not just whichever number happens to be furthest off.</summary>
	private static ContractAxis WorstAxis(ContractTermSheet offer, ContractTermSheet ask, Dictionary<ContractAxis, float> weights) {
		ContractAxis worst = ContractAxis.Advance;
		float worstDeficit = -1f;
		foreach (KeyValuePair<ContractAxis, float> kv in weights) {
			float deficit = kv.Value * Mathf.Max(0f, 1f - AxisTerm(kv.Key, offer, ask));
			if (deficit > worstDeficit) { worstDeficit = deficit; worst = kv.Key; }
		}
		return worst;
	}

	// ========================================================================================
	// OPENING THE TABLE
	// ========================================================================================

	/// <summary>Opens the negotiation scene for a Firm or Hardball act, new signing or renewal
	/// alike -- everything from here down reads only <see cref="ContractTalk.Artist"/> and
	/// <see cref="ContractTalk.ask"/>, never the caller's shape.</summary>
	private static ContractTalk BuildTalk(SimulatedArtist artist, ContractTermSheet ask, NegotiationPosture posture) {
		Dictionary<ContractAxis, float> weights = NegotiationWeights(artist);
		float drama = DramaOf(artist);
		float room = Mathf.Lerp(0.65f, 0.10f, Mathf.Clamp(0.6f * ask.NegotiationDifficulty + 0.4f * drama, 0f, 1f));
		int patience = 2 + Mathf.RoundToInt(3f * (1f - ask.NegotiationDifficulty));
		return new ContractTalk {
			ask = ask, posture = posture, weights = weights,
			reservation = 1f - room, patienceMax = patience, patienceLeft = patience,
		};
	}

	/// <summary>Called from <see cref="ApproachToSign"/> right after the baseline ask is built --
	/// Pushover acts never get one of these; they stay on the existing single-click ContractForm.</summary>
	private ContractTalk OpenNegotiation(Prospect prospect, ContractOutlook outlook) {
		ContractTalk talk = BuildTalk(prospect.Artist, prospect.Baseline, prospect.Posture);
		ApplyOutlook(talk, outlook);
		talk.prospect = prospect;
		ApplyRapport(talk);
		prospect.Talk = talk;
		return talk;
	}

	/// <summary>Prefill for the tabling form: what you last tabled, else the label's standard paper for round one.
	/// Round one used to open on the act's own ask, with the publishing and the final word already conceded, so
	/// giving them away was never a decision. Now the label's paper is the opening and every give is a tick.</summary>
	public static ContractTermSheet CurrentOffer(ContractTalk talk) => talk.draftOffer ?? talk.lastOffer ?? StandardPaper(talk.ask);

	/// <summary>The label's own paper at the act's numbers: the label keeps the publishing and has the final say.</summary>
	public static ContractTermSheet StandardPaper(ContractTermSheet ask) => new(ask.Advance, ask.RoyaltyRate,
		ask.TermYears, ask.SinglesObligation, true, false,
		ask.NegotiationDifficulty, ask.Manager, ask.ManagerName, ask.DemandSummary);

	// ========================================================================================
	// WHAT THE GIVES COST -- the two control axes had no visible price, so they were free concessions
	// ========================================================================================

	private static readonly int[] MechanicalLadderCopies = { 1000, 10000, 100000 };

	/// <summary>The long-tail price of artist-owned publishing, in the one currency the player already sees:
	/// the compulsory mechanical the label pays the writer on every copy of a 45 (MechanicalRoyaltyService
	/// charges both sides, and a label that controls the song pays itself nothing). Shown as a hover tooltip
	/// on the Publishing row, so the form itself stays quiet; the line for the box's current state leads.</summary>
	public static string PublishingTooltip(bool labelKeepsPublishing) {
		float perCopyCents = MechanicalRoyaltyService.RatePerCopy * 100f;
		string ladder = string.Join("  ·  ", MechanicalLadderCopies.Select(copies =>
			$"{copies:N0} copies: ${copies * MechanicalRoyaltyService.RatePerCopy * 2f:N0}"));
		string keeps = "Label keeps the publishing: no mechanicals owed on the songs they write.";
		string gives = $"Act keeps the publishing: you owe them {perCopyCents:0.#}¢ a copy on every side of a 45 that is theirs.\n" +
			$"Both sides theirs — {ladder}.\n" +
			"It is owed from the first copy sold.";
		return (labelKeepsPublishing ? keeps + "\n\n" + gives : gives + "\n\n" + keeps) +
			"\n\nCovers of other people's songs owe their own publishers either way, unless you control the song.";
	}

	/// <summary>What the creative-control box costs, in the one place the sim charges for it: the act's no in the
	/// studio (<see cref="CreativeControlRefusalScale"/>), for every session of the term.</summary>
	public static string CreativeControlTooltip(bool artistHasControl) {
		int barPercent = Mathf.RoundToInt((CreativeControlRefusalScale - 1f) * 100f);
		string gives = $"Act holds creative control: they turn down songs they don't like — their bar is {barPercent}% higher than a free act's — " +
			"and you can't insist in the studio. A no sends you back to pick other material, every session of the term.";
		string keeps = "You hold creative control: they may still object to a song, but you can insist and cut it anyway.";
		return artistHasControl ? gives + "\n\n" + keeps : keeps + "\n\n" + gives;
	}

	// ========================================================================================
	// THE LOWBALL GRUDGE -- a cheap first signing is paid for at renewal
	// ========================================================================================

	private const float GrudgeAdvancePremium = 0.50f;   // a signing at nothing asks half again on the advance
	private const float GrudgeRoyaltyPremium = 0.20f;
	private const float GrudgeNoticeFloor = 0.20f;

	/// <summary>How far under their ask the signed paper landed, on whichever of the two money axes fell
	/// furthest. 0 at or above the ask, 1 at nothing.</summary>
	public static float UnderAskFraction(ContractTermSheet ask, ContractTermSheet signed) {
		float advance = ask.Advance > 0f ? 1f - signed.Advance / ask.Advance : 0f;
		float royalty = ask.RoyaltyRate > 0f ? 1f - signed.RoyaltyRate / ask.RoyaltyRate : 0f;
		return Mathf.Clamp(Mathf.Max(advance, royalty), 0f, 1f);
	}

	/// <summary>A renewal ask raised by what the act remembers of how cheaply it signed. The act's own
	/// current stats already priced the ask (<see cref="AILabel.GenerateTermSheet"/>); this only adds the
	/// grudge on top, and says so in the summary so the premium is never a hidden number.</summary>
	public static ContractTermSheet WithGrudge(ContractTermSheet ask, float grudge) {
		if (grudge <= 0.001f) return ask;
		float advance = Mathf.Ceil(ask.Advance * (1f + GrudgeAdvancePremium * grudge) / 5f) * 5f;
		float royalty = Mathf.Min(0.15f, Mathf.Ceil(ask.RoyaltyRate * (1f + GrudgeRoyaltyPremium * grudge) * 400f) / 400f);
		string summary = AILabel.BuildDemandSummary(ask.Manager, advance, royalty, ask.LabelOwnsPublishing, ask.ArtistCreativeControl);
		if (grudge >= GrudgeNoticeFloor)
			summary += $" They haven't forgotten signing {grudge:P0} under their ask -- the new paper starts higher for it.";
		return new ContractTermSheet(advance, royalty, ask.TermYears, ask.SinglesObligation,
			ask.LabelOwnsPublishing, ask.ArtistCreativeControl, ask.NegotiationDifficulty, ask.Manager, ask.ManagerName, summary);
	}

	/// <summary>The package must clear the act's weighted reservation and meet a minimum cash floor.
	/// Otherwise control and quota concessions could make a 20%-of-ask advance pass on paper even when
	/// the act's stated money demand is the main reason they came to the table.</summary>
	private static bool ClearsReservation(ContractTalk talk, ContractTermSheet offer, float extraValue = 0f) {
		if (HardLineBroken(talk, offer).HasValue) return false;
		if (PackageValue(offer, talk.ask, talk.weights) + extraValue - talk.finePrintCost < talk.reservation) return false;
		return talk.ask.Advance <= 0f || offer.Advance >= MinimumAdvanceForAcceptance(talk);
	}

	/// <summary>The one axis an act will not trade at any price. A Visionary's "Publishing is non-negotiable"
	/// used to be a weighted axis like the rest, so a generous enough advance bought it out. Now no package
	/// clears while the label still holds the publishing the act has said it keeps. Null while the offer
	/// respects the line, or the act has none.</summary>
	public static ContractAxis? HardLineBroken(ContractTalk talk, ContractTermSheet offer) {
		if (talk?.ask == null || !offer.LabelOwnsPublishing) return null;
		return ManagerProfile.Of(talk.ask.Manager).DemandsArtistPublishing ? ContractAxis.Publishing : null;
	}

	private static ContractAxis ObjectionAxisFor(ContractTalk talk, ContractTermSheet offer) =>
		HardLineBroken(talk, offer) ?? WorstAxis(offer, talk.ask, talk.weights);

	public static float MinimumAdvanceForAcceptance(ContractTalk talk) => talk?.ask == null ? 0f
		: talk.ask.Advance * (talk.posture == NegotiationPosture.Hardball ? 0.65f : 0.50f);

	/// <summary>Whether a give-back-for-cash trade is even on the table -- there has to be a control
	/// axis the label is currently holding for the artist to want it back.</summary>
	public static bool CanTradeAxes(ContractTalk talk) {
		ContractTermSheet o = CurrentOffer(talk);
		return o.LabelOwnsPublishing || !o.ArtistCreativeControl;
	}

	// ========================================================================================
	// TABLING A ROUND
	// ========================================================================================

	/// <summary>Puts a concrete offer on the table for a Firm/Hardball act. Costs
	/// <see cref="NegotiationRoundMinutes"/> every time, win or not -- a Hardball act with several
	/// rounds genuinely eats a day, where a Pushover signing stays the flat <see cref="PushoverSignMinutes"/>.</summary>
	public bool TableOffer(ContractTalk talk, float advance, float royaltyRate, int termYears, int singlesObligation,
			bool labelOwnsPublishing, bool artistCreativeControl, out string message) {
		message = "";
		if (talk?.Artist == null) { message = "No negotiation open."; return false; }
		if (talk.stage != ContractTalkStage.Tabling) { message = "Not at that point in the talks."; return false; }
		if (FatigueSigningBlock is { } tired) { message = tired; return false; }
        if (!FiniteOffer(advance, royaltyRate, out message) || !CurrentTalk(talk, out message)) return false;
		if (Label == null) { message = "You don't have a label yet."; return false; }
		if (!talk.IsRenewal && !Label.HasRosterSpace) { message = "Roster is full."; return false; }
		bool ownershipOk = talk.IsRenewal ? talk.Artist.labelId == Label.labelId : string.IsNullOrEmpty(talk.Artist.labelId);
		if (!ownershipOk) { message = talk.IsRenewal ? "They're not on your roster any more." : "Somebody signed them first."; return false; }

		advance = Mathf.Max(0f, advance);
		var offer = new ContractTermSheet(advance, Mathf.Clamp(royaltyRate, PlayerRoyaltyFloor, 0.15f),
			Mathf.Clamp(termYears, 1, 7), Mathf.Clamp(singlesObligation, 0, 30),
			labelOwnsPublishing, artistCreativeControl,
			talk.ask.NegotiationDifficulty, talk.ask.Manager, talk.ask.ManagerName, talk.ask.DemandSummary);
		talk.draftOffer = offer;
		talk.finePrintCost = FinePrintCost(talk.Artist.artistId);
		if (!RequireMinutes(NegotiationRoundMinutes, out message)) return false;
		if (!Label.CanAffordToSign(advance)) {
			float reserve = Label.SigningReserve();
			float after = Label.cashReserves - advance;
			message = $"A ${advance:N0} advance would leave ${after:N0}; signing requires more than ${reserve:N0} after the advance (two months of overhead). Lower the advance or wait for more cash.";
			return false;
		}
        if (!CanAffordCommitments(talk, advance, out message)) return false;

		SpendMinutes(NegotiationRoundMinutes);
		talk.roundsPlayed++;
		talk.lastOffer = offer;
		talk.draftOffer = null;
		talk.lastOfferValue = PackageValue(offer, talk.ask, talk.weights);
		CreditPublishingNegotiation(talk, offer);
        if (!CurrentTalk(talk, out message) || !CurrentContractCash(offer, out message)) { Changed?.Invoke(); return false; }

		// Terms the act would take still have to beat any other label's paper it holds (PlayerDesk.RivalOffers).
		bool clears = ClearsReservation(talk, offer, AcceptanceCredit(talk));
		if (clears && BeatsRivalOffer(talk, offer)) { return FinalizeSign(talk, offer, out message); }

		// A hard line isn't haggling: it costs the meeting, but not a point of patience. The act said it up
		// front, and the point of the line is that nothing else on the table moves it.
		bool hardLine = HardLineBroken(talk, offer).HasValue;
		if (!clears && ObjectionAxisFor(talk, offer) == ContractAxis.Publishing && offer.LabelOwnsPublishing)
			RecordPublishingDispute(talk);
		if (!hardLine) {
			talk.patienceLeft--;
			if (talk.patienceLeft <= 0) { WalkAway(talk, forced: true, out message); return true; }
		}

		talk.objectionAxis = ObjectionAxisFor(talk, offer);
		talk.capabilityObjection = hardLine || clears ? null : CapabilityObjectionFor(talk, offer);
		talk.stage = ContractTalkStage.Objection;
		string line = clears ? RivalOfferObjectionLine(talk)
			: talk.capabilityObjection.HasValue ? CapabilityObjectionLine(talk) : ObjectionLine(talk, offer);
		talk.log.Insert(0, line);
        if (!talk.IsRenewal) RememberScoutingBusinessStatement(talk.prospect, "objection|" + talk.roundsPlayed,
            ScoutingBusinessStatementKind.Objection, line);
		message = line;
		Changed?.Invoke();
		return true;
	}

	// ========================================================================================
	// ANSWERING THE OBJECTION
	// ========================================================================================

	public bool PlayNegotiationCounter(ContractTalk talk, ContractCounter counter, out string message) {
		message = "";
		if (talk?.Artist == null) { message = "No negotiation open."; return false; }
		if (talk.stage != ContractTalkStage.Objection) { message = "Not at that point in the talks."; return false; }
        if (counter == ContractCounter.Walk) return WalkFromTalk(talk, out message);
        if (!CurrentTalk(talk, out message)) return false;

		switch (counter) {
			case ContractCounter.SweetenAxis:
				talk.stage = ContractTalkStage.Tabling;
				message = "Back to the table -- raise the number he's actually stuck on.";
				Changed?.Invoke();
				return true;

			case ContractCounter.TradeAxes: {
				if (!CanTradeAxes(talk)) { message = "Nothing left to trade -- they already hold nothing you can give back."; return false; }
				ContractTermSheet o = CurrentOffer(talk);
				talk.lastOffer = new ContractTermSheet(
					Mathf.Round(o.Advance * 0.75f / 5f) * 5f, o.RoyaltyRate, o.TermYears, o.SinglesObligation,
					false, true,
					o.NegotiationDifficulty, o.Manager, o.ManagerName, o.DemandSummary);
				talk.stage = ContractTalkStage.Tabling;
				message = "You give back the publishing and the final word, and pencil the advance down to match.";
				Changed?.Invoke();
				return true;
			}

			case ContractCounter.Promise: return PlayPromise(talk, out message);
			case ContractCounter.PromisePromotion: return AddPromotionPromise(talk, out message);
			case ContractCounter.PromiseDistribution: return AddDistributionPromise(talk, out message);
			case ContractCounter.HoldFirm: return PlayHoldFirm(talk, out message);
			case ContractCounter.RegionalGuitarDeal: return PlayHoldFirm(talk, out message, guitarArgument: true);
			case ContractCounter.KeepThePublishing: return PlayHoldFirm(talk, out message, publishingArgument: true);

			case ContractCounter.Walk:
				WalkAway(talk, forced: false, out message);
				return true;

			default:
				message = "Nothing to do there.";
				return false;
		}
	}

	private static bool WillHearHoldFirm(ContractTalk talk) =>
		talk.patienceLeft >= Mathf.CeilToInt(talk.patienceMax * 0.5f);

	private float HoldFirmConcession(ContractTalk talk, bool guitarArgument = false, bool publishingArgument = false, bool grounded = false) {
		int suitSteps = publishingArgument ? 0 : Math.Clamp(EffectiveInstinct(ExecutiveVoice.Suit), 1, 6) - 1;
		float move = (grounded ? .045f : guitarArgument || publishingArgument ? .02f : .03f) + .02f * suitSteps;
		float floor = .55f - .02f * suitSteps;
		return Math.Clamp(talk.reservation - floor, 0f, move);
	}

	internal string HoldFirmAdvice(ContractTalk talk) {
		if (EffectiveInstinct(ExecutiveVoice.Suit) < 2) return "Table the same offer again. If they're out of patience, they'll walk.";
		if (!WillHearHoldFirm(talk)) return "The Suit sees they're ready to walk. Sweeten the deal or step back.";
		var offer = CurrentOffer(talk);
		if (HardLineBroken(talk, offer) == ContractAxis.Publishing) return "The Suit would give them the publishing before pressing again.";
		if (offer.Advance < MinimumAdvanceForAcceptance(talk)) return "The Suit would raise the advance before pressing again. They need more cash up front.";
		return HoldFirmConcession(talk) > 0f
			? "The Suit can press them to take less without changing the offer. It will cost some goodwill."
			: "The Suit sees little room left to press them. Consider trading a term or sweetening the offer.";
	}

	/// <summary>Re-table the offer. A patient act makes room to negotiate; an impatient one walks.</summary>
	private bool PlayHoldFirm(ContractTalk talk, out string message, bool guitarArgument = false, bool publishingArgument = false) {
		if (guitarArgument && GuitarConvictionArgument(talk) == null) { message = "The Suit has no case for these terms."; return false; }
		if (publishingArgument && InkNegotiationArgument(talk) == null) { message = "The Fixer has no case for these terms."; return false; }
		bool grounded = guitarArgument && FindConviction(GuitarBandsId).Verdict == ConvictionVerdict.Vindicated ||
			publishingArgument && FindConviction(InkOutlastsId).Verdict == ConvictionVerdict.Vindicated;
		if (FatigueSigningBlock is { } tired) { message = tired; return false; }
        if (!CurrentTalk(talk, out message)) return false;
		if (!Label.CanAffordToSign(CurrentOffer(talk).Advance)) { message = "The label cannot afford the current offer. Change the terms before holding firm."; return false; }
        if (!CanAffordCommitments(talk, CurrentOffer(talk).Advance, out message)) return false;
		if (!RequireMinutes(NegotiationRoundMinutes, out message)) return false;
		SpendMinutes(NegotiationRoundMinutes);
        if (!CurrentTalk(talk, out message) || !CurrentContractCash(CurrentOffer(talk), out message)) { Changed?.Invoke(); return false; }

		if (guitarArgument) Note(grounded ? "The Suit cited the Hot 100 and re-tabled the regional offer." : "The Suit bluffed and re-tabled the regional offer.");
		if (publishingArgument) Note(grounded ? "The Fixer cited catalogue receipts and re-tabled the publishing terms." :
			"The Fixer talked up the catalogue and re-tabled the publishing terms.");
		bool patient = WillHearHoldFirm(talk);
		talk.patienceLeft--;
		AddRapport(talk.Artist, RapportSourceKind.HeldFirm, -1);   // he remembers being squeezed, win or lose
		if (!patient) { WalkAway(talk, forced: true, out message); return true; }

		float concession = HoldFirmConcession(talk, guitarArgument, publishingArgument, grounded);
		talk.reservation -= concession;
		bool clears = ClearsReservation(talk, CurrentOffer(talk), AcceptanceCredit(talk));
		if (clears && BeatsRivalOffer(talk, CurrentOffer(talk))) { return FinalizeSign(talk, CurrentOffer(talk), out message); }
		if (talk.patienceLeft <= 0) { WalkAway(talk, forced: true, out message); return true; }

		talk.objectionAxis = ObjectionAxisFor(talk, CurrentOffer(talk));
		talk.capabilityObjection = clears || HardLineBroken(talk, CurrentOffer(talk)).HasValue ? null : CapabilityObjectionFor(talk, CurrentOffer(talk));
		string speaker = TableSpeaker(talk.Artist, talk.ask, out _);
		string holds = concession <= 0f ? $"{speaker} shakes their head. They won't give any more ground."
			: !publishingArgument && EffectiveInstinct(ExecutiveVoice.Suit) >= 2 ? $"{speaker} thinks it over and gives a little ground."
			: $"{speaker} doesn't move much, but doesn't get up from the table either.";
		string line = clears ? holds + " " + RivalOfferObjectionLine(talk)
			: talk.capabilityObjection.HasValue ? holds + " " + CapabilityObjectionLine(talk)
			: holds;
		talk.log.Insert(0, line);
        if (!talk.IsRenewal) RememberScoutingBusinessStatement(talk.prospect,
            NextScoutingBusinessOccurrence(talk.prospect, "hold-response"), ScoutingBusinessStatementKind.Objection, line);
		message = line;
		Changed?.Invoke();
		return true;
	}

	// ========================================================================================
	// RESOLUTION
	// ========================================================================================

	private bool FinalizeSign(ContractTalk talk, ContractTermSheet sheet, out string message) {
        if (!CurrentTalk(talk, out message)) return false;
        // A promised session is part of what was agreed: if the cash for it went during the meeting, nothing commits.
        if (!CanAffordCommitments(talk, sheet.Advance, out message)) { Changed?.Invoke(); return false; }
		if (talk.IsRenewal) {
			if (!FinalizeRenewal(talk.renewalArtist, sheet, talk.ask, out message)) return false;
			PendingRenewal = null;
		} else {
			if (!FinalizeSigning(talk.prospect, sheet, out message)) return false;
			talk.prospect.Talk = null;
		}
        RecordPromises(talk);
		// Signed at his number: he remembers a label that paid fair.
		if (UnderAskFraction(talk.ask, sheet) <= PaidHisPriceUnderAsk) AddRapport(talk.Artist, RapportSourceKind.PaidHisPrice, 1);
		talk.stage = ContractTalkStage.Done;
		Changed?.Invoke();
        return true;
	}

	/// <summary>Voluntary and forced walks land very differently depending on what was on the table.
	/// A new signing that falls through just costs a cooldown -- there was never a deal to lose. A
	/// renewal that falls through for good (patience exhausted) means the act actually leaves: the old
	/// paper has already run out, so there is nothing left holding them to the roster.</summary>
	private void WalkAway(ContractTalk talk, bool forced, out string message) {
		if (forced && talk.objectionAxis == ContractAxis.Publishing && CurrentOffer(talk).LabelOwnsPublishing)
			RecordPublishingDispute(talk);
		talk.stage = ContractTalkStage.Done;
		SimulatedArtist artist = talk.Artist;

		if (talk.IsRenewal) {
			if (forced) {
				int year = TimeManager.Instance?.CurrentDate.year ?? 1960;
				ArtistManager.Instance?.DropArtist(artist, year, Label, ArtistDropReason.ContractExpired);
				maturedNotified.Remove(artist.artistId);
				Note($"{artist.stageName} walked -- the deal fell apart for good and they're off the roster.");
				message = $"{artist.stageName} is gone. Talks broke down for good.";
			} else {
				Note($"You stepped back from {artist.stageName}'s renewal for now. The old terms hold.");
				message = "You step back. The old terms hold until you try again.";
			}
			PendingRenewal = null;
		} else {
			if (forced) {
				AddRapport(artist, RapportSourceKind.TalksBrokeDown, -1);
				GameDate today = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
				talk.prospect.CooldownUntil = today.AddDays(ForcedWalkCooldownDays);
				Note($"{artist.stageName} walked from the table. Give it time before you go back.");
				message = $"{artist.stageName} isn't signing today.";
				CloseFirstWeekTable(artist.artistId);
			} else {
				Note($"You stepped back from the table with {artist.stageName}. Nothing burned.");
				message = "You step back. Nothing's burned -- come back whenever.";
			}
			talk.prospect.Talk = null;
            talk.prospect.HasBaseline = false;
            RememberScoutingBusinessStatement(talk.prospect, "withdrawal",
                forced ? ScoutingBusinessStatementKind.Declined : ScoutingBusinessStatementKind.SteppedBack, message);
		}
		Changed?.Invoke();
	}

	/// <summary>Voluntary walk from the UI's own button -- same resolution as an in-scene Walk counter.</summary>
	public bool WalkFromTalk(ContractTalk talk, out string message) {
		message = "";
		if (talk == null) { message = "No negotiation open."; return false; }
        bool live = talk.IsRenewal ? ReferenceEquals(PendingRenewal?.Talk, talk) : ReferenceEquals(talk.prospect?.Talk, talk);
        if (!live || talk.stage == ContractTalkStage.Done) { message = "This is no longer the current discussion."; return false; }
        if (!talk.IsRenewal && CurrentTalk(talk, out _)) ConsiderGuitarConviction(talk.Artist);
		// Closing a stale scene is permitted, but cannot drop or rewrite the act now owned elsewhere.
		WalkAway(talk, forced: false, out message);
		return true;
	}

	// ========================================================================================
	// THE FOGGED READ
	// ========================================================================================

	/// <summary>Same discipline as ScoutingPerception: a pure stable hash, never GD.Rand*, so the
	/// read is reproducible within a round and desyncs nothing. Fogs how precisely the objection's
	/// size is reported -- the axis itself is always the true worst one; what a bad scout loses is
	/// the number, not the subject.</summary>
	private static float StableNegotiationUnit(string labelId, string artistId, int round) {
		const ulong offset = 14695981039346656037UL;
		const ulong prime = 1099511628211UL;
		ulong hash = offset;
		foreach (char c in $"{labelId}|{artistId}|{round}|NegotiationReadV1") { hash ^= c; hash *= prime; }
		return (hash >> 40) * (1f / 16777216f);
	}

	private float NegotiationFogBand() => SuitNoise;
	// This is a read of the size of an objection. The offer, counter and acceptance use their own terms.
	internal static float ContractObjectionFogBand(int suit) => suit >= 6 ? .07f : Mathf.Lerp(.30f, .10f, (Math.Clamp(suit, 1, 5) - 1) / 4f);

	private string ObjectionLine(ContractTalk talk, ContractTermSheet offer) {
		ContractAxis axis = talk.objectionAxis ?? ContractAxis.Advance;
		// Said by the person across the table (PlayerDesk.TheTable), often the manager: the act is "they", never his own name.
		const string who = "They", wants = "want";

		float trueGap = Mathf.Max(0f, 1f - AxisTerm(axis, offer, talk.ask));
		float unit = StableNegotiationUnit(Label?.labelId ?? "", talk.Artist.artistId, talk.roundsPlayed);
		int suit = EffectiveInstinct(ExecutiveVoice.Suit);
		float band = SuitNoise * GuitarDealNoise(talk.Artist.primaryGenre);
		float perceivedGap = Mathf.Max(0f, trueGap * (1f + (unit * 2f - 1f) * band));

		string sizeWord = perceivedGap switch {
			< 0.15f => "a little",
			< 0.35f => "a fair bit",
			_ => "a long way",
		};

		return axis switch {
			ContractAxis.Advance => $"\"{who} {wants} more money up front -- {sizeWord} more than you're offering.\"",
			ContractAxis.Royalty => suit >= 2
				? $"\"The points are the problem. {offer.RoyaltyRate:P1} isn't going to cut it -- you're {sizeWord} off.\""
				: "\"It's the percentage that's sticking.\"",
			ContractAxis.Term => "\"It's the length of the deal. That's too long a leash for them.\"",
			ContractAxis.Deliverables => offer.SinglesObligation > talk.ask.SinglesObligation
				? "\"That's a lot of sides to owe you. They don't want to be grinding out product just to stay clear of you.\""
				: "\"They want more guaranteed shots at the market than that -- fewer sides means fewer chances at a hit.\"",
			ContractAxis.Publishing => HardLineBroken(talk, offer).HasValue
				? "\"The publishing isn't for sale. Not for any advance. Put it back in their name or we're done talking.\""
				: "\"They'll come down on the money, but they want to keep the publishing.\"",
			ContractAxis.CreativeControl => "\"They want the final word on what gets cut. That's the sticking point.\"",
			_ => "\"Something in there doesn't sit right with them.\"",
		};
	}

	// ========================================================================================
	// SHARED SIGNING
	// ========================================================================================

	/// <summary>Everything that actually happens when a NEW contract is signed, shared by the
	/// Pushover path (<see cref="OfferContract"/>, which spends the flat PushoverSignMinutes up front) and a
	/// negotiated close (<see cref="FinalizeSign"/>, where the hours were already spent one round at
	/// a time).</summary>
	private bool FinalizeSigning(Prospect prospect, ContractTermSheet sheet, out string message) {
        if (!CurrentNewOffer(prospect, out message) || !CurrentContractCash(sheet, out message)) return false;
		int year = TimeManager.Instance?.CurrentDate.year ?? 1960;
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		// An act that said yes while off the market joins the free-agent pool only now, inside the signing.
		ArtistManager.Instance?.ReleaseLatentForPlayerSigning(prospect.Artist);
		if (StillSignedTo(prospect.Artist) is { } other) Legal.OldPaper[prospect.Artist.artistId] = other.Label.labelId;
		float paid = Label.SignArtist(prospect.Artist, year, sheet);
		FileActPaper(prospect.Artist, paid);
		ConsiderPublishingSigning(prospect.Artist, sheet, prospect.HasBaseline ? prospect.Baseline : null);
		float underAsk = prospect.HasBaseline ? UnderAskFraction(prospect.Baseline, sheet) : 0f;
		prospect.Artist.signedUnderAskFraction = underAsk;
		CompetitorManager.Instance?.RecordExpense(Label, paid);
		ArtistManager.Instance?.SignArtist(prospect.Artist, Label.labelId, year);
        var scoutingAppointments = ScoutingMeetings.Where(m => m.ArtistId == prospect.Artist.artistId &&
            m.Status == SceneConversationStatus.Scheduled && m.Activity != ScoutingAppointmentActivity.Conversation).Select(m => m.Id).ToHashSet();
        LocalSceneRoomService.RefreshConversationsForClock();
        bool cancelledScouting = ScoutingMeetings.Any(m => scoutingAppointments.Contains(m.Id) && m.Status == SceneConversationStatus.Cancelled);
        DeclineRivalOffersFor(prospect.Artist);
        RememberFoundingAct(prospect, sheet);
        if (LocalScenes.Persisting) {
            prospect.Artist.sceneRecruitmentHistory ??= new();
            prospect.Artist.sceneRecruitmentHistory.Add(new SceneRecruitmentRecord {
                ArtistId = prospect.Artist.artistId, LabelId = Label.labelId, Week = week, Year = year,
                Phase = "PlayerContract", SigningGenre = prospect.Artist.primaryGenre,
                BasePlaceId = prospect.Artist.geography?.basePlaceId, OriginPlaceId = prospect.Artist.geography?.originPlaceId,
                HqPlaceId = Label.geography?.basePlaceId, Route = prospect.SourceConnectionId != null ? "PlayerSourceDemo" : "PlayerEncounter",
                AccessEvidence = prospect.SourceConnectionId ?? prospect.SceneBillId ?? prospect.SceneRoomId ?? prospect.CityId,
                Explanation = "Player signed a heard act after the canonical ownership and affordability checks." });
        }
		Label.SetOperatingRosterTarget(Label.CurrentRosterSize, LabelOperatingTargetReason.OrganicGrowth, week);
		if (prospect.LiveSet.Count > 0)
			repertoire[prospect.Artist.artistId] = new List<RepertoireItem>(prospect.LiveSet);
		else if (RepertoireFor(prospect.Artist.artistId).Count == 0)
			repertoire[prospect.Artist.artistId] = RepertoireFromScouting(prospect.Artist);
		generatedProspectIds.Remove(prospect.Artist.artistId);
		slate.Remove(prospect);
		prospect.Draft = null;
		// They're on the roster now; the notebook is for acts you cannot sign yet.
		notebook.RemoveAll(entry => entry?.Artist?.artistId == prospect.Artist.artistId);

		Note($"Signed {prospect.Artist.stageName} -- ${paid:N0} advance, {sheet.RoyaltyRate:P1} royalty, {sheet.TermYears}yr" +
			$"{(sheet.LabelOwnsPublishing ? "" : ", artist keeps publishing")}.");
		message = $"Signed {prospect.Artist.stageName}." + (underAsk >= GrudgeNoticeFloor
			? " They took the cheap deal, and they'll remember it when the paper comes up for renewal." : "");
        if (cancelledScouting) message += " Their scouting appointment is cancelled now that they're on the label; your diary has the details.";
        RememberScoutingBusinessStatement(prospect, "agreement", ScoutingBusinessStatementKind.Agreement,
            "The deal completed: " + ScoutingTermsText(ScoutingStatedTerms.From(sheet)), sheet);
        RecordSigningMoment(prospect.Artist, sheet, underAsk);
        return true;
	}

	// ========================================================================================
	// RENEWAL -- an already-signed act's matured contract
	// ========================================================================================

	/// <summary>
	/// Opens a renewal for a matured contract on the player's own roster. The ask is generated fresh
	/// off the act's CURRENT stats and manager (<see cref="AILabel.GenerateTermSheet"/>), so a Star
	/// who broke out under you asks like one and a Shark who signed on since the original deal shows
	/// up at the table -- no separate "success raises the ask" formula needed, it already does.
	/// </summary>
	public bool ApproachRenewal(SimulatedArtist artist, out string message) {
		message = "";
        if (!CurrentRenewalArtist(artist, out message)) return false;
        if (PendingRenewal != null) {
            if (PendingRenewal.Artist != artist) { message = "Finish or step back from the current renewal before opening another."; return false; }
            if (!CurrentRenewal(artist, out message)) return false;
            message = "Returned to the existing renewal discussion. Its ask and previous rounds are retained.";
            Changed?.Invoke(); return true;
        }
		if (artist == null || Label?.roster == null || !Label.roster.Contains(artist)) {
			message = "That act isn't on your roster.";
			return false;
		}
		int year = TimeManager.Instance?.CurrentDate.year ?? 1960;
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		if (!RosterManager.IsContractMatured(artist, year, week)) {
			message = $"{artist.stageName}'s deal still has time on it.";
			return false;
		}

		ContractTermSheet opened = RepertoireTerms(artist, SinglesFirstTerms(artist, Label.GenerateTermSheet(artist, year)));
		ContractTermSheet ask = WithMissedPromises(WithGrudge(opened, artist.signedUnderAskFraction), artist.artistId);
		ContractOutlook outlook = ReadContractOutlook(artist, renewal: true);
		NegotiationPosture posture = PostureFor(artist, outlook);
		var offer = new RenewalOffer { Artist = artist, Ask = ask, Posture = posture, OriginalContract = RenewalContractIdentity.From(artist) };
		if (posture != NegotiationPosture.Pushover) {
			ContractTalk talk = BuildTalk(artist, ask, posture);
			ApplyOutlook(talk, outlook);
			talk.renewalArtist = artist;
			ApplyRapport(talk);
			offer.Talk = talk;
		}
		PendingRenewal = offer;

		// The ask is said across the table (PlayerDesk.TheTable), not in a toast.
		message = $"You sit down with {TableSpeaker(artist, ask, out _)} about {artist.stageName}'s new paper.";
		Changed?.Invoke();
		return true;
	}

	/// <summary>The Pushover renewal: set the terms, put new paper in front of them, done. Cheaper
	/// than a first signing (<see cref="NegotiationRoundMinutes"/>, not a whole afternoon)
	/// -- you already know this act, this is paperwork, not due diligence.</summary>
	public bool RenewContract(SimulatedArtist artist, float advance, float royaltyRate, int termYears, int singlesObligation,
			bool labelOwnsPublishing, bool artistCreativeControl, out string message) {
		message = "";
        if (FatigueSigningBlock is { } tired) { message = tired; return false; }
        if (!FiniteOffer(advance, royaltyRate, out message) || !CurrentRenewal(artist, out message)) return false;
		if (PendingRenewal == null || PendingRenewal.Artist != artist) { message = "Approach them about the renewal first."; return false; }
		if (PendingRenewal.Posture != NegotiationPosture.Pushover) {
			message = "They want to talk terms, not just sign -- work it through the negotiation.";
			return false;
		}
		advance = Mathf.Max(0f, advance);
		ContractTermSheet ask = PendingRenewal.Ask;
		var sheet = new ContractTermSheet(advance, Mathf.Clamp(royaltyRate, PlayerRoyaltyFloor, 0.15f),
			Mathf.Clamp(termYears, 1, 7), Mathf.Clamp(singlesObligation, 0, 30), labelOwnsPublishing, artistCreativeControl,
			ask.NegotiationDifficulty, ask.Manager, ask.ManagerName, ask.DemandSummary);
		PendingRenewal.Draft = sheet;
		if (!RequireMinutes(NegotiationRoundMinutes, out message)) return false;
		// The same floor a first signing has. You know this act, so the counter names the floor itself, unfogged.
		if (!ClearsPushoverFloor(ask, sheet, out PushoverShortfall shortfall, ReadContractOutlook(artist, renewal: true).Credit - FinePrintCost(artist.artistId))) {
			SpendMinutes(NegotiationRoundMinutes);
			if (!CurrentRenewal(artist, out message)) { Changed?.Invoke(); return false; }
			var counter = new ContractTermSheet(shortfall.Advance ? shortfall.MinAdvance : sheet.Advance,
				shortfall.Royalty ? shortfall.MinRoyalty : sheet.RoyaltyRate, shortfall.Term ? shortfall.MaxTerm : sheet.TermYears,
				shortfall.Singles ? shortfall.MaxSingles : sheet.SinglesObligation, sheet.LabelOwnsPublishing, sheet.ArtistCreativeControl,
				ask.NegotiationDifficulty, ask.Manager, ask.ManagerName, ask.DemandSummary);
			PendingRenewal.Draft = counter;
			message = PushoverCounterLine(artist.stageName, counter, shortfall);
			Note(message);
			Changed?.Invoke();
			return false;
		}
		if (!Label.CanAffordToSign(advance)) {
			float reserve = Label.SigningReserve();
			float after = Label.cashReserves - advance;
			message = $"A ${advance:N0} advance would leave ${after:N0}; signing requires more than ${reserve:N0} after the advance (two months of overhead). Lower the advance or wait for more cash.";
			return false;
		}

		SpendMinutes(NegotiationRoundMinutes);
		if (!FinalizeRenewal(artist, sheet, ask, out message)) { Changed?.Invoke(); return false; }
		PendingRenewal = null;
		Changed?.Invoke();
		return true;
	}

	/// <summary>What an act still owes the label against royalties, which a renewal carries into the new contract.</summary>
	private static float CarriedBalance(SimulatedArtist artist) => Mathf.Max(0f, artist?.unrecoupedAdvance ?? 0f);

	/// <summary>The write path for a successful renewal -- mirrors RosterManager's own AI re-sign
	/// branch (new advance paid, term/expiry/obligation reset, releases-under-this-deal zeroed), plus
	/// the two axes only the player's negotiation actually touches (publishing, creative control).</summary>
	private bool FinalizeRenewal(SimulatedArtist artist, ContractTermSheet sheet, ContractTermSheet ask, out string message) {
        if (!CurrentRenewal(artist, out message) || !CurrentContractCash(sheet, out message)) return false;
		int year = TimeManager.Instance?.CurrentDate.year ?? 1960;
		int currentWeek = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		// The old balance isn't forgiven by new paper: the advance goes on top of what the act still owes.
		float carried = CarriedBalance(artist);
		artist.unrecoupedAdvance = carried + sheet.Advance;
		artist.contractLength = sheet.TermYears;
		artist.contractExpiresYear = year + sheet.TermYears;
		artist.contractExpiresWeek = currentWeek + sheet.TermYears * 52;
		artist.contractSinglesObligation = sheet.SinglesObligation;
		artist.contractReleases = 0;
		artist.royaltyRate = sheet.RoyaltyRate;
		artist.labelOwnsPublishing = sheet.LabelOwnsPublishing;
		ConsiderPublishingSigning(artist, sheet, ask);
		artist.artistCreativeControl = sheet.ArtistCreativeControl;
		// Paying the premium (or talking them down) clears the old grudge; a fresh lowball starts a new one.
		artist.signedUnderAskFraction = UnderAskFraction(ask, sheet);
        SettleMissedPromises(artist.artistId);
		FileActPaper(artist, sheet.Advance);
		CompetitorManager.Instance?.RecordExpense(Label, sheet.Advance);
		artist.careerEvents.Add($"{year}: Re-signed with {Label.labelName} (${sheet.Advance:N0} advance, {sheet.TermYears}yr" +
			(sheet.SinglesObligation > 0 ? $", {sheet.SinglesObligation} sides)" : ")"));
		maturedNotified.Remove(artist.artistId);

		Note($"Renewed {artist.stageName} -- ${sheet.Advance:N0} advance, {sheet.RoyaltyRate:P1} royalty, {sheet.TermYears}yr" +
			$"{(sheet.LabelOwnsPublishing ? "" : ", artist keeps publishing")}." +
			(carried >= 1f ? $" ${carried:N0} carried from the old contract, ${artist.unrecoupedAdvance:N0} to recoup." : ""));
		message = $"Renewed {artist.stageName}.";
        return true;
	}

	/// <summary>Monthly nag for a matured contract still sitting unrenewed -- once per spell, not
	/// once a month forever. Nothing forces the player's hand; RosterManager already skips the
	/// player's roster for expiration ("Renewals and drops on the player's roster are the player's
	/// calls"), so an unrenewed act just keeps working under the old terms until you act.</summary>
	private void CheckForMaturedContracts(int year) {
		if (Label?.roster == null) return;
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		foreach (SimulatedArtist artist in Label.roster) {
			if (!RosterManager.IsContractMatured(artist, year, week)) { maturedNotified.Remove(artist.artistId); continue; }
			if (maturedNotified.Add(artist.artistId))
				Note($"{artist.stageName}'s contract is up. Renew it from the roster whenever you're ready.");
		}
	}

	// ========================================================================================
	// PICKING UP A MANAGER MID-CONTRACT
	// ========================================================================================

	// How likely an eligible act is to attract a manager in a given month, at full interest (1.0).
	// Scaled down by how much heat they're actually carrying, so a barely-Rising act is a long shot
	// and a hot Star is a near-certainty within a year or two.
	private const float ManagerApproachMonthlyChance = 0.15f;

	/// <summary>
	/// Managers were only ever stamped once, at generation (see ArtistManager.RollManagerArchetype's
	/// doc comment) -- there was no route for a signed act to pick one up after the fact, which meant
	/// an act that broke out under the player stayed permanently unmanaged. This is that route: each
	/// month, an unmanaged act carrying real heat has a chance of drawing interest, using the exact
	/// same quality-correlated table real managers are rolled from at birth. Player-roster only, and
	/// gated behind ManagerSystem.Enabled -- a "--disable-managers" run should never grow one either.
	/// </summary>
	private void CheckForManagerInterest() {
		if (!ManagerSystem.Enabled || Label?.roster == null) return;
		foreach (SimulatedArtist artist in Label.roster) {
			if (artist.manager != ManagerArchetype.None) continue;
			if (!IsActivelyOnCareerTrack(artist.careerState)) continue;
			float interest = Mathf.Clamp(artist.momentum * 0.5f + artist.reputation * 0.5f, 0f, 1f);
			if (interest <= 0f || GameRandom.Randf() > interest * ManagerApproachMonthlyChance) continue;

			ManagerArchetype archetype = ArtistManager.Instance?.RollManagerArchetypeFor(artist) ?? ManagerArchetype.None;
			if (archetype == ManagerArchetype.None) continue;   // rolled "still nobody's biting" this pass
			artist.manager = archetype;
			artist.managerName = GenerateManagerNameFor();
			Note($"{artist.stageName} picked up a manager: {artist.managerName ?? "somebody"}.");
		}
	}

	// CareerState is not ordinally safe past Superstar (Declining/Dropped/Disbanded/Retired sort
	// higher), so this is an explicit allow-list rather than a >= comparison.
	private static bool IsActivelyOnCareerTrack(CareerState state) =>
		state is CareerState.Rising or CareerState.Established or CareerState.Star or CareerState.Superstar;

	private static string GenerateManagerNameFor() {
		if (NameGenerator.Instance == null) return null;
		(string first, string last) = NameGenerator.Instance.GeneratePersonName(GameRandom.Randf() < 0.9f);
		return $"{first} {last}";
	}
}
