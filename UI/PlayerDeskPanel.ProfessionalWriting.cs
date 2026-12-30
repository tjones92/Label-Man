using System;
using System.Linq;
using Godot;

// The two professional sources in the MANAGE window: writers who will write to order, and finished demos to license.
public partial class PlayerDeskPanel {
	private static WritingOrder WritingOrderFor(SimulatedArtist artist) =>
		ProfessionalWritingMarket.State?.Orders.FirstOrDefault(o => o.ArtistId == artist.artistId && o.Status == WritingOrderStatus.Pending);

	/// <summary>What is already on its way to this act, or null.</summary>
	private static string CommissionStatus(PlayerDesk desk, SimulatedArtist artist) {
		if (WritingOrderFor(artist) is { } order)
			return $"{ProfessionalWritingMarket.SupplierName(order.WriterId)} {(IsTeam(order.WriterId) ? "are" : "is")} writing for them. Due {order.DueDate.ToHeadlineString()}.";
		return desk.RehearsalsFor(artist.artistId).FirstOrDefault(r => r.IsCommission) is { } coming
			? $"“{coming.Title}” is on its way. Ready {coming.ReadyDate.ToHeadlineString()}." : null;
	}

	private static bool IsTeam(string writerId) => ProfessionalWritingMarket.SupplierName(writerId).Contains(" & ", StringComparison.Ordinal);
	private static string WeekSpan(int from, int to) => from == to ? Plural.Of(from, "week") : $"{from} to {to} weeks";
	private static string DemoFee(float fee, bool from = false) => fee < .5f ? "No fee" : (from ? "From " : "") + $"${fee:N0}";
	private static string RenownWord(float reputation) => reputation >= .75f ? "a name in the trade" : reputation >= .55f ? "well regarded"
		: reputation >= .35f ? "gets steady work" : "little known";

	/// <summary>The writers on one ruled list: name, standing, time and price in columns. Picking one opens the slip with the
	/// commission first and the retainers under it, so no price is a button until a writer has been chosen.</summary>
	private void WriterList(PlayerDesk desk, SimulatedArtist artist, WritingOffer[] offers) {
		Heading("WHO WRITES IT?", "Quotes follow a writer's reputation and how much work they have. The fee pays for the work: " +
			"the song may still disappoint. Publishing stays with the writer's side.");
		var list = new VBoxContainer { Name = "WriterList" };
		list.AddThemeConstantOverride("separation", 0);
		content.AddChild(list);
		foreach (var offer in offers) {
			bool open = openWriterId == offer.WriterId;
			var contract = ProfessionalWritingMarket.ContractFor(offer.WriterId, desk.Label.labelId);
			var row = new HBoxContainer();
			row.AddThemeConstantOverride("separation", 18);
			row.AddChild(FileText(open ? "▾" : "▸", PaperTheme.Sans, 16, Rust));

			var names = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
			names.AddThemeConstantOverride("separation", 0);
			row.AddChild(names);
			PersonnelLine(names, offer.Name, PaperTheme.Elite, 20, Ink);
			string past = offer.PreviousAssignments == 0 ? $"{(IsTeam(offer.WriterId) ? "Haven't" : "Hasn't")} worked with this act"
				: $"{Plural.Of(offer.PreviousAssignments, "job")} for this act, {offer.PreviousHits:N0} in the Top 40";
			PersonnelLine(names, contract == null ? past : $"{past}   •   {RetainerWord(contract.Kind)}, {Plural.Of(contract.EndWeek - ProfessionalWritingMarket.Week, "week")} left",
				PaperTheme.SerifItalic, 15, contract == null ? Heard : PaperTheme.Oxblood);

			var renown = new VBoxContainer { CustomMinimumSize = new Vector2(170, 0), SizeFlagsVertical = SizeFlags.ShrinkCenter };
			renown.AddThemeConstantOverride("separation", 2);
			row.AddChild(renown);
			renown.AddChild(new ReadBar().Set(offer.Reputation));
			PersonnelLine(renown, RenownWord(offer.Reputation), PaperTheme.Sans, 14, ReadBar.ColorFor(offer.Reputation).Darkened(.2f));

			var time = FileText(offer.Available ? Plural.Of(offer.DeliveryWeeks, "week") : "Not free", PaperTheme.Typed, 17, offer.Available ? Ink : PaperTheme.Oxblood);
			time.CustomMinimumSize = new Vector2(96, 0);
			row.AddChild(time);
			var fee = FileText($"${offer.CommissionFee:N0}", PaperTheme.TypedBold, 22, offer.Available ? Ink : PaperTheme.Fade);
			fee.CustomMinimumSize = new Vector2(84, 0);
			fee.HorizontalAlignment = HorizontalAlignment.Right;
			row.AddChild(fee);

			string id = offer.WriterId;
			list.AddChild(ClickRow(row, open, () => { openWriterId = open ? null : id; RefreshKeepingScroll(); }));
			if (open) list.AddChild(WriterSlip(desk, artist, offer, contract));
		}
	}

