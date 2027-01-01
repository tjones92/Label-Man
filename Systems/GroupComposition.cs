using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>One place in a line-up: the part, the sex, and whether it is the lead voice.</summary>
public readonly record struct Seat(MusicianRole Role, bool Female, bool Lead);

/// <summary>
/// Who is in a new group: how many people, what they play, and whether they are men, women or both, by genre and year.
/// It replaces one constant line-up per genre (every jazz band six people, every folk band three, every soul band five),
/// a vocal-group size rolled evenly from 3 to 6, and a separate sex roll per member that made half of all vocal groups mixed.
/// <para>
/// <b>The shares are judgement</b> from the period's well-known acts (Hot 100, country, gospel and LP names), not a fitted
/// count. Draws come from the <c>unit</c> the caller passes, keyed in the game, so nothing here touches an RNG stream.
/// Godot-free: the naming census uses the same rules.
/// </para>
/// </summary>
public static class GroupComposition {
	// A line-up is a string of parts, the lead voice first: V lead voice, X other voice, G lead guitar, R rhythm guitar,
	// B bass, D drums, P piano, O organ, S saxophone, T trumpet, F violin or fiddle, H harmonica, C percussion, M anything else.
	private static (string Parts, float Weight)[] L(params (string, float)[] x) => x;

