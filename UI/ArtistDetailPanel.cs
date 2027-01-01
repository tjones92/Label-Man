using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public partial class ArtistDetailPanel : Control
{
	public event Action<string> LabelRequested;
	public event Action Closed;
	private Label nameLabel;
	private Label particulars, standingLabel, contractLabel;
	private ScrollContainer scroll;
	private bool playerFile;
	private PortraitPhoto portrait;   // the act's publicity glossy
	private Button labelButton;
	private Control labelStrip;   // the label's crest and name, laid out like a letterhead
	private LabelCrest labelCrest;
	private HBoxContainer tabs;
	private VBoxContainer content;
	private readonly List<FolderTabButton> tabButtons = new();
	private readonly List<Action> tabPages = new();
	private int startTabIndex;
	private ArtistPublicProfile profile;
	private SimulatedArtist artist;

	public override void _Ready() { BuildUi(); Visible = false; }

	public bool ShowArtist(string artistId, bool isOwnedByPlayer = false, int startTab = 0)
	{
		startTabIndex = startTab;
		var selected = string.IsNullOrWhiteSpace(artistId) ? null : ArtistManager.Instance?.GetArtist(artistId);
		var next = selected == null ? null : ArtistManager.Instance.GetPublicProfile(artistId);
		if (next == null) return false;
		artist = selected;
		profile = next;
		playerFile = artist.isPlayerOwned || isOwnedByPlayer;
		if (playerFile) {
			profile.careerState = artist.careerState;
			profile.contractContext = null;
		}
		nameLabel.Text = profile.name;
		nameLabel.TooltipText = profile.name;
		portrait.Set(Portraits.Act(artist), new Vector2(184, 188), PhotoFinish.Glossy, artist.artistId);
		portrait.Visible = true;
		string origin = string.IsNullOrWhiteSpace(profile.homeCity) ? RegionText() : $"{profile.homeCity}, {RegionText()}";
		particulars.Text = $"{TypeText()}   •   {GenreNameFormatter.Format(profile.primaryGenre)}   •   {origin}   •   Formed {profile.formedYear}";
		standingLabel.Text = Format(profile.careerState);
		standingLabel.CustomMinimumSize = new Vector2(PaperTheme.SansBold.GetStringSize(standingLabel.Text, HorizontalAlignment.Left, -1, 17).X + 4, 0);
		contractLabel.Text = profile.contractContext ?? "";
		contractLabel.Visible = !string.IsNullOrWhiteSpace(profile.contractContext);
		ShowLabelStrip(profile.labelId, profile.labelName);
		BuildTabs();
		Visible = true;
		MoveToFront();
		return true;
	}

	public void ClosePanel() { Visible = false; Closed?.Invoke(); }

	private void ShowLabelStrip(string labelId, string labelName)
	{
		labelStrip.Visible = !string.IsNullOrEmpty(labelId);
		if (!labelStrip.Visible) return;
		AILabel signed = TradePrint.LabelFor(labelId);
		if (signed != null) labelName = signed.labelName;
		LabelBrand brand = signed != null ? LabelBrand.For(signed) : LabelBrand.Derive(labelId);
		labelCrest.Set(brand, labelName, 34f);
		labelCrest.Visible = true;
		labelButton.Text = brand.DisplayName(labelName);
		labelButton.AddThemeFontOverride("font", PaperTheme.Lettering(brand.Lettering));
		labelButton.AddThemeFontSizeOverride("font_size", brand.Lettering == LetteringStyle.Script ? 26 : 19);
		labelButton.AddThemeColorOverride("font_color", brand.Pair.Ink);
	}

	private void BuildUi()
	{
		Theme = PaperTheme.Build();
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		MouseFilter = MouseFilterEnum.Stop;
		var shade = new ColorRect { Color = new Color(0, 0, 0, .38f) }; shade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect); AddChild(shade);
		var folder = new PanelContainer(); folder.SetAnchorsPreset(LayoutPreset.Center); folder.Position = new Vector2(-674, -466); folder.Size = new Vector2(1348, 932); AddChild(folder);
		var style = new PaperStyleBox { Fill = new Color("ebdbb5"), Border = new Color("70552c"), BorderWidth = 2, Radius = 3, ShadowSize = 24, ShadowAlpha = 0.55f, ShadowOffset = new Vector2(0, 10), Burn = 1.15f };
		style.ContentMarginLeft = 34; style.ContentMarginRight = 34; style.ContentMarginTop = 28; style.ContentMarginBottom = 28;
		folder.AddThemeStyleboxOverride("panel", style);
		var root = new VBoxContainer(); root.AddThemeConstantOverride("separation", 10); folder.AddChild(root);
		var header = new HBoxContainer(); header.AddThemeConstantOverride("separation", 16); root.AddChild(header);
		portrait = new PortraitPhoto { Visible = false, SizeFlagsVertical = SizeFlags.ShrinkCenter }; header.AddChild(portrait);
		var bio = TradePrint.Column(header);
		bio.AddThemeConstantOverride("separation", 4);
		TradePrint.Text(bio, "ARTIST FILE     /     BIOGRAPHY & RECORDS", PaperTheme.SansBold, 15, PaperTheme.Oxblood);
		nameLabel = TradePrint.Text(bio, "", PaperTheme.Lettering(LetteringStyle.Didone), 45, TradePrint.Navy, true);
		particulars = TradePrint.Text(bio, "", PaperTheme.SansSemiBold, 18, PaperTheme.Ink, true);
		var status = new HBoxContainer();
		status.AddThemeConstantOverride("separation", 18);
		bio.AddChild(status);
		standingLabel = TradePrint.Text(status, "", PaperTheme.SansBold, 17, PaperTheme.Oxblood);
		standingLabel.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
		standingLabel.ClipText = false;
		standingLabel.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
		contractLabel = TradePrint.Text(status, "", PaperTheme.SerifItalic, 17, PaperTheme.Ink);
		var close = new Button { Text = "CLOSE  ×", SizeFlagsVertical = SizeFlags.ShrinkBegin, CustomMinimumSize = new(108, 42) };
		TradePrint.ButtonStyle(close, TradePrint.Navy, true);
		close.Pressed += ClosePanel; header.AddChild(close);
		// "Signed to" strip: crest, then the label name as a button in the label's own lettering.
		var strip = new HBoxContainer(); strip.AddThemeConstantOverride("separation", 10); labelStrip = strip; bio.AddChild(strip);
		labelCrest = new LabelCrest(); strip.AddChild(labelCrest);
		var signedTo = new Label { Text = "SIGNED TO", VerticalAlignment = VerticalAlignment.Center }; signedTo.AddThemeFontOverride("font", PaperTheme.SansSemiBold); signedTo.AddThemeFontSizeOverride("font_size", 13); signedTo.AddThemeColorOverride("font_color", new Color("3a2c18")); strip.AddChild(signedTo);
		labelButton = new Button { Alignment = HorizontalAlignment.Left, Flat = true }; labelButton.Pressed += () => { if (!string.IsNullOrEmpty(profile?.labelId)) LabelRequested?.Invoke(profile.labelId); }; strip.AddChild(labelButton);
		tabs = new HBoxContainer(); tabs.AddThemeConstantOverride("separation", 4); root.AddChild(tabs);
		var paper = new PanelContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
		paper.AddThemeStyleboxOverride("panel", PaperStyleBox.Sheet(new Color("f1e5c8"), 28, 24, 6).Decorated(clip: true, ring: false, seed: 5)); root.AddChild(paper);
		scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled }; paper.AddChild(scroll);
		content = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill }; content.AddThemeConstantOverride("separation", 12); scroll.AddChild(content);
	}

	private void BuildTabs()
	{
		Clear(tabs); tabButtons.Clear(); tabPages.Clear();
		AddTab("OVERVIEW", ShowOverview); AddTab("DISCOGRAPHY", ShowDiscography);
		AddTab("AWARDS", ShowAwards); AddTab("PERSONNEL", ShowPersonnel);
		if (playerFile) AddTab("CONTRACT", ShowContract);
		int start = Mathf.Clamp(startTabIndex, 0, tabPages.Count - 1);
		ActivateTab(start, tabPages[start]);
	}

	private void AddTab(string title, Action page)
	{
		var button = new FolderTabButton { Text = title, SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(145, 42) };
		int index = tabButtons.Count; button.Pressed += () => ActivateTab(index, page); tabs.AddChild(button); tabButtons.Add(button); tabPages.Add(page);
	}

	private void ActivateTab(int index, Action page) { for (int i = 0; i < tabButtons.Count; i++) tabButtons[i].SetActive(i == index); scroll.ScrollVertical = 0; Clear(content); page(); }
	private void ShowOverview()
	{
		TradePrint.Figures(content, ("CHART ENTRIES", profile.totalCharted), ("TOP 40 HITS", profile.top40Hits),
			("TOP 10 HITS", profile.top10Hits), ("NO. 1 RECORDS", profile.numberOneHits));
		var (bio, sheet) = TradePrint.Spread(content);
		TradePrint.Text(bio, "IN PROFILE", PaperTheme.SansBold, 15, PaperTheme.Oxblood);
		TradePrint.Rule(bio, 2);
		TradePrint.Text(bio, JournalisticDescriptor.DescribeArtist(profile), PaperTheme.Serif, 21, PaperTheme.Ink, true);
		TradePrint.ChartLines(sheet, r => r.artistId == profile.artistId, limit: int.MaxValue);
		TradePrint.Text(sheet, "CURRENT LINEUP", PaperTheme.SansBold, 15, PaperTheme.Oxblood);
		TradePrint.Rule(sheet, 2);
		var lineup = profile.personnel.Where(p => p.isActive).Select(p => $"{p.name}   —   {Format(p.role)}").ToList();
		TradePrint.Text(sheet, lineup.Count == 0 ? "No active members." : string.Join("\n", lineup), PaperTheme.Serif, 18, PaperTheme.Ink, true);
		ShowStanding(bio);
		if (ActHistory.Enabled) {
			if (LocalSceneRoomService.PublicRoomHistory(artist.artistId) is { } room) {
				AddHeading("ON STAGE");
				AddBody(room);
			}
			var recent = ActHistory.Releases(artist).FirstOrDefault(x => x.firstTop40.HasValue || x.markets?.Count > 0);
			if (recent != null) {
				AddHeading("ON RECORD");
				AddBody($"{recent.QuotedTitle}  •  {ActHistory.Response(recent)}");
			}
		}
		// The public file's tags, plus whatever the career arc itself earned.
		var tags = profile.reputationTags.Concat(ArtistDiscographyService.DeriveTags(artist)).Distinct().ToList();
		if (tags.Count > 0) AddBody("REPUTATION: " + string.Join("  •  ", tags.Select(t => t.ToDisplayString())));
	}

	/// <summary>The chart record in one line; a count of nothing isn't printed.</summary>
	private string ChartLine() {
		if (profile.totalCharted == 0) return "No chart entries yet.";
		string line = Plural.Of(profile.totalCharted, "chart entry");
		if (profile.top40Hits > 0) line += $", {profile.top40Hits:N0} in the Top 40";
		if (profile.top10Hits > 0) line += $", {profile.top10Hits:N0} in the Top 10";
		if (profile.numberOneHits > 0) line += $", {profile.numberOneHits:N0} at No. 1";
		return line + ".";
	}

	// Presentation (directive §9): surface the recognition the simulation now carries but nothing
	// showed. Reads only; reads nothing unless recognition ran. Household names sit at the top of the
	// act view, and the members who personally carry a name are called out by what they are known for.
	private void ShowStanding(VBoxContainer bio)
	{
		if (artist.publicRecognition <= 0.01f && artist.culturalStanding <= 0.01f) return;
		TradePrint.Text(bio, "STANDING", PaperTheme.SansBold, 15, PaperTheme.Oxblood);
		TradePrint.Rule(bio, 2);
		string line = $"{profile.name} {(profile.isBand ? "are" : "is")} {DescribeRecognition(artist.publicRecognition)}";
		string standing = DescribeStanding(artist.culturalStanding);
		if (standing != null) line += $", with {standing}";
		TradePrint.Text(bio, line + ".", PaperTheme.Serif, 18, PaperTheme.Ink, true);
		var known = (artist.members ?? new List<Musician>())
			.Where(m => m != null && m.isActive && m.personalRecognition > 0.02f)
			.OrderByDescending(m => m.personalRecognition).ToList();
		if (known.Count > 0)
			TradePrint.Text(bio, string.Join("\n", known.Select(m => $"{m.FullName} — {DescribeMemberFame(m)}")), PaperTheme.SerifItalic, 18, PaperTheme.Ink, true);
	}

	private static string DescribeRecognition(float r) =>
		r > 0.60f ? "a household name" : r > 0.40f ? "widely known" : r > 0.20f ? "familiar to anyone who follows the charts"
		: r > 0.08f ? "building a following" : "just beginning to attract notice";
	private static string DescribeStanding(float s) =>
		s > 0.15f ? "a landmark reputation" : s > 0.05f ? "real standing with the critics" : null;
	private static string DescribeMemberFame(Musician m)
	{
		bool live = m.liveReputation > 0.10f, write = m.creativeReputation > 0.10f;
		string known = m.personalRecognition > 0.30f ? "a star in their own right" : m.personalRecognition > 0.12f ? "a recognized name" : "starting to be known";
		if (live && write) return $"{known}, on stage and on the page";
		if (live) return $"{known}, known for the stage";
		if (write) return $"{known}, known as a writer";
		return known;
	}
	private void ShowDiscography()
	{
		var records = GetRecords();
		var history = artist.publicHistory ?? new List<PublicReleaseEntry>();
		var archive = ActHistory.Enabled ? ActHistory.Releases(artist).Where(x =>
			!records.Any(r => r.baseRecord.recordId == x.recordId)).ToArray() : Array.Empty<ActRelease>();
		if (records.Count == 0 && history.Count == 0 && archive.Length == 0) { AddHeading("RELEASES"); AddBody("No releases on file."); return; }
		ShowCurrentReleases(records);
		if (archive.Length > 0) {
			AddHeading("ARCHIVED RELEASES");
			foreach (var entry in archive) {
				string peak = entry.peak > 0 ? $"  •  Peak #{entry.peak}" : "";
				AddBody($"“{entry.title}”  •  Issued {entry.issued.ToHeadlineString()}{peak}\n" +
					ActHistory.Describe(entry,ActHistory.Releases(artist),true));
			}
		}
		ShowEarlierRecords(history);
	}

	private void ShowCurrentReleases(List<RecordRuntimeData> records)
	{
		if (records.Count == 0) return;
		// Grouped by era when the act has an arc on file, so the discography reads as a
		// biography rather than a list. The view model is assembled here and discarded with
		// the panel; it is never stored on the artist.
		var discography = ArtistDiscographyService.Build(artist, records);
		if (!discography.HasEras) { AddHeading("RELEASES"); AddReleases(records); return; }
		foreach (var era in discography.Eras)
		{
			AddHeading(era.Title.ToUpperInvariant());
			if (!string.IsNullOrEmpty(era.Summary)) AddBody(era.Summary);
			if (era.Records.Count == 0) AddBody("No records survive from this period.");
			else AddReleases(era.Records);
		}
		if (discography.Unassigned.Count == 0) return;
		AddHeading("UNDATED"); AddReleases(discography.Unassigned);
	}

	// The public discography before the game began (OpeningCareerService): what the trade papers printed. The
	// charted sides are listed; the rest are counted, so a forty-side career reads as a career and not a ledger.
	private void ShowEarlierRecords(List<PublicReleaseEntry> history)
	{
		if (history.Count == 0) return;
		int first = history.Min(e => e.year), last = history.Max(e => e.year);
		AddHeading(first == last ? $"EARLIER RECORDS — {first}" : $"EARLIER RECORDS — {first}–{last}");
		int lps = history.Count(e => e.format == ReleaseFormat.Album);
		AddBody($"{history.Count - lps} singles and {lps} long-players before {last + 1}.");
		foreach (var e in history.Where(e => e.peakPosition > 0 || e.inferredOpeningRelease).OrderByDescending(e => e.year).ThenBy(e => e.peakPosition > 0 ? e.peakPosition : int.MaxValue))
		{
			string chart = e.format == ReleaseFormat.Album ? "LP chart" : "singles";
			string reach = e.regionId != null && e.peakPosition > 40 ? "  •  a regional seller" : "";
			string result = e.inferredOpeningRelease ? "Chart position unavailable" :
				$"Peak #{e.peakPosition} on the {chart}  •  {e.weeksCharted} {(e.weeksCharted == 1 ? "week" : "weeks")}{reach}";
			AddBody($"“{e.title}”{(e.format == ReleaseFormat.Album ? " (LP)" : "")}  —  {e.year}, {e.labelName}\n{result}");
		}
	}

	private void AddReleases(List<RecordRuntimeData> records)
	{
		foreach (var r in records.OrderByDescending(r => r.baseRecord.releaseDate)) {
			var entry = ActHistory.Enabled ? artist.publicIssues?.GetValueOrDefault(r.baseRecord.recordId) : null;
			string details = entry == null ? "" : ActHistory.Describe(entry,ActHistory.Releases(artist),
				r.baseRecord.creativePlan?.credits?.committed != true);
			var line = new HBoxContainer();
			line.AddThemeConstantOverride("separation", 18);
			content.AddChild(line);
			string format = r.baseRecord.format == ReleaseFormat.Album ? "LP" : "SINGLE";
			var item = TradePrint.Column(line, 2.4f);
			TradePrint.Text(item, entry?.title ?? r.baseRecord.title, PaperTheme.SerifBold, 23, TradePrint.Navy, true);
			TradePrint.Text(item, $"{format}   •   {r.baseRecord.releaseDate.ToHeadlineString()}   •   {TradePrint.LabelFor(r.baseRecord.labelId)?.labelName ?? "Independent"}", PaperTheme.SansSemiBold, 16, PaperTheme.Fade, true);
			string peak = r.peakPosition > 0 ? $"#{r.peakPosition}" : "—";
			TradePrint.Text(line, $"Peak {peak}   •   {r.weeksOnChart} {(r.weeksOnChart == 1 ? "week" : "weeks")}{ChartDetailPanel.SalesStanding(r, "  •  ")}", PaperTheme.SansBold, 17, PaperTheme.Oxblood, true);
			string credits = SessionByline(r.baseRecord).Trim();
			if (credits.Length > 0) AddBody(credits);
			if (!string.IsNullOrEmpty(details)) AddBody(details);
			TradePrint.Rule(content);
		}
	}
	internal static string SessionByline(Record record)
	{
		if (record.creativePlan?.credits is not { committed: true } c) return "";
		var lines = new List<string>();
		if (c.producer != null) {
			string production = c.coProducer == null ? c.producer.name : $"{c.producer.name} and {record.artistName}";
			lines.Add($"Produced by {production}" + (c.arranger != null && c.arranger != c.producer.id
				? $"  •  Arranged by {record.artistName}" : ""));
		}
		var writers = (record.album == null ? record.songwriterNames ?? Array.Empty<string>() :
			record.album.GetAllTracks().SelectMany(t => t.songwriterNames ?? Array.Empty<string>()))
			.Where(name => !string.IsNullOrWhiteSpace(name)).Distinct().ToArray();
		if (writers.Length > 0) lines.Add(CompositionCatalogService.Billed("Written by " + string.Join(", ", writers)));
		var crew = c.crewNames.Zip(c.roles, (name, role) => string.IsNullOrWhiteSpace(name) ? null : $"{name} ({Format(role)})")
			.Where(value => value != null).ToArray();
		if (crew.Length > 0) lines.Add("Session players  •  " + string.Join(", ", crew));
		return lines.Count == 0 ? "" : "\n" + string.Join("\n", lines);
	}

	private void ShowAwards()
	{
		AddHeading("AWARDS"); var awards = GetRecords().Where(r => r.isGrammyNominated || r.isGrammyWinner).ToList();
		if (awards.Count == 0) { AddBody("No nominations yet."); return; }
		foreach (var r in awards) AddBody($"{(r.isGrammyWinner ? "GRAMMY WINNER" : "Grammy nominee")} — “{r.baseRecord.title}”");
	}
	private void ShowPersonnel()
	{
		AddHeading("CURRENT PERSONNEL");
		foreach (var m in artist.members.Where(m => m is { isActive: true })) {
			var line = new HBoxContainer();
			line.AddThemeConstantOverride("separation", 22);
			content.AddChild(line);
			line.AddChild(new PortraitPhoto().Set(Portraits.Member(artist, m), new Vector2(86, 104), PhotoFinish.Glossy, m.personId));
			var bio = TradePrint.Column(line);
			TradePrint.Text(bio, m.FullName, PaperTheme.SerifBold, 25, TradePrint.Navy, true);
			var roles = new List<string> { Format(m.primaryRole) };
			if (m.isBandLeader) roles.Add("Bandleader");
			if (m.isPrimaryWriter) roles.Add("Songwriter");
			TradePrint.Text(bio, string.Join("   •   ", roles), PaperTheme.SansBold, 16, PaperTheme.Oxblood, true);
			TradePrint.Text(bio, $"Joined {m.joinedYear}" + (m.isFoundingMember ? "   •   Founding member" : ""), PaperTheme.Serif, 17, PaperTheme.Ink);
			TradePrint.Rule(content);
		}
		var alumni = profile.personnel.Where(p => !p.isActive).ToList();
		if (alumni.Count > 0) AddHeading("FORMER MEMBERS");
		foreach (var p in alumni) AddBody($"{p.name} — {Format(p.role)}   •   Joined {p.joinedYear}   •   Departed {p.reasonLeft}");
	}
	private void ShowContract()
	{
		AddSignedStamp();
		var desk = PlayerDesk.Instance;
		if (ActHistory.Enabled && ActDecisionContext.OnRoster(desk,artist)) {
			var promises = desk.ContractCommitments.Where(c => c.LabelId == artist.labelId && c.ArtistId == artist.artistId)
				.OrderByDescending(c => c.AgreedDay).ToArray();
			if (promises.Length > 0) {
				AddHeading("PROMISES");
				foreach (var promise in promises) AddBody(ActDecisionContext.Promise(promise));
			}
			var shelf = desk.Masters.Where(m => m.ArtistId == artist.artistId && m.Record?.labelId == artist.labelId && !m.Released)
				.OrderByDescending(m => m.Cut).ToArray();
			if (shelf.Length > 0) {
				AddHeading("UNISSUED MASTERS");
				foreach (var m in shelf) {
					var s = m.Record.sessionFacts;
					AddBody($"“{m.SongTitle}”  •  Recorded {(s?.date ?? m.Cut).ToHeadlineString()}  •  ${m.ProductionCost:N0}" +
						(m.Scheduled ? "  •  In release plan" : "  •  On the shelf") +
						(s?.credits?.Length > 0 ? "\n"+string.Join(", ",s.credits) : ""));
				}
			}
		}
		AddHeading("INTERNAL — CONTRACT"); AddBody($"Royalty rate: {artist.royaltyRate:P1}\nUnrecouped advance: ${artist.unrecoupedAdvance:N0}\nTerm: {artist.contractLength} years\nExpires: {artist.contractExpiresYear}");
		AddHeading("DELIVERABLES"); AddBody(DeliverablesText());
		AddHeading("RIGHTS AND MANAGEMENT"); AddBody(RightsText());
		if (artist.manager != ManagerArchetype.None) {
			var who = new Button { Text = "WHAT THIS MANAGER MEANS FOR YOU", Alignment = HorizontalAlignment.Left, CustomMinimumSize = new Vector2(340, 38), SizeFlagsHorizontal = SizeFlags.ShrinkBegin };
			who.TooltipText = "What they do for the label, and what they cost it.";
			who.Pressed += () => ManagerNote(this, artist);
			content.AddChild(who);
		}
	}
	/// <summary>The deal is signed: the house stamp, in the signing label's ink, pressed at the top of the page.</summary>
	private void AddSignedStamp()
	{
		AILabel signed = ChartManager.Instance?.GetLabelById(artist.labelId);
		Color ink = signed != null ? LabelBrand.For(signed).Pair.Ink : RubberStamp.Blue;
		var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
		row.AddChild(new RubberStamp().Set("Signed", ink, -0.09f, 22));
		content.AddChild(row);
	}
	/// <summary>What the act still owes under this deal. Sides count records they have put out on this label
	/// since the term began; whichever of the sides or the clock runs out first ends the deal.</summary>
	private string DeliverablesText()
	{
		int owed = artist.contractSinglesObligation;
		if (owed <= 0) return "No sides owed. This deal runs by the clock: it ends when the term does.";
		int startYear = artist.contractExpiresYear - artist.contractLength;
		int delivered = GetRecords().Count(r => r.baseRecord.labelId == artist.labelId && r.baseRecord.releaseDate.year >= startYear);
		int togo = Mathf.Max(0, owed - delivered);
		return togo == 0
			? $"All {owed} sides delivered ({delivered} released). The deal ends when the sides are delivered or the term runs out, whichever is first."
			: $"{delivered} of {owed} sides released, {togo} to go. The deal ends when the sides are delivered or the term runs out, whichever is first.";
	}
	private string RightsText()
	{
		string manager = artist.manager == ManagerArchetype.None || string.IsNullOrEmpty(artist.managerName)
			? "Unmanaged: no one speaks for them at the table."
			: $"Managed by {ManagerIdentity.Introduce(ManagerIdentity.Today(artist)) ?? artist.managerName}.";
		return $"{(artist.labelOwnsPublishing ? "The label keeps the publishing." : "The act keeps their publishing.")}\n" +
			$"{(artist.artistCreativeControl ? "The act has creative control." : "The label has the final say on material.")}\n{manager}";
	}
	/// <summary>What a manager does for the label and what they cost it. Names the person, not the type of manager:
	/// the player learns the type from how the manager behaves at the table. Every number comes off
	/// <see cref="ManagerProfile"/>, the same table the contract talks and the chart read.</summary>
	public static void ManagerNote(Node host, SimulatedArtist managed) {
		(_, string helps, string costs) = ManagerProfile.Describe(managed.manager);
		string who = ManagerIdentity.NameOf(managed) ?? "Their manager";
		var modal = PaperModal.Open(host, who.ToUpperInvariant(), 640);
		modal.AddText($"{who} manages {managed.stageName}.");
		modal.AddText("What they do for you: " + helps);
		modal.AddText("What they cost you: " + costs);
		modal.AddText("This follows the act. When their contract comes up, the same manager is across the table.");
		modal.AddButton("DONE", null, PaperModal.ButtonKind.Primary);
	}
	private List<RecordRuntimeData> GetRecords() => ChartManager.Instance?.GetAllRecords().Where(r => r?.baseRecord?.artistId == profile.artistId).ToList() ?? new();
	private void AddHeading(string text) {
		// A typed rubric over a hairline, as on the Morning Paper and the label dossier.
		var l = new Label { Text = text };
		l.AddThemeFontOverride("font", PaperTheme.SansSemiBold); l.AddThemeFontSizeOverride("font_size", 15); l.AddThemeColorOverride("font_color", PaperTheme.Rust);
		content.AddChild(l);
		content.AddChild(new ColorRect { Color = new Color(PaperTheme.Rust, 0.45f), CustomMinimumSize = new Vector2(0, 1), MouseFilter = MouseFilterEnum.Ignore });
	}
	private void AddBody(string text) { var l = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart }; l.AddThemeFontOverride("font", PaperTheme.Serif); l.AddThemeFontSizeOverride("font_size", 18); l.AddThemeColorOverride("font_color", new Color("2b2115")); content.AddChild(l); }
	// A vocal group is an arrangement type; a rock act with that type reads as a band, not a "vocal group".
	private string TypeText() {
		if (profile.artistType == ArtistType.VocalGroup &&
			GenreCatalog.Get(GenreCatalog.MapLegacy(profile.primaryGenre, TimeManager.Instance?.CurrentDate.year ?? 1960)).Family == GenreFamily.Rock)
			return "Band";
		return Format(profile.artistType);
	}

	// The region shown is the market region of the town the act is from, so "from Detroit" never reads "Deep South".
	private string RegionText() {
		string placeRegion = ScenePlaceRegistry.Get(profile.formationPlaceId ?? profile.basePlaceId)?.MarketRegionId;
		return SceneRegionAdapter.ToDisplay(placeRegion) ?? profile.homeRegion?.ToString() ?? "—";
	}

	private static string Format(object value) { var s = value?.ToString() ?? ""; return string.Concat(s.Select((c, i) => i > 0 && char.IsUpper(c) ? " " + c : c.ToString())); }
	private static void Clear(Node node) { foreach (Node child in node.GetChildren()) { node.RemoveChild(child); child.QueueFree(); } }
}
