using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public sealed record ConvictionChannelDay(GameDate Date, string Region, int OperatorCopyDays, int ShopCopyDays,
	int OperatorSales, int ShopSales);
public sealed record ConvictionRegionalWeek(int Week, string RecordId, string Region, int TrunkUnits, int OperatorUnits,
	int ChartUnits = 0, float Jukebox = 0, float Radio = 0, int OneStopUnits = 0);
public sealed record ConvictionMarketWeek(GameDate Date, int GuitarSlots, int Hot100Slots, List<ConvictionChannelDay> Channels,
	ConvictionEarWeek Ear = null, ConvictionSceneWeek Scene = null, ConvictionBusinessWeek Business = null,
	ConvictionRepertoireWeek Repertoire = null);

public sealed class ConvictionMarketEvidence {
	public int LastWeek { get; set; } = -1;
	public List<ConvictionRegionalWeek> PendingRegional { get; set; } = new();
	public List<ConvictionRegionalWeek> RecentRegional { get; set; } = new();
	/// <summary>Copies sold by hand in each market, all time, by "record|region".</summary>
	public Dictionary<string, int> RegionalSales { get; set; } = new();
	public List<ConvictionChannelDay> PendingChannels { get; set; } = new();
	public List<ConvictionMarketWeek> QuarterWeeks { get; set; } = new();
	public ConvictionEarEvidence Ear { get; set; } = new();
	public ConvictionSceneEvidence Scene { get; set; } = new();
	public ConvictionBusinessEvidence Business { get; set; } = new();
	public ConvictionRepertoireEvidence Repertoire { get; set; } = new();

	internal ConvictionMarketEvidence Copy() => new() {
		LastWeek = LastWeek,
		PendingRegional = new(PendingRegional ?? new()),
		RecentRegional = new(RecentRegional ?? new()),
		RegionalSales = new(RegionalSales ?? new()),
		PendingChannels = new(PendingChannels ?? new()),
		QuarterWeeks = (QuarterWeeks ?? new()).Select(w => w with { Channels = new(w.Channels) }).ToList(),
		Ear = Ear?.Copy() ?? new(),
		Scene = Scene?.Copy() ?? new(),
		Business = Business?.Copy() ?? new(),
		Repertoire = Repertoire?.Copy() ?? new()
	};
}

public partial class PlayerDesk {
	public const string WurlitzerId = "wurlitzer_democracy";
	public const string GuitarBandsId = "guitar_bands_on_way_out";
	// A four-week Detroit route moved 13 copies in the seeded first-release check.
	internal const int WurlitzerMinimumOperatorSales = 12;
	private const float JukeboxPlayPerOperatorSale = .035f;
	// Early seeded quarters occupied roughly 6–13% of the chart with these genres.
	internal const double GuitarLowShare = .08;
	internal const double GuitarHighShare = .12;

	private static bool WurlitzerGenre(Genre genre) => genre is Genre.RnB or Genre.Soul or Genre.Country or Genre.Blues;
	internal static bool GuitarBandGenre(Genre genre) => genre is Genre.RockAndRoll or Genre.BritishBeat or Genre.SurfRock
		or Genre.GarageRock or Genre.ProtoPunk or Genre.FolkRock or Genre.CountryRock or Genre.BritishBlues or Genre.BluesRock
		or Genre.PsychedelicRock or Genre.AcidRock or Genre.HardRock or Genre.ProtoMetal or Genre.RootsRock or Genre.ProgressiveRock;
	private static bool PopDealGenre(Genre genre) => genre is Genre.TraditionalPop or Genre.TeenPop;
	private ConvictionMarketEvidence ConvictionMarket => convictionDrawer.Market;

