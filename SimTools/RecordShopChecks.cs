using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Godot;

/// <summary>Checks the handoff from Distribution to the shops and the first acetate pitch with no vinyl.</summary>
public partial class RecordShopChecks : Node {
	public override async void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			await Frame();
			var desk = PlayerDesk.Instance;
			Check(desk.FoundLabel("Record Shop Checks", "detroit", FoundingArchetype.PromoMan, out var message), message);
			desk.DismissLienMorning();
			TimeManager.Instance.RestoreClock(new GameDate(1960, 1, 2), 9);   // the shops are shut on New Year's Day
			CheckCityMapCoverage(desk);
			var shops = desk.StopsInCity("detroit").Where(stop => stop.Kind == PlayerDesk.StopKind.Shop).ToList();
			Check(shops.Count(stop => !stop.Specialist) > shops.Count / 2 && shops.Any(stop => stop.Specialist),
				"The seeded city has broad-stock shops and a minority of specialists");
			Check(shops.Select(PlayerDesk.ShopWindow).Distinct().Count() > 1, "Storefront descriptions differ with shop size");
			Check(shops.All(shop => shop.ShopPortraitNumber is >= 1 and <= 5)
				&& shops.Select(shop => shop.ShopPortraitNumber).Distinct().Count() > 1,
				"Shops draw from the five owner portraits");
			for (int i = 1; i <= 5; i++)
				Check(ResourceLoader.Load<Texture2D>($"res://Art/Characters/Record Store Owners/{i}.png") != null,
					$"Owner portrait {i} loads as a texture");
			Check(!desk.PressedSinglesOnHand().Any() && !desk.Masters.Any(), "The route opens before the first master or pressing");

			AddChild(GD.Load<PackedScene>("res://MainMenu.tscn").Instantiate());
			await Frame();
			var panel = Nodes(this).OfType<PlayerDeskPanel>().Single();
			panel.OpenAtTab("DISTRIBUTION");
			await Frame();
			Check(!Nodes(panel).OfType<CityShopMap>().Any(), "The paperwork leaves shop visits to the road");
			int beforeOfficeHandoff = desk.NowMinute;
			await Press(panel, "OPEN CITY MAP");
			Check(desk.NowMinute == beforeOfficeHandoff, "Opening the route doesn't spend travel time");
			var map = Nodes(panel).OfType<CityShopMap>().Single();
			Check(map.GetChildren().OfType<Button>().Count(pin => pin.Name.ToString().StartsWith("ShopPin_")) == shops.Count,
				"Every Detroit shop has a clickable pin alongside the other destinations");
			Check(Shows(panel, "PLAYING TODAY") && !Shows(panel, "This week"), "The city map opens on today’s bill without the desk checklist");
			var inspector = (Control)panel.FindChild("CityMapInspector", true, false);
			float mapShare = map.Size.X / (map.Size.X + inspector.Size.X);
			Check(mapShare >= .60f && mapShare <= .70f, $"The map and inspector share the overlay ({mapShare:P0} map)");
			await Press(panel, "CARD BOX");
			Check(Shows(panel, "WORK THE SCENE") && !Nodes(panel).OfType<Button>().Any(b => b.IsVisibleInTree() && b.Text is "ROSTER" or "DISTRIBUTION" or "BOOKS"),
				"The card box opens within the street overlay");
			await Press(panel, "‹ CITY MAP");
			await Press(panel, "RADIO");
			map = Nodes(panel).OfType<CityShopMap>().Single();
			Check(!map.GetChildren().OfType<Button>().Any(pin => pin.Name.ToString().StartsWith("ShopPin_")), "The radio filter hides shop pins");
			var station = desk.StopsInCity(desk.CurrentCityId).First(stop => stop.Kind == PlayerDesk.StopKind.Station);
			map.GetNode<Button>("TownPin_" + station.StopId).EmitSignal(Button.SignalName.Pressed);
			await Frame();
			Check(desk.NowMinute == beforeOfficeHandoff && !ShowsButton(panel, "ASK WHAT'S ON THE SURVEY"),
				"Inspecting a station leaves the clock alone and requires arrival for in-person work");
			await Arrive(panel, station.StopId);
			Check(Shows(panel, station.DisplayName) && Nodes(panel).OfType<Button>().Any(b => b.IsVisibleInTree() && b.Text == "ASK WHAT'S ON THE SURVEY"),
				"A radio pin opens its existing station actions before a pressing");
			await Press(panel, "STUDIO & BAND ROOM");
			Nodes(panel).OfType<CityShopMap>().Single().GetNode<Button>("TownPin_studio").EmitSignal(Button.SignalName.Pressed);
			await Frame();
			Check(Shows(panel, "No session booked") && !ShowsButton(panel, "TAKE INTO STUDIO"),
				"Studio explains why it is locked before the label has an act");
			await Press(panel, "RECORD SHOPS");
			map = Nodes(panel).OfType<CityShopMap>().Single();
			var shop = shops.First(stop => stop.Specialist);
			map.GetNode<Button>("ShopPin_" + shop.StopId).EmitSignal(Button.SignalName.Pressed);
			await Frame();
			Check(Nodes(panel).OfType<Label>().Any(label => label.Text.Equals(shop.DisplayName, StringComparison.OrdinalIgnoreCase)),
				"Clicking the pin opens that shop’s counter");
			Check(!Shows(panel, PlayerDesk.ShopClerk(shop)), "The clerk’s read starts undiscovered");
			Check(panel.FindChild("ShopOwnerPortrait", true, false) == null, "A storefront preview does not reveal the owner");
			float cash = desk.Label.cashReserves;
			var trip = desk.TownTravelQuote(shop.StopId, PlayerDesk.TownMode.Bus);
			await Arrive(panel, shop.StopId, PlayerDesk.TownMode.Bus);
			Check(Mathf.IsEqualApprox(desk.Label.cashReserves, cash - trip.Fare), "The bus fare is charged on departure");
			Check(ShowsShopPortrait(panel, shop), "The owner's portrait appears on arrival");
			int atCounter = desk.NowMinute;
			cash = desk.Label.cashReserves;
			await Press(panel, "MEET THE CLERK");
			Check(desk.NowMinute == atCounter + PlayerDesk.MeetClerkMinutes, "The introduction spends only the time at the counter");
			Check(PlayerDesk.KnowsRecordShop(shop) && Shows(panel, PlayerDesk.ShopClerk(shop)), "A visit reveals the clerk’s repertoire");
			Check(ShowsShopPortrait(panel, shop), "The same portrait stays beside the clerk's dialogue");
			if (DisplayServer.GetName() != "headless") {
				await ToSignal(GetTree().CreateTimer(1.5), Timer.SignalName.Timeout);
				await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
				GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://SimLogs/record-shop-counter.png"));
			}
			Check(Mathf.IsEqualApprox(desk.Label.cashReserves, cash) && !desk.VisitRecordShop(shop.StopId, out _), "The introduction is one-time and charges no second fare");
			Check(desk.CaptureState().StopState.Any(saved => saved.StopId == shop.StopId && saved.Relationship > 0f),
				"The introduction is captured by the existing stop save state");

