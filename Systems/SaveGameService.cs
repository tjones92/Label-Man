using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

/// <summary>
/// Reads and writes a save file. The format is a versioned envelope with a fully-serialized
/// <b>player layer</b> (the label, its cash and profile, the roster by id, the songbook, each act's
/// repertoire, the books, the log, the desk's working state, and the player's released records) plus a
/// <b>world layer</b> (<see cref="WorldSaveData"/>) that snapshots the surrounding AI simulation. The
/// world layer is filled in one subsystem at a time; whatever it does not yet cover is left to the
/// freshly generated world, which the player layer restores over.
///
/// Load order is world-first, player-on-top: <see cref="WorldStateService.Apply"/> rehydrates the AI
/// world in place (over the world generated at launch), then <see cref="PlayerDesk.RestoreState"/> puts
/// the player's label, roster, and catalogue back, re-linking against the saved world. A v1 (player-only)
/// save carries no world section and still loads -- the generated world stands and only the player layer
/// is restored.
/// </summary>
public static class SaveGameService {
	// v1: player layer only. v2: adds the full-world section (WorldSaveData). A v1 file loads under v3 with a
	// null World -- the freshly generated world is left standing and the player layer restores over it.
	// v3: adds composition-owned demo/plasticity state and durable master metadata/linkage.
	// v4: the band-member simulation -- person pool, per-stint writer ledger, band-life seed, and the new
	// member/act fields (relations, alumni, partners, axes, life state), which ride inside the artists. A v3
	// save loads with defaults: empty pool, no edges, axes generated on load from the stored technicalSkill.
	// v5: geographic identity with unknown/inferred origins, moves, and a separate assignment seed.
	// v6: persistent scene participation, bounded casts, and ID-based player discoveries.
    // v7: dated room bills, engagements, performance/work ledgers and notebook source IDs.
	// v8: contract-time geographic recruitment evidence; legacy contracts remain unannotated.
	// v9: programs/moves; v10: source demos; v11: scouting; v12: conversations;
	// v13: unsigned sessions, lineup reservations and paid samples.
	public const int CurrentVersion = 38; // v38: --writer-song-stock books and writing clocks (only worlds that ran it).
	// v37: finite professional writing supply and contracts.
	// Legacy-mode worlds still use exactly the v21 schema. Only experimental RNG
	// worlds need v22, so older executables cannot silently change their dice on load.
	// Only a world carrying the observe-only release-judgement shadow needs v23.
	// Keep v24 while tagged history survives, including after the experimental switch is turned off.
	public static int WritingVersion => WriterSongStock.Enabled || WriterSongStock.HasState ? 38 : ProfessionalWritingMarket.Enabled || ProfessionalWritingMarket.State != null ? 37 : RetailPurchaseEnvelope.Enabled ? 36 : LpDemandCalibration.Enabled ? 35 : LpChannelExperiment.BuyerAccess ? 34 : LpChannelExperiment.Enabled ? 33 : BudgetLpChannel.Enabled || BudgetLpChannel.State != null ? 32 : LabelReleaseProgramme.ProjectJudgementEnabled || AiRepertoireService.HasPreparedState || CompetitorManager.Instance?.HasProjectJudgementState == true ? 31 : LabelReleaseProgramme.LpAssemblyEnabled || CompetitorManager.Instance?.HasLpAssemblyState == true ? 30 : LabelReleaseProgramme.MaterialSearchEnabled || CompetitorManager.Instance?.HasMaterialSearchState == true ? 29 : LabelReleaseProgramme.HasState ? 28 : RecordCampaignSpend.HasState ? 27 : PromoSynergyFeedback.HasState ? 26 : ReleaseAllInEconomics.HasState ? 25 : CareerBandedFormatMemory.HasState ? 24 : AiRepertoireService.HasState ? 23 : RegionalSalesRandom.Version == 0 ? 21 : 22;
	private const string SaveDir = "user://saves";

	private static readonly JsonSerializerOptions JsonOptions = new() {
		WriteIndented = true,
		// The roster is persisted as whole SimulatedArtist objects, which expose their state as public
		// FIELDS (not properties), so field serialization must be on. The save DTOs use properties and are
		// unaffected. IncludeFields also picks up SimulatedArtist's nested Musician / evolution graph.
		IncludeFields = true,
		DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
		// The full-world save serializes AILabel (a Godot Resource) whole; this contract restricts it to its
		// own declared fields, dropping computed properties and inherited GodotObject/Resource members. Only
		// AILabel is affected -- every other type keeps the default contract.
		TypeInfoResolver = new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver {
			Modifiers = { WorldJsonContracts.FieldsOnly }
		}
	};

	/// <summary>The exact serializer options the save uses (including the AILabel field-only contract). Exposed
	/// for the save round-trip probe so it serializes a <see cref="WorldSaveData"/> the same way the save does.</summary>
	public static JsonSerializerOptions TestJsonOptions => JsonOptions;

	private static string PathFor(string slot) => $"{SaveDir}/{Sanitize(slot)}.json";
	// A tiny uncompressed sidecar so the load menu doesn't have to decompress a multi-hundred-MB body just to
	// read the label name and date. Written next to the (gzipped) body; the body stays the source of truth.
	private static string MetaPathFor(string slot) => $"{SaveDir}/{Sanitize(slot)}.meta";

	// The body is gzip-compressed JSON (a full-world save is ~350 MB at two in-game years, >1 GB a decade, and
	// compresses ~15-20x). Reads are magic-byte aware, so a pre-compression plain-JSON save still loads.
	private static bool LooksGzipped(byte[] data) => data != null && data.Length >= 2 && data[0] == 0x1f && data[1] == 0x8b;

	private static byte[] ReadAllBytes(string path) {
		using Godot.FileAccess file = Godot.FileAccess.Open(path, Godot.FileAccess.ModeFlags.Read);
		return file?.GetBuffer((long)file.GetLength());
	}

	/// <summary>The lightweight sidecar record the load menu reads per save.</summary>
	private sealed class SaveMeta {
		public int Version { get; set; }
		public string SavedAtUtc { get; set; }
		public int Year { get; set; }
		public int Month { get; set; }
		public int Day { get; set; }
		public string LabelName { get; set; }
		// The label's chosen brand; null crest = none chosen (or a sidecar from before the brand kit), so the list derives one from the name.
		public int? BrandCrest { get; set; }
		public int BrandPalette { get; set; }
		public int BrandLettering { get; set; }
		public string BrandMonogram { get; set; }
	}

	private static void WriteMeta(string slot, SaveEnvelope envelope) {
		var label = envelope.Player?.Label;
		WriteMetaFile(slot, new SaveMeta {
			Version = envelope.Version, SavedAtUtc = envelope.SavedAtUtc,
			Year = envelope.Year, Month = envelope.Month, Day = envelope.Day,
			LabelName = label?.labelName ?? slot,
			BrandCrest = label?.BrandCrest, BrandPalette = label?.BrandPalette ?? 0,
			BrandLettering = label?.BrandLettering ?? 0, BrandMonogram = label?.BrandMonogram
		});
	}

	private static void WriteMetaFile(string slot, SaveMeta meta) {
		try {
			using Godot.FileAccess file = Godot.FileAccess.Open(MetaPathFor(slot), Godot.FileAccess.ModeFlags.Write);
			file?.StoreString(JsonSerializer.Serialize(meta));
		} catch { /* the meta sidecar is an optimization; ListSaves falls back to the body header */ }
	}

	/// <summary>The crest a save's label wears in the load list: the one the player chose, else the one its name hashes to
	/// (the same fallback <see cref="LabelBrand.For"/> gives a player label with no stored brand).</summary>
	private static LabelBrand BrandFrom(SaveMeta meta, string labelName) =>
		meta.BrandCrest.HasValue
			? new LabelBrand { Crest = (CrestShape)meta.BrandCrest.Value, PaletteIndex = meta.BrandPalette, Lettering = (LetteringStyle)meta.BrandLettering, Monogram = meta.BrandMonogram ?? "" }
			: LabelBrand.Derive(labelName);

	public static bool IsValidSlotName(string slot, out string reason) {
		string name = slot?.Trim() ?? string.Empty;
		if (name.Length == 0) { reason = "Enter a name for this save."; return false; }
		if (name.Length > 48) { reason = "Save names can be up to 48 characters."; return false; }
		if (name.EndsWith('.') || name.EndsWith(' ')) { reason = "A save name cannot end with a period or space."; return false; }
		if (name.Any(c => !(char.IsLetterOrDigit(c) || c is ' ' or '-' or '_' or '.' or '\'' or '(' or ')'))) {
			reason = "Use letters, numbers, spaces, periods, apostrophes, parentheses, hyphens, or underscores.";
			return false;
		}
		reason = string.Empty;
		return true;
	}

	private static string Sanitize(string slot) =>
		string.IsNullOrWhiteSpace(slot) ? "quicksave"
			: new string(slot.Trim().Where(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '_' or '.' or '\'' or '(' or ')').ToArray());

	public static bool HasSave(string slot = "quicksave") => Godot.FileAccess.FileExists(PathFor(slot));

	/// <summary>The slot the player last saved to or loaded from this session, or null. The load menu pins it to the
	/// top; a rolling autosave never moves it, so a dawn write cannot steal the player's own slot.</summary>
	public static string CurrentSlot { get; private set; }

	public static bool IsAutosaveSlot(string slot) => AutosaveSlots.Contains(slot, StringComparer.Ordinal);

	/// <summary>The most recently written save of any kind (manual or autosave), for the boot "Continue" button.</summary>
	public static SaveInfo? NewestSave() {
		List<SaveInfo> saves = ListSaves();
		return saves.Count == 0 ? null : saves[0];
	}

	/// <summary>A save on disk, for the load menu. Read from each file's lightweight header only.</summary>
	public readonly record struct SaveInfo(string Slot, string LabelName, GameDate InGameDate, DateTime SavedAtUtc, LabelBrand Brand = null);

	/// <summary>Every save on disk, newest first. Corrupt or unreadable files are skipped, not thrown.</summary>
	public static List<SaveInfo> ListSaves() {
		var result = new List<SaveInfo>();
		using DirAccess dir = DirAccess.Open(SaveDir);
		if (dir == null) return result;
		foreach (string file in dir.GetFiles()) {
			if (!file.EndsWith(".json")) continue;
			string slot = file.Substring(0, file.Length - ".json".Length);
			try {
				// A sidecar from before the brand kit has no brand, so its crest is the name-derived one until that slot is next saved;
				// reading every old body just to draw a crest would cost seconds per large save.
				SaveMeta meta = ReadMeta(slot) ?? HeaderOf(slot);
				if (meta == null) continue;
				DateTime.TryParse(meta.SavedAtUtc, null, System.Globalization.DateTimeStyles.RoundtripKind, out DateTime savedAt);
				string name = meta.LabelName ?? slot;
				result.Add(new SaveInfo(slot, name, new GameDate(meta.Year, meta.Month, meta.Day), savedAt, BrandFrom(meta, name)));
			} catch { /* skip a save we can't read */ }
		}
		result.Sort((a, b) => b.SavedAtUtc.CompareTo(a.SavedAtUtc));
		return result;
	}

	/// <summary>Deletes a save file (and its meta sidecar). Returns false if there was nothing there.</summary>
	public static bool Delete(string slot) {
		string path = PathFor(slot);
		if (!Godot.FileAccess.FileExists(path)) return false;
		bool ok = DirAccess.RemoveAbsolute(path) == Error.Ok;
		if (Godot.FileAccess.FileExists(MetaPathFor(slot))) DirAccess.RemoveAbsolute(MetaPathFor(slot));
		return ok;
	}

	/// <summary>Reads the sidecar meta for a slot, or null if it isn't there.</summary>
	private static SaveMeta ReadMeta(string slot) {
		if (!Godot.FileAccess.FileExists(MetaPathFor(slot))) return null;
		try {
			using Godot.FileAccess file = Godot.FileAccess.Open(MetaPathFor(slot), Godot.FileAccess.ModeFlags.Read);
			return file == null ? null : JsonSerializer.Deserialize<SaveMeta>(file.GetAsText());
		} catch { return null; }
	}

	private static readonly Dictionary<string, (ulong Written, SaveMeta Meta)> bodyHeaders = new();

	/// <summary><see cref="ReadHeaderFromBody"/>, once for each time the file was written: it reads the whole save.</summary>
	private static SaveMeta HeaderOf(string slot) {
		ulong written = Godot.FileAccess.GetModifiedTime(PathFor(slot));
		if (bodyHeaders.TryGetValue(slot, out var known) && known.Written == written) return known.Meta;
		var meta = ReadHeaderFromBody(slot);
		bodyHeaders[slot] = (written, meta);
		return meta;
	}

