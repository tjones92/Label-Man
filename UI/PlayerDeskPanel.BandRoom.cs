using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// THE BAND ROOM tab (SimTools/BandMemberSimulationDirective.md Part B): who's waiting to see you, the scene
/// when you see them, and a card for every member of every act. Reads and calls <see cref="PlayerDesk"/> only.
/// The scene renders exactly like a Rolodex call -- same transcript, same option buttons, same voice colours --
/// because it IS the same grammar.
///
/// On the page, the people waiting are appointment slips with a publicity photo clipped on; each act is a manila
/// personnel file with one card per member, and the act-level bookings (the road, a writing session, a session
/// player) are a printed booking order on the label's own letterhead, as the Office and Distribution pages are.
/// </summary>
public partial class PlayerDeskPanel {
	// Band Room page state survives Refresh() like the other page state.
	private string writingFirstId, writingSecondId;
	private readonly Dictionary<string, string> sessionPlayerPick = new();

	private void PageBandRoom() {
		PlayerDesk desk = PlayerDesk.Instance;
		PlayerDesk.BandRoomLive live = desk.ActiveVisit;
		if (live != null) { RenderBandVisit(desk, live); return; }

		Heading("THE BAND ROOM");
		if (!BandLife.RosterChurn) {
			Body("Nobody is waiting to see you.");
			return;
		}
		Body("Who's waiting to see you, and how everyone in your acts is getting on. What you do in here changes " +
			"who stays, who writes, and who walks.");

		var visits = desk.PendingVisits();
		Heading(visits.Count == 0 ? "NOBODY'S WAITING" : $"WAITING TO SEE YOU ({visits.Count})");
		if (visits.Count == 0) Body("The outer office is empty. Enjoy it.");
		foreach (BandVisit visit in visits) content.AddChild(VisitSlip(desk, visit));

		foreach (SimulatedArtist act in desk.Roster.ToList()) RenderActBandCards(desk, act);
	}

	/// <summary>A member's photo for the band pages: a glossy on a slip or card, color when they're in the room.</summary>
	private static PortraitPhoto MemberPhoto(SimulatedArtist act, Musician member, Vector2 size, bool inTheRoom = false) {
		var photo = new PortraitPhoto();
		if (act == null || member == null) return photo.Set(Array.Empty<PortraitSitter>(), size, PhotoFinish.Glossy);
		string id = member.personId ?? member.FullName;
		return inTheRoom ? photo.Set(Portraits.Member(act, member), size, PhotoFinish.Color, null, Portraits.Backdrop(id))
			: photo.Set(Portraits.Member(act, member), size, PhotoFinish.Glossy, id);
	}

	/// <summary>An appointment slip: the member's photo, who and what in the typewriter, a stamp when it cannot wait, and
	/// the button that sends them in.</summary>
	private Control VisitSlip(PlayerDesk desk, BandVisit visit) {
		SimulatedArtist act = ArtistManager.Instance?.GetArtist(visit.artistId);
		Musician member = act == null ? null : act.members.FirstOrDefault(x => x.personId == visit.personId)
			?? PersonPool.Get(visit.personId)?.person ?? ArtistManager.Instance?.GetMusician(visit.personId);
		bool urgent = visit.kind is BandVisitKind.Death or BandVisitKind.Ultimatum or BandVisitKind.Departure;

		var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		var paper = PaperStyleBox.Sheet(new Color("f3ebd0"), 18, 10, 8);
		paper.HeaderRule = 46f;
		card.AddThemeStyleboxOverride("panel", paper);
		var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		row.AddThemeConstantOverride("separation", 16);
		card.AddChild(row);
		row.AddChild(MemberPhoto(act, member, new Vector2(70, 88)));

		var text = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
		text.AddThemeConstantOverride("separation", 4);
		row.AddChild(text);
		var name = new Label { Text = $"{act?.stageName ?? "?"}", ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, CustomMinimumSize = new Vector2(0, 30) };
		name.AddThemeFontOverride("font", PaperTheme.Elite);
		name.AddThemeFontSizeOverride("font_size", 22);
		name.AddThemeColorOverride("font_color", Ink);
		text.AddChild(name);
		var headline = new Label { Text = VisitHeadline(desk, visit), AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill };
		headline.AddThemeFontOverride("font", PaperTheme.Serif);
		headline.AddThemeFontSizeOverride("font_size", 17);
		headline.AddThemeColorOverride("font_color", urgent ? Rust : Ink);
		text.AddChild(headline);

		if (urgent && visit.kind != BandVisitKind.Death)
			row.AddChild(new RubberStamp().Set(visit.kind == BandVisitKind.Ultimatum ? "Ultimatum" : "Walked out", RubberStamp.Red, -0.12f, 14));
		string captured = visit.visitId;
		var see = Btn(visit.kind == BandVisitKind.Death ? "TAKE THE CALL" : visit.kind is BandVisitKind.AffairSecret or BandVisitKind.SubstanceRead ? "THINK IT OVER" : "SEE THEM");
		see.CustomMinimumSize = new Vector2(160, 38);
		see.SizeFlagsVertical = SizeFlags.ShrinkCenter;
		see.Pressed += () => { desk.OpenVisit(captured, out string msg); Say(msg); Refresh(); };
		row.AddChild(see);
		return card;
	}

	private static string VisitHeadline(PlayerDesk desk, BandVisit v) {
		SimulatedArtist a = ArtistManager.Instance?.GetArtist(v.artistId);
		Musician m = a?.members.FirstOrDefault(x => x.personId == v.personId) ?? PersonPool.Get(v.personId)?.person ?? ArtistManager.Instance?.GetMusician(v.personId);
		string name = m?.firstName ?? "Someone";
		return v.kind switch {
			BandVisitKind.Grievance => $"{name} wants a word about {PlayerDesk.CauseWord(v.cause)}.",
			BandVisitKind.Ultimatum => $"{name} has an ultimatum about {PlayerDesk.CauseWord(v.cause)}.",
			BandVisitKind.Request => v.request switch {
				BandRequest.SongOnRecord => $"{name} wants a song on the next record.",
				BandRequest.SoloSingle => $"{name} wants to cut one under their own name.",
				BandRequest.Advance => $"{name} needs money.",
				BandRequest.OffTheRoad => $"{name} wants off the road.",
				_ => $"{name} has a request."
			},
			BandVisitKind.FirstHit => $"There's a hit, and {name} wants to talk about the credits.",
			BandVisitKind.LifeEvent => v.lifeEvent switch {
				"drafted" => $"{name} has been drafted.", "marriage" => $"{name} got married.",
				"studio-only" => $"{name} is coming off the road.", _ => $"News about {name}."
			},
			BandVisitKind.Death => $"The phone. It's about {name}.",
			BandVisitKind.AffairSecret => $"You've heard something about {name}.",
			BandVisitKind.AffairDiscovered => $"{name} found out.",
			BandVisitKind.Departure => $"{name} is gone. Who replaces them?",
			BandVisitKind.SubstanceRead => $"Something isn't right with {name}.",
			BandVisitKind.MatterConfront => PlayerDesk.MatterHeadline(v, name),
			_ => $"{name} came by."
		};
	}

