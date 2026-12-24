using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>STAFF · BASKETS: In, For signature and Out, the signing sheets behind them, and the call in from the road
/// (Systems/PlayerDesk.Baskets.cs, PlayerDesk.CallIn.cs). Every sheet can be worked from the keyboard.</summary>
public partial class PlayerDeskPanel {
	private bool basketsPlain;

	private void OpenBaskets() {
		staffView = StaffView.Baskets;
		GoToTab(StaffTab, PageStaff);
		RestoreScroll(0);
	}

	private void BasketButton(PlayerDesk desk) {
		int waiting = desk.PapersForSignature;
		OfficeButton(desk, waiting > 0 ? $"THE BASKETS · {waiting} FOR SIGNATURE" : "THE BASKETS", OpenBaskets, atHome: false);
	}

	private static string DueText(PlayerDesk desk, DeskPaper paper) {
		if (paper.Due is not int due) return null;
		int day = due / 1440, minute = due % 1440;
		string when = day == desk.SceneDay ? "today" : LocalSceneRoomService.Date(day).ToHeadlineString();
		if (minute > 0) when = $"{PlayerDesk.ClockText(minute)} {when}";
		return (paper.Kind == DeskPaperKind.Shipment ? "arrives " : "by ") + when;
	}

	private void DrawBaskets(PlayerDesk desk) {
		Heading("WIRE BASKETS");
		Body(desk.PostingNote());
		DrawCallIn(desk);

		var papers = desk.DeskBaskets();
		var batch = desk.RoutineBatch();
		if (batch.Count > 0 && desk.AtOfficeDesk) {
			var sign = Primary($"[S]  SIGN THE ROUTINE PAPERS · {batch.Count} · {PlayerDesk.BatchSignMinutes}m");
			sign.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
			sign.Shortcut = PaperModal.KeyShortcut(Key.S);
			sign.Pressed += () => OpenBatch(desk);
			content.AddChild(sign);
		}

		int number = 0;
		foreach (var (tray, title, empty) in new[] {
				(DeskTray.In, "IN", "Nothing has come in."),
				(DeskTray.ForSignature, "FOR SIGNATURE", "Nothing needs your name."),
				(DeskTray.Out, "OUT", "Nothing is out.") }) {
			var held = papers.Where(p => p.Tray == tray).ToList();
			Container into = content;
			if (basketsPlain) Heading(title);
			else into = BasketTray(title);
			if (held.Count == 0) { Body(empty, into); continue; }
			foreach (var paper in held) {
				string due = DueText(desk, paper);
				if (basketsPlain && tray != DeskTray.ForSignature) {
					Body($"{CompositionCatalogService.Billed(paper.Title)}{(due == null ? "" : $" · {due}")}\n{paper.Detail}", into);
					continue;
				}
				var item = paper;
				int digit = tray == DeskTray.ForSignature && number < 9 ? ++number : 0;
				var button = Btn($"{(digit > 0 ? $"[{digit}]  " : "")}{CompositionCatalogService.Billed(paper.Title)}{(due == null ? "" : $" · {due}")}");
				button.AutowrapMode = TextServer.AutowrapMode.WordSmart;
				button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
				button.Alignment = HorizontalAlignment.Left;
				if (digit > 0) button.Shortcut = PaperModal.KeyShortcut(Key.Key0 + digit);
				button.Pressed += () => OpenDeskPaper(desk, item);
				into.AddChild(button);
				if (basketsPlain) Body(paper.Detail, into);
			}
		}
		// Kept for anyone who reads better without the furniture.
		var plain = Btn(basketsPlain ? "SHOW THE TRAYS" : "PLAIN TEXT");
		plain.ThemeTypeVariation = PaperTheme.Pencil;
		plain.AddThemeFontSizeOverride("font_size", 13);
		plain.Pressed += () => { basketsPlain = !basketsPlain; RefreshKeepingScroll(); };
		content.AddChild(plain);
	}

