using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>The Promotion and Deals pages: every job the office sends out is its own slip, filled in and signed on the page,
/// and whatever is waiting on the owner's answer lies on top.</summary>
public partial class PlayerDeskPanel {
	/// <summary>A blank on a slip: what's asked on the left, and the list to pick from.</summary>
	private OptionButton Blank(string asked, IEnumerable<string> choices, int selected = 0) {
		var pick = Option();
		foreach (string choice in choices) pick.AddItem(CompositionCatalogService.Billed(choice));
		pick.FitToLongestItem = false;
		pick.ClipText = true;
		pick.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
		pick.CustomMinimumSize = new Vector2(0, 34);
		pick.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		if (pick.ItemCount > 0) pick.Select(Mathf.Clamp(selected, 0, pick.ItemCount - 1));
		// Typed on a line of the form, not boxed like a control.
		foreach (string state in new[] { "normal", "hover", "pressed", "hover_pressed", "focus", "disabled" })
			pick.AddThemeStyleboxOverride(state, new StyleBoxFlat {
				BgColor = new Color(PaperTheme.Highlighter, state is "normal" or "focus" or "disabled" ? 0f : .4f), DrawCenter = state != "focus",
				BorderColor = state == "focus" ? Rust : new Color(Ink, .7f), BorderWidthBottom = 2,
				ContentMarginLeft = 4, ContentMarginRight = 24, ContentMarginTop = 2, ContentMarginBottom = 2 });
		pick.AddThemeFontOverride("font", PaperTheme.Typed);
		pick.AddThemeFontSizeOverride("font_size", 16);
		BlankLine(asked, pick);
		return pick;
	}

	private void BlankLine(string asked, Control fill) {
		var line = new HBoxContainer();
		line.AddThemeConstantOverride("separation", 10);
		content.AddChild(line);
		var print = PosterLine(asked, PaperTheme.SansSemiBold, 15, Ink, false);
		print.CustomMinimumSize = new Vector2(76, 0);
		print.SizeFlagsVertical = SizeFlags.ShrinkCenter;
		line.AddChild(print);
		line.AddChild(fill);
	}

	/// <summary>One printed term of an agreement and what was typed against it.</summary>
	private void TermLine(string print, string typed, Color? ink = null) {
		var line = new HBoxContainer();
		line.AddThemeConstantOverride("separation", 14);
		content.AddChild(line);
		var term = PosterLine(print, PaperTheme.SansBold, 13, Heard, false);
		term.CustomMinimumSize = new Vector2(130, 0);
		term.SizeFlagsVertical = SizeFlags.ShrinkCenter;
		line.AddChild(term);
		var value = GigLabel(CompositionCatalogService.Billed(typed), PaperTheme.TypedBold, 16, ink ?? Ink);
		value.SizeFlagsHorizontal = SizeFlags.ExpandFill;
		line.AddChild(value);
	}

	private void SlipRule() => content.AddChild(PosterRule(new Color("a08a5c", .6f), 2));

	/// <summary>The buttons along the foot of a wide slip.</summary>
	private HFlowContainer FootButtons() {
		var row = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		row.AddThemeConstantOverride("h_separation", 10);
		row.AddThemeConstantOverride("v_separation", 6);
		content.AddChild(row);
		return row;
	}

	private void Foot(Container row, Button button, Func<(bool, string)> action) {
		button.CustomMinimumSize = new Vector2(0, 38);
		button.Pressed += () => ActSay(action);
		row.AddChild(button);
	}

	/// <summary>What the page is still waiting on, or null when everything on it is open.</summary>
	private static string DistributionWait(PlayerDesk desk, bool deals) {
		if (!desk.ReleasedRecords.Any(record => record?.baseRecord != null)) return deals ? "Deals follow your first release." : "Mailing and the trades follow your first release.";
		var (mail, houses, firstOut) = DistributionStages(desk);
		string Day(int days) => LocalSceneRoomService.Date(LocalSceneRoomService.Day(firstOut) + days).ToHeadlineString();
		if (deals) return houses ? null : $"Distribution deals and artist buy-ins open on {Day(DistributionHouseStageDays)}, or sooner if a record breaks out somewhere.";
		return mail ? null : $"Start in town: place copies with a shop, or take one to a station. The mailing, the trades and the press desk open once copies are out, or on {Day(DistributionMailStageDays)}.";
	}

