using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Godot;

/// <summary>
/// Data-driven exchanges with a future (<c>Data/radio_exchange_lines.json</c>).
/// Pure, deterministic, zero global RNG draws. Evaluates only immutable snapshots and never mutates sim state.
/// </summary>
internal static class RadioExchangeCatalog {
	private const string CatalogPath = "res://Data/radio_exchange_lines.json";

	internal sealed class ExchangePack {
		[JsonPropertyName("exchanges")] public List<ExchangeDef> Exchanges { get; set; } = new();
	}

	internal sealed class ExchangeDef {
		[JsonPropertyName("id")] public string Id { get; set; }
		[JsonPropertyName("moment")] public string Moment { get; set; }
		[JsonPropertyName("family")] public string Family { get; set; }
		[JsonPropertyName("allowance")] public string Allowance { get; set; }
		[JsonPropertyName("option_label")] public string OptionLabel { get; set; }
		[JsonPropertyName("option_sub")] public string OptionSub { get; set; }
		[JsonPropertyName("requires")] public List<string> Requires { get; set; } = new();
		[JsonPropertyName("lines")] public List<List<string>> Lines { get; set; } = new();
		[JsonPropertyName("remember")] public string Remember { get; set; }
		[JsonPropertyName("returns")] public List<string> Returns { get; set; } = new();
	}

	internal readonly record struct RealizedLine(string Role, string Text);

	internal sealed record RealizedExchange(
		string Id,
		string Family,
		string Allowance,
		string Remember,
		string OptionLabel,
		string OptionSub,
		string TargetEventId,
		IReadOnlyList<RealizedLine> Lines);

	internal sealed record ExchangeSnapshot(
		string DeliveryId,
		bool HasRecord,
		bool LikedOrAcetate,
		bool AddedToRotation,
		bool HonestSuitNumbers,
		long UnitsTotal,
		bool AsideUsed,
		int TradePickCount,
		bool UnacknowledgedFlopThisCall,
		bool HasPriorPrivateOpinion,
		bool TheyOweYou,
		bool WasAutonomousNowSheet,
		IReadOnlyCollection<string> OnceOnlyUsed,
		IReadOnlyList<RolodexEntry.CallEpisode> Episodes,
		Func<string, string> RecordTitle,
		bool InPerson = false);

	private static readonly Regex Token = new(@"\{([a-z_]+)\}", RegexOptions.CultureInvariant);

	private static readonly HashSet<string> KnownPredicates = new(StringComparer.Ordinal) {
		"delivery.performs",
		"move.suit_numbers_honest",
		"result.added_to_rotation",
		"units.small_town_range",
		"episode.settled_hit",
		"episode.settled_neutral",
		"episode.settled_flop",
		"episode.motif.town",
		"episode.bluff_caught",
		"episode.has_private_opinion",
		"episode.unacknowledged_flop_today",
		"pattern.two_trade_picks",
		"subject.has_record",
		"subject.liked_or_acetate",
		"subject.no_prior_private_opinion",
		"subject.in_person",
		"speaker.they_owe_you",
		"speaker.was_autonomous_now_sheet",
		"episode.appointment_kept",
		"episode.appointment_expired",
	};

	private static readonly HashSet<string> KnownTokens = new(StringComparer.Ordinal) {
		"record", "moved", "total", "units_at_pitch"
	};

	private static readonly Lazy<ExchangeDef[]> Loaded = new(Load);

	private static ExchangeDef[] Load() {
		try {
			string json = FileAccess.GetFileAsString(CatalogPath);
			var pack = JsonSerializer.Deserialize<ExchangePack>(json);
			return pack?.Exchanges?.Where(e => e != null && !string.IsNullOrWhiteSpace(e.Id))
				.OrderBy(e => e.Id, StringComparer.Ordinal).ToArray() ?? Array.Empty<ExchangeDef>();
		} catch (Exception ex) {
			GD.PushWarning($"Could not read exchange catalog {CatalogPath}: {ex.Message}");
			return Array.Empty<ExchangeDef>();
		}
	}