	private static string RetainerWord(WritingContractKind kind) => kind == WritingContractKind.Exclusive ? "Exclusive to you" : "You have first refusal";

	private Control WriterSlip(PlayerDesk desk, SimulatedArtist artist, WritingOffer offer, WritingContract contract) {
		var slip = Slip();
		var column = new VBoxContainer();
		column.AddThemeConstantOverride("separation", 10);
		slip.AddChild(column);

		var order = new HBoxContainer();
		order.AddThemeConstantOverride("separation", 16);
		column.AddChild(order);
		bool pending = desk.IsCommissioning(artist.artistId), broke = desk.Label.cashReserves < offer.CommissionFee;
		var commission = Primary($"COMMISSION A SONG, ${offer.CommissionFee:N0}");
		commission.CustomMinimumSize = new Vector2(280, 40);
		commission.Disabled = !offer.Available || pending || broke;
		commission.Pressed += () => TakeSong(() => (desk.CommissionProfessionalSong(artist, offer.WriterId, out string message), message));
		order.AddChild(commission);
		// Said on the slip, not only in a tooltip: it is the reason the main button is grey.
		string terms = pending ? CommissionStatus(desk, artist) ?? "A song is already being written for them."
			: !offer.Available ? "Not taking work right now."
			: broke ? "The fee is more than you have in the bank." : $"Delivered in {Plural.Of(offer.DeliveryWeeks, "week")}. The song may still disappoint.";
		PersonnelLine(order, terms, PaperTheme.SerifItalic, 16, Heard).SizeFlagsVertical = SizeFlags.ShrinkCenter;
		if (contract != null) return slip;

		InkRule(column);
		PersonnelLine(column, $"OR KEEP THEM ON RETAINER FOR {ProfessionalWritingMarket.ContractWeeks} WEEKS", PaperTheme.SansBold, 13, PaperTheme.Oxblood);
		var grid = new GridContainer { Columns = 3 };
		grid.AddThemeConstantOverride("h_separation", 18);
		grid.AddThemeConstantOverride("v_separation", 8);
		column.AddChild(grid);
		void Retainer(string verb, WritingContractKind kind, float price, string what, bool counter = false, string tip = null) {
			var button = Btn(verb);
			button.SizeFlagsHorizontal = SizeFlags.Fill;
			button.CustomMinimumSize = new Vector2(190, 34);
			string block = ProfessionalWritingMarket.ContractBlock(desk.Label, offer.WriterId, kind) ??
				(!counter && desk.Label.cashReserves < price ? "The first payment is more than you have in the bank." : null);
			button.TooltipText = tip ?? "";
			button.Disabled = block != null;
			GreyWhy(button, block);
			button.Pressed += () => Act(() => { bool ok = desk.ContractProfessionalWriters(offer.WriterId, kind, out string message, counter); Say(message, ok); return ok; });
			grid.AddChild(button);
			var figure = FileText(counter ? "" : $"${price:N0} / {ProfessionalWritingMarket.BillingWeeks} wks", PaperTheme.TypedBold, 16, Ink);
			figure.CustomMinimumSize = new Vector2(130, 0);
			grid.AddChild(figure);
			PersonnelLine(grid, block == null ? what : $"{what} {block}", PaperTheme.Sans, 15, block == null ? Ink : Heard).SizeFlagsVertical = SizeFlags.ShrinkCenter;
		}
		Retainer("FIRST REFUSAL", WritingContractKind.Preferred, offer.PreferredRetainer, "You hear their new demos two weeks before anyone else, and commissions cost less.");
		if (desk.StaffWriterArgument is { } argument)
			Retainer("ASK FOR LESS", WritingContractKind.Preferred, offer.PreferredRetainer, "First refusal, but argue the price down first. If they won't move, you sign at the quote.", counter: true, tip: argument);
		Retainer("EXCLUSIVE", WritingContractKind.Exclusive, offer.ExclusiveRetainer, "They write new songs for nobody else, and commissions cost a fraction of the quote.");
		return slip;
	}

