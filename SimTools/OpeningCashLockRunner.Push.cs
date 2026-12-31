using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

/// <summary>
/// Opening hit audit: can a player score a hit? Adds the part of the job the cash-lock probe never did (wholesale lines,
/// radio, trades, a P&amp;D deal) and a weekly chart log. Every push is a public desk verb at its real price; refusals stand.
///   --push=none|lines|full  lines = pitch wholesale houses for a line, one market a day, home market first.
///                           full  = lines plus mailings, jock calls, the review desk, a promo man, and any P&amp;D deal offered.
///   --shelf=HOOK:PRODUCTION  probe only: the act's first single is staged at this strength instead of being cut, to separate
///                           "the record was weak" from "the market was closed". Never a claim about what a player can make.
/// </summary>
public partial class OpeningCashLockRunner {
	private string push = "none";
	private (float Hook, float Production)? shelfRecord;
	private bool shelfFame; // --shelf-fame: the staged act carries the public standing of a rival act with a Top 10 single out
	private int linePitches, linesPlaced, linesPlacedCold, pitchCalls, pitchesLanded, mailings, promoMen, dealPitches, phoneSearches;
	private int? dealSignedDay, dealReadyDay, firstLineDay, homeLineDay;
	private string dealWith;
	private readonly List<object> weekly = new();
	private readonly Dictionary<string, PeerSingle> peers = new(StringComparer.Ordinal);
	private readonly Dictionary<string, int> promoManDay = new(StringComparer.Ordinal);
	private readonly Dictionary<string, (int Peak, int Weeks)> regionalRuns = new(StringComparer.Ordinal);
	private int lastWeekSeen = -1;

	private sealed class PeerSingle { public string Tier, Label; public float Hook, Production; public int FirstWeek, Peak, Units, WeeksOnChart, Breakouts, RegionalPeak, RegionalWeeks;
		// What it started from and what it had going: act's career state and Top 40s at release, markets covered, then week by week.
		public string Career; public int ActHits, Lines; public float Week1Awareness, Week3Awareness, MaxRadio, MaxPush, MaxBreakout; public int MaxWeek; }

	private void ReadPushArguments(Func<string, string, string> arg) {
		push = arg("push", "none");
		if (push is not ("none" or "lines" or "full")) throw new InvalidOperationException("Unknown push plan " + push);
		string shelf = arg("shelf", "");
		hustle = SimulationArguments.Get().Contains("--hustle");
		shelfFame = SimulationArguments.Get().Contains("--shelf-fame");
		if (shelf == "") return;
		var parts = shelf.Split(':');
		shelfRecord = (float.Parse(parts[0], CultureInfo.InvariantCulture), float.Parse(parts[1], CultureInfo.InvariantCulture));
	}

	/// <summary>Probe only: the act as it would stand after a hit, copied from the middle one of the world's acts with a Top 10
	/// single in the market, so a follow-up can be tested without first having to earn the hit.</summary>
	private void StageFame(SimulatedArtist act) {
		var donors = ChartManager.Instance.GetAllRecords().Where(r => r.baseRecord?.format == ReleaseFormat.Single && r.peakPosition is >= 1 and <= 10)
			.Select(r => ArtistManager.Instance.GetArtist(r.baseRecord.artistId)).Where(a => a?.fanbase != null).Distinct()
			.OrderBy(a => a.publicRecognition).ThenBy(a => a.artistId, StringComparer.Ordinal).ToList();
		if (donors.Count == 0) { Act(false, "shelf-fame", "no act with a Top 10 single"); return; }
		var donor = donors[donors.Count / 2];
		act.publicRecognition = donor.publicRecognition;
		act.culturalStanding = donor.culturalStanding;
		var options = new System.Text.Json.JsonSerializerOptions { IncludeFields = true };
		act.fanbase = System.Text.Json.JsonSerializer.Deserialize<ArtistFanbaseData>(System.Text.Json.JsonSerializer.Serialize(donor.fanbase, options), options);
		act.fanbase.claims = null; // the donor's members, not this act's
		Act(true, "shelf-fame", $"known {donor.publicRecognition:F2}, fans {ArtistFanbase.Heads(act.fanbase):N0}", donors.Count);
	}