	/// <summary>Static validation of the JSON exchange pack (duplicate IDs, unknown predicates, bad tokens, missing returns).</summary>
	internal static List<string> Lint() {
		var errors = new List<string>();
		var all = Loaded.Value;
		var ids = new HashSet<string>(StringComparer.Ordinal);
		foreach (var e in all) {
			if (!ids.Add(e.Id)) errors.Add($"Duplicate exchange id: {e.Id}");
			if (e.Moment is not ("opening_return" or "after_result" or "aside"))
				errors.Add($"Invalid moment '{e.Moment}' on {e.Id}");
			if (e.Lines == null || e.Lines.Count == 0)
				errors.Add($"No lines on {e.Id}");
			if (e.Moment == "aside" && string.IsNullOrWhiteSpace(e.OptionLabel))
				errors.Add($"Missing option_label on aside {e.Id}");
			foreach (var req in e.Requires ?? new()) {
				if (!KnownPredicates.Contains(req))
					errors.Add($"Unknown predicate '{req}' on {e.Id}");
			}
			foreach (var line in e.Lines ?? new()) {
				if (line == null || line.Count != 2 || line[0] is not ("dj" or "player" or "direction"))
					errors.Add($"Malformed line entry on {e.Id}");
				else CheckTokens(e.Id, line[1], errors);
			}
			if (e.OptionLabel != null) CheckTokens(e.Id, e.OptionLabel, errors);
		}
		foreach (var e in all) {
			foreach (var ret in e.Returns ?? new())
				if (!ids.Contains(ret)) errors.Add($"Missing return target '{ret}' referenced by {e.Id}");
		}
		return errors;
	}

	private static void CheckTokens(string id, string text, List<string> errors) {
		foreach (Match m in Token.Matches(text))
			if (!KnownTokens.Contains(m.Groups[1].Value))
				errors.Add($"Unknown token '{{{m.Groups[1].Value}}}' on {id}");
	}

	private static bool Meets(string predicate, ExchangeSnapshot s, RolodexEntry.CallEpisode ep) => predicate switch {
		"delivery.performs" => s.DeliveryId == "performs",
		"move.suit_numbers_honest" => s.HonestSuitNumbers,
		"result.added_to_rotation" => s.AddedToRotation,
		"units.small_town_range" => s.UnitsTotal is >= 201 and <= 999,
		"episode.settled_hit" => ep is { settled: true } && ep.outcomeOrdinal == (int)CallOutcomeKind.FavorGranted,
		"episode.settled_neutral" => ep is { settled: true } && ep.outcomeOrdinal == (int)CallOutcomeKind.None,
		"episode.settled_flop" => ep is { settled: true } && ep.outcomeOrdinal == (int)CallOutcomeKind.PitchPassed,
		"episode.motif.town" => ep?.motifId == "town",
		"episode.bluff_caught" => ep is { bluffCaught: true, acknowledged: false },
		"episode.has_private_opinion" => s.HasPriorPrivateOpinion,
		"episode.unacknowledged_flop_today" => s.UnacknowledgedFlopThisCall,
		"pattern.two_trade_picks" => s.TradePickCount >= 2,
		"subject.has_record" => s.HasRecord,
		"subject.liked_or_acetate" => s.LikedOrAcetate,
		"subject.no_prior_private_opinion" => !s.HasPriorPrivateOpinion,
		"subject.in_person" => s.InPerson,
		"speaker.they_owe_you" => s.TheyOweYou,
		"speaker.was_autonomous_now_sheet" => s.WasAutonomousNowSheet,
		"episode.appointment_kept" => ep is { acknowledged: false, motifId: "appointment_kept" },
		"episode.appointment_expired" => ep is { acknowledged: false, motifId: "appointment_expired" },
		_ => false, // fail closed
	};

	private static string Format(string template, ExchangeSnapshot s, RolodexEntry.CallEpisode ep) {
		if (string.IsNullOrEmpty(template)) return template;
		long moved = ep?.movedUnits ?? 0;
		long total = ep != null && ep.unitsDisclosed > 0 ? ep.unitsDisclosed : s.UnitsTotal;
		long atPitch = ep?.unitsAtPitch ?? 0;
		string record = ep?.recordId != null && s.RecordTitle != null ? s.RecordTitle(ep.recordId) : "";
		return Token.Replace(template, m => m.Groups[1].Value switch {
			"record" => record,
			"moved" => moved.ToString("N0"),
			"total" => total.ToString("N0"),
			"units_at_pitch" => atPitch.ToString("N0"),
			_ => m.Value,
		});
	}

	private static RealizedExchange Realize(ExchangeDef e, ExchangeSnapshot s, RolodexEntry.CallEpisode ep) {
		var lines = e.Lines.Select(pair => new RealizedLine(pair[0], Format(pair[1], s, ep))).ToList();
		return new RealizedExchange(e.Id, e.Family ?? e.Id, e.Allowance, e.Remember,
			Format(e.OptionLabel, s, ep), e.OptionSub, ep?.eventId, lines);
	}

	private static bool Allowed(ExchangeDef e, ExchangeSnapshot s) =>
		e.Allowance != "once_per_career" || s.OnceOnlyUsed == null || !s.OnceOnlyUsed.Contains(e.Family ?? e.Id);

	/// <summary>Select the single highest-priority after-result exchange (e.g., imaginary town seed).</summary>
	internal static RealizedExchange SelectAfterResult(ExchangeSnapshot s) {
		var match = Loaded.Value
			.Where(e => e.Moment == "after_result" && Allowed(e, s) && e.Requires.All(r => Meets(r, s, null)))
			.OrderByDescending(e => e.Requires.Count)
			.ThenBy(e => e.Id, StringComparer.Ordinal)
			.FirstOrDefault();
		return match == null ? null : Realize(match, s, null);
	}