	private static SongComposition[] DemosFor(PlayerDesk desk, SimulatedArtist artist) =>
		ProfessionalWritingMarket.Visible(CompositionCatalogService.GetProfessionalForGenre(artist.primaryGenre), desk.Label, artist)
			.Where(s => !desk.RepertoireFor(artist.artistId).Any(r => r.SongId == s.songId) && !desk.RehearsalsFor(artist.artistId).Any(r => r.SongId == s.songId))
			.OrderByDescending(s => ProfessionalWritingMarket.DemoRead(s, desk.Label)).Take(4).ToArray();

	/// <summary>The finished demos on offer, one ruled line each, with the verb in the same place on every line.</summary>
	private void DemoList(PlayerDesk desk, SimulatedArtist artist, SongComposition[] demos) {
		Heading("DEMOS ON OFFER", $"The first recording is reserved for you for {ProfessionalWritingMarket.LicenseHoldWeeks} weeks. " +
			"It takes the act two days to prepare. Publishing stays with its current owner.");
		if (demos.Length == 0) { Body("No available demos in this genre."); return; }
		var list = new VBoxContainer { Name = "DemoList" };
		list.AddThemeConstantOverride("separation", 0);
		content.AddChild(list);
		foreach (var song in demos) {
			var ruled = new PanelContainer();
			ruled.AddThemeStyleboxOverride("panel", new StyleBoxFlat { BgColor = Colors.Transparent, BorderColor = new Color("c9b48a"), BorderWidthBottom = 1,
				ContentMarginLeft = 12, ContentMarginRight = 10, ContentMarginTop = 6, ContentMarginBottom = 6 });
			list.AddChild(ruled);
			var row = new HBoxContainer();
			row.AddThemeConstantOverride("separation", 18);
			ruled.AddChild(row);
			var names = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
			names.AddThemeConstantOverride("separation", 0);
			row.AddChild(names);
			PersonnelLine(names, song.title, PaperTheme.Elite, 20, Ink);
			PersonnelLine(names, CompositionCatalogService.Billed("By " + ProfessionalWritingMarket.SupplierName(ProfessionalWritingMarket.SupplierFor(song))), PaperTheme.SerifItalic, 15, Heard);
			bool promising = ProfessionalWritingMarket.DemoRead(song, desk.Label) >= .7f;
			var read = FileText(promising ? "Sounds promising" : "Hard to call", PaperTheme.SansSemiBold, 15, promising ? GreasePencil.GreenPencil : Heard);
			read.CustomMinimumSize = new Vector2(150, 0);
			row.AddChild(read);
			var fee = FileText(DemoFee(ProfessionalWritingMarket.LicenseFee(song, desk.Label, artist)), PaperTheme.TypedBold, 17, Ink);
			fee.CustomMinimumSize = new Vector2(84, 0);
			fee.HorizontalAlignment = HorizontalAlignment.Right;
			row.AddChild(fee);
			var license = Btn("LICENSE");
			license.CustomMinimumSize = new Vector2(110, 34);
			license.SizeFlagsVertical = SizeFlags.ShrinkCenter;
			license.Pressed += () => TakeSong(() => (desk.LicenseProfessionalSong(artist, song.songId, out string message), message));
			row.AddChild(license);
		}
	}
}
