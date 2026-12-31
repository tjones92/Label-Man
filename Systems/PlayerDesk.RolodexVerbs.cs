using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

// ============================================================================================
// ROLODEX VERBS -- approach selection, pushback, counters, and resolution.
//
// The shape of every approach is the same: you pick a verb, he raises ONE objection drawn from a
// real condition, and then you either answer that specific objection (with an option your
// instincts let you see AND the facts let you make), press it anyway, bluff, or drop it. Only
// then does the roll happen.
//
// The counter is where the call stops being a button. Answering the objection he actually raised
// is worth roughly twice pressing the point, and the counters that are worth the most are the ones
// gated on a fact being TRUE -- the sim will not let you claim the city is moving toward your
// sound if the region's genre momentum says otherwise, except as a bluff he can call.
// ============================================================================================
public partial class PlayerDesk : Node {

	public enum AdBuyTier { Small, Medium, Large }
	public enum PayolaTier { Small, Medium, Large }

	public static float AdBuyCost(AdBuyTier tier) => tier switch {
		AdBuyTier.Small => 150f, AdBuyTier.Medium => 400f, AdBuyTier.Large => 800f, _ => 150f };
	public static string AdBuyTierName(AdBuyTier tier) => tier switch {
		AdBuyTier.Small => "Spot Buy", AdBuyTier.Medium => "Promo Package", AdBuyTier.Large => "Full Sponsorship", _ => "Buy" };
	private static float AdBuyRapportGain(AdBuyTier tier) => tier switch {
		AdBuyTier.Small => 0.02f, AdBuyTier.Medium => 0.035f, AdBuyTier.Large => 0.05f, _ => 0.02f };
	private static float AdBuyAdvocacy(AdBuyTier tier) => tier switch {
		AdBuyTier.Small => 0.08f, AdBuyTier.Medium => 0.15f, AdBuyTier.Large => 0.24f, _ => 0.08f };
	private static int AdBuyWeeks(AdBuyTier tier) => tier switch {
		AdBuyTier.Small => 2, AdBuyTier.Medium => 3, AdBuyTier.Large => 4, _ => 2 };

	public static float PayolaCost(PayolaTier tier) => tier switch {
		PayolaTier.Small => 200f, PayolaTier.Medium => 500f, PayolaTier.Large => 1000f, _ => 200f };
	public static string PayolaTierName(PayolaTier tier) => tier switch {
		PayolaTier.Small => "Envelope", PayolaTier.Medium => "Package", PayolaTier.Large => "Heavy Package", _ => "Envelope" };

	// FIXER minimum to even see the Payola verb -- pricing an envelope without reading greed and
	// suspicion first is just throwing money at a stranger.
	public const int PayolaMinFixer = 3;

	// ========================================================================================
	// BEAT 4: the approaches on offer
	// ========================================================================================

	/// <summary>What you can try, given who you are and what is actually true. An approach that the
	/// situation forbids is listed with the reason rather than hidden, so the player learns the rule.</summary>
	public List<CallOption> ApproachOptions(RolodexCall call) {
		RolodexCallContext c = call.ctx;
		ExecutiveInstinctProfile inst = c.instincts;
		var options = new List<CallOption>();

		if (c.isAcetate) {
			// One acetate, no pressing: the only honest verb is to let him hear it. Nothing is promised either way.
			bool heard = call.entry.acetatesPlayed.Contains(c.baseRecord.recordId);
			var play = new CallOption {
				label = inst.TheEar >= 3 ? (c.inPerson ? "Put the acetate on his turntable. Let him hear what it is." : "Play him the acetate down the phone. Let him hear what it is.") : "Play him the acetate",
				subLabel = $"3 min • no airplay yet, just his honest ear on \"{c.baseRecord.title}\"",
				voice = inst.TheEar >= 3 ? ExecutiveVoice.Ear : ExecutiveVoice.None,
				approach = RolodexApproach.PlayTheAcetate,
				minutes = 10,
			};
			if (heard) { play.enabled = false; play.disabledReason = "You've already played him this one. Bring him the pressing."; }
			options.Add(play);
			AddCourtesyOptions(call, options);   // early-game §6.1
		} else if (c.HasRecord) {
			// Anyone can argue for their own record; only a real EAR gets to frame it as an insight. A
			// voice tag is a claim that your instincts surfaced the line -- tagging an option the player
			// would see regardless is a lie about their own character.
			var pitch = new CallOption {
				label = inst.TheEar >= 3
					? (c.inPerson ? "Play him the chorus on the studio deck. Let him hear the structure." : "Play him the chorus down the phone. Let him hear the structure.")
					: "Pitch the record",
				subLabel = inst.TheEar >= 3
					? $"{PersonalPitchMinMinutes}-{PersonalPitchMaxMinutes} min · you know what in it is worth defending"
					: $"{PersonalPitchMinMinutes}-{PersonalPitchMaxMinutes} min · argue it on the music, as best you can",
				voice = inst.TheEar >= 3 ? ExecutiveVoice.Ear : ExecutiveVoice.None,
				approach = RolodexApproach.PersonalPitch,
				minutes = PersonalPitchMinMinutes,
			};
			if (c.professionallyBurned) { pitch.enabled = false; pitch.disabledReason = "He doesn't take your word any more."; }
			else if (c.advocacyAlready > 0.01f) { pitch.enabled = false; pitch.disabledReason = CarryingStatus(c); }
			else if (CheckDjPassGate(call.entry, c, flip: false) is { Blocked: true } gate) { pitch.enabled = false; pitch.disabledReason = gate.Reason; }
			options.Add(pitch);

			// Directive §3.4: "work the flip" -- he already has the disc, so the ask is narrower than
			// PersonalPitch and stays on the table even while a PersonalPitch on the plug side is
			// disabled above (advocacyAlready is about the A-side, not this).
			if (c.flipWorkable) {
				var flipPitch = new CallOption {
					label = "Pitch him the other side",
					subLabel = $"{PersonalPitchMinMinutes}-{PersonalPitchMaxMinutes} min · make the case for \"{c.baseRecord.bSideTitle}\" instead",
					approach = RolodexApproach.WorkTheFlip,
					minutes = PersonalPitchMinMinutes,
				};
				if (c.professionallyBurned) { flipPitch.enabled = false; flipPitch.disabledReason = "He doesn't take your word any more."; }
				else if (c.flipAdvocacyAlready > 0.01f) { flipPitch.enabled = false; flipPitch.disabledReason = "He's already thinking about turning it over."; }
				else if (CheckDjPassGate(call.entry, c, flip: true) is { Blocked: true } flipGate) { flipPitch.enabled = false; flipPitch.disabledReason = flipGate.Reason; }
				options.Add(flipPitch);
			}

			// Buying airtime is money, not insight -- it is on the table for everybody. What a SUIT adds
			// is knowing what it is worth, which is why only a SUIT gets the read and the voice tag.
			options.Add(new CallOption {
				label = "Offer to buy time around it",
				subLabel = inst.TheSuit >= 3
					? $"${AdBuyCost(AdBuyTier.Small):N0}-${AdBuyCost(AdBuyTier.Large):N0} · " +
					  (c.djInfluence > 0.6f ? "his reach makes this worth the money." : "small station. Do not overpay for it.")
					: $"${AdBuyCost(AdBuyTier.Small):N0}-${AdBuyCost(AdBuyTier.Large):N0} · cash for the spot. You could not say if it is a fair price.",
				voice = inst.TheSuit >= 3 ? ExecutiveVoice.Suit : ExecutiveVoice.None,
				approach = RolodexApproach.CommercialPitch,
				minutes = 10,
			});

			if (inst.TheStreet >= 3) {
				bool grounded = c.regionalGenreMomentum > 0.08f || c.regionalAwareness > 0.10f;
				options.Add(new CallOption {
					label = "Tell him the station across town is already asking",
					subLabel = grounded
						? "The scene really is moving. He can check, and it will hold up."
						: "You have nothing behind this. If he checks, he will find out.",
					voice = ExecutiveVoice.Street,
					approach = RolodexApproach.RivalPressure,
					isBluff = !grounded,
					minutes = 10,
				});
			}

			if (inst.TheFixer >= PayolaMinFixer) {
				var payola = new CallOption {
					label = "There is cash in the sleeve",
					subLabel = $"${PayolaCost(PayolaTier.Small):N0}-${PayolaCost(PayolaTier.Large):N0} · through the ledger, with everything that follows",
					voice = ExecutiveVoice.Fixer,
					approach = RolodexApproach.OfferPayola,
					minutes = 10,
				};
				if (c.payolaBurned) { payola.enabled = false; payola.disabledReason = "He won't touch your money again."; }
				options.Add(payola);
			}
		} else {
			// Early-game §6.1: nothing in the market is not nothing to say. Courtesy calls, none of them a disguised pitch.
			AddCourtesyOptions(call, options);
		}

		if (c.theyOweYou && c.record != null && c.isServiced) {
			options.Add(new CallOption {
				label = "\"You said you owed me one.\"",
				subLabel = $"{AskAFavorMinMinutes}-{AskAFavorMaxMinutes} min · guaranteed, and spent forever",
				approach = RolodexApproach.AskForFavor,
				minutes = AskAFavorMinMinutes,
			});
		}

		if (call.entry.state == DiscoveryState.Trusted) {
			options.Add(new CallOption {
				label = "Ask who else you should be talking to",
				subLabel = $"{IntroductionMinutes} min · a vouched-for name, not a cold call",
				approach = RolodexApproach.AskForIntroduction,
				minutes = IntroductionMinutes,
			});
		}

		if (c.station != null && !c.professionallyBurned) {
			options.Add(new CallOption {
				label = "Ask which shop carries his records",
				subLabel = $"{CourtesyCallMinutes} min · learn a real dealer tie if this station has one",
				approach = RolodexApproach.AskWhoStocksIt,
				minutes = CourtesyCallMinutes,
			});
		}

		// Available even when professionally burned: a dropped record doesn't close unrelated dance work.
		if (c.station != null && LocalScenes.Rooms) {
			options.Add(new CallOption {
				label = "Ask if he knows a dance short an act",
				subLabel = $"{CourtesyCallMinutes} min · real open-set referral if one exists; no airplay promised",
				approach = RolodexApproach.AskAboutDance,
				minutes = CourtesyCallMinutes,
			});
		}

		options.Add(new CallOption { label = "Hang up", approach = RolodexApproach.HangUp });
		foreach (var option in options.Where(o => o.approach != RolodexApproach.HangUp)) {
			option.minutes = AskMinutes(option.approach);
			if (option.approach is RolodexApproach.RivalPressure or RolodexApproach.AskForFavor &&
				c.record != null && CheckDjPassGate(call.entry, c, false) is { Blocked: true } gate) {
				option.enabled = false;
				option.disabledReason = gate.Reason;
			}
			if (option.enabled && !TimeManager.Instance.CanAffordMinutes(option.minutes)) {
				option.enabled = false;
				option.disabledReason = "Not enough time left today.";
			}
		}
		return options;
	}

	/// <summary>What he is already doing with this record, in plain words. Replaces the old
	/// "he's already carrying this one" dead end, which told the player nothing about whether the
	/// call they already made had worked.</summary>
	private string CarryingStatus(RolodexCallContext c) {
		var chart = ChartManager.Instance;
		if (chart == null || c.baseRecord == null) return "He's already carrying this one.";
		SpinTier tier = chart.SpinTierOf(c.entry.stationId, c.baseRecord.recordId);
		StationAdvocacy a = chart.Advocacy.Find(c.baseRecord.recordId, c.entry.stationId);
		int weeksLeft = a == null ? 0 : Mathf.Max(0, a.expiresWeek - chart.GetCurrentChartWeek() + 1);

		if (tier != SpinTier.None)
			return $"Already done. {c.station.callsign} has it in {TierWord(tier)} rotation right now — " +
				"asking again is how you spend goodwill for nothing.";
		return weeksLeft > 0
			? $"He's still arguing for it — {Plural.Of(weeksLeft, "more playlist meeting")}. It hasn't been picked up yet."
			: "He argued for it and the sheet went another way. Give it a week before you push again.";
	}