	private static readonly (string Parts, float Weight)[]
		Beat = L(("VGBD", 42), ("VGRBD", 36), ("VGOBD", 14), ("VGSBD", 4), ("VBD", 4)),                       // Searchers, Hollies, Animals, Dave Clark Five
		RockAndRoll = L(("VGBD", 28), ("VGRBD", 20), ("VGSBD", 22), ("VPGBD", 12), ("VGPSBD", 10), ("VBD", 8)), // Crickets, Hurricanes, Comets
		RockAndRollByYear = L(("VGBD", 28), ("VGRBD", 20), ("VGSBD", 22), ("VPGBD", 12), ("VGPSBD", 10), ("VGOBD", 18), ("VBD", 8)),
		Garage = L(("VGBD", 28), ("VGOBD", 32), ("VGRBD", 26), ("VGROBD", 9), ("VBD", 5)),                      // Sonics, Mysterians, Raiders
		Surf = L(("VGRBD", 36), ("VGBD", 30), ("VGSBD", 16), ("VGRSBD", 14), ("VBD", 4)),                       // Surfaris, Ventures, Beach Boys
		Folk = L(("VRB", 34), ("VRX", 16), ("VRRB", 28), ("VXRB", 10), ("VRRXB", 7), ("VXXRRB", 3), ("VXXRRXB", 2)), // Kingston Trio, Peter Paul & Mary, Brothers Four, Minstrels
		FolkRock = L(("VGRBD", 38), ("VGBD", 26), ("VXGRBD", 12), ("VXGBD", 10), ("VGROBD", 8), ("VGRB", 6)),   // Byrds, Turtles, Mamas & Papas' band
		Soul = L(("VGBDST", 18), ("VGPBDS", 20), ("VPBDS", 16), ("VGOBD", 14), ("VGBDS", 14), ("VGPBDST", 10), ("VGOBDSST", 5), ("GOBD", 3)),
		Funk = L(("VGOBDST", 26), ("VGBDST", 18), ("VGRBDST", 14), ("VGOBDSST", 12), ("VGOBD", 14), ("VGRBDSTC", 8), ("GOBD", 8)), // Meters to Watts 103rd St.
		Jazz = L(("VBD", 25), ("VPBD", 32), ("VPBDS", 28), ("VPBDST", 15)),
		Blues = L(("VGBD", 30), ("VGHBD", 22), ("VGPBD", 18), ("VBD", 10), ("VGRBD", 8), ("VGSPBD", 12)),       // Muddy Waters, Bobby Bland
		BluesRock = L(("VGBD", 34), ("VBD", 20), ("VGRBD", 20), ("VGOBD", 20), ("VGHBD", 6)),                   // Cream, Canned Heat, Butterfield
		Hard = L(("VGBD", 42), ("VBD", 24), ("VGRBD", 17), ("VGOBD", 17)),                                      // Zeppelin, Blue Cheer, MC5, Purple
		Psych = L(("VGRBD", 40), ("VGOBD", 25), ("VGBD", 20), ("VGROBD", 13), ("VXGRBD", 2)),                   // Dead, Doors, Airplane
		Prog = L(("VGOBD", 38), ("VGOBDS", 20), ("VGBD", 14), ("VGRBD", 12), ("VOBD", 9), ("VBD", 7)),          // Moody Blues, Crimson, Nice
		Country = L(("VGBD", 28), ("VGFBD", 20), ("VGRBD", 24), ("VGFRBD", 10), ("VGPBD", 9), ("VRB", 9)),      // Buckaroos, Tennessee Three
		CountryRock = L(("VGRBD", 40), ("VGBD", 30), ("VGPOBD", 10), ("VGFBD", 8), ("VGPBD", 9), ("VGRPBDC", 3)), // Creedence, The Band, Burritos
		Gospel = L(("VXXXR", 34), ("VXXXP", 22), ("VXXP", 14), ("VXXXXR", 14), ("VPOBD", 8), ("VGPBD", 8)),     // quartet with its own guitarist or pianist
		Pop = L(("VGRBD", 34), ("VGBD", 30), ("VGOBD", 22), ("VXGRBD", 8), ("VGROBD", 6)),
		Sunshine = L(("VGRBD", 26), ("VXGRBD", 26), ("VGOBD", 18), ("VGBD", 16), ("VXXGOBD", 14)),              // Association, Spanky, Cowsills
		PopRock = L(("VGRBD", 28), ("VGBD", 22), ("VGOBD", 20), ("VGROBD", 10), ("VXXGOBD", 12), ("VGPBDSTT", 8)), // Three Dog Night, Blood Sweat & Tears
		Latin = L(("VPBDCT", 22), ("VPBCST", 20), ("VPBCTTS", 14), ("VRR", 22), ("VGRBD", 22)),                 // conjunto, trio romántico, nueva ola
		Boogaloo = L(("VPBCCT", 26), ("VPBCC", 18), ("VPBCCM", 20), ("VPBCCSTT", 22), ("VXPBCCTT", 14)),        // Joe Cuba Sextet to a dance orchestra
		TexMex = L(("VGOBD", 26), ("VMBD", 24), ("VGBDS", 18), ("VGBDST", 14), ("VGOBDS", 10), ("VMRB", 8)),    // Quintet, conjunto (M = accordion), Sunliners
		Bossa = L(("PBD", 46), ("VPBD", 24), ("VXXX", 8), ("VPBDS", 12), ("VPBDC", 10)),                        // Tamba and Zimbo Trios, Cariocas
		Jamaican = L(("VGPBDST", 30), ("VGOBD", 26), ("VGOBDS", 18), ("VGPBDS", 16), ("VGPBDSST", 10)),         // Skatalites to Upsetters
		Lounge = L(("VPBD", 34), ("VBD", 12), ("VPBDS", 20), ("VGPBD", 18), ("VPBDST", 16)),
		Classical = L(("FFFF", 46), ("PFF", 26), ("PFFF", 10), ("FFFFF", 10), ("FFFFFF", 8)),                   // strings are all "violin" here
		DooWopBand = L(("VXXXG", 28), ("VXXXP", 16), ("VXXG", 22), ("VXXXXG", 14), ("VGBDS", 12), ("VGBD", 8)); // a street-corner group and its guitarist

	private static (string Parts, float Weight)[] BandTable(Genre g) => g switch {
		Genre.BritishInvasion or Genre.BritishBeat or Genre.BritishPop => Beat,
		Genre.RockAndRoll => RockAndRoll,
		Genre.GarageRock or Genre.ProtoPunk => Garage,
		Genre.SurfRock => Surf,
		Genre.Folk or Genre.ContemporaryFolk or Genre.SingerSongwriter or Genre.Skiffle => Folk,
		Genre.FolkRock => FolkRock,
		Genre.Soul or Genre.RnB or Genre.Motown => Soul,
		Genre.Funk => Funk,
		Genre.Jazz => Jazz,
		Genre.Blues => Blues,
		Genre.BluesRock or Genre.BritishBlues => BluesRock,
		Genre.HardRock or Genre.ProtoMetal or Genre.AcidRock => Hard,
		Genre.Psychedelic or Genre.PsychedelicRock => Psych,
		Genre.ProgressiveRock => Prog,
		Genre.Country => Country,
		Genre.CountryRock or Genre.RootsRock => CountryRock,
		Genre.Gospel => Gospel,
		Genre.DooWop or Genre.GirlGroup => DooWopBand,
		Genre.SunshinePop or Genre.BaroquePop => Sunshine,
		Genre.PopRock => PopRock,
		Genre.LatinPop => Latin,
		Genre.Boogaloo => Boogaloo,
		Genre.TexMex => TexMex,
		Genre.BossaNova => Bossa,
		Genre.Ska or Genre.Rocksteady or Genre.Reggae => Jamaican,
		Genre.EasyListening or Genre.TraditionalPop => Lounge,
		Genre.Classical => Classical,
		_ => Pop
	};

