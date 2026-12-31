using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// The material-source decision (Publishing & Cover-Song Phase 1). For each AI release it chooses
/// among artist-written / professional / cover-standard / cover-recent-hit / traditional material,
/// weighted by the decade transition (self-written rises through the 60s; soul/teen/bubblegum stay
/// manufactured late) and by artist/label/economics. Produces a <see cref="SelectedSongMaterial"/>
/// that the application service stamps onto the Record.
///
/// DETERMINISM: this service draws NOTHING from the global GD stream. Every stochastic choice comes
/// from a pure stable hash over (artistId, recordId, year, salt) -- mirrors ScoutingPerception. If it
/// used GameRandom.RandRange it would shift the whole downstream RNG schedule and the material effect could
/// not be isolated from a full reshuffle. Chart outcomes change (material now shapes hook/originality)
/// but the change is attributable and replay-stable. See SimTools/PublishingCoverSongDirective.md.
/// </summary>
public static class SongMaterialSelectionService {
	// Read-only observation hook. No subscriber in ordinary gameplay; legacy decisions remain unchanged.
	public static event System.Action<PolarMaterialCandidateObservation> OnPolarCandidate;
	private static void Observe(SimulatedArtist artist, Record record, SongComposition song, Genre genre, int year, string phase, string source, string referenceId = null) {
		if (OnPolarCandidate == null) return;
		if (PolarSongBehavior.UsePolarFitSelection && song != null && referenceId == null) referenceId = PolarSongBehavior.Reference(song, year)?.masterId;
		OnPolarCandidate.Invoke(new PolarMaterialCandidateObservation(artist, record, song, genre, year, phase, source, referenceId));
	}
	public static bool Enabled = true;
	// Optional audit observer; decision counters never feed back into selection.
	public static event System.Action<SimulatedArtist, Record, string> OnRefusalAvoidance;
	public static event System.Action<SimulatedArtist, Record, SelectedSongMaterial, string> OnMasterAssignment;
	internal static void ObserveMasterAssignment(SimulatedArtist artist, Record key, SelectedSongMaterial material, string kind) =>
		OnMasterAssignment?.Invoke(artist, key, material, kind);
	private static bool EmptySongbook(SimulatedArtist artist) => PlayerDesk.Instance == null ||
		(PlayerDesk.Instance.RepertoireFor(artist.artistId).Count == 0 && !PlayerDesk.Instance.SongsFor(artist.artistId).Any());
	private static bool Rejected(SelectedSongMaterial material, SimulatedArtist artist, Record record, Genre genre, int year, AILabel label) {
		if (!PolarSongBehavior.UsePolarFitSelection || record.format == ReleaseFormat.Album || label?.isPlayerOwned == true || material?.Song == null) return false;
		PolarSongBehavior.Prepare(material, artist, record, genre, year, label);
		if (!PolarSongBehavior.Refuses(material.PolarProposal.fit, artist, EmptySongbook(artist))) return false;
		OnRefusalAvoidance?.Invoke(artist, record, "excluded");
		return true;
	}
	// A live-set refusal test only needs a key (id and genre). Record is a Godot Resource, so building one per
	// candidate song made thousands of native objects a week for the finalizer to dispose. The callees read the key
	// and keep nothing, so one scratch record is reused.
	private static Record liveKey;
	internal static Record LiveKey(string recordId, Genre genre) {
		liveKey ??= new Record();
		liveKey.recordId = recordId;
		liveKey.primaryGenre = genre;
		return liveKey;
	}
	private static bool RejectedSample(SongComposition song, SimulatedArtist artist, Record record, int year, bool professional = false) {
		if (!PolarSongBehavior.UsePolarFitSelection || record.format == ReleaseFormat.Album) return false;
		var label = ChartManager.Instance?.GetLabelById(artist.labelId);
		if (label?.isPlayerOwned == true) return false;
		return Rejected(new SelectedSongMaterial { Song = song, IsCover = !professional }, artist, record, record.primaryGenre, year, label);
	}

	// How many catalog songs to sample per source (bounded cost -- never scan the whole catalog).
	private const int CatalogSampleSize = 6;

	public static SelectedSongMaterial ChooseMaterial(
		AILabel label, SimulatedArtist artist, Record record, Genre genre, int year, int chartWeek,
		SongMaterialSource? forcedSource = null, bool forcedOnly = false
	) {
		using var timingScope = SimulationPerformanceProfiler.Measure(SimulationPerformanceProfiler.Phase.MaterialSelection);
		using var materialEvaluation = PolarSongBehavior.EvaluateMaterial();
		// AlbumMaterialPlan (§15): an album slot may dictate the source (pick the song WITHIN it, don't
		// re-roll the source). Empty pool -> fall through to the normal mix so a slot is never starved.
		if (forcedSource.HasValue) {
			MaterialCandidate forced = BuildForSource(forcedSource.Value, label, artist, record, genre, year, chartWeek);
			if (forced?.Material?.Song != null && !Rejected(forced.Material, artist, record, genre, year, label) && AcquireProfessional(forced.Material, label, artist)
				&& (!WriterSongStock.Enabled || WriterSongStock.Claim(forced.Material.Song, artist, record.recordId, year))) {
				if (OnPolarCandidate != null) Observe(artist, record, forced.Material.Song, genre, year, "forced", forced.Material.Source.ToString(), forced.Material.OriginalRecordId);
				var prepared = PolarSongBehavior.Prepare(forced.Material, artist, record, genre, year, label);
				RepertoireInfluenceService.OnSelected(prepared, artist, record, year);
				return prepared;
			}
			// A caller that needs exactly this source (a project's own session) treats a refusal as no material.
			if (forcedOnly) return null;
		}
		var candidates = new List<MaterialCandidate>();

		var artistWritten = BuildArtistWritten(label, artist, record, genre, year);
		// --writer-song-stock: an act whose writers have nothing finished brings no original to the choice.
		if (artistWritten != null) candidates.Add(artistWritten);
		AddIfPositive(candidates, BuildProfessional(label, artist, record, genre, year));
		AddIfPositive(candidates, BuildStandardCover(label, artist, record, genre, year));
		AddIfPositive(candidates, BuildRecentHitCover(label, artist, record, genre, year, chartWeek));
		AddIfPositive(candidates, BuildTraditional(label, artist, record, genre, year));
		if (PolarSongBehavior.UsePolarFitSelection && label?.isPlayerOwned != true) {
			candidates.RemoveAll(c => Rejected(c.Material, artist, record, genre, year, label));
			if (candidates.Count == 0) { OnRefusalAvoidance?.Invoke(artist, record, "unfilled"); return null; }
		}

		if (candidates.Count == 0) return artistWritten?.Material;
		foreach (var candidate in candidates) {
			if (PolarSongBehavior.UsePolarFitSelection) {
				PolarSongBehavior.Prepare(candidate.Material, artist, record, genre, year, label);
				candidate.Score = SourceMix(candidate.Material.Source, genre, year, artist.primaryGenre) * PolarSongBehavior.SelectionScore(candidate.Material.PolarProposal.fit);
			}
			if (artist.projectSound != null) candidate.Score *= ActCollaborators.Preference(artist, candidate.Material.Song) * ActPersona.Preference(artist.projectSound,
				candidate.Material.PolarProposal?.taxonomy ?? candidate.Material.Song.demoTaxonomy,
				candidate.Material.Source, candidate.Material.Song.commercialHook);
			// --self-writing-craft-gate: a weak writer is handed songs. Off: multiplier 1.
			if (candidate.Material.Source == SongMaterialSource.ArtistWritten && record.format != ReleaseFormat.Album && label?.isPlayerOwned != true)
				candidate.Score *= SelfWritingCraftGate.Multiplier(ArtistWriterCraft(artist));
			if (OnPolarCandidate != null) Observe(artist, record, candidate.Material.Song, genre, year, "source", candidate.Material.Source.ToString(), candidate.Material.OriginalRecordId);
		}
		var selected = WeightedPick(candidates, artist, record, year);
		if (!AcquireProfessional(selected, label, artist)) selected = artistWritten?.Material;
		// --writer-song-stock: only the chosen original is registered and held for this master; nothing is spent here.
		if (WriterSongStock.Enabled && (selected == null || !WriterSongStock.Claim(selected.Song, artist, record.recordId, year))) return null;
		if (OnPolarCandidate != null) Observe(artist, record, selected.Song, genre, year, "selected", selected.Source.ToString(), selected.OriginalRecordId);
		RepertoireInfluenceService.OnSelected(selected, artist, record, year);
		return selected;
	}

	private static void AddIfPositive(List<MaterialCandidate> list, MaterialCandidate c) {
		if (c != null && c.Material?.Song != null && c.Score > 0f) list.Add(c);
	}

	/// <summary>
	/// Builds cover material for one <b>specific</b> song, rather than sampling the source's pool. This
	/// is the player path: an act cuts a particular number out of the set the player heard it play. The
	/// source is inferred from the song (standard / recent hit / traditional) and the same interpretation
	/// and arrangement helpers the AI uses shape the read, so a player cover and an AI cover are the same
	/// object to the chart and the settlement.
	/// </summary>
	public static SelectedSongMaterial BuildCoverForSong(
		SimulatedArtist artist, Record record, SongComposition song, Genre genre, int year, string referenceId = null
	) {
		if (song == null) return null;
		if (ProfessionalWritingMarket.NeedsFirstRecordingLicense(song)) {
			var owner = ChartManager.Instance?.GetLabelById(artist.labelId);
			return owner == null ? null : BuildProfessionalForSong(owner.tier, artist, record, song, genre, year);
		}
		float familiarity = song.GetFamiliarityForYear(year);
		float artistFit = InterpretationFit(artist, song, genre);
		SongMaterialSource source =
			(song.isTraditional || LiveRepertoire.AuditPhase<5) && song.isPublicDomain ? SongMaterialSource.TraditionalPublicDomain
			: song.isTraditional ? SongMaterialSource.AdaptedTraditional
			: RepertoireProvenance.GameplayStandard(song,year) ? SongMaterialSource.CoverStandard
			: SongMaterialSource.CoverRecentHit;
		int last = song.recordings.Count - 1;
		if (OnPolarCandidate != null) Observe(artist, record, song, genre, year, "player-cover", source.ToString(), last >= 0 ? song.recordings[last].recordId : null);
		var material = new SelectedSongMaterial {
			Song = song, Source = source, IsCover = true,
			OriginalRecordId = last >= 0 ? song.recordings[last].recordId : null,
			OriginalArtistId = last >= 0 ? song.recordings[last].artistId : null,
			ExpectedHook = Mathf.Clamp(song.commercialHook * 0.8f + artistFit * 0.15f, 0f, 1f),
			ExpectedCompositionQuality = song.compositionQuality, ExpectedLyricQuality = song.lyricQuality,
			FamiliarityAtRelease = familiarity,
			ArrangementOriginality = ArrangementOriginality(artist, record, year, "playercover"),
			ProfessionalPolish = 0f, ArtistIdentityFit = Mathf.Clamp(artistFit * 0.6f, 0f, 1f)
		};
		if (PolarSongBehavior.UsePolarFitSelection) material.OriginalRecordId = referenceId;
		return PolarSongBehavior.Prepare(material, artist, record, genre, year);
	}

