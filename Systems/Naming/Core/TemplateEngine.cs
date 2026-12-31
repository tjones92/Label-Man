// Systems/Naming/Core/TemplateEngine.cs
// Layer 2 — the Template Constraint DSL, plus the Layer 1 §5 post-processor pipeline.
// A template has typed, addressable slots (%pos#k:inflect%), per-slot ontology filters, a
// constraint algebra (distinct / same / mood.match / register bounds) with failure modes, and a
// load-time gate. Slot filling is mood-biased so constraints are a safety net, not the bottleneck
// (doc 4 §9). Godot-free.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace LabelMan.Naming {

	// ---- semantic filter: tag[a|b & c & !d] over the ontology ----------------------
	public sealed class DomainFilter {
		private readonly List<string[]> _andOfOr = new();   // each entry: OR-alternatives, all must be satisfied
		private readonly List<string> _exclude = new();
		public bool IsEmpty => _andOfOr.Count == 0 && _exclude.Count == 0;
		private string _sig;
		/// <summary>Stable cache signature for the filtered-pool cache key.</summary>
		public string Signature => _sig ??= string.Join("&", _andOfOr.Select(g => string.Join("|", g))) + "!" + string.Join(",", _exclude);
		/// <summary>Human-readable tag label for the tuner dictionary, e.g. "celestial|gem, !aggressive".</summary>
		public string Label => string.Join(", ", _andOfOr.Select(g => string.Join("|", g)).Concat(_exclude.Select(x => "!" + x)));
		/// <summary>Every tag this filter references (for the tuner), across all AND/OR groups + excludes.</summary>
		public IEnumerable<string> ReferencedTags => _andOfOr.SelectMany(g => g).Concat(_exclude);

		public static DomainFilter Parse(string expr) {
			var f = new DomainFilter();
			if (string.IsNullOrWhiteSpace(expr)) return f;
			foreach (var rawGroup in expr.Split(new[] { '&', ',' }, StringSplitOptions.RemoveEmptyEntries)) {
				string g = rawGroup.Trim();
				if (g.Length == 0) continue;
				if (g.StartsWith("!")) { f._exclude.Add(g.Substring(1).Trim()); continue; }
				f._andOfOr.Add(g.Split('|').Select(s => s.Trim()).Where(s => s.Length > 0).ToArray());
			}
			return f;
		}

		public bool Matches(WordEntry e, TagOntology ont) {
			foreach (var t in _exclude) if (TagHit(e, t, ont)) return false;
			foreach (var group in _andOfOr) {
				bool any = false;
				foreach (var alt in group) if (TagHit(e, alt, ont)) { any = true; break; }
				if (!any) return false;
			}
			return true;
		}

		private static bool TagHit(WordEntry e, string tag, TagOntology ont) {
			var dm = ont?.DomainMatch(e, tag);
			if (dm.HasValue) return dm.Value;                          // domain node: use closure
			if (e.HasTag(tag)) return true;                            // exact freeform tag
			return e.Moods != null && e.Moods.Contains(tag);           // mood name
		}
	}

	public enum FailMode { Reroll, RerollAll, Fallback, Collapse }

	public sealed class SlotSpec {
		public string Pos;
		public DomainFilter Filter = DomainFilter.Parse(null);
		public string RawFilter;             // original filter text, kept for $-token resolution
		public bool Dynamic;                 // filter references ctx tags ($name/$surname/$gender)
		public InflForm? Inflect;
		public bool Optional;
		public List<string> Transforms;      // slot-local post-ops (e.g. "diacritics")
		public bool Markov;                  // coin an invented word at this slot
		public string Groom;                 // first-name grooming mode: diminutive/forceDiminutive/formal/country
	}

	public abstract class Constraint {
		public FailMode OnFail = FailMode.Reroll;
		public int RerollBudget = 3;
		/// <summary>Return the slot refs that violate; empty = satisfied.</summary>
		public abstract IReadOnlyList<string> Violations(FillState s);
		/// <summary>Some constraints repair deterministically (e.g. reduplication copies a slot)
		/// rather than relying on random reroll. Return true if the state was fixed in place.</summary>
		public virtual bool TryRepair(FillState s) => false;
	}

	public sealed class DistinctConstraint : Constraint {
		public string[] Slots;
		public bool Stem;
		public override IReadOnlyList<string> Violations(FillState s) {
			var seen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			var bad = new List<string>();
			foreach (var sr in Slots) {
				if (!s.Lemma.TryGetValue(sr, out var w) || w == null) continue;
				string key = Stem ? Stemize(w) : w.ToLowerInvariant();
				if (seen.ContainsKey(key)) bad.Add(sr); else seen[key] = sr;
			}
			return bad;
		}
		private static string Stemize(string w) {
			w = w.ToLowerInvariant();
			foreach (var suf in new[] { "ing", "ed", "es", "s" }) if (w.Length > suf.Length + 2 && w.EndsWith(suf)) return w.Substring(0, w.Length - suf.Length);
			return w;
		}
	}

	/// <summary>Every slot starts with the same letter: "Herman's Hermits".</summary>
	public sealed class AlliterateConstraint : Constraint {
		public string[] Slots;
		public override IReadOnlyList<string> Violations(FillState s) {
			char? first = null;
			var bad = new List<string>();
			foreach (var sr in Slots) {
				if (!s.Lemma.TryGetValue(sr, out var w) || string.IsNullOrEmpty(w)) continue;
				char c = char.ToUpperInvariant(w[0]);
				if (first == null) first = c; else if (c != first) bad.Add(sr);
			}
			return bad;
		}
	}

	public sealed class SameConstraint : Constraint {          // reduplication (Bubblegum, DooWop)
		public string[] Slots;
		public override IReadOnlyList<string> Violations(FillState s) {
			string first = null;
			var bad = new List<string>();
			foreach (var sr in Slots) {
				if (!s.Lemma.TryGetValue(sr, out var w) || w == null) continue;
				if (first == null) first = w;
				else if (!string.Equals(first, w, StringComparison.OrdinalIgnoreCase)) bad.Add(sr);
			}
			return bad;
		}
		// reduplication: copy the anchor slot (lemma + surface + moods) onto the rest
		public override bool TryRepair(FillState s) {
			if (Slots.Length == 0 || !s.Lemma.TryGetValue(Slots[0], out var anchorLemma)) return false;
			s.Surface.TryGetValue(Slots[0], out var anchorSurface);
			s.Moods.TryGetValue(Slots[0], out var anchorMoods);
			s.Register.TryGetValue(Slots[0], out var anchorReg);
			for (int i = 1; i < Slots.Length; i++) {
				s.Lemma[Slots[i]] = anchorLemma; s.Surface[Slots[i]] = anchorSurface;
				s.Moods[Slots[i]] = anchorMoods; s.Register[Slots[i]] = anchorReg;
			}
			return true;
		}
	}

	public sealed class MoodConstraint : Constraint {
		public string[] Target;         // null => internal coherence; else directed
		public double? Threshold;       // null => genre threshold
		public MoodGraph Graph;
		public override IReadOnlyList<string> Violations(FillState s) {
			double thr = Threshold ?? s.MoodThreshold;
			var slots = s.OrderedRefs.Select(r => (IReadOnlyCollection<string>)(s.Moods.TryGetValue(r, out var m) ? m : null)).ToList();
			double score = Target == null ? Graph.MatchInternal(slots, thr) : Graph.MatchDirected(slots, Target, thr);
			if (score >= 0) return Array.Empty<string>();
			// blame the last-drawn non-wildcard slot (cheapest reroll)
			for (int i = s.OrderedRefs.Count - 1; i >= 0; i--) {
				var r = s.OrderedRefs[i];
				if (s.Moods.TryGetValue(r, out var m) && m != null && m.Count > 0) return new[] { r };
			}
			return s.OrderedRefs.Count > 0 ? new[] { s.OrderedRefs[^1] } : Array.Empty<string>();
		}
	}

	public sealed class RegisterConstraint : Constraint {
		public int Min = -1, Max = 6;
		public override IReadOnlyList<string> Violations(FillState s) {
			var bad = new List<string>();
			foreach (var r in s.OrderedRefs)
				if (s.Register.TryGetValue(r, out var reg) && reg >= 0 && (reg < Min || reg > Max)) bad.Add(r);
			return bad;
		}
	}

	// mutable state during one fill attempt
	public sealed class FillState {
		public readonly Dictionary<string, string> Lemma = new(StringComparer.OrdinalIgnoreCase);   // pre-inflection
		public readonly Dictionary<string, string> Surface = new(StringComparer.OrdinalIgnoreCase);  // post-inflection
		public readonly Dictionary<string, HashSet<string>> Moods = new(StringComparer.OrdinalIgnoreCase);
		public readonly Dictionary<string, int> Register = new(StringComparer.OrdinalIgnoreCase);
		/// <summary>The lexicon entry each drawn slot came from (absent for bound / lineup / coined slots).</summary>
		public readonly Dictionary<string, WordEntry> Entries = new(StringComparer.OrdinalIgnoreCase);
		public List<string> OrderedRefs = new();
		public double MoodThreshold;
		internal readonly HashSet<string> Locked = new(StringComparer.OrdinalIgnoreCase);
		internal readonly List<(WordEntry e, double w)> Candidates = new();

		internal void Reset(double threshold) {
			Lemma.Clear(); Surface.Clear(); Moods.Clear(); Register.Clear(); Entries.Clear();
			OrderedRefs.Clear(); Locked.Clear(); Candidates.Clear();
			MoodThreshold = threshold;
		}
	}

	public sealed class ConstraintTemplate {
		public string Id;
		public string Type;                 // band | solo | song | album
		public string Pattern;              // literal text + %pos#k:inflect% slots
		public double Weight = 1.0;
		/// <summary>How common the pattern is by year: its own curve and those of the includes that brought it in.</summary>
		public YearCurve[] Years = Array.Empty<YearCurve>();
		public double WeightIn(int year) {
			double w = Weight <= 0 ? 1 : Weight;
			foreach (var c in Years) w *= c.At(year);
			return w;
		}
		public int MinWords = 1, MaxWords = 12;
		public string[] Requires;           // genre must have these pos pools non-empty after filter
		public string[] Forbids;
		public int GateMinYear = 0, GateMaxYear = 9999;
		public Locale? GateOrthography;
		/// <summary>A fact the wording claims ("Meet ..." needs "debut"); see <see cref="NamingContext.Facts"/>.</summary>
		public string Needs;
		public string GateVoiceDim; public double GateVoiceMin = double.NegativeInfinity;
		public Dictionary<string, SlotSpec> Slots = new(StringComparer.OrdinalIgnoreCase);
		public List<Constraint> Constraints = new();
		public List<string> Transforms = new();
		public FailMode OnFail = FailMode.Reroll;
		/// <summary>What this template's wording claims about the act's lineup (size, sex, kinship,
		/// a backing band). Inferred at Compile from the literal text and the person slots; an explicit
		/// "cast" object in templates.json merges on top. Checked only when ctx carries a Lineup.</summary>
		public CastClaim Cast = new();
		public CastClaim ExplicitCast;

		private List<(string lit, string slotRef)> _parsed; // literal-before-slot pairs

		/// <summary>Parse the pattern into literal/slot segments and infer default SlotSpecs.</summary>
		public void Compile() {
			_parsed = new();
			int i = 0; var lit = new StringBuilder();
			while (i < Pattern.Length) {
				if (Pattern[i] == '%') {
					int end = Pattern.IndexOf('%', i + 1);
					if (end < 0) { lit.Append(Pattern[i]); i++; continue; }
					string body = Pattern.Substring(i + 1, end - i - 1);
					string slotRef = NormalizeRef(body, out var pos, out var infl);
					if (!Slots.TryGetValue(slotRef, out var spec)) { spec = new SlotSpec { Pos = pos }; Slots[slotRef] = spec; }
					if (spec.Pos == null) spec.Pos = pos;
					if (!spec.Inflect.HasValue && infl.HasValue) spec.Inflect = infl;
					_parsed.Add((lit.ToString(), slotRef));
					lit.Clear();
					i = end + 1;
				} else { lit.Append(Pattern[i]); i++; }
			}
			if (lit.Length > 0) _parsed.Add((lit.ToString(), null));
			InferCast();
		}

		private void InferCast() {
			bool isAct = Type == "band" || Type == "solo";
			var c = new CastClaim();
			if (isAct) {
				c.Merge(CastClaim.FromLiteral(string.Concat(_parsed.Select(p => p.lit)), Type == "band"));
				// "%firstName#2%" names a second member, so the act needs at least two.
				int persons = 0;
				foreach (var kv in Slots)
					if (TemplateEngine.IsPersonPos(kv.Value.Pos)) persons = Math.Max(persons, TemplateEngine.SlotIndex(kv.Key));
				c.MinSize = Math.Max(c.MinSize, persons);
				if (Type == "band" && persons >= 2 && CastClaim.IsPersonsOnly(string.Concat(_parsed.Select(p => p.lit))))
					c.MaxSize = Math.Min(c.MaxSize, persons);
			}
			c.Merge(ExplicitCast);
			Cast = c;
		}

		public bool PersonBound => Slots.Values.Any(s => TemplateEngine.IsPersonPos(s.Pos));

		// "%verb#1:ger%" -> ref "verb#1", pos "verb", inflect ger
		private static string NormalizeRef(string body, out string pos, out InflForm? infl) {
			infl = null;
			int colon = body.IndexOf(':');
			string head = colon < 0 ? body : body.Substring(0, colon);
			string inflStr = colon < 0 ? null : body.Substring(colon + 1);
			int hash = head.IndexOf('#');
			pos = hash < 0 ? head : head.Substring(0, hash);
			string slotRef = hash < 0 ? head + "#1" : head;      // bare %noun% == %noun#1%
			if (inflStr != null) { var tmp = new Inflection(); if (tmp.TryParseForm(inflStr, out var f)) infl = f; }
			return slotRef;
		}

		/// <summary>The same template at a different weight (a shared set included into a genre set).
		/// Shares the compiled segments; the id is unchanged, so the satisfiability cache is shared too.</summary>
		public ConstraintTemplate Scaled(double scale, YearCurve years = null) {
			var c = (ConstraintTemplate)MemberwiseClone();
			c.Weight = Weight * scale;
			if (years != null) c.Years = Years.Append(years).ToArray();
			return c;
		}

		public IReadOnlyList<(string lit, string slotRef)> Segments => _parsed;
		public bool Compiled => _parsed != null;
	}

	/// <summary>Parses templates.json into constraint-template sets keyed by grammar-style symbol.</summary>
	public static class ConstraintTemplateLoader {
		public static Dictionary<string, List<ConstraintTemplate>> Parse(string json) {
			var result = new Dictionary<string, List<ConstraintTemplate>>(StringComparer.Ordinal);
			if (string.IsNullOrWhiteSpace(json)) return result;
			using var doc = System.Text.Json.JsonDocument.Parse(json, new System.Text.Json.JsonDocumentOptions {
				CommentHandling = System.Text.Json.JsonCommentHandling.Skip, AllowTrailingCommas = true });
			// { "include": "songTitle._loveClauses", "scale": 0.8 } splices a shared set into this one, each
			// template's weight multiplied by scale (one level deep; shared sets are named "kind._name").
			var includes = new Dictionary<string, List<(int at, string from, double scale, YearCurve years)>>(StringComparer.Ordinal);
			foreach (var sym in doc.RootElement.EnumerateObject()) {
				if (sym.Value.ValueKind != System.Text.Json.JsonValueKind.Array) continue;
				var list = new List<ConstraintTemplate>();
				foreach (var t in sym.Value.EnumerateArray()) {
					if (t.TryGetProperty("include", out var inc)) {
						if (!includes.TryGetValue(sym.Name, out var l)) includes[sym.Name] = l = new();
						l.Add((list.Count, inc.GetString(), Dbl(t, "scale", 1.0), Curve(t)));
						continue;
					}
					list.Add(ParseOne(t));
				}
				result[sym.Name] = list;
			}
			// Resolved depth-first, so a set may include a set that itself includes others
			// ("songTitle.rnB" splices soul and blues, which splice the shared clause sets) whatever the file order.
			var done = new HashSet<string>(StringComparer.Ordinal);
			void Resolve(string name, HashSet<string> stack) {
				if (done.Contains(name) || !includes.TryGetValue(name, out var incs)) return;
				if (!stack.Add(name)) return;   // a cycle: leave the inner reference unspliced
				var list = result[name];
				// splice from the back so earlier insertion points stay valid
				foreach (var (at, from, scale, years) in incs.OrderByDescending(x => x.at)) {
					Resolve(from, stack);
					if (!result.TryGetValue(from, out var shared)) continue;
					list.InsertRange(at, shared.Select(t => t.Scaled(scale, years)));
				}
				stack.Remove(name);
				done.Add(name);
			}
			foreach (var name in includes.Keys.ToList()) Resolve(name, new HashSet<string>(StringComparer.Ordinal));
			return result;
		}

		private static ConstraintTemplate ParseOne(System.Text.Json.JsonElement t) {
			var ct = new ConstraintTemplate {
				Id = Str(t, "id"), Type = Str(t, "type"), Pattern = Str(t, "pattern"),
				Weight = Dbl(t, "weight", 1.0),
			};
			ct.Needs = Str(t, "needs");
			if (Curve(t) is { } curve) ct.Years = new[] { curve };
			if (t.TryGetProperty("words", out var w) && w.GetArrayLength() == 2) { ct.MinWords = w[0].GetInt32(); ct.MaxWords = w[1].GetInt32(); }
			if (t.TryGetProperty("requires", out var rq)) ct.Requires = rq.EnumerateArray().Select(x => x.GetString()).ToArray();
			if (t.TryGetProperty("forbids", out var fb)) ct.Forbids = fb.EnumerateArray().Select(x => x.GetString()).ToArray();
			if (t.TryGetProperty("gate", out var gate)) {
				ct.GateMinYear = (int)Dbl(gate, "minYear", 0); ct.GateMaxYear = (int)Dbl(gate, "maxYear", 9999);
				if (gate.TryGetProperty("orthography", out var or) && Enum.TryParse<Locale>(or.GetString(), true, out var loc)) ct.GateOrthography = loc;
				if (gate.TryGetProperty("voiceDim", out var vd)) { ct.GateVoiceDim = vd.GetString(); ct.GateVoiceMin = Dbl(gate, "voiceMin", double.NegativeInfinity); }
			}
			if (t.TryGetProperty("slots", out var slots))
				foreach (var s in slots.EnumerateObject()) {
					var spec = new SlotSpec { Pos = Str(s.Value, "pos") };
					if (s.Value.TryGetProperty("filter", out var f)) {
						spec.RawFilter = f.GetString();
						spec.Dynamic = spec.RawFilter != null && spec.RawFilter.IndexOf('$') >= 0;
						spec.Filter = DomainFilter.Parse(spec.RawFilter);   // static form; dynamic re-resolves per draw
					}
					if (s.Value.TryGetProperty("inflect", out var infl)) { var tmp = new Inflection(); if (tmp.TryParseForm(infl.GetString(), out var form)) spec.Inflect = form; }
					spec.Optional = Bool(s.Value, "optional"); spec.Markov = Bool(s.Value, "markov");
					spec.Groom = Str(s.Value, "groom");
					if (s.Value.TryGetProperty("transforms", out var tr)) spec.Transforms = tr.EnumerateArray().Select(x => x.GetString()).ToList();
					ct.Slots[s.Name] = spec;
				}
			if (t.TryGetProperty("constraints", out var cs))
				foreach (var c in cs.EnumerateArray()) { var parsed = ParseConstraint(c); if (parsed != null) ct.Constraints.Add(parsed); }
			if (t.TryGetProperty("transform", out var xf)) ct.Transforms = xf.EnumerateArray().Select(x => x.GetString()).ToList();
			if (t.TryGetProperty("cast", out var cast)) {
				var cc = new CastClaim();
				if (cast.TryGetProperty("size", out var sz) && sz.ValueKind == System.Text.Json.JsonValueKind.Array && sz.GetArrayLength() == 2) {
					cc.MinSize = sz[0].GetInt32(); cc.MaxSize = sz[1].GetInt32();
				}
				cc.Family = Bool(cast, "family");
				cc.AllGender = Str(cast, "gender");
				cc.LeaderGender = Str(cast, "leader");
				ct.ExplicitCast = cc;
			}
			ct.Compile();
			return ct;
		}

		private static Constraint ParseConstraint(System.Text.Json.JsonElement c) {
			string type = Str(c, "type");
			string[] cslots = c.TryGetProperty("slots", out var sl) ? sl.EnumerateArray().Select(x => x.GetString()).ToArray() : Array.Empty<string>();
			Constraint made = type?.ToLowerInvariant() switch {
				"distinct" => new DistinctConstraint { Slots = cslots, Stem = Bool(c, "stem") },
				"same" => new SameConstraint { Slots = cslots },
				"alliterate" => new AlliterateConstraint { Slots = cslots },
				"moodinternal" => new MoodConstraint { Threshold = c.TryGetProperty("threshold", out var th) ? th.GetDouble() : (double?)null },
				"mooddirected" => new MoodConstraint { Target = c.GetProperty("target").EnumerateArray().Select(x => x.GetString()).ToArray(),
													   Threshold = c.TryGetProperty("threshold", out var th2) ? th2.GetDouble() : (double?)null },
				"registermin" => new RegisterConstraint { Min = (int)Dbl(c, "value", -1) },
				"registermax" => new RegisterConstraint { Max = (int)Dbl(c, "value", 6) },
				_ => null,
			};
			if (made != null) {
				if (c.TryGetProperty("onFail", out var of) && Enum.TryParse<FailMode>(of.GetString(), true, out var fm)) made.OnFail = fm;
				made.RerollBudget = (int)Dbl(c, "budget", 3);
			}
			return made;
		}

		private static YearCurve Curve(System.Text.Json.JsonElement e) => e.TryGetProperty("years", out var v)
			? new YearCurve(v.EnumerateObject().Select(p => new KeyValuePair<string, double>(p.Name, p.Value.GetDouble()))) : null;
		private static string Str(System.Text.Json.JsonElement e, string k) => e.TryGetProperty(k, out var v) ? v.GetString() : null;
		private static double Dbl(System.Text.Json.JsonElement e, string k, double d) => e.TryGetProperty(k, out var v) && v.TryGetDouble(out var x) ? x : d;
		private static bool Bool(System.Text.Json.JsonElement e, string k) => e.TryGetProperty(k, out var v) && v.ValueKind == System.Text.Json.JsonValueKind.True;
	}

	public sealed class TemplateEngine {
		private readonly Lexicon _lex;
		private readonly TagOntology _ont;
		private readonly MoodGraph _mood;
		private readonly Inflection _infl;
		private readonly IWordCoiner _coiner;
		private readonly Diminutives _dim;
		private readonly PoolCache _pools = new();   // Layer 7 L1: memoized prefix-sum pools
		private readonly Dictionary<(string Pos, string Filter, Locale Locale), WordEntry[]> _matchingPools = new();
		private readonly Dictionary<(IReadOnlyList<WordEntry>, GenreProfile, int Year, int Moods),
			((WordEntry e, double w)[] Words, double Total)> _weightedPools = new();
		private int _cachedWeights;
		internal bool CacheFilterPools = true; // Paired replay seam for the standalone Core checks.
		// SatisfiableFor(t, genre) is a pure function of the template + genre (no ctx/rng dependence),
		// but FillConstraint re-runs it for every candidate template on every single Generate() call --
		// with 14-24 templates per genre's songTitle set and ~4,800 launch-catalog title draws, that
		// re-scan was the dominant cost of world generation (measured ~60s of a ~100s launch). Memoize it.
		private readonly Dictionary<(ConstraintTemplate, GenreProfile, int), bool> _satisfiableCache = new();

		public TemplateEngine(Lexicon lex, TagOntology ont, MoodGraph mood, Inflection infl, IWordCoiner coiner = null, Diminutives dim = null) {
			_lex = lex; _ont = ont; _mood = mood; _infl = infl; _coiner = coiner; _dim = dim;
		}

		/// <summary>Adapter-bound pseudo-pos: the value is injected by the caller via ctx.Slots rather
		/// than drawn from the lexicon (doc C — album self-title and lead-single framing). titleTrack
		/// (naming-genre-templates directive, jazz) is more historically apt than leadSingle for genres
		/// where the LP wasn't built around a commercially designated hit.</summary>
		private static bool IsBoundPos(string pos) =>
			string.Equals(pos, "selfTitle", StringComparison.OrdinalIgnoreCase) ||
			string.Equals(pos, "leadSingle", StringComparison.OrdinalIgnoreCase) ||
			string.Equals(pos, "titleTrack", StringComparison.OrdinalIgnoreCase) ||
			string.Equals(pos, "shortYear", StringComparison.OrdinalIgnoreCase) ||   // "'65"
			IsLineupPos(pos);

		/// <summary>Slots that name a member of the act. With a Lineup they bind to the real person.</summary>
		internal static bool IsPersonPos(string pos) =>
			string.Equals(pos, "firstName", StringComparison.OrdinalIgnoreCase) ||
			string.Equals(pos, "lastName", StringComparison.OrdinalIgnoreCase);

		/// <summary>Pseudo-pos computed from the lineup: %ensemble% = Duo/Trio/Quartet..., %countWord% =
		/// Two/Three/Four... Without a lineup (the tuner) they draw a plausible size.</summary>
		private static bool IsLineupPos(string pos) =>
			string.Equals(pos, "ensemble", StringComparison.OrdinalIgnoreCase) ||
			string.Equals(pos, "countWord", StringComparison.OrdinalIgnoreCase) ||
			string.Equals(pos, "leaderPun", StringComparison.OrdinalIgnoreCase);

		/// <summary>"firstName#2" -> 2; a bare ref is #1.</summary>
		internal static int SlotIndex(string slotRef) {
			int h = slotRef.IndexOf('#');
			return h >= 0 && int.TryParse(slotRef.Substring(h + 1), out var n) && n > 0 ? n : 1;
		}

		/// <summary>Bind a lineup-dependent slot. Returns null when the slot is not lineup-bound here
		/// (draw normally), "" when it is bound but cannot be satisfied (template must fail).</summary>
		private string BindFromLineup(SlotSpec spec, string slotRef, NamingContext ctx) {
			var l = ctx.Lineup;
			if (string.Equals(spec.Pos, "leaderPun", StringComparison.OrdinalIgnoreCase)) return l?.Leader == null ? "" : BandPun.Of(l.Leader, ctx.Rng);
			if (IsLineupPos(spec.Pos)) {
				int size = l?.Size ?? ctx.Rng.Range(3, 5);
				string w = string.Equals(spec.Pos, "ensemble", StringComparison.OrdinalIgnoreCase)
					? Lineup.EnsembleWord(size) : Lineup.CountWord(size);
				return w ?? "";
			}
			if (l == null) return null;
			if (IsPersonPos(spec.Pos)) {
				var p = l.At(SlotIndex(slotRef) - 1);
				if (p == null) return "";
				string w = string.Equals(spec.Pos, "firstName", StringComparison.OrdinalIgnoreCase) ? p.First : p.Last;
				if (string.IsNullOrWhiteSpace(w)) return "";
				if (spec.Groom != null && _dim != null && string.Equals(spec.Pos, "firstName", StringComparison.OrdinalIgnoreCase))
					w = _dim.Groom(w, spec.Groom, ctx.Rng);
				return w;
			}
			// "The Five Satins": a vocal-group head count is the lineup's head count.
			if (string.Equals(spec.Pos, "number", StringComparison.OrdinalIgnoreCase) && spec.RawFilter != null
				&& (spec.RawFilter.IndexOf("vocalGroup", StringComparison.OrdinalIgnoreCase) >= 0
					|| spec.RawFilter.IndexOf("smallGroup", StringComparison.OrdinalIgnoreCase) >= 0))
				return l.Size >= 2 ? Lineup.CountWord(l.Size) ?? "" : "";
			// "The Hart Brothers / Sisters / Family / Singers": the kin word must be true of the lineup.
			if (string.Equals(spec.Pos, "kinGroup", StringComparison.OrdinalIgnoreCase)) {
				if (l.Size < 2) return "";
				var ok = new List<string>();
				if (!l.Instrumental) ok.Add("Singers");
				if (l.Family) {
					ok.Add("Family");
					if (l.AllMale) ok.Add("Brothers");
					if (l.AllFemale) ok.Add("Sisters");
				}
				return ok.Count == 0 ? "" : ok[ctx.Rng.Next(ok.Count)];
			}
			return null;
		}

		/// <summary>Resolve $-tokens in a dynamic slot filter against the context's demographic tag-sets:
		/// $name -> ctx.TagSets["name"] (gender+ethnicity, AND-joined), $surname -> ["surname"],
		/// $gender -> the first "name" tag (male/female). Unknown token -> empty (no constraint).</summary>
		private static string ResolveDynamicFilter(string raw, NamingContext ctx) {
			string Join(string key, bool firstOnly) =>
				ctx?.TagSets != null && ctx.TagSets.TryGetValue(key, out var l) && l.Count > 0
					? (firstOnly ? l[0] : string.Join(",", l)) : "";
			return raw.Replace("$name", Join("name", false))
					  .Replace("$surname", Join("surname", false))
					  .Replace("$gender", Join("name", true));
		}

		/// <summary>Evict derived pools — call at a sim year-tick after the lexicon changes (doc 7 §12).</summary>
		public void ClearCaches() {
			_pools.Clear(); _satisfiableCache.Clear(); _matchingPools.Clear();
			_weightedPools.Clear(); _cachedWeights = 0;
			_templatePools.Clear(); _spareFill = null;
		}

		private FillState _spareFill;
		private readonly Dictionary<(List<ConstraintTemplate>, GenreProfile, int), (int, double)[]> _templatePools = new();

		// Song titles usually have neither cast nor fact gates. Their eligible
		// templates and weights are identical for every draw of this style and year.
		internal int PreparePool(List<ConstraintTemplate> all, NamingContext ctx, GenreProfile genre,
				Span<(int Index, double Weight)> pool) {
			bool cacheable = ctx.Lineup == null && ctx.Facts == null;
			var key = (all, genre, ctx.Year);
			if (cacheable && _templatePools.TryGetValue(key, out var cached)) {
				cached.AsSpan().CopyTo(pool);
				return cached.Length;
			}
			int count = 0;
			bool family = ctx.Lineup?.Family == true;
			for (int i = 0; i < all.Count; i++) {
				var t = all[i];
				double weight = t.WeightIn(ctx.Year);
				if (weight > 0 && GatePasses(t, ctx, genre) && SatisfiableFor(t, genre))
					pool[count++] = (i, family && t.Cast.Family ? weight * 6.0 : weight);
			}
			if (cacheable) _templatePools[key] = pool[..count].ToArray();
			return count;
		}

		private IReadOnlyList<WordEntry> MatchingPool(string pos, IReadOnlyList<WordEntry> pool, DomainFilter filter, Locale locale) {
			var key = (pos, filter.Signature, locale);
			if (_matchingPools.TryGetValue(key, out var matching)) return matching;
			// Context-resolved demographic filters share only their resolved signature.
			// Bound this independently of the number of artists and generated titles.
			if (_matchingPools.Count >= 4096) _matchingPools.Clear();
			matching = pool.Where(e => Matches(e, filter, locale)).ToArray();
			_matchingPools.Add(key, matching);
			return matching;
		}

		private bool Matches(WordEntry entry, DomainFilter filter, Locale locale) =>
			(filter.IsEmpty || filter.Matches(entry, _ont)) && TagOntology.LocaleEligible(entry.LocaleClass, locale);

		/// <summary>Fill a template against a genre profile. Returns null if it cannot satisfy its
		/// constraints within budget (caller falls back to a simpler template).</summary>
		public string Fill(ConstraintTemplate t, NamingContext ctx, GenreProfile genre, int maxAttempts = 6) {
			if (!t.Compiled) t.Compile();
			// A nested draw must never see its caller's partially assembled title.
			var st = _spareFill ?? new FillState();
			_spareFill = null;
			try { return FillCore(t, ctx, genre, maxAttempts, st); }
			finally { _spareFill = st; }
		}

		private string FillCore(ConstraintTemplate t, NamingContext ctx, GenreProfile genre, int maxAttempts, FillState st) {
			for (int attempt = 0; attempt < maxAttempts; attempt++) {
				st.Reset(genre.MoodThreshold);
				bool ok = true;
				// left-to-right, biasing each draw by moods locked so far
				var locked = st.Locked;
				bool select = UsesSelection(t);
				var segs = t.Segments;
				for (int si = 0; si < segs.Count; si++) {
					string slotRef = segs[si].slotRef;
					if (slotRef == null) continue;
					if (!DrawSlot(t, slotRef, ctx, genre, locked, st)) { ok = false; break; }
					// Grammatical selection: redraw a word that does not fit the text around its slot.
					if (select && !SlotFits(t, si, st)) {
						bool fixedIt = false;
						for (int r = 0; r < SelectionRedraws && !fixedIt; r++) {
							if (!DrawSlot(t, slotRef, ctx, genre, locked, st)) break;
							fixedIt = SlotFits(t, si, st);
						}
						if (!fixedIt) { ok = false; break; }
					}
					if (st.Moods.TryGetValue(slotRef, out var m) && m != null) foreach (var x in m) locked.Add(x);
					if (!st.OrderedRefs.Contains(slotRef)) st.OrderedRefs.Add(slotRef);
				}
				if (!ok) continue;
				if (!EnforceConstraints(t, ctx, genre, st)) continue;
				if (select && !AllSlotsFit(t, st)) continue;     // a constraint reroll can break a fit
				string assembled = Assemble(t, st);
				assembled = PostProcessor.Run(assembled, genre, ctx, st, t.Type, punctuate: !t.Slots.Values.Any(s => IsBoundPos(s.Pos)));
				int wc = assembled.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length;
				if (wc < t.MinWords || wc > t.MaxWords) continue;
				return assembled;
			}
			return null;
		}

		/// <summary>Redraws allowed for a word that fails grammatical selection before the attempt fails.</summary>
		public const int SelectionRedraws = 8;

		/// <summary>Grammatical selection applies to song and album titles (act names have their own checks).</summary>
		private static bool UsesSelection(ConstraintTemplate t) => TitleSelection.Enabled && (t.Type == "song" || t.Type == "album");

		/// <summary>Does the word in segment <paramref name="si"/> fit its literal neighbours?</summary>
		private static bool SlotFits(ConstraintTemplate t, int si, FillState st) {
			var segs = t.Segments;
			string slotRef = segs[si].slotRef;
			if (!st.Entries.TryGetValue(slotRef, out var e) || e == null) return true;
			var left = new StringBuilder();
			for (int k = 0; k <= si; k++) {
				left.Append(segs[k].lit);
				if (k < si && segs[k].slotRef != null && st.Surface.TryGetValue(segs[k].slotRef, out var s)) left.Append(s);
			}
			// right context: following literal text, plus any later slot already drawn (the final check
			// sees the whole title, so "Honor Beside the Barn" is caught once the connector is in)
			var rightSb = new StringBuilder();
			for (int k = si + 1; k < segs.Count; k++) {
				rightSb.Append(segs[k].lit);
				if (segs[k].slotRef == null) continue;
				if (!st.Surface.TryGetValue(segs[k].slotRef, out var s2) || !st.OrderedRefs.Contains(segs[k].slotRef)) break;
				rightSb.Append(s2);
			}
			string right = rightSb.ToString();
			var spec = t.Slots[slotRef];
			bool pluralized = spec.Inflect == InflForm.Plural && st.Surface.TryGetValue(slotRef, out var sf)
							  && !string.Equals(sf, st.Lemma[slotRef], StringComparison.OrdinalIgnoreCase);
			return TitleSelection.Admits(spec.Pos, e, left.ToString(), right, pluralized);
		}

		private static bool AllSlotsFit(ConstraintTemplate t, FillState st) {
			for (int si = 0; si < t.Segments.Count; si++)
				if (t.Segments[si].slotRef != null && !SlotFits(t, si, st)) return false;
			return true;
		}

		private bool DrawSlot(ConstraintTemplate t, string slotRef, NamingContext ctx, GenreProfile genre,
							  HashSet<string> locked, FillState st) {
			var spec = t.Slots[slotRef];
			st.Entries.Remove(slotRef);
			if (spec.Optional && ctx.Rng.Chance(0.5)) { st.Lemma[slotRef] = null; st.Surface[slotRef] = ""; return true; }

			if (spec.Markov && _coiner != null) {
				string coined = _coiner.Coin(spec.Pos, null, ctx);
				if (coined != null) { st.Lemma[slotRef] = coined; st.Surface[slotRef] = coined; st.Moods[slotRef] = null; st.Register[slotRef] = -1; return true; }
			}

			// Lineup-bound slots: a person slot is a real member, a head count is the real head count.
			// Ethnicity/gender tags on a bound person slot are ignored -- the member is who they are;
			// sex claims are carried by the template's wording and checked by the cast gate instead.
			string fromLineup = BindFromLineup(spec, slotRef, ctx);
			if (fromLineup != null) {
				if (fromLineup.Length == 0) return false;
				st.Lemma[slotRef] = fromLineup; st.Moods[slotRef] = null; st.Register[slotRef] = -1;
				st.Surface[slotRef] = spec.Inflect.HasValue ? _infl.InflectContextual(fromLineup, spec.Inflect.Value, genre.Orthography, new List<string>()) : fromLineup;
				return true;
			}

			// Adapter-bound slots (doc C): %selfTitle% (the act's own name) and %leadSingle% (the album's
			// designated hit track) aren't drawn from a word pool — the adapter injects them via ctx.Slots.
			// If the value is absent (e.g. an instrumental LP with no single), the draw fails so the
			// template is dropped and a non-bound template takes over — graceful, like a satisfiability miss.
			if (IsBoundPos(spec.Pos)) {
				string bound = ctx.Slots != null && ctx.Slots.TryGetValue(spec.Pos, out var bv) ? bv : null;
				if (string.IsNullOrWhiteSpace(bound)) { if (spec.Optional) { st.Surface[slotRef] = ""; return true; } return false; }
				st.Lemma[slotRef] = bound; st.Surface[slotRef] = bound; st.Moods[slotRef] = null; st.Register[slotRef] = -1;
				return true;
			}

			var pool = _lex.Pool(spec.Pos);
			if (pool.Count == 0) { if (spec.Optional) { st.Surface[slotRef] = ""; return true; } return false; }

			// Resolve demographic filters before any membership lookup.
			DomainFilter filt = spec.Dynamic ? DomainFilter.Parse(ResolveDynamicFilter(spec.RawFilter, ctx)) : spec.Filter;

			// FAST PATH (Layer 7): with no locked moods and a static filter, mood bias is uniform (1.0),
			// so the pool is a pure function of (pos, filter, epoch, orthography, genre) — memoize it.
			WordEntry pick = null;
			if (locked.Count == 0 && !spec.Dynamic) {
				string key = spec.Pos + "|" + filt.Signature + "|" + ctx.Year + "|" + (int)genre.Orthography + "|" + genre.Id;
				var fp = _pools.GetOrBuild(key, () => BuildPool(spec.Pos, pool, filt, genre, ctx.Year));
				if (fp.Count > 0) pick = fp.Pick(ctx.Rng.NextDouble());
			}

			pick ??= DrawWeighted(spec.Pos, pool, filt, ctx, genre, locked, st.Candidates);
			if (pick == null) { if (spec.Optional) { st.Surface[slotRef] = ""; return true; } return false; }

			// First-name grooming (doc B §4): Robert -> Bobby (teen), Bob -> Robert (formal). Replaces the
			// drawn word before inflection; the moods/register of the source name carry over.
			string word = pick.Word;
			if (spec.Groom != null && _dim != null) word = _dim.Groom(word, spec.Groom, ctx.Rng);

			st.Lemma[slotRef] = word;
			st.Moods[slotRef] = pick.Moods;
			st.Register[slotRef] = pick.Register;
			st.Entries[slotRef] = pick;
			// inflection (contextual for dual-form pasts by genre+mood tags). A word that is already plural,
			// carries its own article, or is a mass/proper/exclamation word is never pluralized
			// ("Blue Jeanses", "Marmalades", "The Bayous").
			string surface = word;
			bool noPlural = TitleSelection.Enabled && spec.Inflect == InflForm.Plural &&
				(pick.HasTag("gPlural") || pick.HasTag("gArticle") || pick.HasTag("gMass") || pick.HasTag("gAbstract") || pick.HasTag("gProper") || pick.HasTag("gExclaim") || pick.HasTag("gGerund"));
			if (spec.Inflect.HasValue && !noPlural) {
				var moodCtx = new List<string>(); if (pick.Moods != null) moodCtx.AddRange(pick.Moods);
				if (genre.Orthography == Locale.US) moodCtx.Add("us"); else if (genre.Orthography == Locale.UK) moodCtx.Add("uk");
				surface = _infl.InflectContextual(word, spec.Inflect.Value, genre.Orthography, moodCtx);
			}
			st.Surface[slotRef] = surface;
			return true;
		}

		// BiasMultiplier takes the maximum edge to any locked mood. Its value depends on the set,
		// including the distinction between an empty set and a set of unknown (zero-edge) moods.
		private WordEntry DrawWeighted(string pos, IReadOnlyList<WordEntry> pool, DomainFilter filter, NamingContext ctx,
				GenreProfile genre, HashSet<string> locked, List<(WordEntry e, double w)> candidates) {
			int mask = 0;
			if (CacheFilterPools) {
				pool = MatchingPool(pos, pool, filter, genre.Orthography);
				foreach (var mood in locked) mask |= 1 << (_mood.IndexOf(mood) + 1);
			}
			var key = (pool, genre, ctx.Year, mask);
			if (CacheFilterPools && _weightedPools.TryGetValue(key, out var cached))
				return PickWeighted(cached.Words, cached.Total, ctx);

			double total = 0;
			candidates.Clear();
			foreach (var e in pool) {
				if (!CacheFilterPools && !Matches(e, filter, genre.Orthography)) continue;
				double aff = genre.AffinityFor(e);
				if (aff <= 0) continue;
				double bias = _mood.BiasMultiplier(e.Moods, locked, genre.Voice.MoodStrictness);
				if (bias <= 0) continue;
				double era = (e.EraClass != null && !TagOntology.EraEligible(e.EraClass, ctx.Year)) ? 0.12 : 1.0;
				double w = (e.Weight <= 0 ? 1 : e.Weight) * aff * bias * era * (e.Years?.At(ctx.Year) ?? 1.0);
				if (w <= 0) continue;
				candidates.Add((e, w)); total += w;
			}
			// Relax only mood bias. The domain, demographic and locale filters are hard requirements.
			if (candidates.Count == 0) {
				foreach (var e in pool) {
					if (!CacheFilterPools && !Matches(e, filter, genre.Orthography)) continue;
					double aff = genre.AffinityFor(e);
					if (aff > 0) { candidates.Add((e, aff)); total += aff; }
				}
			}
			if (CacheFilterPools) {
				// Bound both the number of keys (including misses) and the retained word arrays.
				if (_weightedPools.Count >= 8192 || _cachedWeights + candidates.Count > 262144) {
					_weightedPools.Clear(); _cachedWeights = 0;
				}
				_weightedPools.Add(key, (candidates.ToArray(), total));
				_cachedWeights += candidates.Count;
			}
			return PickWeighted(candidates, total, ctx);
		}

		// Keep the original subtraction order. Comparing against prefix sums can round differently.
		private static WordEntry PickWeighted(IReadOnlyList<(WordEntry e, double w)> words, double total, NamingContext ctx) {
			if (words.Count == 0) return null;
			double roll = ctx.Rng.NextDouble() * total;
			for (int i = 0; i < words.Count; i++) {
				var (entry, weight) = words[i];
				roll -= weight;
				if (roll <= 0) return entry;
			}
			return words[^1].e;
		}

		// Score a pool with filter + genre affinity + era (no mood bias — valid only when nothing is
		// locked). Feeds the prefix-sum FilteredPool cache.
		private FilteredPool BuildPool(string pos, IReadOnlyList<WordEntry> pool, DomainFilter filter, GenreProfile genre, int year) {
			if (CacheFilterPools) pool = MatchingPool(pos, pool, filter, genre.Orthography);
			var scored = new List<(WordEntry, double)>();
			foreach (var e in pool) {
				if (!CacheFilterPools && !Matches(e, filter, genre.Orthography)) continue;
				double aff = genre.AffinityFor(e);
				if (aff <= 0) continue;
				double era = (e.EraClass != null && !TagOntology.EraEligible(e.EraClass, year)) ? 0.12 : 1.0;
				double byYear = e.Years?.At(year) ?? 1.0;
				if (byYear <= 0) continue;
				scored.Add((e, (e.Weight <= 0 ? 1 : e.Weight) * aff * era * byYear));
			}
			return new FilteredPool(scored);
		}

		private bool EnforceConstraints(ConstraintTemplate t, NamingContext ctx, GenreProfile genre, FillState st) {
			foreach (var c in t.Constraints) {
				if (c is MoodConstraint mc && mc.Graph == null) mc.Graph = _mood;
				int budget = c.RerollBudget;
				while (true) {
					var bad = c.Violations(st);
					if (bad.Count == 0) break;
					if (c.TryRepair(st)) continue;                      // deterministic fix (e.g. reduplication)
					if (budget-- <= 0) return false;
					if (c.OnFail == FailMode.RerollAll) return false;   // caller re-attempts whole template
					var locked = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
					foreach (var r in st.OrderedRefs) if (!bad.Contains(r) && st.Moods.TryGetValue(r, out var m) && m != null) foreach (var x in m) locked.Add(x);
					foreach (var r in bad) if (!DrawSlot(t, r, ctx, genre, locked, st)) return false;
				}
			}
			return true;
		}

		private static string Assemble(ConstraintTemplate t, FillState st) {
			var sb = new StringBuilder();
			foreach (var (lit, slotRef) in t.Segments) {
				sb.Append(lit);
				if (slotRef != null && st.Surface.TryGetValue(slotRef, out var s)) sb.Append(s);
			}
			return sb.ToString();
		}

		// ---- load-time validation (doc 2 §10, doc 3 §11) --------------------------
		public bool SatisfiableFor(ConstraintTemplate t, GenreProfile genre, int minPoolDepth = 4) {
			var cacheKey = (t, genre, minPoolDepth);
			if (_satisfiableCache.TryGetValue(cacheKey, out var cached)) return cached;
			bool result = SatisfiableForUncached(t, genre, minPoolDepth);
			_satisfiableCache[cacheKey] = result;
			return result;
		}

		private bool SatisfiableForUncached(ConstraintTemplate t, GenreProfile genre, int minPoolDepth) {
			if (!t.Compiled) t.Compile();
			if (t.Requires != null) foreach (var pos in t.Requires) if (_lex.Pool(pos).Count == 0) return false;
			if (t.Forbids != null) foreach (var pos in t.Forbids) if (_lex.Pool(pos).Count > 0) return false;
			// every slot must have a non-trivial pool after filter + genre suppression
			foreach (var kv in t.Slots) {
				var spec = kv.Value;
				if (spec.Markov || spec.Optional || IsBoundPos(spec.Pos)) continue;   // bound slots resolve from ctx at fill time
				// Dynamic ($name/$gender) filters resolve at draw time; here just require a non-empty pos pool.
				bool useFilter = !spec.Dynamic;
				int depth = 0;
				foreach (var e in _lex.Pool(spec.Pos)) {
					if (useFilter && !spec.Filter.IsEmpty && !spec.Filter.Matches(e, _ont)) continue;
					if (genre.AffinityFor(e) <= 0) continue;
					depth++; if (depth >= minPoolDepth) break;
				}
				if (depth == 0) return false;                          // empty pool -> template invalid here
			}
			// distinctness needs >= slot-count candidates
			foreach (var c in t.Constraints)
				if (c is DistinctConstraint dc) {
					if (dc.Slots == null || dc.Slots.Length == 0 || dc.Slots.Any(s => s == null || !t.Slots.ContainsKey(s))) return false;
					var spec = t.Slots[dc.Slots[0]];
					int depth = _lex.Pool(spec.Pos).Count(e => genre.AffinityFor(e) > 0
						&& (spec.Dynamic || spec.Filter.IsEmpty || spec.Filter.Matches(e, _ont)));
					if (depth < dc.Slots.Length) return false;
				}
			return true;
		}

		public bool GatePasses(ConstraintTemplate t, NamingContext ctx, GenreProfile genre) {
			if (ctx.Year > 0 && (ctx.Year < t.GateMinYear || ctx.Year > t.GateMaxYear)) return false;
			if (t.Needs != null && ctx.Facts != null && !ctx.Facts.Contains(t.Needs)) return false;
			if (ctx.Lineup != null && !t.Cast.Admits(ctx.Lineup)) return false;
			if (t.GateOrthography.HasValue && genre.Orthography != t.GateOrthography.Value) return false;
			if (t.GateVoiceDim != null) {
				int di = VoiceVector.DimIndex(t.GateVoiceDim);
				if (di >= 0 && genre.Voice[di] < t.GateVoiceMin) return false;
			}
			return true;
		}
	}

	// ---- Layer 1 §5: the ordered post-processor pipeline --------------------------
	public static class PostProcessor {
		private static readonly char[] Vowels = { 'a', 'e', 'i', 'o', 'u', 'y', 'A', 'E', 'I', 'O', 'U', 'Y' };
		private static readonly string[] QuotedSlots = { "selfTitle", "leadSingle" };
		private static readonly HashSet<string> SmallWords = new(StringComparer.OrdinalIgnoreCase) { "a","an","the","and","but","or","for","nor","of","in","on","at","to","by","with","from" };

		public static string Run(string s, GenreProfile genre, NamingContext ctx, FillState st, string outputType = null, bool punctuate = true) {
			if (string.IsNullOrEmpty(s)) return s;
			var v = genre.Voice; var rng = ctx.Rng;
			bool actName = outputType == "band" || outputType == "solo";
			// An album title quotes names as they are: "William Fleming Plays", never "William Flemin' Plays".
			List<string> quoted = null;
			if (outputType == "album" && ctx.Slots != null)
				for (int q = 0; q < QuotedSlots.Length; q++)
					if (ctx.Slots.TryGetValue(QuotedSlots[q], out var name) && !string.IsNullOrWhiteSpace(name)) {
						int at = s.IndexOf(name, StringComparison.Ordinal);
						if (at >= 0) {
							quoted ??= new List<string>(2);
							s = s.Substring(0, at) + (char)(1 + quoted.Count) + s.Substring(at + name.Length);
							quoted.Add(name);
						}
					}
			// Split once across ApostropheDrop, Numerals, and TitleCase.
			var words = s.Split(' ');
			double dropRate = v.ApostropheDropRate * (outputType == "song" ? 0.65 : outputType == "album" ? 0.3 : 1.0);
			if (dropRate > 0 && !actName) ApostropheDrop(words, dropRate, rng);
			Numerals(words, v.NumeralPreference, rng);
			TitleCase(words);
			s = string.Join(" ", words);
			// Spanish and Portuguese billings keep their little words small: "Tito Rosado y Su Orquesta".
			if (actName) s = s.Replace(" Y Su ", " y Su ").Replace(" Y Los ", " y los ").Replace(" E Seu ", " e Seu ").Replace(" Del ", " del ");
			// Act names (band/solo) don't take !/? punctuation — only titles do. A title built around a
			// bound name (the act, the lead single) does not either: "Meet the Calloways?" is not a title.
			if (!actName && (punctuate || !TitleSelection.Enabled)) s = Punctuation(s, v.PunctuationIntensity, rng);
			if (quoted != null)
				for (int i = 0; i < quoted.Count; i++) s = s.Replace(((char)(1 + i)).ToString(), quoted[i]);
			return CollapseSpaces(s);
		}

		/// <summary>"Spring", "Bring", "Thing", "King": the -ing is not a suffix (no vowel before it), so
		/// it is never dropped to "Sprin'".</summary>
		private static bool IngIsSuffix(string w) {
			if (!TitleSelection.Enabled) return true;
			return w.IndexOfAny(Vowels, 0, w.Length - 3) >= 0;
		}

		// contextual: only -ing gerunds and "and" -> "'n'" (doc 1 §5 rule 1)
		private static void ApostropheDrop(string[] words, double rate, IRandom rng) {
			// Billings are printed in full: "Wilbert and the Meteors", "The Sewing Circle". A name that drops its g
			// ("The Swingin' Medallions") says so in its word pool.
			for (int i = 0; i < words.Length; i++) {
				string w = words[i];
				if (w.Length > 4 && w.EndsWith("ing", StringComparison.OrdinalIgnoreCase) && IngIsSuffix(w) && rng.Chance(rate))
					words[i] = w.Substring(0, w.Length - 1) + "'";                // running -> runnin'
				else if (w.Equals("and", StringComparison.OrdinalIgnoreCase) && rng.Chance(rate * 0.06)   // on the chart "'n'" is 0.1-0.3% of titles, nearly all of them "Rock 'n' Roll"
						 // "Moon River and Other Great Hits" is a sleeve line, never "'n' Other"
						 && !(TitleSelection.Enabled && i + 1 < words.Length && words[i + 1].Equals("Other", StringComparison.OrdinalIgnoreCase)))
					words[i] = "'n'";
			}
		}

		private static readonly string[] Ones = { "zero","one","two","three","four","five","six","seven","eight","nine","ten","eleven","twelve" };
		private static void Numerals(string[] words, double pref, IRandom rng) {
			// prob of DIGITS = pref; when low, spell small numbers out
			for (int i = 0; i < words.Length; i++) {
				string w = words[i];
				if (int.TryParse(w, out var n) && n >= 0 && n <= 12 && !rng.Chance(pref))
					words[i] = Cap(Ones[n]);
			}
		}

		private static void TitleCase(string[] words) {
			bool paren = TitleSelection.Enabled;
			for (int i = 0; i < words.Length; i++) {
				string w = words[i];
				if (w.Length == 0) continue;
				// a parenthetical is its own title: "Stay (Just a Little Bit Longer)", "(I Wanna) Love You"
				bool first = i == 0 || i == words.Length - 1 || (paren && (w[0] == '(' || w.EndsWith(")")
							 || (i > 0 && words[i - 1].EndsWith(")"))));
				string bare = paren ? w.Trim('(', ')') : w;
				words[i] = (!first && SmallWords.Contains(bare)) ? w.ToLowerInvariant() : Cap(w);
			}
		}

		private static string Punctuation(string s, double intensity, IRandom rng) {
			// (the roll is always made, so the draw sequence does not depend on the title's wording)
			// "!" was rare even in the loudest genres: 0.4% of 1960-64 Hot 100 titles end in one, 1% of a 1965-69
			// sample ("Help!"); garage and bubblegum hits mostly did without ("96 Tears", "Yummy Yummy Yummy").
			// The legacy rule (above 0.6, x1.2) put "!" on 30-42% of the loudest voices' titles and on none below
			// 0.6. Now a shallow slope from 0.4: rock 'n' roll / teen pop (0.6) 1.2%, soul 0.6%, bubblegum (0.95)
			// 3.3%, crooners and country 0 -- about 0.4% over the decade mix, as on the chart.
			bool sel = TitleSelection.Enabled;
			double floor = sel ? 0.4 : 0.6, slope = sel ? 0.06 : 1.2;
			if (intensity > floor && rng.Chance((intensity - floor) * slope))
				return TitleSelection.Enabled && TitlePolish.IsQuestion(s) ? s : s + "!";   // not "Why Did You Go!"
			// "?" only on a question ("Will You Still Love Me?"), never on "Meet the Calloways?". On the 1960-64
			// chart 14% of question titles carry one, in every genre ("Are You Lonesome To-night?", "What Kind of
			// Fool Am I?"); the legacy rule gave none below 0.4 intensity. Now 10% (0.2) .. 19% (0.9).
			if (sel ? rng.Chance(0.08 + 0.12 * intensity) && TitlePolish.IsQuestion(s)
					: intensity > 0.4 && rng.Chance((intensity - 0.4) * 0.3)) return s + "?";
			return s;
		}

		private static string Cap(string w) {
			if (w.Length == 0) return w;
			int i = w[0] == '(' && TitleSelection.Enabled ? 1 : 0;   // "(baby)" -> "(Baby)"
			return i >= w.Length ? w : w.Substring(0, i) + char.ToUpperInvariant(w[i]) + w.Substring(i + 1);
		}
		private static string CollapseSpaces(string s) {
			var sb = new StringBuilder(s.Length); bool sp = false;
			foreach (char c in s) { if (c == ' ') { if (!sp) sb.Append(' '); sp = true; } else { sb.Append(c); sp = false; } }
			return sb.ToString().Trim();
		}
	}
}
