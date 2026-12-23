using System;
using System.Collections.Generic;
using System.Linq;

public enum DeskTray { In, ForSignature, Out }
public enum DeskPaperKind { Slip, Statement, Proof, ShipOrder, SongPacket, Renewal, ShortPayment, Claim, PickTicket, Shipment, Collection, Mailing, AuthorityCard, Introduction, Terms, Matter }

/// <summary>One paper in a wire basket. <paramref name="Key"/> finds the record it stands for; <paramref name="Due"/> is the
/// scene day times 1440 plus the minute, or null. A routine paper can be signed in a batch.</summary>
public sealed record DeskPaper(DeskTray Tray, DeskPaperKind Kind, string Key, string Title, string Detail, int? Due = null, bool Routine = false);

/// <summary>The wire baskets and the stamp (PlayerStaffingAndOfficeOperationsDirective.md §2, §5). The baskets hold nothing
/// of their own: each paper is read off the record that already tracks it. Player-side only, no RNG draws.</summary>
public partial class PlayerDesk {
	public const int BatchSignMinutes = 2, BatchSize = 10, ExceptionSignMinutes = 5, LastCollectionMinute = 17 * 60;

	// ---- the post ---------------------------------------------------------------------------------------------------

	/// <summary>A first-class letter: four cents until January 7, 1963, five after.</summary>
	public static float StampPrice(GameDate date) => date >= new GameDate(1963, 1, 7) ? .05f : .04f;
	public float StampToday => StampPrice(LocalSceneRoomService.Date(SceneDay));

	/// <summary>The day a letter written now leaves town: today if it makes the last collection, else the next business day.</summary>
	public int PostingDay => OfficeWorkingDay(SceneDay, OfficeShift.FullWeek) && NowMinute < LastCollectionMinute
		? SceneDay : OfficeBusinessDay(SceneDay, 1);

	public string PostingNote() {
		int day = PostingDay;
		string when = day == SceneDay ? $"today's {ClockText(LastCollectionMinute)} collection" : $"the collection on {LocalSceneRoomService.Date(day).ToHeadlineString()}";
		return $"{StampToday * 100f:F0}¢ stamp, goes out in {when}. Next business day in town, two to four out of town.";
	}

	// ---- the baskets ------------------------------------------------------------------------------------------------

	public static string OrderKey(InboundCall order) => $"{order.StopId}|{order.RecordId}";
	private InboundCall OrderByKey(string key) => inboundCalls.FirstOrDefault(o => IsShippingOrder(o) && OrderKey(o) == key);
	public InboundCall OrderForKey(string key) => OrderByKey(key);

	/// <summary>Within the limits a standing order would carry: an established account, the whole order on hand, carriage and
	/// the day's copies under the cap. Only these sign two minutes a batch; anything else is a changed commitment.</summary>
	public bool IsRoutineOrder(InboundCall order) {
		if (!OfficeHasPackingHelp || order == null || order.DispatchedCopies > 0 || order.ReservedCopies > 0 || PickTicketFor(order) != null) return false;
		var shop = GetStop(order.StopId);
		if (shop == null || shop.LastVisitWeek <= 0 || LotBlocksCarton(shop, order.RecordId)) return false;
		int today = Office.Released.Where(r => r.StopId == order.StopId && r.Day == SceneDay).Sum(r => r.Copies);
		return today + order.RequestedQty <= StandingDailyCopies &&
			OfficeFreightQuote(order.StopId, order.RequestedQty).Charge <= StandingFreightLimit &&
			(StockFor(order.RecordId)?.Remaining ?? 0) >= order.RequestedQty;
	}

