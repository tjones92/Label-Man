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

	internal string ShopStockCallBlocked() {
		if (Label == null || IsGameOver || !AtHome || !IsAtTownStop(TownOffice))
			return "Call from your label's office.";
		if (NowMinute < RingMorningFrom || NowMinute >= RingAfternoonFrom + RingAfternoonSpan)
			return "The shop takes calls from 9 AM to 5 PM.";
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
		LearnShopStock(shop);
		var titles = shop.StockReport.Records.Where(pair => pair.Value.Remaining > 0)
			.Select(pair => $"“{TitleForRecord(pair.Key)}” × {pair.Value.Remaining:N0}");
		string stock = string.Join(", ", titles);
		message = stock.Length == 0 ? $"{shop.DisplayName} has none of your records on the shelf."
			: $"{shop.DisplayName} has {stock} on the shelf.";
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
		if (!RequireErrand(shop.StopId, 1, out message)) return false;
		SpendErrand(shop.StopId, 1);
		TouchStop(shop, 0.025f);
		workedCities.Add(shop.CityId);
		message = $"You introduced the label at {shop.DisplayName}.";
		Note(message);
		Changed?.Invoke();
		return true;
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

	internal string CounterPassReason(PlayerStop stop, string recordId, float access) {
		if (stop.Kind != StopKind.Shop) return "come back once it's played somewhere";
		string reason = access < .6f && MarketRegion.IsBlackAudienceGenre(GenreForRecord(recordId)) ? "access"
			: ShopCustomerFit(stop, recordId) < .8f ? "fit" : "airplay";
		return SceneDialogue.RecordShop.Pick($"{stop.StopId}|{recordId}", "pass", new Dictionary<string, string> {
			["reason"] = reason
		}) ?? (reason switch {
			"access" => "The owner won't order records for the R&B trade at this counter",
			"fit" => "I don't have the customers for that one",
			_ => "come back once it's played somewhere"
		});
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
