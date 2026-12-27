using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Godot;

/// <summary>
/// Data-driven Record Shop exchange catalog (<c>Data/record_shop_exchange_lines.json</c>).
/// Covers both phone stock checks (<c>stock_call</c>) and in-person counter moments
/// (<c>counter_visit</c>, <c>counter_pitch_yes</c>, <c>counter_pitch_no</c>, <c>counter_consign</c>,
/// <c>counter_service</c>, <c>counter_airplay</c>). Pure, deterministic, zero global RNG draws.
/// </summary>
internal static class RecordShopExchangeCatalog {
	private const string CatalogPath = "res://Data/record_shop_exchange_lines.json";
	internal const int RecentCap = 8;

	internal sealed class ExchangePack {
		[JsonPropertyName("exchanges")] public List<ExchangeDef> Exchanges { get; set; } = new();
	}

	internal sealed class ExchangeDef {
		[JsonPropertyName("id")] public string Id { get; set; }
		[JsonPropertyName("moment")] public string Moment { get; set; }
		[JsonPropertyName("family")] public string Family { get; set; }
		[JsonPropertyName("allowance")] public string Allowance { get; set; }
		[JsonPropertyName("priority")] public int Priority { get; set; }
		[JsonPropertyName("requires")] public List<string> Requires { get; set; } = new();
		[JsonPropertyName("line")] public string Line { get; set; }
	}

	internal sealed record RealizedShopExchange(string Id, string Family, string Allowance, string Line);

	internal sealed record ShopExchangeSnapshot(
		string StopId,
		bool HypeBurned,
		bool IsFirstReport,
		PlayerDesk.ShopStockReport PreviousReport,
		PlayerDesk.ShopStockReport CurrentReport,
		string AirplayPassRecordId,
		string AirplayPassCallsign,
		string KnownReporterCallsign,
		IReadOnlyList<string> RecentLineIds,
		IReadOnlyCollection<string> OnceOnlyUsed,
		Func<string, string> RecordTitle,
		string Moment = "stock_call",
		bool Specialist = false,
		string FocusRecordId = null,
		string PassCode = null,
		int PlacedNow = 0,
		int TopUpNow = 0,
		float CollectedNow = 0f,
		bool AfterCodPass = false);

	private sealed record FocusRecord(string RecordId, int Remaining, int Moved);

	private static readonly Regex Token = new(@"\{([a-z_]+)\}", RegexOptions.CultureInvariant);

	private static readonly HashSet<string> KnownMoments = new(StringComparer.Ordinal) {
		"stock_call", "counter_visit", "counter_pitch_yes", "counter_pitch_no",
		"counter_consign", "counter_service", "counter_airplay"
	};

	private static readonly HashSet<string> KnownPredicates = new(StringComparer.Ordinal) {
		"shop.hype_burned",
		"shop.balance_due",
		"shop.known_reporter",
		"shop.specialist",
		"shop.generalist",
		"stock.first_report",
		"stock.has_any",
		"stock.empty",
		"stock.return_requested",
		"stock.sold_out_since_last",
		"stock.moved_down",
		"pass.airplay_now_spinning",
		"pass.airplay",
		"pass.fit",
		"pass.access",
		"counter.after_cod_pass",
		"counter.topup",
		"counter.collected",
	};

	private static readonly HashSet<string> KnownTokens = new(StringComparer.Ordinal) {
		"record", "remaining", "moved", "total", "balance", "callsign", "placed"
	};

	private static readonly Lazy<ExchangeDef[]> Loaded = new(Load);

	private static ExchangeDef[] Load() {
		try {
			string json = FileAccess.GetFileAsString(CatalogPath);
			var pack = JsonSerializer.Deserialize<ExchangePack>(json);
			return pack?.Exchanges?.Where(e => e != null && !string.IsNullOrWhiteSpace(e.Id))
				.OrderBy(e => e.Id, StringComparer.Ordinal).ToArray() ?? Array.Empty<ExchangeDef>();
		} catch (Exception ex) {
			GD.PushWarning($"Could not read record shop exchange catalog {CatalogPath}: {ex.Message}");
			return Array.Empty<ExchangeDef>();
		}
	}

