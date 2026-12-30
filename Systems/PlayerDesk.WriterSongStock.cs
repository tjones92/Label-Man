using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// --writer-song-stock on the player's desk (SimTools/WriterSongStockDirective.md §4.6). The player hears, signs, writes with
/// and cuts the same book songs the AI does: a live original carries its book song's ID and real traits, the studio prints
/// that composition, and Write a New Song / a Band Room session advance the writers' clock instead of minting a draft per
/// press. Off: none of this runs.
/// </summary>
public partial class PlayerDesk {
	/// <summary>Give a heard set's originals the act's actual book songs, best first: ID, title and a read of the real
	/// hook. An original the writers have nothing finished for is dropped from the set: they do not play songs they lack.</summary>
	internal static void AttachBookSongs(List<RepertoireItem> set, SimulatedArtist artist, Func<float, float> read) {
		if (!WriterSongStock.Enabled || set == null || artist == null) return;
		var taken = new HashSet<string>(set.Where(i => i.SongId != null).Select(i => i.SongId), StringComparer.Ordinal);
		var book = WriterSongStock.ActBook(artist).Where(s => !taken.Contains(s.SongId)).ToList();
		int next = 0;
		for (int i = 0; i < set.Count; i++) {
			RepertoireItem item = set[i];
			if (!item.IsOriginal || item.SongId != null || item.Recorded) continue;
			if (next >= book.Count) { set.RemoveAt(i--); continue; }
			BookSong s = book[next++];
			item.SongId = s.SongId;
			item.Title = s.Title;
			if (read == null) continue;   // notebook evidence carries no fresh read
			item.ReadHook = read(s.Hook);
			item.ReadQuality = read(s.Craft);
		}
	}

	/// <summary>Book songs of a roster act the player has no entry for yet (written on the clock since signing).</summary>
	private IEnumerable<MaterialChoice> UnlistedBookChoices(SimulatedArtist artist) {
		if (!WriterSongStock.Enabled || artist == null) yield break;
		var listed = new HashSet<string>(StringComparer.Ordinal);
		foreach (RepertoireItem item in RepertoireFor(artist.artistId)) if (item.SongId != null) listed.Add(item.SongId);
		foreach (Song song in songs) if (song.ArtistId == artist.artistId && song.SongId != null) listed.Add(song.SongId);
		foreach (BookSong s in WriterSongStock.ActBook(artist))
			if (!listed.Contains(s.SongId))
				yield return new MaterialChoice { Kind = MaterialKind.Original, Title = s.Title, SongId = s.SongId, Detail = OwnBy(s.SongId, artist) + " (new)" };
	}

	/// <summary>"their own, by Junior": a promise of a song can only be kept by cutting the right one.</summary>
	private static string OwnBy(string songId, SimulatedArtist artist) {
		var names = WriterSongStock.Enabled && WriterSongStock.Get(songId) is { } s && artist?.members != null
			? s.Writers.Select(id => artist.members.FirstOrDefault(m => m.personId == id)?.firstName).Where(n => n != null).ToList() : new List<string>();
		return names.Count == 0 || artist.members.Count < 2 ? "their own" : "their own, by " + string.Join(" and ", names);
	}

	/// <summary>The songs the studio will offer as "new": finished by their writers and not yet entered anywhere else.</summary>
	internal IEnumerable<MaterialChoice> NewBookSongsFor(SimulatedArtist artist) => UnlistedBookChoices(artist);

	/// <summary>A written song (desk or Band Room) as a songbook entry carrying the book song's identity.</summary>
	private Song SongbookEntry(BookSong s, SimulatedArtist artist, GameDate date, bool staff = false) {
		var song = new Song {
			SongId = s.SongId, Title = s.Title, ArtistId = artist.artistId, Genre = artist.primaryGenre, Written = date,
			Hook = s.Hook, Originality = s.Originality,
			Danceability = Mathf.Clamp(0.45f + 0.2f * BandLife.Normal("wss-dance|" + s.SongId), 0.2f, 0.95f),
			TeamPersonIds = s.Writers.ToList(), WithStaffWriter = staff
		};
		songs.Add(song);
		return song;
	}

	/// <summary>Write a New Song under the switch: the act's lead credited writer works a session on their clock.</summary>
	private bool WriteBookSong(SimulatedArtist artist, GameDate today, out string message) {
		var writers = WriterSongStock.CreditedWriters(artist, out _);
		if (writers.Count == 0) { message = $"Nobody in {artist.stageName} is free to write."; Changed?.Invoke(); return true; }
		Musician lead = writers.OrderByDescending(m => m.creativity).ThenBy(m => m.personId, StringComparer.Ordinal).First();
		BookSong s = WriterSongStock.WritingSession(artist, new[] { lead }, WriterSongStock.DayOf(today), out int daysToGo);
		if (s == null) {
			message = daysToGo > 0 ? $"{lead.firstName} worked on it. Nothing new yet." : $"{lead.firstName} worked on it. Nothing worth keeping.";
			Note($"{artist.stageName}: {message}");
			Changed?.Invoke();
			return true;
		}
		SongbookEntry(s, artist, today);
		Note($"{artist.stageName} finished \"{s.Title}\".");
		message = "Finished a song.";
		Changed?.Invoke();
		return true;
	}

	/// <summary>A Band Room pair session under the switch: the pair's clock, the same draw at team craft.</summary>
	private void DeliverBookWritingSession(SimulatedArtist a, WritingSessionPending w, GameDate date) {
		var writers = w.TeamPersonIds.Select(id => a.members.FirstOrDefault(m => m?.personId == id)).Where(m => m != null).ToList();
		BookSong s = WriterSongStock.WritingSession(a, writers, WriterSongStock.DayOf(date), out _);
		if (s == null) { Note($"{a.stageName}'s writing session didn't finish anything yet."); return; }
		SongbookEntry(s, a, date);
		Note($"{a.stageName} {ActGrammar.Verb(a, "has", "have")} a new one from the writing session: \"{s.Title}\".");
	}

	/// <summary>The studio cuts the book song itself: its stored traits, registered once, spent with this master.</summary>
	private SelectedSongMaterial ResolveBookOriginal(string songId, SimulatedArtist artist, Record record, int year) {
		SongComposition song = WriterSongStock.Take(songId, record, artist, Label, year, record.recordId);
		return song == null ? null : SongMaterialSelectionService.BuildArtistOriginalForSong(Label, artist, record, song, record.primaryGenre, year);
	}
}
