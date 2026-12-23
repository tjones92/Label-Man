/// <summary>What earned a gold record in the 1960s: a single had to sell a million copies, and an LP a million dollars at the
/// manufacturer's price, taken as a third of list. (500,000 copies became gold for LPs in 1975 and singles in 1989.) Only
/// what is shown on the wall and the cards reads this; nothing in the simulation does.</summary>
public static class GoldRecordAward {
	public const int SingleCopies = 1_000_000;
	private const double LpDollars = 1_000_000, MonoLpList = 3.98, StereoLpList = 4.98;

	public static bool IsGold(Record record, int copies) => record?.format == ReleaseFormat.Album
		? copies * (record.album?.isStereo == true ? StereoLpList : MonoLpList) / 3 >= LpDollars
		: copies >= SingleCopies;

	/// <summary>What the record did to earn it, for the announcement.</summary>
	public static string Passed(Record record) => record?.format == ReleaseFormat.Album ? "a million dollars in sales" : "a million copies";
}