	/// <summary>Fallback for a save with no sidecar: decompress the body and parse just the header fields.</summary>
	private static SaveMeta ReadHeaderFromBody(string slot) {
		byte[] bytes = ReadAllBytes(PathFor(slot));
		if (bytes == null) return null;
		string json = LooksGzipped(bytes)
			? DecompressToString(bytes)
			: System.Text.Encoding.UTF8.GetString(bytes);
		SaveHeader header = JsonSerializer.Deserialize<SaveHeader>(json, JsonOptions);
		if (header == null) return null;
		return new SaveMeta {
			Version = header.Version, SavedAtUtc = header.SavedAtUtc,
			Year = header.Year, Month = header.Month, Day = header.Day,
			LabelName = header.Player?.Label?.labelName ?? slot,
			BrandCrest = header.Player?.Label?.BrandCrest, BrandPalette = header.Player?.Label?.BrandPalette ?? 0,
			BrandLettering = header.Player?.Label?.BrandLettering ?? 0, BrandMonogram = header.Player?.Label?.BrandMonogram
		};
	}

	private static string DecompressToString(byte[] data) {
		using var input = new System.IO.MemoryStream(data);
		using var gzip = new System.IO.Compression.GZipStream(input, System.IO.Compression.CompressionMode.Decompress);
		using var output = new System.IO.MemoryStream();
		gzip.CopyTo(output);
		return System.Text.Encoding.UTF8.GetString(output.ToArray());
	}

	/// <summary>Just the top-level fields needed to describe a save, so the load menu doesn't build the whole
	/// player graph per file. Unmapped sections (songs, masters, roster, records) are parsed past, not built.</summary>
	private sealed class SaveHeader {
		public int Version { get; set; }
		public string SavedAtUtc { get; set; }
		public int Year { get; set; }
		public int Month { get; set; }
		public int Day { get; set; }
		public HeaderPlayer Player { get; set; }
		public sealed class HeaderPlayer { public HeaderLabel Label { get; set; } }
		public sealed class HeaderLabel {
			public string labelName { get; set; }
			public int? BrandCrest { get; set; }
			public int BrandPalette { get; set; }
			public int BrandLettering { get; set; }
			public string BrandMonogram { get; set; }
		}
	}

	/// <summary>Snapshots the player layer and the clock into a save file. Returns false with a reason.</summary>
	public static bool Save(string slot, out string message) {
		if (PlayerDesk.Instance?.HasLabel != true) { message = "No label to save yet."; return false; }
		if (!IsValidSlotName(slot, out message)) return false;
		slot = slot.Trim();

		var envelope = new SaveEnvelope {
			Version = WritingVersion,
			SavedAtUtc = DateTime.UtcNow.ToString("o"),
			WorldSeed = SimulationSeedBootstrap.RequestedSeed,
			Player = PlayerDesk.Instance.CaptureState(),
			World = WorldStateService.Capture()
		};
		GameDate now = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
		envelope.Year = now.year; envelope.Month = now.month; envelope.Day = now.day;

		try {
			DirAccess.MakeDirRecursiveAbsolute(SaveDir);
			// Stream the envelope straight through gzip into a buffer -- never materializing the whole (huge)
			// JSON string in memory -- then store the compressed bytes.
			byte[] payload;
			using (var buffer = new System.IO.MemoryStream()) {
				using (var gzip = new System.IO.Compression.GZipStream(buffer, System.IO.Compression.CompressionLevel.Optimal, leaveOpen: true))
					JsonSerializer.Serialize(gzip, envelope, JsonOptions);
				payload = buffer.ToArray();
			}
			using (Godot.FileAccess file = Godot.FileAccess.Open(PathFor(slot), Godot.FileAccess.ModeFlags.Write)) {
				if (file == null) { message = $"Couldn't open the save file ({Godot.FileAccess.GetOpenError()})."; return false; }
				file.StoreBuffer(payload);
			}
			WriteMeta(slot, envelope);
		} catch (Exception error) {
			message = $"Save failed: {error.Message}";
			GD.PushError($"[SaveGame] {error}");
			return false;
		}
		if (!IsAutosaveSlot(slot)) CurrentSlot = slot;
		message = $"Saved to {slot}.";
		GD.Print($"[SaveGame] wrote {PathFor(slot)}");
		return true;
	}

	/// <summary>The rolling autosave slots. Three, so a bad dawn can be walked back a few mornings.</summary>
	public static readonly string[] AutosaveSlots = { "Autosave 1", "Autosave 2", "Autosave 3" };

	/// <summary>Writes the oldest of the three autosave slots (an empty one first). The slot picked is returned
	/// so the caller can report it; the write itself is an ordinary <see cref="Save"/>.</summary>
	public static bool Autosave(out string slot, out string message) {
		slot = AutosaveSlots
			.OrderBy(name => HasSave(name) ? (long)Godot.FileAccess.GetModifiedTime(PathFor(name)) : 0L)
			.First();
		return Save(slot, out message);
	}

	/// <summary>Restores the player layer from a save file. Returns false with a reason.</summary>
	public static bool Load(string slot, out string message) {
		if (!HasSave(slot)) { message = "No save in that slot."; return false; }

		SaveEnvelope envelope;
		try {
			byte[] bytes = ReadAllBytes(PathFor(slot));
			if (bytes == null) { message = $"Couldn't open the save file ({Godot.FileAccess.GetOpenError()})."; return false; }
			if (LooksGzipped(bytes)) {
				using var input = new System.IO.MemoryStream(bytes);
				using var gzip = new System.IO.Compression.GZipStream(input, System.IO.Compression.CompressionMode.Decompress);
				envelope = JsonSerializer.Deserialize<SaveEnvelope>(gzip, JsonOptions);
			} else {
				envelope = JsonSerializer.Deserialize<SaveEnvelope>(bytes, JsonOptions);   // pre-compression plain JSON
			}
		} catch (Exception error) {
			message = $"Load failed: {error.Message}";
			GD.PushError($"[SaveGame] {error}");
			return false;
		}
		if (envelope == null) { message = "That save is unreadable."; return false; }
		if (envelope.Version > CurrentVersion) { message = "That save is from a newer version."; return false; }
		if (PlayerDesk.Instance == null) { message = "The desk isn't ready."; return false; }

		// The world rehydrates first (in place, over the generated world), then the player layer restores on
		// top of it -- so roster acts and the player's released records re-link against the saved world, not a
		// fresh one. A v1 save has a null World and this is a no-op.
		GameDate savedDate = new GameDate(envelope.Year, envelope.Month, envelope.Day);
		bool restored;
		try {
			OpeningChartSaveRepair.Apply(envelope.World);
			WorldStateService.Apply(envelope.World, savedDate, envelope.WorldSeed, deferSceneRelink: true);
			restored = PlayerDesk.Instance.RestoreState(envelope.Player, out message);
			if (restored) {
				if (envelope.World?.ShadowContinuation?.PlayerOperatingRosterTarget is int target)
					PlayerDesk.Instance.Label.operatingRosterTarget = target;
				ChartManager.Instance?.RestorePlayerLabelIndex(PlayerDesk.Instance.Label, envelope.World?.ShadowContinuation?.PlayerLabelIndex);
				ChartManager.Instance?.RestorePlayerRecordPositions(envelope.World?.ShadowContinuation?.PlayerRecordPositions);
				LocalSceneIdentityService.CompleteRestore(); CurrentSlot = slot;
			}
			else LocalSceneIdentityService.CancelRestore();
		} catch (Exception error) {
			LocalSceneIdentityService.CancelRestore();
			message = $"Load failed: {error.Message}";
			return false;
		}
		return restored;
	}
}

// ============================================================================
// SAVE DATA -- plain serializable snapshots of the player layer.
// ============================================================================

/// <summary>The top-level save file. The reserved world section is Phase 4 (full-world save).</summary>
public sealed class SaveEnvelope {
	public int Version { get; set; } = SaveGameService.WritingVersion;
	public string SavedAtUtc { get; set; }
	public ulong? WorldSeed { get; set; }
	public int Year { get; set; }
	public int Month { get; set; }
	public int Day { get; set; }
	public PlayerSaveData Player { get; set; }
	public WorldSaveData World { get; set; }   // The full mutable simulation (v2+). Null in a v1 save.
}

public sealed class PlayerSaveData {
    public List<PencilledErrand> PencilledErrands { get; set; }
    public RenewalDiscussionSaveData RenewalDiscussion { get; set; }
    public List<ContractCommitment> ContractCommitments { get; set; }
    /// <summary>Optional: rival offers on acts the player pursued (PlayerDesk.RivalOffers). Older saves hold none.</summary>
    public List<RivalOffer> RivalOffers { get; set; }
    /// <summary>Optional: rival courtships (inquiry, meeting, offer) and what the player heard of them (PlayerDesk.RivalCourtship).</summary>
    public List<RivalCourtship> RivalCourtships { get; set; }
    /// <summary>Signed acts the desk is keeping an eye on, and acts that called when their label let them go (signing step 6). Null in older saves.</summary>
    public List<SignedWatch> SignedWatches { get; set; }
    /// <summary>Optional (early-game F1): room table rights and each room's record memory. Older saves hold none.</summary>
    public List<RoomTableSaveData> RoomTables { get; set; }
    /// <summary>Optional: the early-game backer agreement, its ledger, an open offer or a standing refusal. Older saves hold none.</summary>
    public BackerSaveData Backer { get; set; }
    /// <summary>Inner-life Phase 1: the New Year's Eve lien. Null in older saves.</summary>
    public LienSaveData Lien { get; set; }
    /// <summary>Owed minutes and the waking state. Absent in older saves.</summary>
    public LabelManFatigueSaveData Fatigue { get; set; }
    public ConvictionDrawerSaveData ConvictionDrawer { get; set; }
    /// <summary>Optional: world events seen/answered, active situations, deferred skip stops, trigger history, and E1 state. Null in older saves.</summary>
    public WorldEventsSaveData WorldEvents { get; set; }
    /// <summary>Optional: paid demo bookings (held deposits, outcomes) and standing refusals. Older saves hold none.</summary>
    public DemoSaveData Demos { get; set; }
    /// <summary>Optional: master-deal offers, signed deals and their ledgers, passes, posted tapes and calls. Older saves hold none.</summary>
    public MasterDealsSaveData MasterDeals { get; set; }
    /// <summary>Optional: song placement offers, signed placements and their ledgers, passes, posted tapes and calls. Older saves hold none.</summary>
    public SongPlacementsSaveData SongPlacements { get; set; }
    /// <summary>Optional: the publishing books (radio performances logged and paid, writer's half of the mechanical). Older saves hold none.</summary>
    public PublishingRoyaltyBooks Publishing { get; set; }
    /// <summary>Optional: acts that left the player's roster and how (PlayerDesk.Reputation). Older saves hold none.</summary>
    public List<RosterDeparture> RosterDepartures { get; set; }
    public List<StudioVisit> StudioVisits { get; set; }
    /// <summary>Optional (v20): a band driven up to a studio town ahead of its date. Older saves hold none.</summary>
    public StudioTrip StudioTrip { get; set; }
    // v21: specialist rooms' standing crews, and other labels' hits attributed to rooms.
    public List<StudioHouseCrew> StudioHouseCrews { get; set; }
    public List<StudioMarketHit> StudioMarketHits { get; set; }
    public List<string> GeneratedProspectIds { get; set; }
    public List<SceneDiscovery> SceneDiscoveries { get; set; }
    public SceneInformationKnowledge SceneInformation { get; set; }
    public ScoutingKnowledgeSaveData ScoutingKnowledge { get; set; }
	public LabelSaveData Label { get; set; }
	// The roster acts themselves, serialized whole -- so a relaunch (or a runtime-signed act the fresh world
	// never generated) brings the real artists back, not just their ids. Field serialization is on for these.
	public List<SimulatedArtist> RosterArtists { get; set; } = new();
	public List<SongSaveData> Songs { get; set; } = new();
	public Dictionary<string, List<RepertoireSaveData>> Repertoire { get; set; } = new();
	// v4: the Band Room -- open visits, member trust in the label, road bookings, promises and cut-ins.
	public BandRoomSaveData BandRoom { get; set; }
	public List<CoverRehearsalSaveData> Rehearsals { get; set; } = new();  // covers in progress, not yet in a set
	public PendingSessionSaveData Session { get; set; }  // booked/paid takes awaiting print; absent in old saves
	public List<PolarObservation> PolarObservations { get; set; } // absent in older saves
	public List<string> ShippedBSideRecordIds { get; set; } = new();       // B-side masters that shipped on a single's flip
	// Dealer-margin-and-flip directive §3.2/§3.5.4: records that already resolved a flip event (split
	// action or a reversal), plus the week-boundary cursor gating CheckWeeklyFlip the same way
	// LastCallGenWeek gates CheckWeeklyInboundCalls.
	public List<string> FlipResolvedRecordIds { get; set; } = new();
	// "recordId|regionId" (and "recordId|NATIONAL") for every breakout the office has already been told
	// about -- see PlayerDesk.CheckWeeklyBreakoutNotices. Persisted so a reload doesn't re-announce news
	// the player has already read.
	public List<string> BreakoutNoticesShown { get; set; } = new();
	public int LastFlipCheckWeek { get; set; } = -1;
	// Dealer-margin-and-flip directive §4, R1: the week-boundary cursor gating CheckWeeklyReturns, same
	// pattern as LastFlipCheckWeek above. Individual lots' ReturnRequested flag rides on their own
	// ConsignmentLotSaveData row (see PlayerStopSaveData.OnHand), not here.
	public int LastReturnCheckWeek { get; set; } = -1;
	// Dealer-margin-and-flip directive §4, R2: live returnable carton sales.
	public List<OneStopCartonSaleSaveData> OneStopCartonSales { get; set; } = new();
	public List<string> Log { get; set; } = new();
	public string MorningDigest { get; set; }
	public int UnreadLogCount { get; set; }
	public List<ProspectNotebookSaveData> Notebook { get; set; } = new();
	public Dictionary<string, int> AcetateCopies { get; set; } = new();
	// The label's signing order (artistId -> 1, 2, 3...) behind its catalogue numbers, LR-001 onward.
	public Dictionary<string, int> CatalogNumbers { get; set; } = new();
	public List<WeekBookSaveData> Books { get; set; } = new();

