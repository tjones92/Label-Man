using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public sealed record ConvictionRegionalClimber(string RecordId, string Title, GameDate StartedOn, int ResolveWeek, bool Converted);
public sealed record ConvictionCashPush(string RecordId, string Title, GameDate StartedOn, int ResolveWeek, bool Charted);
public sealed record ConvictionProfitableSingle(string RecordId, string Title, GameDate StreetDate, int ResolveWeek, float ReleaseCost);
public sealed record ConvictionBusinessWeek(ConvictionRegionalClimber[] Climbers, ConvictionCashPush[] CashPushes,
	int PayolaScandals, double SinglesGross, double AlbumsGross);

public sealed class ConvictionBusinessEvidence {
	public Dictionary<string, string[]> NeighborPlacings { get; set; } = new(StringComparer.Ordinal);
	public HashSet<string> SeenClimbers { get; set; } = new(StringComparer.Ordinal);
	public List<ConvictionRegionalClimber> Climbers { get; set; } = new();
	public List<ConvictionCashPush> CashPushes { get; set; } = new();
	public string PayolaWarning { get; set; }
	public Dictionary<string, float> PlantBills { get; set; } = new(StringComparer.Ordinal);
	public List<ConvictionProfitableSingle> Singles { get; set; } = new();
	public int ProfitableStreak { get; set; }
	public GameDate? LastAlbumRelease { get; set; }

	internal ConvictionBusinessEvidence Copy() => new() {
		NeighborPlacings = (NeighborPlacings ?? new()).ToDictionary(pair => pair.Key, pair => pair.Value.ToArray(), StringComparer.Ordinal),
		SeenClimbers = new(SeenClimbers ?? new(), StringComparer.Ordinal),
		Climbers = new(Climbers ?? new()),
		CashPushes = new(CashPushes ?? new()),
		PayolaWarning = PayolaWarning,
		PlantBills = new(PlantBills ?? new(), StringComparer.Ordinal),
		Singles = new(Singles ?? new()),
		ProfitableStreak = ProfitableStreak,
		LastAlbumRelease = LastAlbumRelease
	};
}

public partial class PlayerDesk {
	public const string TrunkToTurntableId = "trunk_to_turntable";
	public const string PayOohLaId = "pay_ooh_la";
	public const string SinglesPayRentId = "singles_pay_the_rent";
	private const float BroadCampaignBudget = 250f;
	private ConvictionBusinessEvidence ConvictionBusiness => ConvictionMarket.Business;

	private bool IsHomeOrNeighborRegion(string region) => region != null &&
		(region == Label?.homeRegion || DistanceModel.GetAdjacentRegions(Label?.homeRegion).Contains(region));

	private void CreditTrunkWork(string region, string activity) {
		if (IsHomeOrNeighborRegion(region)) CreditConvictionWork(TrunkToTurntableId, 3, activity);
	}

	private float RegionalLineBonus(string region) => IsHomeOrNeighborRegion(region) &&
		FindConviction(TrunkToTurntableId) is { IsHeld: true } card ? card.Verdict == ConvictionVerdict.Vindicated ? .15f : .10f : 0f;

	public string TrunkLineArgument(string region) => IsHomeOrNeighborRegion(region) && !IsProvenInRegion(region)
		? ConvictionSceneArgument(TrunkToTurntableId, "Tell the house your home sales will carry over here.") : null;

	public string SinglesPlantArgument(string recordId) => HasBeenPressed(recordId) && PressingOrderFor(recordId) == null
		? ConvictionSceneArgument(SinglesPayRentId, "Ask for a repeat-customer rate on this repress.") : null;

	internal float RegionalReportingHonesty(string region, float honesty) {
		float bonus = RegionalLineBonus(region);
		return bonus > 0f ? Math.Min(1f, honesty + bonus * .5f) : honesty;
	}

	private float LaunchCampaignMultiplier(float budget) =>
		budget >= BroadCampaignBudget && FindConviction(TrunkToTurntableId) is { IsHeld: true } card
			? card.Verdict == ConvictionVerdict.Contradicted ? 1.30f : 1.20f : 1f;

	public float LaunchCampaignQuote(float budget) => budget * LaunchCampaignMultiplier(budget);

