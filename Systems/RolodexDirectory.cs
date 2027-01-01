using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>The identity function of a person in the book. Each is a tab of the Rolodex.</summary>
public enum RolodexRole { Deejay, Manager, Publisher, Plant, Distributor, Dealer, Booker, Engineer, Press }

/// <summary>One card in the book. Deejay cards carry the playable <see cref="RolodexEntry"/>; the rest are the
/// people behind things the player already deals with, read off real state.</summary>
public sealed class DirectoryCard {
	public RolodexRole Role;
	/// <summary>Stable id: seeds the face and the name, so the same person looks the same every time the book is opened.</summary>
	public string Key;
	public string Name, Title, Firm, Place;
	public List<(string Text, bool Warn)> Facts = new();
	public RolodexEntry Entry;
	public string GoToTab, GoToLabel;
	public string ShopId;
	public PortraitSitter Sitter;
}

/// <summary>
/// The Rolodex beyond the disc jockeys: the managers across the table, the publishers' song pluggers, the foreman at the
/// pressing plant, the distributor's man, the shop and jukebox accounts. None of this is new simulation. A manager is
/// the name already on an act; the plant, the distributor and the accounts are the plant orders, the distribution deal
/// and the stops the desk already runs. What is new is the person: a stable name and a face, derived from an FNV hash
/// of the thing they belong to, never from a random stream, so building the book cannot move a seeded run.
/// </summary>
public static partial class RolodexDirectory {
	private static readonly string[] PlantNames = { "Apex Record Pressing", "Monarch Plastics", "Allied Pressing Company", "Bell-Tone Processing", "Keystone Matrix & Pressing" };

	/// <summary>The plant this label presses at. One per label, stable, and the name printed on its press-order forms.</summary>
	public static string PlantFirm(AILabel label) =>
		PlantNames[Portraits.Hash("plant:" + (label?.labelId ?? "")) % (uint)PlantNames.Length];

	/// <param name="trade">Who tended to do the work: a key of "trades" in Data/Naming/people.mix.json.</param>
	/// <param name="place">A city id or market region.</param>
	internal static LabelMan.Naming.PersonName Person(string key, string trade, string place, bool female = false, string lean = null) =>
		People.Named($"{BandLife.WorldSeed}|{key}", trade, place, female, lean);

	/// <summary>The foreman at the plant this label presses at.</summary>
	public static string PlantForeman(AILabel label) =>
		Person("plant:" + (label?.labelId ?? ""), "plant", label?.homeCityId ?? DistanceModel.GetCityByName(label?.headquartersCity)?.cityId).Full;

	/// <summary>The town a publisher's plugger works in.</summary>
	private static string CityOf(PublishingScene scene) => DistanceModel.GetCityByName(SceneName(scene))?.cityId ?? "new_york";

	public static string TabName(RolodexRole role) => role switch {
		RolodexRole.Deejay => "DEEJAYS",
		RolodexRole.Manager => "MANAGERS",
		RolodexRole.Publisher => "PUBLISHERS",
		RolodexRole.Plant => "PLANT",
		RolodexRole.Distributor => "DISTRIBUTOR",
		RolodexRole.Booker => "BOOKERS",
		RolodexRole.Engineer => "ENGINEERS",
		RolodexRole.Press => "PRESS & TV",
		_ => "SHOPS & OPS",
	};

	public static string EmptyNote(RolodexRole role) => role switch {
		RolodexRole.Deejay => "Nobody in the business knows your name yet. Work the phones.",
		RolodexRole.Manager => "None of your acts, or anyone you have on the pad, is managed by anybody.",
		RolodexRole.Publisher => "You have not dealt with any publishers yet.",
		RolodexRole.Plant => "You have not ordered a pressing yet.",
		RolodexRole.Distributor => "You have no distribution deal. Nobody is carrying your records but you.",
		RolodexRole.Booker => "No venue bookers met yet. Visit a venue during its posted hours and introduce yourself.",
		RolodexRole.Engineer => "You have not worked a studio date yet. The engineers you record with are filed here.",
		RolodexRole.Press => "No press or television contacts yet.",
		_ => "No shop or jukebox operator has taken a record from you yet. Get out of the office and work a town.",
	};

