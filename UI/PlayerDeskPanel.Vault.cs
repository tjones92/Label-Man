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
		Heading("THE VAULT", rows.Count == 0 ? "Nothing in it yet." : $"{Plural.Of(rows.Count, "recording")}, {rows.Count(r => r.Departed)} by acts who have left.");
		if (rows.Any(r => r.Departed)) Choices("Show", new (string, bool, Action)[] { ("EVERYTHING", !vaultDepartedOnly, () => vaultDepartedOnly = false), ("ACTS WHO HAVE LEFT", vaultDepartedOnly, () => vaultDepartedOnly = true) });
		foreach (var row in rows.Where(r => !vaultDepartedOnly || r.Departed).Take(60)) {
			string id = row.RecordId;
			Body($"“{row.Title}” · {row.Act}{(row.Departed ? " (gone)" : "")}\n{(row.Issued ? $"{row.Sold:N0} sold" : "Never issued")} · worth about ${row.Worth:N0}" +
				(row.Pledged ? " · pledged to your distributor" : "") + (row.NeedsConsent ? "\nThe contract says you need their consent." : "") + (row.ReturnsNote == null ? "" : "\n" + row.ReturnsNote));
			if (!row.NeedsConsent) continue;
			if (desk.ConsentBlock(id, false) is { } no) { Body(no); continue; }
			Do(desk, "ASK FOR THEIR CONSENT (20m)", () => (desk.AskConsent(id, false, out string m), m));
			if (desk.ConsentBlock(id, true) == null) Do(desk, $"ASK, WITH A CHEQUE FOR ${desk.ConsentCash(id):N0} (20m)", () => (desk.AskConsent(id, true, out string m), m));
		}
		if (rows.Any(r => !r.Issued)) {
			var go = Btn("COUPLE A SINGLE");
			go.Pressed += () => GoToTab(CatalogTab, PageCatalog);
			content.AddChild(go);
		}
		DrawActPapers(desk);
	}

	private void DrawActPapers(PlayerDesk desk) {
		var acts = desk.Label.roster.Where(a => a != null).OrderBy(a => a.stageName, StringComparer.Ordinal).ToList();
		if (acts.Count == 0) return;
		Heading("CONTRACTS IN FORCE");
		foreach (var act in acts) {
			string id = act.artistId;
			var paper = desk.PaperFor(id);
			var lines = new List<string> { $"{act.stageName} · {act.royaltyRate:P1}" };
			lines.AddRange(paper.Struck.Select(l => "· " + PlayerDesk.PrintText(l, true, paper.Guarantee)));
			if (paper.Guarantee > 0f && !paper.Struck.Contains(FinePrint.Guarantee)) lines.Add("· " + PlayerDesk.PrintText(FinePrint.Guarantee, true, paper.Guarantee));
			if (paper.Struck.Count == 0) lines.Add("Your printed form, nothing struck.");
			if (paper.Minors.Count > 0) lines.Add(paper.CourtApproved ? "Signed under twenty-one. The court approved it." : "Signed under twenty-one.");
			if (paper.TrustHeld > 0f) lines.Add($"You hold ${paper.TrustHeld:N2} for them{(paper.TrustDueDay > 0 ? $", due {LocalSceneRoomService.Date(paper.TrustDueDay).ToHeadlineString()}" : " until they're twenty-one")}.");
			Body(string.Join("\n", lines));
			if (desk.CourtBlock(id) == null) Do(desk, $"ASK THE COURT TO APPROVE IT · ${PlayerDesk.CourtFee:F0} (1h)", () => (desk.AskCourt(id, out string m), m));
			if (desk.NameMoveBlock(id) == null) Do(desk, $"LET {act.managerName.ToUpperInvariant()} REPLACE ALL OF THEM (30m)", () => (desk.LetManagerReplaceThem(id, out string m), m));
			if (paper.TrustDueDay > 0 && paper.TrustHeld > 0f) Do(desk, $"PAY THEM THE ${paper.TrustHeld:N2}", () => (desk.PayTrust(id, out string m), m));
			if (paper.Guarantee < PlayerDesk.StoppableGuarantee && desk.Label.homeCityId is "los_angeles" or "san_francisco")
				Do(desk, $"GUARANTEE ${PlayerDesk.StoppableGuarantee:N0} A YEAR (20m)", () => (desk.GuaranteeYear(id, PlayerDesk.StoppableGuarantee, out string m), m));
		}
		foreach (var paper in desk.Legal.ActPapers.Where(p => p.TrustHeld > 0f && p.TrustDueDay > 0 && acts.All(a => a.artistId != p.ArtistId)).ToList()) {
			string id = paper.ArtistId;
			Do(desk, $"PAY {ArtistManager.Instance?.GetArtist(id)?.stageName?.ToUpperInvariant()} THE ${paper.TrustHeld:N2} YOU HOLD", () => (desk.PayTrust(id, out string m), m));
		}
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