	internal static List<string> Lint() {
		var errors = new List<string>();
		var all = Loaded.Value;
		if (all.Length == 0) errors.Add("No exchanges loaded from record shop catalog.");
		var ids = new HashSet<string>(StringComparer.Ordinal);
		foreach (var e in all) {
			if (!ids.Add(e.Id)) errors.Add($"Duplicate shop exchange id: {e.Id}");
			string moment = string.IsNullOrEmpty(e.Moment) ? "stock_call" : e.Moment;
			if (!KnownMoments.Contains(moment))
				errors.Add($"Invalid moment '{moment}' on {e.Id}");
			if (e.Allowance is not ("repeatable" or "once_per_shop"))
				errors.Add($"Invalid allowance '{e.Allowance}' on {e.Id}");
			if (string.IsNullOrWhiteSpace(e.Line))
				errors.Add($"Empty line on {e.Id}");
			else CheckTokens(e.Id, e.Line, errors);
			foreach (var req in e.Requires ?? new())
				if (!KnownPredicates.Contains(req))
					errors.Add($"Unknown predicate '{req}' on {e.Id}");
		}
		return errors;
	}

	private static void CheckTokens(string id, string text, List<string> errors) {
		foreach (Match m in Token.Matches(text))
			if (!KnownTokens.Contains(m.Groups[1].Value))
				errors.Add($"Unknown token '{{{m.Groups[1].Value}}}' on {id}");
	}

	private static FocusRecord FindReturn(ShopExchangeSnapshot s) {
		var cur = s.CurrentReport?.Records;
		if (cur == null) return null;
		var pair = cur.Where(p => p.Value.ReturnRequested)
			.OrderBy(p => p.Key, StringComparer.Ordinal).FirstOrDefault();
		return pair.Key == null ? null : new(pair.Key, pair.Value.Remaining, 0);
	}

	private static FocusRecord FindSoldOut(ShopExchangeSnapshot s) {
		var prev = s.PreviousReport?.Records;
		var cur = s.CurrentReport?.Records;
		if (prev == null || cur == null) return null;
		foreach (var p in prev.OrderBy(x => x.Key, StringComparer.Ordinal)) {
			if (p.Value.Remaining <= 0) continue;
			int now = cur.TryGetValue(p.Key, out var lot) ? lot.Remaining : 0;
			if (now == 0) return new(p.Key, 0, p.Value.Remaining);
		}
		return null;
	}

	private static FocusRecord FindMovedDown(ShopExchangeSnapshot s) {
		var prev = s.PreviousReport?.Records;
		var cur = s.CurrentReport?.Records;
		if (prev == null || cur == null) return null;
		FocusRecord best = null;
		foreach (var p in prev.OrderBy(x => x.Key, StringComparer.Ordinal)) {
			if (!cur.TryGetValue(p.Key, out var lot)) continue;
			int delta = p.Value.Remaining - lot.Remaining;
			if (delta > 0 && lot.Remaining > 0 && (best == null || delta > best.Moved))
				best = new(p.Key, lot.Remaining, delta);
		}
		return best;
	}

	private static bool Meets(string predicate, ShopExchangeSnapshot s,
		int total, float balance, FocusRecord ret, FocusRecord soldOut, FocusRecord moved) => predicate switch {
		"shop.hype_burned" => s.HypeBurned,
		"shop.balance_due" => balance > 0.5f,
		"shop.known_reporter" => !string.IsNullOrEmpty(s.KnownReporterCallsign),
		"shop.specialist" => s.Specialist,
		"shop.generalist" => !s.Specialist,
		"stock.first_report" => s.IsFirstReport,
		"stock.has_any" => total > 0,
		"stock.empty" => total == 0,
		"stock.return_requested" => ret != null,
		"stock.sold_out_since_last" => soldOut != null,
		"stock.moved_down" => moved != null,
		"pass.airplay_now_spinning" => !string.IsNullOrEmpty(s.AirplayPassRecordId) && !string.IsNullOrEmpty(s.AirplayPassCallsign),
		"pass.airplay" => s.PassCode == "airplay",
		"pass.fit" => s.PassCode == "fit",
		"pass.access" => s.PassCode == "access",
		"counter.after_cod_pass" => s.AfterCodPass,
		"counter.topup" => s.TopUpNow > 0,
		"counter.collected" => s.CollectedNow > 0.5f,
		_ => false, // fail closed
	};

