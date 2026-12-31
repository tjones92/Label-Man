using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json.Serialization.Metadata;
using Godot;

/// <summary>
/// The AI-world half of a save -- the "full-world save" work. Every mutable simulation collection outside
/// the player layer (artists, musicians, labels, the label lifecycle, competitor records, the charts, the
/// radio panel, the composition/publishing state) lands here, one subsystem per phase.
///
/// <para>Rehydration is <b>in place</b>: the managers are autoload singletons that persist across a scene
/// reload and never re-run <c>_Ready</c>, so a load clears and repopulates the live singletons rather than
/// regenerating a world. The one-time generation in <see cref="ChartManager"/>._Ready still runs at launch
/// and is simply overwritten by a load. This mirrors how the player layer already restores
/// (<see cref="PlayerDesk.RestoreState"/> mutates in place, no scene reload).</para>
///
/// <para>Ordinary saves target <b>reload-determinism</b>, reseeding the global RNG from
/// <c>(worldSeed, chartWeek)</c>. The explicit persisted-stature experiment additionally snapshots the managed
/// global stream and causal research runtime state in <see cref="ShadowContinuationSaveData"/> so its
/// serialized checkpoint can be compared against uninterrupted continuation. Hash-seeded streams reproduce
/// from the saved world seed alone.</para>
///
/// <para><b>Player/world boundary.</b> The world excludes everything the player layer already owns --
/// player-owned artists, the player's label, and (in <see cref="ChartManager.RestorePlayerRecords"/>) the
/// player's released records. Load order is world-first, player-on-top, so the player's roster and catalogue
/// re-link against the restored world.</para>
/// </summary>
public sealed class WorldSaveData {
	// Opt-in observation checkpoints retain causal runtime inputs as well as the shadow itself.
	// Ordinary saves keep the existing reload behavior and omit this section.
	public ShadowContinuationSaveData ShadowContinuation { get; set; }
	/// <summary>--city-reach: where each live single has been reached, in every save. Null when off and in older saves.</summary>
	public CityReachContinuationSaveData CityReach { get; set; }
	// --town-charts: the town lists and the player's best places. Null when off.
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public TownSalesSaveData TownSales { get; set; }
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public SongPurchaseSaturation.Snapshot SongPurchases { get; set; }
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public double? LpDemandScale { get; set; }
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public bool? LpDemandScaleStoresOnly { get; set; }
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public bool? LpDemandScaleKnown { get; set; }
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public int? RetailPurchasePolicy { get; set; }
	// --- Clock (Phase 0) ---
	public int ChartWeek { get; set; }
	public int Hour { get; set; }
	public int Minute { get; set; }
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public int RegionalSalesRngVersion { get; set; }
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public ulong RegionalSalesRngSeed { get; set; }
	// The Saturday the currently-displayed chart is dated to (frozen "for week ending" header). Stored as ints
	// because GameDate isn't a save DTO type; 0 = pre-fix save, recovered from the calendar on load.
	public int ChartWeekEndingYear { get; set; }
	public int ChartWeekEndingMonth { get; set; }
	public int ChartWeekEndingDay { get; set; }

	// --- Artists & musicians (Phase 1) ---
	// Whole SimulatedArtist objects (each carries its Musician members inline); musicianRegistry is rebuilt
	// from those members on load. Player-owned acts are excluded -- the player layer restores them.
	public List<SimulatedArtist> Artists { get; set; } = new();
	public List<string> UnsignedArtistIds { get; set; } = new();
	public int ArtistIdCounter { get; set; }
	public int MusicianIdCounter { get; set; }
	public int FallbackNameCounter { get; set; }
	public int FormationYear { get; set; }
	public int FormedThisWeek { get; set; }
	public int FormedYtd { get; set; }
	public int FormationYearPeakTarget { get; set; }
	public Dictionary<int, int> RecentRuntimeFormationCounts { get; set; } = new(); // Genre (as int) -> count
	public bool HasPopulationRng { get; set; }
	public ulong PopulationRngState { get; set; }
	public ulong PopulationRngSeed { get; set; }

