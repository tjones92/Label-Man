using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>STAFF · VAULT: every recording the label controls and the paper it was made under; and the small lines on the
/// contract page (Systems/PlayerDesk.LegalPaper.cs).</summary>
public partial class PlayerDeskPanel {
	private bool vaultDepartedOnly;

	private void DrawVault(PlayerDesk desk) {
		var rows = desk.Vault();
		Section("THE VAULT", rows.Count == 0 ? "The shelves are empty. Every tape you record is kept here." : $"{Plural.Of(rows.Count, "recording")}, {rows.Count(r => r.Departed)} by acts who have left.");
		if (rows.Any(r => r.Departed)) Choices("Show", new (string, bool, Action)[] { ("Everything", !vaultDepartedOnly, () => vaultDepartedOnly = false), ("Acts who have left", vaultDepartedOnly, () => vaultDepartedOnly = true) });
		else vaultDepartedOnly = false;
		var shown = rows.Where(r => !vaultDepartedOnly || r.Departed).ToList();
		var bay = new PanelContainer { Name = "VaultShelves", SizeFlagsHorizontal = SizeFlags.ExpandFill };
		bay.AddThemeStyleboxOverride("panel", VaultShelving.Bay());
		content.AddChild(bay);
		if (shown.Count == 0) VaultShelving.Shelves(SideBySide(3, () => content.AddChild(new Control { CustomMinimumSize = new Vector2(0, 90), MouseFilter = MouseFilterEnum.Ignore }), 30, bay));
		else VaultShelving.Shelves(SideBySide(3, () => { foreach (var row in shown.Take(60)) TapeBox(desk, row); }, 30, bay));
		if (shown.Count > 60) Line($"And {shown.Count - 60} more in the back.");
		if (rows.Any(r => !r.Issued)) {
			var go = Btn("COUPLE A SINGLE");
			go.Pressed += () => GoToTab(CatalogTab, PageCatalog);
			content.AddChild(go);
		}
		DrawActPapers(desk);
	}

	private void TapeBox(PlayerDesk desk, VaultRow row) {
		string id = row.RecordId;
		var box = OnPaper(TapeBoxStyle.Make(id), () => {
			Line($"“{row.Title}”", 18, PaperTheme.Elite);
			Line(row.Act + (row.Departed ? " (gone)" : ""), 15);
			content.AddChild(PosterRule(new Color("8a7048", .5f), 2));
			Line($"{(row.Issued ? $"{row.Sold:N0} sold. " : "")}Worth about ${row.Worth:N0}.", 14);
			if (row.ReturnsNote != null) Line(row.ReturnsNote, 15, PaperTheme.SerifItalic);
			if (!row.Issued || row.Pledged) {
				var stamps = CardRow(content);
				if (!row.Issued) stamps.AddChild(new RubberStamp().Set("Never issued", RubberStamp.Blue, -.05f, 12));
				if (row.Pledged) {
					var pledged = new RubberStamp().Set("Pledged", RubberStamp.Red, .04f, 12);
					pledged.MouseFilter = MouseFilterEnum.Pass; pledged.TooltipText = "Pledged to your distributor.";
					stamps.AddChild(pledged);
				}
			}
			if (!row.NeedsConsent) return;
			Line("The contract says you need their consent.", 15, PaperTheme.SerifItalic, Rust);
			if (desk.ConsentBlock(id, false) is { } no) { Line(no, 14); return; }
			SlipDo(desk, "ASK FOR THEIR CONSENT (20m)", () => (desk.AskConsent(id, false, out string m), m));
			if (desk.ConsentBlock(id, true) == null) SlipDo(desk, $"ASK, WITH A CHEQUE FOR ${desk.ConsentCash(id):N0} (20m)", () => (desk.AskConsent(id, true, out string m), m));
		});
		box.SizeFlagsVertical = SizeFlags.ShrinkEnd;   // a box stands on its shelf
	}

	private string unfoldedContract;

	/// <summary>The acts' contracts in their blue covers, folded for the drawer. One lies open below them.</summary>
	private void DrawActPapers(PlayerDesk desk) {
		var acts = desk.Label.roster.Where(a => a != null).OrderBy(a => a.stageName, StringComparer.Ordinal).ToList();
		var gone = desk.Legal.ActPapers.Where(p => p.TrustHeld > 0f && p.TrustDueDay > 0 && acts.All(a => a.artistId != p.ArtistId)).ToList();
		if (acts.Count == 0 && gone.Count == 0) return;
		Section("CONTRACTS IN FORCE", acts.Count > 1 ? "Pick one up to unfold it." : null);
		if (acts.Count > 0) {
			var open = acts.FirstOrDefault(a => a.artistId == unfoldedContract) ?? acts.FirstOrDefault(a => desk.PaperFor(a.artistId).TrustDueDay > 0) ?? acts[0];
			if (acts.Count > 1) SideBySide(3, () => {
				foreach (var act in acts) {
					string id = act.artistId;
					var paper = desk.PaperFor(id);
					bool lying = act == open;
					var docket = OnPaper(FoldedPaperStyle.Make(new Color(lying ? "bccbd3" : "91abba"), new Color("4a6272"), 16, 12), () => {
						SlipHead("AGREEMENT WITH", new Color("23364f"), paper.TrustHeld > 0f && paper.TrustDueDay > 0 ? "Money due" : null);
						Line(act.stageName, 18, PaperTheme.Elite);
						Line($"{act.royaltyRate:P1}{(paper.Struck.Count > 0 ? $", {Plural.Of(paper.Struck.Count, "line")} struck" : "")}", 14);
					});
					docket.SizeFlagsVertical = SizeFlags.Fill;
					if (!lying) FaceButton(docket, "Contract_" + id, $"Unfold {act.stageName}'s contract.", () => { unfoldedContract = id; RefreshKeepingScroll(); });
				}
			});
			OnPaper(FoldedPaperStyle.Make(new Color("f3ebd3"), new Color("4a6272"), 26, 20), () => UnfoldedContract(desk, open), 6).Name = "OpenContract";
		}
		foreach (var paper in gone) {
			string id = paper.ArtistId;
			Do(desk, $"PAY {ArtistManager.Instance?.GetArtist(id)?.stageName?.ToUpperInvariant()} THE ${paper.TrustHeld:N2} YOU HOLD", () => (desk.PayTrust(id, out string m), m));
		}
	}

