using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// The card box: every act you've heard, one index card each, filed behind dividers. The box sorts what it can (an act
/// that needs an answer comes to the front, an act on another label goes behind its own divider); you sort the rest as
/// you leave a set. One divider is open at a time, so the page stays short however many acts you hear.
/// </summary>
public partial class PlayerDeskPanel {
	private enum CardDivider { NeedsYou, Keepers, JustHeard, SignedElsewhere, OnYourLabel, Back }
	private readonly record struct FiledCard(ScoutingDossier Dossier, SimulatedArtist Act, CardDivider Divider, string Stamp, Color Ink);

	private static readonly Color CardPen = new("294b66"), StampGreen = new("3f6246");
	private const string KeepCard = "KEEP THE CARD", TossCard = "TOSS IT", LetThemGo = "LET THEM GO";
	/// <summary>The divider the player opened; null shows the first that has cards.</summary>
	private CardDivider? openDivider;

	private static string DividerTitle(CardDivider divider) => divider switch {
		CardDivider.NeedsYou => "NEEDS YOU", CardDivider.Keepers => "KEEPERS", CardDivider.JustHeard => "JUST HEARD",
		CardDivider.SignedElsewhere => "SIGNED ELSEWHERE", CardDivider.OnYourLabel => "ON YOUR LABEL", _ => "BACK OF THE BOX"
	};

	private static string DividerNote(CardDivider divider) => divider switch {
		CardDivider.NeedsYou => "They're waiting on you, or somebody else is after them.",
		CardDivider.Keepers => "Acts worth another listen.",
		CardDivider.JustHeard => "Not sorted yet. Pull a card to talk to them or file it.",
		CardDivider.SignedElsewhere => "Another label has them. Pull a card to read your notes.",
		CardDivider.OnYourLabel => "They're on the roster now.",
		_ => "Acts you passed on."
	};

	/// <summary>Where a card belongs, and the stamp on it, read from the same facts the conversation uses.</summary>
	private static FiledCard FileCard(PlayerDesk desk, ScoutingDossier dossier, ILookup<string, ScoutingDirectApproach> approaches) {
		var act = ArtistManager.Instance.GetArtist(dossier.ArtistId);
		FiledCard In(CardDivider divider, string stamp = null, Color? ink = null) => new(dossier, act, divider, stamp, ink ?? RubberStamp.Red);
		if (act == null) return In(CardDivider.Back, "Gone");
		if (SignedByPlayer(desk, dossier.ArtistId)) return In(CardDivider.OnYourLabel);
		if (dossier.Priority == ScoutingPriority.Archived) return In(CardDivider.Back, string.IsNullOrEmpty(act.labelId) ? null : "Signed");
		if (!string.IsNullOrEmpty(act.labelId)) return In(CardDivider.SignedElsewhere);

		var status = approaches[act.artistId].LastOrDefault()?.Status;
		if (status == ScoutingApproachStatus.Agreed && desk.Agreement(act) != null) return In(CardDivider.NeedsYou, "Said yes", StampGreen);
		if (desk.FirstCall(act) != null) return In(CardDivider.NeedsYou, "They called", StampGreen);
		if (desk.RivalOfferLine(act.artistId) != null) return In(CardDivider.NeedsYou, "Rival offer");
		if (status == ScoutingApproachStatus.Ready) return In(CardDivider.NeedsYou, "Will talk", StampGreen);
		if (desk.WaitingToBeHeardAgain(act)) return In(CardDivider.NeedsYou, "Hear again", RubberStamp.Blue);
		if (desk.RivalInterestLine(act.artistId) != null) return In(CardDivider.NeedsYou, "Rival calling");

		var pile = dossier.Priority is ScoutingPriority.Watch or ScoutingPriority.Pursue ? CardDivider.Keepers : CardDivider.JustHeard;
		if (status == ScoutingApproachStatus.Considering) return In(CardDivider.Keepers, "Thinking", RubberStamp.Blue);
		if (desk.StillDeclining(act)) return In(pile, "Said no");
		return In(pile, dossier.Priority == ScoutingPriority.Pursue ? "Pursue" : null);
	}

