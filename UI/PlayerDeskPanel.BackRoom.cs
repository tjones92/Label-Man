using System;
using System.Linq;
using Godot;

/// <summary>STAFF · BACK ROOM: what's in the office, what's being packed, what's waiting on a signature, and the papers
/// that account for every carton and short check.</summary>
public partial class PlayerDeskPanel {
	private void DrawOfficeBackRoom(PlayerDesk desk) {
		DrawStockBook(desk);
		DrawPickTickets(desk);
		DrawSignatureBasket(desk);
		DrawOfficeShipments(desk);
		DrawMoneyExceptions(desk);
		DrawBackRoomHelp(desk);
		DrawOfficePapers(desk);
	}

	private void DrawStockBook(PlayerDesk desk) {
		Section("STOCK BOOK", "Reserved copies are spoken for but still in the office. Shelf counts stay with the shops until you call.");
		var rows = desk.OfficeStockBook().Select(r => LedgerTable.Entry(r.Title, $"{r.Free:N0}", $"{r.Promo:N0}", $"{r.Reserved:N0}",
			$"{r.InTransit:N0}", $"{r.AtPlant:N0}")).ToList();
		if (rows.Count == 0) rows.Add(LedgerTable.Entry("Nothing pressed yet", "—", "—", "—", "—", "—"));
		content.AddChild(new LedgerTable().Stationery(accounts: true).Set($"{desk.OfficeCopiesOnSite:N0} of {desk.OfficeStorageCapacity:N0} copies on the premises",
			new[] { "Title", "Free", "Promo", "Reserved", "In transit", "At plant" }, rows));
		if (desk.OfficeOverflowWeekly > 0) Line($"Overflow storage ${desk.OfficeOverflowWeekly:F0} a week.");
		if (desk.StorageWarning() is { } warning) Line(warning, 16, null, Rust);
	}

	private void DrawPickTickets(PlayerDesk desk) {
		Section("PICK TICKETS");
		if (desk.Office.PickTickets.Count == 0) {
			Line("Nothing waiting to be packed. Reserve copies on a shop's reorder, then hand the carton to the help.");
			return;
		}
		SideBySide(2, () => {
			foreach (var ticket in desk.Office.PickTickets.OrderBy(t => t.Number).ToArray()) {
				int copies = desk.ReservedOfficeCopies(ticket.RecordId), number = ticket.Number;
				var order = desk.OrdersAt(ticket.StopId, ticket.RecordId).FirstOrDefault();
				if (order != null) copies = order.ReservedCopies;
				OnPaper(ShippingTagStyle.Make(), () => {
					SlipHead($"TICKET {number}", new Color("6b3a1c"));
					Line(desk.ShipmentShopName(ticket.StopId), 18, PaperTheme.Elite);
					Line($"{copies:N0} of “{desk.TitleForRecord(ticket.RecordId)}”");
					Line(ticket.Worker == null ? "Waiting for someone to pack it." : $"{ticket.Worker}, {Math.Max(0, ticket.Minutes - ticket.MinutesDone)}m left.", 15, PaperTheme.SerifItalic);
					SlipDo(desk, $"PULL TICKET {number}", () => (desk.PullPickTicket(number, out string m), m));
				}).SizeFlagsVertical = SizeFlags.Fill;
			}
		});
	}

