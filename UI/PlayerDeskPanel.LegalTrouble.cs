using System;
using System.Linq;
using Godot;

/// <summary>STAFF · LEGAL, the rest of it: the creditors, banned records, suits over your own trade, and whoever does your legal
/// work (Systems/PlayerDesk.LegalScandal.cs, LegalNames.cs, LegalCreditors.cs).</summary>
public partial class PlayerDeskPanel {
	private void DrawCreditors(PlayerDesk desk) {
		var c = desk.Legal.Creditors;
		if (c.Stage == CreditorStage.None) return;
		Section("YOUR CREDITORS");
		OnPaper(FoldedPaperStyle.Make(new Color("f3ebd3"), new Color("a8322a"), 24, 18), () => CreditorsNotice(desk, c), 6);
	}

	private void CreditorsNotice(PlayerDesk desk, CreditorsBook c) {
		Body(c.Stage == CreditorStage.Called ? $"{c.Why}. They want to hear from you by {LocalSceneRoomService.Date(c.AnswerBy).ToHeadlineString()}." : "While this runs, nobody gives you credit and the bank waits its turn.");
		if (c.Stage == CreditorStage.Called) {
			Body(string.Join("\n", c.Claims.Select(x => $"{x.Payee} · {x.What} · ${x.Amount:N2}")) + $"\nIt comes to ${desk.CreditorsOwed:N2}.");
			Body("If you say nothing by then, it's all of it over two years.");
			Do(desk, $"PAY ALL OF IT OVER {PlayerDesk.FullTermMonths} MONTHS (1h)", () => (desk.AnswerCreditors(true, out string m), m));
			if (!c.Asked) {
				Body($"They might take {PlayerDesk.LessOnTheDollar:P0} of it over a year. {PlayerDesk.CheckSummary(desk.CompositionRead())}");
				Do(desk, $"ASK THEM TO TAKE ${desk.CreditorsOwed * PlayerDesk.LessOnTheDollar:N0} (1h)", () => (desk.AnswerCreditors(false, out string m), m));
			}
			return;
		}
		Body($"${c.Remaining:N2} to go of ${c.Agreed:N2}. ${Math.Min(c.Remaining, c.Instalment):N2} goes out {LocalSceneRoomService.Date(c.DueDay).ToHeadlineString()}." +
			(c.Missed > 0 ? "\nYou missed the last one. Miss the next and they take a master, or close you if there isn't one." : ""));
		Do(desk, $"PAY ${Math.Min(c.Remaining, c.Instalment):N2} NOW", () => (desk.PayCreditors(false, out string m), m));
		if (c.Remaining > c.Instalment) Do(desk, $"PAY IT OFF · ${c.Remaining:N2}", () => (desk.PayCreditors(true, out string m), m));
	}

	private void DrawBans(PlayerDesk desk) {
		foreach (var ban in desk.OpenBans.ToList()) {
			string id = ban.RecordId, title = desk.TitleForRecord(id);
			Section("BANNED");
			OnPaper(Slip("ead39a", "8a6a34", 22, 16), () => {
			SlipHead("NOTICE FROM THE STATIONS", new Color("6b3a1c"), "Banned");
			Line($"“{title}”", 22, PaperTheme.Elite);
			Body($"In {desk.BanPlaces(ban)}, since {LocalSceneRoomService.Date(ban.Day).ToHeadlineString()}. {ban.By[..1].ToUpperInvariant()}{ban.By[1..]} complained: {ban.Evidence}.");
			Body("Stand by it and that market stays shut, others may follow, and some kids will want to know what the fuss is about. New words bring the market back and end the talk.");
			Do(desk, "STAND BY IT (20m)", () => (desk.StandByRecord(id, out string m), m));
			Do(desk, $"CHANGE THE WORDS · ${PlayerDesk.CleanVersionCost:F0} (1h)", () => (desk.ChangeRecord(id, out string m), m));
			Do(desk, "PULL IT (10m)", () => (desk.PullBanned(id, out string m), m));
			}, 6);
		}
	}

	private void DrawTradeSuits(PlayerDesk desk) {
		foreach (var (id, region, title, place) in desk.PiratedRecords.ToList()) {
			Section("COUNTERFEITS");
			OnPaper(Slip("f4efda", "a8322a"), () => {
			Body($"Somebody is pressing “{title}” around {place}.");
			if (desk.FederalCounterfeitLaw) Do(desk, "CALL THE FEDERAL MEN (15m)", () => (desk.CallFederalMen(id, region, out string m), m));
			OfficeButton(desk, $"SUE HIM · ${PlayerDesk.SuitFilingFee:F0} (1h)", () => ActSay(() => (desk.SuePirate(id, region, out string m), m)));
			}, 6);
		}
		foreach (var unit in desk.RivalUnits.ToList()) {
			string who = unit.PersonId;
			Section($"ANOTHER {unit.Act.ToUpperInvariant()}");
			OnPaper(Slip("f4efda", "a8322a"), () => {
			Body($"{unit.Person} has been out under the name since {LocalSceneRoomService.Date(unit.Day).ToHeadlineString()}.");
			if (unit.Sued) Body("It's before a judge.");
			else OfficeButton(desk, $"SUE · ${PlayerDesk.SuitFilingFee:F0} (1h)", () => ActSay(() => (desk.SueUnit(who, out string m), m)));
			}, 6);
		}
	}

	private void DrawCounsel(PlayerDesk desk) {
		Section("WHO DOES YOUR LEGAL WORK");
		OnPaper(Slip("fbf6e6", "8c7a55", 26, 18), () => {
		if (desk.HouseCounsel is { } man) Body($"{man.Name} has the folders. What's over the limit comes to you.");
		else if (desk.OnRetainer) Body($"The attorney is on retainer until {LocalSceneRoomService.Date(desk.Legal.RetainerPaidThrough).ToHeadlineString()}. He reads everything first, and answers when you're out.");
		else Body("You do, or an attorney by the job.");
		if (desk.HouseCounsel != null)
			Choices("Settles without you", PlayerDesk.HouseLimits.Select(v => (v <= 0f ? "NOTHING" : $"${v:N0}", Mathf.IsEqualApprox(v, desk.Legal.HouseLimit), (Action)(() => { desk.SetHouseLimit(v, out string m); Say(m, true); }))));
		if (desk.Legal.Retained) Do(desk, "END THE RETAINER", () => (desk.EndRetainer(out string m), m));
		else if (desk.HouseCounsel == null) OfficeButton(desk, $"PUT THE ATTORNEY ON RETAINER · ${desk.RetainerFee:F0} A MONTH (45m)", () => ActSay(() => (desk.SignRetainer(out string m), m)));
		}, 8);
		CrewSlots(desk, "For the legal work", OfficeRole.Legal);
	}
}