	// ========================================================================================
	// BEAT 5: he pushes back
	// ========================================================================================

	/// <summary>Commit to an approach. He answers with ONE objection, chosen as the most severe thing
	/// that is actually true about this record at this station right now, and the scene moves to the
	/// pushback stage where you get to answer it.</summary>
	public void ChooseApproach(RolodexCall call, RolodexApproach approach, object payload, out string message) {
		message = "";
		RolodexCallContext c = call.ctx;
		if (call != ActiveCall || call.stage != CallStage.Open) { message = "Not at that point in the call."; return; }

		if (approach == RolodexApproach.HangUp) { EndCall(call); return; }

		// Defensive: the record or the man can go away between the panel drawing a button and the
		// player pressing it (a DJ can lose his chair to a payola bust on the week boundary).
		bool needsRecord = approach is RolodexApproach.PersonalPitch or RolodexApproach.CommercialPitch
			or RolodexApproach.OfferPayola or RolodexApproach.RivalPressure or RolodexApproach.WorkTheFlip;
		if (c.station == null || (needsRecord && !c.HasRecord)) {
			call.Say(RolodexSceneBeat.Failure, "The line goes dead in the middle of your sentence.");
			call.stage = CallStage.Resolved;
			message = "The call fell apart.";
			Changed?.Invoke();
			return;
		}

		var choice = ApproachOptions(call).FirstOrDefault(o => o.approach == approach);
		if (choice?.enabled != true || c.station.leadDjId != call.entry.djId) {
			message = choice?.disabledReason ?? "That approach isn't available.";
			return;
		}
		if (approach == RolodexApproach.CommercialPitch && (payload is not AdBuyTier ad || !Enum.IsDefined(ad) || Label.cashReserves < AdBuyCost(ad)) ||
			approach == RolodexApproach.OfferPayola && (payload is not PayolaTier pay || !Enum.IsDefined(pay) || Label.cashReserves < PayolaCost(pay))) {
			message = "You can't cover that offer.";
			return;
		}
		if (!TimeManager.Instance.CanAffordMinutes(AskMinutes(approach))) { message = "Not enough time for that conversation."; return; }
		call.askOrdinal++;
		call.pendingApproach = approach;
		call.pendingPayload = payload;
		call.fallbackObjection = false;
		call.Say(RolodexSceneBeat.PlayerPitch, PlayerOpeningLine(approach, c, payload), isPlayer: true);

		// Favours and introductions are not negotiations -- you are cashing something that already
		// exists, or asking for a name. They resolve straight away.
		if (approach is RolodexApproach.AskForFavor or RolodexApproach.AskForIntroduction or RolodexApproach.PlayTheAcetate or RolodexApproach.IntroduceLabel or RolodexApproach.AskWhatsMoving or RolodexApproach.ArrangeListen or RolodexApproach.AskWhoStocksIt or RolodexApproach.AskAboutDance) {
			call.baseChance = 1f;
			Resolve(call, out message);
			return;
		}

		var key = (call.recordId, approach);
		if (!call.objections.TryGetValue(key, out call.objection)) {
			call.objections[key] = call.objection = PickObjection(c, approach, out bool isFallback);
			call.objectionFallbacks[key] = isFallback;
		}
		call.fallbackObjection = call.objectionFallbacks.GetValueOrDefault(key);
		call.baseChance = BaseChance(approach, c, payload) + call.inPersonBonus;

		string prefix = "";
		if (approach is RolodexApproach.PersonalPitch or RolodexApproach.WorkTheFlip && c.isServiced) {
			var gate = CheckDjPassGate(call.entry, c, flip: approach == RolodexApproach.WorkTheFlip);
			if (gate.Prior != null) {
				prefix = gate.HasNewEvidence
					? "\"You brought this to me before, though I hear it's moved since.\" "
					: "\"I remember this one. What's changed?\" ";
			}
		}
		if (CommitBeat(call, RolodexSceneBeat.Pushback, call.objection,
				fallbackObjection: call.fallbackObjection, speaker: call.entry.displayName) is { } picked) {
			if (prefix.Length > 0) call.transcript[^1].text = prefix + picked;
		} else {
			call.Say(RolodexSceneBeat.Pushback, prefix + "\"I'll have to think about it.\"", speaker: call.entry.displayName);
		}
		call.stage = CallStage.Pushback;
		Changed?.Invoke();
	}

	/// <summary>The objection he raises. Ordered by how badly the fact actually hurts you, so the thing
	/// he names is the thing most wrong with the pitch -- not a random flavour draw.</summary>
	private static Objection PickObjection(RolodexCallContext c, RolodexApproach approach, out bool isFallback) {
		isFallback = false;
		// Directive §3.3: the most basic thing that can be wrong with a pitch -- he can't play a record
		// he was never sent, whatever else is true about it. Checked before everything else.
		bool flip = approach == RolodexApproach.WorkTheFlip;
		float formatAdmittance = flip ? c.bSideFormatAdmittance : c.formatAdmittance;
		float production = flip ? c.bSideProduction : c.recordProduction;

		if (c.HasRecord && !c.isServiced) return Objection.NotServiced;
		if (c.professionallyBurned || (c.youOweThem && GameRandom.Randf() < 0.5f)) return Objection.YouBurnedMeBefore;
		if (c.HasRecord && formatAdmittance < 0.08f)                       return Objection.FormatShutOut;
		if (c.managerPressureHigh)                                         return Objection.ManagerHeat;
		if (c.djGreed > 0.55f && c.rapport < 0.15f)                        return Objection.WhatsInItForMe;
		if (c.HasRecord && production < 0.38f)                             return Objection.ProductionRough;
		if (c.regionalGenreAcceptance < 0.38f)                             return Objection.NoLocalAudience;
		if (c.artistRecognition < 0.12f && c.unitsTotal < 200 && Mathf.Max(c.townSales, c.surveyProof) < 0.5f)             return Objection.UnknownArtist;
		if (c.HasRecord && (c.salesSupport < 0.35f || c.unitsTotal < 50) && Mathf.Max(c.townSales, c.surveyProof) < 0.5f)  return Objection.NoSalesSupport;
		isFallback = true;
		return GameRandom.Randf() < 0.5f ? Objection.PlaylistFull : Objection.UnknownArtist;
	}

	// What a song pitch rests on besides the DJ (author, 2026-12-24): the side itself, the act's fame and the label's own record.
	// The song's weight pivots so an ordinary first single (hook .65, production .55, originality .50) keeps the odds it had at .40.
	internal const float PitchSongWeight = 0.70f, PitchSongPivot = 0.53f, PitchActFame = 0.16f, PitchLabelName = 0.16f, PitchTownSales = 0.12f, TownSalesFull = 30f;

	/// <summary>The part of a pitch about the record: the song, his taste and ear, how he knows you, who the act and the label are.</summary>
	internal static float SongPitch(float quality, RolodexCallContext c) =>
		(quality - PitchSongPivot) * PitchSongWeight
		+ (c.djGenreAffinity - 1f) * 0.30f
		+ (c.djTaste - 0.5f) * 0.20f
		+ c.rapport * 0.30f
		+ c.instincts.TheEar * 0.045f
		+ c.actFame * PitchActFame
		+ Mathf.Max(c.townSales, c.surveyProof) * PitchTownSales
		+ c.labelName * PitchLabelName;

	/// <summary>Whether kids in the station's own town have been buying the record over the counters the player stocks: 30 copies, three
	/// shops with ten buyers each, is all a small-town disc jockey needs to hear.</summary>
	private float TownSales01(string recordId, RadioStation station) => HomeFirst && DistanceModel.GetCityByName(station?.cityName)?.cityId is { } city
		? Mathf.Clamp(CopiesBoughtIn(recordId, cityId: city) / TownSalesFull, 0f, 1f) : 0f;

	/// <summary>How much of a name the act is to a programmer: 0 until he would have heard of them, full for an act everybody knows.</summary>
	internal static float ActFame01(SimulatedArtist act) => act == null ? 0f
		: Mathf.Clamp((Mathf.Max(act.publicRecognition, act.momentum * 0.5f) - 0.12f) / 0.48f, 0f, 1f);

	/// <summary>The chance before any counter. Every term is a real number from the context.</summary>
	private float BaseChance(RolodexApproach approach, RolodexCallContext c, object payload) {
		float chance = approach switch {
			RolodexApproach.PersonalPitch =>
				0.22f + SongPitch(c.recordQuality, c),
			RolodexApproach.CommercialPitch =>
				0.42f
				+ c.rapport * 0.20f
				+ c.instincts.TheSuit * 0.035f
				+ (payload is AdBuyTier t ? (int)t * 0.09f : 0f)
				+ c.tradeAdCommercialBonus // directive §6.2: a live trade ad backs up the buy
				- (c.managerPressureHigh ? 0.08f : 0f),
			RolodexApproach.OfferPayola =>
				0.18f
				+ c.djGreed * 0.55f
				+ c.rapport * 0.15f
				+ c.instincts.TheFixer * 0.04f
				+ (payload is PayolaTier p ? (int)p * 0.10f : 0f)
				- c.djSuspicion * 0.40f
				- (c.managerPressureHigh ? 0.10f : 0f),
			RolodexApproach.RivalPressure =>
				0.16f
				+ Mathf.Max(0f, c.regionalGenreMomentum) * 1.20f
				+ c.regionalAwareness * 0.40f
				+ c.instincts.TheStreet * 0.04f
				- (c.dj != null && c.dj.archetype == DJArchetype.Regional ? 0.12f : 0f),
			// Directive §3.4: mirrors PersonalPitch, but off the B-side's OWN quality -- the whole point
			// of working the flip is that it's the other side that's actually working. A lower base than
			// PersonalPitch: it's a stranger ask (turn over a disc he's already decided about) even when
			// the music argues for it. No SuitUnderwrite/OfferPayola equivalents -- money buys a look at
			// the record he was sent, not a second guess about which side of it to play.
			RolodexApproach.WorkTheFlip =>
				0.20f + SongPitch(c.bSideQuality, c),
			_ => 0.5f,
		};
		// Format is not an argument you can win. It is the wall. WorkTheFlip argues the B-side's own
		// format fit, since that's the side actually being pitched.
		float formatAdmittance = approach == RolodexApproach.WorkTheFlip ? c.bSideFormatAdmittance : c.formatAdmittance;
		if (c.HasRecord && formatAdmittance < 0.08f) chance *= 0.10f;
		else if (c.HasRecord && formatAdmittance < 0.30f) chance *= 0.65f;
		if (approach == RolodexApproach.PersonalPitch) chance *= FolkPitchMultiplier(c);
		if (approach is RolodexApproach.PersonalPitch or RolodexApproach.WorkTheFlip && c.isServiced) {
			var gate = CheckDjPassGate(c.entry, c, flip: approach == RolodexApproach.WorkTheFlip);
			if (gate.Prior != null && !gate.HasNewEvidence)
				chance -= Mathf.Min(0.24f, 0.08f * gate.Prior.passCount);
		}
		return Mathf.Clamp(chance, 0.02f, 0.92f);
	}