	// Player-layer completion: the whole working state of the desk.
	public List<MasterSaveData> Masters { get; set; } = new();          // finished masters on the shelf / assembled / scheduled
	public List<PlannedReleaseSaveData> Planned { get; set; } = new();   // assembled singles, dated or not
	public List<PressStockSaveData> Inventory { get; set; } = new();     // pressed 45s on hand at the office
	public List<PressOrderSaveData> PressOrders { get; set; } = new();   // runs still at the plant
	// Pre-stop-layer fields. No longer written (see StopState below) -- kept only so a save from before
	// the named-stop layer can still be read and migrated on load (PlayerDesk.RestoreState).
	public List<ConsignmentLotSaveData> Consignment { get; set; } = new(); // stock left in towns' shops
	public Dictionary<string, float> ConsignmentOwed { get; set; } = new(); // money towns are holding for you
	// Named accounts (shops, jukebox operators): the mutable state each stop has earned. Identity
	// (name/city/kind) regenerates deterministically from the world seed every session and is never
	// saved -- only stops with any relationship, balance, or stock get a row (see PlayerDesk.EnsureStops).
	public List<PlayerStopSaveData> StopState { get; set; } = new();
	// Directive §4: open "they called me" demand signals, plus the week-boundary cursor that gates
	// generating a fresh batch (PlayerDesk.CheckWeeklyInboundCalls) so a same-week reload can't spawn
	// the week's calls twice.
	public List<InboundCallSaveData> InboundCalls { get; set; } = new();
	public int LastCallGenWeek { get; set; } = -1;
	// The phone rings once (PlayerDesk.Phone): calls on their way, known accounts' misses not yet mentioned, and the tally.
	public List<PendingRingSaveData> PendingRings { get; set; } = new();
	public List<MissedRingSaveData> MissedRings { get; set; } = new();
	public List<BookerOfferSaveData> BookerOffers { get; set; } = new();
	public List<DoorNoteSaveData> DoorNotes { get; set; } = new();
	public List<CallKeySaveData> CallKeys { get; set; } = new();
	public int RingsAnswered { get; set; }
	public int RingsMissed { get; set; }
	public SecretarySaveData Secretary { get; set; }
	public List<DecisionCallSaveData> DecisionCalls { get; set; } = new();
	public List<IndustryCallJob> IndustryJobs { get; set; } = new();
	public Dictionary<string, int> WeeklyTrunkUnits { get; set; } = new();  // trunk units to fold into the chart at week end
	// This chart-week's trunk business so far, folded into the settlement write-up at week end (mid-week save safe).
	public long WeeklyTrunkUnitsSold { get; set; }
	public float WeeklyTrunkGross { get; set; }
	public float WeeklyTrunkRoyalty { get; set; }
	public float WeeklyTrunkHeld { get; set; }
	public List<string> WorkedCities { get; set; } = new();
	public string CurrentCityId { get; set; }
	public string TownStopId { get; set; }
	public int Counter { get; set; }
	public int MonthsInTheRed { get; set; }

	// Increment 2: the player's own released records, with their chart + regional state.
	public List<RuntimeRecordSaveData> ReleasedRecords { get; set; } = new();

	// Phase 1 Rolodex branch: player character. ArchetypeOrdinal is cast int so it survives JSON without
	// an enum converter; ExecutiveInstincts being null flags a pre-feature save (see RestoreState).
	public int ArchetypeOrdinal      { get; set; }
	public ExecutiveInstinctProfile ExecutiveInstincts { get; set; }
	// Inner-life §4.3: unspent December points and every instinct change. Absent in older saves.
	public int InstinctPoints { get; set; }
	public List<InstinctChangeSaveData> InstinctLedger { get; set; }
	public InstinctFeatSaveData InstinctFeats { get; set; }
	public Dictionary<string, ReleaseRenownCredit> RenownCredits { get; set; }
	// Onboarding T3: the first-week card. Absent in older saves.
	public FirstWeekSaveData FirstWeek { get; set; }
	public int AshtrayDay { get; set; }
	public int AshtrayBatches { get; set; }

	// Phase 2 Rolodex branch: contacts discovered through play.
	public int PhoneMinutesAccum     { get; set; }
	public List<RolodexEntrySaveData> Rolodex { get; set; } = new();
	// Live station advocacy: the record-specific, expiring commitments won on calls. Not derivable from
	// anything else on the save, so it has to be snapshotted or a load silently cancels every promise.
	public List<StationAdvocacySaveData> Advocacy { get; set; } = new();
	// Cultivated rapport and the player's own records' rotation slots. The panel is rebuilt from seed
	// on load, so without this every relationship the Rolodex earned resets to zero.
	public List<StationPlayerStateSaveData> StationState { get; set; } = new();
	// Promo mechanic directive §3.2: who's actually been sent a copy of what. Player-only; not
	// derivable from anything else on the save.
	public List<RecordServicingSaveData> Servicing { get; set; } = new();
	// Promo mechanic directive §6.1: who's been sent to the trade review desk and what came back.
	public List<TradeSubmissionSaveData> TradeSubmissions { get; set; } = new();
	// Wholesale houses that heard a single and passed (PlayerDesk.LinePitch). Absent in older saves: nobody has passed yet.
	public List<LinePass> LinePasses { get; set; } = new();
	public Dictionary<string, int> LineWeeks { get; set; } = new();
	// --player-local-reach: recent regional sales, for the eight-week proof a distant house asks for. Null when off.
	public Dictionary<string, List<int>> RegionSalesHistory { get; set; }
	// Promo mechanic directive §5: mailings spent but not yet resolved (see PendingMailing.cs).
	public List<PendingMailingSaveData> PendingMailings { get; set; } = new();
	// Promo mechanic directive §6.2: live paid trade ads.
	public List<TradeAdSaveData> TradeAds { get; set; } = new();
	// Publishing & Cover-Song directive Part II §II.2: covers of the player's own songs, noticed.
	public List<CoverNoticeSaveData> CoverNotices { get; set; } = new();
	public int LastCoverScanWeek { get; set; } = -1;
	// Promo mechanic directive §7.1: which reporting dealers the player has WORKED OUT report. Who
	// reports regenerates with the stop roster; knowing it is earned, so it has to be saved. An older
	// save carrying no list back-fills from visit history on load (see PlayerDesk.RestoreState).
	public List<string> KnownReportingStopIds { get; set; } = new();

	// People (directive §7): the commission runner's own state, plus the unlock ledger so a reload can't
	// re-earn (or lose) an unlock already granted. Project promo, Jack Germain's boys and the Rolodex cash
	// calls are PayolaLedger arrangements, saved with the ledger itself.
	public PayolaLedgerSaveData Payola { get; set; }
	public bool RunnerUnlocked { get; set; }
	public bool FirstMeetManagerShown { get; set; }
	public Dictionary<string, int> ServiceReorderCountByCity { get; set; } = new();
	public int LastRunnerTickWeek { get; set; } = -1;
	public float WeeklyRunnerCommission { get; set; }
	public float WeeklyMechanicalRoyalty { get; set; }
	public PlayerRunnerSaveData Runner { get; set; }
	// Plant credit (directive §11): null when nothing is owed.
	public PlantCreditSaveData PlantCredit { get; set; }

	// Directive §9: master lease/sale, and the P&D pitch sitting on the desk (if any). The signed P&D
	// deal itself lives on LabelSaveData.ActiveDeal -- the full-world save explicitly excludes the
	// player's own AILabel (WorldSaveData.cs), so without this a signed deal would silently vanish on
	// the next load.
	public List<string> SoldMasterRecordIds { get; set; } = new();
	public Dictionary<string, int> LeasedMasterExpiryWeek { get; set; } = new();
	public List<string> OneStopKnownRecordIds { get; set; } = new();
	public DistributionDealSaveData PendingDistributionOffer { get; set; }
}

/// <summary>Player's saved A&R notebook entry. Stores the unsigned act itself so generated local prospects survive reloads.</summary>
public sealed class ProspectNotebookSaveData {
	public SimulatedArtist Artist { get; set; }
	// Scouting the rough (§4.13): the first note's execution read and date, for the improvement delta.
	public float? ExecutionAtNote { get; set; }
	public int FirstNotedYear { get; set; }
	public int FirstNotedMonth { get; set; }
	public int FirstNotedDay { get; set; }
	public List<string> Rough { get; set; }
	public int Venue { get; set; }
	public string CityId { get; set; }
    public string SceneRoomId { get; set; }
    public string SceneBillId { get; set; }
    public string SourceConnectionId { get; set; }
	public int Year { get; set; }
	public int Month { get; set; }
	public int Day { get; set; }
	public float ReadQuality { get; set; }
	public float ReadConfidence { get; set; }
	public float AskingAdvance { get; set; }
	public string Note { get; set; }
	public int HeardCount { get; set; }
	public bool FollowedUp { get; set; }
	public List<RepertoireSaveData> LiveSet { get; set; } = new();
	public int LastRivalYear { get; set; }
	public int LastRivalMonth { get; set; }
	public int LastRivalDay { get; set; }
	// The handshake: a week's hold on the act, and a rival the desk heard circling them.
	public int HeldYear { get; set; }
	public int HeldMonth { get; set; }
	public int HeldDay { get; set; }
	public int Handshakes { get; set; }
	public string CirclingLabel { get; set; }
	public string CirclingLabelId { get; set; }
	public int CircleYear { get; set; }
	public int CircleMonth { get; set; }
	public int CircleDay { get; set; }
}

/// <summary>Flat save record for <see cref="DistributionDeal"/> -- used both for the player's
/// <see cref="AILabel.activeDeal"/> (via <see cref="LabelSaveData.ActiveDeal"/>) and the offer sitting
/// unsigned on the desk (<see cref="PlayerSaveData.PendingDistributionOffer"/>).</summary>
public sealed class DistributionDealSaveData {
	public string DistributorId { get; set; }
	public float ReachGranted { get; set; }
	public string[] GrantedRegions { get; set; } = Array.Empty<string>();
	public float MarginSkim { get; set; }
	public bool OwnsMasters { get; set; }
	public float Advance { get; set; }
	public float UnrecoupedAdvance { get; set; }
	public int SignedWeek { get; set; }
	public int TermWeeks { get; set; }
	public int Origin { get; set; }
	public List<string> CoveredRecordIds { get; set; } = new();
	public Dictionary<string, string> OfferSalesEvidence { get; set; }

	public static DistributionDealSaveData From(DistributionDeal d) => d == null ? null : new DistributionDealSaveData {
		DistributorId = d.distributorId, ReachGranted = d.reachGranted,
		GrantedRegions = d.grantedRegions ?? Array.Empty<string>(),
		MarginSkim = d.marginSkim, OwnsMasters = d.ownsMasters, Advance = d.advance,
		UnrecoupedAdvance = d.unrecoupedAdvance, SignedWeek = d.signedWeek, TermWeeks = d.termWeeks,
		Origin = (int)d.origin, CoveredRecordIds = d.coveredRecordIds?.ToList() ?? new List<string>(),
		OfferSalesEvidence = d.offerSalesEvidence == null ? null : new Dictionary<string, string>(d.offerSalesEvidence, StringComparer.Ordinal)
	};