	public static List<DirectoryCard> Cards(PlayerDesk desk, RolodexRole role) {
		if (desk == null) return new List<DirectoryCard>();
		switch (role) {
			case RolodexRole.Manager: return Managers(desk);
			case RolodexRole.Publisher: return Publishers(desk);
			case RolodexRole.Plant: return Plant(desk);
			case RolodexRole.Distributor: return Distributor(desk);
			case RolodexRole.Dealer: return Dealers(desk);
			case RolodexRole.Booker: return desk.IntroducedSceneBookers.Select(room => {
				var card = new DirectoryCard { Role = role, Key = room.ContactId, Name = room.ContactName, Title = "Venue booker",
					Firm = room.Name, Place = ScenePlaceRegistry.Get(room.PlaceId)?.Name, Sitter = Portraits.Businessman(room.ContactId, room.ContactName, ManagerIdentity.FemaleName(room.ContactName)),
					GoToTab = "A&R", GoToLabel = "VENUE & CALENDAR", };
				card.Facts.Add((SceneRoomCharacter.BookerRemit(room), false));
				card.Facts.Add(($"Available at the venue: {room.OpenHour:00}:00–{room.CloseHour:00}:00. Ask in person for listening tips and booking history.", false));
				return card;
			}).ToList();
			case RolodexRole.Engineer: return Engineers(desk);
			case RolodexRole.Press: return PressAndTelevision(desk);
			default: return new List<DirectoryCard>();
		}
	}

	/// <summary>Recording engineers the label has worked a date with, read off the remembered studio visits.</summary>
	private static List<DirectoryCard> Engineers(PlayerDesk desk) =>
		desk.StudioVisits.GroupBy(v => v.EngineerId).Select(group => {
			var visits = group.OrderByDescending(v => v.Date.year * 10000 + v.Date.month * 100 + v.Date.day).ToList();
			var last = visits[0];
			var card = new DirectoryCard { Role = RolodexRole.Engineer, Key = group.Key, Name = last.EngineerName,
				Title = group.Key.EndsWith("|relief", StringComparison.Ordinal) ? "Relief engineer" : group.Key.EndsWith("|second", StringComparison.Ordinal) ? "Second engineer" : "Chief engineer",
				// The room they're on the staff of, which is not always the room of the last date: a guest engineer is still theirs.
				Firm = StudioRoomCatalog.ById(StudioPeople.HomeRoomId(group.Key), out _)?.Name ?? last.RoomName, Place = DistanceModel.GetCityById(last.CityId)?.name, Sitter = Portraits.Businessman(group.Key, last.EngineerName, ManagerIdentity.FemaleName(last.EngineerName)),
				GoToTab = "ROSTER", GoToLabel = "TAKE AN ACT INTO THE STUDIO" };
			var acts = visits.Select(v => ArtistManager.Instance?.GetArtist(v.ArtistId)?.stageName ?? "an act no longer on file").Distinct().ToList();
			card.Facts.Add(($"{Plural.Of(visits.Count, "date")} together, last on {last.Date.ToHeadlineString()}: {string.Join(", ", acts)}.", false));
			card.Facts.Add(($"{visits.Sum(v => v.Passes)} passes; {Plural.Of(visits.Count(v => v.Printed), "date")} printed, {visits.Count(v => !v.Printed)} abandoned.", visits.Any(v => !v.Printed)));
			card.Facts.Add(("Ask for this engineer by name when booking the room, or bring them in to another room in town on a quiet day at their own: the same act gets a quicker setup and a closer read of the tape.", false));
			return card;
		}).ToList();

