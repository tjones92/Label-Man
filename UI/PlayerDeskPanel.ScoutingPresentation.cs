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
        ScoutingText(samples.Length == 1 ? "From one set." : $"From {samples.Length} sets on {dates} {(dates == 1 ? "date" : "dates")}.", 14, Heard);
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
    private static string CoverText(float amount) => amount <= 0f ? "No cover" : $"{(amount == MathF.Floor(amount) ? $"${amount:0}" : $"${amount:0.00}")} cover";

    private void OpenScoutingVenue(PlayerDesk desk, string roomId) {
        var room = SceneRoomCatalog.Get(roomId); if (room == null) return;
        var modal = PaperModal.Open(this, room.Name, 960);
        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(0, 660), HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        var page = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; page.AddThemeConstantOverride("separation", 10);
        scroll.AddChild(page); modal.Body.AddChild(scroll);
        int selectedDay = LocalSceneRoomService.Day(TimeManager.Instance.CurrentDate);
        void Fill() {
            foreach (Node child in page.GetChildren()) { page.RemoveChild(child); child.QueueFree(); }
            WithinScouting(page, () => ScoutingVenueSheet(desk, room, selectedDay, day => { selectedDay = day; Fill(); },
                () => { if (scoutingView == "CARD BOX" || theSetQueue.Count > 0) modal.Close(); else Fill(); }, Fill, narrow: true));
        }
        Fill(); modal.AddButton("CLOSE", null);
    }

}