	// ---- PROMOTION -----------------------------------------------------------------------------------------------------

	private void PagePromotion(PlayerDesk desk) {
		bool hasReleased = desk.ReleasedRecords.Any(record => record?.baseRecord != null);
		bool stageMail = DistributionStages(desk).Mail;
		DrawMediaAnswers(desk);
		if (DistributionWait(desk, deals: false) is { } wait) Section("PROMOTION", wait);
		DrawMailingOrder(desk, stageMail);
		if (stageMail) DrawTradeSlips(desk);
		if (!hasReleased || stageMail) DrawMediaDesk(desk);
	}

	/// <summary>The mailing (office only): the only way to touch a market you can't drive to.</summary>
	private void DrawMailingOrder(PlayerDesk desk, bool stageMail) {
		var records = desk.MailingRecords().ToList();
		if (records.Count == 0 || !stageMail && records.All(r => r.RecordId != mailingRecordId)) return;
		var form = HouseForm(desk.Label, "Mailing order", WorkOrder.Serial("mail:" + desk.Label.labelId));
		mailingSlip = form.Sheet;
		form.Sheet.Name = "MailingOrder";
		WithForm(form, () => {
			SmallPrint("Promo copies to disc jockeys you can't drive to. Most land in the bin. The rest get you a hearing.");
			if (!desk.AtHome) { Line("You mail from the office. Drive home to work the list.", 16); return; }
			var regions = (ChartManager.Instance?.GetAllRegions() ?? Enumerable.Empty<MarketRegion>()).OrderBy(r => r.regionName).ToList();
			if (regions.Count == 0) return;
			var record = Blank("Record", records.Select(r => $"“{r.Title}”, {r.PromoOnHand:N0} promo on hand"), records.FindIndex(r => r.RecordId == mailingRecordId));
			record.ItemSelected += index => mailingRecordId = records[(int)index].RecordId;
			var market = Blank("Market", regions.Select(r => r.regionName), regions.FindIndex(r => r.regionId == (mailingRegionId ?? desk.Label.homeRegion)));
			market.ItemSelected += index => mailingRegionId = regions[(int)index].regionId;
			var copies = Spin(1, 500, 1, 25);
			BlankLine("Copies", TypedBlank(copies, null, null));
			var names = Line("", 15);
			var row = FootButtons();
			var mail = Btn("MAIL THE LIST");
			var staff = desk.CanAssignOfficeMailing ? Btn("SIGN MAILING FOR STAFF") : null;
			string RecordId() => records[record.Selected].RecordId;
			string RegionId() => regions[market.Selected].regionId;
			// The count is capped by the stations left on the list and the promo copies in hand.
			void Read() {
				var status = desk.MailingStatus(RecordId(), RegionId());
				int most = Mathf.Min(status.Unsent, records[record.Selected].PromoOnHand);
				copies.MaxValue = Mathf.Max(1, most);
				copies.Value = Mathf.Clamp((int)copies.Value, 1, Mathf.Max(1, most));
				copies.Editable = most > 0;
				mail.Disabled = most == 0;
				string why = status.Unsent == 0 ? "Nobody left on the list there." : "No promo copies of this one in hand.";
				mail.TooltipText = most == 0 ? why : "";
				if (staff != null) { staff.Disabled = most == 0; staff.TooltipText = most == 0 ? why : ""; }
				names.Text = $"{Plural.Of(status.Unsent, "station")} left to mail or try again. {status.Queued} waiting to go, {status.Transit} in the mail, {status.Serviced} have it.";
			}
			record.ItemSelected += _ => Read();
			market.ItemSelected += _ => Read();
			Read();
			Foot(row, mail, () => (desk.MailPromoCopies(RecordId(), RegionId(), (int)copies.Value, out string m), m));
			if (staff != null) Foot(row, staff, () => (desk.AssignOfficeMailing(RecordId(), RegionId(), (int)copies.Value, out string m), m));
			SmallPrint($"About ${PlayerDesk.MailerCostPerCopy:F2} a copy for the mailer and postage. {ActionCosts.Planning}h for up to {PlayerDesk.MailingFreePieces}, and an hour for each {PlayerDesk.MailingPiecesPerExtraHour} more.");
		});
	}

