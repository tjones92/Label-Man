using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>What a record card may say about one record. JournalisticDescriptor fills it from the runtime record, its
/// composition and its master metadata; null or zero means the fact is absent and nothing is said about it.</summary>
public sealed class RecordFacts {
	public string Key;
	public string ReleaseId, Title, ArtistName, LabelName;
	public bool Band, Album;
	/// <summary>Position on the list being shown (Hot 100 unless ListName is set); 0 = not on it.</summary>
	public int Position;
	public int Previous = -1, PreviousPeak, TrackCount, CutPeak;
	public string Displaced, OtherSide, PreviousHit, FeaturedCut, AlbumKind, Producer, SourceAlbum, Archetype;
	public bool Flipped;
	public string ListName;
	/// <summary>Hot 100 run facts (ignored when ListName is set).</summary>
	public bool Bullet, Anchor, Fastest, Steepest;
	public int WeeksOnChart, Peak, WeeksInTopTen;
	/// <summary>The record's own traits, 0-1.</summary>
	public float Hook, Production, Originality, Danceability;
	/// <summary>Releases by this act before this one.</summary>
	public int EarlierReleases;
	/// <summary>Origin of the song: a cover (with whose record it was, when known), a standard, a traditional song, or
	/// written by the act or by named professional writers.</summary>
	public bool Cover, Standard, Traditional, Adapted, WrittenByAct, CoWritten, ProfessionalSong;
	public string OriginalArtist;
	/// <summary>Named writers only (placeholder staff credits are dropped), and the song's publisher.</summary>
	public List<string> Writers = new();
	public string Publisher;
	/// <summary>Master taxonomy, enum names as strings ("TwelveBar", "ThreeFour", "Belted", "Narrative", "LiveInRoom").</summary>
	public string Form, Meter, VocalApproach, LyricMode, ProductionStyle;
	public bool Instrumental;
	public float? DurationSeconds;
	/// <summary>SongContentTags ids found in the title.</summary>
	public List<string> ContentTags = new();
	public float RadioHeat, WordOfMouth;
	public int RegionalBreakouts;
	public int UnitsThisWeek, UnitsLastWeek;
	/// <summary>The player's own record: only its own label can say sales have doubled.</summary>
	public bool OwnRecord;
	public bool GrammyNominee, GrammyWinner;
	public string Genre, SecondGenre;
}

public sealed class ArtistFacts {
	public string Key, Name, Genre, SecondGenre, Origin, Base;
	public string Current, Best, Lead, Partner;
	public int Rank, BestPeak, BestYear;
	public bool CurrentLp, BestLp, BestEarlier, Inactive, Orchestra;
	public string Director;
	public bool BaseInferred, Band, Singer;
	public int FormedYear;
	public string LabelName;
	public bool Signed;
	public int Charted, Top40, Top10, NumberOnes, Highest, WeeksOnChart, Releases;
	public int Members, FoundersRemaining, Departed;
	/// <summary>Parts the current members play, in plain words.</summary>
	public List<string> Parts = new();
}

public sealed class LabelFacts {
	public string Key, Name, City, Founder;
	public string Tier;
	public int FoundedYear, Roster, Releases, Top40, NumberOnes;
	public List<string> Genres = new();
	public float RiskTolerance;
}

/// <summary>
/// The trade-paper voice for chart cards, act files and label files. A blurb is an opening line plus a few sentences,
/// each drawn from a different family (the chart run, the sound, the song, who wrote it, the buzz...), and a family
/// only speaks when its fact is on the record. Every pick is keyed on the subject, so two records with the same
/// numbers usually read differently, and nothing here draws from a game stream.
/// </summary>
public static class TradePressPhrases {
	private static Phrase.Option W(bool when, string text) => Phrase.When(when, text);