	public static int Count(PlayerDesk desk, RolodexRole role) =>
		role == RolodexRole.Deejay ? desk?.Rolodex.Count ?? 0 : Cards(desk, role).Count;

	// ---- managers ----------------------------------------------------------------------------------------

	private static List<DirectoryCard> Managers(PlayerDesk desk) {
		var seen = new HashSet<string>(StringComparer.Ordinal);
		var cards = new List<DirectoryCard>();
		IEnumerable<SimulatedArtist> acts = desk.Roster.Concat(desk.Notebook.Select(entry => entry.Artist).Where(a => a != null));
		foreach (SimulatedArtist act in acts) {
			if (act.manager == ManagerArchetype.None || string.IsNullOrEmpty(act.managerName)) continue;
			var who = ManagerIdentity.Today(act);
			string name = who?.Name ?? act.managerName;
			if (!seen.Add(name)) continue;
			(_, string helps, string costs) = ManagerProfile.Describe(act.manager);
			bool yours = desk.Roster.Any(a => a.artistId == act.artistId);
			string title = who?.Title ?? "their personal manager";
			var card = new DirectoryCard {
				Role = RolodexRole.Manager, Key = "mgr:" + name, Name = name, Title = char.ToUpperInvariant(title[0]) + title[1..],
				Firm = $"for {act.stageName}", Place = yours ? "your roster" : "on your A&R pad",
				Sitter = who != null ? Portraits.Manager(act, who) : Portraits.Businessman("mgr:" + name, name),
				GoToTab = yours ? "ROSTER" : null, GoToLabel = "OPEN THE ROSTER"
			};
			card.Facts.Add(("What they do for you: " + helps, false));
			card.Facts.Add(("What they cost you: " + costs, false));
			card.Facts.Add(("The manager follows the act. When the contract comes up, the same man is across the table.", false));
			cards.Add(card);
		}
		return cards;
	}

	// ---- publishers --------------------------------------------------------------------------------------

	private static string SceneName(PublishingScene scene) => scene switch {
		PublishingScene.NewYorkPopFactory => "New York",
		PublishingScene.Nashville => "Nashville",
		PublishingScene.LosAngelesPop => "Los Angeles",
		PublishingScene.LegacyTinPanAlley => "New York, Tin Pan Alley",
		PublishingScene.DetroitInHouse => "Detroit",
		_ => "",
	};

	private static string Level(float value, string low, string mid, string high) => value < 0.42f ? low : value < 0.62f ? mid : high;

	private static List<DirectoryCard> Publishers(PlayerDesk desk) {
		var cards = new List<DirectoryCard>();
		HashSet<string> known = desk.KnownPublisherIds();
		if (known.Count == 0) return cards;
		foreach (MusicPublisher house in CompositionCatalogService.Publishers) {
			if (!known.Contains(house.publisherId)) continue;
			bool female = Portraits.Hash("plug:" + house.publisherId) % 3u == 0u;
			string plugger = Person("plug:" + house.publisherId, "publishing", CityOf(house.scene), female).Full;
			var card = new DirectoryCard {
				Role = RolodexRole.Publisher, Key = "pub:" + house.publisherId, Name = plugger, Title = "Professional manager",
				Firm = house.publisherName, Place = SceneName(house.scene),
				Sitter = Portraits.Businessman("plug:" + house.publisherId, plugger, female),
				GoToTab = "ROSTER", GoToLabel = "OPEN THE ROSTER (TEACH A COVER)"
			};
			string focus = house.focusGenres.Length == 0 ? "no one style" : string.Join(", ", house.focusGenres.Take(3).Select(g => GenreNameFormatter.Format(g)));
			card.Facts.Add(($"Plugs songs in: {focus}.", false));
			card.Facts.Add((Level(house.catalogQuality, "A thin catalogue.", "A catalogue with some good copyrights in it.", "A catalogue other houses envy."), false));
			card.Facts.Add((Level(house.commercialAggression, "Does not push a song hard.", "Works the songs already on the books.", "Will leave a demo on every desk in town."), false));
			card.Facts.Add((Level(house.artistFriendly, $"Writers say {(female ? "she" : "he")} keeps most of the money.", "Fair enough to a writer.", $"Writers like working for {(female ? "her" : "him")}."), false));
			card.Facts.Add((Level(house.buyoutWillingness, "Will not sell a copyright.", "Will talk about a buyout, at a price.", "Will sell a copyright outright if the cheque is right."), false));
			cards.Add(card);
		}
		return cards;
	}