	/// <summary>The trades (office only): a slip to a record, for the review desk and for paid space, and the breakout column.</summary>
	private void DrawTradeSlips(PlayerDesk desk) {
		Section("THE TRADES", "A good review talks to distributors and one-stops, not the public. Word comes back in a week or two, and most records get nothing.");
		if (!desk.AtHome) Line("You work the trades from the office.");
		else {
			var released = desk.ReleasedRecords.Where(r => r?.baseRecord != null)
				.OrderByDescending(r => LocalSceneRoomService.Day(r.baseRecord.releaseDate)).ToList();
			const int onTop = 4;
			SideBySide(2, () => { foreach (var record in released.Take(onTop)) TradeSlip(desk, record.baseRecord); });
			if (released.Count > onTop && ExpandFile("oldtrades", "OLDER RECORDS", Plural.Of(released.Count - onTop, "slip")))
				SideBySide(2, () => { foreach (var record in released.Skip(onTop)) TradeSlip(desk, record.baseRecord); });
		}
		var rivals = desk.RivalBreakoutListings().Take(6).ToList();
		if (rivals.Count == 0) return;
		OnPaper(Slip("e6e1d3", "8d8778", 22, 16), () => {
			Line("Breakouts elsewhere", 22, PaperTheme.Lettering(LetteringStyle.Didone));
			SlipRule();
			foreach (var (label, title, region) in rivals) Line($"“{title}” on {label}, {region}", 16, PaperTheme.Serif);
		});
	}

	private void TradeSlip(PlayerDesk desk, Record record) {
		string id = record.recordId;
		bool pending = desk.HasPendingTradeSubmission(id), sent = desk.HasEverSubmittedToTrade(id);
		var outcome = desk.ActiveTradeOutcome(id);
		var breakouts = desk.BreakoutRegionNames(id).ToList();
		OnPaper(Slip("f4efda"), () => {
			SlipHead("TO THE REVIEW DESK", CardPrint, pending ? "At the desk" : breakouts.Count > 0 ? "Breakout" : null, pending ? RubberStamp.Blue : null);
			Line($"“{record.title}”", 18, PaperTheme.Elite);
			Line(record.artistName);
			if (pending) Line("Waiting to hear back.", 15, PaperTheme.SerifItalic);
			else if (outcome != TradeOutcome.Nothing) Line($"Running now: {PlayerDesk.TradeOutcomeLabel(outcome)}.", 15, PaperTheme.TypedBold);
			else if (sent) Line("Nothing running on it.", 15, PaperTheme.SerifItalic);
			if (breakouts.Count > 0) Line($"Breaking out in {string.Join(", ", breakouts)}.", 15, PaperTheme.TypedBold, Rust);
			if (!sent) {
				SlipDo(desk, $"SUBMIT IT ({PlayerDesk.TaskTime(PlayerDesk.TradePaperMinutes)})", () => (desk.SubmitToReviewDesk(id, out string m), m));
				Line($"One promo copy and ${PlayerDesk.TradeReviewPostage:F2} postage. Once to a record.", 14);
			}
			SlipRule();
			SlipHead("PAID SPACE", CardPrint, desk.ActiveTradeAdTier(id) is { } running ? $"{PlayerDesk.TradeAdTierName(running)} running" : null, RubberStamp.Blue);
			foreach (var tier in new[] { TradeAdTier.QuarterPage, TradeAdTier.HalfPage, TradeAdTier.FullPage }) {
				var size = tier;
				SlipDo(desk, $"{PlayerDesk.TradeAdTierName(size).ToUpperInvariant()} · ${PlayerDesk.TradeAdCost(size):N0}", () => (desk.BuyTradeAd(id, size, out string m), m));
			}
		}).SizeFlagsVertical = SizeFlags.Fill;
	}

