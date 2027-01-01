using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

// ============================================================================================
// PROMO MECHANIC DIRECTIVE §6.1 & §6.3 -- THE TRADE REVIEW DESK AND THE BREAKOUT LISTING.
//
// §6.1: one submission per record, resolved 1-2 weeks later against the record's own quality
// numbers, never a coin flip. §6.3 needs no new state at all -- it is a live read of
// RegionalRecordData.peakBreakoutScore, the same evidence bar CompetitorManager already applies
// to the AI's own independent-distribution path (GetProvenBreakoutRegions), reused rather than a
// parallel bar (directive invariant: never falsify or duplicate a number to make a mechanic work).
// Both feed only distributor-facing levers -- mailing landing chance, InboundCall generation, the
// unproven house-line accept roll, and a Rolodex counter -- never a direct units or awareness
// multiplier (invariant 4).
// ============================================================================================
public partial class PlayerDesk : Node {
	/// <summary>Filling in a review submission or a trade ad order.</summary>
	public const int TradePaperMinutes = 20;


	// Directive §6.1: "postage" for the review copy.
	public const float TradeReviewPostage = 0.15f;
	private const int TradeReviewResolveMinWeeks = 1;
	private const int TradeReviewResolveMaxWeeks = 2;
	// "Big multiplier... for ~4 weeks" -- how long a live pick keeps paying off.
	private const int TradePickWindowWeeks = 4;

	private RecordRuntimeData FindReleasedRecord(string recordId) =>
		ReleasedRecords.FirstOrDefault(r => r.baseRecord?.recordId == recordId);

	/// <summary>Directive §6.1: "Send it to the review desk." Free but for one promo copy and postage;
	/// one submission per record, ever -- a second copy to the same desk isn't a second review.</summary>
	public bool SubmitToReviewDesk(string recordId, out string message) {
		message = null;
		if (Label == null) { message = "You don't have a label yet."; return false; }
		if (!RequireHome(out message)) return false;
		if (string.IsNullOrEmpty(recordId)) { message = "Pick a single to submit."; return false; }
		if (IsMasterOut(recordId)) { message = $"\"{TitleForRecord(recordId)}\" isn't yours to submit right now -- {OutReason(recordId)}."; return false; }
		if (tradeSubmissions.Any(s => s.RecordId == recordId)) { message = "Already sent that one to the desk -- one submission is what it gets."; return false; }

		PressStock stock = StockFor(recordId);
		if (stock == null || stock.PromoRemaining <= 0) { message = "No promo copies on hand to send -- press some, or strike a repress all-promo."; return false; }
		if (!RequireMinutes(TradePaperMinutes, out message)) return false;
		if (Label.cashReserves < TradeReviewPostage) { message = $"You're short the ${TradeReviewPostage:F2} postage."; return false; }

		DeskSpendMinutes(TradePaperMinutes);
		Label.cashReserves -= TradeReviewPostage;
		Label.monthlyExpenses += TradeReviewPostage;
		stock.PromoRemaining -= 1;

		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		tradeSubmissions.Add(new TradeSubmission {
			RecordId = recordId, SubmittedWeek = week,
			ResolveWeek = week + GameRandom.RandRange(TradeReviewResolveMinWeeks, TradeReviewResolveMaxWeeks),
		});

		string title = TitleForRecord(recordId);
		Note($"Sent \"{title}\" to the trade review desk. A week or two before you hear anything.");
		message = $"\"{title}\" is on its way to the desk.";
		Changed?.Invoke();
		return true;
	}

