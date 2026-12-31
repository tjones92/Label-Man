using System;
using System.Collections.Generic;
using System.Linq;

public partial class PlayerDesk {
	internal sealed record LocalTradeLead(string RecordId, string DestinationId, string DestinationName, string Detail);

	private const string DetroitTradeCity = "detroit";
	private const string MemphisTradeCity = "memphis";

	internal IEnumerable<LocalTradeLead> CounterTradeLeads(PlayerStop stop) =>
		stop.CityId is DetroitTradeCity or MemphisTradeCity
			? stop.PassedRecordIds.Concat(inboundCalls.Where(call => call.ReferringStopId == stop.StopId).Select(call => call.RecordId))
				.Distinct(StringComparer.Ordinal).OrderBy(TitleForRecord, StringComparer.Ordinal)
				.Select(recordId => CounterTradeLead(stop, recordId)).Where(lead => lead != null)
			: Enumerable.Empty<LocalTradeLead>();

	internal LocalTradeLead CounterTradeLead(PlayerStop stop, string recordId) {
		if (stop?.CityId is not (DetroitTradeCity or MemphisTradeCity) || IsMasterOut(recordId)) return null;
		var warehouse = WarehouseTradeLead(stop.CityId, recordId, stop.StopId);
		if (warehouse != null) return warehouse;
		if (stop.Kind != StopKind.Shop || !stop.PassedRecordIds.Contains(recordId)) return null;
		var record = TradeRecord(recordId);
		if (record == null) return null;

		if (stop.CityId == DetroitTradeCity && DetroitTradeRoom(record) is { } room) {
			var buyer = TableTradeLead(room, recordId);
			if (buyer != null) return buyer;
			string action = TableRightsAt(room.Id) == null ? $"Ask {room.ContactName} about a record table."
				: "Check the bill for a night you can work the record table.";
			return new(recordId, room.Id, room.Name,
				$"“{TitleForRecord(recordId)}” is the sort of side people go to hear at {room.Name}. {action}");
		}
		if (stop.CityId == MemphisTradeCity && MemphisStationLead(stop, record) is { } station) return station;

		var shop = TradeCounter(stop.CityId, recordId, StopKind.Shop, exceptStopId: stop.StopId);
		return shop == null ? null : new(recordId, shop.StopId, shop.DisplayName,
			$"Try {RolodexDirectory.DealerName(shop)} at {shop.DisplayName}. {ShopClerk(shop)}");
	}

	private Record TradeRecord(string recordId) => masters.FirstOrDefault(m => m.Record?.recordId == recordId)?.Record
		?? ReleasedRecords.FirstOrDefault(r => r.baseRecord?.recordId == recordId)?.baseRecord;

	internal Record SingleForCounter(string recordId) => TradeRecord(recordId);
	internal bool HasSplitSideAirplay(Record record) =>
		record != null && !record.bSideIsPlugSide && flipResolvedRecordIds.Contains(record.recordId);

	internal string CounterRecordTitles(string recordId) {
		var record = TradeRecord(recordId);
		if (record == null) return TitleForRecord(recordId);
		return (HasSplitSideAirplay(record) || record.bSideIsPlugSide) && !string.IsNullOrEmpty(record.bSideTitle)
			? $"{record.title} / {record.bSideTitle}" : record.title;
	}

	private SceneRoomProfile DetroitTradeRoom(Record record) {
		if (!LocalScenes.Rooms || record == null) return null;
		int year = (TimeManager.Instance?.CurrentDate ?? GameDate.StartDate).year;
		var family = GenreCatalog.Get(GenreCatalog.MapLegacy(record.primaryGenre, year)).Family;
		if (family is not (GenreFamily.RhythmAndSoul or GenreFamily.Blues or GenreFamily.Gospel)) return null;
		return SceneRoomCatalog.ForPlace(DetroitTradeCity)
			.Where(room => RoomSellsRecords(room) && room.Plays(record.primaryGenre, year))
			.OrderByDescending(room => HasTradeTableSale(room.Id, record.recordId))
			.ThenByDescending(room => TableRightsAt(room.Id) != null)
			.ThenBy(room => LastTableRightsAsk(room.Id) is { Granted: false } last &&
				SceneDay - last.AskedDay < TableRightsTermDays && LabelShowsAt(room.Id) <= last.LabelShowsAtAsk)
			.ThenByDescending(room => room.Kind == SceneRoomKind.CommunityHall).FirstOrDefault();
	}

