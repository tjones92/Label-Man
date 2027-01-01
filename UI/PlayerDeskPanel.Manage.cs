using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>A row of tally boxes, inked in as they are filled: sides delivered under a contract.</summary>
public partial class TallyRow : Control {
	private const float Box = 12f, Gap = 5f;
	private int filled, total;

	public TallyRow Set(int done, int of) {
		filled = done;
		total = of;
		CustomMinimumSize = new Vector2(total * (Box + Gap) - Gap, Box + 2f);
		MouseFilter = MouseFilterEnum.Ignore;
		QueueRedraw();
		return this;
	}

	public override void _Draw() {
		for (int i = 0; i < total; i++) {
			var box = new Rect2(i * (Box + Gap), 1f, Box, Box);
			if (i < filled) DrawRect(box, PaperTheme.Oxblood);
			DrawRect(box, i < filled ? PaperTheme.Oxblood : PaperTheme.Edge, false, 1.5f);
		}
	}
}

/// <summary>
/// The MANAGE window for one act. Top to bottom: who they are and where they stand (photo, name, five ruled figures, the
/// studio), the ways to get them a song (one card each, and only the one picked opens its list), then their songbook.
/// </summary>
public partial class PlayerDeskPanel {
	private enum SongSource { None, Cover, Writer, Demo }
	private const int MostTallyBoxes = 10;
	private SongSource songSource;
	private string openWriterId;
	private Control songSourceHead;

	private void CloseSongSource() {
		songSource = SongSource.None;
		openWriterId = null;
	}

	private void RenderManage(PlayerDesk desk, SimulatedArtist artist) {
		var back = Btn("‹ BACK TO ROSTER");
		back.Pressed += () => { managingArtistId = null; CloseSongSource(); Refresh(); };
		content.AddChild(back);
		content.AddChild(ActCard(desk, artist));

		if (!desk.AtHome) {
			var banner = FileText($"You're on the road in {desk.CurrentCity?.name ?? "town"}. Writing, teaching covers and the studio " +
				"need the office. Drive home (DISTRIBUTION) to work with the act.", PaperTheme.SansSemiBold, 16, PaperTheme.Oxblood);
			banner.AutowrapMode = TextServer.AutowrapMode.WordSmart;
			content.AddChild(banner);
		}

		SongSources(desk, artist);
		content.AddChild(BuildSongbook(desk, artist));
	}

	// ---- the act ------------------------------------------------------------------------------------------

