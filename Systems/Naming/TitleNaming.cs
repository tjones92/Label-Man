// Systems/Naming/TitleNaming.cs
// Song- and album-title naming policy, Godot-free (the act/label counterpart is ActNaming.cs).
// NameGenerator delegates here and SimTools/TitleCensus runs this same class, so the census
// measures the game's own code path: routing, the self-titled / format branches, the
// uniqueness buckets.
//
// Titles are not cosmetic: CompetitorManager.GetDeterministicTrackTraits hashes each track title
// into hook / production / danceability. Any change to what this class returns re-baselines the sim
// (see SimTools/NamingFidelityNotes.md).

using System;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using LabelMan.Naming;

public sealed class TitleNaming {
	private readonly ActNaming _acts;
	private NameEngine Engine => _acts.Engine;
	private TemplateRouter Router => _acts.Router;

	public TitleNaming(ActNaming acts) { _acts = acts; }

	/// <summary>Avoid a title already used anywhere in the world while the draw budget allows.
	/// Off reproduces the pre-census behaviour (per-act uniqueness only); the census uses it for the baseline.</summary>
	public bool WorldUniqueness = true;
	private NameEngine.UniqueOptions _cachedSongOpts;
	private bool _cachedSongOptsWorldUnique;
	private bool _cachedSongOptsTitleSel;
	private NameEngine.UniqueOptions SongOpts {
		get {
			bool world = WorldUniqueness;
			bool sel = TitleSelection.Enabled;
			if (!world && !sel) return null;
			if (_cachedSongOpts != null && _cachedSongOptsWorldUnique == world && _cachedSongOptsTitleSel == sel)
				return _cachedSongOpts;
			_cachedSongOptsWorldUnique = world;
			_cachedSongOptsTitleSel = sel;
			return _cachedSongOpts = new NameEngine.UniqueOptions {
				SoftTaken = world ? WorldFull : null, SoftRecord = world ? RecordWorld : null, SoftAttempts = 24,
				Finalize = sel ? TitlePolish.Title : null,
				Accept = sel ? t => !_acts.IsReservedSong(t) : null,
				Fallbacks = () => new[] { "Evening at the Window", "One More Train Home" },
			};
		}
	}

	// ---- world-wide reuse. Real titles do recur (14% of 1960-64 Hot 100 entries share one), nearly always short ones, and
	// there are only a few hundred one-word titles to go round: with no repeats they nearly vanish. Three songs to a one-word
	// title gives the chart's own share (TitleCensus: 13.5%).
	// The n-th song to use a title is recorded in the n-th bucket, so the counts travel with the engine's saved buckets.
	private const int MaxHolders = 3;
	private static string WorldBucket(int holder) => "song|world" + (holder == 1 ? "" : "|" + holder);

	/// <summary>How many songs in the world may share this title before generation avoids it.</summary>
	public static int WorldLimit(string title) {
		var words = title.AsSpan().Trim(' ');
		return !words.IsEmpty && !words.Contains(' ') ? MaxHolders : 1;
	}

	private bool WorldFull(string title) => Engine.IsTaken(WorldBucket(WorldLimit(title)), title);

	private void RecordWorld(string title) {
		for (int n = 1; n <= MaxHolders; n++)
			if (!Engine.IsTaken(WorldBucket(n), title)) { Engine.Reserve(WorldBucket(n), new[] { title }); return; }
	}

	private void ReleaseWorld(string title) {
		for (int n = MaxHolders; n >= 1; n--)
			if (Engine.IsTaken(WorldBucket(n), title)) { Engine.Release(WorldBucket(n), title); return; }
	}

	// ================================================================ SONGS
	/// <summary>The set (or grammar symbol) a genre's song titles come from.</summary>
	public string ChooseSongSymbol(Genre genre, int year, IRandom rng) {
		// Ancestry-driven routing (docs D/E). A genre with no set and no family rung falls to the era blend.
		string key = Router.Resolve("songTitle", genre.ToString());
		if (key != null) return key;
		if (year < 1964) return "songTitle.early60s";
		if (year < 1967) return rng.Chance(0.5) ? "songTitle.early60s" : "songTitle.soul";
		return rng.Next(3) switch { 0 => "songTitle.psych", 1 => "songTitle.soul", _ => "songTitle.early60s" };
	}