	internal bool CanAskAtTradeRoom(SceneRoomProfile room, string recordId) =>
		room.PlaceId == DetroitTradeCity && DetroitTradeRoom(TradeRecord(recordId))?.Id == room.Id &&
		!IsMasterOut(recordId) && TableRightsAt(room.Id) == null &&
		StopsInCity(room.PlaceId).Any(stop => stop.Kind == StopKind.Shop && stop.PassedRecordIds.Contains(recordId));

	internal LocalTradeLead TableTradeLead(SceneRoomProfile room, string recordId) {
		if (room.PlaceId != DetroitTradeCity || recordId == null || IsMasterOut(recordId) ||
			!HasTradeTableSale(room.Id, recordId)) return null;
		var warehouse = WarehouseTradeLead(room.PlaceId, recordId);
		if (warehouse != null) return warehouse;
		var buyer = TradeCounter(room.PlaceId, recordId, StopKind.Op);
		return buyer == null ? null : new(recordId, buyer.StopId, buyer.DisplayName,
			$"“{TitleForRecord(recordId)}” sold at {room.Name}. Tell {RolodexDirectory.DealerName(buyer)} how it did and ask about copies for the jukebox route.");
	}

	private bool HasTradeTableSale(string roomId, string recordId) =>
		roomTableCrowds.TryGetValue(roomId, out var titles) && titles.TryGetValue(recordId, out var sale) && sale.Bought > 0f;

	private LocalTradeLead MemphisStationLead(PlayerStop source, Record record) {
		var chart = ChartManager.Instance;
		if (chart == null) return null;
		int year = (TimeManager.Instance?.CurrentDate ?? GameDate.StartDate).year;
		var recordId = record.recordId;
		var pick = StopsInCity(source.CityId).Where(stop => stop.Kind == StopKind.Station)
			.Select(stop => (Stop: stop, Station: chart.GetRadioStation(stop.StationId)))
			.Where(x => x.Station != null && chart.FormatAdmittanceFor(record.primaryGenre, x.Station, year) >= 0.25f)
			.OrderByDescending(x => chart.SpinTierOf(x.Stop.StationId, recordId) != SpinTier.None)
			.ThenByDescending(x => StationInterest(x.Station, recordId, out _, record))
			.ThenByDescending(x => source.ReportsToStationIds.Contains(x.Stop.StationId))
			.ThenBy(x => x.Stop.StopId, StringComparer.Ordinal).FirstOrDefault();
		if (pick.Stop == null) return null;
		string name = rolodex.FirstOrDefault(entry => entry.stationId == pick.Stop.StationId)?.displayName;
		string contact = name == null ? $"the music desk at {pick.Station.callsign}" : $"{name} at {pick.Station.callsign}";
		string next = chart.SpinTierOf(pick.Stop.StationId, recordId) != SpinTier.None
			? $"“{TitleForRecord(recordId)}” is in rotation there. Ask who reports to the survey."
			: StockFor(recordId)?.PromoRemaining > 0
				? $"Take them a promo of “{TitleForRecord(recordId)}.”"
				: $"Ask what their listeners are buying, then come back when you have a promo of “{TitleForRecord(recordId)}.”";
		return new(recordId, pick.Stop.StopId, pick.Stop.DisplayName,
			$"Try {contact}. They give {GenreNameFormatter.Format(record.primaryGenre)} a hearing. {next}");
	}