	/// <summary>The act's own card: publicity photo, name, what they play and who speaks for them, the two places to take
	/// them, and the deal set out as figures under captions.</summary>
	private Control ActCard(PlayerDesk desk, SimulatedArtist artist) {
		int year = TimeManager.Instance?.CurrentDate.year ?? 1960;
		bool matured = RosterManager.IsContractMatured(artist, year, ChartManager.Instance?.GetCurrentChartWeek() ?? 0);

		var card = new PanelContainer { Name = "ActCard", SizeFlagsHorizontal = SizeFlags.ExpandFill };
		var paper = PaperStyleBox.Sheet(new Color("f6ecd0"), 20, 16, 6, PaperTheme.Edge);
		paper.Burn = .5f; paper.Falloff = .45f;
		card.AddThemeStyleboxOverride("panel", paper);
		var column = new VBoxContainer();
		column.AddThemeConstantOverride("separation", 12);
		card.AddChild(column);

		var top = new HBoxContainer();
		top.AddThemeConstantOverride("separation", 20);
		column.AddChild(top);
		top.AddChild(new PortraitPhoto().Set(Portraits.Act(artist), new Vector2(120, 142), PhotoFinish.Glossy, artist.artistId));

		var who = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
		who.AddThemeConstantOverride("separation", 6);
		top.AddChild(who);
		PersonnelLine(who, artist.stageName, PaperTheme.Elite, 32, Ink);
		string town = ScenePlaceRegistry.Get(artist.geography?.originPlaceId)?.Name;
		PersonnelLine(who, (GenreNameFormatter.Format(artist.primaryGenre) + (town == null ? "" : $"   •   {town}")).ToUpperInvariant(), PaperTheme.Print, 14, Rust);
		if (artist.manager != ManagerArchetype.None && ManagerIdentity.NameOf(artist) is { } manager)
			PersonnelLine(who, $"Managed by {manager}", PaperTheme.SerifItalic, 17, Heard);
		if (desk.HolderPaperLine(artist) is { } held) PersonnelLine(who, held, PaperTheme.SerifItalic, 16, PaperTheme.Oxblood);
		// The same two marks the Band Room file wears; steady spirits get none.
		if (artist.morale > 0.08f) who.AddChild(Mark("Good spirits", new Color("2f6b2a"), -.05f));
		else if (artist.morale < -0.10f) who.AddChild(Mark("Low spirits", RubberStamp.Red, .05f));

		var verbs = new VBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter, CustomMinimumSize = new Vector2(210, 0) };
		verbs.AddThemeConstantOverride("separation", 10);
		top.AddChild(verbs);
		var studio = Primary(desk.Session?.ArtistId == artist.artistId ? "RETURN TO STUDIO" : "TAKE INTO STUDIO");
		studio.CustomMinimumSize = new Vector2(0, 46);
		studio.Pressed += () => UIManager.Instance?.OpenStudio(artist.artistId);
		verbs.AddChild(studio);
		var dossier = Btn("ARTIST FILE");
		dossier.SizeFlagsHorizontal = SizeFlags.Fill;
		dossier.CustomMinimumSize = new Vector2(0, 36);
		dossier.Pressed += () => UIManager.Instance?.OpenArtist(artist.artistId, true);
		verbs.AddChild(dossier);