	/// <summary>Build professional material for a SPECIFIC pre-commissioned song, so a song the player
	/// commissioned and had delivered records as the professional song it is -- not re-sampled blind at the
	/// studio. Mirrors <see cref="BuildProfessional"/>'s expectations for a fixed composition. Pure: no GD
	/// draw, so it is safe to call from the player desk without perturbing the AI RNG schedule.</summary>
	public static SelectedSongMaterial BuildProfessionalForSong(
		LabelTier tier, SimulatedArtist artist, Record record, SongComposition song, Genre genre, int year
	) {
		if (song == null) return null;
		if (ProfessionalWritingMarket.Enabled && !ProfessionalWritingMarket.TryLicense(song,
			ChartManager.Instance?.GetLabelById(artist.labelId), artist, out _)) return null;
		float labelAccess = tier switch {
			LabelTier.Major => 0.90f, LabelTier.MidTier => 0.65f, LabelTier.Boutique => 0.50f,
			LabelTier.Independent => 0.38f, LabelTier.Small => 0.25f, _ => 0.35f
		};
		float polish = Mathf.Clamp(song.compositionQuality * 0.7f + labelAccess * 0.3f, 0f, 1f);
		float hook = Mathf.Clamp(song.commercialHook * 0.85f + polish * 0.10f, 0f, 1f);
		var material = new SelectedSongMaterial {
			Song = song, Source = SongMaterialSource.ExternalProfessional, IsCover = false,
			ExpectedHook = hook, ExpectedCompositionQuality = song.compositionQuality, ExpectedLyricQuality = song.lyricQuality,
			FamiliarityAtRelease = 0f, ArrangementOriginality = Mathf.Clamp(song.originality * 0.65f, 0f, 1f),
			ProfessionalPolish = polish, ArtistIdentityFit = 0.30f
		};
		return PolarSongBehavior.Prepare(material, artist, record, genre, year);
	}

	/// <summary>Build artist-written material for a SPECIFIC composition the act already has (Release Judgement 2A: a song
	/// from its shortlist, authored once). Mirrors <see cref="BuildArtistWritten"/>'s expectations for a fixed song, so the
	/// realization is the single path's and nothing about the song is re-drawn. Pure: no GD draw.</summary>
	internal static SelectedSongMaterial BuildArtistOriginalForSong(
		AILabel label, SimulatedArtist artist, Record record, SongComposition song, Genre genre, int year
	) {
		if (song == null) return null;
		float eraWeight = GetArtistWrittenEraWeight(genre, year);
		var material = new SelectedSongMaterial {
			Song = song, Source = SongMaterialSource.ArtistWritten, IsCover = false,
			ExpectedHook = song.commercialHook, ExpectedCompositionQuality = song.compositionQuality, ExpectedLyricQuality = song.lyricQuality,
			FamiliarityAtRelease = 0f, ArrangementOriginality = song.originality, ProfessionalPolish = 0f,
			ArtistIdentityFit = Mathf.Clamp(0.45f + ArtistWriterCraft(artist) * 0.40f + eraWeight * 0.15f, 0f, 1f)
		};
		return PolarSongBehavior.Prepare(material, artist, record, genre, year, label);
	}

	// Build only the candidate for one dictated source (AlbumMaterialPlan forced-source path).
	private static MaterialCandidate BuildForSource(
		SongMaterialSource src, AILabel label, SimulatedArtist artist, Record record, Genre genre, int year, int chartWeek
	) => src switch {
		SongMaterialSource.ArtistWritten => BuildArtistWritten(label, artist, record, genre, year),
		SongMaterialSource.ExternalProfessional or SongMaterialSource.LabelStaffWriter
			or SongMaterialSource.ArtistCowrittenWithProfessional => BuildProfessional(label, artist, record, genre, year),
		SongMaterialSource.CoverStandard or SongMaterialSource.CoverCatalogSong => BuildStandardCover(label, artist, record, genre, year),
		SongMaterialSource.CoverRecentHit => BuildRecentHitCover(label, artist, record, genre, year, chartWeek),
		SongMaterialSource.TraditionalPublicDomain or SongMaterialSource.AdaptedTraditional => BuildTraditional(label, artist, record, genre, year),
		_ => null
	};

	/// <summary>The calibrated source-mix shares for a genre/year (Anchor prior, normalized), exposed so
	/// AlbumMaterialPlan builds an album's whole-LP plan from the same decade curve the singles follow.</summary>
	public static SourceShares GetSourceMixShares(Genre genre, int year, Genre? actGenre = null, bool album = false) {
		float aw = SourceMix(SongMaterialSource.ArtistWritten, genre, year, actGenre, album);
		float pro = SourceMix(SongMaterialSource.ExternalProfessional, genre, year, actGenre, album);
		float std = SourceMix(SongMaterialSource.CoverStandard, genre, year, actGenre, album);
		float hit = SourceMix(SongMaterialSource.CoverRecentHit, genre, year, actGenre, album);
		float trad = SourceMix(SongMaterialSource.TraditionalPublicDomain, genre, year, actGenre, album);
		float sum = aw + pro + std + hit + trad;
		if (sum <= 0f) return new SourceShares { Aw = 1f };
		return new SourceShares { Aw = aw / sum, Pro = pro / sum, Std = std / sum, Hit = hit / sum, Trad = trad / sum };
	}

	// ---- Candidate builders ------------------------------------------------------------------
	private static bool AcquireProfessional(SelectedSongMaterial material, AILabel label, SimulatedArtist artist) {
		if (material?.Song == null || material.Song.originKind != SongOriginKind.ProfessionalOffice ||
			material.IsCover && !ProfessionalWritingMarket.NeedsFirstRecordingLicense(material.Song)) return true;
		if (!ProfessionalWritingMarket.TryLicense(material.Song, label, artist, out _)) return false;
		if (ProfessionalWritingMarket.Enabled && material.IsCover) {
			material.IsCover = false; material.Source = SongMaterialSource.ExternalProfessional;
		}
		return true;
	}

	private static MaterialCandidate BuildArtistWritten(
		AILabel label, SimulatedArtist artist, Record record, Genre genre, int year
	) {
		// An LP record's own material is an identity stamp, not a track: its originals are the track slots, which do read
		// the book (their keys are Single-format synthetic records, so this keys off the LP record itself).
		if (WriterSongStock.Enabled && record.format != ReleaseFormat.Album) return BuildBookOriginal(label, artist, record, genre, year);
		float eraWeight = GetArtistWrittenEraWeight(genre, year);
		float writerCraft = ArtistWriterCraft(artist);
		float noise = (StableUnit(artist.artistId, record.recordId, year, "artwrite") - 0.5f) * 0.10f;
		// Phase 4c: the team that will be credited, scored against its lead (zero shift for a lone writer).
		TeamWritingService.Crafts team = TeamWritingService.ForArtistOriginal(artist, record.recordId, year);
		float compositionQuality = Mathf.Clamp(writerCraft * 0.80f + eraWeight * 0.10f + noise +
			TeamWritingService.TeamCraftWeight * team.Melody, 0f, 1f);
		float hook = ArtistWrittenHookScale.Hook(compositionQuality, writerCraft, noise, record.hookStrength,
			TeamWritingService.TeamCraftWeight * team.Hook);
		float lyric = Mathf.Clamp(writerCraft * 0.70f + eraWeight * 0.10f + TeamWritingService.TeamCraftWeight * team.Lyric, 0f, 1f);
		float originality = Mathf.Clamp(artist.members.Count > 0 ? (ActPersona.Enabled ? ActPersona.WriterCreativity(artist) : artist.members[0].creativity) * 0.6f + 0.2f : 0.4f, 0f, 1f);

		SongComposition song = CompositionCatalogService.CreateArtistOriginal(
			record, artist, label, genre, year, compositionQuality, hook, lyric, originality);

		var material = new SelectedSongMaterial {
			Song = song, Source = SongMaterialSource.ArtistWritten, IsCover = false,
			ExpectedHook = hook, ExpectedCompositionQuality = compositionQuality, ExpectedLyricQuality = lyric,
			FamiliarityAtRelease = 0f, ArrangementOriginality = originality, ProfessionalPolish = 0f,
			ArtistIdentityFit = Mathf.Clamp(0.45f + writerCraft * 0.40f + eraWeight * 0.15f, 0f, 1f)
		};
		// Source-mix prior x craft. Ambitious/roots acts tilt toward self-writing via the external
		// penalty on the other candidates, and a self-contained band writes more competitively.
		float score = SourceMix(SongMaterialSource.ArtistWritten, genre, year) * (0.55f + 0.45f * writerCraft);
		return new MaterialCandidate { Material = material, Score = Mathf.Max(score, 0.001f) };
	}

	/// <summary>--writer-song-stock: the act's best finished, unspent book song with its fixed traits, unregistered until
	/// chosen; null when its writers have nothing finished (no song on demand).</summary>
	private static MaterialCandidate BuildBookOriginal(AILabel label, SimulatedArtist artist, Record record, Genre genre, int year) {
		// An LP track slot (the call path says so, not the synthetic record's format) leaves the best songs for singles.
		BookSong book = WriterSongStock.Best(artist, skip: ProfessionalSongBalance.ChoosingAlbumFiller ? WriterSongStock.LpSingleReserve : 0);
		if (book == null) return null;
		SongComposition song = WriterSongStock.Preview(book, record, artist, label, year);
		if (song.originYear > year) return null;
		float eraWeight = GetArtistWrittenEraWeight(genre, year);
		float writerCraft = ArtistWriterCraft(artist);
		var material = new SelectedSongMaterial {
			Song = song, Source = SongMaterialSource.ArtistWritten, IsCover = false,
			ExpectedHook = song.commercialHook, ExpectedCompositionQuality = song.compositionQuality, ExpectedLyricQuality = song.lyricQuality,
			FamiliarityAtRelease = 0f, ArrangementOriginality = song.originality, ProfessionalPolish = 0f,
			ArtistIdentityFit = Mathf.Clamp(0.45f + writerCraft * 0.40f + eraWeight * 0.15f, 0f, 1f)
		};
		float score = SourceMix(SongMaterialSource.ArtistWritten, genre, year) * (0.55f + 0.45f * writerCraft);
		return new MaterialCandidate { Material = material, Score = Mathf.Max(score, 0.001f) };
	}