	private static string ConvictionDaydream(string id) => id switch {
		WurlitzerId => "The Street: One good route can keep a record alive after the station gives it up.",
		GuitarBandsId => "The Suit: Find out who's paying to hear the band, and who's just talking about it.",
		CutItMonoId => "The Ear: If the band hits together, you'll hear it through the smallest speaker in town.",
		ThreeMinutesId => "The Ear: Get to the part they'll be singing on the way home.",
		MartiniId => "The Ear: Listen to how those voices finish the line together.",
		RealFolkId => "The Ear: In a room that quiet, you can hear whether the song holds up.",
		AllowanceId => "The Street: Find out what the kids buy when it's their own money.",
		RoomNeverLiesId => "The Street: Watch who's still there for the last song.",
		TrunkToTurntableId => "The Street: Show them the home numbers. Then open the next town.",
		PayOohLaId => "The Fixer: A man who takes one envelope remembers where it came from.",
		SinglesPayRentId => "The Suit: Count what came back on both sides of that little disc.",
		BloodGroovesId => "The Suit: Give them a refrain they can cry to after the lights go out.",
		PaintedMicrophonesId => "The Suit: Start with a song worth handing to a singer.",
		TwoStepsId => "The Fixer: If the floor knows the steps, the record will sell itself for a week.",
		InkOutlastsId => "The Fixer: Keep a copy of the paper. Somebody will sing that song again.",
		NeverPayAJockId => "The Ear: If the record can't earn a spin without an envelope, cut a better record.",
		_ => "The Fixer: Get the next side out while somebody still remembers the last one."
	};

	private void CountConvictionChannel(PlayerStop stop, int stocked, int sold) {
		if (stop.Kind is not (StopKind.Op or StopKind.Shop)) return;
		string region = DistanceModel.GetCityById(stop.CityId)?.parentRegionId;
		if (region == null) return;
		var rows = ConvictionMarket.PendingChannels;
		GameDate date = ConvictionDate;
		int i = rows.FindIndex(r => r.Date == date && r.Region == region);
		var row = i >= 0 ? rows[i] : new ConvictionChannelDay(date, region, 0, 0, 0, 0);
		row = stop.Kind == StopKind.Op
			? row with { OperatorCopyDays = row.OperatorCopyDays + stocked, OperatorSales = row.OperatorSales + sold }
			: row with { ShopCopyDays = row.ShopCopyDays + stocked, ShopSales = row.ShopSales + sold };
		if (i < 0) rows.Add(row); else rows[i] = row;
	}

	private void CountRegionalTrunkSale(string recordId, PlayerStop stop, int units, bool countsAsOperatorSale = true) {
		string region = DistanceModel.GetCityById(stop?.CityId)?.parentRegionId;
		if (region == null) return;
		NoteRegionalSale(recordId, region, units);
		var rows = ConvictionMarket.PendingRegional;
		int i = rows.FindIndex(r => r.RecordId == recordId && r.Region == region);
		var row = i >= 0 ? rows[i] : new ConvictionRegionalWeek(-1, recordId, region, 0, 0);
		if (stop.Kind == StopKind.OneStop) units = Math.Max(-row.OneStopUnits, units);
		TownSales.CountTrunk(recordId, stop.CityId, units);
		row = row with {
			TrunkUnits = row.TrunkUnits + units,
			OperatorUnits = row.OperatorUnits + (stop.Kind == StopKind.Op && countsAsOperatorSale ? units : 0),
			OneStopUnits = row.OneStopUnits + (stop.Kind == StopKind.OneStop ? units : 0)
		};
		if (i < 0) rows.Add(row); else rows[i] = row;
	}

	// A sold operator copy represents the record entering the route. Use the breakout model's existing jukebox channel.
	internal void AddSoldOperatorPlay(RecordRuntimeData record, RegionalRecordData region) {
		if (!OwnsConvictionRecord(record)) return;
		var sales = ConvictionMarket.PendingRegional.Find(r => r.RecordId == record.baseRecord.recordId && r.Region == region.regionId);
		if (sales?.OperatorUnits > 0)
			region.jukeboxPlay += Math.Min(Math.Max(0f, .55f - region.jukeboxPlay), sales.OperatorUnits * JukeboxPlayPerOperatorSale);
	}