	// --- Labels (Phase 1) ---
	// Every AI label from ChartManager.aiLabels (== LabelLifecycleManager.activeLabels), the player's own
	// label excluded. AILabel serializes whole via the field-only contract (WorldJsonContracts); the roster
	// is relinked by artist id.
	public List<WorldLabelSaveData> Labels { get; set; } = new();
	public List<string> DefunctLabelIds { get; set; } = new();
	public int LifecycleYear { get; set; }
	public int LifecycleMonth { get; set; }
	public bool LifecycleProcessingEnabled { get; set; } = true;
	public int DefunctThisYear { get; set; }
	public int FoundedThisYear { get; set; }

	// --- Records & charts (Phase 2) ---
	// Whole RecordRuntimeData objects for the AI world (player records stay in the player layer and re-enter
	// via ChartManager.RestorePlayerRecords). baseRecord (Record) and retired AlbumTracks serialize whole via
	// the field-only contract. Chart membership travels as record ids and is relinked against the rebuilt index;
	// player records re-join the displayed chart at the next weekly recompute.
	public List<RecordRuntimeData> Records { get; set; } = new();
	public List<string> CurrentChartIds { get; set; } = new();
	public List<string> CurrentAlbumChartIds { get; set; } = new();
	public Dictionary<string, int> BubblingUnderPositions { get; set; } = new();
	public Dictionary<string, int> AlbumBubblingUnderPositions { get; set; } = new();
	public Dictionary<string, float> PreviousChartPoints { get; set; } = new();
	public Dictionary<int, float> GenreMomentum { get; set; } = new();   // Genre (as int) -> momentum
	public Dictionary<string, int> CompUseCountByRecordId { get; set; } = new();
	public Dictionary<string, AlbumTrack> RetiredTrackArchive { get; set; } = new();
	public Dictionary<string, float> RegionalDemandScaleById { get; set; } = new();
	public Dictionary<string, float> RegionalSingleSellThrough { get; set; } = new();
	public int RecordIdCounter { get; set; }
	public bool CanonicalLiveIdentitiesApplied { get; set; }
	/// <summary>The world's stations were placed by StationTowns. False in older saves, which keep their towns on load.</summary>
	public bool HistoricalStationTowns { get; set; }

	// --- Competitor economy + roster caches (Phase 3) ---
	public CompetitorSaveData Competitor { get; set; }
	public RosterSaveData Roster { get; set; }

	// --- Composition / publishing (Phase 4) ---
	public CompositionSaveData Composition { get; set; }

	// Phase 4 (cont.): radio.

	// --- Band-member simulation (save v4) --- the person pool, the band-life world seed and the annual
	// pass bookkeeping. Relations, alumni, partners and member fields ride inside the artists themselves.
	// Absent in a v3 save: the pool starts empty and every person keeps today's defaults.
	public BandLifeSaveData BandLife { get; set; }
	// v5: separate seed/content contract; entities retain geographic identity inline, never duplicated.
	public SceneIdentitySaveData SceneIdentity { get; set; }
	public ScenePersistenceSaveData ScenePersistence { get; set; }
    public SceneRoomSaveData SceneRooms { get; set; }
    public SceneEcosystemSaveData SceneEcosystem { get; set; }
	// Remembered relationships and session work (ContactNetworkService). Absent in older saves: starts empty.
	public ContactNetworkSaveData ContactNetwork { get; set; }
	// Television bookings, airings and per-act media tallies (MediaAtmosphereService). Absent in older saves: starts empty.
	public MediaSaveData Media { get; set; }
	// Release Judgement Phase 1 shadow shortlists (AiRepertoireService, save v23). Null unless the shadow ran.
	public AiRepertoireSaveData AiRepertoire { get; set; }
	// --writer-song-stock books and writing clocks (WriterSongStock, save v38). Null unless the switch ran.
	public WriterSongStockSaveData WriterSongStock { get; set; }
}