	/// <summary>Directive §6.1: resolves 1-2 weeks after submission, weighted by the record's real
	/// hookStrength/productionQuality and label reputation -- most records got nothing, and this rolls
	/// that honestly rather than guaranteeing a payoff for pressing the button.</summary>
	private void ResolveTradeSubmissions() {
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		foreach (TradeSubmission sub in tradeSubmissions.Where(s => s.Outcome == TradeOutcome.Pending && week >= s.ResolveWeek).ToList()) {
			RecordRuntimeData rec = FindReleasedRecord(sub.RecordId);
			float quality = rec?.baseRecord != null ? (rec.baseRecord.hookStrength + rec.baseRecord.productionQuality) * 0.5f : 0.3f;
			float standing = Mathf.Clamp(Label?.reputation ?? 0f, 0f, 1f);
			float score = quality + standing * 0.15f;
			float roll = GameRandom.Randf();

			TradeOutcome outcome;
			if (roll < 0.03f + score * 0.05f) outcome = TradeOutcome.Spotlight;
			else if (roll < 0.12f + score * 0.14f) outcome = TradeOutcome.FourStar;
			else if (roll < 0.32f + score * 0.22f) outcome = TradeOutcome.TwoLineMention;
			else outcome = TradeOutcome.Nothing;

			sub.Outcome = outcome;
			sub.PickExpiresWeek = outcome == TradeOutcome.Nothing ? 0 : week + TradePickWindowWeeks;

			string title = TitleForRecord(sub.RecordId);
			Note(outcome switch {
				TradeOutcome.Spotlight => $"Cash Box put \"{title}\" in the Spotlight column. The phone is going to ring.",
				TradeOutcome.FourStar => $"\"{title}\" came back a Best Bet in the trades.",
				TradeOutcome.TwoLineMention => $"\"{title}\" got a two-line mention in the trades. Not nothing.",
				_ => $"Nothing came back on \"{title}\" from the trades. Most records got nothing.",
			});
		}
	}

	/// <summary>The live pick on this record, or <see cref="TradeOutcome.Nothing"/> once it has lapsed
	/// or never landed. Every distributor-facing bonus below reads this rather than the raw submission,
	/// so a pick that has aged out stops paying off exactly like the directive's "~4 weeks" says.</summary>
	public TradeOutcome ActiveTradeOutcome(string recordId) {
		TradeSubmission sub = tradeSubmissions.FirstOrDefault(s => s.RecordId == recordId && s.Outcome != TradeOutcome.Pending);
		if (sub == null || sub.PickExpiresWeek <= 0) return TradeOutcome.Nothing;
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		return week <= sub.PickExpiresWeek ? sub.Outcome : TradeOutcome.Nothing;
	}

	/// <summary>Whether a submission is sitting at the desk, unresolved -- for the OFFICE readout.</summary>
	public bool HasPendingTradeSubmission(string recordId) =>
		tradeSubmissions.Any(s => s.RecordId == recordId && s.Outcome == TradeOutcome.Pending);

	public bool HasEverSubmittedToTrade(string recordId) => tradeSubmissions.Any(s => s.RecordId == recordId);

	public static string TradeOutcomeLabel(TradeOutcome outcome) => outcome switch {
		TradeOutcome.Spotlight => "Cash Box Spotlight pick",
		TradeOutcome.FourStar => "a Best Bet",
		TradeOutcome.TwoLineMention => "a two-line mention",
		_ => "nothing",
	};

	// ── §6.3: the breakout listing -- a live read, no new state ────────────────────────────────

	/// <summary>Directive §6.3: regions where this record has crossed the same evidence bar
	/// CompetitorManager.GetProvenBreakoutRegions already applies to the AI's own path -- reused, not
	/// re-derived. Live every call; nothing here is stored or rolled.</summary>
	public IEnumerable<string> BreakoutRegionNames(string recordId) {
		RecordRuntimeData rec = FindReleasedRecord(recordId);
		if (rec == null) yield break;
		float threshold = CompetitorManager.Instance?.RegionalBreakoutDealThreshold ?? 0.20f;
		foreach (var pair in rec.regionalData) {
			if ((pair.Value?.peakBreakoutScore ?? 0f) < threshold) continue;
			yield return ChartManager.Instance?.GetRegionById(pair.Key)?.regionName ?? pair.Key;
		}
	}

	public bool HasAnyBreakout(string recordId) => BreakoutRegionNames(recordId).Any();

	/// <summary>Directive §6.3: "other labels' breakouts included... because a player who can read the
	/// column can see a rival coming." One row per rival record currently over the bar in any region,
	/// drawn from the same live regionalData every AI record already carries.</summary>
	public IEnumerable<(string LabelName, string Title, string RegionName)> RivalBreakoutListings() {
		var chart = ChartManager.Instance;
		var competitors = CompetitorManager.Instance;
		if (chart == null || competitors == null) yield break;
		float threshold = competitors.RegionalBreakoutDealThreshold;
		foreach (RecordRuntimeData rec in chart.GetAllRecords() ?? Enumerable.Empty<RecordRuntimeData>()) {
			if (rec?.baseRecord == null || rec.baseRecord.labelId == Label?.labelId) continue;
			foreach (var pair in rec.regionalData) {
				if ((pair.Value?.peakBreakoutScore ?? 0f) < threshold) continue;
				string labelName = competitors.GetLabelDisplayName(rec.baseRecord.labelId) ?? "Somebody";
				string regionName = chart.GetRegionById(pair.Key)?.regionName ?? pair.Key;
				yield return (labelName, rec.baseRecord.title, regionName);
				break; // one row per rival record is the point, not every region it cleared
			}
		}
	}