	/// <summary>How often a band is fronted by a woman. Rock, beat and garage singers were men almost to a one.</summary>
	private static float WomanFronts(Genre g) => g switch {
		Genre.RockAndRoll or Genre.BritishInvasion or Genre.BritishBeat or Genre.BritishPop or Genre.SurfRock or Genre.GarageRock or
			Genre.HardRock or Genre.ProtoMetal or Genre.ProtoPunk or Genre.ProgressiveRock => .03f,
		Genre.BluesRock or Genre.BritishBlues or Genre.AcidRock or Genre.CountryRock or Genre.RootsRock or Genre.TexMex or Genre.Classical => .07f,
		Genre.Psychedelic or Genre.PsychedelicRock or Genre.Funk or Genre.Boogaloo or Genre.Jazz or Genre.Blues => .11f,
		Genre.Folk or Genre.ContemporaryFolk or Genre.SingerSongwriter or Genre.FolkRock or Genre.SunshinePop or Genre.Gospel => .22f,
		_ => .15f
	};

	private static float WomanPlays(MusicianRole role, Genre g) => role switch {
		MusicianRole.BackingVocals => g is Genre.Folk or Genre.ContemporaryFolk or Genre.FolkRock or Genre.SunshinePop or Genre.SingerSongwriter ? .45f : .15f,
		MusicianRole.Piano or MusicianRole.Organ => .07f,
		MusicianRole.Violin => .12f,
		MusicianRole.RhythmGuitar => g is Genre.Folk or Genre.ContemporaryFolk or Genre.SingerSongwriter ? .08f : .03f,
		_ => .02f
	};

	/// <summary>Weights for vocal groups of three, four, five and six.</summary>
	private static float[] VocalSizes(Genre g, bool women) => women ? new[] { 60f, 32f, 8f, 0f } : g switch {
		Genre.DooWop => new[] { 7f, 34f, 51f, 8f },                        // Belmonts; Marcels, Capris, Earls
		Genre.Soul or Genre.RnB or Genre.Motown or Genre.Funk => new[] { 22f, 33f, 40f, 5f },
		Genre.TraditionalPop or Genre.EasyListening => new[] { 20f, 68f, 7f, 5f }, // Lettermen, Four Freshmen
		Genre.Gospel => new[] { 6f, 38f, 38f, 18f },
		Genre.Country => new[] { 28f, 58f, 11f, 3f },                      // Browns, Jordanaires
		Genre.Folk or Genre.ContemporaryFolk => new[] { 46f, 34f, 10f, 10f },
		Genre.Jazz or Genre.BossaNova => new[] { 48f, 46f, 4f, 2f },       // Lambert Hendricks & Ross, Hi-Lo's
		_ => new[] { 34f, 42f, 19f, 5f }
	};

	/// <summary>All-woman vocal groups in the genres the pop and R&amp;B girl-group rule does not cover: the McGuire and Lennon
	/// Sisters, the Caravans, the Davis Sisters.</summary>
	private static float WomenOnly(Genre g) => g switch {
		Genre.Gospel => .28f, Genre.TraditionalPop or Genre.EasyListening => .24f, Genre.Country => .12f,
		Genre.Folk or Genre.ContemporaryFolk or Genre.BossaNova => .06f, _ => 0f
	};