/// <summary>Band-member simulation world state that does not live on an artist or a musician.</summary>
public sealed class BandLifeSaveData {
	public List<PooledPerson> Pool { get; set; } = new();
	public ulong? WorldSeed { get; set; }
	public int LastAnnualYear { get; set; }
	public int FormationDebt { get; set; }
	/// <summary>Band-life dissolutions not yet refilled by the formation servo.</summary>
	public int FormationCredit { get; set; }
	public Dictionary<int, int> DeparturesByYear { get; set; } = new();
	/// <summary>Phase 5: the population centres growth is written relative to.</summary>
	public float GrowthTechnicalCentre { get; set; }
	public float GrowthCreativityCentre { get; set; }
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public float GrowthStageCentre { get; set; }
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public float GrowthStudioCentre { get; set; }
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public float GrowthWriterCentre { get; set; }
}

/// <summary>The composition catalogue (CompositionCatalogService). Songs, writers, publishers, and the writer
/// ledger serialize whole; the by-genre/by-family pools and the controller-label index travel as song-id lists
/// (the pools share SongComposition objects with <see cref="Songs"/> and are not a pure function of it, so they
/// are relinked rather than rebuilt). The catalogue's own RNG state is preserved.</summary>
public sealed class CompositionSaveData {
	public ProfessionalWritingMarketState WritingMarket { get; set; }
	public int ShapeVariationVersion {get;set;}
	public ulong? ShapeVariationWorldSeed {get;set;}
	public int RepertoireSchemaVersion {get;set;}
	public bool UsePolarFitSelection { get; set; }
	public Dictionary<Genre, MarketTasteSnapshot> PolarTaste { get; set; } = new();
	public Dictionary<string, SongMasterMetadata> PolarMasters { get; set; } = new();
	public Dictionary<string, SongComposition> Songs { get; set; } = new();
	public Dictionary<int, List<string>> StandardsByGenre { get; set; } = new();       // Genre int -> songIds
	public Dictionary<int, List<string>> CatalogByGenre { get; set; } = new();
	public Dictionary<int, List<string>> ProfessionalByGenre { get; set; } = new();
	public Dictionary<int, List<string>> TraditionalByGenre { get; set; } = new();
	public Dictionary<int, List<string>> CoverableHitsByGenre { get; set; } = new();
	public Dictionary<int, List<string>> StandardsByFamily { get; set; } = new();       // GenreFamily int -> songIds
	public Dictionary<int, List<string>> TraditionalByFamily { get; set; } = new();
	public Dictionary<int, List<string>> CoverableHitsByFamily { get; set; } = new();
	public Dictionary<string, List<string>> SongsByControllerLabel { get; set; } = new();
	public List<ProfessionalSongwriter> ProfessionalWriters { get; set; } = new();
	public List<MusicPublisher> Publishers { get; set; } = new();
	public Dictionary<string, CompositionCatalogService.WriterCreditLedgerEntry> WriterLedger { get; set; } = new();
	// v4: per-stint (personId|artistId) credit ledger. Absent in older saves -> empty.
	public Dictionary<string, CompositionCatalogService.WriterCreditLedgerEntry> WriterStintLedger { get; set; } = new();
	public int SongCounter { get; set; }
	/// <summary>Phase 4c: staff writers have been paired into standing teams in this world.</summary>
	public bool ProTeamsBuilt { get; set; }
	public bool HasRng { get; set; }
	public ulong RngState { get; set; }
	public ulong RngSeed { get; set; }
	public ulong TitleRngState { get; set; }
	public ulong TitleRngSeed { get; set; }
}

/// <summary>Cross-week roster/scouting state (RosterManager) that gates re-signings and vacancy handling.
/// Weekly/daily telemetry and the label-buzz cache are transient (recomputed) and not saved. All keys are
/// artist/label ids, so nothing needs relinking.</summary>
public sealed class RosterSaveData {
	public List<string> UniquelyResignedArtistIds { get; set; } = new();
	public Dictionary<string, int> LastReSignWeekByArtistId { get; set; } = new();
	public Dictionary<string, int> ConsecutiveVacancyWeeksByLabelId { get; set; } = new();
	public Dictionary<string, int> ConsecutiveEmptyWeeksByLabelId { get; set; } = new();
	public Dictionary<string, int> ServiceDeficitAgeByLabelId { get; set; } = new();
}

