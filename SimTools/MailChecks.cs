using System;
using System.Linq;
using System.Text.Json;
using Godot;

/// <summary>
/// The morning mail (SimTools/PeriodPaperworkDirective.md step 2, Systems/PlayerDesk.Mail.cs): statements, checks, the bank,
/// and the ones that come back. Every dollar owed ends up in exactly one place.
///   --path . SimTools/MailChecks.tscn -- --seed=1001 --enable-genre-market-v2 --enable-artist-population-lifecycle
/// </summary>
public partial class MailChecks : Node {
	private int checks;
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }
	private static bool Near(float a, float b) => Math.Abs(a - b) < .05f;

	public override void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			var desk = PlayerDesk.Instance; var clock = TimeManager.Instance;
			Check(desk.FoundLabel("Mail Checks", "detroit", out string message), message);
			desk.DismissLienMorning();
			desk.Label.cashReserves = 5000f;
			PlayerDesk.PlayerStop Find(PlayerDesk.PlayerStop s) => desk.StopsInCity(s.CityId).Single(x => x.StopId == s.StopId);
			void At(GameDate day, int minute = 600) => clock.RestoreClock(day, minute / 60, minute % 60);
			void Dawn(GameDate day) { At(day); desk.MailAtDawnForChecks(day); }
			void Reload() {
				string json = JsonSerializer.Serialize(desk.CaptureState(), SaveGameService.TestJsonOptions);
				Check(desk.RestoreState(JsonSerializer.Deserialize<PlayerSaveData>(json, SaveGameService.TestJsonOptions), out string why), "reloaded: " + why);
			}

			// ---- the month: only the mail runs, so nothing else touches the money -------------------------------
			var shops = desk.KnownAccounts().Concat(desk.StopsInCity("detroit")).Concat(desk.StopsInCity("chicago")).Concat(desk.StopsInCity("cleveland"))
				.Where(s => s.Kind is PlayerDesk.StopKind.Shop or PlayerDesk.StopKind.Op).Distinct().ToList();
			Check(shops.Count >= 12, $"{shops.Count} accounts to bill");
			foreach (var s in shops) s.OpenBalance = 50f;
			float owed = shops.Sum(s => s.OpenBalance), cash = desk.Label.cashReserves;
			float Total() => shops.Sum(s => s.OpenBalance) + desk.ChecksOutstanding + desk.Label.cashReserves - cash;
			var day = new GameDate(1960, 1, 28);
			while (day.month == 1) { Dawn(day); day = day.AddDays(1); }
			Check(desk.Label.cashReserves == cash && Near(shops.Sum(s => s.OpenBalance), owed), "nothing is wired any more");
			Dawn(day);
			Check(shops.All(s => s.StatementDue == 50f), "the 1st closes each balance onto a statement");
			foreach (var s in shops) s.OpenBalance += 10f;   // sold after the statement closed
			owed += 10f * shops.Count;
			var collected = shops[0];
			cash -= 0f; collected.OpenBalance = 0f; owed -= 60f;   // paid in person before the check was written
			Reload();
			shops = shops.Select(s => Find(s)).ToList();
			Check(shops.Skip(1).All(s => s.StatementDue == 50f), "the statement survives a save");
			int firstMailed = 0, lastMailed = 0;
			for (day = day.AddDays(1); day.day <= 18; day = day.AddDays(1)) {
				int before = desk.Office.Checks.Count;
				Dawn(day);
				if (desk.Office.Checks.Count > before) { if (firstMailed == 0) firstMailed = day.day; lastMailed = day.day; }
				Check(Near(Total(), owed), $"Feb {day.day}: every dollar is on an account or a check");
			}
			int skipped = shops.Skip(1).Count(s => s.OpenBalance > 50f), sent = desk.Office.Checks.Count;
			Check(firstMailed >= 8 && lastMailed <= 12, $"checks are mailed between the 8th and the 12th ({firstMailed} to {lastMailed})");
			Check(sent + skipped == shops.Count - 1 && sent > skipped, $"{sent} paid the statement, {skipped} skipped the month, and the one you collected from sent nothing");
			Check(desk.Office.Checks.All(c => c.Amount == 50f && c.State == MailedCheckState.Here), "each check is for the statement, not what sold since");
			Check(desk.Label.cashReserves == cash, "a check in the tray isn't money yet");
			Check(desk.CashOptions().Any(o => o.Route == "Bank the checks" && Near(o.Expected, sent * 50f)), "the cash card says to bank them");

			// ---- the bank ---------------------------------------------------------------------------------------
			var friday = new GameDate(1960, 2, 19);
			At(friday.AddDays(1)); Check(!desk.BankChecks(out message), "not on a Saturday: " + message);
			At(friday, 14 * 60 + 45); Check(!desk.BankChecks(out message), "not at a quarter to three: " + message);
			At(friday);
			var transit = desk.ErrandTransit;
			Check(desk.BankChecks(out message) && desk.NowMinute == 600 + PlayerDesk.BankTripMinutes + transit.Minutes, "banked them: " + message);
			cash -= transit.Fare;
			Check(Near(desk.Label.cashReserves, cash) && !desk.BankChecks(out _), "the money doesn't count that day, and can't be banked twice");
			Dawn(friday.AddDays(1)); Dawn(friday.AddDays(2));
			Check(Near(desk.Label.cashReserves, cash), "nor over the weekend");
			Dawn(friday.AddDays(3));
			Check(Near(desk.Label.cashReserves, cash + sent * 50f) && desk.ChecksOutstanding == 0f, "it counts on Monday");
			for (int i = 4; i < 12; i++) Dawn(friday.AddDays(i));
			foreach (var c in desk.ChecksReturned.ToList()) Check(desk.ChargeBackCheck(c.Id, out message), message);
			Check(Near(Total(), owed), "after any returned ones go back on account, every dollar is still there once");

			// ---- a bad check ------------------------------------------------------------------------------------
			var shop = shops[1];
			foreach (bool twice in new[] { false, true }) {
				desk.Office.Checks.Clear();
				foreach (var s in shops) { var live = Find(s); live.OpenBalance = live.StatementDue = 0f; }
				shop.OpenBalance = 0f;
				var monday = new GameDate(1960, 3, 7);
				At(monday);
				desk.Office.Checks.Add(new MailedCheck { Id = desk.CheckIdThatBounces("bad-" + twice, twice), StopId = shop.StopId, From = shop.DisplayName, Amount = 80f, State = MailedCheckState.Here });
				float start = desk.Label.cashReserves;
				Check(desk.BankChecks(out message), message);
				start -= desk.ErrandTransit.Fare;
				Dawn(monday.AddDays(1));
				Check(Near(desk.Label.cashReserves, start + 80f), "a bad check counts at first");
				Reload(); shop = Find(shop);
				for (int i = 2; i <= 7; i++) Dawn(monday.AddDays(i));
				Check(Near(desk.Label.cashReserves, start) && desk.ChecksReturned.Count() == 1 && desk.Log.Any(l => l.Contains("NOT SUFFICIENT FUNDS")), "a week later the bank takes it back");
				var bad = desk.ChecksReturned.Single();
				At(monday.AddDays(7));
				Check(desk.RedepositCheck(bad.Id, out message) && desk.BankChecks(out _), "it can be tried again: " + message);
				start -= desk.ErrandTransit.Fare;
				for (int i = 8; i <= 15; i++) Dawn(monday.AddDays(i));
				if (!twice) { Check(Near(desk.Label.cashReserves, start + 80f) && desk.Office.Checks.Count == 0, $"the second time it was good (${desk.Label.cashReserves:N2} against ${start + 80f:N2}; {string.Join("; ", desk.Office.Checks)})"); continue; }
				Check(Near(desk.Label.cashReserves, start) && !desk.RedepositCheck(bad.Id, out message), "bounced twice, the bank won't look at it: " + message);
				Check(desk.ChargeBackCheck(desk.ChecksReturned.Single().Id, out message) && Near(shop.OpenBalance, 80f) && desk.Office.Checks.Count == 0, "they still owe it: " + message);
			}

			GD.Print($"MAIL_CHECKS_PASS checks={checks}");
			GetTree().Quit(0);
		} catch (Exception ex) {
			GD.PrintErr($"MAIL_CHECKS_FAIL after {checks} checks: {ex.Message}\n{ex.StackTrace}");
			GetTree().Quit(1);
		}
	}
}