	private static string PlayerOpeningLine(RolodexApproach approach, RolodexCallContext c, object payload) => approach switch {
		RolodexApproach.PersonalPitch =>
			$"You tell him about \"{c.baseRecord?.title}\" — what it is, who made it, and why you picked up the phone.",
		RolodexApproach.WorkTheFlip =>
			$"\"Turn it over,\" you tell him. \"{c.baseRecord?.bSideTitle}\" is the side that's actually working.",
		RolodexApproach.CommercialPitch =>
			$"\"We're buying time in this market anyway. We'd rather buy it around a record we believe in.\"",
		RolodexApproach.OfferPayola =>
			"You let the sentence trail off in the place where the number goes. He does not fill the silence, so you do.",
		RolodexApproach.RivalPressure =>
			"\"I'll be straight with you — you're not the only station in this town I've called about it.\"",
		RolodexApproach.AskForFavor =>
			"\"You said you owed me one. I'm calling it.\"",
		RolodexApproach.PlayTheAcetate =>
			$"\"I've got one disc of \"{c.baseRecord?.title}\" and no pressing yet. Give me two minutes of your ear.\" You hold the phone up to the machine.",
		RolodexApproach.AskForIntroduction =>
			"\"Who else in this market should I know? Somebody who'd actually take the call.\"",
		RolodexApproach.IntroduceLabel or RolodexApproach.AskWhatsMoving or RolodexApproach.ArrangeListen or RolodexApproach.AskWhoStocksIt or RolodexApproach.AskAboutDance => CourtesyOpeningLine(approach),
		_ => "",
	};

	// ========================================================================================
	// BEAT 6: answering him
	// ========================================================================================

	/// <summary>
	/// The counters on the table, given the objection he raised, your instincts, and what is TRUE. The
	/// gate is deliberately two-part: an instinct score decides whether you would think of the answer,
	/// and a fact decides whether the answer is real. Where the instinct is there but the fact is not,
	/// the option is still offered -- flagged as a bluff, and he can call it.
	/// </summary>
	public List<CallOption> CounterOptions(RolodexCall call) {
		RolodexCallContext c = call.ctx;
		ExecutiveInstinctProfile inst = c.instincts;
		var opts = new List<CallOption>();

		void Offer(CallCounter counter, ExecutiveVoice voice, string label, string sub, bool bluff = false) =>
			opts.Add(new CallOption {
				label = label, subLabel = sub, voice = voice,
				counter = counter, isBluff = bluff, minutes = CounterMinutes,
			});

		switch (call.objection) {
			case Objection.NotServiced: {
				// Directive §3.3: OfferToBringIt only when you could actually drive there -- a soft
				// appointment for a Wait for Him visit, not a promise you can't keep. FixerSweeten and
				// SuitUnderwrite stay on the table (money always talks) but stay exactly as weak as they
				// are everywhere else -- paying a man who has never heard the record is the 1960 mistake.
				MarketCity here = CurrentCity;
				MarketCity there = c.station != null ? DistanceModel.GetCityByName(c.station.cityName) : null;
				bool reachable = here != null && there != null
					&& (here.cityId == there.cityId || CanReach(here, there));
				if (reachable)
					Offer(CallCounter.OfferToBringIt, ExecutiveVoice.None,
						"\"Let me bring you one myself.\"",
						"He'll expect you at the station -- standing him up costs you.");
				if (inst.TheFixer >= 3)
					Offer(CallCounter.FixerSweeten, ExecutiveVoice.Fixer,
						"\"There's something in it for you either way.\"",
						"He still hasn't heard the record. This is exactly the mistake it sounds like.");
				if (inst.TheSuit >= 3 && c.labelCash >= AdBuyCost(AdBuyTier.Small))
					Offer(CallCounter.SuitUnderwrite, ExecutiveVoice.Suit,
						$"\"Then we'll buy the time and worry about the record later.\" (${AdBuyCost(AdBuyTier.Small):N0})",
						"Buying blind. It works exactly as often as that deserves to.");
				break;
			}

			case Objection.ProductionRough:
				if (inst.TheEar >= 3 && c.recordHook > 0.55f)
					Offer(CallCounter.EarChorus, ExecutiveVoice.Ear,
						"\"The drums are rough. The chorus isn't. Listen to the chorus.\"",
						"True: the hook is genuinely strong under the noise.");
				if (inst.TheEar >= 4)
					Offer(CallCounter.EarConcede, ExecutiveVoice.Ear,
						"\"You're right. It's a cheap record. That's what it's supposed to sound like.\"",
						"Concede the point and reframe it. Costs you nothing but pride.");
				if (inst.TheEar >= 3 && c.recordHook <= 0.55f)
					Offer(CallCounter.EarChorus, ExecutiveVoice.Ear,
						"\"The drums are rough. The chorus isn't.\"",
						"There is no chorus to point at. He has ears.", bluff: true);
				break;

			case Objection.NoLocalAudience:
				if (inst.TheStreet >= 3 && c.regionalGenreMomentum > 0.08f)
					Offer(CallCounter.StreetScene, ExecutiveVoice.Street,
						"\"This town wanted soul records last year. Ask your own request line what changed.\"",
						$"True: this region is moving toward this sound right now.");
				else if (inst.TheStreet >= 3)
					Offer(CallCounter.StreetBluff, ExecutiveVoice.Street,
						"\"The city's turning. You just can't hear it from inside the building.\"",
						"It is not turning. He knows this market.", bluff: true);
				if (inst.TheSuit >= 3)
					Offer(CallCounter.SuitLateNight, ExecutiveVoice.Suit,
						"\"Then don't put it in daytime. Give me the graveyard and let the phones decide.\"",
						"Ask for less. A smaller yes is still a yes.");
				break;

			case Objection.UnknownArtist:
			case Objection.NoSalesSupport:
				if (inst.TheSuit >= 3 && c.unitsTotal > 200)
					Offer(CallCounter.SuitNumbers, ExecutiveVoice.Suit,
						$"\"{c.unitsTotal:N0} copies. That's not a rumour, that's a shipping ledger.\"",
						"True: you have real numbers to quote.");
				else if (inst.TheSuit >= 3)
					Offer(CallCounter.SuitNumbers, ExecutiveVoice.Suit,
						"\"The numbers are better than you think.\"",
						$"You have moved {c.unitsTotal:N0} copies. He can look this up.", bluff: true);
				if (inst.TheSuit >= 3 && c.labelCash >= AdBuyCost(AdBuyTier.Small))
					Offer(CallCounter.SuitUnderwrite, ExecutiveVoice.Suit,
						$"\"Then let me take the risk off you. We'll buy the time.\" (${AdBuyCost(AdBuyTier.Small):N0})",
						"Put your own money behind it so he does not have to defend it alone.");
				if (inst.TheStreet >= 3 && c.regionalGenreMomentum > 0.08f)
					Offer(CallCounter.StreetScene, ExecutiveVoice.Street,
						"\"Nobody had heard of them here last month either. Look at what the sound is doing.\"",
						"True: the genre is climbing in this region.");
				break;

			case Objection.ManagerHeat:
				if (inst.TheSuit >= 3)
					Offer(CallCounter.SuitLateNight, ExecutiveVoice.Suit,
						"\"Nobody upstairs is listening at midnight. Neither am I. Put it there.\"",
						"Ask for the slot he can give without asking permission.");
				if (inst.TheSuit >= 4 && c.labelCash >= AdBuyCost(AdBuyTier.Small))
					Offer(CallCounter.SuitUnderwrite, ExecutiveVoice.Suit,
						$"\"Then it's an advertiser's record, not yours.\" (${AdBuyCost(AdBuyTier.Small):N0})",
						"Buy him the paperwork he needs. Cash, not a bribe.");
				if (inst.TheFixer >= 4 && c.djSuspicion < 0.5f)
					Offer(CallCounter.FixerSweeten, ExecutiveVoice.Fixer,
						"\"Everybody upstairs has a price too. What's his?\"",
						"Dangerous. He is under watch and you are asking him to look sideways.");
				break;

			case Objection.WhatsInItForMe:
				if (inst.TheFixer >= 3)
					Offer(CallCounter.FixerSweeten, ExecutiveVoice.Fixer,
						"\"Enough that saying yes feels like a decision, not a habit.\"",
						"Name a real number. He has been waiting for you to.");
				if (inst.TheEar >= 4 && c.djEgo > 0.5f)
					Offer(CallCounter.EarConcede, ExecutiveVoice.Ear,
						"\"You get to be the man who played it first. That's the whole offer.\"",
						"Ego, not money. Cheaper, and he will remember it longer.");
				if (inst.TheSuit >= 3)
					Offer(CallCounter.SuitNumbers, ExecutiveVoice.Suit,
						"\"A hit out of your station is worth more to you than to me.\"",
						"Argue his interest, not yours.");
				break;

			case Objection.FormatShutOut:
				if (inst.TheSuit >= 3)
					Offer(CallCounter.SuitLateNight, ExecutiveVoice.Suit,
						"\"Then not the format. One spin, off the sheet, after midnight.\"",
						"Even this barely moves a wall. Format is the one thing talk does not fix.");
				break;

			case Objection.YouBurnedMeBefore:
				if (c.theyOweYou)
					Offer(CallCounter.CallInFavor, ExecutiveVoice.None,
						"\"And the time before that I was right. You said so yourself.\"",
						"Spends the favour he owes you to buy back your word.");
				if (inst.TheEar >= 4)
					Offer(CallCounter.EarConcede, ExecutiveVoice.Ear,
						"\"I was wrong about that one. I'm not wrong about this one.\"",
						"No defence, just the admission. Sometimes it works.");
				break;

			case Objection.PlaylistFull:
				if (inst.TheSuit >= 3)
					Offer(CallCounter.SuitLateNight, ExecutiveVoice.Suit,
						"\"I don't want a slot. I want the overnight, where nothing's spoken for.\"",
						"Ask for the hours nobody is fighting over.");
				if (inst.TheStreet >= 3)
					Offer(CallCounter.StreetRival, ExecutiveVoice.Street,
						"\"Then it goes across town and you hear it on their air in three weeks.\"",
						c.regionalGenreMomentum > 0.08f
							? "Plausible: the sound is moving here."
							: "Nothing behind it. He may well shrug.",
						bluff: c.regionalGenreMomentum <= 0.08f);
				break;
		}

		// Directive §6.1: a live trade pick is leverage on ANY call, not just one objection -- "Cash
		// Box picked it" answers a manager's doubt as well as it answers a format question. Never
		// offered against NotServiced: press coverage isn't a physical copy in his hands (invariant 2).
		if (c.hasTradePick && call.objection != Objection.NotServiced && inst.TheSuit >= 2)
			Offer(CallCounter.CiteTradePress, ExecutiveVoice.Suit, $"\"{c.tradePickLabel}\"",
				"The trades already said so. Let him check.");

		// Directive §10: "It's number four on the WAMO survey" -- the single most valuable counter in
		// the game because it converts a win in one city into a win in another. Offered whenever the
		// instinct is there, grounded when there's a real out-of-region spin or breakout to cite, an
		// explicit bluff (he can check) when there isn't. Excluded from NotServiced for the same reason
		// CiteTradePress is: a survey position elsewhere isn't a physical copy in HIS hands.
		if (call.objection != Objection.NotServiced && inst.TheSuit >= 2)
			Offer(CallCounter.SuitSurvey, ExecutiveVoice.Suit,
				c.hasOutOfRegionProof ? $"\"{c.outOfRegionProofLabel}\"" : "\"It's already moving two towns over. You'll hear about it either way.\"",
				c.hasOutOfRegionProof ? "True, and he can check it himself." : "There's nothing behind that yet. He has a phone too.",
				bluff: !c.hasOutOfRegionProof);

		if (call.pendingApproach == RolodexApproach.OfferPayola && call.objection != Objection.NotServiced &&
			ConvictionSceneArgument(PayOohLaId, "Ask whether one quiet arrangement is worth a second look.") is { } payolaArgument)
			Offer(CallCounter.FixerPayOohLa, ExecutiveVoice.Fixer, "\"You know what one good week is worth.\"",
				payolaArgument, bluff: FindConviction(PayOohLaId).Verdict == ConvictionVerdict.Unproven);
		if (call.pendingApproach == RolodexApproach.PersonalPitch && call.objection != Objection.NotServiced) {
			if (IsDramaticTeenBallad(c.baseRecord) && ConvictionSceneArgument(BloodGroovesId, "Make the case for the big ending.") is { } blood)
				Offer(CallCounter.SuitBloodGrooves, ExecutiveVoice.Suit, "\"Wait until you hear what she does with the last chorus.\"",
					blood, bluff: FindConviction(BloodGroovesId).Verdict == ConvictionVerdict.Unproven);
			if (IsNoveltyDanceSingle(c.baseRecord) && ModestDanceAct(ArtistManager.Instance?.GetArtist(c.baseRecord.artistId)) &&
				ConvictionSceneArgument(TwoStepsId, "Make the case for trying it once on the dance show.") is { } dance)
				Offer(CallCounter.FixerTwoSteps, ExecutiveVoice.Fixer, "\"Play it once and see if the floor learns the steps.\"",
					dance, bluff: FindConviction(TwoStepsId).Verdict == ConvictionVerdict.Unproven);
		}

		// NotServiced gets its own copy for PressIt: "say it louder" reads as a persuasion tactic, but
		// what it actually means here is a bare promise to send a copy -- Resolve() still fails the call
		// either way (directive §3.3), which is the honest thing to tell the player up front.
		opts.Add(call.objection == Objection.NotServiced
			? new CallOption {
				label = "\"I'll get you a copy.\"",
				subLabel = "A promise and nothing else. He won't spin it until it's actually in his hands.",
				counter = CallCounter.PressIt, minutes = CounterMinutes,
			}
			: new CallOption {
				label = "Press the point", subLabel = "Say it again, louder. It sometimes works.",
				counter = CallCounter.PressIt, minutes = CounterMinutes,
			});
		opts.Add(new CallOption {
			label = "Let it go", subLabel = "Drop the ask. Nothing gained, nothing burned.",
			counter = CallCounter.BackOff,
		});
		return opts;
	}

