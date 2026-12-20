using System;
using System.Linq;

public partial class CompetitorManager {
	internal EconomyContinuationSaveData CaptureEconomyContinuation() => new() {
		FormatYear = annualFormatCapacityYear, FormatDecisions = annualFormatDecisions, AlbumProjectsScheduled = annualAlbumProjectsScheduled,
		SoundtrackBlockbusters = soundtrackBlockbustersThisRun, SoundtrackOriginations = SoundtrackOriginationsThisRun,
		LastRawLpForecastUnits = lastRawLpForecastUnits.ToDictionary(p => p.Key.LabelId + "|" + p.Key.ArtistId, p => p.Value, StringComparer.Ordinal)
	};
	internal void RestoreEconomyContinuation(EconomyContinuationSaveData saved) {
		if (saved == null) return;
		annualFormatCapacityYear = saved.FormatYear; annualFormatDecisions = saved.FormatDecisions; annualAlbumProjectsScheduled = saved.AlbumProjectsScheduled;
		soundtrackBlockbustersThisRun = saved.SoundtrackBlockbusters; SoundtrackOriginationsThisRun = saved.SoundtrackOriginations;
		lastRawLpForecastUnits.Clear();
		foreach (var p in saved.LastRawLpForecastUnits ?? new()) {
			int split = p.Key.IndexOf('|');
			lastRawLpForecastUnits[(p.Key[..split], p.Key[(split + 1)..])] = p.Value;
		}
	}
	internal ProjectContinuationSaveData CaptureProjectContinuation() => new() {
		Counter = generatedProjectCounter,
		Records = albumProjects.Concat(pendingAlbumProjects).GroupBy(p => p.projectId).ToDictionary(g => g.Key, g => {
			var p = g.First();
			bool IsLive(Record record) => record != null && ReferenceEquals(record, ChartManager.Instance.GetRecordRuntimeData(record.recordId)?.baseRecord);
			return new ProjectRecordLinksSaveData { AlbumIsLive = IsLive(p.albumRecord), PromoIsLive = IsLive(p.promoSingleRecord) };
		}, StringComparer.Ordinal)
	};
}