	private bool OwnsConvictionRecord(RecordRuntimeData record) =>
		Label != null && record?.baseRecord is { format: ReleaseFormat.Single } single && single.labelId == Label.labelId;

	internal static (float Radio, float Jukebox) WeightedBreakoutMedia(RegionalRecordData region) {
		float radio = StationRegionalSupport.PanelFreeBreakout ? Math.Max(0f, region.radioPlay - region.panelExcessRadio) : region.radioPlay;
		return (radio * .75f, region.jukeboxPlay * .25f);
	}

	internal void CaptureConvictionRegionalWeek(RecordRuntimeData record, RegionalRecordData region, int week,
		float radio, float jukebox) {
		if (!OwnsConvictionRecord(record)) return;
		var rows = ConvictionMarket.PendingRegional;
		int index = rows.FindIndex(r => r.RecordId == record.baseRecord.recordId && r.Region == region.regionId);
		var row = index < 0 ? new ConvictionRegionalWeek(week, record.baseRecord.recordId, region.regionId, 0, 0) : rows[index];
		int units = LocalPromotion.Units(region, LocalPromotion.FeedbackGroup.Audience);
		if (units == 0 && row.TrunkUnits == 0 && jukebox <= 0 && radio <= 0) return;
		row = row with { Week = week, Radio = radio, Jukebox = jukebox, ChartUnits = units + row.TrunkUnits };
		if (index < 0) rows.Add(row); else rows[index] = row;
	}

	internal int SettledRegionalTrunkUnits(string recordId, string region, int week, bool countersOnly) {
		if (Label == null) return 0;
		var row = ConvictionMarket.RecentRegional.Find(r => r.Week == week && r.RecordId == recordId && r.Region == region) ??
			ConvictionMarket.PendingRegional.Find(r => r.Week == week && r.RecordId == recordId && r.Region == region);
		return row == null ? 0 : row.TrunkUnits - (countersOnly ? row.OneStopUnits : 0);
	}

	/// <summary>This week's trunk copies that reached a buyer: jukebox operators' copies are not fans' purchases.</summary>
	internal int FanTrunkUnits(string recordId, string region, int week) {
		if (Label == null) return 0;
		var row = ConvictionMarket.PendingRegional.Find(r => r.Week == week && r.RecordId == recordId && r.Region == region);
		return row == null ? 0 : Math.Max(0, row.TrunkUnits - row.OperatorUnits);
	}