	private void UnfoldedContract(PlayerDesk desk, SimulatedArtist act) {
		string id = act.artistId;
		var paper = desk.PaperFor(id);
		Line($"Agreement between {desk.Label.labelName} and {act.stageName}", 20, PaperTheme.SerifBold);
		Line($"Royalty {act.royaltyRate:P1}.", 16);
		foreach (var struck in paper.Struck) Line(PlayerDesk.PrintText(struck, true, paper.Guarantee), 17, PaperTheme.Serif);
		if (paper.Guarantee > 0f && !paper.Struck.Contains(FinePrint.Guarantee)) Line(PlayerDesk.PrintText(FinePrint.Guarantee, true, paper.Guarantee), 17, PaperTheme.Serif);
		if (paper.Struck.Count == 0) Line("Your printed form, nothing struck.", 17, PaperTheme.SerifItalic);
		if (paper.Minors.Count > 0) Line(paper.CourtApproved ? "Signed under twenty-one. The court approved it." : "Signed under twenty-one.", 16);
		if (paper.TrustHeld > 0f) Line($"You hold ${paper.TrustHeld:N2} for them{(paper.TrustDueDay > 0 ? $", due {LocalSceneRoomService.Date(paper.TrustDueDay).ToHeadlineString()}" : " until they're twenty-one")}.", 16);
		if (desk.CourtBlock(id) == null) Do(desk, $"ASK THE COURT TO APPROVE IT · ${PlayerDesk.CourtFee:F0} (1h)", () => (desk.AskCourt(id, out string m), m));
		if (desk.NameMoveBlock(id) == null) Do(desk, $"LET {act.managerName.ToUpperInvariant()} REPLACE ALL OF THEM (30m)", () => (desk.LetManagerReplaceThem(id, out string m), m));
		if (paper.TrustDueDay > 0 && paper.TrustHeld > 0f) Do(desk, $"PAY THEM THE ${paper.TrustHeld:N2}", () => (desk.PayTrust(id, out string m), m));
		if (paper.Guarantee < PlayerDesk.StoppableGuarantee && desk.Label.homeCityId is "los_angeles" or "san_francisco")
			Do(desk, $"GUARANTEE ${PlayerDesk.StoppableGuarantee:N0} A YEAR (20m)", () => (desk.GuaranteeYear(id, PlayerDesk.StoppableGuarantee, out string m), m));
	}

	/// <summary>The small lines on the contract about to be tabled. With no manager they're the label's and nobody reads them.</summary>
	private void DrawFinePrint(SimulatedArtist act) {
		var desk = PlayerDesk.Instance;
		if (desk?.Label == null || act == null) return;
		var strikes = PlayerDesk.ManagerStrikes(act);
		if (desk.MinorNote(act) is { } young) Body(young);
		if (strikes.Count == 0) {
			Body("The rest is your printed form.");
		} else {
			Heading("THE SMALL PRINT", $"{(string.IsNullOrEmpty(act.managerName) ? "The manager" : act.managerName)} has been through your form with a pen.");
			foreach (var line in strikes) {
				var which = line;
				bool back = desk.LinePutBack(act.artistId, line);
				Body($"{PlayerDesk.PrintName(line)}\n“{PlayerDesk.PrintText(line, !back)}”");
				var toggle = Btn(back ? "LET THEIRS STAND" : "PUT YOURS BACK");
				toggle.TooltipText = $"Your form says: “{PlayerDesk.PrintText(line, false)}” Insisting on it will cost you somewhere else in the deal.";
				toggle.Pressed += () => { desk.ToggleLine(act, which); Refresh(); };
				content.AddChild(toggle);
			}
		}
		var read = Btn("READ YOUR WHOLE FORM");
		read.Pressed += () => {
			var sheet = PaperModal.Open(this, "THE PRINTED FORM", 720);
			foreach (FinePrint line in Enum.GetValues<FinePrint>()) sheet.AddText($"{PlayerDesk.PrintName(line).ToUpperInvariant()}\n{PlayerDesk.PrintText(line, strikes.Contains(line) && !desk.LinePutBack(act.artistId, line))}");
			sheet.AddKey(Key.L, "PUT IT DOWN", null);
		};
		content.AddChild(read);
	}
}