	// ---- the pressing plant ------------------------------------------------------------------------------

	private static List<DirectoryCard> Plant(PlayerDesk desk) {
		AILabel label = desk.Label;
		if (label == null || !desk.HasDealtWithPlant) return new List<DirectoryCard>();
		string key = "plant:" + label.labelId;
		var card = new DirectoryCard {
			Role = RolodexRole.Plant, Key = key, Name = PlantForeman(label), Title = "Plant foreman",
			Firm = PlantFirm(label), Place = string.IsNullOrEmpty(label.headquartersCity) ? "your town" : label.headquartersCity,
			Sitter = Portraits.Foreman(key, PlantForeman(label)), GoToTab = "CATALOG", GoToLabel = "OPEN THE CATALOG"
		};
		var orders = desk.PendingPressings().ToList();
		if (orders.Count == 0) card.Facts.Add(("Nothing of yours is on the presses right now.", false));
		foreach (var order in orders.Take(4))
			card.Facts.Add(($"On the presses: {order.Quantity:N0} of \"{order.Title}\", {(order.Arrives <= (TimeManager.Instance?.CurrentDate ?? GameDate.StartDate) ? "was due" : "due")} {order.Arrives.ToHeadlineString()}.", false));
		if (orders.Count > 4) card.Facts.Add(($"…and {orders.Count - 4} more runs behind those.", false));
		var credit = desk.PlantCreditOwed;
		if (credit != null)
			card.Facts.Add(($"The plant fronted you a run and wants ${credit.Value.Amount:N0} back in {credit.Value.WeeksAway} week{(credit.Value.WeeksAway == 1 ? "" : "s")}. Payment is due whatever the record does.", true));
		card.Facts.Add(("Plating, then the press queue, then the mail: allow weeks, not days.", false));
		return new List<DirectoryCard> { card };
	}

	// ---- the distributor ---------------------------------------------------------------------------------

	private static List<DirectoryCard> Distributor(PlayerDesk desk) {
		DistributionDeal deal = desk.Label?.activeDeal;
		if (deal == null) return new List<DirectoryCard>();
		AILabel firm = ChartManager.Instance?.GetLabelById(deal.distributorId);
		string key = "dist:" + deal.distributorId, manager = Person(key, "office", firm?.homeRegion).Full;
		var card = new DirectoryCard {
			Role = RolodexRole.Distributor, Key = key, Name = manager, Title = "Branch manager",
			Firm = firm?.labelName ?? "Your distributor", Place = firm == null ? "" : (ChartManager.Instance?.GetRegionById(firm.homeRegion)?.regionName ?? ""),
			Sitter = Portraits.Businessman(key, manager), GoToTab = "DISTRIBUTION", GoToLabel = "OPEN DISTRIBUTION"
		};
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		int left = Math.Max(0, deal.signedWeek + deal.termWeeks - week);
		card.Facts.Add(($"Carries your records into {deal.grantedRegions?.Length ?? 0} market{((deal.grantedRegions?.Length ?? 0) == 1 ? "" : "s")}, at {deal.marginSkim * 100f:0}% off the top.", false));
		card.Facts.Add(($"The agreement has about {left} week{(left == 1 ? "" : "s")} to run.", left <= 8));
		if (deal.unrecoupedAdvance > 0f) card.Facts.Add(($"You still owe the distributor ${deal.unrecoupedAdvance:N0} of the advance.", true));
		if (deal.ownsMasters) card.Facts.Add(("The distributor holds the masters on what it carries.", true));
		return new List<DirectoryCard> { card };
	}

