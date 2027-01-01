using System;
using System.Linq;
using Godot;

public partial class PlayerDeskPanel {
    private string expandedScoutingArtistId;
    private readonly System.Collections.Generic.Dictionary<string, Control> scoutingActHeaders = new();
    private void FocusScoutingAct(string artistId) {
        expandedScoutingArtistId = artistId;
        if (PlayerDesk.Instance is { } desk && FileCards(desk).FirstOrDefault(c => c.Dossier.ArtistId == artistId) is { Dossier: not null } card) openDivider = card.Divider;
        Refresh();
        GetTree().CreateTimer(0.03).Timeout += () => {
            if (scoutingActHeaders.TryGetValue(artistId, out var header) && IsInstanceValid(header) && !header.IsQueuedForDeletion())
                contentScroll.ScrollVertical += Mathf.RoundToInt(header.GlobalPosition.Y - contentScroll.GlobalPosition.Y);
        };
    }
    private void ShowLatestScoutingAct(PlayerDesk desk) {
        scoutingView = "CARD BOX";
        if (desk.Slate.LastOrDefault()?.Artist?.artistId is { } artistId) FocusScoutingAct(artistId);
    }
    // Keep nested controls inside their act even when another section changes content.
    private void ScoutingSection(string key, string title, bool defaultOpen, Action build) {
        var parent = content;
        bool open = sectionOpen.TryGetValue(key, out bool chosen) ? chosen : defaultOpen;
        var toggle = FoldHeading(title, open, size: 14);
        toggle.Pressed += () => { sectionOpen[key] = !open; RefreshKeepingScroll(); };
        parent.AddChild(toggle);
        if (!open) return;
        var body = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 8);
        parent.AddChild(body);
        content = body;
        try { build(); } finally { content = parent; }
    }

    /// <summary>A notebook act the player has since signed: it is the roster's now, so it leaves the scouting list.</summary>
    private static bool SignedByPlayer(PlayerDesk desk, string artistId) =>
        ArtistManager.Instance.GetArtist(artistId)?.labelId is { Length: > 0 } labelId && labelId == desk.Label?.labelId;

    private static string ShortDay(int day) { var d = LocalSceneRoomService.Date(day); return $"{d.ShortMonthName} {d.day}"; }

    /// <summary>Where a deal with an unsigned act stands, in a few words.</summary>
    private static string ScoutingDealStatus(PlayerDesk desk, SimulatedArtist artist, PlayerDesk.Prospect prospect) {
        var approach = desk.DirectApproaches.LastOrDefault(a => a.ArtistId == artist.artistId);
        int today = LocalSceneRoomService.Day(TimeManager.Instance.CurrentDate);
        switch (approach?.Status) {
            case ScoutingApproachStatus.Considering: return $"talking it over, answer by {ShortDay(approach.UntilDay)}";
            case ScoutingApproachStatus.Ready: return "they'll hear an offer";
            case ScoutingApproachStatus.Agreed when desk.Agreement(artist) != null:
                return desk.NextApproachStep(artist) is { } step ? "said yes, " + PlayerDesk.StepShort(step) : "said yes, sit down on terms";
            case ScoutingApproachStatus.Declined when desk.StillDeclining(artist): return "said no, " + ActDisposition.Short(desk.ReadDisposition(artist));
            case ScoutingApproachStatus.WantsAnotherLook when desk.WaitingToBeHeardAgain(artist): return "they want you to hear them again first";
        }
        if (prospect == null) return "talk to them to find out if they'd sign";
        string deal = PlayerDesk.SceneDealDescription(prospect);
        return deal == PlayerDesk.NoDealYet ? "no deal yet, nobody's asked them" : deal;
    }

    /// <summary>An open act card, in three zones (signing audit §3.1): what you heard, the one thing to do next, and a
    /// quiet row for filing and notes. Everything else (the next listen, bookers, other acts) folds under MORE.</summary>
    private void ScoutingActDetails(PlayerDesk desk, ScoutingDossier dossier) {
        var artist = ArtistManager.Instance.GetArtist(dossier.ArtistId);
        ScoutingSubhead("WHAT YOU'VE HEARD");
        ScoutingListeningSummary(desk, dossier);
        if (desk.RoadWord(dossier.ArtistId) is { } road) ScoutingText(road, 15, Ink, PaperTheme.SerifItalic);
        if (artist != null && string.IsNullOrEmpty(artist.labelId)) ScoutingOfferBar(desk, dossier, artist);
        else if (artist != null) {
            var talk = ScoutingSmallButton("TALK TO THEM");
            talk.TooltipText = "They're under contract, but you can still ask about their past label decisions.";
            talk.Pressed += () => OpenTheTalk(desk, dossier); content.AddChild(talk);
        }
        ScoutingFilingRow(desk, dossier, artist);
        ScoutingSection("scout-more:" + dossier.ArtistId, "MORE: NEXT LISTEN AND ASKING AROUND", false, () => {
            ScoutingSubhead("NEXT LISTEN");
            var question = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            foreach (var value in Enum.GetValues<ScoutingQuestion>()) question.AddItem(PlayerDesk.ScoutingQuestionText(value), (int)value);
            question.Select((int)dossier.Question);
            question.TooltipText = "What to listen for next time. Choosing it takes no time.";
            question.SetMeta("scouting_question", dossier.ArtistId);
            question.ItemSelected += index => { desk.SetScoutingQuestion(dossier.ArtistId, (ScoutingQuestion)question.GetItemId((int)index)); RefreshKeepingScroll(); };
            content.AddChild(question);
            var next = desk.NextReachableScoutingSet(dossier.ArtistId);
            if (next != null) ScoutingSetPreview(desk, next, dated: true, alone: true);
            else ScoutingText(desk.RoadWord(dossier.ArtistId) ?? "No date of theirs you haven't heard is posted nearby. Browse the venues or ask a booker.", 14, Heard);
            if (dossier.Observations.Any(o => o.Kind is ScoutingEvidenceKind.RivalInterest or ScoutingEvidenceKind.PublicReport)) {
                ScoutingSubhead("WHO ELSE IS INTERESTED");
                ScoutingText(desk.ScoutingCompetitionSummary(dossier.ArtistId), 14, ScoutingVenueInk);
            }
            ScoutingSubhead("ASK A BOOKER ABOUT " + dossier.ArtistName.ToUpperInvariant());
            ScoutingSourceQuestions(desk, dossier);
            if (desk.ScoutingOtherKnownLeads(dossier.ArtistId) is { } alternatives) {
                ScoutingSubhead("OTHER ACTS TO CONSIDER");
                Body(alternatives);
                ScoutingLossFollowThrough(desk, dossier.ArtistId);
            }
        });
    }

    private void ScoutingSubhead(string text) => ScoutingText(text, 13, Rust, PaperTheme.SansBold);

    /// <summary>A secondary verb set as ink, not as a button face: no box, small type, rust on hover.</summary>
    private static Button ScoutingQuietLink(string text) {
        var link = new Button { Text = text, Flat = true, SizeFlagsHorizontal = SizeFlags.ShrinkBegin, SizeFlagsVertical = SizeFlags.ShrinkCenter,
            FocusMode = FocusModeEnum.None, MouseDefaultCursorShape = CursorShape.PointingHand };
        link.AddThemeFontSizeOverride("font_size", 13);
        foreach (string state in new[] { "normal", "hover", "pressed", "focus" })   // no box padding: the ink sits on the card's text edge
            link.AddThemeStyleboxOverride(state, new StyleBoxEmpty { ContentMarginTop = 3, ContentMarginBottom = 3 });
        link.AddThemeColorOverride("font_color", Heard);
        link.AddThemeColorOverride("font_hover_color", Rust);
        link.AddThemeColorOverride("font_pressed_color", Rust);
        link.AddThemeColorOverride("font_hover_pressed_color", Rust);
        return link;
    }
    /// <summary>The button for a step before an agreed act signs.</summary>
    internal static string ApproachStepVerb(ScoutingApproachStep step) => step.Kind == ScoutingApproachStepKind.Parents
        ? "MEET THE FAMILY" : "SIT DOWN WITH THE MANAGER";

    /// <summary>Whether an act will hear an offer right now, so the card's primary goes straight to terms.</summary>
    private static bool ScoutingReadyForTerms(PlayerDesk desk, SimulatedArtist artist, PlayerDesk.Prospect prospect, bool waiting) =>
        !waiting && !desk.CanAskDirectApproach(artist) && desk.HasScoutingEvidence(artist.artistId) &&
        desk.CanTalkTerms(prospect ?? new PlayerDesk.Prospect { Artist = artist });

    /// <summary>Where the act stands with you: the last approach, a no that still holds, an answer pending, and whether
    /// the next step is the contract itself. Shared by the act card and The Set, so the two never disagree.</summary>
    private static (ScoutingDirectApproach Approach, bool Declined, bool Considering, bool Terms) ScoutingActStanding(PlayerDesk desk, SimulatedArtist artist) {
        var prospect = desk.Slate.FirstOrDefault(p => p.Artist?.artistId == artist.artistId);
        var approach = desk.DirectApproaches.LastOrDefault(a => a.ArtistId == artist.artistId);
        int today = LocalSceneRoomService.Day(TimeManager.Instance.CurrentDate);
        bool declined = desk.StillDeclining(artist);
        bool considering = approach?.Status == ScoutingApproachStatus.Considering;
        return (approach, declined, considering, ScoutingReadyForTerms(desk, artist, prospect, declined || considering));
    }

    /// <summary>The primary verb pressed: the contract when they'll hear an offer, otherwise the conversation.</summary>
    private void PressScoutingPrimary(PlayerDesk desk, ScoutingDossier dossier, bool terms) {
        if (desk.Slate.All(p => p.Artist?.artistId != dossier.ArtistId)) desk.OpenScoutingDossier(dossier.ArtistId, out _);
        var current = desk.Slate.FirstOrDefault(p => p.Artist?.artistId == dossier.ArtistId);
        if (terms && current != null) {
            bool ok = desk.ApproachToSign(current, out string result);
            if (ok) negotiating = current;
            Say(result, ok); Refresh(); return;
        }
        OpenTheTalk(desk, dossier);
    }

    /// <summary>The card's one primary verb, named for the next real step: TALK TO THEM (ask, arrange a meeting, get a
    /// number) or, once they'll hear an offer, SIT DOWN ON TERMS, which opens the contract.</summary>
    private void ScoutingOfferBar(PlayerDesk desk, ScoutingDossier dossier, SimulatedArtist artist) {
        var prospect = desk.Slate.FirstOrDefault(p => p.Artist?.artistId == dossier.ArtistId);
        var (approach, declined, considering, terms) = ScoutingActStanding(desk, artist);
        var bar = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        bar.AddThemeConstantOverride("separation", 14);
        // A yes with a step still to take: the family or the manager is the next verb. A holdout is settled at their set.
        // A visit still waiting on a time is picked in the conversation (the appointment book), so the verb is TALK TO THEM.
        var pick = desk.StepNeedingATime(artist);
        var step = pick ?? desk.NextApproachStep(artist);
        bool visit = pick == null && step != null && step.Kind is ScoutingApproachStepKind.Parents or ScoutingApproachStepKind.Manager;
        var offer = Primary(visit ? ApproachStepVerb(step) : terms ? "SIT DOWN ON TERMS" : "TALK TO THEM");
        offer.CustomMinimumSize = new Vector2(240, 42);
        offer.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        offer.TooltipText = visit && step.Minute is { } at ? $"In your diary: {PlayerDesk.WhenText(step.Day ?? 0, at)}, in their town. Takes {PlayerDesk.VisitHours(step.Kind)}h; on the day, you go there and wait for the hour."
            : pick != null ? "Their side offered two times. Pick one in the conversation, and it goes in your diary."
            : visit ? $"In their town, on or after {ShortDay(step.Day ?? 0)}. Takes {(step.Kind == ScoutingApproachStepKind.Parents ? PlayerDesk.FamilyVisitHours : PlayerDesk.ManagerSitDownHours)}h."
            : terms ? "Open the contract: their ask, your offer, and what it costs the label."
            : "Ask if they'd hear an offer, arrange a rehearsal or a demo, or get a number to call.";
        if (visit) offer.Pressed += () => {
            bool ok = desk.TakeApproachStep(artist.artistId, step.Kind, out string result, out var visitTerms);
            if (visitTerms != null) OpenVisitTerms(desk, visitTerms);
            else { Say(result, ok); Refresh(); }
        };
        else offer.Pressed += () => PressScoutingPrimary(desk, dossier, terms);
        bar.AddChild(offer);
        string hint;
        if (step != null) hint = $"They said yes. {PlayerDesk.StepAsk(step, artist)}";
        else if (desk.Agreement(artist) is { } yes && terms) hint = $"They said yes. Their yes holds until {ShortDay(PlayerDesk.AgreementHoldsUntil(yes))}.";
        else if (declined) hint = "They said no. " + ActDisposition.WhatWouldChange(desk.ReadDisposition(artist));
        else if (considering) hint = $"They're talking it over. Their answer comes by {ShortDay(approach.UntilDay)}.";
        else if (desk.WaitingToBeHeardAgain(artist)) {
            var again = desk.NextReachableScoutingSet(dossier.ArtistId);
            hint = "They want to see you again before they talk about a deal." + (again == null ? " " + desk.NoDateWord(dossier.ArtistId)
                : $" Next: {again.RoomName}, {ShortDay(again.Day)} at {Hour12(again.StartMinute / 60)}.");
        }
        else if (terms) hint = prospect != null ? $"They'll hear an offer. {PlayerDesk.SceneDealDescription(prospect)}." : "They'll hear an offer.";
        else if (desk.CanAskDirectApproach(artist)) hint = "Nobody's asked them about a record yet. Asking costs nothing.";
        else {
            var next = desk.NextReachableScoutingSet(dossier.ArtistId);
            hint = "Deals get talked over after a set you've heard that day." + (next == null ? " " + desk.NoDateWord(dossier.ArtistId)
                : $" Next: {next.RoomName}, {ShortDay(next.Day)} at {Hour12(next.StartMinute / 60)}.");
        }
        var note = new Label { Text = hint, AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill, VerticalAlignment = VerticalAlignment.Center };
        note.AddThemeFontSizeOverride("font_size", 14); note.AddThemeColorOverride("font_color", Heard);
        bar.AddChild(note);
        content.AddChild(bar);
    }

    /// <summary>One NOTES sheet for an act: every set heard, the room as you saw it, and where each piece came from. It
    /// replaces three read-only views (full notes, room impression, sources and coverage).</summary>
    private void OpenScoutingFullNotes(PlayerDesk desk, ScoutingDossier dossier) {
        var modal = PaperModal.Open(this, dossier.ArtistName + " · NOTES", 850);
        var scroll = ComparisonScroll(); var notes = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; notes.AddThemeConstantOverride("separation", 10);
        scroll.AddChild(notes); modal.Body.AddChild(scroll);
        WithinScouting(notes, () => {
            ScoutingSubhead("WHAT YOU'VE HEARD");
            var heard = desk.ScoutingPlayerNotes(dossier.ArtistId);
            foreach (string line in heard) ScoutingNote(line);
            // The notes already carry the audience line; the room section adds only what they don't say.
            var room = ScoutingAudience.RoomImpression(dossier).Where(line => !heard.Any(n => n.Contains(line))).ToList();
            if (room.Count > 0) {
                ScoutingSubhead("THE ROOM");
                foreach (string line in room) ScoutingText(line, 15, Ink);
            }
            var sources = desk.ScoutingProvenance(dossier.ArtistId).ToList();
            if (sources.Count > 0) {
                ScoutingSubhead("WHERE THIS CAME FROM");
                foreach (string line in sources) content.AddChild(FaintLine(line));
            }
        });
        modal.AddButton("CLOSE", null);
    }
    private void ScoutingLossFollowThrough(PlayerDesk desk, string artistId) {
        foreach (var lead in desk.ScoutingAlternativeLeads(artistId)) {
            Body($"{lead.ArtistName}: last heard at {lead.RoomName}, {LocalSceneRoomService.Date(lead.LastHeardDay).ToHeadlineString()}. " +
                (lead.NextSet == null ? "No unheard local set is announced within your working hours." :
                $"Next: {lead.NextSet.RoomName}, {LocalSceneRoomService.Date(lead.NextSet.Day).ToHeadlineString()}, {lead.NextSet.StartMinute / 60:00}:{lead.NextSet.StartMinute % 60:00}; {StudioClockStrip.DurationText(lead.NextSet.ListeningMinutes)} listening, {CoverText(lead.NextSet.Admission)} at the current quote."));
            var actions = new HFlowContainer();
            var notes = Btn("REVIEW " + lead.ArtistName.ToUpperInvariant());
            notes.Pressed += () => FocusScoutingAct(lead.ArtistId);
            actions.AddChild(notes);
            if (lead.NextSet is { } next) {
                var hear = Btn(next.Playing ? $"HEAR {lead.ArtistName.ToUpperInvariant()} ({next.ListeningMinutes}min · {Money(next.Admission)})" : "WAIT FOR " + lead.ArtistName.ToUpperInvariant());
                hear.Disabled = next.Playing && desk.Label.cashReserves < next.Admission;
                hear.TooltipText = "Follow this announced appearance. While you wait the month's bills keep running and other labels keep making their moves. Waiting doesn't hear the set, charge admission or reserve the act. Availability is checked again when you act.";
                ScoutingTimeRisk(desk, hear, next.Day, next.Playing ? next.EndMinute : next.StartMinute);
                GreyWhy(hear, "Not enough cash for the admission.");
                hear.Pressed += () => ActUntilDay(next.Playing ? 0 : next.Day, () => {
                    string result;
                    bool ok = next.Playing ? desk.ListenSceneAppearance(next.BillId, next.EventId, out result) :
                        desk.WaitForSceneAppearance(next.BillId, next.EventId, out result);
                    if (ok && next.Playing) OpenTheSet(desk);
                    Say(result, ok); return ok;
                }); actions.AddChild(hear);
            }
            content.AddChild(actions);
        }
    }
    private void ScoutingBusinessConversation(PlayerDesk desk, ScoutingDossier dossier, Action beforeAction = null) {
        var meeting = desk.PreviewScoutingBusinessMeeting(dossier.ArtistId);
        if (meeting == null) return;
        Body($"{meeting.SourceName} will talk after the set. Ask how they've dealt with labels before.");
        var ask = ScoutingSmallButton("PAST LABEL DECISIONS");
        ask.Disabled = !meeting.Available;
        ask.TooltipText = $"Ask about past label decisions. Their account may be incomplete and does not establish a current offer or deadline. {PlayerDesk.ActHistoryMinutes}min.";
        if (!meeting.Available) Body(meeting.UnavailableReason);
        ask.Pressed += () => Act(() => {
            beforeAction?.Invoke();
            bool ok = desk.AskScoutingBusinessHistory(dossier.ArtistId, meeting.QuoteId, out string result);
            Say(result, ok); return ok;
        }); content.AddChild(ask);
    }
    private void ScoutingSourceQuestions(PlayerDesk desk, ScoutingDossier dossier) {
        if (!LocalScenes.ScoutingExperience || LocalScenes.ScoutingExperienceObserver || !LocalScenes.Rooms) return;
        var rooms = dossier.Observations.Select(o => o.RoomId).Distinct().Select(SceneRoomCatalog.Get)
            .Where(r => r != null && r.PlaceId == LocalScenePersistenceService.SceneIdFor(desk.CurrentCityId)).ToArray();
        if (rooms.Length == 0) return;
        Body($"Ask a booker about {dossier.ArtistName} · {PlayerDesk.BookerQuestionMinutes}min · no fee, at the booker's venue. This adds a source's account, not another listening.");
        var choices = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var roomChoice = new OptionButton();
        foreach (var room in rooms) roomChoice.AddItem(room.Name + (desk.KnowsSceneBooker(room.Id) ? " — " + room.ContactName : " — booker not met"));
        var questionChoice = new OptionButton();
        foreach (var value in Enum.GetValues<ScoutingSourceQuestion>()) questionChoice.AddItem(PlayerDesk.ScoutingSourceQuestionText(value), (int)value);
        questionChoice.TooltipText = "Choose a source question; selecting or refreshing spends no time and creates no evidence.";
        var ask = Btn("ASK ABOUT " + dossier.ArtistName.ToUpperInvariant() + $" ({PlayerDesk.BookerQuestionMinutes}min · no fee)");
        var availability = FaintLine("");
        var introduce = ScoutingSmallButton("INTRODUCE YOURSELF · 15min");
        introduce.Pressed += () => Act(() => { bool ok = desk.IntroduceSceneBooker(rooms[roomChoice.Selected].Id, out string result); Say(result, ok); return ok; });
        var goThere = ScoutingSmallButton("GO TO THE VENUE");
        goThere.Pressed += () => Act(() => { bool ok = desk.GoToSceneRoom(rooms[roomChoice.Selected].Id, out string result); Say(result, ok); return ok; });
        // Playtest 2026-11-05: a once-a-week venue was the only way to reach an act. A booker who has had them in may give a number.
        var number = ScoutingSmallButton($"ASK FOR THEIR NUMBER · {PlayerDesk.AskBookerNumberMinutes}min");
        number.Pressed += () => Act(() => { bool ok = desk.AskBookerForNumber(rooms[roomChoice.Selected].Id, dossier.ArtistId, out string result); Say(result, ok); return ok; });
        ScoutingSourceAnswer preview = null;
        void UpdatePreview() {
            preview = desk.PreviewScoutingSource(rooms[roomChoice.Selected].Id, dossier.ArtistId,
                (ScoutingSourceQuestion)questionChoice.GetItemId(questionChoice.Selected));
            bool known = desk.KnowsSceneBooker(rooms[roomChoice.Selected].Id);
            ask.Disabled = !known || preview?.Available != true;
            questionChoice.Disabled = !known;
            introduce.Visible = !known;
            introduce.Disabled = !desk.CanIntroduceSceneBooker(rooms[roomChoice.Selected].Id, out string reason);
            introduce.TooltipText = introduce.Disabled ? reason : "15min · no fee. Add this booker to your Rolodex.";
            var selectedRoom = rooms[roomChoice.Selected];
            goThere.Text = $"GO TO THE VENUE · {desk.SceneRoomTravelMinutes(selectedRoom.Id)}min";
            goThere.Visible = !desk.IsAtSceneRoom(selectedRoom.Id);
            goThere.Disabled = !desk.CanGoToSceneRoom(selectedRoom.Id, out string goWhy);
            goThere.TooltipText = goThere.Disabled ? goWhy : "Travel to " + selectedRoom.Name + ". Bookers talk in their own venue.";
            string numberWhy = desk.BookerNumberBlocked(selectedRoom.Id, dossier.ArtistId);
            number.Visible = desk.ActNumber(dossier.ArtistId) == null;
            number.Disabled = numberWhy != null;
            number.TooltipText = numberWhy ?? "A booker who has had them play may pass on a number. The better they know you, the likelier; a no stands for the season.";
            availability.Text = preview == null ? "This source is unavailable." : preview.Available ?
                "Available during posted room hours; the conversation advances ordinary expenses and decisions." : preview.UnavailableReason;
            if (!known) availability.Text = "Meet this venue's booker before asking about the act.";
        }
        roomChoice.ItemSelected += _ => UpdatePreview(); questionChoice.ItemSelected += _ => UpdatePreview();
        ask.Pressed += () => Act(() => {
            bool ok = desk.AskScoutingSource(rooms[roomChoice.Selected].Id, dossier.ArtistId,
                (ScoutingSourceQuestion)questionChoice.GetItemId(questionChoice.Selected), preview?.QuoteId, out string result);
            Say(result, ok); return ok;
        });
        UpdatePreview(); choices.AddChild(roomChoice); choices.AddChild(goThere); choices.AddChild(introduce); choices.AddChild(questionChoice); choices.AddChild(availability); choices.AddChild(ask); choices.AddChild(number);
        content.AddChild(choices);
    }

}
