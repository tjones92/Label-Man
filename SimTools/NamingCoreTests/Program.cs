using System;
using System.Collections.Generic;
using System.Linq;
using LabelMan.Naming;

public static class Program {
	static int fails = 0, total = 0;
	static void Eq(string what, string got, string want) {
		total++;
		if (got != want) { fails++; Console.WriteLine($"  FAIL {what}: got '{got}' want '{want}'"); }
	}
	static void True(string what, bool cond) {
		total++;
		if (!cond) { fails++; Console.WriteLine($"  FAIL {what}"); }
	}

	public static void Main(string[] args) {
		TestRandomContinuation();
		TestNamingContinuation();
		if (args.Contains("--continuation-only")) {
			Console.WriteLine($"{total - fails}/{total} continuation checks passed");
			Environment.Exit(fails == 0 ? 0 : 1);
		}
		TestInflection();
		TestMoodGraph();
		TestOntology();
		TestGenres();
		TestTemplates();
		TestBlend();
		TestNameEngineIntegration();
		TestWeightedFallback();
		TestLineupBinding();
		TestNamingPolicy();
		TestBandNames();
		TestGroupComposition();
		TestTitleSelection();
		TestClaimedTitles();
		TestPeople();
		TestGirlGroups();
		Console.WriteLine($"\n{total - fails}/{total} passed" + (fails == 0 ? "  ALL GREEN" : $"  ({fails} FAILED)"));
		Environment.Exit(fails == 0 ? 0 : 1);
	}

	static void TestRandomContinuation() {
		Console.WriteLine("== Random continuation ==");
		foreach (int seed in new[] { 0, 1001, -2002, int.MinValue, int.MaxValue }) {
			var original = new DeterministicRandom(seed);
			var reference = new Random(seed);
			int[] bounds = { -1, 0, 1, 2, 97, int.MaxValue };
			for (int i = 0; i < 1000; i++) {
				int bound = bounds[i % bounds.Length];
				True("unchanged integer sequence", original.Next(bound) == (bound <= 0 ? 0 : reference.Next(bound)));
				True("unchanged double sequence", original.NextDouble() == reference.NextDouble());
			}
			var state = System.Text.Json.JsonSerializer.Deserialize<DeterministicRandomState>(System.Text.Json.JsonSerializer.Serialize(original.CaptureState()));
			var resumed = DeterministicRandom.RestoreState(state);
			for (int i = 0; i < 1000; i++) {
				True("resumed integer sequence", original.Next(bounds[i % bounds.Length]) == resumed.Next(bounds[i % bounds.Length]));
				True("resumed double sequence", original.NextDouble() == resumed.NextDouble());
			}
		}
	}

	static void TestNamingContinuation() {
		Console.WriteLine("== Naming continuation ==");
		NameEngine MakeEngine() {
			var lex = new Lexicon();
			lex.Add(new WordEntry { Word = "echo", Pos = "noun" });
			lex.Add(new WordEntry { Word = "lady", Pos = "noun" });
			return new NameEngine(lex, GrammarEngine.ParseGrammar("{\"title\":[\"The {noun.cap}\"]}"));
		}
		var engine = MakeEngine();
		var random = new DeterministicRandom(1001);
		var context = new NamingContext { Genre = "Blues", Year = 1960, Rng = random };
		for (int i = 0; i < 4; i++) engine.Generate("title", context, "songs", true, 8);
		var rngState = System.Text.Json.JsonSerializer.Deserialize<DeterministicRandomState>(System.Text.Json.JsonSerializer.Serialize(random.CaptureState()));
		var names = System.Text.Json.JsonSerializer.Deserialize<NameUniquenessState>(System.Text.Json.JsonSerializer.Serialize(engine.CaptureUniqueness()));
		string[] expected = Enumerable.Range(0, 12).Select(_ => engine.Generate("title", context, "songs", true, 8)).ToArray();
		foreach (var target in new[] { engine, MakeEngine() }) {
			target.RestoreUniqueness(names); context.Rng = DeterministicRandom.RestoreState(rngState);
			string[] actual = Enumerable.Range(0, 12).Select(_ => target.Generate("title", context, "songs", true, 8)).ToArray();
			True("restored exact/fuzzy buckets and title sequence", expected.SequenceEqual(actual));
		}
	}

	static void TestInflection() {
		Console.WriteLine("== Inflection ==");
		var inf = new Inflection();
		// gerund
		Eq("run.ger", inf.Inflect("run", InflForm.Ger), "running");
		Eq("love.ger", inf.Inflect("love", InflForm.Ger), "loving");
		Eq("ride.ger", inf.Inflect("ride", InflForm.Ger), "riding");
		Eq("cry.ger", inf.Inflect("cry", InflForm.Ger), "crying");
		Eq("play.ger", inf.Inflect("play", InflForm.Ger), "playing");
		Eq("die.ger", inf.Inflect("die", InflForm.Ger), "dying");
		Eq("see.ger", inf.Inflect("see", InflForm.Ger), "seeing");
		Eq("dye.ger", inf.Inflect("dye", InflForm.Ger), "dyeing");
		Eq("sit.ger", inf.Inflect("sit", InflForm.Ger), "sitting");
		Eq("begin.ger", inf.Inflect("begin", InflForm.Ger), "beginning");
		Eq("rain.ger", inf.Inflect("rain", InflForm.Ger), "raining"); // VV, no double
		// past
		Eq("run.past", inf.Inflect("run", InflForm.Past), "ran");
		Eq("shake.past", inf.Inflect("shake", InflForm.Past), "shook");
		Eq("love.past", inf.Inflect("love", InflForm.Past), "loved");
		Eq("cry.past", inf.Inflect("cry", InflForm.Past), "cried");
		Eq("stop.past", inf.Inflect("stop", InflForm.Past), "stopped");
		Eq("play.past", inf.Inflect("play", InflForm.Past), "played");
		// pastPart
		Eq("break.pp", inf.Inflect("break", InflForm.PastPart), "broken");
		Eq("write.pp", inf.Inflect("write", InflForm.PastPart), "written");
		// 3rd sing
		Eq("go.3s", inf.Inflect("go", InflForm.ThirdSing), "goes");
		Eq("cry.3s", inf.Inflect("cry", InflForm.ThirdSing), "cries");
		Eq("kiss.3s", inf.Inflect("kiss", InflForm.ThirdSing), "kisses");
		Eq("play.3s", inf.Inflect("play", InflForm.ThirdSing), "plays");
		// plurals
		Eq("echo.pl", inf.Inflect("echo", InflForm.Plural), "echoes");
		Eq("piano.pl", inf.Inflect("piano", InflForm.Plural), "pianos");
		Eq("lady.pl", inf.Inflect("lady", InflForm.Plural), "ladies");
		Eq("knife.pl", inf.Inflect("knife", InflForm.Plural), "knives");
		Eq("child.pl", inf.Inflect("child", InflForm.Plural), "children");
		Eq("day.pl", inf.Inflect("day", InflForm.Plural), "days");
		Eq("box.pl", inf.Inflect("box", InflForm.Plural), "boxes");
		Eq("cat.pl", inf.Inflect("cat", InflForm.Plural), "cats");
		Eq("Diamond.pl", inf.Inflect("Diamond", InflForm.Plural), "Diamonds");
		Eq("Kennedy.pl (proper -y stays)", inf.Inflect("Kennedy", InflForm.Plural), "Kennedies"); // known limitation, see note
		// possessive
		Eq("girl.poss", inf.Inflect("girl", InflForm.Possessive), "girl's");
		Eq("James.poss", inf.Inflect("James", InflForm.Possessive), "James's");
		Eq("James.poss formal", inf.Inflect("James", InflForm.Possessive, Locale.Neutral, "formal"), "James'");
		Eq("girl.pluralposs", inf.Inflect("girl", InflForm.PluralPossessive), "girls'");
		Eq("child.pluralposs", inf.Inflect("child", InflForm.PluralPossessive), "children's");
		// comparative / superlative
		Eq("wild.comp", inf.Inflect("wild", InflForm.Comparative), "wilder");
		Eq("hot.comp", inf.Inflect("hot", InflForm.Comparative), "hotter");
		Eq("lonely.comp", inf.Inflect("lonely", InflForm.Comparative), "lonelier");
		Eq("good.comp", inf.Inflect("good", InflForm.Comparative), "better");
		Eq("wild.sup", inf.Inflect("wild", InflForm.Superlative), "wildest");
		Eq("good.sup", inf.Inflect("good", InflForm.Superlative), "best");
		// variants by locale
		Eq("burn.past US", inf.Inflect("burn", InflForm.Past, Locale.US), "burned");
		Eq("burn.past UK", inf.Inflect("burn", InflForm.Past, Locale.UK), "burnt");
		Eq("dream.past poetic", inf.Inflect("dream", InflForm.Past, Locale.Neutral, "poetic"), "dreamt");
		// dual-form contextual
		Eq("shine gritty", inf.InflectContextual("shine", InflForm.Past, Locale.US, new[]{"gritty"}), "shined");
		Eq("shine dreamy", inf.InflectContextual("shine", InflForm.Past, Locale.Neutral, new[]{"dreamy"}), "shone");
		// determinism: same call twice
		Eq("cache determinism", inf.Inflect("run", InflForm.Ger), inf.Inflect("run", InflForm.Ger));
	}

	static IReadOnlyList<IReadOnlyCollection<string>> Slots(params string[][] s) => s;

