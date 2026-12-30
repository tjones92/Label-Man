using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>Something arranged around one date. Saved by number: add at the end.</summary>
public enum DateLever { Interview, FreeHop, PromoMan, Contest, Posters }

/// <summary>Records sent ahead to a town's shops for one date, and back again afterwards.</summary>
public sealed class TownShipment {
	public int Day { get; set; }
	public string PlaceId { get; set; }
	public string RecordId { get; set; }
	public int ArrivalDay { get; set; }
	public int Copies { get; set; }
	public bool Arrived { get; set; }
	public bool Returned { get; set; }
	/// <summary>Copies left with each shop once they arrive.</summary>
	public Dictionary<string, int> Shops { get; set; } = new();
}

/// <summary>
/// LiveTouringDirective.md Phase 4 (--work-the-tour): what the label can do about a date, what the town's shops sold the
/// next morning, a town-by-town ledger, a booked studio date against a tour, and recording on the road. Effects go
/// through people in the room, regional awareness, radio and stock in the shops; nothing multiplies sales.
/// </summary>
public partial class PlayerDesk {
	/// <summary>Arranging something for a date on the road: a few calls, or a shipment to the depot.</summary>
	public const int TourErrandMinutes = 20;

	public const float PosterCost = 20f, ContestCost = 30f, PromoManCost = 45f, RoadRepTripCost = 20f;
	public const int ShipReturnDays = 28;
	/// <summary>On a show night the date has to be over by this minute.</summary>
	public const int ShowDayStudioEnd = 18 * 60;

	private static string TownCity(string placeId) => ScenePlaceRegistry.Get(placeId)?.PlayableCityId ?? placeId;

	/// <summary>The single the act is out there for: the label's newest, still inside thirty weeks.</summary>
	public RecordRuntimeData PlugRecord(string artistId) => ReleasedRecords
		.Where(r => r.baseRecord?.artistId == artistId && r.baseRecord.format == ReleaseFormat.Single && r.weeksSinceRelease <= 30
			&& !IsMasterOut(r.baseRecord.recordId))
		.OrderBy(r => r.weeksSinceRelease).ThenBy(r => r.baseRecord.recordId, StringComparer.Ordinal).FirstOrDefault();

	/// <summary>A reporting station in the town, or failing that one in the region.</summary>
	public RadioStation TownStation(string placeId) {
		var city = DistanceModel.GetCityById(TownCity(placeId));
		string region = city?.parentRegionId ?? ScenePlaceRegistry.Get(placeId)?.MarketRegionId;
		if (region == null) return null;
		var all = (ChartManager.Instance?.ReporterStationsInRegion(region) ?? Array.Empty<RadioStation>())
			.Where(s => s != null).OrderBy(s => s.stationId, StringComparer.Ordinal).ToList();
		return all.FirstOrDefault(s => city != null && s.cityName == city.name) ?? all.FirstOrDefault();
	}

	/// <summary>Copies of a record on the shelves in a town today.</summary>
	public int TownStock(string placeId, string recordId) => recordId == null ? 0 :
		StopsInCity(TownCity(placeId)).Where(s => s.Kind == StopKind.Shop)
			.Sum(s => s.OnHand.TryGetValue(recordId, out var lot) ? lot.Remaining : 0);

	private bool CanWork(Tour t, int day, out TourDate date, out string message) {
		date = null;
		if (!BandLife.WorkTheTour || t == null || t.Status != TourStatus.Booked) { message = "There's no booked tour to work."; return false; }
		date = t.Dates.FirstOrDefault(d => d.Day == day && !d.Played);
		if (date == null || day < SceneDay) { message = "That date is gone."; return false; }
		message = null;
		return true;
	}

	public static float LeverCost(DateLever lever, bool hasRoadRep) => lever switch {
		DateLever.Posters => PosterCost, DateLever.Contest => ContestCost,
		DateLever.PromoMan => hasRoadRep ? RoadRepTripCost : PromoManCost, _ => 0f
	};