/// <summary>The competitor economy (CompetitorManager). Album projects and independent distributors serialize
/// whole; their id-keyed indices and the record object refs inside a project are relinked on load. Transient
/// weekly telemetry (per-label revenue/lifecycle accumulators, reset each week) is intentionally not saved.</summary>
public sealed class CompetitorSaveData {
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public ReleaseProgrammeState ReleaseProgramme { get; set; }
	public List<AlbumProject> AlbumProjects { get; set; } = new();
	public List<AlbumProject> PendingAlbumProjects { get; set; } = new();
	public Dictionary<string, string> ProjectById { get; set; } = new();        // index key -> projectId
	public Dictionary<string, string> ProjectByRecordId { get; set; } = new();  // record key -> projectId
	public List<AnnualArtistProjectCount> AnnualAlbumProjectsByArtist { get; set; } = new();
	public Dictionary<string, List<string>> LabelActiveRecords { get; set; } = new();
	public Dictionary<string, List<CompetitorManager.LabelRecordHistoryEntry>> RetiredLabelRecordHistory { get; set; } = new();
	public List<IndependentDistributor> IndependentDistributors { get; set; } = new();
	public Dictionary<string, List<string>> IndependentDistributorsByRegion { get; set; } = new(); // region -> distributorIds
	public List<string> CreditedLabelTop40RecordIds { get; set; } = new();
	public List<string> CreditedLabelNumberOneRecordIds { get; set; } = new();
	public List<string> ChartedLabelIds { get; set; } = new();
	public List<string> ForcedConsolidationClients { get; set; } = new();
	public Dictionary<string, LabelFinancialHistory> LabelFinancials { get; set; } = new();
	public Dictionary<string, Dictionary<int, int>> AnnualGenreSupplyByLabel { get; set; } = new(); // labelId -> (Genre int -> count)
	public Dictionary<int, int> AnnualGenreSupplyGlobal { get; set; } = new();                      // Genre int -> count
	public int ConsolidationAbsorptionsThisDecade { get; set; }
	// Weekly/annual counters that gate the frozen settlement handshake, album-project drop scheduling, and the
	// annual genre-supply reset. Not restoring these desyncs on load: lastBookedSettlementId=0 rejects the next
	// settlement (crash), pipelineWeek=0 stalls in-flight drops, and genreSupplyYear=MinValue wipes the restored
	// annual supply dictionaries on the first post-load supply decision.
	public int LastBookedSettlementId { get; set; }
	public int PipelineWeek { get; set; }
	public int GenreSupplyYear { get; set; }
	// Mints every AI "gen_N"/"album_N" id. Not restoring it resets the counter to 0 on load, so newly-generated
	// AI records collide with restored ids and the next Save's record ToDictionary throws on the duplicate.
	public int GeneratedRecordCounter { get; set; }
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public RecordClubState RecordClubs { get; set; }
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public BudgetLpState BudgetLps { get; set; }
}

/// <summary>One entry of the (artistId, year) -> project-count map, flattened for JSON (tuple keys don't
/// serialize as dictionary keys).</summary>
public sealed class AnnualArtistProjectCount {
	public string ArtistId { get; set; }
	public int Year { get; set; }
	public int Count { get; set; }
}

/// <summary>One AI label: the whole <see cref="AILabel"/> (roster excluded by contract) plus its roster as
/// artist ids, re-linked against the artist registry on load so label.roster shares identity with it.</summary>
public sealed class WorldLabelSaveData {
	public AILabel Label { get; set; }
	public List<string> RosterArtistIds { get; set; } = new();

