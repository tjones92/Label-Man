using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Recent spins of each version, by regional format. The meeting reads only completed playlists.</summary>
public sealed class SameSongRadioExposure {
	private const float WeeklyRetention = .75f;
	private const float MinimumExposure = .005f;
	private const float FullPenaltyExposure = .35f;
	private readonly Dictionary<(string Region, StationFormat Format, string Song), Dictionary<string, float>> songs = new();
	public int LastWeek { get; private set; } = -1;

	internal float AddMultiplier(string region, StationFormat format, string song, string record, float strength) {
		return 1f - strength * Math.Clamp(OtherVersionExposure(region, format, song, record) / FullPenaltyExposure, 0f, 1f);
	}

	internal float OtherVersionExposure(string region, StationFormat format, string song, string record) {
		if (string.IsNullOrEmpty(song) || !songs.TryGetValue((region, format, song), out var versions)) return 0f;
		float competingExposure = 0f;
		foreach (var version in versions)
			if (version.Key != record) competingExposure += version.Value;
		return Math.Clamp(competingExposure, 0f, 1f);
	}

	internal void Settle(int week, IReadOnlyList<Version> spins) {
		if (week <= LastWeek) return;
		float retention = MathF.Pow(WeeklyRetention, LastWeek < 0 ? 1 : week - LastWeek);
		foreach (var versions in songs.Values)
			foreach (string id in versions.Keys.ToArray()) versions[id] *= retention;
		foreach (var spin in spins) {
			var key = (spin.Region, spin.Format, spin.Song);
			if (!songs.TryGetValue(key, out var versions)) songs[key] = versions = new(StringComparer.Ordinal);
			versions[spin.Record] = versions.GetValueOrDefault(spin.Record) + (1f - WeeklyRetention) * spin.Exposure;
		}
		foreach (var key in songs.Keys.ToArray()) {
			var versions = songs[key];
			foreach (string id in versions.Keys.Where(id => versions[id] < MinimumExposure).ToArray()) versions.Remove(id);
			if (versions.Count == 0) songs.Remove(key);
		}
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