	/// <summary>Vocal groups with men and women in them, out of those that are not all women: the Platters, Gladys Knight and
	/// the Pips, the Rooftop Singers.</summary>
	private static float Mixed(Genre g) => g switch {
		Genre.DooWop => .10f, Genre.RnB or Genre.Soul or Genre.Motown or Genre.Funk => .12f, Genre.TeenPop => .25f,
		Genre.TraditionalPop or Genre.EasyListening or Genre.Country => .18f, Genre.Gospel => .28f,
		Genre.Folk or Genre.ContemporaryFolk or Genre.Jazz or Genre.SunshinePop => .45f, _ => .15f
	};

	/// <summary>Two men, a man and a woman; the rest are two women.</summary>
	private static (float Men, float Couple) DuoShares(Genre g) => g switch {
		Genre.Soul or Genre.RnB or Genre.Motown or Genre.Funk => (.52f, .44f),            // Sam & Dave; Marvin & Tammi
		Genre.Country => (.50f, .46f),                                                    // Louvins; Porter & Dolly
		Genre.TeenPop => (.45f, .45f),                                                    // Jan & Dean; Paul & Paula
		Genre.Folk or Genre.ContemporaryFolk or Genre.TraditionalPop or Genre.EasyListening => (.62f, .33f),
		_ => (.80f, .17f)
	};

	private static T Pick<T>((T Item, float Weight)[] table, float unit) {
		float left = unit * table.Sum(x => x.Weight);
		foreach (var (item, weight) in table) if ((left -= weight) < 0f) return item;
		return table[^1].Item;
	}

	private static MusicianRole RoleOf(char c) => c switch {
		'V' => MusicianRole.LeadVocals, 'X' => MusicianRole.BackingVocals, 'G' => MusicianRole.LeadGuitar, 'R' => MusicianRole.RhythmGuitar,
		'B' => MusicianRole.Bass, 'D' => MusicianRole.Drums, 'P' => MusicianRole.Piano, 'O' => MusicianRole.Organ, 'S' => MusicianRole.Saxophone,
		'T' => MusicianRole.Trumpet, 'F' => MusicianRole.Violin, 'H' => MusicianRole.Harmonica, 'C' => MusicianRole.Percussion,
		_ => MusicianRole.MultiInstrumentalist
	};

	/// <summary>The line-up of a new band. The first seat leads it; no seat is a lead voice in a band that only plays.</summary>
	/// <param name="year">--period-line-ups: the year the band forms. Null keeps one table for the decade, always with a singer
	/// where the table has one.</param>
	public static List<Seat> Band(Genre genre, Func<string, float> unit, int? year = null) {
		if (year is not { } y) return Seats(Pick(BandTable(genre), unit("line-up")), genre, unit);
		var table = genre == Genre.RockAndRoll ? RockAndRollByYear : BandTable(genre);
		string parts = Pick(table.Select(x => (x.Parts, x.Weight * InSeason(x.Parts, genre, y))).ToArray(), unit("line-up"));
		if (unit("only-plays") < OnlyPlays(genre, y)) parts = WithoutSinger(parts, unit("front-part"));
		return Seats(parts, genre, unit);
	}

	private static float ByYear(int year, params float[] from1960) => from1960[Math.Clamp(year - 1960, 0, from1960.Length - 1)];

	/// <summary>How common a line-up was in its year against its place in the decade's table. The Vox and Farfisa combo organs came
	/// in from 1962 (a Hammond was already at home in R&amp;B and church), and guitars pushed the saxophone and piano out of rock and roll.</summary>
	private static float InSeason(string parts, Genre genre, int year) {
		float w = 1f;
		if (parts.Contains('O')) w *= genre switch {
			Genre.Soul or Genre.RnB or Genre.Motown or Genre.Funk or Genre.Gospel => ByYear(year, .6f, .7f, .85f, 1f),
			Genre.Jazz or Genre.Ska or Genre.Rocksteady or Genre.Reggae or Genre.Boogaloo => 1f,
			_ => ByYear(year, .2f, .3f, .5f, .7f, .9f, 1f)
		};
		if (genre == Genre.RockAndRoll && (parts.Contains('S') || parts.Contains('P'))) w *= ByYear(year, 1f, .95f, .85f, .7f, .5f, .35f);
		return w;
	}

