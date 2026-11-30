using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Godot;

/// <summary>A JSON dialogue pool whose wording is picked from the interaction's known facts.</summary>
internal sealed class SceneDialogue {
	internal static readonly SceneDialogue Gig = new("gig_lines");
	internal static readonly SceneDialogue RecordShop = new("record_shop_lines");
	internal static readonly SceneDialogue Manager = new("manager_lines");
	internal static readonly SceneDialogue RadioCourtesy = new("radio_courtesy_lines");

	private sealed class Pack {
		[JsonPropertyName("lines")] public List<Line> Lines { get; set; }
	}

	private sealed class Line {
		[JsonPropertyName("id")] public string Id { get; set; }
		[JsonPropertyName("slot")] public string Slot { get; set; }
		[JsonPropertyName("conditions")] public Dictionary<string, JsonElement> Conditions { get; set; }
		[JsonPropertyName("chance")] public double? Chance { get; set; }
		[JsonPropertyName("text")] public string Text { get; set; }
	}

	private readonly Lazy<Line[]> lines;
	private static readonly Regex Token = new(@"{([a-z_]+)}", RegexOptions.CultureInvariant);

	private SceneDialogue(string file) => lines = new(() => Load($"res://Data/{file}.json"));

	private static Line[] Load(string path) {
		try {
			string json = FileAccess.GetFileAsString(path);
			return JsonSerializer.Deserialize<Pack>(json)?.Lines?
				.Where(line => line?.Id != null && line.Slot != null && !string.IsNullOrWhiteSpace(line.Text))
				.OrderBy(line => line.Id, StringComparer.Ordinal).ToArray() ?? Array.Empty<Line>();
		} catch (JsonException ex) {
			GD.PushWarning($"Could not read dialogue in {path}. {ex.Message}");
			return Array.Empty<Line>();
		}
	}

	internal string Pick(string key, string slot, IReadOnlyDictionary<string, string> facts, IReadOnlyDictionary<string, string> names = null) {
		var candidates = lines.Value.Where(line => line.Slot == slot &&
			(line.Conditions == null || line.Conditions.All(condition =>
				facts.TryGetValue(condition.Key, out var actual) &&
				string.Equals(actual, condition.Value.ToString(), StringComparison.OrdinalIgnoreCase))) &&
			(line.Chance is not double chance || Phrase.Unit(key + "|" + slot + "|" + line.Id) < chance) &&
			Token.Matches(line.Text).All(match => names != null && names.TryGetValue(match.Groups[1].Value, out var value) && !string.IsNullOrWhiteSpace(value)))
			.ToArray();
		if (candidates.Length == 0) return null;
		int specificity = candidates.Max(line => line.Conditions?.Count ?? 0);
		string template = Phrase.Pick(key + "|" + slot, candidates.Where(line => (line.Conditions?.Count ?? 0) == specificity)
			.Select(line => line.Text).ToArray());
		return Token.Replace(template, match => names[match.Groups[1].Value]);
	}
}