	/// <summary>Play a counter and resolve. A grounded answer to the objection he actually raised is
	/// worth roughly double pressing the point; a bluff he catches costs you the roll and some trust.</summary>
	public void PlayCounter(RolodexCall call, CallCounter counter, out string message) {
		message = "";
		RolodexCallContext c = call.ctx;
		if (call != ActiveCall || call.stage != CallStage.Pushback) { message = "Not at that point in the call."; return; }
		CallOption played = CounterOptions(call).FirstOrDefault(o => o.counter == counter);
		if (played?.enabled != true || c.station.leadDjId != call.entry.djId) {
			message = "That argument is unavailable.";
			return;
		}

		if (counter == CallCounter.BackOff) {
			call.Say(RolodexSceneBeat.ActiveCheckPrompt, "You let it drop. Some other day, maybe.", isPlayer: true);
			call.pendingApproach = RolodexApproach.HangUp;
			call.stage = CallStage.Open;
			call.objection = Objection.None;
			call.chanceModifier = 0f;
			Changed?.Invoke();
			return;
		}

		int extra = counter == CallCounter.PressIt ? 0 : CounterMinutes;
		if (counter == CallCounter.FixerSweeten && Label.cashReserves < PayolaCost(PayolaTier.Small) ||
			counter == CallCounter.SuitUnderwrite && Label.cashReserves < AdBuyCost(AdBuyTier.Small)) {
			message = "You can't cover that offer."; return;
		}
		RolodexApproach effective = counter == CallCounter.FixerSweeten ? RolodexApproach.OfferPayola
			: counter == CallCounter.SuitUnderwrite ? RolodexApproach.CommercialPitch
			: call.pendingApproach;
		if (!CanSpendRadioTime(call, AskMinutes(effective) + extra)) {
			message = "Not enough time or no free line. Let it go.";
			return;
		}

		if (played != null) call.Say(RolodexSceneBeat.ActiveCheckPrompt, played.label, isPlayer: true);
		call.counterUsed = true;

		// A bluff is a second roll before the first one. He catches it on taste, on knowing his own
		// market, or on simply having been in this business longer than you.
		if (played?.isBluff == true) {
			float catchChance = Mathf.Clamp(
				0.30f + c.djTaste * 0.35f
					+ (c.dj != null && c.dj.archetype == DJArchetype.Regional ? 0.20f : 0f)
					- c.instincts.TheStreet * 0.05f
					- c.rapport * 0.25f,
				0.10f, 0.90f);
			if (GameRandom.Randf() < catchChance) {
				if (extra > 0) SpendRadioTime(call, extra, extra);
				call.Say(RolodexSceneBeat.Pushback,
					"There is a silence with the shape of a man checking something. \"No,\" he says. \"That isn't true, is it.\"",
					speaker: call.entry.displayName);
				ApplyRapport(call.entry, -0.05f, floorAtZero: true);
				call.entry.log.Insert(0, $"{Today()} — Tried it on and got caught. He does not like being handled.");
				call.lastSucceeded = false;
				call.stage = CallStage.Resolved;
				call.Say(RolodexSceneBeat.Failure, "\"Send me the record if you want. Don't send me the story.\"",
					speaker: call.entry.displayName);
				CommitBeat(call, RolodexSceneBeat.RelationshipAftermath);
				RecordEpisode(call, new CallOutcome(
					CallOutcomeKind.BluffCaught, call.pendingApproach, call.objection, call.fallbackObjection,
					counter, WasBluff: true, BluffCaught: true, RecordId: c.baseRecord?.recordId,
					IsFlip: call.pendingApproach == RolodexApproach.WorkTheFlip,
					Reason: "caught_bluff"));
				message = "He caught it.";
				TrimLog(call.entry);
				Changed?.Invoke();
				return;
			}
			call.chanceModifier += 0.10f;   // it landed, but a bluff never buys what the truth buys
		} else {
			call.chanceModifier += CounterWeight(counter, c);
		}

		// FixerSweeten converts the approach into an actual payola arrangement -- the sentence had a
		// number in it, so the ledger has to hear about it.
		if (counter == CallCounter.FixerSweeten && call.pendingApproach != RolodexApproach.OfferPayola) {
			call.pendingApproach = RolodexApproach.OfferPayola;
			call.pendingPayload = PayolaTier.Small;
		}
		if (counter == CallCounter.SuitUnderwrite && call.pendingApproach != RolodexApproach.CommercialPitch) {
			call.pendingApproach = RolodexApproach.CommercialPitch;
			call.pendingPayload = AdBuyTier.Small;
		}
		if (counter == CallCounter.CallInFavor) call.entry.theyOweThem = false;
		if (counter == CallCounter.CiteTradePress)
			call.entry.log.Insert(0, $"{Today()} — Cited the trade pick on \"{c.baseRecord?.title}\" at him.");
		if (counter == CallCounter.SuitSurvey)
			call.entry.log.Insert(0, $"{Today()} — Told him \"{c.baseRecord?.title}\" was moving elsewhere on the survey.");

		// Directive §3.3: a promise, not a sale -- writes a soft appointment for a Wait for Him visit
		// at his station, but the record still hasn't been heard, so Resolve() below still fails this
		// call. Standing him up (letting it expire unfulfilled) costs a little rapport.
		if (counter == CallCounter.OfferToBringIt && c.baseRecord != null) {
			call.entry.appointmentRecordId = c.baseRecord.recordId;
			call.entry.appointmentExpiresWeek = c.week + AppointmentExpiryWeeks;
			call.entry.log.Insert(0, $"{Today()} — Promised to bring \"{c.baseRecord.title}\" in yourself. He's expecting you.");
		}

		Resolve(call, out message, extra, counter, played?.isBluff == true);
	}

	/// <summary>How much a truthful counter is worth. The ones that answer the objection with a real
	/// fact are worth the most; asking for a smaller yes is worth a lot because it is a smaller ask.</summary>
	private static float CounterWeight(CallCounter counter, RolodexCallContext c) => counter switch {
		CallCounter.PressIt        => 0.05f,
		CallCounter.EarChorus      => 0.20f + (c.recordHook - 0.55f) * 0.30f,
		CallCounter.EarConcede     => 0.14f + c.djEgo * 0.12f,
		CallCounter.StreetScene    => 0.18f + Mathf.Max(0f, c.regionalGenreMomentum) * 0.80f,
		CallCounter.StreetRival    => 0.12f,
		CallCounter.SuitNumbers    => 0.16f + Mathf.Min(0.14f, c.unitsTotal / 4000f),
		CallCounter.SuitLateNight  => 0.26f,   // a smaller ask is a much easier yes
		CallCounter.SuitUnderwrite => 0.22f,
		CallCounter.FixerSweeten   => 0.24f * (1f - c.djSuspicion),
		CallCounter.FixerPayOohLa  => 0.20f,
		CallCounter.SuitBloodGrooves or CallCounter.FixerTwoSteps => 0.20f,
		CallCounter.CallInFavor    => 0.40f,
		CallCounter.CiteTradePress => c.tradePickWeight,
		CallCounter.SuitSurvey     => c.outOfRegionProofWeight,
		_ => 0f,
	};

	// ========================================================================================
	// BEATS 7-9: outcome, consequence, hook
	// ========================================================================================

	/// <summary>Roll it, apply the real effect, and play the closing beats.</summary>
	private static int AskMinutes(RolodexApproach approach) => approach switch {
		RolodexApproach.PersonalPitch or RolodexApproach.WorkTheFlip => PersonalPitchMaxMinutes,
		RolodexApproach.AskForFavor => AskAFavorMaxMinutes,
		RolodexApproach.AskForIntroduction => IntroductionMinutes,
		RolodexApproach.IntroduceLabel or RolodexApproach.AskWhatsMoving or RolodexApproach.ArrangeListen or RolodexApproach.AskWhoStocksIt or RolodexApproach.AskAboutDance => CourtesyCallMinutes,
		_ => BusinessMinutes
	};