	// Give the reader one chart story and one musical observation. Credits and context
	// support those two lines, without re-reporting the same move as a sales trend.
	public static string DescribeRecord(RecordFacts r, int extra = 3) {
		string key = r.Key ?? r.Title ?? "";
		string soundKey = r.ReleaseId ?? key;
		string chart = ChartLead(r, key);
		string review = r.Album ? AlbumReview(r, soundKey) : SingleReview(r, soundKey);
		string credit = r.Album ? null : SongCredit(r, soundKey);
		string context = Context(r, key);
		var lines = new List<string>();
		void Add(string line) {
			if (string.IsNullOrWhiteSpace(line) || lines.Count > Math.Max(0, extra)) return;
			if (lines.Count == 0 || lines.Sum(s => s.Length) + line.Length < 395) lines.Add(line);
		}
		bool chartFirst = r.Position == 1 || r.Position > 0 && (Math.Abs(r.Previous - r.Position) >= 10 && r.Previous > 0 ||
			r.Previous == 0 || Phrase.Unit(key + "|desk") < .45);
		if (chartFirst) Add(chart);
		bool creditFirst = !chartFirst && credit != null && (r.Cover || r.Flipped || Phrase.Unit(soundKey) < .28);
		if (creditFirst) Add(credit);
		Add(review);
		if (!chartFirst) Add(chart);
		if (!creditFirst) Add(credit);
		Add(context);
		return string.Join(" ", lines);
	}

	private static string ChartLead(RecordFacts r, string key) {
		int p = r.Position, was = r.Previous;
		bool national = string.IsNullOrEmpty(r.ListName);
		string chart = !national ? $"the {r.ListName} list" : r.Album ? "the LP chart" : "the Hot 100";
		string title = string.IsNullOrWhiteSpace(r.Title) ? (r.Album ? "The album" : "The record") : $"“{r.Title}”";
		string who = !string.IsNullOrWhiteSpace(r.ArtistName) ? $" for {r.ArtistName}" : "";
		string label = !string.IsNullOrWhiteSpace(r.LabelName) ? $" on {r.LabelName.TrimEnd('.')}" : "";
		if (p <= 0) return national && r.Peak > 0 && r.WeeksOnChart > 0
			? $"{title} spent {Count(r.WeeksOnChart, "week")} on {chart}, reaching No. {r.Peak}." : null;
		if (p == 1 && !string.IsNullOrWhiteSpace(r.Displaced) && national && was != 1)
			return Phrase.Pick(key, $"{title} takes over the top spot on {chart} from “{r.Displaced}.”",
				$"A change at the head of {chart} this week as {title} displaces “{r.Displaced}.”");
		if (was == 0) {
			if (national && r.WeeksOnChart > 1)
				return $"{title} returns to {chart} at No. {p}, its {Phrase.Ordinal(r.WeeksOnChart)} week in all.";
			return Phrase.Pick(key, $"{title} breaks into {chart} at No. {p}{who}.",
				$"Among the new entries on {chart} is {title}{label}, in at No. {p}.");
		}
		if (was < 0) return Phrase.Pick(key, $"{title} stands at No. {p} on {chart}{who}.", $"{Phrase.Capitalize(chart)} lists {title} at No. {p}.", $"At No. {p} on {chart} this week is {title}{label}.");
		if (was == p) return Phrase.Pick(key, $"{title} holds at No. {p} on {chart} for another week.",
			$"Another week at No. {p} on {chart}{who}, with {title} holding its ground.");
		int jump = was - p;
		if (national && (r.Fastest && jump > 0 || r.Steepest && jump < 0))
			return $"{title} makes the biggest {(jump > 0 ? "advance" : "drop")} on {chart}, from No. {was} to No. {p}.";
		if (p == 1) return $"From No. {was} last week, {title} moves into first place on {chart}{who}.";
		if (was == 1) return $"{title} yields the top spot on {chart}, dropping to No. {p}.";
		int mark = p <= 10 && was > 10 ? 10 : p <= 40 && was > 40 ? 40 : 0;
		if (mark > 0) return $"{title} crosses into the Top {mark} on {chart}, up from No. {was} to No. {p}.";
		if (jump > 0) return Phrase.Pick(key,
			$"{title} picks up {Count(jump, "place")} on {chart} to reach No. {p}.",
			$"Up from No. {was}, {title} checks in at No. {p} on {chart}{who}.",
			$"{title}{label} advances from No. {was} to No. {p} on {chart}.");
		return Phrase.Pick(key, $"{title} eases from No. {was} to No. {p} on {chart}.",
			$"Down {Count(-jump, "place")} this week, {title} stands at No. {p} on {chart}.",
			$"{title} slips to No. {p} on {chart} after last week’s showing at No. {was}.");
	}

