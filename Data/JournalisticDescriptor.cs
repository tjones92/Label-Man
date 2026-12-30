using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The trade-paper voice on chart cards, record cards, act files and label files. This class only gathers what the
/// simulation actually holds about the subject (chart run, the record's traits, its song's writers and taxonomy, the
/// title's content tags, the act's lineup and history, the label's tier and hits) into fact objects; the wording lives
/// in TradePressPhrases, where every sentence is gated on the fact it names.
///
/// Opening a card is a UI act, so nothing here draws from a game stream: wording is a hash of the subject (and, for
/// records, the week), so a card reads the same way if it is opened twice in a week and never moves the simulation.
/// </summary>
public static class JournalisticDescriptor {

	// === RECORDS ===

	/// <summary>
	/// The record's blurb. <paramref name="listName"/> and <paramref name="listRank"/> place the record on a genre or regional
	/// list instead of the Hot 100: the bullet, anchor, run length and peak are Hot 100 facts, and a country record at #1 on
	/// its own list can be #2 on the Hot 100 or off it altogether (position 0).
	/// </summary>
	public static string DescribeRecord(RecordRuntimeData record, string listName = null, int listRank = 0, int listLastRank = -1) =>
		record?.baseRecord == null ? "" : TradePressPhrases.DescribeRecord(FactsFor(record, listName, listRank, listLastRank));