	private static MaterialCandidate BuildProfessional(
		AILabel label, SimulatedArtist artist, Record record, Genre genre, int year
	) {
		float availability = GetProfessionalMaterialAvailability(genre, year);
		if (availability <= 0.01f) return null;
		SongComposition owned = ProfessionalWritingMarket.OwnedDelivery(label, artist);
		if (owned?.originYear > year) owned = null;
		if (owned == null && ProfessionalWritingMarket.Enabled && ProfessionalSongBalance.SparesFreshDemos) return null;
		SongComposition song = owned ?? SampleBest(ProfessionalSongBalance.OwnGenreFirst(ProfessionalWritingMarket.Visible(RockHitOfficePlacement.Visible(
				PublisherPitchOrder.Visible(CompositionCatalogService.GetProfessionalForAct(genre), label), label), label, artist, genre), genre),
			artist, record, year, "pro", null);
		if (song == null) return null;

		float labelAccess = label.tier switch {
			LabelTier.Major => 0.90f, LabelTier.MidTier => 0.65f, LabelTier.Boutique => 0.50f,
			LabelTier.Independent => 0.38f, LabelTier.Small => 0.25f, _ => 0.35f
		};
		float artistNeedsSong = Mathf.Clamp(1f - artist.songwritingAbility, 0f, 1f);
		float commercialNeed = CommercialNeed(artist.careerState);
		float polish = Mathf.Clamp(song.compositionQuality * 0.7f + labelAccess * 0.3f, 0f, 1f);
		float hook = Mathf.Clamp(song.commercialHook * 0.85f + polish * 0.10f, 0f, 1f);

		// Better labels/needier acts get slightly more of the professional share; ambitious acts less.
		float readHook = ProfessionalWritingMarket.Enabled ? ProfessionalWritingMarket.DemoRead(song, label, "hook") : song.commercialHook;
		float readCraft = ProfessionalWritingMarket.Enabled ? ProfessionalWritingMarket.DemoRead(song, label) : song.compositionQuality;
		float q = Mathf.Clamp(readHook * 0.5f + readCraft * 0.2f + labelAccess * 0.15f
			+ artistNeedsSong * 0.1f + commercialNeed * 0.05f, 0f, 1f);
		float score = SourceMix(SongMaterialSource.ExternalProfessional, genre, year)
			* (0.55f + 0.45f * q) * (1f - ExternalPenalty(artist));

		var material = new SelectedSongMaterial {
			Song = song,
			Source = SongMaterialSource.ExternalProfessional, IsCover = false,
			ExpectedHook = hook, ExpectedCompositionQuality = song.compositionQuality, ExpectedLyricQuality = song.lyricQuality,
			FamiliarityAtRelease = 0f, ArrangementOriginality = Mathf.Clamp(song.originality * 0.65f, 0f, 1f),
			ProfessionalPolish = polish, ArtistIdentityFit = 0.30f
		};
		return new MaterialCandidate { Material = material, Score = score };
	}

	private static MaterialCandidate BuildStandardCover(
		AILabel label, SimulatedArtist artist, Record record, Genre genre, int year
	) {
		float pref = GetCoverStandardPreference(genre, year);
		if (pref <= 0.01f) return null;
		SongComposition song = SampleBestAcross(artist, record, year, "std",
			StandardPoolsFor(genre,year), false, out float sampled);
		SongComposition carried = CarriedCover(artist, record, genre, year, false, sampled, out var carrier, out var carrierPerson);
		song = carried ?? song;
		if (song == null) return null;

		float familiarity = song.GetFamiliarityForYear(year);
		float artistFit = InterpretationFit(artist, song, genre);
		float q = Mathf.Clamp(song.compositionQuality * 0.4f + song.standardDurability * 0.25f
			+ familiarity * 0.2f + artistFit * 0.15f, 0f, 1f);
		float score = SourceMix(SongMaterialSource.CoverStandard, genre, year) * (0.55f + 0.45f * q);

		var material = new SelectedSongMaterial {
			Song = song, Source = SongMaterialSource.CoverStandard, IsCover = true,
			ExpectedHook = Mathf.Clamp(song.commercialHook * 0.8f + artistFit * 0.15f, 0f, 1f),
			ExpectedCompositionQuality = song.compositionQuality, ExpectedLyricQuality = song.lyricQuality,
			FamiliarityAtRelease = familiarity,
			ArrangementOriginality = ArrangementOriginality(artist, record, year, "stdarr"),
			ProfessionalPolish = 0f, ArtistIdentityFit = Mathf.Clamp(artistFit * 0.6f, 0f, 1f)
		};
		if (carried != null) RepertoireInfluenceService.MarkCarried(material, carrier, carrierPerson, artist, record, year);
		return new MaterialCandidate { Material = material, Score = score };
	}

	private static MaterialCandidate BuildRecentHitCover(
		AILabel label, SimulatedArtist artist, Record record, Genre genre, int year, int chartWeek
	) {
		// Coverable hits: pre-game recent hits (1955-59) plus in-game hits (Phase 4), across adjacent
		// families so a rock act can cover a recent R&B hit.
		SongComposition song = SampleBestAcross(artist, record, year, "hit", HitPoolsFor(genre), true, out float sampled);
		SongComposition carried = CarriedCover(artist, record, genre, year, true, sampled, out var carrier, out var carrierPerson);
		song = carried ?? song;
		if (song == null) return null;

		float familiarity = song.GetFamiliarityForYear(year);
		float artistFit = InterpretationFit(artist, song, genre);
		float q = Mathf.Clamp(song.commercialHook * 0.45f + familiarity * 0.35f + artistFit * 0.2f, 0f, 1f);
		// Cover fatigue + definitive-version shadow are applied INSIDE the sampler (which hit gets covered),
		// NOT here -- the source-mix prior must still govern the recent-hit-cover SHARE, or the whole bucket
		// collapses as pre-game hits accumulate recordings. Fatigue only spreads covers off worn / definitive
		// songs and damps the 3rd/4th cover of a given one.
		float score = SourceMix(SongMaterialSource.CoverRecentHit, genre, year)
			* (0.55f + 0.45f * q) * (1f - ExternalPenalty(artist));

		var material = new SelectedSongMaterial {
			Song = song, Source = SongMaterialSource.CoverRecentHit, IsCover = true,
			OriginalRecordId = song.recordings.Count > 0 ? song.recordings[song.recordings.Count - 1].recordId : null,
			OriginalArtistId = song.recordings.Count > 0 ? song.recordings[song.recordings.Count - 1].artistId : null,
			ExpectedHook = Mathf.Clamp(song.commercialHook * 0.85f + artistFit * 0.10f, 0f, 1f),
			ExpectedCompositionQuality = song.compositionQuality, ExpectedLyricQuality = song.lyricQuality,
			FamiliarityAtRelease = familiarity,
			ArrangementOriginality = ArrangementOriginality(artist, record, year, "hitarr"),
			ProfessionalPolish = 0f, ArtistIdentityFit = Mathf.Clamp(artistFit * 0.5f, 0f, 1f)
		};
		if (carried != null) RepertoireInfluenceService.MarkCarried(material, carrier, carrierPerson, artist, record, year);
		return new MaterialCandidate { Material = material, Score = score };
	}

	private static MaterialCandidate BuildTraditional(
		AILabel label, SimulatedArtist artist, Record record, Genre genre, int year
	) {
		SongComposition song = SampleBestAcross(artist, record, year, "trad",
			TraditionalPoolsFor(genre));
		if (song == null) return null;

		float artistFit = InterpretationFit(artist, song, genre);
		bool pd = song.isPublicDomain;
		float q = Mathf.Clamp(song.compositionQuality * 0.4f + song.standardDurability * 0.2f + artistFit * 0.25f, 0f, 1f);
		float score = SourceMix(pd ? SongMaterialSource.TraditionalPublicDomain : SongMaterialSource.AdaptedTraditional, genre, year)
			* (0.55f + 0.45f * q);
		var material = new SelectedSongMaterial {
			Song = song, IsCover = true,
			Source = pd ? SongMaterialSource.TraditionalPublicDomain : SongMaterialSource.AdaptedTraditional,
			ExpectedHook = Mathf.Clamp(song.commercialHook * 0.75f + artistFit * 0.15f, 0f, 1f),
			ExpectedCompositionQuality = song.compositionQuality, ExpectedLyricQuality = song.lyricQuality,
			FamiliarityAtRelease = song.GetFamiliarityForYear(year),
			ArrangementOriginality = ArrangementOriginality(artist, record, year, "tradarr"),
			ProfessionalPolish = 0f, ArtistIdentityFit = Mathf.Clamp(artistFit * 0.55f, 0f, 1f)
		};
		return new MaterialCandidate { Material = material, Score = score };
	}

	// ---- Era / genre weight functions (the decade transition) --------------------------------

	private static float SmoothYear(float start, float end, int year) {
		float t = Mathf.Clamp((year - start) / Mathf.Max(0.001f, end - start), 0f, 1f);
		return t * t * (3f - 2f * t);
	}

	public static float GetArtistWrittenEraWeight(Genre genre, int year) {
		float rise = SmoothYear(1962f, 1968f, year);
		float genreMultiplier = genre switch {
			Genre.Folk or Genre.FolkRock or Genre.SingerSongwriter or Genre.ContemporaryFolk => 1.15f,
			Genre.RockAndRoll or Genre.GarageRock or Genre.PsychedelicRock or Genre.Psychedelic
				or Genre.AcidRock or Genre.BluesRock => 1.05f,
			Genre.Country => 0.55f,
			Genre.Soul or Genre.Motown or Genre.RnB => 0.45f,
			Genre.TeenPop or Genre.TraditionalPop or Genre.EasyListening or Genre.GirlGroup or Genre.Bubblegum => 0.25f,
			_ => 0.50f
		};
		return Mathf.Clamp((0.18f + 0.62f * rise) * genreMultiplier, 0f, 1f);
	}

	public static float GetProfessionalMaterialAvailability(Genre genre, int year) {
		float brillPeak = Mathf.Exp(-Mathf.Pow((year - 1963.0f) / 3.2f, 2f));
		float lateBubblegum = SmoothYear(1966f, 1969f, year) * 0.35f;
		return genre switch {
			Genre.TeenPop or Genre.GirlGroup => Mathf.Clamp(0.45f + 0.42f * brillPeak + lateBubblegum, 0f, 1f),
			Genre.Bubblegum => Mathf.Clamp(0.40f + 0.30f * brillPeak + lateBubblegum, 0f, 1f),
			Genre.TraditionalPop or Genre.EasyListening => Mathf.Clamp(0.72f - 0.20f * SmoothYear(1964f, 1969f, year), 0f, 1f),
			Genre.Soul or Genre.Motown => Mathf.Clamp(0.45f + 0.25f * SmoothYear(1960f, 1966f, year), 0f, 1f),
			Genre.Country => 0.70f,
			Genre.RnB => 0.45f,
			Genre.RockAndRoll when RockHitWriters.Enabled => RockHitWriters.RockAndRollAvailability(SmoothYear(1963f, 1968f, year)),
			Genre.RockAndRoll or Genre.GarageRock or Genre.PsychedelicRock or Genre.Psychedelic =>
				Mathf.Clamp(0.28f - 0.12f * SmoothYear(1964f, 1968f, year), 0f, 1f),
			_ => 0.35f
		};
	}

	public static float GetCoverStandardPreference(Genre genre, int year) {
		float decline = SmoothYear(1960f, 1967f, year);
		return genre switch {
			Genre.TraditionalPop or Genre.EasyListening or Genre.Jazz => Mathf.Clamp(0.75f - 0.20f * decline, 0f, 1f),
			Genre.Country or Genre.Gospel or Genre.Folk or Genre.Blues => Mathf.Clamp(0.55f - 0.10f * decline, 0f, 1f),
			Genre.RnB or Genre.Soul => Mathf.Clamp(0.35f - 0.12f * decline, 0f, 1f),
			Genre.RockAndRoll or Genre.BluesRock => Mathf.Clamp(0.38f - 0.08f * decline, 0f, 1f),
			_ => Mathf.Clamp(0.25f - 0.10f * decline, 0f, 1f)
		};
	}

