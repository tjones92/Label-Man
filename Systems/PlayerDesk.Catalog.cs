using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public enum OfficeFixture { Typewriter, SteelFiles, AirConditioner, Racks, Wagon, PaintedSign, Piano, Recorder, Counter }

/// <summary>The label's file on one composition: a side of one of its records. Master and song are separate interests;
/// owning the tape gives no share of the song.</summary>
public sealed record OfficeSongFile {
	public string SongId { get; set; }
	public string Title { get; set; }
	public string RecordId { get; set; }
	public bool BSide { get; set; }
	/// <summary>The label publishes it, so the copyright packet and performance registration are its job.</summary>
	public bool Controlled { get; set; }
	public int Opened { get; set; }
	public int Prepared { get; set; }
	public int Filed { get; set; }
}

public sealed record OfficeRoomBuild {
	public int ReadyDay { get; set; }
	public bool Equipped { get; set; }
	public bool Broken { get; set; }
	public int RepairDay { get; set; }
	public bool LetOut { get; set; }
	/// <summary>Evenings let last week.</summary>
	public int Bookings { get; set; }
}

public sealed record OfficeRoyaltyStatement(string RecordId, int Day, int Units, float Accrued, float Unrecouped, float MechanicalA, float MechanicalB, int Pressed);

public sealed record OfficeCatalogBook {
	/// <summary>The first day the files were kept. Records already out then are treated as registered.</summary>
	public int Since { get; set; }
	public List<OfficeSongFile> Files { get; set; } = new();
	public List<OfficeRoyaltyStatement> Statements { get; set; } = new();
	/// <summary>Royalties and mechanicals earned by others and not yet paid.</summary>
	public List<OfficeRoyaltyDue> Owed { get; set; } = new();
	/// <summary>Royalties booked since the last weekly write-up, for its banked figure.</summary>
	public float KeptThisWeek { get; set; }
	public List<OfficeFixture> Fixtures { get; set; } = new();
	public int CounterHours { get; set; }
	public int CounterSold { get; set; }
	public float CounterTaken { get; set; }
	public float CounterWages { get; set; }
	public int LastReactionDay { get; set; }
	public OfficeRoomBuild Room { get; set; }
	public List<string> PitchReels { get; set; } = new();
	/// <summary>Masters that have had their second mix.</summary>
	public List<string> Mixed { get; set; } = new();
	/// <summary>Sides a producer holds points on. The terms outlast the employment.</summary>
	public List<OfficeSidePoints> Points { get; set; } = new();
}

/// <summary>Catalog and premises (staffing directive step E): the converted house and the suite, fixtures, the front
/// counter, a room of the label's own with its engineer, the song files and the royalty statements.</summary>
public partial class PlayerDesk {
	public const float CopyrightFee = 4f, CounterRetailPrice = .89f, RoomBuildQuote = 2500f, RoomEquipmentQuote = 1200f, RoomUpkeep = 40f;
	public const int RoomBuildDays = 42, SavedSetupDates = 3;
	private const float CounterDailyBase = 2f, FixtureResale = .3f;
	private const int PacketMinutes = 30, StatementMinutes = 20;

	public OfficeCatalogBook Catalog => Office.Catalog;

	// ---- Premises ---------------------------------------------------------------------------------------------------

	/// <summary>0 the room over the shop, 1 the storefront, 2 the converted house, 3 the commercial suite.</summary>
	public int OfficePremisesLevel => Office.Building >= 2 ? Office.Building : Office.Storefront ? 1 : 0;
	public static string PremisesName(int level) => level switch { 0 => "Room over a shop", 1 => "Storefront and back room", 2 => "Converted house", _ => "Commercial suite" };
	public float PremisesRent(int level) => level switch { 0 => RoomRent, 1 => StorefrontRent, 2 => RoomRent + 200f, _ => RoomRent + 450f };
	public float PremisesMoveQuote(int level) => PremisesRent(level) + OfficeMoveCost;
	public static int PremisesStorage(int level) => level switch { 0 => 2000, 1 => 6000, 2 => 20000, _ => 30000 };
	public static int PremisesFixtureSlots(int level) => level switch { 0 => 0, 1 => 3, 2 => 5, _ => 7 };