	/// <summary>A runtime song title. <paramref name="artistKey"/> is a stable act id (never a display
	/// name): an act never repeats its own title, and a title already used anywhere in the world is
	/// avoided while the draw budget allows -- the period had several songs called "Forever", not
	/// twenty-two called "I Miss You".</summary>
	public string SongTitle(Genre genre, int year, string artistKey, IRandom rng) {
		var ctx = _acts.MakeContext(genre, year, ArtistType.Unknown, rng);
		string symbol = ChooseSongSymbol(genre, year, rng);
		return Engine.Generate(symbol, ctx, "song|" + (artistKey ?? ""), nearDup: false, attempts: 30, SongOpts);
	}

	/// <summary>A pre-game catalog title (legacy standards, recent-hit covers), in its own per-genre bucket.</summary>
	public string CatalogTitle(Genre genre, int year, IRandom rng) {
		var ctx = _acts.MakeContext(genre, year, ArtistType.Unknown, rng);
		string symbol = ChooseSongSymbol(genre, year, rng);
		return Engine.Generate(symbol, ctx, "song|catalog|" + genre, nearDup: false, attempts: 30, SongOpts);
	}

	/// <summary>How many variants of a key are tried before a claimed title may repeat one already in the world.</summary>
	public const int ClaimVariants = 24;

	/// <summary>A pure title that is never a real hit: the first variant of the key that isn't reserved. Records nothing,
	/// so it can repeat across acts; for names that are recomputed on every read (a scene act's unrecorded song).</summary>
	public string PureSongTitle(Genre genre, int year, Func<int, IRandom> variant) {
		for (int k = 0; k < ClaimVariants; k++) {
			string t = KeyedSongTitle(genre, year, variant(k));
			if (t != null && !_acts.IsReservedSong(t)) return t;
		}
		return null;
	}

	/// <summary>
	/// The title of a stored song (a writer's book song, a publishing office's, an opening-history side): keyed, so it
	/// moves no title stream, but claimed in the same world and per-act buckets as <see cref="SongTitle"/>. It is never a
	/// real hit; it goes past <see cref="WorldLimit"/> only when every variant is used up, and repeats a title of its own
	/// act only if every variant does that too.
	/// </summary>
	public string ClaimSongTitle(Genre genre, int year, string artistKey, Func<int, IRandom> variant) {
		string own = artistKey == null ? null : "song|" + artistKey, repeat = null, any = null, chosen = null;
		for (int k = 0; k < ClaimVariants; k++) {
			string t = KeyedSongTitle(genre, year, variant(k));
			if (t == null || _acts.IsReservedSong(t)) continue;
			any ??= t;
			if (own != null && Engine.IsTaken(own, t)) continue;
			if (!WorldFull(t)) { chosen = t; break; }
			repeat ??= t;
		}
		chosen ??= repeat ?? any;
		if (chosen != null) RecordSongTitle(artistKey, chosen);
		return chosen;
	}

	private void RecordSongTitle(string artistKey, string title) {
		if (string.IsNullOrWhiteSpace(title)) return;
		RecordWorld(title);
		if (artistKey != null) Engine.Reserve("song|" + artistKey, new[] { title });
	}

	/// <summary>Give back the title of a song that was never finished or heard.</summary>
	public void ReleaseSongTitle(string artistKey, string title) {
		ReleaseWorld(title);
		if (artistKey != null) Engine.Release("song|" + artistKey, title);
	}

	/// <summary>Replace every used title with a loaded world's. A song listed more than once (catalogue, writer's book,
	/// record) counts once in the world, by its id; one without an id counts only if nothing else has its title.</summary>
	public void RestoreSongTitles(IEnumerable<(string songId, string artistKey, string title)> songs) {
		Engine.ForgetBuckets("song|");
		var seen = new HashSet<string>(StringComparer.Ordinal);
		foreach (var (songId, artistKey, title) in songs) {
			if (string.IsNullOrWhiteSpace(title)) continue;
			if (string.IsNullOrEmpty(songId) ? !Engine.IsTaken(WorldBucket(1), title) : seen.Add(songId)) RecordWorld(title);
			if (artistKey != null) Engine.Reserve("song|" + artistKey, new[] { title });
		}
	}

