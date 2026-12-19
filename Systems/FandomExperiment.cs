using System;
using System.Collections.Generic;
using System.Linq;

public sealed class FandomMemory {
	public int week;
	public double[] depth;
	public int[] confirmations;
	public double[] strength = new double[CellExposure.Groups];
	public double[] heads = new double[CellExposure.Groups];
}

// Experimental. The settlement ledger identifies returning fans at region level only.
// Attribute the strength of that evidence to demographic groups using relative taste.
internal static class FandomExperiment {
	private static string arm;
	internal static bool Enabled => arm != null;
	internal static bool Purchases => arm is "sustain" or "both";
	internal static bool Requests => arm is "calls" or "both";
	internal static bool Audit => arm == "audit";
	internal static bool Rush => arm == "rush" || Wave;
	internal static bool Wave => arm == "wave" || Circle;
	internal static bool AdvanceWave { get; private set; }
	internal static bool ResilientCircle { get; private set; }
	internal static bool FamiliarTrial { get; private set; }
	internal static bool Circle => arm is "circle" or "repeat" or "confirm";
	internal static bool Learn => Purchases || Requests || Audit || Rush;

	internal static void Configure(string[] args) {
		const string prefix = "--cell-fandom=";
		arm = args.SingleOrDefault(a => a.StartsWith(prefix, StringComparison.Ordinal))?[prefix.Length..];
		AdvanceWave = args.Contains("--cell-wave-advance");
		ResilientCircle = args.Contains("--cell-circle-resilience");
		FamiliarTrial = args.Contains("--cell-familiar-trial");
		if (FamiliarTrial && arm != "circle") throw new ArgumentException("Familiar trial requires --cell-fandom=circle.");
		if (FamiliarTrial) Godot.GD.Print("CELL_FAMILIAR_TRIAL on");
		if (ResilientCircle && arm != "circle") throw new ArgumentException("Circle resilience requires --cell-fandom=circle.");
		if (AdvanceWave && !Wave) throw new ArgumentException("--cell-wave-advance requires a wave or circle variant.");
		if (!Enabled) return;
		if (arm != "known" && !Learn || !CellExposure.ActAffinity || !CellExposure.Relationships ||
			!CellExposure.Enthusiasm || !CellExposure.RequestCutoff)
			throw new ArgumentException("Fandom screen requires sustain/calls/both/known/audit/rush/wave/circle/repeat/confirm and the affinity screen settings.");
		Godot.GD.Print($"FANDOM_ARM {arm}");
		if (AdvanceWave) Godot.GD.Print("CELL_WAVE_ADVANCE on");
		if (ResilientCircle) Godot.GD.Print("CELL_CIRCLE_RESILIENCE on");
	}

	// First-week collectors already have priority. After a hearing, half of the
	// interested regulars still waiting seek a copy each week. The remainder lapses.
	internal static double RushShare(int age, double committed, double response, double continuity, double attention) =>
		age is >= 2 and <= 6
			? .80 * committed * response * (.5 + .5 * continuity) * attention * Math.Pow(.5, age - 1)
			: 0;

	// Chance of meeting another regular in a local circle of 60 buyers of
	// the same cohort and sex. The circle size is a sensitivity assumption.
	internal static double CircleChance(double regulars, double buyers) {
		if (regulars <= 1 || buyers <= 1) return 0;
		double share = Math.Clamp((regulars - 1) / (buyers - 1), 0, 1);
		return 1 - Math.Pow(1 - share, Math.Min(60, buyers - 1));
	}

	// Evidence is regional uptake attributed to a cohort, not identified buyers.
	// Cap each release at one credit. Keep a small buffer against decay at depth two.
	internal static double AddEvidence(double retained, double evidence) =>
		Math.Min(3, retained + Math.Clamp(evidence, 0, 1));

	internal static double RepeatWeight(double depth) => .5 + .5 * Math.Clamp(depth / 2, 0, 1);

	// Count distinct week-four responses in this region and group. The threshold
	// is a pilot assumption on attributed evidence, not a fraction of buyers.
	internal static int Confirmations(int count, double evidence) =>
		evidence >= .15 ? Math.Min(2, count + 1) : count;

	internal static double ConfirmWeight(int count) => count >= 2 ? 1 : .5;

	// Sensitivity test: halve the shortfall from full commitment among regulars only.
	internal static double RegularResponse(double response, bool resilient) =>
		resilient ? .5 + .5 * response : response;

	// Halve the log shortfall for familiar buyers of a stylistically continuous record.
	internal static double FamiliarLog(double value, double plateau, double continuity) =>
		value < plateau && double.IsFinite(value) ? value + .5 * Math.Clamp(continuity, 0, 1) * (plateau - value) : value;