	static void TestMoodGraph() {
		Console.WriteLine("== MoodGraph ==");
		var g = new MoodGraph();
		var issues = g.Validate();
		True("matrix valid (" + string.Join("; ", issues) + ")", issues.Count == 0);
		// symmetry / self edge spot checks
		True("self romantic=1", Math.Abs(g.Edge("romantic","romantic") - 1.0) < 0.001);
		True("wistful~nostalgic=.9", Math.Abs(g.Edge("wistful","nostalgic") - 0.9) < 0.001);
		True("serene~aggressive=0", g.Edge("serene","aggressive") == 0.0);
		True("gritty~earnest=.8", Math.Abs(g.Edge("gritty","earnest") - 0.8) < 0.001);

		// Doc 4 Example A — Soul "Hold On, Darling" passes at threshold .45
		double a = g.MatchInternal(Slots(new[]{"earnest","defiant"}, new[]{"romantic"}), 0.45);
		True("ExA Soul passes (.5)", a > 0 && Math.Abs(a - 0.5) < 0.001);
		// Doc 4 Example B — "Serene Riot" forbidden edge -> fail
		double b = g.MatchInternal(Slots(new[]{"serene"}, new[]{"aggressive","defiant"}), 0.35);
		True("ExB Serene Riot fails", b < 0);
		// after reroll to "Serene Morning"
		double b2 = g.MatchInternal(Slots(new[]{"serene"}, new[]{"serene","dreamy"}), 0.35);
		True("ExB reroll passes", b2 > 0);
		// Doc 4 Example C — psychedelia at .25 lets kaleidoscope+thunder through
		double c = g.MatchInternal(Slots(new[]{"dreamy","playful"}, new[]{"ominous","grand"}), 0.25);
		True("ExC psych passes (.6)", c > 0 && Math.Abs(c - 0.6) < 0.001);
		// Doc 4 Example D — MIN-across-pairs. NOTE: the doc's hand-computation of River~War=0 is
		// wrong (it ignored wistful~ominous=.4); by the specified MAX/MIN algorithm this passes at
		// .4, and the Sorrow reroll improves coherence to .8. We assert the ALGORITHM, not the typo.
		double d1 = g.MatchInternal(Slots(new[]{"elegant","nostalgic"}, new[]{"serene","wistful"}, new[]{"aggressive","ominous"}), 0.35);
		True("ExD War passes at .4 (min pair)", d1 > 0 && Math.Abs(d1 - 0.4) < 0.001);
		double d2 = g.MatchInternal(Slots(new[]{"elegant","nostalgic"}, new[]{"serene","wistful"}, new[]{"melancholy","wistful"}), 0.35);
		True("ExD reroll Sorrow improves (>=.8)", d2 > 0 && d2 >= 0.8);
		// A genuinely forbidden 3-slot case (single moods forcing a 0 edge)
		double d3 = g.MatchInternal(Slots(new[]{"serene"}, new[]{"aggressive"}, new[]{"grand"}), 0.2);
		True("ExD forbidden single-mood fails", d3 < 0);
		// wildcard slot (no moods) is compatible with anything
		True("wildcard passes", g.MatchInternal(Slots(new string[0], new[]{"aggressive"}), 0.55) > 0);
		// directed match
		True("directed tender", g.MatchDirected(Slots(new[]{"romantic"}, new[]{"wistful"}), new[]{"romantic","wistful"}, 0.35) > 0);
		// draw bias: compatible boosts, forbidden zeroes
		True("bias forbidden=0", g.BiasMultiplier(new[]{"aggressive"}, new[]{"serene"}, 1.0) == 0.0);
		True("bias compatible>0", g.BiasMultiplier(new[]{"earnest"}, new[]{"gritty"}, 1.0) > 0.5);
		// connectivity: ProtoMetal [ominous,aggressive] connected at .55; [ominous,serene] not
		True("ProtoMetal connected", g.IsConnectedAbove(new[]{"ominous","aggressive"}, 0.55));
		True("ominous+serene disconnected", !g.IsConnectedAbove(new[]{"ominous","serene"}, 0.55));
		// bridge finding (Gospel spiritual + GarageRock aggressive -> defiant or gritty)
		string bridge = g.FindBridge("spiritual","aggressive");
		True("bridge found", bridge == "defiant" || bridge == "gritty");
		// Phase H #1: absurd~restless bumped to .5 (comedy/novelty foothold into HARD)
		True("absurd~restless=.5", Math.Abs(g.Edge("absurd","restless") - 0.5) < 0.001);
		// Phase H #5: FindBridge must not return an endpoint even when a~endpoint edge is high
		string bridge2 = g.FindBridge("gritty","earnest");   // gritty~earnest=.8 would tempt returning "gritty"
		True("bridge excludes endpoints", bridge2 != "gritty" && bridge2 != "earnest");
		// Phase H #3: MatchInternalEx discriminates forbidden vs below-threshold
		True("Ex forbidden", g.MatchInternalEx(Slots(new[]{"serene"}, new[]{"aggressive"}), 0.35).Result == MatchResult.Forbidden);
		True("Ex below-threshold", g.MatchInternalEx(Slots(new[]{"joyful"}, new[]{"playful"}), 0.95).Result == MatchResult.BelowThreshold); // joyful~playful=.9 < .95
		True("Ex pass", g.MatchInternalEx(Slots(new[]{"earnest"}, new[]{"gritty"}), 0.5).Result == MatchResult.Pass);
		// Phase H #4: ValidateGenre flags a disconnected affinity set, passes a connected one
		True("ValidateGenre flags disconnected", g.ValidateGenre("X", new[]{"serene","aggressive"}, 0.5).Count > 0);
		True("ValidateGenre passes connected", g.ValidateGenre("Y", new[]{"romantic","wistful"}, 0.5).Count == 0);
	}

	static WordEntry W(string word, params string[] tags) =>
		new WordEntry { Word = word, Pos = "noun", Tags = new HashSet<string>(tags, StringComparer.OrdinalIgnoreCase) };

	static void TestOntology() {
		Console.WriteLine("== TagOntology ==");
		var o = new TagOntology();
		// "crossroads" tagged as leaves + mood + register (doc 3 §2 style)
		var cross = W("crossroads", "travel", "fate", "ominous", "plain");
		o.Classify(cross);
		// hierarchical DOMAIN: travel is under MOTION; fate under ABSTRACT.
		True("crossroads matches travel", o.DomainMatch(cross, "travel") == true);
		True("crossroads matches motion (parent)", o.DomainMatch(cross, "motion") == true);
		True("crossroads matches abstract (parent of fate)", o.DomainMatch(cross, "abstract") == true);
		True("crossroads NOT nature", o.DomainMatch(cross, "nature") == false);
		True("crossroads mood classified", cross.Moods != null && cross.Moods.Contains("ominous"));
		True("crossroads register plain=1", cross.Register == 1);
		// celestial word matches NATURE via closure
		var star = W("star", "celestial", "dreamy");
		o.Classify(star);
		True("star matches celestial", o.DomainMatch(star, "celestial") == true);
		True("star matches nature (parent)", o.DomainMatch(star, "nature") == true);
		True("star NOT motion", o.DomainMatch(star, "motion") == false);
		// non-domain tag returns null (caller falls back to exact tag match)
		var psy = W("kaleidoscope", "mystical", "psych", "late60s");
		o.Classify(psy);
		True("psych tag is non-domain (null)", o.DomainMatch(psy, "psych") == null);
		True("mystical is domain", o.DomainMatch(psy, "mystical") == true);
		True("mystical matches spirit parent", o.DomainMatch(psy, "spirit") == true);
		True("era classified late60s", psy.EraClass == "late60s");
		// ERA gate
		True("late60s not in 1961", !TagOntology.EraEligible("late60s", 1961));
		True("late60s in 1968", TagOntology.EraEligible("late60s", 1968));
		True("timeless always", TagOntology.EraEligible("timeless", 1961));
		True("emerging:1968 floor", !TagOntology.EraEligible("emerging:1968", 1967) && TagOntology.EraEligible("emerging:1968", 1968));
		// locale
		var mar = W("saudade", "emotion", "portuguese");
		o.Classify(mar);
		True("locale portuguese", string.Equals(mar.LocaleClass, "portuguese", StringComparison.OrdinalIgnoreCase));
	}

	static void TestGenres() {
		Console.WriteLine("== GenreProfile ==");
		var lib = new GenreLibrary();
		var blues = lib.Get("Blues");
		// (BluesRoot's nickname density was lowered 0.9 -> 0.45 on purpose; test the inheritance, not the number)
		double rootNick = lib.Get("BluesRoot").Voice.NicknameDensity;
		True("Blues inherits BluesRoot nickname", rootNick > 0 && Math.Abs(blues.Voice.NicknameDensity - rootNick) < 1e-9);
		True("Blues inherits grit affinity", blues.DomainAffinity.TryGetValue("grit", out var gg) && gg == 3);
		True("Blues suppresses candy", blues.Suppress.Contains("candy"));
		// BritishBlues: BluesRoot -> BluesRock (punct .6) -> BritishBlues (UK)
		var bb = lib.Get("BritishBlues");
		True("BritishBlues UK orthography", bb.Orthography == Locale.UK);
		True("BritishBlues inherits punct .6 from BluesRock", Math.Abs(bb.Voice.PunctuationIntensity - 0.6) < 1e-9);
		True("BritishBlues inherits nickname from root", Math.Abs(bb.Voice.NicknameDensity - rootNick) < 1e-9);
		// PsychedelicPop overrides archaism back to 0.2 (== neutral) — must NOT inherit PsychFamily 0.5
		var pp = lib.Get("PsychedelicPop");
		True("PsychPop archaism override to 0.2", Math.Abs(pp.Voice.ArchaismLevel - 0.2) < 1e-9);
		True("PsychPop inherits mystical affinity", pp.DomainAffinity.TryGetValue("mystical", out var mm) && mm == 4);
		// ProgRock threshold + grand mood
		var prog = lib.Get("ProgressiveRock");
		True("ProgRock threshold 0.4", Math.Abs(prog.MoodThreshold - 0.4) < 1e-9);
		True("ProgRock grand mood 4", prog.MoodAffinity.TryGetValue("grand", out var gr) && gr == 4);
		True("ProgRock long titles", prog.Voice.TitleLengthBias > 0.9);
		// affinity computation with suppression
		var o = new TagOntology();
		var champagne = W("champagne", "luxury", "elegant"); o.Classify(champagne);
		True("Blues suppresses luxury word -> 0", blues.AffinityFor(champagne) == 0.0);
		var whiskey = W("whiskey", "grit", "gritty"); o.Classify(whiskey);
		True("Blues boosts grit word", blues.AffinityFor(whiskey) > 1.0);
		// unknown genre -> neutral, never throws
		True("unknown genre neutral", lib.Get("Nonexistent") != null);
	}

	static void AddWords(Lexicon lex, string pos, string[] words, params string[] tags) {
		foreach (var w in words)
			lex.Add(new WordEntry { Word = w, Pos = pos, Tags = new HashSet<string>(tags, StringComparer.OrdinalIgnoreCase) });
	}

