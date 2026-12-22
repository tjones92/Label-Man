using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

/// <summary>
/// Staffing directive, required check 6: matched solo, part-time and full-time starts in Memphis and New York, in a quiet
/// office and in a forced breakout.
///
/// Each of the twelve cases is a fresh game in its own process, on the same seed, with the same calls on the same days. Only
/// the payroll, the city and the call load differ. The hire is put on the books directly: the test measures what a hire is
/// worth, not how one is earned. From the first Monday to February 1:
///  - quiet: one call a week, and the owner stays at the desk.
///  - breakout: six calls a weekday, and the owner is out until four.
/// Each evening the owner ships whatever orders got through.
///   --path . SimTools/OfficeStartsChecks.tscn -- --seed=1001 --enable-genre-market-v2 --enable-artist-population-lifecycle
/// </summary>
public partial class OfficeStartsChecks : Node {
	private const string CaseArg = "--office-case=", CaseLine = "OFFICE_CASE ";
	private const string Record = "chk_start_single";
	private static readonly string[] Cities = { "memphis", "new_york" }, Staffs = { "solo", "part", "full" }, Loads = { "quiet", "breakout" };

	/// <summary>The breakout day's calls, in minutes past midnight: the first try and any retry.</summary>
	private static readonly (string Name, int[] Tries)[] Slots = {
		("10:15, again 2:15", new[] { 615, 855 }),
		("lunch 12:20, again 3:10", new[] { 740, 910 }),
		("2:40 only", new[] { 880 }),
		("10:45, first of two", new[] { 645 }),
		("10:45, second of two", new[] { 645 }),
		("4:30, owner back", new[] { 990 })
	};

	public sealed class Result {
		public string City { get; set; }
		public string Staff { get; set; }
		public string Load { get; set; }
		public int Offered { get; set; }
		public int Saved { get; set; }
		public int[] SavedBySlot { get; set; } = new int[6];
		public int Busy { get; set; }
		public int Unattended { get; set; }
		public int CopiesShipped { get; set; }
		public int CopiesSold { get; set; }
		public int CopiesOnShelves { get; set; }
		public int CopiesAtOffice { get; set; }
		public int UnshippedOrders { get; set; }
		public float Wages { get; set; }
		public float Guarantee { get; set; }
		public float Overhead { get; set; }
		public float CashAtTheFirst { get; set; }
	}

