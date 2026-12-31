using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// --opening-contract-history (on by default; control --no-opening-contract-history). The opening roster's unproven
/// acts start partway through their deal. Without it every one of them opens with no singles and no flops on the
/// contract, so no first-contract act can reach the drop bar (four completed runs, four straight flops) for most of
/// 1960, and then a crowd reaches it together.
/// <para>
/// The deal's age is the one --anniversary-opening-contracts dates it from. From it, a release gap and a chart chance,
/// the act's singles on this deal are laid out and each one flops or places low. An act that would have reached the bar
/// was not dropped, so it has a low placing there instead: nobody opens more than three flops deep.
/// </para>
/// Only rival labels' opening acts still on their first rung with no Top 40; stars, former stars and every other act the
/// opening careers stamped, and acts with hits, are untouched. All draws are keyed on the seed and the act id.
/// </summary>
public static class OpeningContractHistory {
	public const string Switch = "--opening-contract-history";
	private static bool read, enabled;
	public static bool Enabled { get { if (!read) { enabled = GameyAuditArguments.Has(Switch); read = true; } return enabled; } }
	internal static void SetForChecks(bool value) { read = true; enabled = value; }

	/// <summary>Weeks from signing to the first single, and between singles (keyed per act, inclusive). The game's own new
	/// signings put out about 1.6 singles a year and about one in eight charts (nat-1001, 1960).</summary>
	internal const int FirstSingleMin = 8, FirstSingleMax = 26, GapMin = 20, GapMax = 44;
	/// <summary>Chance a single placed somewhere on the chart: a floor plus a share of base quality.</summary>
	internal const float ChartFloor = 0.05f, ChartPerQuality = 0.20f;

	internal readonly record struct Deal(int ElapsedWeeks, int Singles, int SinglesSinceOption, int CompletedRuns,
		int ContractFlops, int LifetimeFlops, int Charted, int LastPeak, int WeeksSinceLast);

	private static float Unit(string what, string id) =>
		RepertoireTaxonomy.Unit($"{SimulationSeedBootstrap.RequestedSeed}|{what}|{id}|");
	private static int Range(string what, string id, int min, int max) =>
		Math.Min(max, min + (int)(Unit(what, id) * (max - min + 1)));

	/// <summary>The deal as it stands at the opening. <paramref name="pending"/> singles are still in the shops with no
	/// result yet: they are the newest ones and the live chart scores them.</summary>
	internal static Deal Draw(string id, int signedYear, int termYears, int startYear, float quality, int pending) {
		int signed = (signedYear - startYear) * 52 + AnniversaryOpeningContracts.SigningWeek(id);
		if (signed > 0) signed -= 52;
		int elapsed = 1 - signed;
		// Past its term the deal runs on yearly options, and releases owed count from the last one picked up.
		int optionStart = signed + Math.Max(1, termYears) * 52 < 1 ? signed + (elapsed - 1) / 52 * 52 : signed;

		int first = Range("opening-deal-first", id, FirstSingleMin, FirstSingleMax);
		int gap = Range("opening-deal-gap", id, GapMin, GapMax);
		int singles = elapsed <= first ? 0 : 1 + (elapsed - 1 - first) / gap;
		singles = Math.Max(singles, pending);
		int completed = singles - pending;

		float chance = ChartFloor + ChartPerQuality * Math.Clamp(quality, 0f, 1f);
		int flops = 0, lifetime = 0, charted = 0, lastPeak = 0;
		for (int i = 0; i < completed; i++) {
			bool placed = Unit($"opening-deal-single{i}", id) < chance || flops >= SimulatedArtist.FirstContractFlopThreshold - 1;
			lastPeak = placed ? Range($"opening-deal-peak{i}", id, 41, 100) : 0;
			if (placed) { charted++; flops = 0; } else flops++;
			if (lastPeak is 0 or > 60) lifetime++; else lifetime = 0;
		}
		int sinceOption = 0;
		for (int i = 0; i < singles; i++)
			if (signed + first + i * gap >= optionStart) sinceOption++;
		sinceOption = Math.Max(sinceOption, pending);
		int since = singles == 0 ? 0 : Math.Max(0, elapsed - 1 - first - (singles - 1) * gap);
		return new Deal(elapsed, singles, sinceOption, completed, flops, lifetime, charted, lastPeak, since);
	}

	internal static bool Eligible(SimulatedArtist a) => a != null && a.careerState == CareerState.NewSigning &&
		a.openingArchetype == OpeningCareerArchetype.None && a.top40Hits == 0 && a.contractSequence == 1 &&
		a.contractCompletedChartRuns == 0;

	/// <summary>One eligible act. <paramref name="pending"/> counts its opening-catalogue records.</summary>
	internal static Deal Apply(SimulatedArtist a, int startYear, int pending) {
		Deal d = Draw(a.artistId, a.signedYear, a.contractLength, startYear, a.CalculateBaseQuality(), pending);
		a.contractCompletedChartRuns = d.CompletedRuns;
		a.contractConsecutiveFlops = d.ContractFlops;
		a.contractChartedRecords = d.Charted;
		a.contractReleases = d.SinglesSinceOption;
		a.consecutiveFlops = d.LifetimeFlops;
		a.lastRunPeak = d.LastPeak;
		a.charted = Math.Max(a.charted, d.Charted);
		a.totalReleases = Math.Max(a.totalReleases, d.Singles);
		// The last single cannot be older than the deal.
		if (d.Singles > 0 && pending == 0 && a.weeksSinceLastRelease >= d.ElapsedWeeks) a.weeksSinceLastRelease = d.WeeksSinceLast;
		return d;
	}

	/// <summary>After the opening catalogue is in the shops, before the first week.</summary>
	public static void Seed(IEnumerable<AILabel> labels, int startYear) {
		if (!Enabled || !ArtistPopulationLifecycle.Enabled) return;
		var flops = new int[SimulatedArtist.FirstContractFlopThreshold];
		var runs = new int[3]; // 0, 1-3, 4 or more completed
		int acts = 0, singles = 0;
		foreach (AILabel label in labels.Where(l => l?.roster != null && !l.isPlayerOwned))
			foreach (SimulatedArtist a in label.roster.Where(Eligible).ToList()) {
				Deal d = Apply(a, startYear, a.releaseHistory?.Count ?? 0);
				acts++;
				singles += d.Singles;
				flops[d.ContractFlops]++;
				runs[d.CompletedRuns == 0 ? 0 : d.CompletedRuns < 4 ? 1 : 2]++;
			}
		GD.Print($"OPENING_CONTRACT_HISTORY acts={acts} singles={singles} flops0..3={string.Join("/", flops)} " +
			$"completedRuns0|1-3|4+={string.Join("/", runs)}");
	}
}
