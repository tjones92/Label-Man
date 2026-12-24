using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class PlayerDeskPanel {
    private string selectedSceneRoomId;
    // Playtest 2026-11-04: the venue card with its POSTED CALENDAR was the screen the player wanted first, so the tab
    // opens on it; NEXT SETS is the shortcut list beside it.
    // NEXT SETS first: the venue calendars were the first screen a new player met (playtest 2026-11-25).
    private bool showScoutingItinerary = true;
    private string inlineVenueId;
    private int? inlineVenueDay;
    private int inlineVenueWeeks;
    private void SceneRoomsBoard(PlayerDesk desk) {
        ScoutingMeetingAgenda(desk);
        var modes = new HBoxContainer { Theme = PaperTheme.Files(), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        modes.AddThemeConstantOverride("separation", 4);
        RuleUnderTabs(modes);
        var browse = FileChoice("VENUES & CALENDARS", !showScoutingItinerary, () => { showScoutingItinerary = false; Refresh(); });
        browse.TooltipText = "Each local venue's room, booker and posted calendar.";
        var sets = FileChoice("NEXT SETS", showScoutingItinerary, () => { showScoutingItinerary = true; Refresh(); });
        sets.TooltipText = "The next sets you can reach today, soonest first.";
        CutDividerTab(browse); CutDividerTab(sets);
        modes.AddChild(sets); modes.AddChild(browse); content.AddChild(modes);
        if (showScoutingItinerary && LocalScenes.ScoutingExperience && !LocalScenes.ScoutingExperienceObserver) ScoutingItineraryBoard(desk);
        else ScoutingVenueBoard(desk);
        // The other work at the rooms only matters once it applies (an act to book, records to sell, a demo someone can pay
        // for), so it folds into one bar that appears when it does instead of three walls of text on the first morning.
        bool book = desk.Roster.Any() || desk.FavourActs().Count > 0;
        bool sell = desk.Label != null && PlayerDesk.RoomTablesActive(desk.CurrentCityId) &&
            (desk.PressedSinglesOnHand().Any() || SceneRoomCatalog.ForPlace(desk.CurrentCityId).Any(r => desk.TableRightsAt(r.Id) != null));
        bool demos = desk.Label != null && LocalScenes.Rooms &&
            (desk.DemoJobs.Any(j => j.Status == PlayerDesk.DemoStatus.Booked) || desk.DemoProspects(desk.CurrentCityId).Any(p => p.Block == null));
        var work = new[] { book ? "BOOK YOUR ACTS" : null, sell ? "SELL RECORDS" : null, demos ? "PAID DEMOS" : null }.Where(w => w != null).ToArray();
        if (work.Length > 0)
            ScoutingSection("scout-room-work", "AT THE ROOMS  —  " + string.Join("  ·  ", work), false, () => {
                if (book) BookYourActs(desk);
                if (sell) SellAtTheRooms(desk);
                if (demos) PaidDemos(desk);
            });
        ScoutingSceneContacts(desk);
    }

    /// <summary>Early-game F1: record tables at the town's rooms on their show nights. Rights come from the booker (or
    /// your act being on the bill); the table goes up an hour before the first set and settles when the bill ends.</summary>
    private void SellAtTheRooms(PlayerDesk desk) {
        if (desk.Label == null || !PlayerDesk.RoomTablesActive(desk.CurrentCityId)) return;
        var rooms = SceneRoomCatalog.ForPlace(desk.CurrentCityId).Where(PlayerDesk.RoomSellsRecords).ToList();
        ScoutingText("SELL AT THE ROOMS", 18, ScoutingVenueInk, PaperTheme.SansBold);
        ScoutingText($"A record table needs the booker's say-so (ask him in person, {PlayerDesk.TableRightsHours}h) or one of your acts on the bill. " +
            "Set up an hour before the first set and stay to the end; you sell to whoever came, and the same regulars don't buy a record twice. " +
            "A night that doesn't go ahead sells nothing.", 14, Heard);
        foreach (var room in rooms) {
            var rights = desk.TableRightsAt(room.Id);
            var last = desk.LastTableRightsAsk(room.Id);
            string state = rights != null ? $"table through {LocalSceneRoomService.Date(rights.ExpiresDay).ToShortString()}, room takes {rights.Cut:P0}"
                : last != null && !last.Granted ? $"said no on {LocalSceneRoomService.Date(last.AskedDay).ToShortString()}"
                : $"no table yet (room would take {PlayerDesk.RoomTableCut(room.Kind):P0})";
            ScoutingText($"{room.Name} ({SceneRoomCharacter.KindName(room.Kind)}): {state}.", 14, Ink);
        }
        var ask = new HFlowContainer(); ask.AddThemeConstantOverride("h_separation", 8);
        var roomPick = Option(); foreach (var r in rooms) roomPick.AddItem(r.Name);
        var askBtn = Btn($"ASK FOR A TABLE  ({PlayerDesk.TableRightsHours}h)");
        askBtn.Pressed += () => Act(() => {
            var room = rooms[Mathf.Clamp(roomPick.Selected, 0, rooms.Count - 1)];
            bool ok = desk.AskForTableRights(room.Id, out string message); Say(message, ok); return true;
        });
        ask.AddChild(roomPick); ask.AddChild(askBtn); content.AddChild(ask);

        var nights = desk.RoomTableNights(desk.CurrentCityId).Take(6).ToList();
        var onHand = desk.PressedSinglesOnHand().ToList();
        if (nights.Count == 0) { ScoutingText("No announced nights where you can put a table out.", 14, Heard); return; }
        int today = LocalSceneRoomService.Day(TimeManager.Instance.CurrentDate);
        foreach (var night in nights) {
            var row = new HFlowContainer(); row.AddThemeConstantOverride("h_separation", 8);
            var when = LocalSceneRoomService.Date(night.Bill.Day);
            var label = new Label { Text = $"{night.Room.Name}, {when.ToHeadlineString()} {Hour12(night.Bill.StartHour)}–{Hour12(night.Bill.EndHour)}" +
                (night.OwnAct ? " · your act is on the bill" : "") };
            label.AddThemeColorOverride("font_color", Ink);
            row.AddChild(label);
            if (night.Bill.Day == today && onHand.Count > 0) {
                var pick = Option(); foreach (var s in onHand) pick.AddItem($"{s.Title} ({s.OnHand})");
                var work = Btn($"WORK THE TABLE  (to {Hour12(night.Bill.EndHour)})");
                var room = night.Room;
                work.Pressed += () => Act(() => {
                    var (recordId, _, _) = onHand[Mathf.Clamp(pick.Selected, 0, onHand.Count - 1)];
                    bool ok = desk.WorkRoomTable(room.Id, recordId, out string message); Say(message, ok); return true;
                });
                row.AddChild(pick); row.AddChild(work);
            }
            content.AddChild(row);
        }
    }

    /// <summary>Early-game §7.1: paid demos. Unsigned acts on tonight's bills you could pitch between sets, and the demos
    /// already booked, with their held deposits. The act pays the room and the dub; the label earns the producer's fee.</summary>
    private void PaidDemos(PlayerDesk desk) {
        if (desk.Label == null || !LocalScenes.Rooms) return;
        var prospects = desk.DemoProspects(desk.CurrentCityId);
        var booked = desk.DemoJobs.Where(j => j.Status == PlayerDesk.DemoStatus.Booked).ToList();
        if (prospects.Count == 0 && booked.Count == 0) return;
        ScoutingText("PAID DEMOS", 18, ScoutingVenueInk, PaperTheme.SansBold);
        ScoutingText($"Produce a demo for an unsigned act in a hired room: they pay the room and an acetate dub up front (held for the room, not yours), " +
            $"and your ${PlayerDesk.DemoProducerFee:N0} when you hand it over. They keep their song and their freedom; you get to hear them work. " +
            $"Pitch them at the bar between sets ({PlayerDesk.DemoOfferHours}h).", 14, Heard);
        foreach (var job in booked) {
            var row = new HFlowContainer(); row.AddThemeConstantOverride("h_separation", 8);
            var label = new Label { Text = $"{job.ArtistName} at {job.RoomName}, {LocalSceneRoomService.Date(job.Day).ToHeadlineString()} {Hour12(job.StartHour)}, {job.Hours}h · " +
                $"deposit ${job.DepositHeld:N2} held · your fee ${job.Fee:N0}" };
            label.AddThemeColorOverride("font_color", Ink);
            row.AddChild(label);
            string id = job.Id;
            var produce = Btn($"PRODUCE IT  ({job.Hours}h)");
            produce.Pressed += () => Act(() => { bool ok = desk.ProduceDemo(id, out string m); Say(m, ok); return ok; });
            var cancel = Btn("CALL IT OFF");
            cancel.TooltipText = "Free a day or more ahead; on the day the room bills you half its fee.";
            cancel.Pressed += () => Act(() => { bool ok = desk.CancelDemo(id, out string m); Say(m, ok); return ok; });
            row.AddChild(produce); row.AddChild(cancel);
            content.AddChild(row);
        }
        // Acts who can't pay for a demo are one summary line, not a row each.
        int cannot = prospects.Count(p => p.Block != null);
        if (cannot > 0) ScoutingText($"{Plural.Of(cannot, "other act")} on tonight's bills can't take a demo right now (most can't raise the money).", 13, Heard);
        foreach (var (act, bill, block) in prospects) {
            if (block != null) continue;
            var row = new HFlowContainer(); row.AddThemeConstantOverride("h_separation", 8);
            var quote = block == null ? desk.DemoQuoteFor(act) : null;
            var label = new Label { Text = $"{act.stageName}, on at {SceneRoomCatalog.Get(bill.RoomId)?.Name} {Hour12(bill.StartHour)}–{Hour12(bill.EndHour)}" +
                (quote != null ? $" · ${quote.Gross:N0} at {quote.RoomName} on {LocalSceneRoomService.Date(quote.Day).ToShortString()}" : $" · {block}") };
            label.AddThemeColorOverride("font_color", block == null ? Ink : Heard);
            row.AddChild(label);
            if (block == null) {
                string artistId = act.artistId;
                var pitch = Btn($"PITCH A DEMO  ({PlayerDesk.DemoOfferHours}h)");
                pitch.Pressed += () => Act(() => { bool ok = desk.OfferDemo(artistId, out string m); Say(m, ok); return ok; });
                row.AddChild(pitch);
            }
            content.AddChild(row);
        }
    }

    /// <summary>Early-game §6.3: ask a room's booker for a night for one of your acts, and see what was promised and what
    /// came of it. Only rooms whose music suits the act are offered; the night list is the room's open nights past the
    /// announced calendar. A booking is an opportunity, not a show, until the set is played.</summary>
    private void BookYourActs(PlayerDesk desk) {
        var acts = desk.Roster.ToList();
        int signed = acts.Count;
        acts.AddRange(desk.FavourActs());   // unsigned acts you hold a number for: a favour, no commission (signing step 4)
        if (acts.Count == 0) return;
        var date = TimeManager.Instance.CurrentDate;
        var rooms = SceneRoomCatalog.ForPlace(desk.CurrentCityId).Where(r => r.IsPerformance).ToList();
        ScoutingText("BOOK YOUR ACTS", 18, ScoutingVenueInk, PaperTheme.SansBold);
        ScoutingText($"See a booker in person (1h, from {PlayerDesk.BookerFromHour - 12} p.m. until his room closes) and ask for a night, for one of your acts or as a favour to an unsigned act you can reach. " +
            "He can say no; a yes goes on that night's bill when it is drawn up, and only a played set counts. The door money is the band's.", 14, Heard);
        foreach (var b in LocalSceneRoomService.Bookings.Where(b => b.LabelId == desk.Label.labelId).OrderByDescending(b => b.Day).Take(6)) {
            var room = SceneRoomCatalog.Get(b.RoomId);
            string state = b.Status == SceneBillStatus.Performed ? "played" : b.Status == SceneBillStatus.Cancelled ? "fell through" : b.Billed ? "on the bill" : "promised";
            ScoutingText($"{ArtistManager.Instance.GetArtist(b.ArtistId)?.stageName ?? "?"} at {room?.Name ?? b.RoomId}, {LocalSceneRoomService.Date(b.Day).ToHeadlineString()}: {state}. {b.Note}", 14, Ink);
        }
        if (rooms.Count == 0) return;
        var form = new HFlowContainer(); form.AddThemeConstantOverride("h_separation", 8);
        var actPick = Option();
        for (int i = 0; i < acts.Count; i++) actPick.AddItem(i < signed ? acts[i].stageName : acts[i].stageName + " (unsigned: a favour)");
        var roomPick = Option(); var nightPick = Option();
        var nights = new System.Collections.Generic.List<int>();
        int first = LocalSceneRoomService.FirstBookableDay;
        void FillNights() {
            nightPick.Clear(); nights.Clear();
            var room = rooms[Mathf.Clamp(roomPick.Selected, 0, rooms.Count - 1)];
            for (int d = first; d <= first + LocalSceneRoomService.BookingHorizonDays; d++)
                if (SceneLiveEconomics.OpenOn(room, LocalSceneRoomService.Date(d).DayOfWeek)) { nights.Add(d); nightPick.AddItem(LocalSceneRoomService.Date(d).ToHeadlineString()); }
        }
        foreach (var r in rooms) roomPick.AddItem(r.Name);
        roomPick.ItemSelected += _ => FillNights();
        FillNights();
        var pitch = Btn($"PITCH THE BOOKER  ({PlayerDesk.BookerPitchHours}h)");
        pitch.Pressed += () => Act(() => {
            if (nights.Count == 0) { Say("That room has no open nights in the booking window.", false); return true; }
            var room = rooms[Mathf.Clamp(roomPick.Selected, 0, rooms.Count - 1)];
            var act = acts[Mathf.Clamp(actPick.Selected, 0, acts.Count - 1)];
            bool ok = desk.PitchActToBooker(room.Id, act.artistId, nights[Mathf.Clamp(nightPick.Selected, 0, nights.Count - 1)], out string message);
            Say(message, ok);
            return true;
        });
        form.AddChild(actPick); form.AddChild(roomPick); form.AddChild(nightPick); form.AddChild(pitch);
        content.AddChild(form);
    }
    private void ScoutingSceneContacts(PlayerDesk desk) {
        var news = desk.LocalSceneNews();
        ScoutingSection("scout-scene-contacts", news.Count > 0 ? $"LOCAL REPORTS & CONTACTS ({news.Count} unread)" : "LOCAL REPORTS & CONTACTS", false, () => {
            Body(news.Count == 0 ? "LOCAL SCENE — no unread reports." : "LOCAL SCENE — since your last recap");
            foreach (var item in news) Body($"{LocalSceneRoomService.Date(item.AvailableDay).ToHeadlineString()} · {item.Source}: {item.Text}" +
                (item.ArtistId != null && desk.SceneDiscoveries.Any(d => d.ArtistId == item.ArtistId) ? " You have heard this act before." : ""));
            if (news.Count > 0) { var read = Btn(LocalScenes.ScoutingExperience && !LocalScenes.ScoutingExperienceObserver ? "SAVE LOCAL REPORTS & MARK READ" : "MARK LOCAL REPORTS READ"); read.TooltipText = "Save public signing reports on the cards you already have, including the back of the box. No time or money spent; reports do not grant a hold."; read.Pressed += () => { desk.MarkSceneNewsRead(); Refresh(); }; content.AddChild(read); }
            foreach (string lead in desk.SceneLeadNotes()) Body(lead);
            if (ContactNetworkService.Enabled) {
                foreach (string contactTip in desk.ContactTipNotes()) Body(contactTip);
                var ask = Btn("ASK YOUR MUSICIANS WHO THEY KNOW  (1h)");
                ask.TooltipText = "Former bandmates, session partners and house-band players your roster knows: who is free, and where the rest play now.";
                ask.Pressed += () => Act(() => { bool ok = desk.AskAround(out string result); Say(result, ok); return ok; });
                content.AddChild(ask);
            }
            if (LocalScenes.ExtendedWorld) {
                Body("SOURCE OFFICES — introductions bring demo submissions to your US label. Contracts and recording arrangements remain separate.");
                var sourcePlaces = SceneSourceService.Profiles.Select(p => p.PlaceId).Concat(SceneSourceService.Institutions.Select(i => i.PlaceId)).ToArray();
                var sourceRow = new HBoxContainer();
                var office = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
                foreach (string place in sourcePlaces) office.AddItem(ScenePlaceRegistry.Get(place).Name +
                    (ScenePlaceRegistry.Get(place).CountryCode == "GB" ? " (UK)" : " (US)"));
                var source = Btn("");
                void UpdateSource() {
                    string place = sourcePlaces[office.Selected];
                    bool connected = SceneSourceService.Connection(desk.Label, place, ChartManager.Instance.GetCurrentChartWeek()) != null;
                    source.Text = connected ? "REVIEW DEMOS  (2h)" : "ARRANGE INTRODUCTION  ($150 · 2h)";
                    source.TooltipText = SceneSourceService.Profile(place)?.BusinessPath ?? SceneSourceService.Institutions.First(i => i.PlaceId == place).Practice;
                }
                office.ItemSelected += _ => UpdateSource(); UpdateSource();
                source.Pressed += () => Act(() => { string place = sourcePlaces[office.Selected]; string result;
                    bool ok = SceneSourceService.Connection(desk.Label, place, ChartManager.Instance.GetCurrentChartWeek()) != null ?
                        desk.ReviewSourceDemos(place, out result) : desk.ArrangeSourceIntroduction(place, out result); Say(result, ok); return ok; });
                sourceRow.AddChild(office); sourceRow.AddChild(source); content.AddChild(sourceRow);
            }
        });
    }

    /// <summary>One button per local venue, and the picked venue's card beneath: the room, its booker and its calendar.
    /// Fixed-height buttons, so picking a venue never moves the row under the cursor.</summary>
    private void ScoutingVenueBoard(PlayerDesk desk) {
        var date = TimeManager.Instance.CurrentDate;
        int hour = TimeManager.Instance.CurrentHour, today = LocalSceneRoomService.Day(date);
        var rooms = SceneRoomCatalog.ForPlace(desk.CurrentCityId).ToArray();
        if (rooms.Length == 0) { ScoutingText("No venues posted in this town.", 14, Heard); return; }
        var calendar = LocalSceneRoomService.Calendar(desk.CurrentCityId, date);
        SceneBill NextBill(SceneRoomProfile room) => calendar.Where(b => b.RoomId == room.Id && (b.Day > today || b.Day == today && b.EndHour > hour))
            .OrderBy(b => b.Day).ThenBy(b => b.StartHour).FirstOrDefault();
        // Default: the room playing now, else the soonest posted bill.
        if (rooms.All(r => r.Id != inlineVenueId)) {
            inlineVenueId = rooms.OrderBy(r => NextBill(r) is { } b ? b.Day * 24 + b.StartHour : int.MaxValue).First().Id;
            inlineVenueDay = null; inlineVenueWeeks = 0;
        }
        var picker = new HFlowContainer(); picker.AddThemeConstantOverride("h_separation", 6); picker.AddThemeConstantOverride("v_separation", 6);
        foreach (var room in rooms) {
            var next = NextBill(room);
            bool open = LocalSceneRoomService.CurrentBill(room.Id, date, hour) != null;
            string when = open ? "playing now" : next == null ? "no bill posted" : next.Day == today ? $"tonight {Hour12(next.StartHour)}"
                : $"{LocalSceneRoomService.Date(next.Day).ShortMonthName} {LocalSceneRoomService.Date(next.Day).day} {Hour12(next.StartHour)}";
            string id = room.Id;
            var pick = ChoiceButton($"{room.Name}\n{when}",inlineVenueId == id, () => { inlineVenueId = id; inlineVenueDay = null; inlineVenueWeeks = 0; RefreshKeepingScroll(); });
            pick.CustomMinimumSize = new Vector2(200, 54);
            pick.SetMeta("scouting_room_id", id);
            pick.TooltipText = $"{SceneRoomCharacter.KindName(room.Kind)} · about {SceneLiveEconomics.Capacity(room)} people · {room.Programming(date.year)}";
            picker.AddChild(pick);
        }
        content.AddChild(picker);
        var selected = SceneRoomCatalog.Get(inlineVenueId);
        int day = inlineVenueDay ?? (NextBill(selected) is { } nb && inlineVenueWeeks == 0 ? nb.Day : today + inlineVenueWeeks * 7);
        var card = ScoutingPaperCard(ScoutingVenueInk);
        WithinScouting(card, () => {
            ScoutingText(selected.Name, 22, ScoutingVenueInk, PaperTheme.Serif);
            ScoutingVenueSheet(desk, selected, day, d => { inlineVenueDay = d; RefreshKeepingScroll(); }, null, inlineVenueWeeks,
                step => { inlineVenueWeeks = Math.Max(0, inlineVenueWeeks + step); inlineVenueDay = today + inlineVenueWeeks * 7; RefreshKeepingScroll(); }, RefreshKeepingScroll, calendarFirst: true);
        });
    }

    private void ScoutingItineraryBoard(PlayerDesk desk) {
        var local = desk.ScoutingItinerary();
        // An act already under contract can't be signed, so an hour spent hearing them is wasted on a scout: list the
        // free acts and say how many signed ones were left off. Every set counts, not one per bill, so a second act on
        // the same night is not silently dropped.
        static bool UnderContract(ScoutingOpportunity o) => !string.IsNullOrEmpty(ArtistManager.Instance.GetArtist(o.ArtistId)?.labelId);
        var reachable = local.Where(o => o.Affordable).DistinctBy(o => o.EventId).ToArray();
        // Who's worth the hour (signing step 7): somebody new before an act you've heard, and an act that told you no
        // (with nothing changed since) last; then sets the town is talking about; then the soonest. A resident plays
        // nightly, so without this the list kept offering the act that had just turned you down.
        // An act that asked you to come and hear them again comes before all of them: that's the set they're waiting for you at.
        bool AskedBack(ScoutingOpportunity o) => ArtistManager.Instance.GetArtist(o.ArtistId) is { } act && desk.WaitingToBeHeardAgain(act);
        // An act you kept is worth another hour; one you tossed isn't.
        var cards = desk.ScoutingDossiers.ToDictionary(d => d.ArtistId, d => d.Priority);
        int Fresh(ScoutingOpportunity o) {
            var act = ArtistManager.Instance.GetArtist(o.ArtistId);
            return act == null ? 0 : desk.WaitingToBeHeardAgain(act) ? -1 : desk.StillDeclining(act) || cards.GetValueOrDefault(o.ArtistId) == ScoutingPriority.Archived ? 2
                : cards.GetValueOrDefault(o.ArtistId) is ScoutingPriority.Watch or ScoutingPriority.Pursue ? 0 : desk.HasScoutingEvidence(o.ArtistId) ? 1 : 0;
        }
        var free = reachable.Where(o => !UnderContract(o)).ToList();
        var options = free.Take(24).Concat(free.Where(AskedBack).Take(3)).DistinctBy(o => o.EventId)
            .Select((o, i) => (o, i, fresh: Fresh(o), talk: desk.LeadsFor(o.ArtistId, o.CityId, o.Day).Count > 0))
            .OrderBy(x => x.fresh).ThenByDescending(x => x.talk).ThenBy(x => x.i).DistinctBy(x => x.o.ArtistId).Take(desk.FirstWeekLooking ? FirstWeekListedSets : ListedSets).Select(x => x.o).ToArray();
        int signedLeftOff = reachable.Count(UnderContract);
        bool circuit = options.Length == 0 && signedLeftOff == 0;
        if (circuit) options = desk.ScoutingItinerary(true).Where(o => o.Affordable && o.TravelMinutes > 0 && !UnderContract(o)).DistinctBy(o => o.CityId).Take(2).ToArray();
        // On the first week's hearing line, the voices on tonight's rooms, so the player picks (audit §3.5).
        if (!circuit) foreach (var (voice, text) in desk.FirstWeekSetNotes(options)) content.AddChild(FirstWeekVoiceLine(voice, text));
        if (options.Length == 0) {
            Body(local.Count > 0 ? $"Lowest local price: {CoverText(local.Min(o => o.Admission))}. Check your cash or browse venues."
                : "No unheard local set fits your working hours. Browse venues, check nearby towns, or look through the card box.");
            return;
        }
        GigListing(desk, options, circuit, !circuit && signedLeftOff > 0);
    }
}