	public bool SignPremisesLease(int level, out string message) {
		if (level == 1) return SignStorefrontLease(out message);
		if (!RequireOfficeStaffAction(out message)) return false;
		if (level is < 2 or > 3 || level <= OfficePremisesLevel || Office.MoveDay.HasValue) { message = "That lease isn't open to you."; return false; }
		float quote = PremisesMoveQuote(level);
		if (Label.cashReserves < quote) { message = $"Set aside ${quote:F2} for the move and refundable deposit."; return false; }
		Office.MoveTo = level;
		Office.MoveDay = EarliestOfficeMove;
		message = $"Move to the {PremisesName(level).ToLowerInvariant()} booked for {OfficeAppointmentText(Office.MoveDay.Value)}.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	// ---- Fixtures ---------------------------------------------------------------------------------------------------

	public static (string Name, float Price, float Monthly, string Effect) FixtureTerms(OfficeFixture fixture) => fixture switch {
		OfficeFixture.Typewriter => ("Electric typewriter and spirit duplicator", 225, 5, "Mailings you sign over to the office help, and song packets, take a fifth less time."),
		OfficeFixture.SteelFiles => ("Steel files and adding machine", 140, 0, "Statements and claims take 15% less time."),
		OfficeFixture.AirConditioner => ("Window air conditioner and coffee station", 180, 10, "Summer overtime leaves one strain mark fewer."),
		OfficeFixture.Racks => ("Racks and packing bench", 95, 0, "Half again the storage, and packing a fifth faster."),
		OfficeFixture.Wagon => ("Used station wagon", 450, 25, "The road man stops borrowing your car. Takes no floor space."),
		OfficeFixture.PaintedSign => ("Painted glass and projecting sign", 85, 0, "A third more people at the door, good and bad alike."),
		OfficeFixture.Piano => ("Upright piano and chairs", 125, 0, "Try a voice against two songs without booking a room."),
		OfficeFixture.Recorder => ("Portable recorder and microphone", 210, 5, "Make a pitch reel of a song you haven't cut. Not a master."),
		_ => ("Front record counter", 175, 15, "Sell your own records across a staffed counter and try pressings on listeners.")
	};

	public bool OwnsFixture(OfficeFixture fixture) => secretary?.Account?.Catalog?.Fixtures.Contains(fixture) == true;
	public bool OfficeWagon => OwnsFixture(OfficeFixture.Wagon);
	public int FixtureSlotsUsed => Catalog.Fixtures.Count(f => f != OfficeFixture.Wagon);
	private float CatalogMonthly => Catalog.Fixtures.Sum(f => FixtureTerms(f).Monthly) + (OwnedRoomWorking ? RoomUpkeep : 0f);

	public string FixtureBlock(OfficeFixture fixture) =>
		OwnsFixture(fixture) ? "Already installed."
		: fixture == OfficeFixture.Counter && OfficePremisesLevel is not (1 or 2) ? "A counter needs a storefront or a house."
		: fixture != OfficeFixture.Wagon && FixtureSlotsUsed >= PremisesFixtureSlots(OfficePremisesLevel)
			? PremisesFixtureSlots(OfficePremisesLevel) == 0 ? "There's no room for fixtures upstairs." : "Every fixture space is taken."
		: Label.cashReserves < FixtureTerms(fixture).Price ? $"Costs ${FixtureTerms(fixture).Price:F0}." : null;

	public bool BuyFixture(OfficeFixture fixture, out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		if (FixtureBlock(fixture) is { } block) { message = block; return false; }
		var terms = FixtureTerms(fixture);
		OfficeExpense(terms.Price);
		Catalog.Fixtures.Add(fixture);
		Label.PlayerOfficeOverheadDelta = OfficeRecurringDelta;
		message = $"Installed: {terms.Name.ToLowerInvariant()}, ${terms.Price:F0}" + (terms.Monthly > 0 ? $" and ${terms.Monthly:F0} a month." : ".");
		AddOfficePaper("Equipment invoice", message);
		Changed?.Invoke();
		return true;
	}

	public bool SellFixture(OfficeFixture fixture, out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		if (!OwnsFixture(fixture)) { message = "That isn't yours to sell."; return false; }
		if (fixture == OfficeFixture.Wagon && Field.Route is { OutTown: not null }) { message = "The wagon is out on the route."; return false; }
		float price = Money(FixtureTerms(fixture).Price * FixtureResale);
		Catalog.Fixtures.Remove(fixture);
		if (fixture == OfficeFixture.Counter) Catalog.CounterHours = 0;
		Label.cashReserves += price;
		Label.monthlyExpenses -= price;
		Label.PlayerOfficeOverheadDelta = OfficeRecurringDelta;
		message = $"Sold the {FixtureTerms(fixture).Name.ToLowerInvariant()} for ${price:F2}.";
		AddOfficePaper("Equipment sale", message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>Two songs tried on one voice at the office piano: which one sat better, as far as your ear can tell.</summary>
	public bool AuditionAtPiano(string artistId, MaterialChoice first, MaterialChoice second, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		if (!OwnsFixture(OfficeFixture.Piano)) { message = "There's no piano in the office."; return false; }
		var artist = ArtistManager.Instance?.GetArtist(artistId);
		if (artist == null || artist.labelId != Label.labelId || first == null || second == null) { message = "Bring in one of your acts and two songs."; return false; }
		if (!DeskSpendMinutes(30)) { message = "Running both songs takes half an hour."; return false; }
		float Heard(MaterialChoice c) {
			string id = c.SongId ?? c.WrittenSong?.SongId;
			var song = string.IsNullOrEmpty(id) ? null : CompositionCatalogService.GetSong(id);
			float fit = song != null ? song.commercialHook * CoverFit(artist, FamilyOf(artist), song) : c.WrittenSong?.Hook ?? c.Hook;
			float noise = (float)(OfficeUnit($"{BandLife.WorldSeed}|piano|{artistId}|{id ?? c.Title}") - .5) * (1f - InstinctAbility(ExecutiveVoice.Ear)) * .4f;
			return fit + noise;
		}
		float a = Heard(first), b = Heard(second);
		message = Math.Abs(a - b) < .05f ? $"“{first.Title}” and “{second.Title}” come off about even for {artist.stageName}."
			: $"{artist.stageName} sounded more at home on “{(a > b ? first : second).Title}” than “{(a > b ? second : first).Title}”.";
		AddOfficePaper("Piano run-through", message);
		Changed?.Invoke();
		return true;
	}

	public bool HasPitchReel(string songId) => secretary?.Account?.Catalog?.PitchReels.Contains(songId) == true;

	/// <summary>A rough reel to plug a controlled song that has never been cut. It can't be released.</summary>
	public bool MakePitchReel(string songId, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		if (!OwnsFixture(OfficeFixture.Recorder)) { message = "You'd need a recorder."; return false; }
		var song = string.IsNullOrEmpty(songId) ? null : CompositionCatalogService.GetSong(songId);
		if (song == null || !LabelControls(song) || HasPitchReel(songId)) { message = "Pick a song you publish that has no reel."; return false; }
		if (!DeskSpendMinutes(60)) { message = "Getting a usable take takes an hour."; return false; }
		Catalog.PitchReels.Add(songId);
		message = $"Made a pitch reel of “{song.title}”.";
		Changed?.Invoke();
		return true;
	}

	// ---- The front counter ------------------------------------------------------------------------------------------

	public float CounterDayWage(int hours) => Money(Math.Max(MathF.Round(6f * OfficeWageIndex(Label?.homeCityId)) / 4f, OfficeMinimumWageAt(SceneDay)) * hours);
	private PlayerStop CounterStop => new() { StopId = "office-counter", DisplayName = "your counter", CityId = Label.homeCityId, Kind = StopKind.Shop, CrowdSize = .1f };

	/// <summary>Six, seven or eight staffed hours a day, Monday to Saturday; zero closes the counter.</summary>
	public bool SetCounterHours(int hours, out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		if (!OwnsFixture(OfficeFixture.Counter)) { message = "There's no counter."; return false; }
		if (hours != 0 && hours is < 6 or > 8) { message = "A counter shift runs six to eight hours."; return false; }
		AdvanceOfficeWork(OfficeNow);
		Catalog.CounterHours = hours;
		message = hours == 0 ? "The counter is closed." : $"Counter staffed {hours} hours a day, Monday to Saturday, ${CounterDayWage(hours):F2} a day.";
		Changed?.Invoke();
		return true;
	}

	public bool CounterOpenOn(int day) => Catalog.CounterHours > 0 && OwnsFixture(OfficeFixture.Counter) &&
		ShopDay(day);

	/// <summary>A day's trade across the counter, from office stock, at retail. Nothing on the shelf, nothing sold.</summary>
	private void RunCounterDay(int day) {
		if (!CounterOpenOn(day) || !OfficeOpenAt(day * MinutesPerDay + 17 * 60)) return;
		float wage = CounterDayWage(Catalog.CounterHours);
		if (Label.cashReserves < wage) { Catalog.CounterHours = 0; Note("The counter is closed: no money for the clerk."); return; }
		OfficeExpense(wage);
		Catalog.CounterWages += wage;
		var counter = CounterStop;
		var today = LocalSceneRoomService.Date(day);
		foreach (var rec in ReleasedRecords.Where(r => r.baseRecord != null).OrderBy(r => r.baseRecord.recordId, StringComparer.Ordinal).ToList()) {
			string id = rec.baseRecord.recordId;
			var stock = StockFor(id);
			if (stock == null || stock.Remaining <= 0) continue;
			float appeal = TrunkAppeal(rec, Label.homeCityId, 0f);
			float share = CounterBuyersLeft(counter, id, appeal, today, out float left);
			float expected = CounterDailyBase * Catalog.CounterHours / 8f * appeal * share;
			int units = Math.Min(Math.Min(stock.Remaining, Mathf.FloorToInt(left)),
				(int)expected + (OfficeUnit($"{BandLife.WorldSeed}|counter|{Label.labelId}|{id}|{day}") < expected - (int)expected ? 1 : 0));
			if (units <= 0) continue;
			stock.Remaining -= units;
			NoteTableSale(counter, id, units, today);
			BookSale(rec, units, counter, true, 1f, CounterRetailPrice);
			Catalog.CounterSold += units;
			Catalog.CounterTaken += units * CounterRetailPrice;
		}
	}

	/// <summary>Play two pressings for the afternoon's customers and count which they ask to hear again. A test pressing
	/// or a released side; nothing is sold by it.</summary>
	public bool AuditionAtCounter(string firstId, string secondId, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		if (!CounterOpenOn(SceneDay)) { message = "The counter isn't staffed today."; return false; }
		if (Catalog.LastReactionDay == SceneDay) { message = "They've heard enough for one day."; return false; }
		(string Title, float Hook)? Side(string id) {
			if (id != null && id.EndsWith(":B", StringComparison.Ordinal)) {
				var rb = FindPlayerRecord(id[..^2]);
				return rb?.bSideTitle == null ? null : (rb.bSideTitle, rb.bSideHookStrength);
			}
			var r = FindPlayerRecord(id);
			return r == null ? null : (r.title, r.hookStrength);
		}
		if (Side(firstId) is not { } a || Side(secondId) is not { } b || firstId == secondId) { message = "Pick two different sides."; return false; }
		if (!DeskSpendMinutes(60)) { message = "Playing both sides round takes an hour."; return false; }
		int listeners = 6 + Catalog.CounterHours;
		int forA = 0;
		float lean = Math.Clamp(.5f + (a.Hook - b.Hook) * 1.6f, .1f, .9f);
		for (int i = 0; i < listeners; i++)
			if (OfficeUnit($"{BandLife.WorldSeed}|listener|{firstId}|{secondId}|{SceneDay}|{i}") < lean) forA++;
		Catalog.LastReactionDay = SceneDay;
		message = $"Of {listeners} at the counter, {forA} asked to hear “{a.Title}” again and {listeners - forA} asked for “{b.Title}”.";
		AddOfficePaper("Counter audition", message);
		Changed?.Invoke();
		return true;
	}

	private Record FindPlayerRecord(string recordId) => recordId == null ? null :
		ReleasedRecords.FirstOrDefault(r => r.baseRecord?.recordId == recordId)?.baseRecord ?? masters.FirstOrDefault(m => m.Record?.recordId == recordId)?.Record;

	/// <summary>Sides that can be tried on listeners: released records and finished masters, with their B-sides.</summary>
	public IEnumerable<(string Id, string Title)> AuditionSides() {
		foreach (var r in masters.Select(m => m.Record).Concat(ReleasedRecords.Select(r => r.baseRecord)).Where(r => r != null)
			.GroupBy(r => r.recordId).Select(g => g.First()).OrderBy(r => r.recordId, StringComparer.Ordinal)) {
			yield return (r.recordId, r.title);
			if (!string.IsNullOrEmpty(r.bSideTitle)) yield return (r.recordId + ":B", r.bSideTitle);
		}
	}

	// ---- A room of your own -----------------------------------------------------------------------------------------

	public bool OwnedRoomWorking => secretary?.Account?.Catalog?.Room is { Equipped: true } room && room.ReadyDay <= SceneDay;
	public string OwnedRoomId => Label == null ? null : StudioRoomCatalog.OwnedId(Label.homeCityId);

	public bool SignRoomBuild(out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		if (OfficePremisesLevel < 2) { message = "A room of your own needs the house or the suite."; return false; }
		if (Catalog.Room != null) { message = "The room is already contracted."; return false; }
		if (Label.cashReserves < RoomBuildQuote) { message = $"The builder wants ${RoomBuildQuote:N0}."; return false; }
		OfficeExpense(RoomBuildQuote);
		Catalog.Room = new() { ReadyDay = SceneDay + RoomBuildDays };
		message = $"Signed the builder: ${RoomBuildQuote:N0}, finished {LocalSceneRoomService.Date(Catalog.Room.ReadyDay).ToHeadlineString()}. " +
			$"Recording equipment is ordered separately; upkeep ${RoomUpkeep:F0} a month once it works.";
		AddOfficePaper("Construction contract", message);
		Note(message);
		Changed?.Invoke();
		return true;
	}

	public bool BuyRoomEquipment(out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		if (Catalog.Room is not { Equipped: false } room) { message = "There's no room waiting for equipment."; return false; }
		if (Label.cashReserves < RoomEquipmentQuote) { message = $"Machine, board and microphones come to ${RoomEquipmentQuote:N0}."; return false; }
		OfficeExpense(RoomEquipmentQuote);
		room.Equipped = true;
		Label.PlayerOfficeOverheadDelta = OfficeRecurringDelta;
		message = $"Bought the machine, board and microphones for ${RoomEquipmentQuote:N0}.";
		AddOfficePaper("Studio equipment", message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>The label's own room with its own engineer: no hourly hire. Tape, players, wages and upkeep still cost.</summary>
	private StudioRoomSnapshot OwnedStudioRoom(string artistId) {
		var room = StudioRoomCatalog.ById(OwnedRoomId, out _);
		var engineer = OfficeCrew(OfficeRole.Engineer);
		(room.Intimacy, room.Liveliness, room.Control) = StudioPeople.Acoustics(StudioTier.Mid);
		room.Name = Label.labelName + " studio";
		room.Tracks = 1;
		room.CapabilityVersion = 4;
		if (engineer != null) {
			room.EngineerId = OwnedRoomId + "|own";
			room.EngineerName = engineer.Name;
			room.EngineerHouse = true;
			room.EngineerEar = .45f + engineer.Skills[1] * .004f;
			room.EngineerHands = .3f + engineer.Skills[0] * .005f;
			room.Craft = .35f + engineer.Skills[2] * .004f;
		}
		var last = StudioPeople.LastWith(studioVisits, room.EngineerId, artistId);
		room.FamiliarDates = studioVisits.Count(v => v.EngineerId == room.EngineerId && v.ArtistId == artistId && v.RoomId == room.Id);
		room.SetupMinutes = StudioPeople.SetupMinutes(room, last != null);
		// The same engineer, room and act three times over: the setup is written down.
		if (room.FamiliarDates >= SavedSetupDates) room.SetupMinutes = (int)Math.Ceiling(room.SetupMinutes * .85);
		return room;
	}

	/// <summary>The same date in a hired room and in your own, itemized. The wage and upkeep are paid whether or not
	/// anybody records; they're shown so the comparison is honest.</summary>
	public IEnumerable<(string Room, float Hire, float Wage, float Upkeep)> SessionBills(string artistId, int hours) {
		var commercial = StudioRoom(StudioRoomCatalog.LocalId(Label.homeCityId, StudioRoomCatalog.Available(Label.homeCityId, Label.homeRegion)[^1]), artistId);
		if (commercial != null) yield return (commercial.Name, StudioBookingRoomCost(commercial, hours, 1, false), 0f, 0f);
		if (!OwnedRoomWorking || OwnedRoomDown || OfficeCrew(OfficeRole.Engineer) is not { } engineer) yield break;
		yield return (Label.labelName + " studio", 0f, engineer.Guarantee, RoomUpkeep);
	}

	// ---- Song files and royalties -----------------------------------------------------------------------------------

	public bool RightsHeld(string songId) => secretary?.Account?.Catalog?.Files.Any(f => f.SongId == songId && f.Controlled && f.Filed == 0) == true;

	private void OpenSongFiles() {
		bool first = Catalog.Since == 0;
		if (first) Catalog.Since = SceneDay;
		foreach (var rec in ReleasedRecords) {
			var r = rec.baseRecord;
			if (r == null) continue;
			Open(r.songId, r.title, r.recordId, false, r.publishingControl, r.publishingControllerLabelId);
			Open(r.bSideSongId, r.bSideTitle, r.recordId, true, r.bSidePublishingControl, r.bSidePublishingControllerLabelId);
		}
		void Open(string songId, string title, string recordId, bool bSide, PublishingControlType control, string controller) {
			if (string.IsNullOrEmpty(songId) || Catalog.Files.Any(f => f.SongId == songId)) return;
			bool ours = PublishesSong(control, controller, true);
			Catalog.Files.Add(new() { SongId = songId, Title = title, RecordId = recordId, BSide = bSide, Controlled = ours, Opened = SceneDay,
				Filed = first ? SceneDay : 0, Prepared = first ? SceneDay : 0 });
			if (ours && !first) Note($"Opened a file on “{title}”. Register it under STAFF; its performance royalties are held until you do.");
		}
	}

	public int SongPacketMinutes => FileMinutes(PacketMinutes, OfficeFixture.Typewriter);
	private int FileMinutes(int standard, OfficeFixture help) => OwnsFixture(help) ? (int)Math.Ceiling(standard * (help == OfficeFixture.SteelFiles ? .85 : .8)) : standard;

	/// <summary>The packet for one work: the application, a lead sheet, the claimant and the fee, ready for signature.</summary>
	public bool PrepareSongPacket(string songId, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		var file = Catalog.Files.FirstOrDefault(f => f.SongId == songId && f.Controlled && f.Prepared == 0);
		if (file == null) { message = "There's no packet to make up for that song."; return false; }
		if (!DeskSpendMinutes(SongPacketMinutes)) { message = $"A packet takes {SongPacketMinutes} minutes."; return false; }
		file.Prepared = SceneDay;
		message = $"Packet for “{file.Title}” is ready to sign.";
		Changed?.Invoke();
		return true;
	}

	public bool FileSongPacket(string songId, out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		var file = Catalog.Files.FirstOrDefault(f => f.SongId == songId && f.Controlled && f.Filed == 0);
		if (file == null || file.Prepared == 0) { message = "Make up the packet first."; return false; }
		float cost = CopyrightFee + StampToday;
		if (Label.cashReserves < cost) { message = $"The fee and postage come to ${cost:F2}."; return false; }
		if (!DeskSpendMinutes(5)) { message = "There isn't time to sign it today."; return false; }
		message = MailSongPacket(file);
		Changed?.Invoke();
		return true;
	}

	private string MailSongPacket(OfficeSongFile file) {
		float cost = CopyrightFee + StampToday;
		OfficeExpense(cost);
		file.Filed = SceneDay;
		string said = $"Filed “{file.Title}”: copyright application and performance registration, ${cost:F2}.";
		AddOfficePaper("Class E carbon", $"{said} {PostingNote()}");
		return said;
	}

	/// <summary>Receipts, splits, advances and mechanicals on both sides of one record. It moves no money: royalties and
	/// mechanicals are posted when each copy is sold, and this is the paper that shows it.</summary>
	public OfficeRoyaltyStatement RoyaltyFigures(string recordId) {
		var rec = ReleasedRecords.FirstOrDefault(r => r.baseRecord?.recordId == recordId);
		if (rec == null) return null;
		var r = rec.baseRecord;
		var artist = ArtistManager.Instance?.GetArtist(r.artistId);
		int units = (int)rec.totalUnitsSold + PendingTrunkUnits(recordId);
		// What the sale path charges: the outside publisher's share, and the writer's half of your own songs where a
		// writer is paid. Public-domain material owes nobody.
		float Mechanical(string songId, PublishingControlType control, string controller, string writerId, float cutIn, bool flip) {
			if (string.IsNullOrEmpty(songId) || control == PublishingControlType.PublicDomain) return 0f;
			var routing = PublishingRoutingService.Decide(control, controller, writerId, artist, Label.labelId);
			float share = routing.WriterArtistFraction + routing.TransferLabelFraction + routing.ExternalLeakFraction;
			bool ourSong = routing.Counterparty == PublishingCounterparty.LabelKeeps &&
				control is PublishingControlType.LabelAffiliate or PublishingControlType.LabelBuyout;
			if (ourSong && ((writerId != null ? ArtistManager.Instance?.GetArtist(writerId) : null) ?? artist) != null)
				share += MechanicalRoyaltyService.WriterShare * (1f - Math.Clamp(cutIn, 0f, 1f));
			return LicenceFor(songId)?.Kind == LicenceKind.Notice ? Money((StockFor(recordId)?.TotalPressed ?? 0) * StatutoryRate)
				: Money(units * MechanicalRoyaltyService.RatePerCopy * share * MechanicalShare(r, flip));
		}
		return new(recordId, SceneDay, units, Money(units * RoyaltyPerUnit(artist, Label.labelId)), Money(RoyaltyAccounts.Unrecouped(artist, Label.labelId)),
			Mechanical(r.songId, r.publishingControl, r.publishingControllerLabelId, r.publishingControllerArtistId, MechanicalRoyaltyService.LabelCutInShare(r, Label), false),
			Mechanical(r.bSideSongId, r.bSidePublishingControl, r.bSidePublishingControllerLabelId, r.bSidePublishingControllerArtistId, 0f, true),
			StockFor(recordId)?.TotalPressed ?? 0);
	}

	public string RoyaltyStatementText(OfficeRoyaltyStatement s) {
		var r = FindPlayerRecord(s.RecordId);
		string Side(string title, float mechanical) => mechanical > 0 ? $"“{title}” ${mechanical:F2}" : $"“{title}” nothing owed";
		return $"{s.Units:N0} copies sold of {s.Pressed:N0} pressed.\nAct's royalty accrued ${s.Accrued:F2}; advance still unearned ${s.Unrecouped:F2}.\n" +
			$"Mechanicals owed to writers and publishers: {Side(r?.title, s.MechanicalA)}" + (string.IsNullOrEmpty(r?.bSideTitle) ? "." : $"; {Side(r.bSideTitle, s.MechanicalB)}.") +
			"\nPayable with the quarter's cheques. This sheet moves no money.";
	}

	public bool DrawRoyaltyStatement(string recordId, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		if (RoyaltyFigures(recordId) == null) { message = "That record isn't out."; return false; }
		if (!DeskSpendMinutes(FileMinutes(StatementMinutes, OfficeFixture.SteelFiles))) { message = "There isn't time to work the figures today."; return false; }
		FileStatement(RoyaltyFigures(recordId));
		message = "Statement drawn and filed.";
		Changed?.Invoke();
		return true;
	}

	private void FileStatement(OfficeRoyaltyStatement statement) {
		Catalog.Statements.RemoveAll(s => s.RecordId == statement.RecordId);
		Catalog.Statements.Insert(0, statement);
		AddOfficePaper($"Royalty statement · {TitleForRecord(statement.RecordId)}", RoyaltyStatementText(statement));
	}

	/// <summary>The royalty clerk's week: makes up every open packet, redraws the statements for records that moved, and
	/// posts one reel to a publisher's customer.</summary>
	private void RunRoyaltyDesk() {
		if (OfficeCrew(OfficeRole.Publishing) is not { Paused: false } clerk || SceneDay < clerk.StartDay ||
			LocalSceneRoomService.Date(SceneDay).DayOfWeek != DayOfWeek.Monday) return;
		var packets = Catalog.Files.Where(f => f.Controlled && f.Prepared == 0).ToList();
		foreach (var file in packets) file.Prepared = SceneDay;
		if (packets.Count > 0) Note($"{clerk.Name} made up {Plural.Of(packets.Count, "song packet")} for your signature.");
		foreach (var rec in ReleasedRecords.ToList()) {
			var figures = RoyaltyFigures(rec.baseRecord.recordId);
			if (figures != null && figures.Units > (Catalog.Statements.FirstOrDefault(s => s.RecordId == figures.RecordId)?.Units ?? 0)) FileStatement(figures);
		}
		foreach (string songId in PlaceableSongIds().ToList()) {
			var buyer = PlacementBuyersFor(songId).FirstOrDefault(b => b.Block == null);
			if (buyer != null && PostPlacementTape(buyer.Label.labelId, songId, out string said, true)) { Note($"{clerk.Name}: {said}"); break; }
		}
	}

	private void CatalogAtDawn() {
		OpenSongFiles();
		RoyaltiesAtDawn();
		RunRoyaltyDesk();
		if (Catalog.Room is { Equipped: true } room && room.ReadyDay == SceneDay) {
			Label.PlayerOfficeOverheadDelta = OfficeRecurringDelta;
			Note("The builder handed over the room. Advertise for an engineer.");
			FlagSkipStop("Your studio is finished", EventType.Reminder);
		}
	}

	private static OfficeCatalogBook CopyCatalog(OfficeCatalogBook book) => book == null ? new() : book with {
		Files = book.Files?.Select(f => f with { }).ToList() ?? new(), Statements = book.Statements?.ToList() ?? new(),
		Owed = book.Owed?.Select(o => o with { }).ToList() ?? new(), Fixtures = book.Fixtures?.ToList() ?? new(), Room = book.Room is { } r ? r with { } : null, PitchReels = book.PitchReels?.ToList() ?? new(), Mixed = book.Mixed?.ToList() ?? new(), Points = book.Points?.ToList() ?? new()
	};
}
