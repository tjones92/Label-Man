using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>The sets you can go and hear, printed the way a newspaper lists them: a heading for each night, a line for each
/// set, and a pencil ring round the acts you kept or who asked you back.</summary>
public partial class PlayerDeskPanel {
	/// <summary>Sets listed at once. The first week keeps to three, so there's little to read before the first club.</summary>
	private const int ListedSets = 8, FirstWeekListedSets = 3;
	/// <summary>The set picked off a list (its event). Only that line shows its buttons, so a list never stacks them.</summary>
	private string openGig;

	private void GigListing(PlayerDesk desk, IReadOnlyList<ScoutingOpportunity> options, bool circuit, bool signedLeftOff) {
		var newsprint = PaperStyleBox.Sheet(new Color("e8e1cc"), 30, 16, 8, new Color("a59c82"));
		newsprint.Burn = 0.3f; newsprint.Falloff = 0.4f;
		var sheet = new PanelContainer { Name = "GigListing", SizeFlagsHorizontal = SizeFlags.ExpandFill };
		sheet.AddThemeStyleboxOverride("panel", newsprint);
		content.AddChild(sheet);
		var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		column.AddThemeConstantOverride("separation", 6);
		sheet.AddChild(column);
		WithinScouting(column, () => {
			ScoutingText(circuit ? "IN NEARBY TOWNS" : "IN THE CLUBS", 28, Ink, PaperTheme.SerifBold).HorizontalAlignment = HorizontalAlignment.Center;
			PressRule(3); PressRule(1);
			TiredEar(desk, options);
			foreach (var night in options.OrderBy(o => o.Day).ThenBy(o => o.StartMinute).GroupBy(o => o.Day)) {
				var date = LocalSceneRoomService.Date(night.Key);
				int away = night.Key - desk.SceneDay;
				ScoutingText($"{(away == 0 ? "Today, " : away == 1 ? "Tomorrow, " : "")}{date.DayName}, {date.ShortMonthName} {date.day}".ToUpperInvariant(), 16, ScoutingVenueInk, PaperTheme.TypedBold);
				foreach (var set in night) { ScoutingSetPreview(desk, set, circuit); PressRule(1, 0.25f); }
			}
			if (signedLeftOff)
				ScoutingText("Acts already signed to a label are left off. VENUES & CALENDARS shows every posted set.", 15, Heard, PaperTheme.SerifItalic);
		});
	}

	private void PressRule(int weight, float alpha = 0.8f) =>
		content.AddChild(new ColorRect { Color = new Color(Ink, alpha), CustomMinimumSize = new Vector2(0, weight), MouseFilter = MouseFilterEnum.Ignore });

	/// <summary>Said once over a list, not on every set in it.</summary>
	private void TiredEar(PlayerDesk desk, IEnumerable<ScoutingOpportunity> options) {
		if (desk.ShowsFatigue && desk.FatigueState != LabelManFatigueState.Fresh && options.Any(o => o.Day == desk.SceneDay))
			ScoutingText($"You're {desk.FatigueState.ToString().ToLowerInvariant()}. What you hear today will be less reliable.", 15, Rust, PaperTheme.SerifItalic);
	}

