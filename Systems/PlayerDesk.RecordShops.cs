using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class PlayerDesk {
	public enum ShopRepertoire { Popular, RhythmAndBlues, Country, Jazz, Folk, Gospel, Latin, Classical }

	public readonly record struct ShopStockCount(int Remaining, int Placed, bool ReturnRequested);

	public sealed class ShopStockReport {
		public Dictionary<string, ShopStockCount> Records { get; set; } = new(StringComparer.Ordinal);
		public float Balance { get; set; }
		public int? ObservedDay { get; set; }
	}

	private static void LearnShopStock(PlayerStop shop) {
		if (shop?.Kind != StopKind.Shop) return;
		shop.StockReport = new ShopStockReport {
			Records = shop.OnHand.ToDictionary(pair => pair.Key,
				pair => new ShopStockCount(pair.Value.Remaining, pair.Value.Placed, pair.Value.ReturnRequested), StringComparer.Ordinal),
			Balance = shop.OpenBalance,
			ObservedDay = LocalSceneRoomService.Day(TimeManager.Instance.CurrentDate)
		};
	}

	internal static IEnumerable<KeyValuePair<string, ShopStockCount>> ReportedCounterStock(PlayerStop stop) =>
		stop.Kind == StopKind.Shop
			? stop.StockReport?.Records ?? Enumerable.Empty<KeyValuePair<string, ShopStockCount>>()
			: stop.OnHand.Select(pair => KeyValuePair.Create(pair.Key, new ShopStockCount(pair.Value.Remaining, pair.Value.Placed, pair.Value.ReturnRequested)));

	internal static float ReportedCounterBalance(PlayerStop stop) =>
		stop.Kind == StopKind.Shop ? stop.StockReport?.Balance ?? 0f : stop.OpenBalance;

	internal const int ShopStockCallMinutes = 15;
	public const int MeetClerkMinutes = 15;

	internal string ShopStockCallBlocked() {
		if (Label == null || IsGameOver || !AtHome || !IsAtTownStop(TownOffice))
			return "Call from your label's office.";
		if (NowMinute < RingMorningFrom || NowMinute >= RingAfternoonFrom + RingAfternoonSpan)
			return "The shop takes calls from 9 AM to 5 PM.";
		if (!BusinessOpen(ShopStockCallMinutes, out string closed)) return closed;
		return TimeManager.Instance?.CanAffordMinutes(ShopStockCallMinutes) == true ? null : "Not enough time left today.";
	}

	internal float ShopStockCallToll(string stopId) => OfficeTollTo(GetStop(stopId)?.CityId, ShopStockCallMinutes);

	internal bool CallShopForStock(string stopId, out string message) {
		var shop = GetStop(stopId);
		if (shop?.Kind != StopKind.Shop) { message = "No such record shop."; return false; }
		message = ShopStockCallBlocked();
		if (message != null) return false;
		float toll = ShopStockCallToll(stopId);
		int day = SceneDay;
		if (!TakeOfficePhoneTime(ShopStockCallMinutes)) { message = "The stock call needs a free line and time at the desk."; return false; }
		if (toll > 0f) Office.Tolls.Add(new(shop.DisplayName, null, "Owner", day, ShopStockCallMinutes, toll));
		var prevReport = shop.StockReport == null ? null : new ShopStockReport {
			Records = new Dictionary<string, ShopStockCount>(shop.StockReport.Records, StringComparer.Ordinal),
			Balance = shop.StockReport.Balance,
			ObservedDay = shop.StockReport.ObservedDay
		};
		LearnShopStock(shop);
		string airplayRec = null, airplayCallsign = null;
		foreach (string rid in shop.AirplayPassRecordIds.OrderBy(r => r, StringComparer.Ordinal)) {
			if (!shop.PassedRecordIds.Contains(rid)) continue;
			string cs = ConfirmedLocalSpinCallsign(shop, rid);
			if (cs != null) { airplayRec = rid; airplayCallsign = cs; break; }
		}
		string knownReporter = KnowsWhoReports(shop.StopId)
			? shop.ReportsToStationIds
				.Select(sid => ChartManager.Instance?.GetRadioStation(sid)?.callsign)
				.FirstOrDefault(cs => !string.IsNullOrEmpty(cs))
			: null;
		var realized = RecordShopExchangeCatalog.Select(new RecordShopExchangeCatalog.ShopExchangeSnapshot(
			StopId: shop.StopId,
			HypeBurned: shop.HypeBurned,
			IsFirstReport: prevReport == null,
			PreviousReport: prevReport,
			CurrentReport: shop.StockReport,
			AirplayPassRecordId: airplayRec,
			AirplayPassCallsign: airplayCallsign,
			KnownReporterCallsign: knownReporter,
			RecentLineIds: shop.RecentDialogueIds,
			OnceOnlyUsed: Office.OnceOnlyDialogueIds,
			RecordTitle: TitleForRecord));
		if (realized != null) {
			RecordShopExchangeCatalog.RecordExposure(shop.RecentDialogueIds, Office.OnceOnlyDialogueIds, shop.StopId, realized);
			shop.LastStockLine = realized.Line;
			shop.LastStockLineDay = day;
		}
		var titles = shop.StockReport.Records.Where(pair => pair.Value.Remaining > 0)
			.Select(pair => $"“{TitleForRecord(pair.Key)}” × {pair.Value.Remaining:N0}");
		string stock = string.Join(", ", titles);
		string countText = stock.Length == 0 ? $"{shop.DisplayName} has none of your records on the shelf."
			: $"{shop.DisplayName} has {stock} on the shelf.";
		message = realized != null ? $"{countText} — “{realized.Line}”" : countText;
		if (toll > 0f) message += $" ${toll:F2} long distance on the next bill.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	public static bool KnowsRecordShop(PlayerStop shop) => shop.Relationship > 0f || shop.LastVisitWeek > 0;

	public static string ShopWindow(PlayerStop shop) {
		string size = shop.CrowdSize < .33f ? "small" : shop.CrowdSize < .67f ? "medium" : "large";
		return SceneDialogue.RecordShop.Pick(shop.StopId, "window", new Dictionary<string, string> { ["size"] = size }) ?? (size switch {
			"small" => "One narrow window. The clerk can reach the whole singles rack without leaving the till.",
			"medium" => "A row of new 45s in the window, and a steady succession of people at the counter.",
			_ => "Two front windows, a listening counter, and customers waiting for the clerk to look up."
		});
	}

	public static string ShopClerk(PlayerStop shop) {
		string specialty = SceneDialogue.RecordShop.Pick(shop.StopId, "clerk", new Dictionary<string, string> {
			["repertoire"] = shop.Repertoire.ToString()
		});
		string stock = specialty ?? (shop.Repertoire switch {
			ShopRepertoire.RhythmAndBlues => "Rhythm and blues. They already know which side they want when they walk in.",
			ShopRepertoire.Country => "Country. Someone hears a side on the radio on the way to work and asks for it at lunch.",
			ShopRepertoire.Jazz => "Jazz. Most of my regulars come in asking who played on it.",
			ShopRepertoire.Folk => "Folk. A few of them come straight from the coffeehouse and ask for what they just heard.",
			ShopRepertoire.Gospel => "Gospel. I put a few aside for the church crowd every week.",
			ShopRepertoire.Latin => "Latin records. The dancers ask for an orchestra by name.",
			ShopRepertoire.Classical => "Classical. Most of my regulars have a particular performance in mind.",
			_ => "The hit 45s. The school crowd keeps me busy after three."
		});
		return shop.Specialist ? $"“Most of the people who walk in here want one thing. {stock}”"
			: $"“A bit of everything. What do my regulars ask for? {stock}”";
	}

	public bool VisitRecordShop(string stopId, out string message) {
		var shop = GetStop(stopId);
		if (Label == null || IsGameOver || shop?.Kind != StopKind.Shop || shop.CityId != CurrentCityId) {
			message = "You have to be in town to call on that shop.";
			return false;
		}
		if (KnowsRecordShop(shop)) { message = "You've already met the clerk."; return false; }
		if (!RequireErrand(shop.StopId, MeetClerkMinutes, out message)) return false;
		SpendErrand(shop.StopId, MeetClerkMinutes);
		TouchStop(shop, 0.025f);
		workedCities.Add(shop.CityId);
		string spoke = SpeakAtShopCounter(shop, "counter_visit");
		message = spoke != null
			? $"You introduced the label at {shop.DisplayName}. — “{spoke}”"
			: $"You introduced the label at {shop.DisplayName}.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>Keeps what the owner just said, so the shop's page can go on showing it until the next visit.</summary>
	private void RememberReply(PlayerStop shop, string line) {
		if (shop?.Kind != StopKind.Shop || string.IsNullOrWhiteSpace(line)) return;
		shop.LastStockLine = line;
		shop.LastStockLineDay = SceneDay;
	}

	internal string SpeakAtShopCounter(PlayerStop shop, string moment, string recordId = null,
			string passCode = null, string airplayCallsign = null,
			int placedNow = 0, int topUpNow = 0, float collectedNow = 0f, bool afterCodPass = false) {
		if (shop?.Kind != StopKind.Shop) return null;
		string knownReporter = KnowsWhoReports(shop.StopId)
			? shop.ReportsToStationIds
				.Select(sid => ChartManager.Instance?.GetRadioStation(sid)?.callsign)
				.FirstOrDefault(cs => !string.IsNullOrEmpty(cs))
			: null;
		var realized = RecordShopExchangeCatalog.Select(new RecordShopExchangeCatalog.ShopExchangeSnapshot(
			StopId: shop.StopId,
			HypeBurned: shop.HypeBurned,
			IsFirstReport: shop.StockReport == null,
			PreviousReport: null,
			CurrentReport: shop.StockReport,
			AirplayPassRecordId: airplayCallsign != null ? recordId : null,
			AirplayPassCallsign: airplayCallsign,
			KnownReporterCallsign: knownReporter,
			RecentLineIds: shop.RecentDialogueIds,
			OnceOnlyUsed: Office.OnceOnlyDialogueIds,
			RecordTitle: TitleForRecord,
			Moment: moment,
			Specialist: shop.Specialist,
			FocusRecordId: recordId,
			PassCode: passCode,
			PlacedNow: placedNow,
			TopUpNow: topUpNow,
			CollectedNow: collectedNow,
			AfterCodPass: afterCodPass));
		if (realized == null) {
			shop.LastStockLine = null;   // nothing said this time: don't leave last visit's words standing as today's
			return null;
		}
		RecordShopExchangeCatalog.RecordExposure(shop.RecentDialogueIds, Office.OnceOnlyDialogueIds, shop.StopId, realized);
		RememberReply(shop, realized.Line);
		return realized.Line;
	}

	public string ShopRecordRead(PlayerStop shop, string recordId) {
		if (!KnowsRecordShop(shop) || EffectiveInstinct(ExecutiveVoice.Street) < 3) return null;
		float fit = ShopCustomerFit(shop, recordId);
		if (fit >= .8f && fit <= 1f) return null;
		string read = SceneDialogue.RecordShop.Pick($"{shop.StopId}|{recordId}", "street_read", new Dictionary<string, string> {
			["fit"] = fit > 1f ? "good" : "poor"
		}) ?? (fit > 1f ? "That's the kind of side this crowd comes in asking for."
			: "The clerk could like it fine and still have nobody to put it in front of.");
		return "The Street: " + read;
	}

	private float ShopCustomerFit(PlayerStop shop, string recordId) => shop?.Kind == StopKind.Shop && !string.IsNullOrEmpty(recordId)
		? ShopCustomerFit(shop, GenreForRecord(recordId)) : 1f;

	/// <summary>A concise pre-placement read for a shop counter: genre fit, COD acceptance odds, and rough pace.</summary>
	internal string ShopFitSummary(PlayerStop shop, string recordId) {
		if (shop?.Kind != StopKind.Shop || string.IsNullOrEmpty(recordId)) return null;
		float fit = ShopCustomerFit(shop, recordId);
		string fitWord = fit > 1.08f ? "strong fit" : fit >= 0.80f ? "fair fit" : "poor fit";
		float access = RetailAccessFactor(shop, recordId);
		float chance = CounterAcceptChance(shop, recordId, access);
		bool placed = shop.OnHand.TryGetValue(recordId, out var lot) && lot.Placed > 0;
		string line = $"Crowd fit: {fitWord} ({GenreNameFormatter.Format(GenreForRecord(recordId))})";
		if (!placed) line += $" · COD odds ~{Mathf.RoundToInt(chance * 100f)}%";
		if (placed && lot.ReturnRequested) line += " · return requested";
		else if (placed) line += $" · {lot.Remaining:N0} on shelf";
		return line;
	}

	internal string CounterPassCode(PlayerStop stop, string recordId, float access) {
		if (stop.Kind != StopKind.Shop) return "airplay";
		return access < .6f && MarketRegion.IsBlackAudienceGenre(GenreForRecord(recordId)) ? "access"
			: ShopCustomerFit(stop, recordId) < .8f ? "fit" : "airplay";
	}

	internal string CounterPassReason(PlayerStop stop, string recordId, float access) {
		if (stop.Kind != StopKind.Shop) return "come back once it's played somewhere";
		string reason = CounterPassCode(stop, recordId, access);
		return SceneDialogue.RecordShop.Pick($"{stop.StopId}|{recordId}", "pass", new Dictionary<string, string> {
			["reason"] = reason
		}) ?? (reason switch {
			"access" => "The owner won't order records for the R&B trade at this counter",
			"fit" => "I don't have the customers for that one",
			_ => "come back once it's played somewhere"
		});
	}

	/// <summary>Returns the callsign of a reporter station in the shop's city actually spinning this record
	/// (never station advocacy).</summary>
	internal string ConfirmedLocalSpinCallsign(PlayerStop stop, string recordId) {
		var chart = ChartManager.Instance;
		if (chart == null || stop == null || string.IsNullOrEmpty(recordId)) return null;
		return chart.AllReporterStations
			.FirstOrDefault(s => s != null && StationCity(s) == stop.CityId && chart.SpinTierOf(s.stationId, recordId) > SpinTier.None)
			?.callsign;
	}

	/// <summary>Follow up on an explicit prior airplay pass once a real local spin exists. Never treats advocacy as airplay,
	/// never invents an order, and keeps access and customer-fit refusals distinct and honest.</summary>
	internal bool CiteAirplayAtShop(string stopId, string recordId, out string message) {
		var stop = GetStop(stopId);
		if (stop?.Kind != StopKind.Shop) { message = "No such record shop."; return false; }
		if (!stop.AirplayPassRecordIds.Contains(recordId) || !stop.PassedRecordIds.Contains(recordId)) {
			message = "The clerk didn't invite you back over airplay on this one.";
			return false;
		}
		string callsign = ConfirmedLocalSpinCallsign(stop, recordId);
		if (callsign == null) {
			message = "It isn't spinning on a local station yet.";
			return false;
		}
		float access = RetailAccessFactor(stop, recordId);
		if (access < .6f && MarketRegion.IsBlackAudienceGenre(GenreForRecord(recordId))) {
			string line = SpeakAtShopCounter(stop, "counter_airplay", recordId, passCode: "access", airplayCallsign: callsign);
			message = line != null ? $"“{line}”" : $"\"I heard {callsign} has it on. The owner still won't stock R&B at this counter.\"";
			Note(message);
			Changed?.Invoke();
			return false;
		}
		if (ShopCustomerFit(stop, recordId) < .8f) {
			string line = SpeakAtShopCounter(stop, "counter_airplay", recordId, passCode: "fit", airplayCallsign: callsign);
			message = line != null ? $"“{line}”" : $"\"You said come back when it's on the radio.\" \"I did.\" \"Sure. They can play it once and take it off. Where do I put it?\"";
			Note(message);
			Changed?.Invoke();
			return false;
		}
		stop.PassedRecordIds.Remove(recordId);
		stop.AirplayPassRecordIds.Remove(recordId);
		string reopen = SpeakAtShopCounter(stop, "counter_airplay", recordId, airplayCallsign: callsign);
		message = reopen != null ? $"“{reopen}”" : $"\"You got me — {callsign} really has it on. Put 'em here.\"";
		Note($"{stop.DisplayName} reopened \"{TitleForRecord(recordId)}\" after confirmed spin on {callsign}. — {message}");
		Changed?.Invoke();
		return true;
	}

	private static float ShopCustomerFit(PlayerStop shop, Genre genre) {
		var family = GenreCatalog.Get(GenreCatalog.MapLegacy(genre)).Family;
		bool fits = shop.Repertoire switch {
			ShopRepertoire.RhythmAndBlues => family is GenreFamily.RhythmAndSoul or GenreFamily.Blues,
			ShopRepertoire.Country => family == GenreFamily.Country,
			ShopRepertoire.Jazz => family == GenreFamily.Jazz,
			ShopRepertoire.Folk => family == GenreFamily.Folk,
			ShopRepertoire.Gospel => family == GenreFamily.Gospel,
			ShopRepertoire.Latin => family == GenreFamily.Latin,
			ShopRepertoire.Classical => family == GenreFamily.Classical,
			_ => family is GenreFamily.Pop or GenreFamily.Rock
		};
		if (shop.Specialist) return fits ? 1.25f : 0.55f;
		return fits ? 1.12f : 1f;
	}
}