	/// <summary>Probe only: two shelf masters in place of a session. True when it stood in for one.</summary>
	private bool StageShelfRecord() {
		if (shelfRecord is not { } strength || sessionsDone > 0) return false;
		var act = ArtistManager.Instance.GetArtist(signedIds[0]);
		if (shelfFame) StageFame(act);
		Desk.StageShelfMasterForChecks(act, "probe_shelf_a", "Probe Plug Side", strength.Hook, strength.Production);
		Desk.StageShelfMasterForChecks(act, "probe_shelf_b", "Probe Flip Side", .4f, strength.Production);
		sessionsDone++;
		Act(true, "shelf-record-staged", $"hook {strength.Hook}, production {strength.Production}", act.stageName);
		stage = Stage.Press;
		return true;
	}

	/// <summary>A night only counts when somebody was playing: read the calendars and go where there is a bill. The act is chosen as before.</summary>
	private void ScoutOpenRooms() {
		string last = null;
		while (Clock.CurrentHour < 23) {
			for (int i = 0; i < ScoutRotation.Length; i++) {
				var venue = ScoutRotation[(scoutNights + i) % ScoutRotation.Length];
				if (!Desk.ScoutVenue(venue, out last)) continue;
				scoutNights++;
				Act(true, "scout-" + venue, last, Desk.CurrentCityId);
				ChooseAct();
				return;
			}
			if (!Desk.PassTime(1, out _)) break;
		}
		Repeat("scout-no-bill");
	}

	/// <summary>A "no" at the table is an opening line: promise the distribution they ask about (a house has to carry the record
	/// later), then a better advance and rate each round while they'll still talk and three months' bills stay in hand.</summary>
	private bool AnswerObjections(PlayerDesk.Prospect p, ContractTermSheet ask, ref string message) {
		for (int round = 1; round <= 4 && p.Talk is { stage: ContractTalkStage.Objection } talk; round++) {
			Act(false, "objection", message, p.Artist.stageName, round);
			bool promised = talk.capabilityObjection == CapabilityAxis.Reach && !talk.distributionPromised
				&& Desk.PlayNegotiationCounter(talk, ContractCounter.PromiseDistribution, out message);
			if (!promised && !Desk.PlayNegotiationCounter(talk, ContractCounter.SweetenAxis, out message)) return false;
			float room = Desk.Label.cashReserves - BillsInHand * Desk.Label.GetMonthlyOverhead() - 200f;   // a session and a pressing
			float advance = Math.Min(Math.Max(ask.Advance, room), ask.Advance * (1f + 0.4f * round) + 10f);
			if (!Desk.TableOffer(talk, advance, Math.Min(0.08f, ask.RoyaltyRate + 0.005f * round), ask.TermYears, ask.SinglesObligation, ask.LabelOwnsPublishing, ask.ArtistCreativeControl, out message)) return false;
			if (p.Artist.labelId == Desk.Label.labelId) return true;
		}
		return p.Artist.labelId == Desk.Label.labelId;
	}

	private const int RoadScoutNights = 7;
	private int roadScoutUntil = -1, roadScoutTrips;
	private readonly HashSet<string> roadVisited = new(StringComparer.Ordinal);
	private bool StayOnTheRoad() => push != "none" && dayIndex <= roadScoutUntil && stage is (Stage.Scout or Stage.Negotiate);

	/// <summary>Nobody at home to sign after a week of looking: go to the nearest town with a real scene and stay a week.</summary>
	private void LookFurtherAfield() {
		if (!Desk.AtHome || dayIndex < 10 || dayIndex <= roadScoutUntil + 1 || agreed.Count > 0 || considering.Count > 0) return;
		if (heard.Values.Any(p => string.IsNullOrEmpty(p.Artist.labelId) && !triedProspects.Contains(p.Artist.artistId) && p.AskingAdvance <= Desk.Label.cashReserves / 3f)) return;
		foreach (var next in DistanceModel.GetCities().Where(c => c.cityId != town && LocalScenePersistenceService.MembersOf(c.cityId).Count >= 15)
			.OrderBy(c => DistanceModel.GetRoadMilesBetween(town, c.cityId)).Take(4).OrderBy(c => roadVisited.Contains(c.cityId) ? 1 : 0)) {
			if (!Act(Desk.DriveTo(next.cityId, out var message), "scout-trip", message, next.cityId)) continue;
			roadScoutUntil = dayIndex + RoadScoutNights; roadScoutTrips++; roadVisited.Add(next.cityId);
			return;
		}
	}

	private int invoicesFactored; private float factoredCash;
	private float PaperValue() => Enumerable.Range(0, Desk.Label.wholesaleReceivables.Count).Sum(i => Desk.FactorRatePreview(i)
		* Desk.Label.wholesaleReceivables.OrderBy(r => r.DueWeek).ElementAt(i).Amount);