	/// <summary>One set, in one printed line: when, who, where, what it costs, and the button that takes you.
	/// Click a line and its buttons come out; <paramref name="alone"/> has nothing to pick between, so they're out already.
	/// <paramref name="compact"/> is the town map's narrow column, which breaks the line in two;
	/// <paramref name="atRoom"/> is a list for one venue, where naming it on every line says nothing.</summary>
	private void ScoutingSetPreview(PlayerDesk desk, ScoutingOpportunity option, bool circuit = false, Action afterAction = null, bool linkVenue = true, bool compact = false, bool dated = false, bool alone = false, bool atRoom = false) {
		var act = ArtistManager.Instance.GetArtist(option.ArtistId);
		// Contract status rides on the name line, so a signed act is flagged before the hour is spent.
		string signedTo = act?.labelId is { Length: > 0 } labelId
			? labelId == desk.Label?.labelId ? "on your roster" : "signed to " + (ChartManager.Instance.GetLabelName(labelId) ?? "another label") : null;
		// The set you walked to is the one you came for: its LISTEN is always out.
		bool fixedOpen = alone || !circuit && option.Playing && desk.IsAtSceneRoom(option.RoomId);
		bool open = fixedOpen || openGig == option.EventId;
		var holder = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		holder.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
		content.AddChild(holder);
		var pick = fixedOpen ? null : GigLine(option, open);
		if (pick != null) holder.AddChild(pick);
		// Nothing printed on the line takes the mouse but the room's name, so a click anywhere else picks the set.
		var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
		row.AddThemeConstantOverride("separation", 14);
		holder.AddChild(row);
		string hour = option.Playing ? "ON NOW" : PlayerDesk.ClockText(option.StartMinute);
		var when = GigLabel(dated ? $"{ShortDay(option.Day)}\n{hour}" : hour, PaperTheme.TypedBold, 16, option.Playing ? new Color("42624a") : Ink);
		when.AutowrapMode = TextServer.AutowrapMode.Off;
		when.CustomMinimumSize = new Vector2(compact ? 74 : 92, 0);
		when.SizeFlagsVertical = SizeFlags.ShrinkCenter;
		row.AddChild(when);

		var entry = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore };
		entry.AddThemeConstantOverride("separation", 0);
		row.AddChild(entry);
		var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		line.AddThemeConstantOverride("separation", 12);
		entry.AddChild(line);
		var name = GigLabel(option.ArtistName ?? "Unannounced act", PaperTheme.SerifBold, compact ? 19 : 21, signedTo != null ? Heard : Ink);
		name.AutowrapMode = TextServer.AutowrapMode.Off;
		if (compact) { name.ClipText = true; name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis; name.SizeFlagsHorizontal = SizeFlags.ExpandFill; }
		line.AddChild(name);
		bool askedBack = act != null && desk.WaitingToBeHeardAgain(act);
		if (signedTo == null && option.ArtistId != null && (askedBack || desk.IsKeeper(option.ArtistId))) RingInPencil(name, option.ArtistId);