	private void RenderBandVisit(PlayerDesk desk, PlayerDesk.BandRoomLive live) {
		BandRoomContext c = live.ctx;
		// Who is in the room: the photo, the name typed, the act on a rubric under it.
		var who = new HBoxContainer();
		who.AddThemeConstantOverride("separation", 16);
		who.AddChild(MemberPhoto(c.artist, c.member, new Vector2(112, 140), live.visit.kind is not (BandVisitKind.Death or BandVisitKind.Departure or BandVisitKind.AffairSecret)));
		var names = new VBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
		names.AddThemeConstantOverride("separation", 2);
		who.AddChild(names);
		var memberName = new Label { Text = c.member.FullName };
		memberName.AddThemeFontOverride("font", PaperTheme.Elite);
		memberName.AddThemeFontSizeOverride("font_size", 30);
		memberName.AddThemeColorOverride("font_color", Ink);
		names.AddChild(memberName);
		var actLine = new Label { Text = $"{c.artist.stageName.ToUpperInvariant()}  •  {KindWord(c.constitution).ToUpperInvariant()}" };
		actLine.AddThemeFontOverride("font", PaperTheme.SansSemiBold);
		actLine.AddThemeFontSizeOverride("font_size", 14);
		actLine.AddThemeColorOverride("font_color", Rust);
		names.AddChild(actLine);
		content.AddChild(who);
		content.AddChild(new ColorRect { Color = new Color(Ink, 0.8f), CustomMinimumSize = new Vector2(0, 2), MouseFilter = MouseFilterEnum.Ignore });

		RenderBandTranscript(live);
		switch (live.stage) {
			case CallStage.Open:
				Heading("WHAT DO YOU DO");
				foreach (PlayerDesk.BandOption opt in desk.VisitOptions(live))
					RenderBandOption(opt, () => { desk.ChooseBandVerb(live, opt, out string msg); Say(msg); Refresh(); });
				var later = Btn("NOT NOW");
				later.Pressed += () => { desk.CloseVisit(); Refresh(); };
				content.AddChild(later);
				break;
			case CallStage.Pushback:
				Heading("HOW DO YOU ANSWER THAT");
				foreach (PlayerDesk.BandOption opt in desk.BandCounterOptions(live))
					RenderBandOption(opt, () => { desk.PlayBandCounter(live, opt, out string msg); Say(msg); Refresh(); });
				break;
			default:
				var done = Btn("BACK TO THE BAND ROOM");
				done.CustomMinimumSize = new Vector2(260, 40);
				done.Pressed += () => { desk.CloseVisit(); Refresh(); };
				content.AddChild(done);
				break;
		}
	}

	private void RenderBandTranscript(PlayerDesk.BandRoomLive live) {
		var call = new RolodexCall();
		call.transcript.AddRange(live.transcript);
		RenderTranscript(call);
	}

	private void RenderBandOption(PlayerDesk.BandOption opt, Action onPressed) =>
		RenderOption(new CallOption {
			label = opt.label + (opt.cash > 0f && !opt.label.Contains('$') ? $"  (${opt.cash:N0})" : ""),
			subLabel = opt.subLabel, voice = opt.voice, isBluff = opt.isBluff, enabled = opt.enabled, disabledReason = opt.disabledReason
		}, onPressed);

