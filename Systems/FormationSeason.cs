using System.Collections.Generic;
using System.Linq;

/// <summary>
/// --seasonal-formation (opt-in): acts form with the year, not at a flat weekly rate. School-age music starts up when
/// school lets out and again when everyone is back in the halls in September, and hardly at all in December. Working
/// musicians get together in autumn and the new year and are busy on summer jobs. The curves are judgement; each averages
/// 1, so a year still forms its quota. Draws nothing of its own: it scales the weekly count and the genre draw's weights.
/// </summary>
public static class FormationSeason {
	public static readonly bool Enabled = SimulationArguments.Get().Contains("--seasonal-formation");

	// January to December, each the rate in the middle of the month.
	private static readonly float[] SchoolAge = { .80f, .85f, .90f, .95f, .95f, 1.35f, 1.40f, 1.15f, 1.35f, 1.10f, .75f, .45f };
	private static readonly float[] Working = { 1.10f, 1.05f, 1.05f, 1.05f, 1.05f, .95f, .90f, .90f, 1.15f, 1.15f, .95f, .70f };

	public static bool IsSchoolAge(Genre genre, int year) => genre == Genre.DooWop ||
		PeriodArtistTypeMix.FamilyOf(genre, year) is PeriodArtistTypeMix.TypeFamily.Youth or PeriodArtistTypeMix.TypeFamily.Rock;

	/// <summary>This day's rate against the year's average, sliding from one month's middle to the next.</summary>
	public static float Rate(bool schoolAge, GameDate date) {
		return Along(schoolAge ? SchoolAge : Working, date);
	}

	/// <summary>A curve read on a day, sliding from one month's middle to the next.</summary>
	internal static float Along(float[] curve, GameDate date) {
		float at = date.month - 1 + (date.day - 15) / 30f;
		int from = at < 0f ? 11 : (int)at;
		float along = at < 0f ? at + 1f : at - from;
		return curve[from] + (curve[(from + 1) % 12] - curve[from]) * along;
	}

	/// <summary>The whole week's rate, given how much of the genre draw is school-age music.</summary>
	public static float WeekRate(IReadOnlyList<(Genre G, float W)> supply, GameDate date) {
		float total = supply.Sum(s => s.W);
		if (!Enabled || total <= 0f) return 1f;
		float school = supply.Where(s => IsSchoolAge(s.G, date.year)).Sum(s => s.W) / total;
		return school * Rate(true, date) + (1f - school) * Rate(false, date);
	}

	public static float GenreRate(Genre genre, GameDate date) => Enabled ? Rate(IsSchoolAge(genre, date.year), date) : 1f;
}

/// <summary>
/// --seasonal-signing (opt-in): a label with an opening goes looking about once a week on average, but not on the same
/// weekday every week of the year. New-year budgets and the autumn push bring the scouts out; summer holidays thin them,
/// and December belongs to selling records. The openings do not go away: what waits through December is filled in the new
/// year. The curve is judgement and averages 1. Applies to rival labels; the player scouts when the player likes.
/// </summary>
public static class SigningSeason {
	public static readonly bool Enabled = SimulationArguments.Get().Contains("--seasonal-signing");
	private static readonly float[] Curve = { 1.25f, 1.20f, 1.15f, 1.05f, 1.00f, .95f, .75f, .75f, 1.25f, 1.20f, .95f, .50f };

	public static float Rate(GameDate date) => FormationSeason.Along(Curve, date);

	/// <summary>The next day this label goes looking. The luck is keyed to the label and the visit: no random draw.</summary>
	public static GameDate NextVisit(AILabel label, GameDate from) => Enabled ? NextVisit(label.labelId, label.scoutingAppointmentOrdinal, from) : from.AddDays(7);

	internal static GameDate NextVisit(string labelId, int visit, GameDate from) {
		float luck = .6f + .8f * RepertoireTaxonomy.Unit($"{SimulationSeedBootstrap.RequestedSeed}|scouting-visit|{visit}|{labelId}|");
		return PastChristmas(from.AddDays(System.Math.Max(2, (int)System.MathF.Round(7f * luck / Rate(from)))));
	}

	/// <summary>The first visit after a place opens up: <paramref name="wait"/> days in an average week, longer in a slow month.</summary>
	internal static GameDate FirstVisit(int wait, GameDate opened) => PastChristmas(opened.AddDays((int)System.MathF.Round(wait / Rate(opened))));

	/// <summary>Nobody goes round the clubs with a contract between Christmas Eve and New Year's Day.</summary>
	private static GameDate PastChristmas(GameDate next) {
		while (next.month == 12 && next.day >= 24 || next.month == 1 && next.day == 1) next = next.AddDays(1);
		return next;
	}
}
