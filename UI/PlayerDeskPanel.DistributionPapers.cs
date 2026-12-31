using Godot;

/// <summary>The distributor's new paper, once its letter has been opened (Systems/PlayerDesk.DistributionPapers.cs).</summary>
public partial class PlayerDeskPanel {
	internal void OpenDistributionDealsForChecks() { distributionPage = DistributionPage.Deals; OpenAtTab("DISTRIBUTION"); }

	private void DrawRenewalPaper(PlayerDesk desk, string distributor) {
		if (desk.RenewalPaper is not { } paper) return;
		string last = LocalSceneRoomService.Date(paper.LastDay).ToHeadlineString();
		SlipHead("NEW PAPER", new Color("23364f"), paper.Signed ? "Signed" : null, RubberStamp.Blue);
		if (paper.Outgrown) { Body($"The agreement ends {last}, and {distributor} won't be sending new paper."); return; }
		if (paper.Signed) { Body($"The new paper is signed: {paper.MarginSkim:P0} to them, {paper.TermWeeks} weeks from {last}."); return; }
		Body($"New paper from {distributor}: {paper.MarginSkim:P0} to them, {paper.TermWeeks} weeks" +
			(desk.RenewalIsHarder && paper.ReachGranted < desk.Label.activeDeal.reachGranted ? ", and fewer shops than now" : "") +
			$". Signed by {last}, it takes over that day. Unsigned, the agreement ends, they stop carrying your records, and you keep about half the shops they opened for you.");
		if (paper.BuyOut > 0f) Body($"Or they would buy the whole label for ${paper.BuyOut:N0}.");
		var row = FootButtons();
		var sign = Btn($"SIGN THE NEW PAPER ({PlayerDesk.RenewalPaperMinutes}m)");
		sign.CustomMinimumSize = new Vector2(220, 40);
		sign.Pressed += () => Act(() => { bool ok = desk.SignRenewal(out string m); Say(m, ok); return ok; });
		row.AddChild(sign);
		if (desk.RenewalIsHarder && !paper.Asked) {
			float toll = desk.DistributorCallToll;
			var ask = Btn($"ASK FOR THE OLD TERMS ({PlayerDesk.DistributorCallMinutes}m{(toll > 0f ? $" · ${toll:F2}" : "")})");
			ask.CustomMinimumSize = new Vector2(260, 40);
			string blocked = desk.DistributorCallBlocked();
			ask.Disabled = blocked != null; GreyWhy(ask, blocked ?? "");
			ask.Pressed += () => Act(() => { bool ok = desk.AskForOldTerms(out string m); Say(m, ok); return ok; });
			row.AddChild(ask);
		}
		if (paper.BuyOut > 0f) {
			var answer = Btn("ANSWER THE SUITOR");
			answer.CustomMinimumSize = new Vector2(210, 40);
			answer.Pressed += () => Act(() => { bool ok = desk.OpenSuitorFromRenewalPaper(out string m); Say(m, ok); return ok; });
			row.AddChild(answer);
		}
	}
}
