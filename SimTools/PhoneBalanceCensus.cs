using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

/// <summary>
/// Matched multi-week desk balance census (SimTools/RadioTelephoneDesign.md §D).
/// Usage:
///   godot --headless --path . SimTools/PhoneBalanceCensus.tscn -- \
///     --seed=1001 --enable-genre-market-v2 --enable-artist-population-lifecycle --enable-scene-rooms \
///     --census-city=detroit --census-mode=cold --census-window=day --census-lines=1 --census-weeks=8
/// Prints a single JSON line prefixed with "CENSUS_ROW ".
/// </summary>
public partial class PhoneBalanceCensus : Node {
	private static string GetArg(string prefix, string fallback) {
		foreach (string a in OS.GetCmdlineUserArgs())
			if (a.StartsWith(prefix, StringComparison.Ordinal))
				return a.Substring(prefix.Length);
		return fallback;
	}

	public override void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			string city = GetArg("--census-city=", "detroit");
			string mode = GetArg("--census-mode=", "cold");          // cold | referred
			string window = GetArg("--census-window=", "day");       // day | evening
			int lines = int.Parse(GetArg("--census-lines=", "1"));   // 1 | 2
			int weeks = int.Parse(GetArg("--census-weeks=", "8"));

			var desk = PlayerDesk.Instance;
			var clock = TimeManager.Instance;
			var chart = ChartManager.Instance;

			if (!desk.FoundLabel($"Census {city}", city, out string err))
				throw new InvalidOperationException($"FoundLabel({city}) failed: {err}");
			desk.DismissLienMorning();

			// Configure office line capacity cleanly via state round-trip
			var initState = desk.CaptureState();
			if (lines >= 2) {
				initState.Secretary.Account.Storefront = true;
				initState.Secretary.Account.Services |= OfficePhoneService.SecondLine | OfficePhoneService.KeySet;
			} else {
				initState.Secretary.Account.Storefront = false;
				initState.Secretary.Account.Services = OfficePhoneService.None;
			}
			desk.RestoreState(initState, out err);

			// Seed one playable single with realistic stock & local promo servicing
			string recordId = $"census_rec_{city}";
			var act = ArtistManager.Instance.GetAllArtists().First(a => a.isActive && string.IsNullOrEmpty(a.labelId));
			act.labelId = desk.Label.labelId;
			desk.Label.roster.Add(act);
			var rec = new Record {
				recordId = recordId,
				title = "Census 45",
				artistId = act.artistId,
				artistName = act.stageName,
				format = ReleaseFormat.Single,
				primaryGenre = Genre.RnB,
				bSideTitle = "Flip Side",
				hookStrength = 0.55f,
				productionQuality = 0.55f,
			};
			if (!CompetitorManager.Instance.ReleasePlayerRecord(desk.Label, act, rec, 0f, 0f, clock.CurrentDate))
				throw new InvalidOperationException("Failed to release census single");
			desk.DebugSetPressStock(recordId, 400, 100, 500, 0f);
			desk.Label.cashReserves = 1500f;

			// Service local stations so pitches test access/persuasion rather than unserviced mailing
			var localStations = desk.DirectoryStations()
				.Where(s => PlayerDesk.StationCity(s) == city)
				.OrderBy(s => s.callsign, StringComparer.Ordinal)
				.ToList();
			var regionalStations = desk.DirectoryStations()
				.Where(s => s.regionId == desk.Label.homeRegion && PlayerDesk.StationCity(s) != city)
				.OrderBy(s => s.callsign, StringComparer.Ordinal)
				.Take(10)
				.ToList();
			var pool = localStations.Concat(regionalStations).ToList();
			foreach (var st in pool)
				desk.DebugServiceStation(recordId, st.stationId, 0.5f, ServicingSource.Mailed);

			// Referred arm: start with 3 local DJs introduced with return-call invitations
			int initialCards = 0;
			if (mode == "referred") {
				var state = desk.CaptureState();
				int today0 = LocalSceneRoomService.Day(clock.CurrentDate);
				foreach (var st in localStations.Take(3)) {
					var dj = chart.GetDeejay(st.leadDjId);
					if (dj == null) continue;
					state.Rolodex.Add(new RolodexEntrySaveData {
						StationId = st.stationId,
						DjId = st.leadDjId,
						DisplayName = $"Ref {st.callsign}",
						StateOrdinal = (int)DiscoveryState.Introduced,
						ShiftKnown = true,
						MailingRecordId = recordId,
						PortraitKey = dj.archetype.ToString(),
					});
					state.Secretary.Account.StationCalls[st.stationId] = new StationPhoneNote(
						Day: today0, Attempts: 0, RetryAt: 0, Reached: null,
						Note: "Referred via trade contact.", Last: ConnectFailure.None,
						Marked: true, ReturnUntilDay: today0 + 14);
					initialCards++;
				}
				desk.RestoreState(state, out err);
			}

