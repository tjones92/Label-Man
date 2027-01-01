using System;
using System.Collections.Generic;
using System.Linq;

public enum SceneReleaseSource { Unclassified, LiveBreakout, StudioLed }
public sealed record SceneConvictionRelease(string RecordId, int ResolveWeek, string FolkRoom, string LiveRoom,
	string LiveRegion, SceneReleaseSource Source, GameDate StreetDate, bool Converted = false, bool FolkPlaced = false,
	bool LivePlaced = false, bool Resolved = false);
public sealed record SceneConvictionOutcome(GameDate StreetDate, SceneReleaseSource Source, bool Converted);

public sealed class ConvictionSceneEvidence {
	public List<SceneConvictionRelease> Releases { get; set; } = new();
	public HashSet<string> TeenPopEntries { get; set; } = new(StringComparer.Ordinal);
	public HashSet<string> WorkedRegions { get; set; } = new(StringComparer.Ordinal);

	internal ConvictionSceneEvidence Copy() => new() {
		Releases = new(Releases ?? new()),
		TeenPopEntries = new(TeenPopEntries ?? new(), StringComparer.Ordinal),
		WorkedRegions = new(WorkedRegions ?? new(), StringComparer.Ordinal)
	};
}

public sealed record ConvictionSceneWeek(int FolkSlots, int ElectricSlots, int RegionalIssues, int YouthSlots, int AdultSlots,
	IReadOnlyList<SceneConvictionOutcome> Outcomes);

public partial class PlayerDesk {
	public const string RealFolkId = "real_folk_no_amp";
	public const string AllowanceId = "allowance_economy";
	public const string RoomNeverLiesId = "room_never_lies";

	internal static bool AcousticFolk(Genre genre) => genre is Genre.Folk or Genre.ContemporaryFolk or Genre.SingerSongwriter or Genre.Skiffle;
	private static bool YouthGenre(Genre genre) => genre is Genre.TeenPop or Genre.Bubblegum or Genre.BritishPop or Genre.DooWop
		or Genre.GirlGroup or Genre.SunshinePop or Genre.Motown || GuitarBandGenre(genre);
	private static bool AlbumMindset(Genre genre) => !YouthGenre(genre) && GenreCatalog.Get(GenreCatalog.MapLegacy(genre)).SingleOrientation <= .45f
		|| PeriodSinglesMix.Format && GenreCatalog.MapLegacy(genre) == Genre.TraditionalPop;
	private static bool AcousticRoom(SceneRoomProfile room) => room?.Kind is SceneRoomKind.Coffeehouse or SceneRoomKind.ListeningRoom;
	private static bool YouthRoom(SceneRoomProfile room) => room?.Kind is SceneRoomKind.Club or SceneRoomKind.CommunityHall or SceneRoomKind.TeenHop;
	private static string RoomRegion(ScoutingObservation observation) =>
		ScenePlaceRegistry.Get(observation.PlaceId ?? SceneRoomCatalog.Get(observation.RoomId)?.PlaceId)?.MarketRegionId;
	private static bool LiveBreakoutSet(ScoutingObservation observation) => observation is {
		Kind: ScoutingEvidenceKind.Performance, Coverage: >= .9f, SetArrivals: >= 12
	} && (observation.SetRequests > 0 || observation.SetStayedShare >= .75f);

	private IEnumerable<ScoutingObservation> HeardRoomSets(string artistId) =>
		scoutingKnowledge.Dossiers.FirstOrDefault(d => d.ArtistId == artistId)?.Observations
			.Where(o => o.Kind == ScoutingEvidenceKind.Performance && o.Coverage >= .9f) ?? Enumerable.Empty<ScoutingObservation>();

	private void TrackSceneConvictionRelease(Master master, GameDate date, int week) {
		Record record = master.Record;
		if (record.format != ReleaseFormat.Single) return;
		var evidence = ConvictionMarket.Scene;
		int day = LocalSceneRoomService.Day(date);
		int cutDay = LocalSceneRoomService.Day(master.Cut);
		var priorSets = HeardRoomSets(master.ArtistId).Where(o => o.AcquiredDay <= Math.Min(cutDay, day)).ToArray();
		var breakout = priorSets.LastOrDefault(o => o.AcquiredDay >= day - 120 && LiveBreakoutSet(o) && RoomRegion(o) != null);
		if (breakout != null) TrackGoldRoomBreakout(record.recordId, RoomRegion(breakout));
		var folk = AcousticFolk(record.primaryGenre) ? priorSets.LastOrDefault(o => AcousticRoom(SceneRoomCatalog.Get(o.RoomId))) : null;
		var source = breakout != null ? SceneReleaseSource.LiveBreakout : priorSets.Length == 0 && master.StudioHistory != null
			? SceneReleaseSource.StudioLed : SceneReleaseSource.Unclassified;
		if (source == SceneReleaseSource.Unclassified && folk == null || evidence.Releases.Any(r => r.RecordId == record.recordId)) return;
		evidence.Releases.Add(new(record.recordId, week + SingleTrialWeeks, folk?.RoomName ?? SceneRoomCatalog.Get(folk?.RoomId)?.Name,
			breakout?.RoomName ?? SceneRoomCatalog.Get(breakout?.RoomId)?.Name, breakout == null ? null : RoomRegion(breakout), source, date));
	}