		string town = circuit ? ", " + DistanceModel.GetCityById(option.CityId)?.name : "";
		var room = GigLabel(option.RoomName + town, PaperTheme.Serif, compact ? 16 : 18, ScoutingVenueInk);
		if (linkVenue) {
			room.MouseFilter = MouseFilterEnum.Stop; room.MouseDefaultCursorShape = CursorShape.PointingHand;
			room.TooltipText = "Open the venue's page and calendar.";
			room.GuiInput += input => { if (input is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }) OpenScoutingVenue(desk, option.RoomId); };
		}
		var price = GigLabel(SetFinePrint(desk, option, circuit), PaperTheme.Typed, compact ? 14 : 15, Heard);
		if (compact) {
			if (atRoom) room.Free(); else entry.AddChild(room);
			entry.AddChild(price);
		} else {
			room.AutowrapMode = price.AutowrapMode = TextServer.AutowrapMode.Off;
			room.SizeFlagsVertical = price.SizeFlagsVertical = SizeFlags.ShrinkCenter;
			if (atRoom) room.Free(); else line.AddChild(room);
			line.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
			price.HorizontalAlignment = HorizontalAlignment.Right;
			line.AddChild(price);
		}
		if (signedTo != null) entry.AddChild(GigLabel(signedTo, PaperTheme.SerifItalic, 15, Heard));
		if (desk.VisitorLine(option.ArtistId, option.CityId, option.Day) is { } visiting) entry.AddChild(GigLabel(visiting, PaperTheme.SerifItalic, 15, Heard));

		WithinScouting(entry, () => {
			if (!compact && !circuit && act != null) {
				// An act that turned you down says so before you spend the hour on them again.
				if (desk.StillDeclining(act)) ScoutingText("They told you no, and nothing's changed for them since.", 15, Heard, PaperTheme.SerifItalic);
				else if (askedBack) ScoutingText("They asked you to come and hear them again before they'd talk.", 15, Ink, PaperTheme.SerifItalic);
				// What the town is saying about them (signing step 7), each in its source's voice.
				if (string.IsNullOrEmpty(act.labelId))
					foreach (var lead in desk.LeadsFor(option.ArtistId, option.CityId, option.Day))
						ScoutingText($"{lead.Source}: {lead.Text}", 15, lead.Voice == ExecutiveVoice.None ? ScoutingVenueInk : CardPen, PaperTheme.SerifItalic);
			}
			var action = SetButton(desk, option, circuit, afterAction, compact && signedTo == null);
			if (!open) {
				// Shut, the line stands in for its button: the first week points at it, and the quote is on its tooltip.
				pick.TooltipText = action.TooltipText;
				if (!action.Disabled) {
					pick.SetMeta("gig_line", action.Text);
					foreach (var key in action.GetMetaList()) pick.SetMeta(key, action.GetMeta(key));
				}
				action.Free();
				return;
			}
			if (!compact) { row.AddChild(action); return; }
			var buttons = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
			buttons.AddThemeConstantOverride("separation", 8);
			entry.AddChild(new Control { CustomMinimumSize = new Vector2(0, 5), MouseFilter = MouseFilterEnum.Ignore });
			entry.AddChild(buttons);
			buttons.AddChild(action);
			if (option.LocalTravelMinutes > 0 && selectedTownPin != option.RoomId) {
				var route = ScoutingSmallButton("PLAN TRIP");
				route.SizeFlagsVertical = SizeFlags.ShrinkCenter;
				route.Pressed += () => OpenCityMap(option.RoomId);
				buttons.AddChild(route);
			}
		});
	}

	/// <summary>The clear button under a printed line: it picks the set, or puts it back.</summary>
	private Button GigLine(ScoutingOpportunity option, bool open) {
		var pick = new Button { FocusMode = FocusModeEnum.All, MouseDefaultCursorShape = CursorShape.PointingHand,
			AccessibilityName = $"{option.ArtistName}, {option.RoomName}, {PlayerDesk.ClockText(option.StartMinute)}" };
		StyleBoxFlat Wash(float alpha) => new() { BgColor = new Color(Ink, alpha), ExpandMarginLeft = 6, ExpandMarginRight = 6 };
		pick.AddThemeStyleboxOverride("normal", open ? Wash(0.07f) : new StyleBoxEmpty());
		foreach (string state in new[] { "hover", "pressed", "hover_pressed" }) pick.AddThemeStyleboxOverride(state, Wash(0.1f));
		pick.AddThemeStyleboxOverride("focus", new StyleBoxFlat { DrawCenter = false, BorderColor = CardPen,
			BorderWidthLeft = 2, BorderWidthRight = 2, BorderWidthTop = 2, BorderWidthBottom = 2 });
		pick.Pressed += () => { openGig = open ? null : option.EventId; OfficeFoley.Play(this, "paper", -12f); Refresh(); };
		return pick;
	}

	/// <summary>What pressing this leads to: a shut line answers with the button it stands in for.</summary>
	private static bool GoesToASet(Button b) => (b.HasMeta("gig_line") ? b.GetMeta("gig_line").AsString() : b.Text) is "GO & WAIT" or "LISTEN";

	/// <summary>Of the sets the first week could point at: the picked one's button, or every line while none is picked.</summary>
	private static List<Control> SetsToPointAt(IEnumerable<Button> sets) {
		var all = sets.ToList();
		var picked = all.Where(b => !b.HasMeta("gig_line")).ToList();
		return (picked.Count > 0 ? picked : all).Cast<Control>().ToList();
	}

	/// <summary>The door price, and when to leave to make it.</summary>
	private static string SetFinePrint(PlayerDesk desk, ScoutingOpportunity option, bool circuit) {
		string cover = CoverText(option.Admission);
		if (circuit) return $"{cover}, {option.TravelMinutes / 60}h drive";
		if (option.ListeningMinutes == 0) return "Over before you'd get there";
		if (option.LocalTravelMinutes <= 0) return option.Playing ? $"{cover}, till {PlayerDesk.ClockText(option.EndMinute)}" : cover;
		return option.Playing ? $"{cover}, you'd arrive {PlayerDesk.ClockText(desk.NowMinute + option.LocalTravelMinutes)}"
			: $"{cover}, leave by {PlayerDesk.ClockText(Math.Max(0, option.StartMinute - option.LocalTravelMinutes))}";
	}

	/// <summary>The button that takes you to a set. The full quote (wait, travel, cash after) is on its tooltip.</summary>
	private Button SetButton(PlayerDesk desk, ScoutingOpportunity option, bool circuit, Action afterAction, bool mapSet) {
		// "GO & WAIT", not "WAIT": the header's WAIT 1h / 3h sit on the same screen and only pass time.
		var action = ScoutingSmallButton(circuit ? "DRIVE" : option.Playing ? "LISTEN" : "GO & WAIT");
		action.SizeFlagsVertical = SizeFlags.ShrinkCenter;
		// The set you chose and walked to: the first-week card points at its LISTEN, and at no other row.
		if (!circuit && option.Playing && desk.IsAtSceneRoom(option.RoomId)) action.SetMeta("first_week_here", true);
		// Whose set it is: an act that asked to be heard again has its own next set pointed at.
		if (!circuit && option.ArtistId != null) action.SetMeta("scouting_artist", option.ArtistId);
		if (mapSet && option.Affordable) action.SetMeta("first_week_map_set", true);
		// When it's over, so the first week can tell which sets fit before a visit later today.
		if (!circuit) action.SetMeta("set_ends", option.Day * 24 * 60 + option.EndMinute);
		action.Disabled = !circuit && (desk.InStudio || option.ListeningMinutes == 0 || option.Playing && desk.Label.cashReserves < option.Admission ||
			SceneRoomCatalog.Get(option.RoomId)?.PlaceId != LocalScenePersistenceService.SceneIdFor(desk.CurrentCityId));
		float immediateCost = circuit ? option.TravelCost : option.Playing ? option.Admission : 0;
		string costs = circuit ? $"One-way gas: {Money(option.TravelCost)}; return trip separate. Cash after driving at today's quote: {Money(desk.Label.cashReserves - immediateCost)}."
			: option.Playing ? $"Cash after admission at today's quote: {Money(desk.Label.cashReserves - option.Admission)}."
			: $"Waiting charges no admission. Cash after admission at today's quote: {Money(desk.Label.cashReserves - option.Admission)}. Future expenses and income may change this amount.";
		string night = !circuit && option.EndMinute > TimeManager.Instance.NightStartHour * 60 ? " After 9 PM, fatigue builds twice as fast." : "";
		string trip = !circuit && option.LocalTravelMinutes > 0 ? $" Allow {option.LocalTravelMinutes} minutes to reach the venue." : "";
		action.TooltipText = $"{StudioClockStrip.DurationText(option.WaitingMinutes)} wait on the set day.{trip}{night} {costs}\nWhile you wait the month's bills keep running and other labels keep making their moves. Check the bill and price on arrival.";
		GreyWhy(action, SceneRoomCatalog.Get(option.RoomId)?.PlaceId != LocalScenePersistenceService.SceneIdFor(desk.CurrentCityId) ? "This room is in another town: drive there first." : desk.InStudio ? "Finish the studio date first."
			: option.ListeningMinutes == 0 ? "The set ends before you can reach the room." : "Not enough cash for the admission.");
		var clock = TimeManager.Instance;
		ScoutingTimeRisk(desk, action, circuit ? LocalSceneRoomService.Day(clock.CurrentDate) : option.Day,
			circuit ? clock.CurrentHour * 60 + clock.CurrentMinute + option.TravelMinutes : option.Playing ? option.EndMinute : option.StartMinute);
		action.Pressed += () => ActUntilDay(circuit || option.Playing ? 0 : option.Day, () => {
			string result;
			bool ok = circuit ? desk.DriveTo(option.CityId, out result) : option.Playing
				? desk.ListenSceneAppearance(option.BillId, option.EventId, out result)
				: desk.WaitForSceneAppearance(option.BillId, option.EventId, out result);
			if (ok && !circuit && option.Playing) OpenTheSet(desk);
			Say(result, ok); if (ok) afterAction?.Invoke(); return ok;
		});
		return action;
	}

	/// <summary>A loose pencil ring round a name: twice round, a little off, never the same for two acts.</summary>
	private static void RingInPencil(Label name, string key) {
		name.Draw += () => {
			float seed = Portraits.Hash(key) % 100u / 100f;
			float width = Mathf.Min(name.Size.X, name.GetThemeFont("font").GetStringSize(name.Text, HorizontalAlignment.Left, -1, name.GetThemeFontSize("font_size")).X);
			var middle = new Vector2(width / 2f, name.Size.Y / 2f + 1f);
			var reach = new Vector2(width / 2f + 9f, name.Size.Y / 2f + 1f);
			var points = new Vector2[52];
			for (int i = 0; i < points.Length; i++) {
				float turn = i / (float)(points.Length - 1), angle = -2.4f + seed + turn * Mathf.Tau * 1.12f;
				float drift = 1f + 0.05f * Mathf.Sin(turn * 9f + seed * 6f) + 0.05f * turn;
				points[i] = middle + new Vector2(Mathf.Cos(angle) * reach.X * drift, Mathf.Sin(angle) * reach.Y * drift);
			}
			name.DrawPolyline(points, new Color("3b3f4a", 0.75f), 1.8f, true);
		};
	}
}