	public static WorldLabelSaveData From(AILabel label) => new() {
		Label = label,
		RosterArtistIds = (label.roster ?? new List<SimulatedArtist>())
			.Where(a => a != null && !string.IsNullOrEmpty(a.artistId)).Select(a => a.artistId).ToList()
	};
}

/// <summary>Marks a plain data class the world save writes by declared fields only, as it does Godot objects.
/// See <see cref="WorldJsonContracts.FieldsOnly"/>.</summary>
public interface IFieldsOnlySave { }

/// <summary>System.Text.Json contract tweaks for the world save.</summary>
public static class WorldJsonContracts {
	/// <summary>Restricts the world's whole-serialized entities to their declared fields, dropping every
	/// property. Applies to:
	/// <list type="bullet">
	/// <item>every Godot <see cref="GodotObject"/>-derived type (AILabel, ...) --
	/// dropping their computed properties (e.g. AILabel.distributionStrength, whose setter would corrupt
	/// ownedReach on load) and the inherited GodotObject/Resource members (NativeInstance, ResourcePath, ...)
	/// that are otherwise unserializable. Applying this to <i>all</i> GodotObject types means a new Resource
	/// added to the graph is handled automatically -- no enumeration to maintain;</item>
	/// <item>every <see cref="IFieldsOnlySave"/> type (Record, Album, AlbumTrack): former Resources made plain
	/// C# classes, which keep the same field-only shape (Record.PlugMasterId, AlbumTrack.HasStoredComponents
	/// stay out of the save);</item>
	/// <item><see cref="GameDate"/>, a struct whose computed properties build a System.DateTime (DayOfWeek,
	/// IsFriday, ...); a default (year 0) GameDate anywhere in the graph would otherwise throw
	/// "un-representable DateTime" on serialize. Fields-only serializes it as {year,month,day}.</item>
	/// </list>
	/// AILabel's roster field is additionally dropped -- it is relinked by id
	/// (<see cref="WorldLabelSaveData.RosterArtistIds"/>) to keep object identity with the artist registry.
	/// A future Resource that holds a <i>shared</i> object reference (like roster) would need the same id-relink
	/// treatment; the round-trip probe surfaces any field that fails to restore.</summary>
	public static void FieldsOnly(JsonTypeInfo typeInfo) {
		if (typeInfo.Kind != JsonTypeInfoKind.Object) return;
		bool fieldOnly = typeInfo.Type == typeof(GameDate) || typeof(GodotObject).IsAssignableFrom(typeInfo.Type) ||
			typeof(IFieldsOnlySave).IsAssignableFrom(typeInfo.Type);
		if (!fieldOnly) return;
		bool isLabel = typeInfo.Type == typeof(AILabel);
		for (int i = typeInfo.Properties.Count - 1; i >= 0; i--) {
			JsonPropertyInfo member = typeInfo.Properties[i];
			if (member.AttributeProvider is not FieldInfo field) { typeInfo.Properties.RemoveAt(i); continue; }
			if (isLabel && field.Name == "roster") typeInfo.Properties.RemoveAt(i);
		}
	}
}

/// <summary>Captures and rehydrates the AI world in place against the live autoload singletons.</summary>
public static class WorldStateService {
	/// <summary>Set by the audit runner while it writes a --checkpoint-world: the checkpoint carries the continuation
	/// section (session memory, label momentum, the station panel's runtime, research ledgers) so --continue-checkpoint
	/// picks the world up where it stopped. Ordinary saves leave it off and keep their reload behaviour.</summary>
	internal static bool CaptureContinuation;
	/// <summary>Every song title a loaded world holds, with the act it belongs to where one does: the catalogue, the
	/// writers' books, and what the acts have released. One song can appear in all three, under one song id.</summary>
	private static IEnumerable<(string songId, string artistKey, string title)> SongTitles(WorldSaveData world) {
		foreach (var (songId, title) in CompositionCatalogService.AllTitles()) yield return (songId, null, title);
		foreach (BookSong s in global::WriterSongStock.Songs.Values) yield return (s.SongId, s.ArtistId, s.Title);
		foreach (var runtime in world.Records ?? new()) {
			Record record = runtime?.baseRecord;
			if (record == null) continue;
			if (record.album == null) { yield return (record.songId, record.artistId, record.title); continue; }
			foreach (AlbumTrack track in record.album.nonSingleTracks ?? System.Array.Empty<AlbumTrack>())
				if (track != null) yield return (track.songId, record.artistId, track.title);
		}
	}

