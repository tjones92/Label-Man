using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Godot;

public enum BookSongState { Unrecorded, Recorded, Shelved }

/// <summary>One finished song in a writer's book (SimTools/WriterSongStockDirective.md §4.1). Its traits are fixed when
/// it is written; the catalogue composition minted at its first master carries the same <see cref="SongId"/>.</summary>
public sealed class BookSong {
	public string SongId, Title;
	/// <summary>The act the lead writer was in when the song was finished.</summary>
	public string ArtistId;
	/// <summary>Writer person IDs, lead first; a co-written song sits in each of these books.</summary>
	public List<string> Writers = new();
	public List<string> WriterNames = new();
	public List<float> Shares = new();
	public Genre Genre;
	public int WrittenDay, Ordinal;
	/// <summary>Kept from the opening "best of k drafts" book rather than written on the clock.</summary>
	public bool Opening;
	public float Craft, Hook, Lyric, Originality;
	public BookSongState State;
	/// <summary>The master (or opening-career side) that spent it.</summary>
	public string RecordId;
	public int RecordedDay = -1;
}

/// <summary>A writer's book and writing clock. Keyed by person, so a departing member keeps both.</summary>
public sealed class WriterBook {
	public string PersonId;
	public List<string> Book = new();
	public int EntryDay, NextSongDay, Ordinal, Drafts, Written, LastSongDay;
}

public sealed class WriterSongStockSaveData {
	public int Version { get; set; } = WriterSongStock.StateVersion;
	public Dictionary<string, WriterBook> Writers { get; set; } = new();
	public Dictionary<string, BookSong> Songs { get; set; } = new();
	public Dictionary<string, long> Counters { get; set; } = new();
}

/// <summary>
/// --writer-song-stock (control --no-writer-song-stock), SimTools/WriterSongStockDirective.md. Songs belong to writers
/// (people). Each writer has a book of finished, unrecorded songs and a writing clock; a song is one keyed draw around the
/// writer's craft with σ <see cref="Sigma"/>, so a strong writer can miss and a modest writer's one excellent song comes
/// from selection over years of drafts (the opening book), not from a bonus. AI own material, own sessions, LP tracks and
/// the player's originals all spend the same book; a song is spent once, when its first master is committed. Every draw is
/// a stable keyed hash on (person, ordinal): no GD.Rand, no shared stream. Off: nothing here runs and nothing is saved.
/// </summary>
public static class WriterSongStock {
	public const string Switch = "--writer-song-stock";
	public const string ControlSwitch = "--no-writer-song-stock";
	public const int StateVersion = 1;
	/// <summary>Song-to-song spread of a writer's hook (directive §4.2 start value).</summary>
	public static float Sigma { get; private set; } = 0.10f;
	/// <summary>Finished songs a year for an average active writer, ±50% keyed per person. The directive's start value was 8;
	/// at 8 a writer's book refilled faster than the act released, so the label always picked the best of a deep pool and
	/// originals got better, not scarcer (wss104-onr8 in the results). --writer-song-stock-rate=R overrides.</summary>
	public static float BaseRate { get; private set; } = 4f;
	/// <summary>LP track slots leave an act's best this-many book songs for its singles (directive §4.5: LP tracks draw from
	/// the book after the single slots). --writer-song-stock-lp-reserve=N overrides; 0 lets LPs take the best.</summary>
	public static int LpSingleReserve { get; private set; } = 2;
	/// <summary>Songs kept from the opening drafts (directive §4.3, B). The start value 4 gave every writer four best-of-k songs,
	/// so even modest writers entered 1960 with several elevated originals (wss104-on in the results); 1 is the directive's
	/// one-song act. --writer-song-stock-opening-book=B overrides.</summary>
	public static int OpeningBook { get; private set; } = 1;
	public const int MaxWritingYears = 5;
	/// <summary>Unrecorded songs a writer keeps; past this the weakest is set aside as never-finished material. Bounds the
	/// save and stops a writer nobody records from building a best-of-dozens book (an added parameter; see the results).</summary>
	public const int BookCap = 12;
	/// <summary>Share of a writer's clock songs co-written with another credited writer in the act.</summary>
	public const float CoWriteShare = 0.35f;
	/// <summary>The fallback writer of an act with no flagged writer writes at the existing 80% discount.</summary>
	public const float UnflaggedCraftScale = 0.8f;

