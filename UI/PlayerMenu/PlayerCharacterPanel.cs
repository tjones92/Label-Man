using System;
using System.Linq;
using Godot;

public partial class PlayerCharacterPanel : Control {
	private const string PropsScene = "res://UI/PlayerMenu/PlayerMenuProps.tscn";
	private const string RankArtFolder = "res://Art/Player Menu";
	private const int GoldRank = 6;
	private static readonly Vector2 StageSize = new(1920, 1080);
	private static readonly (ExecutiveVoice Voice, InstinctKind Icon, string Title, string Line, string Use, string Example)[] Instincts = {
		(ExecutiveVoice.Ear, InstinctKind.Ear, "The Ear", "Listen to the song under the racket.",
			"Hear the singing, playing and material more clearly when you catch a set.",
			"Listen through a bad sound system for a chorus you could cut."),
		(ExecutiveVoice.Street, InstinctKind.Street, "The Street", "Watch the room when the band starts up.",
			"Read how the crowd takes an act, especially when the room gives you little to go on.",
			"At a sparsely attended set, tell who came for the band and who is waiting for the next act."),
		(ExecutiveVoice.Suit, InstinctKind.Suit, "The Suit", "Make him show you the numbers.",
			"Read contract objections and gain ground when you hold firm on your offer.",
			"When a manager pushes back on the advance, read the objection before you change your offer."),
		(ExecutiveVoice.Fixer, InstinctKind.Fixer, "The Fixer", "Find out who else came to hear them.",
			"Read signs of rival interest and improve your odds on courtship bluffs once your first record is out.",
			"Spot a rival scout at a set. In a courtship bluff, a stronger Fixer also makes it harder to catch you.")
	};

	public event Action CloseRequested, LabelRequested, ConvictionsRequested;
	private PlayerDesk desk;
	private Control stage;
	private SubViewport propsViewport;
	private LabelCrest crest;
	private Label founder, tagline, company, points, condition, detailTitle, detailRank, voiceLine, use, example, circumstance, growthNote, verdict, feedback;
	private Label renownTitle, renownScore, renownEvidence;
	private PanelContainer conditionSlip, renownSlip;
	private Button spend, convictions;
	private ScrollContainer detailScroll;
	private VBoxContainer history;
	private readonly Button[] cards = new Button[Instincts.Length];
	private readonly TextureRect[] cardRecords = new TextureRect[Instincts.Length];
	private readonly Texture2D[] rankArt = new Texture2D[GoldRank];
	private readonly PanelContainer[] rankMounts = new PanelContainer[GoldRank];
	private readonly Label[] cardStatus = new Label[Instincts.Length];
	private ShaderMaterial recordMaterial;
	private int selection;

	public override void _Ready() {
		Theme = PaperTheme.Build();
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		var backdrop = new ColorRect { Color = new Color("261f19"), MouseFilter = MouseFilterEnum.Ignore };
		AddChild(backdrop);
		backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		stage = new Control { Name = "MenuStage", MouseFilter = MouseFilterEnum.Ignore };
		AddChild(stage);
		recordMaterial = new ShaderMaterial { Shader = GD.Load<Shader>("res://UI/PlayerMenu/instinct_record.gdshader") };
		for (int i = 0; i < rankArt.Length; i++) rankArt[i] = GD.Load<Texture2D>($"{RankArtFolder}/{i + 1}.png");
		BuildStage();
		BuildNotebook();
		Resized += FitStage;
		FitStage();
	}

	public void Open(PlayerDesk player) {
		desk = player;
		feedback.Text = "";
		Refresh();
		Show();
		propsViewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
		cards[selection].GrabFocus();
	}