	private void DrawSignatureBasket(PlayerDesk desk) {
		var standing = desk.Office.Standing;
		var waiting = standing == null ? Array.Empty<(PlayerDesk.InboundCall, string)>() : desk.OfficeSignatureBasket().ToArray();
		Section("SIGNATURE BASKET");
		foreach (var (order, difference) in waiting) {
			OnPaper(Slip("f4efda"), () => {
				SlipHead("SHOP REORDER", CardPrint, "Your signature", RubberStamp.Blue);
				Line(desk.ShipmentShopName(order.StopId), 18, PaperTheme.Elite);
				Line($"{order.RequestedQty:N0} of “{desk.TitleForRecord(order.RecordId)}”");
				Line(difference, 15, null, Rust);
				DrawShippingOrder(desk, order, desk.ShipmentShopName(order.StopId));
			});
		}
		WithForm(HouseForm(desk.Label, "Standing order", WorkOrder.Serial("standing:" + desk.Label.labelId), standing == null ? null : "IN FORCE", new Color("23603d")), () => {
			if (standing == null) {
				Line($"With this signed the help may release reorders: {PlayerDesk.StandingDailyCopies} copies an account a day, " +
					$"established cash accounts, carriage to ${PlayerDesk.StandingFreightLimit:F0}, no substitutions. Anything else waits here.", 16);
				Do(desk, "SIGN THE STANDING ORDER", () => (desk.SignStandingOrder(out string m), m));
				return;
			}
			Line($"{standing.DailyCopies} copies an account a day, carriage to ${standing.FreightLimit:F0}. Signed {LocalSceneRoomService.Date(standing.SignedDay).ToHeadlineString()}.", 16);
			if (waiting.Length == 0) Line("Nothing outside the rule.", 16);
			Do(desk, "REVOKE THE STANDING ORDER", () => {
				desk.RevokeStandingOrder();
				return desk.Office.Standing == null ? (true, "Revoked. Cartons go out on your signature again.") : (false, "The standing order is still in force.");
			});
		});
	}

	private void DrawMoneyExceptions(PlayerDesk desk) {
		if (desk.Office.Claims.Count == 0 && desk.Office.ShortPayments.Count == 0) return;
		Section("DISPUTES", "A short payment is already off your books. Getting any of it back takes a letter, and sometimes a collector's cut.");
		SideBySide(2, () => {
			foreach (var claim in desk.Office.Claims.ToArray()) {
				int number = claim.Number;
				OnPaper(Slip("ead39a", "8a6a34"), () => {
					SlipHead($"CARRIER RECEIPT {number}", new Color("6b3a1c"), "Broken");
					Line(desk.ShipmentShopName(claim.StopId), 18, PaperTheme.Elite);
					Line($"{claim.Copies:N0} broken, ${claim.Charge:F2} carriage.");
					SlipDo(desk, "FILE THE CARRIER CLAIM · 10m", () => (desk.FileTransitClaim(number, out string m), m));
					if (desk.SecretaryCanDoBooks) SlipDo(desk, $"HAVE {desk.OfficeEmployee.Person.Name.ToUpperInvariant()} FILE IT", () => (desk.SecretaryFileClaim(number, out string m), m));
				}).SizeFlagsVertical = SizeFlags.Fill;
			}
			foreach (var item in desk.Office.ShortPayments.ToArray()) {
				var held = item;
				string id = item.Id;
				string state = item.AnswerDay > 0 ? $"Answer due {LocalSceneRoomService.Date(item.AnswerDay).ToHeadlineString()}."
					: item.Stage == CollectionStage.Reminded ? "Reminder ignored." : "For your decision.";
				OnPaper(Slip("d9e2cb", "6b7f58"), () => {
					SlipHead("REMITTANCE", CardPrint, "Short");
					Line(item.House, 18, PaperTheme.Elite);
					Line($"${item.Owed:F2} taken off a ${item.Face:F2} invoice. {state}");
					if (item.FlaggedBy != null) Line($"{item.FlaggedBy}: this deduction was already taken once.", 15, PaperTheme.SerifItalic, Rust);
					if (desk.SecretaryCanDoBooks && desk.CanPursue(item, CollectionStage.Reminded))
						SlipDo(desk, $"HAVE {desk.OfficeEmployee.Person.Name.ToUpperInvariant()} SEND A REMINDER", () => (desk.SecretaryRemind(id, out string m), m));
					SlipButton(desk, $"REVIEW {item.House.ToUpperInvariant()} · ${item.Owed:F2}", () => OpenShortPayment(desk, held));
				}).SizeFlagsVertical = SizeFlags.Fill;
			}
		});
	}

