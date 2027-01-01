using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class LabelDetailPanel : Control
{
	public event Action<string> ArtistRequested;
	public event Action CharacterRequested;
	public event Action<string> OfficeRequested;
	public event Action Closed;
	private Label nameLabel, chromeLabel;
	private Button character, close;
	private LabelCrest crest;
	private ColorRect letterheadRule;
	private HBoxContainer tabs;
	private VBoxContainer content;
	private ScrollContainer scroll;
	private readonly List<FolderTabButton> tabButtons = new();
	private AILabel label;
	private LabelPublicProfile profile;
	private PlayerDesk owner;

	public override void _Ready() { BuildUi(); Visible = false; }
	public bool ShowLabel(string labelId)
	{
		var desk = PlayerDesk.Instance;
		var selected = TradePrint.LabelFor(labelId);
		if (selected == null) return false;
		label = selected;
		owner = desk?.Label == label ? desk : null;
		profile = label.GetPublicProfile();
		ApplyBrand();
		chromeLabel.Text = $"{LabelNameFormatter.Tier(profile.tier)}  •  {LabelNameFormatter.Archetype(profile.archetype)}  •  {profile.headquartersCity}" +
			(profile.foundedYear > 0 ? $"  •  Founded {profile.foundedYear}" : "");
		character.Visible = owner is { IsGameOver: false, LienMorningPending: false };
		BuildTabs(); Visible = true; MoveToFront(); close.GrabFocus();
		return true;
	}
	public void ClosePanel() { Visible = false; Closed?.Invoke(); }
	/// <summary>Dresses the header as the label's letterhead: crest, name in its lettering and ink, a rule in its accent.</summary>
	private void ApplyBrand()
	{
		LabelBrand brand = LabelBrand.For(label);
		crest.Set(brand, label.labelName, 114f);
		nameLabel.Text = brand.DisplayName(profile.labelName);
		nameLabel.AddThemeFontOverride("font", PaperTheme.Lettering(brand.Lettering));
		nameLabel.AddThemeFontSizeOverride("font_size", brand.Lettering == LetteringStyle.Script ? 65 : 47);
		nameLabel.AddThemeColorOverride("font_color", brand.Pair.Ink);
		letterheadRule.Color = brand.Pair.Accent;
	}

	private void BuildUi()
	{
		Theme = PaperTheme.Build();
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Stop;
		var shade = new ColorRect { Color = new Color(0, 0, 0, .38f) }; shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); AddChild(shade);
		var folder = new PanelContainer(); folder.SetAnchorsPreset(LayoutPreset.Center); folder.Position = new Vector2(-674, -466); folder.Size = new Vector2(1348, 932); AddChild(folder);
		var folderPaper = new PaperStyleBox { Fill = new Color("ebdbb5"), Border = new Color("654a27"), BorderWidth = 2, Radius = 3, ShadowSize = 24, ShadowAlpha = 0.55f, ShadowOffset = new Vector2(0, 10), Burn = 1.15f };
		folderPaper.ContentMarginLeft = 34; folderPaper.ContentMarginRight = 34; folderPaper.ContentMarginTop = 28; folderPaper.ContentMarginBottom = 28;
		folder.AddThemeStyleboxOverride("panel", folderPaper);
		var root = new VBoxContainer(); root.AddThemeConstantOverride("separation", 10); folder.AddChild(root);
		var header = new HBoxContainer(); header.AddThemeConstantOverride("separation", 14); root.AddChild(header); crest = new LabelCrest(); header.AddChild(crest);
		var identity = TradePrint.Column(header);
		identity.AddThemeConstantOverride("separation", 4);
		TradePrint.Text(identity, "RECORD COMPANY     /     TRADE DIRECTORY", PaperTheme.SansBold, 15, PaperTheme.Oxblood);
		nameLabel = TradePrint.Text(identity, "", PaperTheme.SerifBold, 47, TradePrint.Navy, true);
		chromeLabel = TradePrint.Text(identity, "", PaperTheme.SansSemiBold, 18, PaperTheme.Ink, true);
		// The letterhead rule: the label's accent colour under its name.
		letterheadRule = new ColorRect { CustomMinimumSize = new Vector2(0, 4), Color = new Color("8a7048") }; root.AddChild(letterheadRule);
		character = new Button { Text = "←  LABEL MAN" }; character.Pressed += () => CharacterRequested?.Invoke(); header.AddChild(character);
		close = new Button { Text = "CLOSE  ×" }; close.Pressed += ClosePanel; header.AddChild(close);
		foreach (var action in new[] { character, close }) {
			TradePrint.ButtonStyle(action, TradePrint.Navy, true);
			action.SizeFlagsVertical = SizeFlags.ShrinkBegin;
			action.CustomMinimumSize = new(108, 42);
		}
		chromeLabel = new Label(); chromeLabel.AddThemeFontSizeOverride("font_size", 17); chromeLabel.AddThemeColorOverride("font_color", PaperTheme.Ink); root.AddChild(chromeLabel);
		tabs = new HBoxContainer(); tabs.AddThemeConstantOverride("separation", 4); root.AddChild(tabs);
		var paper = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill }; paper.AddThemeStyleboxOverride("panel", PaperStyleBox.Sheet(new Color("f1e5c8"), 28, 24, 6).Decorated(clip: false, ring: false, seed: 11)); root.AddChild(paper);
		scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }; paper.AddChild(scroll); content = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; content.AddThemeConstantOverride("separation", 12); scroll.AddChild(content);
	}
	private void BuildTabs() { Clear(tabs); tabButtons.Clear(); AddTab("OVERVIEW", ShowOverview); AddTab("ROSTER", ShowRoster); AddTab("TRACK RECORD", ShowTrackRecord); ActivateTab(0, ShowOverview); }
	private void AddTab(string title, Action page) { var b = new FolderTabButton { Text = title, SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(190, 42) }; int i = tabButtons.Count; b.Pressed += () => ActivateTab(i, page); tabs.AddChild(b); tabButtons.Add(b); }
	private void ActivateTab(int index, Action page) { for (int i = 0; i < tabButtons.Count; i++) tabButtons[i].SetActive(i == index); scroll.ScrollVertical = 0; Clear(content); page(); }
	private void ShowOverview()
	{
		TradePrint.Figures(content, ("SIGNED ACTS", label.CurrentRosterSize), ("RELEASES", profile.totalReleases),
			("TOP 40 HITS", profile.top40Hits), ("NO. 1 RECORDS", profile.numberOneHits));
		var (trade, charts) = TradePrint.Spread(content);
		AddHeading("TRADE PROFILE", trade);
		TradePrint.Text(trade, profile.descriptionBlurb, PaperTheme.Serif, 21, PaperTheme.Ink, true);
		AddBody(profile.statusImpression, trade);
		if (!string.IsNullOrWhiteSpace(label.founderName)) {
			AddHeading("FOUNDER", trade);
			AddBody(label.founderName, trade);
		}
		AddHeading("SPECIALTIES", trade);
		AddBody(profile.preferredGenres is not { Length: > 0 } ? "No particular specialty on file." :
			string.Join("  •  ", profile.preferredGenres.Distinct().Select(GenreNameFormatter.Format)), trade);
		TradePrint.ChartLines(charts, r => r.labelId == label.labelId, id => ArtistRequested?.Invoke(id), 4);
		if (owner != null) {
			ShowMarketReach(trade);
			ShowOfficeCopy(owner);
		}
	}

	private void ShowMarketReach(VBoxContainer page) {
		AddHeading("MARKET REACH & DISTRIBUTION", page);
		var standing = label.AllCoveredRegions().ToArray();
		string Names(IEnumerable<string> markets) => string.Join("  ·  ", markets
			.Select(id => ChartManager.Instance?.GetRegionById(id)?.regionName ?? id).OrderBy(name => name));
		AddBody(standing.Length > 0 ? $"Standing coverage — {Names(standing)}" : "No standing distribution on file.", page);
		if (label.activeDeal is not { } deal) return;
		var granted = deal.grantedRegions?.Distinct().ToArray() ?? Array.Empty<string>();
		string markets = granted.Length == 0 ? "Active distribution agreement" : $"Deal coverage — {Names(granted)}";
		AddBody($"{markets}. Applies to records carried under the deal.", page);
	}

	/// <summary>The house's record in one typed sentence; a count of nothing isn't printed.</summary>
	private string RecordLine() {
		if (profile.totalReleases == 0) return "No records out yet.";
		string line = $"{Plural.Of(profile.totalReleases, "record")} released";
		if (profile.top40Hits > 0) line += $", {profile.top40Hits:N0} in the Top 40";
		if (profile.numberOneHits > 0) line += $", {profile.numberOneHits:N0} at No. 1";
		return line + ".";
	}

	private void ShowOfficeCopy(PlayerDesk desk) {
		AddHeading("OFFICE COPY  ·  CASH & OBLIGATIONS");
		var forecast = desk.NextSolvencyCheck(label.cashReserves);
		var week = desk.Books.FirstOrDefault();
		var lien = desk.Lien;
		GameDate? deadline = lien == null ? null : lien.PendingDeadline ?? lien.Deadline;
		AddTyped($"Cash on hand {LedgerTable.Money(label.cashReserves)}. Signing reserve {LedgerTable.Money(label.SigningReserve())}.");
		AddTyped($"The bank looks on {forecast.Date.ToShortString()}. After bills, about {LedgerTable.Money(forecast.CashAfter)}.");
		if (label.outstandingWholesaleReceivables > 0f)
			AddTyped($"The wholesale houses owe {LedgerTable.Money(label.outstandingWholesaleReceivables)}." +
				(week == null ? "" : $" Last settlement {week.Date.ToShortString()}."));
		if (lien != null)
			AddTyped($"The paper: {LedgerTable.Money(lien.Outstanding)} principal." +
				(deadline.HasValue ? $" Due {deadline.Value.ToShortString()}." : ""));
		var promise = desk.ContractCommitments.Where(entry => entry.LabelId == label.labelId && entry.Status == ContractCommitmentStatus.Open)
			.OrderBy(entry => entry.DueDay).FirstOrDefault();
		if (promise != null) {
			string work = promise.Kind switch {
				ContractCommitmentKind.FundedSession => "Fund a session",
				_ when !promise.ReleaseDay.HasValue => "Release a record",
				ContractCommitmentKind.FundedPromotion => "Place a trade ad",
				_ => "Get the record carried"
			};
			AddBody($"Next open promise — {promise.ArtistName}. {work} by {LocalSceneRoomService.Date(promise.DueDay).ToShortString()}.");
		}
		var links = new HBoxContainer();
		links.AddThemeConstantOverride("separation", 8);
		content.AddChild(links);
		foreach ((string caption, string tab) in new[] { ("FINANCES  →", "FINANCES"), ("DISTRIBUTION  →", "DISTRIBUTION"), ("THE PAPER  →", "THE PAPER") }) {
			if (tab == "THE PAPER" && lien == null) continue;
			var button = new Button { Text = caption };
			button.Pressed += () => OfficeRequested?.Invoke(tab);
			links.AddChild(button);
		}
	}

	private void ShowRoster()
	{
		AddHeading("SIGNED ROSTER"); if (label.roster == null || label.roster.Count == 0) { AddBody("No signed artists on file."); return; }
		// Each signing is a 45 sleeve, as on the player's own roster: the publicity photo, the name typed across the top, and this
		// label's disc showing through the die-cut window.
		foreach (var artist in label.roster.Where(a => a != null)) {
			var sleeve = new SleeveCard().Set(artist, label,
				$"{GenreNameFormatter.Format(artist.primaryGenre)}  •  {Format(ArtistStature.DisplayCareer(artist, TimeManager.Instance?.CurrentDate ?? GameDate.StartDate))}", false);
			string contract = ArtistStature.ContractContext(artist);
			if (contract != null) sleeve.AddFact(contract);
			sleeve.AddFact($"{artist.totalReleases} {(artist.totalReleases == 1 ? "release" : "releases")}   •   {artist.top40Hits} Top 40");
			string id = artist.artistId;
			var open = new Button { Text = "DOSSIER" };
			open.Pressed += () => ArtistRequested?.Invoke(id);
			sleeve.AddVerb(open);
			content.AddChild(sleeve);
		}
	}
	private void ShowTrackRecord()
	{
		TradePrint.ChartLines(content, r => r.labelId == label.labelId, id => ArtistRequested?.Invoke(id), int.MaxValue);
		var events = NotableMoves();
		AddHeading("NOTABLE MOVES"); AddBody(events.Count == 0 ? "No notable signings or departures on file." : string.Join("\n", events));
	}

	/// <summary>
	/// The label's signings, re-signings and releases, newest last. Each act's own career line reads "Signed to Mercury Records"
	/// -- true on the act's page, but on the label's own page it said the label signed itself, with nobody named. So the act leads
	/// the line and the label's name comes out of it. Seeding bookkeeping ("Established Star at launch (seeded canopy)") is how the
	/// starting world was built, not something that happened to the label, so it never prints.
	/// </summary>
	private List<string> NotableMoves()
	{
		var moves = new List<(int Year, string Line)>();
		// Departures live on the former act. Match a complete house name or ID, never a substring
		// of another imprint, and keep private advances and terms out of a rival's trade file.
		var artists = (ArtistManager.Instance?.GetAllArtists() ?? Array.Empty<SimulatedArtist>())
			.Concat(label.roster ?? new List<SimulatedArtist>()).Where(a => a?.careerEvents != null).DistinctBy(a => a.artistId);
		var actions = new[] { ("Signed to ", "Signed"), ("Re-signed with ", "Re-signed"), ("Released from ", "Released") };
		foreach (var artist in artists) {
			foreach (string entry in artist.careerEvents) {
				if (string.IsNullOrEmpty(entry) || entry.Contains("seeded canopy", StringComparison.OrdinalIgnoreCase)) continue;
				int colon = entry.IndexOf(':');
				if (colon < 4 || !int.TryParse(entry.AsSpan(0, colon), out int year)) continue;
				string text = entry[(colon + 1)..].Trim();
				foreach (var (prefix, action) in actions) {
					if (!text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
					string house = text[prefix.Length..];
					bool Matches(string name) => !string.IsNullOrWhiteSpace(name) &&
						(house.Equals(name, StringComparison.OrdinalIgnoreCase) || house.StartsWith(name + " (", StringComparison.OrdinalIgnoreCase));
					if (!Matches(label.labelName) && !Matches(label.labelId)) continue;
					int i = house.IndexOf(" (", StringComparison.Ordinal);
					string detail = owner != null && i >= 0 ? house[i..] : "";
					moves.Add((year, $"{year}   {artist.stageName} — {action}{detail}"));
				}
			}
		}
		return moves.Distinct().OrderBy(m => m.Year).Select(m => m.Line).TakeLast(12).ToList();
	}
	private void AddHeading(string text, VBoxContainer page = null) {
		// A typed rubric over a hairline, as on the Morning Paper, rather than a bigger copy of the body face.
		var l = new Label { Text = text };
		l.AddThemeFontOverride("font", PaperTheme.SansBold); l.AddThemeFontSizeOverride("font_size", 15); l.AddThemeColorOverride("font_color", PaperTheme.Oxblood);
		page ??= content;
		page.AddChild(l);
		TradePrint.Rule(page, 2);
	}
	private void AddBody(string text, VBoxContainer page = null) { var l = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart }; l.AddThemeFontOverride("font", PaperTheme.Serif); l.AddThemeFontSizeOverride("font_size", 18); l.AddThemeColorOverride("font_color", PaperTheme.Ink); (page ?? content).AddChild(l); }
	private void AddTyped(string text) {
		var l = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart };
		l.AddThemeFontOverride("font", PaperTheme.Typed); l.AddThemeFontSizeOverride("font_size", 18); l.AddThemeColorOverride("font_color", PaperTheme.Ink);
		content.AddChild(l);
	}
	private static string Format(object value) { var s = value?.ToString() ?? ""; return string.Concat(s.Select((c, i) => i > 0 && char.IsUpper(c) ? " " + c : c.ToString())); }
	private static void Clear(Node node) { foreach (Node child in node.GetChildren()) { node.RemoveChild(child); child.QueueFree(); } }
}
