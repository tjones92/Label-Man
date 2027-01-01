using System;
using System.Collections.Generic;
using System.Linq;

// Saved with the office, indexed by the public line. Private knowledge stays on the DJ card.
public sealed record StationPhoneNote(int Day = -1, int Attempts = 0, int RetryAt = 0,
	string Reached = null, string Note = null, ConnectFailure Last = ConnectFailure.None,
	bool Marked = false, int ReturnUntilDay = -1);

public partial class PlayerDesk {
	internal const int MaxStationDials = 3;
	internal const int BusinessMinutes = 3;
	internal StationPhoneNote PhoneNote(string stationId) =>
		Office.StationCalls.GetValueOrDefault(stationId) ?? new();

	private StationPhoneNote TodayAt(string id) {
		var n = PhoneNote(id);
		return n.Day == SceneDay ? n : n with { Day = SceneDay, Attempts = 0, Reached = null, Last = ConnectFailure.None };
	}

	internal void MarkNumber(string id) {
		var n = PhoneNote(id);
		Office.StationCalls[id] = n with { Marked = !n.Marked };
	}

	internal static string DirectoryNumber(string key) {
		const string letters = "ABCDEFGHJKLMNPRSTUVWXY";
		int n = (int)(Phrase.Unit("exchange|" + key) * 90000000);
		return $"{letters[n / 1000000 % letters.Length]}{letters[n / 100000 % letters.Length]} {2 + n / 10000 % 8}–{n % 10000:0000}";
	}

	internal RolodexEntry CurrentDjCard(RadioStation station) =>
		rolodex.FirstOrDefault(e => e.stationId == station.stationId && e.djId == station.leadDjId);

	internal IEnumerable<RadioStation> DirectoryStations() =>
		ChartManager.Instance.AllReporterStations.Where(s => s != null && !string.IsNullOrEmpty(s.leadDjId)
			&& ChartManager.Instance.GetDeejay(s.leadDjId) != null);

	internal static string StationCity(RadioStation station) => DistanceModel.GetCityByName(station.cityName)?.cityId;
	internal int StationOffset(RadioStation station) {
		string city = StationCity(station);
		if (city == null) return 0;
		return (BroadcastExposure.ZoneOffsetMinutes(MediaOutletCatalog.ZoneOf(Label.homeCityId))
			- BroadcastExposure.ZoneOffsetMinutes(MediaOutletCatalog.ZoneOf(city))) / 60;
	}

	internal bool InRadioWindow(RadioStation station, Deejay dj) =>
		RolodexShifts.ReachableAt(RolodexShifts.ShiftOf(dj), NowMinute / 60 + StationOffset(station));

	internal string StationQuote(RadioStation station) {
		string id = StationCity(station);
		int offset = StationOffset(station);
		string local = offset == 0 ? "" : $" · {RolodexShifts.ClockLabel(NowMinute / 60 + offset)} hour there";
		return id == Label.homeCityId ? "Local · 3 min" :
			$"Long distance · 5 min · ${OfficeTollTo(id, 3):F2} on answer / 3 min + ${OfficeTollTo(id, 4) - OfficeTollTo(id, 3):F2} per min{local}";
	}

	private void RadioReached(RolodexEntry entry) {
		Office.StationCalls[entry.stationId] = TodayAt(entry.stationId) with {
			Reached = entry.djId, Last = ConnectFailure.None, RetryAt = 0, Note = $"Spoke to {entry.displayName}."
		};
	}

	internal string DialBlocked(RadioStation station) {
		if (station == null || ChartManager.Instance?.GetDeejay(station.leadDjId) == null) return "That listing is out of date.";
		if (Label == null || IsGameOver || !AtHome) return "Call from the office.";
		if (ActiveCall != null) return "Finish the current call first.";
		if (AvailableOutgoingLine() == 0) return "No free office line.";
		return DialBlockedAfterHangup(station);
	}

	internal string DialBlockedAfterHangup(RadioStation station) {
		var n = TodayAt(station.stationId);
		if (n.Reached == station.leadDjId) return "You've spoken today. Try tomorrow.";
		if (n.Attempts >= MaxStationDials) return "Three tries today. Leave it until tomorrow.";
		if (n.RetryAt > OfficeNow) {
			int minute = n.RetryAt % MinutesPerDay;
			return n.RetryAt / MinutesPerDay > SceneDay || minute >= TimeManager.Instance.HardStopHour * 60
				? "Try tomorrow." : $"Try after {minute / 60:00}:{minute % 60:00}.";
		}
		if (TimeManager.Instance.IsDayOver || !TimeManager.Instance.CanAffordMinutes(DialTime(station)))
			return "Not enough time left to dial.";
		return null;
	}