	private void OpenShortPayment(PlayerDesk desk, OfficeShortPayment item) {
		string id = item.Id;
		var paper = PaperModal.Open(this, "SHORT REMITTANCE");
		paper.AddText($"{item.House} paid ${item.Face - item.Owed:F2} on a ${item.Face:F2} invoice — {PlayerDesk.ShortPaymentKindText(item.Kind)}.");
		paper.AddText("A reminder is polite and can be followed up. A firm demand collects more often, and ends the matter if refused. " +
			$"A collector keeps {desk.CollectorShare(item):P0} of what he recovers and may sour the house on you.");
		paper.AddText(desk.PostingNote());
		foreach (var (key, stage, title) in new[] { (Key.R, CollectionStage.Reminded, "FRIENDLY REMINDER · 10m"),
				(Key.F, CollectionStage.Demanded, "FIRM DEMAND · 10m"), (Key.C, CollectionStage.WithCollector, "GIVE TO A COLLECTOR · 10m") }) {
			if (!desk.CanPursue(item, stage)) continue;
			Answer(paper, key, title, () => (desk.PursueShortPayment(id, stage, out string m), m));
		}
		bool foreignHouse = desk.IsOutOfStateHouse(item.DistributorId);
		if (foreignHouse)
			paper.AddText($"Out-of-state distributor: home-court suits are dismissed for lack of personal jurisdiction. Suing requires local counsel in their state (${PlayerDesk.SuitFilingFee:F0} filing + ${PlayerDesk.LocalCounselRetainer:F0} retainer).");
		if (desk.ShortSuitBlock(item) == null)
			Answer(paper, Key.S, foreignHouse ? $"SUE IN THEIR STATE · ${desk.ShortSuitCost(item):F0} (1h)" : $"SUE THEM · ${desk.ShortSuitCost(item):F0} (1h)", () => (desk.SueShortHouse(id, out string m), m));
		else if (foreignHouse)
			paper.AddText(desk.ShortSuitBlock(item));
		Answer(paper, Key.A, "ACCEPT THE DEDUCTION", () => (desk.AcceptShortPayment(id, out string m), m), PaperModal.ButtonKind.Danger);
		paper.AddKey(Key.L, "LEAVE FOR LATER", null);
	}

	private void DrawBackRoomHelp(PlayerDesk desk) {
		Section("BACK ROOM HELP");
		CrewSlots(desk, "For the back room", OfficeRole.ShippingClerk, OfficeRole.Distribution);
		if (desk.OfficeCrew(OfficeRole.Distribution) != null) DrawAccountTerms(desk);
		if (desk.Office.Packer is { } packer)
			OnPaper(Slip("f4efda"), () => {
				SlipHead("SATURDAY PACKING", CardPrint, "Paid", new Color("23603d"));
				Line(packer.Name, 18, PaperTheme.Elite);
				Line($"{LocalSceneRoomService.Date(packer.Day).ToHeadlineString()}, ${packer.Pay:F2}");
			});
		else {
			var quote = desk.OfficePackerQuote();
			OfficeButton(desk, $"BOOK A SATURDAY PACKER · ${quote.Pay:F2}", () => Act(() => {
				bool ok = desk.BookSaturdayPacker(out string message);
				Say(message, ok);
				return ok;
			}));
		}
	}

	/// <summary>Future terms: the distribution man writes them up and the owner signs.</summary>
	private void DrawAccountTerms(PlayerDesk desk) {
		var accounts = desk.TermsAccounts().ToList();
		if (accounts.Count == 0) return;
		Section("TERMS OF ACCOUNT", "For what ships from now on. The new paper needs your signature.");
		foreach (var (id, name) in accounts) {
			if (desk.TermsBlock(id) is { } block) Body($"{name} · {block}");
			else Do(desk, id.StartsWith("onestop_", StringComparison.Ordinal) ? $"PUT {name.ToUpperInvariant()} ON CASH" : $"ASK {name.ToUpperInvariant()} FOR SHORTER TERMS",
				() => (desk.DraftTerms(id, name, out string m), m));
		}
	}