	internal LocalTradeLead StationTradeLead(PlayerStop station, string recordId) {
		if (station?.CityId != MemphisTradeCity || string.IsNullOrEmpty(recordId) || IsMasterOut(recordId) ||
			ChartManager.Instance is not { } chart || chart.SpinTierOf(station.StationId, recordId) == SpinTier.None) return null;
		var warehouse = WarehouseTradeLead(station.CityId, recordId);
		if (warehouse != null) return warehouse;
		var dealer = TradeCounter(station.CityId, recordId, StopKind.Shop, surveyStationId: station.StationId);
		if (dealer == null) return null;
		var order = OrdersAt(dealer.StopId, recordId).FirstOrDefault();
		string detail = order != null
			? $"“{TitleForRecord(recordId)}” is on the air here. {RolodexDirectory.DealerName(dealer)} at {dealer.DisplayName} has asked for {order.RequestedQty:N0} copies."
			: $"“{TitleForRecord(recordId)}” is on the air here. {dealer.DisplayName} reports to this survey. Ask {RolodexDirectory.DealerName(dealer)} about carrying it.";
		return new(recordId, dealer.StopId, dealer.DisplayName, detail);
	}

	private PlayerStop TradeCounter(string cityId, string recordId, StopKind kind, string exceptStopId = null, string surveyStationId = null) =>
		StopsInCity(cityId).Where(stop => stop.Kind == kind && stop.StopId != exceptStopId && KubiakRouteRefusal(stop) == null)
			.Select(stop => (Stop: stop, Requested: HasOpenCall(stop.StopId, recordId), Access: RetailAccessFactor(stop, recordId)))
			.Where(x => x.Requested || !x.Stop.PassedRecordIds.Contains(recordId) && IsUntriedAt(x.Stop, recordId)
				&& (kind == StopKind.Op || x.Access >= 0.60f && ShopCustomerFit(x.Stop, recordId) >= 0.80f)
				&& (surveyStationId == null || KnowsWhoReports(x.Stop.StopId) && x.Stop.ReportsToStationIds.Contains(surveyStationId)))
			.OrderByDescending(x => x.Requested)
			.ThenByDescending(x => surveyStationId != null && KnowsWhoReports(x.Stop.StopId) && x.Stop.ReportsToStationIds.Contains(surveyStationId))
			.ThenByDescending(x => CounterAcceptChance(x.Stop, recordId, x.Access))
			.ThenBy(x => x.Stop.StopId, StringComparer.Ordinal).Select(x => x.Stop).FirstOrDefault();

	private LocalTradeLead WarehouseTradeLead(string cityId, string recordId, string referrerId = null) {
		var call = inboundCalls.Where(call => call.RecordId == recordId && call.Reason == InboundCallReason.OneStopTest
				&& (referrerId == null || call.ReferringStopId == referrerId))
			.OrderBy(call => call.ExpiresWeek).FirstOrDefault(call => GetStop(call.StopId) is { OneStopUnlocked: false } stop && stop.CityId == cityId);
		if (call == null) return null;
		var warehouse = GetStop(call.StopId);
		string referral = OneStopReferral(call.ReferringStopId);
		return new(recordId, warehouse.StopId, warehouse.DisplayName,
			$"{RolodexDirectory.DealerName(warehouse)} at {warehouse.DisplayName} wants to try a carton of “{TitleForRecord(recordId)}.”" +
			(referral == null ? "" : $" {referral} made the introduction."));
	}

	private string CounterPassLeadLine(PlayerStop stop, string recordId) {
		if (stop.Kind != StopKind.Shop) return "";
		var lead = CounterTradeLead(stop, recordId);
		if (lead == null && TradeCounter(stop.CityId, recordId, StopKind.Shop, exceptStopId: stop.StopId) is { } alternate)
			lead = new(recordId, alternate.StopId, alternate.DisplayName,
				$"Try {RolodexDirectory.DealerName(alternate)} at {alternate.DisplayName}; ask whether they'll take it.");
		return $" {ShopClerk(stop)}" + (lead == null ? "" : $" {lead.Detail}");
	}
}