	private int DialTime(RadioStation station) => StationCity(station) == Label.homeCityId ? 3 : DialMinutes;

	private IEnumerable<RadioStation> ColdList() => DirectoryStations()
		.Where(s => s.regionId == Label.homeRegion && CurrentDjCard(s) == null && DialBlocked(s) == null)
		.OrderByDescending(s => PhoneNote(s.stationId).Marked)
		.ThenBy(s => OfficeTollTo(StationCity(s), 3))
		.ThenBy(s => s.callsign, StringComparer.Ordinal);

	public bool CanStillWorkThePhones() => Label != null && ChartManager.Instance != null && ColdList().Any();
	public bool WorkThePhones(out string message) =>
		WorkPhoneList(ColdList().Take(5).Select(s => s.stationId).ToArray(), 25, 3.60f, out message);

	// Stop at the first human answer. Only unattended numbers may be skipped automatically.
	internal bool WorkPhoneList(IEnumerable<string> ids, int minutes, float cap, out string message) {
		var report = new List<string>();
		int start = OfficeNow;
		foreach (string id in ids.Distinct().Take(5)) {
			var station = ChartManager.Instance.GetRadioStation(id);
			if (DialBlocked(station) != null) continue;
			if (OfficeNow - start + DialTime(station) > minutes || OfficeTollTo(StationCity(station), 3) > cap) break;
			var call = DialStation(id, null, out string result);
			if (call == null) break;
			report.Add($"{station.callsign} — {result}");
			if (call.failure is not (ConnectFailure.LineBusy or ConnectFailure.NoAnswer)) break;
			EndCall(call);
			if (Calling != CallerAt.None) break;
		}
		message = report.Count == 0 ? "No number available within the time and toll limit." : string.Join("\n", report);
		return report.Count > 0;
	}

	public RolodexCall PlaceCall(RolodexEntry entry, string recordId, out string message) {
		var station = ChartManager.Instance?.GetRadioStation(entry.stationId);
		if (station == null || CurrentDjCard(station) != entry) { message = "That contact has left the station."; return null; }
		return DialStation(entry.stationId, recordId, out message);
	}

	internal RolodexCall DialStation(string id, string recordId, out string message) {
		var station = ChartManager.Instance.GetRadioStation(id);
		message = DialBlocked(station);
		if (message != null) return null;
		var n = TodayAt(id);
		var entry = CurrentDjCard(station);
		bool cold = entry == null;
		entry ??= new RolodexEntry { stationId = id, djId = station.leadDjId, displayName = station.callsign };
		bool invited = entry.mailingRecordId != null && (n.ReturnUntilDay < 0 || SceneDay <= n.ReturnUntilDay);
		if (invited) recordId = entry.mailingRecordId;
		var c = BuildCallContext(entry, recordId);
		bool returning = invited && c.HasRecord && InRadioWindow(station, c.dj);
		int minutes = DialTime(station), line = AvailableOutgoingLine();
		var fail = Connection(c, cold, returning, n.Attempts);
		var call = new RolodexCall { entry = entry, ctx = c, recordId = recordId, line = line, failure = fail };
		bool answered = fail is not (ConnectFailure.LineBusy or ConnectFailure.NoAnswer);
		if (!SpendRadioTime(call, minutes, answered ? 1 : 0)) { message = "The line is unavailable."; return null; }
		if (!invited) entry.mailingRecordId = null;
		if (cold && answered) {
			entry.displayName = SynthesizeDJName(c.dj, station);
			entry.portraitKey = c.dj.archetype.ToString();
			entry.deliveryId = RolodexDelivery.AssignFor(c.dj);
			rolodex.Add(entry);
			NoteWintersOnNewCard(entry);
			call.ctx = c = BuildCallContext(entry, recordId);
		}
		ActiveCall = call;
		Office.StationCalls[id] = n with { Attempts = n.Attempts + 1 };
		if (fail == ConnectFailure.None) {
			RadioReached(entry);
			entry.callbackDate = null;
			if (entry.state == DiscoveryState.HeardOf) {
				entry.state = DiscoveryState.Introduced;
				entry.log.Insert(0, $"{Today()} — First conversation at {station.callsign}.");
			}
			entry.shiftKnown = true;
			call.stage = CallStage.Open;
			if (returning) entry.mailingRecordId = null;
			OpenBeats(call, returning ? $"Thanks for calling back about “{c.baseRecord.title}”. {MailingReaction(c)}" : null);
			message = $"{entry.displayName} is on the line.";
		} else {
			call.stage = CallStage.NotConnected;
			if (fail is ConnectFailure.OffShift or ConnectFailure.OnAir) entry.shiftKnown = true;
			message = ConnectFailureSummary(fail, c);
			if (cold && answered) message = $"Ask for {entry.displayName} — {message}";
			int tomorrow = (SceneDay + 1) * MinutesPerDay;
			int retry = fail switch {
				ConnectFailure.LineBusy when n.Last != fail => OfficeNow + 10,
				ConnectFailure.NoAnswer when n.Last != fail => OfficeNow + 30,
				ConnectFailure.OnAir or ConnectFailure.OffShift => NextRadioWindow(call),
				_ => tomorrow
			};
			Office.StationCalls[id] = Office.StationCalls[id] with { Last = fail, RetryAt = retry, Note = message };
			call.Say(RolodexSceneBeat.Opening, ConnectFailureLine(fail, c));
			Note($"{station.callsign} — {message}");
		}
		Changed?.Invoke();
		return call;
	}