	// ---- Source-mix prior (the calibratable decade transition) -------------------------------
	// Target share of each source, per genre, interpolated 1960->1969. Candidate scores are this
	// weight times a mild quality factor, so the realized mix tracks these targets (modulated by
	// catalog availability -- an empty pool redistributes its share to the others). Order:
	// {ArtistWritten, Professional/staff, CoverStandard, CoverRecentHit, Traditional/PD}.
	// 1960 design targets (genre-averaged): AW .22, Pro .30, Std .20, Hit .18, Trad .10; TeenPop skews
	// majority-staff; folk/jazz carry more self-written and traditional; rock covers recent R&B/blues.
	private struct Mix { public float Aw, Pro, Std, Hit, Trad; public Mix(float a,float p,float s,float h,float t){Aw=a;Pro=p;Std=s;Hit=h;Trad=t;} }

	// --folk-material-mix ({Aw, Pro, Std, Hit, Trad}); see ProfessionalSongBalance.FolkMaterialMix.
	private static Mix? FolkMix(Genre g, bool late) => !ProfessionalSongBalance.FolkMaterialMix ? null : g switch {
		Genre.Folk             => late ? new Mix(.30f, .03f, .12f, .08f, .47f) : new Mix(.28f, .03f, .17f, .08f, .44f),
		Genre.ContemporaryFolk => late ? new Mix(.55f, .08f, .06f, .25f, .06f) : new Mix(.40f, .08f, .12f, .25f, .15f),
		Genre.FolkRock         => late ? new Mix(.65f, .10f, .02f, .20f, .03f) : new Mix(.40f, .20f, .04f, .30f, .06f),
		_ => null
	};

	private static Mix Anchor1960(Genre g) => FolkMix(g, false) ?? g switch {
		// --rock-hit-writers: 1960 rock & roll was staff-writer-led (std/trad still carry the rock songbook factor).
		Genre.RockAndRoll when RockHitWriters.Enabled => new Mix(.30f, .35f * RockHitWriters.ProShareScale, .05f, .25f, .05f),
		Genre.TeenPop        => new Mix(.06f, .56f, .14f, .14f, .10f),
		Genre.Bubblegum      => new Mix(.06f, .56f, .14f, .14f, .10f),
		Genre.GirlGroup      => new Mix(.08f, .54f, .14f, .14f, .10f),
		Genre.TraditionalPop => new Mix(.10f, .28f, .40f, .10f, .12f),
		Genre.EasyListening  => new Mix(.10f, .28f, .40f, .08f, .14f),
		Genre.Jazz           => new Mix(.30f, .14f, .40f, .06f, .10f),
		Genre.Gospel         => new Mix(.15f, .16f, .26f, .06f, .37f),
		Genre.Folk           => new Mix(.34f, .06f, .18f, .10f, .32f),
		Genre.Country        => new Mix(.22f, .36f, .22f, .10f, .10f),
		_ => GenreCatalog.TryGet(g, out var p) ? p.Family switch {
			GenreFamily.Rock          => new Mix(.32f, .05f, .18f, .27f, .18f),
			GenreFamily.RhythmAndSoul => new Mix(.18f, .40f, .16f, .16f, .10f),
			GenreFamily.Blues         => new Mix(.30f, .08f, .20f, .22f, .20f),
			GenreFamily.Pop           => new Mix(.12f, .42f, .24f, .12f, .10f),
			GenreFamily.Country       => new Mix(.22f, .36f, .22f, .10f, .10f),
			GenreFamily.Folk          => new Mix(.34f, .06f, .18f, .10f, .32f),
			GenreFamily.Jazz          => new Mix(.30f, .14f, .40f, .06f, .10f),
			GenreFamily.Gospel        => new Mix(.15f, .16f, .26f, .06f, .37f),
			_                         => new Mix(.20f, .30f, .20f, .18f, .12f)
		} : new Mix(.20f, .30f, .20f, .18f, .12f)
	};

	// Opt-in 1960 revisions (ProfessionalSongBalance). --source-mix-1960-pro-trims lowers the professional share where
	// fresh office songs were rarer than the family default: doo-wop groups wrote much of their own material; folk, blues
	// and jazz singles leaned on traditional, self-written and standard material; classical had no office songs and fell
	// through to the generic default. --tradpop-singles-new-songs gives TraditionalPop singles (not LPs) a new-song mix:
	// 1960 pop singers issued mostly new publisher songs as singles and recorded the standards on albums.
	private static Mix Revised1960(Genre g, Mix anchor, bool album) {
		if (ProfessionalSongBalance.TradPopSinglesNewSongs && !album && g == Genre.TraditionalPop) return new Mix(.08f, .45f, .25f, .10f, .12f);
		if (!ProfessionalSongBalance.ProTrims1960 || FolkMix(g, false) != null) return anchor;
		return g switch {
			Genre.DooWop    => new Mix(.32f, .26f, .16f, .16f, .10f),
			Genre.Folk      => new Mix(.34f, .03f, .18f, .10f, .35f),
			Genre.Blues     => new Mix(.31f, .05f, .20f, .22f, .22f),
			Genre.Jazz      => new Mix(.33f, .08f, .43f, .06f, .10f),
			Genre.Classical => new Mix(.10f, .03f, .70f, .05f, .12f),
			_ => anchor
		};
	}

	private static Mix Anchor1969(Genre g) => FolkMix(g, true) ?? g switch {
		Genre.RockAndRoll when RockHitWriters.Enabled => new Mix(.62f, .15f * RockHitWriters.ProShareScale, .03f, .18f, .02f),
		Genre.TeenPop        => new Mix(.20f, .55f, .04f, .16f, .05f),
		Genre.Bubblegum      => new Mix(.15f, .60f, .04f, .16f, .05f),
		Genre.GirlGroup      => new Mix(.25f, .45f, .06f, .18f, .06f),
		Genre.TraditionalPop => new Mix(.20f, .28f, .34f, .08f, .10f),
		Genre.EasyListening  => new Mix(.18f, .28f, .38f, .06f, .10f),
		Genre.Jazz           => new Mix(.45f, .12f, .30f, .06f, .07f),
		Genre.Gospel         => new Mix(.35f, .20f, .15f, .08f, .22f),
		Genre.Folk           => new Mix(.68f, .05f, .06f, .09f, .12f),
		Genre.Country        => new Mix(.45f, .35f, .10f, .06f, .04f),
		_ => GenreCatalog.TryGet(g, out var p) ? p.Family switch {
			GenreFamily.Rock          => new Mix(.76f, .05f, .04f, .12f, .03f),
			GenreFamily.RhythmAndSoul => new Mix(.42f, .38f, .06f, .10f, .04f),
			GenreFamily.Blues         => new Mix(.55f, .08f, .10f, .17f, .10f),
			GenreFamily.Pop           => new Mix(.30f, .40f, .10f, .14f, .06f),
			GenreFamily.Country       => new Mix(.45f, .35f, .10f, .06f, .04f),
			GenreFamily.Folk          => new Mix(.68f, .05f, .06f, .09f, .12f),
			GenreFamily.Jazz          => new Mix(.45f, .12f, .30f, .06f, .07f),
			GenreFamily.Gospel        => new Mix(.35f, .20f, .15f, .08f, .22f),
			_                         => new Mix(.50f, .25f, .10f, .10f, .05f)
		} : new Mix(.50f, .25f, .10f, .10f, .05f)
	};

	// Standards (the pre-war songbook -- distinct from covers of recent hits) are a roots-genre habit.
	// Jazz, classical, gospel, folk and the Tin Pan Alley pop that IS the songbook keep leaning on them;
	// the contemporary genres -- r&b and soul most of all -- were original- and recent-hit-driven and
	// should reach for standards far less. This scales the CoverStandard share down for everyone outside
	// the songbook genres (recent-hit COVERS are untouched); the freed share flows to self-written and
	// recent-hit material through the normalization in GetSourceMixShares.
	private static float StandardShareFactor(Genre genre) {
		switch (genre) {
			case Genre.Jazz: case Genre.Classical: case Genre.Gospel: case Genre.Folk:
			case Genre.TraditionalPop: case Genre.EasyListening:
				return 1f;                       // the songbook genres -- standards belong here
			case Genre.RnB: case Genre.Soul:
				return 0.15f;                    // heavily reduced -- these were not a standards market
		}
		if (GenreCatalog.TryGet(genre, out var p)) {
			switch (p.Family) {
				case GenreFamily.Jazz: case GenreFamily.Classical:
				case GenreFamily.Gospel: case GenreFamily.Folk:
					return 1f;
				case GenreFamily.RhythmAndSoul:
					return 0.15f;
			}
		}
		return 0.40f;                            // rock, pop, country, blues, teen pop -- far less standard-driven
	}

	// The transition mostly runs 1962-1968 (Brill decline, self-writing rise).
	internal static bool IsRockSongbookContext(Genre genre) => GenreCatalog.TryGet(genre, out var profile) && profile.Family == GenreFamily.Rock;
	private static bool RareRockSongbooks(Genre projectGenre, Genre? actGenre = null) => PolarSongBehavior.UsePolarFitSelection &&
		(IsRockSongbookContext(projectGenre) || (actGenre.HasValue && IsRockSongbookContext(actGenre.Value)));
	internal static float SongbookExceptionFactor(SongMaterialSource source, Genre projectGenre, Genre actGenre) {
		if (!RareRockSongbooks(projectGenre, actGenre)) return 1;
		return source switch {
			SongMaterialSource.CoverStandard or SongMaterialSource.CoverCatalogSong => PolarSongTable.Current.N("rockStandardFactor"),
			SongMaterialSource.TraditionalPublicDomain or SongMaterialSource.AdaptedTraditional => PolarSongTable.Current.N("rockTraditionalFactor"),
			_ => 1
		};
	}
	internal static float PromoSuitability(AlbumTrack track, SimulatedArtist artist, Genre projectGenre, int year) {
		var song = CompositionCatalogService.GetSong(track.songId);
		return song == null ? -1 : PolarSongBehavior.SelectionScore(PolarSongBehavior.Fit(song, artist, projectGenre, year, track.masterId)) *
			PolarSongBehavior.PromotionRealizationFactor(track) * SongbookExceptionFactor(track.songSource, projectGenre, artist.primaryGenre);
	}
	internal static float SourceMix(SongMaterialSource source, Genre genre, int year, Genre? actGenre = null, bool album = false) {
		Mix a = Revised1960(genre, Anchor1960(genre), album || ProfessionalSongBalance.ChoosingAlbumFiller), b = Anchor1969(genre);
		float t = SmoothYear(1962f, 1968f, year);
		float Lerp(float x, float y) => Mathf.Lerp(x, y, t);
		bool rareRock = RareRockSongbooks(genre, actGenre);
		return source switch {
			SongMaterialSource.ArtistWritten => Lerp(a.Aw, b.Aw),
			SongMaterialSource.ExternalProfessional or SongMaterialSource.LabelStaffWriter or SongMaterialSource.ArtistCowrittenWithProfessional => Lerp(a.Pro, b.Pro),
			SongMaterialSource.CoverStandard or SongMaterialSource.CoverCatalogSong => Lerp(a.Std, b.Std) *
				(rareRock ? PolarSongTable.Current.N("rockStandardFactor") : StandardShareFactor(genre)),
			// --source-mix-standards-to-recent-hits: the standards share a genre gives up goes to covers of recent records,
			// so total cover share stays at the anchor's instead of spreading over originals and professional songs.
			SongMaterialSource.CoverRecentHit => Lerp(a.Hit, b.Hit) + (ProfessionalSongBalance.StandardsToRecentHits
				? Lerp(a.Std, b.Std) * (1f - (rareRock ? PolarSongTable.Current.N("rockStandardFactor") : StandardShareFactor(genre))) : 0f),
			SongMaterialSource.TraditionalPublicDomain or SongMaterialSource.AdaptedTraditional => Lerp(a.Trad, b.Trad) *
				(rareRock ? PolarSongTable.Current.N("rockTraditionalFactor") : 1),
			_ => 0f
		};
	}