	private void ReadConvictionMarketWeek(ChartManager charts, GameDate date, int week) {
		var market = ConvictionMarket;
		if (week <= market.LastWeek) return;
		market.LastWeek = week;
		market.RecentRegional.RemoveAll(row => row.Week < week - 3);
		foreach (var row in market.PendingRegional) {
			if (row.Week == week) market.RecentRegional.Add(row);
			else if (row.TrunkUnits != 0) {
				var record = charts.GetRecordRuntimeData(row.RecordId);
				RegionalRecordData region = record?.regionalData.GetValueOrDefault(row.Region);
				int units = LocalPromotion.Units(region, LocalPromotion.FeedbackGroup.Audience);
				market.RecentRegional.Add(row with { Week = week, ChartUnits = units + row.TrunkUnits });
			}
		}
		market.PendingRegional.Clear();
		var chart = charts.GetCurrentChart();
		market.QuarterWeeks.Add(new(date, chart.Count(row => GuitarBandGenre(row.baseRecord.primaryGenre)), chart.Count,
			market.PendingChannels.ToList(), ReadEarWeek(charts, chart, date), ReadSceneConvictionWeek(charts, chart, date, week),
			ReadBusinessWeek(charts, date, week), ReadRepertoireWeek(charts, chart, date)));
		market.PendingChannels.Clear();
		if (!CanEarnConviction(WurlitzerId, date)) return;
		foreach (string regionId in market.RecentRegional.Where(r => r.OperatorUnits > 0)
			.Select(r => r.Region).Distinct().OrderBy(id => id, StringComparer.Ordinal)) {
			var view = TradeCharts.Build(TradeChartKind.Regional, regionId, date);
			var counter = TradeCharts.Build(TradeChartKind.RegionalCounter, regionId, date);
			foreach (var (row, list) in view.Rows.Select(row => (row, "Regional Action"))
				.Concat(counter.Rows.Select(row => (row, "Regional Action’s Counter Sales list")))) {
				if (!OwnsConvictionRecord(row.Record) || !WurlitzerGenre(row.Record.baseRecord.primaryGenre)) continue;
				Record single = row.Record.baseRecord;
				var window = market.RecentRegional.Where(r => r.Region == regionId && r.RecordId == single.recordId).ToArray();
				if (!QualifiesForWurlitzer(window)) continue;
				string source = $"“{single.title}” in {view.ListName}";
				float jukeboxShare = window.Sum(r => r.Jukebox) / window.Sum(r => r.Jukebox + r.Radio);
				OfferConviction(new(WurlitzerId, "Wurlitzer Democracy", ExecutiveVoice.Street, date, single.recordId, source),
					$"The Street offers Wurlitzer Democracy. {source} reached No. {row.Rank} in {list}. " +
					$"Over {window.Length} settled week(s), jukebox operators sold {window.Sum(r => r.OperatorUnits):N0} of the market’s {window.Sum(r => r.ChartUnits):N0} copies and jukebox plays provided {FormatJukeboxShare(jukeboxShare)} of its measured radio-plus-jukebox support.");
				return;
			}
		}
	}

	internal static string FormatJukeboxShare(float share) =>
		share > .5f && share <= .505f ? "just over 50%" : $"{share:P0}";

	internal static bool QualifiesForWurlitzer(IEnumerable<ConvictionRegionalWeek> window) {
		var weeks = window.ToArray();
		int sold = weeks.Sum(r => r.OperatorUnits);
		float jukebox = weeks.Sum(r => r.Jukebox);
		return sold >= WurlitzerMinimumOperatorSales && sold * 2 > weeks.Sum(r => r.ChartUnits) && jukebox > weeks.Sum(r => r.Radio);
	}

	private (ConvictionVerdict Verdict, string Evidence) ReadMarketVerdict(ConvictionCardSaveData card, GameDate end) {
		GameDate start = new(end.year, (end.month - 1) / 3 * 3 + 1, 1);
		var weeks = ConvictionMarket.QuarterWeeks.Where(w => w.Date >= start && w.Date <= end).ToArray();
		if (card.Offer.Id == GuitarBandsId) return GuitarVerdict(weeks);
		if (card.Offer.Id is CutItMonoId or ThreeMinutesId or MartiniId) return ReadEarVerdict(card.Offer.Id, weeks);
		if (card.Offer.Id is RealFolkId or AllowanceId or RoomNeverLiesId) return ReadSceneConvictionVerdict(card.Offer.Id, weeks, card.AdoptedOn);
		if (card.Offer.Id is TrunkToTurntableId or PayOohLaId or SinglesPayRentId)
			return ReadBusinessVerdict(card.Offer.Id, weeks, card.AdoptedOn);
		if (card.Offer.Id is BloodGroovesId or PaintedMicrophonesId or TwoStepsId or InkOutlastsId)
			return ReadRepertoireVerdict(card, weeks, start, end);
		var rows = weeks.SelectMany(w => w.Channels).Where(d => d.Date >= card.AdoptedOn).ToArray();
		int operatorDays = rows.Sum(d => d.OperatorCopyDays), shopDays = rows.Sum(d => d.ShopCopyDays);
		int operatorSales = rows.Sum(d => d.OperatorSales), shopSales = rows.Sum(d => d.ShopSales);
		int markets = rows.Select(d => d.Region).Distinct().Count();
		string sample = $"Across {markets} worked market(s) since adoption this quarter: operators sold {operatorSales:N0} copies across {operatorDays / 7f:N1} stocked copy-weeks. Shops sold {shopSales:N0} across {shopDays / 7f:N1}.";
		if (operatorDays < 700 || shopDays < 700 || operatorSales + shopSales == 0)
			return (ConvictionVerdict.Unproven, sample + " The comparison needs 100 stocked copy-weeks per channel and some sales.");
		double opsRate = operatorSales * 7d / operatorDays, shopsRate = shopSales * 7d / shopDays;
		var verdict = opsRate >= shopsRate * 1.25 ? ConvictionVerdict.Vindicated :
			opsRate <= shopsRate * .8 ? ConvictionVerdict.Contradicted : ConvictionVerdict.Unproven;
		return (verdict, sample + $" That’s {opsRate:F2} copies per stocked week at operators and {shopsRate:F2} at shops.");
	}

