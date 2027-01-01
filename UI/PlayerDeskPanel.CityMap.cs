using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using MapKind = CityShopMap.Kind;

public partial class PlayerDeskPanel {
	internal const string BackToCityMap = "‹ BACK TO CITY MAP";
	internal bool StudioReturnsToMap { get; set; }

	private enum StreetPage { Map, Sets, Road, BandRoom, StationCall }
	private const string OfficePin = PlayerDesk.TownOffice, StudioPin = PlayerDesk.TownStudio, BandRoomPin = PlayerDesk.TownBandRoom;
	private StreetPage? streetPage;
	private MapKind? streetFilter;
	private string streetCityId, selectedTownPin;
	private PanelContainer streetOverlay;
	private VBoxContainer streetMapColumn, streetContent, officeContent;
	private ScrollContainer streetContentScroll, officeContentScroll;
	private HBoxContainer streetCommands;
	private HFlowContainer streetShortcuts;
	private Label streetTitle, streetDate;
	private TimeCard streetTime;
	private Button streetBack, streetClose;
	private Action afterTownReturn;

	private void BuildStreetOverlay() {
		streetOverlay = new PanelContainer { Name = "CityMapOverlay", Visible = false };
		streetOverlay.AddThemeStyleboxOverride("panel", PaperStyleBox.Sheet(Paper, 24, 18, 8));
		AddChild(streetOverlay);
		streetOverlay.SetAnchorsAndOffsetsPreset(LayoutPreset.Center);
		streetOverlay.GrowHorizontal = streetOverlay.GrowVertical = GrowDirection.Both;
		streetOverlay.OffsetLeft = -740;
		streetOverlay.OffsetRight = 740;
		streetOverlay.OffsetTop = -450;
		streetOverlay.OffsetBottom = 450;

		var stack = new VBoxContainer();
		stack.AddThemeConstantOverride("separation", 12);
		streetOverlay.AddChild(stack);
		var header = new HBoxContainer();
		header.AddThemeConstantOverride("separation", 14);
		stack.AddChild(header);
		var identity = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		header.AddChild(identity);
		streetTitle = new Label();
		streetTitle.AddThemeFontOverride("font", PaperTheme.Elite);
		streetTitle.AddThemeFontSizeOverride("font_size", 28);
		streetTitle.AddThemeColorOverride("font_color", Ink);
		identity.AddChild(streetTitle);
		var status = new HBoxContainer();
		status.AddThemeConstantOverride("separation", 12);
		identity.AddChild(status);
		streetDate = new Label { VerticalAlignment = VerticalAlignment.Center };
		streetDate.AddThemeFontOverride("font", PaperTheme.TypedBold);
		streetDate.AddThemeColorOverride("font_color", Ink);
		status.AddChild(streetDate);
		streetTime = new TimeCard();
		status.AddChild(streetTime);
		streetCalendar = Btn("CALENDAR  ▼");
		streetCalendar.Name = "StreetCalendar";
		streetCalendar.Pressed += ToggleFolderTime;
		streetBack = Btn("‹ CITY MAP");
		streetBack.SizeFlagsVertical = SizeFlags.ShrinkCenter;
		streetBack.Pressed += () => {
			if (streetPage == StreetPage.StationCall) PlayerDesk.Instance.EndCall(PlayerDesk.Instance.ActiveCall);
			ShowStreetPage(StreetPage.Map);
		};
		header.AddChild(streetBack);
		streetClose = Btn("RETURN TO OFFICE");
		streetClose.SizeFlagsVertical = SizeFlags.ShrinkCenter;
		streetClose.Pressed += ClosePanel;
		header.AddChild(streetClose);

		var split = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
		split.AddThemeConstantOverride("separation", 16);
		stack.AddChild(split);
		streetMapColumn = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.85f };
		streetMapColumn.AddThemeConstantOverride("separation", 10);
		split.AddChild(streetMapColumn);
		var inspector = new PanelContainer { Name = "CityMapInspector", SizeFlagsHorizontal = SizeFlags.ExpandFill };
		inspector.AddThemeStyleboxOverride("panel", PaperStyleBox.Sheet(new Color("f7ecd2"), 16, 12, 4));
		split.AddChild(inspector);
		streetContentScroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
		var inspection = new VBoxContainer();
		inspection.AddThemeConstantOverride("separation", 10);
		inspector.AddChild(inspection);
		streetContentScroll.SizeFlagsVertical = SizeFlags.ExpandFill;
		inspection.AddChild(streetContentScroll);
		streetShortcuts = new HFlowContainer { Visible = false };
		streetShortcuts.AddThemeConstantOverride("h_separation", 8);
		streetShortcuts.AddThemeConstantOverride("v_separation", 6);
		inspection.AddChild(streetShortcuts);
		streetContent = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		streetContent.AddThemeConstantOverride("separation", 10);
		streetContentScroll.AddChild(streetContent);
		streetCommands = new HBoxContainer();
		stack.AddChild(streetCommands);
		streetCommands.AddChild(streetCalendar);
	}

	private void UseStreetLayout(bool show) {
		if (liveSet != null && (!show || streetPage != StreetPage.Sets || (theSetQueue.Count == 0 && !VenueTalkActive))) {
			liveSet.Hide();
			gigShade.Hide();
			Clear(liveSet);
		}
		if (streetOverlay.Visible && !show) {
			Clear(streetContent);
			Clear(streetMapColumn);
			Clear(streetShortcuts);
		}
		folder.Visible = !show;
		streetOverlay.Visible = show;
		contentRoot = show ? streetContent : officeContent;
		contentScroll = show ? streetContentScroll : officeContentScroll;
		var commands = show ? streetCommands : alertRow;
		if (idleRow.GetParent() != commands) idleRow.Reparent(commands);
		var bookParent = show ? streetCommands : folderHeader;
		if (bookButton.GetParent() != bookParent) {
			bookButton.Reparent(bookParent);
			if (!show) folderHeader.MoveChild(bookButton, 2);
		}
	}

	internal void OpenCityMap(string pin = null) {
		streetFilter = null;
		streetCityId = PlayerDesk.Instance?.CurrentCityId;
		selectedTownPin = pin;
		afterTownReturn = null;
		OpenStreet(StreetPage.Map);
	}

	private void OpenStreet(StreetPage page) {
		if (PlayerDesk.Instance is not { HasLabel: true, IsGameOver: false }) return;
		LeaveRolodex();
		browsingSaves = false;
		PlayerDesk.Instance.EndCall(PlayerDesk.Instance.ActiveCall);
		streetContentScroll.ScrollVertical = 0;
		streetPage = page;
		Open();
	}

	private void ShowStreetPage(StreetPage page) {
		streetPage = page;
		streetContentScroll.ScrollVertical = 0;
		Refresh();
	}

	private void RefreshStreet(PlayerDesk desk, TimeManager time) {
		if (streetCityId != desk.CurrentCityId) {
			streetCityId = desk.CurrentCityId;
			selectedTownPin = null;
			streetFilter = null;
			afterTownReturn = null;
		}
		streetTitle.Text = (desk.CurrentCity?.name ?? "Town").ToUpperInvariant() + " — HIT THE TOWN";
		streetDate.Text = $"{time.CurrentDate.DayName[..3]} {time.CurrentDate.ToHeadlineString()}  ·  {time.GetTimeString()}  ·  {Money(desk.Label.cashReserves)} cash";
		streetTime.Set(time, desk);
		if (streetPage == StreetPage.StationCall && (desk.ActiveCall == null || desk.ActiveCall.stage == CallStage.Ended))
			streetPage = StreetPage.Map;
		streetBack.Visible = streetPage != StreetPage.Map;
		streetClose.Text = desk.AtHome ? "RETURN TO OFFICE"
			: $"{HomeVerb(desk)} ({desk.TravelQuote(desk.CurrentCityId, desk.Label.homeCityId).Hours}h)";
		streetClose.TooltipText = desk.AtHome ? "" : $"The office is back in {desk.Label.headquartersCity}.";
		idleRow.Visible = !desk.InStudio;
		bookButton.Visible = !desk.InStudio;
		streetCalendar.Disabled = desk.InStudio;
		RefreshPickUp(desk);

		Clear(streetMapColumn);
		Clear(content);
		streetMapColumn.Visible = streetPage == StreetPage.Map;
		Clear(streetShortcuts);
		streetShortcuts.Hide();
		streetContent.CustomMinimumSize = streetMapColumn.Visible ? new Vector2(420, 0) : Vector2.Zero;
		switch (streetPage) {
			case StreetPage.Map: DrawCityMap(desk, time); break;
			case StreetPage.Sets: if (!RenderTheSet(desk)) PageAandR(); break;
			case StreetPage.Road: PageStreetDistribution(); break;
			case StreetPage.BandRoom: PageBandRoom(); break;
			case StreetPage.StationCall: PageCall(desk, desk.ActiveCall); break;
		}
		SyncLienStage(desk);
		ShowLienMorningIfPending(desk);
		ShowLienNoticeIfPending(desk);
		ShowHolderMoveIfPending(desk);
		HighlightFirstWeekTarget(desk);
	}

	private void DrawCityMap(PlayerDesk desk, TimeManager time) {
		int today = LocalSceneRoomService.Day(time.CurrentDate);
		var sets = desk.ScoutingItinerary().Where(set => set.Day == today).ToList();
		var rooms = LocalScenes.Rooms
			? SceneRoomCatalog.ForPlace(LocalScenePersistenceService.SceneIdFor(desk.CurrentCityId)).Where(room => room.IsPerformance).ToArray()
			: Array.Empty<SceneRoomProfile>();
		var accounts = desk.StopsInCity(desk.CurrentCityId)
			.Where(stop => stop.Kind is PlayerDesk.StopKind.Shop or PlayerDesk.StopKind.Station
				|| stop.Kind == PlayerDesk.StopKind.Op && (stop.Relationship > 0f || desk.OrdersAt(stop.StopId).Any() || stop.StopId == selectedTownPin || desk.IsAtTownStop(stop.StopId))
				|| stop.Kind == PlayerDesk.StopKind.OneStop && (stop.OneStopUnlocked || desk.OrdersAt(stop.StopId).Any() || desk.ErrandAt(stop.StopId) != null)).ToArray();
		bool studioInTown = desk.AtHome || desk.ActiveStudioTrip is { } trip && trip.CityId == desk.CurrentCityId;
		bool canBook = studioInTown && desk.Roster.Any() && !desk.FirstWeekStudioTomorrow;
		bool bandAvailable = BandLife.RosterChurn && desk.Roster.Any();
		var pins = new List<CityShopMap.Stop>();
		foreach (var stop in accounts) {
			var kind = stop.Kind switch {
				PlayerDesk.StopKind.Shop => MapKind.Shop,
				PlayerDesk.StopKind.Station => MapKind.Radio,
				_ => MapKind.Trade
			};
			string note = desk.GermainLedgerStopVerb(stop.StopId) ?? (desk.OrdersAt(stop.StopId).Any() ? "Order waiting" :
				PlayerDesk.ReportedCounterStock(stop).Any(pair => pair.Value.ReturnRequested) ? "Return waiting"
				: PlayerDesk.ReportedCounterBalance(stop) > 0f ? "Cash to collect" : null);
			pins.Add(new(stop.StopId, stop.DisplayName, kind, Active: note != null, Note: note));
		}
		foreach (var venue in LocalScenes.Rooms ? Array.Empty<PlayerDesk.ScoutingVenue>() : VenueOrder) {
			var (opens, closes) = PlayerDesk.VenueHours(venue);
			pins.Add(new(venue.ToString(), VenueTitle[venue], MapKind.Venue, Active: time.CurrentHour >= opens && time.CurrentHour < closes));
		}
		foreach (var room in rooms) {
			var showings = sets.Where(set => set.RoomId == room.Id).ToArray();
			pins.Add(new(room.Id, room.Name, MapKind.Venue, Active: showings.Length > 0,
				Note: showings.Any(set => set.Playing) ? "Playing now" : showings.Length > 0 ? "Set today" : null));
		}
		pins.Add(new(OfficePin, desk.AtHome ? desk.Label.labelName + " office" : "Motel", MapKind.Office));
		pins.Add(new(StudioPin, "Studio", MapKind.Studio, Active: desk.Session != null, Muted: desk.Session == null));
		pins.Add(new(BandRoomPin, "Band Room", MapKind.BandRoom, Muted: !bandAvailable));

		if (streetFilter == MapKind.Radio && !pins.Any(pin => pin.Category == MapKind.Radio)) {
			var phones = Btn(desk.AtHome ? "NO RADIO CONTACTS · WORK THE PHONES" : "NO KNOWN RADIO CONTACTS IN THIS TOWN");
			phones.Disabled = !desk.AtHome;
			phones.Pressed += () => OpenFirstReleasePhones();
			streetMapColumn.AddChild(phones);
		}

		var map = new CityShopMap { Name = "TownMap" };
		string initial = desk.Label.labelName?.Trim() is { Length: > 0 } name ? name[..1].ToUpperInvariant() : "O";
		map.SetLocations(desk.TownLayout(desk.CurrentCityId), pins, desk.TownLocation, selectedTownPin, initial,
			stop => stop.Id == desk.TownLocation || streetFilter == null || stop.Category == MapKind.Office || stop.Category == streetFilter
				|| streetFilter == MapKind.Studio && stop.Category == MapKind.BandRoom,
			id => { afterTownReturn = null; selectedTownPin = id; ShowStreetPage(StreetPage.Map); }, desk.CurrentCity?.name);
		var printed = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
		printed.AddThemeConstantOverride("separation", 0);
		streetMapColumn.AddChild(printed);
		printed.AddChild(map);
		// The key is printed under the map, and it's also how you pick which pins to look at.
		var mapKey = new MapKeyStrip();
		printed.AddChild(mapKey);
		void Key(string caption, MapKind? kind) => mapKey.Add(caption, kind, kind is { } k ? CityShopMap.Glyph(k, initial) : null, kind == streetFilter, () => {
			streetFilter = kind;
			selectedTownPin = null;
			afterTownReturn = null;
			ShowStreetPage(StreetPage.Map);
		});
		Key("ALL", null);
		Key("VENUES", MapKind.Venue);
		Key("RECORD SHOPS", MapKind.Shop);
		if (pins.Any(pin => pin.Category == MapKind.Trade)) Key("TRADE", MapKind.Trade);
		Key("RADIO", MapKind.Radio);
		Key("STUDIO & BAND ROOM", MapKind.Studio);
		mapKey.Add(desk.AtHome ? "OFFICE" : "MOTEL", MapKind.Office, initial, false, null);
		var road = Btn("REGIONAL TRAVEL & OTHER STOPS");
		road.Pressed += () => ShowStreetPage(StreetPage.Road);
		streetMapColumn.AddChild(road);

		var selected = pins.FirstOrDefault(pin => pin.Id == selectedTownPin);
		if (selected == null) {
			Body($"You are at {desk.TownStopName(desk.TownLocation)}.");
			DrawRoutePreview(desk, time);
			Heading("PLAYING TODAY");
			if (sets.Count == 0) Body("No more sets to catch today.");
			else content.AddChild(FaintLine("Pick a set to go to it."));
			TiredEar(desk, sets);
			foreach (var set in sets) { ScoutingSetPreview(desk, set, linkVenue: false, compact: true); PressRule(1, 0.25f); }
			StreetScoutingLink("ALL UPCOMING SETS / VENUES", "FIND A SET");
			StreetScoutingLink("CARD BOX", "CARD BOX");
			streetShortcuts.Show();
			if (!desk.AtHome) DrawDriveHome(desk);
			return;
		}

		var back = Btn("‹ BACK TO TODAY'S LIST");
		back.Pressed += () => { afterTownReturn = null; selectedTownPin = null; ShowStreetPage(StreetPage.Map); };
		content.AddChild(back);
		var title = Heading(selected.Name);
		title.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		if (selected.Category == MapKind.Shop && desk.StopsInCity(desk.CurrentCityId).FirstOrDefault(stop => stop.StopId == selected.Id) is { } account)
			DrawShopAccount(desk, account);
		if (selected.Category != MapKind.Office || desk.AtHome) content.AddChild(FaintLine(map.District(selected.Id)));
		bool present = desk.IsAtTownStop(selected.Id);
		if (present) content.AddChild(FaintLine("YOU ARE HERE"));
		else {
			if (selected.Category == MapKind.Office && afterTownReturn != null) {
				var prompt = StudioText(content, desk.AtHome
					? "Pick Walk, Bus, or Drive below to return to the office."
					: "Pick Walk, Bus, or Drive below to return to the depot.", 14, Rust, PaperTheme.SansBold);
				prompt.Name = "ReturnToOfficePrompt";
			}
			DrawTownTrips(desk, selected.Id, sets.FirstOrDefault(set => set.RoomId == selected.Id));
		}
		switch (selected.Category) {
			case MapKind.Office:
				if (desk.AtHome) Body("Your label's office.");
				else {
					Body($"A ${PlayerDesk.HotelNightly:N0} motel room in {desk.CurrentCity?.name}. You won't wake fresh here. The office is in {desk.Label.headquartersCity}.");
					if (desk.ActiveStudioTrip is { } stay && desk.Roster.FirstOrDefault(a => a.artistId == stay.ArtistId) is { } guest)
						Body($"{guest.stageName} {ActGrammar.Verb(guest, "is", "are")} staying here too.");
				}
				if (present) DrawSellingWeek(desk);
				if (!desk.AtHome) DrawDriveHome(desk);
				break;
			case MapKind.Venue when !LocalScenes.Rooms:
				var venue = Enum.Parse<PlayerDesk.ScoutingVenue>(selected.Id);
				Body(VenueCharacter[venue]);
				if (present) content.AddChild(LegacyScoutButton(venue));
				break;
			case MapKind.Venue:
				var room = rooms.First(r => r.Id == selected.Id);
				Body(Phrase.Capitalize(room.Programming(time.CurrentDate.year)) + ".");
				Body(SceneRoomCharacter.Crowd(room.Kind));
				Body($"Usual hours {Hour12(room.OpenHour)}–{Hour12(room.CloseHour)}");
				var bill = sets.Where(set => set.RoomId == room.Id).ToArray();
				Heading(bill.Length > 0 ? "PLAYING TODAY" : "NO MORE SETS TO CATCH TODAY");
				foreach (var set in bill) ScoutingSetPreview(desk, set, linkVenue: false, compact: true, alone: bill.Length == 1, atRoom: true);
				if (present) {
					DrawRoomTrade(desk, time, room);
					DrawMapRoomTable(desk, time, room);
				}
				var calendar = Btn("VENUE CALENDAR & BOOKER");
				calendar.Pressed += () => OpenScoutingVenue(desk, room.Id);
				content.AddChild(calendar);
				break;
			case MapKind.Shop:
			case MapKind.Radio:
			case MapKind.Trade:
				var stop = accounts.First(account => account.StopId == selected.Id);
				DrawPencilledErrand(desk, stop);
				if (!present) {
					if (stop.Kind == PlayerDesk.StopKind.Shop) Body(PlayerDesk.ShopWindow(stop));
					if (selected.Note != null) Body(selected.Note);
					break;
				}
				DrawLedgerLead(desk, stop);
				switch (stop.Kind) {
					case PlayerDesk.StopKind.Shop: DrawRecordShop(desk, stop); break;
					case PlayerDesk.StopKind.Station: DrawRadioStation(desk, stop); break;
					case PlayerDesk.StopKind.Op:
						DrawCounterBusiness(desk, stop);
						DrawCounterTradeLeads(desk, stop);
						var (operatorStock, operatorPick) = TownSellablePicker(desk);
						content.AddChild(StopSlip(desk, stop, stop.Kind, operatorStock, operatorPick, desk.HasWorkedStopToday(stop.StopId)));
						break;
					case PlayerDesk.StopKind.OneStop:
						var (cartonStock, cartonPick) = TownSellablePicker(desk);
						content.AddChild(OneStopSlip(stop, cartonStock, cartonPick, desk.OrdersAt(stop.StopId).Any()));
						break;
				}
				break;
			case MapKind.Studio:
				Body(desk.Session is { } session ? $"Recording date open · {session.Room?.Name ?? "Studio"}" : "No session booked.");
				if (!present) break;
				var studio = Btn(desk.Session != null ? "RETURN TO STUDIO" : "TAKE INTO STUDIO");
				studio.Disabled = desk.Session == null && !canBook;
				if (studio.Disabled) Body(!studioInTown ? "Drive home to book a room with your act."
					: !desk.Roster.Any() ? "Sign an act before booking a room." : "Turn in and book the room tomorrow.");
				studio.Pressed += () => UIManager.Instance?.OpenOfficeStudio();
				content.AddChild(studio);
				break;
			case MapKind.BandRoom:
				Body(!BandLife.RosterChurn ? "Nobody is waiting to see you."
					: !desk.Roster.Any() ? "Sign an act to start working with the band."
					: $"{Plural.Of(desk.PendingVisits().Count, "visit")} waiting.");
				if (!present) break;
				var band = Btn("ENTER BAND ROOM");
				band.Disabled = !bandAvailable;
				band.Pressed += () => ShowStreetPage(StreetPage.BandRoom);
				content.AddChild(band);
				break;
		}
	}

	/// <summary>Leaving the street is a journey, so it is asked, not assumed: across town to the office, or, out of town,
	/// the whole road home.</summary>
	private bool PlanReturnToDesk() {
		if (leavingAnyway || streetPage == null || PlayerDesk.Instance is not { HasLabel: true, IsGameOver: false } desk
			|| desk.AtHome && desk.IsAtTownStop(OfficePin)) return false;
		if (streetPage == StreetPage.StationCall) desk.EndCall(desk.ActiveCall);
		if (desk.AtHome) AskWayBack(desk);
		else AskWayHome(desk);
		return true;
	}

	private bool leavingAnyway;

	/// <summary>The office's "you're away" card: the street, with the question of the road home already asked.</summary>
	internal void HeadHome() {
		OpenCityMap();
		PlanReturnToDesk();
	}

	private static string HomeVerb(PlayerDesk desk) => desk.ActiveMode switch {
		PlayerDesk.TransportMode.Bus => "BUS HOME", PlayerDesk.TransportMode.Taxi => "CAB HOME", _ => "DRIVE HOME"
	};

	private void AskWayBack(PlayerDesk desk) {
		var modal = PaperModal.Open(this, "HEAD BACK TO THE OFFICE?", 620, () => afterTownReturn = null);
		modal.AddText($"You're out in town, at {desk.TownStopName(desk.TownLocation)}. How are you getting back?");
		afterTownReturn = ClosePanel;
		foreach (var mode in Enum.GetValues<PlayerDesk.TownMode>())
			if (mode != PlayerDesk.TownMode.Car || desk.HasCar)
				modal.Body.AddChild(TownTripButton(desk, OfficePin, mode, null, modal.Close));
		modal.AddButton("STAY OUT", () => afterTownReturn = null);
	}

	private void AskWayHome(PlayerDesk desk) {
		var (hours, cost) = desk.TravelQuote(desk.CurrentCityId, desk.Label.homeCityId);
		var modal = PaperModal.Open(this, $"YOU'RE OUT OF TOWN, IN {desk.CurrentCity?.name?.ToUpperInvariant()}", 700);
		modal.AddText($"The office is back in {desk.Label.headquartersCity}, {hours}h away{(cost > 0 ? $", ${cost:N0}" : "")}. " +
			"Writing, teaching songs, the plant and the post all wait until you're home.");
		if (desk.ActiveStudioTrip is { } stay && desk.Roster.FirstOrDefault(a => a.artistId == stay.ArtistId) is { } guest)
			modal.AddText($"{guest.stageName} came up with you to record.");
		if (desk.InStudio) modal.AddText("There's a studio date open. Finish or abandon it before you leave.");
		modal.AddButton("STAY HERE", null);
		modal.AddButton("OPEN MY PAPERS", () => {
			leavingAnyway = true;
			try { ClosePanel(); } finally { leavingAnyway = false; }
		});
		var home = modal.AddButton($"{HomeVerb(desk)} ({hours}h)", () => {
			bool ok = desk.DriveHome(out string message);
			Say(message, ok);
			Refresh();
		}, PaperModal.ButtonKind.Primary);
		home.Disabled = desk.InStudio;
		AddTravelTonightPreview(home, desk, hours);
	}

	internal void ReturnFromStudioToCatalog() {
		OpenCityMap(OfficePin);
		afterTownReturn = () => OpenAtTab("CATALOG");
	}

	private void DrawTownTrips(PlayerDesk desk, string stopId, ScoutingOpportunity set) {
		Body($"From {desk.TownStopName(desk.TownLocation)}");
		foreach (var mode in Enum.GetValues<PlayerDesk.TownMode>())
			if (mode != PlayerDesk.TownMode.Car || desk.HasCar) content.AddChild(TownTripButton(desk, stopId, mode, set));
	}

	private Button TownTripButton(PlayerDesk desk, string stopId, PlayerDesk.TownMode mode, ScoutingOpportunity set, Action before = null) {
			string caption = mode switch { PlayerDesk.TownMode.Bus => "BUS", PlayerDesk.TownMode.Car => "DRIVE", _ => "WALK" };
			var trip = desk.TownTravelQuote(stopId, mode);
			int arrival = desk.NowMinute + trip.Minutes;
			var go = Btn($"{caption} · {ClockDuration(trip.Minutes)} · ARRIVE {PlayerDesk.ClockText(arrival)}"
				+ (trip.Fare > 0 ? $" · ${trip.Fare:N2}" : ""));
			go.SetMeta("town_travel", stopId);
			string blocked = desk.TownTravelBlocked(stopId, mode);
			go.Disabled = blocked != null;
			go.TooltipText = blocked ?? (set == null ? ""
				: arrival >= set.EndMinute ? "This set will be over when you arrive."
				: arrival > set.StartMinute ? "You’ll arrive after the set starts."
				: $"For the start of the set, leave by {PlayerDesk.ClockText(Math.Max(0, set.StartMinute - trip.Minutes))}.");
			void Travel() => Act(() => {
				bool ok = desk.TravelInTown(stopId, mode, out string message);
				Say(message, ok);
				if (ok && stopId == OfficePin && afterTownReturn is { } finish) {
					afterTownReturn = null;
					finish();
				}
				return ok;
			});
			go.Pressed += () => {
				before?.Invoke();
				if (UIManager.Instance is { } ui)
					ui.RunWithDeskProgress(mode == PlayerDesk.TownMode.Walk ? "WALKING…" : "ON THE WAY…", desk.TownStopName(stopId), Travel);
				else Travel();
			};
			return go;
	}

	private void StreetScoutingLink(string caption, string view) {
		var button = Btn(caption);
		button.Pressed += () => {
			scoutingView = view;
			showScoutingItinerary = true;
			ShowStreetPage(StreetPage.Sets);
		};
		streetShortcuts.AddChild(button);
	}

	private void DrawRadioStation(PlayerDesk desk, PlayerDesk.PlayerStop station) {
		if (ChartManager.Instance?.GetRadioStation(station.StationId) is { } broadcast)
			Body($"{broadcast.band} · {broadcast.format} · {broadcast.wattage:N0} watts");
		Body(station.LastVisitWeek > 0 || station.Relationship > 0
			? $"Station relationship {station.Relationship:P0}." : "You haven't called on this station.");
		DrawPromisedListens(desk, station);
		var promo = desk.PromoSinglesOnHand().Where(single => !desk.IsMasterOut(single.RecordId)).ToList();
		OptionButton record = null;
		if (promo.Count > 0) {
			record = Option();
			foreach (var single in promo) record.AddItem($"“{single.Title}” — {single.PromoOnHand:N0} promo on hand");
			record.Select(Math.Max(0, promo.FindIndex(single => single.RecordId == selectedTownPromoSingleId)));
			record.ItemSelected += index => {
				selectedTownPromoSingleId = promo[(int)index].RecordId;
				RefreshKeepingScroll();
			};
			content.AddChild(record);
		}
		if (desk.StationTradeLead(station, selectedTownPromoSingleId) is { } trade) DrawTradeLead(trade);
		content.AddChild(StationSlip(station, promo, record));
	}

	private void DrawLedgerLead(PlayerDesk desk, PlayerDesk.PlayerStop stop, bool showLocation = false) {
		if (desk.GermainLedgerStopVerb(stop.StopId) is not { } clue) return;
		if (showLocation) Body(stop.DisplayName);
		var follow = Btn(clue);
		follow.TooltipText = "Follow up on Jack's black book at " + stop.DisplayName + ".";
		follow.Pressed += () => Act(() => {
			bool ok = desk.FollowGermainLedgerLead(stop.StopId, out string message);
			Say(message, ok);
			return ok;
		});
		content.AddChild(follow);
	}

	private void DrawDriveHome(PlayerDesk desk) {
		int hours = desk.TravelQuote(desk.CurrentCityId, desk.Label.homeCityId).Hours;
		var home = Btn($"{HomeVerb(desk)}  ({hours}h)");
		AddTravelTonightPreview(home, desk, hours);
		home.Pressed += () => Act(() => { bool ok = desk.DriveHome(out string message); Say(message, ok); return ok; });
		content.AddChild(home);
	}
}