	public DistributionDeal ToDeal() => new() {
		distributorId = DistributorId, reachGranted = ReachGranted,
		grantedRegions = GrantedRegions ?? Array.Empty<string>(),
		marginSkim = MarginSkim, ownsMasters = OwnsMasters, advance = Advance,
		unrecoupedAdvance = UnrecoupedAdvance, signedWeek = SignedWeek, termWeeks = TermWeeks,
		origin = (DealOrigin)Origin,
		coveredRecordIds = new HashSet<string>(CoveredRecordIds ?? new List<string>(), StringComparer.Ordinal),
		offerSalesEvidence = OfferSalesEvidence == null ? null : new Dictionary<string, string>(OfferSalesEvidence, StringComparer.Ordinal)
	};
}

/// <summary>Flat save record for <see cref="PlayerDesk.PlantCredit"/>. Null on <see cref="PlayerSaveData.PlantCredit"/>
/// when nothing is currently owed.</summary>
public sealed class PlantCreditSaveData {
	public string RecordId { get; set; }
	public float Amount { get; set; }
	public int DueWeek { get; set; }
}

/// <summary>Flat save record for <see cref="PlayerDesk.PlayerRunner"/>. Null on <see cref="PlayerSaveData.Runner"/>
/// when no runner has been hired.</summary>
public sealed class PlayerRunnerSaveData {
	public List<string> RouteStopIds { get; set; } = new();
	public string CartonRecordId { get; set; }
	public int CartonRemaining { get; set; }
	public Dictionary<string, float> Familiarity { get; set; } = new();
}

public sealed class LabelSaveData {
	public string labelId { get; set; }
	public string labelName { get; set; }
	public string founderName { get; set; }
	public string headquartersCity { get; set; }
	public GeographicIdentity Geography { get; set; }
    public List<SceneBusinessConnection> SceneBusinessConnections { get; set; }
	public string homeRegion { get; set; }
	public string homeCityId { get; set; }
	public int archetype { get; set; }
	public int tier { get; set; }
	public int foundedYear { get; set; }
	public float cashReserves { get; set; }
	public float monthlyRevenue { get; set; }
	public float monthlyExpenses { get; set; }
	public float lastMonthlyProfit { get; set; }
	public float reputation { get; set; }
	public int maxRosterSize { get; set; }
	public float nationalReach { get; set; }
	public float ownedReach { get; set; }
	public float distributionStrength { get; set; }
	public float budgetLevel { get; set; }
	public float scoutingAbility { get; set; }
	public float productionQuality { get; set; }
	public float marketingPower { get; set; }
	public float riskTolerance { get; set; }
	public float artistLoyalty { get; set; }
	public float payolaWillingness { get; set; }
	public float earnedCampaignShare { get; set; }
	public float releasesPerMonth { get; set; }
	public int totalReleases { get; set; }
	public int top40Hits { get; set; }
	public int numberOneHits { get; set; }
	public int monthsActive { get; set; }
	public int founderLastReleasePeriod { get; set; } = -1;
	public int founderLastReviewPeriod { get; set; } = -1;
	public int founderQuietMonths { get; set; }
	public LabelExitReason exitReason { get; set; }
	public float outstandingWholesaleReceivables { get; set; }
	public float lifetimeWholesaleWriteOffs { get; set; }
	public string[] strongRegions { get; set; } = Array.Empty<string>();
	public string[] distributionRegions { get; set; } = Array.Empty<string>();
	// Wholesale lines the label placed itself (AILabel.independentDistributionRegions) -- the ONLY thing
	// PlaceLine writes, and until now the one coverage field the player save dropped. Without it a player
	// who placed a line and reloaded silently lost the region: HasDistributionInRegionForRecord went back
	// to false, and ChartManager.RestockHotRecords resumed skipping his records' shops there.
	public string[] independentDistributionRegions { get; set; } = Array.Empty<string>();
	public int[] preferredGenres { get; set; } = Array.Empty<int>();
	public int[] secondaryGenres { get; set; } = Array.Empty<int>();
	public List<string> RosterArtistIds { get; set; } = new();
	/// <summary>Read from older saves and ignored: there is no answering service (author, 2026-11-26).</summary>
	public bool HasAnsweringService { get; set; }
	// Directive §9: the player's own P&D deal, if any. Excluded from the full-world save's generic
	// AILabel capture (the player's label is excluded there by design), so it round-trips here instead.
	public DistributionDealSaveData ActiveDeal { get; set; }
	// The crest, colours and lettering the player picked at founding. BrandCrest is null for a save from before
	// the brand kit (and for any label that never chose), which falls back to LabelBrand.For(label).
	public int? BrandCrest { get; set; }
	public int BrandPalette { get; set; }
	public int BrandLettering { get; set; }
	public string BrandMonogram { get; set; }

	public static LabelSaveData From(AILabel l) => new() {
		labelId = l.labelId, labelName = l.labelName, founderName = l.founderName,
		headquartersCity = l.headquartersCity, Geography = l.geography, SceneBusinessConnections = LocalSceneRoomService.Copy(l.sceneBusinessConnections), homeRegion = l.homeRegion, homeCityId = l.homeCityId,
		archetype = (int)l.archetype, tier = (int)l.tier, foundedYear = l.foundedYear,
		cashReserves = l.cashReserves, monthlyRevenue = l.monthlyRevenue, monthlyExpenses = l.monthlyExpenses,
		lastMonthlyProfit = l.lastMonthlyProfit, reputation = l.reputation, maxRosterSize = l.maxRosterSize,
		nationalReach = l.nationalReach, ownedReach = l.ownedReach, distributionStrength = l.distributionStrength,
		budgetLevel = l.budgetLevel, scoutingAbility = l.scoutingAbility, productionQuality = l.productionQuality,
		marketingPower = l.marketingPower, riskTolerance = l.riskTolerance, artistLoyalty = l.artistLoyalty,
		payolaWillingness = l.payolaWillingness, earnedCampaignShare = l.earnedCampaignShare, releasesPerMonth = l.releasesPerMonth,
		totalReleases = l.totalReleases, top40Hits = l.top40Hits, numberOneHits = l.numberOneHits,
		monthsActive = l.monthsActive,
		founderLastReleasePeriod = l.founderLastReleasePeriod, founderLastReviewPeriod = l.founderLastReviewPeriod,
		founderQuietMonths = l.founderQuietMonths, exitReason = l.exitReason,
		outstandingWholesaleReceivables = l.outstandingWholesaleReceivables,
		lifetimeWholesaleWriteOffs = l.lifetimeWholesaleWriteOffs,
		strongRegions = l.strongRegions ?? Array.Empty<string>(),
		distributionRegions = l.distributionRegions ?? Array.Empty<string>(),
		independentDistributionRegions = (l.independentDistributionRegions ?? new HashSet<string>()).ToArray(),
		preferredGenres = (l.preferredGenres ?? Array.Empty<Genre>()).Select(g => (int)g).ToArray(),
		secondaryGenres = (l.secondaryGenres ?? Array.Empty<Genre>()).Select(g => (int)g).ToArray(),
		RosterArtistIds = (l.roster ?? new List<SimulatedArtist>()).Select(a => a.artistId).ToList(),
		ActiveDeal = DistributionDealSaveData.From(l.activeDeal),
		BrandCrest = l.brand == null ? null : (int)l.brand.Crest, BrandPalette = l.brand?.PaletteIndex ?? 0,
		BrandLettering = l.brand == null ? 0 : (int)l.brand.Lettering, BrandMonogram = l.brand?.Monogram
	};

	public void ApplyTo(AILabel l) {
		l.labelId = labelId; l.labelName = labelName; l.founderName = founderName;
		l.headquartersCity = headquartersCity; l.geography = Geography; l.homeRegion = homeRegion; l.homeCityId = homeCityId;
        l.sceneBusinessConnections = LocalSceneRoomService.Copy(SceneBusinessConnections);
		l.archetype = (LabelArchetype)archetype; l.tier = (LabelTier)tier; l.foundedYear = foundedYear;
		l.cashReserves = cashReserves; l.monthlyRevenue = monthlyRevenue; l.monthlyExpenses = monthlyExpenses;
		l.lastMonthlyProfit = lastMonthlyProfit; l.reputation = reputation; l.maxRosterSize = maxRosterSize;
		l.nationalReach = nationalReach; l.ownedReach = ownedReach; l.distributionStrength = distributionStrength;
		l.budgetLevel = budgetLevel; l.scoutingAbility = scoutingAbility; l.productionQuality = productionQuality;
		l.marketingPower = marketingPower; l.riskTolerance = riskTolerance; l.artistLoyalty = artistLoyalty;
		l.payolaWillingness = payolaWillingness; l.earnedCampaignShare = earnedCampaignShare; l.releasesPerMonth = releasesPerMonth;
		l.totalReleases = totalReleases; l.top40Hits = top40Hits; l.numberOneHits = numberOneHits;
		l.monthsActive = monthsActive;
		l.founderLastReleasePeriod = founderLastReleasePeriod; l.founderLastReviewPeriod = founderLastReviewPeriod;
		l.founderQuietMonths = founderQuietMonths; l.exitReason = exitReason;
		l.outstandingWholesaleReceivables = outstandingWholesaleReceivables;
		l.lifetimeWholesaleWriteOffs = lifetimeWholesaleWriteOffs;
		l.strongRegions = strongRegions ?? Array.Empty<string>();
		l.distributionRegions = distributionRegions ?? Array.Empty<string>();
		l.independentDistributionRegions ??= new HashSet<string>(StringComparer.Ordinal);
		l.independentDistributionRegions.Clear();
		foreach (string regionId in independentDistributionRegions ?? Array.Empty<string>())
			l.independentDistributionRegions.Add(regionId);
		l.preferredGenres = (preferredGenres ?? Array.Empty<int>()).Select(g => (Genre)g).ToArray();
		l.secondaryGenres = (secondaryGenres ?? Array.Empty<int>()).Select(g => (Genre)g).ToArray();
		l.activeDeal = ActiveDeal?.ToDeal();
		l.brand = BrandCrest.HasValue ? new LabelBrand {
			Crest = (CrestShape)BrandCrest.Value, PaletteIndex = BrandPalette, Lettering = (LetteringStyle)BrandLettering,
			Monogram = BrandMonogram ?? ""
		} : null;
	}
}

public sealed class SongSaveData {
	public string SongId { get; set; }
	public string Title { get; set; }
	public string ArtistId { get; set; }
	public int Genre { get; set; }
	public float Hook { get; set; }
	public float Originality { get; set; }
	public float Danceability { get; set; }
	public int Year { get; set; }
	public int Month { get; set; }
	public int Day { get; set; }
	public bool Recorded { get; set; }
	public string RecordedId { get; set; }
	public List<string> TeamPersonIds { get; set; }
	public bool WithStaffWriter { get; set; }

	public static SongSaveData From(PlayerDesk.Song s) => new() {
		SongId = s.SongId, Title = s.Title, ArtistId = s.ArtistId, Genre = (int)s.Genre,
		Hook = s.Hook, Originality = s.Originality, Danceability = s.Danceability,
		Year = s.Written.year, Month = s.Written.month, Day = s.Written.day, Recorded = s.Recorded,
		RecordedId = s.RecordedId, TeamPersonIds = s.TeamPersonIds?.ToList(), WithStaffWriter = s.WithStaffWriter
	};

	public PlayerDesk.Song ToSong() => new() {
		SongId = SongId, Title = Title, ArtistId = ArtistId, Genre = (Genre)Genre,
		Hook = Hook, Originality = Originality, Danceability = Danceability,
		Written = new GameDate(Year, Month, Day), Recorded = Recorded, RecordedId = RecordedId,
		TeamPersonIds = TeamPersonIds?.ToList(), WithStaffWriter = WithStaffWriter
	};
}

/// <summary>Plain lists allow the console's readonly runtime collections to be reconstructed on load.
/// The selected takes are restored directly, without spending cash or drawing new randomness.</summary>
public sealed class PendingSessionSaveData {
	public StudioSessionState Flow { get; set; }
	public string SessionId { get; set; }
	public bool ManualSelection { get; set; }
	public string ArtistId { get; set; }
	public PlayerDesk.StudioTier Tier { get; set; }
	public int Hours { get; set; }
	public float Cost { get; set; }
	public GameDate Date { get; set; }
	public List<SessionCutSaveData> Cuts { get; set; } = new();