	internal static (ConvictionVerdict Verdict, string Evidence) GuitarVerdict(IEnumerable<ConvictionMarketWeek> weeks) {
		var issues = weeks.Where(w => w.Hot100Slots > 0).ToArray();
		int slots = issues.Sum(w => w.Hot100Slots), guitar = issues.Sum(w => w.GuitarSlots);
		if (issues.Length < 8)
			return (ConvictionVerdict.Unproven, $"Guitar groups took {guitar:N0} of {slots:N0} Hot 100 slots across {issues.Length} populated issues. The paper needs eight issues to call it.");
		double share = (double)guitar / slots;
		var verdict = share < GuitarLowShare ? ConvictionVerdict.Vindicated : share > GuitarHighShare ? ConvictionVerdict.Contradicted : ConvictionVerdict.Unproven;
		return (verdict, $"{share:P0} of occupied Hot 100 slots went to guitar groups ({guitar:N0} of {slots:N0} across {issues.Length} issues).");
	}

	private void CreditOperatorVisit(PlayerStop stop, string recordId) {
		if (stop.Kind == StopKind.Op)
			CreditConvictionWork(WurlitzerId, 3, $"talking over “{TitleForRecord(recordId)}” with {stop.DisplayName}");
	}

	private float OperatorConvictionRapport(PlayerStop stop) => stop.Kind == StopKind.Op &&
		FindConviction(WurlitzerId) is { IsHeld: true } card ? card.Verdict == ConvictionVerdict.Vindicated ? 1.375f : 1.25f : 1f;

	private float DaytimePopConvictionRapport(RolodexCallContext call) => call.station?.format == StationFormat.Top40 &&
		RolodexShifts.ShiftOf(call.dj) is Daypart.Morning or Daypart.Midday or Daypart.Afternoon &&
		FindConviction(WurlitzerId) is { IsHeld: true } card ? card.Verdict == ConvictionVerdict.Contradicted ? .625f : .75f : 1f;

	public string OperatorConvictionArgument(PlayerStop stop, string recordId) {
		if (stop?.Kind != StopKind.Op || !stop.OnHand.ContainsKey(recordId) ||
			FindConviction(WurlitzerId) is not { IsHeld: true } card || card.Verdict == ConvictionVerdict.Contradicted) return null;
		return card.Verdict == ConvictionVerdict.Vindicated
			? card.Verdicts.Last().Evidence + " Ask the operator to take an earlier top-up."
			: "Bluff: tell the operator his route will turn these over faster and ask him to take an earlier top-up.";
	}