	public void Refresh() {
		if (desk?.Label == null) return;
		var origin = FoundingArchetypeData.Get(desk.Archetype);
		var brand = LabelBrand.For(desk.Label);
		crest.Set(brand, desk.Label.labelName, 56);
		founder.Text = origin.Name;
		tagline.Text = origin.Tagline;
		company.Text = brand.DisplayName(desk.Label.labelName);
		points.Text = $"DECEMBER POINTS  {desk.InstinctPoints}";
		condition.Text = desk.FatigueQuietVoice == ExecutiveVoice.None
			? desk.FatigueState.ToString()
			: $"{desk.FatigueState} · The {desk.FatigueQuietVoice} has gone quiet";
		condition.AddThemeColorOverride("font_color", desk.FatigueState == LabelManFatigueState.Fresh ? PaperTheme.Ink : PaperTheme.Oxblood);
		conditionSlip.TooltipText = desk.FatigueStatusTip() ?? "How rested you are affects your reads and what you can do today.";
		RefreshRenown();

		for (int i = 0; i < Instincts.Length; i++) {
			var instinct = Instincts[i];
			int rating = PlayerDesk.InstinctScore(desk.InstinctProfile, instinct.Voice);
			cards[i].SetPressedNoSignal(i == selection);
			cardRecords[i].Texture = rankArt[Math.Clamp(rating, 1, GoldRank) - 1];
			string status = desk.FatigueQuietVoice == instinct.Voice ? " · Quiet"
				: desk.IsVoicePreoccupied(instinct.Voice) ? " · Preoccupied" : "";
			cardStatus[i].Text = $"Rank {rating}{status}";
		}

		var selected = Instincts[selection];
		int current = PlayerDesk.InstinctScore(desk.InstinctProfile, selected.Voice);
		detailTitle.Text = selected.Title;
		detailRank.Text = $"RANK {current} OF {GoldRank}";
		for (int i = 0; i < rankMounts.Length; i++) {
			var mount = rankMounts[i];
			mount.SelfModulate = i + 1 == current ? Colors.White : Colors.Transparent;
			mount.GetChild<TextureRect>(0).Modulate = i < current ? Colors.White : new Color(1, 1, 1, 0.45f);
		}
		voiceLine.Text = $"“{selected.Line}”";
		use.Text = selected.Use;
		example.Text = selected.Example;
		circumstance.Text = InstinctCondition(selected.Voice);
		circumstance.Visible = circumstance.Text.Length > 0;
		RefreshHistory(selected.Voice, origin.Instincts, current);

		string block = desk.InstinctPointBlock(selected.Voice);
		spend.Disabled = block != null;
		spend.Text = block == null ? $"IMPROVE {selected.Title.ToUpperInvariant()}  {current} → {current + 1}" : "SPEND DECEMBER POINT";
		growthNote.Text = block ?? "A successful December extension earned this point.";
		var occupied = desk.OccupiedConvictions.ToArray();
		var conviction = occupied.FirstOrDefault(card => card.Offer?.Sponsor == selected.Voice && card.IsMulling)
			?? occupied.FirstOrDefault(card => card.Offer?.Sponsor == selected.Voice);
		verdict.Text = conviction == null ? "" : $"{conviction.Offer.Title} · " +
			(conviction.IsMulling ? "Mulling" : conviction.IsClearing ? "Clearing" : conviction.Verdict.ToString());
		verdict.Visible = verdict.Text.Length > 0;
		convictions.Text = $"CONVICTION DRAWER  ({occupied.Length})";
		convictions.Disabled = !desk.AtHome;
		convictions.TooltipText = convictions.Disabled ? "The drawer is at the office." : "";
	}

	private string InstinctCondition(ExecutiveVoice voice) {
		if (desk.FatigueQuietVoice == voice) return "Fatigue has quieted this voice today.";
		if (desk.FatigueState == LabelManFatigueState.Fresh) return "";
		return voice switch {
			ExecutiveVoice.Ear or ExecutiveVoice.Street => "Fatigue clouds this read.",
			ExecutiveVoice.Suit when desk.FatigueState == LabelManFatigueState.Spent => "The Suit won't sign today. Come back after some sleep.",
			ExecutiveVoice.Fixer when desk.ChecksOpen => $"Fatigue gives courtship bluff checks a −{desk.FatigueFogSteps} penalty.",
			_ => ""
		};
	}

	private void RefreshRenown() {
		var renown = desk.ReadRenown();
		renownTitle.Text = renown.Title;
		renownScore.Text = renown.NextThreshold is int next
			? $"{renown.Points} RENOWN  ·  {next - renown.Points} TO NEXT RANK" : $"{renown.Points} RENOWN";
		renownEvidence.Text = renown.StrongestCredit is { } credit
			? $"{PlayerDesk.RenownMilestoneName(credit.Points)} · {credit.Title}" : "Earn renown with a chart debut or regional breakout.";
		renownSlip.TooltipText = $"{renownEvidence.Text}\nEach catalogue release contributes its best result. Earned renown stays with you when you sell a record. " +
			"Chart debut +1, regional breakout +2, Top 40 +4, Top 10 +7, No. 1 +12. " +
			"Renown gives your label a modest credibility boost in contract talks.";
	}

