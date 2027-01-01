using System;
using System.Linq;
using System.Text.Json;
using Godot;

/// <summary>
/// The phone rings once (SimTools/OnboardingTutorialDirective.md §4c, T5 step 3), through the real desk.
///
/// A: a known shop's sold-out call goes on the line for tomorrow or later, never a Sunday, with a morning and an afternoon
///    try; queued twice it's still one call. Nothing is open yet.
/// B: on its day, waiting at the desk through the morning try answers it: it's open demand (THE PHONE, the stop row), it's
///    in the ledger, and no pink slip is made for it.
/// C: a second call, on its day, with him out at the station across both tries (a real 30-minute errand each time): the
///    morning try passes to the afternoon, the afternoon one is gone. No open call. At the shop's counter next, they say so
///    once, and only once.
/// D: a stranger shop that rings while he's out leaves nothing to mention; a station-added call rings once.
/// E: a day he ended at nine, at home, is a day by the phone: the call is answered at dawn.
/// F: a jock's call-back about a mailing: answered, he goes in the Rolodex; missed, he doesn't, and nothing says so.
/// G: the book's WAITING ON names the pre-order calls he set in motion, without a time.
///   --path . SimTools/PhoneChecks.tscn -- --seed=1001 --enable-genre-market-v2 --enable-artist-population-lifecycle
/// Prints PHONE_CHECKS_PASS / _FAIL.
/// </summary>
public partial class PhoneChecks : Node {
	private int checks;
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }

	/// <summary>Lines past the second, the attendant's board, a caller on hold, and long distance. Runs on captures of its
	/// own, at 10:05 on the same day, and moves no days.</summary>
	private void CheckSwitchboard(PlayerDesk desk, TimeManager clock, PlayerSaveData replay, System.Collections.Generic.List<PlayerDesk.PlayerStop> shops, string city) {
		string message;
		int today = LocalSceneRoomService.Day(clock.CurrentDate);
		var shop = shops[0];
		PlayerSaveData Office(Action<OfficeAccount> set, bool frontDesk = true) {
			clock.RestoreClock(clock.CurrentDate, 10, 5);
			Check(desk.RestoreState(replay, out message), "restore the office: " + message);
			var state = desk.CaptureState();
			state.PendingRings.Clear();
			state.InboundCalls.Clear();
			state.PressOrders.Clear();
			if (!frontDesk) { state.Secretary.Employee = null; state.Secretary.PaidThrough = null; }
			var account = state.Secretary.Account;
			account.Services = OfficePhoneService.SecondLine | OfficePhoneService.KeySet;
			account.PlantCall = null;
			account.Relief = null;
			account.PlantOnSecondLine = account.KeepOrderLineClear = false;
			account.LineOneUntil = account.LineTwoUntil = account.OwnerBusyUntil = 0;
			set(account);
			return state;
		}
		void Load(PlayerSaveData state) {
			clock.RestoreClock(clock.CurrentDate, 10, 5);
			Check(desk.RestoreState(state, out message), "restore the switchboard fixture: " + message);
		}
		int now = today * 1440 + 605;
		PendingRing Ring(int minute) {
			desk.QueueRingForChecks(shop, "chk_board");
			var ring = desk.PendingRingsForChecks.Single(r => r.RecordId == "chk_board");
			ring.Day = today;
			ring.Tries = new() { minute };
			return ring;
		}

		Check(PlayerDesk.PremisesLines(0) == 1 && PlayerDesk.PremisesLines(1) == 2 && PlayerDesk.PremisesLines(2) == 4 &&
			PlayerDesk.PremisesLines(3) == 6, "the room takes one line, the storefront two, the house four and the suite six");
		Load(Office(a => { }));
		desk.Label.cashReserves = 2000f;
		Check(!desk.SignPhoneServiceOrder(OfficePhoneService.ExtraLine, out _) && !desk.SignPhoneServiceOrder(OfficePhoneService.Board, out _),
			"the storefront takes no third line and no attendant's board");

		const OfficePhoneService suiteOrder = OfficePhoneService.ExtraLine | OfficePhoneService.Board;
		Load(Office(a => { a.Building = 3; a.ServiceOrder = new(suiteOrder, today); }));
		desk.Label.cashReserves = 2000f;
		float overhead = desk.OfficeMonthlyOverhead;
		Check(desk.PassTime(1, out message) && desk.OfficeLines == 3 && desk.OfficeBoard && desk.Label.cashReserves == 2000f - 140f &&
			desk.OfficeMonthlyOverhead == overhead + 39f, "a third line and a board cost $140 to connect and $39 a month");
		Check(desk.SignPhoneServiceOrder(OfficePhoneService.ExtraLine, out message), "a fourth line can be ordered after the third: " + message);
		Check(desk.RestoreState(desk.CaptureState(), out message) && desk.OfficeLines == 3 &&
			desk.Office.ServiceOrder.Services == OfficePhoneService.ExtraLine, "the extra line and the open order survive a reload");

		var threeLines = Office(a => { a.Building = 3; a.ExtraLines = 1; a.LineOneUntil = a.LineTwoUntil = now + 60; });
		Load(threeLines);
		Ring(606);
		int busy = desk.Office.BusyAttempts;
		Check(clock.SpendMinutes(3) && desk.Office.BusyAttempts == busy + 1 && !desk.HasOpenCall(shop.StopId, "chk_board"),
			"without hunting a busy listed number gives the shop a busy signal");
		threeLines.Secretary.Account.Services |= OfficePhoneService.Hunting;
		Load(threeLines);
		Ring(606);
		Check(clock.SpendMinutes(3) && desk.HasOpenCall(shop.StopId, "chk_board") && desk.OfficeLineBusy(3),
			"with hunting the call finds No. 3 and the front desk takes it");

		var clerkBusy = Office(a => {
			a.Building = 3;
			a.Crew.Clear();
			a.Crew.Add(new() { Role = OfficeRole.Distribution, Name = "Carl Dunn", Skills = new() { 50, 50, 50, 50, 50 },
				StartDay = today, PaidThrough = today + 7, Guarantee = 60f });
		});
		clerkBusy.Secretary.BusyUntil = now + 60;
		Load(clerkBusy);
		Ring(606);
		Check(clock.SpendMinutes(3) && !desk.HasOpenCall(shop.StopId, "chk_board"),
			"without a board a colleague can't reach the call while the front desk is talking");
		clerkBusy.Secretary.Account.Services |= OfficePhoneService.Board;
		Load(clerkBusy);
		Ring(606);
		Check(clock.SpendMinutes(3) && desk.HasOpenCall(shop.StopId, "chk_board") &&
			desk.SecretarySlips.Any(s => s.TakenBy == "Carl Dunn" && s.StopId == shop.StopId),
			"the board puts it through to the distribution man, who leaves the slip");

		var alone = Office(a => a.KeepOrderLineClear = true, frontDesk: false);
		Load(alone);
		Ring(605);
		int answered = desk.RingsAnswered;
		Check(desk.CallShopForStock(shop.StopId, out message) && desk.RingsAnswered == answered &&
			!desk.HasOpenCall(shop.StopId, "chk_board") && desk.Log.Take(6).Any(l => l.Contains("they hung up")),
			"a caller left holding through most of a fifteen-minute call hangs up: " + message);
		Load(alone);
		Ring(617);
		answered = desk.RingsAnswered;
		Check(desk.CallShopForStock(shop.StopId, out message) && desk.RingsAnswered == answered + 1 &&
			desk.HasOpenCall(shop.StopId, "chk_board") && desk.Office.OwnerBusyUntil == now + 20,
			"a caller who rings near the end holds, and is picked up when the owner hangs up");
		alone.Secretary.Account.Services = OfficePhoneService.SecondLine;
		Load(alone);
		Ring(617);
		Check(desk.CallShopForStock(shop.StopId, out message) && !desk.HasOpenCall(shop.StopId, "chk_board"),
			"with no key set there is no hold button, and the second call rings out");

		var other = DistanceModel.GetCityById("chicago");
		Check(other != null && desk.OfficeTollTo(city, 5) == 0f && desk.OfficeTollTo("cleveland", 5) == .75f &&
			desk.OfficeTollTo("chicago", 5) == 3f && desk.OfficeTollTo("nowhere-known", 3) == 1.8f,
			"across town is free, Cleveland bills the near rate from Detroit and Chicago the far one");
		clock.RestoreClock(clock.CurrentDate, 10, 5);
	}

	private void CheckPhoneBook(PlayerDesk desk, TimeManager clock, PlayerSaveData fixture,
			System.Collections.Generic.List<PlayerDesk.PlayerStop> shops, string city, string recordId) {
		string message;
		int Today() => LocalSceneRoomService.Day(clock.CurrentDate);
		T RoundTrip<T>(T value) => JsonSerializer.Deserialize<T>(
			JsonSerializer.Serialize(value, SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions);
		void Reset(int hour = 10, int minute = 5) {
			clock.RestoreClock(clock.CurrentDate, hour, minute);
			Check(desk.RestoreState(RoundTrip(fixture), out message), "restore phone book fixture: " + message);
			desk.Office.Tolls.Clear();
			desk.Office.StationCalls.Clear();
			desk.Office.Services = OfficePhoneService.SecondLine | OfficePhoneService.KeySet;
			desk.Office.LineOneUntil = desk.Office.LineTwoUntil = desk.Office.OwnerBusyUntil = desk.Office.OwnerCallUntil = desk.Office.OwnerHoldUntil = 0;
			desk.Label.cashReserves = 2000f;
		}
		bool MatchesDial(RadioStation s, int hour, ConnectFailure want) {
			int offset = desk.StationOffset(s);
			var dj = ChartManager.Instance.GetDeejay(s.leadDjId);
			if (dj == null) return false;
			int localHour = hour + offset;
			var shift = RolodexShifts.ShiftOf(dj);
			bool staffed = localHour >= 9 && localHour < 17 && localHour < 24 && clock.CurrentDate.DayOfWeek != DayOfWeek.Sunday && !PeriodHolidays.TradeClosed(clock.CurrentDate);
			bool present = RolodexShifts.ReachableAt(shift, localHour);
			string key = $"station-line|{desk.Label.labelId}|{s.stationId}|{Today()}|{localHour}|0";
			bool busy = Phrase.Unit(key + "|line") < .12;
			if (want == ConnectFailure.LineBusy) return (present || staffed) && busy;
			if (want == ConnectFailure.NoAnswer) return !present && !staffed;
			if (want == ConnectFailure.None) return present && !busy && !(localHour > RolodexShifts.ReachableWindow(shift).From && Phrase.Unit(key + "|air") < .18);
			if (want == ConnectFailure.OffShift) return !present && staffed && !busy;
			return false;
		}

		// 1. Directory coverage, out-of-town hour formatting, and deterministic exchange numbers.
		Reset();
		var allStations = desk.DirectoryStations().ToList();
		var localStation = allStations.FirstOrDefault(s => PlayerDesk.StationCity(s) == city);
		var chicago = allStations.FirstOrDefault(s => PlayerDesk.StationCity(s) == "chicago");
		Check(allStations.Count > 0 && localStation != null && chicago != null,
			$"directory lists local ({localStation?.callsign}) and out-of-town ({chicago?.callsign}) stations");
		Check(RolodexShifts.ClockLabel(24) == "12 AM" && RolodexShifts.ClockLabel(-1) == "11 PM",
			"out-of-town ClockLabel wraps past midnight cleanly");
		Check(desk.StationQuote(chicago).Contains("Long distance") && desk.StationQuote(chicago).Contains("hour there"),
			"out-of-town station quote shows long-distance rate and local hour: " + desk.StationQuote(chicago));
		Check(PlayerDesk.DirectoryNumber(chicago.stationId) == PlayerDesk.DirectoryNumber(chicago.stationId),
			"directory exchange numbers are stable");

		// 2. Saved marks survive save/load round-trip and toggle cleanly.
		desk.MarkNumber(chicago.stationId);
		Check(desk.PhoneNote(chicago.stationId).Marked, "marking saves the station on the call list");
		var markedSave = RoundTrip(desk.CaptureState());
		Check(desk.RestoreState(markedSave, out message) && desk.PhoneNote(chicago.stationId).Marked,
			"saved mark survives JSON reload");
		desk.MarkNumber(chicago.stationId);
		Check(!desk.PhoneNote(chicago.stationId).Marked, "marking again clears the mark");

		// 3. Cold pickup opens the conversation immediately and blocks repeat dials across reload.
		Reset();
		RadioStation coldTarget = null;
		int coldHour = 10;
		foreach (var s in allStations.Where(s => desk.CurrentDjCard(s) == null && PlayerDesk.StationCity(s) == city)) {
			for (int h = 9; h <= 20; h++) {
				var c = desk.BuildCallContext(new RolodexEntry { stationId = s.stationId, djId = s.leadDjId }, null);
				int localHour = h + desk.StationOffset(s);
				string key = $"station-line|{desk.Label.labelId}|{s.stationId}|{Today()}|{localHour}|0";
				bool busy = Phrase.Unit(key + "|line") < .12;
				bool air = localHour > RolodexShifts.ReachableWindow(c.shift).From && Phrase.Unit(key + "|air") < .18;
				double chance = .23 + c.instincts.TheStreet * .05 + c.rapport * .6 - c.djInfluence * .22 + desk.TradeAdConnectBonus();
				if (RolodexShifts.ReachableAt(c.shift, localHour) && !busy && !air && Phrase.Unit(key + "|desk") < Math.Clamp(chance, .08, .94)) {
					coldTarget = s; coldHour = h; break;
				}
			}
			if (coldTarget != null) break;
		}
		coldTarget ??= allStations.FirstOrDefault(s => desk.CurrentDjCard(s) == null);
		if (coldTarget != null) {
			Reset(coldHour, 5);
			var coldDj = ChartManager.Instance.GetDeejay(coldTarget.leadDjId);
			var shift = RolodexShifts.ShiftOf(coldDj);
			// Ensure we test an actual cold pickup even if no local station rolled under chance above.
			if (!desk.InRadioWindow(coldTarget, coldDj))
				clock.RestoreClock(clock.CurrentDate, RolodexShifts.ReachableWindow(shift).From - desk.StationOffset(coldTarget), 5);
			var coldCall = desk.DialStation(coldTarget.stationId, null, out message);
			if (coldCall?.failure == ConnectFailure.None) {
				Check(coldCall == desk.ActiveCall && coldCall.stage == CallStage.Open &&
					desk.CurrentDjCard(coldTarget) == coldCall.entry && coldCall.entry.displayName != coldTarget.callsign &&
					coldCall.entry.shiftKnown && desk.PhoneNote(coldTarget.stationId).Reached == coldCall.entry.djId,
					$"cold pickup opens conversation immediately with synthesized card ({coldCall.entry.displayName})");
				Check(desk.PlaceCall(coldCall.entry, null, out message) == null && message.Contains("Finish the current call"),
					"cannot redial while the cold conversation is open");
				desk.EndCall(coldCall);
				Check(desk.PlaceCall(coldCall.entry, null, out message) == null && message.Contains("spoken today"),
					"cannot redial immediately after hanging up a reached cold call");
				var reachedSave = RoundTrip(desk.CaptureState());
				Check(desk.RestoreState(reachedSave, out message) &&
					desk.DialStation(coldTarget.stationId, null, out message) == null && message.Contains("spoken today"),
					"same-day reached lock survives JSON reload");
			} else {
				GD.Print($"note: cold pickup scan hit {coldCall?.failure}; skipping cold-connect branch");
			}
		}

		// 4. Repeat dials: LineBusy/NoAnswer backoff, $0 toll on unanswered, 3-try cap, reload persistence, next-day reset.
		Reset();
		(RadioStation Station, int Hour)? busySpot = null;
		foreach (var s in allStations) {
			for (int h = 9; h <= 20; h++)
				if (MatchesDial(s, h, ConnectFailure.LineBusy)) { busySpot = (s, h); break; }
			if (busySpot != null) break;
		}
		Check(busySpot != null, "found a deterministic busy line window for repeat-dial check");
		clock.RestoreClock(clock.CurrentDate, busySpot.Value.Hour, 5);
		int busyNow = desk.NowMinute;
		int tollsBefore = desk.Office.Tolls.Count;
		var busyCall = desk.DialStation(busySpot.Value.Station.stationId, null, out message);
		Check(busyCall?.failure == ConnectFailure.LineBusy && desk.Office.Tolls.Count == tollsBefore &&
			desk.PhoneNote(busySpot.Value.Station.stationId).Attempts == 1 &&
			desk.NowMinute > busyNow &&
			desk.PhoneNote(busySpot.Value.Station.stationId).RetryAt == Today() * 1440 + desk.NowMinute + 10,
			"LineBusy charges no toll, counts 1 attempt, and sets +10 min retry after dial");
		desk.EndCall(busyCall);
		var busySave = RoundTrip(desk.CaptureState());
		Check(desk.RestoreState(busySave, out message) &&
			desk.DialStation(busySpot.Value.Station.stationId, null, out message) == null && message.Contains("Try after"),
			"busy retry backoff survives JSON reload and refuses premature redial");

		// 3-attempt daily cap survives reload and resets next day.
		Reset();
		desk.Office.StationCalls[chicago.stationId] = new(Day: Today(), Attempts: PlayerDesk.MaxStationDials);
		var capSave = RoundTrip(desk.CaptureState());
		Check(desk.RestoreState(capSave, out message) &&
			desk.DialStation(chicago.stationId, null, out message) == null && message.Contains("Three tries today"),
			"three-dial cap survives JSON reload and blocks a fourth dial");
		Check(!desk.WorkPhoneList(new[] { chicago.stationId }, 25, 3.60f, out message),
			"WorkPhoneList respects the daily dial cap");
		clock.RestoreClock(clock.CurrentDate.AddDays(1), 10, 5);
		Check(desk.DialBlockedAfterHangup(chicago) == null, "daily dial cap resets on the next day");

		// 5. Continuous call billing: out-of-town pickup + pitch + counter/resolve = ONE toll ticket at the continuous rate.
		Reset();
		var chiDj = ChartManager.Instance.GetDeejay(chicago.leadDjId);
		int chiCallHour = RolodexShifts.ReachableWindow(RolodexShifts.ShiftOf(chiDj)).From - desk.StationOffset(chicago);
		clock.RestoreClock(clock.CurrentDate, chiCallHour, 5);
		var chiCall = desk.DialStation(chicago.stationId, recordId, out message);
		if (chiCall != null) {
			bool answered = chiCall.failure is not (ConnectFailure.LineBusy or ConnectFailure.NoAnswer);
			if (!answered) {
				Check(desk.Office.Tolls.Count == 0, "unanswered long-distance dial writes no toll ticket");
			} else if (chiCall.failure != ConnectFailure.None) {
				Check(desk.Office.Tolls.Count == 1 && desk.Office.Tolls[0].Minutes == 1 &&
					Math.Abs(desk.Office.Tolls[0].Cost - PlayerDesk.OfficeFarToll(3)) < .001f,
					"answered screened/off-shift long-distance dial bills one opening 3-min block");
			} else {
				Check(desk.Office.Tolls.Count == 1 && chiCall.connectedMinutes == 1 &&
					Math.Abs(desk.Office.Tolls[0].Cost - PlayerDesk.OfficeFarToll(3)) < .001f,
					"long-distance connect starts one toll ticket at the opening 3-min block");
				desk.ChooseApproach(chiCall, RolodexApproach.PersonalPitch, null, out message);
				if (chiCall.stage == CallStage.Pushback) {
					var counter = desk.CounterOptions(chiCall).FirstOrDefault(o => o.enabled && !o.isBluff && o.counter != CallCounter.BackOff && o.counter != CallCounter.SuitUnderwrite)
						?? desk.CounterOptions(chiCall).First(o => o.counter == CallCounter.PressIt);
					desk.PlayCounter(chiCall, counter.counter, out message);
					Check(chiCall.stage == CallStage.Resolved && chiCall.connectedMinutes >= 6,
						$"long-distance pitch resolved as one call ({chiCall.connectedMinutes} connected min)");
					float expected = desk.OfficeTollTo("chicago", chiCall.connectedMinutes);
					float separate = PlayerDesk.OfficeFarToll(1) + PlayerDesk.OfficeFarToll(chiCall.connectedMinutes - 1);
					Check(desk.Office.Tolls.Count == 1 && desk.Office.Tolls[0].Minutes == chiCall.connectedMinutes &&
						Math.Abs(desk.Office.Tolls[0].Cost - expected) < .001f && expected < separate,
						$"entire conversation billed as ONE continuous ticket (${expected:F2}, not ${separate:F2})");
				}
			}
			desk.EndCall(chiCall);
		}
		// Force a guaranteed continuous-billing test through a fresh DJ card with an active mailing invitation (bypasses connect roll).
		Reset();
		if (!desk.Rolodex.Any(e => e.stationId == chicago.stationId)) {
			var withChi = desk.CaptureState();
			withChi.Rolodex.Add(new RolodexEntrySaveData { StationId = chicago.stationId, DjId = chicago.leadDjId, DisplayName = "Test Chi", StateOrdinal = (int)DiscoveryState.Introduced });
			Check(desk.RestoreState(withChi, out message), message);
		}
		var chiEntry = desk.Rolodex.First(e => e.stationId == chicago.stationId);
		chiEntry.mailingRecordId = recordId;
		desk.Office.StationCalls[chicago.stationId] = new(Day: Today(), ReturnUntilDay: Today() + 3);
		chiCallHour = RolodexShifts.ReachableWindow(RolodexShifts.ShiftOf(chiDj)).From - desk.StationOffset(chicago);
		clock.RestoreClock(clock.CurrentDate, chiCallHour, 5);
		var invitedCall = desk.PlaceCall(chiEntry, recordId, out message);
		Check(invitedCall?.stage == CallStage.Open && desk.Office.Tolls.Count == 1 && invitedCall.connectedMinutes == 1 &&
			Math.Abs(desk.Office.Tolls[0].Cost - 1.80f) < .001f,
			"guaranteed out-of-town call opens one $1.80 toll ticket");
		desk.ChooseApproach(invitedCall, RolodexApproach.PersonalPitch, null, out message);
		Check(invitedCall.stage == CallStage.Pushback, "out-of-town pitch reaches pushback");
		// Verify SuitUnderwrite refuses cleanly when cash is short without advancing or spending minutes.
		var underwrite = desk.CounterOptions(invitedCall).FirstOrDefault(o => o.counter == CallCounter.SuitUnderwrite);
		if (underwrite != null) {
			desk.Label.cashReserves = 0f;
			int minBefore = invitedCall.connectedMinutes;
			desk.PlayCounter(invitedCall, CallCounter.SuitUnderwrite, out message);
			Check(invitedCall.stage == CallStage.Pushback && invitedCall.connectedMinutes == minBefore,
				"SuitUnderwrite with no cash leaves pushback untouched");
			desk.Label.cashReserves = 2000f;
		}
		desk.PlayCounter(invitedCall, CallCounter.PressIt, out message);
		float continuousCost = desk.OfficeTollTo("chicago", invitedCall.connectedMinutes);
		float doubleBilled = PlayerDesk.OfficeFarToll(1) + PlayerDesk.OfficeFarToll(invitedCall.connectedMinutes - 1);
		Check(invitedCall.stage == CallStage.Resolved && desk.Office.Tolls.Count == 1 &&
			desk.Office.Tolls[0].Minutes == invitedCall.connectedMinutes && invitedCall.connectedMinutes == 6 &&
			Math.Abs(desk.Office.Tolls[0].Cost - continuousCost) < .001f && Math.Abs(continuousCost - 3.60f) < .001f &&
			continuousCost < doubleBilled,
			$"out-of-town 1+5 min conversation billed as one continuous $3.60 ticket (not ${doubleBilled:F2})");
		desk.EndCall(invitedCall);

		// 6. Replacement lead DJ does not inherit the old card's mailing invitation or reached status, while physical Attempts stay.
		Reset();
		var swapStation = chicago;
		string origLead = swapStation.leadDjId;
		if (!desk.Rolodex.Any(e => e.stationId == swapStation.stationId)) {
			var withSwap = desk.CaptureState();
			withSwap.Rolodex.Add(new RolodexEntrySaveData { StationId = swapStation.stationId, DjId = origLead, DisplayName = "Old Jock", StateOrdinal = (int)DiscoveryState.Known });
			Check(desk.RestoreState(withSwap, out message), message);
		}
		var oldCard = desk.Rolodex.First(e => e.stationId == swapStation.stationId);
		oldCard.mailingRecordId = recordId;
		desk.Office.StationCalls[swapStation.stationId] = new(Day: Today(), Attempts: 1, Reached: origLead, ReturnUntilDay: Today() + 3);
		string otherDj = localStation.leadDjId;
		try {
			swapStation.leadDjId = otherDj;
			Check(desk.CurrentDjCard(swapStation) == null &&
				desk.PlaceCall(oldCard, null, out message) == null && message.Contains("left the station") &&
				desk.DialBlockedAfterHangup(swapStation) == null && desk.PhoneNote(swapStation.stationId).Attempts == 1,
				"replacement lead DJ doesn't inherit old card or reached lock, while keeping station attempts");
		} finally {
			swapStation.leadDjId = origLead;
		}

		// 7. Shop stock call updates StockReport with $0 local toll and survives reload.
		Reset(10, 5);
		string stockShopId = shops[0].StopId;
		int tolls0 = desk.Office.Tolls.Count;
		Check(desk.CallShopForStock(stockShopId, out message) && desk.Office.Tolls.Count == tolls0 &&
			desk.StopsInCity(city).Single(s => s.StopId == stockShopId).StockReport?.ObservedDay == Today(),
			"local shop stock call records dated count with no toll: " + message);
		var stockSave = RoundTrip(desk.CaptureState());
		Check(desk.RestoreState(stockSave, out message) &&
			desk.StopsInCity(city).Single(s => s.StopId == stockShopId).StockReport?.ObservedDay == Today(),
			"shop stock report survives JSON reload");

		// 8. All Told Cut 1: truthful outcomes, safe fallbacks, delivery persistence, cooldowns, and typed episodes.
		Reset(10, 5);
		var tasteDj = new Deejay { djId = "chk_taste", archetype = DJArchetype.Tastemaker, taste = .8f };
		var tasteCtx = new RolodexCallContext {
			dj = tasteDj, tier = RapportTier.Stranger, shift = Daypart.Overnight,
			inPerson = false, recordOriginality = .9f, isServiced = true,
			baseRecord = ChartManager.Instance.GetRecordRuntimeData(recordId).baseRecord,
		};
		string tasteDelivery = RolodexDelivery.AssignFor(tasteDj);
		// Every MeetingOnly line — even for a NightShift DJ — must never promise a spin or "tonight".
		var seenMeet = new System.Collections.Generic.List<string>();
		for (int i = 0; i < 6; i++) {
			var sel = RolodexFragments.Select(RolodexSceneBeat.Success, tasteCtx, $"meet|{i}",
				outcome: FragmentOutcome.MeetingOnly, deliveryId: tasteDelivery, speakerRecent: seenMeet);
			Check(sel.HasValue && !sel.Value.Text.Contains("spin", StringComparison.OrdinalIgnoreCase) &&
				!sel.Value.Text.Contains("tonight", StringComparison.OrdinalIgnoreCase) &&
				!sel.Value.Text.Contains("Midnight", StringComparison.OrdinalIgnoreCase) &&
				!sel.Value.Text.Contains("cue it up", StringComparison.OrdinalIgnoreCase),
				$"MeetingOnly line never promises a spin ({sel?.Id})");
			seenMeet.Add(sel.Value.Id);
		}
		var spinAdded = RolodexFragments.Select(RolodexSceneBeat.Success, tasteCtx, "spin|1",
			outcome: FragmentOutcome.DirectSpinAdded, deliveryId: tasteDelivery);
		var spinAlready = RolodexFragments.Select(RolodexSceneBeat.Success, tasteCtx, "already|1",
			outcome: FragmentOutcome.DirectSpinAlreadyOn, deliveryId: tasteDelivery);
		var flipWin = RolodexFragments.Select(RolodexSceneBeat.Success, tasteCtx, "flip|1",
			outcome: FragmentOutcome.FlipAdvocacy, deliveryId: tasteDelivery);
		Check(spinAdded.HasValue && !spinAdded.Value.Text.Contains("meeting", StringComparison.OrdinalIgnoreCase),
			$"DirectSpinAdded never mentions a meeting ({spinAdded?.Id})");
		Check(spinAlready.HasValue && spinAlready.Value.Text.Contains("already", StringComparison.OrdinalIgnoreCase),
			$"DirectSpinAlreadyOn acknowledges existing rotation ({spinAlready?.Id})");
		Check(flipWin.HasValue && !flipWin.Value.Text.Contains("spin", StringComparison.OrdinalIgnoreCase),
			$"FlipAdvocacy never claims a plug-side spin ({flipWin?.Id})");

		// Fallback objections never fabricate record counts or claim a recognized act is unknown.
		var fullFallback = RolodexFragments.Select(RolodexSceneBeat.Pushback, tasteCtx, "fb|full",
			objection: Objection.PlaylistFull, fallbackObjection: true);
		var unkFallback = RolodexFragments.Select(RolodexSceneBeat.Pushback, tasteCtx, "fb|unk",
			objection: Objection.UnknownArtist, fallbackObjection: true);
		Check(fullFallback.HasValue && !fullFallback.Value.Text.Contains("thirty-five", StringComparison.OrdinalIgnoreCase),
			$"PlaylistFull fallback invents no record count ({fullFallback?.Id})");
		Check(unkFallback.HasValue && !unkFallback.Value.Text.Contains("Never heard", StringComparison.OrdinalIgnoreCase) &&
			!unkFallback.Value.Text.Contains("Who is this act", StringComparison.OrdinalIgnoreCase),
			$"UnknownArtist fallback fits a recognized act ({unkFallback?.Id})");

		// Opening cooldown rotates away from repeating the same cold Tastemaker line.
		var open1 = RolodexFragments.Select(RolodexSceneBeat.Opening, tasteCtx, "op|1",
			deliveryId: tasteDelivery, speakerRecent: new System.Collections.Generic.List<string>(), deskRecent: new System.Collections.Generic.List<string>());
		var open2 = RolodexFragments.Select(RolodexSceneBeat.Opening, tasteCtx, "op|1",
			deliveryId: tasteDelivery, speakerRecent: new[] { open1.Value.Id }, deskRecent: new[] { open1.Value.Id, "fam:" + open1.Value.Family });
		Check(open1.HasValue && open2.HasValue && open1.Value.Id != open2.Value.Id,
			$"Opening cooldown rotates away from repeats ({open1?.Id} -> {open2?.Id})");

		// Live low-autonomy pitch records a typed CallOutcome, episode, exposure history, preserves deliveryId across Boss Radio conversion, and survives JSON reload.
		Reset(10, 5);
		float origAutonomy = chicago.djAutonomy;
		DJArchetype origArch = chiDj.archetype;
		float origTaste = chiDj.taste;
		if (!desk.Rolodex.Any(e => e.stationId == chicago.stationId)) {
			var withLow = desk.CaptureState();
			withLow.Rolodex.Add(new RolodexEntrySaveData { StationId = chicago.stationId, DjId = chicago.leadDjId, DisplayName = "Boss Test", StateOrdinal = (int)DiscoveryState.Introduced });
			Check(desk.RestoreState(withLow, out message), message);
		}
		var lowEntry = desk.Rolodex.First(e => e.stationId == chicago.stationId);
		lowEntry.deliveryId = RolodexDelivery.AssignFor(new Deejay { djId = chicago.leadDjId, archetype = DJArchetype.Personality });
		string savedDelivery = lowEntry.deliveryId;
		lowEntry.mailingRecordId = recordId;
		desk.Office.StationCalls[chicago.stationId] = new(Day: Today(), ReturnUntilDay: Today() + 3);
		try {
			chicago.djAutonomy = 0.10f;
			chiDj.archetype = DJArchetype.CompanyMan;
			clock.RestoreClock(clock.CurrentDate, RolodexShifts.ReachableWindow(RolodexShifts.ShiftOf(chiDj)).From - desk.StationOffset(chicago), 5);
			var bossCall = desk.PlaceCall(lowEntry, recordId, out message);
			Check(bossCall?.stage == CallStage.Open && bossCall.entry.deliveryId == savedDelivery,
				$"deliveryId ({savedDelivery}) survives Boss Radio archetype conversion");
			desk.ChooseApproach(bossCall, RolodexApproach.PersonalPitch, null, out message);
			desk.PlayCounter(bossCall, CallCounter.PressIt, out message);
			Check(bossCall.lastOutcome != null &&
				bossCall.lastOutcome.Kind is CallOutcomeKind.MeetingAdvocacy or CallOutcomeKind.PitchPassed or CallOutcomeKind.NotServiced &&
				bossCall.entry.episodes.Count > 0 && bossCall.entry.recentLineIds.Count > 0 &&
				desk.Office.RecentDialogueIds.Count > 0,
				$"live call records typed outcome ({bossCall.lastOutcome?.Kind}), episode, and exposure history");
			if (bossCall.lastOutcome.Kind == CallOutcomeKind.MeetingAdvocacy) {
				var succLines = bossCall.transcript.Where(l => l.beat == RolodexSceneBeat.Success).ToList();
				Check(succLines.Count > 0 && succLines.All(l => !l.text.Contains("tonight", StringComparison.OrdinalIgnoreCase)),
					"low-autonomy meeting win never claims a spin tonight");
			}
			desk.EndCall(bossCall);
			var epSave = RoundTrip(desk.CaptureState());
			Check(desk.RestoreState(epSave, out message), message);
			var reloadedLow = desk.Rolodex.First(e => e.stationId == chicago.stationId);
			Check(reloadedLow.deliveryId == savedDelivery && reloadedLow.episodes.Count > 0 &&
				reloadedLow.recentLineIds.Count > 0 && desk.Office.RecentDialogueIds.Count > 0,
				"deliveryId, episodes, and exposure rings survive JSON reload");
			// Old saves without new fields load cleanly with empty defaults.
			var legacySave = RoundTrip(desk.CaptureState());
			legacySave.Secretary.Account.RecentDialogueIds = null;
			foreach (var r in legacySave.Rolodex) { r.DeliveryId = null; r.RecentLineIds = null; r.Episodes = null; }
			Check(desk.RestoreState(legacySave, out message) && desk.Office.RecentDialogueIds != null &&
				desk.Rolodex.First(e => e.stationId == chicago.stationId).episodes != null,
				"legacy save without All Told fields loads cleanly with empty defaults");
		} finally {
			chicago.djAutonomy = origAutonomy;
			chiDj.archetype = origArch;
			chiDj.taste = origTaste;
		}

		// 9. All Told Cut 2: JSON exchange catalog lint, once-per-career town seed, all 3 settlement returns, caught bluff return, and zero-cost aside.
		var lintErrors = RadioExchangeCatalog.Lint();
		Check(lintErrors.Count == 0, "RadioExchangeCatalog.Lint() passes with zero errors: " + string.Join("; ", lintErrors));

		// Seed check: only performs + honest SuitNumbers + DirectSpinAdded + 201..999 units plants imaginary_town, once per career.
		var snapBase = new RadioExchangeCatalog.ExchangeSnapshot(
			DeliveryId: "performs", HasRecord: true, HeardAndLiked: true, AddedToRotation: true,
			HonestSuitNumbers: true, UnitsTotal: 312, AsideUsed: false, TradePickCount: 0,
			UnacknowledgedFlopThisCall: false, HasPriorPrivateOpinion: false,
			TheyOweYou: false, WasAutonomousNowSheet: false,
			OnceOnlyUsed: Array.Empty<string>(), Episodes: Array.Empty<RolodexEntry.CallEpisode>(),
			RecordTitle: _ => "Borrowed Car");
		var townSeed = RadioExchangeCatalog.SelectAfterResult(snapBase);
		Check(townSeed?.Id == "town.seed.add.v1" && townSeed.Remember == "town" && townSeed.Lines.Any(l => l.Text.Contains("All Told")),
			"imaginary_town seed fires for performs + honest SuitNumbers + DirectSpinAdded at 312 units");
		Check(RadioExchangeCatalog.SelectAfterResult(snapBase with { OnceOnlyUsed = new[] { "imaginary_town" } }) == null,
			"imaginary_town is capped once per career");
		Check(RadioExchangeCatalog.SelectAfterResult(snapBase with { AddedToRotation = false }) == null &&
			RadioExchangeCatalog.SelectAfterResult(snapBase with { HonestSuitNumbers = false }) == null &&
			RadioExchangeCatalog.SelectAfterResult(snapBase with { DeliveryId = "ledger" }) == null &&
			RadioExchangeCatalog.SelectAfterResult(snapBase with { UnitsTotal = 150 }) == null,
			"imaginary_town refuses meeting-only, bluff, non-performs delivery, or out-of-range units");

		// All 3 settlement returns (hit 612/+300, neutral 421/+109, flop 329/+17) + caught bluff return + trade pick pattern.
		RolodexEntry.CallEpisode SettledEp(CallOutcomeKind k, long moved, long total, string motif = "town") => new() {
			eventId = $"ep|{k}|{moved}", recordId = recordId, settled = true, acknowledged = false,
			outcomeOrdinal = (int)k, movedUnits = moved, unitsAtPitch = 312, unitsDisclosed = total, motifId = motif,
		};
		var hitRet = RadioExchangeCatalog.SelectOpeningReturn(snapBase with { Episodes = new[] { SettledEp(CallOutcomeKind.FavorGranted, 300, 612) } });
		var holdRet = RadioExchangeCatalog.SelectOpeningReturn(snapBase with { Episodes = new[] { SettledEp(CallOutcomeKind.None, 109, 421) } });
		var flopRet = RadioExchangeCatalog.SelectOpeningReturn(snapBase with { Episodes = new[] { SettledEp(CallOutcomeKind.PitchPassed, 17, 329) } });
		var noTownFlop = RadioExchangeCatalog.SelectOpeningReturn(snapBase with { Episodes = new[] { SettledEp(CallOutcomeKind.PitchPassed, 17, 329, motif: null) } });
		Check(hitRet?.Id == "town.return.grew.v1" && hitRet.Lines.Any(l => l.Text.Contains("second stoplight")),
			"612-copy settlement returns the second-stoplight line");
		Check(holdRet?.Id == "town.return.held.v1" && holdRet.Lines.Any(l => l.Text.Contains("109")),
			"421-copy settlement returns the real 109-copy delta");
		Check(flopRet?.Id == "town.return.stalled.v1",
			"329-copy town settlement returns the stalled town beat");
		Check(noTownFlop?.Id == "stake.flop.general.v1" && noTownFlop.Lines.Any(l => l.Text.Contains("17")),
			"non-town flop settlement uses the factual stake return with real delta (17)");
		var bluffRet = RadioExchangeCatalog.SelectOpeningReturn(snapBase with {
			Episodes = new[] { new RolodexEntry.CallEpisode { eventId = "ep|bluff", bluffCaught = true, acknowledged = false } }
		});
		Check(bluffRet?.Id == "bluff.return.call_letters.v1",
			"caught bluff triggers call-letters opening return");
		var patternRet = RadioExchangeCatalog.SelectOpeningReturn(snapBase with { TradePickCount = 2 });
		Check(patternRet?.Id == "pattern.trade_pick.v1",
			"two honest trade picks trigger pattern recognition opening");

		// A settled pitch is answered about itself, whatever else is also true: a favour owed, a lobby visit, a Boss conversion, two trade picks.
		foreach (var (kind, moved, id) in new[] { (CallOutcomeKind.FavorGranted, 300L, "stake.hit.general.v1"),
				(CallOutcomeKind.None, 109L, "stake.neutral.general.v1"), (CallOutcomeKind.PitchPassed, 17L, "stake.flop.general.v1") }) {
			var plain = snapBase with { Episodes = new[] { SettledEp(kind, moved, 312 + moved, motif: null) } };
			foreach (var (why, snap) in new[] { ("a favour owed", plain with { TheyOweYou = true }), ("a lobby visit", plain with { InPerson = true }),
					("a Boss conversion", plain with { WasAutonomousNowSheet = true }), ("two trade picks", plain with { TradePickCount = 2 }),
					("all four", plain with { TheyOweYou = true, InPerson = true, WasAutonomousNowSheet = true, TradePickCount = 2 }) })
				Check(RadioExchangeCatalog.SelectOpeningReturn(snap)?.Id == id, $"{id} still plays with {why} standing");
		}
		Check(RadioExchangeCatalog.SelectOpeningReturn(snapBase with { TradePickCount = 2, TheyOweYou = true })?.Id == "pattern.trade_pick.v1",
			"two trade picks are noticed even when he owes a favour");
		var metAndSettled = SettledEp(CallOutcomeKind.PitchPassed, 17, 329, motif: null);
		Check(RadioExchangeCatalog.SelectOpeningReturn(snapBase with { InPerson = true, Episodes = new[] {
				new RolodexEntry.CallEpisode { eventId = "ep|met", motifId = "face_to_face", acknowledged = true }, metAndSettled } })?.Id == "stake.flop.general.v1",
			"a second lobby visit after a flop never opens as if he had not met you");

		// The return question is about the record he privately liked, and is asked once.
		RolodexEntry.CallEpisode Opinion(string rec, string motif = "private_opinion") => new() { eventId = $"op|{motif}|{rec}", recordId = rec, motifId = motif, acknowledged = true };
		RolodexEntry.CallEpisode Flop(string rec) => new() { eventId = $"flop|{rec}", recordId = rec, settled = true, acknowledged = true, outcomeOrdinal = (int)CallOutcomeKind.PitchPassed, movedUnits = 5 };
		RadioExchangeCatalog.RealizedExchange Aside(params RolodexEntry.CallEpisode[] eps) =>
			RadioExchangeCatalog.SelectAside(snapBase with { HeardAndLiked = false, HasPriorPrivateOpinion = true, Episodes = eps, RecordTitle = id => "T-" + id });
		Check(Aside(Opinion("a"), Flop("b")) == null, "his opinion of one record is not asked about after another one flopped");
		var both = Aside(Opinion("a"), Flop("a"), Flop("b"));
		Check(both?.Id == "aside.return_opinion.v1" && both.TargetEventId == "flop|a" && both.OptionLabel.Contains("T-a") && both.Lines[0].Text.Contains("T-a"),
			"the return question names the record he liked, even when another flopped later");
		Check(Aside(Flop("a"), Opinion("a")) == null, "an opinion given after the flop has nothing to return to");
		Check(Aside(Opinion("a"), Flop("a"), Opinion("a", "private_opinion_return")) == null, "the return question is asked once per record");

		// Liking takes hearing it, and hearing it is not liking it.
		var heardCtx = new RolodexCallContext { baseRecord = new Record { recordId = "chk_heard" }, recordHook = .9f, recordProduction = .9f, djTaste = .9f, djGenreAffinity = 1f };
		var heardEntry = new RolodexEntry();
		Check(!PlayerDesk.HeardAndLiked(heardCtx, heardEntry), "a DJ who was never sent or played the record has no opinion of it");
		heardEntry.acetatesPlayed.Add("chk_heard");
		Check(PlayerDesk.HeardAndLiked(heardCtx, heardEntry), "a strong acetate he heard is one he likes");
		heardCtx.recordHook = heardCtx.recordProduction = .4f;
		Check(!PlayerDesk.HeardAndLiked(heardCtx, heardEntry), "an acetate he heard and rated weak is not one he likes");
		heardEntry.acetatesPlayed.Clear(); heardCtx.isServiced = true; heardCtx.recordHook = heardCtx.recordProduction = .9f;
		Check(PlayerDesk.HeardAndLiked(heardCtx, heardEntry), "a strong record he has a copy of is one he likes");

		// Live zero-cost aside + persistence + return opinion after burn.
		Reset(10, 5);
		var asideRecord = ChartManager.Instance.GetRecordRuntimeData(recordId).baseRecord;
		float origHook = asideRecord.hookStrength, origProduction = asideRecord.productionQuality, origTaste2 = chiDj.taste;
		if (!desk.Rolodex.Any(e => e.stationId == chicago.stationId)) {
			var withAside = desk.CaptureState();
			withAside.Rolodex.Add(new RolodexEntrySaveData { StationId = chicago.stationId, DjId = chicago.leadDjId, DisplayName = "Aside Test", StateOrdinal = (int)DiscoveryState.Introduced });
			Check(desk.RestoreState(withAside, out message), message);
		}
		var asideEntry = desk.Rolodex.First(e => e.stationId == chicago.stationId);
		asideEntry.mailingRecordId = recordId;
		desk.Office.StationCalls[chicago.stationId] = new(Day: Today(), ReturnUntilDay: Today() + 3);
		try {
			asideRecord.hookStrength = asideRecord.productionQuality = 0.99f;
			chiDj.taste = 0.9f;
			asideEntry.acetatesPlayed.Remove(recordId);
			clock.RestoreClock(clock.CurrentDate, RolodexShifts.ReachableWindow(RolodexShifts.ShiftOf(chiDj)).From - desk.StationOffset(chicago), 5);
			var asideCall = desk.PlaceCall(asideEntry, recordId, out message);
			Check(asideCall?.stage == CallStage.Open, "opened call for private-opinion aside check");
			if (!desk.IsServiced(recordId, chicago.stationId))
				Check(desk.AvailableAside(asideCall) == null, "no private opinion is offered on a record he was never sent");
			asideEntry.acetatesPlayed.Add(recordId);
			var offered = desk.AvailableAside(asideCall);
			Check(offered?.Id == "aside.own_opinion.v1", "private opinion aside is offered on liked/acetate record");
			int minBefore = desk.NowMinute;
			float cashBefore = desk.Label.cashReserves;
			float modBefore = asideCall.chanceModifier;
			Check(desk.PlayAside(asideCall, offered.Id, out message) &&
				desk.NowMinute == minBefore && desk.Label.cashReserves == cashBefore &&
				asideCall.chanceModifier == modBefore && asideCall.asideUsed &&
				!desk.PlayAside(asideCall, offered.Id, out _) && desk.AvailableAside(asideCall) == null,
				"aside costs 0 minutes, 0 cash, 0 chance bonus, and cannot fire twice");
			desk.EndCall(asideCall);

			// Reload and mark a flop settled -> return opinion aside unlocks even while professionallyBurned.
			var asideSave = RoundTrip(desk.CaptureState());
			Check(desk.RestoreState(asideSave, out message), message);
			var reloadedAside = desk.Rolodex.First(e => e.stationId == chicago.stationId);
			Check(reloadedAside.episodes.Any(ep => ep.motifId == "private_opinion"),
				"private_opinion memory survives JSON reload");
			reloadedAside.professionallyBurned = true;
			reloadedAside.episodes.Add(SettledEp(CallOutcomeKind.PitchPassed, 17, 329, motif: null));
			reloadedAside.mailingRecordId = recordId;
			desk.Office.StationCalls[chicago.stationId] = new(Day: Today(), ReturnUntilDay: Today() + 3);
			desk.Office.OwnerBusyUntil = desk.Office.OwnerCallUntil = desk.Office.LineOneUntil = desk.Office.LineTwoUntil = 0;
			clock.RestoreClock(clock.CurrentDate, RolodexShifts.ReachableWindow(RolodexShifts.ShiftOf(chiDj)).From - desk.StationOffset(chicago), 15);
			var returnCall = desk.PlaceCall(reloadedAside, recordId, out message);
			Check(returnCall?.stage == CallStage.Open, "second call opened for return opinion aside: " + message);
			var returnAside = desk.AvailableAside(returnCall);
			Check(returnAside?.Id == "aside.return_opinion.v1",
				$"return opinion aside unlocks after a settled flop even when professionally burned (got {returnAside?.Id})");
			Check(desk.PlayAside(returnCall, returnAside.Id, out message) &&
				reloadedAside.episodes.Any(ep => ep.motifId == "private_opinion_return" && ep.recordId == recordId),
				"asking the return question is remembered against that record");
			desk.EndCall(returnCall);

			// Acknowledged settled return does not repeat on the next call.
			var ackSave = RoundTrip(desk.CaptureState());
			Check(desk.RestoreState(ackSave, out message), message);
			var afterAck = desk.Rolodex.First(e => e.stationId == chicago.stationId);
			afterAck.episodes.Clear();
			afterAck.episodes.Add(SettledEp(CallOutcomeKind.PitchPassed, 17, 329, motif: "town"));
			afterAck.mailingRecordId = null;
			desk.Office.StationCalls[chicago.stationId] = new(Day: Today(), ReturnUntilDay: Today() + 3);
			var nextRet = RadioExchangeCatalog.SelectOpeningReturn(new RadioExchangeCatalog.ExchangeSnapshot(
				DeliveryId: afterAck.deliveryId, HasRecord: true, HeardAndLiked: true, AddedToRotation: false,
				HonestSuitNumbers: false, UnitsTotal: 329, AsideUsed: false, TradePickCount: 0,
				UnacknowledgedFlopThisCall: false, HasPriorPrivateOpinion: true,
				TheyOweYou: false, WasAutonomousNowSheet: false,
				OnceOnlyUsed: desk.Office.OnceOnlyDialogueIds, Episodes: afterAck.episodes,
				RecordTitle: id => desk.TitleForRecord(id)));
			Check(nextRet?.Id == "town.return.stalled.v1", "unacknowledged settled town flop triggers once");
			afterAck.episodes[^1].acknowledged = true;
			var afterAckRet = RadioExchangeCatalog.SelectOpeningReturn(new RadioExchangeCatalog.ExchangeSnapshot(
				DeliveryId: afterAck.deliveryId, HasRecord: true, HeardAndLiked: true, AddedToRotation: false,
				HonestSuitNumbers: false, UnitsTotal: 329, AsideUsed: false, TradePickCount: 0,
				UnacknowledgedFlopThisCall: false, HasPriorPrivateOpinion: true,
				TheyOweYou: false, WasAutonomousNowSheet: false,
				OnceOnlyUsed: desk.Office.OnceOnlyDialogueIds, Episodes: afterAck.episodes,
				RecordTitle: id => desk.TitleForRecord(id)));
			Check(afterAckRet == null, "acknowledged settled return stays quiet on subsequent calls");

			// 10. All Told Cut 3: favor-due opening, Boss conversion line, kept/expired appointments, and 100-career x 30-call fatigue census.
			var cut3Snap = new RadioExchangeCatalog.ExchangeSnapshot(
				DeliveryId: "performs", HasRecord: true, HeardAndLiked: false, AddedToRotation: false,
				HonestSuitNumbers: false, UnitsTotal: 100, AsideUsed: false, TradePickCount: 0,
				UnacknowledgedFlopThisCall: false, HasPriorPrivateOpinion: false,
				TheyOweYou: true, WasAutonomousNowSheet: false,
				OnceOnlyUsed: Array.Empty<string>(), Episodes: Array.Empty<RolodexEntry.CallEpisode>(),
				RecordTitle: _ => "Rack Test Single");
			Check(RadioExchangeCatalog.SelectOpeningReturn(cut3Snap)?.Id == "favor.due.opening.v1",
				"favor-due opening triggers when theyOweYou and no higher-priority return stands");
			Check(RadioExchangeCatalog.SelectOpeningReturn(cut3Snap with { WasAutonomousNowSheet = true })?.Id == "conversion.boss_radio.v1",
				"Boss conversion line triggers when a formerly autonomous DJ now runs off the sheet");
			Check(RadioExchangeCatalog.SelectOpeningReturn(cut3Snap with {
				Episodes = new[] { new RolodexEntry.CallEpisode { eventId = "ak", motifId = "appointment_kept", acknowledged = false } }
			})?.Id == "appt.kept.opening.v1", "kept in-person appointment triggers 'Heavy?' opening");
			Check(RadioExchangeCatalog.SelectOpeningReturn(cut3Snap with {
				Episodes = new[] { new RolodexEntry.CallEpisode { eventId = "ae", motifId = "appointment_expired", acknowledged = false } }
			})?.Id == "appt.expired.opening.v1", "expired appointment triggers mail-instead opening");

			// 100 careers x 30 connected calls fatigue & safety census.
			var archetypes = Enum.GetValues<DJArchetype>();
			var tiers = new[] { RapportTier.Stranger, RapportTier.Cold, RapportTier.Acquaintance, RapportTier.Friendly, RapportTier.Warm, RapportTier.Loyal };
			var objections = new[] { Objection.NotServiced, Objection.FormatShutOut, Objection.ProductionRough, Objection.NoLocalAudience,
				Objection.UnknownArtist, Objection.NoSalesSupport, Objection.ManagerHeat, Objection.WhatsInItForMe, Objection.YouBurnedMeBefore, Objection.PlaylistFull };
			var outcomes = new[] { FragmentOutcome.DirectSpinAdded, FragmentOutcome.DirectSpinAlreadyOn, FragmentOutcome.MeetingOnly,
				FragmentOutcome.FlipAdvocacy, FragmentOutcome.PitchPassed, FragmentOutcome.FlipPassed };
			var testRec = ChartManager.Instance.GetRecordRuntimeData(recordId).baseRecord;
			int totalBeats = 0, omissions = 0, unearned = 0, exhausted = 0;
			int optTotal = 0, optRepeats8 = 0;
			for (int career = 0; career < 100; career++) {
				var deskRecent = new System.Collections.Generic.List<string>();
				var speakerRecent = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<string>>();
				var recentOptIds = new System.Collections.Generic.Queue<string>();
				var focusArch = archetypes[career % archetypes.Length];
				for (int callIdx = 0; callIdx < 30; callIdx++) {
					string spk = callIdx < 10 ? $"c{career}_same" : $"c{career}_s{callIdx}";
					var arch = callIdx < 20 ? focusArch : archetypes[(career + callIdx) % archetypes.Length];
					var tier = callIdx < 10 ? tiers[Math.Min(tiers.Length - 1, callIdx / 2)] : callIdx < 20 ? RapportTier.Stranger : tiers[(career + callIdx) % tiers.Length];
					var shift = (career + callIdx) % 3 == 0 ? Daypart.Overnight : Daypart.Midday;
					bool inPerson = (callIdx % 7 == 0);
					var dj = new Deejay { djId = spk, archetype = arch, taste = 0.6f, suspicion = 0.6f };
					string deliv = RolodexDelivery.AssignFor(dj);
					var ctx = new RolodexCallContext {
						dj = dj, tier = tier, shift = shift, inPerson = inPerson,
						baseRecord = testRec, isServiced = true, salesSupport = 0.2f, recordOriginality = 0.8f,
					};
					if (!speakerRecent.TryGetValue(spk, out var spkList))
						speakerRecent[spk] = spkList = new();
					var callExp = new System.Collections.Generic.List<string>();
					void Step(RolodexSceneBeat beat, Objection obj = Objection.None, FragmentOutcome fout = FragmentOutcome.Any, bool fb = false, bool optional = false) {
						totalBeats++;
						var sel = RolodexFragments.Select(beat, ctx, $"c{career}|{callIdx}|{beat}|{obj}|{fout}", obj, fout, fb, deliv, callExp, spkList, deskRecent);
						if (!sel.HasValue) { omissions++; return; }
						if (sel.Value.Exhausted) exhausted++;
						if (optional) {
							optTotal++;
							if (recentOptIds.Contains(sel.Value.Id)) optRepeats8++;
							recentOptIds.Enqueue(sel.Value.Id);
							while (recentOptIds.Count > 8) recentOptIds.Dequeue();
						}
						if (fout == FragmentOutcome.MeetingOnly && (sel.Value.Text.Contains("spin", StringComparison.OrdinalIgnoreCase) || sel.Value.Text.Contains("tonight", StringComparison.OrdinalIgnoreCase))) unearned++;
						if (fout == FragmentOutcome.FlipAdvocacy && sel.Value.Text.Contains("spin", StringComparison.OrdinalIgnoreCase)) unearned++;
						if (fb && obj == Objection.PlaylistFull && sel.Value.Text.Contains("thirty-five", StringComparison.OrdinalIgnoreCase)) unearned++;
						if (fb && obj == Objection.UnknownArtist && sel.Value.Text.Contains("Never heard", StringComparison.OrdinalIgnoreCase)) unearned++;
						callExp.Add(sel.Value.Id);
						spkList.Add(sel.Value.Id);
						if (spkList.Count > PlayerDesk.SpeakerRecentLineCap) spkList.RemoveAt(0);
						deskRecent.Add(sel.Value.Id);
						deskRecent.Add("fam:" + sel.Value.Family);
						if (deskRecent.Count > PlayerDesk.DeskRecentDialogueCap) deskRecent.RemoveRange(0, deskRecent.Count - PlayerDesk.DeskRecentDialogueCap);
					}
					Step(RolodexSceneBeat.Opening, optional: true);
					var objPick = objections[(career * 3 + callIdx) % objections.Length];
					bool isFb = (callIdx % 9 == 0) && objPick is Objection.PlaylistFull or Objection.UnknownArtist;
					Step(RolodexSceneBeat.Pushback, obj: objPick, fb: isFb);
					var outPick = outcomes[(career + callIdx) % outcomes.Length];
					Step(outPick is FragmentOutcome.PitchPassed or FragmentOutcome.FlipPassed ? RolodexSceneBeat.Failure : RolodexSceneBeat.Success, fout: outPick);
					Step(RolodexSceneBeat.RelationshipAftermath, optional: true);
					if (callIdx % 2 == 0) Step(RolodexSceneBeat.Exit, optional: true);
				}
			}
			double optRepPct = 100.0 * optRepeats8 / Math.Max(1, optTotal);
			double exhaustPct = 100.0 * exhausted / Math.Max(1, totalBeats);
			GD.Print($"FATIGUE_CENSUS careers=100 calls=3000 beats={totalBeats} omissions={omissions} unearned={unearned} exhausted={exhausted}({exhaustPct:F1}%) optRepeat8={optRepeats8}/{optTotal}({optRepPct:F1}%)");
			Check(omissions == 0, $"fatigue census has zero missing beats (omissions={omissions})");
			Check(unearned == 0, $"fatigue census has zero unearned claims (unearned={unearned})");
			Check(exhaustPct < 10.0, $"fatigue census exhausted rate under 10% ({exhaustPct:F1}%)");

			// 11. All Told Cut 4: Three points of view on the same recordId (record shop, Band Room, The Talk).
			Reset(10, 5);
			var detShop = desk.StopsInCity(city).First(s => s.Kind == PlayerDesk.StopKind.Shop);
			detShop.Repertoire = PlayerDesk.ShopRepertoire.Popular;
			detShop.Specialist = true;
			var povRec = ChartManager.Instance.GetRecordRuntimeData(recordId).baseRecord;
			var origGenre = povRec.primaryGenre;
			var origWriters = povRec.songwriterIds;
			try {
				// Advocacy alone never counts as a confirmed local spin.
				var detStation = localStation;
				povRec.primaryGenre = Genre.TraditionalPop;
				detShop.PassedRecordIds.Add(recordId);
				detShop.AirplayPassRecordIds.Add(recordId);
				ChartManager.Instance.Advocacy.Grant(recordId, detStation.stationId, desk.Label.labelId, detStation.leadDjId,
					0.20f, ChartManager.Instance.GetCurrentChartWeek(), 3, AdvocacyMethod.PersonalPitch);
				Check(desk.ConfirmedLocalSpinCallsign(detShop, recordId) == null &&
					!desk.CiteAirplayAtShop(detShop.StopId, recordId, out message),
					"shop refuses airplay citation when only advocacy exists (never treats advocacy as a spin)");
				// Save/load preserves AirplayPassRecordIds.
				var airSave = RoundTrip(desk.CaptureState());
				Check(desk.RestoreState(airSave, out message) &&
					desk.StopsInCity(city).Single(s => s.StopId == detShop.StopId).AirplayPassRecordIds.Contains(recordId),
					"AirplayPassRecordIds survives JSON reload");
				// Confirmed local spin on a poor-fit shop keeps the pass closed with honest pushback.
				detShop = desk.StopsInCity(city).Single(s => s.StopId == detShop.StopId);
				detShop.Repertoire = PlayerDesk.ShopRepertoire.Classical;
				detShop.Specialist = true;
				ChartManager.Instance.PlayerSpinNow(detStation.stationId, recordId);
				Check(desk.ConfirmedLocalSpinCallsign(detShop, recordId) == detStation.callsign &&
					!desk.CiteAirplayAtShop(detShop.StopId, recordId, out message) &&
					message.Contains("Where do I put it?") && detShop.PassedRecordIds.Contains(recordId),
					"confirmed local spin on poor-fit shop still refuses honestly and keeps pass closed");
				// Confirmed local spin on a good-fit shop reopens the pass without inventing copies.
				detShop.Repertoire = PlayerDesk.ShopRepertoire.Popular;
				Check(desk.CiteAirplayAtShop(detShop.StopId, recordId, out message) &&
					message.Contains("Put 'em here.") && !detShop.PassedRecordIds.Contains(recordId) &&
					!detShop.AirplayPassRecordIds.Contains(recordId),
					"confirmed local spin on good-fit shop reopens pass cleanly without fabricating stock");
				// Without a prior airplay pass, citing airplay is refused.
				Check(!desk.CiteAirplayAtShop(detShop.StopId, recordId, out message),
					"shop refuses airplay citation when no prior airplay pass was given");

				// Band Room: promise alone earns neither line; A-side and B-side credits each earn their own line.
				povRec = ChartManager.Instance.GetRecordRuntimeData(recordId).baseRecord;
				var bandMember = new Musician { personId = "chk_writer_pov", firstName = "Ray", lastName = "Cole" };
				povRec.songwriterIds = Array.Empty<string>();
				Check(desk.BandCreditCallbackLine(bandMember, recordId) == null,
					"Band Room earns no credit callback before writer credit actually lands");
				povRec.songwriterIds = new[] { bandMember.personId };
				Check(desk.BandCreditCallbackLine(bandMember, recordId) == "Didn't even have to turn it over.",
					"A-side writer credit earns 'Didn't even have to turn it over.'");
				povRec.songwriterIds = Array.Empty<string>();
				string origBSide = povRec.bSideSongId;
				var flipAct = ArtistManager.Instance.GetArtist(povRec.artistId);
				var flipSong = CompositionCatalogService.CreateArtistOriginal(
					new Record { recordId = "chk_flip_pov", title = "Flip POV", primaryGenre = Genre.TraditionalPop },
					flipAct, desk.Label, Genre.TraditionalPop, 1960, 0.6f, 0.6f, 0.6f, 0.6f);
				flipSong.credits.Add(new SongwriterCredit { writerId = bandMember.personId, writerName = "Ray Cole", share = 1f });
				povRec.bSideSongId = flipSong.songId;
				try {
					Check(desk.BandCreditCallbackLine(bandMember, recordId) == "I keep turning it over.",
						"B-side writer credit earns 'I keep turning it over.'");
				} finally {
					povRec.bSideSongId = origBSide;
				}
				// Verify The Talk's holdout bluff discovery stays single-pass and names the claimant.
				var talkMethod = typeof(PlayerDesk).GetMethod("BluffDiscoveryLine",
					System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
				string talkLine = (string)talkMethod!.Invoke(null, new object[] {
					new ScoutingApproachStep { Kind = ScoutingApproachStepKind.Holdout, Objection = CourtshipObjection.Songs }
				});
				Check(talkLine != null && talkLine.Contains("my songs"),
					"The Talk holdout bluff discovery names the claimant's own songs");

				// 12. Real dealer-tie introduction from a DJ to a reporting shop (reuses LearnWhoReports + DirectoryNumber + CallShopForStock).
				Reset(10, 5);
				var tieStation = localStation;
				if (!desk.Rolodex.Any(e => e.stationId == tieStation.stationId)) {
					var withTie = desk.CaptureState();
					withTie.Rolodex.Add(new RolodexEntrySaveData { StationId = tieStation.stationId, DjId = tieStation.leadDjId, DisplayName = "Tie Jock", StateOrdinal = (int)DiscoveryState.Introduced });
					Check(desk.RestoreState(withTie, out message), message);
				}
				var tieShop = desk.StopsInCity(city).First(s => s.Kind == PlayerDesk.StopKind.Shop && s.ReportsToStationIds.Contains(tieStation.stationId));
				var tieEntry = desk.Rolodex.First(e => e.stationId == tieStation.stationId);
				tieEntry.mailingRecordId = recordId;
				desk.Office.StationCalls[tieStation.stationId] = new(Day: Today(), ReturnUntilDay: Today() + 3);
				clock.RestoreClock(clock.CurrentDate, RolodexShifts.ReachableWindow(RolodexShifts.ShiftOf(ChartManager.Instance.GetDeejay(tieStation.leadDjId))).From - desk.StationOffset(tieStation), 5);
				var tieCall = desk.PlaceCall(tieEntry, recordId, out message);
				Check(tieCall?.stage == CallStage.Open, "opened call for dealer-tie introduction: " + message);
				desk.ChooseApproach(tieCall, RolodexApproach.AskWhoStocksIt, null, out message);
				Check(tieCall.stage == CallStage.Resolved && desk.KnowsWhoReports(tieShop.StopId) &&
					desk.PhoneNote(tieStation.stationId).Note?.Contains(tieShop.DisplayName) == true &&
					tieCall.transcript.Any(l => l.text.Contains(tieShop.DisplayName)),
					$"DJ dealer-tie intro reveals real reporting shop ({tieShop.DisplayName}) and records pencil note");
				desk.EndCall(tieCall);
				// Calling a station with no reporting shops must refuse honestly without fabricating a shop.
				var noTieStation = chicago;
				var noTieDj = ChartManager.Instance.GetDeejay(noTieStation.leadDjId);
				if (!desk.Rolodex.Any(e => e.stationId == noTieStation.stationId)) {
					var withNoTie = desk.CaptureState();
					withNoTie.Rolodex.Add(new RolodexEntrySaveData { StationId = noTieStation.stationId, DjId = noTieStation.leadDjId, DisplayName = "No Tie", StateOrdinal = (int)DiscoveryState.Introduced });
					Check(desk.RestoreState(withNoTie, out message), message);
				}
				foreach (var s in desk.StopsInCity(city).Concat(desk.StopsInCity("chicago")))
					s.ReportsToStationIds.Remove(noTieStation.stationId);
				var noTieEntry = desk.Rolodex.First(e => e.stationId == noTieStation.stationId);
				noTieEntry.mailingRecordId = recordId;
				desk.Office.StationCalls[noTieStation.stationId] = new(Day: Today(), ReturnUntilDay: Today() + 3);
				desk.Office.OwnerBusyUntil = desk.Office.OwnerCallUntil = desk.Office.LineOneUntil = desk.Office.LineTwoUntil = 0;
				clock.RestoreClock(clock.CurrentDate, RolodexShifts.ReachableWindow(RolodexShifts.ShiftOf(noTieDj)).From - desk.StationOffset(noTieStation), 15);
				var noTieCall = desk.PlaceCall(noTieEntry, recordId, out message);
				Check(noTieCall?.stage == CallStage.Open, "opened call for no-tie station: " + message);
				desk.ChooseApproach(noTieCall, RolodexApproach.AskWhoStocksIt, null, out message);
				Check(noTieCall.stage == CallStage.Resolved && message.Contains("no direct reporting shop"),
					"station without reporting shop refuses honestly instead of fabricating one");
				desk.EndCall(noTieCall);

				// 13. Real dance-booking referral (AskAboutDance): works even while professionallyBurned, no free spin or trust repair, posts real BookerOffer.
				Reset(10, 5);
				var danceStation = localStation;
				var danceDj = ChartManager.Instance.GetDeejay(danceStation.leadDjId);
				if (!desk.Rolodex.Any(e => e.stationId == danceStation.stationId)) {
					var withDance = desk.CaptureState();
					withDance.Rolodex.Add(new RolodexEntrySaveData { StationId = danceStation.stationId, DjId = danceStation.leadDjId, DisplayName = "Dance Ray", StateOrdinal = (int)DiscoveryState.Introduced });
					Check(desk.RestoreState(withDance, out message), message);
				}
				var danceEntry = desk.Rolodex.First(e => e.stationId == danceStation.stationId);
				danceEntry.professionallyBurned = true;
				float rapportBefore = danceStation.rt?.Rapport(desk.Label.labelId) ?? 0f;
				float advBefore = ChartManager.Instance.AdvocacyOn(recordId, danceStation.stationId);
				var spinBefore = ChartManager.Instance.SpinTierOf(danceStation.stationId, recordId);

				// Create one real vacancy 2 nights out in a Detroit performance room.
				SceneRoomProfile openRoom = null;
				int openBillDay = -1, openBillHour = -1;
				foreach (var rm in SceneRoomCatalog.ForPlace(city).Where(r => r.IsPerformance).OrderBy(r => r.Id, StringComparer.Ordinal)) {
					var bill = LocalSceneRoomService.Calendar(city, clock.CurrentDate)
						.FirstOrDefault(b => b.RoomId == rm.Id && b.Day == Today() + 2 && b.Status == SceneBillStatus.Scheduled && b.Appearances.Count > 0);
					if (bill == null) continue;
					var dropAct = ArtistManager.Instance.GetArtist(bill.Appearances[0].ArtistId);
					if (dropAct == null || dropAct.members.Count == 0) continue;
					foreach (var m in dropAct.members) m.isActive = false;
					openRoom = rm; openBillDay = bill.Day; openBillHour = bill.Appearances[0].StartHour;
					break;
				}
				Check(openRoom != null, "created one real open set in Detroit for dance-referral check");
				danceEntry.mailingRecordId = recordId;
				desk.Office.StationCalls[danceStation.stationId] = new(Day: Today(), ReturnUntilDay: Today() + 3);
				clock.RestoreClock(clock.CurrentDate, RolodexShifts.ReachableWindow(RolodexShifts.ShiftOf(danceDj)).From - desk.StationOffset(danceStation), 5);
				var danceCall = desk.PlaceCall(danceEntry, recordId, out message);
				Check(danceCall?.stage == CallStage.Open, "opened call to professionally burned DJ for dance referral: " + message);
				Check(desk.ApproachOptions(danceCall).Any(o => o.approach == RolodexApproach.AskAboutDance && o.enabled),
					"AskAboutDance remains enabled even while professionally burned");
				desk.ChooseApproach(danceCall, RolodexApproach.AskAboutDance, null, out message);
				Check(danceCall.stage == CallStage.Resolved &&
					desk.BookerOffers.Any(o => o.RoomId == openRoom.Id && o.Night == openBillDay && o.Hour == openBillHour) &&
					desk.PhoneNote(danceStation.stationId).Note?.Contains("Dance lead:") == true &&
					danceEntry.episodes.Any(ep => ep.motifId == "dance_referral"),
					$"AskAboutDance posts real BookerOffer for {openRoom.Name} and records dance_referral note/episode");
				Check(danceEntry.professionallyBurned &&
					Math.Abs((danceStation.rt?.Rapport(desk.Label.labelId) ?? 0f) - rapportBefore) < .0001f &&
					Math.Abs(ChartManager.Instance.AdvocacyOn(recordId, danceStation.stationId) - advBefore) < .0001f &&
					ChartManager.Instance.SpinTierOf(danceStation.stationId, recordId) == spinBefore,
					"dance referral grants zero free spin, zero advocacy, zero rapport, and leaves professional burn intact");
				var danceSave = RoundTrip(desk.CaptureState());
				Check(desk.RestoreState(danceSave, out message) &&
					desk.BookerOffers.Any(o => o.RoomId == openRoom.Id && o.Night == openBillDay),
					"dance referral BookerOffer survives JSON reload");
				desk.EndCall(danceCall);
			} finally {
				povRec.primaryGenre = origGenre;
				povRec.songwriterIds = origWriters;
			}
		} finally {
			asideRecord.hookStrength = origHook;
			asideRecord.productionQuality = origProduction;
			chiDj.taste = origTaste2;
		}
	}

	private void CheckRecordShopExchanges(PlayerDesk desk, TimeManager clock, string city, string recordId) {
		var lintErrors = RecordShopExchangeCatalog.Lint();
		Check(lintErrors.Count == 0, "record shop exchange catalog lint clean: " + string.Join("; ", lintErrors));

		var shops = desk.StopsInCity(city).Where(s => s.Kind == PlayerDesk.StopKind.Shop).ToList();
		Check(shops.Count >= 2, "need at least two shops in " + city);
		var shop = shops[0];
		string shopId = shop.StopId;

		// Fresh fixture for this shop
		shop.StockReport = null;
		shop.OnHand.Clear();
		shop.OpenBalance = 0f;
		shop.HypeBurned = false;
		shop.PassedRecordIds.Clear();
		shop.AirplayPassRecordIds.Clear();
		shop.RecentDialogueIds.Clear();
		shop.LastStockLine = null;
		shop.LastStockLineDay = -1;
		desk.Office.OnceOnlyDialogueIds.RemoveAll(k => k.StartsWith($"shop:{shopId}:", StringComparison.Ordinal));
		desk.Office.OwnerBusyUntil = desk.Office.LineOneUntil = desk.Office.LineTwoUntil = 0;

		clock.RestoreClock(clock.CurrentDate, 10, 5);
		Check(desk.CallShopForStock(shopId, out string m1) && m1.Contains("Nothing of yours in the rack yet"),
			"first empty shop stock call uses once-per-shop opening: " + m1);
		Check(shop.LastStockLine != null && shop.LastStockLineDay == LocalSceneRoomService.Day(clock.CurrentDate)
			&& desk.Office.OnceOnlyDialogueIds.Contains($"shop:{shopId}:first_count"),
			"first empty call persists LastStockLine and once-per-shop key");

		Check(desk.CallShopForStock(shopId, out string m2) && m2.Contains("Still nothing of yours on the shelf"),
			"second empty call rotates to empty_repeat.v1: " + m2);
		Check(desk.CallShopForStock(shopId, out string m3) && m3.Contains("Checked the singles box again"),
			"third empty call rotates to empty_repeat.v2 without verbatim repeat: " + m3);

		var saved = JsonSerializer.Deserialize<PlayerSaveData>(
			JsonSerializer.Serialize(desk.CaptureState(), SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions);
		Check(desk.RestoreState(saved, out string rerr), "restore shop exchange state: " + rerr);
		shop = desk.StopsInCity(city).Single(s => s.StopId == shopId);
		Check(shop.RecentDialogueIds.Contains("shop.empty_repeat.v2") && shop.LastStockLine.Contains("Checked the singles box again"),
			"shop RecentDialogueIds and LastStockLine survive JSON round-trip");

		// Sold-down transition: 8 -> 3 (honest arithmetic: 5 moved)
		shop.StockReport = new PlayerDesk.ShopStockReport {
			Records = new() { [recordId] = new PlayerDesk.ShopStockCount(8, 8, false) },
			Balance = 0f,
			ObservedDay = LocalSceneRoomService.Day(clock.CurrentDate) - 2
		};
		shop.OnHand[recordId] = new PlayerDesk.ConsignmentLot { Remaining = 3, Placed = 8 };
		Check(desk.CallShopForStock(shopId, out string mSold) && mSold.Contains("5 of ") && mSold.Contains("3 still in the rack"),
			"sold-down stock call reports honest moved count: " + mSold);

		// Stockout transition: 3 -> 0
		shop.OnHand[recordId].Remaining = 0;
		Check(desk.CallShopForStock(shopId, out string mOut) && mOut.Contains("Sold out of ") && mOut.Contains("Moved all 3 of them"),
			"stockout call reports honest sold-out count: " + mOut);

		// ReturnRequested beats balance due and steady stock
		shop.OnHand[recordId] = new PlayerDesk.ConsignmentLot { Remaining = 4, Placed = 8, ReturnRequested = true };
		shop.OpenBalance = 12f;
		Check(desk.CallShopForStock(shopId, out string mRet) && mRet.Contains("boxed ") && mRet.Contains("4 left"),
			"return requested outranks balance due: " + mRet);

		// Airplay pass + real confirmed local spin triggers airplay_ready line
		shop.OnHand.Clear();
		shop.OpenBalance = 0f;
		const string airRec = "chk_shop_air_ex";
		var origAct = ArtistManager.Instance.GetArtist(ChartManager.Instance.GetRecordRuntimeData(recordId).baseRecord.artistId);
		CompetitorManager.Instance.ReleasePlayerRecord(desk.Label, origAct, new Record {
			recordId = airRec, title = "Spin Check 45", artistId = origAct.artistId, artistName = origAct.stageName,
			format = ReleaseFormat.Single, primaryGenre = Genre.RnB, hookStrength = .5f, productionQuality = .5f
		}, 0f, 0f, clock.CurrentDate);
		shop.PassedRecordIds.Add(airRec);
		shop.AirplayPassRecordIds.Add(airRec);
		var localStation = ChartManager.Instance.AllReporterStations.First(s => s != null && PlayerDesk.StationCity(s) == city);
		string mNoSpin = "";
		Check(desk.ConfirmedLocalSpinCallsign(shop, airRec) == null &&
			desk.CallShopForStock(shopId, out mNoSpin) && !mNoSpin.Contains("is spinning"),
			"airplay_ready does NOT fire without a real local spin: " + mNoSpin);
		ChartManager.Instance.PlayerSpinNow(localStation.stationId, airRec);
		Check(desk.CallShopForStock(shopId, out string mSpin) && mSpin.Contains(localStation.callsign) && mSpin.Contains("is spinning"),
			"airplay_ready fires once real local spin exists: " + mSpin);

		// Hype burned overrides everything with cool honesty
		shop.HypeBurned = true;
		shop.OnHand[recordId] = new PlayerDesk.ConsignmentLot { Remaining = 5, Placed = 5 };
		Check(desk.CallShopForStock(shopId, out string mBurn) && mBurn.Contains("Don't ask me about the numbers"),
			"hype burned shop uses honest cool refusal line: " + mBurn);

		// In-person shop counter moments (clean unburned shop fixture)
		shop.HypeBurned = false;
		shop.RecentDialogueIds.Clear();
		shop.Specialist = true;
		desk.Office.OnceOnlyDialogueIds.RemoveAll(k => k.StartsWith($"shop:{shopId}:", StringComparison.Ordinal));
		string visitLine = desk.SpeakAtShopCounter(shop, "counter_visit");
		Check(visitLine != null && visitLine.Contains("My regulars know exactly"),
			"in-person visit specialist line fires once: " + visitLine);
		string py1 = desk.SpeakAtShopCounter(shop, "counter_pitch_yes", recordId, placedNow: 10);
		string py2 = desk.SpeakAtShopCounter(shop, "counter_pitch_yes", recordId, placedNow: 6);
		string py3 = desk.SpeakAtShopCounter(shop, "counter_pitch_yes", recordId, placedNow: 4);
		Check(py1.Contains("put 10 of ") && py2 != py3 && py2.Contains("till") && py3.Contains("front dividers"),
			"in-person pitch-yes uses once-per-shop first line then rotates repeats");
		string pnAir = desk.SpeakAtShopCounter(shop, "counter_pitch_no", recordId, passCode: "airplay");
		string pnFit = desk.SpeakAtShopCounter(shop, "counter_pitch_no", recordId, passCode: "fit");
		string pnAcc = desk.SpeakAtShopCounter(shop, "counter_pitch_no", recordId, passCode: "access");
		Check(pnAir.Contains("radio") && pnFit.Contains("customers") && pnAcc.Contains("R&B trade"),
			"in-person pitch-no keeps airplay, fit, and access distinct");
		string cAfter = desk.SpeakAtShopCounter(shop, "counter_consign", recordId, placedNow: 3, afterCodPass: true);
		string cOpen = desk.SpeakAtShopCounter(shop, "counter_consign", recordId, placedNow: 3, afterCodPass: false);
		Check(cAfter.Contains("Still won't buy it up front") && cOpen.Contains("consignment"),
			"in-person consign acknowledges prior COD pass distinctly");
		string sBoth = desk.SpeakAtShopCounter(shop, "counter_service", recordId, topUpNow: 4, collectedNow: 18f);
		string sCol = desk.SpeakAtShopCounter(shop, "counter_service", recordId, topUpNow: 0, collectedNow: 12f);
		string sTop = desk.SpeakAtShopCounter(shop, "counter_service", recordId, topUpNow: 5, collectedNow: 0f);
		string sFull = desk.SpeakAtShopCounter(shop, "counter_service", recordId, topUpNow: 0, collectedNow: 0f);
		Check(sBoth.Contains("$18.00") && sBoth.Contains("4 more") && sCol.Contains("$12.00") &&
			sTop.Contains("5 of ") && sFull.Contains("full and the book's square"),
			"in-person service distinguishes both, collect-only, top-up, and full-shelf visits");

		// In-person DJ exchange catalog lint + priority checks (appt.kept.inperson beats generic appt.kept; first_face once)
		var radioLint = RadioExchangeCatalog.Lint();
		Check(radioLint.Count == 0, "radio exchange catalog lint clean with in-person lines: " + string.Join("; ", radioLint));
		var apptEp = new RolodexEntry.CallEpisode {
			eventId = "ep_appt_inperson", week = 1, stationId = localStation.stationId, motifId = "appointment_kept", acknowledged = false
		};
		var inPersonAppt = RadioExchangeCatalog.SelectOpeningReturn(new RadioExchangeCatalog.ExchangeSnapshot(
			DeliveryId: "plain", HasRecord: true, HeardAndLiked: false, AddedToRotation: false, HonestSuitNumbers: false,
			UnitsTotal: 0, AsideUsed: false, TradePickCount: 0, UnacknowledgedFlopThisCall: false, HasPriorPrivateOpinion: false,
			TheyOweYou: false, WasAutonomousNowSheet: false, InPerson: true,
			OnceOnlyUsed: Array.Empty<string>(), Episodes: new[] { apptEp }, RecordTitle: id => id));
		Check(inPersonAppt?.Id == "appt.kept.inperson.v1",
			"in-person kept appointment selects in-person line over generic opening: " + inPersonAppt?.Id);
		var firstFace = RadioExchangeCatalog.SelectOpeningReturn(new RadioExchangeCatalog.ExchangeSnapshot(
			DeliveryId: "plain", HasRecord: true, HeardAndLiked: false, AddedToRotation: false, HonestSuitNumbers: false,
			UnitsTotal: 0, AsideUsed: false, TradePickCount: 0, UnacknowledgedFlopThisCall: false, HasPriorPrivateOpinion: false,
			TheyOweYou: false, WasAutonomousNowSheet: false, InPerson: true,
			OnceOnlyUsed: Array.Empty<string>(), Episodes: Array.Empty<RolodexEntry.CallEpisode>(), RecordTitle: id => id));
		var secondFace = RadioExchangeCatalog.SelectOpeningReturn(new RadioExchangeCatalog.ExchangeSnapshot(
			DeliveryId: "plain", HasRecord: true, HeardAndLiked: false, AddedToRotation: false, HonestSuitNumbers: false,
			UnitsTotal: 0, AsideUsed: false, TradePickCount: 0, UnacknowledgedFlopThisCall: false, HasPriorPrivateOpinion: false,
			TheyOweYou: false, WasAutonomousNowSheet: false, InPerson: true,
			OnceOnlyUsed: Array.Empty<string>(),
			Episodes: new[] { new RolodexEntry.CallEpisode { eventId = "ep_f2f", motifId = "face_to_face", acknowledged = true } },
			RecordTitle: id => id));
		Check(firstFace?.Id == "inperson.first_face.v1" && secondFace == null,
			"first face-to-face lobby visit greets once and never repeats");

		// Live WaitForHimAtStation triggers in-person opening return without repeating on a second day
		var stStop = desk.StopsInCity(city).First(s => s.Kind == PlayerDesk.StopKind.Station);
		var stStation = ChartManager.Instance.GetRadioStation(stStop.StationId);
		desk.DebugSetPressStock(airRec, 100, 10, 110, 0f);
		desk.EndCall(desk.ActiveCall);
		desk.Office.StationCalls.Remove(stStation.stationId);
		clock.RestoreClock(clock.CurrentDate, 10, 5);
		var lobbyCall = desk.WaitForHimAtStation(stStop.StopId, airRec, out string lobbyMsg);
		Check(lobbyCall != null && lobbyCall.transcript.Any(l => l.LineId == "inperson.first_face.v1")
			&& lobbyCall.entry.episodes.Any(e => e.motifId == "face_to_face"),
			"WaitForHimAtStation runs in-person exchange return and records face_to_face episode: " + lobbyMsg);
		desk.EndCall(lobbyCall);
	}

	public override void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			var desk = PlayerDesk.Instance; var clock = TimeManager.Instance;
			const string city = "detroit";
			Check(desk.FoundLabel("Phone Checks", city, out string message), message);
			desk.DismissLienMorning();
			int Today() => LocalSceneRoomService.Day(clock.CurrentDate);
			void NextDay() {
				clock.EndDay();
				if (GetTree().Root.FindChild("MorningPaper", true, false) is Control paper) paper.Visible = false;
			}
			PendingRing Ring(string recordId) => desk.PendingRingsForChecks.FirstOrDefault(r => r.RecordId == recordId);
			void ToRingDay(PendingRing r) { while (Today() < r.Day) NextDay(); }
			// Put the clock just before a minute of the ring day without moving it through anything.
			void Before(int minute) => clock.RestoreClock(clock.CurrentDate, (minute - 10) / 60, (minute - 10) % 60);

			var shops = desk.StopsInCity(city).Where(s => s.Kind == PlayerDesk.StopKind.Shop).ToList();
			Check(shops.Count >= 3, $"Detroit has shops ({shops.Count})");
			var station = desk.StopsInCity(city).FirstOrDefault(s => s.Kind == PlayerDesk.StopKind.Station);
			Check(station != null, "Detroit has a station to walk to");
			var known = shops[0]; known.LastVisitWeek = 1;
			var known2 = shops[1]; known2.LastVisitWeek = 1;
			var stranger = shops[2]; stranger.LastVisitWeek = 0;

			// A
			int today = Today();
			var shelf = new PlayerDesk.ConsignmentLot { Remaining = 8, Placed = 8 };
			known.OnHand["chk_ring_a"] = shelf;
			desk.QueueRingForChecks(known, "chk_ring_a");
			desk.QueueRingForChecks(known, "chk_ring_a");
			var a = Ring("chk_ring_a");
			Check(desk.PendingRingsForChecks.Count(r => r.RecordId == "chk_ring_a") == 1, "queued twice, one call on the line");
			Check(a.Day > today && a.Day <= today + 7, $"it rings in the coming days, from tomorrow (day {a.Day}, today {today})");
			Check(LocalSceneRoomService.Date(a.Day).DayOfWeek != DayOfWeek.Sunday, "never on a Sunday");
			Check(a.Tries.Count == 2 && a.Tries[0] >= 9 * 60 && a.Tries[0] < 12 * 60 && a.Tries[1] >= 13 * 60 && a.Tries[1] < 17 * 60,
				$"a shop tries in the morning and again in the afternoon ({string.Join(", ", a.Tries.Select(PlayerDesk.ClockText))})");
			Check(!desk.HasOpenCall(known.StopId, "chk_ring_a"), "nothing is open before it rings");
			Check(!PlayerDesk.ReportedCounterStock(known).Any(), "a queued call and an existing relationship reveal no stock");

			// B
			ToRingDay(a);
			int answered0 = desk.RingsAnswered, first = a.Tries[0];
			Before(first);
			Check(desk.PassTime(1, out message), "wait an hour at the desk: " + message);
			Check(Ring("chk_ring_a") == null && desk.HasOpenCall(known.StopId, "chk_ring_a") && desk.RingsAnswered == answered0 + 1,
				"waiting at the desk through the ring answers it: the call is open");
			Check(desk.Log.Take(5).Any(l => l.Contains(known.DisplayName) && l.Contains("called")), "the call is in the ledger");
			Check(desk.DeskMessages().All(m => m.Tab != "DISTRIBUTION"), "no pink slip for a shop's call: nobody takes messages");
			Check(PlayerDesk.ReportedCounterStock(known).Single().Value.Remaining == 8, "the answered ring reveals the shop's shelf count");
			shelf.Remaining = 3;
			Check(PlayerDesk.ReportedCounterStock(known).Single().Value.Remaining == 8, "shelf changes stay hidden between contacts");
			int beforeStockCall = desk.NowMinute;
			Check(desk.CallShopForStock(known.StopId, out message) && desk.NowMinute == beforeStockCall + PlayerDesk.ShopStockCallMinutes,
				"calling a shop from the office spends the call time");
			Check(PlayerDesk.ReportedCounterStock(known).Single().Value.Remaining == 3, "the outgoing call refreshes the report");
			var savedStock = JsonSerializer.Deserialize<PlayerSaveData>(
				JsonSerializer.Serialize(desk.CaptureState(), SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions);
			Check(savedStock.StopState.Single(stop => stop.StopId == known.StopId).StockReport.Records["chk_ring_a"].Remaining == 3,
				"the last reported count survives save serialization");
			known.OnHand.Remove("chk_ring_a");

			// C
			desk.QueueRingForChecks(known2, "chk_ring_c");
			var c = Ring("chk_ring_c");
			ToRingDay(c);
			int missed0 = desk.RingsMissed;
			Before(c.Tries[0]);
			Check(desk.AskWhatsOnSurvey(station.StopId, out message), "walk over to the station (30 minutes, out): " + message);
			Check(Ring("chk_ring_c") is { Tries.Count: 1 } && !desk.HasOpenCall(known2.StopId, "chk_ring_c"), "out at the morning try: it'll try again after lunch");
			Before(c.Tries.Count > 0 ? Ring("chk_ring_c").Tries[0] : 13 * 60);
			Check(desk.AskWhatsOnSurvey(station.StopId, out message), "out again at the afternoon try: " + message);
			Check(Ring("chk_ring_c") == null && !desk.HasOpenCall(known2.StopId, "chk_ring_c") && desk.RingsMissed == missed0 + 1,
				"out at both tries: the call is gone, nothing open");
			Check(desk.MissedRingsForChecks.Any(m => m.StopId == known2.StopId), "the shop remembers it rang");
			Check(known2.StockReport == null, "an unanswered call reveals no shelf count");
			NextDay();
			int logBefore = desk.Log.Count;
			desk.TouchStopForChecks(known2);
			Check(desk.Log.Count > 0 && desk.Log[0].Contains("I tried you") && desk.Log[0].Contains(known2.DisplayName),
				"at their counter they say so: " + (desk.Log.Count > 0 ? desk.Log[0] : ""));
			int afterMention = desk.Log.Count;
			desk.TouchStopForChecks(known2);
			Check(desk.Log.Count == afterMention && !desk.MissedRingsForChecks.Any(m => m.StopId == known2.StopId), "and only once");

			// D
			desk.QueueRingForChecks(stranger, "chk_ring_d");
			desk.QueueRingForChecks(known, "chk_ring_d2", PlayerDesk.InboundCallReason.StationAdded);
			Check(Ring("chk_ring_d2").Tries.Count == 1, "a station-added call rings once");
			var d = Ring("chk_ring_d");
			ToRingDay(d);
			Before(d.Tries[0]); desk.AskWhatsOnSurvey(station.StopId, out _);
			if (Ring("chk_ring_d") is { } still) { Before(still.Tries[0]); desk.AskWhatsOnSurvey(station.StopId, out _); }
			Check(Ring("chk_ring_d") == null && !desk.HasOpenCall(stranger.StopId, "chk_ring_d") && !desk.MissedRingsForChecks.Any(m => m.StopId == stranger.StopId),
				"a stranger that rang while he was out just rings the next label: nothing to mention");

			// E
			desk.QueueRingForChecks(shops[0], "chk_ring_e");
			var e = Ring("chk_ring_e");
			while (Today() < e.Day) NextDay();
			Check(clock.CurrentHour * 60 + clock.CurrentMinute < e.Tries[0], "the ring day starts before the first try");
			NextDay();
			Check(Ring("chk_ring_e") == null && desk.HasOpenCall(shops[0].StopId, "chk_ring_e"), "a day he ended at nine, at home, was a day by the phone: answered");

			// F
			var region = ChartManager.Instance.GetRegionById(desk.Label.homeRegion);
			var jocks = ChartManager.Instance.ReporterStationsInRegion(region.regionId).Where(s => s != null && !desk.Rolodex.Any(r => r.stationId == s.stationId)).ToList();
			Check(jocks.Count >= 2, $"two reporter stations in {region.regionName} not in the Rolodex ({jocks.Count})");
			desk.QueueDjRingForChecks(jocks[0].stationId, region.regionId, "chk_ring_f");
			var f = Ring("chk_ring_f");
			Check(f.Tries.Count == 1, "a jock rings once");
			ToRingDay(f); Before(f.Tries[0]);
			Check(desk.PassTime(1, out _) && desk.Rolodex.Any(r => r.stationId == jocks[0].stationId), "answered: the jock is in the Rolodex");
			desk.QueueDjRingForChecks(jocks[1].stationId, region.regionId, "chk_ring_f2");
			var f2 = Ring("chk_ring_f2");
			ToRingDay(f2); Before(f2.Tries[0]);
			int logF = desk.Log.Count;
			desk.AskWhatsOnSurvey(station.StopId, out _);
			Check(Ring("chk_ring_f2") == null && !desk.Rolodex.Any(r => r.stationId == jocks[1].stationId), "missed: the spin is gone, and he's not in the Rolodex");

			// G
			desk.QueueRingForChecks(shops[1], "chk_ring_g", PlayerDesk.InboundCallReason.PreOrder);
			Check(desk.WaitingOn().Any(w => w.Contains("chk_ring_g") && w.Contains("ring")), "WAITING ON names the pre-order calls he set in motion");
			Check(desk.WaitingOn().All(w => !w.Contains(" AM") && !w.Contains(" PM")), "with no times");

			// H: a plant decision survives a save and has a material outcome even if never heard.
			NextDay();
			var orderDay = clock.CurrentDate;
			var due = orderDay.AddDays(2);
			var withRuns = desk.CaptureState();
			foreach (string id in new[] { "chk_plant_paid", "chk_plant_missed" }) {
				withRuns.PressOrders.Add(new PressOrderSaveData { RecordId = id, Quantity = 200, Cost = 100f,
					OrderedYear = orderDay.year, OrderedMonth = orderDay.month, OrderedDay = orderDay.day,
					ArrivesYear = due.year, ArrivesMonth = due.month, ArrivesDay = due.day });
			}
			Check(desk.RestoreState(withRuns, out message), "restored two runs at the plant: " + message);
			desk.QueuePressingCallForChecks(desk.PressingOrderFor("chk_plant_paid"));
			var plantRing = desk.PendingRingsForChecks.Single(r => r.Kind == PlayerDesk.RingKind.Decision);
			Check(plantRing.Tries.Single() >= 600 && plantRing.Tries[0] < 660, "plant rings within the promised morning window");
			Before(plantRing.Tries[0]);
			Check(desk.PassTime(1, out _, stopForCallers: true) && desk.Calling == PlayerDesk.CallerAt.Phone, "plant rings through the desk wait");
			var plantCard = desk.PickUp(out _);
			Check(plantCard?.DecisionCallId != null && desk.AnsweredDecisionCalls.Count() == 1, "pickup opens a same-day plant decision");
			string json = JsonSerializer.Serialize(desk.CaptureState(), SaveGameService.TestJsonOptions);
			var savedDecision = JsonSerializer.Deserialize<PlayerSaveData>(json, SaveGameService.TestJsonOptions);
			Check(desk.RestoreState(savedDecision, out message), "restored an answered call: " + message);
			float cash = desk.Label.cashReserves;
			Check(desk.ResolveDecisionCall(plantCard.DecisionCallId, PlayerDesk.DecisionCallChoice.Accept, callback: true, out message) &&
				desk.Label.cashReserves == cash - 25f && desk.PressingOrderFor("chk_plant_paid").Arrives == due, "paid once and kept delivery: " + message);
			Check(!desk.ResolveDecisionCall(plantCard.DecisionCallId, PlayerDesk.DecisionCallChoice.Accept, callback: true, out _), "the plant decision cannot be charged twice");

			NextDay();
			desk.QueuePressingCallForChecks(desk.PressingOrderFor("chk_plant_missed"));
			int misses = desk.RingsMissed, notes = desk.DoorNotes.Count;
			NextDay();
			Check(desk.PressingOrderFor("chk_plant_missed")?.Arrives == due.AddDays(7), "skipping the call window delays the run before it can arrive");
			Check(desk.RingsMissed == misses + 1 && !desk.AnsweredDecisionCalls.Any() && desk.DoorNotes.Count == notes &&
				!desk.Log.Any(line => line.Contains("chk_plant_missed") && !line.Contains("Nothing came")), "a missed plant call creates no callback, door note, or log entry");
			Check(desk.PressingOrderFor("chk_plant_missed").ShownArrives == due && desk.Log.Any(line => line.Contains("Nothing came")),
				"the desk keeps the quoted date, and all it learns that morning is that nothing came");

			CallerCard PickUpIndustryCall(DecisionCallSaveData offer, int from, int cutoff) {
				desk.QueueIndustryCallForChecks(offer, from, cutoff);
				var ring = desk.PendingRingsForChecks.Single(r => r.DecisionCallId == offer.Id);
				int minute = ring.Tries.Single() - 1;
				clock.RestoreClock(clock.CurrentDate, minute / 60, minute % 60);
				Check(desk.PassTime(1, out _, stopForCallers: true) && desk.Calling == PlayerDesk.CallerAt.Phone, $"{offer.Kind} rings through the desk wait");
				return desk.PickUp(out _);
			}

			NextDay();
			var custom = PickUpIndustryCall(new() { Id = "chk_custom", Kind = PlayerDesk.DecisionCallKind.CustomPressing,
				ContactId = "A church choir", Day = Today(), Cost = 100f, Quantity = 300 }, 10 * 60, 14 * 60);
			cash = desk.Label.cashReserves;
			int customStart = clock.CurrentHour * 60 + clock.CurrentMinute;
			Check(desk.ResolveDecisionCall(custom.DecisionCallId, PlayerDesk.DecisionCallChoice.Accept, callback: false, out message) &&
				desk.Label.cashReserves == cash + 85f && clock.CurrentHour * 60 + clock.CurrentMinute == customStart + 360 &&
				desk.CaptureState().IndustryJobs.Single(j => j.Kind == PlayerDesk.DecisionCallKind.CustomPressing).Quantity == 300,
				"custom pressing books the client payment, plant job, and director's time: " + message);

			NextDay();
			var studio = PickUpIndustryCall(new() { Id = "chk_dead_hours", Kind = PlayerDesk.DecisionCallKind.StudioDeadHours,
				ContactId = "chk_room", Day = Today(), Cost = 50f }, 13 * 60, 18 * 60);
			Check(desk.ResolveDecisionCall(studio.DecisionCallId, PlayerDesk.DecisionCallChoice.Accept, callback: false, out message) &&
				clock.DayStopMinute >= clock.HardStopHour * 60 && desk.UsesDeadHours("chk_room", 23 * 60, 4, true) &&
				!desk.UsesDeadHours("other_room", 23 * 60, 4, true), "the reserved slot holds the day open for the quoted room: " + message);
			NextDay();
			Check(!desk.UsesDeadHours("chk_room", 23 * 60, 4, true), "unused dead hours expire overnight");

			const string stripRecord = "chk_title_strips";
			var op = desk.StopsInCity(city).First(s => s.Kind == PlayerDesk.StopKind.Op);
			var batch = new PlayerDesk.ConsignmentLot { Placed = 10, Remaining = 8 };
			op.OnHand[stripRecord] = batch;
			desk.DebugSetPressStock(stripRecord, 0, 0, 25, 0f);
			var strips = PickUpIndustryCall(new() { Id = "chk_strips_fixed", Kind = PlayerDesk.DecisionCallKind.TitleStrips,
				ContactId = op.StopId, RecordId = stripRecord, Day = Today(), Cost = 12f }, 11 * 60, 11 * 60 + 15);
			cash = desk.Label.cashReserves;
			Check(desk.ResolveDecisionCall(strips.DecisionCallId, PlayerDesk.DecisionCallChoice.Accept, callback: false, out message) &&
				batch.Remaining == 8 && desk.Label.cashReserves == cash - 12f, "agreeing before cutoff keeps the stock while the errand runs past it: " + message);
			NextDay();
			desk.QueueIndustryCallForChecks(new() { Id = "chk_strips_missed", Kind = PlayerDesk.DecisionCallKind.TitleStrips,
				ContactId = op.StopId, RecordId = stripRecord, Day = Today(), Cost = 12f }, 11 * 60, 12 * 60);
			int stripLog = desk.Log.Count(line => line.Contains(stripRecord));
			NextDay();
			Check(batch.Remaining == 0 && !desk.AnsweredDecisionCalls.Any() &&
				desk.Log.Count(line => line.Contains(stripRecord)) == stripLog, "the operator pulls the batch after a silent miss");

			const string rackRecord = "chk_rack_carton";
			var act = ArtistManager.Instance.GetAllArtists().First(a => a.isActive && string.IsNullOrEmpty(a.labelId));
			act.labelId = desk.Label.labelId;
			desk.Label.roster.Add(act);
			Check(CompetitorManager.Instance.ReleasePlayerRecord(desk.Label, act, new Record {
				recordId = rackRecord, title = "Rack Test Single", artistId = act.artistId, artistName = act.stageName,
				format = ReleaseFormat.Single, primaryGenre = Genre.RnB, hookStrength = .5f, productionQuality = .5f
			}, 0f, 0f, clock.CurrentDate), "released a single for rack and promo checks");
			desk.DebugSetPressStock(rackRecord, 600, 100, 700, 0f);
			var rack = PickUpIndustryCall(new() { Id = "chk_rack", Kind = PlayerDesk.DecisionCallKind.RackJobber,
				ContactId = desk.Label.homeRegion, RecordId = rackRecord, Day = Today(), Quantity = 500 }, 11 * 60, 15 * 60);
			cash = desk.Label.cashReserves;
			Check(desk.ResolveDecisionCall(rack.DecisionCallId, PlayerDesk.DecisionCallChoice.Accept, callback: false, out message) &&
				desk.StockFor(rackRecord).Remaining == 100 && desk.Label.cashReserves == cash, "rack placement takes inventory and waits for sell-through: " + message);
			var dj = PickUpIndustryCall(new() { Id = "chk_coded", Kind = PlayerDesk.DecisionCallKind.CodedDjPitch,
				ContactId = jocks[0].stationId, RecordId = rackRecord, Day = Today(), Quantity = 100 }, 15 * 60, 20 * 60);
			Check(desk.ResolveDecisionCall(dj.DecisionCallId, PlayerDesk.DecisionCallChoice.Accept, callback: false, out message) &&
				desk.StockFor(rackRecord).PromoRemaining == 0 && ChartManager.Instance.HasRecordedPayola(rackRecord),
				"the coded pitch uses the promo pool and creates a payola action: " + message);
			var rackJob = desk.CaptureState().IndustryJobs.Single(j => j.Kind == PlayerDesk.DecisionCallKind.RackJobber);
			while (Today() < rackJob.Until) NextDay();
			Check(!desk.CaptureState().IndustryJobs.Any(j => j.Kind == PlayerDesk.DecisionCallKind.RackJobber) &&
				desk.StockFor(rackRecord).Remaining > 100, "the jobber returns unsold copies after the two-week run");

			var repeatRecord = ChartManager.Instance.GetRecordRuntimeData(rackRecord);
			var repeatShops = desk.StopsInCity(city).Where(s => s.Kind == PlayerDesk.StopKind.Shop).Take(3).ToArray();
			PendingRing RequestRepeat(PlayerDesk.PlayerStop shop) {
				repeatRecord.regionalData[desk.Label.homeRegion].awareness = .40f;
				shop.LastVisitWeek = Math.Max(1, ChartManager.Instance.GetCurrentChartWeek());
				shop.OnHand[rackRecord] = new() { Placed = 10, Remaining = 1 };
				desk.QueueKnownReorderForChecks(shop, repeatRecord, shop.OnHand[rackRecord]);
				return desk.PendingRingsForChecks.Single(r => r.RepeatOrder && r.StopId == shop.StopId && r.RecordId == rackRecord);
			}
			Check(!desk.StartOfficeSearch(OfficeRecruitingSource.Neighborhood, partTime: false, out _),
				"a quiet office can't recruit a full-time secretary before repeat business justifies it");
			var lostA = RequestRepeat(repeatShops[0]);
			var lostB = RequestRepeat(repeatShops[1]);
			desk.QueueKnownReorderForChecks(repeatShops[0], repeatRecord, repeatShops[0].OnHand[rackRecord]);
			Check(desk.PendingRingsForChecks.Count(r => r.RepeatOrder && r.RecordId == rackRecord) == 2,
				"each low-stock batch queues one repeat order before the weekly roll");
			while (Today() <= Math.Max(lostA.Day, lostB.Day)) NextDay();
			Check(!desk.HasOpenCall(repeatShops[0].StopId, rackRecord) && desk.SecretarySlips.Count == 0 && desk.SecretaryUnlocked,
				"an empty desk loses the reorders without creating named slips, but repeat demand unlocks a search");
			desk.TouchStopForChecks(repeatShops[0]);
			desk.TouchStopForChecks(repeatShops[1]);
			Check(desk.SecretaryUnlocked && desk.RecentLostRepeatCopies == lostA.Qty + lostB.Qty,
				"two accounts disclose lost volume at their counters and make the hire available");
			desk.Label.cashReserves = 500f;
			Check(desk.StartOfficeSearch(OfficeRecruitingSource.Classified, partTime: true, out message) &&
				desk.Label.cashReserves == 485f, "a delivered single qualifies for a part-time classified search: " + message);
			var search = desk.OfficeRecruitment;
			var applicant = search.Applicants.First(a => a.Shift == OfficeShift.Morning);
			Check(!desk.SignOfficeEmployment(applicant.Id, out _) &&
				!desk.StartOfficeSearch(OfficeRecruitingSource.Agency, partTime: true, out _) && desk.Label.cashReserves == 485f,
				"signing before replies arrive and posting a duplicate search both leave cash unchanged");
			while (Today() < search.ReadyDay) NextDay();
			var searchSave = JsonSerializer.Deserialize<PlayerSaveData>(
				JsonSerializer.Serialize(desk.CaptureState(), SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions);
			Check(desk.RestoreState(searchSave, out message) && desk.OfficeRecruitment.Applicants.Any(a => a == applicant),
				"applications survive save and restore with the quoted terms");
			repeatShops = desk.StopsInCity(city).Where(s => s.Kind == PlayerDesk.StopKind.Shop).Take(3).ToArray();
			float signingCost = desk.OfficeApplicantSigningCost(applicant);
			float cashBeforeHiring = desk.Label.cashReserves;
			Check(desk.SignOfficeEmployment(applicant.Id, out message) && desk.HasSecretary &&
				Math.Abs(desk.Label.cashReserves - (cashBeforeHiring - signingCost)) < .01f &&
				signingCost == applicant.SigningBonus && desk.OfficeEmployee.LastCheck == null &&
				desk.NextOfficeCheck == desk.OfficeEmployee.Guarantee,
				"signing charges only the bonus and schedules wages: " + message);
			var covered = RequestRepeat(repeatShops[2]);
			var startDay = desk.OfficeEmployee.StartDay;
			covered.Day = startDay;
			covered.Tries = new() { 550, 800 };
			desk.QueueRingForChecks(repeatShops[1], "chk_busy_line");
			var busy = Ring("chk_busy_line");
			busy.Day = startDay;
			busy.Tries = new() { 551 };
			ToRingDay(covered);
			desk.DebugSetPressStock(rackRecord, 100, 20, 120, 0f);
			int promo = desk.StockFor(rackRecord).PromoRemaining;
			Check(desk.AssignOfficeMailing(rackRecord, desk.Label.homeRegion, 3, out message) &&
				desk.StockFor(rackRecord).PromoRemaining == promo - 3 && desk.StockFor(rackRecord).Remaining == 100,
				"a signed mailing reserves three promo copies and leaves sellable stock alone: " + message);
			int beforeMail = desk.OfficeMailingInTray.MinutesLeft;
			Before(covered.Tries[0] + 5);   // the ten-minute errand has to span both callers
			var localStation = desk.StopsInCity(city).First(s => s.Kind == PlayerDesk.StopKind.Station);
			Check(desk.AskWhatsOnSurvey(localStation.StopId, out _) && desk.HasOpenCall(repeatShops[2].StopId, rackRecord) &&
				desk.SecretarySlips.Any(s => s.From.Contains(repeatShops[2].DisplayName)), "the secretary saves an order during a real errand and writes a pink slip");
			Check(!desk.HasOpenCall(repeatShops[1].StopId, "chk_busy_line") && Ring("chk_busy_line") == null,
				"a second caller trying the occupied line gets no order or slip");
			Check(desk.OfficeMailingInTray is { MinutesLeft: > 0 } officeBatch && officeBatch.MinutesLeft < beforeMail &&
				desk.OfficeEmployee.ProductiveMinutes == beforeMail - officeBatch.MinutesLeft + PlayerDesk.PickUpMinutes,
				"the typist resumes the mailing after the call without spending the owner's time");
			var staffSave = desk.CaptureState();
			var payroll = staffSave.Secretary.PaidThrough;
			staffSave.Secretary = JsonSerializer.Deserialize<SecretarySaveData>(
				JsonSerializer.Serialize(staffSave.Secretary, SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions);
			Check(desk.RestoreState(staffSave, out message) && desk.HasSecretary && desk.SecretarySlips.Count > 0 &&
				desk.CaptureState().Secretary.PaidThrough == payroll, "staff, pay date, and slips survive reload: " + message);
			var slip = desk.SecretarySlips[0];
			Check(slip.Minute == 550 && slip.TakenBy == applicant.Name && slip.RecordId == rackRecord, "the restored slip names the employee, time and record");
			desk.FileSecretarySlip(slip.Id);
			Check(!desk.SecretarySlips.Any(s => s.Id == slip.Id) && desk.HasOpenCall(repeatShops[2].StopId, rackRecord),
				"filing a slip leaves the order on the books");
			Check(clock.SpendMinutes(desk.OfficeMailingInTray.MinutesLeft + PlayerDesk.PickUpMinutes) && desk.OfficeMailingInTray == null &&
				desk.CaptureState().PendingMailings.Count(m => m.RecordId == rackRecord) == 1,
				"the restored mailing dispatches exactly once after finishing the shift work");
			var mailed = desk.CaptureState().PendingMailings.Single(m => m.RecordId == rackRecord);
			var mailStatus = desk.MailingStatus(rackRecord, desk.Label.homeRegion);
			Check(mailStatus.Queued == 0 && mailStatus.Transit == mailed.StationIds.Count &&
				desk.MailableStationCount(rackRecord, desk.Label.homeRegion) == mailStatus.Unsent,
				"dispatched copies retain their station reservations after reload and are counted as in transit");
			desk.QueueIndustryCallForChecks(new() { Id = "chk_after_hours", Kind = PlayerDesk.DecisionCallKind.CustomPressing,
				ContactId = "An after-hours client", Day = Today(), Cost = 100f, Quantity = 300 }, 18 * 60, 20 * 60);
			var late = desk.PendingRingsForChecks.Single(r => r.DecisionCallId == "chk_after_hours");
			Before(late.Tries[0]);
			Check(clock.SpendMinutes(15) && !desk.SecretarySlips.Any(s => s.From == "An after-hours client") &&
				!desk.AnsweredDecisionCalls.Any(c => c.Id == "chk_after_hours"), "calls after the clerk's shift still need the player");
			desk.Label.cashReserves = 500f;
			while (Today() < payroll.Value) NextDay();
			Check(desk.CaptureState().Secretary.PaidThrough == payroll + 7 && desk.OfficeEmployee.LastCheck?.CoversFrom == startDay &&
				desk.OfficeEmployee.LastCheck.Guarantee == desk.OfficeEmployee.Guarantee, "first check covers the completed week");
			desk.Label.cashReserves = 0f;
			while (Today() < payroll.Value + 6) NextDay();
			var payrollStop = clock.SkipDays(2);
			Check(Today() == payroll.Value + 7 && payrollStop?.title.Contains("Office payroll needs your signature") == true &&
				desk.OfficeEmployee.Paused && !desk.HasSecretary && !desk.OfficeStaffOnDuty, "calendar skip stops at a short check before the next shift");
			var legacy = desk.CaptureState();
			legacy.Secretary.Employee = null;
			legacy.Secretary.HiredDay = Today() - 6;
			legacy.Secretary.PaidThrough = Today() + 1;
			float legacyCash = desk.Label.cashReserves;
			Check(desk.RestoreState(legacy, out _) && desk.HasSecretary && desk.OfficeEmployee.Person.Shift == OfficeShift.Legacy &&
				desk.Label.cashReserves == legacyCash, "an old paid-through hire converts without a new debit");
			NextDay();
			Check(desk.OfficeEmployee.Paused && desk.Label.cashReserves == legacyCash, "the old schedule pauses when the prepaid week ends");

			desk.DismissSecretary();
			desk.Label.cashReserves = 2000f;
			Check(desk.SignStorefrontLease(out message), message);
			int handover = desk.Office.MoveDay.Value;
			Check(desk.RestoreState(desk.CaptureState(), out message) && desk.Office.MoveDay == handover &&
				!desk.Office.Storefront && desk.OfficeRent == 45 && desk.StorefrontMoveQuote == 145 &&
				!desk.SignStorefrontLease(out _), "pending Detroit lease keeps the room until handover and cannot be signed twice");
			while (Today() < handover) NextDay();
			float beforeMove = desk.Label.cashReserves;
			float moveQuote = desk.StorefrontMoveQuote;
			Check(desk.PassTime(1, out _) && desk.Office.Storefront && desk.Label.cashReserves == beforeMove - moveQuote,
				"the signed storefront lease takes effect at handover with one deposit and moving charge");
			Check(desk.RestoreState(desk.CaptureState(), out message) && desk.Office.MoveDay == null &&
				desk.Office.RentDeposit == 120 && desk.OfficeRent == 120 && desk.OfficeMonthlyOverhead == 155 &&
				!desk.SignStorefrontLease(out _), "only the storefront rent and base overhead remain after reload");
			const OfficePhoneService newService = OfficePhoneService.SecondLine | OfficePhoneService.KeySet;
			Check(desk.SignPhoneServiceOrder(newService, out message) && !desk.OfficeSecondLine, "the second number stays out of service until installation");
			int install = desk.Office.ServiceOrder.Day;
			var beforeInstall = desk.CaptureState();
			Check(desk.RestoreState(beforeInstall, out message) && desk.Office.ServiceOrder.Day == install, "service order survives reload");
			while (Today() < install) NextDay();
			float beforeConnect = desk.Label.cashReserves;
			Check(desk.PassTime(1, out _) && desk.OfficeSecondLine && desk.OfficeKeySet &&
				desk.Label.cashReserves == beforeConnect - 55 && desk.Office.ServiceOrder == null,
				"the installer connects both services and takes one check for $55");

			// Repeat the same five-minute plant conversation and the same shop call on each telephone setup.
			while (LocalSceneRoomService.Date(Today()).DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) NextDay();
			clock.RestoreClock(clock.CurrentDate, 10, 5);
			var replay = desk.CaptureState();
			replay.PendingRings.Clear();
			replay.Secretary.Employee = new OfficeEmployment {
				Person = new() { Id = "ruth-check", Name = "Ruth Bell", Shift = OfficeShift.FullWeek, Wage = 65f, Switchboard = 8 },
				StartDay = Today(), Guarantee = 65f
			};
			replay.Secretary.PaidThrough = Today() + 7;
			var ordered = clock.CurrentDate.AddDays(-1);
			var plated = clock.CurrentDate.AddDays(1);
			var queued = clock.CurrentDate.AddDays(2);
			var arrives = clock.CurrentDate.AddDays(4);
			replay.PressOrders.Add(new() { RecordId = rackRecord, Quantity = 500, Cost = 100,
				OrderedYear = ordered.year, OrderedMonth = ordered.month, OrderedDay = ordered.day,
				MailedYear = clock.CurrentDate.year, MailedMonth = clock.CurrentDate.month, MailedDay = clock.CurrentDate.day,
				PlatingYear = plated.year, PlatingMonth = plated.month, PlatingDay = plated.day,
				QueueYear = queued.year, QueueMonth = queued.month, QueueDay = queued.day,
				ArrivesYear = arrives.year, ArrivesMonth = arrives.month, ArrivesDay = arrives.day });
			foreach (var (service, bookRelief) in new[] {
				(OfficePhoneService.None, false), (OfficePhoneService.SecondLine, false), (newService, false), (OfficePhoneService.SecondLine, true)
			}) {
				clock.RestoreClock(clock.CurrentDate, 10, 5);
				replay.Secretary.Account.Services = service;
				replay.Secretary.Account.PlantOnSecondLine = service != OfficePhoneService.None;
				Check(desk.RestoreState(replay, out message), "restore Wednesday's schedule for " + service);
				if (bookRelief) {
					clock.RestoreClock(clock.CurrentDate, 8, 55);
					float beforeRelief = desk.Label.cashReserves;
					float reliefPay = desk.OfficeReliefQuote(afternoon: false).Pay;
					Check(desk.SignOfficeRelief(afternoon: false, out message) && desk.Label.cashReserves == beforeRelief - reliefPay,
						"relief coverage on No. 1 is booked and paid before the shift: " + message);
					Check(clock.SpendMinutes(70), "advance to the scheduled plant call");
				}
				var shop = desk.StopsInCity(city).First(s => s.Kind == PlayerDesk.StopKind.Shop);
				desk.QueueRingForChecks(shop, "chk_same_schedule");
				var shopRing = Ring("chk_same_schedule");
				shopRing.Day = Today();
				shopRing.Tries = new() { 606 };
				Check(desk.AssignOfficePlantCall(out message), message);
				var beforeAttempt = desk.CaptureState();
				Check(clock.SpendMinutes(3), "the proprietor spends three minutes away from the desk");
				int messages = desk.OfficeCallbacks.Count();
				Check(messages == (service == newService ? 1 : 0) && desk.HasOpenCall(shop.StopId, shopRing.RecordId) == bookRelief,
					"one busy clerk needs the key set to take a message, while a second person takes the full order");
				var midCall = desk.CaptureState();
				Check(desk.RestoreState(midCall, out message) && desk.RestoreState(midCall, out message), "the connected call restores twice");
				Check(clock.SpendMinutes(5) && Math.Abs(desk.UnbilledOfficeTolls - 3f) < .01f, "the resumed plant conversation posts one $3 toll");
				if (service == newService) {
					var callback = desk.OfficeCallbacks.Single();
					Check(desk.ReturnOfficeOrderCall(callback.Id, out message) && desk.HasOpenCall(shop.StopId, shopRing.RecordId),
						"calling back turns the message into the ordinary order: " + message);
					clock.RestoreClock(clock.CurrentDate, 10, 5);
					Check(desk.RestoreState(beforeAttempt, out message), message);
					for (int i = 0; i < 8; i++) clock.SpendMinutes(1);
					Check(desk.OfficeCallbacks.Single().Id == callback.Id && desk.UnbilledOfficeTolls == 3f &&
						desk.NowMinute == 613, "minute steps and a long errand produce the same slip, minutes and toll");
				}
			}
			CheckSwitchboard(desk, clock, replay, shops, city);

			clock.RestoreClock(clock.CurrentDate, 10, 5);
			Check(desk.RestoreState(replay, out message), message);
			desk.QueueIndustryCallForChecks(new() {
				Id = "chk_proof", Day = Today(), Kind = PlayerDesk.DecisionCallKind.LabelProof, RecordId = rackRecord,
				Lead = "The Other Side", SubjectId = "June Bell", Quantity = 500, Cost = 100, DelayDays = 7,
				PressOrderedDay = LocalSceneRoomService.Day(ordered), PressArrivalDay = LocalSceneRoomService.Day(arrives)
			}, 11 * 60, 15 * 60);
			var proofRing = desk.PendingRingsForChecks.Single(r => r.DecisionCallId == "chk_proof");
			Before(proofRing.Tries[0]);
			Check(clock.SpendMinutes(15) && desk.OfficeProofs.Single().SignedMinute == null,
				"the clerk puts the corrected credit in the signature basket");
			var withProof = desk.CaptureState();
			var proofDate = clock.CurrentDate;
			int proofReceived = desk.NowMinute;
			var run = desk.PressingOrderFor(rackRecord);
			Check(desk.SignOfficeProof("chk_proof", out message) && !desk.SignOfficeProof("chk_proof", out _),
				"the owner initials the revision once");
			var signedProof = desk.CaptureState();
			Check(desk.RestoreState(signedProof, out message) && desk.DeliverOfficeProof("chk_proof", out message) &&
				!desk.DeliverOfficeProof("chk_proof", out _) && desk.PressingOrderFor(rackRecord).Arrives == run.Arrives,
				"the restored signature keeps the slot only after the printer receives it");

			clock.RestoreClock(proofDate, proofReceived / 60, proofReceived % 60);
			Check(desk.RestoreState(withProof, out message), message);
			var nearbyShop = shops.OrderBy(s => desk.LocalTravelMinutesTo(s.StopId)).First();
			Check(desk.TravelInTown(nearbyShop.StopId, desk.DefaultTownMode(nearbyShop.StopId), out message), message);
			int returnMinutes = desk.LocalTravelMinutesTo(PlayerDesk.TownOffice);
			var returnBus = desk.TownTravelQuote(PlayerDesk.TownOffice, PlayerDesk.TownMode.Bus);
			bool takeBus = returnBus.Minutes < returnMinutes && desk.Label.cashReserves >= returnBus.Fare;
			if (takeBus) returnMinutes = returnBus.Minutes;
			var stop = clock.SkipDays(1);
			Check(stop?.title.Contains("Leave for the office now") == true && clock.CurrentDate == proofDate &&
				desk.NowMinute == desk.OfficeProofs.Single().Cutoff - 1 - 20 - returnMinutes,
				"calendar skip stops across town at the last minute to leave, initial and deliver");
			Check(desk.TravelInTown(PlayerDesk.TownOffice, takeBus ? PlayerDesk.TownMode.Bus : desk.DefaultTownMode(PlayerDesk.TownOffice), out message) &&
				desk.SignOfficeProof("chk_proof", out message) && desk.DeliverOfficeProof("chk_proof", out message) &&
				desk.OfficeProofs.Single().ReceivedMinute == desk.OfficeProofs.Single().Cutoff - 1,
				"leaving at the warning reaches the printer one minute before cutoff");

			clock.RestoreClock(proofDate, proofReceived / 60, proofReceived % 60);
			Check(desk.RestoreState(signedProof, out message), message);
			stop = clock.SkipDays(1);
			Check(stop?.title.Contains("Act now") == true && clock.CurrentDate == proofDate &&
				desk.NowMinute == desk.OfficeProofs.Single().Cutoff - 1 - 15,
				"a signed proof needs delivery time alone");
			var warnedProof = desk.CaptureState();
			Check(desk.RestoreState(warnedProof, out message), message);
			clock.SkipDays(1);
			Check(clock.CurrentDate == proofDate.AddDays(1) && desk.OfficeProofs.Single().Returned,
				"the same warning does not block a second skip after restoring");

			clock.RestoreClock(proofDate, proofReceived / 60, proofReceived % 60);
			Check(desk.RestoreState(withProof, out message), message);
			Check(clock.SpendMinutes(desk.OfficeProofs.Single().Cutoff - 20 - desk.NowMinute),
				"wait until there is no longer time to initial and deliver");
			clock.SkipDays(1);
			Check(clock.CurrentDate == proofDate.AddDays(1) && desk.OfficeProofs.Single().Returned &&
				desk.PressingOrderFor(rackRecord).Arrives == arrives.AddDays(7),
				"skip passes an impossible deadline and moves the actual pressing order once");

			clock.RestoreClock(clock.CurrentDate, 9);
			var shippingFixture = desk.CaptureState();
			shippingFixture.InboundCalls.Clear();
			shippingFixture.PendingRings.Clear();
			shippingFixture.PressOrders.RemoveAll(press => press.RecordId == rackRecord);
			shippingFixture.Inventory.RemoveAll(stock => stock.RecordId == rackRecord);
			shippingFixture.Inventory.Add(new() { RecordId = rackRecord, Remaining = 100, PromoRemaining = 12, TotalPressed = 112 });
			shippingFixture.Runner = new PlayerRunnerSaveData();
			Check(desk.RestoreState(shippingFixture, out message), message);
			desk.Label.cashReserves = 1000f;
			string deliveryStopId = desk.StopsInCity(city).First(s => s.Kind == PlayerDesk.StopKind.Shop).StopId;
			PlayerDesk.PlayerStop DeliveryShop() => desk.StopsInCity(city).Single(s => s.StopId == deliveryStopId);
			DeliveryShop().OnHand.Remove(rackRecord);
			desk.QueueRingForChecks(DeliveryShop(), rackRecord);
			PendingRing DeliveryRing() => desk.PendingRingsForChecks.Single(r => r.StopId == deliveryStopId && r.RecordId == rackRecord);
			var reorder = DeliveryRing();
			reorder.Day = Today();
			reorder.Tries = new() { 9 * 60 + 1 };
			reorder.Qty = 75;
			reorder.RepeatOrder = true;
			Check(desk.PassTime(1, out message), message);
			PlayerDesk.InboundCall ShippingOrder() => desk.OrdersAt(deliveryStopId, rackRecord).Single();
			Check(desk.ReserveOfficeOrder(ShippingOrder(), 60, out message) &&
				desk.OfficeSellableCopiesOnSite(rackRecord) == 100 && desk.StockFor(rackRecord).Remaining == 40 &&
				desk.StockFor(rackRecord).PromoRemaining == 12 && !desk.OfficeShipments.Any(),
				"reserving sixty leaves forty free, one hundred on site, and the promo pool intact");
			T RoundTrip<T>(T state) => JsonSerializer.Deserialize<T>(
				JsonSerializer.Serialize(state, SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions);
			var reservation = desk.CaptureState();
			reservation.InboundCalls = RoundTrip(reservation.InboundCalls);
			reservation.Inventory = RoundTrip(reservation.Inventory);
			var reservationDate = clock.CurrentDate;
			int reservedAt = desk.NowMinute;
			Check(desk.HandCartonToRunner(rackRecord, 100, out message) && desk.RunnerCartonRemaining == 40 &&
				!desk.HandCartonToRunner(rackRecord, 1, out _) && ShippingOrder().ReservedCopies == 60,
				"the runner can take only the forty unreserved copies");

			clock.RestoreClock(reservationDate, reservedAt / 60, reservedAt % 60);
			Check(desk.RestoreState(reservation, out message) && ShippingOrder().ReservedCopies == 60 &&
				desk.CancelOfficeReservation(ShippingOrder(), out message) && !desk.CancelOfficeReservation(ShippingOrder(), out _) &&
				desk.StockFor(rackRecord).Remaining == 100 && ShippingOrder().RequestedQty == 75,
				"cancelling the restored reservation releases all sixty exactly once and leaves the order open");
			Check(desk.ReserveOfficeOrder(ShippingOrder(), 60, out message), message);
			float beforeDispatch = desk.Label.cashReserves;
			Check(desk.DispatchOfficeOrder(ShippingOrder(), out message) && !desk.DispatchOfficeOrder(ShippingOrder(), out _) &&
				desk.OfficeSellableCopiesOnSite(rackRecord) == 40 && desk.OfficeShipments.Single().Copies == 60 &&
				ShippingOrder().RequestedQty == 15 && desk.Label.cashReserves == beforeDispatch - PlayerDesk.LocalShipmentCharge &&
				!DeliveryShop().OnHand.ContainsKey(rackRecord),
				"partial dispatch charges once and leaves forty in the office, sixty in transit, and fifteen on back order");
			var onTheRoad = desk.CaptureState();
			onTheRoad.Secretary = RoundTrip(onTheRoad.Secretary);
			onTheRoad.InboundCalls = RoundTrip(onTheRoad.InboundCalls);
			onTheRoad.Inventory = RoundTrip(onTheRoad.Inventory);
			Check(desk.RestoreState(onTheRoad, out message) && desk.RestoreState(onTheRoad, out message) &&
				desk.OfficeShipments.Single().Copies == 60, "a courier receipt restores twice without doubling the shipment");
			int deliveryDay = desk.OfficeShipments.Single().ArrivalDay;
			while (Today() < deliveryDay) NextDay();
			Check(!desk.OfficeShipments.Any() && DeliveryShop().OnHand[rackRecord].Remaining == 60 &&
				desk.StockFor(rackRecord).Remaining == 40 && ShippingOrder().RequestedQty == 15,
				"receipt puts the sixty copies on the shop shelf and leaves the balance open");
			Check(desk.ReserveOfficeOrder(ShippingOrder(), 15, out message) &&
				desk.CancelOfficeBackOrder(ShippingOrder(), out message) && !desk.HasOpenCall(deliveryStopId, rackRecord) &&
				desk.StockFor(rackRecord).Remaining == 40 && DeliveryShop().OnHand[rackRecord].Remaining == 60,
				"cancelling the balance releases its new reservation without undoing the received carton");

			desk.QueueRingForChecks(DeliveryShop(), rackRecord);
			reorder = DeliveryRing();
			reorder.Day = Today();
			reorder.Tries = new() { desk.NowMinute + 1 };
			reorder.RepeatOrder = true;
			Check(desk.PassTime(1, out message) && desk.ReserveOfficeOrder(ShippingOrder(), 1, out message), message);
			int expires = ChartManager.Instance.GetCurrentChartWeek() + 1;
			ShippingOrder().ExpiresWeek = expires;
			while (ChartManager.Instance.GetCurrentChartWeek() < expires) NextDay();
			Check(!desk.HasOpenCall(deliveryStopId, rackRecord) && desk.StockFor(rackRecord).Remaining == 40,
				"an expired order automatically returns its unshipped reservation to available stock");

			desk.QueueDjRingForChecks(jocks[1].stationId, region.regionId, rackRecord);
			var djRing = desk.PendingRingsForChecks.Single(r => r.Kind == PlayerDesk.RingKind.DjCallback && r.StationId == jocks[1].stationId);
			djRing.Day = Today();
			djRing.Tries = new() { desk.NowMinute + 37 };
			int ringMinute = djRing.Tries[0], ringDay = Today();
			Check(desk.AtOfficeDesk && clock.SkipDays(2)?.eventType == EventType.IncomingCall &&
				Today() == ringDay && desk.NowMinute == ringMinute && desk.Calling == PlayerDesk.CallerAt.Phone,
				"calendar stops at the DJ’s scheduled minute with the phone still ringing");
			Check(desk.RestoreState(desk.CaptureState(), out message) && desk.Calling == PlayerDesk.CallerAt.Phone,
				"the ringing DJ survives reload");
			var conversation = desk.PickUp(out message)?.DjConversation;
			Check(conversation != null && conversation == desk.ActiveCall && conversation.stage == CallStage.Open &&
				conversation.recordId == rackRecord && conversation.entry.shiftKnown && conversation.transcript[0].text.Contains("Rack Test Single"),
				"pickup opens the named DJ’s conversation on the mailed single");
			desk.EndCall(conversation);
			var djStation = jocks[0];
			var mailedRecord = ChartManager.Instance.GetRecordRuntimeData(rackRecord).baseRecord;
			var contact = desk.Rolodex.Single(e => e.stationId == djStation.stationId);
			desk.DebugServiceStation(rackRecord, djStation.stationId, .5f, ServicingSource.Mailed);
			mailedRecord.hookStrength = mailedRecord.productionQuality = 0;
			Check(!desk.InterestedInMailing(djStation, rackRecord), "a weak listening score cannot generate a callback");
			mailedRecord.hookStrength = mailedRecord.productionQuality = 1;
			var admitted = Enum.GetValues<Genre>().Where(g => ChartManager.Instance.FormatAdmittanceFor(g, djStation, clock.CurrentDate.year) >= .30f);
			mailedRecord.primaryGenre = admitted.OrderByDescending(g => ChartManager.Instance.GetDeejay(djStation.leadDjId).GenreAffinity(g)).First();
			Check(desk.InterestedInMailing(djStation, rackRecord), "a strong record in the DJ’s format can earn a call");
			contact.mailingRecordId = rackRecord;
			desk.Office.StationCalls[djStation.stationId] = desk.PhoneNote(djStation.stationId) with { ReturnUntilDay = Today() + 7 };
			Check(desk.RestoreState(desk.CaptureState(), out message), message);
			contact = desk.Rolodex.Single(e => e.stationId == djStation.stationId);
			var shift = RolodexShifts.ShiftOf(ChartManager.Instance.GetDeejay(contact.djId));
			clock.RestoreClock(clock.CurrentDate, RolodexShifts.ReachableWindow(shift).From - desk.StationOffset(djStation), 30);
			var reply = desk.PlaceCall(contact, contact.mailingRecordId, out message);
			Check(reply?.stage == CallStage.Open && contact.mailingRecordId == null && reply.transcript[0].text.Contains("Thanks for calling back"),
				"an on-shift return call survives reload, skips screening and acknowledges the record");
			desk.EndCall(reply);

			CheckPhoneBook(desk, clock, desk.CaptureState(), shops, city, rackRecord);
			CheckRecordShopExchanges(desk, clock, city, rackRecord);

			GD.Print($"PHONE_CHECKS_PASS checks={checks}");
			GetTree().Quit(0);
		} catch (Exception ex) {
			GD.PrintErr($"PHONE_CHECKS_FAIL after {checks} checks: {ex.Message}\n{ex.StackTrace}");
			GetTree().Quit(1);
		}
	}
}
