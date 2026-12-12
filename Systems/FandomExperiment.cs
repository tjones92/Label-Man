using System;
using System.Collections.Generic;
using System.Linq;

public sealed class FandomMemory {
	public int week;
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
	internal static bool Learn => Purchases || Requests;

	internal static void Configure(string[] args) {
		const string prefix = "--cell-fandom=";
		arm = args.SingleOrDefault(a => a.StartsWith(prefix, StringComparison.Ordinal))?[prefix.Length..];
		if (!Enabled) return;
		if (arm != "known" && !Learn || !CellExposure.ActAffinity || !CellExposure.Relationships ||
			!CellExposure.Enthusiasm || !CellExposure.RequestCutoff)
			throw new ArgumentException("Fandom screen requires sustain/calls/both/known and the affinity screen settings.");
		Godot.GD.Print($"FANDOM_ARM {arm}");
	}

	private static double Retained(FandomMemory memory, int i, double fans, int week) =>
		memory.strength[i] * CellExposure.AffinityRetention(week - memory.week)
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
			local.commitment[i] = Retained(memory, i, fans * share, release.launchWeek);
			local.committedShare += share * local.commitment[i];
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
		double uptake = Math.Clamp(local.purchased.Values.Sum() / fans / .15, 0, 1);
		double center = release.drawShifts.Average();
		for (int i = 0; i < memory.strength.Length; i++) {
			double share = local.relationshipMix[3][i], heads = fans * share;
			double prior = Retained(memory, i, heads, week);
			double preference = Math.Clamp(.5 + release.drawShifts[i] - center + (local.affinity?[i] ?? 0), 0, 1);
			double density = Math.Clamp(share / Math.Max(.001, local.buyerMix[i]), 0, 2);
			double evidence = uptake * preference * density * heads / (heads + 50);
			memory.strength[i] = Math.Clamp(.8 * prior + .45 * (1 - prior) * evidence, 0, 1);
			memory.heads[i] = heads;
		}
		memory.week = week;
	}
}
