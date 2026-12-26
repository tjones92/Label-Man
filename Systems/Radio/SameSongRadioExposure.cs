using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Recent spins of each version, by regional format. The meeting reads only completed playlists.</summary>
public sealed class SameSongRadioExposure {
	private const float WeeklyRetention = .75f;
	private const float CoverWeeklyRetention = .95f;
	private const float CoverMinimumExposure = .001f;
	private const float CoverFullPenaltyExposure = .18f;
	private static readonly StationFormat[] Formats = Enum.GetValues<StationFormat>();
	private const float MinimumExposure = .005f;
	private const float FullPenaltyExposure = .35f;
	private readonly Dictionary<(string Region, StationFormat Format, string Song), Dictionary<string, float>> songs = new();
	private readonly List<string> removeIdScratch = new();
	private readonly List<(string Region, StationFormat Format, string Song)> removeKeyScratch = new();
	public int LastWeek { get; private set; } = -1;

	internal float AddMultiplier(string region, StationFormat format, string song, string record, float strength) {
		if (songs.Count == 0) return 1f;
		return 1f - strength * Math.Clamp(OtherVersionExposure(region, format, song, record) / (SongPurchaseSaturation.LongCoverMemory ? CoverFullPenaltyExposure : FullPenaltyExposure), 0f, 1f);
	}

	internal float OtherVersionExposure(string region, StationFormat format, string song, string record) {
		if (songs.Count == 0 || string.IsNullOrEmpty(song)) return 0f;
		float competingExposure = ExposureInFormat(region, format, song, record);
		if (SongPurchaseSaturation.LongCoverMemory) {
			foreach (var other in Formats)
				if (other != format) competingExposure += .5f * ExposureInFormat(region, other, song, record);
		}
		return Math.Clamp(competingExposure, 0f, 1f);
	}

	private float ExposureInFormat(string region, StationFormat format, string song, string record) {
		if (!songs.TryGetValue((region, format, song), out var versions)) return 0f;
		float exposure = 0f;
		foreach (var version in versions)
			if (version.Key != record) exposure += version.Value;
		return exposure;
	}

	internal void Settle(int week, IReadOnlyList<Version> spins) {
		if (week <= LastWeek) return;
		if (songs.Count == 0 && spins.Count == 0) { LastWeek = week; return; }
		float weeklyRetention = SongPurchaseSaturation.LongCoverMemory ? CoverWeeklyRetention : WeeklyRetention;
		float minimumExposure = SongPurchaseSaturation.LongCoverMemory ? CoverMinimumExposure : MinimumExposure;
		float retention = MathF.Pow(weeklyRetention, LastWeek < 0 ? 1 : week - LastWeek);
		foreach (var versions in songs.Values) {
			removeIdScratch.Clear();
			foreach (var kv in versions) removeIdScratch.Add(kv.Key);
			for (int i = 0; i < removeIdScratch.Count; i++) {
				string id = removeIdScratch[i];
				versions[id] *= retention;
			}
		}
		for (int i = 0; i < spins.Count; i++) {
			var spin = spins[i];
			var key = (spin.Region, spin.Format, spin.Song);
			if (!songs.TryGetValue(key, out var versions)) songs[key] = versions = new(StringComparer.Ordinal);
			versions[spin.Record] = versions.GetValueOrDefault(spin.Record) + (1f - weeklyRetention) * spin.Exposure;
		}
		removeKeyScratch.Clear();
		foreach (var kv in songs) {
			var versions = kv.Value;
			removeIdScratch.Clear();
			foreach (var v in versions)
				if (v.Value < minimumExposure) removeIdScratch.Add(v.Key);
			for (int i = 0; i < removeIdScratch.Count; i++) versions.Remove(removeIdScratch[i]);
			if (versions.Count == 0) removeKeyScratch.Add(kv.Key);
		}
		for (int i = 0; i < removeKeyScratch.Count; i++) songs.Remove(removeKeyScratch[i]);
		LastWeek = week;
	}

	internal List<Version> Capture() => songs.SelectMany(p => p.Value.Select(v =>
		new Version(p.Key.Region, p.Key.Format, p.Key.Song, v.Key, v.Value))).ToList();

	internal void Restore(int week, List<Version> saved) {
		songs.Clear();
		LastWeek = week;
		if (saved == null) return;
		foreach (var version in saved) {
			var key = (version.Region, version.Format, version.Song);
			if (!songs.TryGetValue(key, out var versions)) songs[key] = versions = new(StringComparer.Ordinal);
			versions.Add(version.Record, version.Exposure);
		}
	}

	public sealed record Version(string Region, StationFormat Format, string Song, string Record, float Exposure);
}