	private void Resolve(RolodexCall call, out string message, int extraMinutes = 0,
			CallCounter counter = CallCounter.None, bool wasBluff = false) {
		RolodexCallContext c = call.ctx;
		RolodexEntry entry = call.entry;
		message = "";

		int minutes = AskMinutes(call.pendingApproach) + extraMinutes;
		if (!SpendRadioTime(call, minutes, minutes)) {
			message = "You couldn't finish the call.";
			return;
		}

		// Invariant 2 (directive §2): nothing gets played that nobody has been sent. Whatever counter
		// was played, a jock who has never been serviced with this record cannot add it -- the roll
		// never even happens.
		bool success = call.objection != Objection.NotServiced
			&& (call.pendingApproach is RolodexApproach.AskForFavor or RolodexApproach.AskForIntroduction or RolodexApproach.PlayTheAcetate or RolodexApproach.IntroduceLabel or RolodexApproach.AskWhatsMoving or RolodexApproach.ArrangeListen or RolodexApproach.AskWhoStocksIt or RolodexApproach.AskAboutDance
				|| GameRandom.Randf() < call.EffectiveChance);
		call.lastSucceeded = success;
		call.stage = CallStage.Resolved;

		CallOutcome outcome = call.pendingApproach switch {
			RolodexApproach.PersonalPitch      => ResolvePitch(call, success, counter, wasBluff, out message),
			RolodexApproach.WorkTheFlip        => ResolveWorkTheFlip(call, success, counter, wasBluff, out message),
			RolodexApproach.CommercialPitch    => ResolveAdBuy(call, success, counter, wasBluff, out message),
			RolodexApproach.OfferPayola        => ResolvePayola(call, success, counter, wasBluff, out message),
			RolodexApproach.RivalPressure      => ResolveRivalPressure(call, success, counter, wasBluff, out message),
			RolodexApproach.AskForFavor        => ResolveFavor(call, counter, wasBluff, out message),
			RolodexApproach.AskForIntroduction => ResolveIntroduction(call, counter, wasBluff, out message),
			RolodexApproach.PlayTheAcetate     => ResolveAcetatePlay(call, counter, wasBluff, out message),
			RolodexApproach.IntroduceLabel or RolodexApproach.AskWhatsMoving or RolodexApproach.ArrangeListen or RolodexApproach.AskWhoStocksIt or RolodexApproach.AskAboutDance =>
				ResolveCourtesyOutcome(call, out message),
			_ => new CallOutcome(CallOutcomeKind.None, call.pendingApproach, call.objection, call.fallbackObjection, counter, wasBluff, RecordId: c.baseRecord?.recordId)
		};

		if (call.objection == Objection.NotServiced && outcome.Kind is CallOutcomeKind.PitchPassed or CallOutcomeKind.FlipPassed or CallOutcomeKind.RivalPassed)
			outcome = outcome with { Kind = CallOutcomeKind.NotServiced, Reason = "not_serviced" };

		RecordEpisode(call, outcome);
		CommitBeat(call, RolodexSceneBeat.RelationshipAftermath);
		string exitKey = $"{Label?.labelId}|{entry?.djId}|{SceneDay}|{OfficeNow}|{call.askOrdinal}|exit";
		if (success && call.pendingApproach is RolodexApproach.PersonalPitch or RolodexApproach.WorkTheFlip && Phrase.Unit(exitKey) < 0.5)
			CommitBeat(call, RolodexSceneBeat.Exit);

		TrimLog(entry);
		Changed?.Invoke();
	}

	private CallOutcome ResolveCourtesyOutcome(RolodexCall call, out string message) {
		ResolveCourtesy(call, out message);
		return new CallOutcome(CallOutcomeKind.CourtesyDone, call.pendingApproach, RecordId: call.ctx?.baseRecord?.recordId);
	}

	private CallOutcome ResolvePitch(RolodexCall call, bool success, CallCounter counter, bool wasBluff, out string message) {
		RolodexCallContext c = call.ctx;
		RolodexEntry entry = call.entry;
		var chart = ChartManager.Instance;
		long? unitsCited = counter == CallCounter.SuitNumbers && !wasBluff ? c.unitsTotal : null;
		WorkConvictionRegion(c.station.regionId);
		CreditTrunkWork(c.station.regionId, $"pitching “{c.baseRecord.title}” at {c.station.callsign}");
		CreditRepertoirePitch(c.baseRecord, c.station.callsign);
		if (c.station.format == StationFormat.Top40 && YouthGenre(c.baseRecord.primaryGenre))
			CreditConvictionWork(AllowanceId, 3, $"pitching “{c.baseRecord.title}” to {c.station.callsign}");
		if (c.station.format == StationFormat.Top40)
			CreditConvictionWork(ThreeMinutesId, 3, $"pitching “{c.baseRecord.title}” to {c.station.callsign}");

		if (!success) {
			RecordDjPass(entry, c, flip: false);
			if (CommitBeat(call, RolodexSceneBeat.Failure, outcome: FragmentOutcome.PitchPassed, speaker: entry.displayName) == null)
				call.Say(RolodexSceneBeat.Failure, "\"No.\"", speaker: entry.displayName);
			entry.log.Insert(0, $"{Today()} — Pitched \"{c.baseRecord.title}\". He passed.");
			Note($"Pitched \"{c.baseRecord.title}\" to {entry.displayName} ({c.station.callsign}) -- no sale.");
			message = "He passed.";
			return new CallOutcome(call.objection == Objection.NotServiced ? CallOutcomeKind.NotServiced : CallOutcomeKind.PitchPassed,
				RolodexApproach.PersonalPitch, call.objection, call.fallbackObjection, counter, wasBluff,
				RecordId: c.baseRecord.recordId, UnitsCited: unitsCited);
		}
		ClearDjPass(entry, c.baseRecord.recordId, flip: false);

		// A won pitch buys RAPPORT (label-wide, slow, helps everything you ever release here) and
		// ADVOCACY (this record, this station, expiring). What it does with the advocacy depends
		// entirely on whether this man is allowed to decide anything.
		float gain = 0.09f * Mathf.Lerp(0.4f, 1f, c.recordQuality);
		float rapportAfter = ApplyRapport(entry, gain * DaytimePopConvictionRapport(c));
		entry.MaybePromoteState(rapportAfter);

		float boost = PitchAdvocacyBase + c.djInfluence * PitchAdvocacyInfluenceBonus
			+ (call.counterUsed ? 0.04f : 0f);
		boost += BloodPitchLift(c.baseRecord);
		if (FindConviction(TwoStepsId)?.IsHeld == true)
			boost *= DancePromotionScale(c.baseRecord, ArtistManager.Instance?.GetArtist(c.baseRecord.artistId));
		string extraAftermath = null;
		if (c.station.format == StationFormat.Top40 && CompactConvictionSingle(c.baseRecord)) {
			boost += EarCounterStrength(ThreeMinutesId);
			extraAftermath = EarCounterArgument(ThreeMinutesId, "The Ear makes the case for a short, hook-led side at the next playlist meeting.");
		}
		int week = chart?.GetCurrentChartWeek() ?? 0;

		// A pitch stakes your word. It settles against the record's ACTUAL sales in a month.
		var stakedMemory = new RolodexEntry.PendingRecordMemory {
			recordId = c.baseRecord.recordId, recordTitle = c.baseRecord.title,
			evalWeek = week + RecordMemoryEvalWeeks,
			unitsAtPitch = c.record.totalUnitsSold,
		};
		entry.pendingMemories.Add(stakedMemory);

		// THE SPLIT. djAutonomy is the sim's own measure of how much this jock's opinion counts at his
		// own station -- it is what scales the taste term in the candidacy meeting, and the Boss Radio
		// conversion drives it to 0.1. So it is exactly the right gate: before Boss, a personality jock
		// does not "take it to a meeting", he cues it up. After Boss, the sheet decides and he does not.
		bool decidesHimself = c.stationAutonomy >= DirectSpinAutonomy;

		if (decidesHimself) {
			bool added = chart?.PlayerSpinNow(entry.stationId, c.baseRecord.recordId) ?? false;
			bool honestNumbers = counter == CallCounter.SuitNumbers && !wasBluff;
			var seed = added ? RadioExchangeCatalog.SelectAfterResult(
				BuildExchangeSnapshot(call, addedToRotation: true, honestSuitNumbers: honestNumbers)) : null;
			if (seed != null) {
				CommitExchange(call, seed);
				if (!string.IsNullOrEmpty(seed.Remember)) {
					stakedMemory.motifId = seed.Remember;
					call.activeMotifId = seed.Remember;
				}
			} else {
				FragmentOutcome fragOutcome = added ? FragmentOutcome.DirectSpinAdded : FragmentOutcome.DirectSpinAlreadyOn;
				if (CommitBeat(call, RolodexSceneBeat.Success, outcome: fragOutcome, speaker: entry.displayName) == null)
					call.Say(RolodexSceneBeat.Success, "\"All right.\"", speaker: entry.displayName);
			}
			if (extraAftermath != null) call.Say(RolodexSceneBeat.RelationshipAftermath, extraAftermath);
			// Shorter advocacy behind it: he has already done the thing, this is just him defending it
			// for a couple of weeks when the ordinary meeting comes round.
			chart?.Advocacy.Grant(c.baseRecord.recordId, entry.stationId, Label.labelId, entry.djId,
				boost, week, PitchSpinNowWeeks, AdvocacyMethod.PersonalPitch);
			call.Say(RolodexSceneBeat.RelationshipAftermath, added
				? $"No meeting, no memo. {c.station.callsign} is spinning \"{c.baseRecord.title}\" from " +
				  "tonight, in light rotation. Whether it stays there is between the record and the phones."
				: $"{c.station.callsign} already had it on. He agrees to keep it there a while longer.");
			entry.log.Insert(0, added
				? $"{Today()} — Talked him onto \"{c.baseRecord.title}\". He put it straight on the air."
				: $"{Today()} — Talked him into keeping \"{c.baseRecord.title}\" on the air.");
			Note(added
				? $"{c.station.callsign} is spinning \"{c.baseRecord.title}\" -- {entry.displayName} put it on himself."
				: $"{c.station.callsign} is keeping \"{c.baseRecord.title}\" in rotation.");
			message = added
				? $"{c.station.callsign} is playing it, starting tonight."
				: $"{c.station.callsign} already had it on -- he'll keep it there.";
			return new CallOutcome(added ? CallOutcomeKind.DirectSpinAdded : CallOutcomeKind.DirectSpinAlreadyOn,
				RolodexApproach.PersonalPitch, call.objection, call.fallbackObjection, counter, wasBluff,
				RecordId: c.baseRecord.recordId, AddedToRotation: added, AlreadySpinning: !added,
				AdvocacyWeeks: PitchSpinNowWeeks, UnitsCited: unitsCited);
		}

		if (CommitBeat(call, RolodexSceneBeat.Success, outcome: FragmentOutcome.MeetingOnly, speaker: entry.displayName) == null)
			call.Say(RolodexSceneBeat.Success, "\"I'll take it to the meeting.\"", speaker: entry.displayName);
		if (extraAftermath != null) call.Say(RolodexSceneBeat.RelationshipAftermath, extraAftermath);
		chart?.Advocacy.Grant(c.baseRecord.recordId, entry.stationId, Label.labelId, entry.djId,
			boost, week, PitchAdvocacyWeeks, AdvocacyMethod.PersonalPitch);
		call.Say(RolodexSceneBeat.RelationshipAftermath,
			$"He cannot just play it -- {c.station.callsign} runs off a sheet he does not write. He will argue " +
			$"for \"{c.baseRecord.title}\" at the next {PitchAdvocacyWeeks} playlist meetings. The meeting decides.");
		entry.log.Insert(0, $"{Today()} — Talked him onto \"{c.baseRecord.title}\". He's arguing for it at the next {PitchAdvocacyWeeks} weekly meetings.");
		Note($"{entry.displayName} ({c.station.callsign}) will argue \"{c.baseRecord.title}\" at the playlist meeting.");
		message = $"He'll push it at the meeting -- {c.station.callsign} isn't his to decide.";
		return new CallOutcome(CallOutcomeKind.MeetingAdvocacy,
			RolodexApproach.PersonalPitch, call.objection, call.fallbackObjection, counter, wasBluff,
			RecordId: c.baseRecord.recordId, AdvocacyWeeks: PitchAdvocacyWeeks, UnitsCited: unitsCited);
	}

