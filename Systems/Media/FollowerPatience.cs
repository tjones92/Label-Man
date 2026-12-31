using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

/// <summary>
/// Which followers buy, and how long they wait (FollowerBuyingNotes.md). Three switches; the game profile has the two LP ones on. All are read when
/// a release's launch book opens; a book already open keeps the rules it opened under. Draws no RNG.
/// <list type="bullet">
/// <item><c>--follower-lp-fan-split[=youngFan,youngCasual,adultFan,adultCasual]</c>: an LP's book asks the act's earned
/// buyers (<see cref="ArtistFanbase"/> heads) and its casual followers at different rates. Off, every young follower asks
/// at 0.12 and every adult at 0.30, so a teenager who had never bought the act was likelier to get the LP than the 45.</item>
/// <item><c>--follower-lp-wait[=adultWeeks,youngWeeks]</c>: the LP book is spent as people find the money, half of it by
/// those weeks, instead of 50/30/20 and then nothing. The total is unchanged.</item>
/// <item><c>--player-single-follower-wait[=weeks]</c>: a player single's casual followers buy over a season, as rivals' do,
/// and are counted apart from its returning buyers. Idle where the audience rungs cover the single.</item>
/// </list>
/// The rates and waits are fitted, not sourced: the 1961 NORC buyer survey has no LPs by age, and says most buyers wait
/// but not for how long.
/// </summary>
public static class FollowerPatience {
	public const string SplitSwitch = "--follower-lp-fan-split", WaitSwitch = "--follower-lp-wait", PlayerSingleSwitch = "--player-single-follower-wait";
	/// <summary>Clearing weeks a waiting book stays open. By then under 1% of an LP's teenagers (7-week half) are left.</summary>
	public const int AlbumWeeks = 52, SingleWeeks = 26;
	private static readonly float[] DefaultRates = { 0.20f, 0.03f, 0.47f, 0.19f }, DefaultWaits = { 4f, 7f }, DefaultSingleWait = { 4f };
	private static float[] rates, waits, singleWait;
	private static double[] adultWaitTable, youngWaitTable, singleWaitTable;
	private static float adultWaitHalf, youngWaitHalf, singleWaitHalf;
	public static bool Split => rates != null;
	public static bool Wait => waits != null;
	public static bool PlayerSingles => singleWait != null;

	private static double[] BuildBoughtTable(float half, int openWeeks) {
		var table = new double[openWeeks + 1];
		double denom = 1d - Math.Pow(.5, openWeeks / (double)half);
		for (int w = 1; w < openWeeks; w++)
			table[w] = (1d - Math.Pow(.5, w / (double)half)) / denom;
		table[openWeeks] = 1d;
		return table;
	}

	private static void RebuildBoughtTables() {
		if (waits != null) {
			adultWaitHalf = waits[0];
			youngWaitHalf = waits[1];
			adultWaitTable = BuildBoughtTable(adultWaitHalf, AlbumWeeks);
			youngWaitTable = BuildBoughtTable(youngWaitHalf, AlbumWeeks);
		} else {
			adultWaitTable = youngWaitTable = null;
			adultWaitHalf = youngWaitHalf = 0f;
		}
		if (singleWait != null) {
			singleWaitHalf = singleWait[0];
			singleWaitTable = BuildBoughtTable(singleWaitHalf, SingleWeeks);
		} else {
			singleWaitTable = null;
			singleWaitHalf = 0f;
		}
	}

	internal static void Configure(IEnumerable<string> arguments, bool purchaseIntent) {
		var args = (arguments ?? Array.Empty<string>()).ToArray();
		rates = Read(args, SplitSwitch, DefaultRates, 0f, 1f);
		waits = Read(args, WaitSwitch, DefaultWaits, 0.5f, 26f);
		singleWait = Read(args, PlayerSingleSwitch, DefaultSingleWait, 0.5f, 13f);
		if ((Split || Wait || PlayerSingles) && !purchaseIntent)
			throw new ArgumentException("Follower patience switches require causal follower purchase intent.");
		if (Wait && MediaFollowerDemand.AlbumCasualShare > 0f)
			throw new ArgumentException($"{WaitSwitch} and {MediaFollowerDemand.AlbumCasualPrefix} both time the LP book; use one.");
		RebuildBoughtTables();
	}