	private void WorkConvictionRegion(string region) {
		if (!string.IsNullOrEmpty(region)) ConvictionMarket.Scene.WorkedRegions.Add(region);
	}

	private void CreditSceneSet(SceneRoomProfile room, SimulatedArtist artist, float coverage) {
		if (!room.IsPerformance || coverage < .5f) return;
		WorkConvictionRegion(ScenePlaceRegistry.Get(room.PlaceId)?.MarketRegionId);
		CreditConvictionWork(RoomNeverLiesId, 3, $"hearing {artist.stageName} at {room.Name}");
		if (AcousticRoom(room)) CreditConvictionWork(RealFolkId, 3, $"scouting {room.Name}");
		if (YouthRoom(room) && YouthGenre(artist.primaryGenre)) CreditConvictionWork(AllowanceId, 3, $"hearing {artist.stageName} at {room.Name}");
	}

	private void CreditAllowanceStop(PlayerStop stop, string recordId) {
		if (stop.Kind == StopKind.Shop && ChartManager.Instance?.GetRecordRuntimeData(recordId)?.baseRecord is { } record && YouthGenre(record.primaryGenre))
			CreditConvictionWork(AllowanceId, 3, $"working “{record.title}” at {stop.DisplayName}");
	}

	private ConvictionSceneWeek ReadSceneConvictionWeek(ChartManager charts, List<RecordRuntimeData> national, GameDate date, int week) {
		var scene = ConvictionMarket.Scene;
		int youth = 0, adult = 0, folk = 0, electric = 0, issues = 0;
		foreach (var runtime in national) {
			var record = runtime.baseRecord;
			if (YouthGenre(record.primaryGenre)) youth++;
			else if (AlbumMindset(record.primaryGenre)) adult++;
			if (record.primaryGenre == Genre.TeenPop && OwnsConvictionRecord(runtime)) ConsiderAllowanceOffer(runtime, date);
		}

		var tracked = scene.Releases.ToDictionary(r => r.RecordId, StringComparer.Ordinal);
		var regions = new HashSet<string>(scene.WorkedRegions, StringComparer.Ordinal);
		regions.UnionWith(workedCities.Select(city => DistanceModel.GetCityById(city)?.parentRegionId).OfType<string>());
		var candidateRegions = ConvictionMarket.RecentRegional.Where(row => row.Week == week && row.ChartUnits > 0 && tracked.ContainsKey(row.RecordId))
			.Select(row => row.Region).ToHashSet(StringComparer.Ordinal);
		foreach (string region in regions.Concat(candidateRegions).Distinct().OrderBy(region => region, StringComparer.Ordinal)) {
			if (FindConviction(RealFolkId) == null && !candidateRegions.Contains(region)) continue;
			var trade = TradeCharts.Build(TradeChartKind.Regional, region, date);
			if (regions.Contains(region) && trade.Rows.Count > 0) {
				issues++;
				folk += trade.Rows.Count(row => AcousticFolk(row.Record.baseRecord.primaryGenre));
				electric += trade.Rows.Count(row => GuitarBandGenre(row.Record.baseRecord.primaryGenre));
			}
			foreach (var row in trade.Rows) {
				var record = row.Record.baseRecord;
				if (!tracked.TryGetValue(record.recordId, out var release)) continue;
				tracked[record.recordId] = ReadScenePlacing(release, row, region, trade.ListName, date);
			}
		}

		var outcomes = new List<SceneConvictionOutcome>();
		scene.Releases.Clear();
		foreach (var release in tracked.Values) {
			var next = release;
			if (!release.Resolved && release.ResolveWeek <= week) {
				if (release.Source != SceneReleaseSource.Unclassified)
					outcomes.Add(new(release.StreetDate, release.Source, release.Converted));
				next = release with { Resolved = true };
			}
			bool canStillPlace = release.FolkRoom != null && !release.FolkPlaced ||
				release.Source == SceneReleaseSource.LiveBreakout && !release.LivePlaced;
			if (!next.Resolved || canStillPlace && charts.GetRecordRuntimeData(release.RecordId) != null)
				scene.Releases.Add(next);
		}
		return new(folk, electric, issues, youth, adult, outcomes.ToArray());
	}

