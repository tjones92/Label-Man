using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>The town's rooms as window posters: a small one for each to pick from, and the picked room's full bill printed
/// on a big one. A booker only announces this week and next, so every date he has posted fits on the sheet.</summary>
public partial class PlayerDeskPanel {
	/// <summary>How a kind of room prints: its linocut, its lettering, its card stock and its second ink.</summary>
	private static (VenueGlyph Glyph, LetteringStyle Face, Color Stock, Color Accent) PosterPrint(SceneRoomKind kind) => kind switch {
		SceneRoomKind.Club => (VenueGlyph.Club, LetteringStyle.Deco, new("e9c46f"), new("9c2f25")),
		SceneRoomKind.ListeningRoom => (VenueGlyph.Piano, LetteringStyle.Didone, new("cfd6cc"), new("2c4a66")),
		SceneRoomKind.Coffeehouse => (VenueGlyph.Coffee, LetteringStyle.Script, new("e6d8bb"), new("7a4520")),
		SceneRoomKind.CommunityHall => (VenueGlyph.Hall, LetteringStyle.Slab, new("e7bd9c"), new("7d2f2a")),
		SceneRoomKind.Roadhouse => (VenueGlyph.HonkyTonk, LetteringStyle.HeavySlab, new("d9cf9a"), new("9c3a1c")),
		SceneRoomKind.TeenHop => (VenueGlyph.Dance, LetteringStyle.HeavySlab, new("f0c3b4"), new("1f5f73")),
		_ => (VenueGlyph.Meet, LetteringStyle.HeavySlab, new("d8d2c0"), new("35506b"))
	};

	private static PaperStyleBox PosterStock(Color stock, int marginX, int marginY, int shadow, Color rule) {
		var card = PaperStyleBox.Sheet(stock, marginX, marginY, shadow, stock.Darkened(0.45f));
		card.Burn = 0.55f; card.Falloff = 0.5f; card.InnerRule = rule;
		return card;
	}

	private static Label PosterLine(string text, Font font, int size, Color ink, bool centred = true) {
		var line = GigLabel(text, font, size, ink);
		line.MouseFilter = MouseFilterEnum.Ignore;
		if (centred) line.HorizontalAlignment = HorizontalAlignment.Center;
		return line;
	}

	private static ColorRect PosterRule(Color ink, int weight) =>
		new() { Color = ink, CustomMinimumSize = new Vector2(0, weight), MouseFilter = MouseFilterEnum.Ignore };

	private static bool StillToCome(SceneBill bill, int today, int nowMinute) =>
		bill.Status == SceneBillStatus.Scheduled && (bill.Day > today || bill.Day == today && bill.EndHour * 60 > nowMinute);

	/// <summary>A small poster per local venue, and the picked venue's own beneath. The small ones are one size, so picking a
	/// venue never moves the row under the cursor.</summary>
	private void ScoutingVenueBoard(PlayerDesk desk) {
		var date = TimeManager.Instance.CurrentDate;
		int today = LocalSceneRoomService.Day(date), hour = TimeManager.Instance.CurrentHour, now = desk.NowMinute;
		var rooms = SceneRoomCatalog.ForPlace(desk.CurrentCityId).ToArray();
		if (rooms.Length == 0) { ScoutingText("No venues posted in this town.", 14, Heard); return; }
		var calendar = LocalSceneRoomService.Calendar(desk.CurrentCityId, date);
		SceneBill NextBill(SceneRoomProfile room) => calendar.Where(b => b.RoomId == room.Id && StillToCome(b, today, now))
			.OrderBy(b => b.Day).ThenBy(b => b.StartHour).FirstOrDefault();
		// Default: the room playing now, else the soonest posted bill.
		if (rooms.All(r => r.Id != inlineVenueId)) {
			inlineVenueId = rooms.OrderBy(r => NextBill(r) is { } b ? b.Day * 24 + b.StartHour : int.MaxValue).First().Id;
			inlineVenueDay = null;
		}
		var wall = new HFlowContainer();
		wall.AddThemeConstantOverride("h_separation", 12);
		wall.AddThemeConstantOverride("v_separation", 12);
		content.AddChild(wall);
		foreach (var room in rooms) {
			var next = NextBill(room);
			bool playing = LocalSceneRoomService.CurrentBill(room.Id, date, hour) != null;
			string when = playing ? "Playing now" : next == null ? "No dates up" : next.Day == today ? $"Tonight, {Hour12(next.StartHour)}"
				: next.Day == today + 1 ? $"Tomorrow, {Hour12(next.StartHour)}" : $"{LocalSceneRoomService.Date(next.Day).DayName}, {Hour12(next.StartHour)}";
			wall.AddChild(SmallPoster(room, when, playing, date.year));
		}
		var selected = SceneRoomCatalog.Get(inlineVenueId);
		ScoutingVenueSheet(desk, selected, inlineVenueDay ?? NextBill(selected)?.Day ?? today, d => { inlineVenueDay = d; RefreshKeepingScroll(); }, null, RefreshKeepingScroll);
	}