	/// <summary>One wire tray with its card on the front.</summary>
	private VBoxContainer BasketTray(string title) {
		var tray = new PanelContainer();
		var paper = PaperStyleBox.Sheet(new Color("e4d3a8"), 16, 10, 3, new Color("6f5732"));
		paper.Stack = true;
		tray.AddThemeStyleboxOverride("panel", paper);
		content.AddChild(tray);
		var inside = new VBoxContainer();
		tray.AddChild(inside);
		PersonnelLine(inside, title, PaperTheme.SansBold, 15, PaperTheme.Rust);
		return inside;
	}

	private void OpenBatch(PlayerDesk desk) {
		var batch = desk.RoutineBatch();
		if (batch.Count == 0) return;
		var sheet = PaperModal.Open(this, "ROUTINE PAPERS", 700);
		foreach (var paper in batch) {
			string due = DueText(desk, paper);
			sheet.AddText($"{paper.Title}\n{paper.Detail}{(due == null ? "" : $" Due {due}.")}");
		}
		float cost = desk.BatchCost(batch);
		sheet.AddText($"{PlayerDesk.BatchSignMinutes} minutes for the lot" + (cost > 0f ? $" · ${cost:F2} in fees and postage." : "."));
		sheet.AddKey(Key.S, "SIGN THEM ALL", () => Act(() => {
			bool ok = desk.SignRoutineBatch(out string message);
			Say(message, ok);
			return ok;
		}), PaperModal.ButtonKind.Primary);
		sheet.AddKey(Key.L, "LEAVE FOR LATER", null);
	}

	private void Answer(PaperModal sheet, Key key, string title, Func<(bool, string)> act, PaperModal.ButtonKind kind = PaperModal.ButtonKind.Secondary) =>
		sheet.AddKey(key, title, () => Act(() => {
			var (ok, message) = act();
			Say(message, ok);
			return ok;
		}), kind);