	private static float[] Read(string[] args, string name, float[] fallback, float min, float max) {
		var found = args.Where(a => a == name || a.StartsWith(name + "=", StringComparison.Ordinal)).ToArray();
		if (found.Length == 0) return null;
		if (found.Length > 1) throw new ArgumentException($"Name {name} once.");
		if (found[0] == name) return fallback;
		string[] parts = found[0][(name.Length + 1)..].Split(',');
		var values = new float[parts.Length];
		for (int i = 0; i < parts.Length; i++)
			if (!float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out values[i]) || !(values[i] >= min && values[i] <= max))
				throw new ArgumentException($"{name} values must be between {min} and {max}.");
		return values.Length == fallback.Length ? values : throw new ArgumentException($"{name} takes {fallback.Length} value(s).");
	}

	internal static void SetForChecks(bool split = false, bool wait = false, bool playerSingles = false) {
		rates = split ? DefaultRates : null; waits = wait ? DefaultWaits : null; singleWait = playerSingles ? DefaultSingleWait : null;
		RebuildBoughtTables();
	}

	/// <summary>What one region's LP book asks for, young and adult, given how many of each age are earned buyers.</summary>
	internal static (float Young, float Adult) AlbumIntent(float young, float adult, float youngFans, float adultFans) {
		young = Math.Max(0f, young); adult = Math.Max(0f, adult);
		if (!Split) {
			var (perY, perA) = MediaFollowing.AdvancePerFollower(ReleaseFormat.Album);
			return (young * perY, adult * perA);
		}
		float yf = Math.Clamp(youngFans, 0f, young), af = Math.Clamp(adultFans, 0f, adult);
		return (yf * rates[0] + (young - yf) * rates[1], af * rates[2] + (adult - af) * rates[3]);
	}

	/// <summary>Opens a release's book under the switches in force. False: none applies, and the ordinary book is built.</summary>
	internal static bool Fill(FollowerLaunch book, Record record, MediaFollowingState following, int year) {
		bool album = record.format == ReleaseFormat.Album;
		bool single = PlayerSingles && record.format == ReleaseFormat.Single && record.isPlayerOwned;
		if (!(album && (Split || Wait)) && !single) return false;
		var fanbase = ArtistManager.Instance?.GetArtist(record.artistId)?.fanbase;
		if (album ? Wait : single) {
			book.YoungIntent = new(StringComparer.Ordinal);
			(book.AdultHalf, book.YoungHalf, book.OpenWeeks) = album ? (waits[0], waits[1], AlbumWeeks) : (singleWait[0], singleWait[0], SingleWeeks);
		}
		book.FansApart = single;
		double[] heads = album ? new double[4] : null;
		foreach (var (regionId, fr) in following.Regions) {
			float y = Math.Max(0f, fr.YoungTotal()), a = Math.Max(0f, fr.Adult);
			var (yf, af) = ArtistFanbase.HeadsByAge(fanbase, regionId, year);
			yf = Math.Min(yf, y); af = Math.Min(af, a);
			if (heads != null) { heads[0] += yf; heads[1] += y - yf; heads[2] += af; heads[3] += a - af; }
			float young, adult;
			if (album) (young, adult) = AlbumIntent(y, a, yf, af);
			else {
				young = MediaFollowerDemand.RegionIntent(Math.Max(0f, y - yf), 0f, ReleaseFormat.Single);
				adult = MediaFollowerDemand.RegionIntent(0f, Math.Max(0f, a - af), ReleaseFormat.Single);
			}
			if (young + adult < 1f) continue;
			book.Intent[regionId] = young + adult;
			if (book.YoungIntent != null) book.YoungIntent[regionId] = young;
		}
		if (heads != null) MediaAtmosphereService.NoteAlbumBook(heads, book.Intent.Values.Sum());
		return true;
	}

	/// <summary>Share of a waiting book bought by the end of its first <paramref name="weeks"/> clearing weeks.</summary>
	internal static double Bought(int weeks, float half, int openWeeks) {
		if (weeks <= 0) return 0d;
		if (weeks >= openWeeks) return 1d;
		if (openWeeks == AlbumWeeks) {
			if (half == adultWaitHalf && adultWaitTable != null) return adultWaitTable[weeks];
			if (half == youngWaitHalf && youngWaitTable != null) return youngWaitTable[weeks];
		} else if (openWeeks == SingleWeeks && half == singleWaitHalf && singleWaitTable != null) {
			return singleWaitTable[weeks];
		}
		return (1d - Math.Pow(.5, weeks / (double)half)) / (1d - Math.Pow(.5, openWeeks / (double)half));
	}

	/// <summary>
	/// A waiting book's copies in one region this clearing week (0 is the first). Whole copies of the running total, so a
	/// small order spread over a year isn't rounded away. After week one, only followers the record didn't disappoint.
	/// </summary>
	internal static float WeekIntent(FollowerLaunch book, string regionId, int week) {
		if (week < 0 || week >= book.OpenWeeks || !book.Intent.TryGetValue(regionId, out float all)) return 0f;
		double young = book.YoungIntent.GetValueOrDefault(regionId), adult = Math.Max(0d, all - young);
		double kept = week == 0 ? 1d : 1d - Math.Clamp(book.Loss, 0f, 1f);
		double Total(int weeks) => Math.Floor(kept * (young * Bought(weeks, book.YoungHalf, book.OpenWeeks)
			+ adult * Bought(weeks, book.AdultHalf, book.OpenWeeks)) + 1e-6);
		return (float)(Total(week + 1) - Total(week));
	}
}