	internal static RecordFacts FactsFor(RecordRuntimeData record, string listName = null, int listRank = 0, int listLastRank = -1) {
		var r = record.baseRecord;
		SimulatedArtist ArtistOf(string id) => string.IsNullOrEmpty(id) ? null : ArtistManager.Instance?.GetArtist(id);
		var artist = ArtistOf(r.artistId);
		bool flip = r.bSideIsPlugSide;
		var song = CompositionCatalogService.GetSong(flip ? r.bSideSongId : r.songId);
		var taxonomy = PolarSongMetadataService.Get(r.PlugMasterId)?.taxonomy;
		var source = flip ? r.bSideSongSource : r.songSource;
		bool cover = (!flip && r.isCover) || source is SongMaterialSource.CoverRecentHit or SongMaterialSource.CoverCatalogSong;
		var writers = new List<string>();
		for (int i = 0; !flip && i < (r.songwriterNames?.Length ?? 0); i++) {
			var type = i < (r.songwriterTypes?.Length ?? 0) ? r.songwriterTypes[i] : WriterEntityType.Unknown;
			if (type is WriterEntityType.Traditional or WriterEntityType.PublicDomain or WriterEntityType.HouseCredit) continue;
			string name = r.songwriterNames[i];
			// Publishing offices credit unnamed staff as "Staff Writer" / "Staff Writer 3": a placeholder, not a person.
			if (string.IsNullOrWhiteSpace(name) || name.StartsWith("Staff Writer", System.StringComparison.Ordinal)) continue;
			if (!writers.Contains(name)) writers.Add(name);
		}
		string First<T>(IEnumerable<T> values, T unknown) where T : struct =>
			values?.Where(v => !EqualityComparer<T>.Default.Equals(v, unknown)).Select(v => v.ToString()).FirstOrDefault();
		var form = taxonomy?.formOverride ?? song?.defaultForm;
		var meter = taxonomy?.meterOverride ?? song?.defaultMeter;
		bool instrumental = taxonomy?.vocalPresence == SongVocalPresence.Instrumental;
		var manager = ChartManager.Instance;
		var chart = r.format == ReleaseFormat.Album ? manager?.GetCurrentAlbumChart() : manager?.GetCurrentChart();
		var displaced = listName == null && record.currentPosition == 1 && record.lastWeekPosition != 1
			? chart?.FirstOrDefault(x => x != record && x.lastWeekPosition == 1)?.baseRecord : null;
		var tracks = r.album?.GetAllTracks().Where(t => t != null).ToList();
		var feature = tracks?.Where(t => !string.IsNullOrWhiteSpace(t.title) && t.title != r.title)
			.OrderBy(t => t.peakPosition > 0 ? t.peakPosition : int.MaxValue).ThenByDescending(t => t.quality).FirstOrDefault();
		var labelId = string.IsNullOrEmpty(record.releaseLabelId) ? r.labelId : record.releaseLabelId;
		var prior = artist == null ? null : ChartHistory(artist).Where(h => h.Year <= r.releaseDate.year &&
			h.Id != r.recordId && h.Title != r.title && h.Album == (r.format == ReleaseFormat.Album) &&
			(h.Year < r.releaseDate.year || h.Day < r.releaseDate)).OrderBy(h => h.Peak).ThenByDescending(h => h.Year).FirstOrDefault();
		return new RecordFacts {
			Previous = listName == null ? record.lastWeekPosition : listLastRank,
			Displaced = displaced?.title, OtherSide = r.bSideTitle, Flipped = flip,
			PreviousHit = prior?.Title, PreviousPeak = prior?.Peak ?? 0,
			TrackCount = tracks?.Count ?? 0, FeaturedCut = feature?.title, CutPeak = feature?.peakPosition ?? 0,
			AlbumKind = r.album?.albumFormat.ToString(), Archetype = taxonomy?.archetype.ToString(),
			Producer = r.creativePlan?.credits is { committed: true, producer: not null, coProducer: null } credits ? credits.producer.name : null,
			SourceAlbum = string.IsNullOrEmpty(r.sourceAlbumRecordId) ? null : manager?.GetRecordRuntimeData(r.sourceAlbumRecordId)?.baseRecord?.title,
			ReleaseId = r.recordId, Key = $"{r.recordId}|{record.weeksSinceRelease}",
			Title = r.title, ArtistName = r.artistName, LabelName = manager?.GetLabelById(labelId)?.labelName,
			Band = artist != null && artist.type is ArtistType.Band or ArtistType.Duo or ArtistType.Trio or ArtistType.VocalGroup,
			Album = r.format == ReleaseFormat.Album,
			Position = listName != null ? listRank : record.currentPosition, ListName = listName,
			Bullet = record.isBullet, Anchor = record.isAnchor, Fastest = record.isFastestRiser, Steepest = record.isSteepestFaller, WeeksOnChart = record.weeksOnChart, Peak = record.peakPosition,
			WeeksInTopTen = record.weeksInTopTen,
			Hook = r.hookStrength, Production = r.productionQuality, Originality = r.originality, Danceability = r.danceability,
			EarlierReleases = artist != null ? System.Math.Max(0, artist.totalReleases - 1) : 0,
			Cover = cover, Standard = source == SongMaterialSource.CoverStandard,
			Traditional = source is SongMaterialSource.TraditionalPublicDomain or SongMaterialSource.AdaptedTraditional,
			Adapted = source == SongMaterialSource.AdaptedTraditional,
			WrittenByAct = !cover && source is SongMaterialSource.ArtistWritten or SongMaterialSource.ArtistCowrittenWithProfessional,
			CoWritten = !cover && source == SongMaterialSource.ArtistCowrittenWithProfessional,
			ProfessionalSong = !cover && source is SongMaterialSource.LabelStaffWriter or SongMaterialSource.ExternalProfessional,
			OriginalArtist = cover && !flip ? ArtistOf(r.originalArtistId)?.stageName
				?? (string.IsNullOrEmpty(r.originalRecordId) ? null : ChartManager.Instance?.GetRecordRuntimeData(r.originalRecordId)?.baseRecord?.artistName) : null,
			Publisher = string.IsNullOrWhiteSpace(song?.rights?.publisherName) || song.rights.publisherName == "Legacy Publisher" ? null : song.rights.publisherName,
			Writers = writers,
			Form = form is null or SongForm.Unknown ? null : form.ToString(),
			Meter = meter is null or SongMeter.Unknown or SongMeter.FourFour ? null : meter.ToString(),
			VocalApproach = instrumental ? null : First(taxonomy?.vocalApproaches, SongVocalApproach.Unknown),
			LyricMode = instrumental ? null : First(taxonomy?.lyricModes?.Where(m => m != SongLyricMode.Instrumental), SongLyricMode.Unknown),
			ProductionStyle = taxonomy == null || taxonomy.production == SongProduction.Unknown ? null : taxonomy.production.ToString(),
			Instrumental = instrumental,
			DurationSeconds = taxonomy?.durationSeconds ?? (r.durationSeconds > 0 ? r.durationSeconds : null),
			ContentTags = song?.contentTagIds?.ToList() ?? new List<string>(),
			RadioHeat = record.radioHeat, WordOfMouth = record.wordOfMouth, RegionalBreakouts = record.regionalBreakoutCount,
			UnitsThisWeek = record.unitsThisWeek, UnitsLastWeek = record.unitsPreviousWeek, OwnRecord = r.isPlayerOwned,
			GrammyNominee = record.isGrammyNominated, GrammyWinner = record.isGrammyWinner,
			Genre = GenreNameFormatter.Format(r.primaryGenre),
			SecondGenre = r.secondaryGenre != r.primaryGenre ? GenreNameFormatter.Format(r.secondaryGenre) : null
		};
	}