	private int checks;
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }

	public override void _Ready() {
		string wanted = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith(CaseArg, StringComparison.Ordinal));
		try {
			if (wanted == null) Compare();
			else {
				string[] parts = wanted.Substring(CaseArg.Length).Split(':');
				GD.Print(CaseLine + JsonSerializer.Serialize(Play(parts[0], parts[1], parts[2])));
				GetTree().Quit(0);
			}
		} catch (Exception ex) {
			GD.PrintErr($"OFFICE_STARTS_CHECKS_FAIL after {checks} checks: {ex.Message}\n{ex.StackTrace}");
			GetTree().Quit(1);
		}
	}

	private Result Play(string city, string staff, string load) {
		PlayerDesk.AutosaveOffForChecks = true;
		var desk = PlayerDesk.Instance; var clock = TimeManager.Instance;
		bool breakout = load == "breakout";
		if (!desk.FoundLabel("Matched Start", city, out string message)) throw new InvalidOperationException(message);
		desk.DismissLienMorning();
		desk.Label.cashReserves = 3000f;
		int Today() => LocalSceneRoomService.Day(clock.CurrentDate);
		void NextDay() {
			clock.EndDay();
			if (GetTree().Root.FindChild("MorningPaper", true, false) is Control paper) paper.Visible = false;
		}
		var act = ArtistManager.Instance.GetAllArtists().First(a => a.isActive && string.IsNullOrEmpty(a.labelId));
		act.labelId = desk.Label.labelId;
		desk.Label.roster.Add(act);
		while (clock.CurrentDate.DayOfWeek != DayOfWeek.Monday) NextDay();
		if (!CompetitorManager.Instance.ReleasePlayerRecord(desk.Label, act, new Record {
			recordId = Record, title = "Matched Single", artistId = act.artistId, artistName = act.stageName,
			format = ReleaseFormat.Single, primaryGenre = Genre.RnB, hookStrength = .6f, productionQuality = .6f
		}, 0f, 0f, clock.CurrentDate)) throw new InvalidOperationException("the single would not release");
		desk.DebugSetPressStock(Record, 1900, 0, 1900, 0f);
		var shops = desk.StopsInCity(city).Where(s => s.Kind == PlayerDesk.StopKind.Shop).OrderBy(s => s.StopId, StringComparer.Ordinal).ToArray();
		if (shops.Length < Slots.Length) throw new InvalidOperationException($"{city} has only {shops.Length} shops");

		float index = city == "memphis" ? .85f : 1.12f;
		var state = desk.CaptureState();
		state.PendingRings.Clear();
		if (staff != "solo") {
			float wage = MathF.Round((staff == "part" ? 25f : 65f) * index, MidpointRounding.AwayFromZero);
			state.Secretary.Employee = new OfficeEmployment {
				Person = new() { Id = "matched-hire", Name = "Ruth Bell", Shift = staff == "part" ? OfficeShift.Morning : OfficeShift.FullWeek,
					Wage = wage, Switchboard = 6 },
				StartDay = Today(), Guarantee = wage
			};
			state.Secretary.PaidThrough = Today() + 7;
			state.Secretary.WorkCursor = Today() * 1440 + desk.NowMinute;
		}
		if (!desk.RestoreState(state, out message)) throw new InvalidOperationException(message);
		shops = shops.Select(s => desk.StopsInCity(city).Single(live => live.StopId == s.StopId)).ToArray();

		var result = new Result { City = city, Staff = staff, Load = load, Guarantee = desk.OfficeEmployee?.Guarantee ?? 0f };
		int paidOn = -1, month = clock.CurrentDate.month;
		while (clock.CurrentDate.month == month) {
			var weekday = clock.CurrentDate.DayOfWeek;
			bool working = weekday is not (DayOfWeek.Saturday or DayOfWeek.Sunday);
			var today = new List<(int Slot, PlayerDesk.PlayerStop Shop)>();
			if (working && (breakout || weekday == DayOfWeek.Wednesday)) {
				int count = breakout ? Slots.Length : 1;
				for (int slot = 0; slot < count; slot++) {
					var shop = shops[(Today() * Slots.Length + slot) % shops.Length];
					desk.QueueRingForChecks(shop, Record);
					var ring = desk.PendingRingsForChecks.Last(r => r.StopId == shop.StopId && r.RecordId == Record);
					ring.Day = Today();
					ring.Tries = Slots[slot].Tries.ToList();
					ring.RepeatOrder = true;
					today.Add((slot, shop));
				}
			}
			if (working) {
				if (breakout && desk.NowMinute < 16 * 60) clock.SpendMinutes(16 * 60 - desk.NowMinute);
				int hours = (18 * 60 - desk.NowMinute) / 60;
				if (hours > 0) desk.PassTime(hours, out _);
			}
			foreach (var (slot, shop) in today) {
				result.Offered++;
				if (!desk.HasOpenCall(shop.StopId, Record)) continue;
				result.Saved++;
				result.SavedBySlot[slot]++;
			}
			foreach (var shop in shops) {
				foreach (var order in desk.OrdersAt(shop.StopId, Record).ToArray()) {
					int copies = order.RequestedQty;
					if (desk.ReserveOfficeOrder(order, copies, out message) && desk.DispatchOfficeOrder(order, out message)) result.CopiesShipped += copies;
					else result.UnshippedOrders++;
				}
			}
			NextDay();
			if (desk.OfficeEmployee?.LastCheck is { } check && check.Day != paidOn) {
				paidOn = check.Day;
				result.Wages += check.Guarantee + check.Extras;
			}
		}
		result.Busy = desk.Office.BusyAttempts;
		result.Unattended = desk.Office.UnattendedAttempts;
		result.CopiesAtOffice = desk.StockFor(Record)?.Remaining ?? 0;
		int onShelves = desk.StopsInCity(city).Sum(s => s.OnHand.TryGetValue(Record, out var lot) ? lot.Remaining : 0);
		int onTheRoad = desk.OfficeShipments.Sum(p => p.Copies);
		result.CopiesSold = result.CopiesShipped - onShelves - onTheRoad;
		result.CopiesOnShelves = onShelves;
		result.Overhead = desk.OfficeMonthlyOverhead;
		result.CashAtTheFirst = desk.Label.cashReserves;
		return result;
	}

	private void Compare() {
		var shared = OS.GetCmdlineUserArgs().ToArray();
		var results = new List<Result>();
		foreach (string city in Cities)
			foreach (string load in Loads)
				foreach (string staff in Staffs) {
					var args = new List<string> { "--headless", "--path", ProjectSettings.GlobalizePath("res://"),
						"res://SimTools/OfficeStartsChecks.tscn", "--" };
					args.AddRange(shared);
					args.Add($"{CaseArg}{city}:{staff}:{load}");
					var output = new Godot.Collections.Array();
					int exit = OS.Execute(OS.GetExecutablePath(), args.ToArray(), output, readStderr: true);
					string text = output.Count > 0 ? output[0].AsString() : "";
					string line = text.Split('\n').FirstOrDefault(l => l.StartsWith(CaseLine, StringComparison.Ordinal));
					if (exit != 0 || line == null)
						throw new InvalidOperationException($"{city}/{staff}/{load} failed (exit {exit}): " + text.Substring(Math.Max(0, text.Length - 2000)));
					results.Add(JsonSerializer.Deserialize<Result>(line.Substring(CaseLine.Length)));
					GD.Print($"ran {city}/{staff}/{load}");
				}

		GD.Print("city      load      staff  saved   busy  unatt  shipped  sold  unsold  wages    overhead  cash on the 1st");
		foreach (var r in results)
			GD.Print($"{r.City,-9} {r.Load,-9} {r.Staff,-6} {r.Saved + "/" + r.Offered,-7} {r.Busy,-5} {r.Unattended,-6} " +
				$"{r.CopiesShipped,-8} {r.CopiesSold,-5} {r.CopiesOnShelves,-7} ${r.Wages,-7:N0} ${r.Overhead,-8:N0} ${r.CashAtTheFirst:N2}");
		foreach (var r in results.Where(r => r.Load == "breakout" && r.City == "memphis")) {
			GD.Print($"-- {r.Staff}: calls saved by time of day");
			for (int slot = 0; slot < Slots.Length; slot++) GD.Print($"   {Slots[slot].Name}: {r.SavedBySlot[slot]}");
		}

		Result At(string city, string staff, string load) => results.Single(r => r.City == city && r.Staff == staff && r.Load == load);
		foreach (string city in Cities) {
			var (solo, part, full) = (At(city, "solo", "quiet"), At(city, "part", "quiet"), At(city, "full", "quiet"));
			Check(new[] { solo, part, full }.All(r => r.Offered == solo.Offered && r.Saved == r.Offered),
				$"{city}, quiet: every start gets all {solo.Offered} calls");
			Check(solo.CashAtTheFirst > part.CashAtTheFirst && part.CashAtTheFirst > full.CashAtTheFirst,
				$"{city}, quiet: working alone leaves the most cash");
			(solo, part, full) = (At(city, "solo", "breakout"), At(city, "part", "breakout"), At(city, "full", "breakout"));
			Check(solo.Offered == part.Offered && part.Offered == full.Offered && solo.Offered > 0, $"{city}, breakout: the three hear the same calls");
			Check(solo.Saved < part.Saved && part.Saved < full.Saved, $"{city}, breakout: each step up saves more orders ({solo.Saved}, {part.Saved}, {full.Saved})");
			Check(full.SavedBySlot[3] + full.SavedBySlot[4] == full.Offered / Slots.Length,
				$"{city}, breakout: one line gets one of the two simultaneous calls, never both, whoever is on it");
			Check(new[] { solo, part, full }.All(r => r.UnshippedOrders == 0), $"{city}, breakout: every order saved was shipped");
		}
		Check(At("new_york", "full", "quiet").Guarantee > At("memphis", "full", "quiet").Guarantee &&
			At("new_york", "solo", "quiet").Overhead > At("memphis", "solo", "quiet").Overhead, "New York costs more, in wages and in rent");
		GD.Print($"OFFICE_STARTS_CHECKS_PASS checks={checks}");
		GetTree().Quit(0);
	}
}
