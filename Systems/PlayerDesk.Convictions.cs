using System;
using System.Collections.Generic;
using System.Linq;

public sealed record ConvictionOffer(
	string Id, string Title, ExecutiveVoice Sponsor, GameDate OfferedOn, string SourceRecordId, string SourceRecordTitle);

public sealed record ConvictionSingleEvidence(
	string RecordId, string Title, GameDate StreetDate, int ResolveWeek, bool ReachedMarket);

public sealed class ConvictionDrawerSaveData {
	public ConvictionOffer Offer { get; set; }
	public GameDate? MullingStartedOn { get; set; }
	public GameDate? HeldOn { get; set; }
	public GameDate? WaitDate { get; set; }
	public int WaitMinutes { get; set; }
	public int ClosedDayWaitBonus { get; set; }
	public GameDate? LastLegworkOn { get; set; }
	public int LegworkPoints { get; set; }
	public int ConsecutiveFlops { get; set; }
	public List<ConvictionSingleEvidence> PendingSingles { get; set; } = new();
}

public partial class PlayerDesk {
	public const string ThisTimeForSureId = "this_time_for_sure";
	private const int SingleTrialWeeks = 8;
	public const int ConvictionMullingTarget = 24;
	private const int EarliestMullingDays = 14;
	private const int DailyMullingWaitMinutes = 180;
	private ConvictionDrawerSaveData convictionDrawer = new();
	private static GameDate ConvictionDate => TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;

	public int ConvictionSlotCount => Label == null ? 0 : ConvictionSlotsOn(ConvictionDate);
	internal static int ConvictionSlotsOn(GameDate date) => date.year switch {
		>= 1966 => 5,
		>= 1964 => 4,
		>= 1962 => 3,
		_ => 2
	};
	public ConvictionOffer AvailableConviction => convictionDrawer.MullingStartedOn == null ? convictionDrawer.Offer : null;
	public ConvictionOffer ActiveConviction => convictionDrawer.MullingStartedOn != null ? convictionDrawer.Offer : null;
	public GameDate? EarliestConvictionHeldOn => convictionDrawer.MullingStartedOn?.AddDays(EarliestMullingDays);
	public GameDate? ConvictionHeldOn => convictionDrawer.HeldOn ??
		(convictionDrawer.MullingStartedOn is GameDate start && ConvictionDate >= start.AddDays(ConvictionMullingTarget)
			? start.AddDays(ConvictionMullingTarget) : null);
	public bool IsConvictionHeld => ConvictionHeldOn.HasValue;
	public bool IsMullingConviction => ActiveConviction != null && !IsConvictionHeld;
	public int ConvictionMullingPoints => MullingPointsOn(ConvictionDate);

	private int MullingPointsOn(GameDate date) {
		if (convictionDrawer.MullingStartedOn is not GameDate start) return 0;
		if (convictionDrawer.HeldOn.HasValue) return ConvictionMullingTarget;
		int elapsed = (new DateTime(date.year, date.month, date.day) - new DateTime(start.year, start.month, start.day)).Days;
		int waitPoints = convictionDrawer.WaitMinutes / 60;
		// A closed day already includes a point in elapsed. Only its extra wait points carry forward.
		int unsettled = convictionDrawer.WaitDate == date ? waitPoints : Math.Max(0, waitPoints - 1);
		return Math.Clamp(elapsed + convictionDrawer.ClosedDayWaitBonus + unsettled + convictionDrawer.LegworkPoints,
			0, ConvictionMullingTarget);
	}

	private void AdvanceConvictionMulling(GameDate date) {
		if (EarliestConvictionHeldOn is not GameDate earliest || convictionDrawer.HeldOn.HasValue) return;
		if (convictionDrawer.WaitDate is GameDate waitDate && waitDate < date) {
			convictionDrawer.ClosedDayWaitBonus += Math.Max(0, convictionDrawer.WaitMinutes / 60 - 1);
			convictionDrawer.WaitDate = null;
			convictionDrawer.WaitMinutes = 0;
		}
		if (date < earliest || MullingPointsOn(date) < ConvictionMullingTarget) return;
		convictionDrawer.HeldOn = date;
		Note($"Conviction held: {ActiveConviction.Title}.");
	}

	private void CreditConvictionWait(int minutes) {
		if (!AtHome || !IsMullingConviction || minutes <= 0) return;
		GameDate today = ConvictionDate;
		AdvanceConvictionMulling(today);
		if (IsConvictionHeld) return;
		convictionDrawer.WaitDate = today;
		convictionDrawer.WaitMinutes = Math.Min(DailyMullingWaitMinutes, convictionDrawer.WaitMinutes + minutes);
		AdvanceConvictionMulling(today);
	}