	/// <summary>The act's personnel file (§5.5): every member's read, grudges, partner, stage and life -- in words, never
	/// numbers -- then the booking order for the act-level work the player books: residency, tour, a writing session, a
	/// session player, a label cut-in.</summary>
	private void RenderActBandCards(PlayerDesk desk, SimulatedArtist act) {
		string morale = act.morale > 0.08f ? "in good spirits" : act.morale < -0.10f ? "low" : "steady";
		LineupConstitution kind = BandLifeService.ConstitutionOf(act);

		// The folder: manila, the act's name typed on the tab (the one coffee ring is on the desk page itself).
		var folder = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		folder.AddThemeStyleboxOverride("panel", PaperStyleBox.Sheet(new Color("dcc088"), 22, 16, 12, new Color("70552c"))
			.Decorated(clip: false, ring: false, seed: (int)(Portraits.Hash(act.artistId ?? act.stageName) % 97u)));
		var file = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		file.AddThemeConstantOverride("separation", 8);
		folder.AddChild(file);
		content.AddChild(folder);

		var head = new HBoxContainer();
		head.AddThemeConstantOverride("separation", 14);
		file.AddChild(head);
		var title = new Label { Text = act.stageName, SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true, TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis };
		title.AddThemeFontOverride("font", PaperTheme.Elite);
		title.AddThemeFontSizeOverride("font_size", 30);
		title.AddThemeColorOverride("font_color", Ink);
		head.AddChild(title);
		if (act.morale > 0.08f) head.AddChild(new RubberStamp().Set("Good spirits", new Color("2f6b2a"), -0.07f, 13));
		else if (act.morale < -0.10f) head.AddChild(new RubberStamp().Set("Low spirits", RubberStamp.Red, 0.06f, 13));
		var rubric = new Label {
			Text = $"{KindWord(kind).ToUpperInvariant()}  •  SPIRITS {morale.ToUpperInvariant()}" +
				(act.alumni?.Count > 0 ? $"  •  FORMERLY WITH THEM: {string.Join(", ", act.alumni.TakeLast(3).Select(r => r.name)).ToUpperInvariant()}" : ""),
			AutowrapMode = TextServer.AutowrapMode.WordSmart
		};
		rubric.AddThemeFontOverride("font", PaperTheme.SansSemiBold);
		rubric.AddThemeFontSizeOverride("font_size", 13);
		rubric.AddThemeColorOverride("font_color", Rust);
		file.AddChild(rubric);
		file.AddChild(new ColorRect { Color = new Color(Rust, 0.5f), CustomMinimumSize = new Vector2(0, 1), MouseFilter = MouseFilterEnum.Ignore });

		foreach (PlayerDesk.MemberCard card in desk.MemberCards(act)) file.AddChild(MemberRow(act, card));

		PlayerDesk.RoadBooking booking = desk.RoadBookingFor(act.artistId);
		var notes = new List<string>();
		if (booking != null && (booking.WeeksRemaining > 0 || booking.TimeOffUntilWeek >= 0))
			notes.Add($"This year: {booking.ResidencyWeeks} weeks' residency, {booking.TourWeeks} on the road, {booking.WeeksRemaining} still to play" +
				(booking.TimeOffUntilWeek >= (ChartManager.Instance?.GetCurrentChartWeek() ?? 0) ? " — on a break right now." : "."));
		if (desk.CutInSongsLeft(act.artistId) > 0) notes.Add($"The label is cut in on the next {Plural.Of(desk.CutInSongsLeft(act.artistId), "original")}.");
		string promised = desk.PromisedCreditFor(act.artistId);
		if (promised != null) notes.Add($"You promised {act.members.FirstOrDefault(m => m.personId == promised)?.firstName ?? "someone"} a song on the next record.");
		PlayerDesk.SessionPlayerBooking sp = desk.SessionPlayerFor(act.artistId);
		if (sp != null) notes.Add($"{sp.Name} sits in at the next session (${sp.Fee:N0}).");
		foreach (string note in notes) {
			var line = new Label { Text = "▸ " + note, AutowrapMode = TextServer.AutowrapMode.WordSmart };
			line.AddThemeFontOverride("font", PaperTheme.Typed);
			line.AddThemeFontSizeOverride("font_size", 15);
			line.AddThemeColorOverride("font_color", Ink);
			file.AddChild(line);
		}

		RenderBookingOrder(desk, act);
	}

	/// <summary>One member of the act, on an index card clipped into the folder: photo, name typed, the read in words,
	/// and a stamp when they have put the label on notice.</summary>
	private Control MemberRow(SimulatedArtist act, PlayerDesk.MemberCard card) {
		bool notice = card.Member.departureStage == DepartureStage.Ultimatum;
		var panel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		var paper = PaperStyleBox.Sheet(new Color("f3ebd0"), 14, 10, 6);
		paper.Burn = 0.7f;
		panel.AddThemeStyleboxOverride("panel", paper);
		var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		row.AddThemeConstantOverride("separation", 14);
		panel.AddChild(row);
		row.AddChild(MemberPhoto(act, card.Member, new Vector2(64, 80)));

		var text = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		text.AddThemeConstantOverride("separation", 2);
		row.AddChild(text);
		Label Line(string value, Font font, int size, Color colour) {
			var label = new Label { Text = value, AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill };
			label.AddThemeFontOverride("font", font);
			label.AddThemeFontSizeOverride("font_size", size);
			label.AddThemeColorOverride("font_color", colour);
			return label;
		}
		text.AddChild(Line(card.Line.Replace(" -- ", " — "), PaperTheme.Elite, 19, Ink));
		text.AddChild(Line(card.Personality, PaperTheme.SerifItalic, 16, new Color("4a3f2f")));
		text.AddChild(Line(card.Stage + TrustWord(card.Trust), PaperTheme.Serif, 16, notice ? Rust : Ink));
		var more = new List<string>();
		if (card.NotSpeakingTo != null) more.Add(card.NotSpeakingTo);
		if (card.Partner != null) more.Add(card.Partner.Trim());
		if (card.Life != null) more.Add(card.Life.Substring(0, 1).ToUpperInvariant() + card.Life[1..]);
		foreach (string extra in more) text.AddChild(Line(extra, PaperTheme.Serif, 15, PaperTheme.Rust));

		if (notice) row.AddChild(new RubberStamp().Set("On notice", RubberStamp.Red, -0.1f, 13));
		return panel;
	}

