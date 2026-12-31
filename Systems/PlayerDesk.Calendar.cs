using System;

/// <summary>Which days the banks, the post and the trade work: every test of a working day on the player's side.</summary>
public partial class PlayerDesk {
	private static bool Weekend(int day) => LocalSceneRoomService.Date(day).DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
	/// <summary>A weekday that isn't a holiday for the trade: plants, distributors, freight houses and offices.</summary>
	internal static bool TradeDay(int day) => !Weekend(day) && !PeriodHolidays.TradeClosed(LocalSceneRoomService.Date(day));
	internal static bool BankDay(int day) => !Weekend(day) && !PeriodHolidays.BankClosed(LocalSceneRoomService.Date(day));
	/// <summary>The post goes round Monday to Saturday, except on the holidays.</summary>
	private static bool PostDay(int day) => LocalSceneRoomService.Date(day) is var date && date.DayOfWeek != DayOfWeek.Sunday && !PeriodHolidays.BankClosed(date);
	/// <summary>Shops and freight counters: closed on Sundays and the big holidays.</summary>
	internal static bool ShopDay(int day) => LocalSceneRoomService.Date(day) is var date && date.DayOfWeek != DayOfWeek.Sunday && !PeriodHolidays.TradeClosed(date);

	private static int CountDays(int day, int days, Func<int, bool> open) {
		while (days > 0) if (open(++day)) days--;
		return day;
	}
	private static int OfficeBusinessDay(int day, int days) => CountDays(day, days, TradeDay);
	internal static int BankBusinessDay(int day, int days) => CountDays(day, days, BankDay);
	internal static int MailDay(int day, int days) => CountDays(day, days, PostDay);

	/// <summary>A day of this shift that is worked. Pay goes by <see cref="OfficeShiftDay"/>: the staff are paid for holidays.</summary>
	private static bool OfficeWorkingDay(int day, OfficeShift shift) => OfficeShiftDay(day, shift) && !PeriodHolidays.TradeClosed(LocalSceneRoomService.Date(day));

	/// <summary>The one closing the calendar can't show: announced in the Sunday paper, the day before.</summary>
	private void AnnounceMourning(GameDate date) {
		if (date.CompareTo(PeriodHolidays.Mourning.AddDays(-1)) == 0)
			Note("The President's funeral is tomorrow. The banks, the post office and nearly every business will be closed.");
	}
}