	private void DrawCrewSlot(PlayerDesk desk, OfficeRole role) {
		string title = PlayerDesk.CrewTitle(role);
		var skillNames = PlayerDesk.CrewSkillNames(role);
		string Skills(OfficeCrewMember m) => m.Skills.Count == 0 ? "" : Remark(m.Skills.Select((s, i) => (skillNames[i].ToLowerInvariant(), s)).ToArray(),
			score => score >= 75 ? "strong" : score >= 55 ? "sound" : "green");
		if (desk.OfficeCrew(role) is { } member) {
			string status = member.Paused ? "PAYROLL ON HOLD" : desk.SceneDay < member.StartDay
				? "Starts " + LocalSceneRoomService.Date(member.StartDay).ToHeadlineString()
				: $"Next payday {LocalSceneRoomService.Date(member.PaidThrough).ToHeadlineString()}";
			var info = PersonnelCard(content, Portraits.Crew(member.Name), member.Name, $"{title.ToUpperInvariant()}, ${member.Guarantee:F2} A WEEK",
				$"{status}\n{Skills(member)}{CrewTerms(member)}");
			var actions = CardRow(info);
			if (member.Paused)
				OfficeButton(desk, $"PAY ${member.Arrears:F2} AND RESUME", () => Act(() => {
					bool ok = desk.SettleCrewArrears(role, out string message);
					Say(message, ok);
					return ok;
				}), into: actions);
			OfficeButton(desk, $"RELEASE {member.Name.ToUpperInvariant()}", () => {
				var paper = PaperModal.Open(this, "END EMPLOYMENT");
				paper.AddText("Earned wages are due on release. Unfinished tickets stay in the basket.");
				paper.AddButton("CONFIRM RELEASE", () => ActSay(() => (desk.DismissCrewMember(role, out string m), m)), PaperModal.ButtonKind.Danger);
				paper.AddButton("KEEP EMPLOYEE", null);
			}, into: actions);
			DrawPromotionOffers(desk, role);
			return;
		}
		var search = desk.OfficeCrewRecruitment;
		if (search?.Role == role) {
			if (desk.SceneDay < search.ReadyDay) {
				Body($"{title} · applications due {LocalSceneRoomService.Date(search.ReadyDay).ToHeadlineString()}.");
				return;
			}
			foreach (var person in search.Applicants) {
				var info = PersonnelCard(content, Portraits.Crew(person.Name), person.Name, $"APPLICATION: {title.ToUpperInvariant()}",
					$"${person.Guarantee:F2} a week. {person.LastJob}.\n{Skills(person)}{CrewTerms(person)}", clipped: true);
				string name = person.Name;
				OfficeButton(desk, $"HIRE {name.ToUpperInvariant()}", () => Act(() => {
					bool ok = desk.SignCrewMember(name, out string message);
					Say(message, ok);
					return ok;
				}), into: CardRow(info));
			}
			return;
		}
		// A post that can't be filled is left out; the roster says why once.
		if (search == null && desk.CrewHireBlock(role) == null) AdvertiseButton(desk, role);
	}

	/// <summary>Whoever holds these posts, then one help-wanted card for the ones that could be filled today.</summary>
	private void CrewSlots(PlayerDesk desk, string post, params OfficeRole[] roles) {
		bool Open(OfficeRole role) => desk.OfficeCrew(role) == null && desk.OfficeCrewRecruitment == null && desk.CrewHireBlock(role) == null;
		foreach (var role in roles.Where(r => !Open(r))) DrawCrewSlot(desk, role);
		var open = roles.Where(Open).ToList();
		if (open.Count == 0) return;
		HelpWanted(post, () => {
			var row = new HFlowContainer();
			row.AddThemeConstantOverride("h_separation", 10);
			content.AddChild(row);
			foreach (var role in open) AdvertiseButton(desk, role, row);
		});
	}

	/// <summary>Whether DrawCrewSlot has anything to put on the page for this role.</summary>
	private static bool ShowsCrew(PlayerDesk desk, OfficeRole role) => desk.OfficeCrew(role) != null || desk.OfficeCrewRecruitment?.Role == role ||
		desk.OfficeCrewRecruitment == null && desk.CrewHireBlock(role) == null;