	public static PendingSessionSaveData From(PlayerDesk.PendingSession session) => session == null ? null : new() {
		ArtistId = session.ArtistId, Tier = session.Tier, Hours = session.Hours, Cost = session.Cost, Date = session.Date,
		SessionId = session.SessionId, ManualSelection = session.ManualSelection,
		Flow = StudioSessionState.From(session),
		Cuts = session.Cuts.Select(cut => new SessionCutSaveData {
			Finish = cut.Finish, FinishWork = cut.FinishWork.Select(w => w.Copy()).ToList(),
			Choice = cut.Choice, KeptTake = cut.KeptTake, Rehearsals = cut.Rehearsals, Direction = cut.Direction,
			Arrangement = cut.Arrangement, ArrangementRevision = cut.ArrangementRevision,
			Structure = cut.Structure, PartRehearsals = cut.Structure == null ? null : cut.PartRehearsals.ToList(),
			Takes = cut.Takes.Select(t => new PlayerDesk.SessionTake { Number = t.Number, Hook = t.Hook, Production = t.Production,
				TroubleSection = t.TroubleSection, ProducerDetail = t.ProducerDetail, EngineerDetail = t.EngineerDetail, Minutes = t.Minutes,
				EngineerNote = t.EngineerNote, PerformerNote = t.PerformerNote, ProducerNote = t.ProducerNote,
				sessionFacts = t.sessionFacts, TakeId = t.TakeId, Vocal = t.Vocal, Ensemble = t.Ensemble, Feel = t.Feel, Capture = t.Capture,
				Direction = t.Direction, BandNote = t.BandNote, Arrangement = t.Arrangement, ArrangementRevision = t.ArrangementRevision,
				Incomplete = t.Incomplete, FalseStart = t.FalseStart, FaultPersonId = t.FaultPersonId, SessionPersonIds = t.SessionPersonIds?.ToList(), Work = t.Work?.Copy() }).ToList(),
			Work = cut.Work?.Copy()
		}).ToList()
	};

	public PlayerDesk.PendingSession ToSession(IReadOnlyList<PlayerDesk.Song> songbook) {
		var session = new PlayerDesk.PendingSession { ArtistId = ArtistId, Tier = Tier, Hours = Hours, Cost = Cost, Date = Date,
			SessionId = SessionId, ManualSelection = ManualSelection };
		Flow?.Apply(session);
		foreach (var saved in Cuts ?? new()) {
			if (saved?.Choice == null || saved.Takes == null || saved.Takes.Count == 0 && session.FlowVersion == 0) continue;
			if (!Enum.IsDefined(saved.Arrangement) || saved.ArrangementRevision < 0 ||
				saved.Takes.Any(t => t == null || !Enum.IsDefined(t.Arrangement) || t.ArrangementRevision < 0))
				throw new InvalidOperationException("Invalid saved studio arrangement.");
			var choice = saved.Choice;
			// Printing marks the actual songbook object recorded, rather than a deserialized duplicate.
			if (choice.WrittenSong != null) {
				var linked = songbook.FirstOrDefault(s => s.SongId == choice.WrittenSong.SongId);
				if (linked == null) continue;
				choice.WrittenSong = linked;
			}
			var cut = new PlayerDesk.SessionCut { Choice = choice,
				Rehearsals = saved.Rehearsals, Direction = saved.Direction,
				Arrangement = saved.Arrangement, ArrangementRevision = saved.ArrangementRevision,
				KeptTake = saved.Takes.Count == 0 || ManualSelection && saved.KeptTake < 0 ? -1 : Mathf.Clamp(saved.KeptTake, 0, saved.Takes.Count - 1) };
			// A pass that fell apart is never a kept performance, and only names session players who were on the date.
			if (cut.KeptTake >= 0 && saved.Takes[cut.KeptTake].Incomplete ||
				saved.Takes.Any(t => t.Incomplete && (session.BreakdownVersion == 0 || !t.FalseStart && t.TroubleSection < 0) || t.FalseStart && (!t.Incomplete || t.FaultPersonId != null) ||
					t.SessionPersonIds != null && t.SessionPersonIds.Any(id => session.Hires.All(h => h.PersonId != id))))
				throw new InvalidOperationException("Invalid saved studio take.");
			cut.Takes.AddRange(saved.Takes);
			// v21: the song's shape and each take's setup, incident and source. Absent on older dates, which keep their rules.
			if (saved.Work != null && (session.RulesVersion < 2 || !saved.Work.Valid) || !PlayerDesk.StudioTakeWorkValid(session, saved.Takes, cut.KeptTake))
				throw new InvalidOperationException("Invalid saved studio work.");
			cut.Work = saved.Work?.Copy();
			if (session.FlowVersion > 0) {
				// v17 and earlier dates had no song structure. It is a pure derivation, so derive it now;
				// their paid takes keep the flat pass time and gain no located reads after the fact.
				cut.Structure = saved.Structure ?? StudioSongStructures.For(choice, ArtistManager.Instance?.GetArtist(ArtistId));
				int parts = Enum.GetValues<StudioSectionKind>().Length;
				if (!cut.Structure.Valid || saved.PartRehearsals != null && (saved.PartRehearsals.Count != parts || saved.PartRehearsals.Any(n => n < 0)) ||
					saved.Takes.Any(t => t.TroubleSection < -1 || t.TroubleSection >= cut.Structure.Sections.Count || t.Minutes < 0))
					throw new InvalidOperationException("Invalid saved song structure.");
				if (saved.PartRehearsals != null) { cut.PartRehearsals.Clear(); cut.PartRehearsals.AddRange(saved.PartRehearsals); }
			}
			if (!Enum.IsDefined(saved.Finish) || (saved.FinishWork ?? new()).Any(w => w == null || !Enum.IsDefined(w.Finish) || w.Finish == StudioFinish.House ||
				!StudioFinishValid(session, cut, w)) ||
				(saved.FinishWork ?? new()).GroupBy(w => (w.TakeId, w.Finish)).Any(g => g.Count() > 1))
				throw new InvalidOperationException("Invalid saved studio finish.");
			cut.Finish = saved.Finish;
			cut.FinishWork.AddRange((saved.FinishWork ?? new()).Select(w => w.Copy()));
			if (cut.Finish != StudioFinish.House && PlayerDesk.SelectedStudioFinish(cut) == null)
				throw new InvalidOperationException("The saved finish has no selected source.");
			float craft = PlayerDesk.Instance is { Label: not null } desk ? desk.PlayerProducerCraft : .4f;
			StudioTakeEvidence.Observe(session, cut, session.Cuts.Count, craft,
				ArtistManager.Instance?.GetArtist(ArtistId)?.studioPerformance ?? .4f);
			session.Cuts.Add(cut);
		}
		return session.Cuts.Count == 0 ? null : session;
	}
	private static bool StudioFinishValid(PlayerDesk.PendingSession session, PlayerDesk.SessionCut cut, StudioFinishWork work) =>
		session.FlowVersion > 0 && PlayerDesk.StudioFinishes(session.Room, cut.Takes.FirstOrDefault(t => t.TakeId == work.TakeId)).Contains(work.Finish) &&
		!string.IsNullOrEmpty(work.TakeId) && cut.Takes.Any(t => t.TakeId == work.TakeId) && !string.IsNullOrEmpty(work.Note) &&
		work.Minutes == PlayerDesk.StudioProcessingMinutes && work.ActionNumber > 0 && work.ActionNumber <= session.ActionNumber &&
		float.IsFinite(work.HookChange) && Math.Abs(work.HookChange) <= .05f &&
		float.IsFinite(work.ProductionChange) && Math.Abs(work.ProductionChange) <= .05f;
}

public sealed class SessionCutSaveData {
	public StudioFinish Finish { get; set; }
	public List<StudioFinishWork> FinishWork { get; set; } = new();
	public StudioArrangement Arrangement { get; set; }
	public int ArrangementRevision { get; set; }
	public StudioSongStructure Structure { get; set; }
	public List<int> PartRehearsals { get; set; }
	public int Rehearsals { get; set; }
	public StudioDirection Direction { get; set; }
	public PlayerDesk.MaterialChoice Choice { get; set; }
	public List<PlayerDesk.SessionTake> Takes { get; set; } = new();
	public int KeptTake { get; set; }
	public StudioCutWork Work { get; set; }
}

public sealed class RepertoireSaveData {
	public SongContentContext ContentContext { get; set; }
	public string ReferenceMasterId { get; set; }
	public string Title { get; set; }
	public string SourceTag { get; set; }
	public bool IsOriginal { get; set; }
	public string SongId { get; set; }
	public bool IsCommission { get; set; }
	public int Genre { get; set; }
	public float ReadHook { get; set; }
	public float ReadQuality { get; set; }
	public bool Recorded { get; set; }
	public string RecordedId { get; set; }

	public static RepertoireSaveData From(PlayerDesk.RepertoireItem r) => new() {
		ContentContext = r.ContentContext,
		ReferenceMasterId = r.ReferenceMasterId,
		Title = r.Title, SourceTag = r.SourceTag, IsOriginal = r.IsOriginal, SongId = r.SongId,
		IsCommission = r.IsCommission,
		Genre = (int)r.Genre, ReadHook = r.ReadHook, ReadQuality = r.ReadQuality,
		Recorded = r.Recorded, RecordedId = r.RecordedId
	};

	public PlayerDesk.RepertoireItem ToItem() => new() {
		ContentContext = ContentContext,
		ReferenceMasterId = ReferenceMasterId,
		Title = Title, SourceTag = SourceTag, IsOriginal = IsOriginal, SongId = SongId,
		IsCommission = IsCommission,
		Genre = (Genre)Genre, ReadHook = ReadHook, ReadQuality = ReadQuality,
		Recorded = Recorded, RecordedId = RecordedId
	};
}

/// <summary>A cover an act is working up but doesn't have yet (see <see cref="PlayerDesk.CoverRehearsal"/>).</summary>
public sealed class CoverRehearsalSaveData {
	public string ReferenceMasterId { get; set; }
	public string ArtistId { get; set; }
	public string SongId { get; set; }
	public string Title { get; set; }
	public string SourceTag { get; set; }
	public int Genre { get; set; }
	public float ReadHook { get; set; }
	public float ReadQuality { get; set; }
	public int StartedYear { get; set; }
	public int StartedMonth { get; set; }
	public int StartedDay { get; set; }
	public int ReadyYear { get; set; }
	public int ReadyMonth { get; set; }
	public int ReadyDay { get; set; }
	public bool IsCommission { get; set; }

	public static CoverRehearsalSaveData From(PlayerDesk.CoverRehearsal r) => new() {
		ReferenceMasterId = r.ReferenceMasterId,
		ArtistId = r.ArtistId, SongId = r.SongId, Title = r.Title, SourceTag = r.SourceTag, Genre = (int)r.Genre,
		ReadHook = r.ReadHook, ReadQuality = r.ReadQuality,
		StartedYear = r.Started.year, StartedMonth = r.Started.month, StartedDay = r.Started.day,
		ReadyYear = r.ReadyDate.year, ReadyMonth = r.ReadyDate.month, ReadyDay = r.ReadyDate.day,
		IsCommission = r.IsCommission
	};

	public PlayerDesk.CoverRehearsal ToRehearsal() => new() {
		ReferenceMasterId = ReferenceMasterId,
		ArtistId = ArtistId, SongId = SongId, Title = Title, SourceTag = SourceTag, Genre = (Genre)Genre,
		ReadHook = ReadHook, ReadQuality = ReadQuality,
		Started = new GameDate(StartedYear, StartedMonth, StartedDay),
		ReadyDate = new GameDate(ReadyYear, ReadyMonth, ReadyDay),
		IsCommission = IsCommission
	};
}

public sealed class WeekBookSaveData {
	public int Week { get; set; }
	public int Year { get; set; }
	public int Month { get; set; }
	public int Day { get; set; }
	public long Units { get; set; }
	public float Gross { get; set; }
	public float ManufacturingCost { get; set; }
	public float DistributionSkim { get; set; }
	public float ArtistRoyalty { get; set; }
	public float Earned { get; set; }
	public float Deferred { get; set; }
	public float Collected { get; set; }
	public float Banked { get; set; }
	public float TrunkHeld { get; set; }
	public float RunnerCommission { get; set; }
	public float Outstanding { get; set; }
	public float Cash { get; set; }

	public static WeekBookSaveData From(PlayerDesk.WeekBooks w) => new() {
		Week = w.Week, Year = w.Date.year, Month = w.Date.month, Day = w.Date.day, Units = w.Units,
		Gross = w.Gross, ManufacturingCost = w.ManufacturingCost, DistributionSkim = w.DistributionSkim,
		ArtistRoyalty = w.ArtistRoyalty, Earned = w.Earned, Deferred = w.Deferred, Collected = w.Collected,
		Banked = w.Banked, TrunkHeld = w.TrunkHeld, RunnerCommission = w.RunnerCommission, Outstanding = w.Outstanding, Cash = w.Cash
	};