	private Button SmallPoster(SceneRoomProfile room, string when, bool playing, int year) {
		var (glyph, face, stock, accent) = PosterPrint(room.Kind);
		bool chosen = inlineVenueId == room.Id;
		var card = new Button { CustomMinimumSize = new Vector2(218, 96), MouseDefaultCursorShape = CursorShape.PointingHand,
			AccessibilityName = $"{room.Name}, {when}",
			TooltipText = $"A {SceneRoomCharacter.KindName(room.Kind)} for about {SceneLiveEconomics.Capacity(room)} people. {Phrase.Capitalize(room.Programming(year))}." };
		card.SetMeta("scouting_room_id", room.Id);
		PaperStyleBox Face(Color fill) {
			var style = PosterStock(fill, 0, 0, chosen ? 9 : 4, chosen ? accent : new Color(accent, .45f));
			if (chosen) { style.Border = accent; style.BorderWidth = 3; }
			return style;
		}
		card.AddThemeStyleboxOverride("normal", Face(chosen ? stock.Lightened(.12f) : stock));
		foreach (string state in new[] { "hover", "pressed", "hover_pressed" }) card.AddThemeStyleboxOverride(state, Face(stock.Lightened(.2f)));
		card.AddThemeStyleboxOverride("focus", new StyleBoxFlat { DrawCenter = false, BorderColor = CardPen,
			BorderWidthLeft = 3, BorderWidthRight = 3, BorderWidthTop = 3, BorderWidthBottom = 3 });
		if (!chosen) card.Pressed += () => {
			inlineVenueId = room.Id; inlineVenueDay = null;
			OfficeFoley.Play(this, "paper", -10f);
			RefreshKeepingScroll();
		};
		var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		row.AddThemeConstantOverride("separation", 9);
		card.AddChild(row);
		row.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		row.OffsetLeft = 12; row.OffsetRight = -9; row.OffsetTop = 8; row.OffsetBottom = -8;
		row.AddChild(new VenueIcon().Set(glyph, 44f, stock));
		var words = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore };
		words.AddThemeConstantOverride("separation", 2);
		row.AddChild(words);
		words.AddChild(PosterLine(room.Name, PaperTheme.Lettering(face), face == LetteringStyle.Script ? 23 : 17, Ink, false));
		words.AddChild(PosterLine(when, PaperTheme.TypedBold, 14, playing ? new Color("2f5a36") : accent, false));
		return card;
	}

	/// <summary>The picked venue: its poster, and beside it the picked night's sets, the room and its booker. The venue page
	/// that opens over other screens (<paramref name="narrow"/>) is the same sheet with less room beside the poster.</summary>
	private void ScoutingVenueSheet(PlayerDesk desk, SceneRoomProfile room, int selectedDay, Action<int> select, Action afterAction, Action refill, bool narrow = false) {
		var date = TimeManager.Instance.CurrentDate;
		var bills = LocalSceneRoomService.AnnouncedCalendar(room.PlaceId, date).Where(b => b.RoomId == room.Id).OrderBy(b => b.Day).ThenBy(b => b.StartHour).ToArray();
		// A page opens on a night that has something on it.
		if (bills.Length > 0 && bills.All(b => b.Day != selectedDay))
			selectedDay = (bills.FirstOrDefault(b => StillToCome(b, desk.SceneDay, desk.NowMinute)) ?? bills[0]).Day;
		var split = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		split.AddThemeConstantOverride("separation", narrow ? 18 : 28);
		// Room for the small posters' shadows above, and for the scroll bar at the side.
		var margin = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		margin.AddThemeConstantOverride("margin_top", narrow ? 0 : 8);
		margin.AddThemeConstantOverride("margin_right", 16);
		margin.AddChild(split);
		content.AddChild(margin);
		split.AddChild(BigPoster(desk, room, bills, selectedDay, select, narrow ? 440 : 560));
		var beside = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		beside.AddThemeConstantOverride("separation", 9);
		split.AddChild(beside);
		WithinScouting(beside, () => {
			PosterNight(desk, room, bills.Where(b => b.Day == selectedDay).ToArray(), selectedDay, afterAction, narrow);
			AboutTheRoom(desk, room, refill);
		});
	}

	private Control BigPoster(PlayerDesk desk, SceneRoomProfile room, IReadOnlyList<SceneBill> bills, int selectedDay, Action<int> select, float width) {
		var (glyph, face, stock, accent) = PosterPrint(room.Kind);
		int year = TimeManager.Instance.CurrentDate.year;
		var poster = new PanelContainer { Name = "VenuePoster", CustomMinimumSize = new Vector2(width, 0), SizeFlagsVertical = SizeFlags.ShrinkBegin };
		poster.AddThemeStyleboxOverride("panel", PosterStock(stock, 26, 20, 10, new Color(Ink, .75f)));
		var sheet = new VBoxContainer();
		sheet.AddThemeConstantOverride("separation", 7);
		poster.AddChild(sheet);

		var head = new HBoxContainer();
		head.AddThemeConstantOverride("separation", 16);
		sheet.AddChild(head);
		head.AddChild(new VenueIcon().Set(glyph, 88f, stock));
		var name = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
		name.AddThemeConstantOverride("separation", 0);
		head.AddChild(name);
		name.AddChild(PosterLine(room.Name, PaperTheme.Lettering(face), face == LetteringStyle.Script ? 46 : width < 500 ? 31 : 36, accent));
		name.AddChild(PosterLine(Phrase.Capitalize(room.Programming(year)), PaperTheme.SerifItalic, 17, Ink));
		sheet.AddChild(PosterRule(Ink, 4));

		if (bills.Count == 0) {
			sheet.AddChild(new Control { CustomMinimumSize = new Vector2(0, 40) });
			sheet.AddChild(PosterLine("No dates posted", PaperTheme.Lettering(LetteringStyle.Slab), 24, Ink));
			sheet.AddChild(PosterLine("The booker hasn't put anything up for this week or next.", PaperTheme.SerifItalic, 17, Ink));
			sheet.AddChild(new Control { CustomMinimumSize = new Vector2(0, 40) });
		}
		foreach (var night in bills.GroupBy(b => b.Day)) {
			sheet.AddChild(PosterDate(desk, night.Key, night.ToArray(), night.Key == selectedDay, accent, stock, select));
			sheet.AddChild(PosterRule(new Color(Ink, .4f), 2));
		}

		var foot = new HBoxContainer();
		sheet.AddChild(foot);
		foreach (string line in new[] { $"{Hour12(room.OpenHour)} to {Hour12(room.CloseHour)}", $"Holds about {SceneLiveEconomics.Capacity(room)}", CoverText(SceneLiveEconomics.Admission(room, year)) })
			foot.AddChild(PosterLine(line, PaperTheme.TypedBold, 15, Ink));
		foreach (var label in foot.GetChildren().OfType<Label>()) label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		return poster;
	}

	/// <summary>One date on the poster: the day in a solid block, the closing act large and whoever goes on before them under it.
	/// The night you're reading is ringed in pencil.</summary>
	private Control PosterDate(PlayerDesk desk, int day, IReadOnlyList<SceneBill> bills, bool chosen, Color accent, Color stock, Action<int> select) {
		int today = desk.SceneDay, now = desk.NowMinute;
		bool cancelled = bills.All(b => b.Status == SceneBillStatus.Cancelled), over = !cancelled && !bills.Any(b => StillToCome(b, today, now));
		bool playing = day == today && bills.Any(b => StillToCome(b, today, now) && b.StartHour * 60 <= now);
		var date = LocalSceneRoomService.Date(day);
		var slots = bills.SelectMany(b => b.Appearances.Select(a => (Slot: a, Off: b.Status == SceneBillStatus.Cancelled || a.Status == SceneBillStatus.Cancelled)))
			.OrderByDescending(a => a.Slot.StartHour).ToArray();
		string Act(SceneAppearance slot) => ArtistManager.Instance.GetArtist(slot.ArtistId)?.stageName ?? "To be announced";

		var holder = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		holder.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
		var pick = new Button { MouseDefaultCursorShape = CursorShape.PointingHand,
			AccessibilityName = $"{date.ToHeadlineString()}: {string.Join(", ", slots.Select(s => Act(s.Slot)))}" };
		pick.SetMeta("scouting_day", day);
		StyleBoxFlat Wash(float alpha) => new() { BgColor = new Color(1, 1, 1, alpha) };
		pick.AddThemeStyleboxOverride("normal", chosen ? Wash(.22f) : new StyleBoxEmpty());
		foreach (string state in new[] { "hover", "pressed", "hover_pressed" }) pick.AddThemeStyleboxOverride(state, Wash(.32f));
		pick.AddThemeStyleboxOverride("focus", new StyleBoxFlat { DrawCenter = false, BorderColor = CardPen,
			BorderWidthLeft = 2, BorderWidthRight = 2, BorderWidthTop = 2, BorderWidthBottom = 2 });
		pick.Pressed += () => { OfficeFoley.Play(this, "paper", -14f); select(day); };
		holder.AddChild(pick);

		Color ink = over || cancelled ? new Color(Ink, .5f) : Ink;
		var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		row.AddThemeConstantOverride("separation", 15);
		holder.AddChild(row);
		var stamp = new PanelContainer { CustomMinimumSize = new Vector2(68, 64), SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
		stamp.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = over || cancelled ? stock.Darkened(.35f) : accent });
		row.AddChild(stamp);
		var block = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore };
		block.AddThemeConstantOverride("separation", -6);
		stamp.AddChild(block);
		block.AddChild(PosterLine($"{date.DayName[..3]}, {date.ShortMonthName}".ToUpperInvariant(), PaperTheme.SansBold, 11, stock.Lightened(.35f)));
		block.AddChild(PosterLine(date.day.ToString(), PaperTheme.Lettering(LetteringStyle.HeavySlab), 30, stock.Lightened(.35f)));
		if (chosen) stamp.Draw += () => stamp.DrawStyleBox(PenLineStyle.Make(new Color("2f3440"), ring: true), new Rect2(Vector2.Zero, stamp.Size).Grow(7));

		var acts = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
		acts.AddThemeConstantOverride("separation", 0);
		row.AddChild(acts);
		for (int i = 0; i < slots.Length; i++) {
			var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
			line.AddThemeConstantOverride("separation", 10);
			acts.AddChild(line);
			var name = PosterLine(Act(slots[i].Slot), i == 0 ? PaperTheme.Lettering(LetteringStyle.Slab) : PaperTheme.SerifBold, i == 0 ? 21 : 17,
				slots[i].Off ? new Color(Ink, .5f) : ink, false);
			name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
			name.AutowrapMode = TextServer.AutowrapMode.Off;
			name.ClipText = true;
			name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
			if (slots[i].Off) name.Draw += () => name.DrawLine(new Vector2(0, name.Size.Y * .55f),
				new Vector2(Mathf.Min(name.Size.X, name.GetThemeFont("font").GetStringSize(name.Text, fontSize: name.GetThemeFontSize("font_size")).X), name.Size.Y * .52f), RubberStamp.Red, 2.4f, true);
			line.AddChild(name);
			// Today's row gives its edge to the TODAY strip; the night beside the poster says where they're from.
			if (day != today && !slots[i].Off && slots[i].Slot.Visitor == true && LocalSceneRoomService.StopAt(slots[i].Slot.ArtistId, SceneRoomCatalog.Get(bills[0].RoomId)?.PlaceId, day) is { } visit) {
				var from = PosterLine("from " + PlayerDesk.TourTown(visit.Tour.HomeId), PaperTheme.SerifItalic, 14, ink, false);
				from.AutowrapMode = TextServer.AutowrapMode.Off;
				from.SizeFlagsVertical = SizeFlags.ShrinkCenter;
				line.AddChild(from);
			}
			var hour = PosterLine(Hour12(slots[i].Slot.StartHour), PaperTheme.TypedBold, 14, ink, false);
			hour.AutowrapMode = TextServer.AutowrapMode.Off;
			hour.SizeFlagsVertical = SizeFlags.ShrinkCenter;
			line.AddChild(hour);
		}
		// The printer's paste-over strip, for what changed since the poster went up.
		string strip = cancelled ? "CANCELLED" : playing ? "ON NOW" : over ? "OVER" : day == today ? "TODAY" : null;
		if (strip != null) {
			var pasted = PosterLine(strip, PaperTheme.SansBold, 12, new Color("fbf4df"));
			pasted.AutowrapMode = TextServer.AutowrapMode.Off;
			pasted.SizeFlagsVertical = SizeFlags.ShrinkCenter;
			pasted.AddThemeStyleboxOverride("normal", new StyleBoxFlat { BgColor = cancelled ? RubberStamp.Red : over ? new Color("6e6450") : playing ? new Color("2f5a36") : Ink,
				ContentMarginLeft = 8, ContentMarginRight = 8, ContentMarginTop = 3, ContentMarginBottom = 3 });
			row.AddChild(pasted);
		}
		return holder;
	}

	/// <summary>The picked night's sets, with the button to go.</summary>
	private void PosterNight(PlayerDesk desk, SceneRoomProfile room, IReadOnlyList<SceneBill> bills, int day, Action afterAction, bool narrow) {
		if (bills.Count == 0) return;
		var date = LocalSceneRoomService.Date(day);
		ScoutingText($"{date.DayName}, {date.ToHeadlineString()}", 23, ScoutingVenueInk, PaperTheme.SerifBold);
		PressRule(2, .4f);
		int today = desk.SceneDay, now = desk.NowMinute;
		bool alone = bills.Sum(b => b.Appearances.Count) == 1;
		foreach (var bill in bills) foreach (var slot in bill.Appearances) {
			string eventId = ScenePerformanceService.EventId(bill, slot), act = ArtistManager.Instance.GetArtist(slot.ArtistId)?.stageName;
			bool playing = bill.Day == today && slot.StartHour * 60 <= now && slot.EndHour * 60 > now;
			bool future = bill.Day > today || bill.Day == today && slot.StartHour * 60 > now;
			string gone = bill.Status == SceneBillStatus.Cancelled || slot.Status == SceneBillStatus.Cancelled ? "cancelled"
				: desk.ScoutingDossiers.Any(d => d.Observations.Any(o => o.EventId == eventId && o.Kind == ScoutingEvidenceKind.Performance)) ? "you heard this set"
				: !future && !playing || bill.Status != SceneBillStatus.Scheduled || slot.Status != SceneBillStatus.Scheduled ? "over"
				: slot.EndHour * 60 > desk.VenueStopMinute(room, bill) ? "too late for your working day" : null;
			if (gone != null) {
				ScoutingText($"{Hour12(slot.StartHour)}  {act ?? "To be announced"}: {gone}.", 17, Heard, PaperTheme.SerifItalic);
				PressRule(2, 0.18f);
				continue;
			}
			float admission = bill.Day == today ? desk.AdmissionForVisit(bill, room, now) : SceneLiveEconomics.Admission(room, bill.Year);
			var option = new ScoutingOpportunity { BillId = bill.Id, EventId = eventId, ArtistId = slot.ArtistId, ArtistName = act,
				RoomId = room.Id, RoomName = room.Name, CityId = room.PlaceId, Day = bill.Day, StartMinute = slot.StartHour * 60, EndMinute = slot.EndHour * 60,
				Playing = playing, WaitingMinutes = Math.Max(0, slot.StartHour * 60 - (bill.Day == today ? now : TimeManager.Instance.WorkdayStartHour * 60)),
				ListeningMinutes = slot.EndHour * 60 - (playing ? now : slot.StartHour * 60), Admission = admission };
			ScoutingSetPreview(desk, option, afterAction: afterAction, linkVenue: false, compact: narrow, alone: alone, atRoom: true);
			PressRule(2, 0.18f);
			if (playing) ScoutingListenerControls(desk, bill, eventId);
		}
	}

	/// <summary>The room, the way there, and its booker.</summary>
	private void AboutTheRoom(PlayerDesk desk, SceneRoomProfile room, Action refill) {
		var date = TimeManager.Instance.CurrentDate;
		string scene = LocalScenePersistenceService.SceneIdFor(desk.CurrentCityId);
		bool here = desk.IsAtSceneRoom(room.Id), inTown = room.PlaceId == scene;
		string article = SceneRoomCharacter.KindName(room.Kind);
		ScoutingText($"A {article}", 19, ScoutingVenueInk, PaperTheme.SerifBold);
		ScoutingText(SceneRoomCharacter.Crowd(room.Kind) + " " + SceneRoomCharacter.HearingText(room.Kind), 16, Ink, PaperTheme.Serif)
			.TooltipText = SceneRoomCharacter.Talk(room.Kind);
		if (here && SceneRoomCharacter.SeparateSeatingSeen(room, date) is string seen) ScoutingText(seen, 16, Ink, PaperTheme.Serif);
		if (desk.ShowsFatigue && SceneRoomCatalog.HasNightHours(room, DayOfWeek.Saturday)) ScoutingText("Some bills here run late.", 16, Heard, PaperTheme.SerifItalic);

		var actions = new HFlowContainer();
		actions.AddThemeConstantOverride("h_separation", 8);
		actions.AddThemeConstantOverride("v_separation", 6);
		// Where you are (playtest 2026-11-05: introducing yourself here used to work from anywhere in town).
		string presentId = desk.PresentRoomId;
		bool known = desk.KnowsSceneBooker(room.Id);
		string booker = known ? $"{room.ContactName} books it, and knows its acts and dates." : "You haven't met the booker yet.";
		string where = here ? "You're here." : !inTown ? "It's in another town."
			: presentId != null ? $"You're at {SceneRoomCatalog.Get(presentId)?.Name}, so you'd have to go over to talk." : "You'd have to go over to talk.";
		ScoutingText($"{booker} {where}", 16, here ? new Color("42624a") : Ink, PaperTheme.Serif);
		content.AddChild(actions);
		if (!here && inTown) {
			var go = ScoutingSmallButton($"GO HERE ({desk.SceneRoomTravelMinutes(room.Id)} min)");
			go.Disabled = !desk.CanGoToSceneRoom(room.Id, out string goWhy);
			go.TooltipText = go.Disabled ? goWhy : "Travel to this venue. Hearing or waiting for a set here includes the trip.";
			go.Pressed += () => Act(() => { bool ok = desk.GoToSceneRoom(room.Id, out string result); Say(result, ok); refill(); return ok; });
			actions.AddChild(go);
		}
		var meet = ScoutingSmallButton(known ? $"ASK FOR A TIP ({PlayerDesk.BookerTipMinutes} min)" : "INTRODUCE YOURSELF (15 min)");
		if (known) {
			string away = desk.NotAtRoomReason(room);
			meet.Disabled = away != null || desk.NowMinute < room.OpenHour * 60 ||
				desk.NowMinute + PlayerDesk.BookerTipMinutes > desk.RoomCloseHour(room) * 60 || !TimeManager.Instance.CanAffordMinutes(PlayerDesk.BookerTipMinutes);
			meet.TooltipText = "No fee. Ask which announced set is worth hearing. A tip isn't the same as hearing them yourself.";
			GreyWhy(meet, away ?? "The booker is in during the venue's hours, and you need a quarter of an hour left in your day.");
			meet.Pressed += () => Act(() => { bool ok = desk.AskSceneBooker(room.Id, out string result); Say(result, ok); refill(); return ok; });
		} else {
			meet.Disabled = !desk.CanIntroduceSceneBooker(room.Id, out string reason);
			meet.TooltipText = meet.Disabled ? reason : "No fee. Meet the venue's booker and add them to your Rolodex.";
			meet.Pressed += () => Act(() => { bool ok = desk.IntroduceSceneBooker(room.Id, out string result); Say(result, ok); refill(); return ok; });
		}
		actions.AddChild(meet);
		if (!LocalScenes.Institutions || !room.IsPerformance) return;
		var toggle = ScoutingSmallButton("SUPPORT THIS VENUE");
		actions.AddChild(toggle);
		var support = new VBoxContainer { Visible = false, SizeFlagsHorizontal = SizeFlags.ExpandFill };
		content.AddChild(support);
		toggle.Pressed += () => support.Visible = !support.Visible;
		WithinScouting(support, () => {
			var program = SceneEcosystemService.Programs.FirstOrDefault(p => p.RoomId == room.Id && p.ThroughDay >= LocalSceneRoomService.Day(date));
			if (program != null) { Body($"Funded program: {LocalSceneRoomService.Date(program.StartDay).ToHeadlineString()}–{LocalSceneRoomService.Date(program.ThroughDay).ToHeadlineString()}."); return; }
			var fund = ScoutingSmallButton($"FUND 13-WEEK PROGRAM ({Money(SceneEcosystemService.ProgramCost)})");
			fund.TooltipText = "One extra set per performance night, starting in two weeks. Paid upfront; your operating reserve must remain.";
			fund.Pressed += () => Act(() => { bool ok = desk.FundSceneProgram(room.Id, out string result); Say(result, ok); refill(); return ok; });
			content.AddChild(fund);
		});
	}
}