	private void AdvertiseButton(PlayerDesk desk, OfficeRole role, Container into = null) {
		string title = PlayerDesk.CrewTitle(role);
		OfficeButton(desk, $"ADVERTISE FOR {("AEIOU".IndexOf(char.ToUpperInvariant(title[0])) >= 0 ? "AN" : "A")} {title.ToUpperInvariant()} · ${PlayerDesk.CrewSearchFee:F0}", () => Act(() => {
			bool ok = desk.StartCrewSearch(role, out string message);
			Say(message, ok);
			return ok;
		}), into: into);
	}

	/// <summary>Posts that could be filled from here today, on one card. One search runs at a time.</summary>
	private void DrawCrewOpenings(PlayerDesk desk) {
		if (desk.OfficeCrewRecruitment is { } search) {
			if (desk.OfficeCrew(search.Role) == null) DrawCrewSlot(desk, search.Role);
			return;
		}
		var open = Enum.GetValues<OfficeRole>().Where(r => desk.OfficeCrew(r) == null && desk.CrewHireBlock(r) == null).ToList();
		if (open.Count == 0) return;
		HelpWanted("Elsewhere in the office", () => {
			var row = new HFlowContainer();
			content.AddChild(row);
			foreach (var role in open) AdvertiseButton(desk, role, row);
		});
	}

	/// <summary>The trait, and whatever the job pays beyond the wage.</summary>
	private static string CrewTerms(OfficeCrewMember person) =>
		(person.Trait != null ? "\n" + person.Trait : "") +
		(person.Points > 0 ? $"\n{person.Points:F0}% of what the label takes in on the sides of dates they run" : "") +
		(person.Commission > 0 ? $"\n{person.Commission:F0}% of the arrears they collect" : "");

	/// <param name="ready">True for only the desks on offer today, false for only the progress toward the rest.</param>
	private void DrawPromotionOffers(PlayerDesk desk, OfficeRole? from, bool? ready = null) {
		foreach (var to in PlayerDesk.PromotionsFrom(from)) {
			if (desk.AssignmentsToward(from, to) == 0) continue;
			string title = PlayerDesk.CrewTitle(to);
			string block = desk.PromotionBlock(from, to);
			if (ready == (block != null)) continue;
			if (block != null) {
				Body($"Toward the {title.ToLowerInvariant()}'s desk: {block}");
				continue;
			}
			float wage = desk.PromotionWage(from, to);
			OfficeButton(desk, $"OFFER THE {title.ToUpperInvariant()}'S DESK · ${wage:F2} A WEEK", () => {
				var paper = PaperModal.Open(this, "APPOINTMENT");
				paper.AddText($"{title}, ${wage:F2} a week from the next working day. The old desk is left vacant and wages earned there are paid now.");
				paper.AddButton("SIGN THE APPOINTMENT", () => Act(() => {
					bool ok = desk.Promote(from, to, out string message);
					Say(message, ok);
					return ok;
				}), PaperModal.ButtonKind.Primary);
				paper.AddButton("NOT YET", null);
			});
		}
	}

	private void DrawOfficePapers(PlayerDesk desk) {
		if (desk.Office.Papers.Count == 0) return;
		if (!ExpandFile("officepapers", "FILED CARBONS", Plural.Of(desk.Office.Papers.Count, "paper"))) return;
		SideBySide(2, () => {
			int copy = 0;
			foreach (var paper in desk.Office.Papers)
				OnPaper(Slip(copy++ % 2 == 0 ? "f3e3a0" : "eec9bd", "a08a5c"), () => {
					SlipHead(LocalSceneRoomService.Date(paper.Day).ToHeadlineString().ToUpperInvariant(), Heard);
					Line(paper.Title, 16, PaperTheme.TypedBold, new Color("33405e"));
					Line(paper.Text, 14, null, new Color("33405e"));   // the blue of the carbon, not the ribbon
				}).SizeFlagsVertical = SizeFlags.Fill;
		});
	}
}