	private static bool configured;
	public static bool Enabled { get; private set; }
	private static WriterSongStockSaveData state = new();
	// A song cut into a master that has not been committed yet (same tick as generation, or until a slate commit). Never
	// saved: the weekly step drops what was not committed, so the song goes back into the book.
	private static readonly Dictionary<string, string> reserved = new(StringComparer.Ordinal);
	// Compositions handed out for a chooser to weigh but not yet registered (construct-before-choose, §3.6).
	private static readonly Dictionary<SongComposition, BookSong> previews = new(ReferenceEqualityComparer.Instance);

	public static event Action<string> OnOwnSessionEmpty;

	public static void Configure(IEnumerable<string> arguments) {
		if (configured) return;
		bool on = false, off = false;
		foreach (string argument in arguments ?? Array.Empty<string>()) {
			if (argument == Switch) on = true;
			if (argument == ControlSwitch) off = true;
			if (argument.StartsWith(Switch + "-rate=", StringComparison.Ordinal)) BaseRate = Parse(argument);
			if (argument.StartsWith(Switch + "-sigma=", StringComparison.Ordinal)) Sigma = Parse(argument);
			if (argument.StartsWith(Switch + "-lp-reserve=", StringComparison.Ordinal)) LpSingleReserve = (int)Parse(argument);
			if (argument.StartsWith(Switch + "-opening-book=", StringComparison.Ordinal)) OpeningBook = Math.Max(1, (int)Parse(argument));
		}
		Enabled = on && !off;
		configured = true;
		if (Enabled) GD.Print(FormattableString.Invariant($"WRITER_SONG_STOCK on rate={BaseRate} sigma={Sigma} lpReserve={LpSingleReserve} openingBook={OpeningBook}"));
	}