	private static string Count(int n, string noun, string plural = null) => $"{Phrase.Number(n)} {(n == 1 ? noun : plural ?? noun + "s")}";

	private static string AlbumReview(RecordFacts r, string key) {
		string kind = r.AlbumKind switch {
			"Live" => "live set", "Compilation" => "collection", "Soundtrack" => "soundtrack",
			"Concept" => "concept album", "EP" => "EP", _ => "LP"
		};
		string count = r.TrackCount > 1 ? $"{Phrase.Number(r.TrackCount)}-cut " : "";
		string cut = r.FeaturedCut;
		if (!string.IsNullOrWhiteSpace(cut)) {
			if (r.CutPeak > 0) return $"The {count}{kind} includes “{cut},” a No. {r.CutPeak} entry on the singles chart.";
			return Phrase.Pick(key, $"Among the selections on this {count}{kind} is “{cut}.”",
				$"For a sample of the {count}{kind}, try “{cut}.”", $"“{cut}” is one to cue up from this {count}{kind}.");
		}
		if (r.TrackCount > 0) return $"The {kind} runs to {Count(r.TrackCount, "selection")}.";
		return Phrase.Pick(key, W(r.Hook > .7f, "There is enough melody here to warrant a second spin."),
			W(r.Danceability > .7f, "A set worth pulling from the racks for a dance date."),
			W(r.Production > .8f, "The set has a particularly clean studio sound."),
			W(r.Originality > .8f, "An adventurous choice of material for the long-playing field."),
			W(r.Genre != null && r.ArtistName != null, $"From {r.ArtistName}, a {kind} for the {r.Genre} racks."));
	}

	private static string SingleReview(RecordFacts r, string key) {
		string style = r.Archetype switch {
			"StomperRocker" => "a stomping rocker", "SlowBallad" => "a slow ballad", "MidTempoRocker" => "a medium-tempo rocker",
			"BrightPopNumber" => "a bright pop tune", "SlowBlues" => "a slow blues", "CountryWaltz" => "a country waltz",
			"HornDrivenSoulNumber" => "a brassy soul number", "MidTempoPopSong" => "a medium-tempo pop number",
			"SaloonBallad" => "a saloon ballad", "DanceNumber" => "a dance item", "Novelty" => "a novelty number", _ => null
		};
		string beat = r.Meter switch {
			"ThreeFour" => "a waltz beat", "SixEight" => "a rolling six-eight beat", "Shuffle" => "a shuffle beat",
			"Shifting" => "a shifting meter", _ => r.Form switch {
				"TwelveBar" => "a twelve-bar pattern", "Aaba" => "an AABA tune", "VerseChorus" => "a verse-and-chorus tune",
				"Strophic" => "a tune that repeats from verse to verse", _ => null }
		};
		string voice = r.Instrumental ? null : r.VocalApproach switch {
			"Crooned" => "a soft croon", "Conversational" => "a conversational reading", "Belted" => "a full-voiced belt",
			"Testifying" => "a testifying vocal", "HarmonyBlend" => "close harmony", "Spoken" => "a spoken delivery",
			"Deadpan" => "a deadpan reading", "Shouted" => "a shouted vocal", _ => null
		};
		string lyric = r.Instrumental ? null : r.LyricMode switch {
			"Narrative" => "a story song", "RomanticAddress" => "a love letter set to music", "Confessional" => "a confession",
			"Dialogue" => "a dialogue", "CharacterSketch" => "a character sketch", "CallAndResponse" => "a call and response",
			"Nonsense" => "a bit of nonsense", "Reminiscence" => "a look back", "AdviceExhortation" => "a word of advice",
			"InvectiveAccusation" => "an accusation", "DemandBoast" => "a boast", "TopicalTestimony" => "a topical lyric",
			"SceneVignette" => "a little scene", "SurrealCatalogue" => "a string of unlikely images", _ => null
		};
		string cut = r.ProductionStyle switch {
			"LiveInRoom" => "a live studio take", "Overdubbed" => "an overdubbed arrangement",
			"Layered" => "a layered arrangement", "Constructed" => "a carefully assembled backing", _ => null
		};
		string act = string.IsNullOrWhiteSpace(r.ArtistName) ? "the artist" : r.ArtistName;
		string time = r.DurationSeconds is > 0 ? $"{(int)r.DurationSeconds / 60}:{(int)r.DurationSeconds % 60:00}" : null;
		if (r.Instrumental) return Phrase.Pick(key,
			W(beat != null, $"The instrumental is built around {beat}."),
			W(cut != null, $"For this instrumental, {act} went with {cut}."),
			W(time != null, $"An instrumental running {time}, with the melody carrying the side."),
			W(beat == null && cut == null && time == null, $"An instrumental outing for {act}."));
		string detail = Phrase.Pick(key + "|ear",
			W(style != null && voice != null, $"{Phrase.Capitalize(style)} gets {voice} from {act}."),
			W(style != null && time != null, $"{Phrase.Capitalize(style)} from {act}, timed at {time}."),
			W(voice != null && beat != null, $"{Phrase.Capitalize(voice)} over {beat} gives the side its character."),
			W(voice != null && lyric != null, $"The pairing of {voice} with {lyric} is the selling point here."),
			W(voice != null && cut != null, $"The ear goes first to {voice}, set against {cut}."),
			W(voice != null && time != null, $"The side runs {time}, with {voice} from {act}."),
			W(beat != null && cut != null, $"Listen for {beat} under {cut}."),
			W(lyric != null && beat != null, $"{Phrase.Capitalize(lyric)} set to {beat} makes an effective change of pace."),
			W(voice != null && r.Hook > .72f, $"Behind {voice} there’s a melody worth whistling."),
			W(voice != null && r.Hook > .72f, $"The tune sticks, and {voice} helps put it across."),
			W(r.Danceability > .75f && beat != null, $"With {beat} to carry it, this one ought to find takers on the dance floor."));
		if (detail != null) return detail;
		return Phrase.Pick(key,
			W(style != null, $"This time out it’s {style} for {act}."),
			W(voice != null, $"The feature here is {voice} from {act}."),
			W(beat != null, $"The number turns on {beat}."),
			W(cut != null, $"The studio supplies {cut} for {act}."),
			W(lyric != null, $"The lyric takes the form of {lyric}."),
			W(time != null, $"The playing time is {time}."),
			W(r.Hook > .8f, $"One spin ought to fix the tune in a listener’s ear."),
			W(r.Danceability > .78f, "A good bet for the dance trade."),
			W(r.Originality > .8f, "An offbeat choice for the singles racks."),
			W(r.Production > .8f, "The clean recording should come through nicely on a small set."));
	}

