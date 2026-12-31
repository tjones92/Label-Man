using System;
using System.Linq;
using Godot;

/// <summary>--period-singles-mix-check (PeriodSinglesMixNotes.md): the switch's pure parts. No world, no RNG stream.</summary>
public static class PeriodSinglesMixChecks {
	public static void Run() {
		int checks = 0;
		void Check(bool value, string message) { if (!value) throw new InvalidOperationException("PERIOD_SINGLES_MIX_CHECK failed: " + message); checks++; }
		bool Throws(Action action) { try { action(); return false; } catch (Exception e) when (e is ArgumentException or InvalidOperationException) { return true; } }

		Check(PeriodSinglesMix.Read(Array.Empty<string>()).Count == 0, "absent means off");
		Check(PeriodSinglesMix.Read(new[] { "--period-singles-mix" }).Count == 4, "bare means all four parts");
		Check(PeriodSinglesMix.Read(new[] { "--period-singles-mix=pool,rock" }).SetEquals(new[] { "pool", "rock" }), "named parts only");
		Check(Throws(() => PeriodSinglesMix.Read(new[] { "--period-singles-mix=pol" })), "an unknown part is refused");
		Check(Throws(() => PeriodSinglesMix.Read(new[] { "--period-singles-mix", "--period-singles-mix=pool" })), "naming it twice is refused");

		var bands = new[] { (.0959f, Genre.TraditionalPop), (.2723f, Genre.RockAndRoll), (.3826f, Genre.TeenPop), (1f, Genre.TexMex) };
		Check(ReferenceEquals(PeriodSinglesMix.ApplyPool(bands, false), bands), "pool off returns the same table");
		var moved = PeriodSinglesMix.ApplyPool(bands, true);
		Check(moved[0] == (.135f, Genre.TraditionalPop) && moved.Skip(1).SequenceEqual(bands.Skip(1)), "pool on moves only the first line");
		Check(bands[0].Item1 == .0959f, "the authored table is not edited");
		Check(Throws(() => PeriodSinglesMix.ApplyPool(new[] { (.2f, Genre.RockAndRoll), (1f, Genre.TraditionalPop) }, true)), "another table order is refused");

		float[] rock = { .45f, .42f, .42f, .22f, .15f, .10f, .07f };
		Check(ReferenceEquals(PeriodSinglesMix.Baseline(Genre.RockAndRoll, rock, false, true), rock), "rock off returns the same keyframes");
		Check(ReferenceEquals(PeriodSinglesMix.Baseline(Genre.TeenPop, rock, true, true), rock), "other genres keep their keyframes");
		Check(PeriodSinglesMix.Baseline(Genre.RockAndRoll, rock, true, false).SequenceEqual(new[] { .39f, .36f, .27f, .22f, .15f, .10f, .07f }), "rock on lowers 1960-64 only");
		float[] pop = { .42f, .40f, .44f, .36f, .42f, .40f, .38f };
		Check(ReferenceEquals(PeriodSinglesMix.Baseline(Genre.TraditionalPop, pop, true, false), pop), "pop off returns the same keyframes");
		Check(PeriodSinglesMix.Baseline(Genre.TraditionalPop, pop, false, true).SequenceEqual(new[] { .42f, .40f, .36f, .36f, .42f, .40f, .38f }), "pop on lowers 1964 only");
		Check(PeriodSinglesMix.Orientation(Genre.TraditionalPop, .45f, false) == .45f && PeriodSinglesMix.Orientation(Genre.TraditionalPop, .45f, true) == .60f
			&& PeriodSinglesMix.Orientation(Genre.EasyListening, .35f, true) == .35f, "format moves Traditional Pop only");

		Check(GenreCatalog.Get(Genre.TraditionalPop).SingleOrientation == (PeriodSinglesMix.Format ? .60f : .45f), "the live catalogue carries the format part");
		Check(GenreCatalog.Get(Genre.RockAndRoll).BaselineKeyframes[2] == (PeriodSinglesMix.Rock ? .27f : .42f), "the live catalogue carries the rock part");
		Check(GenreCatalog.Get(Genre.TraditionalPop).BaselineKeyframes[2] == (PeriodSinglesMix.Pop ? .36f : .44f), "the live catalogue carries the pop part");
		GenreProfile live = GenreCatalog.Get(Genre.RockAndRoll);
		Check(Math.Abs(live.GetBaseline(1963f) - (PeriodSinglesMix.Rock ? PeriodSinglesMix.Rock1963 : .42f)) < 1e-6f, "Rock and Roll has its own 1963 level when on, the midpoint when off");
		Check(new[] { 1960f, 1962f, 1964f, 1966f }.Select((y, i) => Math.Abs(live.GetBaseline(y) - live.BaselineKeyframes[i])).Max() < 1e-6f, "every keyframe year still reads its keyframe");
		Check(GenreCatalog.Get(Genre.TraditionalPop).Baseline1963 == null && GenreCatalog.Get(Genre.TeenPop).Baseline1963 == null, "no other genre has a 1963 level");
		var prior = ArtistManager.GetEnabledInitialPrimaryGenrePrior();
		Check(Math.Abs(prior[Genre.TraditionalPop] - (PeriodSinglesMix.Pool ? .135f : .0959f)) < 1e-5f
			&& Math.Abs(prior[Genre.TraditionalPop] + prior[Genre.RockAndRoll] - .2723f) < 1e-5f && Math.Abs(prior.Values.Sum() - 1f) < 1e-5f, "the live pool carries the pool part and still sums to 1");
		GD.Print($"PERIOD_SINGLES_MIX_CHECK passed {checks} checks (pool={PeriodSinglesMix.Pool} format={PeriodSinglesMix.Format} rock={PeriodSinglesMix.Rock} pop={PeriodSinglesMix.Pop})");
	}
}
