using System;
using System.Collections.Generic;
using System.Linq;
using LabelMan.Naming;

/// <summary>Reconciles opening chart data written before the warm-up used issue dates.</summary>
internal static class OpeningChartSaveRepair {
	internal static void Apply(WorldSaveData world) {
		if (world == null) return;
		var artists = world.Artists.Where(a => a?.artistId != null).ToDictionary(a => a.artistId, StringComparer.Ordinal);
		var names = artists.Values.Select(a => a.stageName).ToHashSet(StringComparer.OrdinalIgnoreCase);
		var revisedNames = new Dictionary<string, string>(StringComparer.Ordinal);
		foreach (var artist in artists.Values.OrderBy(a => a.artistId, StringComparer.Ordinal)) {
			if (!artist.instrumentalPerformance || !CastClaim.FromLiteral(artist.stageName, false).VocalGroup ||
				artist.members?.FirstOrDefault(m => m != null && m.isBandLeader) is not { } leader) continue;
			string oldName = artist.stageName;
			string billing = artist.members.Count(m => m != null) == 1 ? leader.FullName : $"{leader.FullName} and the Players";
			string candidate = billing;
			for (int suffix = 2; !names.Add(candidate); suffix++) candidate = $"{billing} ({suffix})";
			revisedNames.Add(artist.artistId, oldName);
			artist.stageName = candidate;
			foreach (var issue in artist.publicIssues?.Values ?? Enumerable.Empty<ActRelease>())
				if (issue?.artistName == oldName) issue.artistName = candidate;
		}

		GameDate start = GameDate.StartDate;
		GameDate ending = world.ChartWeekEndingYear > 0
			? new GameDate(world.ChartWeekEndingYear, world.ChartWeekEndingMonth, world.ChartWeekEndingDay)
			: start.AddDays(start.DaysUntil(DayOfWeek.Saturday));
		foreach (var runtime in world.Records) {
			var record = runtime?.baseRecord;
			if (record?.artistId == null || !artists.TryGetValue(record.artistId, out var artist)) continue;
			if (revisedNames.TryGetValue(record.artistId, out string original) && record.artistName == original)
				record.artistName = artist.stageName;
			if (world.ChartWeek != 0 || record.recordId?.StartsWith("gen_", StringComparison.Ordinal) != true ||
				record.releaseDate.year <= 0 || record.releaseDate > start) continue;
			// A legacy catalog entry preserves its issue date more precisely than the independently rolled roster years.
			artist.formedYear = Math.Min(artist.formedYear, record.releaseDate.year);
			if (record.labelId == artist.labelId) artist.signedYear = Math.Min(artist.signedYear, record.releaseDate.year);
			int possibleWeeks = ending.WeeksDifference(record.releaseDate) + 1;
			int ageAdjustment = possibleWeeks - runtime.weeksSinceRelease;
			runtime.weeksSinceRelease = possibleWeeks;
			runtime.weeksOnChart = Math.Min(runtime.weeksOnChart, possibleWeeks);
			runtime.weeksInTopTen = Math.Min(runtime.weeksInTopTen, runtime.weeksOnChart);
			if (runtime.lastChartedAge >= 0) runtime.lastChartedAge = Math.Max(1, runtime.lastChartedAge + ageAdjustment);
			if (runtime.lastSalesAboveRetirementFloorAge >= 0)
				runtime.lastSalesAboveRetirementFloorAge = Math.Max(1, runtime.lastSalesAboveRetirementFloorAge + ageAdjustment);
			if (possibleWeeks == 1) {
				runtime.peakPosition = runtime.currentPosition;
				runtime.weeksOnChart = runtime.currentPosition > 0 ? 1 : 0;
				runtime.weeksInTopTen = runtime.currentPosition is > 0 and <= 10 ? 1 : 0;
				runtime.lastChartedAge = runtime.currentPosition > 0 ? 1 : -1;
				runtime.lastWeekPosition = 0;
				runtime.isBullet = runtime.isAnchor = runtime.isFastestRiser = runtime.isSteepestFaller = false;
			}
			RepairMaster(world.Composition, record.masterId, record.releaseDate);
			RepairMaster(world.Composition, record.bSideMasterId, record.releaseDate);
			foreach (var track in record.album?.nonSingleTracks ?? Array.Empty<AlbumTrack>()) {
				if (track == null) continue;
				track.releaseDate = record.releaseDate;
				RepairMaster(world.Composition, track.masterId, record.releaseDate);
			}
		}

		if (world.ChartWeek != 0) return;
		var labels = world.Labels.Where(l => l?.Label?.labelId != null).ToDictionary(l => l.Label.labelId, l => l.Label.labelName, StringComparer.Ordinal);
		foreach (var artist in artists.Values) {
			if (artist.labelId == null || !labels.TryGetValue(artist.labelId, out string label)) continue;
			if (artist.signedYear > 0) artist.signedYear = Math.Max(artist.signedYear, artist.formedYear);
			OpeningCareerService.RestoreCountedSingles(artist, label, start.year, artist.releaseHistory?.Count ?? 0);
		}
	}

	private static void RepairMaster(CompositionSaveData catalog, string id, GameDate issued) {
		if (id == null || catalog?.PolarMasters?.GetValueOrDefault(id) is not { } master) return;
		if (new GameDate(master.recordingYear, master.recordingMonth, master.recordingDay) > issued) {
			master.recordingYear = issued.year;
			master.recordingMonth = issued.month;
			master.recordingDay = issued.day;
		}
		if (master.songId != null && catalog.Songs?.GetValueOrDefault(master.songId) is { } song && song.originYear > issued.year)
			song.originYear = issued.year;
	}
}
