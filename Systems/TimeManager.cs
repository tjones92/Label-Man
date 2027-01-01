using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class TimeManager : Node {
	public static TimeManager Instance { get; private set; }

	[ExportGroup("Current State")]
	private GameDate currentDate;
	[Export] private int currentHour = 9;
	// Sub-hour clock (0-59). Phone calls and other short desk actions cost minutes, not whole hours;
	// without this the clock read 9:00 through four consecutive calls and the day felt frozen. Whole-hour
	// actions still go through SpendHours and simply leave the minute hand where it was.
	private int currentMinute;

	[ExportGroup("Settings")]
	[Export] private int workDayStartHour = 9;
	[Export] private int workDayEndHour = 18;
	/// <summary>The clock stops at 3 a.m.: a session or a club night can run that late.</summary>
	[Export] private int maxOvertimeHours = 9;
	/// <summary>Nine o'clock: counters and business lines are shut, and every hour past it costs double in the morning.</summary>
	[Export] private int nightStartHour = 21;

	private List<ScheduledEvent> scheduledEvents = new List<ScheduledEvent>();
	private int nextEventIndex;

	public GameDate CurrentDate => currentDate;
	public int CurrentHour => currentHour;
	public int CurrentMinute => currentMinute;
	public int WorkdayStartHour => workDayStartHour;
	public int RegularWorkdayEndHour => workDayEndHour;
	public int HardStopHour => workDayEndHour + maxOvertimeHours;
	public string RegularWorkdayEndTime => FormatHour(workDayEndHour);
	public string HardStopTime => FormatHour(HardStopHour);
	public int NightStartHour => nightStartHour;
	public string NightStartTime => FormatHour(nightStartHour);
	/// <summary>Minutes from now to the end of the day including overtime. The real budget a sub-hour
	/// action is checked against.</summary>
	public int MinutesRemainingWithOvertime =>
		Mathf.Max(0, DayStopMinute - (currentHour * 60 + currentMinute));
	/// <summary>Asked for a later stop than the hard stop, in minutes from today's midnight, or 0. Only a booked
	/// late-night studio date answers, so the clock can run past midnight for it (24:00 and on stay the same
	/// calendar day until the day is ended) and for nothing else.</summary>
	public Func<int> LateStopProbe;
	/// <summary>The player desk can extend the usual overnight wake time.</summary>
	internal Func<int, int, int> PlayerWakeProbe;
	/// <summary>Where today's clock stops: the hard stop, or later while a late-night date holds the room.</summary>
	public int DayStopMinute => Mathf.Max(HardStopHour * 60, LateStopProbe?.Invoke() ?? 0);
	/// <summary>Hours slept before the next working day after a night that ran past midnight.</summary>
	public const int SleepHoursAfterLateNight = 8;
	public int RegularMinutesRemaining =>
		Mathf.Max(0, workDayEndHour * 60 - (currentHour * 60 + currentMinute));
	public int HoursRemaining => RegularMinutesRemaining / 60;
	public int HoursRemainingWithOvertime => MinutesRemainingWithOvertime / 60;
	public string RegularTimeRemainingText => FormatDuration(RegularMinutesRemaining);
	public string OvertimeRemainingText => FormatDuration(Mathf.Max(0, MinutesRemainingWithOvertime - RegularMinutesRemaining));
	public bool IsWorkDay => !currentDate.IsWeekend;
	public bool IsOvertime => currentHour >= workDayEndHour;
	public bool IsDayOver => currentHour * 60 + currentMinute >= DayStopMinute;
	public bool IsFriday => currentDate.IsFriday;
	public bool IsGameOver => currentDate > GameDate.EndDate;

	public event Action<GameDate> OnDayStarted;
	/// <summary>UI-only signal that the clock was restored from a save. Distinct from OnDayStarted so a load
	/// refreshes date displays without re-running the daily simulation work OnDayStarted drives.</summary>
	public event Action<GameDate> OnClockRestored;
	public event Action<GameDate> OnDayEnded;
	public event Action<GameDate> OnWeekEnded;
	public event Action<GameDate> OnMonthChanged;
	public event Action<GameDate> OnYearChanged;
	public event Action<int> OnHourChanged;
	internal event Action<int, int> OnMinutesSpent;
	public event Action<ScheduledEvent> OnEventTriggered;
	public event Action<ScheduledEvent> OnSkipInterrupted;
	/// <summary>Asked after each day of a multi-day skip: did something happen that the player was waiting on
	/// (a pressing landing, a ship date, a call at the office)? Returns its headline, or null. The scheduled
	/// calendar only knows the chart Fridays and the Grammys; these stops are discovered as the days run.</summary>
	public Func<(string Title, EventType Type)?> PlayerStopProbe;
	/// <summary>Protects a same-day player deadline before ending the current day in a calendar skip.</summary>
	internal Func<string> PlayerDeadlineStop;
	internal Func<string> PlayerPhoneStop;
	public event Action OnGameEnded;

	public override void _EnterTree() {
		if (Instance != null && Instance != this) {
			QueueFree();
			return;
		}
		Instance = this;
	}

	public override void _Ready() {
		currentDate = GameDate.StartDate;
		currentHour = workDayStartHour;
		currentMinute = 0;

		ScheduleChartDays();
		ScheduleGrammyAwards();
		scheduledEvents = scheduledEvents.OrderBy(e => e.date).ToList();
		nextEventIndex = 0;

		OnDayStarted?.Invoke(currentDate);
	}

	/// <summary>Restores the clock from a save, in place. Fields only -- the load flow refreshes the UI, and
	/// firing day/week events here would re-run settlement mid-load. The scheduled chart/Grammy calendar built
	/// in _Ready is date-keyed and stays valid across a load.</summary>
	public void RestoreClock(GameDate date, int hour, int minute = 0) {
		currentDate = date;
		currentHour = hour;
		currentMinute = Mathf.Clamp(minute, 0, 59);
		nextEventIndex = 0;
		OnClockRestored?.Invoke(currentDate);
	}

	public bool CanAffordHours(int hours, bool allowOvertime = false) {
		int availableMinutes = allowOvertime ? MinutesRemainingWithOvertime : RegularMinutesRemaining;
		return hours >= 0 && hours * 60 <= availableMinutes;
	}

	public bool SpendHours(int hours, bool allowOvertime = false) {
		if (!CanAffordHours(hours, allowOvertime)) return false;
		SetClockAfterSpend(currentHour + hours, currentMinute);
		return true;
	}

	/// <summary>Can a sub-hour action fit in what is left of the day (overtime included)?</summary>
	public bool CanAffordMinutes(int minutes) => minutes <= MinutesRemainingWithOvertime;

	/// <summary>
	/// Advance the clock by minutes, rolling whole hours as they fill. Returns false without moving the
	/// clock if the action does not fit in the remaining day. This is the path every Rolodex phone call
	/// takes: a 25-minute call moves the visible clock 25 minutes, not zero and not a full hour.
	/// </summary>
	public bool SpendMinutes(int minutes, bool allowOvertime = true) {
		if (minutes <= 0) return true;
		int budget = allowOvertime ? MinutesRemainingWithOvertime
			: Mathf.Max(0, workDayEndHour * 60 - (currentHour * 60 + currentMinute));
		if (minutes > budget) return false;
		return AdvanceMinutes(minutes);
	}

	internal bool SpendVenueMinutes(int minutes, int closingMinute) =>
		minutes <= 0 || currentHour * 60 + currentMinute + minutes <= closingMinute && AdvanceMinutes(minutes);

	// An intercity bus may still be on the road after the desk's work has stopped.
	internal bool CanBoardBus => currentHour * 60 + currentMinute <= workDayEndHour * 60;
	internal void RideBus(int hours) {
		int total = currentHour * 60 + currentMinute + hours * 60;
		while (total >= 24 * 60 && !IsGameOver) {
			int prevMonth = currentDate.month;
			int prevYear = currentDate.year;
			ProcessDayEnd();
			currentDate = currentDate.NextDay();
			total -= 24 * 60;
			turningDepth++;
			try {
				if (currentDate.month != prevMonth) OnMonthChanged?.Invoke(currentDate);
				if (currentDate.year != prevYear) OnYearChanged?.Invoke(currentDate);
				if (IsGameOver) { OnGameEnded?.Invoke(); return; }
				SceneEcosystemService.Advance(currentDate);
				LocalSceneRoomService.EnsureCalendar(currentDate);
				TriggerEventsForDate(currentDate);
				OnDayStarted?.Invoke(currentDate);
			} finally { turningDepth--; }
		}
		currentHour = total / 60;
		currentMinute = total % 60;
		LocalSceneRoomService.Advance(currentDate, currentHour);
		OnHourChanged?.Invoke(currentHour);
	}

	private bool AdvanceMinutes(int minutes) {
		int total = currentHour * 60 + currentMinute + minutes;
		SetClockAfterSpend(total / 60, total % 60);
		return true;
	}

	public void ForceSpendHours(int hours) {
		SetClockAfterSpend(currentHour + hours, currentMinute);
		if (IsDayOver) EndDay();
	}

	private void SetClockAfterSpend(int hour, int minute) {
		int from = currentHour * 60 + currentMinute;
		currentHour = hour;
		currentMinute = minute;
		int to = hour * 60 + minute;
		if (to > from) OnMinutesSpent?.Invoke(from, to);
		LocalSceneRoomService.Advance(currentDate, currentHour);
		OnHourChanged?.Invoke(currentHour);
	}

	public void EndDay() {
		ProcessDayEnd();
		AdvanceToNextDay();
	}

	/// <summary>True while the calendar turns (day end, week and month close, the next morning). What the desk logs
	/// then is the world's news; what it logs any other time is the echo of the player's own click.</summary>
	public bool TurningTheDay => turningDepth > 0;
	private int turningDepth;

	private void ProcessDayEnd() {
		using var timing = SimulationPerformanceProfiler.Measure(SimulationPerformanceProfiler.Phase.DaySettlement);
		StatureReplayDiagnostics.Mark("day-end:start");
		turningDepth++;
		try {
			using (SimulationPerformanceProfiler.Measure(SimulationPerformanceProfiler.Phase.RoomAdvance))
				LocalSceneRoomService.Advance(currentDate, 24);
			OnDayEnded?.Invoke(currentDate);
			StatureReplayDiagnostics.Mark("day-end:subscribers-complete");
			if (currentDate.IsFriday) {
				OnWeekEnded?.Invoke(currentDate);
				StatureReplayDiagnostics.Mark("week-end:subscribers-complete");
			}
		} finally { turningDepth--; }
	}

	private void ScheduleGrammyAwards() {
		for (int year = GameDate.StartDate.year + 1; year <= GameDate.EndDate.year; year++) {
			GameDate febFirst = new GameDate(year, 2, 1);
			int daysUntilFirstFriday = febFirst.DaysUntil(DayOfWeek.Friday);
			GameDate lastFriday = febFirst.AddDays(daysUntilFirstFriday + 21);

			var grammyEvent = new ScheduledEvent("Grammy Awards", lastFriday, EventType.GrammyAwards) {
				priority = EventPriority.Critical,
				interruptsSkip = true,
				description = "The annual Grammy Awards are announced today for last year's music."
			};
			scheduledEvents.Add(grammyEvent);
		}
	}

	private void AdvanceToNextDay() {
		turningDepth++;
		try { AdvanceToNextDayCore(); } finally { turningDepth--; }
	}

	private void AdvanceToNextDayCore() {
		int previousMonth = currentDate.month;
		int previousYear = currentDate.year;

		// A night that ran past midnight is slept off: the next day starts after a night's sleep, not at nine.
		int ended = currentHour * 60 + currentMinute;
		int wake = Mathf.Max(workDayStartHour * 60, ended - 24 * 60 + SleepHoursAfterLateNight * 60);
		wake = PlayerWakeProbe?.Invoke(ended, wake) ?? wake;
		currentDate = currentDate.NextDay();
		currentHour = wake / 60;
		currentMinute = wake % 60;

		if (currentDate.month != previousMonth) {
			if (StatureReplayDiagnostics.Observer == null) OnMonthChanged?.Invoke(currentDate);
			else if (OnMonthChanged != null) foreach (Action<GameDate> subscriber in OnMonthChanged.GetInvocationList()) {
				StatureReplayDiagnostics.Mark("month:before:" + subscriber.Method.DeclaringType?.Name + "." + subscriber.Method.Name);
				subscriber(currentDate);
				StatureReplayDiagnostics.Mark("month:after:" + subscriber.Method.DeclaringType?.Name + "." + subscriber.Method.Name);
			}
		}
		if (currentDate.year != previousYear) OnYearChanged?.Invoke(currentDate);

		if (IsGameOver) {
			OnGameEnded?.Invoke();
			return;
		}

		using (SimulationPerformanceProfiler.Measure(SimulationPerformanceProfiler.Phase.SceneEcosystem))
			SceneEcosystemService.Advance(currentDate);
		using (SimulationPerformanceProfiler.Measure(SimulationPerformanceProfiler.Phase.RoomCalendar))
			LocalSceneRoomService.EnsureCalendar(currentDate);
		TriggerEventsForDate(currentDate);
		OnDayStarted?.Invoke(currentDate);
		StatureReplayDiagnostics.Mark("day-start:subscribers-complete");
	}

	public ScheduledEvent SkipToDate(GameDate targetDate, EventPriority minimumInterruptPriority = EventPriority.High) {
		while (currentDate < targetDate && !IsGameOver) {
			if (PlayerDeadlineStop?.Invoke() is string deadline) {
				var stop = new ScheduledEvent(deadline, currentDate, EventType.Reminder) { priority = EventPriority.High };
				OnSkipInterrupted?.Invoke(stop);
				return stop;
			}
			if (PlayerPhoneStop?.Invoke() is string caller) {
				var stop = new ScheduledEvent(caller, currentDate, EventType.IncomingCall) { priority = EventPriority.High };
				OnSkipInterrupted?.Invoke(stop);
				return stop;
			}
			ProcessDayEnd();
			GameDate tomorrow = currentDate.NextDay();
			var interruptEvent = GetInterruptEventForDate(tomorrow, minimumInterruptPriority);

			AdvanceToNextDay();

			// The day-start handlers have run, so anything the player was waiting on (the vinyl, a ship date, a
			// ringing office) has already happened by now. The probe is drained every day so a stop never
			// carries over into the next skip.
			var playerStop = PlayerStopProbe?.Invoke();
			if (interruptEvent == null && playerStop != null) {
				interruptEvent = new ScheduledEvent(playerStop.Value.Title, currentDate, playerStop.Value.Type) {
					priority = EventPriority.High
				};
			}
			if (interruptEvent != null) {
				OnSkipInterrupted?.Invoke(interruptEvent);
				return interruptEvent;
			}
		}
		return null;
	}

	public ScheduledEvent SkipToFriday() {
		if (currentDate.IsFriday) {
			return SkipToDate(currentDate.AddDays(7), EventPriority.High);
		}
		return SkipToDate(currentDate.AddDays(currentDate.DaysUntilFriday), EventPriority.High);
	}

	public ScheduledEvent SkipDays(int days) {
		return SkipToDate(currentDate.AddDays(days), EventPriority.Critical);
	}

	public ScheduledEvent SkipToNextEvent() {
		var nextEvent = GetNextEvent();
		if (nextEvent != null && nextEvent.date > currentDate) {
			return SkipToDate(nextEvent.date, EventPriority.High);
		}
		return null;
	}

	private void AdvanceEventCursor(GameDate date) {
		while (nextEventIndex < scheduledEvents.Count && scheduledEvents[nextEventIndex].date < date)
			nextEventIndex++;
	}

	private ScheduledEvent GetInterruptEventForDate(GameDate date, EventPriority minimumPriority) {
		AdvanceEventCursor(date);
		ScheduledEvent best = null;
		for (int i = nextEventIndex; i < scheduledEvents.Count; i++) {
			ScheduledEvent e = scheduledEvents[i];
			if (e.date > date) break;
			if (e.date == date && e.interruptsSkip && e.priority >= minimumPriority && (best == null || e.priority > best.priority))
				best = e;
		}
		return best;
	}

	public void ScheduleEvent(ScheduledEvent evt) {
		scheduledEvents.Add(evt);
		scheduledEvents = scheduledEvents.OrderBy(e => e.date).ToList();
		nextEventIndex = 0;
	}

	public void CancelEvent(string eventId) {
		scheduledEvents.RemoveAll(e => e.eventId == eventId);
		nextEventIndex = 0;
	}

	public List<ScheduledEvent> GetEventsForDate(GameDate date) {
		return scheduledEvents.Where(e => e.date == date).ToList();
	}

	public List<ScheduledEvent> GetUpcomingEvents(int days = 7) {
		GameDate endDate = currentDate.AddDays(days);
		return scheduledEvents.Where(e => e.date >= currentDate && e.date <= endDate).ToList();
	}

	public ScheduledEvent GetNextEvent() {
		return scheduledEvents.Where(e => e.date > currentDate).OrderBy(e => e.date).FirstOrDefault();
	}

	private ScheduledEvent GetInterruptEventForDate(GameDate date) {
		AdvanceEventCursor(date);
		ScheduledEvent best = null;
		for (int i = nextEventIndex; i < scheduledEvents.Count; i++) {
			ScheduledEvent e = scheduledEvents[i];
			if (e.date > date) break;
			if (e.date == date && e.interruptsSkip && (best == null || e.priority > best.priority))
				best = e;
		}
		return best;
	}

	private void TriggerEventsForDate(GameDate date) {
		AdvanceEventCursor(date);
		List<ScheduledEvent> todaysEvents = null;
		for (int i = nextEventIndex; i < scheduledEvents.Count; i++) {
			ScheduledEvent e = scheduledEvents[i];
			if (e.date > date) break;
			if (e.date == date) (todaysEvents ??= new List<ScheduledEvent>()).Add(e);
		}
		if (todaysEvents == null) return;
		for (int i = 0; i < todaysEvents.Count; i++) {
			OnEventTriggered?.Invoke(todaysEvents[i]);
		}
		bool removed = false;
		for (int i = scheduledEvents.Count - 1; i >= 0; i--) {
			ScheduledEvent e = scheduledEvents[i];
			if (e.date == date && e.eventType != EventType.ChartDay) {
				scheduledEvents.RemoveAt(i);
				removed = true;
			}
		}
		if (removed) nextEventIndex = Math.Min(nextEventIndex, scheduledEvents.Count);
	}

	private void ScheduleChartDays() {
		GameDate date = GameDate.StartDate;
		while (date <= GameDate.EndDate) {
			if (date.IsFriday) {
				var chartDay = new ScheduledEvent("Chart Day", date, EventType.ChartDay) {
					priority = EventPriority.High,
					interruptsSkip = true,
					description = "Billboard Hot 100 updates"
				};
				scheduledEvents.Add(chartDay);
			}
			date = date.NextDay();
		}
	}

	public int DaysUntilEvent(EventType type) {
		var evt = scheduledEvents.Where(e => e.eventType == type && e.date > currentDate).OrderBy(e => e.date).FirstOrDefault();
		if (evt == null) return -1;
		return DaysBetween(currentDate, evt.date);
	}

	public int DaysBetween(GameDate from, GameDate to) {
		DateTime fromDt = new DateTime(from.year, from.month, from.day);
		DateTime toDt = new DateTime(to.year, to.month, to.day);
		return (int)(toDt - fromDt).TotalDays;
	}

	// Hours past midnight (24 and on, during a late-night date) read as the small hours of the morning.
	public string GetTimeString() {
		int hour = currentHour % 24;
		int displayHour = hour > 12 ? hour - 12 : hour;
		if (displayHour == 0) displayHour = 12;
		string ampm = hour >= 12 ? "PM" : "AM";
		return $"{displayHour}:{currentMinute:D2} {ampm}";
	}

	private static string FormatHour(int hour) {
		hour %= 24;
		int displayHour = hour > 12 ? hour - 12 : hour == 0 ? 12 : hour;
		string ampm = hour >= 12 ? "PM" : "AM";
		return $"{displayHour}:00 {ampm}";
	}

	private static string FormatDuration(int minutes) {
		if (minutes <= 0) return "0m";
		int hours = minutes / 60;
		int remainder = minutes % 60;
		if (hours == 0) return $"{remainder}m";
		return remainder == 0 ? $"{hours}h" : $"{hours}h {remainder}m";
	}

	public string GetDayStatus() {
		if (IsDayOver) return "Day Over";
		if (IsOvertime) return "Overtime";
		if (HoursRemaining <= 2) return "Late Afternoon";
		if (currentHour < 12) return "Morning";
		return "Afternoon";
	}

	// Removed [ContextMenu] attributes for Godot
	public void DebugAdvanceDay() {
		EndDay();
		GD.Print($"Advanced to {currentDate.ToLongString()}");
	}

	public void DebugAdvanceWeek() => DebugAdvanceWeek(quiet: false);

	public void DebugAdvanceWeek(bool quiet) {
		SkipDays(7);
		if (!quiet) GD.Print($"Advanced to {currentDate.ToLongString()}");
	}

	public void DebugSkipToFriday() {
		var result = SkipToFriday();
		if (result != null) GD.Print($"Skip interrupted by: {result.title}");
		else GD.Print($"Skipped to Friday: {currentDate.ToLongString()}");
	}

	public void DebugLogUpcomingEvents() {
		var events = GetUpcomingEvents(14);
		GD.Print($"=== Upcoming Events (next 14 days) ===");
		foreach (var evt in events) {
			GD.Print($"{evt.date.ToShortString()}: {evt.title} ({evt.eventType})");
		}
	}

	public void DebugSpendHours() {
		if (SpendHours(2)) {
			GD.Print($"Spent 2 hours. Now: {GetTimeString()}, {HoursRemaining}h remaining");
		} else {
			GD.Print("Not enough hours remaining");
		}
	}
}
