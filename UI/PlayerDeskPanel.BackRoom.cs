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
		Heading("STOCK BOOK", "Reserved copies are spoken for but still in the office. Shelf counts stay with the shops until you call.");
		Body($"{desk.OfficeCopiesOnSite:N0} of {desk.OfficeStorageCapacity:N0} copies on the premises" +
			(desk.OfficeOverflowWeekly > 0 ? $" · overflow storage ${desk.OfficeOverflowWeekly:F0} a week" : ""));
		if (desk.StorageWarning() is { } warning) Body(warning);
		var rows = desk.OfficeStockBook().Select(r => LedgerTable.Entry(r.Title, $"{r.Free:N0}", $"{r.Promo:N0}", $"{r.Reserved:N0}",
			$"{r.InTransit:N0}", $"{r.AtPlant:N0}")).ToArray();
		if (rows.Length > 0)
			content.AddChild(new LedgerTable().Set("COPIES", new[] { "Title", "Free", "Promo", "Reserved", "In transit", "At plant" }, rows));
	}

	private void DrawPickTickets(PlayerDesk desk) {
		Heading("PICK TICKETS");
		if (desk.Office.PickTickets.Count == 0) {
			Body("Nothing waiting to be packed. Reserve copies on a shop's reorder, then hand the carton to the help.");
			return;
		}
		foreach (var ticket in desk.Office.PickTickets.OrderBy(t => t.Number).ToArray()) {
			int copies = desk.ReservedOfficeCopies(ticket.RecordId);
			var order = desk.OrdersAt(ticket.StopId, ticket.RecordId).FirstOrDefault();
			if (order != null) copies = order.ReservedCopies;
			string progress = ticket.Worker == null ? "Waiting for someone to pack it"
				: $"{ticket.Worker} · {Math.Max(0, ticket.Minutes - ticket.MinutesDone)}m left";
			Body($"Ticket {ticket.Number} · {copies:N0} of “{desk.TitleForRecord(ticket.RecordId)}” for {desk.ShipmentShopName(ticket.StopId)} · {progress}");
			int number = ticket.Number;
			OfficeButton(desk, $"PULL TICKET {number}", () => Act(() => {
				bool ok = desk.PullPickTicket(number, out string message);
				Say(message, ok);
				return ok;
			}));
		}
	}

	private void DrawSignatureBasket(PlayerDesk desk) {
		Heading("SIGNATURE BASKET");
		if (desk.Office.Standing == null) {
			Body($"With a standing order the help may release reorders: {PlayerDesk.StandingDailyCopies} copies an account a day, " +
				$"established cash accounts, carriage to ${PlayerDesk.StandingFreightLimit:F0}, no substitutions. Anything else waits here.");
			OfficeButton(desk, "SIGN THE STANDING ORDER", () => Act(() => {
				bool ok = desk.SignStandingOrder(out string message);
				Say(message, ok);
				return ok;
			}));
			return;
		}
		Body($"Standing order signed {LocalSceneRoomService.Date(desk.Office.Standing.SignedDay).ToHeadlineString()} · " +
			$"{desk.Office.Standing.DailyCopies} copies an account a day · carriage to ${desk.Office.Standing.FreightLimit:F0}");
		var waiting = desk.OfficeSignatureBasket().ToArray();
		if (waiting.Length == 0) Body("Nothing outside the rule.");
		foreach (var (order, difference) in waiting) {
			Body($"{desk.ShipmentShopName(order.StopId)} · {order.RequestedQty:N0} of “{desk.TitleForRecord(order.RecordId)}”\n{difference}");
			DrawShippingOrder(desk, order, desk.ShipmentShopName(order.StopId));
		}
		Do(desk, "REVOKE THE STANDING ORDER", () => {
			desk.RevokeStandingOrder();
			return desk.Office.Standing == null ? (true, "Revoked. Cartons go out on your signature again.") : (false, "The standing order is still in force.");
		});
	}

	private void DrawMoneyExceptions(PlayerDesk desk) {
		if (desk.Office.Claims.Count == 0 && desk.Office.ShortPayments.Count == 0) return;
		Heading("DISPUTES", "A short payment is already off your books. Getting any of it back takes a letter, and sometimes a collector's cut.");
		foreach (var claim in desk.Office.Claims.ToArray()) {
			Body($"Receipt {claim.Number} · {claim.Copies:N0} broken for {desk.ShipmentShopName(claim.StopId)} · ${claim.Charge:F2} carriage");
			int number = claim.Number;
			OfficeButton(desk, "FILE THE CARRIER CLAIM · 10m", () => Act(() => {
				bool ok = desk.FileTransitClaim(number, out string message);
				Say(message, ok);
				return ok;
			}));
			if (desk.SecretaryCanDoBooks) OfficeButton(desk, $"HAVE {desk.OfficeEmployee.Person.Name.ToUpperInvariant()} FILE IT", () => Act(() => {
				bool ok = desk.SecretaryFileClaim(number, out string message);
				Say(message, ok);
				return ok;
			}));
		}
		foreach (var item in desk.Office.ShortPayments.ToArray()) {
			string state = item.AnswerDay > 0 ? $"answer due {LocalSceneRoomService.Date(item.AnswerDay).ToHeadlineString()}"
				: item.Stage == CollectionStage.Reminded ? "reminder ignored" : "for your decision";
			Body($"{item.House} · invoice ${item.Face:F2} · ${item.Owed:F2} deducted · {state}" +
				(item.FlaggedBy != null ? $"\n{item.FlaggedBy}: this deduction was already taken once." : ""));
			string id = item.Id;
			if (desk.SecretaryCanDoBooks && desk.CanPursue(item, CollectionStage.Reminded))
				OfficeButton(desk, $"HAVE {desk.OfficeEmployee.Person.Name.ToUpperInvariant()} SEND A REMINDER", () => Act(() => {
					bool ok = desk.SecretaryRemind(id, out string message);
					Say(message, ok);
					return ok;
				}));
			var held = item;
			OfficeButton(desk, $"REVIEW {item.House.ToUpperInvariant()} · ${item.Owed:F2}", () => OpenShortPayment(desk, held));
		}
	}

	private void OpenShortPayment(PlayerDesk desk, OfficeShortPayment item) {
		string id = item.Id;
		var paper = PaperModal.Open(this, "SHORT REMITTANCE");
		paper.AddText($"{item.House} paid ${item.Face - item.Owed:F2} on a ${item.Face:F2} invoice.");
		paper.AddText("A reminder is polite and can be followed up. A firm demand collects more often, and ends the matter if refused. " +
			$"A collector keeps {desk.CollectorShare(item):P0} of what he recovers and may sour the house on you.");
		paper.AddText(desk.PostingNote());
		foreach (var (key, stage, title) in new[] { (Key.R, CollectionStage.Reminded, "FRIENDLY REMINDER · 10m"),
				(Key.F, CollectionStage.Demanded, "FIRM DEMAND · 10m"), (Key.C, CollectionStage.WithCollector, "GIVE TO A COLLECTOR · 10m") }) {
			if (!desk.CanPursue(item, stage)) continue;
			Answer(paper, key, title, () => (desk.PursueShortPayment(id, stage, out string m), m));
		}
		if (desk.ShortSuitBlock(item) == null) Answer(paper, Key.S, $"SUE THEM · ${PlayerDesk.SuitFilingFee:F0} (1h)", () => (desk.SueShortHouse(id, out string m), m));
		Answer(paper, Key.A, "ACCEPT THE DEDUCTION", () => (desk.AcceptShortPayment(id, out string m), m), PaperModal.ButtonKind.Danger);
		paper.AddKey(Key.L, "LEAVE FOR LATER", null);
	}

	private void DrawBackRoomHelp(PlayerDesk desk) {
		Heading("BACK ROOM HELP");
		foreach (var role in new[] { OfficeRole.ShippingClerk, OfficeRole.Distribution }) DrawCrewSlot(desk, role);
		if (desk.OfficeCrew(OfficeRole.Distribution) != null) DrawAccountTerms(desk);
		if (desk.Office.Packer is { } packer)
			Body($"{packer.Name} · Saturday packing · {LocalSceneRoomService.Date(packer.Day).ToHeadlineString()} · Paid ${packer.Pay:F2}");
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
		Heading("TERMS OF ACCOUNT", "For what ships from now on. The new paper needs your signature.");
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
		foreach (var paper in desk.Office.Papers)
			Body($"{LocalSceneRoomService.Date(paper.Day).ToShortString()} · {paper.Title}\n{paper.Text}");
	}
}