	private void BuildStage() {
		propsViewport = new SubViewport {
			Name = "PlayerMenuPropViewport", Size = new Vector2I(1280, 720), OwnWorld3D = true,
			GuiDisableInput = true, Msaa3D = Viewport.Msaa.Msaa2X, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled
		};
		AddChild(propsViewport);
		propsViewport.AddChild(GD.Load<PackedScene>(PropsScene).Instantiate());
		var propImage = new TextureRect {
			Texture = propsViewport.GetTexture(), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
			MouseFilter = MouseFilterEnum.Ignore
		};
		stage.AddChild(propImage);
		propImage.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		BuildHeader();

		conditionSlip = new PanelContainer();
		conditionSlip.AddThemeStyleboxOverride("panel", PaperStyleBox.Sheet(PaperTheme.Paper, 16, 7, 3, PaperTheme.Edge));
		Place(conditionSlip, 0.057f, 0.923f, 0.237f, 0.977f);
		var docket = new HBoxContainer();
		docket.MouseFilter = MouseFilterEnum.Ignore;
		docket.AddThemeConstantOverride("separation", 12);
		conditionSlip.AddChild(docket);
		docket.AddChild(Letter("CONDITION", PaperTheme.TypedBold, 17, PaperTheme.Rust));
		condition = Letter("", PaperTheme.Typed, 19, PaperTheme.Ink, wrap: true);
		condition.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		docket.AddChild(condition);
	}

	private void BuildHeader() {
		var plate = new PanelContainer();
		plate.AddThemeStyleboxOverride("panel", PaperStyleBox.Sheet(PaperTheme.Paper, 18, 7, 4, PaperTheme.Oxblood));
		Place(plate, 0.044f, 0.036f, 0.958f, 0.134f);
		var header = new HBoxContainer();
		header.AddThemeConstantOverride("separation", 16);
		plate.AddChild(header);
		crest = new LabelCrest { SizeFlagsVertical = SizeFlags.ShrinkCenter };
		header.AddChild(crest);
		var identity = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
		header.AddChild(identity);
		var names = new HBoxContainer();
		names.AddThemeConstantOverride("separation", 16);
		identity.AddChild(names);
		founder = Letter("", PaperTheme.SerifBold, 34, PaperTheme.Ink);
		names.AddChild(founder);
		company = Letter("", PaperTheme.TypedBold, 19, PaperTheme.Rust);
		company.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
		company.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		names.AddChild(company);
		tagline = Letter("", PaperTheme.SerifItalic, 20, PaperTheme.Fade);
		identity.AddChild(tagline);
		points = Letter("", PaperTheme.TypedBold, 18, PaperTheme.Oxblood);
		header.AddChild(points);
		header.AddChild(MenuButton("LABEL DOSSIER  →", () => LabelRequested?.Invoke()));
		header.AddChild(MenuButton("CLOSE  ×", () => CloseRequested?.Invoke()));
	}