	private static List<FiledCard> FileCards(PlayerDesk desk) {
		var approaches = desk.DirectApproaches.ToLookup(a => a.ArtistId);
		return desk.ScoutingDossiers.Select(d => FileCard(desk, d, approaches)).ToList();
	}

	private void CardBox(PlayerDesk desk) {
		scoutingActHeaders.Clear();
		var cards = FileCards(desk);
		string founding = desk.HasFoundingAct ? desk.FoundingActSummary() : null;
		if (cards.Count == 0 && founding == null) return;

		var dividers = Enum.GetValues<CardDivider>().Where(d => cards.Any(c => c.Divider == d) || d == CardDivider.OnYourLabel && founding != null).ToArray();
		var open = openDivider is { } chosen && dividers.Contains(chosen) ? chosen : dividers[0];
		var tabs = new HBoxContainer { Name = "CardDividers", Theme = PaperTheme.Files(), SizeFlagsHorizontal = SizeFlags.ExpandFill };
		tabs.AddThemeConstantOverride("separation", 4);
		RuleUnderTabs(tabs);
		content.AddChild(tabs);
		foreach (var divider in dividers) {
			var tab = FileChoice($"{DividerTitle(divider)}  {cards.Count(c => c.Divider == divider)}", divider == open, () => {
				openDivider = divider;
				expandedScoutingArtistId = null;
				OfficeFoley.Play(this, "card", -10f);
				Refresh();
			});
			tab.SetMeta("card_divider", divider.ToString());
			CutDividerTab(tab);
			tabs.AddChild(tab);
		}
		ScoutingText(DividerNote(open), 16, Heard, PaperTheme.SerifItalic);

		// The front of the pile first: what's waiting on you by how pressing it is, the rest by when you heard them.
		var filed = cards.Where(c => c.Divider == open)
			.OrderByDescending(c => c.Dossier.Priority == ScoutingPriority.Pursue)
			.ThenByDescending(c => c.Dossier.Observations.LastOrDefault()?.AcquiredDay).ToList();
		if (filed.FirstOrDefault(c => c.Dossier.ArtistId == expandedScoutingArtistId) is { Dossier: not null } pulled) {
			PulledCard(desk, pulled);
			filed.Remove(pulled);
		}
		if (open == CardDivider.OnYourLabel) { SignedToYou(desk, filed, founding); return; }
		if (filed.Count == 0) return;
		var grid = new GridContainer { Columns = 3, SizeFlagsHorizontal = SizeFlags.ExpandFill };
		grid.AddThemeConstantOverride("h_separation", 14);
		grid.AddThemeConstantOverride("v_separation", open == CardDivider.SignedElsewhere ? 2 : 12);
		content.AddChild(grid);
		foreach (var card in filed) grid.AddChild(open == CardDivider.SignedElsewhere ? NameOnly(card) : IndexCard(desk, card));
	}