	/// <summary>A line of text on a printed form: in ink, since the default is white.</summary>
	private static Label FormLine(string text) {
		var label = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart };
		label.AddThemeColorOverride("font_color", PaperTheme.Ink);
		return label;
	}

	/// <summary>The act's bookings, as a printed order on the label's letterhead: the road, then the studio.</summary>
	private void RenderBookingOrder(PlayerDesk desk, SimulatedArtist act) {
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		WorkOrder.Form form = HouseForm(desk.Label, $"Booking order — {act.stageName}", WorkOrder.Serial($"band:{act.artistId}:{week / 13}"));
		content.AddChild(form.Sheet);
		VBoxContainer order = form.Body;
		SimulatedArtist captured = act;

		if (LocalScenes.Relocation) {
			order.AddChild(WorkOrder.Section("Working base"));
			order.AddChild(FormLine($"Hometown: {ScenePlaceRegistry.Get(act.geography?.originPlaceId)?.Name ?? "unknown"} · Base: {ScenePlaceRegistry.Get(act.geography?.basePlaceId)?.Name ?? "unknown"}"));
			var pending = SceneEcosystemService.Moves.FirstOrDefault(m => m.ArtistId == act.artistId && m.Status == SceneMoveStatus.Planned);
			if (pending != null) order.AddChild(FormLine($"Move arranged to {ScenePlaceRegistry.Get(pending.ToPlaceId)?.Name}; arrival {LocalSceneRoomService.Date(pending.ArrivalDay).ToHeadlineString()}."));
			else foreach (var program in SceneEcosystemService.Programs.Where(p => p.SponsorId == desk.Label.labelId && p.ThroughDay >= LocalSceneRoomService.Day(TimeManager.Instance.CurrentDate) + 28)) {
				var room = SceneRoomCatalog.Get(program.RoomId);
				bool route = ScenePlaceRegistry.TryDomesticRoadMiles(act.geography?.basePlaceId, room.PlaceId, out double miles) && miles > 0 && miles <= SceneDynamicsMobility.MaximumRoadMiles;
				float cost = route ? (float)(100 * act.members.Count(m => m.isActive && m.lifeState == MemberLifeState.Active) + .5 * miles) : 0;
				var move = Btn($"PROPOSE FUNDED MOVE TO {ScenePlaceRegistry.Get(room.PlaceId).Name.ToUpperInvariant()}  ({(route ? Money(cost) : "ROUTE UNAVAILABLE")})");
				move.Disabled = !route;
				move.TooltipText = "Needs unanimous member agreement, suitable work and no existing engagements. If everyone agrees, the displayed travel and temporary housing cost is paid upfront and the move is arranged.";
				GreyWhy(move, "There is no way to get them there at the moment.");
				string programId = program.Id;
				move.Pressed += () => Act(() => { bool ok = desk.RelocateAct(captured.artistId, programId, out string result); Say(result, ok); return ok; });
				order.AddChild(move);
			}
		}

		order.AddChild(WorkOrder.Section("The road"));
		var road = new HBoxContainer();
		road.AddThemeConstantOverride("separation", 10);
		var residency = Btn("BOOK A RESIDENCY (8 wks)");
		residency.Pressed += () => Act(() => { desk.BookRoad(captured, 8, 0, out string m); Say(m); return true; });
		road.AddChild(residency);
		residency.TooltipText = $"A booker's yes at a room they've played: {PlayerDesk.ResidencyNightsPerWeek} dated nights a week. The door is the band's; the label takes {LocalSceneRoomService.BookingCommissionRate:P0} of each night played.";
		var tour = Btn("BOOK A TOUR (4 wks)");
		tour.TooltipText = "Weeks on the road: miles, wear and a little momentum. The money is the band's; the label books no dates it can bill.";
		tour.Pressed += () => Act(() => { desk.BookRoad(captured, 0, 4, out string m); Say(m); return true; });
		if (BandLife.RealTours) tour.QueueFree(); else road.AddChild(tour);
		var cut = Btn("CUT THE LABEL IN");
		string cutBlock = desk.CutInBlock(act);
		cut.Disabled = cutBlock != null || desk.CutInSongsLeft(act.artistId) > 0;
		GreyWhy(cut, cutBlock ?? $"The label is already cut in on their next {Plural.Of(desk.CutInSongsLeft(act.artistId), "song")}.");
		cut.Pressed += () => OpenScheme(desk, desk.NameOffer(captured), () => (desk.CutInOnSongs(captured, out string m), m));
		road.AddChild(cut);
		order.AddChild(road);
		BuildTours(order, desk, act);
		if (BandLife.LateSixties) BuildLabelMachine(order, desk, act);
		if (BandLife.ShowsInTown) BuildShowsInTown(order, desk, act);

		var members = act.members.Where(m => m.isActive).ToList();
		if (members.Count == 0) return;
		BuildRehearsalRoom(order, desk, act, members);

		// A writing session: two members, or one member and a staff writer.
		order.AddChild(WorkOrder.Section("The studio"));
		var write = new HBoxContainer();
		write.AddThemeConstantOverride("separation", 12);
		OptionButton first = Option(), second = Option();
		first.AddItem("(writer)");
		second.AddItem("a staff writer");
		foreach (Musician m in members) { first.AddItem(m.FullName); second.AddItem(m.FullName); }
		first.Selected = Math.Max(0, members.FindIndex(m => m.personId == writingFirstId) + 1);
		second.Selected = Math.Max(0, members.FindIndex(m => m.personId == writingSecondId) + 1);
		first.ItemSelected += i => writingFirstId = i <= 0 ? null : members[(int)i - 1].personId;
		second.ItemSelected += i => writingSecondId = i <= 0 ? null : members[(int)i - 1].personId;
		write.AddChild(WorkOrder.Field("Writing session — writer", first, 200f));
		write.AddChild(WorkOrder.Field("With", second, 200f));
		var book = Btn($"BOOK IT ({PlayerDesk.WritingSessionHours}h)");
		book.SizeFlagsVertical = SizeFlags.ShrinkEnd;
		book.Pressed += () => Act(() => {
			Musician a = members.FirstOrDefault(m => m.personId == writingFirstId);
			Musician b = members.FirstOrDefault(m => m.personId == writingSecondId);
			desk.BookWritingSession(captured, a, b, b == null, out string msg);
			Say(msg);
			return true;
		});
		write.AddChild(book);
		order.AddChild(write);

		// A session player in place of one member, at the next date in the studio.
		if (members.Count > 1) {
			var session = new HBoxContainer();
			session.AddThemeConstantOverride("separation", 12);
			OptionButton who = Option();
			foreach (Musician m in members) who.AddItem($"{m.firstName} ({PlayerDesk.RoleWord(m.primaryRole)})");
			sessionPlayerPick.TryGetValue(act.artistId, out string picked);
			who.Selected = Math.Max(0, members.FindIndex(m => m.personId == picked));
			who.ItemSelected += i => sessionPlayerPick[captured.artistId] = members[(int)i].personId;
			session.AddChild(WorkOrder.Field("Session player in place of", who, 260f));
			var hire = Btn("HIRE FOR THE NEXT DATE");
			hire.SizeFlagsVertical = SizeFlags.ShrinkEnd;
			hire.Pressed += () => Act(() => {
				sessionPlayerPick.TryGetValue(captured.artistId, out string id);
				Musician replaced = members.FirstOrDefault(m => m.personId == id) ?? members[0];
				desk.BookSessionPlayer(captured, replaced, out string msg);
				Say(msg);
				return true;
			});
			session.AddChild(hire);
			order.AddChild(session);
		}
	}

	/// <summary>LiveTouringDirective Phase 3: the offer on the desk, or the tour they're on. Offers come to them; you have
	/// one say.</summary>
	private void BuildTours(Container order, PlayerDesk desk, SimulatedArtist act) {
		if (!BandLife.RealTours) return;
		Label Line(string text) => FormLine(text);
		Tour t = desk.OpenTour(act.artistId);
		// The last tour's ledger stays on the file after they're home.
		Tour last = BandLife.WorkTheTour ? desk.ToursFor(act.artistId).FirstOrDefault(o => o.Status is TourStatus.Finished or TourStatus.CutShort) : null;
		foreach (string line in (t ?? last)?.Dates.Where(d => d.Ledger != null).TakeLast(8).Select(d => d.Ledger) ?? Enumerable.Empty<string>())
			order.AddChild(Line(line));
		float owed = desk.RoadLoanOwed(act.artistId);
		if (owed >= 1f) order.AddChild(Line($"They still owe you ${owed:N0} in road money."));
		if (BandLife.HardRoad) {
			foreach (var due in desk.PromotersOwing()) {
				var rowDue = new HBoxContainer();
				rowDue.AddThemeConstantOverride("separation", 10);
				rowDue.AddChild(Line($"{due.Name} still owes ${due.AmountOwed:N0} from a short night."));
				var chase = Btn("PRESS FOR PAYMENT");
				chase.Pressed += () => Act(() => { bool ok = desk.PressPromoter(due.Name, out string m); Say(m, ok); return ok; });
				rowDue.AddChild(chase);
				order.AddChild(rowDue);
			}
		}
		if (t == null) {
			order.AddChild(Line("No road work on the table. Offers come when somebody wants them."));
			return;
		}
		bool booked = t.Status == TourStatus.Booked;
		order.AddChild(Line($"{(booked ? "Booked" : "Offered")}: {TourRules.KindWord(t.Kind)} through {t.Agent}, {PlayerDesk.DateSpan(t)}."));
		order.AddChild(Line(booked ? t.Answer : desk.OfferLetter(t) + $" Their manager answers by {LocalSceneRoomService.Date(t.AnswerDay).ToShortString()}."));
		order.AddChild(Line(string.Join("  ", t.Dates.Take(10).Select(d => $"{LocalSceneRoomService.Date(d.Day).ToShortString()} {PlayerDesk.TourTown(d.PlaceId)}{(d.Played ? " \u2713" : "")}"))
			+ (t.Dates.Count > 10 ? $"  and {t.Dates.Count - 10} more" : "")));
		var row = new HBoxContainer();
		row.AddThemeConstantOverride("separation", 10);
		void Say2(string label, System.Func<(bool Ok, string Message)> act2, bool disabled, string why) {
			var button = Btn(label);
			button.Disabled = disabled;
			GreyWhy(button, why);
			button.Pressed += () => Act(() => { var (ok, m) = act2(); Say(m, ok); return ok; });
			row.AddChild(button);
		}
		if (booked)
			Say2("ASK THEM TO COME HOME", () => (desk.BringThemHome(t, out string m), m), t.Asked && t.Wish == TourWish.Shorter, "You've asked.");
		else {
			foreach (var (label, wish) in new[] { ("KEEP IT SHORT", TourWish.Shorter), ("TAKE MORE DATES", TourWish.Longer),
				("STAY AND RECORD", TourWish.HoldForStudio), ("I DON'T LIKE IT", TourWish.Object) })
				Say2(label, () => (desk.SayAboutTour(t, wish, out string m), m), t.Asked, "You've had your say on this one.");
		}
		order.AddChild(row);

		// Asking for a change counts as your say.
		if (!booked && !t.Asked) {
			var changes = new HBoxContainer();
			changes.AddThemeConstantOverride("separation", 10);
			void Pick(string field, string press, List<(string Text, System.Func<(bool Ok, string Message)> Do)> choices) {
				if (choices.Count == 0) return;
				OptionButton list = Option();
				foreach (var choice in choices) list.AddItem(choice.Text);
				changes.AddChild(WorkOrder.Field(field, list, 200f));
				var button = Btn(press);
				button.SizeFlagsVertical = SizeFlags.ShrinkEnd;
				button.Pressed += () => Act(() => { var (ok, m) = choices[Math.Max(0, list.Selected)].Do(); Say(m, ok); return ok; });
				changes.AddChild(button);
			}
			Pick("Bring it through", "ASK", desk.RouteChoices(t).Select(id => (PlayerDesk.TourTown(id),
				(System.Func<(bool, string)>)(() => (desk.AskRoute(t, id, out string m), m)))).ToList());
			if (t.Dates.Count > 1)
				Pick("Leave free", "ASK", t.Dates.Select(d => (LocalSceneRoomService.Date(d.Day).ToShortString() + " " + PlayerDesk.TourTown(d.PlaceId),
					(System.Func<(bool, string)>)(() => (desk.AskFreeDate(t, d.Day, out string m), m)))).ToList());
			order.AddChild(changes);
		}

		// Rooms, food and gas: yours to carry if you choose to.
		float costs = desk.RoadCosts(t);
		if (t.Help != RoadHelp.None)
			order.AddChild(Line(t.Help == RoadHelp.Gift ? "You're covering their rooms and gas." : "You're lending them the road money."));
		else if (costs > 0f) {
			var help = new HBoxContainer();
			help.AddThemeConstantOverride("separation", 10);
			foreach (var (label, kind) in new[] { ($"PAY THEIR WAY (${costs:N0})", RoadHelp.Gift), ($"LEND IT (${costs:N0})", RoadHelp.Loan) }) {
				var button = Btn(label);
				button.Disabled = desk.Label.cashReserves < costs;
				GreyWhy(button, "You don't have it.");
				button.Pressed += () => Act(() => { bool ok = desk.HelpWithTour(t, kind, out string m); Say(m, ok); return ok; });
				help.AddChild(button);
			}
			order.AddChild(help);
		}
		if (booked && BandLife.WorkTheTour) BuildWorkTheTour(order, desk, act, t);
		if (BandLife.HardRoad) BuildHardRoad(order, desk, act, t, booked);
		if (BandLife.LateSixties && desk.ManagesAct(act.artistId)) {
			var veto = Btn("VETO TOUR (MGMT)");
			veto.Pressed += () => Act(() => { bool ok = desk.VetoTour(t, out string m); Say(m, ok); return ok; });
			order.AddChild(veto);
		}
	}

	/// <summary>LiveTouringDirective Phase 7: the label's own machine (management, booking, prep, revue).</summary>
	private void BuildLabelMachine(Container order, PlayerDesk desk, SimulatedArtist act) {
		var m = desk.Machine;
		order.AddChild(WorkOrder.Section("The house machine"));
		var row = new HFlowContainer();
		row.AddThemeConstantOverride("h_separation", 10);
		void MBtn(string label, System.Func<(bool Ok, string Message)> action, bool disabled = false, string why = null) {
			var b = Btn(label); b.Disabled = disabled; GreyWhy(b, why);
			b.Pressed += () => Act(() => { var (ok, msg) = action(); Say(msg, ok); return ok; });
			row.AddChild(b);
		}
		if (!m.ManagementDesk)
			MBtn($"MANAGEMENT DESK (${LateSixtiesRules.ManagementDeskSetup:N0})", () => (desk.OpenManagementDesk(out string msg), msg));
		else if (!desk.ManagesAct(act.artistId))
			MBtn("SIGN TO MANAGEMENT", () => (desk.SignManagement(act, out string msg), msg));
		else
			order.AddChild(FormLine("Managed in-house (15% commission; you can veto a tour, and lawyers notice the overlap)."));

		if (!m.BookingDesk)
			MBtn($"BOOKING DESK (${LateSixtiesRules.BookingDeskSetup:N0})", () => (desk.OpenBookingDesk(out string msg), msg));
		else
			order.AddChild(FormLine("Booking desk open (outside agencies are cooler on your calls)."));

		if (!m.PrepProgram)
			MBtn($"PREP PROGRAM (${LateSixtiesRules.PrepProgramSetup:N0})", () => (desk.OpenPrepProgram(out string msg), msg));
		else
			MBtn(desk.PrepsAct(act.artistId) ? "LEAVE PREP PROGRAM" : "ENROLL IN PREP", () => (desk.TogglePrepAct(act, out string msg), msg));

		if (!m.OwnRevue)
			MBtn($"LAUNCH REVUE (${LateSixtiesRules.RevueBusSetup:N0})", () =>
				(desk.LaunchRevue(act, desk.Roster.Where(o => o.isActive && o.artistId != act.artistId).Take(2).ToList(), true, out string msg), msg));
		else
			order.AddChild(FormLine("Label revue on the road."));

		if (row.GetChildCount() > 0) order.AddChild(row);
	}

	/// <summary>LiveTouringDirective Phase 5: plain facts about seating, lodging, policing and promoters, and the choice to
	/// back a refusal, ask for an integrated-room clause, use a circuit driver, or refuse a bad promoter.</summary>
	private void BuildHardRoad(Container order, PlayerDesk desk, SimulatedArtist act, Tour t, bool booked) {
		var facts = desk.HardRoadFactsFor(t);
		if (facts.Count > 0) {
			order.AddChild(FormLine("On the route:"));
			foreach (string line in facts.Take(6)) order.AddChild(FormLine("  " + line));
		}
		if (t.CircuitTravel) order.AddChild(FormLine("Travelling with a circuit driver and booked rooming houses."));
		if (t.IntegratedClause) order.AddChild(FormLine("Asked for an integrated-room clause."));
		if (t.LabelBackedRefusal) order.AddChild(FormLine("You backed their refusal on segregated dates."));
		if (t.LabelPressured) order.AddChild(FormLine("You leaned on them to keep a date they wanted off the sheet."));

		var row = new HFlowContainer();
		row.AddThemeConstantOverride("h_separation", 10);
		void AddBtn(string label, System.Func<(bool Ok, string Message)> action, bool disabled = false, string why = null) {
			var b = Btn(label);
			b.Disabled = disabled;
			GreyWhy(b, why);
			b.Pressed += () => Act(() => { var (ok, m) = action(); Say(m, ok); return ok; });
			row.AddChild(b);
		}
		var seg = desk.SegregatedDates(t);
		if (seg.Count > 0 || t.ActRefusedSome) {
			AddBtn("BACK REFUSAL", () => (desk.BackRefusal(t, out string m), m));
			if (!booked)
				AddBtn("INTEGRATED CLAUSE", () => (desk.AskIntegratedClause(t, out string m), m), t.IntegratedClause, "Already asked.");
		}
		if (HardRoadRules.IsCircuitAct(HardRoadRules.GroupOf(act)) && !t.CircuitTravel && desk.CircuitTravelCost(t) is var travelCost && travelCost > 0f) {
			AddBtn($"CIRCUIT DRIVER (${travelCost:N0})", () => (desk.ArrangeCircuitTravel(t, out string m), m),
				desk.Label.cashReserves < travelCost, "You don't have it.");
		}
		if (!booked && desk.IsKnownBadPromoter(t.Promoter))
			AddBtn("REFUSE PROMOTER", () => (desk.RefuseBadPromoter(t, out string m), m));
		if (booked && seg.Count > 0)
			AddBtn($"PRESSURE FOR {PlayerDesk.TourTown(seg[0].PlaceId).ToUpperInvariant()}", () => (desk.PressureForDate(t, seg[0].Day, out string m), m),
				seg[0].Pressured, "Already pressured.");
		if (row.GetChildCount() > 0) order.AddChild(row);
	}

	/// <summary>LiveTouringDirective Phase 6: AI touring acts passing through your town as TouringGuest.</summary>
	private void BuildShowsInTown(Container order, PlayerDesk desk, SimulatedArtist act) {
		var shows = desk.VisitingShowsNow();
		string comp = desk.TownCompetitionWord(desk.CurrentCityId, act.primaryGenre, LocalSceneRoomService.Day(TimeManager.Instance.CurrentDate));
		if (comp != null) order.AddChild(FormLine(comp));
		if (shows.Count == 0 && desk.RoadContacts.Count == 0) return;
		order.AddChild(WorkOrder.Section("Shows in town"));
		if (desk.RoadContacts.Count > 0)
			order.AddChild(FormLine("Road contacts: " + string.Join(", ", desk.RoadContacts.Take(4).Select(c => c.Name))));
		// A big town has more names in a week than fit: the ones whose crowd would want this act come first.
		GenreFamily Family(int genre) => GenreCatalog.Get(GenreCatalog.MapLegacy((Genre)genre, TimeManager.Instance.CurrentDate.year)).Family;
		if (LocalSceneRoomService.RoadDiary) shows = shows.OrderByDescending(s => Family(s.Genre) == Family((int)act.primaryGenre)).ThenBy(s => s.ArrivalDay).ToList();
		if (shows.Count > 3) order.AddChild(FormLine($"{shows.Count} shows are in town or due this week. These are the closest to {act.stageName}'s music."));
		foreach (var show in shows.Take(3)) {
			string when = LocalSceneRoomService.Date(show.ArrivalDay).ToShortString() + (show.DepartureDay > show.ArrivalDay ? " to " + LocalSceneRoomService.Date(show.DepartureDay).ToShortString() : "");
			string head = show.RoomId != null ? $"{show.ArtistName} at {SceneRoomCatalog.Get(show.RoomId)?.Name}, {when} ({show.Promoter} books it)."
				: $"{show.ArtistName} at {PlayerDesk.TourTown(show.PlaceId)}, {when} ({show.Promoter} promoting).";
			if (show.With != null) head += $" A package, with {string.Join(", ", show.With.Take(4))}{(show.With.Count > 4 ? $" and {show.With.Count - 4} more" : "")}.";
			order.AddChild(FormLine(head));
			if (show.HeardLine != null) order.AddChild(FormLine($"  Backstage ({show.BackstageVia}): {show.HeardLine}"));
			var row = new HFlowContainer();
			row.AddThemeConstantOverride("h_separation", 10);
			void SBtn(string label, System.Func<(bool Ok, string Message)> action, bool disabled = false, string why = null) {
				var b = Btn(label);
				b.Disabled = disabled;
				GreyWhy(b, why);
				b.Pressed += () => Act(() => { var (ok, m) = action(); Say(m, ok); return ok; });
				row.AddChild(b);
			}
			SBtn("GET ON BILL", () => (desk.GetOnVisitingBill(show, act, out string m), m), desk.OpeningSlotBlocked(show) != null, show.OpenedByArtistId != null ? "Slot filled." : desk.OpeningSlotBlocked(show));
			string via = desk.BackstageConnection(show);
			SBtn("GO BACKSTAGE", () => (desk.GoBackstage(show, out string m), m), show.BackstageDone || via == null,
				show.BackstageDone ? "Already visited." : "Nobody you know can get you in.");
			if (show.BackstageDone && !show.Tampered && !string.IsNullOrEmpty(show.LabelId) && show.LabelId != desk.Label.labelId)
				SBtn("TALK CONTRACT (RISK)", () => (desk.TamperBackstage(show, out string m), m));
			SBtn("SIT-IN", () => (desk.BorrowVisitingPlayer(show, act, false, out string m), m), show.BorrowedPersonId != null, "Already borrowed.");
			SBtn("SESSION PLAYER", () => (desk.BorrowVisitingPlayer(show, act, true, out string m), m), show.BorrowedPersonId != null, "Already borrowed.");
			SBtn("MEET THE ROAD", () => (desk.MeetRoadPerson(show, out string m), m), show.MetRoad, "Already met.");
			order.AddChild(row);
		}
	}

	// The date picked for each act, kept across Refresh().
	private readonly Dictionary<string, int> workDatePick = new(), shipPick = new();

	/// <summary>LiveTouringDirective Phase 4: what you can do about one date.</summary>
	private void BuildWorkTheTour(Container order, PlayerDesk desk, SimulatedArtist act, Tour t) {
		int today = LocalSceneRoomService.Day(TimeManager.Instance.CurrentDate);
		var dates = t.Dates.Where(d => !d.Played && d.Day >= today).ToList();
		if (dates.Count == 0) return;
		OptionButton which = Option();
		foreach (var d in dates) which.AddItem($"{LocalSceneRoomService.Date(d.Day).ToShortString()} {PlayerDesk.TourTown(d.PlaceId)}");
		which.Selected = Math.Max(0, dates.FindIndex(d => workDatePick.TryGetValue(act.artistId, out int day) && d.Day == day));
		which.ItemSelected += i => { workDatePick[act.artistId] = dates[(int)i].Day; Act(() => true); };
		TourDate date = dates[which.Selected];
		order.AddChild(WorkOrder.Field("Work a date", which, 260f));

		var station = desk.TownStation(date.PlaceId);
		var record = desk.PlugRecord(act.artistId);
		string state = station == null ? "No station to see there." : $"{station.callsign} is the station there.";
		if (record != null) state += $" {desk.TownStock(date.PlaceId, record.baseRecord.recordId):N0} copies of \"{record.baseRecord.title}\" in the shops.";
		string arranged = string.Join(", ", date.Levers.Select(l => l switch {
			DateLever.Interview => "an interview", DateLever.FreeHop => "a free hop", DateLever.PromoMan => "your man", DateLever.Contest => "a ticket contest", _ => "posters"
		}));
		if (arranged.Length > 0) state += $" Arranged: {arranged}.";
		order.AddChild(FormLine(state));

		var row = new HFlowContainer();
		row.AddThemeConstantOverride("h_separation", 10);
		bool roadRep = desk.OfficeCrew(OfficeRole.RoadRep) != null;
		foreach (var (label, lever) in new[] { ("ASK THE DJ FOR AN INTERVIEW", DateLever.Interview), ("OFFER A FREE HOP", DateLever.FreeHop),
			("SEND THE PROMO MAN", DateLever.PromoMan), ("BUY CONTEST TICKETS", DateLever.Contest), ("PAY FOR POSTERS", DateLever.Posters) }) {
			float cost = PlayerDesk.LeverCost(lever, roadRep);
			var button = Btn(cost > 0f ? $"{label}  (${cost:N0})" : label);
			button.Disabled = date.Levers.Contains(lever);
			GreyWhy(button, "Arranged.");
			button.Pressed += () => Act(() => { bool ok = desk.ArrangeForDate(t, date.Day, lever, out string m); Say(m, ok); return ok; });
			row.AddChild(button);
		}
		order.AddChild(row);

		var records = desk.ReleasedRecords.Where(r => r.baseRecord?.artistId == act.artistId
			&& desk.StockFor(r.baseRecord.recordId) is { Remaining: > 0 }).ToList();
		if (records.Count == 0) {
			order.AddChild(FormLine("Nothing of theirs in stock to send ahead."));
			return;
		}
		var ship = new HBoxContainer();
		ship.AddThemeConstantOverride("separation", 12);
		OptionButton title = Option(), count = Option();
		foreach (var r in records) title.AddItem($"{r.baseRecord.title} ({desk.StockFor(r.baseRecord.recordId).Remaining:N0} on hand)");
		int[] sizes = { 25, 50, 100, 250 };
		foreach (int n in sizes) count.AddItem($"{n} copies");
		count.Selected = shipPick.GetValueOrDefault(act.artistId);
		count.ItemSelected += i => shipPick[act.artistId] = (int)i;
		ship.AddChild(WorkOrder.Field("Ship ahead", title, 260f));
		ship.AddChild(WorkOrder.Field("How many", count, 120f));
		var send = Btn("SHIP IT");
		send.SizeFlagsVertical = SizeFlags.ShrinkEnd;
		send.Pressed += () => Act(() => { bool ok = desk.ShipAhead(t, date.Day, records[Math.Max(0, title.Selected)].baseRecord.recordId, sizes[Math.Max(0, count.Selected)], out string m); Say(m, ok); return ok; });
		ship.AddChild(send);
		order.AddChild(ship);
	}

	private readonly Dictionary<string, (int Focus, string PersonId, int Subject)> roomPicks = new();

	/// <summary>LiveTouringDirective Phase 2: what you can hear and see about them, and what you can pay for.</summary>
	private void BuildRehearsalRoom(Container order, PlayerDesk desk, SimulatedArtist act, List<Musician> members) {
		if (!BandLife.RehearsalRoom) return;
		order.AddChild(WorkOrder.Section("The rehearsal room"));
		var notes = desk.ConditionNotes(act);
		if (notes.Count > 0) order.AddChild(FormLine(string.Join(" ", notes)));
		var heard = desk.RemarksFor(act.artistId).Take(4).ToList();
		if (heard.Count > 0) {
			order.AddChild(FormLine("What you've heard"));
			foreach (ActRemark r in heard)
				order.AddChild(FormLine($"{LocalSceneRoomService.Date(r.Day).ToShortString()}, {r.From}: {r.Text}"));
		}
		var pick = roomPicks.TryGetValue(act.artistId, out var saved) ? saved : (Focus: 1, PersonId: members[0].personId, Subject: 0);
		Musician Picked() => members.FirstOrDefault(m => m.personId == (roomPicks.TryGetValue(act.artistId, out var p) ? p.PersonId : pick.PersonId)) ?? members[0];
		void Keep(int? focus = null, string person = null, int? subject = null) {
			var p = roomPicks.TryGetValue(act.artistId, out var now) ? now : pick;
			roomPicks[act.artistId] = (focus ?? p.Focus, person ?? p.PersonId, subject ?? p.Subject);
		}

		var rehearse = new HBoxContainer();
		rehearse.AddThemeConstantOverride("separation", 12);
		OptionButton focuses = Option();
		foreach (RehearsalFocus f in Enum.GetValues<RehearsalFocus>()) focuses.AddItem(PlayerDesk.FocusWord(f));
		focuses.Selected = pick.Focus;
		focuses.ItemSelected += i => Keep(focus: (int)i);
		rehearse.AddChild(WorkOrder.Field("A week's rehearsal to", focuses, 260f));
		var week = Btn($"BOOK THE ROOM  ({Money(desk.RehearsalWeekFee)})");
		week.SizeFlagsVertical = SizeFlags.ShrinkEnd;
		week.Disabled = desk.RehearsalWeekFor(act.artistId) != null;
		GreyWhy(week, "They already have a week booked.");
		week.Pressed += () => Act(() => { bool ok = desk.BookRehearsalWeek(act, (RehearsalFocus)focuses.Selected, out string m); Say(m, ok); return true; });
		rehearse.AddChild(week);
		var home = Btn("SEND THEM HOME (2 wks)");
		home.SizeFlagsVertical = SizeFlags.ShrinkEnd;
		home.Disabled = desk.IsSentHome(act.artistId);
		GreyWhy(home, "They're at home now.");
		home.TooltipText = "No working week, no rehearsal. They recover; they also rust, and you lose a little momentum.";
		home.Pressed += () => Act(() => { bool ok = desk.SendHome(act, 2, out string m); Say(m, ok); return true; });
		rehearse.AddChild(home);
		order.AddChild(rehearse);

		var person = new HBoxContainer();
		person.AddThemeConstantOverride("separation", 12);
		OptionButton who = Option(), what = Option();
		foreach (Musician m in members) who.AddItem($"{m.firstName} ({PlayerDesk.RoleWord(m.primaryRole)})");
		who.Selected = Math.Max(0, members.FindIndex(m => m.personId == pick.PersonId));
		who.ItemSelected += i => { Keep(person: members[(int)i].personId); Act(() => true); };
		what.AddItem("singing"); what.AddItem("reading music"); what.AddItem("movement");
		what.Selected = pick.Subject;
		what.ItemSelected += i => Keep(subject: (int)i);
		person.AddChild(WorkOrder.Field("For", who, 220f));
		person.AddChild(WorkOrder.Field("Lessons in", what, 180f));
		var teach = Btn($"PAY A TEACHER  ({Money(desk.LessonFee)})");
		teach.SizeFlagsVertical = SizeFlags.ShrinkEnd;
		teach.Pressed += () => Act(() => { bool ok = desk.PayTeacher(act, Picked(), (LessonSubject)what.Selected, out string m); Say(m, ok); return true; });
		person.AddChild(teach);
		bool working = desk.DoesSessionWork(Picked().personId);
		var sessions = Btn(working ? "STOP SESSION WORK" : "GET THEM SESSION WORK");
		sessions.SizeFlagsVertical = SizeFlags.ShrinkEnd;
		string block = working ? null : PlayerDesk.SessionWorkBlock(Picked());
		sessions.Disabled = block != null;
		GreyWhy(sessions, block);
		sessions.Pressed += () => Act(() => { bool ok = desk.SetSessionWork(act, Picked(), !working, out string m); Say(m, ok); return true; });
		person.AddChild(sessions);
		order.AddChild(person);
	}

	private static string KindWord(LineupConstitution kind) => kind switch {
		LineupConstitution.LeaderAndSidemen => "A leader and sidemen",
		LineupConstitution.NameOwned => "The manager owns the name",
		LineupConstitution.Duo => "A duo",
		LineupConstitution.Solo => "A solo act",
		_ => "A band"
	};

	private static string TrustWord(float trust) =>
		trust > 0.70f ? "  Trusts the label." : trust < 0.30f ? "  Doesn't trust the label." : "";
}