	// ---- Scoring helpers ---------------------------------------------------------------------

	internal static float ArtistWriterCraft(SimulatedArtist artist) {
		// --writer-song-stock (§4.4): the active credited writers, not the most creative of every member ever listed.
		if (WriterSongStock.Enabled) return WriterSongStock.ActCraft(artist);
		float best = 0f;
		if (artist.members != null) foreach (var m in artist.members) if (m.creativity > best) best = m.creativity;
		return Mathf.Clamp(artist.songwritingAbility * 0.6f + best * 0.4f, 0f, 1f);
	}

	private static float CommercialNeed(CareerState state) => state switch {
		CareerState.NewSigning => 0.65f, CareerState.Rising => 0.55f, CareerState.Established => 0.35f,
		CareerState.Declining => 0.70f, CareerState.Star or CareerState.Superstar => 0.25f, _ => 0.45f
	};

	// Ambitious / roots-attached self-contained acts resent external material.
	private static float ExternalPenalty(SimulatedArtist artist) {
		if (artist.evolution == null) return 0f;
		return Mathf.Clamp(artist.evolution.artisticAmbition * 0.08f + artist.evolution.rootsAttachment * 0.04f, 0f, 0.4f);
	}

	// Damps a recent-hit cover candidate by how worn the song is: each remembered recording adds
	// fatigue, and the most definitive prior version casts a shadow. Returns ~1.0 for a fresh song and
	// falls toward ~0.3 for a much-covered / definitively-owned one. Pure read of the song's memory.
	private static float CoverFatigueShadow(SongComposition song) {
		int worn = song.recordings?.Count ?? 0;
		float fatigue = 1f / (1f + 0.5f * worn);
		float bestDefinitive = 0f;
		if (song.recordings != null)
			foreach (var rec in song.recordings) if (rec.definitiveVersionScore > bestDefinitive) bestDefinitive = rec.definitiveVersionScore;
		float shadow = 1f - 0.4f * bestDefinitive;
		return Mathf.Clamp(fatigue * shadow, 0.1f, 1f);
	}

	private static float GenreFit(SongComposition song, Genre genre) =>
		song.primaryGenre == genre ? 1f : song.secondaryGenre == genre ? 0.6f : 0.3f;

#pragma warning disable CS0618
	private static float InterpretationFit(SimulatedArtist artist, SongComposition song, Genre genre) =>
		PolarSongBehavior.UsePolarFitSelection && !PolarSongBehavior.AuditLegacyRealization ? 0f : LegacyInterpretationFit(artist, song, genre);
#pragma warning restore CS0618 // legacy path, reached only when polar selection is off
	[System.Obsolete("Compatibility-only. Polar selection and consumers use separate MaterialFit components.")]
	private static float LegacyInterpretationFit(SimulatedArtist artist, SongComposition song, Genre genre) =>
		Mathf.Clamp(artist.CalculateBaseQuality() * 0.55f + GenreFit(song, genre) * 0.30f + song.adaptability * 0.15f, 0f, 1f);

	private static float ArrangementOriginality(SimulatedArtist artist, Record record, int year, string salt) {
		float baseVal = record.originality * 0.5f + (artist.members.Count > 0 ? (ActPersona.Enabled ? ActPersona.WriterCreativity(artist) : artist.members[0].creativity) * 0.3f : 0.15f);
		float noise = (StableUnit(artist.artistId, record.recordId, year, salt) - 0.5f) * 0.2f;
		return Mathf.Clamp(baseVal + noise, 0f, 1f);
	}

	// ---- Cross-genre cover sourcing ----------------------------------------------------------
	// Which families a genre can draw cover/standard/traditional material from. Early rock covered
	// R&B/blues; soul covered gospel/blues; pop drew the Tin Pan Alley / jazz songbook; etc. There are
	// no RockAndRoll-primary standards, so without this a rock act is starved into all-self-written.
	private static readonly GenreFamily[] RockSrc = { GenreFamily.Rock, GenreFamily.Blues, GenreFamily.RhythmAndSoul };
	private static readonly GenreFamily[] SoulSrc = { GenreFamily.RhythmAndSoul, GenreFamily.Blues, GenreFamily.Gospel, GenreFamily.Pop };
	private static readonly GenreFamily[] PopSrc = { GenreFamily.Pop, GenreFamily.Jazz };
	private static readonly GenreFamily[] EasyListeningSrc = { GenreFamily.Pop, GenreFamily.Jazz, GenreFamily.Country, GenreFamily.Folk };
	private static readonly GenreFamily[] CountrySrc = { GenreFamily.Country, GenreFamily.Folk, GenreFamily.Pop };
	private static readonly GenreFamily[] FolkSrc = { GenreFamily.Folk, GenreFamily.Country, GenreFamily.Blues };
	private static readonly GenreFamily[] BluesSrc = { GenreFamily.Blues, GenreFamily.RhythmAndSoul };
	private static readonly GenreFamily[] JazzSrc = { GenreFamily.Jazz, GenreFamily.Pop };
	private static readonly GenreFamily[] GospelSrc = { GenreFamily.Gospel, GenreFamily.RhythmAndSoul };
	private static readonly GenreFamily[] LatinSrc = { GenreFamily.Latin };
	private static readonly GenreFamily[] ClassicalSrc = { GenreFamily.Classical };
	private static readonly GenreFamily[] NonMusicSrc = { GenreFamily.NonMusic };
	private static readonly GenreFamily[] CaribbeanSrc = { GenreFamily.Caribbean, GenreFamily.Latin };

	internal static GenreFamily[] CoverSourceFamilies(Genre genre) {
		if(genre==Genre.EasyListening && LiveRepertoire.AuditPhase>=5)return EasyListeningSrc;
		GenreFamily fam = GenreCatalog.TryGet(genre, out var p) ? p.Family : GenreFamily.Pop;
		if(LiveRepertoire.AuditPhase<5 && fam is GenreFamily.Latin or GenreFamily.Classical or GenreFamily.NonMusic or GenreFamily.Caribbean)return PopSrc;
		return fam switch {
			GenreFamily.Rock => RockSrc,
			GenreFamily.RhythmAndSoul => SoulSrc,
			GenreFamily.Pop => PopSrc,
			GenreFamily.Country => CountrySrc,
			GenreFamily.Folk => FolkSrc,
			GenreFamily.Blues => BluesSrc,
			GenreFamily.Jazz => JazzSrc,
			GenreFamily.Gospel => GospelSrc,
			GenreFamily.Latin => LatinSrc,
			GenreFamily.Classical => ClassicalSrc,
			GenreFamily.NonMusic => NonMusicSrc,
			GenreFamily.Caribbean => CaribbeanSrc,
			_ => new[] { fam }
		};
	}

	private static IReadOnlyList<SongComposition>[] StandardPoolsFor(Genre genre,int year) {
		var fams = CoverSourceFamilies(genre);
		var pools = new IReadOnlyList<SongComposition>[fams.Length];
		var establishment = RepertoireProvenance.CurrentEstablishmentRule();
		for (int i = 0; i < fams.Length; i++) {
			pools[i] = EstablishedPool(fams[i], genre, year, establishment);
			if (StartupCaches.Verify) {
				var fresh = FilterEstablished(MergedStandards(fams[i]), 0, genre, year, establishment);
				if (!fresh.SequenceEqual(pools[i], ReferenceEqualityComparer.Instance))
					throw new System.InvalidOperationException($"STANDARD_POOL_CACHE_MISMATCH family={fams[i]} genre={genre} year={year} cached={pools[i].Count} fresh={fresh.Count}");
			}
		}
		return pools;
	}
	private static List<SongComposition> FilterEstablished(List<SongComposition> merged, int from, Genre genre, int year,
			RepertoireProvenance.EstablishmentRule establishment) {
		var pool = new List<SongComposition>();
		for (int j = from; j < merged.Count; j++) {
			var s = merged[j];
			if (RepertoireProvenance.GameplayStandard(s,year,establishment)&&MediaCutRecordingAccess(s,genre)) pool.Add(s);
		}
		return pool;
	}

	// The filtered pool above, kept between calls per family (and Easy Listening's media-cut access). Its inputs are the
	// year, the establishment rule and audit flags (all keyed), the merged union (append-only until MergedStandards
	// replaces it), and per-song state that only changes through writes CompositionCatalogService logs. So a call
	// re-tests only the songs logged since the last one plus any newly appended songs, and re-filters the family in
	// merged order only when a logged song actually enters or leaves it. Re-filtering every song per call was ~21% of
	// a late-decade window. --verify-runtime-caches recomputes each call from scratch and throws on any difference.
	private sealed class EstablishedPoolCache {
		public List<SongComposition> Merged; public int Synced, Year, Epoch, Touches, Phase; public bool Repair;
		public RepertoireProvenance.EstablishmentRule Rule;
		public readonly HashSet<SongComposition> InMerged = new(ReferenceEqualityComparer.Instance);
		public readonly HashSet<SongComposition> Members = new(ReferenceEqualityComparer.Instance);
		public readonly List<SongComposition> Songs = new();
		public SongComposition[] Snapshot;
	}
	private static readonly Dictionary<(GenreFamily, bool), EstablishedPoolCache> establishedPools = new();
	private static IReadOnlyList<SongComposition> EstablishedPool(GenreFamily family, Genre genre, int year,
			RepertoireProvenance.EstablishmentRule establishment) {
		var merged = MergedStandards(family);
		int epoch = CompositionCatalogService.EstablishmentEpoch, touches = CompositionCatalogService.EstablishmentTouchCount;
		var key = (family, genre == Genre.EasyListening);
		if (!establishedPools.TryGetValue(key, out var c) || !ReferenceEquals(c.Merged, merged) || c.Synced > merged.Count ||
				c.Year != year || c.Epoch != epoch || touches < c.Touches || !c.Rule.Equals(establishment) ||
				c.Phase != LiveRepertoire.AuditPhase || c.Repair != LiveRepertoire.AuditGenreRepair) {
			c = new EstablishedPoolCache { Merged = merged, Year = year, Epoch = epoch, Touches = touches, Rule = establishment,
				Phase = LiveRepertoire.AuditPhase, Repair = LiveRepertoire.AuditGenreRepair };
			establishedPools[key] = c;
		}
		bool Qualifies(SongComposition s) => RepertoireProvenance.GameplayStandard(s,year,establishment)&&MediaCutRecordingAccess(s,genre);
		bool moved = false;
		for (int i = c.Touches; i < touches; i++) {
			var s = CompositionCatalogService.EstablishmentTouch(i);
			if (!c.InMerged.Contains(s) || Qualifies(s) == c.Members.Contains(s)) continue;
			if (!c.Members.Add(s)) c.Members.Remove(s);
			moved = true;
		}
		c.Touches = touches;
		if (moved) {
			c.Songs.Clear();
			for (int i = 0; i < c.Synced; i++) if (c.Members.Contains(c.Merged[i])) c.Songs.Add(c.Merged[i]);
			c.Snapshot = null;
		}
		while (c.Synced < merged.Count) {
			var s = merged[c.Synced++];
			c.InMerged.Add(s);
			if (Qualifies(s)) { c.Members.Add(s); c.Songs.Add(s); c.Snapshot = null; }
		}
		return c.Snapshot ??= c.Songs.ToArray();
	}