	private CallOutcome ResolveWorkTheFlip(RolodexCall call, bool success, CallCounter counter, bool wasBluff, out string message) {
		RolodexCallContext c = call.ctx;
		RolodexEntry entry = call.entry;
		var chart = ChartManager.Instance;
		string flipTitle = c.baseRecord.bSideTitle;

		if (!success) {
			RecordDjPass(entry, c, flip: true);
			if (CommitBeat(call, RolodexSceneBeat.Failure, outcome: FragmentOutcome.FlipPassed, speaker: entry.displayName) == null)
				call.Say(RolodexSceneBeat.Failure, "\"No.\"", speaker: entry.displayName);
			entry.log.Insert(0, $"{Today()} — Pitched the flip, \"{flipTitle}\". He passed.");
			Note($"Pitched \"{flipTitle}\" (the flip of \"{c.baseRecord.title}\") to {entry.displayName} ({c.station.callsign}) -- no sale.");
			message = "He passed on the flip.";
			return new CallOutcome(call.objection == Objection.NotServiced ? CallOutcomeKind.NotServiced : CallOutcomeKind.FlipPassed,
				RolodexApproach.WorkTheFlip, call.objection, call.fallbackObjection, counter, wasBluff,
				RecordId: c.baseRecord.recordId, IsFlip: true);
		}
		ClearDjPass(entry, c.baseRecord.recordId, flip: true);

		if (CommitBeat(call, RolodexSceneBeat.Success, outcome: FragmentOutcome.FlipAdvocacy, speaker: entry.displayName) == null)
			call.Say(RolodexSceneBeat.Success, "\"All right, I'll hear the other side.\"", speaker: entry.displayName);

		float gain = 0.06f * Mathf.Lerp(0.4f, 1f, c.bSideQuality);
		float rapportAfter = ApplyRapport(entry, gain * DaytimePopConvictionRapport(c));
		entry.MaybePromoteState(rapportAfter);

		float boost = PitchAdvocacyBase + c.djInfluence * PitchAdvocacyInfluenceBonus
			+ (call.counterUsed ? 0.04f : 0f);
		int week = chart?.GetCurrentChartWeek() ?? 0;
		chart?.Advocacy.Grant(FlipAdvocacyKey(c.baseRecord.recordId), entry.stationId, Label.labelId, entry.djId,
			boost, week, PitchAdvocacyWeeks, AdvocacyMethod.PersonalPitch);

		call.Say(RolodexSceneBeat.RelationshipAftermath,
			$"He'll give \"{flipTitle}\" a real listen next time it's on the desk -- that is the whole ask, and it is not nothing.");
		entry.log.Insert(0, $"{Today()} — Talked him into listening for the flip, \"{flipTitle}\".");
		Note($"{entry.displayName} ({c.station.callsign}) is listening for the flip on \"{c.baseRecord.title}\" -- \"{flipTitle}\".");
		message = "He's open to turning it over, if it comes up.";
		return new CallOutcome(CallOutcomeKind.FlipAdvocacy,
			RolodexApproach.WorkTheFlip, call.objection, call.fallbackObjection, counter, wasBluff,
			RecordId: c.baseRecord.recordId, IsFlip: true, AdvocacyWeeks: PitchAdvocacyWeeks);
	}

	private CallOutcome ResolveAdBuy(RolodexCall call, bool success, CallCounter counter, bool wasBluff, out string message) {
		RolodexCallContext c = call.ctx;
		RolodexEntry entry = call.entry;
		AdBuyTier tier = call.pendingPayload is AdBuyTier t ? t : AdBuyTier.Small;
		float cost = AdBuyCost(tier);

		if (Label.cashReserves < cost) {
			call.Say(RolodexSceneBeat.Failure,
				"You do the arithmetic while he waits, and the arithmetic says no. You change the subject.");
			message = $"You're ${cost - Label.cashReserves:N0} short of a ${cost:N0} buy.";
			return new CallOutcome(CallOutcomeKind.AdBuyNoCash, RolodexApproach.CommercialPitch, call.objection, call.fallbackObjection, counter, wasBluff, RecordId: c.baseRecord.recordId, Reason: "no_cash");
		}
		if (!success) {
			call.Say(RolodexSceneBeat.Failure,
				"\"We're sold out on that daypart. Talk to the sales manager, he'll tell you the same thing slower.\"",
				speaker: entry.displayName);
			entry.log.Insert(0, $"{Today()} — Tried to buy time around \"{c.baseRecord.title}\". No inventory.");
			message = "No airtime to sell you this week.";
			return new CallOutcome(CallOutcomeKind.AdBuySoldOut, RolodexApproach.CommercialPitch, call.objection, call.fallbackObjection, counter, wasBluff, RecordId: c.baseRecord.recordId, Reason: "sold_out");
		}

		Label.cashReserves -= cost;
		Label.monthlyExpenses += cost;

		float gain = AdBuyRapportGain(tier);
		float after = ApplyRapport(entry, gain);
		entry.MaybePromoteState(after);

		var chart = ChartManager.Instance;
		chart?.Advocacy.Grant(c.baseRecord.recordId, entry.stationId, Label.labelId, entry.djId,
			AdBuyAdvocacy(tier), chart.GetCurrentChartWeek(), AdBuyWeeks(tier), AdvocacyMethod.AdvertisingBuy);
		BookConvictionSingleCost(c.baseRecord.recordId, cost);

		call.Say(RolodexSceneBeat.Success,
			"\"Fine. I'll have traffic cut the spots. It's an advertiser's record now — that's a different conversation upstairs.\"",
			speaker: entry.displayName);
		call.Say(RolodexSceneBeat.RelationshipAftermath,
			$"Bought and paid for: ${cost:N0}. The record gets {AdBuyWeeks(tier)} weeks of a warmer hearing at {c.station.callsign}. " +
			"It does not get played because you paid — it gets considered.");
		entry.log.Insert(0, $"{Today()} — Bought a {AdBuyTierName(tier)} around \"{c.baseRecord.title}\" (${cost:N0}).");
		Note($"Bought {AdBuyTierName(tier)} promo time at {c.station.callsign} for \"{c.baseRecord.title}\" -- ${cost:N0}.");
		message = $"Spot's booked at {c.station.callsign}.";
		return new CallOutcome(CallOutcomeKind.AdBuyBooked, RolodexApproach.CommercialPitch, call.objection, call.fallbackObjection, counter, wasBluff, RecordId: c.baseRecord.recordId, AdvocacyWeeks: AdBuyWeeks(tier), CashSpent: cost);
	}

	private CallOutcome ResolvePayola(RolodexCall call, bool success, CallCounter counter, bool wasBluff, out string message) {
		RolodexCallContext c = call.ctx;
		RolodexEntry entry = call.entry;
		PayolaTier tier = call.pendingPayload is PayolaTier t ? t : PayolaTier.Small;
		float budget = PayolaCost(tier);

		if (Label.cashReserves < budget) {
			call.Say(RolodexSceneBeat.Failure, "The number you were about to say is a number you do not have.");
			message = $"You're ${budget - Label.cashReserves:N0} short of a ${budget:N0} envelope.";
			return new CallOutcome(CallOutcomeKind.PayolaNoCash, RolodexApproach.OfferPayola, call.objection, call.fallbackObjection, counter, wasBluff, RecordId: c.baseRecord.recordId, Reason: "no_cash");
		}
		CreditConvictionWork(PayOohLaId, 3, $"working a cash pitch at {c.station.callsign}");
		if (!success) {
			call.Say(RolodexSceneBeat.Failure,
				c.djSuspicion > 0.5f
					? "\"Don't.\" One syllable, and all the warmth gone out of the line. \"Not this month. Not from you.\""
					: "\"I'm going to pretend the connection dropped for a second there.\"",
				speaker: entry.displayName);
			ApplyRapport(entry, -0.04f, floorAtZero: true);
			entry.log.Insert(0, $"{Today()} — Offered him money. He didn't take it, and he remembers being asked.");
			message = "He didn't take it.";
			return new CallOutcome(CallOutcomeKind.PayolaRefused, RolodexApproach.OfferPayola, call.objection, call.fallbackObjection, counter, wasBluff, RecordId: c.baseRecord.recordId, Reason: "refused");
		}

		if (ChartManager.Instance?.PlacePayolaCash(c.baseRecord.recordId, Label.labelId, entry.stationId, budget) == null) {
			message = "The station couldn't take the arrangement.";
			return new CallOutcome(CallOutcomeKind.PayolaUnavailable, RolodexApproach.OfferPayola, call.objection, call.fallbackObjection, counter, wasBluff, RecordId: c.baseRecord.recordId, Reason: "unavailable");
		}
		MarkPlayerPayolaPlaced();
		Label.cashReserves -= budget;
		Label.monthlyExpenses += budget;
		BookConvictionSingleCost(c.baseRecord.recordId, budget);

		call.Say(RolodexSceneBeat.Success,
			"\"Send it to the station. Not my name on it. Somebody in traffic will know what to do with it.\"",
			speaker: entry.displayName);
		call.Say(RolodexSceneBeat.RelationshipAftermath,
			PayolaConvictionExposure > 1f
				? "The Fixer makes the envelope go further. The ledger leaves a larger trail."
				: "It goes in the ledger the way these things always go in the ledger: quietly, and permanently.");
		entry.log.Insert(0, $"{Today()} — Slipped {entry.displayName} a {PayolaTierName(tier)} for \"{c.baseRecord.title}\" (${budget:N0}).");
		Note($"Payola: {PayolaTierName(tier)} (${budget:N0}) to {entry.displayName} ({c.station.callsign}) for \"{c.baseRecord.title}\".");
		message = $"{c.station.callsign} owes your record a spin -- for now.";
		return new CallOutcome(CallOutcomeKind.PayolaPlaced, RolodexApproach.OfferPayola, call.objection, call.fallbackObjection, counter, wasBluff, RecordId: c.baseRecord.recordId, CashSpent: budget);
	}

	private CallOutcome ResolveRivalPressure(RolodexCall call, bool success, CallCounter counter, bool wasBluff, out string message) {
		RolodexCallContext c = call.ctx;
		RolodexEntry entry = call.entry;
		var chart = ChartManager.Instance;

		if (!success) {
			RecordDjPass(entry, c, flip: false);
			call.Say(RolodexSceneBeat.Failure,
				"\"Good,\" he says. \"Let them have it. Saves me a slot.\"", speaker: entry.displayName);
			entry.log.Insert(0, $"{Today()} — Tried the rival angle on \"{c.baseRecord.title}\". He shrugged.");
			message = "He shrugged it off.";
			return new CallOutcome(CallOutcomeKind.RivalPassed, RolodexApproach.RivalPressure, call.objection, call.fallbackObjection, counter, wasBluff, RecordId: c.baseRecord.recordId);
		}

		// Urgency is short and shallow by design: it buys you a look, not a relationship.
		chart?.Advocacy.Grant(c.baseRecord.recordId, entry.stationId, Label.labelId, entry.djId,
			0.11f, chart.GetCurrentChartWeek(), 2, AdvocacyMethod.RivalPressure);
		call.Say(RolodexSceneBeat.Success,
			"\"Then I'll look at it before they do. That's not a favour, that's arithmetic.\"", speaker: entry.displayName);
		call.Say(RolodexSceneBeat.RelationshipAftermath,
			$"Two weeks of urgency at {c.station.callsign}. Nothing warmer than that — he did it to win, not to help.");
		entry.log.Insert(0, $"{Today()} — Rival angle landed on \"{c.baseRecord.title}\". Two weeks of urgency.");
		message = "He'll look at it, out of spite if nothing else.";
		return new CallOutcome(CallOutcomeKind.RivalUrgency, RolodexApproach.RivalPressure, call.objection, call.fallbackObjection, counter, wasBluff, RecordId: c.baseRecord.recordId, AdvocacyWeeks: 2);
	}

	private CallOutcome ResolveFavor(RolodexCall call, CallCounter counter, bool wasBluff, out string message) {
		RolodexCallContext c = call.ctx;
		RolodexEntry entry = call.entry;
		var chart = ChartManager.Instance;

		entry.theyOweThem = false;
		float after = ApplyRapport(entry, 0.12f);
		entry.MaybePromoteState(after);

		if (c.HasRecord)
			chart?.Advocacy.Grant(c.baseRecord.recordId, entry.stationId, Label.labelId, entry.djId,
				FavorAdvocacy, chart.GetCurrentChartWeek(), FavorAdvocacyWeeks, AdvocacyMethod.FavorCalledIn);

		call.Say(RolodexSceneBeat.Success,
			"A pause. \"Yeah. I did say that.\" Then, flatter: \"Consider it even.\"", speaker: entry.displayName);
		call.Say(RolodexSceneBeat.RelationshipAftermath, c.HasRecord
			? $"He puts real weight behind \"{c.baseRecord.title}\" for {FavorAdvocacyWeeks} weeks. He will not do it twice."
			: "You spent it on nothing in particular. He noticed.");
		entry.log.Insert(0, $"{Today()} — Called in the favour.");
		Note($"Called in a favour with {entry.displayName} ({c.station.callsign}).");
		message = "He came through. Consider it even.";
		return new CallOutcome(CallOutcomeKind.FavorGranted, RolodexApproach.AskForFavor, call.objection, call.fallbackObjection, counter, wasBluff, RecordId: c.baseRecord?.recordId, AdvocacyWeeks: c.HasRecord ? FavorAdvocacyWeeks : 0);
	}

