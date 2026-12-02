using System;
using System.Collections.Generic;
using System.Linq;

public sealed class InstinctFeatSaveData {
	public Dictionary<ExecutiveVoice, string> Earned { get; set; } = new();
	public Dictionary<string, string> RoomBreakoutCandidates { get; set; } = new();
	public HashSet<string> LocalBreakouts { get; set; } = new();
	public HashSet<string> AdvocacyRegions { get; set; } = new();
	public int ScandalFreeYear { get; set; }
	public bool CompleteScandalRecord { get; set; }
	public bool HadScandal { get; set; }
	public int ProfitYear { get; set; }
	public int ClosedMonths { get; set; }
	public int LastClosedMonth { get; set; }
	public float AnnualProfit { get; set; }
}

public partial class PlayerDesk {
	internal const float SuitGoldAnnualProfit = 25_000f;
	private InstinctFeatSaveData instinctFeats = new();

	public bool HasGoldInstinctFeat(ExecutiveVoice voice) => instinctFeats.Earned.ContainsKey(voice);
	public string GoldInstinctEvidence(ExecutiveVoice voice) => instinctFeats.Earned.GetValueOrDefault(voice);
	private static string GoldInstinctFeatRequirement(ExecutiveVoice voice) => voice switch {
		ExecutiveVoice.Ear => "A gold record takes a December point and a No. 1 you produced or a Top 10 LP from your label.",
		ExecutiveVoice.Street => "A gold record takes a December point and a scouted room breakout that reaches the Hot 100 after breaking locally.",
		ExecutiveVoice.Suit => $"A gold record takes a December point, more than ${SuitGoldAnnualProfit:N0} in calendar-year profit, and meeting every December sitting by paying.",
		_ => "A gold record takes a December point and three regional chart markets backed by advocacy or favors in one scandal-free year."
	};

	private void EarnGoldFeat(ExecutiveVoice voice, string evidence) {
		if (instinctFeats.Earned.TryAdd(voice, evidence)) Note($"The {voice} earned a Gold Record feat. {evidence}");
	}

	private void TrackGoldRoomBreakout(string recordId, string region) => instinctFeats.RoomBreakoutCandidates.TryAdd(recordId, region);

	private void ReadGoldInstinctChartWeek(ChartManager charts, GameDate date) {
		var owned = charts.GetRecordsForLabel(Label.labelId);
		if (!HasGoldInstinctFeat(ExecutiveVoice.Ear)) {
			var hit = owned.FirstOrDefault(runtime => runtime.baseRecord.format == ReleaseFormat.Album
				? runtime.peakPosition is > 0 and <= 10
				: runtime.peakPosition == 1 && ProducedGoldCandidate(runtime.baseRecord.recordId));
			if (hit != null) EarnGoldFeat(ExecutiveVoice.Ear, $"“{hit.baseRecord.title}” reached No. {hit.peakPosition}.");
		}

		if (!HasGoldInstinctFeat(ExecutiveVoice.Street)) {
			var crossover = owned.FirstOrDefault(record => record.currentPosition is > 0 and <= 100 &&
				instinctFeats.LocalBreakouts.Contains(record.baseRecord.recordId));
			if (crossover != null) EarnGoldFeat(ExecutiveVoice.Street, $"“{crossover.baseRecord.title}” went from a room breakout to the Hot 100.");
			else foreach (var group in owned.Where(record => record.peakPosition <= 0 &&
				instinctFeats.RoomBreakoutCandidates.ContainsKey(record.baseRecord.recordId))
				.GroupBy(record => instinctFeats.RoomBreakoutCandidates[record.baseRecord.recordId])) {
				var localTopTen = TradeCharts.Build(TradeChartKind.Regional, group.Key, date).Rows.Take(10).Select(row => row.Record).ToHashSet();
				foreach (var record in group)
					if (localTopTen.Contains(record) && record.regionalData.GetValueOrDefault(group.Key)?.breakoutStage >= RegionalBreakoutStage.LocalTraction)
						instinctFeats.LocalBreakouts.Add(record.baseRecord.recordId);
			}
		}

		if (HasGoldInstinctFeat(ExecutiveVoice.Fixer)) return;
		if (instinctFeats.ScandalFreeYear == 0) instinctFeats.ScandalFreeYear = date.year;
		instinctFeats.HadScandal |= charts.PendingPayolaScandals.Any(scandal => scandal.labelId == Label.labelId);
		if (instinctFeats.HadScandal || instinctFeats.AdvocacyRegions.Count >= 3) return;
		int week = charts.GetCurrentChartWeek();
		var backed = charts.Advocacy.Active.Where(advocacy => advocacy.labelId == Label.labelId &&
			advocacy.createdWeek <= week && advocacy.expiresWeek >= week && advocacy.candidacyBoost > 0f &&
			advocacy.method is not AdvocacyMethod.AdvertisingBuy)
			.Select(advocacy => (Advocacy: advocacy, Station: charts.GetRadioStation(advocacy.stationId)))
			.Where(row => row.Station?.regionId != null && row.Station.rt?.TierOf(row.Advocacy.recordId) > SpinTier.None)
			.GroupBy(row => row.Station.regionId);
		foreach (var region in backed) {
			if (instinctFeats.AdvocacyRegions.Contains(region.Key)) continue;
			var records = region.Select(row => row.Advocacy.recordId).ToHashSet(StringComparer.Ordinal);
			if (TradeCharts.Build(TradeChartKind.Regional, region.Key, date).Rows.Any(row =>
				row.Record.baseRecord.labelId == Label.labelId && records.Contains(row.Record.baseRecord.recordId)))
				instinctFeats.AdvocacyRegions.Add(region.Key);
		}
	}