			var shops = desk.StopsInCity(city).Where(s => s.Kind == PlayerDesk.StopKind.Shop).ToList();
			foreach (var s in shops.Take(2)) s.LastVisitWeek = 1;

			// Metrics
			int attempts = 0, connected = 0;
			int curNoContact = 0, maxNoContact = 0;
			int phoneMinutes = 0;
			int repeatedAsks = 0;
			int shopStockCalls = 0, dealerTiesLearned = 0, danceLeads = 0, returnCallsAnswered = 0;
			int danceAttempts = 0, openSets5Days = 0, openSets14Days = 0;
			var seenOpenSets5 = new HashSet<string>(StringComparer.Ordinal);
			var seenOpenSets14 = new HashSet<string>(StringComparer.Ordinal);
			int directSpinAdds = 0, meetingOnly = 0, pitchesPassed = 0;
			int totalOrdersMissedAtStart = desk.RingsMissed;
			int sessions = 0, sessionsWithNoYes = 0, sessionsNoYesButActionable = 0;
			int dealerTiesBefore = shops.Count(s => desk.KnowsWhoReports(s.StopId));
			float totalTolls = 0f;
			int totalDays = weeks * 7;
			var failCounts = new Dictionary<string, int>(StringComparer.Ordinal);
			int rrCursor = 0;
			int shopCursor = 0;