			TimeManager.Instance.RestoreClock(TimeManager.Instance.CurrentDate, 10);
			var act = ArtistManager.Instance.GetAllArtists().First(artist => artist.isActive && string.IsNullOrEmpty(artist.labelId));
			act.labelId = desk.Label.labelId;
			desk.Label.roster.Add(act);
			var master = desk.StageShelfMasterForChecks(act, "record_shop_check", "Counter Side", .80f, .80f);
			master.Record.primaryGenre = Genre.Jazz;
			var jazzShop = new PlayerDesk.PlayerStop { Kind = PlayerDesk.StopKind.Shop, Repertoire = PlayerDesk.ShopRepertoire.Jazz, Specialist = true, CityId = shop.CityId };
			var countryShop = new PlayerDesk.PlayerStop { Kind = PlayerDesk.StopKind.Shop, Repertoire = PlayerDesk.ShopRepertoire.Country, Specialist = true, CityId = shop.CityId };
			Check(desk.DebugAcceptChance(jazzShop, master.Record.recordId) > desk.DebugAcceptChance(countryShop, master.Record.recordId),
				"The same side has a better shot with a matching specialist");
			master.Record.primaryGenre = Genre.RnB;
			Check(desk.CounterPassReason(countryShop, master.Record.recordId, .2f).Contains("R&B trade"),
				"A restricted counter names the barrier even when its repertoire also differs");
			master.Record.primaryGenre = Genre.Jazz;
			Check(!desk.CounterPassReason(countryShop, master.Record.recordId, 1f).Contains("R&B trade"),
				"An ordinary repertoire pass does not invent a segregation barrier");
			Check(PlayerDesk.StationPassDialogue("TEST", "Side", "the stack is full", GameDate.StartDate).Contains("payola hearings") &&
				PlayerDesk.StationPassDialogue("TEST", "Side", "the stack is full", GameDate.StartDate).Contains($"reception ({PlayerDesk.TaskTime(PlayerDesk.LeaveWithReceptionistMinutes)})"),
				"The early enforcement climate and the available reception route appear in a DJ's pass");
			Check(!PlayerDesk.StationPassDialogue("TEST", "Side", "the stack is full", new GameDate(1968, 1, 1)).Contains("payola hearings"),
				"The peak-hearings dialogue follows the radio climate over time");
			Check(desk.CutAcetate(master.Record.recordId, out message), message);
			await Frame();
			await Press(panel, "PLAY ‘Counter Side’");
			Check(desk.HasOpenCall(shop.StopId, master.Record.recordId) || shop.PassedRecordIds.Contains(master.Record.recordId),
				"The selected counter takes an order or records a pass through the existing ledger");
			await Frame();
			Check(panel.FindChild("ShopOwnerReply", true, false) is Label reply && reply.IsVisibleInTree() && reply.Text.Length > 2,
				"The owner's answer to the acetate stays on the page beside the portrait");
			if (DisplayServer.GetName() != "headless") {
				await ToSignal(GetTree().CreateTimer(1.0), Timer.SignalName.Timeout);
				await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
				GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://SimLogs/record-shop-reply.png"));
			}
			await Press(panel, "STUDIO & BAND ROOM");
			Nodes(panel).OfType<CityShopMap>().Single().GetNode<Button>("TownPin_studio").EmitSignal(Button.SignalName.Pressed);
			await Frame();
			await Arrive(panel, PlayerDesk.TownStudio);
			await Press(panel, "TAKE INTO STUDIO");
			if (desk.Roster.Count() > 1) await Press(panel, act.stageName);
			var studioWindow = Nodes(this).OfType<PlayerDeskPanel>().Single(window => window.Name == "StudioWindow");
			Check(studioWindow.Visible && !panel.Visible, "The studio pin opens the existing booking window");
			await Press(studioWindow, "‹ BACK TO CITY MAP");
			Check(panel.StreetOpen && Shows(panel, "No session booked") && desk.IsAtTownStop(PlayerDesk.TownStudio),
				"Closing the booking window leaves you at the studio on the map");
			var clock = TimeManager.Instance;
			clock.RestoreClock(clock.CurrentDate, clock.HardStopHour, 0);
			await Press(panel, "RETURN TO OFFICE");
			await Arrive(panel, PlayerDesk.TownOffice);
			Check(!panel.StreetOpen && desk.NowMinute > clock.HardStopHour * 60,
				"The office opens after a return trip that counts toward the late finish");
			await CheckSellingWeek(desk, panel, act);
			await CheckWorkingDay(desk, panel, shop, station);
			await CheckTerritoryCard(desk, panel);
			await CheckOneStopReferral(desk, panel, shop);
			await CheckRegionalOffer(desk, panel, act.artistId);
			await CheckLocalTradePaths(desk, panel, act);
			await CheckTwoSidedSingle(desk, panel, act);
			GD.Print("RECORD_SHOP_CHECKS_PASS");
			GetTree().Quit();
		} catch (Exception e) {
			GD.PrintErr("RECORD_SHOP_CHECKS_FAIL: " + e);
			GetTree().Quit(1);
		}
	}

	/// <summary>In color at the counter, and the same person as on the shop's Rolodex card.</summary>
	private static bool ShowsShopPortrait(PlayerDeskPanel panel, PlayerDesk.PlayerStop shop) =>
		panel.FindChild("ShopOwnerPortrait", true, false) is PortraitPhoto { Finish: PhotoFinish.Color } photo
		&& photo.IsVisibleInTree() && photo.Sitters.Single() == Portraits.Dealer(shop);

	private async Task CheckTwoSidedSingle(PlayerDesk desk, PlayerDeskPanel panel, SimulatedArtist act) {
		const string id = "two_sides_check";
		var clock = TimeManager.Instance;
		var record = new Record {
			recordId = id, title = "The Plug", bSideTitle = "The Flip", bSideSongId = "flip_song",
			artistId = act.artistId, artistName = act.stageName, format = ReleaseFormat.Single,
			primaryGenre = Genre.RnB, bSidePrimaryGenre = Genre.Jazz, hookStrength = .5f,
			bSideHookStrength = .8f, productionQuality = .7f
		};
		Check(CompetitorManager.Instance.ReleasePlayerRecord(desk.Label, act, record, 0f, 0f, clock.CurrentDate), "Released the two-sided fixture");
		desk.DebugSetPressStock(id, 40, 2, 50, 0f);
		var snapshot = desk.CaptureState();
		snapshot.FlipResolvedRecordIds.Add(id);
		Check(desk.RestoreState(snapshot, out var message), message);
		var runtime = desk.ReleasedRecords.Single(r => r.baseRecord.recordId == id);
		Check(desk.HasSplitSideAirplay(runtime.baseRecord) && desk.CounterRecordTitles(id).Contains("The Flip"),
			"A saved split-action single retains both titles");
		var station = desk.StopsInCity(desk.CurrentCityId).First(s => s.Kind == PlayerDesk.StopKind.Station);
		ChartManager.Instance.GetRadioStation(station.StationId).rt.playlist[id] = SpinTier.Light;
		clock.RestoreClock(clock.CurrentDate, 9);
		Check(desk.AskWhatsOnSurvey(station.StopId, out message) && message.Contains("The Plug") && message.Contains("The Flip")
			&& message.Contains("across markets"), "The survey shows both titles without claiming station-specific flip spins");
		var shop = desk.StopsInCity(desk.CurrentCityId).First(s => s.Kind == PlayerDesk.StopKind.Shop);
		AnswerFixtureRing(desk, clock, shop, id, PlayerDesk.InboundCallReason.SoldOut);
		panel.OpenCityMap(shop.StopId);
		await Frame();
		await Arrive(panel, shop.StopId);
		Check(Shows(panel, "The Plug / The Flip"), "The counter order shows both titles");
		var singles = Nodes(panel).OfType<OptionButton>().First(option => option.IsVisibleInTree() &&
			Enumerable.Range(0, option.ItemCount).Any(i => option.GetItemText(i).Contains("The Plug")));
		int chosen = Enumerable.Range(0, singles.ItemCount).First(i => singles.GetItemText(i).Contains("The Plug"));
		singles.Select(chosen);
		singles.EmitSignal(OptionButton.SignalName.ItemSelected, chosen);
		await Frame();
		Check(Nodes(panel).OfType<OptionButton>().Any(option => option.IsVisibleInTree() &&
			Enumerable.Range(0, option.ItemCount).Any(i => option.GetItemText(i).Contains("The Flip"))),
			"The shop offers the flip for the next pitch");
	}

	private async Task CheckLocalTradePaths(PlayerDesk desk, PlayerDeskPanel panel, SimulatedArtist act) {
		const string recordId = "local_trade_check";
		const string title = "Local Trade Side";
		var clock = TimeManager.Instance;
		var record = new Record {
			recordId = recordId, title = title, artistId = act.artistId, artistName = act.stageName,
			format = ReleaseFormat.Single, primaryGenre = Genre.RnB, hookStrength = .55f, productionQuality = .55f
		};
		Check(CompetitorManager.Instance.ReleasePlayerRecord(desk.Label, act, record, 0f, 0f, clock.CurrentDate), "Released the local trade fixture");
		desk.DebugSetPressStock(recordId, 80, 12, 100, 0f);

		clock.RestoreClock(clock.CurrentDate, 9);
		var detroitShop = desk.StopsInCity("detroit").Where(s => s.Kind == PlayerDesk.StopKind.Shop)
			.OrderBy(s => desk.DebugAcceptChance(s, recordId)).First(s => !desk.HasWorkedStopToday(s.StopId));
		ulong refusalRoll;
		do { refusalRoll = GameRandom.State; } while (GameRandom.Randf() <= desk.DebugAcceptChance(detroitShop, recordId));
		GameRandom.State = refusalRoll;
		Check(desk.PitchAtStop(detroitShop.StopId, recordId, out string message) && detroitShop.PassedRecordIds.Contains(recordId),
			"A pressed-copy pitch can produce a real Detroit pass");
		var hall = SceneRoomCatalog.Get("detroit:community");
		Check(message.Contains(title) && message.Contains(hall.Name) && message.Contains(hall.ContactName),
			"The clerk names the title, the room and its booker after the pass");
		ulong rng = GameRandom.State;
		var lead = desk.CounterTradeLead(detroitShop, recordId);
		Check(lead?.DestinationId == hall.Id && desk.TableTradeLead(hall, recordId) == null
			&& desk.StockFor(recordId).Remaining == 80 && !desk.OrdersAt(detroitShop.StopId, recordId).Any() && GameRandom.State == rng,
			"The lead costs no copies, grants no order and draws no random roll");

		panel.OpenCityMap(detroitShop.StopId);
		await Frame();
		await Arrive(panel, detroitShop.StopId);
		await Press(panel, $"OPEN {hall.Name.ToUpperInvariant()}");
		await Arrive(panel, hall.Id);
		Check(Shows(panel, hall.ContactName) && ShowsButton(panel, "ASK FOR A TABLE"), "The Detroit referral opens the room and its ordinary table action");
		desk.StageRoomTableForChecks(hall.Id, true, desk.SceneDay, .10f, recordId, 8, clock.CurrentDate);
		panel.OpenCityMap(hall.Id);
		await Frame();
		var operatorLead = desk.TableTradeLead(hall, recordId);
		Check(operatorLead != null, "A table sale exposes a named Detroit operator");
		Check(Shows(panel, "jukebox route") && desk.TableTradeLead(hall, "regional_offer_check") == null,
			"The room card shows the operator for the title that actually sold");
		await Press(panel, $"OPEN {operatorLead.DestinationName.ToUpperInvariant()}");
		Check(Shows(panel, operatorLead.DestinationName), "The operator referral opens the real trade pin");

		var snapshot = desk.CaptureState();
		snapshot.CurrentCityId = "memphis";
		Check(desk.RestoreState(snapshot, out message), message);
		var reloadedDetroit = desk.StopsInCity("detroit").Single(s => s.StopId == detroitShop.StopId);
		Check(reloadedDetroit.ShopPortraitNumber == detroitShop.ShopPortraitNumber, "A restored shop keeps the same owner portrait");
		Check(desk.CounterTradeLead(reloadedDetroit, recordId)?.DestinationId == operatorLead.DestinationId,
			"The Detroit handoff survives reload through the existing pass and table-sale state");
		var memphisShop = desk.StopsInCity("memphis").First(s => s.Kind == PlayerDesk.StopKind.Shop);
		memphisShop.PassedRecordIds.Add(recordId);
		lead = desk.CounterTradeLead(memphisShop, recordId);
		var station = desk.StopsInCity("memphis").Single(s => s.StopId == lead?.DestinationId && s.Kind == PlayerDesk.StopKind.Station);
		var broadcast = ChartManager.Instance.GetRadioStation(station.StationId);
		Check(lead.Detail.Contains(title) && lead.Detail.Contains(broadcast.callsign) &&
			ChartManager.Instance.FormatAdmittanceFor(record.primaryGenre, broadcast, clock.CurrentDate.year) >= .25f,
			"The Memphis clerk sends this title to a local station that plays its genre");
		Check(desk.StationTradeLead(station, recordId) == null, "Radio follow-up waits for a real rotation entry");

		panel.OpenCityMap(memphisShop.StopId);
		await Frame();
		await Arrive(panel, memphisShop.StopId);
		await Press(panel, $"OPEN {station.DisplayName.ToUpperInvariant()}");
		await Arrive(panel, station.StopId);
		Check(ShowsButton(panel, "DROP OFF"), "The Memphis referral opens the station's promo actions");
		broadcast.rt.playlist[recordId] = SpinTier.Light;
		var dealer = desk.StopsInCity("memphis").First(s => s.Kind == PlayerDesk.StopKind.Shop && s.StopId != memphisShop.StopId);
		AnswerFixtureRing(desk, clock, dealer, recordId, PlayerDesk.InboundCallReason.StationAdded);
		Check(desk.StationTradeLead(station, recordId)?.DestinationId == dealer.StopId,
			"Actual airplay and an open counter order give Memphis a named route back to retail");
		panel.OpenCityMap(station.StopId);
		await Frame();
		await Press(panel, $"OPEN {dealer.DisplayName.ToUpperInvariant()}");
		await Arrive(panel, dealer.StopId);
		Check(Shows(panel, "12 requested"), "The Memphis dealer link opens the real order");
		var warehouse = desk.StopsInCity("memphis").First(s => s.Kind == PlayerDesk.StopKind.OneStop);
		AnswerFixtureRing(desk, clock, warehouse, recordId, PlayerDesk.InboundCallReason.OneStopTest, dealer.StopId);
		Check(desk.CounterTradeLead(dealer, recordId)?.DestinationId == warehouse.StopId,
			"The Memphis counter points to the warehouse once a real invitation names it");
		panel.OpenCityMap(dealer.StopId);
		await Frame();
		await Press(panel, $"OPEN {warehouse.DisplayName.ToUpperInvariant()}");
		await Arrive(panel, warehouse.StopId);
		Check(ShowsButton(panel, "VISIT THE WAREHOUSE") && Shows(panel, desk.OneStopReferral(dealer.StopId)),
			"The Memphis route opens the existing wholesale introduction");
	}

	private static void AnswerFixtureRing(PlayerDesk desk, TimeManager clock, PlayerDesk.PlayerStop stop, string recordId,
			PlayerDesk.InboundCallReason reason, string referrerId = null) {
		desk.QueueRingForChecks(stop, recordId, reason, referrerId);
		var ring = desk.PendingRingsForChecks.Single(r => r.StopId == stop.StopId && r.RecordId == recordId);
		int minute = ring.Tries[0];
		clock.RestoreClock(LocalSceneRoomService.Date(ring.Day), minute / 60, minute % 60);
		desk.ResolveRingsForChecks(inOffice: true);
	}

	private void CheckCityMapCoverage(PlayerDesk desk) {
		var cities = DistanceModel.GetCities();
		foreach (var city in cities) {
			var stops = desk.StopsInCity(city.cityId).Where(stop => stop.Kind is PlayerDesk.StopKind.Shop or PlayerDesk.StopKind.Station)
				.Select(stop => new CityShopMap.Stop(stop.StopId, stop.DisplayName,
					stop.Kind == PlayerDesk.StopKind.Shop ? CityShopMap.Kind.Shop : CityShopMap.Kind.Radio)).ToList();
			stops.Add(new("office", "Office", CityShopMap.Kind.Office));
			stops.Add(new("studio", "Studio", CityShopMap.Kind.Studio));
			string selected = null;
			var map = new CityShopMap { Size = new Vector2(800, 600) };
			AddChild(map);
			try {
				var layout = desk.TownLayout(city.cityId);
				map.SetLocations(layout, stops, PlayerDesk.TownOffice, null, "O", _ => true, id => selected = id);
				Check(map.UsesDedicatedLayout, $"{city.name} has a dedicated street layout");
				int distinctStops = stops.Select(stop => layout.Positions[stop.Id]).Distinct().Count();
				Check(distinctStops == stops.Count, $"{city.name} has {distinctStops} distinct locations for {stops.Count} stops");
				var pins = map.GetChildren().OfType<Button>().ToArray();
				int distinctPins = pins.Select(pin => pin.Position).Distinct().Count();
				Check(pins.Length == stops.Count && distinctPins == stops.Count,
					$"{city.name} has {distinctPins} distinct pins for {stops.Count} stops");
				map.GetNode<Button>("TownPin_office").EmitSignal(Button.SignalName.Pressed);
				Check(selected == "office" && map.District("office") is { Length: > 0 },
					$"{city.name} office pin selects its stop and has a district");
			} finally {
				map.Free();
			}
		}
	}

	private async Task CheckRegionalOffer(PlayerDesk desk, PlayerDeskPanel panel, string artistId) {
		var act = desk.Roster.First(a => a.artistId == artistId);
		var clock = TimeManager.Instance;
		var record = new Record {
			recordId = "regional_offer_check", title = "Regional Offer Side", artistId = artistId, artistName = act.stageName,
			format = ReleaseFormat.Single, primaryGenre = act.primaryGenre, hookStrength = .8f, productionQuality = .8f,
		};
		Check(CompetitorManager.Instance.ReleasePlayerRecord(desk.Label, act, record, 0f, 0f, clock.CurrentDate), "Released the comparison fixture");
		desk.DebugSetPressStock(record.recordId, 80, 0, 100, 0f);
		var runtime = desk.ReleasedRecords.Single(r => r.baseRecord.recordId == record.recordId);
		var region = runtime.regionalData.First();
		region.Value.unitsSoldTotal = 750;
		region.Value.unitsSoldThisWeek = 300;
		region.Value.breakoutStage = RegionalBreakoutStage.RegionalBreakout;
		var pnd = new DistributionDeal { distributorId = "Fixture Distribution", termWeeks = 52, marginSkim = .2f, advance = 800f,
			grantedRegions = new[] { region.Key } };
		pnd.Cover(record.recordId);
		desk.DebugSetPendingDistributionOffer(pnd);
		string quotedSales = desk.CaptureState().PendingDistributionOffer.ToDeal().offerSalesEvidence[record.recordId];
		Check(quotedSales.Contains("750 sold"), "The P&D offer saves the sales evidence it was based on");
		region.Value.unitsSoldTotal = 900;
		var buyer = CompetitorManager.Instance.GetOperatingLabels().First(l => !l.isPlayerOwned);
		desk.StageMasterOfferForChecks(new MasterDealOffer {
			Id = "regional_fixture", BuyerLabelId = buyer.labelId, BuyerName = buyer.labelName, RecordId = record.recordId,
			ArtistId = artistId, Title = record.title, Released = true, ExpiresDay = desk.SceneDay + 3,
			SalesEvidence = desk.RegionalSalesEvidence(record.recordId), Terms = new() {
				new MasterDealTerms { Kind = MasterDealKind.Lease, Advance = 500f, RoyaltyRate = .05f, TermWeeks = 52 }
			}
		});
		float cash = desk.Label.cashReserves;
		panel.OpenAtTab("CATALOG");
		await Frame();
		// The log lists titles; the comparison is on the record's own card, the repress behind its order form.
		var row = Nodes(panel).OfType<Button>().Single(b => b.IsVisibleInTree() && b.HasMeta("record_id") && b.GetMeta("record_id").AsString() == record.recordId);
		row.EmitSignal(Button.SignalName.Pressed);
		await Frame();
		await Press(panel, "ORDER A REPRESS");
		Check(Shows(panel, "Minimum repress") && Shows(panel, "the master comes back after 52 weeks")
			&& Shows(panel, "750 sold") && Shows(panel, "900 sold") && Shows(panel, "$800 advance"), "The catalog compares an independent repress, a title lease, and a P&D offer");
		await Press(panel, "REVIEW P&D OFFER");
		Check(Shows(panel, "earned the offer") && Shows(panel, "750 sold") && Shows(panel, "bank check"), "The P&D offer identifies the record and its regional sales");
		Check(Mathf.IsEqualApprox(desk.Label.cashReserves, cash) && desk.Label.activeDeal == null, "Reviewing terms leaves cash and rights alone");
	}

	private async Task CheckOneStopReferral(PlayerDesk desk, PlayerDeskPanel panel, PlayerDesk.PlayerStop shop) {
		const string recordId = "selling_week_check";
		var clock = TimeManager.Instance;
		var oneStop = desk.StopsInCity(desk.CurrentCityId).First(s => s.Kind == PlayerDesk.StopKind.OneStop);
		desk.QueueRingForChecks(oneStop, recordId, PlayerDesk.InboundCallReason.OneStopTest, shop.StopId);
		var snapshot = desk.CaptureState();
		Check(snapshot.PendingRings.Any(r => r.StopId == oneStop.StopId && r.ReferringStopId == shop.StopId),
			"The warehouse invitation saves the referring counter before it rings");
		Check(desk.RestoreState(snapshot, out var message), message);
		var ring = desk.PendingRingsForChecks.Single(r => r.StopId == oneStop.StopId && r.RecordId == recordId);
		int minute = ring.Tries[0];
		clock.RestoreClock(LocalSceneRoomService.Date(ring.Day), minute / 60, minute % 60);
		desk.ResolveRingsForChecks(inOffice: true);
		Check(desk.CaptureState().InboundCalls.Any(c => c.StopId == oneStop.StopId && c.ReferringStopId == shop.StopId),
			"The answered warehouse invitation keeps the named referral");
		Check(desk.AppointmentBook().Any(e => e.Kind == BookEntryKind.WarehouseVisit && e.What.Contains(shop.DisplayName)),
			"The Book shows where the warehouse heard about the record");
		panel.OpenCityMap(oneStop.StopId);
		await Frame();
		await Arrive(panel, oneStop.StopId);
		Check(Shows(panel, "Trial carton") && Shows(panel, $"Referred by {desk.OneStopReferral(shop.StopId)}"),
			"The warehouse pin shows the test carton and named referral");
		await Press(panel, "VISIT THE WAREHOUSE");
		Check(desk.StopsInCity(desk.CurrentCityId).Single(s => s.StopId == oneStop.StopId).OneStopUnlocked,
			"The visit opens the wholesale account");
		Check(!desk.HasOpenCall(oneStop.StopId, recordId), "The visit clears the warehouse invitation");
	}

	private async Task CheckWorkingDay(PlayerDesk desk, PlayerDeskPanel panel, PlayerDesk.PlayerStop shop, PlayerDesk.PlayerStop station) {
		var clock = TimeManager.Instance;
		clock.RestoreClock(clock.CurrentDate, 9);
		int now = desk.NowMinute;
		panel.OpenCityMap(shop.StopId);
		await Frame();
		await Press(panel, "PENCIL IN A VISIT");
		await Press(panel, "WRITE IN THE DIARY");
		Check(desk.ErrandAt(shop.StopId)?.Day == desk.SceneDay && desk.NowMinute == now, "Writing a visit in The Book costs no time");

		const string recordId = "record_shop_check";
		var contact = desk.AddRolodexCardForChecks(ChartManager.Instance.GetRadioStation(station.StationId));
		contact.appointmentRecordId = recordId;
		contact.appointmentExpiresWeek = ChartManager.Instance.GetCurrentChartWeek() + 2;
		var snapshot = desk.CaptureState();
		snapshot.PencilledErrands = JsonSerializer.Deserialize<List<PencilledErrand>>(
			JsonSerializer.Serialize(snapshot.PencilledErrands, SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions);
		desk.CrossOffErrand(shop.StopId);
		Check(desk.RestoreState(snapshot, out var message), message);
		Check(desk.ErrandAt(shop.StopId)?.Day == desk.SceneDay, "A pencilled visit survives restoring the label");
		Check(desk.TownLocation == (snapshot.TownStopId ?? PlayerDesk.TownOffice), "Restoring the label keeps its town location");

		panel.OpenAppointmentBook(desk);
		await Frame();
		Check(Shows(panel, "PENCILLED") && Shows(panel, "DUE BY") && Shows(panel, contact.displayName),
			"The Book distinguishes a pencilled visit and a named DJ’s deadline");
		bool On(string part, string words) => panel.FindChild(part, true, false) is Control sheet && Shows(sheet, words);
		int today = desk.SceneDay, due = desk.AppointmentBook().Single(e => e.Kind == BookEntryKind.DjListen).Day;
		Check(On("DiaryLeft", "PENCILLED") && On("DiarySlip", contact.displayName), "Today's visit is on today's page and what's owed is on the loose sheet");
		await PressDay(panel, due);
		Check(On("DiaryLeft", "LAST DAY") && On("DiaryLeft", LocalSceneRoomService.Date(due).DayName), "The deadline is marked on its own day's page");
		await Press(panel, "TURN THE PAGE");
		Check(On("DiaryLeft", LocalSceneRoomService.Date(due + 2).DayName) && On("DiaryRight", LocalSceneRoomService.Date(due + 3).DayName), "The page turns two days on");
		await Press(panel, "TODAY");
		Check(On("DiaryLeft", LocalSceneRoomService.Date(today).DayName) && On("DiaryRight", "Tomorrow") && desk.NowMinute == now, "Reading the diary costs no time");
		var open = Nodes(panel).OfType<Button>().Single(b => b.IsVisibleInTree() && b.HasMeta("book_destination")
			&& b.GetMeta("book_destination").AsString() == station.StopId);
		open.EmitSignal(Button.SignalName.Pressed);
		await Frame();
		Check(panel.StreetOpen && desk.NowMinute == now, "The Book opens a promised listen’s station for free");
		await Arrive(panel, station.StopId);
		Check(Shows(panel, "is expecting"), "The station shows the promised listen on arrival");
		await Press(panel, "HAND OVER THE PROMISED ACETATE");
		Check(!desk.AppointmentBook().Any(e => e.Kind == BookEntryKind.DjListen), "Keeping the promised listen clears it from The Book");
		panel.OpenAppointmentBook(desk);
		await Frame();
		await Press(panel, "CROSS OFF");
		Check(desk.ErrandAt(shop.StopId) == null, "Crossing off a visit removes it from the route");
	}

	private async Task PressDay(PlayerDeskPanel panel, int day) {
		Nodes(panel).OfType<Button>().First(b => b.IsVisibleInTree() && b.HasMeta("diary_day") && b.GetMeta("diary_day").AsInt32() == day).EmitSignal(Button.SignalName.Pressed);
		await Frame();
	}

	private async Task CheckTerritoryCard(PlayerDesk desk, PlayerDeskPanel panel) {
		TimeManager.Instance.RestoreClock(TimeManager.Instance.CurrentDate, 9);
		panel.OpenAtTab("DISTRIBUTION");
		await Frame();
		typeof(PlayerDeskPanel).GetMethod("DrawTerritoryCard", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
			.Invoke(panel, new object[] { desk, desk.Label });
		await Frame();
		var card = (Control)panel.FindChild("TerritoryCard", true, false);
		Check(ChartManager.Instance.GetAllRegions().All(r => Shows(card, r.regionName)), "The territory card has a line for every market");
		var calls = Nodes(card).OfType<Button>().Where(b => b.HasMeta("territory")).ToList();
		Check(calls.Select(b => b.GetMeta("territory").AsString()).OrderBy(id => id, StringComparer.Ordinal)
			.SequenceEqual(desk.GetPlaceableMarkets().Select(r => r.regionId).OrderBy(id => id, StringComparer.Ordinal)) && calls.Count > 0,
			"You can call on exactly the markets with a house that has room");
		int before = desk.NowMinute;
		calls[0].EmitSignal(Button.SignalName.Pressed);
		await Frame();
		Check(desk.NowMinute == before + PlayerDesk.DistributionMinutes, "A pitch from the card takes its two hours");
	}

	private async Task CheckSellingWeek(PlayerDesk desk, PlayerDeskPanel panel, SimulatedArtist act) {
		const string id = "selling_week_check";
		var clock = TimeManager.Instance;
		clock.RestoreClock(clock.CurrentDate, 9);
		var run = desk.PressFirstSingleForChecks(id, 45, 0f, clock.CurrentDate, clock.CurrentDate);
		var record = desk.Planned.Single(single => single.Master.Record.recordId == id).Master.Record;
		record.artistId = act.artistId;
		record.artistName = act.stageName;
		run.PromoQuantity = 5;
		desk.DeliverArrivedPressingsForChecks(clock.CurrentDate);
		var leads = desk.SellingLeads(id);
		var counter = leads.First(l => l.Stop.Kind == PlayerDesk.StopKind.Shop).Stop;
		Check(leads.Count(l => l.Stop.Kind is PlayerDesk.StopKind.Shop or PlayerDesk.StopKind.Op) == 2
			&& leads.Any(l => l.Stop.Kind == PlayerDesk.StopKind.Station), "Delivery exposes two local outlets and a station");

		panel.OpenAtTab("CATALOG");
		await Frame();
		Check(Shows(panel, "40 sellable   ·   5 promo"), "The record stack shows the delivered stock split");
		int before = desk.NowMinute;
		panel.OpenCityMap(PlayerDesk.TownOffice);
		await Frame();
		await Press(panel, counter.DisplayName.ToUpperInvariant());
		Check(panel.StreetOpen && desk.NowMinute == before, "A selling lead opens its counter without spending time");
		await Arrive(panel, counter.StopId);
		await Press(panel, "CONSIGN");
		Check(counter.OnHand.TryGetValue(id, out var lot) && lot.Remaining > 0, "The counter uses the real consignment ledger");

		desk.StockFor(id).Remaining = 0;
		lot.Placed = lot.Remaining = 6;
		lot.ReturnRequested = true;
		int usable = lot.Remaining - desk.ScuffedCopies(lot.Remaining, counter.StopId, id);
		counter.OpenBalance = 8f;
		var other = desk.StopsInCity(desk.CurrentCityId).First(s => s.Kind == PlayerDesk.StopKind.Shop && s != counter);
		other.OpenBalance = 5f;
		panel.OpenCityMap(counter.StopId);
		await Frame();
		Check(Shows(panel, "No sellable copies on hand") && Shows(panel, "return requested"), "Stockout leaves the account and return visible");
		float cash = desk.Label.cashReserves;
		float fare = desk.ErrandTransitTo(counter.StopId).Fare;
		await Press(panel, "COLLECT ACCOUNT BALANCE");
		Check(Mathf.IsEqualApprox(desk.Label.cashReserves, cash + 8f - fare) && counter.OpenBalance == 0f && other.OpenBalance == 5f,
			"Stockout collection banks only that account’s balance, less fare");
		Check(!desk.CollectCounterBalance(counter.StopId, out _), "The same balance cannot be collected twice");
		await Press(panel, "PICK UP RETURN");
		Check(!lot.ReturnRequested && lot.Remaining == 0 && desk.StockFor(id).Remaining == usable,
			"Return pickup clears the shelf and puts usable copies back in stock");

		other.OnHand[id] = new PlayerDesk.ConsignmentLot { Remaining = 7, Placed = 7, ReturnRequested = true };
		clock.RestoreClock(clock.CurrentDate, 9);
		panel.OpenCityMap(other.StopId);
		await Frame();
		Check(!Shows(panel, "Return waiting") && !Shows(panel, "7 on shelf"), "A storefront preview hides the shop's stock and return");
		await Arrive(panel, other.StopId);
		Check(Shows(panel, "7 on shelf") && other.StockReport.Records[id].Remaining == 7,
			"Arriving at the shop reveals the shelf count and records what you saw");
		other.OnHand.Remove(id);
	}

	private async Task Arrive(PlayerDeskPanel panel, string stopId, PlayerDesk.TownMode? chosen = null) {
		var desk = PlayerDesk.Instance;
		if (desk.IsAtTownStop(stopId)) return;
		var mode = chosen ?? desk.DefaultTownMode(stopId);
		int expected = desk.NowMinute + desk.TownTravelQuote(stopId, mode).Minutes;
		string caption = mode switch { PlayerDesk.TownMode.Bus => "BUS ·", PlayerDesk.TownMode.Car => "DRIVE ·", _ => "WALK ·" };
		await Press(panel, caption);
		Check(desk.IsAtTownStop(stopId) && desk.NowMinute == expected && desk.CaptureState().TownStopId ==
			(stopId == PlayerDesk.TownOffice || SceneRoomCatalog.Get(stopId) != null ? null : stopId),
			"The trip reaches the intended stop on the quoted clock and captures its location");
	}

	private static void Check(bool ok, string detail) {
		if (!ok) throw new InvalidOperationException(detail);
		GD.Print("ok: " + detail);
	}

	private async Task Frame() {
		await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
	}

	private static IEnumerable<Node> Nodes(Node root) {
		if (root.IsQueuedForDeletion()) yield break;
		yield return root;
		foreach (Node child in root.GetChildren())
			foreach (var node in Nodes(child)) yield return node;
	}

	private static bool Shows(Node root, string text) => Nodes(root).OfType<Label>()
		.Any(label => label.IsVisibleInTree() && label.Text.Contains(text, StringComparison.Ordinal));

	private static bool ShowsButton(Node root, string text) => Nodes(root).OfType<Button>()
		.Any(button => button.IsVisibleInTree() && button.Text.StartsWith(text, StringComparison.Ordinal));

	private async Task Press(Node root, string text) {
		var button = Nodes(root).OfType<Button>().Single(b => b.IsVisibleInTree() && b.Text.StartsWith(text, StringComparison.Ordinal));
		Check(!button.Disabled, "Enabled: " + text);
		button.EmitSignal(Button.SignalName.Pressed);
		await Frame();
	}
}