	private void CreditLeanConvictionWork(int points, string description) {
		GameDate today = ConvictionDate;
		if (!IsMullingConviction || convictionDrawer.LastLegworkOn == today) return;
		convictionDrawer.LastLegworkOn = today;
		convictionDrawer.LegworkPoints += points;
		Note($"{ActiveConviction.Title}: +{points} mulling points for {description}.");
		AdvanceConvictionMulling(today);
	}

	public bool TryMullConviction(string id) {
		if (Label == null || IsGameOver || AvailableConviction is not ConvictionOffer offer || offer.Id != id) return false;
		convictionDrawer.MullingStartedOn = ConvictionDate;
		Changed?.Invoke();
		return true;
	}

	public bool TryPullMullingConviction(string id) {
		if (Label == null || IsGameOver || ActiveConviction is not ConvictionOffer active || active.Id != id || IsConvictionHeld)
			return false;
		convictionDrawer.MullingStartedOn = null;
		convictionDrawer.WaitDate = null;
		convictionDrawer.WaitMinutes = 0;
		convictionDrawer.ClosedDayWaitBonus = 0;
		convictionDrawer.LastLegworkOn = null;
		convictionDrawer.LegworkPoints = 0;
		Changed?.Invoke();
		return true;
	}

	private void TrackConvictionSingle(Record record, GameDate date, int currentWeek) {
		if (convictionDrawer.Offer != null || record.format != ReleaseFormat.Single ||
			convictionDrawer.PendingSingles.Any(single => single.RecordId == record.recordId)) return;
		convictionDrawer.PendingSingles.Add(new(record.recordId, record.title, date, currentWeek + SingleTrialWeeks, false));
	}

	internal void ReadConvictionChartWeek(ChartManager charts, GameDate date) {
		if (Label == null || IsGameOver || convictionDrawer.PendingSingles.Count == 0) return;
		int week = charts.GetCurrentChartWeek();
		var pending = convictionDrawer.PendingSingles;
		for (int i = 0; i < pending.Count; i++) {
			ConvictionSingleEvidence single = pending[i];
			if (single.ReachedMarket || week > single.ResolveWeek) continue;
			RecordRuntimeData record = charts.GetRecordRuntimeData(single.RecordId);
			if (record != null && (record.peakPosition is > 0 and <= 100 || record.regionalData.Values.Any(
				region => region.breakoutStage >= RegionalBreakoutStage.LocalTraction)))
				pending[i] = single with { ReachedMarket = true };
		}

		foreach (ConvictionSingleEvidence single in pending.Where(single => single.ResolveWeek <= week)
			.OrderBy(single => single.StreetDate).ThenBy(single => single.RecordId, StringComparer.Ordinal).ToArray()) {
			pending.Remove(single);
			convictionDrawer.ConsecutiveFlops = single.ReachedMarket ? 0 : convictionDrawer.ConsecutiveFlops + 1;
			if (convictionDrawer.ConsecutiveFlops < 3) continue;
			convictionDrawer.Offer = new(ThisTimeForSureId, "This Time For Sure", ExecutiveVoice.Fixer,
				date, single.RecordId, single.Title);
			pending.Clear();
			Note($"The Fixer offers a conviction: This Time For Sure. \"{single.Title}\" makes three singles in a row without a Hot 100 entry or local traction in their first eight weeks.");
			break;
		}
	}

	private ConvictionDrawerSaveData CaptureConvictionDrawer() => new() {
		Offer = convictionDrawer.Offer,
		MullingStartedOn = convictionDrawer.MullingStartedOn,
		HeldOn = convictionDrawer.HeldOn,
		WaitDate = convictionDrawer.WaitDate,
		WaitMinutes = convictionDrawer.WaitMinutes,
		ClosedDayWaitBonus = convictionDrawer.ClosedDayWaitBonus,
		LastLegworkOn = convictionDrawer.LastLegworkOn,
		LegworkPoints = convictionDrawer.LegworkPoints,
		ConsecutiveFlops = convictionDrawer.ConsecutiveFlops,
		PendingSingles = new(convictionDrawer.PendingSingles)
	};

	private void RestoreConvictionDrawer(ConvictionDrawerSaveData saved) {
		convictionDrawer = new() {
			Offer = saved?.Offer,
			MullingStartedOn = saved?.Offer != null ? saved.MullingStartedOn : null,
			HeldOn = saved?.Offer != null ? saved.HeldOn : null,
			WaitDate = saved?.WaitDate,
			WaitMinutes = saved?.WaitMinutes ?? 0,
			ClosedDayWaitBonus = saved?.ClosedDayWaitBonus ?? 0,
			LastLegworkOn = saved?.LastLegworkOn,
			LegworkPoints = saved?.LegworkPoints ?? 0,
			ConsecutiveFlops = saved?.ConsecutiveFlops ?? 0,
			PendingSingles = saved?.PendingSingles != null ? new(saved.PendingSingles) : new()
		};
	}
}
