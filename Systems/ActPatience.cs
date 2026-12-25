using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// How long an act without a deal keeps looking, how long it lies low before trying again, and whether it packs it in.
/// Each is read from the people in the act (ambition, loyalty, reliability, age, family) plus the act's own luck. Before,
/// every act looked for exactly 78 weeks, rested exactly 52, and one that had never had a deal came back forever.
/// All luck is keyed to the act and its spell: nothing here draws from a random stream or needs saving.
/// Three opt-in switches, measured apart: --personal-search-clocks, --unsigned-acts-quit, --weekly-contract-ends.
/// </summary>
public static class ActPatience {
	private static readonly string[] Args = SimulationArguments.Get();
	/// <summary>Search and rest lengths come from the act's members; the opening's unsigned acts start partway through.</summary>
	public static bool Personal { get; internal set; } = Args.Contains("--personal-search-clocks");
	/// <summary>An act that never had a deal may give up for good when a search ends.</summary>
	public static bool Quits { get; internal set; } = Args.Contains("--unsigned-acts-quit");
	/// <summary>Contracts end in the week they run out, not all together on the first of the month.</summary>
	public static readonly bool WeeklyContractEnds = Args.Contains("--weekly-contract-ends");

	public const int TypicalSearchWeeks = 78, TypicalRestWeeks = 52;
	public const int MinSearchWeeks = 16, MaxSearchWeeks = 208, MinRestWeeks = 6, MaxRestWeeks = 130;
	// The average person's Drive and Pull, so the average act keeps the old lengths.
	private const float TypicalDrive = .57f, TypicalPull = .12f;

	/// <summary>0..1: what keeps one person at it.</summary>
	public static float Drive(Musician m) => .5f * m.ambition + .25f * m.loyalty + .25f * m.reliability;

	/// <summary>0..1: what pulls one person home: age, a family, or a teenager's school and parents.</summary>
	public static float Pull(Musician m, int year) {
		int age = m.GetAge(year);
		float pull = .5f * Mathf.Clamp((age - 22) / 14f, 0f, 1f);
		if (m.hasChildren) pull += .3f;
		else if (m.partner?.state == PartnerState.Married) pull += .15f;
		if (age <= 18) pull += .15f;
		return Mathf.Min(1f, pull);
	}

	/// <summary>The act's resolve against the average act's, about -.5 to .5. A group leans on its least willing member.</summary>
	public static float Resolve(SimulatedArtist act, int year) {
		List<float> will = act?.members?.Where(m => m.isActive).Select(m => Drive(m) - TypicalDrive - .6f * (Pull(m, year) - TypicalPull)).ToList();
		return will == null || will.Count == 0 ? 0f : .7f * will.Average() + .3f * will.Min();
	}

	/// <summary>Weeks this act looks for a deal before stopping. Each failed search makes the next one shorter.</summary>
	public static int SearchWeeks(SimulatedArtist act, int year) => !Personal ? TypicalSearchWeeks :
		Mathf.Clamp(Mathf.RoundToInt(TypicalSearchWeeks * Mathf.Exp(1.6f * Resolve(act, year) + .45f * Luck(act, "search")) *
			Mathf.Pow(.85f, act.prospectMarketSpellCount)), MinSearchWeeks, MaxSearchWeeks);

	/// <summary>Weeks this act lies low before looking again. The determined come back sooner.</summary>
	public static int RestWeeks(SimulatedArtist act, int year) => !Personal ? TypicalRestWeeks :
		Mathf.Clamp(Mathf.RoundToInt(TypicalRestWeeks * Mathf.Exp(-1.6f * Resolve(act, year) + .5f * Luck(act, "rest"))), MinRestWeeks, MaxRestWeeks);

	/// <summary>Chance that a search that ended with nothing is the act's last.</summary>
	public static float QuitChance(SimulatedArtist act, int year) =>
		Mathf.Clamp(.4f - 1.4f * Resolve(act, year) + .1f * Mathf.Max(0, act.prospectMarketSpellCount - 1), .05f, .95f);

	public static bool GivesUpForGood(SimulatedArtist act, int year) => Quits && act != null && act.contractSequence == 0 &&
		!act.isPlayerOwned && Unit(act, "quit") < QuitChance(act, year);

	/// <summary>How far through its first search or rest an act already is when the game opens, 0 up to 1.</summary>
	public static float OpeningProgress(SimulatedArtist act) => Unit(act, "opening");

	private static float Unit(SimulatedArtist act, string what) =>
		RepertoireTaxonomy.Unit($"{SimulationSeedBootstrap.RequestedSeed}|patience-{what}|{act.prospectMarketSpellCount}|{act.artistId}|");
	/// <summary>A keyed bell curve, cut at two and a half deviations.</summary>
	private static float Luck(SimulatedArtist act, string what) {
		float u = Mathf.Max(1e-6f, Unit(act, what + "-a")), v = Unit(act, what + "-b");
		return Mathf.Clamp(Mathf.Sqrt(-2f * Mathf.Log(u)) * Mathf.Cos(Mathf.Tau * v), -2.5f, 2.5f);
	}
}
