using System;
using System.Collections.Generic;
using System.Linq;

public enum TestPressingFault { Clean, OffCentre, BadStamper, BadLacquer }
public enum TestPressingAnswer { None, Passed, SentBack }

// ============================================================================================
// WHAT THE PLANT TELLS YOU (SimTools/PeriodPaperworkDirective.md steps 1a and 1b).
//
// A missed plant or printer call still costs the days, and nobody leaves a note. The desk goes on
// showing the date the plant quoted (PressOrder.ShownArrives) until the boxes fail to come, you ring
// the plant, or a secretary does. A first run is preceded by a test pressing in the mail: play it, then
// pass it or send it back. No answer is a yes.
//
// Player only. Every draw is a keyed hash, so no AI world moves. The fault odds, the delays and the
// shares of bad copies are authored: no 1960 figure was found for any of them.
// ============================================================================================
public partial class PlayerDesk {
	public const int PlantCallMinutes = 5;
	public const int TestPressingListenMinutes = 10;
	private const int TestPressingMailDays = 2;
	private static float PlantCallToll => OfficeFarToll(PlantCallMinutes);
	public static string PlantCallCostText => $"{PlantCallMinutes}m · ${PlantCallToll:F2}";

	private GameDate PlantToday => TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;

	// ---- the date you were given ---------------------------------------------------------------------------

	/// <summary>The run has moved. <paramref name="told"/> is false when the call that would have said so went unanswered.</summary>
	private void SlipRun(PressOrder order, int days, bool told, bool forProof = false) {
		order.QueueComplete = order.QueueComplete.AddDays(days);
		order.Arrives = order.Arrives.AddDays(days);
		if (!told) { order.SlipDays += days; order.SlipForProof = forProof; return; }
		HearPlantDate(order);
	}

	/// <summary>Somebody at the plant has said the real date. True when it was news.</summary>
	private bool HearPlantDate(PressOrder order) {
		bool news = order.SlipDays > 0;
		order.SlipDays = 0;
		order.SlipForProof = false;
		order.LateNoted = false;
		HoldPreOrdersForArrival(order.RecordId);
		MoveReleaseBehindRun(order);
		return news;
	}

	/// <summary>Why the owner can't ring the plant right now, or null.</summary>
	public string PlantCallBlocked() {
		if (Label == null || IsGameOver || !AtOfficeDesk) return "Call from your label's office.";
		if (!TradeDay(SceneDay) || NowMinute < 9 * 60 || NowMinute + PlantCallMinutes > 17 * 60)
			return "The plant picks up Monday to Friday, 9 AM to 5 PM." + PeriodHolidays.ClosedNote(PlantToday, bank: false);
		if (AvailableOutgoingLine() == 0) return "The line is in use.";
		return TimeManager.Instance?.CanAffordMinutes(PlantCallMinutes) == true ? null : "Not enough time left today.";
	}