	// The standards-plus-hits union, distinct by song id in first-seen order. Both sources are append-only (a load
	// replaces them), so new hits are appended to the cached union; only a new standard, which sorts ahead of every
	// hit, forces a rebuild. Rebuilding it per call was ~20% of a late-decade run. The year/genre filter above
	// still runs per call, because establishment reads song state that moves every week.
	private sealed class MergedPool {
		public IReadOnlyList<SongComposition> Standards, Hits;
		public int StandardsCount, HitsCount;
		public readonly List<SongComposition> Songs = new();
		public readonly HashSet<string> SongIds = new();
		public void Append(SongComposition s) { if (SongIds.Add(s.songId)) Songs.Add(s); }
	}
	private static readonly Dictionary<GenreFamily, MergedPool> mergedStandards = new();
	private static List<SongComposition> MergedStandards(GenreFamily family) {
		var standards = CompositionCatalogService.GetStandardsForFamily(family);
		var hits = LiveRepertoire.AuditPhase>=5 ? CompositionCatalogService.GetCoverableHitsForFamily(family) : System.Array.Empty<SongComposition>();
		if (mergedStandards.TryGetValue(family, out var cached) && ReferenceEquals(cached.Standards, standards) &&
			cached.StandardsCount == standards.Count && ReferenceEquals(cached.Hits, hits) && cached.HitsCount <= hits.Count) {
			while (cached.HitsCount < hits.Count) cached.Append(hits[cached.HitsCount++]);
			return cached.Songs;
		}
		var pool = new MergedPool { Standards = standards, StandardsCount = standards.Count, Hits = hits, HitsCount = hits.Count };
		foreach (var s in standards) pool.Append(s);
		foreach (var s in hits) pool.Append(s);
		mergedStandards[family] = pool;
		return pool.Songs;
	}

	private static IReadOnlyList<SongComposition>[] TraditionalPoolsFor(Genre genre) {
		var fams = CoverSourceFamilies(genre);
		var pools = new IReadOnlyList<SongComposition>[fams.Length];
		for (int i = 0; i < fams.Length; i++) pools[i] = CompositionCatalogService.GetTraditionalForFamily(fams[i]);
		return pools;
	}

	private static IReadOnlyList<SongComposition>[] HitPoolsFor(Genre genre) {
		var fams = CoverSourceFamilies(genre);
		var pools = new IReadOnlyList<SongComposition>[fams.Length];
		for (int i = 0; i < fams.Length; i++) pools[i] = genre==Genre.EasyListening
			? CompositionCatalogService.GetCoverableHitsForFamily(fams[i])
			: MediaCutFilteredHits(CompositionCatalogService.GetCoverableHitsForFamily(fams[i]));
		return pools;
	}
	// RecordingHitPool for a non-Easy-Listening act, kept per hit list. The hit lists are append-only and
	// originKind is fixed at construction, so the filtered list only ever catches up on the tail. Re-filtering
	// the whole list per call was ~11% of a late-decade run.
	private sealed class FilteredHits { public readonly List<SongComposition> Songs = new(); public int Synced; }
	private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<IReadOnlyList<SongComposition>, FilteredHits> mediaCutFilteredHits = new();
	private static IReadOnlyList<SongComposition> MediaCutFilteredHits(IReadOnlyList<SongComposition> hits) {
		FilteredHits filtered = mediaCutFilteredHits.GetValue(hits, _ => new FilteredHits());
		if (filtered.Synced > hits.Count) mediaCutFilteredHits.AddOrUpdate(hits, filtered = new FilteredHits());
		while (filtered.Synced < hits.Count) {
			var s = hits[filtered.Synced++];
			if (s.originKind != SongOriginKind.ExternalMediaComposition) filtered.Songs.Add(s); // MediaCutRecordingAccess off Easy Listening
		}
		return filtered.Songs;
	}
	// Additional cast/film cuts supply live repertoire and Easy Listening interpretations.
	// Remove them before sampling elsewhere, preserving the previous catalogue indices and draws.
	internal static bool MediaCutRecordingAccess(SongComposition song,Genre genre)=>
		song.originKind!=SongOriginKind.ExternalMediaComposition||genre==Genre.EasyListening;
	internal static IReadOnlyList<SongComposition> RecordingHitPool(IReadOnlyList<SongComposition> pool,Genre genre)=>
		genre==Genre.EasyListening?pool:pool.Where(s=>MediaCutRecordingAccess(s,genre)).ToArray();