	private void BuildNotebook() {
		var insert = new PanelContainer();
		insert.AddThemeStyleboxOverride("panel", PaperStyleBox.Sheet(PaperTheme.Paper, 25, 22, 7, PaperTheme.Edge));
		Place(insert, 0.305f, 0.186f, 0.931f, 0.894f);
		var columns = new HBoxContainer();
		columns.AddThemeConstantOverride("separation", 22);
		insert.AddChild(columns);
		var index = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.36f };
		index.AddThemeConstantOverride("separation", 15);
		columns.AddChild(index);
		index.AddChild(Letter("THE FOUR INSTINCTS", PaperTheme.TypedBold, 22, PaperTheme.Rust));
		var grid = new GridContainer { Columns = 2 };
		grid.AddThemeConstantOverride("h_separation", 14);
		grid.AddThemeConstantOverride("v_separation", 14);
		index.AddChild(grid);
		var group = new ButtonGroup();
		for (int i = 0; i < Instincts.Length; i++) {
			int captured = i;
			var button = MenuButton("", () => { selection = captured; feedback.Text = ""; Refresh(); detailScroll.ScrollVertical = 0; });
			button.Name = Instincts[i].Icon.ToString();
			button.ToggleMode = true;
			button.ButtonGroup = group;
			button.TooltipText = Instincts[i].Title;
			button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
			button.CustomMinimumSize = new Vector2(0, 258);
			button.AddThemeStyleboxOverride("pressed", CardStyle(new Color("e6cd9d"), PaperTheme.Oxblood, 2));
			button.AddThemeStyleboxOverride("hover_pressed", CardStyle(new Color("e6cd9d"), PaperTheme.Oxblood, 2));
			button.AddThemeStyleboxOverride("hover", CardStyle(new Color("f5e5be"), PaperTheme.Rust, 1));
			button.AddThemeStyleboxOverride("normal", CardStyle(PaperTheme.PaperLight, PaperTheme.Edge, 1));
			grid.AddChild(button);
			cards[i] = button;
			var card = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore };
			card.AddThemeConstantOverride("separation", 9);
			button.AddChild(card);
			card.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
			card.OffsetLeft = 13;
			card.OffsetRight = -13;
			var mount = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(0, 151) };
			mount.AddThemeStyleboxOverride("panel", CardStyle(PaperTheme.Paper, PaperTheme.Edge, 1));
			card.AddChild(mount);
			var print = new LinocutIcon().Set(Instincts[i].Icon, 133, PaperTheme.Paper);
			print.SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
			mount.AddChild(print);
			var title = Letter(Instincts[i].Title, PaperTheme.SerifBold, 26, PaperTheme.Ink);
			title.HorizontalAlignment = HorizontalAlignment.Center;
			card.AddChild(title);
			var rank = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore, Alignment = BoxContainer.AlignmentMode.Center };
			rank.AddThemeConstantOverride("separation", 8);
			card.AddChild(rank);
			cardRecords[i] = RecordIcon(33);
			rank.AddChild(cardRecords[i]);
			cardStatus[i] = Letter("", PaperTheme.Typed, 16, PaperTheme.Rust);
			rank.AddChild(cardStatus[i]);
		}
		BuildRenownSlip(index);

		columns.AddChild(new ColorRect { Color = new Color(PaperTheme.Edge, 0.65f), CustomMinimumSize = new Vector2(1, 0), MouseFilter = MouseFilterEnum.Ignore });
		detailScroll = new ScrollContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, FollowFocus = true };
		columns.AddChild(detailScroll);
		var detail = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		detail.AddThemeConstantOverride("separation", 10);
		detailScroll.AddChild(detail);
		detailTitle = Letter("", PaperTheme.SerifBold, 34, PaperTheme.Ink);
		voiceLine = Letter("", PaperTheme.SerifItalic, 24, PaperTheme.Rust, wrap: true);
		use = Letter("", PaperTheme.Serif, 22, PaperTheme.Ink, wrap: true);
		example = Letter("", PaperTheme.SerifItalic, 19, PaperTheme.Fade, wrap: true);
		circumstance = Letter("", PaperTheme.Sans, 16, PaperTheme.Oxblood, wrap: true);
		detail.AddChild(detailTitle);
		BuildRankStrip(detail);
		detail.AddChild(voiceLine);
		detail.AddChild(use);
		detail.AddChild(example);
		detail.AddChild(circumstance);
		detail.AddChild(Rule());
		detail.AddChild(Letter("INSTINCT LEDGER", PaperTheme.TypedBold, 17, PaperTheme.Rust));
		history = new VBoxContainer();
		detail.AddChild(history);
		growthNote = Letter("", PaperTheme.Serif, 17, PaperTheme.Fade, wrap: true);
		detail.AddChild(growthNote);
		spend = MenuButton("", SpendPoint);
		spend.ThemeTypeVariation = PaperTheme.Primary;
		detail.AddChild(spend);
		feedback = Letter("", PaperTheme.Serif, 17, PaperTheme.Rust, wrap: true);
		detail.AddChild(feedback);
		detail.AddChild(Rule());
		verdict = Letter("", PaperTheme.Serif, 18, PaperTheme.Ink, wrap: true);
		detail.AddChild(verdict);
		convictions = MenuButton("CONVICTION DRAWER", () => ConvictionsRequested?.Invoke());
		detail.AddChild(convictions);
	}

	private TextureRect RecordIcon(int size) => new() {
		CustomMinimumSize = new Vector2(size, size), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
		StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore,
		Material = recordMaterial, TextureFilter = TextureFilterEnum.LinearWithMipmaps
	};

	private void BuildRankStrip(VBoxContainer detail) {
		var strip = new HBoxContainer();
		strip.AddThemeConstantOverride("separation", 7);
		detail.AddChild(strip);
		for (int i = 0; i < rankMounts.Length; i++) {
			int rank = i + 1;
			var mount = new PanelContainer { TooltipText = rank == GoldRank ? "Rank 6 · Gold record" : $"Rank {rank}" };
			var border = CardStyle(PaperTheme.PaperLight, PaperTheme.Oxblood, 1);
			border.ContentMarginLeft = border.ContentMarginTop = border.ContentMarginRight = border.ContentMarginBottom = 3;
			mount.AddThemeStyleboxOverride("panel", border);
			var record = RecordIcon(34);
			record.Texture = rankArt[i];
			mount.AddChild(record);
			strip.AddChild(mount);
			rankMounts[i] = mount;
		}
		detailRank = Letter("", PaperTheme.TypedBold, 16, PaperTheme.Rust);
		strip.AddChild(detailRank);
	}

	private void BuildRenownSlip(VBoxContainer index) {
		renownSlip = new PanelContainer { Name = "RenownSlip" };
		renownSlip.AddThemeStyleboxOverride("panel", PaperStyleBox.Sheet(PaperTheme.PaperLight, 13, 8, 3, PaperTheme.Edge));
		index.AddChild(renownSlip);
		var content = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		content.AddThemeConstantOverride("separation", 2);
		renownSlip.AddChild(content);
		var header = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
		header.AddThemeConstantOverride("separation", 9);
		content.AddChild(header);
		renownTitle = Letter("", PaperTheme.SerifBold, 23, PaperTheme.Ink);
		renownTitle.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		header.AddChild(renownTitle);
		renownScore = Letter("", PaperTheme.TypedBold, 16, PaperTheme.Oxblood);
		header.AddChild(renownScore);
		renownEvidence = Letter("", PaperTheme.Serif, 18, PaperTheme.Fade);
		renownEvidence.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
		content.AddChild(renownEvidence);
	}

	private void RefreshHistory(ExecutiveVoice voice, ExecutiveInstinctProfile founding, int current) {
		foreach (Node child in history.GetChildren()) { history.RemoveChild(child); child.QueueFree(); }
		HistoryRow("At founding", PlayerDesk.InstinctScore(founding, voice).ToString());
		foreach (var change in desk.InstinctLedger.Where(entry => entry.Voice == voice))
			HistoryRow($"{change.Date.ToShortString()} · {change.Why}", $"{change.From} → {change.To}");
		HistoryRow("Current rating", current.ToString());
	}

	private void HistoryRow(string title, string value) {
		var row = new HBoxContainer();
		var label = Letter(title, PaperTheme.Typed, 17, PaperTheme.Ink, wrap: true);
		label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		row.AddChild(label);
		row.AddChild(Letter(value, PaperTheme.TypedBold, 17, PaperTheme.Ink));
		history.AddChild(row);
	}

	private void SpendPoint() {
		desk.SpendInstinctPoint(Instincts[selection].Voice, out string message);
		feedback.Text = message;
		Refresh();
		if (spend.Disabled) cards[selection].GrabFocus();
	}

	private void FitStage() {
		float scale = Mathf.Min(Size.X / StageSize.X, Size.Y / StageSize.Y);
		stage.Size = StageSize;
		stage.Scale = Vector2.One * scale;
		stage.Position = (Size - StageSize * scale) * 0.5f;
	}

	private void Place(Control child, float left, float top, float right, float bottom) {
		stage.AddChild(child);
		child.AnchorLeft = left;
		child.AnchorTop = top;
		child.AnchorRight = right;
		child.AnchorBottom = bottom;
		child.OffsetLeft = child.OffsetTop = child.OffsetRight = child.OffsetBottom = 0;
	}

	private static Button MenuButton(string title, Action action) {
		var button = new Button { Text = title, CustomMinimumSize = new Vector2(0, 42), SizeFlagsVertical = SizeFlags.ShrinkCenter };
		button.Pressed += action;
		return button;
	}

	private static Label Letter(string text, Font font, int size, Color ink, bool wrap = false) {
		var label = new Label { Text = text, MouseFilter = MouseFilterEnum.Ignore, VerticalAlignment = VerticalAlignment.Center };
		if (wrap) label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
		label.AddThemeFontOverride("font", font);
		label.AddThemeFontSizeOverride("font_size", size);
		label.AddThemeColorOverride("font_color", ink);
		return label;
	}

	private static ColorRect Rule() => new() { Color = new Color(PaperTheme.Edge, 0.65f), CustomMinimumSize = new Vector2(0, 1), MouseFilter = MouseFilterEnum.Ignore };

	private static StyleBoxFlat CardStyle(Color paper, Color ink, int width) => new() {
		BgColor = paper, BorderColor = ink, BorderWidthTop = width, BorderWidthBottom = width,
		BorderWidthLeft = width, BorderWidthRight = width
	};
}