	/// <summary>The owner's own call: five minutes and a toll on the next bill, for the date the plant is really working to.</summary>
	public bool RingThePlant(string recordId, out string message) {
		message = PlantCallBlocked();
		if (message != null) return false;
		var order = PressingOrderFor(recordId);
		if (order == null) { message = "The plant has nothing of that one on order."; return false; }
		if (!TakePlantCall(order)) { message = "The plant call needs a free line and five minutes."; return false; }
		string date = order.Arrives.ToHeadlineString();
		bool forProof = order.SlipForProof;
		string said = !HearPlantDate(order) ? $"\"It's on schedule. You'll have it {date}.\""
			: forProof ? $"\"We rang you about that label copy and never got your initials, so it sat. You'll have it {date}.\""
			: $"\"A big job went ahead of yours. We rang you about it. You'll have it {date}.\"";
		message = $"The plant, about \"{TitleForRecord(recordId)}\": {said}";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	private bool TakePlantCall(PressOrder order) {
		int day = SceneDay;
		if (!TakeOfficePhoneTime(PlantCallMinutes)) return false;
		Office.Tolls.Add(new("Pressing plant", order.RecordId, "Owner", day, PlantCallMinutes, PlantCallToll));
		return true;
	}

	/// <summary>Morning at the desk: boxes that didn't come on the day you were given, and a test pressing in the mail.</summary>
	private void PlantMailAtDawn(GameDate date) {
		if (!AtHome) return;   // it waits; the note is made on the first morning somebody is there to see it
		int today = LocalSceneRoomService.Day(date);
		foreach (var order in pressOrders) {
			string title = TitleForRecord(order.RecordId);
			if (order.LateOn(date) && !order.LateNoted) {
				order.LateNoted = true;
				string due = order.ShownArrives == date ? "today" : order.ShownArrives.ToHeadlineString();
				Note($"The boxes of \"{title}\" were due {due}. Nothing came.");
				FlagSkipStop($"The vinyl for \"{title}\" didn't come", EventType.Reminder);
			}
			if (order.SampleDay > 0 && !order.SampleNoted && today >= order.SampleDay && TestPressingOpen(order)) {
				order.SampleNoted = true;
				Note($"A test pressing of \"{title}\" came in the mail. The plant runs the job after {LocalSceneRoomService.Date(TestPressingAnswerBy(order)).ToHeadlineString()} unless it hears from you.");
				FlagSkipStop($"A test pressing of \"{title}\" came in the mail", EventType.Reminder);
			}
		}
	}

	// ---- the test pressing ---------------------------------------------------------------------------------

	/// <summary>First runs only: a repress comes off metal that has already been passed. A queue too short for the mail both
	/// ways gets no sample, and no hidden fault either.</summary>
	private static void ScheduleTestPressing(PressOrder order) {
		int arrives = BankBusinessDay(LocalSceneRoomService.Day(order.PlatingComplete), TestPressingMailDays);
		int by = PlantDayBefore(LocalSceneRoomService.Day(order.QueueComplete));
		if (arrives > by) return;
		order.SampleDay = arrives;
		order.SampleBy = by;
	}

	private static int PlantDayBefore(int day) {
		day--;
		while (!TradeDay(day)) day--;
		return day;
	}

	/// <summary>The last day the plant will still listen. A run moved up the queue closes sooner; one that slips later doesn't reopen.</summary>
	public int TestPressingAnswerBy(PressOrder order) => Math.Min(order.SampleBy, PlantDayBefore(LocalSceneRoomService.Day(order.QueueComplete)));

	/// <summary>The sample is on the desk and the plant is still waiting to hear.</summary>
	public bool TestPressingOpen(PressOrder order) => order is { SampleDay: > 0, SampleAnswer: TestPressingAnswer.None } &&
		SceneDay >= order.SampleDay && SceneDay <= TestPressingAnswerBy(order);

	public IEnumerable<PressOrder> TestPressings() => pressOrders.Where(TestPressingOpen).OrderBy(TestPressingAnswerBy);

	private string TestPressingKey(PressOrder order) =>
		$"{BandLife.WorldSeed}|{Label.labelId}|test-pressing|{order.RecordId}|{LocalSceneRoomService.Day(order.Ordered)}";

	private TestPressingFault FaultOf(PressOrder order) {
		if (order.SampleDay <= 0) return TestPressingFault.Clean;
		float draw = MixedUnit(TestPressingKey(order) + "|fault");
		return draw < .08f ? TestPressingFault.OffCentre : draw < .16f ? TestPressingFault.BadStamper :
			draw < .20f ? TestPressingFault.BadLacquer : TestPressingFault.Clean;
	}

	private static float BadShare(TestPressingFault fault) => fault switch {
		TestPressingFault.OffCentre => .05f, TestPressingFault.BadStamper => .10f, TestPressingFault.BadLacquer => .08f, _ => 0f
	};

	/// <summary>What comes out of the speaker. It never names the cause: that is the foreman's trade.</summary>
	public string TestPressingSound(PressOrder order) => FaultOf(order) switch {
		TestPressingFault.OffCentre => "The long notes waver, a little sharp and then a little flat, once every turn. The arm sways as it tracks.",
		TestPressingFault.BadStamper => "It crackles all the way through, on both sides. You wipe it and play it again, and the crackle is in the same places.",
		TestPressingFault.BadLacquer => "Every \"s\" spits, and the last half minute breaks up when the singer leans in. It didn't do that on the tape.",
		_ => (int)(MixedUnit(TestPressingKey(order) + "|clean") * 3) switch {
			0 => "Quiet surfaces, and it sounds like the tape.",
			1 => "A tick or two in the lead-in, then it settles down. It sounds like the tape.",
			_ => "A little hiss under the opening, like every 45 you own. The rest is what you cut."
		}
	};

	public bool PlayTestPressing(string recordId, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		var order = pressOrders.FirstOrDefault(o => o.RecordId == recordId && TestPressingOpen(o));
		if (order == null) { message = "The plant has already gone ahead with that run."; return false; }
		if (order.SampleHeard) { message = TestPressingSound(order); return true; }
		if (!DeskSpendMinutes(TestPressingListenMinutes)) { message = "Both sides take ten minutes, and there isn't that much day left."; return false; }
		order.SampleHeard = true;
		message = TestPressingSound(order);
		Changed?.Invoke();
		return true;
	}

	public bool PassTestPressing(string recordId, out string message) {
		if (!HeardTestPressing(recordId, out var order, out message)) return false;
		order.SampleAnswer = TestPressingAnswer.Passed;
		message = $"You passed the test pressing of \"{TitleForRecord(recordId)}\". The run goes ahead.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>A slip in the mail costs nothing but the two days it takes to get there.</summary>
	public bool CanMailTestPressingBack(PressOrder order) => TestPressingOpen(order) &&
		BankBusinessDay(SceneDay, TestPressingMailDays) <= TestPressingAnswerBy(order);

	public bool ReturnTestPressing(string recordId, bool byMail, out string message) {
		if (!HeardTestPressing(recordId, out var order, out message)) return false;
		if (byMail && !CanMailTestPressingBack(order)) { message = "A slip wouldn't get there before they run it. Ring them."; return false; }
		if (!byMail && PlantCallBlocked() is { } blocked) { message = blocked; return false; }
		var fault = FaultOf(order);
		float recut = fault == TestPressingFault.BadLacquer ? PressLacquerSetup : 0f;
		if (Label.cashReserves < recut) { message = $"It needs a new lacquer, and you're ${recut - Label.cashReserves:N0} short of the ${recut:N0}."; return false; }
		if (!byMail && !TakePlantCall(order)) { message = "The plant call needs a free line and five minutes."; return false; }

		int days = fault switch {
			TestPressingFault.BadStamper => 5,
			TestPressingFault.BadLacquer => 8 + (int)(MixedUnit(TestPressingKey(order) + "|recut") * 5),
			_ => 3
		} + (byMail ? BankBusinessDay(SceneDay, TestPressingMailDays) - SceneDay : 0);
		order.SampleAnswer = TestPressingAnswer.SentBack;
		SlipRun(order, days, told: true);
		Label.cashReserves -= recut;
		Label.monthlyExpenses += recut;
		order.Cost += recut;
		string cause = fault switch {
			TestPressingFault.OffCentre => "The hole was off centre. They'll set it right.",
			TestPressingFault.BadStamper => "The stamper was no good. They'll grow another.",
			TestPressingFault.BadLacquer => $"The trouble is in the lacquer. A new one is ${recut:N0}.",
			_ => "The foreman played one himself and couldn't hear anything wrong. He pulled the job to look, and it lost its place."
		};
		message = $"{(byMail ? "You mailed the test pressing back with a note. " : "")}{cause} \"{TitleForRecord(recordId)}\" is due {order.Arrives.ToHeadlineString()} now.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	private bool HeardTestPressing(string recordId, out PressOrder order, out string message) {
		order = null;
		if (!RequirePhysicalOffice(out message)) return false;
		order = pressOrders.FirstOrDefault(o => o.RecordId == recordId && TestPressingOpen(o));
		if (order == null) { message = "The plant has already gone ahead with that run."; return false; }
		if (!order.SampleHeard) { message = "Play it first."; return false; }
		return true;
	}

	/// <summary>The run was pressed with whatever was wrong with the sample. Nobody at the office counts bad copies in a sealed box.
	/// Injection-molded styrene adds a 2% crack/warp defect rate vs. compression-molded PVC vinyl.</summary>
	private void MarkBadCopies(PressOrder order, PressStock stock) {
		int sellable = order.Quantity - Math.Clamp(order.PromoQuantity, 0, order.Quantity);
		if (order.Medium == PressMedium.Styrene) {
			stock.HasStyrene = true;
			stock.BadCopies += (int)Math.Round(sellable * StyreneDefectRate);
		}
		var fault = FaultOf(order);
		if (fault == TestPressingFault.Clean || order.SampleAnswer == TestPressingAnswer.SentBack) return;
		if (order.SampleDay > TestPressingAnswerBy(order)) return;   // moved up the queue before the sample could come
		stock.BadFault = fault;
		stock.BadCopies += (int)Math.Round(sellable * BadShare(fault));
	}

	internal void MarkBadCopiesForChecks(PressOrder order, PressStock stock) => MarkBadCopies(order, stock);

	/// <summary>Customers bring some of the day's sales back and the shop swaps them off the shelf: copies gone that nobody pays for.</summary>
	private void SwapBadCopies(PlayerStop stop, string recordId, ConsignmentLot lot, int sold, GameDate today) {
		if (lot.Remaining <= 0 || StockFor(recordId) is not { BadCopies: > 0 } stock) return;
		float expected = sold * (BadShare(stock.BadFault) + (stock.HasStyrene ? StyreneDefectRate : 0f));
		int back = (int)expected;
		if (MixedUnit($"{BandLife.WorldSeed}|bad-copy|{recordId}|{stop.StopId}|{LocalSceneRoomService.Day(today)}") < expected - back) back++;
		back = Math.Min(back, Math.Min(lot.Remaining, stock.BadCopies));
		if (back <= 0) return;
		lot.Remaining -= back;
		stock.BadCopies -= back;
		if (stock.BadNoted) return;
		stock.BadNoted = true;
		string trouble = stock.BadFault switch {
			TestPressingFault.OffCentre => "it wavered", TestPressingFault.BadStamper => "it crackled", _ => "it broke up near the end"
		};
		Note($"A card from {stop.DisplayName}: \"Had \"{TitleForRecord(recordId)}\" brought back because {trouble}. I swapped it off the shelf. I don't expect it's the last.\"");
	}

	internal TestPressingFault TestPressingFaultForChecks(PressOrder order) => FaultOf(order);
	internal void ScheduleTestPressingForChecks(PressOrder order) => ScheduleTestPressing(order);
	internal void SwapBadCopiesForChecks(PlayerStop stop, string recordId, ConsignmentLot lot, int sold, GameDate today) => SwapBadCopies(stop, recordId, lot, sold, today);
}