	internal static IEnumerable<SongComposition> RockLiveCoverPool(Genre genre) =>
		StandardPoolsFor(genre,TimeManager.Instance?.CurrentDate.year??1960).Concat(TraditionalPoolsFor(genre)).Concat(HitPoolsFor(genre)).SelectMany(p => p);
	internal sealed record LiveSourceDecision(SimulatedArtist Artist,int Year,int Slot,bool InheritedRequested,bool FitFallback,string Source,string SongId);
	// A scoped census observer; selection never reads it or consumes a global RNG.
	internal static System.Action<LiveSourceDecision> ObserveLiveSource;
	internal static IReadOnlyList<SongComposition> SelectLiveCovers(IEnumerable<SongComposition> pool, SimulatedArtist artist, int year, int count) {
		if(!LiveRepertoire.AuditGenreRepair)return SelectLiveCoversCore(pool,artist,year,count);
		if(count<=0)return System.Array.Empty<SongComposition>();
		var eligible=pool.Where(s=>s!=null&&s.originYear<=year&&LiveRepertoire.EligibleLive(s,artist)).DistinctBy(s=>s.songId).ToArray();
		string book=LiveRepertoire.Affinity(artist)?.SongbookFamily;
		if(book!=null)return ReportLiveFill(PolarSongBehavior.RankLive(eligible.Where(s=>s.repertoireSeedFamily==book),artist,year)
			.Where(s=>!PolarSongBehavior.UsePolarFitSelection||!RejectedSample(s,artist,LiveKey($"live:{artist.artistId}:{year}:{s.songId}",artist.primaryGenre),year)).Take(count).ToArray(),artist,year,count);
		if(artist.primaryGenre==Genre.Comedy) {
			var own=PolarSongBehavior.RankLive(eligible.Where(s=>LiveRepertoire.OwnOriginal(s,artist)),artist,year).Take(count).ToList();
			var classical=PolarSongBehavior.RankLive(eligible.Where(s=>s.primaryGenre==Genre.Classical&&!LiveRepertoire.OwnOriginal(s,artist)),artist,year)
				.Where(s=>!RejectedSample(s,artist,LiveKey($"live:{artist.artistId}:{year}:{s.songId}",artist.primaryGenre),year)).Take(count).ToList();
			var routines=new List<SongComposition>();
			for(int slot=0;slot<count;slot++) {
				// Retain secondary-tag Classical access; never open the Classical family.
				// The existing small family opportunity bounds this musical exception.
				bool music=RepertoireTaxonomy.Unit($"{artist.artistId}|comedy-classical|{year}|{TimeManager.Instance?.CurrentDate.month??1}|{slot}")<PolarRepertoireTable.Current.N("familyAccess");
				var source=music&&classical.Count>0?classical:own;
				if(source.Count>0){routines.Add(source[0]);source.RemoveAt(0);}
			}
			return routines; // Empty authored slots become new routines in BuildLiveSet.
		}
		if(LiveRepertoire.JazzScreenChannel(artist))
			return JazzScreenThemes(SelectLiveCoversMedia(eligible.Where(s=>!LiveRepertoire.ScreenInstrumental(s)).ToArray(),artist,year,count),
				eligible.Where(LiveRepertoire.ScreenInstrumental),artist,year);
		return SelectLiveCoversMedia(eligible,artist,year,count);
	}
	// Jazz film themes ("Exodus", "Peter Gunn") are contemporary material: a calibrated per-slot
	// opportunity that replaces only a non-inherited, non-media cover, so standards and the
	// stage/film family are untouched by construction. Vocal acts keep the instrumental-cue bar.
	private static IReadOnlyList<SongComposition> JazzScreenThemes(IReadOnlyList<SongComposition> covers,IEnumerable<SongComposition> screen,SimulatedArtist artist,int year) {
		var themes=PolarSongBehavior.RankLive(screen,artist,year)
			.Where(s=>!PolarSongBehavior.UsePolarFitSelection||!RejectedSample(s,artist,LiveKey($"live:{artist.artistId}:{year}:{s.songId}",artist.primaryGenre),year)).ToList();
		if(themes.Count==0)return covers;
		int month=TimeManager.Instance?.CurrentDate.month??1;
		float opportunity=PolarRepertoireTable.Current.N("jazzScreenOpportunity");
		var result=covers.ToArray();
		for(int slot=0;slot<result.Length&&themes.Count>0;slot++) {
			var song=result[slot];
			if(LiveRepertoire.ExternalMedia(song)||song.isTraditional||song.EstablishedAsOf(year)||LiveRepertoire.OwnOriginal(song,artist))continue;
			if(RepertoireTaxonomy.Unit($"{artist.artistId}|live-jazz-screen|{year}|{month}|{slot}")>=opportunity)continue;
			result[slot]=themes[0];themes.RemoveAt(0);
			ObserveLiveSource?.Invoke(new(artist,year,slot,false,false,"screen",result[slot].songId));
		}
		return result;
	}
	private static IReadOnlyList<SongComposition> SelectLiveCoversMedia(SongComposition[] eligible,SimulatedArtist artist,int year,int count) {
		// Preserve calibrated source mixes. Media is a family opportunity WITHIN
		// the selected source, so it cannot displace a Folk/Easy source allocation.
		if(LiveRepertoire.SetMix(artist,year)!=null||LiveRepertoire.UnrestrictedSoundtracks(artist))return SelectLiveCoversCore(eligible,artist,year,count);
		var media=eligible.Where(LiveRepertoire.ExternalMedia).ToArray();
		if(media.Length==0)return SelectLiveCoversCore(eligible,artist,year,count);
		int month=TimeManager.Instance?.CurrentDate.month??1;
		// Reuse access-tier probability as the once-per-slot media opportunity.
		// Neither admission nor source weights count compositions or album tracks.
		var families=media.GroupBy(s=>LiveRepertoire.ScreenInstrumental(s)?"screen":"stageFilm").OrderBy(g=>g.Key)
			.Select(g=>new {Family=g.Key,Weight=g.Max(s=>LiveRepertoire.AccessWeight(s,artist,year,month)),Songs=g.ToArray()}).ToArray();
		float opportunity=families.Max(f=>f.Weight);
		var rankedMedia=new Dictionary<string,List<SongComposition>>();
		var plan=new SongComposition[count];var ordinarySlots=new List<int>();
		for(int slot=0;slot<count;slot++) {
			if(RepertoireTaxonomy.Unit($"{artist.artistId}|live-media-source|{year}|{month}|{slot}")<opportunity) {
				float draw=RepertoireTaxonomy.Unit($"{artist.artistId}|live-media-family|{year}|{month}|{slot}")*families.Sum(f=>f.Weight);
				var family=families[^1];foreach(var f in families){draw-=f.Weight;if(draw<0){family=f;break;}}
				if(!rankedMedia.TryGetValue(family.Family,out var songs))rankedMedia[family.Family]=songs=PolarSongBehavior.RankLive(family.Songs,artist,year)
					.Where(s=>!PolarSongBehavior.UsePolarFitSelection||!RejectedSample(s,artist,LiveKey($"live:{artist.artistId}:{year}:{s.songId}",artist.primaryGenre),year)).ToList();
				if(songs.Count>0){plan[slot]=songs[0];songs.RemoveAt(0);ObserveLiveSource?.Invoke(new(artist,year,slot,false,false,family.Family,plan[slot].songId));}
			}
			if(plan[slot]==null)ordinarySlots.Add(slot);
		}
		var ordinary=SelectLiveCoversCore(eligible.Where(s=>!LiveRepertoire.ExternalMedia(s)),artist,year,ordinarySlots.Count,ordinarySlots);
		for(int i=0;i<ordinary.Count;i++)plan[ordinarySlots[i]]=ordinary[i];
		return ReportLiveFill(plan.Where(s=>s!=null).ToArray(),artist,year,count);
	}
	private static IReadOnlyList<SongComposition> SelectLiveCoversCore(IEnumerable<SongComposition> pool, SimulatedArtist artist, int year, int count,IReadOnlyList<int> slotIndices=null) {
		if(count<=0)return System.Array.Empty<SongComposition>();
		int Slot(int i)=>slotIndices==null?i:slotIndices[i];
		var mix=LiveRepertoire.SetMix(artist,year);
		bool unrestrictedMedia=LiveRepertoire.UnrestrictedSoundtracks(artist);
		if(mix!=null) {
			var mixPool=pool.Where(s=>s!=null&&s.originYear<=year&&s.isCoverable&&!LiveRepertoire.OwnOriginal(s,artist)&&LiveRepertoire.EligibleLive(s,artist)).DistinctBy(s=>s.songId)
				.Where(s=>!RejectedSample(s,artist,LiveKey($"live:{artist.artistId}:{year}:{s.songId}",artist.primaryGenre),year)).ToArray();
			var sources=System.Enum.GetValues<LiveCoverSource>().ToDictionary(source=>source,
				source=>PolarSongBehavior.RankLive(mixPool.Where(s=>mix.Source(s,year)==source&&(unrestrictedMedia||!LiveRepertoire.AuditGenreRepair||!LiveRepertoire.ExternalMedia(s))),artist,year).Take(count).ToList());
			var mediaSources=System.Enum.GetValues<LiveCoverSource>().ToDictionary(source=>source,
				source=>mixPool.Where(s=>!unrestrictedMedia&&LiveRepertoire.AuditGenreRepair&&LiveRepertoire.ExternalMedia(s)&&mix.Source(s,year)==source).ToList());
			var mediaRanks=System.Enum.GetValues<LiveCoverSource>().ToDictionary(source=>source,source=>new Dictionary<string,List<SongComposition>>());
			// Easy: soundtracks out-rank every recent hit in the merged Contemporary ranking, so a
			// share of Contemporary slots is reserved for hits. No cap on soundtracks elsewhere.
			bool hitChannel=LiveRepertoire.RecentHitChannel(artist)&&mix.RecentHitCeiling>0;
			var recentHits=hitChannel?PolarSongBehavior.RankLive(mixPool.Where(s=>mix.Source(s,year)==LiveCoverSource.Contemporary&&LiveRepertoire.RecentHitCandidate(s)),artist,year).Take(count).ToList():null;
			float recentHitShare=hitChannel?System.Math.Min(1f,mix.RecentHitShare(year,TimeManager.Instance?.CurrentDate.month??1)*LiveRepertoire.RecentHitLean(artist)):0;
			var used=new HashSet<string>();
			void SkipUsed(List<SongComposition> list){while(list.Count>0&&used.Contains(list[0].songId))list.RemoveAt(0);}
			bool Available(LiveCoverSource source)=>sources[source].Count>0||mediaSources[source].Count>0;
			var chosen=new List<SongComposition>();
			for(int slot=0;slot<count&&System.Enum.GetValues<LiveCoverSource>().Any(Available);slot++) {
				float draw=RepertoireTaxonomy.Unit($"{artist.artistId}|live-source|{year}|{TimeManager.Instance?.CurrentDate.month??1}|{Slot(slot)}");
				var source=mix.PreferredSource(draw);
				if(!Available(source)) {
					// Renormalize available source weights; catalogue size never multiplies them.
					var available=sources.Where(s=>Available(s.Key)).OrderBy(s=>s.Key).ToArray();
					float fallback=RepertoireTaxonomy.Unit($"{artist.artistId}|live-source-fallback|{year}|{TimeManager.Instance?.CurrentDate.month??1}|{Slot(slot)}");
					float remaining=fallback*available.Sum(s=>mix.Weight(s.Key));
					source=available[^1].Key;
					foreach(var entry in available) {remaining-=mix.Weight(entry.Key);if(remaining<0){source=entry.Key;break;}}
				}
				int month=TimeManager.Instance?.CurrentDate.month??1;
				var media=mediaSources[source];
				float opportunity=media.Select(s=>LiveRepertoire.AccessWeight(s,artist,year,month)).DefaultIfEmpty(0).Max();
				SongComposition selected=null;
				if(hitChannel&&source==LiveCoverSource.Contemporary&&RepertoireTaxonomy.Unit($"{artist.artistId}|live-recent-hit|{year}|{month}|{Slot(slot)}")<recentHitShare) {
					SkipUsed(recentHits);
					if(recentHits.Count>0){selected=recentHits[0];recentHits.RemoveAt(0);ObserveLiveSource?.Invoke(new(artist,year,Slot(slot),false,false,"recentHit",selected.songId));}
				}
				if(selected==null&&media.Count>0&&(sources[source].Count==0||RepertoireTaxonomy.Unit($"{artist.artistId}|live-media-source|{year}|{month}|{Slot(slot)}")<opportunity)) {
					var families=media.GroupBy(s=>LiveRepertoire.ScreenInstrumental(s)?"screen":"stageFilm").OrderBy(g=>g.Key)
						.Select(g=>new {Family=g.Key,Weight=g.Max(s=>LiveRepertoire.AccessWeight(s,artist,year,month)),Songs=g.ToArray()}).ToArray();
					float familyDraw=RepertoireTaxonomy.Unit($"{artist.artistId}|live-media-family|{year}|{month}|{Slot(slot)}")*families.Sum(f=>f.Weight);
					var family=families[^1];foreach(var f in families){familyDraw-=f.Weight;if(familyDraw<0){family=f;break;}}
					if(!mediaRanks[source].TryGetValue(family.Family,out var ranking))mediaRanks[source][family.Family]=ranking=PolarSongBehavior.RankLive(family.Songs,artist,year).ToList();
					selected=ranking[0];ranking.RemoveAt(0);media.Remove(selected);
					ObserveLiveSource?.Invoke(new(artist,year,Slot(slot),false,false,family.Family,selected.songId));
				}
				if(hitChannel)SkipUsed(sources[source]);
				if(selected==null&&sources[source].Count>0){selected=sources[source][0];sources[source].RemoveAt(0);}
				if(selected!=null){chosen.Add(selected);used.Add(selected.songId);}
			}
			return ReportLiveFill(chosen,artist,year,count);
		}
		if(LiveRepertoire.Affinity(artist)!=null&&!LiveRepertoire.AuditDisableAffinity) {
			// Choose the repertoire tradition before the song. Family probability must not
			// scale with the number of other acts' originals admitted to the catalogue.
			var affinityPool=pool.Where(s=>s!=null&&s.originYear<=year&&LiveRepertoire.EligibleLive(s,artist)).DistinctBy(s=>s.songId)
				.Where(s=>!RejectedSample(s,artist,LiveKey($"live:{artist.artistId}:{year}:{s.songId}",artist.primaryGenre),year)).ToArray();
			bool Inherited(SongComposition s)=>s.isTraditional||s.EstablishedAsOf(year);
			// Phase D enables the new global fit fallback for TeenPop only. Gospel's
			// landed working-repertoire selector and calibrated source share are preserved.
			bool fitFallbackEnabled=LiveRepertoire.AuditGenreRepair&&artist.primaryGenre==Genre.TeenPop;
			float Score(SongComposition s)=>PolarSongBehavior.SelectionScore(PolarSongBehavior.UsePolarFitSelection?PolarSongBehavior.LiveProposal(s,artist,year).fit:PolarSongBehavior.Fit(s,artist,artist.primaryGenre,year));
			float best=fitFallbackEnabled?affinityPool.Select(Score).DefaultIfEmpty(0).Max():0,window=PolarRepertoireTable.Current.N("suitabilityWindow");
			var inherited=PolarSongBehavior.RankLive(affinityPool.Where(s=>Inherited(s)&&(!fitFallbackEnabled||best-Score(s)<window)),artist,year).Take(count).ToList();
			var contemporary=PolarSongBehavior.RankLive(affinityPool.Where(s=>!Inherited(s)),artist,year).Take(count).ToList();
			var songs=new List<SongComposition>();
			for(int slot=0;slot<count&&inherited.Count+contemporary.Count>0;slot++) {
				bool prefer=RepertoireTaxonomy.Unit($"{artist.artistId}|live-source|{year}|{TimeManager.Instance?.CurrentDate.month??1}|{Slot(slot)}")<LiveRepertoire.InheritedLiveShare(artist);
				var source=prefer?inherited:contemporary;
				bool fallback=prefer&&source.Count==0;
				if(source.Count==0)source=prefer?contemporary:inherited;
				if(source.Count==0)break;
				ObserveLiveSource?.Invoke(new(artist,year,Slot(slot),prefer,fallback,Inherited(source[0])?"inherited":"contemporary",source[0].songId));
				songs.Add(source[0]);source.RemoveAt(0);
			}
			return ReportLiveFill(songs,artist,year,count);
		}
		if (!RareRockSongbooks(artist.primaryGenre)) {
			var ranked = PolarSongBehavior.RankLive(pool, artist, year);
			if (PolarSongBehavior.UsePolarFitSelection) ranked = ranked.Where(song => !RejectedSample(song, artist,
				LiveKey($"live:{artist.artistId}:{year}:{song.songId}", artist.primaryGenre), year));
			return ReportLiveFill(ranked.Take(count).ToArray(), artist, year, count);
		}
		SongMaterialSource Source(SongComposition s) => (s.isTraditional || LiveRepertoire.AuditPhase<5) && s.isPublicDomain ? SongMaterialSource.TraditionalPublicDomain :
			s.isTraditional ? SongMaterialSource.AdaptedTraditional : RepertoireProvenance.GameplayStandard(s,year) ? SongMaterialSource.CoverStandard : SongMaterialSource.CoverRecentHit;
		var eligible = pool.Where(s => s != null && s.originYear <= year).GroupBy(s => s.songId).Select(g => g.First())
			.ToList();
		eligible=LiveRepertoire.AuditPhase<3 ? eligible.OrderBy(s=>s.songId,System.StringComparer.Ordinal).ToList() :
			eligible.OrderByDescending(s=>LiveRepertoire.Preference(s,artist,year,TimeManager.Instance?.CurrentDate.month??1)).ToList();
		var result = new List<SongComposition>();
		for (int i = 0; i < count && eligible.Count > 0; i++) {
			var record = new Record { recordId = $"live:{artist.artistId}:{year}:{i}", primaryGenre = artist.primaryGenre };
			var candidates = new List<MaterialCandidate>();
			foreach (var group in eligible.GroupBy(Source)) {
				var song = SampleBest(group.ToArray(), artist, record, year, "live:" + group.Key, null);
				if (song == null) continue;
				float weight = SourceMix(group.Key, artist.primaryGenre, year) *
					PolarSongBehavior.SelectionScore(PolarSongBehavior.Fit(song, artist, artist.primaryGenre, year));
				if (weight > 0) candidates.Add(new MaterialCandidate { Material = new SelectedSongMaterial { Song = song, Source = group.Key }, Score = weight });
			}
			if (candidates.Count == 0) break;
			var selected = WeightedPick(candidates, artist, record, year).Song;
			result.Add(selected); eligible.RemoveAll(s => s.songId == selected.songId);
		}
		return ReportLiveFill(result, artist, year, count);
	}
	private static IReadOnlyList<SongComposition> ReportLiveFill(IReadOnlyList<SongComposition> songs, SimulatedArtist artist, int year, int requested) {
		if (OnRefusalAvoidance != null && PolarSongBehavior.UsePolarFitSelection && songs.Count < requested)
			for (int i = songs.Count; i < requested; i++) OnRefusalAvoidance.Invoke(artist,
				new Record { recordId = $"live:{artist.artistId}:{year}:unfilled:{i}", primaryGenre = artist.primaryGenre }, "live-unfilled");
		return songs;
	}
	// Deterministically sample across several pools (a genre's adjacent-family cover sources) and
	// return the best-scoring song -- bounded cost, never a full-catalog scan.
	private static SongComposition SampleBestAcross(
		SimulatedArtist artist, Record record, int year, string salt, IReadOnlyList<SongComposition>[] pools,
		bool applyFatigue = false
	) => SampleBestAcross(artist, record, year, salt, pools, applyFatigue, out _);
	private static SongComposition SampleBestAcross(
		SimulatedArtist artist, Record record, int year, string salt, IReadOnlyList<SongComposition>[] pools,
		bool applyFatigue, out float bestScore
	) {
		bestScore = -1f;
		int total = 0;
		foreach (var p in pools) total += p?.Count ?? 0;
		if (total == 0) return null;
		SongComposition best = null;
		int take = Mathf.Min(CatalogSampleSize, total);
		for (int i = 0; i < take; i++) {
			float u = StableUnit(artist.artistId, record.recordId, year, $"{salt}{i}");
			int gidx = (int)(u * total) % total;
			SongComposition s = ResolveGlobal(pools, gidx);
			if (s == null || s.originYear > year || ProfessionalWritingMarket.NeedsFirstRecordingLicense(s)) continue;
			if (RejectedSample(s, artist, record, year)) continue;
			Observe(artist, record, s, record.primaryGenre, year, "pool", salt);
			float score = SampleScore(s, artist, record, year, applyFatigue);
			if (score > bestScore || (PolarSongBehavior.UsePolarFitSelection && score == bestScore && (best == null || GenreFit(s, record.primaryGenre) > GenreFit(best, record.primaryGenre)))) { bestScore = score; best = s; }
		}
		return best;
	}
	private static float SampleScore(SongComposition s, SimulatedArtist artist, Record record, int year, bool applyFatigue) {
#pragma warning disable CS0618
		float score = PolarSongBehavior.UsePolarFitSelection ? PolarSongBehavior.SelectionScore(PolarSongBehavior.Fit(s, artist, record.primaryGenre, year)) : LegacySelectionScore(s, year);
#pragma warning restore CS0618 // legacy path, reached only when polar selection is off
		// Recent-hit covers: prefer the less-worn song so covers spread across many hits and the
		// 3rd/4th cover of one hit (or a definitive #1) is avoided -- without cutting the bucket share.
		if (applyFatigue) score *= CoverFatigueShadow(s);
		return score;
	}

