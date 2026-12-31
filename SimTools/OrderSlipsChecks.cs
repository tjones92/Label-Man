using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

/// <summary>The Promotion and Deals pages: every slip is there, stays on its paper, and sends what's written on it.
/// Prints ORDER_SLIPS_CHECKS_PASS / _FAIL. Add --photos (with a window) for pictures.</summary>
public partial class OrderSlipsChecks : StaffPagesChecks {
	protected override string Report => "ORDER_SLIPS";

	private async Task Turn(string page) {
		panel.OpenAtTab("DISTRIBUTION");
		await Frame();
		Nodes(panel).OfType<Button>().First(b => b.IsVisibleInTree() && b.Text.StartsWith(page)).EmitSignal(Button.SignalName.Pressed);
		await Frame();
	}

	private async Task Press(string text) { Find(text).EmitSignal(Button.SignalName.Pressed); await Frame(.25); }
	private OptionButton List(string holds) => Nodes(Page).OfType<OptionButton>().First(o => Enumerable.Range(0, o.ItemCount).Any(i => o.GetItemText(i).Contains(holds)));
	private static void Choose(OptionButton list, int index) { list.Select(index); list.EmitSignal(OptionButton.SignalName.ItemSelected, index); }

	protected override async Task Pages(PlayerDesk desk, TimeManager clock, int today) {
		await Turn("PROMOTION");
		Check(Shows("follow your first release") && !Nodes(Page).OfType<Button>().Any(b => b.Text.StartsWith("MAIL")), "before a release the page only says what it waits on");
		Tidy("Promotion, empty"); await Photos("empty-Promotion");
		await Turn("DEALS");
		Check(Shows("Deals follow your first release."), "and so do the deals");

		// ---- two singles out ------------------------------------------------------------------------------------------
		desk.Label.cashReserves = 5000f;
		var acts = ArtistManager.Instance.GetAllArtists().Where(a => a.isActive && string.IsNullOrEmpty(a.labelId)).Take(2).ToList();
		for (int i = 0; i < 2; i++) {
			acts[i].labelId = desk.Label.labelId; desk.Label.roster.Add(acts[i]);
			Check(CompetitorManager.Instance.ReleasePlayerRecord(desk.Label, acts[i], new Record {
				recordId = "osc" + i, title = i == 0 ? "Don't You Go Telling Everybody On Me" : "Rain", artistId = acts[i].artistId, artistName = acts[i].stageName,
				format = ReleaseFormat.Single, primaryGenre = Genre.RnB, hookStrength = .7f, productionQuality = .6f }, 0f, 0f, clock.CurrentDate), "released single " + i);
		}
		await Turn("PROMOTION");
		Check(Shows("Start in town") && !Shows("THE TRADES"), "release day still sends you round the town first");
		foreach (var single in desk.ReleasedRecords) single.baseRecord.releaseDate = clock.CurrentDate.AddDays(-20);
		desk.DebugSetPressStock("osc0", 800, 40, 840, 0f);
		desk.DebugSetPressStock("osc1", 300, 0, 300, 0f);

		// ---- the territory card -------------------------------------------------------------------------------------------
		await Turn("WHOLESALE");
		var play = List("best single");
		Check(play.ItemCount == 3 && play.Selected == 0, "the founder can say which of two singles to play the houses");
		string market = desk.GetPlaceableMarkets().First(r => !desk.IsProvenInRegion(r.regionId)).regionId;
		Check(Shows(desk.LinePitchFacts(market, desk.LinePitchPick(market))), "the card says what a house there will go on");
		Choose(play, Enumerable.Range(0, 3).First(i => play.GetItemText(i).Contains("Rain")));
		await Frame(.3);
		Check(List("best single").Text.Contains("Rain") && Shows(desk.LinePitchFacts(market, "osc1")), "choosing a single changes the case on the card");
		foreach (var button in Nodes(Page).OfType<Button>().Where(b => b.HasMeta("territory"))) {
			string id = button.GetMeta("territory").AsString();
			Check(button.Disabled == ((desk.LineVisitBlocked(id) ?? desk.LinePitchBlock(id, "osc1")) != null), "the call is open only from a town there, where a house will hear it: " + id);
		}
		Tidy("Territory card"); await Photos("Territory");

		// ---- promotion --------------------------------------------------------------------------------------------------
		await Turn("PROMOTION");
		foreach (string says in new[] { "MAIL THE LIST", "SUBMIT IT", "QUARTER", "SEND THE DISC", "SEND THE SHEET" }) Check(Shows(says), "promotion shows " + says);
		Check(!Nodes(Page).OfType<Label>().Any(l => l.Text == "?"), "nothing hides behind a question mark");
		Tidy("Promotion"); await Photos("Promotion");
		var record = List("promo on hand");
		Choose(record, Enumerable.Range(0, record.ItemCount).First(i => record.GetItemText(i).Contains("Rain")));
		Check(Find("MAIL THE LIST").Disabled && Find("MAIL THE LIST").TooltipText.Contains("No promo copies"), "a single with no promo copies can't be mailed, and the slip says why");
		Choose(record, Enumerable.Range(0, record.ItemCount).First(i => record.GetItemText(i).Contains("Telling")));
		Check(!Find("MAIL THE LIST").Disabled, "one with copies can");
		Nodes(Page).OfType<SpinBox>().First().Value = 3;
		await Press("MAIL THE LIST");
		Check(desk.StockFor("osc0").PromoRemaining == 37, $"three copies go out: {desk.StockFor("osc0").PromoRemaining} left");
		desk.Label.cashReserves = 5000f;
		int subs = desk.TradeSubmissions.Count;
		await Press("SUBMIT IT");
		string sent = new[] { "osc0", "osc1" }.FirstOrDefault(desk.HasPendingTradeSubmission);
		Check(desk.TradeSubmissions.Count == subs + 1 && sent != null && Shows("Waiting to hear back."), "a record goes to the review desk and its slip says so");
		float cash = desk.Label.cashReserves;
		await Press("QUARTER");
		Check(desk.Label.cashReserves == cash - PlayerDesk.TradeAdCost(TradeAdTier.QuarterPage), "a quarter page is paid for");
		int pitches = MediaAtmosphereService.Pitches.Count();
		await Press("SEND THE DISC");
		await Press("SEND THE SHEET");
		Check(MediaAtmosphereService.Pitches.Count() == pitches + 2 && Shows("BOOKED AND WAITING"), "a disc and a press sheet go out and are listed as waiting");

		// ---- answers wanted ---------------------------------------------------------------------------------------------
		var state = MediaAtmosphereService.State;
		int day = BroadcastExposure.DayIndex(clock.CurrentDate);
		string title = "Don't You Go Telling Everybody On Me", outlet = MediaOutletCatalog.Press.First(o => o.Publishing(clock.CurrentDate)).Id;
		int air = Enumerable.Range(day + 6, 21).First(d => MediaOutletCatalog.Get("ed_sullivan").VersionOn(MediaAtmosphereService.FromDayIndex(d)) != null);
		state.Pitches.Add(new MediaPitch { Id = "osc-tv", Kind = PitchKind.Television, Status = PitchStatus.Offered, ProgramId = "ed_sullivan", RecordId = "osc0", ArtistId = acts[0].artistId,
			ArtistName = acts[0].stageName, Title = title, AirDay = air, OfferExpiresDay = day + 4, ReachLow = 12e6, ReachHigh = 21e6, TeenShare = .22, CostNote = "rehearsal $15, the act's travel about $90" });
		state.StandardsQueries.Add(new StandardsQuery { Id = "osc-std", ProgramId = "ed_sullivan", ArtistId = acts[0].artistId, ArtistName = acts[0].stageName, RecordId = "osc0", Title = title, Raised = clock.CurrentDate,
			Deadline = clock.CurrentDate.AddDays(3), AirDate = clock.CurrentDate.AddDays(12), Tag = "alcohol", Evidence = "the word “whiskey”", Authority = "CBS program practices", RequestedChange = "sing another word",
			ProducerSympathetic = true, PlayerQuery = true });
		state.Inquiries.Add(new MediaInquiry { Id = "osc-ask", Kind = InquiryKind.OrdersQuestion, OutletId = outlet, ArtistId = acts[0].artistId, RecordId = "osc0", Title = title, ActualUnits = 640, Day = day, DeadlineDay = day + 4 });
		state.Inquiries.Add(new MediaInquiry { Id = "osc-pix", Kind = InquiryKind.PhotoRequest, OutletId = outlet, ArtistId = acts[0].artistId, ArtistName = acts[0].stageName, Day = day, DeadlineDay = day + 9 });
		state.ResidencyOffers.Add(new MediaResidencyOffer { Id = "osc-series", ProgramId = "ed_sullivan", ArtistId = acts[0].artistId, ArtistName = acts[0].stageName, ShowName = "Saturday Hop", OfferedDay = day,
			ExpiresDay = day + 7, SeasonEndDay = day + 180, ReachLow = 4e6, ReachHigh = 7e6, TeenShare = .6 });
		state.Stories.Add(new MediaStory { Id = "osc-clip", RootId = "osc-clip", OutletId = outlet, Angle = StoryAngle.Hometown, Status = StoryStatus.Scheduled, IssueDay = day, LeadDay = day, PlayerSubject = true,
			ArtistId = acts[0].artistId, ArtistName = acts[0].stageName, RecordId = "osc0", Title = title, Inaccurate = true, InaccurateClaim = "the label's home town printed wrong" });
		await Turn("PROMOTION");
		foreach (string says in new[] { "WAITING FOR YOUR ANSWER", "CBS program practices", "CONFIRM THE DATE", "PROPOSE THESE TERMS", "GIVE THE REAL FIGURE", "EXCLUSIVE SESSION", "ASK FOR A CORRECTION" }) Check(Shows(says), "promotion shows " + says);
		Check(Find("CONFIRM THE DATE").GetGlobalRect().Position.Y < Find("MAIL THE LIST").GetGlobalRect().Position.Y, "answers wanted lie above the order slips");
		Tidy("Answers wanted"); await Photos("Answers");
		await Press("GIVE THE REAL FIGURE");
		Check(!state.Inquiries.First(i => i.Id == "osc-ask").Open && !Shows("GIVE THE REAL FIGURE"), "a reporter is answered from the letter");

		panel.OpenFirstReleaseMailing("osc1");
		await Frame(.3);
		var slip = (Control)panel.FindChild("MailingOrder", true, false);
		Check(List("promo on hand").Text.Contains("Rain") && slip.GetGlobalRect().Position.Y < GetViewport().GetVisibleRect().End.Y, "a record's own link turns to the mailing order with that record on it");

		// ---- deals ------------------------------------------------------------------------------------------------------
		await Turn("DEALS");
		Check(Find("PITCH FOR A DEAL").Disabled && Shows("biting"), "the pitch says why nobody will sit down yet");
		Check(Shows("SELL THEM THE COPIES"), "an act can buy a run of its own single");
		Tidy("Deals"); await Photos("Deals");
		cash = desk.Label.cashReserves;
		int free = desk.StockFor("osc0").Remaining + desk.StockFor("osc1").Remaining;
		Nodes(Page).OfType<SpinBox>().First().Value = PlayerDesk.ArtistBuyInMin;
		await Press("SELL THEM THE COPIES");
		Check(desk.StockFor("osc0").Remaining + desk.StockFor("osc1").Remaining == free - PlayerDesk.ArtistBuyInMin && desk.Label.cashReserves > cash, "the copies leave and the cash comes in");
		var major = CompetitorManager.Instance.GetAllLabels().First(l => l.tier == LabelTier.Major);
		var offer = new DistributionDeal { distributorId = major.labelId, marginSkim = .28f, termWeeks = 78, advance = 2500f, ownsMasters = true, reachGranted = .5f, grantedRegions = new[] { desk.Label.homeRegion },
			signedWeek = ChartManager.Instance.GetCurrentChartWeek() };
		offer.Cover("osc0");
		desk.DebugSetPendingDistributionOffer(offer);
		await Turn("DEALS");
		foreach (string says in new[] { major.labelName, "28%", "78 weeks", "$2,500", "Theirs when it ends", "SIGN", "WALK AWAY" }) Check(Shows(says), "the offer shows " + says);
		Check(!Shows("PITCH FOR A DEAL"), "nobody else is pitched while an offer is open");
		Tidy("Offer"); await Photos("Offer");
		await Press("WALK AWAY");
		Check(desk.PendingDistributionOffer == null && Shows("PITCH FOR A DEAL"), "walking away clears it");
		desk.Label.activeDeal = offer; offer.unrecoupedAdvance = 1800f;
		desk.Office.RenewalPaper = new() { DistributorId = major.labelId, MarginSkim = .32f, ReachGranted = .4f, TermWeeks = 52, LastDay = today + 30, BuyOut = 18000f };
		await Turn("DEALS");
		foreach (string says in new[] { "AGREEMENT IN FORCE", "$1,800 of the advance", "SIGN THE NEW PAPER", "SELL THEM THE LABEL" }) Check(Shows(says), "the agreement shows " + says);
		Tidy("Agreement"); await Photos("Agreement");
	}
}
