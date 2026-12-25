using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>What the label owes one payee for one quarter's sales. <see cref="ArtistId"/> is empty for outside publishers.</summary>
public sealed record OfficeRoyaltyDue {
	/// <summary>Year × 4 + quarter (0–3).</summary>
	public int Quarter { get; set; }
	public string ArtistId { get; set; } = "";
	public float Amount { get; set; }
	public bool Reminded { get; set; }
	public bool Defaulted { get; set; }
}

/// <summary>One quarter's royalties as the books show them.</summary>
public sealed record RoyaltyBill(int Quarter, float Amount, int DueDay, bool Closed, bool Overdue) {
	public string Name => $"Q{Quarter % 4 + 1} {Quarter / 4}";
}

/// <summary>
/// Royalty accounting (staffing directive §4–5: "A statement is evidence. Only the posted payment changes cash."). Artist
/// royalties and mechanicals are expensed as copies sell but stay in the drawer, owed, until the owner signs the quarter's
/// cheques. A quarter closes on its last day and falls due 45 days later. Unpaid past that, the acts owed lose loyalty and
/// no publisher sends a new song until the arrears are cleared. Player-only; AI labels settle as they always have.
/// </summary>
public partial class PlayerDesk {
	public const int RoyaltyGraceDays = 45, RoyaltyReminderDays = 7;
	private const float ArrearsLoyaltyLoss = .15f;

	private static int QuarterOf(int day) {
		var date = LocalSceneRoomService.Date(day);
		return date.year * 4 + (date.month - 1) / 3;
	}

	/// <summary>The first day after the quarter.</summary>
	private static int QuarterEnd(int quarter) {
		int next = quarter + 1;
		return LocalSceneRoomService.Day(new GameDate(next / 4, next % 4 * 3 + 1, 1));
	}

	public static int RoyaltyDueDay(int quarter) => QuarterEnd(quarter) - 1 + RoyaltyGraceDays;

	public IReadOnlyList<RoyaltyBill> RoyaltyBills() => Catalog.Owed.GroupBy(o => o.Quarter).OrderBy(g => g.Key)
		.Select(g => new RoyaltyBill(g.Key, Money(g.Sum(o => o.Amount)), RoyaltyDueDay(g.Key), SceneDay >= QuarterEnd(g.Key), SceneDay > RoyaltyDueDay(g.Key)))
		.Where(b => b.Amount > 0f).ToList();

	public float RoyaltiesOwed => Money(Catalog.Owed.Sum(o => o.Amount));
	public bool RoyaltiesInArrears => Label != null && RoyaltyBills().Any(b => b.Overdue);

	/// <summary>Books money a sale has earned somebody else. The cash stays put until the cheque is signed.</summary>
	internal void OweRoyalty(string artistId, float amount) {
		if (amount <= 0f || !float.IsFinite(amount)) return;
		int quarter = QuarterOf(SceneDay);
		string payee = artistId ?? "";
		var due = Catalog.Owed.FirstOrDefault(o => o.Quarter == quarter && o.ArtistId == payee);
		if (due == null) Catalog.Owed.Add(due = new() { Quarter = quarter, ArtistId = payee });
		due.Amount += amount;
		Catalog.KeptThisWeek += amount;
	}

	/// <summary>Files one side's mechanical under whoever is paid for it: the writing act, or an outside publisher.</summary>
	internal void OweMechanical(PublishingControlType control, string controllerLabelId, string writerId, string performerId, float amount) {
		var performer = ArtistManager.Instance?.GetArtist(performerId);
		var routing = PublishingRoutingService.Decide(control, controllerLabelId, writerId, performer, Label.labelId);
		bool toAct = routing.Counterparty is PublishingCounterparty.LabelKeeps or PublishingCounterparty.ArtistControlled;
		OweRoyalty(toAct ? (string.IsNullOrEmpty(writerId) ? performerId : writerId) : "", amount);
	}

	/// <summary>Books a hand sale's royalty and two mechanicals as expensed and owed. Returns their sum: the part of the
	/// money taken that stays in the drawer until the cheques go out.</summary>
	private float OweSale(Record record, string artistId, float royalty, float sideA, float sideB) {
		OweRoyalty(artistId, royalty);
		OweMechanical(record.publishingControl, record.publishingControllerLabelId, record.publishingControllerArtistId, artistId, sideA);
		OweMechanical(record.bSidePublishingControl, record.bSidePublishingControllerLabelId, record.bSidePublishingControllerArtistId, artistId, sideB);
		float held = royalty + sideA + sideB;
		Label.monthlyExpenses += held;
		return held;
	}

	/// <summary>Strikes returned copies' money off what a payee is still owed, newest quarter first. Returns what was found;
	/// money already paid out stays paid.</summary>
	private float ForgiveRoyalty(string artistId, float amount) {
		float found = 0f;
		foreach (var due in Catalog.Owed.Where(o => o.ArtistId == (artistId ?? "")).OrderByDescending(o => o.Quarter)) {
			float cut = Math.Clamp(amount - found, 0f, due.Amount);
			due.Amount -= cut;
			found += cut;
		}
		Catalog.Owed.RemoveAll(o => o.Amount <= .0001f);
		float remainder = amount - found;
		if (remainder > 0f) remainder -= AbsorbReturnAgainstReserve(remainder);
		NoteOverpaid(artistId, Math.Max(0f, remainder));
		return found;
	}

