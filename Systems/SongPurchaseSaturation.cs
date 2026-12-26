using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

/// <summary>Decaying regional purchases of other versions of a single.</summary>
public sealed class SongPurchaseSaturation {
	private const string Prefix = "--song-purchase-saturation=";
	internal const string LongCoverMemorySwitch = "--long-cover-memory";
	internal const string RecentCoverNoveltySwitch = "--recent-cover-novelty";
	internal const string CoverAttachmentSwitch = "--song-purchase-saturation-cover-attachment";
	internal const int HalfLife = 26;
	internal const int HistoryWeeks = 104;
	internal const float SaturatedAudienceShare = .20f;
	private static readonly SongPurchaseSaturation live = new();
	private static float strength;
	private static bool coversOnly;
	internal static bool Enabled => strength > 0f;
	internal static bool CoverAttachment { get; private set; }
	internal static bool LongCoverMemory { get; private set; }
	internal static bool RecentCoverNovelty { get; private set; }
	private int settledWeek;
	private readonly Dictionary<(string Region, string Song), Dictionary<string, Version>> sales = new();

	internal static void Configure(IEnumerable<string> args) {
		var options = args.Where(a => a.StartsWith(Prefix, StringComparison.Ordinal)).ToArray();
		LongCoverMemory = args.Contains(LongCoverMemorySwitch);
		RecentCoverNovelty = args.Contains(RecentCoverNoveltySwitch);
		if (RecentCoverNovelty && !LongCoverMemory)
			throw new ArgumentException(RecentCoverNoveltySwitch + " requires " + LongCoverMemorySwitch + ".");
		bool coverAttachment = LongCoverMemory || args.Contains(CoverAttachmentSwitch);
		if (coverAttachment && !FanAttachment.RungResponse)
			throw new ArgumentException(CoverAttachmentSwitch + " requires " + FanAttachment.RungResponseSwitch + ".");
		CoverAttachment = FanAttachment.FollowupBalance || coverAttachment;
		strength = CoverAttachment ? .50f : 0f;
		coversOnly = options.Length == 0;
		if (options.Length == 0) return;
		if (options.Length != 1 || !float.TryParse(options[0][Prefix.Length..], NumberStyles.Float, CultureInfo.InvariantCulture, out strength)
			|| !float.IsFinite(strength) || strength < 0f || strength >= 1f)
			throw new ArgumentException(Prefix + " takes one number from 0 up to (excluding) 1.");
		if (Enabled) Godot.GD.Print(FormattableString.Invariant($"SONG_PURCHASE_SATURATION strength={strength} halfLife={HalfLife}"));
	}

	internal static float DemandMultiplier(Record record, string region, float audience) =>
		!Enabled || record.format != ReleaseFormat.Single || coversOnly && !record.isCover || string.IsNullOrEmpty(record.songId) ? 1f :
		live.Multiplier(region, record.songId, record.recordId, record.primaryGenre, audience, strength);

	internal static void NoteHot100(Record record, int week) {
		if (CompositionCatalogService.GetSong(record.songId) is { } song)
			song.lastHot100Week = week;
	}

	internal static bool RecentCoverAtLaunch(Record record, int week) =>
		record is { isCover: true, isPlayerOwned: false, format: ReleaseFormat.Single }
		&& CompositionCatalogService.GetSong(record.songId)?.lastHot100Week is int lastWeek
		&& week - lastWeek is >= 0 and <= 52;

	internal float Multiplier(string region, string song, string record, Genre genre, float audience, float cap) {
		if (!sales.TryGetValue((region, song), out var versions) || audience <= 0f) return 1f;
		double bought = 0d;
		foreach (var version in versions.Values) {
			if (version.Record == record) continue;
			float overlap = version.Genre == genre ? 1f :
				GenreCatalog.TryGet(genre, out var target) && GenreCatalog.TryGet(version.Genre, out var source)
				&& target.Family == source.Family ? .65f : .25f;
			bought += overlap * Remaining(version, settledWeek);
		}
		return 1f - cap * (float)Math.Clamp(bought / (audience * SaturatedAudienceShare), 0d, 1d);
	}

	private static readonly double[] decayTable = BuildDecayTable();
	private static double[] BuildDecayTable() {
		var table = new double[HistoryWeeks + 1];
		for (int i = 0; i < table.Length; i++) table[i] = Math.Pow(.5, i / (double)HalfLife);
		return table;
	}
	private readonly List<(string Region, string Song)> regionKeyBuffer = new();
	private readonly List<string> versionKeyBuffer = new();

	private static double Remaining(Version version, int week) {
		int delta = week - version.Week;
		return version.Units * (delta >= 0 && delta < decayTable.Length ? decayTable[delta] : Math.Pow(.5, delta / (double)HalfLife));
	}

	internal void Settle(int week, IEnumerable<Version> purchases) {
		if (week <= settledWeek) return;
		settledWeek = week;
		regionKeyBuffer.Clear();
		foreach (var key in sales.Keys) regionKeyBuffer.Add(key);
		for (int i = 0; i < regionKeyBuffer.Count; i++) {
			var key = regionKeyBuffer[i];
			var versions = sales[key];
			versionKeyBuffer.Clear();
			foreach (var pair in versions)
				if (week - pair.Value.Week >= HistoryWeeks) versionKeyBuffer.Add(pair.Key);
			for (int j = 0; j < versionKeyBuffer.Count; j++) versions.Remove(versionKeyBuffer[j]);
			if (versions.Count == 0) sales.Remove(key);
		}
		foreach (var purchase in purchases) {
			var key = (purchase.Region, purchase.Song);
			if (!sales.TryGetValue(key, out var versions)) sales[key] = versions = new(StringComparer.Ordinal);
			double past = versions.TryGetValue(purchase.Record, out var version) ? Remaining(version, week) : 0d;
			versions[purchase.Record] = purchase with { Week = week, Units = past + purchase.Units };
		}
	}

	internal static void Settle(ChartManager.CompletedWeekSettlement settlement) {
		if (!Enabled) return;
		live.Settle(settlement.SettlementId, settlement.Entries
			.Where(e => e.Format == ReleaseFormat.Single && !string.IsNullOrEmpty(e.Record.baseRecord.songId))
			.SelectMany(e => e.Regions.Where(r => r.LocalCleared + r.SpilloverCleared > 0).Select(r =>
				new Version(r.RegionId, e.Record.baseRecord.songId, e.RecordId, e.Record.baseRecord.primaryGenre,
					settlement.SettlementId, r.LocalCleared + r.SpilloverCleared))));
	}

	internal Snapshot Capture() => new(settledWeek, sales.Values.SelectMany(v => v.Values).ToList());
	internal void Restore(Snapshot state) {
		sales.Clear();
		settledWeek = state?.Week ?? 0;
		foreach (var version in state?.Versions ?? Enumerable.Empty<Version>()) {
			var key = (version.Region, version.Song);
			if (!sales.TryGetValue(key, out var versions)) sales[key] = versions = new(StringComparer.Ordinal);
			versions.Add(version.Record, version);
		}
	}

	internal static Snapshot CaptureWorld() => Enabled ? live.Capture() : null;
	internal static void RestoreWorld(Snapshot state) => live.Restore(state);
	public sealed record Snapshot(int Week, List<Version> Versions);
	public sealed record Version(string Region, string Song, string Record, Genre Genre, int Week, double Units);
}
