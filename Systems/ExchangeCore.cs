using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Godot;

/// <summary>What every data-driven exchange has, whoever says it.</summary>
internal interface IExchangeDef {
	string Id { get; }
	string Moment { get; }
	string Family { get; }
	List<string> Requires { get; }
	/// <summary>Every string a player can read, for the token lint.</summary>
	IEnumerable<string> Texts { get; }
}

/// <summary>
/// The machinery the exchange catalogs share (SimTools/EncounterDirective.md slice 1): loading, linting, token filling and
/// the exposure ring. Each catalog keeps its own facts, predicates and ordering. Pure and deterministic: no RNG, no sim writes.
/// </summary>
internal static class ExchangeCore {
	private sealed class Pack<T> { [JsonPropertyName("exchanges")] public List<T> Exchanges { get; set; } = new(); }
	private static readonly Regex Token = new(@"\{([A-Za-z_]+)\}", RegexOptions.CultureInvariant);

	internal static T[] Load<T>(string path) where T : class, IExchangeDef {
		try {
			var pack = JsonSerializer.Deserialize<Pack<T>>(FileAccess.GetFileAsString(path));
			return pack?.Exchanges?.Where(e => e != null && !string.IsNullOrWhiteSpace(e.Id))
				.OrderBy(e => e.Id, StringComparer.Ordinal).ToArray() ?? Array.Empty<T>();
		} catch (Exception ex) {
			GD.PushWarning($"Could not read exchange catalog {path}: {ex.Message}");
			return Array.Empty<T>();
		}
	}

	/// <summary>Empty pack, duplicate IDs, unknown moments, unknown predicates, unknown tokens.</summary>
	internal static List<string> Lint<T>(T[] all, IReadOnlySet<string> moments, IReadOnlySet<string> predicates, IReadOnlySet<string> tokens)
			where T : IExchangeDef {
		var errors = new List<string>();
		if (all.Length == 0) errors.Add("No exchanges loaded.");
		var ids = new HashSet<string>(StringComparer.Ordinal);
		foreach (T e in all) {
			if (!ids.Add(e.Id)) errors.Add($"Duplicate exchange id: {e.Id}");
			if (!moments.Contains(e.Moment ?? "")) errors.Add($"Invalid moment '{e.Moment}' on {e.Id}");
			foreach (string req in e.Requires ?? new())
				if (!predicates.Contains(req)) errors.Add($"Unknown predicate '{req}' on {e.Id}");
			foreach (string text in e.Texts ?? Array.Empty<string>())
				foreach (Match m in Token.Matches(text ?? ""))
					if (!tokens.Contains(m.Groups[1].Value)) errors.Add($"Unknown token '{m.Value}' on {e.Id}");
		}
		return errors;
	}

	/// <summary>Fills {tokens}; a token the caller doesn't know (null) is left as it stands.</summary>
	internal static string Fill(string template, Func<string, string> value) =>
		string.IsNullOrEmpty(template) ? template : Token.Replace(template, m => value(m.Groups[1].Value) ?? m.Value);

	/// <summary>0: neither the line nor its family has been heard lately. 1: only the family has. 2: this very line has.</summary>
	internal static int RecencyTier(IReadOnlyCollection<string> recent, string id, string family) =>
		recent == null ? 0 : recent.Contains(id) ? 2 : recent.Contains("fam:" + (family ?? id)) ? 1 : 0;

	/// <summary>Moves a spoken line and its family to the fresh end of a bounded ring.</summary>
	internal static void Expose(List<string> recent, string id, string family, int cap) {
		if (recent == null) return;
		foreach (string key in new[] { id, "fam:" + (family ?? id) }) { recent.Remove(key); recent.Add(key); }
		while (recent.Count > cap) recent.RemoveAt(0);
	}
}