		InkRule(column, 2);
		var figures = new HBoxContainer();
		figures.AddThemeConstantOverride("separation", 16);
		column.AddChild(figures);
		VBoxContainer Figure(string caption, string value, string note, Color? ink = null) {
			if (figures.GetChildCount() > 0) figures.AddChild(new ColorRect { Color = new Color(PaperTheme.Edge, .55f), CustomMinimumSize = new Vector2(1, 0), MouseFilter = MouseFilterEnum.Ignore });
			var cell = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1f, CustomMinimumSize = new Vector2(150, 0) };
			cell.AddThemeConstantOverride("separation", 1);
			figures.AddChild(cell);
			PersonnelLine(cell, caption, PaperTheme.SansBold, 13, PaperTheme.Oxblood);
			PersonnelLine(cell, value, PaperTheme.SerifBold, 27, ink ?? Ink);
			PersonnelLine(cell, note, PaperTheme.Sans, 14, Heard);
			return cell;
		}
		Figure("STANDING", Words(artist.careerState.ToString()), artist.numberOnes > 0 ? Plural.Of(artist.numberOnes, "No. 1 record")
			: artist.top40Hits > 0 ? $"{artist.top40Hits:N0} in the Top 40" : "No Top 40 hits yet");
		Figure("RECORDS OUT", artist.totalReleases.ToString("N0"), artist.charted > 0 ? $"{artist.charted:N0} on the charts" : "None have charted");
		Figure("ROYALTY", $"{artist.royaltyRate:P1}", artist.labelOwnsPublishing ? "You keep the publishing" : "They keep the publishing");
		bool owing = artist.unrecoupedAdvance >= .5f;
		Figure("STILL TO RECOUP", $"${Mathf.Max(0f, artist.unrecoupedAdvance):N0}", owing ? "Before royalties are paid" : "Nothing owed", owing ? PaperTheme.Oxblood : null);
		int owed = artist.contractSinglesObligation, done = Mathf.Clamp(artist.contractReleases, 0, Mathf.Max(0, owed));
		var deal = Figure("CONTRACT", matured ? "Up now" : $"To {artist.contractExpiresYear}",
			owed <= 0 ? "Runs by the clock" : $"{done} of {Plural.Of(owed, "side")} delivered", matured ? PaperTheme.Oxblood : null);
		if (owed is > 0 and <= MostTallyBoxes) deal.AddChild(new TallyRow().Set(done, owed));
		return card;
	}

	private static Control Mark(string text, Color ink, float tilt) {
		var stamp = new RubberStamp().Set(text, ink, tilt, 13);
		stamp.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
		return stamp;
	}

	private static void InkRule(Container host, int thickness = 1) => host.AddChild(new ColorRect {
		Color = new Color(PaperTheme.Ink, thickness > 1 ? .8f : .3f), CustomMinimumSize = new Vector2(0, thickness), MouseFilter = MouseFilterEnum.Ignore
	});

	// ---- where a song comes from ---------------------------------------------------------------------------

	/// <summary>One card per way of getting a song. Writing is a button; the others open their list underneath, one at a time.</summary>
	private void SongSources(PlayerDesk desk, SimulatedArtist artist) {
		songSourceHead = Heading("GET THEM A SONG");
		var cards = new HBoxContainer { Name = "SongSources" };
		cards.AddThemeConstantOverride("separation", 12);
		content.AddChild(cards);

		var write = SongCard(cards, "THEIR OWN", "They write it themselves. A session doesn't always finish a song.",
			$"{PlayerDesk.WriteHours} hours", "WRITE A NEW SONG", false);
		write.Pressed += () => Act(() => { bool ok = PlayerDesk.Instance.WriteSongs(artist, out string message); Say(message, ok); return ok; });

		var learning = desk.RehearsalsFor(artist.artistId).FirstOrDefault(r => !r.IsCommission);
		int days = desk.EstimateCoverLearnDays(artist);
		var teach = SongCard(cards, "FROM THE CATALOG", learning == null ? "A song somebody else has already cut, or a standard."
			: $"Working up “{learning.Title}”. Ready {learning.ReadyDate.ToHeadlineString()}.",
			$"{PlayerDesk.TeachHours} hours, then {Plural.Of(days, "day")}", songSource == SongSource.Cover ? "HIDE THE CATALOG" : "TEACH A COVER", songSource == SongSource.Cover);
		teach.Disabled = learning != null && songSource != SongSource.Cover;
		GreyWhy(teach, "They work up one cover at a time.");
		teach.Pressed += () => OpenSongSource(SongSource.Cover);

		if (!ProfessionalWritingMarket.Enabled) {
			bool busy = desk.IsCommissioning(artist.artistId);
			var commission = SongCard(cards, "WRITTEN TO ORDER", busy ? "A writer is working on a song for them." : "A new song from a professional writer.",
				$"${desk.CommissionConvictionQuote:N0}", "COMMISSION A SONG", false);
			commission.Disabled = busy;
			GreyWhy(commission, "It goes in the songbook when it is finished.");
			commission.Pressed += () => TakeSong(() => (PlayerDesk.Instance.CommissionSong(artist, out string message), message));
			if (songSource == SongSource.Cover) CoverBrowser(desk, artist);
			return;
		}

		var writers = ProfessionalWritingMarket.Offers(desk.Label, artist).Take(4).ToArray();
		var free = writers.Where(w => w.Available).ToArray();
		var hire = SongCard(cards, "WRITTEN TO ORDER", CommissionStatus(desk, artist) ?? "A new song written for them by a professional.",
			free.Length == 0 ? "Nobody free right now" : $"From ${free.Min(w => w.CommissionFee):N0}, {WeekSpan(free.Min(w => w.DeliveryWeeks), free.Max(w => w.DeliveryWeeks))}",
			songSource == SongSource.Writer ? "HIDE THE WRITERS" : "COMMISSION A WRITER", songSource == SongSource.Writer);
		hire.Disabled = writers.Length == 0 && songSource != SongSource.Writer;
		GreyWhy(hire, "No writers are working this year.");
		hire.Pressed += () => OpenSongSource(SongSource.Writer);

		var demos = DemosFor(desk, artist);
		var shelf = SongCard(cards, "OFF THE SHELF", demos.Length == 0 ? "The publishers have nothing for them right now."
			: $"{Plural.Of(demos.Length, "finished demo")} the publishers are offering in {GenreNameFormatter.Format(artist.primaryGenre)}.",
			demos.Length == 0 ? "" : $"{DemoFee(demos.Min(s => ProfessionalWritingMarket.LicenseFee(s, desk.Label, artist)), from: true)}, 2 days",
			songSource == SongSource.Demo ? "HIDE THE DEMOS" : "LICENSE A DEMO", songSource == SongSource.Demo);
		shelf.Disabled = demos.Length == 0 && songSource != SongSource.Demo;
		GreyWhy(shelf, "Try again later, or have a song written to order.");
		shelf.Pressed += () => OpenSongSource(SongSource.Demo);

		switch (songSource) {
			case SongSource.Cover: CoverBrowser(desk, artist); break;
			case SongSource.Writer: WriterList(desk, artist, writers); break;
			case SongSource.Demo: DemoList(desk, artist, demos); break;
		}
	}

	/// <summary>An index card: where the song comes from, what that means, what it costs, and one verb along the foot. The
	/// open one is lit and edged in oxblood.</summary>
	private static Button SongCard(Container row, string source, string note, string cost, string verb, bool open) {
		var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1f };
		var stock = PaperStyleBox.Sheet(new Color(open ? "fff3cf" : "f3e8c9"), 14, 12, 4, open ? PaperTheme.Oxblood : PaperTheme.Edge);
		stock.Burn = .35f; stock.Falloff = .35f; stock.BorderWidth = open ? 2 : 1;
		card.AddThemeStyleboxOverride("panel", stock);
		row.AddChild(card);
		var column = new VBoxContainer();
		column.AddThemeConstantOverride("separation", 6);
		card.AddChild(column);
		PersonnelLine(column, source, PaperTheme.SansBold, 13, PaperTheme.Oxblood);
		PersonnelLine(column, note, PaperTheme.Sans, 15, Ink).SizeFlagsVertical = SizeFlags.ExpandFill;
		PersonnelLine(column, cost, PaperTheme.TypedBold, 15, Heard);
		var button = Btn(verb);
		button.SizeFlagsHorizontal = SizeFlags.Fill;
		button.CustomMinimumSize = new Vector2(0, 38);
		column.AddChild(button);
		return button;
	}

	/// <summary>Opens a source's list, or closes it if it is the one open, and brings the cards to the top of the page so the list shows under them.</summary>
	private void OpenSongSource(SongSource source) {
		songSource = songSource == source ? SongSource.None : source;
		openWriterId = null;
		int keep = contentScroll.ScrollVertical;
		Refresh();
		GetTree().CreateTimer(0.05).Timeout += () => {
			if (!IsInstanceValid(contentScroll)) return;
			contentScroll.ScrollVertical = keep;
			if (songSource != SongSource.None && IsInstanceValid(songSourceHead) && songSourceHead.IsInsideTree())
				contentScroll.ScrollVertical = keep + (int)(songSourceHead.GlobalPosition.Y - contentScroll.GlobalPosition.Y) - 8;
		};
	}

	/// <summary>Taking a song on: once it is agreed the list is done with, so it closes and the page goes back to the act.</summary>
	private void TakeSong(Func<(bool Ok, string Message)> action) {
		var (ok, message) = action();
		if (ok) CloseSongSource();
		Say(message, ok);
		Refresh();
		if (ok) RestoreScroll(0);
	}
}
