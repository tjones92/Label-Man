using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Opt-in Stage 5 guard (SimTools/Promotion30.md, "Review the opportunity before penalizing the act"):
/// prevents a performance drop while another single by the same act is still unresolved (either on the
/// Hot 100 or within its launch/climb window). Without this guard, an older miss completing can fire an
/// act weeks before its already-released follow-up lands in the Top 40.
/// </summary>
public static class InFlightDropGuard {
	public const string Switch = "--drop-guard-inflight";
	public const string OffSwitch = "--no-drop-guard-inflight";
	public const int MaxInFlightAgeWeeks = 12;
	private static bool configured;
	public static bool Enabled { get; private set; }
	public static int ProtectedDrops { get; private set; }

	public static void Configure(IEnumerable<string> arguments) {
		if (configured) return;
		var args = arguments ?? Array.Empty<string>();
		Enabled = args.Contains(Switch) && !args.Contains(OffSwitch);
		ProtectedDrops = 0;
		configured = true;
		if (Enabled) GD.Print($"IN_FLIGHT_DROP_GUARD enabled=True maxAgeWeeks={MaxInFlightAgeWeeks}");
	}

	internal static void SetForChecks(bool enabled) { configured = true; Enabled = enabled; ProtectedDrops = 0; }
	internal static void ResetForChecks() { configured = false; Enabled = false; ProtectedDrops = 0; }

	internal static bool IsUnresolvedSingle(RecordRuntimeData record, string artistId, string completingRecordId = null) {
		if (record?.baseRecord == null || record.artistChartRunCompleted) return false;
		if (record.baseRecord.format != ReleaseFormat.Single) return false;
		if (record.baseRecord.artistId != artistId) return false;
		if (!string.IsNullOrEmpty(completingRecordId) && record.baseRecord.recordId == completingRecordId) return false;
		return record.currentPosition is > 0 and <= 100 || record.weeksSinceRelease <= MaxInFlightAgeWeeks;
	}

	internal static bool HasUnresolvedSingle(SimulatedArtist artist, string completingRecordId = null) {
		if (!Enabled || artist == null || string.IsNullOrEmpty(artist.labelId)) return false;
		var records = ChartManager.Instance?.GetRecordsForLabel(artist.labelId);
		if (records == null) return false;
		for (int i = 0; i < records.Count; i++) {
			if (IsUnresolvedSingle(records[i], artist.artistId, completingRecordId)) {
				ProtectedDrops++;
				return true;
			}
		}
		return false;
	}
}