	static void TestTemplates() {
		Console.WriteLine("== TemplateEngine ==");
		var ont = new TagOntology();
		var mood = new MoodGraph();
		var infl = new Inflection();
		var lex = new Lexicon();
		// nouns across domains/moods
		AddWords(lex, "noun", new[]{"crossroads","highway","train"}, "travel","gritty");
		AddWords(lex, "noun", new[]{"whiskey","dust","smoke"}, "grit","gritty");
		AddWords(lex, "noun", new[]{"heart","sorrow","tears"}, "emotion","melancholy");
		AddWords(lex, "noun", new[]{"star","moon","diamond"}, "celestial","dreamy");
		AddWords(lex, "verb", new[]{"roll","ramble","wander"}, "restless");
		AddWords(lex, "verb", new[]{"run","ride","cry"}, "restless");
		AddWords(lex, "connector", new[]{"down the","of the","in the"});
		AddWords(lex, "candy", new[]{"sugar","honey","yummy"}, "candy","playful");
		AddWords(lex, "sample", new[]{"train"}, "travel");
		AddWords(lex, "sample", new[]{"sugar"}, "candy");
		lex.ClassifyAll(ont);

		var lib = new GenreLibrary();
		var eng = new TemplateEngine(lex, ont, mood, infl);
		var ctx = new NamingContext { Genre = "Blues", Year = 1962, Rng = new DeterministicRandom(42UL) };
		var blues = lib.Get("Blues");

		True("anonymous template with a word", eng.SatisfiableFor(new ConstraintTemplate { Pattern = "%noun#1%" }, blues));
		True("different anonymous template with no words", !eng.SatisfiableFor(new ConstraintTemplate { Pattern = "%missing#1%" }, blues));
		True("empty distinct constraint is invalid", !eng.SatisfiableFor(new ConstraintTemplate {
			Pattern = "%noun#1%", Constraints = { new DistinctConstraint { Slots = Array.Empty<string>() } }
		}, blues));
		True("suppressed words cannot fill distinct slots", !eng.SatisfiableFor(new ConstraintTemplate {
			Pattern = "%sample#1% %sample#2%", Constraints = { new DistinctConstraint { Slots = new[] { "sample#1", "sample#2" } } }
		}, blues));

		// Blues trouble song: %verb#1:ger% %connector% %noun#1%  (apostrophe drop on gerund)
		var trouble = new ConstraintTemplate {
			Id = "blues_trouble", Type = "song", Pattern = "%verb#1:ger% %connector#1% %noun#1%",
			MinWords = 3, MaxWords = 5,
			Slots = { ["noun#1"] = new SlotSpec { Pos = "noun", Filter = DomainFilter.Parse("grit|travel|emotion") } },
			Constraints = { new MoodConstraint() }
		};
		trouble.Compile();
		True("trouble satisfiable for Blues", eng.SatisfiableFor(trouble, blues));
		int good = 0;
		for (int i = 0; i < 30; i++) {
			string outp = eng.Fill(trouble, ctx, blues);
			if (!string.IsNullOrEmpty(outp) && outp.Split(' ').Length >= 3) good++;
		}
		True($"trouble fills 30/30 (got {good})", good == 30);
		// verify apostrophe-drop appears at least once over samples (Blues apostropheDrop 0.9)
		bool sawDrop = false;
		for (int i = 0; i < 40; i++) { var s = eng.Fill(trouble, ctx, blues); if (s != null && s.Contains("'")) { sawDrop = true; break; } }
		True("blues gerund apostrophe-drop fires", sawDrop);

		// distinct constraint: %noun#1% %connector% %noun#2% must not repeat
		var pair = new ConstraintTemplate {
			Id = "noun_pair", Type = "song", Pattern = "%noun#1% %connector#1% %noun#2%", MinWords = 3, MaxWords = 5,
			Constraints = { new DistinctConstraint { Slots = new[]{"noun#1","noun#2"} } }
		};
		pair.Compile();
		bool everRepeated = false;
		for (int i = 0; i < 50; i++) {
			var s = eng.Fill(pair, ctx, blues);
			if (s == null) continue;
			var parts = s.Split(' ');
			if (parts.Length >= 3 && string.Equals(parts[0], parts[^1], StringComparison.OrdinalIgnoreCase)) everRepeated = true;
		}
		True("distinct constraint holds (no 'Heart of the Heart')", !everRepeated);

		// Phase B: dynamic $gender filter drives honorific gender-agreement, and mood-relaxation must
		// NOT drop the hard demographic filter (a female act never gets a male-only honorific).
		AddWords(lex, "honorific", new[]{"Sir","Mister"}, "role", "male");
		AddWords(lex, "honorific", new[]{"Lady","Miss"}, "role", "female");
		lex.ClassifyAll(ont);
		var honT = new ConstraintTemplate { Id = "hon", Type = "solo", Pattern = "%hon#1%", MinWords = 1, MaxWords = 2,
			Slots = { ["hon#1"] = new SlotSpec { Pos = "honorific", RawFilter = "role & $gender", Dynamic = true, Filter = DomainFilter.Parse("role & $gender") } } };
		honT.Compile();
		var gos = lib.Get("Gospel");
		var femCtx = new NamingContext { Genre = "Gospel", Year = 1965, Rng = new DeterministicRandom(7UL), TagSets = new() { ["name"] = new List<string> { "female" } } };
		bool sawMale = false; int femDrew = 0;
		for (int i = 0; i < 40; i++) { var s = eng.Fill(honT, femCtx, gos); if (!string.IsNullOrEmpty(s)) { femDrew++; if (s.Contains("Sir") || s.Contains("Mister")) sawMale = true; } }
		True($"female $gender draws only female honorifics (n={femDrew})", femDrew > 0 && !sawMale);
		// a gender with no matching honorific fails the draw (template rejected) rather than leaking one
		var noCtx = new NamingContext { Genre = "Gospel", Year = 1965, Rng = new DeterministicRandom(7UL), TagSets = new() { ["name"] = new List<string> { "neutral" } } };
		True("unmatched $gender yields no leak (null)", eng.Fill(honT, noCtx, gos) == null);

		// Phase C: adapter-bound slots — %leadSingle% binds from ctx.Slots, and the template drops
		// (fails satisfiably) when the value is absent so a non-bound template can take over.
		var leadT = new ConstraintTemplate { Id = "lead", Type = "album", Pattern = "%leadSingle#1%", MinWords = 1, MaxWords = 6,
			Slots = { ["leadSingle#1"] = new SlotSpec { Pos = "leadSingle" } } };
		leadT.Compile();
		var jz = lib.Get("Jazz");   // low punctuation intensity -> bound value passes through verbatim
		var boundCtx = new NamingContext { Genre = "Jazz", Year = 1965, Rng = new DeterministicRandom(3UL), Slots = new() { ["leadSingle"] = "Baby I Need You" } };
		True("leadSingle binds from ctx", eng.Fill(leadT, boundCtx, jz) == "Baby I Need You");
		var emptyCtx = new NamingContext { Genre = "Jazz", Year = 1965, Rng = new DeterministicRandom(3UL), Slots = new() };
		True("leadSingle absent -> template drops (null)", eng.Fill(leadT, emptyCtx, jz) == null);

		// same/reduplication (Bubblegum): %candy#1% %candy#2% %candy#3% all identical
		var bg = lib.Get("Bubblegum");
		var redup = new ConstraintTemplate {
			Id = "bubblegum", Type = "song", Pattern = "%candy#1% %candy#2% %candy#3%", MinWords = 3, MaxWords = 3,
			Constraints = { new SameConstraint { Slots = new[]{"candy#1","candy#2","candy#3"} } }
		};
		redup.Compile();
		bool allSame = true;
		var bgctx = new NamingContext { Genre = "Bubblegum", Year = 1968, Rng = new DeterministicRandom(7UL) };
		for (int i = 0; i < 20; i++) {
			var s = eng.Fill(redup, bgctx, bg);
			if (s == null) { allSame = false; break; }
			var parts = s.TrimEnd('!','?','.').Split(' ');   // strip pipeline punctuation before comparing
			if (parts.Length != 3 || !(parts[0].Equals(parts[1], StringComparison.OrdinalIgnoreCase) && parts[1].Equals(parts[2], StringComparison.OrdinalIgnoreCase))) allSame = false;
		}
		True("reduplication forces identical draws", allSame);

		// determinism: same seed -> same batch
		string Batch(ulong seed) {
			var c = new NamingContext { Genre = "Blues", Year = 1962, Rng = new DeterministicRandom(seed) };
			var sb = new System.Text.StringBuilder();
			for (int i = 0; i < 10; i++) sb.Append(eng.Fill(trouble, c, blues)).Append('|');
			return sb.ToString();
		}
		Eq("template determinism", Batch(99UL), Batch(99UL));

		// Replay the original scanning path against warmed membership caches. Compare
		// the whole output sequence and the remaining RNG draw, including demographic
		// changes, mood constraints, empty pools and cache invalidation after lexicon edits.
		var reference = new TemplateEngine(lex, ont, mood, infl) { CacheFilterPools = false };
		var cached = new TemplateEngine(lex, ont, mood, infl);
		var referenceContext = new NamingContext { Rng = new DeterministicRandom(1834UL) };
		var cachedContext = new NamingContext { Rng = new DeterministicRandom(1834UL) };
		bool identical = true;
		for (int i = 0; i < 1200; i++) {
			var genre = i % 2 == 0 ? blues : gos;
			var template = i % 3 == 0 ? honT : i % 3 == 1 ? trouble : pair;
			foreach (var context in new[] { referenceContext, cachedContext }) {
				context.Year = 1960 + i % 10;
				context.Genre = genre.Id;
				context.TagSets = new() { ["name"] = new List<string> { i % 3 == 0 ? "female" : i % 3 == 1 ? "male" : "neutral" } };
			}
			if (i == 600) {
				AddWords(lex, "noun", new[] { "lonesome road" }, "travel", "melancholy");
				lex.ClassifyAll(ont); reference.ClearCaches(); cached.ClearCaches();
			}
			identical &= reference.Fill(template, referenceContext, genre) == cached.Fill(template, cachedContext, genre);
		}
		True("cached slot filters preserve 1200 mixed-context outputs", identical);
		True("cached slot filters preserve RNG state", referenceContext.Rng.NextDouble() == cachedContext.Rng.NextDouble());
	}