	private static string SongCredit(RecordFacts r, string key) {
		string writers = Phrase.List(r.Writers);
		if (r.Flipped && !string.IsNullOrWhiteSpace(r.OtherSide))
			return $"The label has turned the record over, putting “{r.OtherSide}” on the back.";
		if (r.Cover && !string.IsNullOrWhiteSpace(r.OriginalArtist))
			return Phrase.Pick(key, $"An earlier reading of the number was cut by {r.OriginalArtist}.",
				$"Collectors may remember the version by {r.OriginalArtist}.",
				$"{r.OriginalArtist} recorded the song before this version came along.");
		if (r.Adapted || r.Traditional)
			return r.Adapted ? Phrase.Pick(key, "A traditional tune gets a fresh arrangement here.", "The arrangement is new, the tune traditional.", "An adaptation from the traditional repertory.") : Phrase.Pick(key, "The tune comes from the traditional repertory.", "The choice is a traditional air.", "A traditional number gets another turn on wax.");
		if (r.Standard) return Phrase.Pick(key, "A fresh reading of an old standard.", "The choice this time is a standard.", "Another trip to the standards shelf.", "An old standard gets a turn on wax.");
		string publisher = r.Publisher;
		if (writers.Length > 0 && r.Writers.Count <= 3)
			return Phrase.Pick(key + "|credit",
				W(true, $"The writing credit goes to {writers}."),
				W(true, $"{writers} supplied the number."),
				W(true, $"The tune is credited to {writers}."),
				W(true, $"A number by {writers}."),
				W(true, $"The song bears the byline of {writers}."),
				W(r.Writers.Count > 1, $"{writers} share the writing credit."),
				W(publisher != null, $"{publisher} publishes the tune, written by {writers}."),
				W(r.Producer != null, $"{writers} supplied the song and {r.Producer} produced the session."));
		return Phrase.Pick(key,
			W(r.WrittenByAct && !r.CoWritten, r.Band ? "The group supplied its own material." : "The artist also wrote the song."),
			W(r.CoWritten, "The act shares the writing credit with a professional songwriter."),
			W(publisher != null, $"The number comes from the {publisher} catalog."),
			W(publisher != null, $"{publisher} handles the publishing."),
			W(r.Producer != null, $"{r.Producer} handled the production."),
			W(r.Cover, "A new treatment of a previously recorded tune."));
	}