	/// <summary>Why a publisher won't send this song just now, or null.</summary>
	public string OutsideSongBlock(SongComposition song) {
		if (!RoyaltiesInArrears || song?.rights == null) return null;
		var control = song.rights.controlType;
		bool ours = control is PublishingControlType.LabelAffiliate or PublishingControlType.LabelBuyout &&
			song.rights.controllerLabelId == Label.labelId;
		return ours || control == PublishingControlType.PublicDomain ? null
			: "No publisher will send you a new song while royalties are in arrears. Sign the cheques under STAFF → FILES.";
	}

	public bool PayRoyalties(int quarter, out string message) {
		if (!RequireOfficeStaffAction(out message)) return false;
		var bill = RoyaltyBills().FirstOrDefault(b => b.Quarter == quarter);
		if (bill == null) { message = "Nothing is owed for that quarter."; return false; }
		if (!bill.Closed) { message = $"{bill.Name} is still selling. The statement closes at the end of the quarter."; return false; }
		if (Label.cashReserves < bill.Amount) { message = $"The cheques come to ${bill.Amount:N2} and you have ${Label.cashReserves:N2}."; return false; }
		if (!DeskSpendMinutes(5)) { message = "There isn't time to sign them today."; return false; }
		float held = HoldTrusts(quarter);
		float reserveHeld = Money(Math.Max(0f, bill.Amount - held) * RoyaltyTerms.ReturnReserveRate);
		if (reserveHeld > 0f) {
			RoyaltyTerms.HeldReturnReserve = Money(RoyaltyTerms.HeldReturnReserve + reserveHeld);
			if (RoyaltyTerms.ReserveReleaseDay <= 0) RoyaltyTerms.ReserveReleaseDay = SceneDay + ReturnReserveHoldDays;
			RoyaltyTerms.ReserveAlerted = false;
			RoyaltyTerms.ReservePenalized = false;
		}
		if (RoyaltyTerms.ReturnReserveRate >= 0.25f) {
			foreach (var act in Label.roster ?? Enumerable.Empty<SimulatedArtist>())
				foreach (var m in act.members.Where(x => x.isActive)) m.loyalty = Math.Max(0f, m.loyalty - 0.02f);
		}
		if (RoyaltyTerms.LpPackagingDeduction >= MaxLpPackagingDeduction && ReleasedRecords.Any(r => r.baseRecord?.format == ReleaseFormat.Album)) {
			foreach (var act in Label.roster ?? Enumerable.Empty<SimulatedArtist>())
				foreach (var m in act.members.Where(x => x.isActive)) m.loyalty = Math.Max(0f, m.loyalty - 0.02f);
		}
		float totalHeld = held + reserveHeld;
		LabelCompanyAccounts.ChangeCash(Label, totalHeld - bill.Amount, LabelCashKind.Financing);
		Catalog.Owed.RemoveAll(o => o.Quarter == quarter);
		message = $"Signed and posted the {bill.Name} royalty cheques: ${bill.Amount - totalHeld:N2}." +
			(held > 0f ? $" ${held:N2} is held for a minor by order of the court." : "") +
			(reserveHeld > 0f ? $" ${reserveHeld:N2} held in return reserves ({RoyaltyTerms.ReturnReserveRate:P0}) for {ReturnReserveHoldDays} days." : "");
		AddOfficePaper($"Royalty cheques · {bill.Name}", message);
		Note(message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>Sends the statement when a quarter closes, warns a week ahead, and applies the arrears once.</summary>
	private void RoyaltiesAtDawn() {
		foreach (var bill in RoyaltyBills().Where(b => b.Closed)) {
			var lines = Catalog.Owed.Where(o => o.Quarter == bill.Quarter).ToList();
			string due = LocalSceneRoomService.Date(bill.DueDay).ToShortString();
			if (SceneDay == QuarterEnd(bill.Quarter)) {
				AddOfficePaper($"Royalty statement · {bill.Name}", $"${bill.Amount:N2} owed to acts, writers{(lines.Any(o => o.ArtistId.StartsWith("producer:", StringComparison.Ordinal)) ? ", producers" : "")} and publishers. Due {due}.");
				Note($"The {bill.Name} royalty statement is in: ${bill.Amount:N2}, due {due}. Sign under STAFF → FILES.");
				FlagSkipStop($"{bill.Name} royalties due {due}", EventType.Reminder);
			}
			if (!bill.Overdue && SceneDay >= bill.DueDay - RoyaltyReminderDays && lines.Any(o => !o.Reminded)) {
				foreach (var line in lines) line.Reminded = true;
				Note($"${bill.Amount:N2} of {bill.Name} royalties falls due {due}.");
				FlagSkipStop($"Royalties due {due}", EventType.Reminder);
			}
			if (bill.Overdue && lines.Any(o => !o.Defaulted)) {
				foreach (var line in lines) {
					line.Defaulted = true;
					if (ArtistManager.Instance?.GetArtist(line.ArtistId) is { } act && act.labelId == Label.labelId)
						foreach (var member in act.members.Where(m => m.isActive)) member.loyalty = Math.Max(0f, member.loyalty - ArrearsLoyaltyLoss);
				}
				AddOfficePaper($"Royalties in arrears · {bill.Name}",
					$"${bill.Amount:N2} was due {due}. The acts owed have taken it badly, and no publisher will send a new song until it is paid.");
				Note($"The {bill.Name} royalties are overdue. The acts are sore and the publishers have stopped calling back.");
				FlagSkipStop("Royalties overdue", EventType.Reminder);
			}
		}
	}
}