	public List<DeskPaper> DeskBaskets() {
		var papers = new List<DeskPaper>();
		if (Label == null) return papers;
		int today = SceneDay;
		string Day(int day) => LocalSceneRoomService.Date(day).ToHeadlineString();

		foreach (var slip in SecretarySlips) {
			var call = slip.DecisionCallId == null ? null : decisionCalls.FirstOrDefault(c => c.Id == slip.DecisionCallId);
			papers.Add(new(DeskTray.In, DeskPaperKind.Slip, slip.Id, $"{slip.From} called", $"{slip.Text} {slip.Deadline}".Trim(),
				call == null ? null : call.Day * MinutesPerDay + call.DeadlineMinute));
		}
		foreach (var statement in Catalog.Statements.Where(s => today - s.Day < 7))
			papers.Add(new(DeskTray.In, DeskPaperKind.Statement, statement.RecordId, $"Royalty statement · {TitleForRecord(statement.RecordId)}",
				RoyaltyStatementText(statement)));

		foreach (var proof in OfficeProofs.Where(p => !p.Returned && !p.ReceivedMinute.HasValue && p.Day == today)) {
			int cutoff = proof.Day * MinutesPerDay + proof.Cutoff;
			if (proof.ReadyMinute is int ready && ready > NowMinute)
				papers.Add(new(DeskTray.Out, DeskPaperKind.Proof, proof.Id, $"Proof · {proof.ATitle}", $"Back for retyping, ready at {ClockText(ready)}.", cutoff));
			else if (proof.CourierArrives is int arrives)
				papers.Add(new(DeskTray.Out, DeskPaperKind.Proof, proof.Id, $"Proof · {proof.ATitle}", $"With the messenger, due at the printer {ClockText(arrives)}.", cutoff));
			else papers.Add(new(proof.SignedMinute.HasValue ? DeskTray.Out : DeskTray.ForSignature, DeskPaperKind.Proof, proof.Id,
				$"Label proof · {proof.ATitle}", proof.SignedMinute.HasValue ? "Signed. It has to reach the printer." : "Check the credits against the signed split, then initial.", cutoff));
		}

		if (OfficeEmployee is { Paused: false, Authority: null } hand && hand.Person.Shift != OfficeShift.Legacy)
			papers.Add(new(DeskTray.ForSignature, DeskPaperKind.AuthorityCard, "card", $"Authority card · {hand.Person.Name}",
				"What may be done without asking. Until it's countersigned, everything comes to you."));
		foreach (var offer in Office.Introductions)
			papers.Add(new(DeskTray.ForSignature, DeskPaperKind.Introduction, offer.Id, $"Introduction · {offer.Callsign}",
				$"{offer.Staff} offers to introduce you. Nothing goes in your book unless you agree.", (offer.Day + IntroductionOpenDays) * MinutesPerDay + 17 * 60));
		foreach (var draft in Office.TermsDrafts)
			papers.Add(new(DeskTray.ForSignature, DeskPaperKind.Terms, draft.DistributorId, $"New terms · {draft.House}", TermsDraftText(draft)));

		var onTicket = new HashSet<string>(Office.PickTickets.Select(t => $"{t.StopId}|{t.RecordId}"), StringComparer.Ordinal);
		if (OfficeHasPackingHelp) {
			int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
			foreach (var order in inboundCalls.Where(o => IsShippingOrder(o) && o.ExpiresWeek > week && !onTicket.Contains(OrderKey(o))).ToList()) {
				bool routine = IsRoutineOrder(order);
				papers.Add(new(DeskTray.ForSignature, DeskPaperKind.ShipOrder, OrderKey(order),
					$"{ShipmentShopName(order.StopId)} · {order.RequestedQty:N0} of “{TitleForRecord(order.RecordId)}”",
					routine ? "A routine reorder." : Office.Standing != null ? OfficeOrderException(order) ?? "Waiting for release." :
						order.DispatchedCopies > 0 ? "A back order." : "Outside the usual limits.",
					OrderLastDay(order) * MinutesPerDay + 17 * 60, routine));
			}
		}
		foreach (var file in Catalog.Files.Where(f => f.Controlled && f.Prepared != 0 && f.Filed == 0))
			papers.Add(new(DeskTray.ForSignature, DeskPaperKind.SongPacket, file.SongId, $"Copyright packet · {file.Title}",
				$"${CopyrightFee + StampToday:F2} fee and postage.", null, true));
		if (RenewalPaper is { Outgrown: false } renewal) {
			int last = renewal.LastDay * MinutesPerDay + 17 * 60;
			papers.Add(new(renewal.Signed ? DeskTray.Out : DeskTray.ForSignature, DeskPaperKind.Renewal, renewal.DistributorId,
				$"Distribution agreement · {DistributorName(renewal.DistributorId)}",
				renewal.Signed ? "Signed and in the mail." : $"Their new paper. The old agreement ends {Day(renewal.LastDay)}.", last));
		}
		foreach (var item in Office.ShortPayments)
			papers.Add(new(item.AnswerDay > 0 ? DeskTray.Out : DeskTray.ForSignature, item.AnswerDay > 0 ? DeskPaperKind.Collection : DeskPaperKind.ShortPayment,
				item.Id, $"{item.House} · ${item.Owed:F2} deducted",
				item.AnswerDay > 0 ? "Your letter is out. An answer is due." : "Accept it or contest it.",
				(item.AnswerDay > 0 ? item.AnswerDay : item.Day + ShortPaymentDays) * MinutesPerDay + 17 * 60));
		foreach (var matter in OpenMatters.Where(m => !m.Yours || m.HearingDay == 0))
			papers.Add(new(matter.HearingDay > 0 || matter.Denied ? DeskTray.Out : DeskTray.ForSignature, DeskPaperKind.Matter, matter.Number.ToString(),
				$"{matter.Other} · {RulesFor(matter.Kind).Title}", matter.HearingDay > 0 ? "Waiting for the judge." : matter.Denied ? "You've told them no."
				: matter.Stage == MatterStage.Filed ? "They've sued. No answer loses it." : $"They want ${matter.Demand:N2}.", matter.DeadlineDay * MinutesPerDay));
		foreach (var claim in Office.Claims)
			papers.Add(new(DeskTray.ForSignature, DeskPaperKind.Claim, claim.Number.ToString(), $"Carrier claim · receipt {claim.Number}",
				$"{claim.Copies:N0} broken in transit, ${claim.Charge:F2} carriage.", (claim.Day + ClaimDays) * MinutesPerDay + 17 * 60));

		foreach (var ticket in Office.PickTickets)
			papers.Add(new(DeskTray.Out, DeskPaperKind.PickTicket, ticket.Number.ToString(),
				$"Pick ticket {ticket.Number} · {ShipmentShopName(ticket.StopId)}", ticket.Worker == null ? "Waiting to be packed." : $"{ticket.Worker} is packing it."));
		foreach (var parcel in OfficeShipments)
			papers.Add(new(DeskTray.Out, DeskPaperKind.Shipment, parcel.Number.ToString(),
				$"Receipt {parcel.Number} · {ShipmentShopName(parcel.StopId)}", $"{parcel.Copies:N0} of “{TitleForRecord(parcel.RecordId)}” on the way.",
				parcel.ArrivalDay * MinutesPerDay));
		foreach (var mailing in pendingMailings)
			papers.Add(new(DeskTray.Out, DeskPaperKind.Mailing, $"{mailing.RecordId}|{mailing.RegionId}|{mailing.MailedWeek}",
				$"“{TitleForRecord(mailing.RecordId)}” to {Plural.Of(mailing.StationIds.Count, "station")}", "Posted. Nothing says it was played."));

		return papers.OrderBy(p => p.Tray).ThenBy(p => p.Due ?? int.MaxValue).ThenBy(p => p.Title, StringComparer.Ordinal).ToList();
	}

