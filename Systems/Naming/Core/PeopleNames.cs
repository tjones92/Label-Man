// Systems/Naming/Core/PeopleNames.cs
// Every generated person's name: the acts' members and the people behind the desks. A person has a family background
// first, drawn from who did that work in that place, and both names follow from it, so nobody is "Vito Broadnax".
// Pools are the firstName / elderName / lastName groups of lexicon.json and lexicon.people.json; the shares are in
// people.mix.json. The caller supplies the draws, as a stream or as keyed hashes, so this class owns no randomness.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace LabelMan.Naming {

	/// <summary>A first and last name and the family background (a tag from the lexicon) they were drawn for.</summary>
	public readonly record struct PersonName(string First, string Last, string Background) {
		public string Full => $"{First} {Last}";
		public void Deconstruct(out string first, out string last) { first = First; last = Last; }
		public override string ToString() => Full;
	}

	public sealed class PeopleNames {
		private sealed class Pool {
			public readonly string[] Words; private readonly double[] _upTo;
			public Pool(IEnumerable<(string Word, double Weight)> entries) {
				var merged = entries.GroupBy(e => e.Word, StringComparer.Ordinal).Select(g => (g.Key, Weight: g.Sum(e => e.Weight))).ToArray();
				Words = merged.Select(e => e.Key).ToArray(); _upTo = new double[merged.Length];
				double sum = 0; for (int i = 0; i < merged.Length; i++) _upTo[i] = sum += merged[i].Weight;
			}
			public string Pick(double unit) {
				int i = Array.BinarySearch(_upTo, unit * _upTo[^1]);
				return Words[Math.Min(Words.Length - 1, i < 0 ? ~i : i + 1)];
			}
		}

		// How often a first name comes from the family's own names rather than the ones everybody used. Families kept
		// more of the old names for the generation born before 1920.
		private static readonly Dictionary<string, (double Young, double Elder)> OwnFirstNames = new() {
			["anglo"] = (0, 0), ["native"] = (0, 0), ["southern"] = (.5, .55), ["black"] = (1, 1), ["irish"] = (.45, .6), ["italian"] = (.55, .7), ["jewish"] = (.65, .85),
			["german"] = (.3, .5), ["slavic"] = (.4, .6), ["scandinavian"] = (.35, .6), ["greek"] = (.55, .75), ["french"] = (.45, .65), ["levantine"] = (.4, .6),
			["mexican"] = (.8, .9), ["islander"] = (.85, .9), ["japanese"] = (.6, .6), ["chinese"] = (.6, .6), ["filipino"] = (.8, .8), ["hawaiian"] = (.6, .6),
			["jamaican"] = (.95, .95), ["brazilian"] = (1, 1), ["british"] = (1, 1) };
		private static readonly Dictionary<string, double> OwnSurnames = new() { ["anglo"] = 0, ["southern"] = .45, ["black"] = .88, ["native"] = .7, ["hawaiian"] = .85, ["jamaican"] = 1, ["brazilian"] = 1 };

		/// <summary>The tag a background's own names are filed under.</summary>
		private static string FirstTag(string background) => background switch { "southern" => "country", "mexican" or "islander" => "hispanic", _ => background };
		private static string LastTag(string background) => background == "southern" ? "country" : background;

		private readonly Dictionary<(string Tag, bool Female, bool Elder, bool Plain), Pool> _first = new();
		private readonly Dictionary<string, Pool> _last = new();
		private readonly HashSet<string> _men = new(StringComparer.OrdinalIgnoreCase), _women = new(StringComparer.OrdinalIgnoreCase);
		private readonly Dictionary<string, HashSet<string>> _firstTags = new(StringComparer.OrdinalIgnoreCase), _lastTags = new(StringComparer.OrdinalIgnoreCase);
		private readonly HashSet<string> _famous = new(StringComparer.OrdinalIgnoreCase);

		private Dictionary<string, double> _base, _members, _british;
		private Dictionary<string, Dictionary<string, double>> _trades, _places, _acts, _mixed;

		public IEnumerable<string> Backgrounds => OwnFirstNames.Keys;
		public IEnumerable<string> Trades => _trades.Keys;
		public IEnumerable<string> Places => _places.Keys;

		/// <summary>Reads the pools from the Data/Naming files. Null if the name lists are missing.</summary>
		public static PeopleNames Load(Func<string, string> read) {
			string main = read("lexicon.json"), people = read("lexicon.people.json"), mix = read("people.mix.json");
			if (string.IsNullOrEmpty(main) || string.IsNullOrEmpty(people) || string.IsNullOrEmpty(mix)) return null;
			var lexicon = Lexicon.LoadFromJson(main); lexicon.AppendJson(people); lexicon.AppendJson(read("lexicon.user.json"));
			return new PeopleNames(lexicon, mix, read("reserved.json"));
		}

		private PeopleNames(Lexicon lexicon, string mixJson, string reservedJson) {
			// "billing" and "stageMononym" names are what goes on a marquee, not what a bass player is called.
			bool Legal(WordEntry e) => !e.HasTag("billing") && !e.HasTag("stageMononym");
			var young = lexicon.Pool("firstName").Where(Legal).ToList(); var elder = lexicon.Pool("elderName").ToList(); var last = lexicon.Pool("lastName").ToList();
			foreach (var e in lexicon.Pool("firstName").Concat(elder)) { if (e.HasTag("male")) _men.Add(e.Word); if (e.HasTag("female")) _women.Add(e.Word); }
			static void File(Dictionary<string, HashSet<string>> index, WordEntry e) {
				if (!index.TryGetValue(e.Word, out var tags)) index[e.Word] = tags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
				tags.UnionWith(e.Tags);
			}
			foreach (var e in young.Concat(elder)) File(_firstTags, e);
			foreach (var e in last) File(_lastTags, e);
			static (string, double) Weighed(WordEntry e) => (e.Word, e.Weight <= 0 ? 1 : e.Weight);
			foreach (string tag in OwnFirstNames.Keys.Select(FirstTag).Append("white").Distinct())
				foreach (bool female in new[] { false, true })
					foreach (bool old in new[] { false, true }) {
						var list = (old ? elder : young).Where(e => e.HasTag(tag) && e.HasTag(female ? "female" : "male")).ToList();
						if (list.Count == 0) continue;
						_first[(tag, female, old, false)] = new Pool(list.Select(Weighed));
						var plain = female ? list.Where(e => !_men.Contains(e.Word)).ToList() : list;
						_first[(tag, female, old, true)] = new Pool((plain.Count > 0 ? plain : list).Select(Weighed));
					}
			foreach (string background in OwnFirstNames.Keys.Append("generic")) {
				string tag = LastTag(background);
				// Mexican and Caribbean families share a stock of surnames and each have their own besides.
				var list = last.Where(e => e.HasTag(tag) || background is "mexican" or "islander" && e.HasTag("hispanic")).ToList();
				if (list.Count > 0) _last[background] = new Pool(list.Select(Weighed));
			}
			ReadMix(mixJson); ReadFamous(reservedJson);
		}

		private static readonly JsonDocumentOptions Lenient = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

		private void ReadMix(string json) {
			using var doc = JsonDocument.Parse(json, Lenient);
			static Dictionary<string, double> Shares(JsonElement e) => e.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.GetDouble());
			Dictionary<string, Dictionary<string, double>> Tables(string name) => doc.RootElement.GetProperty(name).EnumerateObject().ToDictionary(p => p.Name, p => Shares(p.Value));
			_base = Shares(doc.RootElement.GetProperty("base")); _members = Shares(doc.RootElement.GetProperty("members")); _british = Shares(doc.RootElement.GetProperty("british"));
			_trades = Tables("trades"); _places = Tables("places"); _acts = Tables("acts"); _mixed = Tables("mixed");
			foreach (string background in new[] { _base, _members, _british }.Concat(_trades.Values).Concat(_places.Values).Concat(_acts.Values).Concat(_mixed.Values).SelectMany(t => t.Keys))
				if (!OwnFirstNames.ContainsKey(background)) throw new FormatException("people.mix.json names an unknown background: " + background);
		}

		private void ReadFamous(string json) {
			if (string.IsNullOrWhiteSpace(json)) return;
			using var doc = JsonDocument.Parse(json, Lenient);
			foreach (string list in new[] { "people", "acts" })
				if (doc.RootElement.TryGetProperty(list, out var names)) foreach (var n in names.EnumerateArray()) _famous.Add(n.GetString());
		}

		/// <summary>A real person of the period, who can't also be somebody's bass player.</summary>
		public bool IsFamous(string fullName) => _famous.Contains(fullName);

		// ---- who they are ------------------------------------------------------------------------------------------

		private static string PickShare(IEnumerable<KeyValuePair<string, double>> shares, double unit) {
			var list = shares.Where(s => s.Value > 0).ToList();
			double at = unit * list.Sum(s => s.Value);
			foreach (var s in list) if ((at -= s.Value) < 0) return s.Key;
			return list[^1].Key;
		}

		private static double Times(Dictionary<string, double> table, string background) => table != null && table.TryGetValue(background, out double m) ? m : 1;

		private IEnumerable<KeyValuePair<string, double>> Placed(Dictionary<string, double> shares, string place, Dictionary<string, double> trade = null, string lean = null) {
			var here = place == null ? null : _places.GetValueOrDefault(place);
			return shares.Select(s => new KeyValuePair<string, double>(s.Key, s.Value * Times(here, s.Key) * Times(trade, s.Key) * (s.Key == lean ? 8 : 1)));
		}

		private Dictionary<string, double> MemberShares(string genre) {
			if (!_mixed.TryGetValue(genre ?? "", out var more)) return _members;
			var shares = new Dictionary<string, double>(_members);
			foreach (var m in more) shares[m.Key] = shares.GetValueOrDefault(m.Key) + m.Value;
			return shares;
		}

		/// <summary>The chance <see cref="ActBackground"/> gives this background for a genre: the act's own share, or
		/// everybody alike by the member shares. For rules that set a share of their own on top of the roll.</summary>
		public double ActShare(string genre, string place, string background) {
			double own = 0, all = 0;
			if (_acts.TryGetValue(genre ?? "", out var acts)) foreach (var s in acts) { all += s.Value; if (s.Key == background) own += s.Value; }
			var members = Placed(MemberShares(genre), place);
			double total = members.Sum(s => s.Value);
			double alike = total > 0 ? members.Where(s => s.Key == background).Sum(s => s.Value) / total : 0;
			return own + Math.Max(0, 1 - all) * .5 * alike;
		}

		/// <summary>The background a whole lineup shares, or null for an act whose members come from all over.</summary>
		public string ActBackground(string genre, string place, bool british, Func<string, double> draw) {
			if (british || InBritain(place)) return PickShare(_british, draw("act"));
			double at = draw("act"), rest = draw("act-rest");
			if (_acts.TryGetValue(genre ?? "", out var acts)) foreach (var s in acts) if ((at -= s.Value) < 0) return s.Key;
			return draw("act-alike") < .5 ? PickShare(Placed(MemberShares(genre), place), rest) : null;
		}

		/// <summary>A musician born about 1930 to 1950. <paramref name="background"/> is the act's, or null to draw one.</summary>
		public PersonName Musician(string genre, string place, string background, bool female, bool british, Func<string, double> draw) {
			background ??= british || InBritain(place) ? PickShare(_british, draw("who")) : PickShare(Placed(MemberShares(genre), place), draw("who"));
			return Name(background, place, female, elder: false, plain: false, draw);
		}

		/// <summary>
		/// Somebody the act deals with: <paramref name="trade"/> is a key of "trades" in people.mix.json, <paramref name="place"/>
		/// a city id or a market region. A woman's name is always one no man here has, so a stored name is enough to tell.
		/// </summary>
		public PersonName Worker(string trade, string place, bool female, Func<string, double> draw, string lean = null, bool young = false) =>
			Name(PickShare(InBritain(place) ? _british : Placed(_base, place, trade == null ? null : _trades.GetValueOrDefault(trade), lean), draw("who")), place, female, !young, plain: true, draw);

		/// <summary>British towns have ids like gb_london.</summary>
		private static bool InBritain(string place) => place != null && place.StartsWith("gb_", StringComparison.Ordinal);

		// ---- what they're called -----------------------------------------------------------------------------------

		public PersonName Name(string background, string place, bool female, bool elder, bool plain, Func<string, double> draw) {
			if (background == null || !OwnFirstNames.ContainsKey(background)) background = "anglo";
			for (int attempt = 0; ; attempt++) {
				string again = attempt == 0 ? "" : "#" + attempt;
				string first = First(background, female, elder, plain, draw, again);
				double own = draw("last-own" + again), at = draw("last" + again);
				string pool = own < OwnSurnames.GetValueOrDefault(background, .95) ? background : background == "anglo" && own > .93 ? "british" : "generic";
				// Creole New Orleans.
				if (background == "black" && place == "new_orleans" && own < .3) pool = "french";
				string last = _last[pool].Pick(at);
				if (attempt < 8 && (_famous.Contains(first + " " + last) || first == last)) continue;
				return new PersonName(first, last, background);
			}
		}

		public string First(string background, bool female, bool elder, bool plain, Func<string, double> draw, string again = "") {
			if (background == null || !OwnFirstNames.ContainsKey(background)) background = "anglo";
			var (youngShare, elderShare) = OwnFirstNames[background];
			string tag = draw("first-own" + again) < (elder ? elderShare : youngShare) ? FirstTag(background) : "white";
			var pool = _first.GetValueOrDefault((tag, female, elder, plain)) ?? _first[(tag, female, false, plain)];
			return pool.Pick(draw("first" + again));
		}

		// ---- reading a name back ----------------------------------------------------------------------------------

		/// <summary>Whether a first name is a woman's: listed for women and never for men.</summary>
		public bool IsWoman(string first) => !string.IsNullOrWhiteSpace(first) && _women.Contains(first.Trim()) && !_men.Contains(first.Trim());

		private static readonly HashSet<string> TellingSurnames = new() { "mexican", "islander", "japanese", "chinese", "filipino", "hawaiian", "native", "brazilian", "greek", "levantine", "italian",
			"slavic", "jewish", "irish", "german", "scandinavian", "french", "black" };

		/// <summary>The background a full name suggests, or null when anybody could carry it. For names saved without one.</summary>
		public string Guess(string first, string last) {
			var surname = last != null && _lastTags.TryGetValue(last.Trim(), out var l) ? l : null;
			if (surname != null) {
				if (surname.Contains("hispanic") || surname.Contains("mexican") || surname.Contains("islander")) {
					if (!surname.Contains("generic") && !surname.Contains("black") && !surname.Contains("french")) return surname.Contains("islander") ? "islander" : "mexican";
				} else if (surname.Count == 1 && surname.First() is var only && only != "black" && TellingSurnames.Contains(only)) return only;
			}
			if (first != null && _firstTags.TryGetValue(first.Trim(), out var f)) {
				bool black = f.Contains("black"), others = f.Any(t => t is not ("black" or "male" or "female" or "titleName"));
				if (black && !others) return "black";
				if (!black && others) return f.Contains("white") || f.Contains("country") ? "anglo" : f.First(t => t is not ("male" or "female" or "titleName")) is var t && OwnFirstNames.ContainsKey(t) ? t : null;
			}
			return surname != null && surname.Count == 1 && surname.Contains("black") ? "black" : null;
		}
	}
}