	public float PlayerPressingQuote(int quantity, bool repress = false) {
		float price = PressingCost(quantity, repress);
		return FindConviction(SinglesPayRentId) is { IsHeld: true } card
			? price * (card.Verdict == ConvictionVerdict.Vindicated ? .85f : .90f) : price;
	}

	private ContractTermSheet SinglesFirstTerms(SimulatedArtist artist, ContractTermSheet ask) {
		if (!AlbumMindset(artist.primaryGenre) || FindConviction(SinglesPayRentId) is not { IsHeld: true } card) return ask;
		float premium = card.Verdict == ConvictionVerdict.Contradicted ? 1.15f : 1.10f;
		float advance = Mathf.Ceil(ask.Advance * premium / 5f) * 5f;
		string summary = AILabel.BuildDemandSummary(ask.Manager, advance, ask.RoyaltyRate, ask.LabelOwnsPublishing, ask.ArtistCreativeControl);
		return new ContractTermSheet(advance, ask.RoyaltyRate, ask.TermYears, ask.SinglesObligation, ask.LabelOwnsPublishing,
			ask.ArtistCreativeControl, ask.NegotiationDifficulty, ask.Manager, ask.ManagerName,
			summary + " They want more up front from a singles-first label.");
	}

	private void BookConvictionPlantBill(string recordId, float cost, int points) {
		var evidence = ConvictionBusiness;
		if (evidence.Singles.Any(single => single.RecordId == recordId) || planned.Any(single => single.Master.Record.recordId == recordId))
			evidence.PlantBills[recordId] = evidence.PlantBills.GetValueOrDefault(recordId) + cost;
		CreditConvictionWork(SinglesPayRentId, points, $"ordering 45s of “{TitleForRecord(recordId)}”");
	}

	private void BookConvictionSingleCost(string recordId, float amount) {
		var singles = ConvictionBusiness.Singles;
		int index = singles.FindIndex(single => single.RecordId == recordId);
		if (index >= 0) singles[index] = singles[index] with { ReleaseCost = singles[index].ReleaseCost + amount };
	}

	private void TrackConvictionBusinessRelease(PlannedRelease release, GameDate date, int week, float campaignBill) {
		var record = release.Master.Record;
		var evidence = ConvictionBusiness;
		float plantBill = evidence.PlantBills.GetValueOrDefault(record.recordId);
		if (plantBill <= 0f && PressingOrderFor(record.recordId) is { } inPlant)
			evidence.PlantBills[record.recordId] = inPlant.Cost;
		evidence.Singles.Add(new(record.recordId, record.title, date, week + SingleTrialWeeks,
			campaignBill + release.Master.ProductionCost + (release.BSide?.ProductionCost ?? 0f)));
	}

	private void ReadProfitableSingles(ChartManager charts, GameDate date, int week) {
		var evidence = ConvictionBusiness;
		var lp = charts.GetRecordsForLabel(Label.labelId).Where(runtime => runtime.baseRecord.format == ReleaseFormat.Album)
			.Select(runtime => (GameDate?)runtime.baseRecord.releaseDate).Max();
		if (lp != null && (evidence.LastAlbumRelease == null || lp > evidence.LastAlbumRelease)) {
			evidence.LastAlbumRelease = lp;
			evidence.ProfitableStreak = 0;
		}
		foreach (var single in evidence.Singles.Where(single => single.ResolveWeek <= week)
			.OrderBy(single => single.StreetDate).ThenBy(single => single.RecordId, StringComparer.Ordinal).ToArray()) {
			evidence.Singles.Remove(single);
			evidence.PlantBills.Remove(single.RecordId, out float plantBill);
			var runtime = charts.GetRecordRuntimeData(single.RecordId);
			float profit = (runtime?.lifetimeLabelNet ?? 0f) - single.ReleaseCost - plantBill;
			bool profitable = plantBill > 0f && profit > 0f &&
				(evidence.LastAlbumRelease == null || single.StreetDate > evidence.LastAlbumRelease);
			evidence.ProfitableStreak = profitable ? Math.Min(3, evidence.ProfitableStreak + 1) : 0;
			if (evidence.ProfitableStreak != 3 || !CanEarnConviction(SinglesPayRentId, date)) continue;
			OfferConviction(new(SinglesPayRentId, "Singles Pay the Rent", ExecutiveVoice.Suit, date, single.RecordId, single.Title),
				$"The Suit offers Singles Pay the Rent. “{single.Title}” earned ${profit:N0} after recording, pressing and promotion in its first eight chart weeks. That’s three profitable singles in a row without an LP.");
		}
	}

