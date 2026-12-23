using System;
using System.Collections.Generic;
using System.Linq;

public enum MailedCheckState { InMail, Here, Banked, Returned }

/// <summary>A shop's or operator's check against the month's statement. Paper until the bank credits it.</summary>
public sealed record MailedCheck {
	public string Id { get; set; }
	public string StopId { get; set; }
	public string From { get; set; }
	public float Amount { get; set; }
	public int WrittenDay { get; set; }
	public int ArrivesDay { get; set; }
	public MailedCheckState State { get; set; }
	public bool Noted { get; set; }
	public int CreditDay { get; set; }
	public bool Credited { get; set; }
	public int Deposits { get; set; }
	/// <summary>The day the bank sends it back, or 0 for a good check.</summary>
	public int BounceDay { get; set; }
	/// <summary>A wholesale house, one-stop or another label: it never bounces. Null town on a shop's check: look the shop up.</summary>
	public bool Firm { get; set; }
	public string Town { get; set; }
	public string Memo { get; set; }
	/// <summary>Handed over away from home: it travels with you until you are back at the office.</summary>
	public bool Carried { get; set; }
	/// <summary>The invoice a house's check answers, so a short one shows when the envelope is opened. 0 otherwise.</summary>
	public float Face { get; set; }
	/// <summary>What goes straight back out to the act once this counts (a lease statement).</summary>
	public float PayOut { get; set; }
	/// <summary>The part that is cash but not income: an advance, or royalties the label still owes on the sales.</summary>
	public float NotIncome { get; set; }
}

public sealed record MailLetter {
	public string From { get; set; }
	/// <summary>The ledger's one-line version, once it has been opened.</summary>
	public string Text { get; set; }
	public string LabelId { get; set; }
	public string Subject { get; set; }
	/// <summary>The record or song a label's answer is about. Until the letter is opened, that answer stays off every other page.</summary>
	public string Item { get; set; }
	public string Department { get; set; }
	public List<string> Body { get; set; } = new();
	public int ArrivesDay { get; set; }
	public bool Noted { get; set; }
}

// ============================================================================================
// THE MORNING MAIL (SimTools/PeriodPaperworkDirective.md step 2).
//
// On the 1st each account's balance is closed onto a statement. Around the 10th it mails a check, which takes a day in town
// and two or three from anywhere else. The check is paper until somebody takes it to the bank before three; the money counts
// the next business day, and a few come back a week later. Collecting in person still pays on the spot.
// Wholesale houses, one-stops on terms and other labels pay by check too (PayByCheck); theirs never bounce.
//
// Player only. Every draw is a keyed hash, so no AI world moves. The dates, the slow payers and the bad checks are authored:
// no source was found for a small shop's billing cycle or for bounced-check rates.
// ============================================================================================
public partial class PlayerDesk {
	public const int BankTripMinutes = 20;
	private const int BankOpens = 9 * 60, BankCloses = 15 * 60, ReturnedCheckDays = 5;
	private const float SlowPayerShare = .15f, BadCheckShare = .03f, SecondBadCheckShare = .4f, SmallestCheck = 2f;

	/// <summary>False only for the opening-cash bot's comparison arm: the old 4% daily wire instead of statements and checks.</summary>
	internal static bool ChecksByMail = true;

	public IEnumerable<MailedCheck> ChecksHere => Office.Checks.Where(c => c.State == MailedCheckState.Here && (!c.Carried || AtHome));
	public IEnumerable<MailedCheck> ChecksReturned => Office.Checks.Where(c => c.State == MailedCheckState.Returned);
	public IEnumerable<MailLetter> UnopenedLetters => Office.Letters.Where(l => l.ArrivesDay <= SceneDay);
	public int MailWaiting => AtHome ? ChecksHere.Count() + ChecksReturned.Count() + UnopenedLetters.Count() + TestPressings().Count() : 0;
	/// <summary>Every check not yet counted in the bank balance.</summary>
	public float ChecksOutstanding => Office.Checks.Where(c => !c.Credited).Sum(c => c.Amount);
	public float ChecksAtBank => Office.Checks.Where(c => c.State == MailedCheckState.Banked && !c.Credited).Sum(c => c.Amount);

	/// <summary>Invoices that have fallen due and whose checks haven't come yet.</summary>
	public float HouseChecksDue => Office.Checks.Where(c => c.State == MailedCheckState.InMail).Sum(c => c.Face);