	/// <summary>
	/// The phone-line acetate: he hears the one disc you have and tells you what he thinks of it. His read is his
	/// own ear (hook and production, weighted by his taste for the genre) and whether his format could play it at all.
	/// It buys a little rapport and an honest answer; it does NOT service the station (nothing gets played that
	/// nobody has been sent), so a hand-delivered copy is still the way onto the air.
	/// </summary>
	private CallOutcome ResolveAcetatePlay(RolodexCall call, CallCounter counter, bool wasBluff, out string message) {
		RolodexCallContext c = call.ctx;
		RolodexEntry entry = call.entry;
		entry.acetatesPlayed.Add(c.baseRecord.recordId);

		float verdict = DjListeningScore(c);
		string line; float gain; CallOutcomeKind kind;
		if (c.formatAdmittance < 0.08f) {
			line = "\"It sounds like a record. It isn't a record I can play. Take it to somebody whose format it fits.\"";
			gain = 0.01f; message = "He likes the sound and can't play it."; kind = CallOutcomeKind.AcetateFormatShutOut;
		} else if (verdict >= DjLikesItScore) {
			line = "\"Send me one when the pressing lands. And I mean send, not mention.\"";
			gain = 0.05f; message = "He wants a copy when it's pressed."; kind = CallOutcomeKind.AcetateStrong;
		} else if (verdict >= 0.42f) {
			line = "\"Not bad. Come back when there's a finished 45 and I'll give it a proper go.\"";
			gain = 0.03f; message = "He'll hear it again once it's pressed."; kind = CallOutcomeKind.AcetateFair;
		} else {
			line = "\"I've heard worse. I've heard better more often.\"";
			gain = 0.015f; message = "He listens politely and won't promise anything."; kind = CallOutcomeKind.AcetateWeak;
		}
		float after = ApplyRapport(entry, gain);
		entry.MaybePromoteState(after);
		call.Say(RolodexSceneBeat.Success, line, speaker: entry.displayName);
		call.Say(RolodexSceneBeat.RelationshipAftermath,
			"He heard it and nobody has been sent anything. Hand-deliver the acetate if you want it on a turntable, not just in his ear.");
		entry.log.Insert(0, $"{Today()} — Played him the acetate of \"{c.baseRecord.title}\" down the line. {message}");
		Note($"Played the acetate of \"{c.baseRecord.title}\" to {entry.displayName} ({c.station.callsign}). {message}");
		return new CallOutcome(kind, RolodexApproach.PlayTheAcetate, RecordId: c.baseRecord.recordId);
	}

	private CallOutcome ResolveIntroduction(RolodexCall call, CallCounter counter, bool wasBluff, out string message) {
		RolodexEntry entry = call.entry;
		var chart = ChartManager.Instance;

		var known = new HashSet<string>(rolodex.Select(e => e.stationId), StringComparer.Ordinal);
		var candidates = chart?.ReporterStationsInRegion(Label.homeRegion)
			.Where(s => !known.Contains(s.stationId) && !string.IsNullOrEmpty(s.leadDjId) && chart.GetDeejay(s.leadDjId) != null)
			.ToList() ?? new List<RadioStation>();
		if (candidates.Count == 0) {
			call.Say(RolodexSceneBeat.Failure,
				"\"In this market? You already know everybody worth knowing. Go somewhere else.\"", speaker: entry.displayName);
			message = "Nobody left in this region he can introduce you to.";
			return new CallOutcome(CallOutcomeKind.IntroductionExhausted, RolodexApproach.AskForIntroduction);
		}

		RadioStation target = candidates.OrderByDescending(s => chart.GetDeejay(s.leadDjId)?.influence ?? 0f).First();
		Deejay targetDj = chart.GetDeejay(target.leadDjId);
		string targetName = SynthesizeDJName(targetDj, target);

		var introduced = new RolodexEntry {
			djId = targetDj.djId, stationId = target.stationId,
			state = DiscoveryState.Introduced, displayName = targetName,
			portraitKey = targetDj.archetype.ToString(), shiftKnown = true,
			deliveryId = RolodexDelivery.AssignFor(targetDj),
		};
		introduced.log.Add($"{Today()} — Introduced by {entry.displayName}: {targetName}, {target.callsign} ({target.format}, {target.cityName}).");
		rolodex.Add(introduced);
		NoteWintersOnNewCard(introduced);

		call.Say(RolodexSceneBeat.Success,
			$"\"Call {targetName} at {target.callsign}. Tell him I gave you the number. Don't tell him more than that.\"",
			speaker: entry.displayName);
		call.Say(RolodexSceneBeat.RelationshipAftermath,
			$"{RolodexShifts.WindowAdvice(RolodexShifts.ShiftOf(targetDj))}");
		entry.log.Insert(0, $"{Today()} — Put you on to {targetName} at {target.callsign}.");
		Note($"{entry.displayName} introduced you to {targetName} at {target.callsign}.");
		message = $"You're in with {targetName} at {target.callsign}.";
		return new CallOutcome(CallOutcomeKind.IntroductionGranted, RolodexApproach.AskForIntroduction);
	}

	/// <summary>Continue an open call with another approach, or leave.</summary>
	public bool CanContinueCall(RolodexCall call) => call != null && call == ActiveCall && !call.secondAsk &&
		call.stage == CallStage.Resolved && call.lastSucceeded && call.entry.state >= DiscoveryState.Known &&
		call.pendingApproach is RolodexApproach.IntroduceLabel or RolodexApproach.AskWhatsMoving or RolodexApproach.ArrangeListen or RolodexApproach.AskWhoStocksIt or RolodexApproach.AskAboutDance;

	public void ContinueCall(RolodexCall call) {
		if (!CanContinueCall(call)) return;
		call.secondAsk = true;
		call.stage = CallStage.Open;
		call.objection = Objection.None;
		call.fallbackObjection = false;
		call.pendingApproach = RolodexApproach.HangUp;
		call.pendingPayload = null;
		call.chanceModifier = 0f;
		call.counterUsed = false;
		// The situation has changed -- he is carrying something now, or the money is gone.
		bool wasInPerson = call.inPersonBonus > 0f || call.ctx?.inPerson == true;
		call.ctx = BuildCallContext(call.entry, call.recordId);
		call.ctx.inPerson = wasInPerson;
		Changed?.Invoke();
	}

	public void EndCall(RolodexCall call) {
		if (call == null) return;
		call.stage = CallStage.Ended;
		if (ActiveCall == call) ActiveCall = null;
		Changed?.Invoke();
	}

	/// <summary>Switch the record under discussion mid-call and rebuild the context around it.</summary>
	public void SetCallRecord(RolodexCall call, string recordId) {
		if (call != ActiveCall || call?.stage != CallStage.Open) return;
		bool wasInPerson = call.inPersonBonus > 0f || call.ctx?.inPerson == true;
		call.recordId = recordId;
		call.ctx = BuildCallContext(call.entry, recordId);
		call.ctx.inPerson = wasInPerson;
		Changed?.Invoke();
	}

	private const int DjPassCooldownWeeks = 2;
	private const long DjPassSalesDelta = 250;

	private static string DjPassKey(string recordId, bool flip) => flip ? FlipAdvocacyKey(recordId) : recordId;

	private static int SpinningStationsFor(string recordId, string excludeStationId = null) {
		var chart = ChartManager.Instance;
		if (chart == null || string.IsNullOrEmpty(recordId)) return 0;
		int count = 0;
		foreach (RadioStation st in chart.AllReporterStations) {
			if (st == null || st.stationId == excludeStationId) continue;
			if (chart.SpinTierOf(st.stationId, recordId) > SpinTier.None) count++;
		}
		return count;
	}

	internal readonly record struct DjPassGate(bool Blocked, bool HasNewEvidence, string Reason, RolodexEntry.RecordPassMemory Prior);

	internal DjPassGate CheckDjPassGate(RolodexEntry entry, RolodexCallContext c, bool flip) {
		if (entry == null || c?.baseRecord == null || !c.isServiced) return default;
		string key = DjPassKey(c.baseRecord.recordId, flip);
		var prior = entry.passedRecords.FirstOrDefault(p => p.recordId == key);
		if (prior == null) return default;
		long unitsNow = c.record?.totalUnitsSold ?? 0;
		int spinsNow = SpinningStationsFor(c.baseRecord.recordId, c.station?.stationId);
		bool salesMoved = unitsNow >= prior.unitsAtPass + DjPassSalesDelta
			|| (prior.unitsAtPass >= 50 && unitsNow >= prior.unitsAtPass * 1.5f);
		bool spinsMoved = spinsNow > prior.stationsSpinningAtPass;
		bool hasNewEvidence = salesMoved || spinsMoved;
		bool cooledDown = c.week - prior.week >= DjPassCooldownWeeks;
		bool lobbyReopen = c.inPerson && !prior.inPersonPass;
		if (hasNewEvidence || cooledDown || lobbyReopen) return new(false, hasNewEvidence, null, prior);
		int wait = Mathf.Max(1, DjPassCooldownWeeks - (c.week - prior.week));
		return new(true, false,
			$"He passed on week {prior.week}. Nothing's moved since — wait {wait} wk, move more copies, get another station spinning it, or bring it by in person.",
			prior);
	}

	private static void RecordDjPass(RolodexEntry entry, RolodexCallContext c, bool flip) {
		if (entry == null || c?.baseRecord == null || !c.isServiced) return;
		string key = DjPassKey(c.baseRecord.recordId, flip);
		var prior = entry.passedRecords.FirstOrDefault(p => p.recordId == key);
		long unitsNow = c.record?.totalUnitsSold ?? 0;
		int spinsNow = SpinningStationsFor(c.baseRecord.recordId, c.station?.stationId);
		if (prior == null) {
			entry.passedRecords.Add(new RolodexEntry.RecordPassMemory {
				recordId = key, week = c.week, unitsAtPass = unitsNow,
				stationsSpinningAtPass = spinsNow, passCount = 1, inPersonPass = c.inPerson
			});
		} else {
			prior.week = c.week;
			prior.unitsAtPass = unitsNow;
			prior.stationsSpinningAtPass = spinsNow;
			prior.passCount++;
			prior.inPersonPass = prior.inPersonPass || c.inPerson;
		}
	}

	private static void ClearDjPass(RolodexEntry entry, string recordId, bool flip) {
		if (entry == null || string.IsNullOrEmpty(recordId)) return;
		string key = DjPassKey(recordId, flip);
		entry.passedRecords.RemoveAll(p => p.recordId == key);
	}

	// ========================================================================================
	// SIM WRITES
	// ========================================================================================