	/// <summary>A title that is a pure function of the rng it is handed (no uniqueness or real-hit check: callers go
	/// through <see cref="PureSongTitle"/> or <see cref="ClaimSongTitle"/>).</summary>
	private string KeyedSongTitle(Genre genre, int year, IRandom rng) {
		var ctx = _acts.MakeContext(genre, year, ArtistType.Unknown, rng);
		string symbol = ChooseSongSymbol(genre, year, rng);
		for (int i = 0; i < 30; i++) {
			string title = Engine.ExpandRouted(symbol, ctx);
			if (string.IsNullOrWhiteSpace(title) || title == symbol) continue;
			if (TitleSelection.Enabled) {
				title = TitlePolish.Title(title);
				if (_acts.IsReservedSong(title)) continue;
			}
			if (!string.IsNullOrWhiteSpace(title)) return title.Trim();
		}
		return null;
	}

	// ================================================================ ALBUMS
	/// <summary>Genre-flavoured album title. <paramref name="leadSingle"/> binds %leadSingle% / %titleTrack%; %selfTitle%
	/// binds the act's name. <paramref name="artistKey"/> keys the per-act bucket (an id, not a display name).
	/// <paramref name="facts"/> is what the record really is: a hits package is titled as one, a live LP mostly as one,
	/// and a studio LP as neither; "Meet ..." waits for a debut and "... Again" for an earlier LP.</summary>
	public string AlbumTitle(Genre genre, int year, string artistName, AlbumFacts facts, string leadSingle,
							 string artistKey, IRandom rng) {
		var ctx = _acts.MakeContext(genre, year, ArtistType.Unknown, rng);
		ctx.Slots["artist"] = artistName;
		ctx.Slots["selfTitle"] = artistName;
		if (year > 0) ctx.Slots["shortYear"] = "'" + (year % 100).ToString("00");
		string lead = LeadAsAlbum(leadSingle);
		if (lead != null) { ctx.Slots["leadSingle"] = lead; ctx.Slots["titleTrack"] = lead; }
		// A long single rarely lent its LP the whole title: past five words, half of them pass.
		if (lead != null && lead.Split(' ').Length > 5 && Hash(lead) % 2 == 0) { ctx.Slots.Remove("leadSingle"); ctx.Slots.Remove("titleTrack"); }
		string bucket = "album|" + (artistKey ?? artistName);
		if (!TitleSelection.Enabled) {   // the pre-census engine
			if (facts.Kind == AlbumKind.Package) return Engine.ExpandOnce("compilationTitle", ctx);
			double old = rng.NextDouble();
			if (old < 0.08) return artistName;
			if (old < 0.20) return Engine.ExpandRouted("albumFormat", ctx);
			return Engine.Generate(Router?.Resolve("albumTitle", genre.ToString()) ?? "albumTitle", ctx, bucket, nearDup: false, attempts: 30, new NameEngine.UniqueOptions { Fallbacks = () => new[] { artistName } });
		}
		ctx.Facts = new HashSet<string>(StringComparer.Ordinal);
		if (facts.EarlierAlbums == 0) ctx.Facts.Add("debut"); else ctx.Facts.Add("earlier");
		if (facts.EarlierAlbums == 1) ctx.Facts.Add("second");
		if (!InstrumentalAct.IsMatch(artistName ?? "")) ctx.Facts.Add("singer");

		string set = facts.Kind switch {
			AlbumKind.Package => "albumTitle._package",
			AlbumKind.Live when rng.Chance(0.8) => "albumTitle._live",
			_ => null };
		if (set == null) {
			// Named for the act: 1-2% of charting LPs to 1966, 8% by 1969, and debuts more than the rest.
			double self = Math.Clamp((year - 1965) * 0.015, 0.01, 0.06) * (facts.EarlierAlbums == 0 ? 1.8 : 0.6);
			if (rng.Chance(self) && !Engine.IsTaken(bucket, artistName)) { Engine.Reserve(bucket, new[] { artistName }); return artistName; }
			set = Router?.Resolve("albumTitle", genre.ToString()) ?? "albumTitle";
		}
		double shout = Shout.At(year);
		string Polish(string s) {
			s = TitlePolish.Album(s, artistName, lead);
			// a second hits package is the next volume of the first
			if (facts.Kind == AlbumKind.Package && Engine.IsTaken(bucket, s))
				for (int n = 2; n <= 9; n++) if (!Engine.IsTaken(bucket, s + ", Vol. " + n)) return s + ", Vol. " + n;
			if (s != lead && s.Length > 0 && char.IsLetterOrDigit(s[^1]) && s.Split(' ').Length <= 5 && !TitlePolish.IsQuestion(s) && rng.Chance(shout)) s += "!";
			return s;
		}
		return Engine.Generate(set, ctx, bucket, nearDup: false, attempts: 30, new NameEngine.UniqueOptions {
			Finalize = Polish, Accept = t => t == lead || !_acts.IsReservedSong(t), Fallbacks = () => new[] { artistName } });
	}

