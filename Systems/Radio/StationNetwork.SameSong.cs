using System;
using System.Collections.Generic;
using System.Linq;

public sealed partial class StationNetwork {
	private readonly SameSongRadioExposure sameSongExposure = new();
	private const float SaturatedCoverMarketExposure = .18f;

	internal float CoverSingleDiscount(Record record, AILabel label, IReadOnlyList<MarketRegion> regions, int year) {
		float exposure = 0f, audience = 0f;
		foreach (var region in regions) {
			if (!label.HasDistributionInRegion(region.regionId) && label.homeRegion != region.regionId) continue;
			if (!stationsByRegion.TryGetValue(region.regionId, out var roster)) continue;
			foreach (var station in roster) {
				float fit = FormatAdmittance(record.primaryGenre, station, year, region.currentIntegration);
				float weight = fit * fit * station.EffectiveReach();
				exposure += weight * sameSongExposure.OtherVersionExposure(region.regionId, station.format, record.songId, record.recordId);
				audience += weight;
			}
		}
		return audience > 0f ? StationPicks.CoverSinglePenalty * Math.Clamp(exposure / audience / SaturatedCoverMarketExposure, 0f, 1f) : 0f;
	}

	private void SettleSameSongExposure(int week) {
		var spins = new List<SameSongRadioExposure.Version>();
		foreach (var market in stationsByRegion) foreach (var format in market.Value.GroupBy(s => s.format)) {
			var versions = new Dictionary<string, float>(StringComparer.Ordinal);
			float reachTotal = 0f;
			foreach (var station in format) {
				float reach = station.EffectiveReach();
				if (reach <= 0f) continue;
				reachTotal += reach;
				var rt = StationRegionalSupport.ChartReadsNational ? ShadowRuntime(station) : station.rt;
				if (rt == null) continue;
				foreach (var pair in rt.playlist)
					versions[pair.Key] = versions.GetValueOrDefault(pair.Key) + reach * SpinWeight(pair.Value);
			}
			foreach (var version in versions) {
				if (!factorById.TryGetValue(version.Key, out var record) || string.IsNullOrEmpty(record.rec.baseRecord.songId)) continue;
				spins.Add(new(market.Key, format.Key, record.rec.baseRecord.songId, version.Key, version.Value / reachTotal));
			}
		}
		sameSongExposure.Settle(week, spins);
	}
}