	private ConnectFailure Connection(RolodexCallContext c, bool cold, bool returning, int attempt) {
		if (c.entry.payolaBurned && c.entry.professionallyBurned) return ConnectFailure.Gatekeeper;
		if (returning) return ConnectFailure.None;
		int hour = NowMinute / 60 + StationOffset(c.station);
		bool staffed = hour >= 9 && hour < 17 && ShopDay(SceneDay);
		bool present = RolodexShifts.ReachableAt(c.shift, hour);
		if (!present && !staffed) return ConnectFailure.NoAnswer;
		string key = $"station-line|{Label.labelId}|{c.station.stationId}|{SceneDay}|{hour}|{attempt}";
		if (Phrase.Unit(key + "|line") < .12) return ConnectFailure.LineBusy;
		if (!present) return ConnectFailure.OffShift;
		if (hour > RolodexShifts.ReachableWindow(c.shift).From && Phrase.Unit(key + "|air") < .18)
			return ConnectFailure.OnAir;
		double chance = (cold ? .23 : .52) + c.instincts.TheStreet * .05 + c.rapport * .6
			+ (c.entry.state == DiscoveryState.Trusted ? .15 : 0) + (c.theyOweYou ? .1 : 0)
			- c.djInfluence * .22 + TradeAdConnectBonus();
		if (Phrase.Unit(key + "|desk") < Math.Clamp(chance, .08, .94)) return ConnectFailure.None;
		return staffed ? ConnectFailure.Gatekeeper : ConnectFailure.NoAnswer;
	}

	private int NextRadioWindow(RolodexCall call) {
		var (from, to) = RolodexShifts.ReachableWindow(call.ctx.shift);
		int offset = StationOffset(call.ctx.station);
		int first = Math.Max(TimeManager.Instance.WorkdayStartHour, from - offset);
		int next = Math.Max(first, NowMinute / 60 + 1);
		if (next > to - offset || next >= TimeManager.Instance.HardStopHour)
			return (SceneDay + 1) * MinutesPerDay + first * 60;
		return SceneDay * MinutesPerDay + next * 60;
	}

	private bool CanSpendRadioTime(RolodexCall call, int elapsed) =>
		TimeManager.Instance.CanAffordMinutes(elapsed) &&
		(call.ctx.inPerson || (call.line > 0 && !OfficeLineBusy(call.line) && Office.OwnerBusyUntil <= OfficeNow && OfficeOpenAt(OfficeNow)));

	// Extend the same connection. The operator's initial block is paid once, even with a transfer.
	private bool SpendRadioTime(RolodexCall call, int elapsed, int connected) {
		if (!CanSpendRadioTime(call, elapsed)) return false;
		if (!call.ctx.inPerson) StartOwnerCall(call.line, OfficeNow + elapsed);
		if (!DeskSpendMinutes(elapsed)) return false;
		call.minutesSpent += elapsed;
		call.connectedMinutes += connected;
		if (call.ctx.inPerson || call.incoming || connected == 0) return true;
		float cost = OfficeTollTo(StationCity(call.ctx.station), call.connectedMinutes);
		if (cost > 0) {
			int index = Office.Tolls.FindIndex(t => ReferenceEquals(t, call.toll));
			call.toll = new(call.ctx.station.callsign, call.recordId, "Owner", SceneDay, call.connectedMinutes, cost);
			if (index < 0) Office.Tolls.Add(call.toll);
			else Office.Tolls[index] = call.toll;
		}
		return true;
	}
}