	private void OpenDeskPaper(PlayerDesk desk, DeskPaper paper) {
		if (paper.Kind == DeskPaperKind.Proof) {
			if (desk.OfficeProofs.FirstOrDefault(p => p.Id == paper.Key) is { } proof) OpenProofSheet(desk, proof);
			return;
		}
		if (paper.Kind == DeskPaperKind.ShortPayment) {
			if (desk.Office.ShortPayments.FirstOrDefault(p => p.Id == paper.Key) is { } shortfall) OpenShortPayment(desk, shortfall);
			return;
		}
		if (paper.Kind == DeskPaperKind.Matter) { OpenFolder(desk, int.Parse(paper.Key)); return; }
		if (paper.Kind == DeskPaperKind.AuthorityCard) { OpenAuthorityCard(desk); return; }
		var sheet = PaperModal.Open(this, paper.Title, 640);
		sheet.AddText(paper.Detail);
		if (DueText(desk, paper) is { } due) sheet.AddText($"Due {due}.");
		bool here = desk.AtOfficeDesk;
		switch (paper.Kind) {
			case DeskPaperKind.ShipOrder when here:
				if (paper.Routine) sheet.AddKey(Key.S, "SIGN THE ROUTINE PAPERS", () => OpenBatch(desk), PaperModal.ButtonKind.Primary);
				else Answer(sheet, Key.S, $"SIGN THE ORDER ({PlayerDesk.ExceptionSignMinutes}m)",
					() => (desk.SignOrderException(paper.Key, out string m), m), PaperModal.ButtonKind.Primary);
				if (desk.OrderForKey(paper.Key) is { } order)
					sheet.AddKey(Key.O, "OPEN THE DELIVERY ORDER", () => OpenShippingOrder(desk, order, desk.ShipmentShopName(order.StopId)));
				Answer(sheet, Key.D, "DECLINE THE ORDER", () => (desk.DeclineOrder(paper.Key, out string m), m), PaperModal.ButtonKind.Danger);
				break;
			case DeskPaperKind.SongPacket when here:
				sheet.AddKey(Key.S, "SIGN THE ROUTINE PAPERS", () => OpenBatch(desk), PaperModal.ButtonKind.Primary);
				break;
			case DeskPaperKind.Renewal when here && desk.RenewalPaper is { Signed: false } renewal:
				sheet.AddText($"{renewal.MarginSkim:P0} to them · {renewal.TermWeeks} weeks" +
					(desk.Label.activeDeal is { } deal ? $"\nThe paper in force takes {deal.marginSkim:P0}." : ""));
				Answer(sheet, Key.S, "SIGN THEIR NEW PAPER (15m)", () => (desk.SignRenewal(out string m), m), PaperModal.ButtonKind.Primary);
				if (desk.DistributorCallBlocked() == null)
					Answer(sheet, Key.R, $"SEND IT BACK · ASK FOR THE OLD TERMS (${desk.DistributorCallToll:F2})", () => (desk.AskForOldTerms(out string m), m));
				break;
			case DeskPaperKind.Claim when here && int.TryParse(paper.Key, out int claim):
				Answer(sheet, Key.S, "SIGN AND FILE THE CLAIM (10m)", () => (desk.FileTransitClaim(claim, out string m), m), PaperModal.ButtonKind.Primary);
				if (desk.SecretaryCanDoBooks)
					Answer(sheet, Key.H, $"HAVE {desk.OfficeEmployee.Person.Name.ToUpperInvariant()} FILE IT", () => (desk.SecretaryFileClaim(claim, out string m), m));
				break;
			case DeskPaperKind.PickTicket when here && int.TryParse(paper.Key, out int ticket):
				Answer(sheet, Key.P, "PULL THE TICKET", () => (desk.PullPickTicket(ticket, out string m), m));
				break;
			case DeskPaperKind.Introduction:
				Answer(sheet, Key.S, "YES, INTRODUCE ME", () => (desk.AnswerIntroduction(paper.Key, true, out string m), m), PaperModal.ButtonKind.Primary);
				Answer(sheet, Key.D, "NO, THANK YOU", () => (desk.AnswerIntroduction(paper.Key, false, out string m), m));
				break;
			case DeskPaperKind.Terms when here:
				Answer(sheet, Key.S, $"SIGN AND SEND ({PlayerDesk.ExceptionSignMinutes}m)", () => (desk.SignTerms(paper.Key, true, out string m), m), PaperModal.ButtonKind.Primary);
				Answer(sheet, Key.D, "TEAR IT UP", () => (desk.SignTerms(paper.Key, false, out string m), m));
				break;
			case DeskPaperKind.Slip:
				sheet.AddKey(Key.F, "FILE THE SLIP", () => {
					if (desk.AtHome) desk.FileSecretarySlip(paper.Key);
					else Say("The slip is at the office.", false);
					RefreshKeepingScroll();
				});
				sheet.AddKey(Key.T, "GO TO THE TELEPHONE", () => GoToTab(StaffTab, () => { OfficeBody(true); PhoneSection(desk); }));
				break;
		}
		if (!here && paper.Tray == DeskTray.ForSignature) sheet.AddText("It needs your name in ink, at your own desk.");
		sheet.AddKey(Key.L, "LEAVE FOR LATER", null);
	}