	private int ApplyOperatorConvictionCounter(PlayerStop stop, string recordId, int target, out string reply) {
		var card = FindConviction(WurlitzerId);
		bool grounded = card.Verdict == ConvictionVerdict.Vindicated;
		bool accepted = StableUnit($"{BandLife.WorldSeed}|conviction-operator|{stop.StopId}|{recordId}|{ConvictionDate}") <
			Mathf.Clamp((grounded ? .55f : .25f) + stop.Relationship * .25f, 0f, .8f);
		reply = accepted ? " He’ll make room for a couple more." : " He’ll stick with his usual order.";
		Note($"The Street at {stop.DisplayName}.{reply}");
		return target + (accepted ? 2 : 0);
	}

	private void CreditPopDealReview(SimulatedArtist artist) {
		if (PopDealGenre(artist.primaryGenre))
			CreditConvictionWork(GuitarBandsId, 3, $"reviewing {artist.stageName}’s terms");
	}

	public bool PassOnProspect(Prospect prospect) {
		if (!CurrentNewOffer(prospect, out _)) return false;
		var artist = prospect.Artist;
		ConsiderGuitarConviction(artist);
		Changed?.Invoke();
		return true;
	}

	private void ConsiderGuitarConviction(SimulatedArtist artist) {
		if (artist.members.Count < 2 || !GuitarBandGenre(artist.primaryGenre) || !CanEarnConviction(GuitarBandsId, ConvictionDate)) return;
		var dossier = scoutingKnowledge.Dossiers.FirstOrDefault(d => d.ArtistId == artist.artistId);
		var performance = dossier?.Observations.LastOrDefault(o => o.Kind == ScoutingEvidenceKind.Performance &&
			o.AcquiredDay >= TodayIndex() - 28 && o.SetArrivals >= 12 &&
			(o.SetRequests > 0 || o.SetStayedShare >= .75f));
		string alternative = RivalOfferLine(artist.artistId);
		if (performance == null && alternative == null) return;
		string source = performance == null ? $"{artist.stageName}, with another label’s offer in hand"
			: $"{artist.stageName} at {performance.RoomName ?? "a recent set"}";
		string reason = performance == null ? "They already had another label’s paper." : "People came in for their set and stayed or called for their songs.";
		OfferConviction(new(GuitarBandsId, "Guitar Bands Are on the Way Out", ExecutiveVoice.Suit,
			ConvictionDate, artist.artistId, source),
			$"The Suit offers Guitar Bands Are on the Way Out after you passed on {source}. {reason}");
	}

	internal float GuitarDealNoise(Genre genre) {
		if (FindConviction(GuitarBandsId) is not { IsHeld: true } card) return 1f;
		if (PopDealGenre(genre)) return card.Verdict == ConvictionVerdict.Vindicated ? .625f : .75f;
		if (GuitarBandGenre(genre)) return card.Verdict == ConvictionVerdict.Contradicted ? 1.375f : 1.25f;
		return 1f;
	}

	private float DealComparisonMidpoint(SimulatedArtist artist, float midpoint) {
		float noise = GuitarDealNoise(artist.primaryGenre);
		if (noise <= 1f) return midpoint;
		float bias = StableNegotiationUnit(Label.labelId, artist.artistId, 0) * 2f - 1f;
		return midpoint * (1f + bias * (noise - 1f) * NegotiationFogBand());
	}

	public string GuitarConvictionArgument(ContractTalk talk) {
		if (talk is not { IsRenewal: false, stage: ContractTalkStage.Objection } || talk.Artist == null ||
			!GuitarBandGenre(talk.Artist.primaryGenre) || CurrentOffer(talk).TermYears > 2 ||
			FindConviction(GuitarBandsId) is not { IsHeld: true } card || card.Verdict == ConvictionVerdict.Contradicted)
			return null;
		return card.Verdict == ConvictionVerdict.Vindicated
			? card.Verdicts.Last().Evidence + " Make the case for your short regional offer."
			: "Bluff: argue that guitar groups have little national room and re-table your short regional offer.";
	}

	private string ConvictionScarLine(string id) =>
		convictionDrawer.Scars.LastOrDefault(s => s.Id == id)?.Note;
}
