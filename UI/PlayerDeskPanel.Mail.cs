using System;
using System.Linq;
using Godot;

/// <summary>The mail tray: checks to bank, letters to open, a returned check, a test pressing (Systems/PlayerDesk.Mail.cs).</summary>
public partial class PlayerDeskPanel {
	private void MailTray(PlayerDesk desk) {
		if (desk.MailWaiting > 0) OfficeButton(desk, $"THE MAIL · {desk.MailWaiting}", () => OpenMail(desk));
		if (desk.ChecksAtBank > 0f) Body($"At the bank, not counted yet · ${desk.ChecksAtBank:N2}");
		UnionBillLines(desk);
	}

	/// <summary>A business letter as it came out of the envelope: the sender's letterhead, a dateline, the typed body and a
	/// signature, lying on the dimmed desk.</summary>
	private void ReadLetter(PlayerDesk desk, MailLetter letter) {
		var sender = CompetitorManager.Instance?.GetLabel(letter.LabelId);
		var brand = sender != null ? LabelBrand.For(sender) : LabelBrand.Derive(letter.From);
		string city = desk.CityName(sender?.homeCityId);
		var written = LocalSceneRoomService.Date(letter.ArrivesDay - 3);
		if (written.DayOfWeek == DayOfWeek.Sunday) written = written.AddDays(-1);

		var stage = new CanvasLayer { Layer = 60 };
		var root = new Control { MouseFilter = MouseFilterEnum.Stop, Theme = PaperTheme.Build() };
		root.SetAnchorsPreset(LayoutPreset.FullRect);
		stage.AddChild(root);
		var dim = new ColorRect { Color = new Color(0.06f, 0.04f, 0.025f, 0.82f), MouseFilter = MouseFilterEnum.Ignore };
		dim.SetAnchorsPreset(LayoutPreset.FullRect);
		root.AddChild(dim);
		var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
		center.SetAnchorsPreset(LayoutPreset.FullRect);
		root.AddChild(center);
		var column = new VBoxContainer();
		column.AddThemeConstantOverride("separation", 16);
		center.AddChild(column);

		// Letter paper is whiter and taller than the office's own cards.
		var paper = PaperStyleBox.Sheet(new Color("f7f2e4"), 56, 38, 34, PaperTheme.Edge).Decorated(false, false, 7);
		paper.BorderWidth = 1; paper.Radius = 1; paper.ShadowAlpha = 0.6f;
		var sheet = new PanelContainer { CustomMinimumSize = new Vector2(600, 660), Rotation = 0.008f };
		sheet.AddThemeStyleboxOverride("panel", paper);
		sheet.Resized += () => sheet.PivotOffset = sheet.Size / 2f;
		column.AddChild(sheet);
		var page = new VBoxContainer();
		page.AddThemeConstantOverride("separation", 14);
		sheet.AddChild(page);
		void Typed(string text, HorizontalAlignment align = HorizontalAlignment.Left) =>
			page.AddChild(StageLabel(text, PaperTheme.Typed, 15, PaperTheme.Ink, true, align));

		page.AddChild(LabelCrest.Letterhead(brand, CompositionCatalogService.Billed(letter.From), 48, 30, 400f));
		if (city != null) page.AddChild(StageLabel(city.ToUpperInvariant(), PaperTheme.Print, 12, brand.Pair.Ink, false, HorizontalAlignment.Center));
		Typed(written.ToHeadlineString(), HorizontalAlignment.Right);
		Typed($"{desk.Label.labelName}\n{desk.CityName(desk.Label.homeCityId)}");
		if (letter.Subject != null) Typed($"Re:  \"{letter.Subject}\"");
		Typed("Gentlemen:");
		foreach (string paragraph in letter.Body is { Count: > 0 } ? letter.Body : new() { letter.Text }) Typed(paragraph);
		page.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });
		Typed("Very truly yours,");
		page.AddChild(StageLabel(PlayerDesk.LetterInitials(letter.LabelId ?? letter.From), PaperTheme.Lettering(LetteringStyle.Script), 40, new Color("2a3a6b"), false));
		Typed($"{letter.Department ?? "Artists & Repertoire"}\n{CompositionCatalogService.Billed(letter.From)}");

		var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
		var file = new Button {
			Text = "PUT IT IN THE FILE", CustomMinimumSize = new Vector2(260, 44), ThemeTypeVariation = PaperTheme.Primary, ShortcutInTooltip = false,
			Shortcut = new Shortcut { Events = new Godot.Collections.Array { new InputEventKey { Keycode = Key.Escape } } }
		};
		file.Pressed += () => stage.QueueFree();
		buttons.AddChild(file);
		column.AddChild(buttons);
		AddChild(stage);
		file.GrabFocus();
		if (StageAnimates) OfficeFoley.Play(this, "paper");
	}

	private void OpenMail(PlayerDesk desk) {
		var tray = PaperModal.Open(this, "THE MAIL", 720);
		void Row(string text, params (string Label, Action Do)[] actions) {
			var row = new HBoxContainer();
			row.AddThemeConstantOverride("separation", 10);
			var line = tray.AddText(text);
			tray.Body.RemoveChild(line);
			row.AddChild(line);
			foreach (var (label, act) in actions) {
				var button = new Button { Text = label, CustomMinimumSize = new Vector2(0, 34), SizeFlagsVertical = SizeFlags.ShrinkCenter };
				button.Pressed += () => { tray.Close(); act(); };
				row.AddChild(button);
			}
			tray.Body.AddChild(row);
		}
		void Slip(MailedCheck check) => tray.Body.AddChild(new MailedCheckSlip().Set(check, desk.CheckTown(check), desk.Label.labelName));
		void Answer((bool Ok, string Message) result) { Say(result.Message, result.Ok); Refresh(); if (result.Ok && desk.MailWaiting > 0) OpenMail(desk); }

		foreach (var order in desk.TestPressings().ToList())
			Row($"A flat square mailer from the plant. Test pressing, \"{desk.TitleForRecord(order.RecordId)}\".", ("PLAY OR ANSWER", () => OpenTestPressing(desk, order.RecordId)));
		foreach (var letter in desk.UnopenedLetters.ToList())
			Row(CompositionCatalogService.Billed($"A letter from {letter.From}."), ("OPEN IT", () => {
				desk.OpenLetter(letter);
				Refresh();
				ReadLetter(desk, letter);
			}));
		foreach (var bad in desk.ChecksReturned.ToList()) {
			Slip(bad);
			(string, Action) charge = ("PUT IT ON THEIR ACCOUNT", () => Answer((desk.ChargeBackCheck(bad.Id, out string m), m)));
			if (bad.Deposits > 1) Row("The bank has sent it back twice.", charge);
			else Row("The bank sent it back.", ("TRY IT AGAIN", () => Answer((desk.RedepositCheck(bad.Id, out string m), m))), charge);
		}
		var checks = desk.ChecksHere.ToList();
		foreach (var check in checks) Slip(check);

		tray.AddButton("LEAVE IT", null);
		if (checks.Count == 0) return;
		string blocked = desk.BankBlocked();
		if (blocked != null) tray.AddText(blocked);
		else tray.AddText("The money counts the next business day.");
		var (minutes, fare) = desk.ErrandTransit;
		var bank = tray.AddButton($"BANK {(checks.Count == 1 ? "IT" : $"ALL {checks.Count}")} · ${checks.Sum(c => c.Amount):N2} · {PlayerDesk.BankTripMinutes + minutes}m{(fare > 0f ? $" · ${fare:F2} fare" : "")}",
			() => Act(() => { bool ok = desk.BankChecks(out string m); Say(m, ok); return ok; }), PaperModal.ButtonKind.Primary);
		bank.Disabled = blocked != null;
	}
}