			for (int d = 0; d < totalDays; d++) {
				var curDate = clock.CurrentDate;
				int today = LocalSceneRoomService.Day(curDate);
				bool closed = curDate.DayOfWeek == DayOfWeek.Sunday || PeriodHolidays.TradeClosed(curDate);
				// Probe raw OpenSets in the city's performance rooms regardless of whether a DJ call connects.
				foreach (var room in SceneRoomCatalog.ForPlace(city).Where(r => r.IsPerformance)) {
					foreach (var o in LocalSceneRoomService.OpenSets(room.Id, today + 1, today + 5))
						if (seenOpenSets5.Add($"{o.BillId}|{o.Hour}")) openSets5Days++;
					foreach (var o in LocalSceneRoomService.OpenSets(room.Id, today + 1, today + 14))
						if (seenOpenSets14.Add($"{o.BillId}|{o.Hour}")) openSets14Days++;
				}
				if (!closed) {
					// Queue one realistic shop reorder ring every Monday so missed orders are observable
					if (curDate.DayOfWeek == DayOfWeek.Monday && shops.Count > 0) {
						var sh = shops[0];
						sh.OnHand[recordId] = new PlayerDesk.ConsignmentLot { Placed = 10, Remaining = 2 };
						desk.QueueRingForChecks(sh, recordId);
						var ring = desk.PendingRingsForChecks.FirstOrDefault(r => r.StopId == sh.StopId && r.RecordId == recordId);
						if (ring != null) {
							ring.Day = today;
							ring.Tries = new List<int> { 10 * 60 + 20, 14 * 60 + 15 };
						}
					}

					int startHour = window == "evening" ? 17 : 10;
					int startMin = window == "evening" ? 30 : 5;
					clock.RestoreClock(curDate, startHour, startMin);

					sessions++;
					int sessionStartCards = desk.Rolodex.Count;
					int sessionStartDealer = shops.Count(s => desk.KnowsWhoReports(s.StopId));
					int sessionStartDance = danceLeads;
					int sessionStartShop = shopStockCalls;
					int sessionStartAdds = directSpinAdds;
					bool sessionActionable = false;
					int minutesBudget = 90;
					int startMinute = desk.NowMinute;
					int dialsToday = 0;

					// Build daily target list: prioritize unreached Rolodex cards with invitations, then round-robin directory
					var ordered = new List<RadioStation>();
					var cards = desk.Rolodex
						.Select(e => chart.GetRadioStation(e.stationId))
						.Where(s => s != null && desk.DialBlocked(s) == null)
						.ToList();
					ordered.AddRange(cards);
					for (int i = 0; i < pool.Count; i++) {
						var st = pool[(rrCursor + i) % pool.Count];
						if (!ordered.Any(x => x.stationId == st.stationId) && desk.DialBlocked(st) == null)
							ordered.Add(st);
					}
					if (pool.Count > 0) rrCursor = (rrCursor + 2) % pool.Count;

					foreach (var st in ordered) {
						if (dialsToday >= 5) break;
						if (desk.NowMinute - startMinute >= minutesBudget) break;
						if (desk.DialBlocked(st) != null) continue;

						bool wasReturn = desk.CurrentDjCard(st)?.mailingRecordId != null;
						int m0 = desk.NowMinute;
						var call = desk.DialStation(st.stationId, recordId, out string dialMsg);
						if (call == null) continue;

						dialsToday++;
						attempts++;
						bool hadNewNote = !string.IsNullOrEmpty(desk.PhoneNote(st.stationId).Note)
							|| desk.PhoneNote(st.stationId).RetryAt > 0
							|| (desk.CurrentDjCard(st)?.shiftKnown == true);
						if (hadNewNote) sessionActionable = true;

						if (call.stage == CallStage.NotConnected) {
							curNoContact++;
							if (curNoContact > maxNoContact) maxNoContact = curNoContact;
							string fk = call.failure.ToString();
							failCounts[fk] = failCounts.GetValueOrDefault(fk) + 1;
							desk.EndCall(call);
							phoneMinutes += Math.Max(0, desk.NowMinute - m0);
							continue;
						}

						// Connected!
						curNoContact = 0;
						connected++;
						if (wasReturn && call.transcript.Any(t => t.text != null && t.text.Contains("Thanks for calling back")))
							returnCallsAnswered++;
						sessionActionable = true;

						// Run primary ask + optional second distinct non-pitch ask
						bool pitchedThisCall = false;
						for (int step = 0; step < 2 && desk.ActiveCall == call; step++) {
							if (call.stage == CallStage.Resolved) {
								if (!desk.CanContinueCall(call)) break;
								desk.ContinueCall(call);
							}
							if (call.stage != CallStage.Open) break;

							var opts = desk.ApproachOptions(call);
							if (pitchedThisCall) {
								if (opts.Any(o => o.approach == RolodexApproach.PersonalPitch && o.enabled))
									repeatedAsks++;
							}

							CallOption pick = null;
							bool courtesyFirst = (dialsToday % 2 == 0) && step == 0;
							if (courtesyFirst) {
								bool preferDance = (dialsToday / 2) % 2 == 1;
								if (preferDance) {
									pick = opts.FirstOrDefault(o => o.approach == RolodexApproach.AskAboutDance && o.enabled);
									pick ??= opts.FirstOrDefault(o => o.approach == RolodexApproach.AskWhoStocksIt && o.enabled && dealerTiesLearned < shops.Count);
								} else {
									pick = opts.FirstOrDefault(o => o.approach == RolodexApproach.AskWhoStocksIt && o.enabled && dealerTiesLearned < shops.Count);
									pick ??= opts.FirstOrDefault(o => o.approach == RolodexApproach.AskAboutDance && o.enabled);
								}
							}
							if (pick == null && !pitchedThisCall) {
								pick = opts.FirstOrDefault(o => o.approach == RolodexApproach.PersonalPitch && o.enabled);
							}
							if (pick == null) {
								// Try non-pitch business: alternate dance referral and dealer tie
								pick = opts.FirstOrDefault(o => o.approach == RolodexApproach.AskAboutDance && o.enabled);
								pick ??= opts.FirstOrDefault(o => o.approach == RolodexApproach.AskWhoStocksIt && o.enabled && dealerTiesLearned < shops.Count);
							}
							if (pick == null) break;

							bool isPitch = pick.approach == RolodexApproach.PersonalPitch;
							if (pick.approach == RolodexApproach.AskAboutDance) danceAttempts++;
							desk.ChooseApproach(call, pick.approach, null, out string appMsg);
							if (isPitch) pitchedThisCall = true;
							if (pick.approach == RolodexApproach.AskWhoStocksIt && appMsg != null && appMsg.Contains("Dealer tie:"))
								sessionActionable = true;
							if (pick.approach == RolodexApproach.AskAboutDance && appMsg != null && appMsg.Contains("Dance lead:"))
								danceLeads++;

							if (call.stage == CallStage.Pushback) {
								var cOpts = desk.CounterOptions(call).Where(o => o.enabled).ToList();
								if (cOpts.Count > 0)
									desk.PlayCounter(call, cOpts[0].counter, out _);
							}

							if (isPitch) {
								var kind = call.lastOutcome?.Kind ?? CallOutcomeKind.None;
								if (kind == CallOutcomeKind.DirectSpinAdded) directSpinAdds++;
								else if (kind == CallOutcomeKind.MeetingAdvocacy) meetingOnly++;
								else if (kind == CallOutcomeKind.PitchPassed) pitchesPassed++;
							}
						}

						if (call.toll != null) totalTolls += call.toll.Cost;
						if (desk.ActiveCall == call) desk.EndCall(call);
						phoneMinutes += Math.Max(0, desk.NowMinute - m0);
					}

					// Try one shop stock call on weekdays during shop hours (day window always hits open shop; evening tests realism)
					if (shops.Count > 0 && d % 3 == 0) {
						var sh = shops[shopCursor % shops.Count];
						shopCursor++;
						float t0 = desk.UnbilledOfficeTolls;
						int sm0 = desk.NowMinute;
						if (desk.CallShopForStock(sh.StopId, out _)) {
							shopStockCalls++;
							sessionActionable = true;
							phoneMinutes += Math.Max(0, desk.NowMinute - sm0);
							float dt = desk.UnbilledOfficeTolls - t0;
							if (dt > 0f) totalTolls += dt;
						}
					}

					int sessionDealerNow = shops.Count(s => desk.KnowsWhoReports(s.StopId));
					if (desk.Rolodex.Count > sessionStartCards || sessionDealerNow > sessionStartDealer ||
						danceLeads > sessionStartDance || shopStockCalls > sessionStartShop)
						sessionActionable = true;

					// Check if any call actually gave actionable info when no DJ said yes
					if (directSpinAdds == sessionStartAdds) {
						sessionsWithNoYes++;
						if (sessionActionable) sessionsNoYesButActionable++;
					}
				}

				clock.EndDay();
				if (GetTree().Root.FindChild("MorningPaper", true, false) is Control paper) paper.Visible = false;
			}