	/// <summary>Sell wholesale invoices for cash today, the one due last first, until this much is in hand.</summary>
	private void FactorUntil(float needed) {
		while (Desk.Label.cashReserves < needed && Desk.Label.wholesaleReceivables.Count > 0) {
			float before = Desk.Label.cashReserves;
			if (!Desk.FactorReceivable(Desk.Label.wholesaleReceivables.Count - 1, out var message)) { Repeat("factor-refused"); return; }
			invoicesFactored++; factoredCash += Desk.Label.cashReserves - before;
			Act(true, "factor", message);
		}
	}

	/// <summary>Never let the bills go unpaid while a house owes money: keep a month's overhead in hand.</summary>
	private void SellPaper() => FactorUntil(Desk.Label.GetMonthlyOverhead());

	private const int DaysBetweenSingles = 21;
	// --hustle: a founder who gets the next record out on one month's bills, and pays a promo man only for a record that is selling.
	private bool hustle;
	private int BillsInHand => hustle ? 1 : 3;
	/// <summary>A pushing label follows a single up once the last has had three weeks, and only on money that leaves three months' bills behind.</summary>
	private bool ReadyForNextSingle() {
		if (push == "none") return true;
		if (Desk.Planned.Any() || Desk.Masters.Count(m => !m.Scheduled && !m.Released) >= 2) return false;
		int last = Desk.ReleasedRecords.Max(r => DaysBetween(startDate, r.baseRecord.releaseDate));
		if (dayIndex < last + DaysBetweenSingles) return false;
		var act = ArtistManager.Instance.GetArtist(signedIds[Math.Min(sessionsDone, signedIds.Count - 1)]);
		var room = Desk.StudioRoomIds().Select(id => Desk.StudioOffer(id, act.artistId)).Where(o => o != null && o.Locked == null && o.Local)
			.OrderBy(o => o.Room.HourlyRate).FirstOrDefault();
		float cost = (room == null ? 0f : PlayerDesk.StudioRoomCost(room.Room, PlayerDesk.MinSessionHours) + room.Gas) + PlayerDesk.PressingCost(500, false);
		float needed = cost + BillsInHand * Desk.Label.GetMonthlyOverhead();   // wholesale houses pay in 12 to 18 weeks
		if (Desk.Label.cashReserves + PaperValue() >= needed) FactorUntil(needed);
		if (Desk.Label.cashReserves >= needed) return true;
		Repeat("next-single-not-affordable");
		return false;
	}

	private void Push() {
		if (push == "none" || !Desk.AtHome || Desk.InStudio || stage is not (Stage.Wait or Stage.Sell)) return;
		SellPaper();
		PitchWholesale();
		if (push != "full") return;
		TakeDeal();
		foreach (var rec in Desk.ReleasedRecords.OrderByDescending(r => r.baseRecord.releaseDate.ToOrdinalForProbe()).Take(2).ToList()) {
			string id = rec.baseRecord.recordId;
			if (Desk.IsMasterOut(id)) continue;
			if (!Desk.HasEverSubmittedToTrade(id)) Act(Desk.SubmitToReviewDesk(id, out var sent), "review-desk", sent, id);
			MailThePanel(id);
			PromoMan(rec);
			CallJocks(id);
		}
	}

	/// <summary>One house a day: the home market until it says yes, then the neighbours, then the rest by size.</summary>
	private void PitchWholesale() {
		string home = DistanceModel.GetCityById(town).parentRegionId;
		var near = DistanceModel.GetAdjacentRegions(home).ToHashSet(StringComparer.Ordinal);
		var region = Desk.GetPlaceableMarkets().OrderBy(r => r.regionId == home ? 0 : near.Contains(r.regionId) ? 1 : 2)
			.ThenByDescending(r => ChartManager.Instance.GetNationalMarketShareForRegions(new[] { r.regionId })).FirstOrDefault();
		if (region == null) return;
		bool proven = Desk.IsProvenInRegion(region.regionId);
		if (!Desk.PlaceLine(region.regionId, out var message)) { Repeat("line-no-hours"); return; }
		linePitches++;
		bool placed = Desk.Label.HasDistributionInRegion(region.regionId);
		Act(placed, "place-line", message, region.regionId, proven);
		if (!placed) return;
		linesPlaced++; if (!proven) linesPlacedCold++;
		firstLineDay ??= dayIndex;
		if (region.regionId == home) homeLineDay = dayIndex;
	}