	internal string CheckTown(MailedCheck check) => check.Town ?? (GetStop(check.StopId) is { } stop ? CityName(stop.CityId) : null);
	private static bool BankDay(int day) => LocalSceneRoomService.Date(day).DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday);
	private static int MailDay(int day, int days) {
		while (days > 0) if (LocalSceneRoomService.Date(++day).DayOfWeek != DayOfWeek.Sunday) days--;
		return day;
	}

	private int MailTransit(string cityId, string key) => cityId == Label.homeCityId ? 1 : 2 + (int)(MixedUnit(key + "mail") * 2);

	/// <summary>The day a check from that town would count in the bank, if it is written on <paramref name="day"/> and banked at once.</summary>
	private GameDate CheckCounts(int day, string cityId, bool handed = false) {
		int bank = handed ? day : MailDay(day, cityId == Label.homeCityId ? 1 : 3);
		while (!BankDay(bank) || bank == SceneDay && NowMinute >= BankCloses) bank++;
		return LocalSceneRoomService.Date(OfficeBusinessDay(bank, 1));
	}

	/// <summary>A business pays what it owes with a check: across the desk if you are in its town, otherwise by post. The money
	/// is yours when the bank counts it.</summary>
	private MailedCheck PayByCheck(string payer, string name, string cityId, float amount, string memo, bool handed = false, float face = 0f, float payOut = 0f, float notIncome = 0f) {
		if (!ChecksByMail) {
			Label.cashReserves += amount - payOut;
			Label.monthlyRevenue += amount - notIncome;
			Label.monthlyExpenses += payOut;
			if (face > 0f) RecordHouseShortPayment(payer, face, amount);
			return null;
		}
		int today = SceneDay;
		string id = $"check|{payer}|{today}|{memo}", town = CityName(cityId);
		int copies = Office.Checks.Count(c => c.Id == id || c.Id.StartsWith(id + "|", StringComparison.Ordinal));
		if (copies > 0) id += $"|{copies}";
		var check = new MailedCheck { Id = id, StopId = payer, From = town == null ? name : $"{name}, {town}", Town = town, Amount = MathF.Round(amount, 2),
			Memo = memo, Firm = true, WrittenDay = today, Face = face, PayOut = payOut, NotIncome = notIncome, ArrivesDay = handed ? today : MailDay(today, MailTransit(cityId, $"{BandLife.WorldSeed}|{id}|")),
			State = handed ? MailedCheckState.Here : MailedCheckState.InMail, Noted = handed, Carried = handed && !AtHome };
		Office.Checks.Add(check);
		return check;
	}

	private static string CheckWord(MailedCheck check) => check == null ? "" : check.State == MailedCheckState.Here
		? $" You have their check for ${check.Amount:N2}. It has to go to the bank." : $" Their check for ${check.Amount:N2} comes in the mail.";

	/// <summary>An invoice, or a held-back returns reserve (<paramref name="face"/> 0), falls due at a wholesale house or a one-stop.</summary>
	internal void MailHouseCheck(string distributorId, float face, float paid) {
		if (paid < .01f) { if (face > 0f) RecordHouseShortPayment(distributorId, face, paid); return; }
		const string OneStop = "onestop_";
		var stop = distributorId?.StartsWith(OneStop, StringComparison.Ordinal) == true ? GetStop(distributorId[OneStop.Length..]) : null;
		var house = HouseFor(distributorId);
		PayByCheck(distributorId, stop?.DisplayName ?? house?.distributorName ?? "A wholesale house", stop?.CityId ?? HouseTown(distributorId), paid,
			face > 0f ? "records, invoice due" : "returns reserve", face: face);
	}
	private string HouseTown(string distributorId) => DistanceModel.GetHubCityIdForRegion(HouseFor(distributorId)?.regionId);

	private bool Sealed(string labelId, string item) => Office.Letters.Any(l => l.Item != null && l.Item == item && l.LabelId == labelId);
	private string SealedWord(AILabel label) => AtHome ? $"There's a letter from {label.labelName} in the mail you haven't opened."
		: $"{label.labelName} already wrote to you. The letter is at your office.";

	private void MailAtDawn(GameDate date) {
		int today = LocalSceneRoomService.Day(date);
		if (AtHome) foreach (var check in Office.Checks) check.Carried = false;
		SettleBankedChecks(today);
		if (!ChecksByMail) WireOwedTrickle();
		else {
			MailStatementChecks(date, today);
			if (date.day == 1) {
				foreach (PlayerStop stop in EnsureStops().Values) stop.StatementDue = Math.Max(0f, stop.OpenBalance);
				MailDistributorStatements();
			}
		}
		foreach (var check in Office.Checks.Where(c => c.State == MailedCheckState.InMail && c.ArrivesDay <= today)) check.State = MailedCheckState.Here;
		SecretaryBanksChecks(today);
		NoteMail(today);
	}

	private void MailStatementChecks(GameDate date, int today) {
		foreach (PlayerStop stop in EnsureStops().Values.Where(s => s.StatementDue > 0f)) {
			string key = $"{BandLife.WorldSeed}|statement|{stop.StopId}|{date.year}|{date.month}|";
			if (date.day != 8 + (int)(MixedUnit(key + "day") * 5)) continue;
			// Money collected in person since the 1st has already come off the balance.
			float amount = MathF.Round(Math.Min(stop.StatementDue, stop.OpenBalance), 2);
			stop.StatementDue = 0f;   // a skipped or small one goes onto next month's statement
			if (amount < SmallestCheck || MixedUnit(key + "slow") < SlowPayerShare) continue;
			stop.OpenBalance = Math.Max(0f, stop.OpenBalance - amount);
			int transit = MailTransit(stop.CityId, key);
			Office.Checks.Add(new() { Id = $"check|{stop.StopId}|{today}", StopId = stop.StopId, From = $"{stop.DisplayName}, {CityName(stop.CityId)}",
				Amount = amount, WrittenDay = today, ArrivesDay = MailDay(today, transit) });
		}
	}

	private void SettleBankedChecks(int today) {
		foreach (var check in Office.Checks.Where(c => c.State == MailedCheckState.Banked).ToList()) {
			if (!check.Credited && today >= check.CreditDay) {
				check.Credited = true;
				Label.cashReserves += check.Amount;
				Label.monthlyRevenue += check.Amount - check.NotIncome;
				if (check.Firm) CompetitorManager.Instance?.BookPlayerReceipt(Label, check.Amount - check.NotIncome);
				Label.cashReserves -= check.PayOut;
				Label.monthlyExpenses += check.PayOut;
				Office.ChecksCleared += check.Amount - check.PayOut;
			}
			if (check.Credited && check.BounceDay == 0) Office.Checks.Remove(check);
			else if (check.Credited && today >= check.BounceDay) {
				check.Credited = false;
				check.State = MailedCheckState.Returned;
				check.Noted = false;
				Label.cashReserves -= check.Amount;
				Label.monthlyRevenue -= check.Amount;
				Office.ChecksCleared -= check.Amount;
			}
		}
	}

	/// <summary>The front desk opens the mail and walks the checks over on any banking day she works, whether or not you're in town.</summary>
	private void SecretaryBanksChecks(int today) {
		var here = ChecksHere.ToList();
		if (here.Count == 0 || !BankDay(today) || !OfficeOpenAt(today * MinutesPerDay + 10 * 60) || !SecretaryShiftAt(today, 10 * 60, out _)) return;
		Deposit(here, today);
		Note($"{OfficeEmployee.Person.Name} took {Plural.Of(here.Count, "check")} to the bank: ${here.Sum(c => c.Amount):N2}.");
	}

	private void Deposit(List<MailedCheck> checks, int today) {
		foreach (var check in checks) {
			LearnCheck(check);
			check.State = MailedCheckState.Banked;
			check.CreditDay = OfficeBusinessDay(today, 1);
			float bad = MixedUnit($"{BandLife.WorldSeed}|{check.Id}|bad|{check.Deposits}");
			check.BounceDay = !check.Firm && bad < (check.Deposits == 0 ? BadCheckShare : SecondBadCheckShare) ? OfficeBusinessDay(today, ReturnedCheckDays) : 0;
			check.Deposits++;
		}
	}

	/// <summary>The envelope is open: what you believe that shop owes comes down by the check.</summary>
	private void LearnCheck(MailedCheck check) {
		if (check.Noted) return;
		check.Noted = true;
		if (check.Face > 0f) RecordHouseShortPayment(check.StopId, check.Face, check.Amount);
		if (!check.Firm && check.Deposits == 0 && GetStop(check.StopId)?.StockReport is { } report) report.Balance = Math.Max(0f, report.Balance - check.Amount);
	}

	private void NoteMail(int today) {
		if (!AtHome) return;   // it piles up; nobody tells you on the road
		var checks = ChecksHere.Where(c => !c.Noted).ToList();
		var bounced = ChecksReturned.Where(c => !c.Noted).ToList();
		var letters = UnopenedLetters.Where(l => !l.Noted).ToList();
		if (checks.Count > 0) {
			bool first = ChecksHere.Count() == checks.Count;
			foreach (var check in checks) LearnCheck(check);
			Note($"In the mail: {(checks.Count == 1 ? $"a check from {checks[0].From}" : Plural.Of(checks.Count, "check"))}, ${checks.Sum(c => c.Amount):N2}. The bank takes them until three.");
			if (first) FlagSkipStop("There are checks to take to the bank", EventType.Reminder);
		}
		foreach (var check in bounced) {
			check.Noted = true;
			Note($"The bank sent back the check from {check.From} for ${check.Amount:N2}. NOT SUFFICIENT FUNDS.");
			FlagSkipStop("The bank sent a check back", EventType.Reminder);
		}
		foreach (var letter in letters) {
			letter.Noted = true;
			Note($"A letter from {letter.From} is in the mail tray.");
			FlagSkipStop("There is a letter to open", EventType.Reminder);
		}
	}

	/// <summary>A label's answer to a tape you posted. <paramref name="answer"/> is what they said, as "Label: "words""; the
	/// offer sentences are empty when they passed.</summary>
	private void PostLetter(AILabel buyer, string item, string subject, string text, string answer, IEnumerable<string> offer, int expires) {
		int open = answer.IndexOf('"'), close = answer.LastIndexOf('"');
		var body = new List<string> { $"Thank you for sending us \"{subject}\". We have played it.", close > open ? answer[(open + 1)..close] : answer };
		var terms = offer?.ToList() ?? new();
		if (terms.Count > 0) {
			body.Add(string.Join(" ", terms));
			body.Add($"This stands until {LocalSceneRoomService.Date(expires).ToHeadlineString()}. Call this office if you want to go ahead.");
		}
		Office.Letters.Add(new() { From = buyer.labelName, LabelId = buyer.labelId, Item = item, Subject = subject, Body = body, Text = text, ArrivesDay = SceneDay });
	}

	/// <summary>A quarter's statement, in the same post as the check that settles it.</summary>
	private void PostStatement(string labelId, string from, string title, int units, float earned, float recouped, float pay, MailedCheck check, string owedOn) {
		string cityId = CompetitorManager.Instance?.GetLabel(labelId)?.homeCityId;
		string paid = pay > 0f ? $"${pay:N2} due to you" : "nothing more due yet";
		Office.Letters.Add(new() { From = from, LabelId = labelId, Subject = title, Department = "Royalty Department",
			ArrivesDay = check?.ArrivesDay ?? MailDay(SceneDay, MailTransit(cityId, $"{BandLife.WorldSeed}|statement|{labelId}|{title}|{SceneDay}|")),
			Body = new() { $"Our statement on \"{title}\" follows.",
				$"Copies sold to date: {units:N0}\nEarned: ${earned:N2}\nHeld against the advance: ${recouped:N2}",
				pay > 0f ? $"Our check for ${pay:N2} comes in the same post." : "Nothing further is due to you at this time." },
			Text = $"with the statement on \"{title}\": {units:N0} copies to date, ${earned:N2} earned, ${recouped:N2} against the advance, {paid}{owedOn}." });
	}

	private static IEnumerable<string> OfferSentences(MasterDealOffer offer) => offer?.Terms.Select((t, i) => t.Kind switch {
		MasterDealKind.Lease => $"{(i == 0 ? "We" : "Or we")} would lease the master for ${t.Advance:N0}, against a royalty of {t.RoyaltyRate:P0}.",
		MasterDealKind.Sale => $"{(i == 0 ? "We" : "Or we")} would buy the master outright for ${t.Advance:N0}.",
		_ => $"{(i == 0 ? "We" : "Or we")} would take the act along with it for ${t.Advance:N0}, against a producer's royalty of {t.RoyaltyRate:P0}."
	});

	private static IEnumerable<string> OfferSentences(SongPlacementOffer offer) => offer == null ? null : new[] {
		$"We would pay ${offer.Advance:N0} in advance and hold the song {offer.HoldDays / 7} weeks for one of our acts to cut." };

	/// <summary>A shop's own fixed number, for its checkbook's colour and serials.</summary>
	internal static int CheckNumber(string stopId) => (int)(MixedUnit(stopId + "|checkbook") * 9000);

	/// <summary>How whoever answers a label's mail signs. The same hand every time.</summary>
	public static string LetterInitials(string seed) {
		const string First = "ABCDEFGHJLMNPRSTW", Last = "BCDFGHKLMPRSTW";
		return $"{First[(int)(MixedUnit(seed + "|letter-first") * First.Length)]}. {Last[(int)(MixedUnit(seed + "|letter-last") * Last.Length)]}.";
	}

	public void OpenLetter(MailLetter letter) {
		if (!AtHome || !Office.Letters.Remove(letter)) return;
		Note($"A letter from {letter.From} {letter.Text}");
		Changed?.Invoke();
	}

	public string BankBlocked() {
		if (Label == null || IsGameOver || !AtHome) return "Your bank is in your home town.";
		if (!ChecksHere.Any()) return "There is nothing to deposit.";
		int minutes = BankTripMinutes + ErrandTransit.Minutes;
		if (!BankDay(SceneDay) || NowMinute < BankOpens || NowMinute + minutes > BankCloses) return "The bank is open Monday to Friday, 9 AM to 3 PM.";
		if (ErrandTransit.Fare > Label.cashReserves) return $"The fare is ${ErrandTransit.Fare:N2} and you haven't got it.";
		return TimeManager.Instance?.CanAffordMinutes(minutes) == true ? null : "Not enough time left today.";
	}

	public bool BankChecks(out string message) {
		message = BankBlocked();
		if (message != null) return false;
		var here = ChecksHere.ToList();
		int today = SceneDay;
		var (minutes, fare) = ErrandTransit;
		if (!SpendMinutes(BankTripMinutes + minutes)) { message = "Not enough time left today."; return false; }
		Label.cashReserves -= fare;
		Label.monthlyExpenses += fare;
		Deposit(here, today);
		message = $"Banked {Plural.Of(here.Count, "check")}, ${here.Sum(c => c.Amount):N2}. The money counts {LocalSceneRoomService.Date(OfficeBusinessDay(today, 1)).ToHeadlineString()}.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>Put a returned check back in the pile for one more try at the bank.</summary>
	public bool RedepositCheck(string id, out string message) {
		var check = ChecksReturned.FirstOrDefault(c => c.Id == id);
		if (!AtHome || check == null) { message = "That check isn't here."; return false; }
		if (check.Deposits > 1) { message = "The bank won't take it a third time."; return false; }
		check.State = MailedCheckState.Here;
		message = $"The check from {check.From} goes back in the pile for the bank.";
		Changed?.Invoke();
		return true;
	}

	/// <summary>Give up on the paper: they still owe it, and it is there to collect in person or on the next statement.</summary>
	public bool ChargeBackCheck(string id, out string message) {
		var check = ChecksReturned.FirstOrDefault(c => c.Id == id);
		if (!AtHome || check == null) { message = "That check isn't here."; return false; }
		Office.Checks.Remove(check);
		if (GetStop(check.StopId) is not { } stop) { message = $"{check.From} is gone, and so is the money."; Note(message); Changed?.Invoke(); return true; }
		stop.OpenBalance += check.Amount;
		if (stop.StockReport != null) stop.StockReport.Balance += check.Amount;
		message = $"${check.Amount:N2} is back on the books against {check.From}.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	internal void MailAtDawnForChecks(GameDate date) { DistributionPapersAtDawn(date); MailAtDawn(date); }
	internal string CheckIdThatBounces(string stem, bool twice) => Enumerable.Range(0, 5000).Select(i => stem + i).First(id =>
		MixedUnit($"{BandLife.WorldSeed}|{id}|bad|0") < BadCheckShare && (MixedUnit($"{BandLife.WorldSeed}|{id}|bad|1") < SecondBadCheckShare) == twice);
}
