using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>STAFF · FIELD (callers, A&amp;R, the producer's date, the road, promotion), STAFF · FILES (songs, royalties,
/// the counter) and the premises additions on STAFF · OFFICE.</summary>
public partial class PlayerDeskPanel {
	private string dateAct, dateRoom, routeRecord, promoRecord, pianoAct, auditionFirst;
	private int dateDay, dateHours = 4;
	private float routeLimit = 70f, promoRate = 75f;
	private readonly List<string> dateSongs = new(), routeTowns = new(), promoTowns = new(), pianoSongs = new();

	/// <summary>A question on a printed form: what's asked on the left, and a box to tick by each answer.</summary>
	private HFlowContainer Choices(string caption, IEnumerable<(string Text, bool Selected, Action Pick)> items) {
		var line = new HBoxContainer();
		line.AddThemeConstantOverride("separation", 12);
		content.AddChild(line);
		if (caption != null) {
			var asked = PosterLine(caption, PaperTheme.SansSemiBold, 15, Ink, false);
			asked.CustomMinimumSize = new Vector2(150, 0);
			asked.SizeFlagsVertical = SizeFlags.ShrinkBegin;
			asked.AddThemeStyleboxOverride("normal", new StyleBoxEmpty { ContentMarginTop = 5 });
			line.AddChild(asked);
		}
		var row = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		foreach (var (text, selected, pick) in items) {
			var box = Btn(text);
			box.CustomMinimumSize = new Vector2(0, 32);
			box.AddThemeFontOverride("font", PaperTheme.Typed);
			box.AddThemeFontSizeOverride("font_size", 16);
			box.AddThemeStyleboxOverride("normal", TickBoxStyle.Make(selected));
			foreach (string state in new[] { "hover", "pressed", "hover_pressed" }) box.AddThemeStyleboxOverride(state, TickBoxStyle.Make(selected, hot: true));
			box.Pressed += () => { pick(); RefreshKeepingScroll(); };
			row.AddChild(box);
		}
		line.AddChild(row);
		return row;
	}

	private static void Toggle(List<string> list, string id, int most) {
		if (list.Remove(id)) return;
		list.Add(id);
		while (list.Count > most) list.RemoveAt(0);
	}

	private void Do(PlayerDesk desk, string title, Func<(bool Ok, string Message)> action, bool atHome = true) => OfficeButton(desk, title, () => Act(() => {
		var (ok, message) = action();
		Say(message, ok);
		return ok;
	}), atHome);

	private static string CityLabel(string cityId) => DistanceModel.GetCityById(cityId)?.name ?? cityId;

	private IEnumerable<(string Id, string Title)> ReleasedTitles(PlayerDesk desk) =>
		desk.ReleasedRecords.Select(r => (r.baseRecord.recordId, r.baseRecord.title)).OrderBy(r => r.recordId, StringComparer.Ordinal);

	// ---- FIELD ------------------------------------------------------------------------------------------------------

	private void DrawOfficeField(PlayerDesk desk) {
		DrawCallers(desk);
		DrawArtistsAndRepertoire(desk);
		DrawRoad(desk);
		DrawPromotion(desk);
	}

	private void DrawCallers(PlayerDesk desk) {
		Section("AT THE DOOR", "Unannounced callers and the scout's reports. A tape waits until somebody plays it.");
		var open = desk.Field.WalkIns.Where(w => w.State is WalkInState.Waiting or WalkInState.Heard).Take(8).ToList();
		if (open.Count == 0) Line("Nobody waiting.");
		else SideBySide(2, () => { foreach (var visit in open) CallerSlip(desk, visit); });
		int dealt = desk.Field.WalkIns.Count(w => w.State is WalkInState.Returned or WalkInState.Noted);
		if (dealt > 0 && ExpandFile("rejectpile", "DEALT WITH", Plural.Of(dealt, "card")))
			foreach (var visit in desk.Field.WalkIns.Where(w => w.State is WalkInState.Returned or WalkInState.Noted))
				Line($"{visit.Name}, {(visit.State == WalkInState.Noted ? "in the card box" : "returned")}{(visit.Verdict != null ? $". {visit.Verdict}" : "")}");
	}

	/// <summary>The pink slip the front desk fills in when somebody turns up.</summary>
	private void CallerSlip(PlayerDesk desk, OfficeWalkIn visit) {
		int number = visit.Number;
		bool heard = visit.State == WalkInState.Heard;
		OnPaper(Slip("efc4b8", "a86a5c"), () => {
			SlipHead(visit.Scouted ? "FROM THE SCOUT" : "WHILE YOU WERE BUSY", new Color("7a2f26"), visit.Tape && !heard ? "Tape" : null, RubberStamp.Blue);
			content.AddChild(PosterRule(new Color("7a2f26", .7f), 2));
			Line(visit.Name, 20, PaperTheme.Elite);
			Line($"{LocalSceneRoomService.Date(visit.Day).ToHeadlineString()}, {(visit.Scouted ? "reported" : "received")} by {visit.ReceivedBy}.", 14);
			Line(heard ? $"{visit.Verdict}. {visit.HeardBy}" : visit.Tape ? "Tape not played yet." : "Left a name, no tape.", 17, PaperTheme.SerifItalic, CardPen);
			if (visit.State == WalkInState.Waiting && visit.Tape) SlipDo(desk, $"HEAR {visit.Name.ToUpperInvariant()} · 15m", () => (desk.HearWalkIn(number, out string m), m));
			SlipDo(desk, $"MAKE A CARD FOR {visit.Name.ToUpperInvariant()}", () => (desk.NoteWalkIn(number, out string m), m));
			SlipDo(desk, visit.Tape ? "SEND THE TAPE BACK" : "FILE THE CARD", () => (desk.ReturnWalkIn(number, out string m), m));
		}).SizeFlagsVertical = SizeFlags.Fill;
	}

	private void DrawArtistsAndRepertoire(PlayerDesk desk) {
		if (new[] { OfficeRole.Scout, OfficeRole.Arranger, OfficeRole.Producer }.Any(r => ShowsCrew(desk, r)) || desk.DateLeader != null ||
				desk.Roster.Any(a => desk.IsRehearsing(a.artistId))) Section("A&R");
		CrewSlots(desk, "For A&R", OfficeRole.Scout, OfficeRole.Arranger, OfficeRole.Producer);
		DrawRehearsals(desk);
		if (desk.OfficeCrew(OfficeRole.Scout) != null)
			Do(desk, desk.Field.ScoutNights ? "CALL OFF THE NIGHT SCOUTING" : "SEND THE SCOUT OUT NIGHTS · $3", () => {
				bool wanted = !desk.Field.ScoutNights;
				desk.SetScoutNights(wanted);
				if (desk.Field.ScoutNights != wanted) return (false, "The scout's nights couldn't be changed.");
				return (true, wanted ? "The scout works the rooms on weekday nights." : "No more night rounds.");
			});
		if (desk.DateLeader?.Name is { } leader) DrawProducerDate(desk, desk.Field.Date?.Producer ?? leader);
	}

	/// <summary>A rehearsal room for an act that is working a song up.</summary>
	private void DrawRehearsals(PlayerDesk desk) {
		var learning = desk.Roster.Where(a => desk.IsRehearsing(a.artistId)).ToList();
		if (learning.Count == 0) return;
		foreach (var act in learning) {
			if (desk.RehearsalBlock(act.artistId) is { } block) Body($"{act.stageName} · {block}");
			else {
				string id = act.artistId;
				Do(desk, $"BOOK A REHEARSAL · {act.stageName.ToUpperInvariant()} · ${desk.RehearsalFee:F2}", () => (desk.BookRehearsal(id, out string m), m));
			}
		}
	}

	private void DrawProducerDate(PlayerDesk desk, string leader) {
		WithForm(HouseForm(desk.Label, "Session order: a date without you", WorkOrder.Serial("date:" + desk.Label.labelId), desk.Field.Date == null ? null : "BOOKED", RubberStamp.Blue), () => ProducerDateForm(desk, leader));
	}

	private void ProducerDateForm(PlayerDesk desk, string leader) {
		SmallPrint($"{leader} runs it while you're elsewhere. The act, its people and the room are held from the moment you sign.");
		if (desk.Field.Date is { } booked) {
			Body($"{booked.ActName} · {booked.RoomName} · {LocalSceneRoomService.Date(booked.Day).ToHeadlineString()} {PlayerDesk.ClockText(booked.Start)}, {booked.Hours}h · " +
				$"not over ${booked.Budget:N0}{(booked.Running ? " · in the studio now" : "")}\n{string.Join(" / ", booked.Songs.Select(s => s.Title))}");
			if (!booked.Running) Do(desk, "CALL THE DATE OFF", () => (desk.CancelProducerDate(out string m), m));
			return;
		}
		var acts = desk.Roster.Where(a => a.lifecycleStatus == ArtistLifecycleStatus.Active).ToList();
		if (acts.Count == 0) { Body("Sign an act first."); return; }
		if (acts.All(a => a.artistId != dateAct)) { dateAct = acts[0].artistId; dateSongs.Clear(); }
		var artist = acts.First(a => a.artistId == dateAct);
		Choices("Act", acts.Select(a => (a.stageName, a.artistId == dateAct, (Action)(() => { dateAct = a.artistId; dateSongs.Clear(); }))));
		var material = desk.MaterialOptionsFor(artist);
		if (material.Count == 0) { Body("The act has nothing to cut yet."); return; }
		Choices("Songs, up to two", material.Select(c => (c.Title, dateSongs.Contains(c.Title), (Action)(() => Toggle(dateSongs, c.Title, PlayerDesk.ProducerDateMaxSongs)))));
		var rooms = desk.StudioRoomIds().Select(id => (Id: id, Room: desk.StudioRoom(id, dateAct))).Where(r => r.Room != null && r.Room.CityId == desk.Label.homeCityId && !r.Room.Specialist).ToList();
		if (rooms.Count == 0) return;
		if (rooms.All(r => r.Id != dateRoom)) dateRoom = rooms[0].Id;
		Choices("Room", rooms.Select(r => ($"{r.Room.Name} · ${r.Room.HourlyRate:N0}/h", r.Id == dateRoom, (Action)(() => dateRoom = r.Id))));
		var days = Enumerable.Range(desk.SceneDay + 1, 14).Where(PlayerDesk.TradeDay).Take(5).ToList();
		if (!days.Contains(dateDay)) dateDay = days[0];
		Choices("Day, from 10 a.m.", days.Select(d => (LocalSceneRoomService.Date(d).ToShortString(), d == dateDay, (Action)(() => dateDay = d))));
		Choices("Hours", new[] { 3, 4, 6, 8 }.Select(h => ($"{h}h", h == dateHours, (Action)(() => dateHours = h))));
		float estimate = desk.ProducerDateEstimate(dateRoom, dateAct, dateDay, dateHours);
		Do(desk, $"SIGN THE DATE · NOT OVER ${estimate:N0}", () => {
			var songs = material.Where(c => dateSongs.Contains(c.Title)).ToList();
			bool ok = desk.BookProducerDate(dateAct, songs, dateRoom, dateDay, 10 * 60, dateHours, estimate, out string m);
			if (ok) dateSongs.Clear();
			return (ok, m);
		});
	}

	private void DrawRoad(PlayerDesk desk) {
		if (!ShowsCrew(desk, OfficeRole.RoadRep)) return;
		Section("THE ROAD", "He checks the shops before he asks anybody to play it.");
		CrewSlots(desk, "For the road", OfficeRole.RoadRep);
		if (desk.OfficeCrew(OfficeRole.RoadRep) == null) return;
		WithForm(HouseForm(desk.Label, "Route sheet", WorkOrder.Serial("route:" + desk.Label.labelId), desk.Field.Route?.OutTown != null ? "OUT" : null, RubberStamp.Blue), () => RouteSheet(desk));
	}

	private void RouteSheet(PlayerDesk desk) {
		if (desk.Field.Route is { } route) {
			Body($"“{desk.TitleForRecord(route.RecordId)}” · {string.Join(", ", route.Towns.Select(CityLabel))} · up to ${route.ExpenseLimit:F0} a week, ${route.Spent:F2} spent" +
				(route.OutTown != null ? $"\nOut in {CityLabel(route.OutTown)}, back about {PlayerDesk.ClockText(route.BackAt % 1440)}{(route.OwnersCar ? " — in your car" : "")}." : ""));
			if (route.OutTown == null) Do(desk, "END THE ROUTE", () => (desk.EndRoute(out string m), m));
		}
		var records = ReleasedTitles(desk).ToList();
		var towns = desk.RouteTownChoices().ToList();
		if (records.Count == 0 || towns.Count == 0) { Body("A route needs a released record and a town you've worked within a day's drive."); return; }
		if (records.All(r => r.Id != routeRecord)) routeRecord = records[0].Id;
		Choices("Record", records.Select(r => (r.Title, r.Id == routeRecord, (Action)(() => routeRecord = r.Id))));
		Choices("Towns, in turn", towns.Select(c => (c.name, routeTowns.Contains(c.cityId), (Action)(() => Toggle(routeTowns, c.cityId, PlayerDesk.MaxRouteTowns)))));
		Choices("Weekly expense limit", new[] { 40f, 70f, 100f }.Select(v => ($"${v:F0}", v == routeLimit, (Action)(() => routeLimit = v))));
		if (desk.RoadRepVehicle is { } vehicle) Body($"Travels in {vehicle}.{(desk.OfficeWagon ? "" : " You can't drive while it's out.")}");
		else Body("There's no car for him.");
		Do(desk, "HAND HIM THE ROUTE SHEET", () => (desk.AssignRoute(routeRecord, routeTowns, routeLimit, out string m), m));
	}

	private void DrawPromotion(PlayerDesk desk) {
		Section("PROMOTION");
		var records = ReleasedTitles(desk).ToList();
		if (records.Count == 0) { Line("Nothing released to promote."); CrewSlots(desk, "For promotion", OfficeRole.NationalPromo); return; }
		if (records.All(r => r.Id != promoRecord)) promoRecord = records[0].Id;
		WithForm(HouseForm(desk.Label, "Contract promotion", WorkOrder.Serial("promo:" + desk.Label.labelId), desk.Field.Promo == null ? null : "SIGNED", RubberStamp.Blue), () => PromotionForm(desk, records));
		CrewSlots(desk, "For promotion", OfficeRole.NationalPromo);
		if (desk.OfficeCrew(OfficeRole.NationalPromo) == null) return;
		OnPaper(Slip("f4efda", x: 22, y: 16), () => NationalPromotion(desk), 8);
	}

	private void PromotionForm(PlayerDesk desk, List<(string Id, string Title)> records) {
		Choices("Record", records.Select(r => (r.Title, r.Id == promoRecord, (Action)(() => promoRecord = r.Id))));
		if (desk.Field.Promo is { } promo) {
			Body($"Contract on “{desk.TitleForRecord(promo.RecordId)}”: {string.Join(", ", promo.Cities.Select(CityLabel))} · ${promo.Cities.Count * promo.WeeklyPerCity:N0} a week · " +
				$"{promo.WeeksPaid} of {PlayerDesk.ContractWeeks} paid · next {LocalSceneRoomService.Date(promo.NextDay).ToShortString()}");
			Do(desk, "CANCEL THE CONTRACT", () => (desk.CancelContractPromo(out string m), m));
		} else {
			var towns = desk.WorkedCities.OrderBy(id => id, StringComparer.Ordinal).ToList();
			if (towns.Count == 0) { Line("The promoter will only work a town you've called on yourself.", 16); return; }
			Choices("Towns, up to four", towns.Select(id => (CityLabel(id), promoTowns.Contains(id), (Action)(() => Toggle(promoTowns, id, 4)))));
			Choices("A town, a week", new[] { 50f, 75f, 100f }.Select(v => ($"${v:F0}", v == promoRate, (Action)(() => promoRate = v))));
			int cities = promoTowns.Count;
			Do(desk, $"SIGN FOUR WEEKS · ${PlayerDesk.ContractPromoCost(cities, promoRate):N0}", () => (desk.SignContractPromo(promoRecord, promoTowns, promoRate, out string m), m));
		}
	}

	private void NationalPromotion(PlayerDesk desk) {
		SlipHead($"NATIONAL CAMPAIGN: “{desk.TitleForRecord(promoRecord).ToUpperInvariant()}”", CardPrint, desk.Field.Campaign == null ? null : "Running", RubberStamp.Blue);
		if (desk.Field.Campaign is { } campaign) {
			Body($"Calling stations on “{desk.TitleForRecord(campaign.RecordId)}” · tolls to ${campaign.TollCap:F0} a week");
			Do(desk, "END THE CAMPAIGN", () => {
				desk.EndNationalCampaign();
				return desk.Field.Campaign == null ? (true, "The campaign is closed.") : (false, "The campaign is still running.");
			});
		} else if (desk.NationalCampaignBlock(promoRecord) is { } block) Body(block);
		else Do(desk, "START THE NATIONAL CAMPAIGN · TOLLS TO $50", () => (desk.StartNationalCampaign(promoRecord, 50f, out string m), m));
		DrawIssueAd(desk);
	}

	/// <summary>Stock on the shelves by territory, and space taken ahead in a dated issue.</summary>
	private void DrawIssueAd(PlayerDesk desk) {
		content.AddChild(PosterRule(new Color("a08a5c", .6f), 2));
		SlipHead("SPACE IN THE TRADES", CardPrint);
		var stock = desk.CampaignStock(promoRecord);
		Body(stock.Count == 0 ? "On the shelves: none yet." : "On the shelves: " + string.Join(" · ",
			stock.Select(s => $"{ChartManager.Instance?.GetRegionById(s.RegionId)?.regionName ?? s.RegionId} {s.Copies:N0}")) + ". Fridays are the stock date.");
		if (desk.Field.IssueAd is { } booked) {
			Body($"Space taken for “{desk.TitleForRecord(booked.RecordId)}” in the issue of {LocalSceneRoomService.Date(booked.Day).ToHeadlineString()}.");
			return;
		}
		foreach (var tier in Enum.GetValues<TradeAdTier>()) {
			if (desk.IssueAdBlock(promoRecord, tier) != null) continue;
			var wanted = tier;
			Do(desk, $"BOOK {PlayerDesk.TradeAdTierName(tier).ToUpperInvariant()} · {LocalSceneRoomService.Date(desk.NextIssueDay).ToShortString()} ISSUE · ${PlayerDesk.TradeAdCost(tier):N0}",
				() => (desk.BookIssueAd(promoRecord, wanted, out string m), m));
		}
	}

	// ---- FILES ------------------------------------------------------------------------------------------------------

	private void DrawOfficeFiles(PlayerDesk desk) {
		Heading("SONG FILES", "The tape and the song are separate property. A song you publish wants its packet filed.");
		var files = desk.Catalog.Files.OrderByDescending(f => f.Controlled && f.Filed == 0).ThenBy(f => f.RecordId, StringComparer.Ordinal).ThenBy(f => f.BSide).ToList();
		if (files.Count == 0) Body("Files open when a record is out.");
		foreach (var file in files) {
			string side = $"“{file.Title}” · {(file.BSide ? "B" : "A")}-side of “{desk.TitleForRecord(file.RecordId)}”";
			string state = !file.Controlled ? "Not published by you; nothing for you to file"
				: file.Filed > 0 ? $"Registered {LocalSceneRoomService.Date(file.Filed).ToShortString()}"
				: file.Prepared > 0 ? "Packet ready for your signature · royalties held" : "Not filed · performance royalties held";
			Body($"{side}\n{state}");
			string id = file.SongId;
			if (file.Controlled && file.Filed == 0) {
				if (file.Prepared == 0) Do(desk, $"MAKE UP THE PACKET · {desk.SongPacketMinutes}m", () => (desk.PrepareSongPacket(id, out string m), m));
				else Do(desk, $"SIGN AND FILE · ${PlayerDesk.CopyrightFee + .05f:F2}", () => (desk.FileSongPacket(id, out string m), m));
			}
		}
		DrawCrewSlot(desk, OfficeRole.Publishing);
		Heading("ROYALTIES OWED", "Acts, writers and publishers are paid by the quarter. The money stays in your drawer until you sign; a quarter falls due 45 days after it closes.");
		var bills = desk.RoyaltyBills();
		if (bills.Count == 0) Body("Nothing owed.");
		foreach (var bill in bills) {
			string due = LocalSceneRoomService.Date(bill.DueDay).ToShortString();
			Body($"{bill.Name} · ${bill.Amount:N2} · " + (!bill.Closed ? $"still selling; due {due}" : bill.Overdue ? $"OVERDUE since {due}" : $"due {due}"));
			int quarter = bill.Quarter;
			if (bill.Closed) Do(desk, $"SIGN THE {bill.Name} CHEQUES · ${bill.Amount:N2}", () => (desk.PayRoyalties(quarter, out string m), m));
		}
		var rt = desk.RoyaltyTerms;
		Choices("LP packaging deduction", new[] { 0f, 0.25f, 0.50f }.Select(v => ($"${v:F2}/LP", Mathf.IsEqualApprox(v, rt.LpPackagingDeduction), (Action)(() => { desk.SetLpPackagingDeduction(v, out string m); Say(m); }))));
		Choices("Return reserves", new[] { 0f, 0.15f, 0.25f }.Select(v => (v <= 0f ? "None" : $"{v:P0}", Mathf.IsEqualApprox(v, rt.ReturnReserveRate), (Action)(() => { desk.SetReturnReserveRate(v, out string m); Say(m); }))));
		if (rt.HeldReturnReserve >= 0.01f) {
			string rDue = rt.ReserveReleaseDay > 0 ? $" (matures {LocalSceneRoomService.Date(rt.ReserveReleaseDay).ToShortString()})" : "";
			Do(desk, $"LIQUIDATE RETURN RESERVE · ${rt.HeldReturnReserve:N2}{rDue}", () => (desk.ReleaseReturnReserve(out string m), m));
		}
		foreach (var (id, title) in ReleasedTitles(desk)) {
			float over = desk.ExcessFreeGoodsExposure(id);
			if (over >= 0.50f) Body($"Free-goods cap note: “{title}” carries promo stock past the 10% royalty-free cap (${over:N2} audit exposure).");
		}
		Heading("TRADE PAPERS", "Annual desk subscriptions for earlier sleeper movers, regional breakout tips, and mailing pull.");
		if (desk.HasBillboardSub) Body($"Billboard subscribed through {LocalSceneRoomService.Date(desk.TradeSubs.BillboardPaidUntilDay).ToShortString()}.");
		else Do(desk, $"SUBSCRIBE BILLBOARD · ${PlayerDesk.BillboardAnnualFee:F0}/yr (5m)", () => (desk.SubscribeBillboard(out string m), m));
		if (desk.HasCashBoxSub) Body($"Cash Box subscribed through {LocalSceneRoomService.Date(desk.TradeSubs.CashBoxPaidUntilDay).ToShortString()}.");
		else Do(desk, $"SUBSCRIBE CASH BOX · ${PlayerDesk.CashBoxAnnualFee:F0}/yr (5m)", () => (desk.SubscribeCashBox(out string m), m));
		Heading("ROYALTY STATEMENTS");
		foreach (var (id, title) in ReleasedTitles(desk)) {
			if (desk.Catalog.Statements.FirstOrDefault(s => s.RecordId == id) is { } statement)
				Body($"{title} · drawn {LocalSceneRoomService.Date(statement.Day).ToShortString()}\n{desk.RoyaltyStatementText(statement)}");
			Do(desk, $"DRAW THE STATEMENT FOR {title.ToUpperInvariant()}", () => (desk.DrawRoyaltyStatement(id, out string m), m));
			if (desk.SecretaryCanDoBooks && desk.StatementOutOfDate(id))
				Do(desk, $"HAVE {desk.OfficeEmployee.Person.Name.ToUpperInvariant()} DRAW IT", () => (desk.SecretaryStatement(id, out string m), m));
		}
		if (desk.OwnsFixture(OfficeFixture.Recorder))
			foreach (var song in CompositionCatalogService.SongsControlledBy(desk.Label.labelId).Where(s => !desk.HasPitchReel(s.songId)).Take(6)) {
				string id = song.songId;
				Do(desk, $"MAKE A PITCH REEL OF {song.title.ToUpperInvariant()} · 60m", () => (desk.MakePitchReel(id, out string m), m));
			}
		DrawCounter(desk);
	}

	private void OpenMix(PlayerDesk desk, string recordId, string title) {
		var sheet = PaperModal.Open(this, "PLAYBACK", 640);
		sheet.AddText($"“{title}” · one more pass at it, and the one you pick is the record.");
		var keys = new[] { Key.P, Key.C, Key.E };
		int i = 0;
		foreach (var mix in Enum.GetValues<OfficeMix>()) {
			var wanted = mix;
			sheet.AddText($"{PlayerDesk.MixName(mix)}. {PlayerDesk.MixRead(mix)}");
			Answer(sheet, keys[i++], PlayerDesk.MixName(mix).ToUpperInvariant(), () => (desk.MixMaster(recordId, wanted, out string m), m));
		}
		sheet.AddKey(Key.L, "LEAVE IT AS IT IS", null);
	}

	private void DrawCounter(PlayerDesk desk) {
		if (!desk.OwnsFixture(OfficeFixture.Counter)) return;
		Heading("FRONT COUNTER", "Your own stock at retail. An unstaffed counter earns nothing.");
		Body($"{desk.Catalog.CounterSold:N0} sold · ${desk.Catalog.CounterTaken:F2} taken · ${desk.Catalog.CounterWages:F2} in wages");
		Choices("Staffed hours, Monday to Saturday", new[] { 0, 6, 7, 8 }.Select(h => (h == 0 ? "Closed" : $"{h}h · ${desk.CounterDayWage(h):F2}", desk.Catalog.CounterHours == h,
			(Action)(() => { desk.SetCounterHours(h, out string m); Say(m); }))));
		var sides = desk.AuditionSides().ToList();
		if (desk.Catalog.CounterHours == 0 || sides.Count < 2) return;
		if (sides.All(s => s.Id != auditionFirst)) auditionFirst = sides[0].Id;
		Choices("Play this side", sides.Select(s => (s.Title, s.Id == auditionFirst, (Action)(() => auditionFirst = s.Id))));
		foreach (var other in sides.Where(s => s.Id != auditionFirst).Take(6))
			Do(desk, $"AGAINST {other.Title.ToUpperInvariant()} · 60m", () => (desk.AuditionAtCounter(auditionFirst, other.Id, out string m), m));
	}

	// ---- OFFICE -----------------------------------------------------------------------------------------------------

	private void DrawPremisesAdditions(PlayerDesk desk) {
		int level = desk.OfficePremisesLevel;
		if (level >= 1 && !desk.Office.MoveDay.HasValue)
			foreach (int next in new[] { 2, 3 }.Where(n => n > level)) {
				int target = next;
				string name = PlayerDesk.PremisesName(target);
				OfficeButton(desk, $"MOVE TO THE {name.ToUpperInvariant()} · ${desk.PremisesRent(target):N0} / MONTH", () => {
					var lease = PaperModal.Open(this, "LEASE");
					lease.AddText($"{name}: {PlayerDesk.PremisesStaffCap(target)} on the payroll, {PlayerDesk.PremisesStorage(target):N0} copies, {PlayerDesk.PremisesFixtureSlots(target)} fixture spaces.");
					lease.AddText($"${desk.PremisesMoveQuote(target):N0} due at handover, {PlayerDesk.OfficeAppointmentText(desk.EarliestOfficeMove)}. Your present deposit comes back then. New rent ${desk.PremisesRent(target):N0} a month.");
					lease.AddButton("SIGN LEASE", () => Act(() => {
						bool ok = desk.SignPremisesLease(target, out string m);
						Say(m, ok);
						return ok;
					}), PaperModal.ButtonKind.Primary);
					lease.AddButton("CLOSE", null);
				});
			}
		if (level >= 1) DrawFixtures(desk);
		if (level >= 2) DrawOwnRoom(desk);
	}

	private void DrawFixtures(PlayerDesk desk) {
		Heading("FIXTURES", $"{desk.FixtureSlotsUsed} of {PlayerDesk.PremisesFixtureSlots(desk.OfficePremisesLevel)} spaces taken. Selling one returns 30%.");
		foreach (OfficeFixture fixture in Enum.GetValues<OfficeFixture>()) {
			var terms = PlayerDesk.FixtureTerms(fixture);
			bool owned = desk.OwnsFixture(fixture);
			Body($"{terms.Name} · ${terms.Price:F0}{(terms.Monthly > 0 ? $" and ${terms.Monthly:F0} a month" : "")}{(owned ? " · installed" : "")}\n{terms.Effect}");
			if (owned) Do(desk, $"SELL · ${terms.Price * .3f:F2}", () => (desk.SellFixture(fixture, out string m), m));
			else if (desk.FixtureBlock(fixture) == null) Do(desk, $"BUY THE {terms.Name.ToUpperInvariant()}", () => (desk.BuyFixture(fixture, out string m), m));
		}
		if (!desk.OwnsFixture(OfficeFixture.Piano)) return;
		var acts = desk.Roster.Where(a => a.lifecycleStatus == ArtistLifecycleStatus.Active).ToList();
		if (acts.Count == 0) return;
		if (acts.All(a => a.artistId != pianoAct)) { pianoAct = acts[0].artistId; pianoSongs.Clear(); }
		var material = desk.MaterialOptionsFor(acts.First(a => a.artistId == pianoAct));
		Choices("At the piano", acts.Select(a => (a.stageName, a.artistId == pianoAct, (Action)(() => { pianoAct = a.artistId; pianoSongs.Clear(); }))));
		Choices("Two songs", material.Select(c => (c.Title, pianoSongs.Contains(c.Title), (Action)(() => Toggle(pianoSongs, c.Title, 2)))));
		Do(desk, "RUN THEM BOTH · 30m", () => {
			var pair = material.Where(c => pianoSongs.Contains(c.Title)).Take(2).ToList();
			return (desk.AuditionAtPiano(pianoAct, pair.ElementAtOrDefault(0), pair.ElementAtOrDefault(1), out string m), m);
		});
	}

	private void DrawOwnRoom(PlayerDesk desk) {
		Heading("A ROOM OF YOUR OWN", "No hourly hire. Wages, players, tape and upkeep still cost.");
		var build = desk.Catalog.Room;
		if (build == null) {
			Body($"Builder's quote ${PlayerDesk.RoomBuildQuote:N0}, {PlayerDesk.RoomBuildDays / 7} weeks. Equipment ${PlayerDesk.RoomEquipmentQuote:N0}. Upkeep ${PlayerDesk.RoomUpkeep:F0} a month.");
			Do(desk, "SIGN THE BUILDER", () => (desk.SignRoomBuild(out string m), m));
			return;
		}
		Body(desk.OwnedRoomDown ? (build.RepairDay > 0 ? $"Down for repair until {LocalSceneRoomService.Date(build.RepairDay).ToHeadlineString()}." : "Down. The tape machine needs repair.")
			: desk.OwnedRoomWorking ? "The room works." : build.ReadyDay > desk.SceneDay ? $"Builder finishes {LocalSceneRoomService.Date(build.ReadyDay).ToHeadlineString()}." : "Built; waiting for equipment.");
		if (!build.Equipped) Do(desk, $"ORDER THE EQUIPMENT · ${PlayerDesk.RoomEquipmentQuote:N0}", () => (desk.BuyRoomEquipment(out string m), m));
		DrawCrewSlot(desk, OfficeRole.Engineer);
		if (desk.OwnedRoomDown && build.RepairDay == 0)
			Do(desk, $"ORDER THE REPAIR · ${desk.RepairQuote:F0} · {desk.RepairDays} DAY{(desk.RepairDays == 1 ? "" : "S")}", () => (desk.RepairRoom(out string m), m));
		if (desk.OwnedRoomWorking && desk.OfficeCrew(OfficeRole.Engineer) != null) {
			Do(desk, build.LetOut ? "STOP LETTING THE ROOM" : "LET THE ROOM OUT IN THE EVENINGS", () => (desk.SetOutsideBookings(!build.LetOut, out string m), m));
			foreach (var (id, title) in desk.MixableMasters().Take(4)) {
				string record = id;
				OfficeButton(desk, $"PLAYBACK · MIX {title.ToUpperInvariant()} · 30m", () => OpenMix(desk, record, title));
			}
		}
		var act = desk.Roster.FirstOrDefault(a => a.lifecycleStatus == ArtistLifecycleStatus.Active);
		if (!desk.OwnedRoomWorking || act == null) return;
		foreach (var (room, hire, wage, upkeep) in desk.SessionBills(act.artistId, 4))
			Body(hire > 0 ? $"Four hours at {room}: ${hire:N0} room hire." : $"Four hours at {room}: no hire. You carry ${wage:F0} a week for the engineer and ${upkeep:F0} a month upkeep either way.");
	}
}