	private void TakeDeal() {
		if (Desk.Label.activeDeal != null) return;
		if (Desk.PendingDistributionOffer == null) {
			if (!CompetitorManager.Instance.PlayerDealReadiness(Desk.Label, out _)) return;
			dealReadyDay ??= dayIndex;
			if (!Desk.PursueDistributionDeal(out var pitched)) { Repeat("deal-pitch-refused"); return; }
			dealPitches++;
			Act(Desk.PendingDistributionOffer != null, "deal-pitch", pitched);
		}
		if (Desk.PendingDistributionOffer == null) return;
		string who = Desk.PendingDistributionOfferDistributorName;
		if (!Act(Desk.AcceptDistributionOffer(out var signed), "deal-sign", signed, who)) return;
		dealSignedDay = dayIndex; dealWith = who;
	}

	private void MailThePanel(string id) {
		string home = DistanceModel.GetCityById(town).parentRegionId;
		foreach (string region in new[] { home }.Concat(Desk.Label.AllCoveredRegions()).Distinct(StringComparer.Ordinal).ToList()) {
			int spare = (Desk.StockFor(id)?.PromoRemaining ?? 0) - 10;   // keep a few for the stations worked by hand
			int count = Math.Min(spare, Desk.MailableStationCount(id, region));
			if (count <= 0) continue;
			bool ok = Desk.MailPromoCopies(id, region, count, out var message);
			Act(ok, "mail-promos", message, region, count);
			if (!ok) return;
			mailings++;
		}
	}

	/// <summary>A local promo man on a single's first weeks, and again while it's breaking, if three months' bills stay in hand.</summary>
	private void PromoMan(RecordRuntimeData rec) {
		string id = rec.baseRecord.recordId;
		bool alive = rec.weeksSinceRelease <= 3 || PlayerDesk.BreakoutMarkets(rec) > 0 || rec.currentPosition > 0;
		if (!alive || promoManDay.TryGetValue(id, out int last) && dayIndex - last < 14) return;
		if (hustle && rec.unitsThisWeek < 50) return;
		float spare = Desk.Label.cashReserves - BillsInHand * Desk.Label.GetMonthlyOverhead();
		var tier = spare >= 75f ? PlayerDesk.ProjectPromoTier.Large : spare >= 50f ? PlayerDesk.ProjectPromoTier.Medium : PlayerDesk.ProjectPromoTier.Small;
		if (spare < PlayerDesk.ProjectPromoCost(tier)) return;
		if (!Desk.HireProjectPromo(id, town, tier, out var message)) { Repeat("promo-man-refused"); return; }
		Act(true, "promo-man", message, tier.ToString());
		promoManDay[id] = dayIndex; promoMen++;
	}

	// Truthful answers only, best first; the bot never bluffs, never pays a jock and never spends on a counter.
	private static readonly CallCounter[] CounterPreference = {
		CallCounter.CiteTradePress, CallCounter.SuitLateNight, CallCounter.EarChorus, CallCounter.StreetScene, CallCounter.SuitNumbers,
		CallCounter.EarConcede, CallCounter.StreetRival, CallCounter.OfferToBringIt, CallCounter.PressIt };

	private readonly HashSet<string> wrongFormat = new(StringComparer.Ordinal);
	private readonly Dictionary<string, int> spokeDay = new(StringComparer.Ordinal);