	// ---- shops, operators, one-stops ---------------------------------------------------------------------

	internal static bool DealerIsFemale(PlayerDesk.PlayerStop stop) =>
		stop.Kind == PlayerDesk.StopKind.Shop && Portraits.Hash("stop:" + stop.StopId) % 4u == 0u;

	/// <summary>Whoever runs the stop. A shop's owner is usually from the people whose records it sells.</summary>
	internal static LabelMan.Naming.PersonName Dealer(PlayerDesk.PlayerStop stop) {
		string lean = stop.Kind != PlayerDesk.StopKind.Shop ? null : stop.Repertoire switch {
			PlayerDesk.ShopRepertoire.RhythmAndBlues or PlayerDesk.ShopRepertoire.Gospel or PlayerDesk.ShopRepertoire.Jazz => "black",
			PlayerDesk.ShopRepertoire.Country => "southern",
			PlayerDesk.ShopRepertoire.Latin => stop.CityId is "new_york" or "miami" or "philadelphia" or "chicago" ? "islander" : "mexican",
			_ => null };
		return Person("stop:" + stop.StopId, stop.Kind switch { PlayerDesk.StopKind.Shop => "shop", PlayerDesk.StopKind.Op => "jukebox", _ => "office" }, stop.CityId, DealerIsFemale(stop), lean);
	}
	internal static string DealerName(PlayerDesk.PlayerStop stop) => Dealer(stop).Full;

	private static List<DirectoryCard> Dealers(PlayerDesk desk) {
		var cards = new List<DirectoryCard>();
		foreach (PlayerDesk.PlayerStop stop in desk.KnownAccounts().OrderByDescending(s => s.Relationship).ThenBy(s => s.DisplayName, StringComparer.Ordinal)) {
			string key = "stop:" + stop.StopId;
			bool female = DealerIsFemale(stop);
			string title = stop.Kind switch {
				PlayerDesk.StopKind.Op => "Jukebox operator",
				PlayerDesk.StopKind.OneStop => "One-stop buyer",
				_ => "Record buyer",
			};
			string city = DistanceModel.GetCityById(stop.CityId)?.name ?? "";
			var card = new DirectoryCard {
				Role = RolodexRole.Dealer, Key = key, Name = DealerName(stop),
				Title = title, Firm = stop.DisplayName, Place = city,
				Sitter = Portraits.Dealer(stop), GoToTab = "DISTRIBUTION", GoToLabel = "OPEN DISTRIBUTION"
			};
			card.Facts.Add((stop.Relationship >= 0.6f ? "A friend of the house." : stop.Relationship >= 0.35f ? "Knows you and takes your calls." : stop.Relationship >= 0.12f ? "Has seen you around." : "Still sizing you up.", false));
			int onHand = PlayerDesk.ReportedCounterStock(stop).Sum(pair => pair.Value.Remaining);
			if (stop.Kind == PlayerDesk.StopKind.Shop) {
				card.ShopId = stop.StopId;
				card.Facts.Add((stop.StockReport == null ? "No stock report yet."
					: $"Last report showed {onHand:N0} of your records on the shelf.", false));
				foreach (var (recordId, lot) in PlayerDesk.ReportedCounterStock(stop).Where(pair => pair.Value.Remaining > 0))
					card.Facts.Add(($"“{desk.TitleForRecord(recordId)}” · {lot.Remaining:N0}", false));
			} else {
				card.Facts.Add((onHand > 0 ? $"Has {onHand:N0} of your records on hand." : "Has nothing of yours on the counter.", onHand == 0));
				card.Facts.Add((stop.LastVisitWeek > 0 ? "You have visited this account." : "You have yet to visit. The buyer came to you.", false));
			}
			cards.Add(card);
		}
		return cards;
	}
}