	private void ReadTrunkPlacings(ChartManager charts, GameDate date, int week) {
		var evidence = ConvictionBusiness;
		var regions = ConvictionMarket.RecentRegional.Where(row => row.Week == week && row.ChartUnits > 0 &&
			!evidence.SeenClimbers.Contains(row.RecordId) && IsHomeOrNeighborRegion(row.Region))
			.Select(row => row.Region).Distinct().OrderBy(region => region, StringComparer.Ordinal);
		foreach (string region in regions) {
			var view = TradeCharts.Build(TradeChartKind.Regional, region, date);
			foreach (var row in view.Rows.Take(10)) {
				if (!OwnsConvictionRecord(row.Record) || row.Record.peakPosition is > 0 and <= 40) continue;
				var record = row.Record.baseRecord;
				string id = record.recordId;
				if (evidence.SeenClimbers.Contains(id)) continue;
				string[] neighbors = evidence.NeighborPlacings.GetValueOrDefault(id) ?? Array.Empty<string>();
				if (region != Label.homeRegion) {
					if (neighbors.Contains(region)) continue;
					neighbors = neighbors.Append(region).ToArray();
					evidence.NeighborPlacings[id] = neighbors;
					if (neighbors.Length < 2) continue;
				}
				evidence.SeenClimbers.Add(id);
				evidence.NeighborPlacings.Remove(id);
				if (row.Record.peakPosition <= 0)
					evidence.Climbers.Add(new(id, record.title, date, week + SingleTrialWeeks, false));
				if (!CanEarnConviction(TrunkToTurntableId, date)) continue;
				string placing = region == Label.homeRegion ? $"No. {row.Rank} at home in {view.ListName}"
					: $"the Top 10 in {JoinRegions(neighbors.Select(id => charts.GetRegionById(id)?.regionName ?? id).ToArray())}";
				OfferConviction(new(TrunkToTurntableId, "Trunk-to-Turntable", ExecutiveVoice.Street, date, id, record.title),
					$"The Street offers Trunk-to-Turntable. “{record.title}” reached {placing} in Regional Action before making the national Top 40.");
			}
		}
	}

	internal float PayolaConvictionLeverage => FindConviction(PayOohLaId) is { IsHeld: true } card
		? card.Verdict == ConvictionVerdict.Vindicated ? 1.30f : 1.20f : 1f;

	internal float PayolaConvictionExposure => FindConviction(PayOohLaId) is { IsHeld: true } card
		? card.Verdict == ConvictionVerdict.Contradicted ? 1.75f : 1.50f : 1f;

	internal void TrackConvictionCashPush(PayolaAction deal, RecordRuntimeData runtime, string station) {
		if (!OwnsConvictionRecord(runtime)) return;
		var record = runtime.baseRecord;
		var evidence = ConvictionBusiness;
		if (evidence.PayolaWarning is { } warning && CanEarnConviction(PayOohLaId, ConvictionDate)) {
			OfferConviction(new(PayOohLaId, "Pay-Ooh-La", ExecutiveVoice.Fixer, ConvictionDate, record.recordId, record.title),
				$"The Fixer offers Pay-Ooh-La. You paid {station} to work “{record.title}” after the ledger had already shown you the risk. {warning}");
		}
		if (runtime.peakPosition <= 0 && !evidence.CashPushes.Any(push => push.RecordId == record.recordId))
			evidence.CashPushes.Add(new(record.recordId, record.title, ConvictionDate, deal.expiresWeek, false));
	}

