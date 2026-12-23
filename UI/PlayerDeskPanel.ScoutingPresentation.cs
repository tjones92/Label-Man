using System;
using System.Linq;
using Godot;

public partial class PlayerDeskPanel {
    private static readonly Color ScoutingArtistInk = new("294b66");
    private static readonly Color ScoutingVenueInk = new("713d27");
    private Label ScoutingText(string text, int size, Color color, Font font = null) {
        var label = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        label.AddThemeFontOverride("font", font ?? PaperTheme.Sans);
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        content.AddChild(label); return label;
    }
    private Button ScoutingSmallButton(string text) {
        var button = Btn(text);
        button.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        button.CustomMinimumSize = new Vector2(100, 32);
        return button;
    }
    private void WithinScouting(VBoxContainer target, Action build) {
        var parent = content; content = target;
        try { build(); } finally { content = parent; }
    }
    private VBoxContainer ScoutingPaperCard(Color accent) {
        var panel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat {
            BgColor = new Color("f3e5c4"), BorderColor = accent, BorderWidthLeft = 4,
            ContentMarginLeft = 14, ContentMarginRight = 14, ContentMarginTop = 10, ContentMarginBottom = 10
        });
        var body = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 5); panel.AddChild(body); content.AddChild(panel); return body;
    }
    private void ScoutingListeningSummary(PlayerDesk desk, ScoutingDossier dossier) {
        var samples = ScoutingComparison.Performances(dossier);
        var last = samples.LastOrDefault();
        if (last == null) { ScoutingText("No dated listening notes yet.", 14, Heard); return; }
        int dates = samples.Select(o => o.OccurredDay).Distinct().Count();
        ScoutingText($"Your impression · {samples.Length} {(samples.Length == 1 ? "set" : "sets")} · {dates} {(dates == 1 ? "date" : "dates")}", 14, Heard);
        if (last.Coverage < .9) ScoutingText("Partial listen · individual songs heard are uncertain", 14, ScoutingVenueInk);
        var grid = new GridContainer { Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 24); grid.AddThemeConstantOverride("v_separation", 8);
        foreach (var axis in desk.ScoutingListeningAxes(dossier.ArtistId)) {
            var label = new Label { Text = axis.Axis }; label.AddThemeFontOverride("font", PaperTheme.SansBold); label.AddThemeFontSizeOverride("font_size", 15); label.AddThemeColorOverride("font_color", ScoutingArtistInk);
            var read = new Label { Text = Phrase.Capitalize(axis.Read) + (axis.RoomNote != null ? " · " + axis.RoomNote : ""),
                TooltipText = axis.Limitation ?? "Your impression of this set, not a prediction of future talent.",
                AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Stop };
            read.AddThemeFontSizeOverride("font_size", 15); read.AddThemeColorOverride("font_color", Ink);
            grid.AddChild(label); grid.AddChild(read);
        }
        content.AddChild(grid);
        if (last.Interpretation is { } interpretation) {
            var material = ScoutingText(interpretation.OriginalMaterial && last.Coverage >= .9 ? "An unrecorded original was heard" : "Original writing not established by this listen", 13, Heard);
            material.TooltipText = "Familiar material is not evidence of original writing. Partial coverage may leave announced songs unheard.";
        }
        var currentPeople = ArtistManager.Instance.GetArtist(dossier.ArtistId)?.members.Where(m => m.isActive && m.lifeState == MemberLifeState.Active).Select(m => m.personId).OrderBy(id => id, StringComparer.Ordinal);
        if (currentPeople == null || !currentPeople.SequenceEqual(last.PersonIds.OrderBy(id => id, StringComparer.Ordinal)))
            ScoutingText("Lineup changed · these notes describe the earlier players", 14, ScoutingVenueInk);
        if (dates == 1) ScoutingText("Hear another date to judge consistency", 13, Heard);
        else ScoutingText(desk.ScoutingPlayerNotes(dossier.ArtistId).First(l => l.StartsWith("Consistency:")), 14, Ink);
        int studioSamples = dossier.Observations.Count(o => o.Kind is ScoutingEvidenceKind.RehearsalSample or ScoutingEvidenceKind.DemoSample);
        if (studioSamples > 0) ScoutingText($"{studioSamples} rehearsal / demo {(studioSamples == 1 ? "sample" : "samples")} recorded · see full notes", 13, ScoutingArtistInk);
        if (dossier.Question != ScoutingQuestion.None) ScoutingText(PlayerDesk.ScoutingPlayerQuestionRead(dossier), 14, ScoutingArtistInk);
        if (PlayerDesk.ScoutingRoomGap(dossier, samples) is { } gap) {
            var hint = ScoutingText("Try a different room for a clearer read", 13, ScoutingVenueInk); hint.TooltipText = gap;
        }
    }
    private void ScoutingNote(string text) {
        int colon = text.IndexOf(':');
        if (colon < 0 || colon > 32) { ScoutingText(text, 15, Ink); return; }
        string Escape(string value) => value.Replace("[", "[lb]");
        var note = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false,
            SizeFlagsHorizontal = SizeFlags.ExpandFill, Text = "[b]" + Escape(text[..(colon + 1)]) + "[/b]" + Escape(text[(colon + 1)..]) };
        note.AddThemeFontOverride("normal_font", PaperTheme.Sans); note.AddThemeFontOverride("bold_font", PaperTheme.SansBold);
        note.AddThemeFontSizeOverride("normal_font_size", 15); note.AddThemeColorOverride("default_color", Ink);
        content.AddChild(note);
    }
    private static string CoverText(float amount) => amount <= 0f ? "No cover" : $"${amount:0.##} cover";

    private void ScoutingSetPreview(PlayerDesk desk, ScoutingOpportunity option, bool circuit = false, Action afterAction = null, bool linkVenue = true, bool compact = false) {
        var card = ScoutingPaperCard(option.Playing ? new Color("42624a") : ScoutingArtistInk);
        WithinScouting(card, () => {
            // Contract status rides on the name line, so a signed act is flagged before the hour is spent.
            string signedTo = ArtistManager.Instance.GetArtist(option.ArtistId)?.labelId is { Length: > 0 } labelId
                ? labelId == desk.Label?.labelId ? "on your roster" : "signed to " + (ChartManager.Instance.GetLabelName(labelId) ?? "another label") : null;
            ScoutingText((option.ArtistName ?? "Unannounced act") + (signedTo != null ? $"  ·  {signedTo}" : ""), 22, signedTo != null ? Heard : ScoutingArtistInk, PaperTheme.Serif);
            var room = ScoutingText(option.RoomName + (circuit ? " · " + DistanceModel.GetCityById(option.CityId)?.name : ""), 14, ScoutingVenueInk, PaperTheme.SansBold);
            if (linkVenue) {
                room.MouseFilter = MouseFilterEnum.Stop; room.MouseDefaultCursorShape = CursorShape.PointingHand;
                room.TooltipText = "Open venue information and calendar";
                room.GuiInput += input => { if (input is InputEventMouseButton mouse && mouse.Pressed && mouse.ButtonIndex == MouseButton.Left) OpenScoutingVenue(desk, option.RoomId); };
            }
            var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 12);
            var details = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            WithinScouting(details, () => {
                string date = LocalSceneRoomService.Date(option.Day).ToHeadlineString();
                ScoutingText($"{date} · {Hour12(option.StartMinute / 60)}–{Hour12(option.EndMinute / 60)}" + (option.Playing ? " · Playing now" : ""), 16, Ink, PaperTheme.SansSemiBold);
                string night = option.EndMinute > TimeManager.Instance.HardStopHour * 60 ? " · After 9 PM, fatigue builds twice as fast" : "";
                string timing = compact && !option.Playing ? $"Wait {StudioClockStrip.DurationText(option.WaitingMinutes)}" : $"{StudioClockStrip.DurationText(option.ListeningMinutes)} listening";
                ScoutingText($"{timing} · {CoverText(option.Admission)}" + (compact ? "" : night) + (circuit ? $" · {option.TravelMinutes / 60}h drive" : ""), 14, Heard);
                if (!circuit && option.LocalTravelMinutes > 0) {
                    string route = option.ListeningMinutes == 0 ? "The set ends before you'd arrive"
                        : option.Playing ? $"Arrive at {PlayerDesk.ClockText(desk.NowMinute + option.LocalTravelMinutes)}"
                        : $"Leave by {PlayerDesk.ClockText(Math.Max(0, option.StartMinute - option.LocalTravelMinutes))} for the start";
                    ScoutingText($"{StudioClockStrip.DurationText(option.LocalTravelMinutes)} travel · {route}", 14, Heard);
                }
                if (!circuit && desk.ShowsFatigue) {
                    int arrival = option.Day == desk.SceneDay
                        ? Math.Max(option.StartMinute, desk.NowMinute + option.LocalTravelMinutes) : option.StartMinute;
                    if (!option.Playing && option.ListeningMinutes > 0)
                        ScoutingText($"Ready for the set at {PlayerDesk.ClockText(arrival)}", 14, Heard);
                    if (option.Day == desk.SceneDay && desk.FatigueState != LabelManFatigueState.Fresh)
                        ScoutingText($"{desk.FatigueState} today · Scouting impressions are less reliable", 14, Rust);
                }
            });
            row.AddChild(details); content.AddChild(row);
            // An act that turned you down says so before you spend the hour on them again.
            if (!compact && !circuit && ArtistManager.Instance.GetArtist(option.ArtistId) is { } asked && desk.StillDeclining(asked))
                ScoutingText("They told you no, and nothing's changed for them since.", 14, Heard, PaperTheme.SerifItalic);
            else if (!compact && !circuit && ArtistManager.Instance.GetArtist(option.ArtistId) is { } back && desk.WaitingToBeHeardAgain(back))
                ScoutingText("They asked you to come and hear them again before they'd talk.", 14, Ink, PaperTheme.SerifItalic);
            // What the town is saying about them (signing step 7), each in its source's voice.
            if (!compact && !circuit && string.IsNullOrEmpty(ArtistManager.Instance.GetArtist(option.ArtistId)?.labelId))
                foreach (var lead in desk.LeadsFor(option.ArtistId, option.CityId, option.Day))
                    ScoutingText($"{lead.Source}: {lead.Text}", 14, lead.Voice == ExecutiveVoice.None ? ScoutingVenueInk : Ink, PaperTheme.Serif);
            // "GO & WAIT", not "WAIT": the header's WAIT 1h / 3h sit on the same screen and only pass time.
            var action = ScoutingSmallButton(circuit ? "DRIVE" : option.Playing ? "LISTEN" : "GO & WAIT");
            // The set you chose and walked to: the first-week card points at its LISTEN, and at no other row.
            if (!circuit && option.Playing && desk.IsAtSceneRoom(option.RoomId)) action.SetMeta("first_week_here", true);
            // Whose set it is: an act that asked to be heard again has its own next set pointed at.
            if (!circuit && option.ArtistId != null) action.SetMeta("scouting_artist", option.ArtistId);
            if (compact && option.Affordable && signedTo == null) action.SetMeta("first_week_map_set", true);
            // When it's over, so the first week can tell which sets fit before a visit later today.
            if (!circuit) action.SetMeta("set_ends", option.Day * 24 * 60 + option.EndMinute);
            action.Disabled = !circuit && (desk.InStudio || option.ListeningMinutes == 0 || option.Playing && desk.Label.cashReserves < option.Admission ||
                SceneRoomCatalog.Get(option.RoomId)?.PlaceId != LocalScenePersistenceService.SceneIdFor(desk.CurrentCityId));
            float immediateCost = circuit ? option.TravelCost : option.Playing ? option.Admission : 0;
            string costs = circuit ? $"One-way gas: {Money(option.TravelCost)}; return trip separate. Cash after driving at today's quote: {Money(desk.Label.cashReserves - immediateCost)}."
                : option.Playing ? $"Cash after admission at today's quote: {Money(desk.Label.cashReserves - option.Admission)}."
                : $"Waiting charges no admission. Cash after admission at today's quote: {Money(desk.Label.cashReserves - option.Admission)}. Future expenses and income may change this amount.";
            string trip = !circuit && option.LocalTravelMinutes > 0 ? $" Allow {option.LocalTravelMinutes} minutes to reach the venue." : "";
            action.TooltipText = $"{StudioClockStrip.DurationText(option.WaitingMinutes)} wait on the set day.{trip} {costs}\nWhile you wait the month's bills keep running and other labels keep making their moves. Check the bill and price on arrival.";
            GreyWhy(action, SceneRoomCatalog.Get(option.RoomId)?.PlaceId != LocalScenePersistenceService.SceneIdFor(desk.CurrentCityId) ? "This room is in another town: drive there first." : desk.InStudio ? "Finish the studio date first."
                : option.ListeningMinutes == 0 ? "The set ends before you can reach the room." : "Not enough cash for the admission.");
            var clock = TimeManager.Instance;
            ScoutingTimeRisk(desk, action, circuit ? LocalSceneRoomService.Day(clock.CurrentDate) : option.Day,
                circuit ? clock.CurrentHour * 60 + clock.CurrentMinute + option.TravelMinutes : option.Playing ? option.EndMinute : option.StartMinute);
            card.TooltipText = action.TooltipText;
            action.Pressed += () => ActUntilDay(circuit || option.Playing ? 0 : option.Day, () => {
                string result;
                bool ok = circuit ? desk.DriveTo(option.CityId, out result) : option.Playing
                    ? desk.ListenSceneAppearance(option.BillId, option.EventId, out result)
                    : desk.WaitForSceneAppearance(option.BillId, option.EventId, out result);
                if (ok && !circuit && option.Playing) OpenTheSet(desk);
                Say(result, ok); if (ok) afterAction?.Invoke(); return ok;
            });
            row.AddChild(action);
            if (compact && option.LocalTravelMinutes > 0 && selectedTownPin != option.RoomId) {
                var route = ScoutingSmallButton("PLAN TRIP");
                route.Pressed += () => OpenCityMap(option.RoomId);
                row.AddChild(route);
            }
        });
    }

    private void OpenScoutingVenue(PlayerDesk desk, string roomId) {
        var room = SceneRoomCatalog.Get(roomId); if (room == null) return;
        var modal = PaperModal.Open(this, room.Name, 960);
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(0, 660), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        var page = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; page.AddThemeConstantOverride("separation", 10);
        scroll.AddChild(page); modal.Body.AddChild(scroll);
        int selectedDay = LocalSceneRoomService.Day(TimeManager.Instance.CurrentDate);
        int calendarOffsetWeeks = 0;
        void Fill() {
            foreach (Node child in page.GetChildren()) { page.RemoveChild(child); child.QueueFree(); }
            WithinScouting(page, () => ScoutingVenueSheet(desk, room, selectedDay, day => { selectedDay = day; Fill(); },
                () => { if (scoutingView == "ACT NOTEBOOK" || theSetQueue.Count > 0) modal.Close(); else Fill(); }, calendarOffsetWeeks,
                step => { calendarOffsetWeeks += step; selectedDay = LocalSceneRoomService.Day(TimeManager.Instance.CurrentDate) + calendarOffsetWeeks * 7; Fill(); }, Fill));
        }
        Fill(); modal.AddButton("CLOSE", null);
    }

    /// <summary>A venue's card: the room, its booker, and its posted calendar with the selected day's bill. Shared by the
    /// venue modal and the A&amp;R tab's opening view; <paramref name="refill"/> redraws whichever holds it.</summary>
    private void ScoutingVenueSheet(PlayerDesk desk, SceneRoomProfile room, int selectedDay, Action<int> select, Action afterAction,
        int calendarOffsetWeeks, Action<int> shift, Action refill, bool calendarFirst = false) {
        var clock = TimeManager.Instance; var date = clock.CurrentDate;
        string lateBills = desk.ShowsFatigue && SceneRoomCatalog.HasNightHours(room, System.DayOfWeek.Saturday)
            ? " · See the calendar for late bills" : "";
        ScoutingText($"{SceneRoomCharacter.KindName(room.Kind)} · about {SceneLiveEconomics.Capacity(room)} people · usual hours {Hour12(room.OpenHour)}–{Hour12(room.CloseHour)}" + lateBills, 14, Heard);
        // Where you are (playtest 2026-11-05: introducing yourself here used to work from anywhere in town).
        var whereRow = new HBoxContainer(); whereRow.AddThemeConstantOverride("separation", 12);
        var whereText = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill, VerticalAlignment = VerticalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        whereText.AddThemeFontSizeOverride("font_size", 14);
        bool here = desk.IsAtSceneRoom(room.Id);
        string presentId = desk.PresentRoomId;
        whereText.Text = here ? "You're here." : room.PlaceId != LocalScenePersistenceService.SceneIdFor(desk.CurrentCityId) ? "This venue is in another town."
            : presentId != null ? $"You're at {SceneRoomCatalog.Get(presentId)?.Name}. Talking to this booker means going over." : "You're elsewhere in town. Talking to this booker means going over.";
        whereText.AddThemeColorOverride("font_color", here ? new Color("42624a") : ScoutingVenueInk);
        whereRow.AddChild(whereText);
        if (!here && room.PlaceId == LocalScenePersistenceService.SceneIdFor(desk.CurrentCityId)) {
            var go = ScoutingSmallButton($"GO HERE · {desk.SceneRoomTravelMinutes(room.Id)}min");
            go.Disabled = !desk.CanGoToSceneRoom(room.Id, out string goWhy);
            go.TooltipText = go.Disabled ? goWhy : "Travel to this venue. Hearing or waiting for a set here includes the trip.";
            go.Pressed += () => Act(() => { bool ok = desk.GoToSceneRoom(room.Id, out string result); Say(result, ok); refill(); return ok; });
            whereRow.AddChild(go);
        }
        content.AddChild(whereRow);
        // On the A&R tab the calendar and tonight's bill lead; the room's character and booker follow.
        if (calendarFirst) ScoutingVenueCalendar(desk, room, selectedDay, select, afterAction, calendarOffsetWeeks, shift);
        var info = new HBoxContainer(); info.AddThemeConstantOverride("separation", 24);
        var identity = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1 };
        var sound = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1 };
        WithinScouting(identity, () => {
            ScoutingText("THE ROOM", 14, ScoutingVenueInk, PaperTheme.SansBold);
            ScoutingText(room.Programming(date.year), 16, Ink, PaperTheme.Serif);
            ScoutingText(SceneRoomCharacter.Crowd(room.Kind), 14, Heard);
        });
        WithinScouting(sound, () => {
            ScoutingText("LISTENING CONDITIONS", 14, ScoutingVenueInk, PaperTheme.SansBold);
            ScoutingText(SceneRoomCharacter.HearingText(room.Kind), 14, Ink);
            ScoutingText(SceneRoomCharacter.Talk(room.Kind), 13, Heard);
        });
        info.AddChild(identity); info.AddChild(sound); content.AddChild(info);
        var contact = new HBoxContainer(); contact.AddThemeConstantOverride("separation", 12);
        var contactInfo = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        bool known = desk.KnowsSceneBooker(room.Id);
        WithinScouting(contactInfo, () => {
            ScoutingText(known ? room.ContactName + " · Booker" : "Booker · You haven't met yet", 16, ScoutingVenueInk, PaperTheme.SansBold);
            ScoutingText(known ? "In your Rolodex · knows this venue's acts and dates" : "Introduce yourself at the venue during posted hours.", 13, Heard);
        });
        contact.AddChild(contactInfo);
        var meet = ScoutingSmallButton(known ? $"ASK FOR A TIP · {PlayerDesk.BookerTipMinutes}min" : $"INTRODUCE YOURSELF · 15min");
        if (known) {
            int nowMinute = clock.CurrentHour * 60 + clock.CurrentMinute;
            string away = desk.NotAtRoomReason(room);
            meet.Disabled = away != null || nowMinute < room.OpenHour * 60 ||
                nowMinute + PlayerDesk.BookerTipMinutes > room.CloseHour * 60 || !clock.CanAffordMinutes(PlayerDesk.BookerTipMinutes);
            meet.TooltipText = $"{PlayerDesk.BookerTipMinutes}min · no fee. Ask for an announced set worth hearing; this creates no listening evidence.";
            GreyWhy(meet, away ?? "The booker is in during posted venue hours, and you need a quarter of an hour left in your day.");
            meet.Pressed += () => Act(() => { bool ok = desk.AskSceneBooker(room.Id, out string result); Say(result, ok); refill(); return ok; });
        } else {
            meet.Disabled = !desk.CanIntroduceSceneBooker(room.Id, out string reason);
            meet.TooltipText = meet.Disabled ? reason : "15min · no fee. Meet the venue's booker and add them to your Rolodex.";
            meet.Pressed += () => Act(() => { bool ok = desk.IntroduceSceneBooker(room.Id, out string result); Say(result, ok); refill(); return ok; });
        }
        contact.AddChild(meet); content.AddChild(contact);
        if (!calendarFirst) ScoutingVenueCalendar(desk, room, selectedDay, select, afterAction, calendarOffsetWeeks, shift);
        if (LocalScenes.Institutions && room.IsPerformance) {
            var toggle = ScoutingSmallButton("SUPPORT THIS VENUE"); content.AddChild(toggle);
            var support = new VBoxContainer { Visible = false, SizeFlagsHorizontal = SizeFlags.ExpandFill }; content.AddChild(support);
            toggle.Pressed += () => support.Visible = !support.Visible;
            WithinScouting(support, () => {
                var program = SceneEcosystemService.Programs.FirstOrDefault(p => p.RoomId == room.Id && p.ThroughDay >= LocalSceneRoomService.Day(date));
                if (program != null) Body($"Funded program: {LocalSceneRoomService.Date(program.StartDay).ToHeadlineString()}–{LocalSceneRoomService.Date(program.ThroughDay).ToHeadlineString()}.");
                else {
                    var fund = ScoutingSmallButton($"FUND 13-WEEK PROGRAM · {Money(SceneEcosystemService.ProgramCost)}");
                    fund.TooltipText = "One extra set per performance night, starting in two weeks. Paid upfront; your operating reserve must remain.";
                    fund.Pressed += () => Act(() => { bool ok = desk.FundSceneProgram(room.Id, out string result); Say(result, ok); refill(); return ok; }); content.AddChild(fund);
                }
            });
        }
    }

    private void ScoutingVenueCalendar(PlayerDesk desk, SceneRoomProfile room, int selectedDay, Action<int> select, Action afterAction, int offsetWeeks, Action<int> shift) {
        var clock = TimeManager.Instance; int today = LocalSceneRoomService.Day(clock.CurrentDate);
        var bills = LocalSceneRoomService.AnnouncedCalendar(room.PlaceId, clock.CurrentDate).Where(b => b.RoomId == room.Id).ToArray();
        // Two weeks of real posted dates; no suggested or generated performances.
        DateTime start = new(clock.CurrentDate.year, clock.CurrentDate.month, clock.CurrentDate.day);
        start = start.AddDays(-(int)start.DayOfWeek + offsetWeeks * 7);
        Heading("POSTED CALENDAR");
        var nav = new HBoxContainer(); nav.AddThemeConstantOverride("separation", 8);
        var range = new Label { Text = start.ToString("MMM d") + " – " + start.AddDays(20).ToString("MMM d, yyyy"), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        range.AddThemeFontOverride("font", PaperTheme.SansSemiBold); range.AddThemeColorOverride("font_color", ScoutingVenueInk);
        nav.AddChild(range);
        var previous = Btn("‹"); previous.CustomMinimumSize = new Vector2(34, 28); previous.Disabled = offsetWeeks == 0; previous.TooltipText = "Previous week";
        previous.Pressed += () => shift(-1); nav.AddChild(previous);
        var next = Btn("›"); next.CustomMinimumSize = new Vector2(34, 28); next.TooltipText = "Next week of posted dates";
        int lastVisibleDay = LocalSceneRoomService.Day(new GameDate(start.Year, start.Month, start.Day)) + 20;
        next.Disabled = !bills.Any(b => b.Day > lastVisibleDay);
        next.Pressed += () => shift(1); nav.AddChild(next); content.AddChild(nav);
        ScoutingText("Green: playing now  ·  Blue: upcoming  ·  Gray: past / no bill  ·  Red: cancelled", 13, Heard);
        var grid = new GridContainer { Columns = 7, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        grid.AddThemeConstantOverride("h_separation", 6); grid.AddThemeConstantOverride("v_separation", 6);
        foreach (string day in new[] { "SUN", "MON", "TUE", "WED", "THU", "FRI", "SAT" }) {
            var label = new Label { Text = day, HorizontalAlignment = HorizontalAlignment.Center }; label.AddThemeColorOverride("font_color", Heard); grid.AddChild(label);
        }
        for (int i = 0; i < 21; i++) {
            var actual = start.AddDays(i); var gameDate = new GameDate(actual.Year, actual.Month, actual.Day);
            int day = LocalSceneRoomService.Day(gameDate);
            var posted = bills.Where(b => b.Day == day).ToArray();
            bool future = posted.Any(b => b.Status == SceneBillStatus.Scheduled && (day > today || day == today && b.EndHour * 60 > clock.CurrentHour * 60 + clock.CurrentMinute));
            bool playing = day == today && posted.Any(b => b.Status == SceneBillStatus.Scheduled && b.StartHour <= clock.CurrentHour && b.EndHour > clock.CurrentHour);
            bool cancelled = posted.Length > 0 && posted.All(b => b.Status == SceneBillStatus.Cancelled);
            Color ink = cancelled ? new Color("8b322d") : playing ? new Color("315e3c") : future ? ScoutingArtistInk : Heard;
            var date = Btn(actual.ToString("MMM d") + (playing ? "\nNOW" : cancelled ? "\nCANCELLED" : future ? "\nBILL" : "\n—"));
            date.SetMeta("scouting_day", day);
            date.SizeFlagsHorizontal = SizeFlags.ExpandFill; date.CustomMinimumSize = new Vector2(0, 54);
            date.AddThemeFontSizeOverride("font_size", 13);
            foreach (string key in new[] { "font_color", "font_hover_color", "font_pressed_color" }) date.AddThemeColorOverride(key, ink);
            date.AddThemeStyleboxOverride("normal", new StyleBoxFlat { BgColor = day == selectedDay ? new Color("efe1b2") : future ? new Color("dde7e8") : cancelled ? new Color("ecd3ca") : new Color("e6dfcd"),
                BorderColor = day == selectedDay ? ink : new Color("bbac8b"), BorderWidthLeft = day == selectedDay ? 3 : 1,
                BorderWidthBottom = 1, BorderWidthTop = 1, BorderWidthRight = 1, ContentMarginTop = 4, ContentMarginBottom = 4 });
            date.TooltipText = posted.Length == 0 ? "No posted bill" : string.Join("\n", posted.SelectMany(b => b.Appearances.Select(a => $"{Hour12(a.StartHour)} · {ArtistManager.Instance.GetArtist(a.ArtistId)?.stageName ?? "Unavailable act"}")));
            date.Pressed += () => select(day); grid.AddChild(date);
        }
        content.AddChild(grid);
        ScoutingText(LocalSceneRoomService.Date(selectedDay).ToHeadlineString(), 18, ScoutingVenueInk, PaperTheme.Serif);
        var selectedBills = bills.Where(b => b.Day == selectedDay).ToArray();
        if (selectedBills.Length == 0) { ScoutingText("No bill posted for this date.", 14, Heard); return; }
        foreach (var bill in selectedBills) foreach (var slot in bill.Appearances) {
            string eventId = ScenePerformanceService.EventId(bill, slot);
            int now = clock.CurrentHour * 60 + clock.CurrentMinute;
            bool playing = bill.Day == today && slot.StartHour * 60 <= now && slot.EndHour * 60 > now;
            bool future = bill.Day > today || bill.Day == today && slot.StartHour * 60 > now;
            bool scheduled = bill.Status == SceneBillStatus.Scheduled && slot.Status == SceneBillStatus.Scheduled;
            bool outsideHours = slot.EndHour * 60 > desk.VenueStopMinute(room, bill);
            if (!scheduled || !future && !playing || outsideHours || desk.ScoutingDossiers.Any(d => d.Observations.Any(o => o.EventId == eventId && o.Kind == ScoutingEvidenceKind.Performance))) {
                bool cancelled = bill.Status == SceneBillStatus.Cancelled || slot.Status == SceneBillStatus.Cancelled;
                ScoutingText($"{Hour12(slot.StartHour)} · {ArtistManager.Instance.GetArtist(slot.ArtistId)?.stageName ?? "Unavailable act"} · " + (cancelled ? "Cancelled" : outsideHours ? "Outside working hours" : "Heard / past"), 14, Heard); continue;
            }
            float admission = bill.Day == today ? desk.AdmissionForVisit(bill, room, now) : SceneLiveEconomics.Admission(room, bill.Year);
            var option = new ScoutingOpportunity { BillId = bill.Id, EventId = eventId, ArtistId = slot.ArtistId, ArtistName = ArtistManager.Instance.GetArtist(slot.ArtistId)?.stageName,
                RoomId = room.Id, RoomName = room.Name, CityId = room.PlaceId, Day = bill.Day, StartMinute = slot.StartHour * 60, EndMinute = slot.EndHour * 60,
                Playing = playing, WaitingMinutes = Math.Max(0, slot.StartHour * 60 - (bill.Day == today ? now : clock.WorkdayStartHour * 60)),
                ListeningMinutes = slot.EndHour * 60 - (playing ? now : slot.StartHour * 60), Admission = admission };
            ScoutingSetPreview(desk, option, afterAction: afterAction, linkVenue: false);
            if (playing) ScoutingListenerControls(desk, bill, eventId);
        }
    }
}
