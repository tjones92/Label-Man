using System;
using System.Linq;

/// <summary>
/// --label-own-calendars (opt-in): each rival label keeps its own calendar. Before, every label was reviewed for promotion on
/// the same day each quarter, looked over its roster on the first of the month, and opened or closed its doors on the first
/// of the month: 57 labels were promoted on one day in 1961. Everything here is worked out from the seed, the label and the
/// month, so it draws nothing from a random stream and needs no saving.
/// --varied-single-gap (opt-in): the shortest wait between an act's singles differs by label, by record, and is longer while
/// the last one is still a hit. Before, it was six weeks for everybody.
/// </summary>
public static class LabelCalendar {
	public static readonly bool Enabled = SimulationArguments.Get().Contains("--label-own-calendars");
	public static bool VariedSingleGap { get; internal set; } = SimulationArguments.Get().Contains("--varied-single-gap");

	private static float Unit(string what, string id, int when) =>
		RepertoireTaxonomy.Unit($"{SimulationSeedBootstrap.RequestedSeed}|label-calendar|{what}|{when}|{id}|");
	private static int DayOfMonth(string what, string id, int year, int month) => 1 + Math.Min(27, (int)(28 * Unit(what, id, year * 12 + month)));

	/// <summary>Whether this is one of the label's four review months. A third of labels are looked at each month.</summary>
	public static bool ReviewsThisMonth(AILabel label, int month) => (month + (Enabled ? ReviewOffset(label.labelId) : 0)) % 3 == 0;
	internal static int ReviewOffset(string labelId) => Math.Min(2, (int)(3 * Unit("review-month", labelId, 0)));

	/// <summary>Months of trading a label must show before it can move up. The months count from when the game opens, not
	/// from the founding: seeding real ages promoted opening labels past tiers they had not earned (AILabelFactory). So an
	/// opening label's bar is spread from 8 to 28 around the usual one, and a label founded in play keeps the usual one.</summary>
	public static int PromotionMonths(AILabel label, int usual) =>
		Enabled && label.populationOrigin != LabelPopulationOrigin.RuntimeFounded ? usual + OpeningSpread(label.labelId) : usual;
	internal static int OpeningSpread(string labelId) => -10 + Math.Min(20, (int)(21 * Unit("proving-months", labelId, 0)));

	private static ulong cachedSeed;
	private static readonly System.Collections.Generic.Dictionary<(string LabelId, int YearMonth), (int Day, float HeldRoll)> rosterReviewCache = new();

	/// <summary>The one day this month the label looks over its roster, and whether it gets round to it.</summary>
	public static bool ReviewsRosterToday(AILabel label, GameDate date, float chance) {
		ulong seed = SimulationSeedBootstrap.RequestedSeed ?? 0UL;
		if (seed != cachedSeed) { rosterReviewCache.Clear(); cachedSeed = seed; }
		int ym = date.year * 12 + date.month;
		var key = (label.labelId, ym);
		if (!rosterReviewCache.TryGetValue(key, out var entry)) {
			if (rosterReviewCache.Count >= 4096) rosterReviewCache.Clear();
			entry = (DayOfMonth("roster-day", label.labelId, date.year, date.month), Unit("roster-held", label.labelId, ym));
			rosterReviewCache[key] = entry;
		}
		return entry.Day == date.day && entry.HeldRoll < chance;
	}

	/// <summary>A failed label shuts on its own day of the month the books gave out, once that day has come.</summary>
	public static bool ShutsBy(AILabel label, GameDate date) => date.day >= DayOfMonth("closing-day", label.labelId, date.year, date.month);

	/// <summary>The day this month's nth chance of a new label falls on.</summary>
	public static bool OpensToday(int nth, GameDate date) => DayOfMonth("opening-day", nth.ToString(), date.year, date.month) == date.day;

	/// <summary>The share of its first month a label founded in play was open for, so it pays rent only from its first day.</summary>
	public static float OverheadShare(AILabel label, GameDate closing) {
		if (!Enabled || label.populationOrigin != LabelPopulationOrigin.RuntimeFounded ||
			label.runtimeBirthYear * 12 + label.runtimeBirthMonth != closing.year * 12 + closing.month - 1) return 1f;
		int days = DateTime.DaysInMonth(label.runtimeBirthYear, label.runtimeBirthMonth);
		return Math.Clamp((days - label.runtimeBirthDay + 1) / (float)days, 0f, 1f);
	}

	/// <summary>Weeks added to the shortest wait between singles: up to two for the label's habit, up to two for this record,
	/// and one while the last single is still in the Top 40. The player's acts wait only as long as they did.</summary>
	public static int ExtraSingleWeeks(SimulatedArtist artist, int week) {
		if (!VariedSingleGap || artist == null || artist.isPlayerOwned) return 0;
		float habit = Unit("single-habit", artist.labelId ?? "", 0), record = Unit("single-gap", artist.artistId, artist.releasedSingleIds?.Count ?? 0);
		return (int)Math.Round(2f * habit + 2f * record) + (HitActCadence.WeeksSinceTop40(artist, week) <= 1 ? 1 : 0);
	}
}