	public PlayerDesk.WeekBooks ToWeekBooks() => new() {
		Week = Week, Date = new GameDate(Year, Month, Day), Units = Units,
		Gross = Gross, ManufacturingCost = ManufacturingCost, DistributionSkim = DistributionSkim,
		ArtistRoyalty = ArtistRoyalty, Earned = Earned, Deferred = Deferred, Collected = Collected,
		Banked = Banked, TrunkHeld = TrunkHeld, RunnerCommission = RunnerCommission, Outstanding = Outstanding, Cash = Cash
	};
}

// ============================================================================
// RECORDS -- the base master data, and (for released records) the runtime chart/regional state.
// ============================================================================

/// <summary>The durable identity + audio + composition fields of a <see cref="Record"/>. Week-local
/// simulation state lives on the runtime wrapper, not here.</summary>
public sealed class RecordSaveData {
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public int? anchorProposalWeek { get; set; }
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public ActCreativePlan creativePlan { get; set; }
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public PublicPerformance performance { get; set; }
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public RecordedSession sessionFacts { get; set; }
	public string recordId { get; set; }
	public string title { get; set; }
	public string artistName { get; set; }
	public string artistId { get; set; }
	public string labelId { get; set; }
	public int format { get; set; }
	public bool isPlayerOwned { get; set; }
	public int projectRole { get; set; }
	public string albumProjectId { get; set; }
	public int primaryGenre { get; set; }
	public int secondaryGenre { get; set; }
	public int genreSchemaVersion { get; set; }
	public string primaryGenreId { get; set; }
	public string secondaryGenreId { get; set; }
	public string[] genreTagIds { get; set; } = Array.Empty<string>();
	public float hookStrength { get; set; }
	public float productionQuality { get; set; }
	public float originality { get; set; }
	public float danceability { get; set; }
	public float controversy { get; set; }
	public int Year { get; set; }
	public int Month { get; set; }
	public int Day { get; set; }
	// Composition / publishing identity.
	public string songId { get; set; }
	public string masterId { get; set; }
	public string bSideMasterId { get; set; }
	public int songSource { get; set; }
	public bool isCover { get; set; }
	public string originalRecordId { get; set; }
	public string originalArtistId { get; set; }
	public string publisherId { get; set; }
	public string publishingControllerLabelId { get; set; }
	public string publishingControllerArtistId { get; set; }
	public int publishingControl { get; set; }
	public string[] songwriterIds { get; set; } = Array.Empty<string>();
	public string[] songwriterNames { get; set; } = Array.Empty<string>();
	public float[] songwriterShares { get; set; } = Array.Empty<float>();
	public float compositionQuality { get; set; }
	public float compositionHook { get; set; }
	public float lyricQuality { get; set; }
	public float songFamiliarityAtRelease { get; set; }
	public float standardDurability { get; set; }
	public float arrangementOriginality { get; set; }
	public float professionalPolish { get; set; }
	// Dealer-margin-and-flip directive §3.1: the flip's own snapshotted identity.
	public string bSideTitle { get; set; }
	public int bSideSongSource { get; set; }
	public int durationSeconds { get; set; }
	public int bSideDurationSeconds { get; set; }
	public float? monoTakeEnsemble { get; set; }
	public float? bSideMonoTakeEnsemble { get; set; }
	public bool hadPayola { get; set; }
	public int bSidePrimaryGenre { get; set; }
	public float bSideHookStrength { get; set; }
	public float bSideProductionQuality { get; set; }
	public float bSideDanceability { get; set; }
	public float bSideOriginality { get; set; }
	public bool bSideIsPlugSide { get; set; }
	public string bSideSongId { get; set; }
	public int bSidePublishingControl { get; set; }
	public string bSidePublishingControllerLabelId { get; set; }
	public string bSidePublishingControllerArtistId { get; set; }

	public static RecordSaveData From(Record r) => new() {
		recordId = r.recordId, title = r.title, artistName = r.artistName, artistId = r.artistId,
		labelId = r.labelId, format = (int)r.format, isPlayerOwned = r.isPlayerOwned,
		projectRole = (int)r.projectRole, albumProjectId = r.albumProjectId,
		primaryGenre = (int)r.primaryGenre, secondaryGenre = (int)r.secondaryGenre,
		genreSchemaVersion = r.genreSchemaVersion, primaryGenreId = r.primaryGenreId, secondaryGenreId = r.secondaryGenreId,
		genreTagIds = r.genreTagIds ?? Array.Empty<string>(),
		hookStrength = r.hookStrength, productionQuality = r.productionQuality, originality = r.originality,
		danceability = r.danceability, controversy = r.controversy,
		Year = r.releaseDate.year, Month = r.releaseDate.month, Day = r.releaseDate.day,
		sessionFacts = r.sessionFacts, performance = r.performance, creativePlan = r.creativePlan, anchorProposalWeek = r.anchorProposalWeek,
		songId = r.songId, masterId = r.masterId, bSideMasterId = r.bSideMasterId, songSource = (int)r.songSource, isCover = r.isCover,
		originalRecordId = r.originalRecordId, originalArtistId = r.originalArtistId, publisherId = r.publisherId,
		publishingControllerLabelId = r.publishingControllerLabelId, publishingControllerArtistId = r.publishingControllerArtistId,
		publishingControl = (int)r.publishingControl,
		songwriterIds = r.songwriterIds ?? Array.Empty<string>(),
		songwriterNames = r.songwriterNames ?? Array.Empty<string>(),
		songwriterShares = r.songwriterShares ?? Array.Empty<float>(),
		compositionQuality = r.compositionQuality, compositionHook = r.compositionHook, lyricQuality = r.lyricQuality,
		songFamiliarityAtRelease = r.songFamiliarityAtRelease, standardDurability = r.standardDurability,
		arrangementOriginality = r.arrangementOriginality, professionalPolish = r.professionalPolish,
		bSideTitle = r.bSideTitle, bSidePrimaryGenre = (int)r.bSidePrimaryGenre, bSideSongSource = (int)r.bSideSongSource,
		durationSeconds = r.durationSeconds, bSideDurationSeconds = r.bSideDurationSeconds,
		monoTakeEnsemble = r.monoTakeEnsemble, bSideMonoTakeEnsemble = r.bSideMonoTakeEnsemble, hadPayola = r.hadPayola,
		bSideHookStrength = r.bSideHookStrength, bSideProductionQuality = r.bSideProductionQuality,
		bSideDanceability = r.bSideDanceability, bSideOriginality = r.bSideOriginality,
		bSideIsPlugSide = r.bSideIsPlugSide, bSideSongId = r.bSideSongId,
		bSidePublishingControl = (int)r.bSidePublishingControl,
		bSidePublishingControllerLabelId = r.bSidePublishingControllerLabelId,
		bSidePublishingControllerArtistId = r.bSidePublishingControllerArtistId
	};

	public Record ToRecord() => new() {
		recordId = recordId, title = title, artistName = artistName, artistId = artistId,
		labelId = labelId, format = (ReleaseFormat)format, isPlayerOwned = isPlayerOwned,
		projectRole = (ProjectRecordRole)projectRole, albumProjectId = albumProjectId,
		primaryGenre = (Genre)primaryGenre, secondaryGenre = (Genre)secondaryGenre,
		genreSchemaVersion = genreSchemaVersion, primaryGenreId = primaryGenreId, secondaryGenreId = secondaryGenreId,
		genreTagIds = genreTagIds ?? Array.Empty<string>(),
		hookStrength = hookStrength, productionQuality = productionQuality, originality = originality,
		danceability = danceability, controversy = controversy,
		releaseDate = new GameDate(Year, Month, Day),
		sessionFacts = sessionFacts, performance = performance, creativePlan = creativePlan, anchorProposalWeek = anchorProposalWeek,
		songId = songId, masterId = masterId, bSideMasterId = bSideMasterId, songSource = (SongMaterialSource)songSource, isCover = isCover,
		originalRecordId = originalRecordId, originalArtistId = originalArtistId, publisherId = publisherId,
		publishingControllerLabelId = publishingControllerLabelId, publishingControllerArtistId = publishingControllerArtistId,
		publishingControl = (PublishingControlType)publishingControl,
		songwriterIds = songwriterIds ?? Array.Empty<string>(),
		songwriterNames = songwriterNames ?? Array.Empty<string>(),
		songwriterShares = songwriterShares ?? Array.Empty<float>(),
		compositionQuality = compositionQuality, compositionHook = compositionHook, lyricQuality = lyricQuality,
		songFamiliarityAtRelease = songFamiliarityAtRelease, standardDurability = standardDurability,
		arrangementOriginality = arrangementOriginality, professionalPolish = professionalPolish,
		bSideTitle = bSideTitle, bSidePrimaryGenre = (Genre)bSidePrimaryGenre, bSideSongSource = (SongMaterialSource)bSideSongSource,
		durationSeconds = durationSeconds, bSideDurationSeconds = bSideDurationSeconds,
		monoTakeEnsemble = monoTakeEnsemble, bSideMonoTakeEnsemble = bSideMonoTakeEnsemble, hadPayola = hadPayola,
		bSideHookStrength = bSideHookStrength, bSideProductionQuality = bSideProductionQuality,
		bSideDanceability = bSideDanceability, bSideOriginality = bSideOriginality,
		bSideIsPlugSide = bSideIsPlugSide, bSideSongId = bSideSongId,
		bSidePublishingControl = (PublishingControlType)bSidePublishingControl,
		bSidePublishingControllerLabelId = bSidePublishingControllerLabelId,
		bSidePublishingControllerArtistId = bSidePublishingControllerArtistId
	};
}

/// <summary>The durable per-region state of a released record. Week-local demand/audit fields are
/// recomputed by the engine and not persisted.</summary>
public sealed class RegionalRecordSaveData {
	public string regionId { get; set; }
	public float awareness { get; set; }
	public float sentiment { get; set; }
	public float radioPlay { get; set; }
	public float tailRadioPlay { get; set; }
	public float jukeboxPlay { get; set; }
	public bool stationsDropped { get; set; }
	public int stationDropAge { get; set; }
	public int unitsInStores { get; set; }
	public int unitsBackordered { get; set; }
	public int unitsSoldTotal { get; set; }
	public float breakoutScore { get; set; }
	public float peakBreakoutScore { get; set; }
	public int breakoutStage { get; set; }
	public float salesVelocity { get; set; }
	public int sustainedGrowthWeeks { get; set; }
	public int tractionWeeks { get; set; }
	public int collapseWeeks { get; set; }
	// Local lifecycle (regional audience 3a). Null in saves written before it existed.
	public int? localIntroAge { get; set; }
	public int localPeakUnits { get; set; }
	public int localPeakAge { get; set; } = -1;
	// RegionalHitDealGate's last qualifying week; absent (-1) in older saves and switched-off runs.
	public int dealEvidenceAge { get; set; } = -1;
	// --proven-hit-deal-weeks counter; absent (null) in older saves and switched-off runs.
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public int? dealHitWeeks { get; set; }
	// Rack-jobber ledger and tier; absent unless the rack channel has sold or racked here.
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public int? rackUnits { get; set; }
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public int? rackTier { get; set; }
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public int? rackStoreBuyers { get; set; }
	// Follower demand: LP buyers spent on a fan title; absent unless fans displaced this LP.
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public int? fanDisplacedBuyers { get; set; }
	// Regional sync §9s exposure age; absent (exposed from launch) in older saves and switched-off runs.
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public int? fitExposureAge { get; set; }
	public string fitExposureCause { get; set; }

	public static RegionalRecordSaveData From(RegionalRecordData d) => new() {
		regionId = d.regionId, awareness = d.awareness, sentiment = d.sentiment, radioPlay = d.radioPlay,
		tailRadioPlay = d.tailRadioPlay, jukeboxPlay = d.jukeboxPlay, stationsDropped = d.stationsDropped,
		stationDropAge = d.stationDropAge, unitsInStores = d.unitsInStores, unitsBackordered = d.unitsBackordered,
		unitsSoldTotal = d.unitsSoldTotal, breakoutScore = d.breakoutScore, peakBreakoutScore = d.peakBreakoutScore,
		breakoutStage = (int)d.breakoutStage, salesVelocity = d.salesVelocity,
		sustainedGrowthWeeks = d.sustainedGrowthWeeks, tractionWeeks = d.tractionWeeks, collapseWeeks = d.collapseWeeks,
		localIntroAge = d.localIntroAge, localPeakUnits = d.localPeakUnits, localPeakAge = d.localPeakAge,
		dealEvidenceAge = d.dealEvidenceAge, dealHitWeeks = d.dealHitWeeks != 0 ? d.dealHitWeeks : null,
		rackUnits = d.rackUnitsTotal != 0 ? d.rackUnitsTotal : null, rackTier = d.rackTier != 0 ? d.rackTier : null,
		rackStoreBuyers = d.rackStoreBuyerUnitsTotal != 0 ? d.rackStoreBuyerUnitsTotal : null,
		fanDisplacedBuyers = d.fanDisplacedBuyerUnitsTotal != 0 ? d.fanDisplacedBuyerUnitsTotal : null,
		fitExposureAge = d.fitExposureAge != 0 ? d.fitExposureAge : null,
		fitExposureCause = d.fitExposureCause,
		arrival = d.awaitingArrival || d.pendingLaunchStock != 0 || d.arrivalAge >= 0
			? new RegionalArrivalSaveData { awaitingArrival = d.awaitingArrival, arrivalAge = d.arrivalAge,
				stock = d.pendingLaunchStock, awareness = d.pendingLaunchAwareness, radio = d.pendingLaunchRadio } : null
	};