	// Alternative diffusion curve. Record awareness starts the process, filled
	// orders spread the word locally. Stockouts leave potential buyers waiting.
	internal static double WaveShare(int age, double activeShare, double response, double continuity, double attention,
			double aware, double bought, double fans, bool advance = false) {
		if (age is < 2 or > 6 || fans <= 0) return 0;
		double pool = activeShare * response * (.5 + .5 * continuity);
		double taken = bought / fans;
		if (taken >= pool) return 0;
		double chance = 1 - Math.Exp(-(.10 * aware + 3.5 * taken / pool));
		// A second opportunity in week four for a circle already in motion.
		// Only those still waiting can respond. Future sales are never read.
		if (advance && age == 4 && bought > 0) chance += (1 - chance) * chance;
		return (pool - taken) * chance * attention;
	}

	private static double Retained(FandomMemory memory, int i, double fans, int week, double[] values) =>
		values[i] * CellExposure.AffinityRetention(week - memory.week)
			* Math.Min(1, memory.heads[i] / Math.Max(1, fans));

	internal static void Capture(SimulatedArtist artist, string region, FanReleaseAudience release,
			FanReleaseRegion local, double reach, double knows) {
		if (reach <= 0 || local.relationshipMix == null) return;
		if (arm == "known") {
			// Increase recognition by 50% of its current value times the unfamiliar fraction.
			double added = .5 * knows * Math.Max(0, 1 - knows / reach);
			double old = local.knowsOnlyHeads ?? 0;
			if (added <= 0) return;
			var mix = local.relationshipMix;
			for (int i = 0; i < mix[1].Length; i++)
				mix[1][i] = (old * mix[1][i] + added * mix[0][i]) / (old + added);
			local.knowsOnlyHeads = old + added;
			local.knowsShare = (float)Math.Clamp((knows + added) / reach, 0, 1);
			return;
		}
		if (artist.fanbase?.fandom?.GetValueOrDefault(region) is not { } memory) return;
		double fans = local.initial.Values.Sum();
		if (fans <= 0) return;
		local.commitment = new double[CellExposure.Groups];
		for (int i = 0; i < local.commitment.Length; i++) {
			double share = local.relationshipMix[3][i];
			local.commitment[i] = Retained(memory, i, fans * share, release.launchWeek, memory.strength);
			if (arm == "repeat")
				local.commitment[i] *= RepeatWeight(memory.depth == null ? 0 :
					Retained(memory, i, fans * share, release.launchWeek, memory.depth));
			if (arm == "confirm")
				local.commitment[i] *= ConfirmWeight(memory.confirmations?[i] ?? 0);
			local.committedShare += share * local.commitment[i];
			if (Circle) {
				double regulars = fans * share * local.commitment[i];
				local.circleShare += regulars / fans * CircleChance(regulars, reach * local.buyerMix[i]);
			}
		}
		if (CellExposure.LaunchSink != null)
			Godot.GD.Print(FormattableString.Invariant($"FANDOM_CAPTURE {fans:R},{local.committedShare:R}"));
	}

	// One update per regional release, after settling week four. No chart rank input.
	internal static void Update(ArtistFanbaseData artist, string region, int week,
			FanReleaseAudience release, FanReleaseRegion local) {
		double fans = local.initial.Values.Sum();
		if (fans <= 0 || release.drawShifts == null) return;
		artist.fandom ??= new();
		if (!artist.fandom.TryGetValue(region, out var memory)) artist.fandom[region] = memory = new();
		if (arm == "repeat") memory.depth ??= new double[CellExposure.Groups];
		if (arm == "confirm") memory.confirmations ??= new int[CellExposure.Groups];
		// A reserved sale cannot, by itself, earn another reservation next time.
		double uptake = Math.Clamp((local.purchased.Values.Sum() - local.rushPurchased) / fans / .15, 0, 1);
		double center = release.drawShifts.Average();
		for (int i = 0; i < memory.strength.Length; i++) {
			double share = local.relationshipMix[3][i], heads = fans * share;
			double prior = Retained(memory, i, heads, week, memory.strength);
			double preference = Math.Clamp(.5 + release.drawShifts[i] - center + (local.affinity?[i] ?? 0), 0, 1);
			double density = Math.Clamp(share / Math.Max(.001, local.buyerMix[i]), 0, 2);
			double evidence = uptake * preference * density * heads / (heads + 50);
			memory.strength[i] = Math.Clamp(.8 * prior + .45 * (1 - prior) * evidence, 0, 1);
			if (arm == "repeat")
				memory.depth[i] = AddEvidence(Retained(memory, i, heads, week, memory.depth), evidence);
			if (arm == "confirm")
				memory.confirmations[i] = heads > 0 ? Confirmations(memory.confirmations[i], evidence) : 0;
			memory.heads[i] = heads;
		}
		memory.week = week;
	}
}