	/// <summary>The single place rapport is written. Gains shrink as the relationship climbs (there is
	/// no path to owning a man through repetition); losses are floored at zero rather than going
	/// negative, so a bad call cools you off without inventing a feud.</summary>
	private float ApplyRapport(RolodexEntry entry, float delta, bool floorAtZero = false) {
		RadioStation station = ChartManager.Instance?.GetRadioStation(entry.stationId);
		if (station?.rt == null || Label == null) return 0f;
		float before = station.rt.Rapport(Label.labelId);
		float after;
		if (delta >= 0f) {
			float headroom = Mathf.Clamp(1f - before / RapportSoftCap, 0.15f, 1f);
			after = before + delta * headroom;
		} else {
			after = floorAtZero ? Mathf.Max(0f, before + delta) : before + delta;
		}
		station.rt.labelRapport[Label.labelId] = after;
		return after;
	}

	// ========================================================================================
	// STATION STATE SAVE / RESTORE
	// ========================================================================================

	/// <summary>
	/// Snapshot the reporter-panel state that is the direct product of player action: cultivated
	/// rapport, and the player's own records' rotation slots. The panel itself is rebuilt from the
	/// station seed on load (AI playlists re-derive within a week, so nothing is lost there), but
	/// these two are not re-derivable and were being silently destroyed by every save/load -- which
	/// made the whole Rolodex look inert to anyone who reloaded.
	/// </summary>
	private List<StationPlayerStateSaveData> CaptureStationState() {
		var list = new List<StationPlayerStateSaveData>();
		var chart = ChartManager.Instance;
		if (chart == null || Label == null) return list;
		var playerRecordIds = new HashSet<string>(
			ReleasedRecords.Where(r => r.baseRecord != null).Select(r => r.baseRecord.recordId), StringComparer.Ordinal);

		foreach (RadioStation station in chart.AllReporterStations) {
			StationRuntime rt = station?.rt;
			if (rt == null) continue;
			float rapport = rt.Rapport(Label.labelId);
			var spins = new Dictionary<string, int>(StringComparer.Ordinal);
			var weeks = new Dictionary<string, int>(StringComparer.Ordinal);
			foreach (var kv in rt.playlist) {
				if (!playerRecordIds.Contains(kv.Key)) continue;   // AI rotations re-derive; ours do not
				spins[kv.Key] = (int)kv.Value;
				weeks[kv.Key] = rt.weeksInPlaylist.TryGetValue(kv.Key, out int w) ? w : 0;
			}
			float suspicion = chart.GetDeejay(station.leadDjId)?.suspicion ?? 0f;
			if (rapport == 0f && spins.Count == 0 && suspicion == 0f) continue;   // nothing worth writing
			list.Add(new StationPlayerStateSaveData {
				StationId = station.stationId, Rapport = rapport,
				PlayerSpins = spins, PlayerSpinWeeks = weeks,
				LeadDjSuspicion = suspicion,
			});
		}
		return list;
	}

	/// <summary>Put cultivated rapport and the player's rotation slots back onto the freshly rebuilt
	/// panel. Runs after WorldStateService.Apply, which is what rebuilds it.</summary>
	private void RestoreStationState(List<StationPlayerStateSaveData> saved) {
		var chart = ChartManager.Instance;
		if (chart == null || Label == null || saved == null) return;
		foreach (StationPlayerStateSaveData s in saved) {
			RadioStation station = chart.GetRadioStation(s.StationId);
			StationRuntime rt = station?.rt;
			if (rt == null) continue;
			if (s.Rapport != 0f) rt.labelRapport[Label.labelId] = s.Rapport;
			if (s.LeadDjSuspicion != 0f && chart.GetDeejay(station.leadDjId) is Deejay dj) dj.suspicion = s.LeadDjSuspicion;
			foreach (var kv in s.PlayerSpins ?? new Dictionary<string, int>()) {
				rt.playlist[kv.Key] = (SpinTier)Math.Clamp(kv.Value, 0, 3);
				rt.weeksInPlaylist[kv.Key] =
					s.PlayerSpinWeeks != null && s.PlayerSpinWeeks.TryGetValue(kv.Key, out int w) ? w : 0;
			}
		}
	}

	private static void TrimLog(RolodexEntry entry) {
		if (entry.log.Count > 20) entry.log.RemoveRange(20, entry.log.Count - 20);
	}

	// ========================================================================================
	// WEEKLY SETTLEMENT
	// ========================================================================================

	/// <summary>Run from OnWeekEnded. Expire spent advocacy, apply payola busts, settle staked pitches.</summary>
	private void ProcessRolodexWeek() {
		var chart = ChartManager.Instance;
		if (chart == null) return;
		chart.Advocacy.ExpireThrough(chart.GetCurrentChartWeek());
		ProcessAdvocacyOutcomes();
		ProcessPayolaScandals();
		ProcessRecordMemories();
	}

	/// <summary>
	/// Report what the stations actually DID with the records you talked them into. This is the payoff
	/// half of the Rolodex and it was missing: a won call wrote a real candidacy edge, but nothing ever
	/// told the player whether it turned into airplay, so the whole verb read as inert.
	///
	/// Each advocacy carries the spin tier it last saw. The diff against the live playlist is the news:
	/// added, moved up, moved down, dropped. A watch is forgotten once its record is off the air and
	/// its story has been told.
	/// </summary>
	private void ProcessAdvocacyOutcomes() {
		var chart = ChartManager.Instance;
		if (chart == null || Label == null) return;
		var done = new List<StationAdvocacy>();

		foreach (StationAdvocacy a in chart.Advocacy.Active) {
			if (a.labelId != Label.labelId) continue;
			// Directive §3.4: flip-pitch advocacy is keyed synthetically (FlipAdvocacyKey) and was never
			// a claim about the plug side's own rotation -- SpinTierOf would look up a record that does
			// not exist and silently stay None forever, which reads as "he never played it" rather than
			// the truth (CheckWeeklyFlip is the only intended consumer). Skip the report for these.
			if (a.recordId != null && a.recordId.EndsWith("|flip", StringComparison.Ordinal)) continue;
			RolodexEntry entry = rolodex.FirstOrDefault(e => e.stationId == a.stationId);
			RadioStation station = chart.GetRadioStation(a.stationId);
			string call = station?.callsign ?? "the station";
			string title = ReleasedRecords.FirstOrDefault(r => r.baseRecord?.recordId == a.recordId)
				?.baseRecord?.title ?? "your record";

			SpinTier now = chart.SpinTierOf(a.stationId, a.recordId);
			SpinTier was = a.lastSeenTier;
			a.lastSeenTier = now;
			if (now != SpinTier.None) a.everPlayed = true;

			if (now != was) {
				string line =
					was == SpinTier.None ? $"{call} put \"{title}\" into {TierWord(now)} rotation."
					: now == SpinTier.None ? $"{call} dropped \"{title}\"."
					: now > was ? $"{call} moved \"{title}\" up to {TierWord(now)} rotation."
					: $"{call} cut \"{title}\" back to {TierWord(now)} rotation.";
				Note(line);
				if (entry != null) { entry.log.Insert(0, $"{Today()} — {line}"); TrimLog(entry); }
			}

			// The watch is finished when the argument has run out AND the record is off the air.
			if (a.expired && now == SpinTier.None) {
				if (!a.everPlayed) {
					string line = $"{call} never did play \"{title}\". {(entry != null ? entry.displayName : "He")} argued for it and lost.";
					Note(line);
					if (entry != null) { entry.log.Insert(0, $"{Today()} — {line}"); TrimLog(entry); }
				}
				done.Add(a);
			}
		}
		foreach (StationAdvocacy a in done) chart.Advocacy.Forget(a);
	}

	public static string TierWord(SpinTier tier) => tier switch {
		SpinTier.High  => "heavy",
		SpinTier.Mid   => "medium",
		SpinTier.Light => "light",
		_              => "no",
	};

	/// <summary>Read this week's payola scandals off ChartManager and apply the teeth: cash penalty,
	/// desk log, and a burned cash channel so the relationship cannot just be re-bought next week.</summary>
	private void ProcessPayolaScandals() {
		var scandals = ChartManager.Instance?.PendingPayolaScandals;
		if (scandals == null || scandals.Count == 0) return;
		foreach (ScandalEvent scandal in scandals) {
			if (scandal.labelId != Label.labelId) continue;
			Label.cashReserves -= scandal.financialPenalty;
			Label.monthlyExpenses += scandal.financialPenalty;
			RolodexEntry entry = rolodex.FirstOrDefault(e => e.stationId == scandal.stationId);
			if (entry != null) {
				entry.payolaBurned = true;
				entry.log.Insert(0, $"{Today()} — BUSTED: {scandal.description} He won't touch cash from you again.");
				TrimLog(entry);
			}
			Note($"{scandal.description} -${scandal.financialPenalty:N0}.");
			if (scandal.severity >= ScandalSeverity.Fine) NotePayolaBust(ChartManager.Instance.GetRadioStation(scandal.stationId)?.callsign ?? "a radio station");
		}
	}

	/// <summary>Settle the pitches you staked your word on, against the record's ACTUAL sales since the
	/// pitch. A real hit deepens trust and leaves him owing you one; a real flop burns the professional
	/// channel specifically -- he will still take your money, he just will not take your word.</summary>
	private void ProcessRecordMemories() {
		var chart = ChartManager.Instance;
		if (chart == null || rolodex.Count == 0) return;
		int week = chart.GetCurrentChartWeek();

		foreach (RolodexEntry entry in rolodex) {
			if (entry.pendingMemories.Count == 0) continue;
			var due = entry.pendingMemories.Where(m => m.evalWeek <= week).ToList();
			if (due.Count == 0) continue;
			foreach (var mem in due) entry.pendingMemories.Remove(mem);

			foreach (RolodexEntry.PendingRecordMemory mem in due) {
				RecordRuntimeData rec = ReleasedRecords.FirstOrDefault(r => r.baseRecord?.recordId == mem.recordId);
				long unitsNow = rec?.totalUnitsSold ?? 0;
				long moved = Math.Max(0, unitsNow - mem.unitsAtPitch);

				if (moved >= RecordMemoryGoodUnitsThreshold) {
					entry.theyOweThem = true;
					float after = ApplyRapport(entry, RecordMemoryGoodRapportBonus);
					entry.MaybePromoteState(after);
					entry.log.Insert(0, $"{Today()} — You told him \"{mem.recordTitle}\" would move. It sold {moved:N0} copies since. He remembers.");
					Note($"{entry.displayName} remembers \"{mem.recordTitle}\" came through -- {moved:N0} copies.");
				} else if (moved < RecordMemoryBadUnitsThreshold) {
					entry.professionallyBurned = true;
					ApplyRapport(entry, -RecordMemoryBadRapportPenalty, floorAtZero: true);
					entry.log.Insert(0, $"{Today()} — You told him \"{mem.recordTitle}\" would move. It sold {moved:N0} copies. He's not taking your word again.");
					Note($"{entry.displayName} isn't happy -- \"{mem.recordTitle}\" only moved {moved:N0}.");
				} else {
					entry.log.Insert(0, $"{Today()} — \"{mem.recordTitle}\" sold {moved:N0} copies since your pitch. Nothing special either way.");
				}
				entry.episodes ??= new();
				entry.episodes.Add(new RolodexEntry.CallEpisode {
					eventId = $"{Label?.labelId}|{entry.djId}|settle|{week}|{mem.recordId}|{mem.unitsAtPitch}",
					week = week,
					stationId = entry.stationId,
					recordId = mem.recordId,
					outcomeOrdinal = moved >= RecordMemoryGoodUnitsThreshold ? (int)CallOutcomeKind.FavorGranted
						: moved < RecordMemoryBadUnitsThreshold ? (int)CallOutcomeKind.PitchPassed
						: (int)CallOutcomeKind.None,
					motifId = mem.motifId,
					settled = true,
					movedUnits = moved,
					unitsAtPitch = mem.unitsAtPitch,
					unitsDisclosed = unitsNow,
					acknowledged = false,
				});
			}
			TrimEpisodes(entry);
			TrimLog(entry);
		}
		Changed?.Invoke();
	}
}
