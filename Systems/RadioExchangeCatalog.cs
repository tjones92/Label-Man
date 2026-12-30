using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

/// <summary>
/// Data-driven exchanges with a future (<c>Data/radio_exchange_lines.json</c>).
/// Pure, deterministic, zero global RNG draws. Evaluates only immutable snapshots and never mutates sim state.
/// </summary>
internal static class RadioExchangeCatalog {
	private const string CatalogPath = "res://Data/radio_exchange_lines.json";

	internal sealed class ExchangeDef : IExchangeDef {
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
		[JsonIgnore] public IEnumerable<string> Texts => (Lines ?? new()).Where(l => l?.Count == 2).Select(l => l[1]).Append(OptionLabel);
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
		bool HeardAndLiked,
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

	private static readonly HashSet<string> KnownMoments = new(StringComparer.Ordinal) { "opening_return", "after_result", "aside" };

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
		"episode.private_opinion_stands",
		"episode.unacknowledged_flop_today",
		"pattern.two_trade_picks",
		"subject.has_record",
		"subject.heard_and_liked",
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

	private static readonly Lazy<ExchangeDef[]> Loaded = new(() => ExchangeCore.Load<ExchangeDef>(CatalogPath));

	/// <summary>Static validation of the JSON exchange pack (duplicate IDs, unknown predicates, bad tokens, missing returns).</summary>
	internal static List<string> Lint() {
		var all = Loaded.Value;
		var errors = ExchangeCore.Lint(all, KnownMoments, KnownPredicates, KnownTokens);
		var ids = all.Select(e => e.Id).ToHashSet(StringComparer.Ordinal);
		foreach (var e in all) {
			if (e.Lines == null || e.Lines.Count == 0) errors.Add($"No lines on {e.Id}");
			if (e.Moment == "aside" && string.IsNullOrWhiteSpace(e.OptionLabel)) errors.Add($"Missing option_label on aside {e.Id}");
			foreach (var line in e.Lines ?? new())
				if (line == null || line.Count != 2 || line[0] is not ("dj" or "player" or "direction")) errors.Add($"Malformed line entry on {e.Id}");
			foreach (var ret in e.Returns ?? new())
				if (!ids.Contains(ret)) errors.Add($"Missing return target '{ret}' referenced by {e.Id}");
		}
		return errors;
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
		"episode.private_opinion_stands" => OpinionStands(s, ep),
		"episode.unacknowledged_flop_today" => s.UnacknowledgedFlopThisCall,
		"pattern.two_trade_picks" => s.TradePickCount >= 2,
		"subject.has_record" => s.HasRecord,
		"subject.heard_and_liked" => s.HeardAndLiked,
		"subject.no_prior_private_opinion" => !s.HasPriorPrivateOpinion,
		"subject.in_person" => s.InPerson,
		"speaker.they_owe_you" => s.TheyOweYou,
		"speaker.was_autonomous_now_sheet" => s.WasAutonomousNowSheet,
		"episode.appointment_kept" => ep is { acknowledged: false, motifId: "appointment_kept" },
		"episode.appointment_expired" => ep is { acknowledged: false, motifId: "appointment_expired" },
		_ => false, // fail closed
	};