	/// <summary>The name of a film or a stage show, never a real hit's and never the same one twice. The rng is keyed by the caller.</summary>
	public string ScreenTitle(bool stage, int year, IRandom rng) =>
		Engine.Generate(stage ? "screenTitle.stage" : "screenTitle.film", _acts.MakeContext(Genre.TraditionalPop, year, ArtistType.Unknown, rng),
			"screen", nearDup: false, attempts: 30, new NameEngine.UniqueOptions { Finalize = TitlePolish.Title, Accept = t => !_acts.IsReservedSong(t) });

	private static readonly string[] Cues = { "Main Title", "Love Theme", "The Chase", "Arrival", "Departure", "The Letter", "The Market Place", "First Meeting", "The Ambush",
		"Nocturne", "The Waltz", "Escape", "Farewell", "Homecoming", "The Storm", "Night Watch", "The Garden", "Children at Play", "The Duel", "Reunion", "The Crossing", "March",
		"The Betrayal", "Dawn", "Interlude", "The Café", "The Long Road", "The Wedding", "Discovery", "The Train", "End Title" };   // a prime count, so a stride visits every cue

	/// <summary>The name of one instrumental cut on a film-score LP: the n-th cue in an order of the film's own.</summary>
	public static string CueTitle(string key, int cut) {
		uint h = Hash(key); return Cues[(h % 31 + (ulong)cut * (1 + h / 31 % 30)) % 31];
	}

	/// <summary>LP sleeves of the early sixties shouted: one charting title in ten ended in "!" to 1966, one in forty by 1969.</summary>
	private static readonly YearCurve Shout = new(new Dictionary<string, double> { ["1960"] = 0.14, ["1963"] = 0.18, ["1966"] = 0.17, ["1967"] = 0.09, ["1969"] = 0.035 });

	private static readonly Regex InstrumentalAct = new(@"\b(Orchestra|Strings|Trio|Quartet|Quintet|Sextet|Septet|Octet|Brass|Combo|Ensemble|Big Band|Philharmonic|Symphony|Pops)\b", RegexOptions.IgnoreCase);
	private static readonly Regex Parenthetical = new(@"\s*\([^)]*\)\s*"), PartNumber = new(@"\s*\(?\b(Part|Pt\.?) (\d|I+|One|Two)\)?", RegexOptions.IgnoreCase);

	private static uint Hash(string s) { uint h = 2166136261; foreach (char c in s) h = (h ^ c) * 16777619; return h ^ h >> 15; }

	/// <summary>A song title as an album wears it: no part number, and usually without the single's parenthetical.</summary>
	public static string LeadAsAlbum(string single) {
		if (string.IsNullOrWhiteSpace(single)) return null;
		if (!TitleSelection.Enabled) return single;
		string s = PartNumber.Replace(single, "").Trim(), bare = Parenthetical.Replace(s, " ").Trim();
		if (bare.Length > 0 && Hash(s) % 5 != 0) s = bare;
		return s.Length == 0 ? single : s;
	}
}

/// <summary>The kind of LP a title is for.</summary>
public enum AlbumKind { Studio, Live, Package }

/// <summary>What an album title may claim: the record's kind and how many LPs the act already has.</summary>
public readonly record struct AlbumFacts(AlbumKind Kind, int EarlierAlbums);