	/// <summary>Snapshots the live AI world into a serializable DTO. Null-safe if a subsystem isn't ready.</summary>
	public static WorldSaveData Capture() {
		GameDate ending = ChartManager.Instance?.ChartWeekEndingDate ?? default;
		var world = new WorldSaveData {
			SongPurchases = SongPurchaseSaturation.CaptureWorld(),
			LpDemandScale = LpDemandCalibration.SavedScale,
			LpDemandScaleStoresOnly = LpDemandCalibration.SavedStoresOnly,
			LpDemandScaleKnown = LpDemandCalibration.SavedKnownWeighted,
			RetailPurchasePolicy = RetailPurchaseEnvelope.SavedVersion,
			ChartWeek = ChartManager.Instance?.GetCurrentChartWeek() ?? 0,
			Hour = TimeManager.Instance?.CurrentHour ?? 0,
			Minute = TimeManager.Instance?.CurrentMinute ?? 0,
			RegionalSalesRngVersion = RegionalSalesRandom.Version,
			RegionalSalesRngSeed = RegionalSalesRandom.SavedSeed,
			ChartWeekEndingYear = ending.year,
			ChartWeekEndingMonth = ending.month,
			ChartWeekEndingDay = ending.day,
			CityReach = global::CityReach.CaptureContinuation(),
			TownSales = global::TownSales.Capture()
		};
		ArtistManager.Instance?.CaptureWorld(world);
		ChartManager.Instance?.CaptureLabels(world);
		LabelLifecycleManager.Instance?.CaptureLifecycle(world);
		ChartManager.Instance?.CaptureRecords(world);
		CompetitorManager.Instance?.CaptureEconomy(world);
		RosterManager.Instance?.CaptureCaches(world);
		CompositionCatalogService.CaptureWorld(world);
		BandLifeService.CaptureWorld(world);
		ContactNetworkService.CaptureWorld(world);
		MediaAtmosphereService.CaptureWorld(world);
		AiRepertoireService.CaptureWorld(world);
		global::WriterSongStock.CaptureWorld(world);
		LocalSceneIdentityService.CaptureWorld(world);
		LocalScenePersistenceService.CaptureWorld(world);
        LocalSceneRoomService.CaptureWorld(world);
        SceneEcosystemService.CaptureWorld(world);
		if (MediaAtmosphereService.PersistExperimentalStature || CaptureContinuation) {
			world.ShadowContinuation = new ShadowContinuationSaveData {
				GlobalRng = GameRandom.State,
				PlayerLabelIndex = ChartManager.Instance?.CapturePlayerLabelIndex(),
				PlayerRecordPositions = ChartManager.Instance?.CapturePlayerRecordPositions(),
				PlayerOperatingRosterTarget = PlayerDesk.Instance?.Label?.operatingRosterTarget,
				LabelGeneratorNames = LabelLifecycleManager.Instance?.CaptureGeneratorNames(),
				MasterPickupEvidence = AiMasterDeals.CapturePickupEvidence(),
				PendingLiveCrowds = MediaAtmosphereService.CapturePendingLiveCrowds(),
				Naming = NameGenerator.Instance?.CaptureContinuation(),
				Culture = CulturalMemoryService.CaptureContinuation(),
				Sessions = SessionEmploymentService.CaptureContinuation(),
				RoomBacking = LocalSceneRoomService.CaptureBackingContinuation(),
				Projects = CompetitorManager.Instance?.CaptureProjectContinuation(),
				TrackAliases = TrackContinuation.Capture(world),
				Economy = CompetitorManager.Instance?.CaptureEconomyContinuation(),
				Population = ArtistManager.Instance?.CapturePopulationContinuation(),
				OffChartMomentum = MajorOffChartSingles.CaptureMomentum(),
				RecordClubMomentum = RecordClubChannel.CaptureMomentum(),
				Radio = ChartManager.Instance?.CaptureShadowRadio(),
				Retail = LocalRetailExposure.CaptureContinuation(),
				Listening = LocalRadioConsumptionProbe.CaptureContinuation(world.Records),
				ActLpAudience = global::ActLpAudience.CaptureContinuation(),
				SurveyPanel = SurveyPanelPersistence.CaptureContinuation(),
				PromotionCapacity = global::PromotionCapacity.CaptureContinuation(),
				SingleOpportunity = SingleOpportunityLedger.CaptureContinuation()
			};
		}
		return world;
	}