	private static string Format(string template, ExchangeSnapshot s, RolodexEntry.CallEpisode ep) {
		long moved = ep?.movedUnits ?? 0;
		long total = ep != null && ep.unitsDisclosed > 0 ? ep.unitsDisclosed : s.UnitsTotal;
		long atPitch = ep?.unitsAtPitch ?? 0;
		string record = ep?.recordId != null && s.RecordTitle != null ? s.RecordTitle(ep.recordId) : "";
		return ExchangeCore.Fill(template, token => token switch {
			"record" => record,
			"moved" => moved.ToString("N0"),
			"total" => total.ToString("N0"),
			"units_at_pitch" => atPitch.ToString("N0"),
			_ => null,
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

	/// <summary>The most specific opening return that is actually about the thing being returned to. Without the
	/// <paramref name="about"/> test, an unrelated one-requirement opening ties with the real one and wins on its ID.</summary>
	private static RealizedExchange OpeningAbout(ExchangeSnapshot s, RolodexEntry.CallEpisode ep, params string[] about) {
		var match = Loaded.Value
			.Where(e => e.Moment == "opening_return" && Allowed(e, s) && e.Requires.Any(r => about.Contains(r)) &&
				e.Requires.All(r => Meets(r, s, ep)))
			.OrderByDescending(e => e.Requires.Count)
			.ThenBy(e => e.Id, StringComparer.Ordinal)
			.FirstOrDefault();
		return match == null ? null : Realize(match, s, ep);
	}

	/// <summary>Select the single highest-priority opening return (settled stake motif -> general stake -> caught bluff -> pattern).</summary>
	internal static RealizedExchange SelectOpeningReturn(ExchangeSnapshot s) {
		var eps = s.Episodes ?? Array.Empty<RolodexEntry.CallEpisode>();
		// Priority 1: unacknowledged settled stakes (motif-specific first)
		var settled = eps.LastOrDefault(ep => ep.settled && !ep.acknowledged);
		if (settled != null && OpeningAbout(s, settled, "episode.settled_hit", "episode.settled_neutral", "episode.settled_flop") is { } stake)
			return stake;
		// Priority 2: unacknowledged caught bluff
		var bluff = eps.LastOrDefault(ep => ep.bluffCaught && !ep.acknowledged);
		if (bluff != null && OpeningAbout(s, bluff, "episode.bluff_caught") is { } caught) return caught;
		// Priority 3: kept or missed in-person appointment
		var appt = eps.LastOrDefault(ep => !ep.acknowledged && ep.motifId is "appointment_kept" or "appointment_expired");
		if (appt != null && OpeningAbout(s, appt, "episode.appointment_kept", "episode.appointment_expired") is { } appointment)
			return appointment;
		// Priority 4: Boss Radio conversion notice (formerly gave direct spin, now runs off the sheet)
		if (s.WasAutonomousNowSheet && !eps.Any(ep => ep.motifId == "boss_conversion") &&
			OpeningAbout(s, null, "speaker.was_autonomous_now_sheet") is { } conversion) return conversion;
		// Priority 5: repeated pattern recognition (two trade picks without an existing trade_pick motif ack)
		if (s.TradePickCount >= 2 && !eps.Any(ep => ep.motifId == "trade_pick") &&
			OpeningAbout(s, null, "pattern.two_trade_picks") is { } pattern) return pattern;
		// Priority 6: spendable favor due
		if (s.TheyOweYou && !eps.Any(ep => ep.motifId == "favor_due_opening") &&
			OpeningAbout(s, null, "speaker.they_owe_you") is { } favor) return favor;
		// Priority 7: first face-to-face lobby visit with this DJ
		if (s.InPerson && !eps.Any(ep => ep.motifId == "face_to_face") &&
			OpeningAbout(s, null, "subject.in_person") is { } face) return face;
		return null;
	}

	/// <summary>Select at most one optional aside turn for the current stage (zero time, zero persuasion bonus).
	/// An aside that looks back is about one settled pitch, the latest that satisfies it; the others are about today's record.</summary>
	internal static RealizedExchange SelectAside(ExchangeSnapshot s) {
		if (s.AsideUsed) return null;
		var eps = s.Episodes ?? Array.Empty<RolodexEntry.CallEpisode>();
		return Loaded.Value
			.Where(e => e.Moment == "aside" && Allowed(e, s))
			.Select(e => {
				bool looksBack = e.Requires.Any(r => r.StartsWith("episode.", StringComparison.Ordinal));
				var ep = looksBack ? eps.LastOrDefault(x => x.settled && e.Requires.All(r => Meets(r, s, x))) : null;
				return (def: e, ep, ok: looksBack ? ep != null : e.Requires.All(r => Meets(r, s, null)));
			})
			.Where(x => x.ok)
			.OrderByDescending(x => x.def.Id == "aside.flop_disclosure.v1" && s.UnacknowledgedFlopThisCall ? 1 : 0)
			.ThenByDescending(x => x.def.Requires.Count)
			.ThenBy(x => x.def.Id, StringComparer.Ordinal)
			.Select(x => Realize(x.def, s, x.ep))
			.FirstOrDefault();
	}

	/// <summary>He gave a private opinion of this same record before the pitch settled, and hasn't been asked about it since.</summary>
	private static bool OpinionStands(ExchangeSnapshot s, RolodexEntry.CallEpisode ep) {
		if (string.IsNullOrEmpty(ep?.recordId) || s.Episodes == null) return false;
		var eps = s.Episodes;
		bool given = false;
		foreach (var x in eps) {
			if (ReferenceEquals(x, ep)) break;
			if (x.motifId == "private_opinion" && x.recordId == ep.recordId) { given = true; break; }
		}
		return given && !eps.Any(x => x.motifId == "private_opinion_return" && x.recordId == ep.recordId);
	}
}
