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
			var shops = desk.StopsInCity("detroit").Where(stop => stop.Kind == PlayerDesk.StopKind.Shop).ToList();
			Check(shops.Count(stop => !stop.Specialist) > shops.Count / 2 && shops.Any(stop => stop.Specialist),
				"The seeded city has broad-stock shops and a minority of specialists");
			Check(shops.Select(PlayerDesk.ShopWindow).Distinct().Count() > 1, "Storefront descriptions differ with shop size");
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
			await Press(panel, "ACT NOTEBOOK");
			Check(Shows(panel, "A&R NOTEBOOK") && !Nodes(panel).OfType<Button>().Any(b => b.IsVisibleInTree() && b.Text is "ROSTER" or "DISTRIBUTION" or "BOOKS"),
				"The notebook opens within the street overlay");
			await Press(panel, "‹ CITY MAP");
			await Press(panel, "RADIO");
			map = Nodes(panel).OfType<CityShopMap>().Single();
			Check(!map.GetChildren().OfType<Button>().Any(pin => pin.Name.ToString().StartsWith("ShopPin_")), "The radio filter hides shop pins");
			var station = desk.StopsInCity(desk.CurrentCityId).First(stop => stop.Kind == PlayerDesk.StopKind.Station);
			map.GetNode<Button>("TownPin_" + station.StopId).EmitSignal(Button.SignalName.Pressed);
			await Frame();
			Check(Shows(panel, station.DisplayName) && Nodes(panel).OfType<Button>().Any(b => b.IsVisibleInTree() && b.Text == "ASK WHAT'S ON THE SURVEY"),
				"A radio pin opens its existing station actions before a pressing");
			await Press(panel, "STUDIO & BAND ROOM");
			Nodes(panel).OfType<CityShopMap>().Single().GetNode<Button>("TownPin_studio").EmitSignal(Button.SignalName.Pressed);
			await Frame();
			Check(Shows(panel, "No session booked") && Nodes(panel).OfType<Button>().Single(b => b.IsVisibleInTree() && b.Text == "TAKE INTO STUDIO").Disabled,
				"Studio explains why it is locked before the label has an act");
			await Press(panel, "RECORD SHOPS");
			map = Nodes(panel).OfType<CityShopMap>().Single();
			var shop = shops.First(stop => stop.Specialist);
			map.GetNode<Button>("ShopPin_" + shop.StopId).EmitSignal(Button.SignalName.Pressed);
			await Frame();
			Check(Nodes(panel).OfType<Label>().Any(label => label.Text.Equals(shop.DisplayName, StringComparison.OrdinalIgnoreCase)),
				"Clicking the pin opens that shop’s counter");
			Check(!Shows(panel, PlayerDesk.ShopClerk(shop)), "The clerk’s read starts undiscovered");
			float cash = desk.Label.cashReserves;
			await Press(panel, "MEET THE CLERK");
			Check(PlayerDesk.KnowsRecordShop(shop) && Shows(panel, PlayerDesk.ShopClerk(shop)), "A visit reveals the clerk’s repertoire");
			Check(desk.Label.cashReserves < cash && !desk.VisitRecordShop(shop.StopId, out _), "The bus fare is charged and the introduction is one-time");
			Check(desk.CaptureState().StopState.Any(saved => saved.StopId == shop.StopId && saved.Relationship > 0f),
				"The introduction is captured by the existing stop save state");

			var act = ArtistManager.Instance.GetAllArtists().First(artist => artist.isActive && string.IsNullOrEmpty(artist.labelId));
			act.labelId = desk.Label.labelId;
			desk.Label.roster.Add(act);
			var master = desk.StageShelfMasterForChecks(act, "record_shop_check", "Counter Side", .80f, .80f);
			master.Record.primaryGenre = Genre.Jazz;
			var jazzShop = new PlayerDesk.PlayerStop { Kind = PlayerDesk.StopKind.Shop, Repertoire = PlayerDesk.ShopRepertoire.Jazz, Specialist = true, CityId = shop.CityId };
			var countryShop = new PlayerDesk.PlayerStop { Kind = PlayerDesk.StopKind.Shop, Repertoire = PlayerDesk.ShopRepertoire.Country, Specialist = true, CityId = shop.CityId };
			Check(desk.DebugAcceptChance(jazzShop, master.Record.recordId) > desk.DebugAcceptChance(countryShop, master.Record.recordId),
				"The same side has a better shot with a matching specialist");
			Check(desk.CutAcetate(master.Record.recordId, out message), message);
			await Frame();
			await Press(panel, "PLAY ‘Counter Side’");
			Check(desk.HasOpenCall(shop.StopId, master.Record.recordId) || shop.PassedRecordIds.Contains(master.Record.recordId),
				"The selected counter takes an order or records a pass through the existing ledger");
			await Press(panel, "STUDIO & BAND ROOM");
			Nodes(panel).OfType<CityShopMap>().Single().GetNode<Button>("TownPin_studio").EmitSignal(Button.SignalName.Pressed);
			await Frame();
			await Press(panel, "TAKE INTO STUDIO");
			if (desk.Roster.Count() > 1) await Press(panel, act.stageName);
			var studioWindow = Nodes(this).OfType<PlayerDeskPanel>().Single(window => window.Name == "StudioWindow");
			Check(studioWindow.Visible && !panel.Visible, "The studio pin opens the existing booking window");
			await Press(studioWindow, "‹ BACK TO CITY MAP");
			Check(panel.StreetOpen && Shows(panel, "No session booked"), "Closing the booking window returns to the selected studio pin");
			await CheckSellingWeek(desk, panel, act);
			await CheckWorkingDay(desk, panel, shop, station);
			GD.Print("RECORD_SHOP_CHECKS_PASS");
			GetTree().Quit();
		} catch (Exception e) {
			GD.PrintErr("RECORD_SHOP_CHECKS_FAIL: " + e);
			GetTree().Quit(1);
		}
	}

	private async Task CheckWorkingDay(PlayerDesk desk, PlayerDeskPanel panel, PlayerDesk.PlayerStop shop, PlayerDesk.PlayerStop station) {
		var clock = TimeManager.Instance;
		clock.RestoreClock(clock.CurrentDate, 9);
		int now = desk.NowMinute;
		panel.OpenCityMap(shop.StopId);
		await Frame();
		await Press(panel, "PENCIL IN A VISIT");
		await Press(panel, "WRITE IN THE BOOK");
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

		panel.OpenAppointmentBook(desk);
		await Frame();
		Check(Shows(panel, "PENCILLED") && Shows(panel, "DUE BY") && Shows(panel, contact.displayName),
			"The Book distinguishes a pencilled visit and a named DJ’s deadline");
		var open = Nodes(panel).OfType<Button>().Single(b => b.IsVisibleInTree() && b.HasMeta("book_destination")
			&& b.GetMeta("book_destination").AsString() == station.StopId);
		open.EmitSignal(Button.SignalName.Pressed);
		await Frame();
		Check(panel.StreetOpen && desk.NowMinute == now && Shows(panel, "is expecting"), "The Book opens a promised listen’s station for free");
		await Press(panel, "HAND OVER THE PROMISED ACETATE");
		Check(!desk.AppointmentBook().Any(e => e.Kind == BookEntryKind.DjListen), "Keeping the promised listen clears it from The Book");
		panel.OpenAppointmentBook(desk);
		await Frame();
		await Press(panel, "CROSS OFF");
		Check(desk.ErrandAt(shop.StopId) == null, "Crossing off a visit removes it from the route");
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
		Check(Shows(panel, "40 sellable · 5 promo"), "The record stack shows the delivered stock split");
		int before = desk.NowMinute;
		await Press(panel, counter.DisplayName.ToUpperInvariant());
		Check(panel.StreetOpen && desk.NowMinute == before, "A selling lead opens its counter without spending time");
		await Press(panel, "CONSIGN");
		Check(counter.OnHand.TryGetValue(id, out var lot) && lot.Remaining > 0, "The counter uses the real consignment ledger");

		desk.StockFor(id).Remaining = 0;
		lot.Placed = lot.Remaining = 6;
		lot.ReturnRequested = true;
		int usable = Mathf.FloorToInt(lot.Remaining * (1f - PlayerDesk.ReturnScuffLossFraction));
		counter.OpenBalance = 8f;
		var other = desk.StopsInCity(desk.CurrentCityId).First(s => s.Kind == PlayerDesk.StopKind.Shop && s != counter);
		other.OpenBalance = 5f;
		panel.OpenCityMap(counter.StopId);
		await Frame();
		Check(Shows(panel, "No sellable copies on hand") && Shows(panel, "return requested"), "Stockout leaves the account and return visible");
		float cash = desk.Label.cashReserves;
		float fare = desk.ErrandTransit.Fare;
		await Press(panel, "COLLECT ACCOUNT BALANCE");
		Check(Mathf.IsEqualApprox(desk.Label.cashReserves, cash + 8f - fare) && counter.OpenBalance == 0f && other.OpenBalance == 5f,
			"Stockout collection banks only that account’s balance, less fare");
		Check(!desk.CollectCounterBalance(counter.StopId, out _), "The same balance cannot be collected twice");
		await Press(panel, "PICK UP RETURN");
		Check(!lot.ReturnRequested && lot.Remaining == 0 && desk.StockFor(id).Remaining == usable,
			"Return pickup clears the shelf and puts usable copies back in stock");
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

	private async Task Press(Node root, string text) {
		var button = Nodes(root).OfType<Button>().Single(b => b.IsVisibleInTree() && b.Text.StartsWith(text, StringComparison.Ordinal));
		Check(!button.Disabled, "Enabled: " + text);
		button.EmitSignal(Button.SignalName.Pressed);
		await Frame();
	}
}
