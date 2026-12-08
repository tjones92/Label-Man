using System;
using System.Collections.Generic;

/// <summary>Completed station rotations, kept by credited act and recording.</summary>
public sealed class StationActMemory {
	public int LastWeek { get; set; } = -1;
	public Dictionary<string, Dictionary<string, Rotation>> Acts { get; set; } = new(StringComparer.Ordinal);

	public readonly record struct Rotation(double Spins, int Week, double BeforeWeek);

	internal static float SpinWeight(SpinTier tier) => tier switch {
		SpinTier.High => 1f,
		SpinTier.Mid => .5f,
		SpinTier.Light => .2f,
		_ => 0f
	};

	internal void Settle(int week, double halfLife, IEnumerable<(string Artist, string Record, SpinTier Tier)> playlist) {
		if (week <= LastWeek) return;
		LastWeek = week;
		// Discard numerically negligible remnants so long-running worlds keep sparse station state.
		foreach (var (artist, records) in Acts) {
			foreach (var (record, rotation) in records)
				if (Decayed(rotation, week - 1, halfLife) < 1e-6) records.Remove(record);
			if (records.Count == 0) Acts.Remove(artist);
		}
		foreach (var (artist, record, tier) in playlist) {
			float spins = SpinWeight(tier);
			if (string.IsNullOrEmpty(artist) || string.IsNullOrEmpty(record) || spins <= 0f) continue;
			if (!Acts.TryGetValue(artist, out var records)) Acts.Add(artist, records = new(StringComparer.Ordinal));
			double past = records.TryGetValue(record, out var previous) ? Decayed(previous, week - 1, halfLife) : 0;
			records[record] = new(past * Math.Pow(.5, 1 / halfLife) + spins, week, past);
		}
	}

	internal double PriorSpins(string artist, string candidate, int meetingWeek, double halfLife) {
		if (artist == null || LastWeek > meetingWeek || !Acts.TryGetValue(artist, out var records)) return 0;
		double spins = 0;
		foreach (var (record, rotation) in records)
			if (record != candidate)
				spins += rotation.Week == meetingWeek ? rotation.BeforeWeek : Decayed(rotation, meetingWeek - 1, halfLife);
		return spins;
	}

	internal static float Recognition(float regional, double spins, double halfStrength) =>
		spins <= 0 ? regional : (float)(regional + (1 - regional) * (1 - Math.Pow(.5, spins / halfStrength)));

	private static double Decayed(Rotation rotation, int week, double halfLife) =>
		rotation.Spins * Math.Pow(.5, (week - rotation.Week) / halfLife);
}