	private static string Context(RecordFacts r, string key) {
		if (r.GrammyWinner) return "The recording has a Grammy to its credit.";
		if (r.GrammyNominee) return "The recording is up for a Grammy.";
		if (!r.Album && !string.IsNullOrWhiteSpace(r.SourceAlbum)) return $"The number also appears on the LP “{r.SourceAlbum}.”";
		bool run = r.ListName == null && r.Position > 0;
		bool prior = !string.IsNullOrWhiteSpace(r.PreviousHit) && r.PreviousPeak > 0;
		return Phrase.Pick(key + "|close",
			W(prior && r.ListName == null, $"An earlier {(r.Album ? "set" : "side")}, “{r.PreviousHit},” reached No. {r.PreviousPeak}."),
			W(prior && run && r.Position < r.PreviousPeak, $"This pressing is ahead of the No. {r.PreviousPeak} peak of “{r.PreviousHit}.”"),
			W(!r.Album && !r.Flipped && !string.IsNullOrWhiteSpace(r.OtherSide), $"On the flip is “{r.OtherSide}.”"),
			W(run && r.WeeksInTopTen >= 4, $"That makes {Phrase.Number(r.WeeksInTopTen)} weeks in the Top Ten to date."),
			W(run && r.WeeksOnChart >= 10 && r.Previous > 0, $"The record is in its {Phrase.Ordinal(r.WeeksOnChart)} chart week."),
			W(run && r.Peak is > 0 and <= 10 && r.Peak < r.Position && r.Peak != r.Previous, Phrase.Pick(key + "|peak",
				$"Its best showing to date is No. {r.Peak}.", $"The record has been as high as No. {r.Peak}.",
				$"At its high point the record stood at No. {r.Peak}.", $"The peak so far is No. {r.Peak}.")),
			W(!r.Album && r.RadioHeat > .6f, Phrase.Pick(key + "|radio",
				"The side is getting a good deal of play from the jockeys.", "Disc jockeys are giving this one plenty of turns.",
				"Radio play is strong this week.", "The number is doing brisk business on the air.",
				"A busy week for the record on radio.", "This one is getting plenty of time on the turntables at radio stations.")),
			W(!r.Album && r.RadioHeat > .6f && r.WordOfMouth > .5f, Phrase.Pick(key + "|talk", "Airplay is strong and the record is getting talked about.", "Word of mouth is keeping pace with the radio play.", "The side is getting both spins and talk.")),
			W(r.RegionalBreakouts > 0 && Phrase.Unit(key + "|markets") < .25, $"The record has broken in {Count(r.RegionalBreakouts, "regional market")}."));
	}

	// Short reads for the compact record view. The full chart card carries the move in its lead.
	public static string Movement(string key, int lastWeek, int current) {
		if (lastWeek < 0 || current <= 0) return "";
		if (lastWeek == 0) return $"New at No. {current}.";
		if (lastWeek == current) return $"Holding at No. {current}.";
		return Phrase.Pick(key, $"{(current < lastWeek ? "Up" : "Down")} {Count(Math.Abs(current - lastWeek), "place")} to No. {current}.",
			$"From No. {lastWeek} last week to No. {current}.");
	}

	// Only call out a territory when awareness distinguishes it. Awareness isn't a sales count.
	public static string Regions(string key, IReadOnlyList<(string Region, float Awareness)> regions) {
		var ranked = regions.Where(x => !string.IsNullOrWhiteSpace(x.Region)).OrderByDescending(x => x.Awareness).ToList();
		if (ranked.Count < 2 || ranked[0].Awareness < .3f || ranked[0].Awareness - ranked[^1].Awareness < .15f) return "";
		var top = ranked[0];
		string where = Phrase.InRegion(top.Region);
		if (ranked[1].Awareness >= top.Awareness - .04f) {
			if (ranked.Count < 3 || ranked[2].Awareness >= top.Awareness - .04f) return "";
			where += " and " + Phrase.InRegion(ranked[1].Region);
		}
		return Phrase.Pick(key, $"The record is best known {where}.", $"Listener recognition is strongest {where}.");
	}