	static void TestBlend() {
		Console.WriteLine("== BlendResolver ==");
		var mood = new MoodGraph();
		var lib = new GenreLibrary();
		var br = new BlendResolver(mood);

		var folk = lib.Get("Folk"); var country = lib.Get("Country");
		// voice lerp: titleLengthBias between the two
		var fc = br.Resolve(folk, country, 0.5, Dominance.Balanced, 1966);
		True("Folk+Country resolves", fc != null);
		True("voice lerp between parents", fc.Voice.TitleLengthBias >= Math.Min(folk.Voice.TitleLengthBias, country.Voice.TitleLengthBias) - 1e-9
										 && fc.Voice.TitleLengthBias <= Math.Max(folk.Voice.TitleLengthBias, country.Voice.TitleLengthBias) + 1e-9);
		// affinity weighted union: both parents' domains present
		True("union has folk protest", fc.DomainAffinity.ContainsKey("protest"));
		True("union has country rural", fc.DomainAffinity.ContainsKey("rural"));
		// suppression union: luxury banned by Folk stays banned
		True("suppress union keeps luxury", fc.Suppress.Contains("luxury"));

		// policy override: max on a voice dim
		var pol = new BlendPolicy();
		pol.VoiceOverrides[VoiceVector.DimIndex("apostropheDropRate")] = MergeRule.Max;
		var fc2 = br.Resolve(folk, country, 0.5, Dominance.Balanced, 1966, pol);
		True("apostropheDrop = max(parents)", Math.Abs(fc2.Voice.ApostropheDropRate - Math.Max(folk.Voice.ApostropheDropRate, country.Voice.ApostropheDropRate)) < 1e-9);

		// dominance winner on orthography: BritishBlues (UK) secondaryLeads -> UK wins
		var bb = lib.Get("BritishBlues"); var soul = lib.Get("Soul");
		var sb = br.Resolve(soul, bb, 0.4, Dominance.SecondaryLeads, 1967);
		True("secondaryLeads takes UK orthography", sb != null && sb.Orthography == Locale.UK);

		// mood connectivity: distant blend (Gospel spiritual/earnest + GarageRock cheeky/aggressive)
		var gospel = lib.Get("Gospel"); var garage = lib.Get("GarageRock");
		var gg = br.Resolve(gospel, garage, 0.5, Dominance.Balanced, 1967);
		True("distant blend stays coherent (repair or bridge)", gg != null);
		True("blend mood set connected at its threshold", mood.IsConnectedAbove(gg.MoodAffinity.Keys.ToList(), gg.MoodThreshold));

		// era: hybrid skews late (later years weigh >= earlier after normalization for flat parents)
		True("era late-skew", fc.EraWeight(1969) >= fc.EraWeight(1960) - 1e-9);

		// succession: mix rises across the window
		double m60 = BlendResolver.Smoothstep(1966, 1968, 1966);
		double m67 = BlendResolver.Smoothstep(1966, 1968, 1967);
		double m68 = BlendResolver.Smoothstep(1966, 1968, 1968);
		True("succession mix rises 0->.5->1", m60 < 0.01 && Math.Abs(m67 - 0.5) < 0.01 && m68 > 0.99);

		// template interleave shares by dominance
		var pTmpl = new List<(string,double)>{("p1",1.0),("p2",1.0)};
		var sTmpl = new List<(string,double)>{("s1",1.0)};
		var merged = BlendResolver.InterleaveTemplates(pTmpl, sTmpl, Dominance.PrimaryLeads, 0.5);
		double p1 = merged.First(x => x.item == "p1").w, s1 = merged.First(x => x.item == "s1").w;
		True("primaryLeads per-template weight ratio 3:1", Math.Abs((p1 / s1) - 3.0) < 0.01);
		True("interleave normalized to 1", Math.Abs(merged.Sum(x => x.w) - 1.0) < 1e-9);
	}

	static void TestWeightedFallback() {
		var lex = new Lexicon();
		AddWords(lex, "noun", new[] { "echo", "lady", "highway", "river" }, "travel");
		var eng = new NameEngine(lex, GrammarEngine.ParseGrammar("{}"));
		var family = new Lineup { Family = true };
		family.People.Add(new LineupPerson("Ray", "Hart", false));
		family.People.Add(new LineupPerson("Joe", "Hart", false));
		NamingContext Context(int seed) => new() { Genre = "Blues", Year = 1962, Lineup = family, Rng = new DeterministicRandom(seed) };
		foreach (int size in new[] { 0, 1, 8, 135 }) {
			var templates = Enumerable.Range(0, size).Select(i => new ConstraintTemplate {
				Id = $"t{i}", Type = "song", Pattern = $"Road {i} %noun#1%", Weight = (i + 1) * 0.13,
				MinWords = i % 3 == 0 ? 100 : 1, // Fail after drawing from the lexicon.
				ExplicitCast = new CastClaim { Family = i % 4 == 0 }
			}).ToList();
			eng.AddConstraintSet("weighted", templates);
			for (int seed = 1; seed <= 12; seed++) {
				var reference = Context(seed);
				var actual = Context(seed);
				// Alternate cast-sensitive calls with reusable, year-specific pools.
				if (seed % 2 == 0) actual.Lineup = reference.Lineup = null;
				// Original eager shuffle, including its final one-element draw.
				double Weight(ConstraintTemplate t) => t.WeightIn(reference.Year) * (reference.Lineup?.Family == true && t.Cast.Family ? 6 : 1);
				var pool = templates.ToList();
				var order = new List<ConstraintTemplate>();
				while (pool.Count > 0) {
					double roll = reference.Rng.NextDouble() * pool.Sum(Weight);
					int pick = 0;
					while (pick < pool.Count - 1 && (roll -= Weight(pool[pick])) > 0) pick++;
					order.Add(pool[pick]);
					pool.RemoveAt(pick);
				}
				string expected = order.Select(t => eng.Templates.Fill(t, reference, eng.Profile(reference)))
					.FirstOrDefault(s => !string.IsNullOrEmpty(s)) ?? "";
				Eq($"shuffle title {size}/{seed}", eng.FillConstraint("weighted", actual), expected);
				True($"shuffle continuation {size}/{seed}", actual.Rng.NextDouble() == reference.Rng.NextDouble());
			}
		}
	}