	internal void ConsiderAllowanceOffer(RecordRuntimeData runtime, GameDate date) {
		if (!OwnsConvictionRecord(runtime) || runtime.currentPosition is not (> 0 and <= 100) ||
			runtime.baseRecord.primaryGenre != Genre.TeenPop) return;
		var record = runtime.baseRecord;
		if (!ConvictionMarket.Scene.TeenPopEntries.Add(record.recordId) || runtime.lastWeekPosition is > 0 and <= 100 ||
			!CanEarnConviction(AllowanceId, date)) return;
		OfferConviction(new(AllowanceId, "The Allowance Economy", ExecutiveVoice.Street, date, record.recordId, record.title),
			$"The Street offers The Allowance Economy. The Teen Pop single “{record.title}” entered the Hot 100 at No. {runtime.currentPosition}.");
	}

	internal SceneConvictionRelease ReadScenePlacing(SceneConvictionRelease release, TradeChartRow row,
		string region, string list, GameDate date) {
		if (!OwnsConvictionRecord(row.Record) || row.Rank <= 0 || row.Record.baseRecord.recordId != release.RecordId) return release;
		var record = row.Record.baseRecord;
		string placing = $"No. {row.Rank} in Regional Action for {list}";
		if (!release.FolkPlaced && release.FolkRoom != null && AcousticFolk(record.primaryGenre)) {
			if (CanEarnConviction(RealFolkId, date))
				OfferConviction(new(RealFolkId, "Real Folk Don’t Need an Amp", ExecutiveVoice.Ear, date, record.recordId, record.title),
					$"The Ear offers Real Folk Don’t Need an Amp. You heard this act at {release.FolkRoom}. “{record.title}” reached {placing}.");
			release = release with { FolkPlaced = true };
		}
		if (row.Rank > 10) return release;
		if (!release.Resolved) release = release with { Converted = true };
		if (!release.LivePlaced && release.Source == SceneReleaseSource.LiveBreakout && release.LiveRegion == region &&
			row.Record.regionalData.GetValueOrDefault(region)?.breakoutStage >= RegionalBreakoutStage.LocalTraction) {
			if (CanEarnConviction(RoomNeverLiesId, date))
				OfferConviction(new(RoomNeverLiesId, "The Room Never Lies", ExecutiveVoice.Street, date, record.recordId, record.title),
					$"The Street offers The Room Never Lies. You saw the crowd turn out at {release.LiveRoom}. “{record.title}” subsequently broke out at {placing}.");
			release = release with { LivePlaced = true };
		}
		return release;
	}

	internal static (ConvictionVerdict Verdict, string Evidence) ReadSceneConvictionVerdict(string id, IEnumerable<ConvictionMarketWeek> weeks,
		GameDate? adopted = null) {
		var samples = weeks.Where(w => w.Scene != null).Select(w => w.Scene).ToArray();
		if (id == RoomNeverLiesId) {
			var outcomes = samples.SelectMany(w => w.Outcomes ?? Array.Empty<SceneConvictionOutcome>())
				.Where(outcome => adopted == null || outcome.StreetDate >= adopted).ToArray();
			int live = outcomes.Count(r => r.Source == SceneReleaseSource.LiveBreakout), studio = outcomes.Count(r => r.Source == SceneReleaseSource.StudioLed);
			int liveHits = outcomes.Count(r => r.Source == SceneReleaseSource.LiveBreakout && r.Converted);
			int studioHits = outcomes.Count(r => r.Source == SceneReleaseSource.StudioLed && r.Converted);
			string evidence = $"{liveHits} of {live} singles backed by a scouted room breakout and {studioHits} of {studio} studio-led singles reached a regional Top 10 in their first eight settled weeks.";
			if (Math.Min(live, studio) < 3)
				return (ConvictionVerdict.Unproven, evidence + " Need three resolved singles in each group.");
			double gap = (double)liveHits / live - (double)studioHits / studio;
			return (gap >= .20 ? ConvictionVerdict.Vindicated : gap <= -.20 ? ConvictionVerdict.Contradicted : ConvictionVerdict.Unproven, evidence);
		}
		bool folk = id == RealFolkId;
		int favored = folk ? samples.Sum(w => w.FolkSlots) : samples.Sum(w => w.YouthSlots);
		int other = folk ? samples.Sum(w => w.ElectricSlots) : samples.Sum(w => w.AdultSlots);
		int issues = folk ? samples.Sum(w => w.RegionalIssues) : samples.Count(w => w.YouthSlots + w.AdultSlots > 0);
		string receipt = folk
			? $"Acoustic folk styles filled {favored} slots and electric rock styles filled {other} across {issues} Regional Action lists in markets the label worked."
			: $"Youth styles filled {favored} slots and album-oriented styles filled {other} across {issues} Hot 100 issues.";
		if (issues < 8 || favored + other < 40)
			return (ConvictionVerdict.Unproven, receipt + " Need eight lists and 40 classified slots.");
		double share = (double)favored / (favored + other);
		return (share >= .55 ? ConvictionVerdict.Vindicated : share <= .45 ? ConvictionVerdict.Contradicted : ConvictionVerdict.Unproven,
			receipt + $" The favored styles held {share:P0} of those slots.");
	}