	/// <summary>Arrange one thing for one date. It is paid for now and takes effect on the night.</summary>
	public bool ArrangeForDate(Tour t, int day, DateLever lever, out string message) {
		if (!CanWork(t, day, out var date, out message)) return false;
		if (date.Levers.Contains(lever)) { message = "That's already arranged."; return false; }
		if (lever is DateLever.Interview && date.Levers.Contains(DateLever.FreeHop) || lever is DateLever.FreeHop && date.Levers.Contains(DateLever.Interview)) {
			message = "One favour for the jock a day."; return false;
		}
		string town = TourTown(date.PlaceId);
		var station = TownStation(date.PlaceId);
		if (lever is DateLever.Interview or DateLever.FreeHop or DateLever.Contest or DateLever.PromoMan && station == null) {
			message = $"There's no station to see in {town}."; return false;
		}
		var record = PlugRecord(t.ArtistId);
		if (lever is DateLever.FreeHop or DateLever.PromoMan or DateLever.Contest && record == null) { message = "They've no record out to push."; return false; }
		if (lever == DateLever.PromoMan) {
			if (StockFor(record.baseRecord.recordId) is not { PromoRemaining: > 0 }) { message = "No promo copies on hand to give him."; return false; }
			// One man, one town a day.
			if (tours.Any(o => o.Status == TourStatus.Booked && o.Dates.Any(d => d.Day == day && !d.Played && d.Levers.Contains(DateLever.PromoMan)))) {
				message = "Your man is in another town that day."; return false;
			}
		}
		float cost = LeverCost(lever, OfficeCrew(OfficeRole.RoadRep) != null);
		if (Label.cashReserves < cost) { message = $"That's ${cost:N0}, and you don't have it."; return false; }
		if (!RequireMinutes(TourErrandMinutes, out message)) return false;
		SpendMinutes(TourErrandMinutes);
		if (cost > 0f) { Label.cashReserves -= cost; Label.monthlyExpenses += cost; }
		date.Levers.Add(lever);
		string when = LocalSceneRoomService.Date(day).ToShortString();
		message = lever switch {
			DateLever.Interview => $"You ask {station.callsign} to have them on when they're in {town}, {when}.",
			DateLever.FreeHop => $"You offer {station.callsign} the act for his hop in {town}, {when}, for nothing.",
			DateLever.PromoMan => $"Your man will be at {station.callsign} with the record on {when} (${cost:N0}).",
			DateLever.Contest => $"${cost:N0} of tickets for {station.callsign} to give away, so he says their name.",
			_ => $"${cost:N0} to the promoter for posters and an ad in {town}."
		};
		Changed?.Invoke();
		return true;
	}

