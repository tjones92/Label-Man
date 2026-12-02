using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// --advance-orders-sell-through: dealers size a single's advance orders to what its followers will actually buy.
/// <para>
/// MediaAtmosphereService.StockAdvanceOrders stocked a followed act's single with the followers' whole three-week
/// intent, but the singles purse then clears only part of every title's serviceable intent (10-30% a region in 1960),
/// fans' included. A followed act's single was left holding several times the copies it could sell: in the
/// 2026-12-01 group-fandom A/B a 188k book was stocked in full and the record sold 33k. A shelf that never empties
/// raises no unmet demand, and unmet demand is what the breakout pass reads, so a large following stocked its own
/// record out of a climb (with no advance stock at all, opening star groups' singles reached the Top 10 at 44%
/// against 24%). With the switch on, a single's advance copies in a region are the followers' intent times that
/// region's singles sell-through in the last clearing (cleared / serviceable single units), the rate a dealer sees
/// on his own reorder sheets. LP advance orders are unchanged: a fan's LP purchase displaces another buyer rather
/// than being rationed. Off: the whole intent is stocked, as before, and nothing is recorded.
/// </para>
/// </summary>
public static class AdvanceOrderSellThrough {
	public const string Switch = "--advance-orders-sell-through";
	/// <summary>Before any clearing has been seen in a region (prewarm clears first, so only in checks): the 1960 median.</summary>
	public const float Fallback = 0.15f;
	private static bool configured;
	public static bool Enabled { get; private set; }

	public static void Configure(IEnumerable<string> arguments) {
		if (configured) return;
		var args = (arguments ?? Array.Empty<string>()).ToArray();
		Enabled = args.Contains(Switch) && !args.Contains("--no-advance-orders-sell-through");
		configured = true;
	}

	internal static void SetForChecks(bool enabled) { configured = true; Enabled = enabled; }

	/// <summary>Share of a region's serviceable single intent that cleared, in [0, 1]; null when nothing was serviceable.</summary>
	internal static float? Rate(float clearedSingleUnits, float serviceableSingleIntent) =>
		serviceableSingleIntent > 0f ? Math.Clamp(clearedSingleUnits / serviceableSingleIntent, 0f, 1f) : null;
}