	/// <summary>What the front desk may do without asking, and the week's ceiling for expenses.</summary>
	private void OpenAuthorityCard(PlayerDesk desk) {
		if (desk.OfficeEmployee is not { } employee) return;
		var sheet = PaperModal.Open(this, "AUTHORITY CARD", 640);
		sheet.AddText($"{employee.Person.Name}, {desk.OfficeJobTitle(employee).ToLowerInvariant()}. Tick what may be done without asking you. " +
			"Nothing here lets anybody sign a contract or write a check.");
		var boxes = new List<(OfficeAuthority Power, CheckBox Box)>();
		foreach (var power in Enum.GetValues<OfficeAuthority>()) {
			if (power == OfficeAuthority.Relief && !desk.OfficeManagerOnStaff) continue;
			var box = new CheckBox { Text = PlayerDesk.AuthorityTitle(power), ButtonPressed = employee.Authority?.Contains(power) == true,
				AutowrapMode = TextServer.AutowrapMode.WordSmart };
			foreach (var state in new[] { "font_color", "font_pressed_color", "font_hover_color", "font_hover_pressed_color", "font_focus_color" })
				box.AddThemeColorOverride(state, PaperTheme.Ink);
			sheet.Body.AddChild(box);
			boxes.Add((power, box));
		}
		sheet.AddText("Expense ceiling, a week. A messenger comes out of it.");
		var ceiling = new OptionButton();
		foreach (float amount in PlayerDesk.ExpenseCeilings) ceiling.AddItem(amount == 0f ? "Nothing" : $"${amount:F0}");
		ceiling.Selected = Math.Max(0, Array.IndexOf(PlayerDesk.ExpenseCeilings, employee.ExpenseLimit));
		sheet.Body.AddChild(ceiling);
		if (desk.AtOfficeDesk) Answer(sheet, Key.S, $"COUNTERSIGN THE CARD ({PlayerDesk.ExceptionSignMinutes}m)", () => (desk.SignAuthorityCard(
			boxes.Where(b => b.Box.ButtonPressed).Select(b => b.Power).ToList(), PlayerDesk.ExpenseCeilings[ceiling.Selected], out string m), m),
			PaperModal.ButtonKind.Primary);
		else sheet.AddText("It needs your name in ink, at your own desk.");
		sheet.AddKey(Key.L, "LEAVE FOR LATER", null);
	}

	/// <summary>The printer's proof with the signed split clipped to it, so the two can be read against each other.</summary>
	private void OpenProofSheet(PlayerDesk desk, OfficeLabelProof proof) {
		var sheet = PaperModal.Open(this, "LABEL COPY · PLANT CARBON", 700);
		sheet.AddText($"Revision {proof.Revision} · prepared by {proof.Preparer} · {LocalSceneRoomService.Date(proof.Day).ToHeadlineString()}");
		sheet.AddText($"THE PRINTER'S PROOF\nA · {proof.ATitle}\nB · {proof.BTitle}\nB side written by · {proof.PrintedCredit ?? proof.WriterCredit ?? "not filled in"}");
		sheet.AddText($"THE SIGNED SPLIT\n{proof.BTitle} · {proof.WriterCredit ?? "awaiting writer confirmation"}");
		sheet.AddText($"{proof.Quantity:N0} copies · ${proof.PressCost:F2} already committed · to the printer by {PlayerDesk.ClockText(proof.Cutoff)}");
		bool retyping = proof.ReadyMinute > desk.NowMinute;
		bool open = !proof.Returned && !proof.ReceivedMinute.HasValue && !proof.CourierArrives.HasValue && proof.Day == desk.SceneDay;
		if (open && retyping) sheet.AddText($"Being retyped. Ready at {PlayerDesk.ClockText(proof.ReadyMinute.Value)}.");
		else if (open && desk.AtOfficeDesk) {
			if (!proof.SignedMinute.HasValue) {
				if (proof.PrintedCredit != null) Answer(sheet, Key.C, "WRITE IN THE SPLIT AND INITIAL (5m)",
					() => (desk.SignOfficeProof(proof.Id, out string m, correct: true), m), PaperModal.ButtonKind.Primary);
				Answer(sheet, Key.S, proof.PrintedCredit != null ? "INITIAL IT AS PRINTED (5m)" : "INITIAL THE REVISION (5m)",
					() => (desk.SignOfficeProof(proof.Id, out string m), m),
					proof.PrintedCredit != null ? PaperModal.ButtonKind.Secondary : PaperModal.ButtonKind.Primary);
				if (desk.OfficeStaffOnDuty) Answer(sheet, Key.R, $"RETURN FOR CORRECTION ({PlayerDesk.ProofRetypeMinutes}m retype)",
					() => (desk.ReturnOfficeProof(proof.Id, out string m), m));
			} else {
				Answer(sheet, Key.S, "TAKE IT TO THE PRINTER (15m)", () => (desk.DeliverOfficeProof(proof.Id, out string m), m), PaperModal.ButtonKind.Primary);
				Answer(sheet, Key.M, $"SEND A MESSENGER (${PlayerDesk.MessengerFee:F2})", () => (desk.SendProofByMessenger(proof.Id, out string m), m));
			}
			Answer(sheet, Key.H, "HOLD THE JOB", () => (desk.HoldOfficeProof(proof.Id, out string m), m), PaperModal.ButtonKind.Danger);
		} else if (open && desk.BringProofBlocked(proof.Id) == null) {
			if (proof.PrintedCredit != null) Answer(sheet, Key.C, $"MESSENGER BRINGS IT · CORRECT AND INITIAL (${2 * PlayerDesk.MessengerFee:F2})",
				() => (desk.BringProofToOwner(proof.Id, true, out string m), m), PaperModal.ButtonKind.Primary);
			Answer(sheet, Key.S, $"MESSENGER BRINGS IT · INITIAL IT (${2 * PlayerDesk.MessengerFee:F2})", () => (desk.BringProofToOwner(proof.Id, false, out string m), m));
		} else if (open && proof.SignedMinute.HasValue && desk.OnTheLineToTheOffice) {
			Answer(sheet, Key.M, $"SEND IT BY MESSENGER (${PlayerDesk.MessengerFee:F2})", () => (desk.CallInMessenger(proof.Id, out string m), m));
		} else if (open) sheet.AddText("It needs your initials in ink. There's no signing it over the telephone.");
		sheet.AddKey(Key.L, open ? "LEAVE FOR LATER" : "CLOSE", null);
	}

