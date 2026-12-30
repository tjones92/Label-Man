using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using LabelMan.Naming;

/// <summary>
/// Names for the publishing offices' staff writers. Each is keyed on the world seed and the writer's id and drawn from a
/// private stream, so naming a writer moves no other draw. Background follows the office; the shares are judgement.
/// </summary>
public static class StaffWriterNames {
	private static readonly Regex Placeholder = new(@"\bStaff Writer (?<n>\d+)\b", RegexOptions.IgnoreCase);

	public static bool IsPlaceholder(string name) => string.IsNullOrWhiteSpace(name) || name.StartsWith("Staff Writer", StringComparison.Ordinal);

	internal static string For(string writerId, int number, MusicPublisher office, ulong seed, IEnumerable<ProfessionalSongwriter> others) {
		string stand = $"Staff Writer {number}";
		if (NameGenerator.Instance?.IsReady() != true) return stand;
		var taken = others.Select(w => w.name).ToHashSet(StringComparer.OrdinalIgnoreCase);
		for (int attempt = 0; attempt < 50; attempt++) {
			var rng = new DeterministicRandom(Key($"{seed.ToString(CultureInfo.InvariantCulture)}|staff-writer|{writerId}|{attempt}"));
			Genre genre = office?.focusGenres is { Length: > 0 } focus ? focus[0] : Genre.TraditionalPop;
			bool isMale = !rng.Chance(genre is Genre.TeenPop or Genre.GirlGroup ? .3 : .12);
			var (first, last) = NameGenerator.Instance.NamePerson(isMale, genre, Background(office, rng), rng);
			string name = $"{first} {last}";
			if (first != last && !taken.Contains(name)) return name;
		}
		return stand;
	}

	/// <summary>Null leaves it to the genre's usual mix.</summary>
	private static string Background(MusicPublisher office, IRandom rng) {
		if (office?.focusGenres is { Length: > 0 } focus && focus[0] is Genre.RnB or Genre.Soul or Genre.Motown or Genre.Blues or Genre.Gospel) return null;
		double roll = rng.NextDouble();
		return office?.scene switch {
			PublishingScene.NewYorkPopFactory or PublishingScene.LegacyTinPanAlley => roll < .5 ? "jewish" : roll < .7 ? "italian" : "white",
			PublishingScene.LosAngelesPop => roll < .3 ? "jewish" : roll < .4 ? "italian" : "white",
			_ => null
		};
	}

	/// <summary>Records and act histories saved before writers had names hold "Staff Writer 312"; the number is the writer's
	/// id, so the credit can still be read as the person.</summary>
	public static string Real(string text) {
		if (text == null || !text.Contains("staff writer ", StringComparison.OrdinalIgnoreCase)) return text;
		return Placeholder.Replace(text, m => {
			if (!int.TryParse(m.Groups["n"].Value, out int n)) return m.Value;
			string name = CompositionCatalogService.GetProfessionalWriter($"prowriter_{n:D4}")?.name;
			if (IsPlaceholder(name)) return m.Value;
			return m.Value == m.Value.ToUpperInvariant() ? name.ToUpperInvariant() : name;
		});
	}

	// FNV-1a, then a full mix: the attempt number is the last character and barely moves a bare FNV hash.
	private static ulong Key(string key) {
		unchecked {
			ulong h = 14695981039346656037UL;
			foreach (char c in key) { h ^= c; h *= 1099511628211UL; }
			h ^= h >> 30; h *= 0xBF58476D1CE4E5B9UL; h ^= h >> 27; h *= 0x94D049BB133111EBUL;
			return h ^ h >> 31;
		}
	}
}