	private static float Parse(string argument) {
		string value = argument[(argument.IndexOf('=') + 1)..];
		if (!float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) || v < 0f)
			throw new ArgumentException("Bad value: " + argument);
		return v;
	}

	internal static void SetForChecks(bool value) { configured = true; Enabled = value; }
	public static bool HasState => state.Writers.Count > 0 || state.Songs.Count > 0;
	public static IReadOnlyDictionary<string, BookSong> Songs => state.Songs;
	public static IReadOnlyDictionary<string, WriterBook> Writers => state.Writers;
	public static IReadOnlyDictionary<string, long> Counters => state.Counters;
	internal static void Count(string key, long n = 1) => state.Counters[key] = state.Counters.GetValueOrDefault(key) + n;

	// ---- dates ---------------------------------------------------------------------------------------------------

	private static readonly DateTime Epoch = new(1900, 1, 1);
	public static int DayOf(GameDate d) => (int)(new DateTime(d.year, Math.Clamp(d.month, 1, 12), Math.Clamp(d.day, 1, 28 + 3)) - Epoch).TotalDays;
	public static GameDate DateOf(int day) { DateTime t = Epoch.AddDays(day); return new GameDate(t.Year, t.Month, t.Day); }
	public static int YearOf(int day) => Epoch.AddDays(day).Year;
	internal static int Today => DayOf(TimeManager.Instance?.CurrentDate ?? GameDate.StartDate);

	// ---- keyed draws --------------------------------------------------------------------------------------------

	private static float Unit(string key) => BandLife.Unit("wss|" + key);
	/// <summary>A standard normal from two keyed uniforms (Box-Muller): the tails matter here, so not Irwin-Hall.</summary>
	internal static float Normal(string key) {
		double u1 = 1.0 - Unit(key + "|n1"), u2 = Unit(key + "|n2");
		return (float)(Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2));
	}

	// ---- who writes (§4.4) ---------------------------------------------------------------------------------------

	/// <summary>Writing now: in the lineup and not away (drafted, jailed, injured, retired or dead).</summary>
	internal static bool Available(Musician m) => m != null && m.isActive &&
		m.lifeState is MemberLifeState.Active or MemberLifeState.StudioOnly;

	/// <summary>The act's credited writers: its available flagged writers, else its single most creative available member.</summary>
	internal static List<Musician> CreditedWriters(SimulatedArtist artist, out bool flagged) {
		var list = new List<Musician>();
		flagged = false;
		if (artist?.members == null) return list;
		foreach (Musician m in artist.members) if (m != null && m.isPrimaryWriter && Available(m)) list.Add(m);
		if (list.Count > 0) { flagged = true; list.Sort((a, b) => string.CompareOrdinal(a.personId, b.personId)); return list; }
		Musician best = null;
		// --group-writer-craft: an act with no flagged writer writes through its lead singer, not its most creative member.
		if (GroupWriterRealism.CraftEnabled) {
			best = artist.members.FirstOrDefault(m => m != null && m.isLeadVocalist && Available(m));
			if (best != null) { list.Add(best); return list; }
		}
		foreach (Musician m in artist.members)
			if (Available(m) && (best == null || m.creativity > best.creativity ||
				m.creativity == best.creativity && string.CompareOrdinal(m.personId, best.personId) < 0)) best = m;
		if (best != null) list.Add(best);
		return list;
	}

	internal static float PersonCraft(Musician m, bool flagged) => Mathf.Clamp(m.creativity * (flagged ? 1f : UnflaggedCraftScale), 0f, 1f);

	/// <summary>§4.4: the act's writer craft from its active credited writers only, replacing the max over every member.</summary>
	internal static float ActCraft(SimulatedArtist artist) {
		var writers = CreditedWriters(artist, out bool flagged);
		float best = 0f;
		foreach (Musician m in writers) best = Math.Max(best, PersonCraft(m, flagged));
		// --group-writer-craft: the credited writers' craft is the act's; the act score is a summary of the same people.
		if (GroupWriterRealism.CraftEnabled && writers.Count > 0) return best;
		return Mathf.Clamp(artist.songwritingAbility * 0.6f + best * 0.4f, 0f, 1f);
	}

	// ---- the writer's clock and book (§4.2, §4.3) ---------------------------------------------------------------------

	internal static float Rate(Musician m) =>
		BaseRate * (0.5f + Unit($"rate|{m.personId}")) * (0.85f + 0.30f * Mathf.Clamp(m.creativity, 0f, 1f));

	private static int Interval(Musician m, int ordinal) =>
		Math.Max(7, (int)Math.Round(365f / Rate(m) * (0.5f + Unit($"gap|{m.personId}|{ordinal}"))));

	/// <summary>The mean performance hook of the act at a neutral studio: the term the composition-hook formula carries.</summary>
	private static float PerformanceHook(SimulatedArtist artist) =>
		Mathf.Clamp(artist.songwritingAbility * 0.55f + SingleStudioModifier.BaseQuality(artist.CalculateBaseQuality(), 1f) * 0.35f + 0.03f, 0f, 1f);

	private readonly struct Draft {
		public readonly int Ordinal; public readonly float Craft, Hook, Lyric, Originality;
		public Draft(int ordinal, float craft, float hook, float lyric, float originality) { Ordinal = ordinal; Craft = craft; Hook = hook; Lyric = lyric; Originality = originality; }
	}

	/// <summary>One song: the composition-hook formula without its noise term, plus σ·z, with correlated noise on the other traits.</summary>
	private static Draft DrawSong(Musician m, bool flagged, Musician co, bool coFlagged, SimulatedArtist artist, int ordinal, int year) {
		Genre genre = GenreCatalog.MapLegacy(artist.primaryGenre, year);
		float era = SongMaterialSelectionService.GetArtistWrittenEraWeight(genre, year);
		float craft = PersonCraft(m, flagged);
		TeamWritingService.Crafts team = default;
		if (co != null) {
			craft = Math.Max(craft, PersonCraft(co, coFlagged));
			if (BandLife.TeamWritingEnabled)
				team = TeamWritingService.Delta(new[] { TeamWritingService.Of(m), TeamWritingService.Of(co) }, 0,
					BandLifeService.FindEdge(artist, m, co)?.rivalry ?? 0f);
		}
		string key = $"song|{m.personId}|{ordinal}";
		float z1 = Normal(key + "|h"), z2 = Normal(key + "|c"), z3 = Normal(key + "|l"), z4 = Normal(key + "|o");
		float w = TeamWritingService.TeamCraftWeight;
		float craftMean = Mathf.Clamp(craft * 0.80f + era * 0.10f + w * team.Melody, 0f, 1f);
		float hookMean = ArtistWrittenHookScale.Hook(craftMean, craft, 0f, PerformanceHook(artist), w * team.Hook);
		float hook = Mathf.Clamp(hookMean + Sigma * z1, 0f, 1f);
		float quality = Mathf.Clamp(craftMean + 0.8f * Sigma * (0.8f * z1 + 0.6f * z2), 0f, 1f);
		float lyric = Mathf.Clamp(craft * 0.70f + era * 0.10f + w * team.Lyric + 0.7f * Sigma * (0.6f * z1 + 0.8f * z3), 0f, 1f);
		float originality = Mathf.Clamp(m.creativity * 0.6f + 0.2f + 0.05f * z4, 0f, 1f);
		return new Draft(ordinal, quality, hook, lyric, originality);
	}

	private static string SongIdFor(string personId, int ordinal) => $"wss_{personId}_{ordinal}";

	private static BookSong Keep(WriterBook book, Musician m, Musician co, SimulatedArtist artist, Draft d, int day, bool opening) {
		int year = YearOf(day);
		Genre genre = GenreCatalog.MapLegacy(artist.primaryGenre, year);
		string id = SongIdFor(m.personId, d.Ordinal);
		var song = new BookSong {
			SongId = id, ArtistId = artist.artistId, Genre = genre, WrittenDay = day, Ordinal = d.Ordinal, Opening = opening,
			Craft = d.Craft, Hook = d.Hook, Lyric = d.Lyric, Originality = d.Originality, State = BookSongState.Unrecorded,
			Title = NameGenerator.Instance?.ClaimSongTitle(artist.primaryGenre, year, "wss|" + id, artist.artistId) ?? $"Untitled {d.Ordinal + 1}"
		};
		song.Writers.Add(m.personId); song.WriterNames.Add(m.FullName); song.Shares.Add(co == null ? 1f : 0.5f);
		if (co != null) { song.Writers.Add(co.personId); song.WriterNames.Add(co.FullName); song.Shares.Add(0.5f); }
		state.Songs[id] = song;
		book.Book.Add(id);
		if (co != null) EnsureWriter(co, artist, day).Book.Add(id);
		book.Written++;
		if (!opening) {
			book.LastSongDay = Math.Max(book.LastSongDay, day);
			// --writer-growth: finishing it teaches; a stronger partner teaches more, a sour one less.
			Lesson(m, co, artist, day);
			if (co != null) Lesson(co, m, artist, day);
		}
		Count(opening ? "opening-kept" : co != null ? "written-cowrite" : "written");
		Trim(book);
		if (co != null && state.Writers.TryGetValue(co.personId, out var coBook)) Trim(coBook);
		return song;
	}

	private static void Lesson(Musician learner, Musician partner, SimulatedArtist artist, int day) {
		if (!BandLife.WriterGrowth) return;
		float worth = 1f;
		if (partner != null) {
			if (partner.creativity > learner.creativity) worth = 1.5f;
			float rivalry = BandLifeService.FindEdge(artist, learner, partner)?.rivalry ?? 0f;
			if (rivalry > 0.5f) worth *= 0.7f;
		}
		MemberGrowthService.WriterLesson(learner, worth, YearOf(day));
	}

	/// <summary>Past <see cref="BookCap"/>, the weakest unreserved song is set aside, from every book it sits in.</summary>
	private static void Trim(WriterBook book) {
		while (book.Book.Count > BookCap) {
			BookSong weakest = null;
			foreach (string id in book.Book)
				if (state.Songs.TryGetValue(id, out var s) && !reserved.ContainsKey(id) &&
					(weakest == null || s.Hook < weakest.Hook || s.Hook == weakest.Hook && string.CompareOrdinal(s.SongId, weakest.SongId) > 0)) weakest = s;
			if (weakest == null) return;
			Shelve(weakest, "book-cap");
		}
	}

	private static void Shelve(BookSong song, string reason) {
		foreach (string pid in song.Writers) if (state.Writers.TryGetValue(pid, out var w)) w.Book.Remove(song.SongId);
		state.Songs.Remove(song.SongId);
		NameGenerator.Instance?.ReleaseSongTitle(song.ArtistId, song.Title);
		Count("shelved:" + reason);
	}

	/// <summary>The day a writer first enters the book world: the later of the world's start, their act's formation and
	/// their joining, never after today.</summary>
	private static readonly Dictionary<int, int> yearEntryDayCache = new();
	internal static int DefaultEntryDay(Musician m, SimulatedArtist artist, int today) {
		int year = Math.Max(GameDate.StartDate.year, Math.Max(m.joinedYear, artist?.formedYear ?? 0));
		if (!yearEntryDayCache.TryGetValue(year, out int day))
			yearEntryDayCache[year] = day = DayOf(new GameDate(year, 1, 1));
		return Math.Min(today, day);
	}

	/// <summary>
	/// §4.3: on first entry a writer has years of drafts behind them. Draw k = writingYears × rate drafts and keep the best
	/// <see cref="OpeningBook"/>; the rest were never finished. Idempotent: a writer is entered once, keyed, so a new
	/// contract or band name never brings a second opening stock.
	/// </summary>
	internal static WriterBook EnsureWriter(Musician m, SimulatedArtist artist, int entryDay) {
		if (state.Writers.TryGetValue(m.personId, out var book)) return book;
		book = new WriterBook { PersonId = m.personId, EntryDay = entryDay };
		state.Writers[m.personId] = book;
		int entryYear = YearOf(entryDay);
		int startYear = Math.Max(m.birthYear + 15, artist != null && artist.formedYear > 0 ? artist.formedYear - 2 : entryYear - MaxWritingYears);
		int writingYears = Math.Clamp(entryYear - startYear, 1, MaxWritingYears);
		int k = Math.Max(1, (int)Math.Round(writingYears * Rate(m)));
		bool flagged = m.isPrimaryWriter;
		var drafts = new List<Draft>(k);
		for (int i = 0; i < k; i++) drafts.Add(DrawSong(m, flagged, null, false, artist, i, entryYear));
		foreach (Draft d in drafts.OrderByDescending(d => d.Hook).ThenBy(d => d.Ordinal).Take(OpeningBook))
			Keep(book, m, null, artist, d, entryDay, opening: true);
		book.Drafts = k;
		book.Ordinal = k;
		book.NextSongDay = entryDay + Interval(m, k);
		Count("writers");
		Count("opening-drafts", k);
		return book;
	}

	/// <summary>Runs a writer's clock up to <paramref name="today"/>: one finished song per due date while they can write.</summary>
	internal static void Advance(WriterBook book, Musician m, SimulatedArtist artist, int today) {
		while (book.NextSongDay <= today) {
			int day = book.NextSongDay, ordinal = book.Ordinal;
			if (Available(m)) {
				// A flagged writer writes at full craft; an act's unflagged fallback writer at the 80% discount.
				Musician co = CoWriter(m, artist, ordinal, m.isPrimaryWriter);
				Keep(book, m, co, artist, DrawSong(m, m.isPrimaryWriter, co, co != null, artist, ordinal, YearOf(day)), day, opening: false);
			} else Count("clock-away");
			book.Ordinal++;
			book.NextSongDay = day + (int)(Interval(m, ordinal + 1) * (1f + Math.Max(0f, m.tiredness - 0.5f)));
		}
	}

	private static Musician CoWriter(Musician m, SimulatedArtist artist, int ordinal, bool flagged) {
		if (!flagged || artist?.members == null) return null;
		var others = artist.members.Where(o => o != null && o != m && o.isPrimaryWriter && Available(o))
			.OrderBy(o => o.personId, StringComparer.Ordinal).ToList();
		if (others.Count == 0) return null;
		bool pact = artist.writingPartnerships?.Any(p => p.pact && (p.personA == m.personId || p.personB == m.personId)) == true;
		if (!pact && Unit($"co|{m.personId}|{ordinal}") >= CoWriteShare) return null;
		return others[Math.Min(others.Count - 1, (int)(Unit($"co-pick|{m.personId}|{ordinal}") * others.Count))];
	}

	/// <summary>Brings every credited writer of the act up to today and returns the unrecorded, unreserved songs in their
	/// books, best hook first (co-writes once).</summary>
	internal static List<BookSong> ActBook(SimulatedArtist artist, int today = int.MinValue) {
		var result = new List<BookSong>();
		if (!Enabled || artist == null) return result;
		if (today == int.MinValue) today = Today;
		var writers = CreditedWriters(artist, out _);
		var seen = new HashSet<string>(StringComparer.Ordinal);
		foreach (Musician m in writers) {
			WriterBook book = EnsureWriter(m, artist, DefaultEntryDay(m, artist, today));
			Advance(book, m, artist, today);
		}
		foreach (Musician m in writers) {
			foreach (string id in state.Writers[m.personId].Book) {
				if (!seen.Add(id) || reserved.ContainsKey(id) || !state.Songs.TryGetValue(id, out var s) || s.State != BookSongState.Unrecorded) continue;
				result.Add(s);
			}
		}
		result.Sort((a, b) => b.Hook != a.Hook ? b.Hook.CompareTo(a.Hook) : string.CompareOrdinal(a.SongId, b.SongId));
		return result;
	}

	internal static BookSong Best(SimulatedArtist artist, ICollection<string> exclude = null, int skip = 0) {
		if (exclude == null && skip == 0) {
			if (!Enabled || artist == null) return null;
			int today = Today;
			var writers = CreditedWriters(artist, out _);
			foreach (Musician m in writers) {
				WriterBook book = EnsureWriter(m, artist, DefaultEntryDay(m, artist, today));
				Advance(book, m, artist, today);
			}
			BookSong best = null;
			foreach (Musician m in writers) {
				foreach (string id in state.Writers[m.personId].Book) {
					if (reserved.ContainsKey(id) || !state.Songs.TryGetValue(id, out var s) || s.State != BookSongState.Unrecorded) continue;
					if (best == null || s.Hook > best.Hook || s.Hook == best.Hook && string.CompareOrdinal(s.SongId, best.SongId) < 0)
						best = s;
				}
			}
			return best;
		}
		foreach (BookSong s in ActBook(artist)) if ((exclude == null || !exclude.Contains(s.SongId)) && skip-- <= 0) return s;
		return null;
	}

	internal static BookSong Get(string songId) => songId != null && state.Songs.TryGetValue(songId, out var s) ? s : null;
	internal static bool IsBookSong(string songId) => songId != null && songId.StartsWith("wss_", StringComparison.Ordinal);
	internal static bool Spendable(string songId) => Get(songId) is { State: BookSongState.Unrecorded } && !reserved.ContainsKey(songId);

	// ---- compositions, reservation and spend (§4.1, §4.5) --------------------------------------------------------------

	/// <summary>The song as a composition a chooser can weigh: authored but unregistered, uncredited, unspent.</summary>
	internal static SongComposition Preview(BookSong s, Record record, SimulatedArtist artist, AILabel label, int year) {
		var song = CompositionCatalogService.GetSong(s.SongId);
		if (song != null) return song;
		song = CompositionCatalogService.ComposeArtistOriginal(s.SongId, s.Title, record, artist, label, s.Genre, year,
			s.Craft, s.Hook, s.Lyric, s.Originality);
		previews[song] = s;
		return song;
	}

	/// <summary>The chooser picked this composition: register and credit it once and hold it for the master
	/// <paramref name="reserveKey"/>. Nothing is spent until that master is committed. False if the song is gone, unless it
	/// is another act's song already out: that is a cover, and there is nothing to hold.</summary>
	internal static bool Claim(SongComposition song, SimulatedArtist artist, string reserveKey, int year) {
		if (song == null || !IsBookSong(song.songId)) return true;
		BookSong s = Get(song.songId);
		if (s == null || s.State != BookSongState.Unrecorded) return !song.awaitsRelease && song.originArtistId != artist?.artistId;
		if (reserved.ContainsKey(s.SongId)) return false;
		previews.Remove(song);
		if (CompositionCatalogService.GetSong(s.SongId) == null) {
			CowritingService.CreditBookSong(song, artist, s.Writers, s.WriterNames, s.Shares, reserveKey, year);
			CompositionCatalogService.RegisterArtistOriginal(song);
			Count("registered");
		}
		reserved[s.SongId] = reserveKey;
		return true;
	}

	/// <summary>Claim by id (the shortlist and the player): the registered composition, or null if the song is gone.</summary>
	internal static SongComposition Take(string songId, Record record, SimulatedArtist artist, AILabel label, int year, string reserveKey) {
		BookSong s = Get(songId);
		if (s == null || s.State != BookSongState.Unrecorded || reserved.ContainsKey(songId)) return null;
		SongComposition song = Preview(s, record, artist, label, year);
		return Claim(song, artist, reserveKey, year) ? song : null;
	}

	/// <summary>A hold whose song the session did not use after all (refused at the session): back to the book.</summary>
	internal static void Unclaim(string songId) { if (songId != null) reserved.Remove(songId); }

	/// <summary>The master was committed (paid session or release): spend every song held for it or its LP tracks that the
	/// master actually carries. A hold the master did not use (a player placement cut instead) goes back to the book.</summary>
	internal static void CommitRecord(Record record) {
		if (!Enabled || record == null || reserved.Count == 0) return;
		string id = record.recordId, tracks = record.recordId + "_t";
		List<string> held = null;
		foreach (var pair in reserved)
			if (pair.Value == id || pair.Value.StartsWith(tracks, StringComparison.Ordinal)) (held ??= new()).Add(pair.Key);
		if (held == null) return;
		held.Sort(StringComparer.Ordinal);
		foreach (string songId in held) {
			if (record.songId == songId || OnAlbum(record.album, songId))
				Spend(songId, reserved[songId], record.format == ReleaseFormat.Album ? "lp-track" : record.isPlayerOwned ? "player" : "single");
			else { reserved.Remove(songId); Count("hold-unused"); }
		}
	}

	private static bool OnAlbum(Album album, string songId) {
		if (album == null) return false;
		if (album.nonSingleTracks != null) foreach (AlbumTrack t in album.nonSingleTracks) if (t?.songId == songId) return true;
		if (album.trackRefs != null) foreach (AlbumTrack t in album.trackRefs) if (t?.songId == songId) return true;
		return false;
	}

	private static void Spend(string songId, string recordKey, string route) {
		reserved.Remove(songId);
		BookSong s = Get(songId);
		if (s == null || s.State != BookSongState.Unrecorded) return;
		s.State = BookSongState.Recorded;
		s.RecordId = recordKey;
		s.RecordedDay = Today;
		foreach (string pid in s.Writers) if (state.Writers.TryGetValue(pid, out var w)) w.Book.Remove(songId);
		// Hearing it back on a record teaches as much as writing it did.
		if (BandLife.WriterGrowth && route != "opening-career")
			foreach (string pid in s.Writers) MemberGrowthService.WriterLesson(ArtistManager.Instance?.GetMusician(pid), 1f, YearOf(s.RecordedDay));
		Count("spent:" + route);
	}

	/// <summary>Week end: an uncommitted hold (a master that never released) returns its song to the book.</summary>
	public static void AfterCompletedWeek() {
		if (!Enabled) return;
		if (reserved.Count > 0) Count("reservation-dropped", reserved.Count);
		reserved.Clear();
		previews.Clear();
		RecentreWriters();
	}

	private static void RecentreWriters() {
		if (!BandLife.WriterGrowth) return;
		var writing = new List<(Musician, float)>(state.Writers.Count);
		foreach (string pid in state.Writers.Keys.OrderBy(k => k, StringComparer.Ordinal)) {
			Musician m = ArtistManager.Instance?.GetMusician(pid);
			if (Available(m)) writing.Add((m, Rate(m)));
		}
		MemberGrowthService.RecentreWriters(writing, YearOf(Today));
	}

	// ---- the player's writing (§4.6) -------------------------------------------------------------------------------------

	/// <summary>Days a focused session pulls the due writer's clock forward.</summary>
	public const int SessionFocusDays = 7;
	/// <summary>However hard the desk pushes, a writer finishes at most one song per this many days.</summary>
	public const int MinSongGapDays = 14;

	/// <summary>
	/// A desk writing session (Write a New Song: one writer; Band Room: the selected pair). The writer whose clock is due
	/// soonest works; the session pulls that clock forward by <see cref="SessionFocusDays"/>, never closer than
	/// <see cref="MinSongGapDays"/> to their last finished song. If it comes due today the song is finished now, by the same
	/// keyed draw (a pair at team craft); otherwise the work is banked and nothing new arrives. Null: nothing new yet.
	/// </summary>
	internal static BookSong WritingSession(SimulatedArtist artist, IReadOnlyList<Musician> writers, int today, out int daysToGo) {
		daysToGo = 0;
		var team = writers.Where(Available).Distinct().OrderBy(m => m.personId, StringComparer.Ordinal).ToList();
		if (!Enabled || artist == null || team.Count == 0) return null;
		foreach (Musician m in team) Advance(EnsureWriter(m, artist, DefaultEntryDay(m, artist, today)), m, artist, today);
		Musician lead = team.OrderBy(m => state.Writers[m.personId].NextSongDay).ThenBy(m => m.personId, StringComparer.Ordinal).First();
		WriterBook book = state.Writers[lead.personId];
		int floor = (book.LastSongDay > 0 ? book.LastSongDay : book.EntryDay) + MinSongGapDays;
		book.NextSongDay = Math.Max(book.NextSongDay - SessionFocusDays, Math.Min(book.NextSongDay, floor));
		if (book.NextSongDay > today) { daysToGo = book.NextSongDay - today; Count("session-banked"); return null; }
		Musician co = team.FirstOrDefault(m => m != lead);
		int ordinal = book.Ordinal;
		BookSong song = Keep(book, lead, co, artist, DrawSong(lead, lead.isPrimaryWriter, co, co?.isPrimaryWriter ?? false, artist, ordinal, YearOf(today)), today, opening: false);
		book.Ordinal++;
		book.NextSongDay = today + Interval(lead, ordinal + 1);
		Count("session-written");
		return state.Songs.ContainsKey(song.SongId) ? song : null;
	}

	// ---- own sessions (§4.5) ------------------------------------------------------------------------------------------

	internal static void LogOwnSessionEmpty(SimulatedArtist artist, AILabel label, int week, string fallback) {
		Count("own-session-empty:" + fallback);
		string line = $"WRITER_SONG_STOCK own-session-empty week={week} label={label?.labelId} artist={artist?.artistId} fallback={fallback}";
		GD.Print(line);
		OnOwnSessionEmpty?.Invoke(fallback);
	}

	// ---- opening careers (§4.3) -----------------------------------------------------------------------------------------

	/// <summary>
	/// A pre-1960 history: the act's writers enter at its first year, their clocks run through the history, and each
	/// self-written public single spends the best song left. Which singles were self-written is a keyed draw at the
	/// act's source-mix self-writing share for that year, tilted by craft as shortlist arrivals are.
	/// </summary>
	internal static void ReplayOpeningCareer(SimulatedArtist artist, IReadOnlyList<PublicReleaseEntry> history, int start, int year) {
		if (!Enabled || artist == null || history == null) return;
		var writers = CreditedWriters(artist, out _);
		if (writers.Count == 0) return;
		int entry = DayOf(new GameDate(start, 1, 1));
		foreach (Musician m in writers) EnsureWriter(m, artist, Math.Min(entry, DefaultEntryDay(m, artist, int.MaxValue)));
		float craft = ActCraft(artist);
		int index = 0, spent = 0;
		foreach (var e in history.Select((e, i) => (e, i)).OrderBy(x => x.e.year).ThenBy(x => x.i)) {
			index++;
			if (e.e.format != ReleaseFormat.Single || e.e.year >= year) continue;
			Genre genre = GenreCatalog.MapLegacy(artist.primaryGenre, e.e.year);
			float aw = SongMaterialSelectionService.GetSourceMixShares(genre, e.e.year, artist.primaryGenre).Aw;
			float p = Mathf.Clamp(aw * (0.4f + 1.2f * craft), 0f, 0.9f);
			if (Unit($"opening-self|{artist.artistId}|{e.i}") >= p) continue;
			int day = DayOf(new GameDate(e.e.year, 7, 1));
			BookSong best = ActBook(artist, day).FirstOrDefault();
			if (best == null) { Count("opening-self-empty"); continue; }
			Spend(best.SongId, $"opening:{artist.artistId}:{e.i}", "opening-career");
			spent++;
		}
		Count("opening-careers");
		if (spent > 0) GD.Print($"WRITER_SONG_STOCK opening artist={artist.artistId} start={start} selfSingles={spent}");
	}

	// ---- save --------------------------------------------------------------------------------------------------------------

	public static void CaptureWorld(WorldSaveData world) { if (world != null) world.WriterSongStock = Enabled || HasState ? state : null; }

	/// <summary>Old saves (no block) rebuild books lazily from the keyed §4.3 draws; nothing is spent but what is recorded.</summary>
	public static void RehydrateWorld(WorldSaveData world) {
		reserved.Clear(); previews.Clear();
		state = world?.WriterSongStock ?? new WriterSongStockSaveData();
	}

	public static void Reset() {
		foreach (BookSong s in state.Songs.Values) NameGenerator.Instance?.ReleaseSongTitle(s.ArtistId, s.Title);
		state = new WriterSongStockSaveData(); reserved.Clear(); previews.Clear();
	}

	// ---- audit -------------------------------------------------------------------------------------------------------------

	/// <summary>Every song still known (books and spent), for the recount script.</summary>
	public static void WriteAudit(string path) {
		var sb = new StringBuilder();
		sb.AppendLine("songId,leadWriter,coWriter,artistId,ordinal,opening,writtenDay,writtenYear,genre,craft,hook,lyric,state,recordId,recordedDay");
		static string R(float v) => v.ToString("0.0000", CultureInfo.InvariantCulture);
		foreach (BookSong s in state.Songs.Values.OrderBy(s => s.SongId, StringComparer.Ordinal))
			sb.Append(s.SongId).Append(',').Append(s.Writers[0]).Append(',').Append(s.Writers.Count > 1 ? s.Writers[1] : "").Append(',')
				.Append(s.ArtistId).Append(',').Append(s.Ordinal).Append(',').Append(s.Opening ? 1 : 0).Append(',').Append(s.WrittenDay).Append(',')
				.Append(YearOf(s.WrittenDay)).Append(',').Append(s.Genre).Append(',').Append(R(s.Craft)).Append(',').Append(R(s.Hook)).Append(',')
				.Append(R(s.Lyric)).Append(',').Append(s.State).Append(',').Append(s.RecordId ?? "").Append(',').Append(s.RecordedDay).AppendLine();
		File.WriteAllText(path, sb.ToString());
		var summary = string.Join(" ", state.Counters.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => $"{p.Key}={p.Value}"));
		GD.Print($"WRITER_SONG_STOCK summary writers={state.Writers.Count} songs={state.Songs.Count} {summary}");
	}
}