	// ==== artists ===================================================================================================
	public static string DescribeArtist(ArtistFacts a, int extra = 3) {
		string k = a.Key ?? a.Name ?? "";
		string name = a.Name;
		string home = a.Origin ?? (a.BaseInferred ? null : a.Base);
		string from = home == null ? "" : $" from {home}";
		string year = a.FormedYear > 0 ? $" in {a.FormedYear}" : "";
		string style = a.Genre ?? "popular music";
		string second = a.SecondGenre != null && a.SecondGenre != a.Genre ? a.SecondGenre : null;
		string field = second == null ? style : Phrase.Pick(k + "|style", $"{style} with a touch of {second}", $"{style} and {second}");
		bool signed = a.Signed && !string.IsNullOrWhiteSpace(a.LabelName);
		string house = signed ? a.LabelName.TrimEnd('.') : null;
		string chart = a.CurrentLp ? "the LP chart" : "the Hot 100";
		string current = a.Rank > 0 && !string.IsNullOrWhiteSpace(a.Current)
			? Phrase.Pick(k + "|news", $"“{a.Current}” puts {name} at No. {a.Rank} on {chart} this week.",
				$"At No. {a.Rank} on {chart} this week is “{a.Current}” by {name}.",
				$"{name} {(a.Band ? "have" : "has")} a spot at No. {a.Rank} on {chart} with “{a.Current}.”") : null;
		string past = null;
		if (a.BestPeak > 0 && !string.IsNullOrWhiteSpace(a.Best)) {
			string issue = a.BestYear > 0 ? $"The {a.BestYear} release" : "The recording";
			string list = a.BestLp ? "the LP chart" : "the singles chart";
			past = Phrase.Pick(k + "|past",
				$"{issue} “{a.Best}” took {name} to No. {a.BestPeak} on {list}.",
				$"Also on the books is “{a.Best},” a No. {a.BestPeak} entry on {list}.",
				$"“{a.Best}” reached No. {a.BestPeak} on {list}.");
		}
		if (current != null && past != null && a.BestEarlier && a.BestLp == a.CurrentLp && a.Rank < a.BestPeak) {
			current = Phrase.Pick(k + "|compare",
				$"With “{a.Current}” at No. {a.Rank} on {chart}, {name} {(a.Band ? "have" : "has")} bettered the No. {a.BestPeak} peak of “{a.Best}.”",
				$"“{a.Best}” took {name} to No. {a.BestPeak} on {chart}. This week “{a.Current}” is at No. {a.Rank}.");
			past = null;
		}
		string identity = Phrase.Pick(k + "|identity",
			W(a.FormedYear > 0 && home != null, $"The story of {name} begins in {home} in {a.FormedYear}. The specialty is {field}."),
			W(a.FormedYear > 0 && !a.Inactive, $"Active since {a.FormedYear}, {name}{from} {(a.Band ? "favor" : "favors")} {field}."),
			W(!a.Band && home != null && !a.Inactive, $"Out of {home} comes {name}, {(a.Singer ? "a vocalist" : "an instrumentalist")} with a taste for {field}."),
			W(a.Band && a.FormedYear > 0, $"{name} got together{(home == null ? "" : " in " + home)}{year}. The group favors {field}."),
			W(a.Band && a.Members > 1 && !a.Inactive, $"{name}, a {Phrase.Number(a.Members)}-piece outfit{from}, work in {field}."),
			W(!a.Band && a.FormedYear > 0, $"{name}{from} got started{year} and made a specialty of {field}."),
			W(!a.Band && !a.Inactive, $"{name}, {(a.Singer ? "a singer" : "an instrumentalist")}{from}, works in {field}."),
			W(home != null, $"{home} is the home town of {name}, whose specialty is {field}."),
			W(true, $"{name}{from} {(a.Band ? "draw" : "draws")} on {field}."));
		if (a.Orchestra) identity = Phrase.Pick(k + "|orch",
			W(true, $"{name}{from} specializes in {field}."),
			W(a.FormedYear > 0, $"{name} dates from {a.FormedYear}, with a book heavy on {field}."));
		string personnel = null;
		if (!a.Inactive) {
			if (a.Orchestra) {
				if (!string.IsNullOrWhiteSpace(a.Director))
					personnel = a.Parts.Count == 1 ? $"{a.Director} leads the orchestra and plays {a.Parts[0]}." : $"At the helm is {a.Director}.";
			} else if (a.Band && a.Lead != null && a.Members == 2 && a.Partner != null)
				personnel = Phrase.Pick(k + "|pair", $"{a.Lead} and {a.Partner} make up the duo, with {a.Lead} singing lead.",
					$"The lead voice belongs to {a.Lead}, teamed with {a.Partner}.");
			else if (a.Band && a.Lead != null) {
				string players = Phrase.List(a.Parts.Where(x => x != "vocals").ToList());
				personnel = Phrase.Pick(k + "|voice",
					W(players.Length > 0, $"{a.Lead} sings lead over a backing of {players}."),
					W(true, $"Out front on vocals is {a.Lead}."),
					W(a.Members > 1 && a.Departed == 0 && a.FoundersRemaining == a.Members,
						$"The original lineup is intact, with {a.Lead} on lead vocals."));
			} else if (a.Band && a.Parts.Count >= 2)
				personnel = $"The lineup calls for {Phrase.List(a.Parts)}.";
			else if (!a.Band && a.Parts.Count == 1) personnel = Phrase.Pick(k + "|player", $"{name} plays {a.Parts[0]}.", $"The instrument of choice is {a.Parts[0]}.");
		}
		string history = Phrase.Pick(k + "|history",
			W(!a.Inactive && a.Band && a.FoundersRemaining > 0 && a.FoundersRemaining < a.Members,
				$"{Phrase.Capitalize(Count(a.FoundersRemaining, "founder"))} {(a.FoundersRemaining == 1 ? "remains" : "remain")} in the lineup."),
			W(!a.Inactive && a.Band && a.FoundersRemaining == 0 && a.Departed > 0 && a.Members > 0, "The present lineup has none of the original members."),
			W(!a.Inactive && a.Base != null && !a.BaseInferred && a.Base != home, $"The working base is now {a.Base}."));
		string business = Phrase.Pick(k + "|office",
			W(!a.Inactive && signed, $"{house} has {name} under contract."),
			W(!a.Inactive && signed, $"The recording contract is with {house}."),
			W(!a.Inactive && signed, $"{name} {(a.Band ? "record" : "records")} for {house}."),
			W(!a.Inactive && signed && a.Charted == 0 && a.Releases > 0 && current == null && past == null, $"{house} has yet to land a chart entry with {name}."),
			W(!a.Inactive && signed && a.Releases == 0, $"The first release for {house} is still to come."),
			W(!a.Inactive && !a.Signed && a.Charted > 0, $"With {Count(a.Charted, "chart entry", "chart entries")} on the books, {name} {(a.Band ? "are" : "is")} currently unsigned."),
			W(!a.Inactive && !a.Signed, "No recording contract is on the books at present."),
			W(!a.Inactive && !a.Signed, $"At press time {name} {(a.Band ? "are" : "is")} free to sign."),
			W(!a.Inactive && !a.Signed, "There is no label affiliation at present."));
		string score = Phrase.Pick(k + "|score",
			W(past == null && current == null && a.Highest > 0 && a.Charted > 0,
				$"In {Count(a.Charted, "chart appearance")}, the high mark for {name} is No. {a.Highest}."),
			W(past == null && current == null && a.Highest > 0 && a.Charted > 0 && a.Releases >= a.Charted,
				$"Of {Count(a.Releases, "release")}, {Phrase.Number(a.Charted)} made the charts, the best reaching No. {a.Highest}."),
			W(a.Top40 > 0 && a.Charted > a.Top40, $"{Phrase.Capitalize(Count(a.Top40, "record"))} out of {Phrase.Number(a.Charted)} chart entries made the Top 40."),
			W(a.NumberOnes > 1, $"{Phrase.Capitalize(Count(a.NumberOnes, "record"))} have made it all the way to No. 1."),
			W(a.Top10 > 0 && a.Top40 > a.Top10, $"Of {Count(a.Top40, "Top 40 entry", "Top 40 entries")}, {Phrase.Number(a.Top10)} made the Top Ten."),
			W(a.Charted > 0 && a.Highest > 40 && a.Top40 == 0 && a.NumberOnes == 0 && !a.Inactive, $"The Top 40 has so far eluded {name}."),
			W(a.Charted == 0 && a.Releases > 0 && current == null && past == null, $"After {Count(a.Releases, "release")}, the first chart entry is still to come."),
			W(a.Charted == 0 && a.Releases > 0 && current == null && past == null, $"{Phrase.Capitalize(Count(a.Releases, "release"))} so far, with a chart placing still to come."));
		var lines = new List<string>();
		bool profileFirst = current == null || a.Rank > 1 && Phrase.Unit(k + "|lead") < .55;
		if (profileFirst) lines.Add(identity);
		if (current != null) lines.Add(current);
		if (!profileFirst) lines.Add(identity);
		if (past != null) lines.Add(past);
		if (personnel != null) lines.Add(personnel);
		if (score != null && current == null && past == null) lines.Add(score);
		lines.AddRange(Phrase.Some(k + "|close", 2, new[] { history, business, current != null || past != null ? score : null }));
		return string.Join(" ", lines.Take(Math.Max(1, extra + 1)));
	}