	// ── Distributor-facing bonuses fed by §6.1 and §6.3 (invariant 4: never a units/awareness lever) ──

	/// <summary>Directive §5's mailing-landing stub: "a trade review bonus here... plugs in once §6.1
	/// exists." §6.3's breakout listing gives the same kind of story to a cold mailing, so it stacks.</summary>
	public float TradeMailingLandingBonus(string recordId) {
		float pick = ActiveTradeOutcome(recordId) switch {
			TradeOutcome.Spotlight => 0.25f,
			TradeOutcome.FourStar => 0.15f,
			TradeOutcome.TwoLineMention => 0.06f,
			_ => 0f,
		};
		TradeAd ad = ActiveTradeAd(recordId);
		float seasonEff = TimeManager.Instance is { } time
			? MarketSeasonality.GetMarketingEfficiencyMultiplier(time.CurrentDate.year, time.CurrentDate.month, liveTick: true) : 1f;
		float press = PressVoice(pick, ad != null ? TradeAdMailingBonus(ad.Tier) * seasonEff : 0f);
		float evidence = 0.15f * BreakoutBreadth(recordId);
		// Two independent reasons to open the envelope: the trade's word, and the record's own action.
		return 1f - (1f - press) * (1f - evidence);
	}

	/// <summary>Directive §6.1 ("big multiplier on InboundCall generation") and §6.3 ("the loudest
	/// inbound generator in the game") both act on the same lever -- GenerateInboundCalls' stranger and
	/// OneStopTest rolls -- rather than each inventing its own channel.</summary>
	public float TradeInboundCallMultiplier(string recordId) {
		float pick = ActiveTradeOutcome(recordId) switch {
			TradeOutcome.Spotlight => 1.5f,
			TradeOutcome.FourStar => 0.8f,
			TradeOutcome.TwoLineMention => 0.3f,
			_ => 0f,
		};
		TradeAd ad = ActiveTradeAd(recordId);
		float seasonEff = TimeManager.Instance is { } time
			? MarketSeasonality.GetMarketingEfficiencyMultiplier(time.CurrentDate.year, time.CurrentDate.month, liveTick: true) : 1f;
		return 1f + PressVoice(pick, ad != null ? TradeAdInboundBonus(ad.Tier) * seasonEff : 0f) + 1.8f * BreakoutBreadth(recordId);
	}

	// ── how the trade's signals add up (Media Atmosphere directive §8.1) ─────────────────────────
	//
	// A review pick and a paid ad say the same thing to the same readers: "this label is working this
	// record." The second voice reaches the readers who missed the first, so it adds, but far less than
	// its face value; the press channel saturates instead of stacking. The record's own action is a
	// different kind of signal: a distributor reads a regional breakout as evidence, and evidence grows
	// with breadth. One market breaking is a story; five at once is the phone ringing off the hook.
	// Each signal alone keeps its exact old value, so nothing changes for a record with one reason.
	// Nothing here is a hard cap: a record breaking everywhere earns its flood, and ads can't buy it.

	private const float PressRepeatWeight = 0.35f;

	/// <summary>The trade's editorial pick and its advertising pages as one saturating voice.</summary>
	internal static float PressVoice(float pick, float ad) => Mathf.Max(pick, ad) + PressRepeatWeight * Mathf.Min(pick, ad);

	/// <summary>0 with no breakout, 1 for one market, growing with the square root of the markets breaking.</summary>
	private float BreakoutBreadth(string recordId) => BreadthFor(BreakoutRegionNames(recordId).Count());
	internal static float BreadthFor(int markets) => markets == 0 ? 0f : 1f + 0.5f * (Mathf.Sqrt(markets) - 1f);

	/// <summary>Regions where the record is breaking right now (current score over the bar, not its peak). The weekly
	/// stranger-call allowance grows only with these: a national breakout fills the office line, then it cools.</summary>
	public int LiveBreakoutMarkets(string recordId) {
		RecordRuntimeData rec = FindReleasedRecord(recordId);
		if (rec == null) return 0;
		float threshold = CompetitorManager.Instance?.RegionalBreakoutDealThreshold ?? 0.20f;
		return rec.regionalData.Values.Count(rd => rd != null && rd.breakoutScore >= threshold);
	}