	/// <summary>A card standing in the box: face, name, the line you'd write about them, and where things stand.</summary>
	private Control IndexCard(PlayerDesk desk, FiledCard card) {
		string id = card.Dossier.ArtistId;
		var stock = PaperStyleBox.Sheet(new Color("f5ecd2"), 12, 10, 5, new Color("b59e70"));
		stock.Burn = 0.35f; stock.Falloff = 0.35f; stock.ShadowAlpha = 0.3f;
		var face = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 116) };
		face.AddThemeStyleboxOverride("panel", stock);
		var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		row.AddThemeConstantOverride("separation", 12);
		face.AddChild(row);
		if (card.Act != null) row.AddChild(new PortraitPhoto().Set(Portraits.Act(card.Act), new Vector2(72, 90), PhotoFinish.Glossy, id));
		var writing = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
		writing.AddThemeConstantOverride("separation", 2);
		row.AddChild(writing);
		var name = GigLabel(card.Dossier.ArtistName, PaperTheme.Elite, 21, Ink);
		name.AutowrapMode = TextServer.AutowrapMode.Off; name.ClipText = true; name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
		writing.AddChild(name);
		writing.AddChild(new ColorRect { Color = new Color("b5584a", 0.75f), CustomMinimumSize = new Vector2(0, 2), MouseFilter = MouseFilterEnum.Ignore });
		writing.AddChild(GigLabel(desk.ScoutingCardLine(id) ?? "You haven't heard them play yet.", PaperTheme.SerifItalic, 18, CardPen));
		var foot = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ExpandFill };
		foot.AddThemeConstantOverride("separation", 8);
		writing.AddChild(foot);
		var heard = GigLabel(CardFootLine(card), PaperTheme.Typed, 13, Heard);
		heard.SizeFlagsHorizontal = SizeFlags.ExpandFill; heard.SizeFlagsVertical = SizeFlags.ShrinkEnd;
		foot.AddChild(heard);
		if (card.Stamp != null) {
			var stamp = new RubberStamp().Set(card.Stamp, card.Ink, -0.07f, 12);
			stamp.SizeFlagsVertical = SizeFlags.ShrinkEnd;
			foot.AddChild(stamp);
		}
		var pull = CardButton(id, card.Dossier.ArtistName);
		pull.TooltipText = "Pull " + card.Dossier.ArtistName + "'s card.";
		pull.MouseEntered += () => face.SelfModulate = new Color(1.06f, 1.05f, 1.02f);
		pull.MouseExited += () => face.SelfModulate = Colors.White;
		face.AddChild(pull);
		return face;
	}

	private static string CardFootLine(FiledCard card) {
		string genre = card.Act != null ? GenreNameFormatter.Format(card.Act.primaryGenre) : null;
		var last = card.Dossier.Observations.LastOrDefault(o => o.Kind == ScoutingEvidenceKind.Performance);
		string when = last != null ? "heard " + ShortDay(last.OccurredDay ?? last.AcquiredDay) : null;
		return string.Join(", ", new[] { genre, when }.Where(s => !string.IsNullOrEmpty(s)));
	}

	/// <summary>The whole face of a card is its button, laid clear over the writing.</summary>
	private Button CardButton(string artistId, string name) {
		var pull = new Button { Flat = true, FocusMode = FocusModeEnum.All, MouseDefaultCursorShape = CursorShape.PointingHand, AccessibilityName = name };
		foreach (string state in new[] { "normal", "hover", "pressed", "disabled" }) pull.AddThemeStyleboxOverride(state, new StyleBoxEmpty());
		pull.AddThemeStyleboxOverride("focus", new StyleBoxFlat { DrawCenter = false, BorderColor = CardPen,
			BorderWidthLeft = 2, BorderWidthRight = 2, BorderWidthTop = 2, BorderWidthBottom = 2 });
		pull.SetMeta("scouting_card", artistId);
		pull.Pressed += () => { OfficeFoley.Play(this, "card", -8f); FocusScoutingAct(artistId); };
		return pull;
	}

	/// <summary>An act you can't sign is a line in the directory, not a card.</summary>
	private Control NameOnly(FiledCard card) {
		var line = ScoutingQuietLink($"{card.Dossier.ArtistName}, {ChartManager.Instance.GetLabelName(card.Act.labelId) ?? "another label"}");
		line.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		line.Alignment = HorizontalAlignment.Left;
		line.ClipText = true;
		line.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
		line.TooltipText = line.Text;
		line.AddThemeFontOverride("font", PaperTheme.Typed);
		line.AddThemeFontSizeOverride("font_size", 16);
		line.AddThemeColorOverride("font_color", Ink);
		line.SetMeta("scouting_card", card.Dossier.ArtistId);
		line.Pressed += () => { OfficeFoley.Play(this, "card", -8f); FocusScoutingAct(card.Dossier.ArtistId); };
		return line;
	}

	private void SignedToYou(PlayerDesk desk, List<FiledCard> filed, string founding) {
		foreach (var card in filed) {
			var dossier = card.Dossier;
			var row = new HBoxContainer(); row.AddThemeConstantOverride("separation", 10);
			var name = ScoutingSmallButton(dossier.ArtistName);
			name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
			name.Alignment = HorizontalAlignment.Left;
			name.TooltipText = "Open their page on the roster.";
			name.Pressed += () => {
				managingArtistId = dossier.ArtistId;
				browsingCovers = false;
				OpenAtTab("ROSTER");
			};
			row.AddChild(name);
			var notes = ScoutingSmallButton("SCOUTING NOTES");
			notes.TooltipText = "What you heard before you signed them.";
			notes.Pressed += () => OpenScoutingFullNotes(desk, dossier);
			row.AddChild(notes);
			content.AddChild(row);
		}
		if (founding != null) ScoutingText(founding, 15, Heard, PaperTheme.Typed);
	}

	/// <summary>The card in your hand: everything you know about the act, what to do next, and where to file it.</summary>
	private void PulledCard(PlayerDesk desk, FiledCard card) {
		var dossier = card.Dossier;
		var artist = card.Act;
		var stock = PaperStyleBox.Sheet(new Color("f7efd9"), 24, 18, 14, new Color("a88f5f"));
		stock.Burn = 0.5f; stock.Falloff = 0.4f;
		var sheet = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		sheet.AddThemeStyleboxOverride("panel", stock);
		content.AddChild(sheet);
		sheet.SetMeta("scouting_open", dossier.ArtistId);
		scoutingActHeaders[dossier.ArtistId] = sheet;
		var body = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		body.AddThemeConstantOverride("separation", 9);
		sheet.AddChild(body);
		WithinScouting(body, () => {
			var head = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
			head.AddThemeConstantOverride("separation", 20);
			content.AddChild(head);
			if (artist != null) head.AddChild(new PortraitPhoto().Set(Portraits.Act(artist), new Vector2(104, 130), PhotoFinish.Glossy, dossier.ArtistId));
			var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
			column.AddThemeConstantOverride("separation", 3);
			head.AddChild(column);
			WithinScouting(column, () => {
				ScoutingText(dossier.ArtistName, 30, Ink, PaperTheme.Elite);
				content.AddChild(new ColorRect { Color = new Color("b5584a", 0.75f), CustomMinimumSize = new Vector2(0, 2), MouseFilter = MouseFilterEnum.Ignore });
				if (artist == null) ScoutingText("An old entry. This act is no longer around.", 16, Ink, PaperTheme.Typed);
				else {
					var prospect = desk.Slate.FirstOrDefault(p => p.Artist?.artistId == dossier.ArtistId);
					string standing = string.IsNullOrEmpty(artist.labelId) ? Phrase.Capitalize(ScoutingDealStatus(desk, artist, prospect))
						: "Signed to " + (ChartManager.Instance.GetLabelName(artist.labelId) ?? "another label");
					ScoutingText($"{GenreNameFormatter.Format(artist.primaryGenre)}. {standing}.", 16, Ink, PaperTheme.Typed);
				}
				var last = dossier.Observations.LastOrDefault(o => o.Kind == ScoutingEvidenceKind.Performance);
				if (last != null) ScoutingText($"Last heard at {last.RoomName ?? SceneRoomCatalog.Get(last.RoomId)?.Name ?? "an unknown room"}, {ShortDay(last.OccurredDay ?? last.AcquiredDay)}.", 16, Heard, PaperTheme.Typed);
				// A band says so when a relative handles them; any other manager you learn about when you ask.
				if (last != null && artist != null && string.IsNullOrEmpty(artist.labelId) && ManagerIdentity.Today(artist) is { Kind: ManagerKind.Family } family)
					ScoutingText($"\"{ManagerIdentity.BandSays(family)}\" ({family.Name})", 16, CardPen, PaperTheme.SerifItalic);
				if (artist != null && (desk.RivalOfferLine(artist.artistId) ?? desk.RivalInterestLine(artist.artistId)) is { } rival)
					ScoutingText(rival, 16, Rust, PaperTheme.SerifItalic);
			});
			if (card.Stamp != null) head.AddChild(new RubberStamp().Set(card.Stamp, card.Ink, -0.09f, 17));
			var back = ScoutingSmallButton("PUT IT BACK");
			back.SizeFlagsVertical = SizeFlags.ShrinkBegin;
			back.SetMeta("scouting_put_back", dossier.ArtistId);
			back.Pressed += () => { expandedScoutingArtistId = null; OfficeFoley.Play(this, "card", -10f); RefreshKeepingScroll(); };
			head.AddChild(back);
			ScoutingActDetails(desk, dossier);
		});
	}

	/// <summary>Where the pulled card goes back: the front of the pile, the keepers or the back of the box.</summary>
	private void ScoutingFilingRow(PlayerDesk desk, ScoutingDossier dossier, SimulatedArtist artist) {
		var row = new HFlowContainer { Theme = PaperTheme.Files() };
		row.AddThemeConstantOverride("h_separation", 6);
		bool elsewhere = artist != null && !string.IsNullOrEmpty(artist.labelId);
		if (artist != null && !SignedByPlayer(desk, dossier.ArtistId)) {
			var under = GigLabel("File under", PaperTheme.SerifItalic, 17, Heard);
			under.AutowrapMode = TextServer.AutowrapMode.Off;
			under.SizeFlagsVertical = SizeFlags.ShrinkCenter;
			row.AddChild(under);
			var places = elsewhere
				? new[] { (ScoutingPriority.Discovered, "SIGNED ELSEWHERE", "Another label has them."), (ScoutingPriority.Archived, "BACK OF THE BOX", "Pass on this act. Your notes stay on the card.") }
				: new[] {
					(ScoutingPriority.Watch, "KEEPERS", "Keep an eye on them. A rival that moves on a keeper has to come and compete for them."),
					(ScoutingPriority.Pursue, "TOP OF THE PILE", "A keeper you mean to sign. Their card goes to the front."),
					(ScoutingPriority.Archived, "BACK OF THE BOX", "Pass on this act. Your notes stay on the card."),
				};
			foreach (var (priority, text, help) in places) {
				bool here = elsewhere && priority != ScoutingPriority.Archived ? dossier.Priority != ScoutingPriority.Archived : dossier.Priority == priority;
				var place = FileChoice(text, here, () => {
					expandedScoutingArtistId = null;
					desk.SetScoutingPriority(dossier.ArtistId, priority);
					OfficeFoley.Play(this, "card", -8f);
					// A card you kept stays in your hand; one you passed on is gone from the pile.
					if (priority == ScoutingPriority.Archived) RefreshKeepingScroll(); else FocusScoutingAct(dossier.ArtistId);
				});
				place.TooltipText = help;
				place.SetMeta("scouting_filing", dossier.ArtistId);
				place.SetMeta("scouting_file_as", (int)priority);
				row.AddChild(place);
			}
			row.AddChild(new Control { CustomMinimumSize = new Vector2(18, 0), MouseFilter = MouseFilterEnum.Ignore });
		}
		var notes = ScoutingSmallButton("NOTES");
		notes.TooltipText = "Every set you've heard, the room, and where each piece of what you know came from.";
		notes.Pressed += () => OpenScoutingFullNotes(desk, dossier);
		row.AddChild(notes);
		content.AddChild(row);
	}

	/// <summary>Leaving a set means sorting the act: keep the card or toss it in the back of the box. An act you can't sign
	/// sorts itself.</summary>
	private void DrawSetSorting(PlayerDesk desk, ScoutingDossier dossier, SimulatedArtist artist, VBoxContainer decisions, string next, Action leave) {
		void Choice(VBoxContainer into, string caption, string detail, Action sort) =>
			GigChoice(into, caption, detail).Pressed += () => { sort?.Invoke(); OfficeFoley.Play(this, "card", -8f); leave(); };
		if (dossier == null || artist == null || !string.IsNullOrEmpty(artist.labelId)) {
			Choice(decisions, LetThemGo, artist?.labelId is { Length: > 0 } && !SignedByPlayer(desk, artist.artistId) ? "Their card goes under signed elsewhere" : null, null);
		} else {
			var pair = new HBoxContainer();
			pair.AddThemeConstantOverride("separation", 14);
			decisions.AddChild(pair);
			VBoxContainer Half() { var half = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; pair.AddChild(half); return half; }
			Choice(Half(), KeepCard, dossier.Priority is ScoutingPriority.Watch or ScoutingPriority.Pursue ? "Already a keeper" : "Worth another listen",
				() => { if (dossier.Priority != ScoutingPriority.Pursue) desk.SetScoutingPriority(dossier.ArtistId, ScoutingPriority.Watch); });
			Choice(Half(), TossCard, "Back of the box", () => desk.SetScoutingPriority(dossier.ArtistId, ScoutingPriority.Archived));
		}
		if (next != null) decisions.AddChild(GigLabel($"{next} is on next.", PaperTheme.SerifItalic, 16, new Color("5b4b35")));
	}

	private static bool LeavesTheSet(Button button) => button.Text is KeepCard or TossCard or LetThemGo;
}