			int actualAdds = chart.AllReporterStations.Count(s => chart.SpinTierOf(s.stationId, recordId) > SpinTier.None);
			int newCards = desk.Rolodex.Count - initialCards;
			dealerTiesLearned = shops.Count(s => desk.KnowsWhoReports(s.StopId)) - dealerTiesBefore;
			int missedOrders = desk.RingsMissed - totalOrdersMissedAtStart;
			int nonPitchCompleted = shopStockCalls + Math.Max(0, dealerTiesLearned) + danceLeads + returnCallsAnswered;
			int usableLeads = newCards + Math.Max(0, dealerTiesLearned) + danceLeads + shopStockCalls;
			double phoneHours = Math.Max(1e-6, phoneMinutes / 60.0);

			var row = new {
				city,
				mode,
				window,
				lines,
				weeks,
				attempts,
				connected,
				convPer5 = attempts > 0 ? Math.Round(5.0 * connected / attempts, 2) : 0.0,
				maxNoContact,
				phoneMinutes,
				newCards,
				dealerTiesLearned = Math.Max(0, dealerTiesLearned),
				danceAttempts,
				danceLeads,
				openSets5Days,
				openSets14Days,
				shopStockCalls,
				returnCallsAnswered,
				nonPitchCompleted,
				usableLeadsPerHr = Math.Round(usableLeads / phoneHours, 2),
				repeatedAsks,
				directSpinAdds,
				meetingOnly,
				pitchesPassed,
				actualAdds,
				missedOrders,
				tolls = Math.Round(totalTolls, 2),
				noYesSessions = sessionsWithNoYes,
				noYesActionable = sessionsNoYesButActionable,
				failures = failCounts,
				stranded = (connected == 0 && usableLeads == 0)
			};

			GD.Print("CENSUS_ROW " + JsonSerializer.Serialize(row));
			GetTree().Quit(0);
		} catch (Exception ex) {
			GD.PrintErr($"CENSUS_FAIL: {ex.Message}\n{ex.StackTrace}");
			GetTree().Quit(1);
		}
	}
}