	/// <summary>Stranger calls one record can draw in a week: one, plus one more for every two further markets breaking
	/// at once. Three live markets is rare; seven is a phenomenon. Press and ads never raise it.</summary>
	public int StrangerCallAllowance(string recordId) => AllowanceFor(LiveBreakoutMarkets(recordId));
	internal static int AllowanceFor(int liveMarkets) => liveMarkets >= 3 ? 1 + (liveMarkets - 1) / 2 : 1;

	/// <summary>Directive §6.1: "a bonus to house-visit acceptance." PlaceLine isn't pitched with one
	/// particular record in hand, so this reads the label's best live trade standing across its whole
	/// catalogue -- the same "the label's name is known" logic a real distributor would apply.</summary>
	public float TradeHouseAcceptBonus() =>
		ReleasedRecords.Select(r => ActiveTradeOutcome(r.baseRecord?.recordId) switch {
			TradeOutcome.Spotlight => 0.30f,
			TradeOutcome.FourStar => 0.15f,
			_ => 0f,
		}).DefaultIfEmpty(0f).Max();

	// ── §6.2: the trade ad -- paid, guaranteed, never rolled ────────────────────────────────────

	public static float TradeAdCost(TradeAdTier tier) => tier switch {
		TradeAdTier.QuarterPage => 75f, TradeAdTier.HalfPage => 250f, TradeAdTier.FullPage => 600f, _ => 75f
	};
	public static string TradeAdTierName(TradeAdTier tier) => tier switch {
		TradeAdTier.QuarterPage => "Quarter-Page", TradeAdTier.HalfPage => "Half-Page", TradeAdTier.FullPage => "Full-Page", _ => "Ad"
	};
	private static int TradeAdWeeks(TradeAdTier tier) => tier switch {
		TradeAdTier.QuarterPage => 3, TradeAdTier.HalfPage => 4, TradeAdTier.FullPage => 5, _ => 3
	};
	private static float TradeAdInboundBonus(TradeAdTier tier) => tier switch {
		TradeAdTier.QuarterPage => 0.4f, TradeAdTier.HalfPage => 0.9f, TradeAdTier.FullPage => 1.6f, _ => 0f
	};
	private static float TradeAdMailingBonus(TradeAdTier tier) => tier switch {
		TradeAdTier.QuarterPage => 0.08f, TradeAdTier.HalfPage => 0.14f, TradeAdTier.FullPage => 0.22f, _ => 0f
	};
	private static float TradeAdCommercialBonus(TradeAdTier tier) => tier switch {
		TradeAdTier.QuarterPage => 0.04f, TradeAdTier.HalfPage => 0.08f, TradeAdTier.FullPage => 0.14f, _ => 0f
	};

	/// <summary>Directive §6.2: "$75/$250/$600... era rate, not budget-scaled -- revise if a real rate
	/// card surfaces, but do not re-derive these from FoundingCapital again." Guaranteed to run --
	/// nothing here is rolled, unlike §6.1's review outcome. A second buy on the same record takes the
	/// stronger tier and later expiry rather than stacking, same discipline as StationAdvocacy.Grant.</summary>
	public bool BuyTradeAd(string recordId, TradeAdTier tier, out string message) {
		message = null;
		if (Label == null) { message = "You don't have a label yet."; return false; }
		if (!RequireHome(out message)) return false;
		if (string.IsNullOrEmpty(recordId)) { message = "Pick a single to advertise."; return false; }
		if (IsMasterOut(recordId)) { message = $"\"{TitleForRecord(recordId)}\" isn't yours to advertise right now -- {OutReason(recordId)}."; return false; }
		float cost = TradeAdCost(tier);
		if (Label.cashReserves < cost) { message = $"You're ${cost - Label.cashReserves:N0} short of the ${cost:N0} {TradeAdTierName(tier)} rate."; return false; }
		if (!RequireMinutes(TradePaperMinutes, out message)) return false;

		DeskSpendMinutes(TradePaperMinutes);
		Label.cashReserves -= cost;
		Label.monthlyExpenses += cost;

		PrintTradeAd(recordId, tier);

		string title = TitleForRecord(recordId);
		Note($"Bought a {TradeAdTierName(tier)} trade ad for \"{title}\" -- ${cost:N0}. Distributors and jocks read this, not kids.");
		message = $"The {TradeAdTierName(tier)} ad runs for \"{title}\" -- ${cost:N0} gone, whether or not it pays off.";
		Changed?.Invoke();
		return true;
	}