	public RegionalRecordData ToRegional() {
		var d = new RegionalRecordData(regionId) {
			awareness = awareness, sentiment = sentiment, radioPlay = radioPlay, tailRadioPlay = tailRadioPlay,
			jukeboxPlay = jukeboxPlay, stationsDropped = stationsDropped, stationDropAge = stationDropAge,
			unitsInStores = unitsInStores, unitsBackordered = unitsBackordered, unitsSoldTotal = unitsSoldTotal,
			breakoutScore = breakoutScore, peakBreakoutScore = peakBreakoutScore,
			breakoutStage = (RegionalBreakoutStage)breakoutStage, salesVelocity = salesVelocity,
			sustainedGrowthWeeks = sustainedGrowthWeeks, tractionWeeks = tractionWeeks, collapseWeeks = collapseWeeks,
			// An older save has no arrival; a region that has already sold is treated as in play from
			// release, which is what every region's clock was before local clocks existed.
			localIntroAge = localIntroAge ?? (unitsSoldTotal > 0 ? 1 : -1),
			localPeakUnits = localPeakUnits, localPeakAge = localPeakAge, dealEvidenceAge = dealEvidenceAge, dealHitWeeks = dealHitWeeks ?? 0,
			fitExposureAge = fitExposureAge ?? 0, fitExposureCause = fitExposureCause,
			fanDisplacedBuyerUnitsTotal = fanDisplacedBuyers ?? 0
		};
		if (rackUnits != null || rackTier != null) {
			RackJobberChannel.RequireForResume();
			d.rackUnitsTotal = rackUnits ?? 0; d.rackTier = rackTier ?? 0;
		}
		if (rackStoreBuyers != null) {
			if (LpChannelExperiment.ChoiceShare <= 0 || rackStoreBuyers < 0 || rackStoreBuyers > d.rackUnitsTotal)
				throw new InvalidOperationException("Resume routed store buyers with their valid saved rack-choice treatment.");
			d.rackStoreBuyerUnitsTotal = rackStoreBuyers.Value;
		}
		if (arrival != null) {
			d.awaitingArrival = arrival.awaitingArrival; d.arrivalAge = arrival.arrivalAge;
			d.pendingLaunchStock = arrival.stock; d.pendingLaunchAwareness = arrival.awareness; d.pendingLaunchRadio = arrival.radio;
		}
		return d;
	}
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public RegionalArrivalSaveData arrival { get; set; }
}

public sealed class RegionalArrivalSaveData {
	public bool awaitingArrival { get; set; }
	public int arrivalAge { get; set; } = -1;
	public int stock { get; set; }
	public float awareness { get; set; }
	public float radio { get; set; }
}

/// <summary>A released player record: its base master data plus the durable runtime chart/sales/regional
/// state, so a reload resumes its chart run rather than starting it over.</summary>
public sealed class RuntimeRecordSaveData {
	public RecordSaveData Record { get; set; }
	public List<RegionalRecordSaveData> Regions { get; set; } = new();
	public int currentPosition { get; set; }
	public int lastWeekPosition { get; set; }
	public int peakPosition { get; set; }
	public int weeksOnChart { get; set; }
	public int weeksSinceRelease { get; set; }
	public int lastChartedAge { get; set; }
	public int lastSalesAboveRetirementFloorAge { get; set; }
	public int weeksInTopTen { get; set; }
	public int? recognitionTopTenWeeks { get; set; }
	public HashSet<string> recognitionBreakoutRegions { get; set; }
	public float? chartRecognitionRawCredited { get; set; }
	public int chartRecognitionLastSettledWeek { get; set; } = -1;
	public float? chartRecognitionRetainedCredit { get; set; }
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public bool recentCoverAtLaunch { get; set; }
	public int albumCareerPeak { get; set; }
	// --lp-hit-life-tail: how far a hit LP's fade has been slowed. Left out while zero, so older saves are unchanged.
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public float albumHitLifePausedWeeks { get; set; }
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
	public int albumHitLifeHeldWeeks { get; set; }
	public bool artistChartEntryCredited { get; set; }
	public bool artistTop40Credited { get; set; }
	public bool artistTop10Credited { get; set; }
	public bool artistNumberOneCredited { get; set; }
	public bool artistChartRunCompleted { get; set; }
	public bool culturalRunCompleted { get; set; }
	public bool landmarkPublished { get; set; }
	public int artistContractSequenceAtRelease { get; set; }
	public bool isBullet { get; set; }
	public bool isAnchor { get; set; }
	public float overallMomentum { get; set; }
	public int unitsThisWeek { get; set; }
	public int unitsPreviousWeek { get; set; }
	public int totalUnitsSold { get; set; }
	public int peakWeeklyUnits { get; set; }
	public int weeksSincePeakUnits { get; set; }
	public int organicUnitsThisWeek { get; set; }
	public int organicUnitsPreviousWeek { get; set; }
	public int peakOrganicUnits { get; set; }
	public float radioPanelShare { get; set; }
	public float lifetimeLabelNet { get; set; }
	public float sunkProductionCost { get; set; }
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public float? sunkMarketingCost { get; set; }
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public float? capitalRiskExpectedContribution { get; set; }
	// LabelPressingEconomics pressing book; absent on old saves, which load as an unopened book.
	public bool pressingBookOpened { get; set; }
	public int unitsPressed { get; set; }
	public int pressingBookSold { get; set; }
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public PhysicalInventoryState physicalInventory { get; set; }
	public bool revenueMemoryEligible { get; set; }
	public float releaseTimeExpectedNet { get; set; }
	public float releaseTimeOpportunityScale { get; set; }
	public int releaseMemoryWeek { get; set; }
	public float awareness { get; set; }
	public float momentum { get; set; }
	public float saturation { get; set; }
	public float radioHeat { get; set; }
	public float wordOfMouth { get; set; }
	public float artistHeat { get; set; }
	public int artistPreviousHits { get; set; }
	public float currentLabelPush { get; set; }
	public float totalLabelInvestment { get; set; }
	public float peakMomentum { get; set; }
	public int weeksPositive { get; set; }
	public int weeksNegative { get; set; }
	public bool isGrammyNominated { get; set; }
	public bool isGrammyWinner { get; set; }
	public int weeksOfGrammyBump { get; set; }
	public int initialLaunchStock { get; set; }
	public float perceivedQualityMultiplier { get; set; }
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public float? hitActFitFloorAtLaunch { get; set; }
	public float? actChartRecordAtLaunch { get; set; }
	// Regional sync §9u relive log; absent when off.
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public List<int> fitRelivePositions { get; set; }
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public List<float> fitReliveAwareness { get; set; }
	[System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
	public FanReleaseAudience fanAudience { get; set; }

	public static RuntimeRecordSaveData From(RecordRuntimeData r) => new() {
		Record = RecordSaveData.From(r.baseRecord),
		Regions = (r.regionalData ?? new Dictionary<string, RegionalRecordData>()).Values
			.Select(RegionalRecordSaveData.From).ToList(),
		currentPosition = r.currentPosition, lastWeekPosition = r.lastWeekPosition, peakPosition = r.peakPosition,
		weeksOnChart = r.weeksOnChart, weeksSinceRelease = r.weeksSinceRelease, lastChartedAge = r.lastChartedAge,
		lastSalesAboveRetirementFloorAge = r.lastSalesAboveRetirementFloorAge, weeksInTopTen = r.weeksInTopTen, albumCareerPeak = r.albumCareerPeak,
		albumHitLifePausedWeeks = r.albumHitLifePausedWeeks, albumHitLifeHeldWeeks = r.albumHitLifeHeldWeeks,
		recognitionTopTenWeeks = r.recognitionTopTenWeeks, recognitionBreakoutRegions = r.recognitionBreakoutRegions,
		chartRecognitionRawCredited = r.chartRecognitionRawCredited, chartRecognitionLastSettledWeek = r.chartRecognitionLastSettledWeek,
		chartRecognitionRetainedCredit = r.chartRecognitionRetainedCredit,
		recentCoverAtLaunch = r.recentCoverAtLaunch,
		artistChartEntryCredited = r.artistChartEntryCredited, artistTop40Credited = r.artistTop40Credited,
		artistTop10Credited = r.artistTop10Credited, artistNumberOneCredited = r.artistNumberOneCredited,
		artistChartRunCompleted = r.artistChartRunCompleted, culturalRunCompleted = r.culturalRunCompleted,
		landmarkPublished = r.landmarkPublished, artistContractSequenceAtRelease = r.artistContractSequenceAtRelease,
		isBullet = r.isBullet, isAnchor = r.isAnchor, overallMomentum = r.overallMomentum,
		unitsThisWeek = r.unitsThisWeek, unitsPreviousWeek = r.unitsPreviousWeek, totalUnitsSold = r.totalUnitsSold,
		peakWeeklyUnits = r.peakWeeklyUnits, weeksSincePeakUnits = r.weeksSincePeakUnits, radioPanelShare = r.radioPanelShare, organicUnitsThisWeek = r.organicUnitsThisWeek, organicUnitsPreviousWeek = r.organicUnitsPreviousWeek, peakOrganicUnits = r.peakOrganicUnits,
		lifetimeLabelNet = r.lifetimeLabelNet, sunkProductionCost = r.sunkProductionCost, sunkMarketingCost = r.sunkMarketingCost, revenueMemoryEligible = r.revenueMemoryEligible,
		capitalRiskExpectedContribution = r.capitalRiskExpectedContribution,
		pressingBookOpened = r.pressingBookOpened, unitsPressed = r.unitsPressed, pressingBookSold = r.pressingBookSold,
		physicalInventory = r.physicalInventory?.Copy(),
		releaseTimeExpectedNet = r.releaseTimeExpectedNet, releaseTimeOpportunityScale = r.releaseTimeOpportunityScale,
		releaseMemoryWeek = r.releaseMemoryWeek, awareness = r.awareness, momentum = r.momentum, saturation = r.saturation,
		radioHeat = r.radioHeat, wordOfMouth = r.wordOfMouth, artistHeat = r.artistHeat, artistPreviousHits = r.artistPreviousHits,
		currentLabelPush = r.currentLabelPush, totalLabelInvestment = r.totalLabelInvestment, peakMomentum = r.peakMomentum,
		weeksPositive = r.weeksPositive, weeksNegative = r.weeksNegative, isGrammyNominated = r.isGrammyNominated,
		isGrammyWinner = r.isGrammyWinner, weeksOfGrammyBump = r.weeksOfGrammyBump, initialLaunchStock = r.initialLaunchStock,
		perceivedQualityMultiplier = r.perceivedQualityMultiplier, hitActFitFloorAtLaunch = r.hitActFitFloorAtLaunch, actChartRecordAtLaunch = r.actChartRecordAtLaunch, fanAudience = r.fanAudience,
		fitRelivePositions = r.fitRelivePositions != null ? new List<int>(r.fitRelivePositions) : null,
		fitReliveAwareness = r.fitReliveAwareness != null ? new List<float>(r.fitReliveAwareness) : null
	};

	public RecordRuntimeData ToRuntime() {
		var runtime = new RecordRuntimeData(Record.ToRecord()) {
			anchorTierCredited = ActGenreAnchor.Tier(peakPosition, (ReleaseFormat)Record.format),
			currentPosition = currentPosition, lastWeekPosition = lastWeekPosition, peakPosition = peakPosition,
			weeksOnChart = weeksOnChart, weeksSinceRelease = weeksSinceRelease, lastChartedAge = lastChartedAge,
			lastSalesAboveRetirementFloorAge = lastSalesAboveRetirementFloorAge, weeksInTopTen = weeksInTopTen, albumCareerPeak = albumCareerPeak,
			albumHitLifePausedWeeks = albumHitLifePausedWeeks, albumHitLifeHeldWeeks = albumHitLifeHeldWeeks,
			recognitionTopTenWeeks = recognitionTopTenWeeks, recognitionBreakoutRegions = recognitionBreakoutRegions,
			chartRecognitionRawCredited = chartRecognitionRawCredited, chartRecognitionLastSettledWeek = chartRecognitionLastSettledWeek,
			chartRecognitionRetainedCredit = chartRecognitionRetainedCredit,
			recentCoverAtLaunch = recentCoverAtLaunch,
			artistChartEntryCredited = artistChartEntryCredited, artistTop40Credited = artistTop40Credited,
			artistTop10Credited = artistTop10Credited, artistNumberOneCredited = artistNumberOneCredited,
			artistChartRunCompleted = artistChartRunCompleted, culturalRunCompleted = culturalRunCompleted,
			landmarkPublished = landmarkPublished, artistContractSequenceAtRelease = artistContractSequenceAtRelease,
			isBullet = isBullet, isAnchor = isAnchor, overallMomentum = overallMomentum,
			unitsThisWeek = unitsThisWeek, unitsPreviousWeek = unitsPreviousWeek, totalUnitsSold = totalUnitsSold,
			peakWeeklyUnits = peakWeeklyUnits, weeksSincePeakUnits = weeksSincePeakUnits, radioPanelShare = radioPanelShare, organicUnitsThisWeek = organicUnitsThisWeek, organicUnitsPreviousWeek = organicUnitsPreviousWeek, peakOrganicUnits = peakOrganicUnits,
			lifetimeLabelNet = lifetimeLabelNet, sunkProductionCost = sunkProductionCost, sunkMarketingCost = sunkMarketingCost, revenueMemoryEligible = revenueMemoryEligible,
			capitalRiskExpectedContribution = capitalRiskExpectedContribution,
			pressingBookOpened = pressingBookOpened, unitsPressed = unitsPressed, pressingBookSold = pressingBookSold,
			physicalInventory = physicalInventory?.Copy(),
			releaseTimeExpectedNet = releaseTimeExpectedNet, releaseTimeOpportunityScale = releaseTimeOpportunityScale,
			releaseMemoryWeek = releaseMemoryWeek, awareness = awareness, momentum = momentum, saturation = saturation,
			radioHeat = radioHeat, wordOfMouth = wordOfMouth, artistHeat = artistHeat, artistPreviousHits = artistPreviousHits,
			currentLabelPush = currentLabelPush, totalLabelInvestment = totalLabelInvestment, peakMomentum = peakMomentum,
			weeksPositive = weeksPositive, weeksNegative = weeksNegative, isGrammyNominated = isGrammyNominated,
			isGrammyWinner = isGrammyWinner, weeksOfGrammyBump = weeksOfGrammyBump, initialLaunchStock = initialLaunchStock,
			perceivedQualityMultiplier = perceivedQualityMultiplier, hitActFitFloorAtLaunch = hitActFitFloorAtLaunch, actChartRecordAtLaunch = actChartRecordAtLaunch, fanAudience = fanAudience,
			fitRelivePositions = fitRelivePositions != null ? new List<int>(fitRelivePositions) : null,
			fitReliveAwareness = fitReliveAwareness != null ? new List<float>(fitReliveAwareness) : null
		};
		runtime.regionalData = (Regions ?? new List<RegionalRecordSaveData>())
			.ToDictionary(region => region.regionId, region => region.ToRegional(), StringComparer.Ordinal);
		return runtime;
	}
}

// ============================================================================
// THE DESK -- masters, releases, pressing, and the trunk.
// ============================================================================

public sealed class MasterSaveData {
	public StudioMasterHistory StudioHistory { get; set; }
	public RecordSaveData Record { get; set; }
	public string ArtistId { get; set; }
	public string SongTitle { get; set; }
	public float ProductionCost { get; set; }
	public int Year { get; set; }
	public int Month { get; set; }
	public int Day { get; set; }
	public bool Scheduled { get; set; }
	public bool Released { get; set; }