	/// <summary>Select the single highest-priority opening return (settled stake motif -> general stake -> caught bluff -> pattern).</summary>
	internal static RealizedExchange SelectOpeningReturn(ExchangeSnapshot s) {
		var eps = s.Episodes ?? Array.Empty<RolodexEntry.CallEpisode>();
		// Priority 1: unacknowledged settled stakes (motif-specific first)
		var settled = eps.LastOrDefault(ep => ep.settled && !ep.acknowledged);
		if (settled != null) {
			var match = Loaded.Value
				.Where(e => e.Moment == "opening_return" && Allowed(e, s) && e.Requires.All(r => Meets(r, s, settled)))
				.OrderByDescending(e => e.Requires.Count)
				.ThenBy(e => e.Id, StringComparer.Ordinal)
				.FirstOrDefault();
			if (match != null) return Realize(match, s, settled);
		}
		// Priority 2: unacknowledged caught bluff
		var bluff = eps.LastOrDefault(ep => ep.bluffCaught && !ep.acknowledged);
		if (bluff != null) {
			var match = Loaded.Value
				.Where(e => e.Moment == "opening_return" && Allowed(e, s) && e.Requires.All(r => Meets(r, s, bluff)))
				.OrderByDescending(e => e.Requires.Count)
				.ThenBy(e => e.Id, StringComparer.Ordinal)
				.FirstOrDefault();
			if (match != null) return Realize(match, s, bluff);
		}
		// Priority 3: kept or missed in-person appointment
		var appt = eps.LastOrDefault(ep => !ep.acknowledged && ep.motifId is "appointment_kept" or "appointment_expired");
		if (appt != null) {
			var match = Loaded.Value
				.Where(e => e.Moment == "opening_return" && Allowed(e, s) && e.Requires.All(r => Meets(r, s, appt)))
				.OrderByDescending(e => e.Requires.Count)
				.ThenBy(e => e.Id, StringComparer.Ordinal)
				.FirstOrDefault();
			if (match != null) return Realize(match, s, appt);
		}
		// Priority 4: Boss Radio conversion notice (formerly gave direct spin, now runs off the sheet)
		if (s.WasAutonomousNowSheet && !eps.Any(ep => ep.motifId == "boss_conversion")) {
			var match = Loaded.Value.FirstOrDefault(e => e.Id == "conversion.boss_radio.v1" && Allowed(e, s));
			if (match != null) return Realize(match, s, null);
		}
		// Priority 5: repeated pattern recognition (two trade picks without an existing trade_pick motif ack)
		if (s.TradePickCount >= 2 && !eps.Any(ep => ep.motifId == "trade_pick")) {
			var match = Loaded.Value
				.Where(e => e.Moment == "opening_return" && Allowed(e, s) && e.Requires.All(r => Meets(r, s, null)))
				.OrderByDescending(e => e.Requires.Count)
				.ThenBy(e => e.Id, StringComparer.Ordinal)
				.FirstOrDefault();
			if (match != null) return Realize(match, s, null);
		}
		// Priority 6: spendable favor due
		if (s.TheyOweYou && !eps.Any(ep => ep.motifId == "favor_due_opening")) {
			var match = Loaded.Value.FirstOrDefault(e => e.Id == "favor.due.opening.v1" && Allowed(e, s));
			if (match != null) return Realize(match, s, null);
		}
		// Priority 7: first face-to-face lobby visit with this DJ
		if (s.InPerson && !eps.Any(ep => ep.motifId == "face_to_face")) {
			var match = Loaded.Value.FirstOrDefault(e => e.Id == "inperson.first_face.v1" && Allowed(e, s));
			if (match != null) return Realize(match, s, null);
		}
		return null;
	}

	/// <summary>Select at most one optional aside turn for the current stage (zero time, zero persuasion bonus).</summary>
	internal static RealizedExchange SelectAside(ExchangeSnapshot s) {
		if (s.AsideUsed) return null;
		var eps = s.Episodes ?? Array.Empty<RolodexEntry.CallEpisode>();
		var lastSettled = eps.LastOrDefault(ep => ep.settled);
		var match = Loaded.Value
			.Where(e => e.Moment == "aside" && Allowed(e, s) && e.Requires.All(r => Meets(r, s, lastSettled)))
			.OrderByDescending(e => e.Id == "aside.flop_disclosure.v1" && s.UnacknowledgedFlopThisCall ? 1 : 0)
			.ThenByDescending(e => e.Requires.Count)
			.ThenBy(e => e.Id, StringComparer.Ordinal)
			.FirstOrDefault();
		return match == null ? null : Realize(match, s, lastSettled);
	}
}