	/// <summary>Call men who have the record, whose station could play it, and who haven't heard about it from you this week.</summary>
	private void CallJocks(string id) {
		bool Worth(RolodexEntry e) => !wrongFormat.Contains(e.stationId + "|" + id);
		if (Desk.Rolodex.Count(Worth) < 6 && phoneSearches < 14 && Desk.CanStillWorkThePhones()) { phoneSearches++; Act(Desk.WorkThePhones(out var phones), "work-phones", phones); }
		int connected = 0;
		foreach (var entry in Desk.Rolodex.OrderBy(EntryFrom).ToList()) {
			if (connected >= 3) return;
			if (!Worth(entry) || !Desk.IsServiced(id, entry.stationId) || spokeDay.TryGetValue(entry.djId + "|" + id, out int spoke) && dayIndex - spoke < 6) continue;
			if (entry.shiftKnown) {
				var (from, to) = RolodexShifts.ReachableWindow(RolodexShifts.ShiftOf(ChartManager.Instance.GetDeejay(entry.djId)));
				if (Clock.CurrentHour < from || Clock.CurrentHour > to) continue;   // selling fills the wait; he's tried another day
			}
			var call = Desk.PlaceCall(entry, id, out _);
			if (call == null) continue;
			if (call.stage == CallStage.Open) {
				connected++; spokeDay[entry.djId + "|" + id] = dayIndex;
				if (Desk.ApproachOptions(call).Any(o => o.enabled && o.approach == RolodexApproach.PersonalPitch)) {
					pitchCalls++;
					Desk.ChooseApproach(call, RolodexApproach.PersonalPitch, null, out var said);
					if (call.stage == CallStage.Pushback) {
						if (call.objection == Objection.FormatShutOut) wrongFormat.Add(entry.stationId + "|" + id);
						var options = Desk.CounterOptions(call).Where(o => o.enabled && !o.isBluff).ToList();
						var counter = CounterPreference.FirstOrDefault(c => options.Any(o => o.counter == c));
						Desk.PlayCounter(call, counter == CallCounter.None ? CallCounter.PressIt : counter, out said);
						if (call.lastSucceeded) pitchesLanded++;
						Act(call.lastSucceeded, "pitch-jock", said, entry.displayName, call.objection.ToString(), counter.ToString());
					}
				}
			}
			Desk.EndCall(call);
		}
	}

	// ── The chart log ─────────────────────────────────────────────────────────────────────────

	private void WatchCharts() {
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		if (week == lastWeekSeen) return;
		lastWeekSeen = week;
		string home = DistanceModel.GetCityById(town).parentRegionId;
		// What share of the week's raw demand for rivals' singles turned into sales: the household budget clears every single, not only the player's.
		double fieldDemand = 0, fieldUnits = 0;
		foreach (var r in ChartManager.Instance.GetAllRecords()) {
			if (r?.baseRecord == null || r.baseRecord.format != ReleaseFormat.Single || r.baseRecord.isPlayerOwned) continue;
			foreach (var d in r.regionalData.Values) { fieldDemand += d.rawDemandThisWeek; fieldUnits += Math.Max(0, d.unitsSoldThisWeek); }
		}
		// The printed Regional Top 30s this week: each single's best place in any of them.
		var regional = new Dictionary<string, int>(StringComparer.Ordinal);
		foreach (var region in ChartManager.Instance.GetAllRegions())
			foreach (var row in TradeCharts.Build(TradeChartKind.Regional, region.regionId, Clock.CurrentDate).Rows) {
				string charted = row.Record.baseRecord.recordId;
				if (!regional.TryGetValue(charted, out int rank) || row.Rank < rank) regional[charted] = row.Rank;
			}
		foreach (var (charted, rank) in regional) {
			var (peak, weeks) = regionalRuns.GetValueOrDefault(charted);
			regionalRuns[charted] = (peak == 0 ? rank : Math.Min(peak, rank), weeks + 1);
		}
		foreach (var r in ChartManager.Instance.GetAllRecords()) {
			if (r?.baseRecord == null || r.baseRecord.format != ReleaseFormat.Single) continue;
			string id = r.baseRecord.recordId;
			if (r.baseRecord.isPlayerOwned) {
				var h = r.regionalData.GetValueOrDefault(home);
				var best = r.regionalData.Where(p => p.Value != null).OrderByDescending(p => p.Value.breakoutScore).FirstOrDefault();
				weekly.Add(new {
					day = dayIndex, week, id, age = r.weeksSinceRelease, position = r.currentPosition, units = r.unitsThisWeek, total = r.totalUnitsSold,
					wholesale = r.regionalData.Values.Sum(d => (long)Math.Max(0, d.unitsSoldThisWeek)), demand = Round(r.regionalData.Values.Sum(d => d.rawDemandThisWeek)),
					backorders = r.regionalData.Values.Sum(d => d.unitsBackordered), fieldClear = fieldDemand > 0 ? Math.Round(fieldUnits / fieldDemand, 3) : 0,
					radioHeat = Round(r.radioHeat), awareness = Round(r.awareness), push = Round(r.currentLabelPush),
					lines = Desk.Label.AllCoveredRegions().Count(), breakouts = PlayerDesk.BreakoutMarkets(r), bestRegion = best.Key, bestScore = Round(best.Value?.breakoutScore ?? 0),
					bestVolume = Round(best.Value?.breakoutVolumeInput ?? 0), homeScore = Round(h?.breakoutScore ?? 0), homeRadio = Round(h?.radioPlay ?? 0),
					homeAwareness = Round(h?.awareness ?? 0), homeRank = h?.localSalesRank ?? 0, cash = Round(Desk.Label.cashReserves)
				});
				continue;
			}
			// Rivals' singles that came out while the player was in business: the yardstick for a small label's odds.
			if (!peers.TryGetValue(id, out var peer)) {
				if (r.weeksSinceRelease > 1) continue;
				var label = ChartManager.Instance.GetLabelById(r.baseRecord.labelId);
				peers[id] = peer = new PeerSingle { Tier = label?.tier.ToString() ?? "?", Label = r.baseRecord.labelId, FirstWeek = week,
					Hook = r.baseRecord.hookStrength, Production = r.baseRecord.productionQuality,
					Career = ArtistManager.Instance.GetArtist(r.baseRecord.artistId)?.careerState.ToString() ?? "?", ActHits = ArtistManager.Instance.GetArtist(r.baseRecord.artistId)?.top40Hits ?? 0,
					Lines = label?.AllCoveredRegions().Count() ?? 0, Week1Awareness = r.awareness };
			}
			if (r.weeksSinceRelease == 3) peer.Week3Awareness = r.awareness;
			peer.MaxRadio = Math.Max(peer.MaxRadio, r.radioHeat); peer.MaxPush = Math.Max(peer.MaxPush, r.currentLabelPush); peer.MaxWeek = Math.Max(peer.MaxWeek, r.unitsThisWeek);
			peer.MaxBreakout = Math.Max(peer.MaxBreakout, r.regionalData.Values.Select(d => d.peakBreakoutScore).DefaultIfEmpty(0).Max());
			peer.Peak = r.peakPosition; peer.Units = r.totalUnitsSold; peer.WeeksOnChart = r.weeksOnChart;
			peer.Breakouts = Math.Max(peer.Breakouts, PlayerDesk.BreakoutMarkets(r));
			(peer.RegionalPeak, peer.RegionalWeeks) = regionalRuns.GetValueOrDefault(id);
		}
	}