	/// <summary>Away from the desk: ring the office and give routine instructions.</summary>
	private void DrawCallIn(PlayerDesk desk) {
		if (desk.AtOfficeDesk || desk.OfficeEmployee == null) return;
		Heading("CALL THE OFFICE");
		if (!desk.OnTheLineToTheOffice) {
			string blocked = desk.CallInBlocked();
			if (blocked != null) { Body(blocked); return; }
			OfficeButton(desk, $"RING THE OFFICE · {PlayerDesk.CallInMinutes}m · ${desk.CallInCost:F2}", () => Act(() => {
				bool ok = desk.RingTheOffice(out string message);
				Say(message, ok);
				return ok;
			}), atHome: false);
			return;
		}
		var employee = desk.OfficeEmployee;
		Body($"{employee.Person.Name} is on the line. Routine instructions only: nothing gets signed over the telephone.");
		void Say_(string title, Func<(bool, string)> act) => OfficeButton(desk, title, () => Act(() => {
			var (ok, message) = act();
			Say(message, ok);
			return ok;
		}), atHome: false);
		foreach (var paper in desk.RoutineBatch().Where(p => p.Kind == DeskPaperKind.ShipOrder))
			Say_($"SEND IT OUT · {paper.Title.ToUpperInvariant()}", () => (desk.CallInRelease(paper.Key, out string m), m));
		foreach (var proof in desk.OfficeProofs.Where(p => p.Day == desk.SceneDay && p.SignedMinute.HasValue && !p.ReceivedMinute.HasValue &&
				!p.Returned && !p.CourierArrives.HasValue))
			Say_($"SEND A MESSENGER WITH THE SIGNED PROOF · ${PlayerDesk.MessengerFee:F2}", () => (desk.CallInMessenger(proof.Id, out string m), m));
		if (employee.Person.Shift != OfficeShift.Legacy) {
			Say_(employee.MailingFirst ? "TELEPHONES AND REORDERS FIRST" : "THE MAIL FIRST",
				() => (desk.CallInInstructions(!employee.MailingFirst, employee.AllowExtra, out string m), m));
			Say_(employee.AllowExtra ? "NO MORE OVERTIME" : "STAY LATE FOR THE MAIL",
				() => (desk.CallInInstructions(employee.MailingFirst, !employee.AllowExtra, out string m), m));
		}
		if (desk.OfficePlantCallTitle is string plant)
			Say_($"ASK THE PLANT ABOUT {plant.ToUpperInvariant()}", () => (desk.CallInPlantCall(out string m), m));
	}
}