	// === CHART MOVEMENT ===

	public static string GetChartMovementComment(RecordRuntimeData record) =>
		record.currentPosition > 0 && record.lastWeekPosition == 0 && record.weeksOnChart > 1
			? $"Back on the chart at #{record.currentPosition}."
			: TradePressPhrases.Movement($"{record.baseRecord?.recordId}|{record.weeksSinceRelease}|move", record.lastWeekPosition, record.currentPosition);

	/// <summary>The same remark for a place on a genre list. <paramref name="lastRank"/> is 0 for a new entry and -1 where the list
	/// keeps no week-on-week memory (regional action), which has nothing to say about movement.</summary>
	public static string GetListMovementComment(RecordRuntimeData record, int rank, int lastRank) =>
		lastRank < 0 ? "" : TradePressPhrases.Movement($"{record.baseRecord?.recordId}|{record.weeksSinceRelease}|list", lastRank, rank);

	/// <summary>Where the record is known, from each region's awareness; empty when no region knows it.</summary>
	public static string GetRegionalPerformanceHint(RecordRuntimeData record, List<MarketRegion> regions) {
		var known = regions.Where(region => record.regionalData.ContainsKey(region.regionId))
			.Select(region => (region.regionName, record.regionalData[region.regionId].awareness)).ToList();
		return TradePressPhrases.Regions($"{record.baseRecord?.recordId}|{record.weeksSinceRelease}|regions", known);
	}

	// === ARTISTS ===

	// Public issues can outlive the live chart. Keep the current pressing when both sources have it.
	private sealed record ChartCredit(string Id, string Title, bool Album, int Peak, int Year, GameDate? Day, int Now);

	private static IEnumerable<ChartCredit> ChartHistory(SimulatedArtist act) {
		var seen = new HashSet<string>();
		foreach (var row in ChartManager.Instance?.GetAllRecords() ?? new List<RecordRuntimeData>()) {
			if (row?.baseRecord is not { } r || r.artistId != act.artistId || string.IsNullOrWhiteSpace(r.title)) continue;
			seen.Add(r.recordId);
			if (row.peakPosition > 0) yield return new(r.recordId, r.title, r.format == ReleaseFormat.Album,
				row.peakPosition, r.releaseDate.year, r.releaseDate, row.currentPosition);
		}
		if (ActHistory.Enabled) foreach (var issue in ActHistory.Releases(act)) {
			if (issue.peak <= 0 || !seen.Add(issue.recordId) || string.IsNullOrWhiteSpace(issue.title)) continue;
			yield return new(issue.recordId, issue.title, issue.format == ReleaseFormat.Album, issue.peak, issue.issued.year, issue.issued, 0);
		}
		if (act.publicHistory != null) foreach (var e in act.publicHistory)
			if (e is { peakPosition: > 0 } && !string.IsNullOrWhiteSpace(e.title))
				yield return new(null, e.title, e.format == ReleaseFormat.Album, e.peakPosition, e.year, null, 0);
	}