	private object HitSummary() {
		var singles = Desk.ReleasedRecords.Where(r => r.baseRecord.format == ReleaseFormat.Single).Select(r => new {
			id = r.baseRecord.recordId, r.baseRecord.title, genre = r.baseRecord.primaryGenre.ToString(), r.baseRecord.hookStrength, r.baseRecord.productionQuality,
			quality = Round(r.GetQuality()), peak = r.peakPosition, weeksOnChart = r.weeksOnChart, units = r.totalUnitsSold, age = r.weeksSinceRelease,
			regionalPeak = regionalRuns.GetValueOrDefault(r.baseRecord.recordId).Peak, regionalWeeks = regionalRuns.GetValueOrDefault(r.baseRecord.recordId).Weeks,
			breakouts = PlayerDesk.BreakoutMarkets(r), peakBreakout = Round(r.regionalData.Values.Select(d => d.peakBreakoutScore).DefaultIfEmpty(0).Max()),
			regionUnits = r.regionalData.Where(p => p.Value.unitsSoldTotal > 0).ToDictionary(p => p.Key, p => p.Value.unitsSoldTotal)
		}).ToList();
		return new {
			push, shelf = shelfRecord == null ? null : $"{shelfRecord.Value.Hook}:{shelfRecord.Value.Production}",
			linePitches, linesPlaced, linesPlacedCold, firstLineDay, homeLineDay, pitchCalls, pitchesLanded, mailings, promoMen, invoicesFactored, factoredCash = Round(factoredCash), roadScoutTrips,
			dealReadyDay, dealPitches, dealSignedDay, dealWith, masterOffers = Desk.MasterOffers.Count, singles, weekly,
			peers = peers.Values.Select(p => new object[] { p.Tier, Round(p.Hook), Round(p.Production), p.FirstWeek, p.Peak, p.Units, p.WeeksOnChart, p.Breakouts, p.Label,
				p.Career, p.ActHits, p.Lines, Round(p.Week1Awareness), Round(p.Week3Awareness), Round(p.MaxRadio), Round(p.MaxPush), Round(p.MaxBreakout), p.MaxWeek, p.RegionalPeak, p.RegionalWeeks })
		};
	}
}

internal static class OpeningProbeDates {
	public static int ToOrdinalForProbe(this GameDate date) => date.year * 10000 + date.month * 100 + date.day;
}