	/// <summary>Send copies to a town's shops, on consignment, to be there for the date. What doesn't sell comes back.</summary>
	public bool ShipAhead(Tour t, int day, string recordId, int copies, out string message) {
		if (!CanWork(t, day, out var date, out message)) return false;
		var record = ReleasedRecords.FirstOrDefault(r => r.baseRecord?.recordId == recordId);
		if (record == null || record.baseRecord.artistId != t.ArtistId) { message = "Pick one of their records."; return false; }
		if (IsMasterOut(recordId)) { message = "That one isn't yours to ship."; return false; }
		var stock = StockFor(recordId);
		int qty = Math.Min(copies, stock?.Remaining ?? 0);
		if (qty <= 0) { message = "None of that pressed on hand."; return false; }
		string town = TourTown(date.PlaceId);
		var shops = ShipShops(date.PlaceId, recordId);
		if (shops.Count == 0) { message = $"There's no shop in {town} to send them to."; return false; }
		var quote = OfficeFreightQuote(shops[0].StopId, qty);
		int arrival = OfficeArrivalDay(quote, SceneDay * MinutesPerDay + TimeManager.Instance.CurrentHour * 60);
		if (arrival > day) { message = $"They wouldn't get to {town} in time."; return false; }
		if (Label.cashReserves < quote.Charge) { message = $"Freight is ${quote.Charge:F2}, and you don't have it."; return false; }
		if (!RequireMinutes(TourErrandMinutes, out message)) return false;
		SpendMinutes(TourErrandMinutes);
		Label.cashReserves -= quote.Charge; Label.monthlyExpenses += quote.Charge;
		stock.Remaining -= qty;
		t.Shipments.Add(new TownShipment { Day = day, PlaceId = date.PlaceId, RecordId = recordId, Copies = qty, ArrivalDay = arrival });
		message = $"{qty:N0} of \"{TitleForRecord(recordId)}\" to {town} by {quote.Carrier.ToLowerInvariant()}, ${quote.Charge:F2}.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>Up to three shops in the town with no other stock of this title on different terms.</summary>
	private List<PlayerStop> ShipShops(string placeId, string recordId) => StopsInCity(TownCity(placeId))
		.Where(s => s.Kind == StopKind.Shop && !LotBlocksCod(s, recordId))
		.OrderByDescending(s => s.ReportsToTrades).ThenBy(s => s.StopId, StringComparer.Ordinal).Take(3).ToList();

	private static bool LotBlocksCod(PlayerStop shop, string recordId) =>
		shop.OnHand.TryGetValue(recordId, out var lot) && (lot.ReturnRequested || lot.Remaining > 0 && (!lot.ConsignmentTerms || lot.RunnerSourced));

	/// <summary>Before the day's dates are played: cartons that have got there go on the shelves.</summary>
	private void ReceiveTourStock(int day) {
		foreach (Tour t in tours)
			foreach (var s in t.Shipments.Where(s => !s.Arrived && s.ArrivalDay <= day)) {
				s.Arrived = true;
				var shops = ShipShops(s.PlaceId, s.RecordId);
				if (shops.Count == 0) { if (StockFor(s.RecordId) is { } back) back.Remaining += s.Copies; s.Returned = true; continue; }
				for (int i = 0; i < shops.Count; i++) {
					int n = s.Copies / shops.Count + (i < s.Copies % shops.Count ? 1 : 0);
					if (n <= 0) continue;
					var lot = LotFor(shops[i], s.RecordId);
					lot.Remaining += n;
					lot.Placed = lot.Remaining;
					lot.DaysSinceRestock = 0;
					lot.ConsignmentTerms = true;
					lot.RunnerSourced = false;
					s.Shops[shops[i].StopId] = n;
				}
			}
	}

	/// <summary>The morning after: who goes looking for the record, what the shops could sell them, and the line for the
	/// ledger. Stock sent ahead that hasn't moved in four weeks comes home.</summary>
	private void SettleTourTowns(int day) {
		if (!BandLife.WorkTheTour) return;
		GameDate today = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
		foreach (Tour t in tours) {
			foreach (TourDate date in t.Dates.Where(d => d.Played && !d.Settled).ToList()) {
				date.Settled = true;
				var record = date.RecordId == null ? null : ReleasedRecords.FirstOrDefault(r => r.baseRecord?.recordId == date.RecordId);
				string town = TourTown(date.PlaceId);
				var parts = new List<string> { $"{town}: {date.Crowd:N0} in." };
				parts.AddRange(date.Notes);
				if (record != null) {
					var station = TownStation(date.PlaceId);
					if (station != null) {
						var spin = ChartManager.Instance.SpinTierOf(station.stationId, date.RecordId);
						parts.Add(spin == SpinTier.None ? $"{station.callsign} isn't playing it." : $"{station.callsign} has it in {TierWord(spin)} rotation.");
					}
					date.Copies = TownStock(date.PlaceId, date.RecordId);
					int wanted = date.Buyers;
					foreach (var shop in StopsInCity(TownCity(date.PlaceId)).Where(s => s.Kind == StopKind.Shop).ToList()) {
						if (wanted <= 0) break;
						if (!shop.OnHand.TryGetValue(date.RecordId, out var lot) || lot.Remaining <= 0) continue;
						int n = Math.Min(wanted, lot.Remaining);
						wanted -= n; date.Sold += n;
						lot.Remaining -= n;
						SwapBadCopies(shop, date.RecordId, lot, n, today);
						QueueKnownReorder(shop, record, lot, ChartManager.Instance.GetCurrentChartWeek());
						// The same buyers don't come to the counter again.
						NoteTableSale(shop, date.RecordId, n, today);
						if (lot.RunnerSourced) BookRunnerSale(record, n, shop, !lot.ConsignmentTerms);
						else BookTrunkSale(record, n, shop, shop.CityId == CurrentCityId && !lot.ConsignmentTerms);
					}
					parts.Add(date.Copies == 0 ? "No copies in town." + (date.Buyers > 0 ? " People asked for it." : "")
						: $"{date.Copies:N0} {(date.Copies == 1 ? "copy" : "copies")} in town, " +
							(date.Sold >= date.Copies ? "gone by noon." : date.Sold == 0 ? "none moved." : $"{date.Sold:N0} sold in the morning."));
				}
				date.Ledger = string.Join(" ", parts);
			}
			foreach (var s in t.Shipments.Where(s => s.Arrived && !s.Returned && day >= s.Day + ShipReturnDays)) ReturnShipment(s);
		}
	}

	private void ReturnShipment(TownShipment s) {
		s.Returned = true;
		int back = 0;
		foreach (var (stopId, sent) in s.Shops.OrderBy(p => p.Key, StringComparer.Ordinal)) {
			var shop = GetStop(stopId);
			if (shop == null || !shop.OnHand.TryGetValue(s.RecordId, out var lot) || !lot.ConsignmentTerms) continue;
			int n = Math.Min(sent, lot.Remaining);
			lot.Remaining -= n;
			lot.Placed = Math.Max(lot.Remaining, lot.Placed - n);
			back += n;
		}
		if (back <= 0 || StockFor(s.RecordId) is not { } stock) return;
		stock.Remaining += back;
		float freight = s.Shops.Count > 0 ? OfficeFreightQuote(s.Shops.Keys.OrderBy(k => k, StringComparer.Ordinal).First(), back).Charge : 0f;
		Label.cashReserves -= freight; Label.monthlyExpenses += freight;
		Note($"{back:N0} of \"{TitleForRecord(s.RecordId)}\" came back unsold from {TourTown(s.PlaceId)} (${freight:F2} freight).");
	}

	/// <summary>Before the doors open: what was arranged happens. Returns what it adds to the turnout, as a share of the
	/// house.</summary>
	private float WorkDateBefore(SimulatedArtist a, Tour t, TourDate date, List<Musician> people, int year) {
		var record = PlugRecord(a.artistId);
		date.RecordId = record?.baseRecord.recordId;
		if (date.Levers.Count == 0) return 0f;
		string town = TourTown(date.PlaceId), key = $"{t.Id}|{date.Day}";
		var station = TownStation(date.PlaceId);
		string region = ScenePlaceRegistry.Get(date.PlaceId)?.MarketRegionId;
		float share = 0f;
		void Heard(float amount) { if (record != null && region != null) ChartManager.Instance?.AddAwareness(record.baseRecord.recordId, region, amount); }
		void Service(float conviction) {
			if (record == null || station == null || StockFor(record.baseRecord.recordId) is not { PromoRemaining: > 0 } stock) return;
			stock.PromoRemaining--;
			ServiceStation(record.baseRecord.recordId, station.stationId, conviction, ServicingSource.HandDelivered);
		}

		if (date.Levers.Contains(DateLever.Posters)) {
			if (BandLife.Unit(key + "|posters") < (1f - t.Honesty) * .6f) date.Notes.Add($"{t.Promoter} pasted about three of the posters.");
			else { share += .08f; date.Notes.Add("Posters all over."); Heard(.004f); }
		}
		if (date.Levers.Contains(DateLever.Contest) && station != null) { share += .05f; Heard(.012f); date.Notes.Add($"{station.callsign} gave tickets away."); }
		if (date.Levers.Contains(DateLever.PromoMan) && station != null) { Service(.75f); date.Notes.Add($"Your man saw {station.callsign}."); }

		bool hop = date.Levers.Contains(DateLever.FreeHop), interview = date.Levers.Contains(DateLever.Interview);
		if ((hop || interview) && station != null) {
			float interest = record == null ? .3f : StationInterest(station, record.baseRecord.recordId, out _);
			// Another hour, or another night's singing, for an act already on the road.
			foreach (var m in people) {
				m.tiredness = Math.Min(1f, m.tiredness + (hop ? .1f : .03f));
				if (hop && RehearsalRoomRules.Sings(m)) m.voiceWear = Math.Min(1f, m.voiceWear + .06f);
			}
			var entry = EnsureStationEntry(station, discover: true, $"{a.stageName} were offered for {(hop ? "his hop" : "an interview")} at {station.callsign}.");
			if (BandLife.Unit(key + "|dj") >= (hop ? .3f + .6f * interest : .4f + .5f * interest)) date.Notes.Add($"{station.callsign} had no room for them.");
			else {
				GameDate when = LocalSceneRoomService.Date(date.Day);
				bool trade = hop && RadioEra.RegulatoryHeat(when.year, when.month) >= .8f && BandLife.Unit(key + "|trade") < .15f;
				if (entry != null) {
					float after = ApplyRapport(entry, trade ? -.06f : hop ? .08f : .03f, floorAtZero: true);
					if (!trade) entry.MaybePromoteState(after);
					entry.log.Insert(0, $"{Today()} — {a.stageName}, {(hop ? "his hop" : "on the air")} in {town}.");
				}
				if (trade) date.Notes.Add($"{station.callsign}'s manager called the free hop a trade and stopped it.");
				else {
					Service(hop ? .9f : .6f);
					Heard(hop ? .015f : .008f);
					if (record != null && entry != null)
						ChartManager.Instance?.Advocacy.Grant(record.baseRecord.recordId, station.stationId, Label.labelId, entry.djId,
							(hop ? .25f : .08f) * Mathf.Max(.3f, PlayerStopFactory.HopEraWeight(year)), ChartWeekNow, 4, AdvocacyMethod.RecordHop);
					date.Notes.Add(hop ? $"They played {station.callsign}'s hop." : $"On the air at {station.callsign}.");
				}
			}
		}
		return share;
	}

	/// <summary>After the set: the people in the room know the record a little better, and some of them want it.</summary>
	private void WorkDateAfter(TourDate date, float quality) {
		if (date.RecordId == null || date.Crowd <= 0) return;
		string region = ScenePlaceRegistry.Get(date.PlaceId)?.MarketRegionId;
		if (region != null) ChartManager.Instance?.AddAwareness(date.RecordId, region,
			(float)(.015 * Math.Min(1.5, date.Crowd * quality / 500.0) * Math.Sqrt(LiveAudience.TownShare(date.PlaceId))));
		date.Buyers = (int)Math.Round(date.Crowd * (.006f + .04f * quality * quality));
	}

	// ---- a studio date and the road ---------------------------------------------------------------------------------

	/// <summary>The act's signed studio day, if it falls inside these dates.</summary>
	private int? StudioDayInside(Tour t) => BandLife.WorkTheTour && Field.Date is { } booked && booked.ArtistId == t.ArtistId
		&& t.Dates.Count > 0 && booked.Day >= t.Dates[0].Day && booked.Day <= t.Dates[^1].Day ? booked.Day : null;

	/// <summary>A day already signed for in the studio stays theirs (§4.9): the dates give way, and the day before with
	/// them if the road has taken them too far to drive back.</summary>
	private string KeepStudioDay(SimulatedArtist a, Tour t) {
		if (StudioDayInside(t) is not { } day) return "";
		string home = ScenePlaceRegistry.Get(a.geography?.basePlaceId)?.Id ?? ScenePlaceRegistry.Get(Label.homeCityId)?.Id;
		var before = t.Dates.LastOrDefault(d => d.Day < day);
		t.Dates.RemoveAll(d => d.Day == day || before != null && d.Day == day - 1 && TourRules.Miles(d.PlaceId, home) > HomeDriveMiles);
		t.FreeDay = day; t.HomeThatDay = true;
		return $" They'll be home for the studio on {LocalSceneRoomService.Date(day).ToShortString()}.";
	}

	/// <summary>The town the act is in today, if they're on the road and you're there too: its rooms can be booked.</summary>
	public string RoadStudioTown(string artistId) {
		if (!BandLife.WorkTheTour || artistId == null || !OnTheRoad(artistId, SceneDay)) return null;
		Tour t = tours.LastOrDefault(o => o.ArtistId == artistId && o.Status == TourStatus.Booked);
		if (t == null) return null;
		string city = TownCity(t.Dates.FirstOrDefault(d => d.Day == SceneDay)?.PlaceId ?? t.LastPlace);
		return city != null && city == CurrentCityId ? city : null;
	}

	private bool ShowTonight(string artistId) => tours.Any(t => t.ArtistId == artistId && t.Status == TourStatus.Booked && t.Dates.Any(d => d.Day == SceneDay));

	/// <summary>Cutting on the road costs the voice and the night's sleep.</summary>
	private void TireForRoadSession(SimulatedArtist a) {
		foreach (var m in a.members.Where(m => m.isActive && m.lifeState == MemberLifeState.Active)) {
			m.tiredness = Math.Min(1f, m.tiredness + .1f);
			if (RehearsalRoomRules.Sings(m)) m.voiceWear = Math.Min(1f, m.voiceWear + .08f);
		}
	}
}
