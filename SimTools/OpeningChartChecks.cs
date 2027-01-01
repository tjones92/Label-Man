using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using LabelMan.Naming;

internal static class OpeningChartChecks {
	internal static void Run() {
		CheckChart("fresh", requirePreOpeningCatalog: true);
		int year = TimeManager.Instance.CurrentDate.year;
		foreach (var artist in ArtistManager.Instance.GetAllArtists()) {
			if (artist.publicHistory != null) foreach (var entry in artist.publicHistory) {
				if (entry.regionId != null) Require(SceneRegionAdapter.ToId(entry.regionId) == entry.regionId, "Noncanonical release region");
				if (artist.openingArchetype == OpeningCareerArchetype.FormerStar && entry.peakPosition == 1)
					Require(entry.year <= 1954, "Former star peaked after the cutoff");
			}
			if (!OpeningCareers.IsTeenIdolGenre(artist.formationPrimaryGenre)) continue;
			Require(artist.formedYear >= year - 2 && artist.formedYear < year, $"{artist.artistId}: teen act outside the opening cohort");
			if (artist.GetLeadSinger() is { } lead) Require(lead.GetAge(year) <= 26, $"{artist.artistId}: opening teen lead older than 26");
		}
		const string slotArg = "--opening-chart-slot=";
		string slot = OS.GetCmdlineUserArgs().SingleOrDefault(a => a.StartsWith(slotArg, StringComparison.Ordinal))?[slotArg.Length..];
		if (slot == null) {
			CheckGenerators(year);
			return;
		}
		Require(SaveGameService.Load(slot, out string message), message);
		CheckChart(slot);
	}

	// Mutates only the disposable test world, after the opening assertions.
	private static void CheckGenerators(int year) {
		foreach (Genre genre in GenreDomains.Current) {
			var trio = ArtistManager.Instance.GenerateArtist(ArtistType.Trio, genre, year, null);
			Require(trio.members.Count == 3 && trio.members.Count(m => m.isBandLeader) == 1, $"Invalid trio for {genre}");
			Require(trio.members.All(m => !string.IsNullOrEmpty(m.ethnicity)), $"Trio member without a background for {genre}");   // a mixed act may have several
		}
		var generator = new LabelGenerator();
		for (int i = 0; i < 64; i++) {
			var label = generator.GenerateSingleLabel(null, year, LabelTier.Small, legacyIdentity: true);
			Require(label.foundedYear <= year, "Future label founding date");
		}
		var names = NameGenerator.Instance;
		var checkpoint = names.CaptureContinuation();
		string Draw() => names.GenerateLabelName(LabelArchetype.RegionalHustler, "Hart", "Detroit", year);
		var expected = Enumerable.Range(0, 12).Select(_ => Draw()).ToList();
		names.RestoreContinuation(checkpoint);
		Require(expected.SequenceEqual(Enumerable.Range(0, 12).Select(_ => Draw())), "Label names diverged after rewind");
		GD.Print("PROCEDURAL_GENERATION_CHECKS_PASS");
	}

	private static void CheckChart(string source, bool requirePreOpeningCatalog = false) {
		var chart = ChartManager.Instance;
		var hot = chart.GetCurrentChart();
		var albums = chart.GetCurrentAlbumChart();
		if (requirePreOpeningCatalog) Require(hot.Count == 100, $"Opening Hot 100 had {hot.Count} records");
		CheckRanks(hot, ReleaseFormat.Single);
		CheckRanks(albums, ReleaseFormat.Album);
		var all = chart.GetAllRecords();
		foreach (var runtime in all) {
			var r = runtime.baseRecord;
			int available = chart.ChartWeekEndingDate.WeeksDifference(r.releaseDate) + 1;
			Require(r.releaseDate <= chart.ChartWeekEndingDate && runtime.weeksOnChart <= available, $"{r.recordId}: weeks before issue");
			var artist = string.IsNullOrEmpty(r.artistId) ? null : ArtistManager.Instance.GetArtist(r.artistId);
			if (artist != null && r.recordId.StartsWith("gen_", StringComparison.Ordinal)) {
				if (requirePreOpeningCatalog)
					Require(r.releaseDate < GameDate.StartDate, $"{r.recordId}: opening catalog record issued on or after opening day");
				int earliest = r.labelId == artist.labelId ? Math.Max(artist.formedYear, artist.signedYear) : artist.formedYear;
				Require(r.releaseDate.year >= earliest, $"{r.recordId}: issued before formation or signing");
				Require(!artist.instrumentalPerformance || !CastClaim.FromLiteral(artist.stageName, false).VocalGroup, $"{r.recordId}: instrumental act with vocal billing");
			}
			CheckMaster(r.masterId, r.releaseDate);
			CheckMaster(r.bSideMasterId, r.releaseDate);
			foreach (var track in r.album?.nonSingleTracks ?? Array.Empty<AlbumTrack>()) CheckMaster(track.masterId, r.releaseDate);
		}
		int openingDaySingles = hot.Count(r => r.baseRecord.releaseDate == GameDate.StartDate);
		int openingDayAlbums = albums.Count(r => r.baseRecord.releaseDate == GameDate.StartDate);
		GD.Print($"OPENING_CHART_CHECK PASS source={source} singles={hot.Count} albums={albums.Count} records={all.Count} " +
			$"openingDaySingles={openingDaySingles} openingDayAlbums={openingDayAlbums}");
	}

	private static void CheckRanks(IReadOnlyList<RecordRuntimeData> chart, ReleaseFormat format) {
		Require(chart.Count > 0, $"Empty opening {format} chart");
		Require(chart.Select(r => r.baseRecord.recordId).Distinct().Count() == chart.Count, $"Duplicate {format} chart entry");
		for (int i = 0; i < chart.Count; i++) {
			var r = chart[i];
			Require(r.baseRecord.format == format && r.currentPosition == i + 1 && r.peakPosition > 0 &&
				r.peakPosition <= r.currentPosition && r.weeksOnChart > 0, $"{r.baseRecord.recordId}: invalid chart position or run");
		}
	}

	private static void CheckMaster(string id, GameDate issued) {
		if (PolarSongMetadataService.Get(id) is not { } master) return;
		Require(new GameDate(master.recordingYear, master.recordingMonth, master.recordingDay) <= issued, $"{id}: recorded after issue");
		if (CompositionCatalogService.GetSong(master.songId) is { } song)
			Require(song.originYear <= issued.year, $"{id}: {song.songId} written in {song.originYear}, issued in {issued.year}");
		if (master.taxonomy?.vocalPresence == SongVocalPresence.Instrumental)
			Require(master.taxonomy.lyricModes.SequenceEqual(new[] { SongLyricMode.Instrumental }) &&
				master.taxonomy.vocalApproaches.Length == 0, $"{id}: sung details on an instrumental");
	}

	private static void Require(bool condition, string message) {
		if (!condition) throw new InvalidOperationException(message);
	}
}