	public static MasterSaveData From(PlayerDesk.Master m) => new() {
		Record = RecordSaveData.From(m.Record), ArtistId = m.ArtistId, SongTitle = m.SongTitle,
		ProductionCost = m.ProductionCost, Year = m.Cut.year, Month = m.Cut.month, Day = m.Cut.day,
		Scheduled = m.Scheduled, Released = m.Released, StudioHistory = m.StudioHistory
	};

	public PlayerDesk.Master ToMaster() => new() {
		Record = Record.ToRecord(), ArtistId = ArtistId, SongTitle = SongTitle, ProductionCost = ProductionCost,
		Cut = new GameDate(Year, Month, Day), Scheduled = Scheduled, Released = Released, StudioHistory = StudioHistory
	};

	/// <summary>The master's stable key -- its record id -- used to re-link planned releases on load.</summary>
	public string Key => Record?.recordId;
}

public sealed class PlannedReleaseSaveData {
	public string ASideRecordId { get; set; }
	public string BSideRecordId { get; set; }
	public bool Dated { get; set; }
	public int Year { get; set; }
	public int Month { get; set; }
	public int Day { get; set; }
	public float MarketingBudget { get; set; }

	public static PlannedReleaseSaveData From(PlayerDesk.PlannedRelease p) => new() {
		ASideRecordId = p.Master?.Record?.recordId, BSideRecordId = p.BSide?.Record?.recordId,
		Dated = p.Dated, Year = p.Date.year, Month = p.Date.month, Day = p.Date.day, MarketingBudget = p.MarketingBudget
	};
}

public sealed class PressStockSaveData {
	public string RecordId { get; set; }
	public int Remaining { get; set; }
	// Promo mechanic directive §3.1: free-goods stock struck off the same run. Never sold, never
	// converts to/from Remaining.
	public int PromoRemaining { get; set; }
	public int TotalPressed { get; set; }
	public float TotalSpent { get; set; }
	public int BadCopies { get; set; }
	public TestPressingFault BadFault { get; set; }
	public bool BadNoted { get; set; }
}

public sealed class PressOrderSaveData {
	public string RecordId { get; set; }
	public int Quantity { get; set; }
	// How much of Quantity lands in PromoRemaining instead of Remaining on delivery (directive §3.1).
	public int PromoQuantity { get; set; }
	public float Cost { get; set; }
	public int OrderedYear { get; set; }
	public int OrderedMonth { get; set; }
	public int OrderedDay { get; set; }
	public int MailedYear { get; set; }
	public int MailedMonth { get; set; }
	public int MailedDay { get; set; }
	public int PlatingYear { get; set; }
	public int PlatingMonth { get; set; }
	public int PlatingDay { get; set; }
	public int QueueYear { get; set; }
	public int QueueMonth { get; set; }
	public int QueueDay { get; set; }
	public int ArrivesYear { get; set; }
	public int ArrivesMonth { get; set; }
	public int ArrivesDay { get; set; }
	// PlayerDesk.PlantDates.cs. Absent in older saves: no hidden slip and no test pressing.
	public int SlipDays { get; set; }
	public bool SlipForProof { get; set; }
	public bool LateNoted { get; set; }
	public int SampleDay { get; set; }
	public int SampleBy { get; set; }
	public bool SampleNoted { get; set; }
	public bool SampleHeard { get; set; }
	public TestPressingAnswer SampleAnswer { get; set; }
}

public sealed class ConsignmentLotSaveData {
	public string CityId { get; set; } // only meaningful on the legacy Consignment list -- unused nested under PlayerStopSaveData
	public string RecordId { get; set; }
	public int Remaining { get; set; }
	public int Placed { get; set; }
	public int DaysSinceRestock { get; set; }
	public bool RepeatOrderQueued { get; set; }
	public bool ConsignmentTerms { get; set; }
	// Directive §7: true when this lot's stock came out of the runner's carton, not the office's own --
	// ProcessTrunkDay reads it to route the day's sell-through through BookRunnerSale (commission taken).
	public bool RunnerSourced { get; set; }
	// Directive §9: a live window/counter card at this stop for this record. 0 = none running.
	public int WindowCardExpiresWeek { get; set; }
	// Dealer-margin-and-flip directive §4, R1: this lot has gone dead and the stop wants it back.
	public bool ReturnRequested { get; set; }
	// The sub-copy remainder of the lot's daily sell-through (PlayerDesk.ConsignmentLot.SellThroughCarry).
	// Under a copy by definition, but dropping it on every save/load would hand a reloading player a small
	// permanent refund of demand on every lot he holds.
	public float SellThroughCarry { get; set; }
}

/// <summary>Flat save record for one live <see cref="PlayerDesk.OneStopCartonSale"/> (directive §4, R2).</summary>
public sealed class OneStopCartonSaleSaveData {
	public string SaleId { get; set; }
	public string StopId { get; set; }
	public string RecordId { get; set; }
	public string ArtistId { get; set; }
	public int Quantity { get; set; }
	public int Returned { get; set; }
	public int ReturnableUnits { get; set; }
	public int SoldWeek { get; set; }
	public bool RepeatOrderQueued { get; set; }
	public int ExpiresWeek { get; set; }
	public bool WasCod { get; set; }
	public float GrossTotal { get; set; }
	public float RecoupedTotal { get; set; }
	public float RoyaltyPaidTotal { get; set; }
	public float MechanicalTotal { get; set; }

	public static OneStopCartonSaleSaveData From(PlayerDesk.OneStopCartonSale s) => new() {
		SaleId = s.SaleId, StopId = s.StopId, RecordId = s.RecordId, ArtistId = s.ArtistId,
		Quantity = s.Quantity, Returned = s.Returned, ReturnableUnits = s.ReturnableUnits,
		SoldWeek = s.SoldWeek, ExpiresWeek = s.ExpiresWeek, WasCod = s.WasCod, RepeatOrderQueued = s.RepeatOrderQueued,
		GrossTotal = s.GrossTotal, RecoupedTotal = s.RecoupedTotal,
		RoyaltyPaidTotal = s.RoyaltyPaidTotal, MechanicalTotal = s.MechanicalTotal,
	};

	public PlayerDesk.OneStopCartonSale ToSale() => new() {
		SaleId = SaleId, StopId = StopId, RecordId = RecordId, ArtistId = ArtistId,
		Quantity = Quantity, Returned = Returned, ReturnableUnits = ReturnableUnits,
		SoldWeek = SoldWeek, ExpiresWeek = ExpiresWeek, WasCod = WasCod, RepeatOrderQueued = RepeatOrderQueued,
		GrossTotal = GrossTotal, RecoupedTotal = RecoupedTotal,
		RoyaltyPaidTotal = RoyaltyPaidTotal, MechanicalTotal = MechanicalTotal,
	};
}

public sealed class PlayerStopSaveData {
	public string StopId { get; set; }
	public PlayerDesk.ShopStockReport StockReport { get; set; }
	public float Relationship { get; set; }
	public int LastVisitWeek { get; set; }
	public float OpenBalance { get; set; }
	public float StatementDue { get; set; }
	public int MissedCallStreak { get; set; }
	public List<ConsignmentLotSaveData> OnHand { get; set; } = new();
	// Once-a-day pitch/consign gate (0/0/0 = never approached).
	public int LastApproachYear { get; set; }
	public int LastApproachMonth { get; set; }
	public int LastApproachDay { get; set; }
	// Titles this stop has passed on COD; stays passed until GenerateInboundCalls clears it.
	public List<string> PassedRecordIds { get; set; } = new();
	// Subset of PassedRecordIds where the clerk explicitly invited a return once the record has airplay.
	public List<string> AirplayPassRecordIds { get; set; } = new();
	// Record shop exchange catalog state (bounded cooldown ring + last clerk quote).
	public List<string> RecentDialogueIds { get; set; } = new();
	public string LastStockLine { get; set; }
	public int LastStockLineDay { get; set; } = -1;
	// One-stop counterparties only (directive §6).
	public bool OneStopUnlocked { get; set; }
	public bool OneStopTrusted { get; set; }
	// Shop only (directive §7.3): permanently burned after a hype-the-count detection.
	public bool HypeBurned { get; set; }
	// Venue only: how much of the room's crowd already bought each title off the table (absent in older saves).
	public List<TableCrowdSaveData> TableCrowds { get; set; } = new();
}

public sealed class TableCrowdSaveData {
	public string RecordId { get; set; }
	public float Bought { get; set; }
	public int Year { get; set; }
	public int Month { get; set; }
	public int Day { get; set; }
}

public sealed class InboundCallSaveData {
	public string ReferringStopId { get; set; }
	public string StopId { get; set; }
	public string RecordId { get; set; }
	public int Week { get; set; }
	public int RequestedQty { get; set; }
	public int Reason { get; set; }
	public int ExpiresWeek { get; set; }
	public bool ConsignmentTerms { get; set; }
	public bool RepeatOrder { get; set; }
	public int ReservedCopies { get; set; }
	public int DispatchedCopies { get; set; }
}
