using System;
using System.Text.Json;
using Godot;

public static class ActGenreAnchorChecks {
    public static void Run() {
        int count = 0;
        void Check(bool ok, string name) {
            if (!ok) throw new InvalidOperationException(name);
            count++;
        }
        T Reload<T>(T value) => JsonSerializer.Deserialize<T>(
            JsonSerializer.Serialize(value, SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions);
        var act = new SimulatedArtist { artistId = "anchor", primaryGenre = Genre.Country, secondaryGenre = Genre.Folk };
        RecordRuntimeData Cut(string id, int peak, Genre genre = Genre.RnB) =>
            new(new Record { recordId = id, masterId = id, artistId = act.artistId,
                primaryGenre = genre, secondaryGenre = Genre.Country, releaseDate = new GameDate(1960, 1, 1) }) { peakPosition = peak };
        var first = Cut("side", 43);
        ActGenreAnchor.Configure(new[] { "--act-genre-anchor", "--act-genre-anchor-material" });
        ActGenreAnchor.Observe(act, first, 0, 1960);
        Check(act.hitHistory == null, "Uncharted and sub-40 releases create no evidence");
        first.peakPosition = 8;
        ActGenreAnchor.Observe(act, first, 0, 1960);
        ActGenreAnchor.Observe(act, first, 0, 1960);
        Check(act.hitHistory.evidence[Genre.RnB] == 1.5, "Jump and repeated callback");
        var reissue = Cut("again", 8);
        reissue.baseRecord.masterId = "side";
        ActGenreAnchor.Observe(act, reissue, 0, 1960);
        Check(act.hitHistory.evidence[Genre.RnB] == 1.5, "Reissue uses the master watermark");
        var old = RuntimeRecordSaveData.From(first).ToRuntime();
        var legacy = new SimulatedArtist();
        ActGenreAnchor.Observe(legacy, old, 0, 1960);
        Check(legacy.hitHistory == null, "Loading an outstanding chart peak does not award it again");
        act = Reload(act);
        old.peakPosition = 1;
        ActGenreAnchor.Observe(act, old, 0, 1960);
        Check(act.hitHistory.evidence[Genre.RnB] == 2, "Higher tier pays just the balance after save/load");
        var lp = Cut("album", 1, Genre.Jazz);
        lp.baseRecord.format = ReleaseFormat.Album;
        ActGenreAnchor.Observe(act, lp, 0, 1960);
        Check(act.hitHistory.evidence[Genre.Jazz] == 1, "LP pays half");
        Check(ActGenreAnchor.Read(act, 52, 1961).Evidence == 1 && act.hitHistory.evidence[Genre.RnB] == 2, "Pure 52-week decay");
        var pick = GenreSupplyService.ChooseGenreWithSelection(null, act, null, 1960, null, 0);
        Check(pick.RetainedAnchor && !pick.RetainedIdentity && pick.Genre == Genre.RnB, "Retain the hit without ratifying identity");
        Check(FanAttachment.Continuity(act, first.baseRecord, 1960) > .9, "Fans recognize an off-identity follow-up");
        var view = act.ProjectView(pick.Genre);
        Check(view.primaryGenre == Genre.RnB && view.secondaryGenre == Genre.Country && act.primaryGenre == Genre.Country,
            "A project does not mutate its act");
        var item = Reload(new ReleaseSlateItem { GenreBrief = new() { id = "a", week = 0, genre = pick.Genre, retainedAnchor = true } });
        var miss = Cut("miss", 85);
        miss.baseRecord.anchorProposalWeek = 0;
        ActGenreAnchor.Complete(act, miss);
        Check(act.hitHistory.misses == 0, "Pre-existing project cannot weaken a new hit");
        miss.baseRecord.anchorProposalWeek = 1;
        ActGenreAnchor.Complete(act, RuntimeRecordSaveData.From(miss).ToRuntime());
        Check(act.hitHistory.misses == 1, "Exposed miss after the hit counts");
        ActGenreAnchor.Observe(act, Cut("new", 1, Genre.Country), 4, 1960);
        Check(act.hitHistory.misses == 0 && ActGenreAnchor.Read(act, 4, 1960).Genre == Genre.Country &&
            item.GenreBrief.Selection.Genre == Genre.RnB, "New hit changes the next proposal only");
        item.GenreBrief.year = 1960;
        var booked = new System.Collections.Generic.Dictionary<Genre, int> { [Genre.RnB] = 2 };
        var slate = new ReleaseProgrammeState();
        slate.Items.Add(item);
        int Needed() => ActProjectBrief.Outstanding(new[] { Genre.RnB }, slate, booked, 1960).Length;
        Check(Needed() == 0 && booked[Genre.RnB] == 2, "A pending third project reserves the floor without booking supply");
        item.State = ReleaseSlateState.Cancelled;
        Check(Needed() == 1, "Cancellation releases the reservation");
        var late = new ReleaseSlateItem { ArtistId = "second", LabelId = "l" };
        slate.Items.Add(late);
        Check(Needed() == 1, "Appended slot has no brief yet");
        late.GenreBrief = item.GenreBrief;
        slate.BriefAssigned(late);
        Check(Needed() == 0 && slate.BelowGenreFloor(Genre.RnB, 1961, 2), "A brief holds its own year only");
        late.PreparedWeek = 3;
        Check(Needed() == 1, "Preparing a recording frees the hold");
        late.MaterialSearch = new() { Professional = true, SupplierId = "s", State = ProgrammeMaterialState.Pending };
        slate.SupplierAssigned(late);
        Check(slate.SupplierPending("s") && !slate.SupplierPending("other"), "A pending search reserves one supplier");
        slate.Items.Touch();
        Check(slate.SupplierPending("s"), "Reindexing preserves pending work");
        late.MaterialSearch.State = ProgrammeMaterialState.Ready;
        Check(!slate.SupplierPending("s"), "Delivery frees the supplier");
        var tied = new SimulatedArtist { primaryGenre = Genre.Folk };
        var reversed = new SimulatedArtist { primaryGenre = Genre.Folk };
        foreach (Genre g in new[] { Genre.Country, Genre.Jazz })
            ActGenreAnchor.Observe(tied, Cut(g.ToString(), 1, g), 3, 1960);
        foreach (Genre g in new[] { Genre.Jazz, Genre.Country })
            ActGenreAnchor.Observe(reversed, Cut(g.ToString(), 1, g), 3, 1960);
        Check(ActGenreAnchor.Read(tied, 3, 1960) == ActGenreAnchor.Read(reversed, 3, 1960), "Stable simultaneous hits");
        var strong = new SimulatedArtist { primaryGenre = Genre.Country };
        ActGenreAnchor.Observe(strong, Cut("a", 1, Genre.TraditionalPop), 5, 1960);
        var floor = GenreSupplyService.ChooseGenreWithSelection(null, strong, null, 1960, null, 0,
            new[] { Genre.Gospel }, chartWeek: 5);
        Check(floor.RetainedAnchor && !floor.UsedCandidateOverride, "Strong hit can bypass the floor");
        var next = ActGenreAnchor.Read(strong, 6, 1960);
        Check(ActGenreAnchor.Weight(next, StationFormat.Country, Genre.Country, 1960) > 1 &&
            ActGenreAnchor.Weight(next, StationFormat.Country, Genre.Jazz, 1960) < 1, "Home-format preference");
        ActGenreAnchor.Configure(Array.Empty<string>());
        Check(FanAttachment.Continuity(act, first.baseRecord, 1960) == .7, "Off restores tag-based continuity");
        GD.Print($"ACT_GENRE_ANCHOR_PASS checks={count}");
    }
}