	private static string OnceKey(string stopId, ExchangeDef e) => $"shop:{stopId}:{e.Family ?? e.Id}";

	private static bool Allowed(ExchangeDef e, ShopExchangeSnapshot s) =>
		e.Allowance != "once_per_shop" || s.OnceOnlyUsed == null || !s.OnceOnlyUsed.Contains(OnceKey(s.StopId, e));

	private static string Format(ExchangeDef e, ShopExchangeSnapshot s,
		int total, float balance, FocusRecord ret, FocusRecord soldOut, FocusRecord moved) {
		FocusRecord focus = e.Requires.Contains("stock.return_requested") ? ret
			: e.Requires.Contains("stock.sold_out_since_last") ? soldOut
			: e.Requires.Contains("stock.moved_down") ? moved
			: null;
		string recId = e.Requires.Contains("pass.airplay_now_spinning") ? s.AirplayPassRecordId
			: focus?.RecordId ?? s.FocusRecordId;
		string recTitle = !string.IsNullOrEmpty(recId) && s.RecordTitle != null ? $"“{s.RecordTitle(recId)}”" : "your record";
		string callsign = e.Requires.Contains("pass.airplay_now_spinning") ? s.AirplayPassCallsign : s.KnownReporterCallsign;
		int placed = s.TopUpNow > 0 ? s.TopUpNow : s.PlacedNow;
		float money = s.CollectedNow > 0.5f ? s.CollectedNow : balance;
		return Token.Replace(e.Line, m => m.Groups[1].Value switch {
			"record" => recTitle,
			"remaining" => (focus?.Remaining ?? total).ToString("N0"),
			"moved" => (focus?.Moved ?? 0).ToString("N0"),
			"total" => total.ToString("N0"),
			"placed" => placed.ToString("N0"),
			"balance" => $"${money:F2}",
			"callsign" => callsign ?? "",
			_ => m.Value,
		});
	}

	internal static RealizedShopExchange Select(ShopExchangeSnapshot s) {
		string targetMoment = string.IsNullOrEmpty(s.Moment) ? "stock_call" : s.Moment;
		int total = s.CurrentReport?.Records?.Values.Sum(lot => lot.Remaining) ?? 0;
		float balance = s.CurrentReport?.Balance ?? 0f;
		var ret = FindReturn(s);
		var soldOut = FindSoldOut(s);
		var moved = FindMovedDown(s);
		var recent = s.RecentLineIds ?? Array.Empty<string>();
		var candidates = Loaded.Value
			.Where(e => (string.IsNullOrEmpty(e.Moment) ? "stock_call" : e.Moment) == targetMoment)
			.Where(e => Allowed(e, s) && e.Requires.All(r => Meets(r, s, total, balance, ret, soldOut, moved)))
			.ToList();
		if (candidates.Count == 0) return null;

		int RecencyTier(ExchangeDef e) {
			if (!recent.Contains(e.Id) && !recent.Contains("fam:" + (e.Family ?? e.Id))) return 0;
			if (!recent.Contains(e.Id)) return 1;
			return 2;
		}

		// Pick highest priority first, then rotate away from recently spoken line/family IDs deterministically.
		var chosen = candidates
			.OrderByDescending(e => e.Priority)
			.ThenBy(RecencyTier)
			.ThenBy(e => e.Id, StringComparer.Ordinal)
			.First();
		return new RealizedShopExchange(
			chosen.Id, chosen.Family ?? chosen.Id, chosen.Allowance,
			Format(chosen, s, total, balance, ret, soldOut, moved));
	}

	internal static void RecordExposure(List<string> recent, List<string> onceOnly, string stopId, RealizedShopExchange realized) {
		if (realized == null) return;
		if (recent != null) {
			recent.Remove(realized.Id);
			recent.Add(realized.Id);
			string fam = "fam:" + realized.Family;
			recent.Remove(fam);
			recent.Add(fam);
			while (recent.Count > RecentCap) recent.RemoveAt(0);
		}
		if (realized.Allowance == "once_per_shop" && onceOnly != null) {
			string key = OnceKey(stopId, new ExchangeDef { Id = realized.Id, Family = realized.Family });
			if (!onceOnly.Contains(key)) onceOnly.Add(key);
		}
	}
}