	// ---- DEALS ---------------------------------------------------------------------------------------------------------

	private void PageDeals(PlayerDesk desk) {
		var label = desk.Label;
		bool houses = DistributionStages(desk).Houses;
		if (DistributionWait(desk, deals: true) is { } wait) Section("DEALS", wait);
		if (label.activeDeal != null || desk.PendingDistributionOffer != null) {
			Section("PRESSING & DISTRIBUTION");
			if (label.activeDeal != null) DrawDistributionContract(desk, label.activeDeal);
			else DrawDistributionOffer(desk, desk.PendingDistributionOffer);
		}
		if (!houses) return;
		var buyIns = desk.AtHome ? desk.BuyInEligible().ToList() : new();
		bool pitch = label.activeDeal == null && desk.PendingDistributionOffer == null;
		if (buyIns.Count == 0 && !pitch) return;
		Section(pitch && buyIns.Count > 0 ? "WAYS TO RAISE MONEY" : pitch ? "PRESSING & DISTRIBUTION" : "ARTIST BUY-IN");
		SideBySide(2, () => {
			if (label.cashReserves < 0f && buyIns.Count > 0) BuyInSlip(desk, buyIns);
			if (pitch) PitchSlip(desk);
			if (label.cashReserves >= 0f && buyIns.Count > 0) BuyInSlip(desk, buyIns);
		});
	}

	/// <summary>The agreement in force, and the distributor's new paper once it has come.</summary>
	private void DrawDistributionContract(PlayerDesk desk, DistributionDeal deal) {
		string house = CompetitorManager.Instance?.GetLabel(deal.distributorId)?.labelName ?? deal.distributorId;
		OnPaper(FoldedPaperStyle.Make(new Color("bccbd3"), new Color("4a6272"), 26, 18), () => {
			SlipHead("AGREEMENT IN FORCE", new Color("23364f"), "Signed", RubberStamp.Blue);
			Line(house, 24, PaperTheme.SerifBold);
			int left = Mathf.Max(0, deal.signedWeek + deal.termWeeks - (ChartManager.Instance?.GetCurrentChartWeek() ?? 0));
			TermLine("THEIR SHARE", $"{deal.marginSkim:P0}");
			TermLine("LEFT TO RUN", Plural.Of(left, "week"));
			if (deal.unrecoupedAdvance > 0.5f) TermLine("TO EARN BACK", $"${deal.unrecoupedAdvance:N0} of the advance");
			TermLine("MASTERS", deal.ownsMasters ? "Theirs when it ends" : "Yours", deal.ownsMasters ? Rust : null);
			if (!deal.ownsMasters) return;
			var pledged = desk.PledgedMasterIds.Select(id => $"“{desk.TitleForRecord(id)}”").ToList();
			Line($"{house} keeps the masters of every record it carried{(pledged.Count > 0 ? $": {string.Join(", ", pledged)} so far" : "")}. Until then you can't lease or sell them.");
		}, 6);
		if (desk.RenewalPaper != null) OnPaper(FoldedPaperStyle.Make(new Color("f3ebd3"), new Color("a08a5c"), 26, 18), () => DrawRenewalPaper(desk, house), 8);
	}