	// Repertoire influence: a song a member carried in from another act competes with the sample (with a bonus for
	// being known), if it is one this source's pools would offer. Null keeps the sampled song.
	private static SongComposition CarriedCover(SimulatedArtist artist, Record record, Genre genre, int year, bool hit,
		float sampledScore, out CarriedSong carrier, out Musician person) {
		carrier = null; person = null;
		if (!RepertoireInfluenceService.Enabled) return null;
		var families = CoverSourceFamilies(genre);
		var rule = RepertoireProvenance.CurrentEstablishmentRule();
		bool Eligible(SongComposition s) =>
			!ProfessionalWritingMarket.NeedsFirstRecordingLicense(s) && s.originYear <= year && System.Array.IndexOf(families, CompositionCatalogService.PoolFamilyOf(s)) >= 0 &&
			(hit ? CompositionCatalogService.IsCoverableHit(s) && (genre == Genre.EasyListening || MediaCutRecordingAccess(s, genre))
				: (s.isStandard || LiveRepertoire.AuditPhase >= 5 && CompositionCatalogService.IsCoverableHit(s)) &&
				  RepertoireProvenance.GameplayStandard(s, year, rule) && MediaCutRecordingAccess(s, genre)) &&
			!RejectedSample(s, artist, record, year);
		return RepertoireInfluenceService.BestCarried(artist, Eligible, s => SampleScore(s, artist, record, year, hit),
			sampledScore, out carrier, out person);
	}

	private static SongComposition ResolveGlobal(IReadOnlyList<SongComposition>[] pools, int gidx) {
		foreach (var p in pools) {
			int c = p?.Count ?? 0;
			if (gidx < c) return p[gidx];
			gidx -= c;
		}
		return null;
	}

	// Deterministically sample up to CatalogSampleSize songs from a list and return the best-scoring
	// by craft*fit -- bounded cost, never a full-catalog scan.
	private static SongComposition SampleBest(
		IReadOnlyList<SongComposition> pool, SimulatedArtist artist, Record record, int year,
		string salt, System.Func<SongComposition, bool> filter
	) {
		if (pool == null || pool.Count == 0) return null;
		SongComposition best = null;
		float bestScore = -1f;
		int take = Mathf.Min(CatalogSampleSize, pool.Count);
		for (int i = 0; i < take; i++) {
			float u = StableUnit(artist.artistId, record.recordId, year, $"{salt}{i}");
			int idx = (int)(u * pool.Count) % pool.Count;
			SongComposition s = pool[idx];
			if (s == null || s.originYear > year || filter != null && !filter(s)) continue;
			if (RejectedSample(s, artist, record, year, salt == "pro")) continue;
			Observe(artist, record, s, record.primaryGenre, year, "pool", salt);
#pragma warning disable CS0618
			float score = PolarSongBehavior.UsePolarFitSelection ? PolarSongBehavior.SelectionScore(PolarSongBehavior.Fit(s, artist, record.primaryGenre, year)) : LegacySelectionScore(s, year);
#pragma warning restore CS0618 // legacy path, reached only when polar selection is off
			if (salt == "pro" && ProfessionalWritingMarket.Enabled && ChartManager.Instance?.GetLabelById(artist.labelId) is AILabel reader)
				score = ProfessionalWritingMarket.DemoRead(s, reader) * (PolarSongBehavior.UsePolarFitSelection ? score : 1);
			if (salt == "pro" && ActCollaborators.Enabled) score *= ActCollaborators.Preference(artist, s);
			if (score > bestScore || (PolarSongBehavior.UsePolarFitSelection && score == bestScore && (best == null || GenreFit(s, record.primaryGenre) > GenreFit(best, record.primaryGenre)))) { bestScore = score; best = s; }
		}
		return best;
	}

	[System.Obsolete("Compatibility-only catalogue ranking; never use for polar decisions.")]
	private static float LegacySelectionScore(SongComposition song, int year) => song.GetCraftScore() + song.GetFamiliarityForYear(year) * 0.2f;

	// ---- Deterministic weighted pick ---------------------------------------------------------

	private static SelectedSongMaterial WeightedPick(
		List<MaterialCandidate> candidates, SimulatedArtist artist, Record record, int year
	) {
		float total = 0f;
		foreach (var c in candidates) total += c.Score;
		if (total <= 0f) return candidates[0].Material;
		float roll = StableUnit(artist.artistId, record.recordId, year, "pick") * total;
		float acc = 0f;
		foreach (var c in candidates) {
			acc += c.Score;
			if (roll <= acc) return c.Material;
		}
		return candidates[candidates.Count - 1].Material;
	}

	// FNV-1a over (artist, record, year, salt) folded to [0,1). Same style as ScoutingPerception;
	// the record id makes each release an independent draw, so successive releases can diverge.
	private static ulong HashChars(ulong hash, string s) {
		if (s != null) foreach (char c in s) { hash ^= c; hash *= 1099511628211UL; }
		return hash;
	}
	private static ulong HashChar(ulong hash, char c) => (hash ^ c) * 1099511628211UL;
	private static ulong HashInt(ulong hash, int v) {
		System.Span<char> buf = stackalloc char[16];
		v.TryFormat(buf, out int len, provider: System.Globalization.CultureInfo.InvariantCulture);
		for (int i = 0; i < len; i++) { hash ^= buf[i]; hash *= 1099511628211UL; }
		return hash;
	}
	private static float StableUnit(string artistId, string recordId, int year, string salt) {
		ulong hash = 14695981039346656037UL;
		hash = HashChars(hash, artistId);
		hash = HashChar(hash, '|');
		hash = HashChars(hash, recordId);
		hash = HashChar(hash, '|');
		hash = HashInt(hash, year);
		hash = HashChar(hash, '|');
		hash = HashChars(hash, salt);
		hash = HashChars(hash, "|SongMaterialV1");
		return (hash >> 40) * (1f / 16777216f);
	}
}

/// <summary>Normalized source-mix shares {artist-written, professional, standard, recent-hit, traditional}
/// for a genre/year -- the calibrated decade prior, shared by singles selection and AlbumMaterialPlan.</summary>
public struct SourceShares {
	public float Aw, Pro, Std, Hit, Trad;
}

/// <summary>The outcome of a material decision: which song, from what source, with expected traits.</summary>
public sealed class SelectedSongMaterial {
	public PolarArrangementProposal PolarProposal;
	internal string ReferenceSubjectId;
	public SongComposition Song;
	public SongMaterialSource Source;
	public bool IsCover;
	public string OriginalRecordId;
	public string OriginalArtistId;
	public float ExpectedHook;
	public float ExpectedCompositionQuality;
	public float ExpectedLyricQuality;
	public float FamiliarityAtRelease;
	public float ArrangementOriginality;
	public float ProfessionalPolish;
	public float ArtistIdentityFit;
	/// <summary>Repertoire influence: the song a member carried in from another act, and who. Null otherwise.</summary>
	internal CarriedSong Carried;
	internal Musician CarriedBy;
}

internal sealed class MaterialCandidate {
	public SelectedSongMaterial Material;
	public float Score;
}