	/// <summary>Bands with no singer: the Ventures, the Chantays and Dick Dale's rivals; Johnny and the Hurricanes, the Fireballs.</summary>
	private static float OnlyPlays(Genre genre, int year) => genre switch {
		Genre.SurfRock => ByYear(year, .6f, .6f, .55f, .5f, .35f, .2f),
		Genre.RockAndRoll => ByYear(year, .24f, .22f, .18f, .14f, .08f, .05f),
		_ => 0f
	};

	// The guitar carries the tune, or half the time the saxophone where there is one.
	private static string WithoutSinger(string parts, float unit) {
		string rest = parts.Replace("V", "");
		if (!rest.Contains('G')) rest = "G" + rest;
		char front = rest.Contains('S') && unit < .5f ? 'S' : 'G';
		return front + rest.Remove(rest.IndexOf(front), 1);
	}

	/// <summary>How often a woman leads a vocal group of men and women: Ruby and the Romantics, the Exciters, the Orlons, Gladys
	/// Knight against the Platters and the Skyliners.</summary>
	public static float WomanLeads(Genre g) => g switch {
		Genre.DooWop => .35f, Genre.TeenPop or Genre.RnB or Genre.Soul or Genre.Motown or Genre.Funk => .65f, Genre.Gospel => .6f,
		Genre.Country or Genre.TraditionalPop or Genre.EasyListening => .4f, _ => .5f
	};

	private static List<Seat> Seats(string parts, Genre genre, Func<string, float> unit) {
		bool womanFronts = unit("front") < WomanFronts(genre);
		var seats = new List<Seat>();
		for (int i = 0; i < parts.Length; i++) {
			MusicianRole role = RoleOf(parts[i]);
			seats.Add(new Seat(role, i == 0 ? womanFronts : unit("seat-" + i) < WomanPlays(role, genre), parts[i] == 'V'));
		}
		return seats;
	}

	/// <summary>The line-up of an act billed as a trio: one of the genre's own three-piece bands, or its singer, a chord
	/// instrument and a bass where it has none.</summary>
	public static List<Seat> Trio(Genre genre, Func<string, float> unit) {
		var three = BandTable(genre).Where(x => x.Parts.Length == 3).ToArray();
		return Seats(three.Length > 0 ? Pick(three, unit("line-up")) : "VGB", genre, unit);
	}

	/// <summary>The sexes in a new vocal group, and so its size. <paramref name="girlGroup"/> is the caller's own ruling that
	/// this one is all women. Which of them leads is left to the caller.</summary>
	public static List<bool> VocalGroupWomen(Genre genre, bool girlGroup, Func<string, float> unit) {
		bool women = girlGroup || unit("women") < WomenOnly(genre);
		float[] w = VocalSizes(genre, women);
		int size = Pick(new[] { (3, w[0]), (4, w[1]), (5, w[2]), (6, w[3]) }, unit("size"));
		var female = Enumerable.Repeat(women, size).ToList();
		if (women || unit("mixed") >= Mixed(genre)) return female;
		// Usually one woman among the men; in a folk or gospel group as often two.
		int count = size >= 4 && unit("second-woman") < .35f ? 2 : 1;
		int at = Math.Min(size - 1, (int)(unit("place") * size));
		for (int i = 0; i < count; i++) female[(at + i) % size] = true;
		return female;
	}

	/// <summary>Whether each half of a new duo is a woman.</summary>
	public static (bool First, bool Second) DuoWomen(Genre genre, Func<string, float> unit) {
		var (men, couple) = DuoShares(genre);
		float u = unit("duo");
		if (u < men) return (false, false);
		if (u < men + couple) return unit("who-first") < .35f ? (true, false) : (false, true);
		return (true, true);
	}

	/// <summary>In a trio with no guitar or keyboard besides, the singer plays it: Cream, not three people and no chords.</summary>
	public static MusicianRole? FrontDoubles(IReadOnlyList<Seat> seats, Genre genre) =>
		seats.Count > 0 && seats[0].Lead && !seats.Any(s => s.Role is MusicianRole.LeadGuitar or MusicianRole.RhythmGuitar or
			MusicianRole.Piano or MusicianRole.Organ or MusicianRole.MultiInstrumentalist)
			? genre is Genre.Jazz or Genre.EasyListening or Genre.TraditionalPop ? MusicianRole.Piano : MusicianRole.LeadGuitar : null;
}