	private void DrawDistributionOffer(PlayerDesk desk, DistributionDeal offer) {
		string house = desk.PendingDistributionOfferDistributorName ?? offer.distributorId;
		OnPaper(FoldedPaperStyle.Make(new Color("f3ebd3"), new Color("4a6272"), 26, 20), () => {
			SlipHead("PRESSING AND DISTRIBUTION AGREEMENT", new Color("23364f"), "Your signature", RubberStamp.Blue);
			Line(house, 24, PaperTheme.SerifBold);
			SmallPrint($"They press and carry the record that earned this, and what {desk.Label.labelName} releases during the term.");
			TermLine("THEIR SHARE", $"{offer.marginSkim:P0}");
			TermLine("TERM", $"{offer.termWeeks} weeks");
			TermLine("ADVANCE", offer.advance > 0f ? $"${offer.advance:N0}" : "None");
			TermLine("MASTERS", offer.ownsMasters ? "Theirs when it ends: this record and everything you release under it" : "Stay yours", offer.ownsMasters ? Rust : null);
			SlipRule();
			DrawDistributionOfferEvidence(desk, offer);
			SlipRule();
			var row = FootButtons();
			Foot(row, Primary("SIGN"), () => (desk.AcceptDistributionOffer(out string m), m));
			Foot(row, Btn("WALK AWAY"), () => (desk.DeclineDistributionOffer(out string m), m));
			SmallPrint("Nobody else will talk until you've answered.");
		}, 6);
	}

	private void PitchSlip(PlayerDesk desk) {
		string notYet = null;
		bool ready = CompetitorManager.Instance?.PlayerDealReadiness(desk.Label, out notYet) ?? false;
		OnPaper(Slip("d5dfe4", "4a6272"), () => {
			SlipHead("PITCH TO A DISTRIBUTOR", new Color("23364f"));
			Line("A distributor presses and carries your records for a share. Some want the masters too.");
			if (!ready) Line((notYet ?? "Not ready for a distribution deal yet.").Replace(" -- ", ": "), 15, PaperTheme.SerifItalic, Rust);
			SlipDo(desk, $"PITCH FOR A DEAL ({PlayerDesk.TaskTime(PlayerDesk.DistributionDealMinutes)})", () => (desk.PursueDistributionDeal(out string m), m));
			var pitch = (Button)content.GetChild(content.GetChildCount() - 1);
			if (!ready) { pitch.Disabled = true; GreyWhy(pitch, "Nobody will sit down for it yet."); }
		}).SizeFlagsVertical = SizeFlags.Fill;
	}

	/// <summary>An act buys a run of its own pressed single outright: cash now, at a discount for the volume.</summary>
	private void BuyInSlip(PlayerDesk desk, List<(SimulatedArtist Artist, string RecordId, string Title, int OnHand)> eligible) {
		OnPaper(Slip("d9e2cb", "6b7f58"), () => {
			SlipHead("SALE TO THE ACT", CardPrint, "Cash", new Color("23603d"));
			Line($"An act takes {PlayerDesk.ArtistBuyInMin} to {PlayerDesk.ArtistBuyInMax} of its own single at ${PlayerDesk.ArtistBuyInPrice:F2} a copy, to sell on its own.");
			var single = Blank("Single", eligible.Select(e => $"{e.Artist.stageName}, “{e.Title}”, {e.OnHand:N0} on hand"));
			int Most() => Mathf.Min(PlayerDesk.ArtistBuyInMax, eligible[single.Selected].OnHand);
			var copies = Spin(PlayerDesk.ArtistBuyInMin, Most(), 5, Most());
			BlankLine("Copies", TypedBlank(copies, null, null));
			single.ItemSelected += _ => { copies.MaxValue = Most(); copies.Value = Mathf.Min(copies.Value, Most()); };
			SlipDo(desk, $"SELL THEM THE COPIES ({PlayerDesk.TaskTime(PlayerDesk.ArtistBuyInMinutes)})", () => {
				var (artist, id, _, _) = eligible[single.Selected];
				return (desk.ArtistBuyIn(artist, id, (int)copies.Value, out string m), m);
			});
		}).SizeFlagsVertical = SizeFlags.Fill;
	}
}