	private (float Music, float Stage) LiveRoomConvictionNoise(SimulatedArtist artist, SceneRoomProfile room, ScoutingQuestion question) {
		float folkScale = 1, roomScale = 1;
		if (AcousticFolk(artist.primaryGenre) && FindConviction(RealFolkId) is { IsHeld: true } folk) {
			folkScale = folk.Verdict == ConvictionVerdict.Vindicated ? .625f : .75f;
			if (AcousticRoom(room) && question == ScoutingQuestion.Material) folkScale *= SceneFollowUpScale(folk.Verdict);
		}
		if (FindConviction(RoomNeverLiesId) is { IsHeld: true } live) {
			roomScale = live.Verdict == ConvictionVerdict.Vindicated ? .625f : .75f;
			if (question == ScoutingQuestion.Stage) roomScale *= SceneFollowUpScale(live.Verdict);
		}
		return (Math.Max(.55f, folkScale * roomScale), roomScale);
	}

	private static float SceneFollowUpScale(ConvictionVerdict verdict) => verdict switch {
		ConvictionVerdict.Vindicated => .90f, ConvictionVerdict.Unproven => .95f, _ => 1f
	};

	private float StudioDependentNoise(string artistId) =>
		FindConviction(RoomNeverLiesId) is { IsHeld: true } live && !HeardRoomSets(artistId).Any()
			? live.Verdict == ConvictionVerdict.Contradicted ? 1.375f : 1.25f : 1f;

	private float FolkPitchMultiplier(RolodexCallContext call) =>
		call.station?.format == StationFormat.Top40 && call.baseRecord?.primaryGenre is Genre.TeenPop or Genre.TraditionalPop or
			Genre.Bubblegum or Genre.BritishPop or Genre.SunshinePop or Genre.PopRock &&
		FindConviction(RealFolkId) is { IsHeld: true } card ? card.Verdict == ConvictionVerdict.Contradicted ? .70f : .80f : 1f;

	private int AllowanceApproachScore(SimulatedArtist artist, RegardRead regard) {
		if (FindConviction(AllowanceId) is not { IsHeld: true } card) return regard.Score;
		if (YouthGenre(artist.primaryGenre)) {
			int boost = card.Verdict == ConvictionVerdict.Vindicated ? 2 : 1;
			if (card.Verdict != ConvictionVerdict.Contradicted && HasRecentAllowanceContact(artist, regard)) boost++;
			return regard.Score + boost;
		}
		return AlbumMindset(artist.primaryGenre) ? regard.Score - (card.Verdict == ConvictionVerdict.Contradicted ? 2 : 1) : regard.Score;
	}

	private bool HasRecentAllowanceContact(SimulatedArtist artist, RegardRead regard) => YouthGenre(artist.primaryGenre) &&
		regard.Contacts.Any(contact => contact.Kind == RegardSourceKind.HeardThem && contact.Day >= SceneDay - RegardGraceDays);

	private string ConvictionSceneArgument(string id, string suggestion) {
		if (FindConviction(id) is not { IsHeld: true } card || card.Verdict == ConvictionVerdict.Contradicted) return null;
		return card.Verdict == ConvictionVerdict.Vindicated ? card.Verdicts.Last().Evidence + " " + suggestion : "Bluff. " + suggestion;
	}
}