	public int PapersForSignature => DeskBaskets().Count(p => p.Tray == DeskTray.ForSignature);

	// ---- signing ----------------------------------------------------------------------------------------------------

	public List<DeskPaper> RoutineBatch() => DeskBaskets().Where(p => p.Tray == DeskTray.ForSignature && p.Routine).Take(BatchSize).ToList();

	public float BatchCost(IEnumerable<DeskPaper> batch) => Money(batch.Count(p => p.Kind == DeskPaperKind.SongPacket) * (CopyrightFee + StampToday));

	/// <summary>Up to ten like, routine papers in two minutes: reorders go to the back room and song packets go in the post.</summary>
	public bool SignRoutineBatch(out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		var batch = RoutineBatch();
		if (batch.Count == 0) { message = "Nothing routine is waiting."; return false; }
		float cost = BatchCost(batch);
		if (Label.cashReserves < cost) { message = $"The fees and postage come to ${cost:F2}."; return false; }
		if (!DeskSpendMinutes(BatchSignMinutes)) { message = "There isn't time to sign them today."; return false; }
		int orders = 0, packets = 0;
		foreach (var paper in batch) {
			if (paper.Kind == DeskPaperKind.ShipOrder) {
				// Asked again: two orders for one shop can pass the day's cap between them.
				if (OrderByKey(paper.Key) is not { } order || !IsRoutineOrder(order)) continue;
				ReserveCopies(order, StockFor(order.RecordId), order.RequestedQty);
				WritePickTicket(order, false);
				orders++;
			} else if (Catalog.Files.FirstOrDefault(f => f.SongId == paper.Key && f.Controlled && f.Filed == 0 && f.Prepared != 0) is { } file) {
				MailSongPacket(file);
				packets++;
			}
		}
		message = $"Signed {Plural.Of(orders + packets, "paper")}" + (orders > 0 ? $" · {Plural.Of(orders, "pick ticket")} to the back room" : "") +
			(packets > 0 ? $" · {Plural.Of(packets, "packet")} posted, ${cost:F2}" : "") + ".";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>A reorder outside the usual limits, signed on its own. A short carton is agreed with the shop by telephone, and
	/// that call is the time it takes.</summary>
	public bool SignOrderException(string key, out string message) {
		if (OrderByKey(key) is not { } order) { message = "That order is closed."; return false; }
		if (!TryShippingOrder(order, out var shop, out message)) return false;
		if (!OfficeHasPackingHelp) { message = "There's nobody to pack it. Fill it yourself from the order."; return false; }
		if (PickTicketFor(order) != null) { message = "That order already has a pick ticket."; return false; }
		int copies = order.ReservedCopies > 0 ? order.ReservedCopies : Math.Min(order.RequestedQty, StockFor(order.RecordId)?.Remaining ?? 0);
		if (copies <= 0) { message = "There are no copies to send."; return false; }
		bool partial = copies < order.RequestedQty;
		if (partial) {
			if (!TakeOfficePhoneTime(PickUpMinutes)) { message = "A short carton needs a free line to agree it with the shop."; return false; }
		} else if (!DeskSpendMinutes(ExceptionSignMinutes)) { message = "There isn't time to sign it today."; return false; }
		if (order.ReservedCopies == 0) ReserveCopies(order, StockFor(order.RecordId), copies);
		WritePickTicket(order, false);
		message = $"Pick ticket {Office.TicketNumber}: {copies:N0} for {shop.DisplayName}" + (partial ? $", {order.RequestedQty - copies:N0} on back order." : ".");
		Note(message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>Turn the order down. The copies go back to stock and the shop buys something else.</summary>
	public bool DeclineOrder(string key, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		if (OrderByKey(key) is not { } order || PickTicketFor(order) != null) { message = "That order is closed or already being packed."; return false; }
		ReleaseOfficeReservation(order);
		inboundCalls.Remove(order);
		message = $"Declined {GetStop(order.StopId)?.DisplayName}'s order for {order.RequestedQty:N0} of “{TitleForRecord(order.RecordId)}”.";
		AddOfficePaper("Order declined", message);
		Note(message);
		Changed?.Invoke();
		return true;
	}
}