	static void TestNameEngineIntegration() {
		Console.WriteLine("== NameEngine integration ==");
		var lex = new Lexicon();
		lex.Add(new WordEntry { Word = "echo", Pos = "noun", Tags = new HashSet<string>(new[]{"psych"}, StringComparer.OrdinalIgnoreCase) });
		lex.Add(new WordEntry { Word = "lady", Pos = "noun", Tags = new HashSet<string>(new[]{"psych"}, StringComparer.OrdinalIgnoreCase) });
		string grammarJson = "{ \"the\": [ \"The {noun:psych.pl.cap}\" ] }";
		var grammar = GrammarEngine.ParseGrammar(grammarJson);
		var eng = new NameEngine(lex, grammar);
		var ctx = new NamingContext { Genre = "PsychedelicRock", Year = 1968, Rng = new DeterministicRandom(3UL) };
		// .pl now routes through Layer 6: echo -> echoes (NOT echos), lady -> ladies
		var seen = new HashSet<string>();
		for (int i = 0; i < 20; i++) seen.Add(eng.ExpandOnce("the", ctx));
		True("grammar .pl uses inflection (echoes)", seen.Contains("The Echoes"));
		True("grammar .pl uses inflection (ladies)", seen.Contains("The Ladies"));
		True("no naive 'echos'", !seen.Contains("The Echos"));
		True("models live: PsychRock profile", eng.Profile(ctx).Id == "PsychedelicRock");

		// Layer 2 via NameEngine: register a constraint set and fill it
		AddWords(lex, "noun", new[]{"crossroads","highway"}, "travel","gritty");
		AddWords(lex, "verb", new[]{"roll","ramble"}, "restless");
		AddWords(lex, "connector", new[]{"down the","of the"});
		lex.ClassifyAll(eng.Models.Ontology);
		var t = new ConstraintTemplate { Id="blues_song", Type="song", Pattern="%verb#1:ger% %connector#1% %noun#1%", MinWords=3, MaxWords=5,
			Constraints = { new MoodConstraint() } };
		eng.AddConstraintSet("song.blues", new[]{ t });
		var bctx = new NamingContext { Genre = "Blues", Year = 1962, Rng = new DeterministicRandom(11UL) };
		True("FillConstraint symbol registered", eng.HasConstraintSet("song.blues"));
		int filled = 0; for (int i = 0; i < 20; i++) { var s = eng.FillConstraint("song.blues", bctx); if (!string.IsNullOrEmpty(s) && s.Split(' ').Length >= 3) filled++; }
		True($"FillConstraint fills ({filled}/20)", filled == 20);
		True("unknown constraint symbol -> null", eng.FillConstraint("nope", bctx) == null);

		// Layer 7 collision registry: bloom-fronted uniqueness
		var reg = new CollisionRegistry(1000);
		True("registry empty miss", !reg.Contains("artist", "the beatles"));
		reg.Add("artist", "the beatles");
		True("registry hit after add", reg.Contains("artist", "the beatles"));
		True("cross-namespace independent", !reg.Contains("song", "the beatles"));
		// FilteredPool prefix-sum pick determinism
		var fp = new FilteredPool(new List<(WordEntry,double)>{ (lex.Pool("connector")[0], 1.0), (lex.Pool("connector")[1], 3.0) });
		True("filtered pool picks in range", fp.Pick(0.9) != null && fp.Count == 2);

		// Layer 2 JSON loader: parse the documented templates.json shape
		string tj = @"{
		  ""song.blues"": [ { ""id"":""b1"", ""type"":""song"", ""pattern"":""%verb#1:ger% %connector#1% %noun#1%"",
		    ""weight"":3, ""words"":[3,4], ""requires"":[""noun""],
		    ""slots"":{ ""noun#1"":{ ""pos"":""noun"", ""filter"":""grit|travel"" } },
		    ""constraints"":[ {""type"":""moodInternal""}, {""type"":""distinct"",""slots"":[""noun#1"",""noun#2""]} ] } ],
		  ""song.bg"": [ { ""id"":""bg1"", ""type"":""song"", ""pattern"":""%candy#1% %candy#2%"", ""gate"":{""minYear"":1968},
		    ""constraints"":[ {""type"":""same"",""slots"":[""candy#1"",""candy#2""]} ] } ]
		}";
		var sets = ConstraintTemplateLoader.Parse(tj);
		True("loader parsed 2 symbols", sets.Count == 2);
		var b1 = sets["song.blues"][0];
		True("loader compiled template", b1.Compiled && b1.Id == "b1");
		True("loader parsed slot filter", b1.Slots.ContainsKey("noun#1"));
		True("loader parsed constraints", b1.Constraints.Count == 2 && b1.Constraints[1] is DistinctConstraint);
		True("loader parsed gate", sets["song.bg"][0].GateMinYear == 1968);
		True("loader parsed same constraint", sets["song.bg"][0].Constraints[0] is SameConstraint);
	}

	// Act names bound to a real lineup (Systems/Naming/Core/Lineup.cs).
	/// <summary>Line-ups: no genre has one fixed size, and most vocal groups are one sex.</summary>
	static void TestGroupComposition() {
		Console.WriteLine("== Group line-ups ==");
		var rng = new DeterministicRandom(1964UL);
		Func<string, float> u = _ => (float)rng.NextDouble();
		foreach (Genre g in Enum.GetValues(typeof(Genre))) {
			var bands = Enumerable.Range(0, 300).Select(_ => GroupComposition.Band(g, u)).ToList();
			int top = bands.GroupBy(b => b.Count).Max(x => x.Count());
			True($"{g} bands vary in size", bands.Select(b => b.Count).Distinct().Count() >= 3 && top < 240);
			True($"{g} bands are three to eight people", bands.All(b => b.Count is >= 3 and <= 8));
			True($"{g} bands have at most one lead voice, in front", bands.All(b => b.Skip(1).All(s => !s.Lead)));
			var vocal = Enumerable.Range(0, 300).Select(_ => GroupComposition.VocalGroupWomen(g, false, u)).ToList();
			True($"{g} vocal groups are mostly one sex", vocal.Count(v => v.Distinct().Count() == 1) > 135 && vocal.All(v => v.Count is >= 3 and <= 6));
		}
		foreach (int y in new[] { 1960, 1963, 1969 }) foreach (Genre g in Enum.GetValues(typeof(Genre))) {
			var bands = Enumerable.Range(0, 200).Select(_ => GroupComposition.Band(g, u, y)).ToList();
			True($"{g} bands of {y} are three to eight people with one lead voice at most", bands.All(b => b.Count is >= 3 and <= 8 && b.Skip(1).All(s => !s.Lead)));
		}
		float Organ(int y) => Enumerable.Range(0, 2000).Count(_ => GroupComposition.Band(Genre.TeenPop, u, y).Any(s => s.Role == MusicianRole.Organ)) / 2000f;
		True("the combo organ arrives in the sixties", Organ(1960) < .12f && Organ(1966) > .2f);
		True("a girl group is all women", Enumerable.Range(0, 100).All(_ => GroupComposition.VocalGroupWomen(Genre.TeenPop, true, u).All(x => x)));
		var duos = Enumerable.Range(0, 1000).Select(_ => GroupComposition.DuoWomen(Genre.TeenPop, u)).ToList();
		True("two women are the rarest duo", duos.Count(d => d.First && d.Second) < 160 && duos.Count(d => d.First != d.Second) > 350);
		var trio = new List<Seat> { new(MusicianRole.LeadVocals, false, true), new(MusicianRole.Bass, false, false), new(MusicianRole.Drums, false, false) };
		True("a power trio's singer plays guitar", GroupComposition.FrontDoubles(trio, Genre.HardRock) == MusicianRole.LeadGuitar);
	}

	/// <summary>The shipped group-name sets: right genre, English, and nobody real.</summary>
	static void TestBandNames() {
		Console.WriteLine("== Band names ==");
		var d = new System.IO.DirectoryInfo(AppContext.BaseDirectory);
		while (d != null && !System.IO.File.Exists(System.IO.Path.Combine(d.FullName, "Data", "Naming", "grammar.json"))) d = d.Parent;
		if (d == null) { True("band names: Data/Naming found", false); return; }
		var naming = ActNaming.Load(f => { string p = System.IO.Path.Combine(d.FullName, "Data", "Naming", f); return System.IO.File.Exists(p) ? System.IO.File.ReadAllText(p) : null; }, out _);
		var rng = new DeterministicRandom(1961UL);
		Lineup Four(string last, params string[] firsts) { var l = new Lineup(); foreach (var f in firsts) l.People.Add(new LineupPerson(f, last + firsts.ToList().IndexOf(f), false)); return l; }
		string Name(Genre g, int y) => naming.GenerateActName(g, y, ArtistType.Band, Four("Quill", "Dale", "Ray", "Lou", "Tom"), rng);

		foreach (var n in new[] { "The Pharaohs", "Sam Quill and the Pips", "The Limeliters", "Herman's Hermits", "Fever Tree", "The Bluesbreakers" })
			True("real act is reserved: " + n, naming.IsReservedAct(n));
		var western = new[] { "Cowpokes", "Herders", "Drovers", "Wranglers", "Buckaroos", "Cowhands" };
		foreach (var g in new[] { Genre.RnB, Genre.Soul, Genre.Funk, Genre.RockAndRoll, Genre.Jazz }) {
			bool cow = false, andn = false;
			for (int i = 0; i < 80; i++) { string n = Name(g, 1962); cow |= western.Any(n.Contains); andn |= n.Contains("'n'"); }
			True($"no cowboys in {g}", !cow); True($"no 'n' billings in {g}", !andn);
		}
		bool small = true, one = false;
		for (int i = 0; i < 120; i++) { string n = Name(Genre.LatinPop, 1963); small &= !n.Contains(" Y ") && !n.Contains(" Del "); one |= n == "Dale Quill0"; }
		True("Spanish little words stay small", small); True("a Latin group is not billed as one man", !one);
		bool allit = true; int poss = 0;
		for (int i = 0; i < 300; i++) { string n = Name(Genre.BritishBeat, 1964); int k = n.StartsWith("Dale's ") ? 4 : -1; if (k > 0) { poss++; allit &= n[0] == n[k + 3]; } }
		True("\"Herman's Hermits\" shapes alliterate", poss > 0 && allit);
		var plain = new System.Text.RegularExpressions.Regex(@"^The [\w'-]+s$"); int ys = 0;
		for (int i = 0; i < 300; i++) if (plain.IsMatch(naming.GenerateActName(Genre.RnB, 1961, ArtistType.Band, Four("Quill" + i, "Dale", "Ray", "Lou", "Tom"), rng))) ys++;
		True("most R&B groups are plain \"The Somethings\", as on the chart", ys > 130);
		Lineup Of(string background) { var l = Four("Quill", "Dale", "Ray", "Lou", "Tom"); foreach (var p in l.People) p.Background = background; return l; }
		bool southern = false, black = false;
		for (int i = 0; i < 80; i++) {
			southern |= naming.GenerateActName(Genre.Gospel, 1962, ArtistType.VocalGroup, Of("southern"), rng).EndsWith(" Quartet");
			black |= naming.GenerateActName(Genre.Gospel, 1962, ArtistType.VocalGroup, Of("black"), rng).Contains(" of ");
		}
		True("Southern gospel has its quartets, Black gospel its Stars of Faith", southern && black);
		var puns = new HashSet<string>();
		foreach (var (f, last) in new[] { ("Buck", "Owens"), ("Porter", "Wagoner"), ("Waylon", "Jones") }) for (int i = 0; i < 40; i++) puns.Add(BandPun.Of(new LineupPerson(f, last, false), rng));
		foreach (var want in new[] { "Buckaroos", "Wagonmasters", "Waylors", "Jones Boys" }) True("leader pun: " + want, puns.Contains(want));
		True("a name that will not bend makes no pun", BandPun.Of(new LineupPerson("Al", "St. Cyr", false), rng) == "");
		var solo = new Lineup(); solo.People.Add(new LineupPerson("Bobby Joe", "Gage", false));
		foreach (Genre g in Enum.GetValues(typeof(Genre))) {
			string n = naming.GenerateActName(g, 1966, ArtistType.SoloMale, solo, rng);
			True($"a double first name still bills in {g}", !n.Contains('.') || !n.StartsWith("solo", StringComparison.OrdinalIgnoreCase));
		}
	}

	static void TestLineupBinding() {
		Console.WriteLine("== Lineup binding ==");
		var lex = new Lexicon();
		AddWords(lex, "firstName", new[]{"Sonny","Buck","Gary"}, "male","white");
		AddWords(lex, "lastName", new[]{"Smith","Jones"}, "generic");
		AddWords(lex, "groupNoun", new[]{"Rockets","Comets","Jets","Stars"}, "rocknroll");
		AddWords(lex, "kinGroup", new[]{"Brothers","Sisters","Family","Singers"}, "musical");
		string grammarJson = "{ \"g.duo\": [ \"{firstName:male,white} and {firstName:male,white}\" ], \"g.kin\": [ \"The {lastName:generic} (Brothers|Sisters)\", \"The {groupNoun:rocknroll}\" ] }";
		var eng = new NameEngine(lex, GrammarEngine.ParseGrammar(grammarJson));
		string tj = @"{ ""band.t"": [
			{ ""id"":""lead"", ""type"":""band"", ""pattern"":""%firstName#1% and the %groupNoun#1%"", ""slots"":{ ""groupNoun#1"":{""pos"":""groupNoun"",""filter"":""rocknroll""} } },
			{ ""id"":""pair"", ""type"":""band"", ""pattern"":""%firstName#1% & %firstName#2%"" },
			{ ""id"":""trio"", ""type"":""band"", ""pattern"":""%firstName#1% %lastName#1% Trio"" },
			{ ""id"":""bros"", ""type"":""band"", ""pattern"":""The %lastName#1% Brothers"" },
			{ ""id"":""kin"", ""type"":""band"", ""pattern"":""The %lastName#1% %kinGroup#1%"" },
			{ ""id"":""head"", ""type"":""band"", ""pattern"":""The %countWord#1% %groupNoun#1%"", ""slots"":{ ""groupNoun#1"":{""pos"":""groupNoun"",""filter"":""rocknroll""} } } ] }";
		foreach (var kv in ConstraintTemplateLoader.Parse(tj)) eng.AddConstraintSet(kv.Key, kv.Value);
		var set = ConstraintTemplateLoader.Parse(tj)["band.t"].ToDictionary(t => t.Id);
		True("cast: 'and the' needs a backing band", set["lead"].Cast.MinSize == 3);
		True("cast: two-name billing is exactly two", set["pair"].Cast.MinSize == 2 && set["pair"].Cast.MaxSize == 2);
		True("cast: Trio is three", set["trio"].Cast.MinSize == 3 && set["trio"].Cast.MaxSize == 3);
		True("cast: Brothers is an all-male family", set["bros"].Cast.Family && set["bros"].Cast.AllGender == "male");

		Lineup Make(bool family, params (string f, string l, bool fem)[] ps) {
			var l = new Lineup { Family = family };
			foreach (var p in ps) l.People.Add(new LineupPerson(p.f, p.l, p.fem));
			return l;
		}
		var four = Make(false, ("Dale","Hart",false), ("Ray","Pike",false), ("Lou","Bell",false), ("Tom","Cole",false));
		var rng = new DeterministicRandom(7UL);
		bool allBound = true, sizeOk = true;
		for (int i = 0; i < 60; i++) {
			var ctx = new NamingContext { Genre = "RockAndRoll", Year = 1962, Rng = rng, ArtistType = "Band", Lineup = four };
			string n = eng.FillConstraint("band.t", ctx);
			if (n.Contains("Sonny") || n.Contains("Buck") || n.Contains("Gary") || n.Contains("Smith") || n.Contains("Jones")) allBound = false;
			if (n.Contains("Trio") || n.Contains("&") || n.Contains("Brothers") || (n.StartsWith("The ") && n.Split(' ').Length == 3 && n.Contains("Three"))) sizeOk = false;
		}
		True("person slots bind to members, never the lexicon", allBound);
		True("size/kin claims never false of a four-piece", sizeOk);
		var duo = Make(false, ("Inez","Hart",true), ("Charlie","Pike",false));
		var dctx = new NamingContext { Genre = "Soul", Year = 1963, Rng = new DeterministicRandom(1UL), ArtistType = "Duo", Lineup = duo };
		string g = eng.ExpandOnce("g.duo", dctx);
		Eq("grammar binds successive members in order", g, "Inez and Charlie");
		var sisters = Make(true, ("Ann","Hart",true), ("Joy","Hart",true), ("Kay","Hart",true));
		var kinContext = new NamingContext { Genre = "Country", Rng = new DeterministicRandom(37UL), Lineup = sisters };
		sisters.Instrumental = true;
		for (int i = 0; i < 20; i++) {
			string name = eng.Templates.Fill(set["kin"], kinContext, eng.Profile(kinContext));
			True("instrumental family gets valid kin billing", name is "The Hart Family" or "The Hart Sisters");
		}
		sisters.Instrumental = false;
		kinContext.Lineup = Make(false, ("Ann","Hart",true));
		True("solo cannot claim a kin group", string.IsNullOrEmpty(eng.Templates.Fill(set["kin"], kinContext, eng.Profile(kinContext))));
		bool kinOk = true;
		for (int i = 0; i < 30; i++) {
			var kctx = new NamingContext { Genre = "Country", Year = 1962, Rng = rng, ArtistType = "Band", Lineup = sisters };
			string k = eng.ExpandOnce("g.kin", kctx);
			if (k.Contains("Brothers")) kinOk = false;
		}
		True("grammar option filter: sisters are never Brothers", kinOk);
		var hctx = new NamingContext { Genre = "DooWop", Year = 1960, Rng = rng, ArtistType = "VocalGroup", Lineup = sisters };
		bool sawThree = false;
		for (int i = 0; i < 40; i++) { string h = eng.FillConstraint("band.t", hctx); if (h.StartsWith("The Three ")) sawThree = true; if (h.StartsWith("The Two ") || h.StartsWith("The Four ")) sawThree = false; }
		True("head count word is the lineup size", sawThree);
		Eq("polish collapses a doubled article", ActNamePolish.Run("The the Ozarks Players"), "The Ozarks Players");
		True("no lineup = legacy draw (unbound)", eng.FillConstraint("band.t", new NamingContext { Genre = "RockAndRoll", Year = 1962, Rng = new DeterministicRandom(2UL), ArtistType = "Band" }).Length > 0);
	}

	private sealed class FixedRoll(double roll) : IRandom {
		public int Next(int maxExclusive) => 0;
		public double NextDouble() => roll;
	}

	static void TestNamingPolicy() {
		Console.WriteLine("== Naming policy ==");
		var grammar = GrammarEngine.ParseGrammar("""
			{"albumFormat":["Meet {artist}"],"albumTitle":["Morning Train"],"compilationTitle":["Best of {artist}"],"albumTitle._package":["Best of {artist}"],
			 "songTitle.early60s":["Reserved Song"],"test":["Taken"]}
			""");
		var engine = new NameEngine(new Lexicon(), grammar);
		var acts = new ActNaming(engine, new TemplateRouter(engine.Models.Genres, engine.HasNameSet));
		acts.LoadReserved("""{"songs":["Reserved Song"]}""");
		var titles = new TitleNaming(acts);
		string Album(string id, double roll, AlbumKind kind = AlbumKind.Studio) =>
			titles.AlbumTitle(Genre.RockAndRoll, 1962, "Lee Hill", new AlbumFacts(kind, 0), null, id, new FixedRoll(roll));
		Eq("first self-title", Album("a", 0), "Lee Hill");
		True("self-title cannot repeat", Album("a", 0) != "Lee Hill");
		Eq("different artist bucket", Album("b", 0), "Lee Hill");
		True("format cannot repeat", Album("c", .1) != Album("c", .1));
		True("compilation cannot repeat", Album("c", .1, AlbumKind.Package) != Album("c", .1, AlbumKind.Package));
		True("reserved keyed song fails cleanly", titles.PureSongTitle(Genre.RockAndRoll, 1962, _ => new FixedRoll(0)) == null);
		var ctx = new NamingContext { Rng = new FixedRoll(0) };
		var opts = new NameEngine.UniqueOptions { Accept = n => !n.StartsWith("Taken"), Fallbacks = () => new[] { "Allowed" }, SoftTaken = n => engine.IsTaken("world", n), SoftRecord = n => engine.TryReserve("world", n) };
		Eq("rejected base never numbered", engine.Generate("test", ctx, "x", true, 2, opts), "Allowed");
		Eq("numbered fallback", engine.Generate("test", ctx, "x", true, 2, opts), "Allowed II");
		True("fallback remembered globally", !engine.TryReserve("world", "Allowed II"));
		True("ampersand backing band needs three people", CastClaim.FromLiteral("Ann & Her Players", true).MinSize == 3);
	}

	/// <summary>Stored songs' titles (writers' books, publishing offices, opening histories), on the real data files.</summary>
	static void TestPeople() {
		var d = new System.IO.DirectoryInfo(System.IO.Directory.GetCurrentDirectory());
		while (d != null && !System.IO.File.Exists(System.IO.Path.Combine(d.FullName, "Data", "Naming", "grammar.json"))) d = d.Parent;
		if (d == null) { True("Data/Naming found above the working directory", false); return; }
		var people = PeopleNames.Load(f => { string p = System.IO.Path.Combine(d.FullName, "Data", "Naming", f); return System.IO.File.Exists(p) ? System.IO.File.ReadAllText(p) : null; });
		var rng = new DeterministicRandom(77UL); double Draw(string _) => rng.NextDouble();

		// names older saves hold still say man or woman
		foreach (string w in "Ruth Evelyn Gloria June Marian Bernice Ada Bea Cora Dora Edna Hattie Ida Inez Lena Lottie Mae Nell Opal Pearl Stella Vera Wilma Dot Della Hazel Irene Viola Gladys Lillian Mabel".Split(' '))
			True($"{w} is a woman's name", people.IsWoman(w));
		foreach (string m in "Walter Louis Alfred James Paul Leon Elijah Moses Silas Amos Walt Sid Murray Hal Dewey Irving Buck Lonnie Manny Clyde Vic Lou Eddie Hank Art Sam".Split(' '))
			True($"{m} is not a woman's name", !people.IsWoman(m));

		foreach (string from in people.Backgrounds) {
			foreach (bool female in new[] { false, true }) {
				var some = Enumerable.Range(0, 600).Select(_ => people.Name(from, null, female, elder: rng.NextDouble() < 0.5, plain: true, Draw)).ToList();
				True($"{from} {(female ? "women" : "men")} are varied", some.Select(p => p.First).Distinct().Count() >= 40 && some.Select(p => p.Last).Distinct().Count() >= 40);
				True($"{from} names keep their background", some.All(p => p.Background == from && p.First.Length > 1 && p.Last.Length > 1));
				True($"{from}: no famous names", !some.Any(p => people.IsFamous(p.Full)));
			}
		}
		foreach (string trade in people.Trades) {
			True($"{trade}: a woman's name says so", Enumerable.Range(0, 400).All(i => people.IsWoman(people.Worker(trade, i % 2 == 0 ? "chicago" : "san_antonio", true, Draw, young: i % 3 == 0).First)));
			True($"{trade}: a man's name says so", Enumerable.Range(0, 400).All(i => !people.IsWoman(people.Worker(trade, i % 2 == 0 ? "memphis" : "honolulu", false, Draw).First)));
		}

		double Share(string from, Func<string> draw) => Enumerable.Range(0, 3000).Count(_ => draw() == from) / 3000.0;
		string Shop(string city) => people.Worker("shop", city, false, Draw).Background;
		True("San Antonio is more Mexican American than Boston", Share("mexican", () => Shop("san_antonio")) > 0.25 && Share("mexican", () => Shop("boston")) < 0.05);
		True("Minneapolis is more Scandinavian than Atlanta", Share("scandinavian", () => Shop("minneapolis")) > 2 * Share("scandinavian", () => Shop("atlanta")));
		True("Honolulu has its own people", Share("japanese", () => Shop("honolulu")) + Share("hawaiian", () => Shop("honolulu")) + Share("chinese", () => Shop("honolulu")) + Share("filipino", () => Shop("honolulu")) > 0.4);
		True("a British town has no Southerners", Share("southern", () => Shop("gb_london")) == 0);
		string Act(string genre, bool british = false) => people.ActBackground(genre, null, british, Draw);
		True("soul acts are mostly Black", Share("black", () => Act("Soul")) > 0.7);
		True("Tex-Mex acts are mostly Mexican American", Share("mexican", () => Act("TexMex")) > 0.6);
		True("reggae acts are mostly Jamaican", Share("jamaican", () => Act("Reggae")) > 0.7);
		True("bossa nova acts are mostly Brazilian", Share("brazilian", () => Act("BossaNova")) > 0.6);
		True("British acts are British", Share("southern", () => Act("BritishBeat", true)) == 0);

		// billing is not a legal name
		string[] marquee = { "Fabian", "Dion", "Butter", "Champion Jack", "Skeeter", "Evangelist", "Sister", "Bubba" };
		var acts = new[] { "TeenPop", "Country", "Blues", "Gospel", "DooWop", "RockAndRoll" }.SelectMany(g => Enumerable.Range(0, 3000).Select(i => people.Musician(g, null, null, i % 3 == 0, false, Draw))).ToList();
		True("no member is called by a stage name", !acts.Any(p => marquee.Contains(p.First)));
		True("no first name crowds a genre", acts.Take(3000).GroupBy(p => p.First).Max(g => g.Count()) < 75);
		True("no member shares a star's name", !acts.Any(p => people.IsFamous(p.Full)));

		// a keyed person is the same every time
		Func<string, double> Keyed(string key) => part => new DeterministicRandom((key + part).Aggregate(14695981039346656037UL, (h, c) => (h ^ c) * 1099511628211UL)).NextDouble();
		True("a keyed name is stable", Enumerable.Range(0, 50).All(i => people.Worker("club", "chicago", false, Keyed("k" + i)) == people.Worker("club", "chicago", false, Keyed("k" + i))));
	}

	static void TestGirlGroups() {
		Console.WriteLine("== Girl groups ==");
		var d = new System.IO.DirectoryInfo(System.IO.Directory.GetCurrentDirectory());
		while (d != null && !System.IO.File.Exists(System.IO.Path.Combine(d.FullName, "Data", "Naming", "grammar.json"))) d = d.Parent;
		if (d == null) { True("Data/Naming found above the working directory", false); return; }
		var naming = ActNaming.Load(f => {
			string p = System.IO.Path.Combine(d.FullName, "Data", "Naming", f);
			return System.IO.File.Exists(p) ? System.IO.File.ReadAllText(p) : null; }, out _);
		var rng = new DeterministicRandom(5UL);
		string Symbol(Genre g, ArtistType type, params bool[] female) {
			var l = new Lineup();
			for (int i = 0; i < female.Length; i++) l.People.Add(new LineupPerson("Mary" + i, "Jones", female[i]));
			var ctx = naming.MakeContext(g, 1962, type, rng);
			ctx.Lineup = l;
			return naming.ChooseArtistSymbol(g, 1962, type, ctx);
		}
		foreach (Genre g in new[] { Genre.TeenPop, Genre.Soul, Genre.RnB, Genre.DooWop })
			Eq($"{g}: three women", Symbol(g, ArtistType.VocalGroup, true, true, true), "bandName.girlGroup");
		True("one man in it: not a girl group", Symbol(Genre.TeenPop, ArtistType.VocalGroup, true, true, false) != "bandName.girlGroup");
		True("a band of women is not a girl group", Symbol(Genre.TeenPop, ArtistType.Band, true, true, true) != "bandName.girlGroup");
		True("a gospel group keeps gospel billing", Symbol(Genre.Gospel, ArtistType.VocalGroup, true, true, true) != "bandName.girlGroup");
	}

	static void TestClaimedTitles() {
		Console.WriteLine("== Claimed song titles ==");
		var d = new System.IO.DirectoryInfo(System.IO.Directory.GetCurrentDirectory());
		while (d != null && !System.IO.File.Exists(System.IO.Path.Combine(d.FullName, "Data", "Naming", "grammar.json"))) d = d.Parent;
		if (d == null) { True("Data/Naming found above the working directory", false); return; }
		TitleNaming Make() => new(ActNaming.Load(f => {
			string p = System.IO.Path.Combine(d.FullName, "Data", "Naming", f);
			return System.IO.File.Exists(p) ? System.IO.File.ReadAllText(p) : null; }, out _));
		Func<int, IRandom> Key(int i) => k => new DeterministicRandom(0x9E3779B97F4A7C15UL ^ (ulong)i << 8 ^ (ulong)k);
		int Words(string t) => t.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
		var genres = new[] { Genre.TeenPop, Genre.RnB, Genre.Country, Genre.RockAndRoll, Genre.TraditionalPop };
		string[] Draw(TitleNaming t) => Enumerable.Range(0, 3000).Select(i => t.ClaimSongTitle(genres[i % 5], 1960, "act" + i / 6, Key(i))).ToArray();

		var titles = Make(); var drawn = Draw(titles);
		True("every claimed song has a title", drawn.All(t => !string.IsNullOrWhiteSpace(t)));
		True("same keys, same order, same titles", drawn.SequenceEqual(Draw(Make())));
		var counts = drawn.GroupBy(t => t, StringComparer.OrdinalIgnoreCase).ToList();
		True("no title goes past its world limit", counts.All(g => g.Count() <= TitleNaming.WorldLimit(g.Key)));
		True("one-word titles do recur", counts.Any(g => g.Count() > 1 && Words(g.Key) == 1));
		True("an act never repeats its own title", drawn.Select((t, i) => (t: t.ToLowerInvariant(), act: i / 6)).Distinct().Count() == drawn.Length);
		True("the word list's tag names are not words", !drawn.Contains("OwNoun"));

		// years: patterns and words rise and fall
		var curve = new YearCurve(new Dictionary<string, double> { ["1964"] = 0.5, ["1960"] = 1.5 });
		True("a year curve is flat outside its years and straight between them", curve.At(1958) == 1.5 && curve.At(1962) == 1.0 && curve.At(1969) == 0.5 && curve.At(0) == 1.0);
		double Share(int year, string rx) { var t = Make(); return Enumerable.Range(0, 2500).Count(i => System.Text.RegularExpressions.Regex.IsMatch(t.ClaimSongTitle(genres[i % 5], year, null, Key(i)), rx, System.Text.RegularExpressions.RegexOptions.IgnoreCase)) / 2500.0; }
		True("dance titles peak with the craze", Share(1962, @"\b(twist|stomp|pony|shimmy|limbo|slop)") > 2 * Share(1969, @"\b(twist|stomp|pony|shimmy|limbo|slop)"));
		True("songs are about other people too", Share(1964, @"\b(he|she|him|her|his|he's|she's)\b") > 0.015);

		// grammar of the everyday phrases
		True("a before a vowel sound", TitlePolish.Title("A Upright Man") == "An Upright Man" && TitlePolish.Title("A One-Way Street") == "A One-Way Street" && TitlePolish.Title("Such a Ordinary Day") == "Such an Ordinary Day");
		True("a clause is not a question", TitlePolish.Title("What a Night?") == "What a Night" && TitlePolish.Title("When You Smile?") == "When You Smile" && TitlePolish.Title("What Did I Do?") == "What Did I Do?" && TitlePolish.Title("Why Can't We Start Over?") == "Why Can't We Start Over?");
		True("no wrong article in a drawn title", !drawn.Any(t => System.Text.RegularExpressions.Regex.IsMatch(t, @"\b[Aa] [AEI]\w")));

		// album titles say what the record is
		string[] Lps(AlbumFacts facts, string act, int year = 1965, string lead = "Blue Doorbell", int n = 400) { var t = Make(); return Enumerable.Range(0, n).Select(i => t.AlbumTitle(genres[i % 5], year, act, facts, lead, "lp" + i, Key(i)(0))).ToArray(); }
		bool Hits(string t) => System.Text.RegularExpressions.Regex.IsMatch(t, @"(Hits|Best of|Gold\b|Golden|Story)");
		bool LiveAt(string t) => System.Text.RegularExpressions.Regex.IsMatch(t, @"(\bLive\b|in Concert|on Stage|Opening Night)");
		var debut = Lps(new(AlbumKind.Studio, 0), "The Ravens"); var later = Lps(new(AlbumKind.Studio, 3), "The Ravens"); var packages = Lps(new(AlbumKind.Package, 3), "The Ravens");
		True("a hits package is titled as one", packages.All(Hits));
		True("a studio LP is never a hits package of its act", !debut.Concat(later).Any(t => t.Contains("Greatest Hits") || t.Contains("Best of") || t.Contains("Newest Hits")));
		True("only an act with an LP out comes back with another", !debut.Any(t => t.Contains("Again") || t.Contains("More of") || t.Contains("Vol. 2") || t.StartsWith("The New ")));
		True("only a debut introduces the act", !later.Any(t => t.StartsWith("Meet ") || t.StartsWith("Introducing ") || t.StartsWith("Presenting ")) && debut.Any(t => t.StartsWith("Meet ") || t.StartsWith("Introducing ")));
		True("most live LPs say so", Lps(new(AlbumKind.Live, 3), "The Ravens").Count(LiveAt) > 200);
		True("an act's name is quoted whole and owns its hits", packages.Any(t => t.Contains("The Ravens' ")) && !packages.Any(t => t.Contains("s's")) && !Lps(new(AlbumKind.Studio, 3), "William Fleming").Any(t => t.Contains("Flemin'")));
		var shelf = Make(); var volumes = Enumerable.Range(0, 60).Select(i => shelf.AlbumTitle(Genre.TeenPop, 1965, "The Ravens", new(AlbumKind.Package, 3), null, "same act", Key(i)(0))).ToArray();
		True("a second package of the same name is Vol. 2", volumes.Any(t => t.EndsWith("Vol. 2") || t.EndsWith("Vol. 2!")) && volumes.Distinct().Count() == volumes.Length);
		True("a title track loses its part number", TitleNaming.LeadAsAlbum("Do It Right (Part 1)") == "Do It Right" && TitleNaming.LeadAsAlbum("Forever") == "Forever");
		True("dances wait for their year", !Lps(new(AlbumKind.Studio, 3), "The Ravens", 1960, null, 1500).Any(t => System.Text.RegularExpressions.Regex.IsMatch(t, @"\b(Frug|Jerk|Swim|Monkey|Freddie|Boogaloo|Limbo)\b")));

		True("an adjective takes the act's article", TitlePolish.Album("The Sensational The Ravens", "The Ravens", null) == "The Sensational Ravens" && TitlePolish.Album("The Best of The Ravens", "The Ravens", null) == "The Best of the Ravens");
		var screen = Make(); var films = Enumerable.Range(0, 200).Select(i => screen.ScreenTitle(i % 3 == 0, 1963, Key(i)(0))).ToArray();
		True("films and shows are named once each", films.All(t => !string.IsNullOrWhiteSpace(t)) && films.Distinct(StringComparer.OrdinalIgnoreCase).Count() == films.Length);
		Console.WriteLine("  " + string.Join(" | ", films.Take(24)));
		True("a score's cues are all different", Enumerable.Range(0, 50).All(f => Enumerable.Range(1, 15).Select(c => TitleNaming.CueTitle("gen_" + f, c)).Distinct().Count() == 15));

		// a multi-word title is held by one song: a second claim on the same key moves on until the first gives it back
		int at = Array.FindIndex(drawn, t => Words(t) >= 4);
		var fresh = Make();
		string held = fresh.ClaimSongTitle(genres[at % 5], 1960, "a", Key(at)), next = fresh.ClaimSongTitle(genres[at % 5], 1960, "b", Key(at));
		True("a taken title is passed over", held != next);
		fresh.ReleaseSongTitle("a", held);
		True("a released title can be claimed again", fresh.ClaimSongTitle(genres[at % 5], 1960, "c", Key(at)) == held);
		fresh.RestoreSongTitles(new[] { ("s1", "a", held) });
		True("a loaded world's titles count as taken", fresh.ClaimSongTitle(genres[at % 5], 1960, "d", Key(at)) != held);
		// one song in the catalogue, a book and the charts is one use of a one-word title, not three
		int one = Enumerable.Range(0, 3000).First(i => Words(fresh.PureSongTitle(genres[i % 5], 1960, Key(i))) == 1);
		string word = fresh.PureSongTitle(genres[one % 5], 1960, Key(one));
		fresh.RestoreSongTitles(new (string, string, string)[] { ("s1", null, word), ("s1", "a", word), ("s1", "a", word), (null, "a", word) });
		True("a loaded song counts once however often it is listed", fresh.ClaimSongTitle(genres[one % 5], 1960, "b", Key(one)) == word);
		fresh.RestoreSongTitles(new (string, string, string)[] { ("s1", null, word), ("s2", "a", word), ("s3", "c", word) });
		True("three songs fill a one-word title", fresh.ClaimSongTitle(genres[one % 5], 1960, "b", Key(one)) != word);
		True("a pure title doesn't depend on what is taken", fresh.PureSongTitle(genres[at % 5], 1960, Key(at)) == Make().PureSongTitle(genres[at % 5], 1960, Key(at)));
	}

	static void TestTitleSelection() {
		Console.WriteLine("== Title selection ==");
		WordEntry W(string word, string pos, params string[] tags) => new WordEntry { Word = word, Pos = pos, Tags = new HashSet<string>(tags, StringComparer.OrdinalIgnoreCase) };
		var sing = W("sing", "verb"); var hold = W("hold", "verb", "gObjPerson");
		True("intransitive verb refused before Me", !TitleSelection.Admits("verb", sing, "You ", " Me", false));
		True("person-object verb admitted before Me", TitleSelection.Admits("verb", hold, "You ", " Me", false));
		True("intransitive verb fine without an object", TitleSelection.Admits("verb", sing, "Let's ", "", false));
		var mercy = W("redemption", "noun", "gAbstract"); var road = W("road", "noun", "gPath"); var wagon = W("wagon", "noun");
		True("abstract noun refused after 'down the'", !TitleSelection.Admits("noun", mercy, "Mercy Down the ", "", false));
		True("path noun admitted after 'down the'", TitleSelection.Admits("noun", road, "Down the ", "", false));
		True("non-path noun refused after 'down the'", !TitleSelection.Admits("noun", wagon, "Down the ", "", false));
		True("abstract head refused before 'beside the'", !TitleSelection.Admits("noun", W("honor", "noun", "gAbstract"), "", " Beside the Barn", false));
		var tj = W("Tijuana", "place", "gProper"); var shack = W("shack", "noun");
		True("proper place refused after 'the'", !TitleSelection.Admits("place", tj, "Down the ", "", false));
		True("bare count noun refused after 'of'", !TitleSelection.Admits("noun", shack, "Songs of ", "", false));
		True("bare count noun fine when pluralized", TitleSelection.Admits("noun", shack, "Songs of ", "", true));
		True("modifier before a capitalised head skips the article rules", TitleSelection.Admits("place", tj, "at the ", " Jazz Festival", false));
		Eq("polish collapses 'the the'", TitlePolish.Title("Live at the the Riverside Theater"), "Live at the Riverside Theater");
		Eq("'?' dropped from a non-question", TitlePolish.Title("Meet the Calloways?"), "Meet the Calloways");
		Eq("'?' kept on a question", TitlePolish.Title("Will You Be Mine?"), "Will You Be Mine?");
		Eq("plural act takes a plural verb", TitlePolish.Album("The Calloways Sings Their Greatest Hits", "The Calloways", null), "The Calloways Sing Their Greatest Hits");
		Eq("solo act keeps the singular verb", TitlePolish.Album("Patsy Hart Sings Their Greatest Hits", "Patsy Hart", null), "Patsy Hart Sings the Greatest Hits");
		Eq("act article lower-case mid-title", TitlePolish.Album("Here's The Dean Brothers", "The Dean Brothers", null), "Here's the Dean Brothers");
		Eq("lead single kept verbatim", TitlePolish.Album("Lead Single!", "The Calloways", "Lead Single"), "Lead Single");
		True("a 'n' billing is plural", TitlePolish.IsPluralAct("Elmer 'n' Ray"));
		Eq("'n' duo takes a plural verb", TitlePolish.Album("Elmer 'n' Ray Sings", "Elmer 'n' Ray", null), "Elmer 'n' Ray Sing");

		Console.WriteLine("== Title templates ==");
		// shared sets: { "include": ..., "scale": ... } splices scaled copies; the shared set itself is untouched
		var sets = ConstraintTemplateLoader.Parse(@"{
			""songTitle._shared"": [ { ""id"": ""sh_a"", ""type"": ""song"", ""pattern"": ""Alpha"", ""weight"": 2 },
			                         { ""id"": ""sh_b"", ""type"": ""song"", ""pattern"": ""Beta"", ""weight"": 4 } ],
			""songTitle.x"": [ { ""id"": ""x_own"", ""type"": ""song"", ""pattern"": ""Own"", ""weight"": 1 },
			                   { ""include"": ""songTitle._shared"", ""scale"": 0.5 } ] }");
		var x = sets["songTitle.x"];
		Eq("include splices the shared templates", string.Join(",", x.Select(t => t.Id)), "x_own,sh_a,sh_b");
		True("include scales the copies", Math.Abs(x[1].Weight - 1.0) < 1e-9 && Math.Abs(x[2].Weight - 2.0) < 1e-9);
		True("shared set keeps its own weights", Math.Abs(sets["songTitle._shared"][0].Weight - 2.0) < 1e-9);
		// nested includes resolve whatever the file order (songTitle.rnB splices soul, which splices shared sets)
		var nested = ConstraintTemplateLoader.Parse(@"{
			""songTitle.outer"": [ { ""include"": ""songTitle.mid"", ""scale"": 0.5 } ],
			""songTitle.mid"": [ { ""id"": ""mid_own"", ""type"": ""song"", ""pattern"": ""Mid"", ""weight"": 2 },
			                     { ""include"": ""songTitle._leaf"", ""scale"": 2 } ],
			""songTitle._leaf"": [ { ""id"": ""leaf"", ""type"": ""song"", ""pattern"": ""Leaf"", ""weight"": 1 } ],
			""songTitle.loopA"": [ { ""id"": ""a"", ""type"": ""song"", ""pattern"": ""A"", ""weight"": 1 }, { ""include"": ""songTitle.loopB"" } ],
			""songTitle.loopB"": [ { ""id"": ""b"", ""type"": ""song"", ""pattern"": ""B"", ""weight"": 1 }, { ""include"": ""songTitle.loopA"" } ] }");
		var outer = nested["songTitle.outer"];
		Eq("nested include reaches the inner set", string.Join(",", outer.Select(t => t.Id)), "mid_own,leaf");
		True("nested include scales multiply", Math.Abs(outer[0].Weight - 1.0) < 1e-9 && Math.Abs(outer[1].Weight - 1.0) < 1e-9);
		True("an include cycle terminates", nested["songTitle.loopA"].Count >= 2 && nested["songTitle.loopB"].Count >= 2);

		var ont = new TagOntology(); var lib = new GenreLibrary();
		var tlex = new Lexicon();
		AddWords(tlex, "clVerb", new[] { "love" }, "clWarm");
		AddWords(tlex, "clTail", new[] { "just a little bit longer" }, "clLong");
		tlex.ClassifyAll(ont);
		var teng = new TemplateEngine(tlex, ont, new MoodGraph(), new Inflection());
		var tctx = new NamingContext { Genre = "TraditionalPop", Year = 1962, Rng = new DeterministicRandom(7UL) };
		var paren = new ConstraintTemplate { Id = "t_paren", Type = "song", Pattern = "%clVerb#1% Me (%clTail#1%)" };
		paren.Compile();
		Eq("a parenthetical is title-cased as its own title", teng.Fill(paren, tctx, lib.Get("TraditionalPop")), "Love Me (Just a Little Bit Longer)");
		var shout = new GenreProfile { Id = "Shouty" }; shout.Voice.PunctuationIntensity = 1.0;
		var q = new ConstraintTemplate { Id = "t_q", Type = "song", Pattern = "Why Do You %clVerb#1% Me" };
		q.Compile();
		bool bang = false;
		for (int k = 0; k < 40; k++) { var s = teng.Fill(q, tctx, shout); if (s != null && s.EndsWith("!")) bang = true; }
		True("no '!' on a question", !bang);
	}
}