	/// <summary>The ad is in the paper: its weeks start now.</summary>
	private void PrintTradeAd(string recordId, TradeAdTier tier) {
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		int expires = week + TradeAdWeeks(tier) - 1;
		TradeAd existing = tradeAds.FirstOrDefault(a => a.RecordId == recordId);
		if (existing != null) {
			if ((int)tier >= (int)existing.Tier) existing.Tier = tier;
			existing.ExpiresWeek = Mathf.Max(existing.ExpiresWeek, expires);
		} else {
			tradeAds.Add(new TradeAd { RecordId = recordId, Tier = tier, PurchasedWeek = week, ExpiresWeek = expires });
		}
		KeepPromotionPromises(recordId, tier);
	}

	private TradeAd ActiveTradeAd(string recordId) {
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		return tradeAds.FirstOrDefault(a => a.RecordId == recordId && week <= a.ExpiresWeek);
	}

	public TradeAdTier? ActiveTradeAdTier(string recordId) => ActiveTradeAd(recordId)?.Tier;

	/// <summary>Directive §6.2: "a bonus to cold Rolodex connect rolls... and to CommercialPitch." Not
	/// tied to any one call's record -- the switchboard has seen the LABEL's name -- so this reads the
	/// strongest currently-running ad across the whole catalogue, same shape as TradeHouseAcceptBonus.</summary>
	public float TradeAdConnectBonus() {
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		float seasonEff = TimeManager.Instance is { } time
			? MarketSeasonality.GetMarketingEfficiencyMultiplier(time.CurrentDate.year, time.CurrentDate.month, liveTick: true) : 1f;
		return tradeAds.Where(a => week <= a.ExpiresWeek)
			.Select(a => TradeAdCommercialBonus(a.Tier) * seasonEff).DefaultIfEmpty(0f).Max();
	}

	// ── §II.2: "watch the trades for your own song" ────────────────────────────────────────────

	/// <summary>Every cover, ever noticed, of one of the player's own records -- oldest first, matching
	/// how <see cref="Log"/> reads.</summary>
	public IReadOnlyList<CoverNotice> CoverNotices => coverNotices;

	/// <summary>
	/// Weekly (self-gated like <see cref="CheckWeeklyInboundCalls"/>): looks for any record, anywhere in
	/// the game, that is a cover of one of the player's own records and hasn't been surfaced yet. This
	/// causes nothing -- the cover already happened, organically, through the same material-selection
	/// pipeline every AI act's cover runs through (SongMaterialSelectionService.BuildRecentHitCover
	/// treats a player-originated songId no differently than an AI one). It only reports it, per the
	/// directive: "it should arrive as news, not as a silent number."
	/// </summary>
	private void ScanForCoversOfOwnSongs() {
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		if (Label == null || week == lastCoverScanWeek) return;
		lastCoverScanWeek = week;

		var myRecordIds = new HashSet<string>(
			ReleasedRecords.Select(r => r.baseRecord?.recordId).Where(id => id != null), StringComparer.Ordinal);
		if (myRecordIds.Count == 0) return;
		var alreadyNoticed = new HashSet<string>(coverNotices.Select(n => n.CoveringRecordId), StringComparer.Ordinal);

		foreach (RecordRuntimeData candidate in ChartManager.Instance?.GetAllRecords() ?? new List<RecordRuntimeData>()) {
			Record rec = candidate?.baseRecord;
			if (rec == null || !rec.isCover || string.IsNullOrEmpty(rec.originalRecordId)) continue;
			if (rec.labelId == Label.labelId) continue; // your own act re-cutting your own hit isn't news
			if (!myRecordIds.Contains(rec.originalRecordId)) continue;
			if (string.IsNullOrEmpty(rec.recordId) || alreadyNoticed.Contains(rec.recordId)) continue;

			string coveringArtistName = ArtistManager.Instance?.GetArtist(rec.artistId)?.stageName ?? rec.artistName ?? "an act";
			string coveringLabelName = CompetitorManager.Instance?.GetLabel(rec.labelId)?.labelName ?? "Somebody";
			coverNotices.Add(new CoverNotice {
				OriginalRecordId = rec.originalRecordId, CoveringRecordId = rec.recordId,
				CoveringArtistName = coveringArtistName, CoveringLabelName = coveringLabelName, NoticedWeek = week
			});
			Note($"{coveringLabelName} cut {coveringArtistName} on \"{TitleForRecord(rec.originalRecordId)}\" -- word is it's already moving.");
		}
	}
}