	/// <summary>Rehydrates the live AI world from a snapshot, in place. A null world (a v1, player-only save)
	/// is a no-op -- the freshly generated world is left standing and the player layer restores over it.
	/// Order matters: artists first, then labels (whose rosters relink to those artists), then the lifecycle
	/// (whose active list is the very same object as the label list).</summary>
	public static void Apply(WorldSaveData world, GameDate date, ulong? worldSeed, bool deferSceneRelink = false) {
		if (world?.ShadowContinuation is { Version: not 1 })
			throw new System.InvalidOperationException("Unsupported experimental shadow continuation version.");
		LpDemandCalibration.RequireSaved(world?.LpDemandScale, world?.LpDemandScaleStoresOnly, world?.LpDemandScaleKnown);
		RetailPurchaseEnvelope.RequireSaved(world?.RetailPurchasePolicy);
		ProfessionalWritingMarket.RequireSaved(world?.Composition?.WritingMarket);
        SceneAttentionFeedback.Reset(); // derived prior-week cache must not survive a load/rollback
		SongPurchaseSaturation.RestoreWorld(world?.SongPurchases);
		// Always, so a load never keeps the reach of the game that was running. Older checkpoints carry it in the continuation.
		global::CityReach.RestoreContinuation(world?.CityReach ?? world?.ShadowContinuation?.CityReach);
		global::TownSales.Restore(world?.TownSales);
		if (world == null) {
			if (deferSceneRelink) {
                LocalScenePersistenceService.BeginRestore(null);
                LocalSceneRoomService.BeginRestore(null);
                SceneEcosystemService.BeginRestore(null);
                LocalSceneIdentityService.BeginRestore(null, worldSeed);
            }
			return;
		}
		// Validate scene versions before mutating managers. Real player loads defer migration until success.
		RegionalSalesRandom.Validate(world.RegionalSalesRngVersion);
		LocalScenePersistenceService.ValidateRestore(world.ScenePersistence);
        LocalSceneRoomService.ValidateRestore(world.SceneRooms);
        SceneEcosystemService.ValidateRestore(world.SceneEcosystem);
		LocalSceneIdentityService.BeginRestore(world.SceneIdentity, worldSeed);
		LocalScenePersistenceService.BeginRestore(world.ScenePersistence);
        LocalSceneRoomService.BeginRestore(world.SceneRooms, world.ShadowContinuation?.RoomBacking);
        SceneEcosystemService.BeginRestore(world.SceneEcosystem);

		TimeManager.Instance?.RestoreClock(date, world.Hour, world.Minute);
		// Weekly label decisions run before the next chart pass sets this derived region flag.
		if (world.ShadowContinuation != null) ChartManager.Instance?.RestoreShadowRegionalMode(world.ChartWeek, date.year);
		ArtistManager.Instance?.RehydrateWorld(world);
		TrackContinuation.Restore(world, world.ShadowContinuation?.TrackAliases);
		ChartManager.Instance?.RehydrateLabels(world);
		LabelLifecycleManager.Instance?.RehydrateLifecycle(world, ChartManager.Instance?.GetAllLabels());
		ChartManager.Instance?.RehydrateRecords(world);
		CompetitorManager.Instance?.RehydrateEconomy(world);
		RosterManager.Instance?.RehydrateCaches(world);
		CompositionCatalogService.RehydrateWorld(world);
		BandLifeService.RehydrateWorld(world, date.year);
		ContactNetworkService.RehydrateWorld(world);
		MediaAtmosphereService.RehydrateWorld(world);
		AiRepertoireService.RehydrateWorld(world);
		global::WriterSongStock.RehydrateWorld(world);
		NameGenerator.Instance?.RestoreSongTitles(SongTitles(world));
		ChartManager.Instance?.RestoreChartWeek(world.ChartWeek);
		// Restore the frozen "for week ending" date. A pre-fix save (year 0) never stored it, so recover the most
		// recent week-ending Saturday from the restored calendar date.
		GameDate ending = world.ChartWeekEndingYear > 0
			? new GameDate(world.ChartWeekEndingYear, world.ChartWeekEndingMonth, world.ChartWeekEndingDay)
			: date.AddDays(-((7 + (int)date.DayOfWeek - (int)System.DayOfWeek.Saturday) % 7));
		ChartManager.Instance?.RestoreChartWeekEndingDate(ending);
		StationTowns.Active = world.HistoricalStationTowns;
		ChartManager.Instance?.RebuildRadioForLoad();   // reporter panel is seed-reproducible; rebuild for the restored year

		// Reseed the global RNG deterministically so repeated loads of this save continue identically.
		GameRandom.Seed(DeriveRngSeed(worldSeed ?? 0UL, world.ChartWeek));
		if (!deferSceneRelink) LocalSceneIdentityService.CompleteRestore();
		RegionalSalesRandom.Restore(world.RegionalSalesRngVersion, world.RegionalSalesRngSeed, worldSeed);
		if (world.ShadowContinuation is { } continuation) {
			LabelLifecycleManager.Instance?.RestoreGeneratorNames(continuation.LabelGeneratorNames);
			CompetitorManager.Instance?.RestoreEconomyContinuation(continuation.Economy);
			ArtistManager.Instance?.RestorePopulationContinuation(continuation.Population);
			MajorOffChartSingles.RestoreMomentum(continuation.OffChartMomentum);
			RecordClubChannel.RestoreMomentum(continuation.RecordClubMomentum);
			AiMasterDeals.RestorePickupEvidence(continuation.MasterPickupEvidence);
			MediaAtmosphereService.RestorePendingLiveCrowds(continuation.PendingLiveCrowds);
			NameGenerator.Instance?.RestoreContinuation(continuation.Naming);
			CulturalMemoryService.RestoreContinuation(continuation.Culture);
			SessionEmploymentService.RestoreContinuation(continuation.Sessions);
			ChartManager.Instance?.RestoreShadowRadio(continuation.Radio);
			LocalRetailExposure.RestoreContinuation(continuation.Retail);
			LocalRadioConsumptionProbe.RestoreContinuation(continuation.Listening, world.Records);
			global::ActLpAudience.RestoreContinuation(continuation.ActLpAudience);
			SurveyPanelPersistence.RestoreContinuation(continuation.SurveyPanel, world.Records);
			global::PromotionCapacity.RestoreContinuation(continuation.PromotionCapacity);
			SingleOpportunityLedger.RestoreContinuation(continuation.SingleOpportunity);
			GameRandom.State = continuation.GlobalRng;
		}
	}

	/// <summary>SplitMix64-style mix of the world seed and the resumed week into a stable global RNG seed.</summary>
	private static ulong DeriveRngSeed(ulong worldSeed, int week) {
		unchecked {
			ulong h = worldSeed ^ 0x9E3779B97F4A7C15UL;
			h = (h ^ (ulong)(uint)week) * 0xBF58476D1CE4E5B9UL;
			h ^= h >> 31;
			h *= 0x94D049BB133111EBUL;
			h ^= h >> 31;
			return h;
		}
	}
}