	private bool ProducedGoldCandidate(string recordId) =>
		masters.Any(master => master.StudioHistory != null && master.Record?.recordId == recordId) ||
		studioVisits.Any(visit => visit.RecordIds?.Contains(recordId) == true);

	internal void CloseInstinctProfitMonth(GameDate newMonth, float profit) {
		var closed = newMonth.AddDays(-1);
		if (closed.year < instinctFeats.ProfitYear ||
			closed.year == instinctFeats.ProfitYear && closed.month <= instinctFeats.LastClosedMonth) return;
		if (instinctFeats.ProfitYear != closed.year) {
			instinctFeats.ProfitYear = closed.year;
			instinctFeats.ClosedMonths = 0;
			instinctFeats.AnnualProfit = 0f;
		}
		instinctFeats.ClosedMonths++;
		instinctFeats.LastClosedMonth = closed.month;
		instinctFeats.AnnualProfit += profit;
	}

	internal void CloseInstinctFeatYear(GameDate date) {
		if (date.month != 1) return;
		int year = date.year - 1;
		var sittings = lien?.Ledger.Where(entry => entry.Kind == LienLedgerKind.Extended).ToArray();
		if (instinctFeats.ProfitYear == year && instinctFeats.ClosedMonths == 12 && instinctFeats.AnnualProfit > SuitGoldAnnualProfit &&
			sittings is { Length: > 0 } && sittings.Any(entry => entry.Date.year == year) &&
			sittings.All(entry => entry.Detail?.StartsWith("Pay →", StringComparison.Ordinal) == true))
			EarnGoldFeat(ExecutiveVoice.Suit, $"The label cleared ${instinctFeats.AnnualProfit:N0} in {year} and paid at every December sitting.");

		if (instinctFeats.ScandalFreeYear == year && instinctFeats.CompleteScandalRecord && !instinctFeats.HadScandal && instinctFeats.AdvocacyRegions.Count >= 3)
			EarnGoldFeat(ExecutiveVoice.Fixer, $"Advocacy backed chart placings in {instinctFeats.AdvocacyRegions.Count} regions in {year}, with no scandal.");
		instinctFeats.ScandalFreeYear = date.year;
		instinctFeats.CompleteScandalRecord = true;
		instinctFeats.AdvocacyRegions.Clear();
		instinctFeats.HadScandal = false;
	}

	private InstinctFeatSaveData CaptureInstinctFeats() => new() {
		Earned = new(instinctFeats.Earned), RoomBreakoutCandidates = new(instinctFeats.RoomBreakoutCandidates),
		LocalBreakouts = new(instinctFeats.LocalBreakouts), AdvocacyRegions = new(instinctFeats.AdvocacyRegions),
		ScandalFreeYear = instinctFeats.ScandalFreeYear, CompleteScandalRecord = instinctFeats.CompleteScandalRecord, HadScandal = instinctFeats.HadScandal,
		ProfitYear = instinctFeats.ProfitYear, ClosedMonths = instinctFeats.ClosedMonths,
		LastClosedMonth = instinctFeats.LastClosedMonth, AnnualProfit = instinctFeats.AnnualProfit
	};
}