	public static string DescribeArtist(ArtistPublicProfile artist) {
		var active = artist.personnel.Where(p => p.isActive).ToList();
		int guitars = active.Count(p => p.role is MusicianRole.LeadGuitar or MusicianRole.RhythmGuitar);
		var parts = new List<string>();
		foreach (var p in active) {
			string part = p.role switch {
				MusicianRole.LeadVocals or MusicianRole.BackingVocals => "vocals",
				MusicianRole.LeadGuitar or MusicianRole.RhythmGuitar => guitars > 1 ? Phrase.Number(guitars) + " guitars" : "guitar",
				MusicianRole.Bass => "bass", MusicianRole.Drums => "drums", MusicianRole.Piano => "piano", MusicianRole.Organ => "organ",
				MusicianRole.Saxophone => "sax", MusicianRole.Trumpet => "trumpet", MusicianRole.Harmonica => "harmonica",
				MusicianRole.Violin => "violin", MusicianRole.Percussion => "percussion", _ => null
			};
			if (part != null && !parts.Contains(part)) parts.Add(part);
		}
		string origin = string.IsNullOrWhiteSpace(artist.homeCity) ? null : artist.homeCity;
		var act = string.IsNullOrWhiteSpace(artist.artistId) ? null : ArtistManager.Instance?.GetArtist(artist.artistId);
		var credits = act == null ? new List<ChartCredit>() : ChartHistory(act).ToList();
		var current = credits.Where(c => c.Now > 0).OrderBy(c => c.Now).FirstOrDefault();
		var best = credits.Where(c => c.Title != current?.Title).OrderBy(c => c.Peak).ThenByDescending(c => c.Year).FirstOrDefault();
		return TradePressPhrases.DescribeArtist(new ArtistFacts {
			Current = current?.Title, Rank = current?.Now ?? 0, CurrentLp = current?.Album == true,
			BestEarlier = best != null && current != null && (best.Year < current.Year || best.Day < current.Day),
			Best = best?.Title, BestPeak = best?.Peak ?? 0, BestYear = best?.Year ?? 0, BestLp = best?.Album == true,
			Orchestra = act?.type == ArtistType.Orchestra,
			Director = act?.type == ArtistType.Orchestra ? active.FirstOrDefault()?.name : null,
			Lead = active.FirstOrDefault(p => p.role == MusicianRole.LeadVocals)?.name,
			Partner = active.Count == 2 ? active.LastOrDefault(p => p.role != MusicianRole.LeadVocals)?.name : null,
			Inactive = artist.careerState is CareerState.Retired or CareerState.Disbanded,
			Key = artist.artistId, Name = artist.name,
			Genre = GenreNameFormatter.Format(artist.primaryGenre),
			SecondGenre = artist.secondaryGenre != artist.primaryGenre ? GenreNameFormatter.Format(artist.secondaryGenre) : null,
			Origin = origin, Base = string.IsNullOrEmpty(artist.baseCity) ? null : artist.baseCity,
			BaseInferred = artist.baseEvidence == PlaceEvidence.Inferred, Band = artist.isBand,
			// A solo act is a "singer" unless the file shows them playing an instrument and not singing.
			Singer = active.Count == 0 || active.Any(p => p.role is MusicianRole.LeadVocals or MusicianRole.BackingVocals),
			FormedYear = artist.formedYear, Signed = !string.IsNullOrEmpty(artist.labelId), LabelName = artist.labelName == artist.labelId ? null : artist.labelName,
			Charted = artist.totalCharted, Top40 = artist.top40Hits, Top10 = artist.top10Hits, NumberOnes = artist.numberOneHits,
			Highest = artist.highestPosition, WeeksOnChart = artist.totalWeeksOnChart, Releases = artist.totalRecordsReleased,
			Members = active.Count, FoundersRemaining = active.Count(p => p.isFoundingMember),
			Departed = artist.personnel.Count(p => !p.isActive),
			Parts = artist.isBand ? parts : parts.Where(p => p != "vocals").ToList()
		});
	}

	// === LABELS ===

	public static string DescribeLabel(AILabel label) => TradePressPhrases.DescribeLabel(new LabelFacts {
		Key = label.labelId, Name = label.labelName, City = string.IsNullOrEmpty(label.headquartersCity) ? null : label.headquartersCity,
		Founder = string.IsNullOrEmpty(label.founderName) ? null : label.founderName, Tier = label.tier.ToString(),
		FoundedYear = label.foundedYear, Roster = label.roster?.Count(a => a != null) ?? 0, Releases = label.totalReleases,
		Top40 = label.top40Hits, NumberOnes = label.numberOneHits, RiskTolerance = label.riskTolerance,
		Genres = (label.preferredGenres ?? System.Array.Empty<Genre>()).Select(g => GenreNameFormatter.Format(g)).Distinct().ToList()
	});
}
