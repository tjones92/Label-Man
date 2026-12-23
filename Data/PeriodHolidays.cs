using System;

/// <summary>
/// The holidays of the 1960s, on their fixed dates (the Monday holidays came in 1971); one that falls on a Sunday is kept on
/// the Monday. Banks and the post close for all eight. Plants, distributors, freight and offices close for the six big ones
/// and work through Washington's Birthday and Veterans Day *(authored: practice varied by town and trade)*. November 25,
/// 1963, the day of President Kennedy's funeral, closed nearly everything; nobody can know of it beforehand, so
/// <see cref="NameOn"/> gives it a name only to someone living that day. Read by the player's desk only; the AI labels and
/// the weekly charts have no holidays.
/// </summary>
public static class PeriodHolidays {
	public static readonly GameDate Mourning = new(1963, 11, 25);

	/// <summary>The holiday kept on this date, or null.</summary>
	public static string On(GameDate date) {
		if (Kept(date, out string name)) return name;
		if (date.DayOfWeek == DayOfWeek.Monday && Kept(date.AddDays(-1), out name)) return name;
		return null;
	}

	private static bool Kept(GameDate d, out string name) => (name = (d.month, d.day) switch {
		(1, 1) => "New Year's Day",
		(2, 22) => "Washington's Birthday",
		(5, 30) => "Memorial Day",
		(7, 4) => "Independence Day",
		(9, <= 7) when d.DayOfWeek == DayOfWeek.Monday => "Labor Day",
		(11, 11) => "Veterans Day",
		(11, >= 22 and <= 28) when d.DayOfWeek == DayOfWeek.Thursday => "Thanksgiving",
		(12, 25) => "Christmas",
		_ => null
	}) != null;

	public static bool BankClosed(GameDate date) => On(date) != null || date.CompareTo(Mourning) == 0;
	public static bool TradeClosed(GameDate date) => On(date) is { } name ? name is not ("Washington's Birthday" or "Veterans Day") : date.CompareTo(Mourning) == 0;

	/// <summary>What today is called, the day of mourning included.</summary>
	public static string NameOn(GameDate today) => On(today) ?? (today.CompareTo(Mourning) == 0 ? "the day of mourning" : null);
	/// <summary>" Closed today for Thanksgiving.", or nothing.</summary>
	public static string ClosedNote(GameDate today, bool bank) => (bank ? BankClosed(today) : TradeClosed(today)) ? $" Closed today for {NameOn(today)}." : "";
}