	// ==== labels ====================================================================================================
	public static string DescribeLabel(LabelFacts l, int extra = 2) {
		string k = l.Key ?? l.Name ?? "";
		var lines = new List<string> { $"{l.Name}." };
		if (l.Genres.Count == 1) lines.Add($"Known primarily for {l.Genres[0]}.");
		else if (l.Genres.Count is > 1 and <= 3) lines.Add($"Specializing in {Phrase.List(l.Genres)}.");
		else if (l.Genres.Count > 3) lines.Add("A diverse roster spanning multiple genres.");
		lines.Add(Phrase.Pick(k + "|tier",
			W(l.Tier == "Major", "One of the majors."), W(l.Tier == "Major", "A major label, with a major's reach."),
			W(l.Tier == "MidTier", "A leading independent, big enough to trade blows with the majors."), W(l.Tier == "MidTier", "A serious contender just below the majors."),
			W(l.Tier == "Independent", "An established independent."), W(l.Tier == "Independent", "Independent, and settled in."),
			W(l.Tier == "Small", "A small label working its home territory."), W(l.Tier == "Small", "Small, and hungry."),
			W(l.Tier == "Boutique", "A specialist outfit."), W(l.Tier == "Boutique", "A small specialty house with a narrow line.")) ?? "");
		var families = new List<string> {
			Phrase.Pick(k + "|founded",
				W(l.FoundedYear > 0 && l.City != null, $"Operating out of {l.City} since {l.FoundedYear}."),
				W(l.FoundedYear > 0, $"Founded in {l.FoundedYear}{(l.Founder != null ? " by " + l.Founder : "")}.")),
			Phrase.Pick(k + "|roster",
				W(l.Roster >= 2, $"{Phrase.Capitalize(Phrase.Number(l.Roster))} acts on the roster."), W(l.Roster == 1, "A single act on the roster.")),
			Phrase.Pick(k + "|hits",
				W(l.NumberOnes > 0, $"{Phrase.Capitalize(Phrase.Number(l.NumberOnes))} #1 {(l.NumberOnes == 1 ? "record" : "records")} to its name."),
				W(l.Top40 > 0, $"{Phrase.Capitalize(Phrase.Number(l.Top40))} Top 40 {(l.Top40 == 1 ? "hit" : "hits")} so far."),
				W(l.Top40 == 0 && l.Releases > 0, $"{Phrase.Capitalize(Phrase.Number(l.Releases))} {(l.Releases == 1 ? "release" : "releases")}, no Top 40 hit yet.")),
			Phrase.Pick(k + "|risk",
				W(l.RiskTolerance > .7f, "Known for taking chances on unconventional acts."), W(l.RiskTolerance > .7f, "Willing to gamble on a strange record."),
				W(l.RiskTolerance < .3f, "They play it safe with proven formulas."), W(l.RiskTolerance < .3f, "Sticks to what has sold before."))
		};
		lines.AddRange(Phrase.Some(k + "|families", extra, families));
		return string.Join(" ", lines.Where(s => !string.IsNullOrEmpty(s)));
	}
}
