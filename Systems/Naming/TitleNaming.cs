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
	private NameEngine.UniqueOptions SongOpts {
		get {
			if (!WorldUniqueness && !TitleSelection.Enabled) return null;
			return new NameEngine.UniqueOptions {
				SoftTaken = WorldUniqueness ? WorldFull : null, SoftRecord = WorldUniqueness ? RecordWorld : null, SoftAttempts = 24,
				Finalize = TitleSelection.Enabled ? TitlePolish.Title : null,
				Accept = TitleSelection.Enabled ? t => !_acts.IsReservedSong(t) : null,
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
	public static int WorldLimit(string title) => title.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length == 1 ? MaxHolders : 1;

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
		string title = Engine.ExpandRouted(ChooseSongSymbol(genre, year, rng), ctx);
		if (TitleSelection.Enabled) title = TitlePolish.Title(title);
		return string.IsNullOrWhiteSpace(title) ? null : title.Trim();
	}

	// ================================================================ ALBUMS
	/// <summary>Genre-flavoured album title. <paramref name="leadSingle"/> binds %leadSingle% /
	/// %titleTrack%; %selfTitle% binds the act's name. <paramref name="artistKey"/> keys the
	/// near-duplicate bucket (an id, not a display name).</summary>
	public string AlbumTitle(Genre genre, int year, string artistName, bool isCompilation, string leadSingle,
							 string artistKey, IRandom rng) {
		var ctx = _acts.MakeContext(genre, year, ArtistType.Unknown, rng);
		ctx.Slots["artist"] = artistName;
		ctx.Slots["selfTitle"] = artistName;
		if (!string.IsNullOrWhiteSpace(leadSingle)) { ctx.Slots["leadSingle"] = leadSingle; ctx.Slots["titleTrack"] = leadSingle; }
		string Polish(string s) => TitleSelection.Enabled ? TitlePolish.Album(s, artistName, leadSingle) : s;
		if (isCompilation) return Polish(Engine.ExpandOnce("compilationTitle", ctx));
		double r = rng.NextDouble();
		if (r < 0.08) return artistName;                          // self-titled (rare; the sets also self-title)
		// genre-blind act formulae ("Meet ...", "Here's ...") -- the genre sets carry their own act frames
		if (r < (TitleSelection.Enabled ? 0.15 : 0.20)) return Polish(Engine.ExpandRouted("albumFormat", ctx));
		string key = Router?.Resolve("albumTitle", genre.ToString()) ?? "albumTitle";
		return Engine.Generate(key, ctx, "album|" + (artistKey ?? artistName), nearDup: false, attempts: 30,
			TitleSelection.Enabled ? new NameEngine.UniqueOptions { Finalize = Polish } : null);
	}
}