	private ConvictionBusinessWeek ReadBusinessWeek(ChartManager charts, GameDate date, int week) {
		var evidence = ConvictionBusiness;
		ReadTrunkPlacings(charts, date, week);
		ReadProfitableSingles(charts, date, week);
		for (int i = 0; i < evidence.Climbers.Count; i++) {
			var climber = evidence.Climbers[i];
			if (!climber.Converted && charts.GetRecordRuntimeData(climber.RecordId)?.currentPosition is > 0 and <= 100)
				evidence.Climbers[i] = climber with { Converted = true };
		}
		var climbers = evidence.Climbers.Where(climber => climber.Converted || climber.ResolveWeek <= week).ToArray();
		evidence.Climbers.RemoveAll(climber => climber.Converted || climber.ResolveWeek <= week);
		for (int i = 0; i < evidence.CashPushes.Count; i++) {
			var push = evidence.CashPushes[i];
			if (!push.Charted && week <= push.ResolveWeek && charts.GetRecordRuntimeData(push.RecordId)?.currentPosition is > 0 and <= 100)
				evidence.CashPushes[i] = push with { Charted = true };
		}
		var pushes = evidence.CashPushes.Where(push => push.ResolveWeek <= week).ToArray();
		evidence.CashPushes.RemoveAll(push => push.ResolveWeek <= week);
		var scandals = charts.PendingPayolaScandals.Where(scandal => scandal.labelId == Label.labelId).ToArray();
		if (scandals.Length > 0) evidence.PayolaWarning = scandals[^1].description;

		double singles = 0, albums = 0;
		if (FindConviction(SinglesPayRentId) != null && CompetitorManager.Instance is { } competitors) {
			double singlePrice = competitors.GetPricePerUnitForAudit(ReleaseFormat.Single);
			double albumPrice = competitors.GetPricePerUnitForAudit(ReleaseFormat.Album);
			foreach (var runtime in charts.GetAllRecords()) {
				int units = runtime.regionalData.GetValueOrDefault(Label.homeRegion)?.unitsSoldThisWeek ?? 0;
				if (runtime.baseRecord.format == ReleaseFormat.Single) singles += Math.Max(0, units) * singlePrice;
				else if (runtime.baseRecord.format == ReleaseFormat.Album) albums += Math.Max(0, units) * albumPrice;
			}
		}
		return new(climbers, pushes, scandals.Length, singles, albums);
	}

	internal static (ConvictionVerdict Verdict, string Evidence) ReadBusinessVerdict(string id,
		IEnumerable<ConvictionMarketWeek> weeks, GameDate? adopted) {
		var samples = weeks.Where(week => week.Business != null).ToArray();
		if (id == TrunkToTurntableId) {
			var climbers = samples.SelectMany(week => week.Business.Climbers).Where(climber => adopted == null || climber.StartedOn >= adopted).ToArray();
			int converted = climbers.Count(climber => climber.Converted);
			string receipt = $"{converted} of {climbers.Length} qualifying regional Top 10 singles reached the Hot 100 within eight settled weeks.";
			return (ConversionVerdict(converted, climbers.Length, 3), climbers.Length < 3 ? receipt + " The paper needs three resolved singles." : receipt);
		}
		if (id == PayOohLaId) {
			var pushes = samples.SelectMany(week => week.Business.CashPushes).Where(push => adopted == null || push.StartedOn >= adopted).ToArray();
			int charted = pushes.Count(push => push.Charted);
			int scandals = samples.Where(week => adopted == null || week.Date >= adopted).Sum(week => week.Business.PayolaScandals);
			string receipt = $"{charted} of {pushes.Length} cash-backed singles entered the Hot 100 during their three-week trial. The label had {scandals} payola scandal(s).";
			return (scandals > 0 ? ConvictionVerdict.Contradicted : ConversionVerdict(charted, pushes.Length, 2), receipt);
		}
		double singles = samples.Sum(week => week.Business.SinglesGross), albums = samples.Sum(week => week.Business.AlbumsGross);
		int issues = samples.Count(week => week.Business.SinglesGross + week.Business.AlbumsGross > 0);
		string revenue = $"At home, estimated wholesale-channel sales at list prices were ${singles:N0} for singles and ${albums:N0} for LPs across {issues} issues.";
		if (issues < 8) return (ConvictionVerdict.Unproven, revenue + " The paper needs eight issues.");
		double share = singles / (singles + albums);
		return (share >= .55 ? ConvictionVerdict.Vindicated : share <= .45 ? ConvictionVerdict.Contradicted : ConvictionVerdict.Unproven,
			revenue + $" Singles took {share:P0} of that total.");
	}

	private static ConvictionVerdict ConversionVerdict(int converted, int total, int minimum) {
		if (total < minimum) return ConvictionVerdict.Unproven;
		double share = (double)converted / total;
		return share >= .60 ? ConvictionVerdict.Vindicated : share <= .25 ? ConvictionVerdict.Contradicted : ConvictionVerdict.Unproven;
	}
}
