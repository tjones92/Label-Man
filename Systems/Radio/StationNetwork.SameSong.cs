using System;
using System.Collections.Generic;
using System.Linq;

public sealed partial class StationNetwork {
	private readonly SameSongRadioExposure sameSongExposure = new();
	private readonly List<SameSongRadioExposure.Version> sameSongSpinsScratch = new();
	private readonly Dictionary<string, float> sameSongVersionsScratch = new(StringComparer.Ordinal);
	private readonly List<RadioStation>[] sameSongFormatBuckets = CreateFormatBuckets();
	private static List<RadioStation>[] CreateFormatBuckets() {
		int max = 0;
		foreach (var f in Enum.GetValues<StationFormat>()) if ((int)f > max) max = (int)f;
		var buckets = new List<RadioStation>[max + 1];
		for (int i = 0; i < buckets.Length; i++) buckets[i] = new List<RadioStation>(4);
		return buckets;
	}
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
		var spins = sameSongSpinsScratch;
		spins.Clear();
		var versions = sameSongVersionsScratch;
		foreach (var market in stationsByRegion) {
			var roster = market.Value;
			for (int i = 0; i < sameSongFormatBuckets.Length; i++) sameSongFormatBuckets[i].Clear();
			for (int i = 0; i < roster.Count; i++) {
				var st = roster[i];
				sameSongFormatBuckets[(int)st.format].Add(st);
			}
			for (int fi = 0; fi < sameSongFormatBuckets.Length; fi++) {
				var bucket = sameSongFormatBuckets[fi];
				if (bucket.Count == 0) continue;
				versions.Clear();
				float reachTotal = 0f;
				for (int i = 0; i < bucket.Count; i++) {
					var station = bucket[i];
					float reach = station.EffectiveReach();
					if (reach <= 0f) continue;
					reachTotal += reach;
					var rt = StationRegionalSupport.ChartReadsNational ? ShadowRuntime(station) : station.rt;
					if (rt == null) continue;
					foreach (var pair in rt.playlist)
						versions[pair.Key] = versions.GetValueOrDefault(pair.Key) + reach * SpinWeight(pair.Value);
				}
				if (versions.Count == 0) continue;
				var format = (StationFormat)fi;
				foreach (var version in versions) {
					if (!factorById.TryGetValue(version.Key, out var record) || string.IsNullOrEmpty(record.rec.baseRecord.songId)) continue;
					spins.Add(new(market.Key, format, record.rec.baseRecord.songId, version.Key, version.Value / reachTotal));
				}
			}
		}
		sameSongExposure.Settle(week, spins);
	}
}
