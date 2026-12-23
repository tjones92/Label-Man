using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

/// <summary>
/// What the trade sheet and the desk may show in the period: no count of a rival's sales, no R&amp;B list between Billboard's
/// issues of Nov 23, 1963 and Jan 30, 1965, and a refusal on a memo sheet in period words.
///   --path . --resolution 1600x902 SimTools/PeriodFitChecks.tscn -- --seed=1001 --enable-genre-market-v2 --enable-artist-population-lifecycle
/// Screenshots go to SimLogs/period-fit-*.png when not headless. Prints PERIOD_FIT_CHECKS_PASS / _FAIL.
/// </summary>
public partial class PeriodFitChecks : Node {
	private int checks;
	private static IEnumerable<Node> Nodes(Node root) {
		if (root.IsQueuedForDeletion()) yield break;
		yield return root;
		foreach (Node child in root.GetChildren()) foreach (var node in Nodes(child)) yield return node;
	}
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }
	private static string TextOf(Node n) => n switch { Label l => l.Text, RichTextLabel r => r.Text, Button b => b.Text, _ => null };
	private static string Visible(Node root) => string.Join("\n", Nodes(root).OfType<CanvasItem>().Where(c => c.IsVisibleInTree()).Select(TextOf).Where(t => !string.IsNullOrEmpty(t)));
	private async Task Frame() {
		for (int i = 0; i < 2; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		await ToSignal(GetTree().CreateTimer(0.05), Timer.SignalName.Timeout);
		if (GetTree().Root.FindChild("MorningPaper", true, false) is CanvasItem paper) paper.Visible = false;
	}
	private async Task Press(Node root, string text) {
		var button = Nodes(root).OfType<Button>().FirstOrDefault(b => b.IsVisibleInTree() && b.Text == text);
		Check(button != null, $"there is a \"{text}\" tab");
		button.EmitSignal(BaseButton.SignalName.Pressed);
		await Frame();
	}
	private async Task Screenshot(string name) {
		if (DisplayServer.GetName() == "headless") return;
		await ToSignal(GetTree().CreateTimer(0.6), Timer.SignalName.Timeout);
		await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
		GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://SimLogs/period-fit-" + name + ".png"));
	}

	public override async void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			await Frame();
			var desk = PlayerDesk.Instance; var clock = TimeManager.Instance; var manager = ChartManager.Instance;
			Check(desk.FoundLabel("Period Papers", "detroit", out string message), message);
			desk.DismissLienMorning();
			AddChild(GD.Load<PackedScene>("res://MainMenu.tscn").Instantiate());
			await Frame();
			for (int day = 0; day < 8; day++) clock.EndDay();
			await Frame();

			// A refusal at the desk.
			var panel = Nodes(this).OfType<PlayerDeskPanel>().Single();
			panel.OpenAtTab("CATALOG"); await Frame();
			typeof(PlayerDeskPanel).GetMethod("Say", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance, new[] { typeof(string), typeof(bool) })
				.Invoke(panel, new object[] { "Not enough daylight to make Toledo today (2h) -- rest and start fresh.", false });
			await Frame();
			var slip = Nodes(panel).OfType<PanelContainer>().Single(p => p.Name == "ActionFeedbackToast");
			Check(slip.IsVisibleInTree() && slip.GetThemeStylebox("panel") is PaperStyleBox { Clip: true } sheet && sheet.Fill.S < .3f, "a refusal is a clipped buff memo sheet, not a yellow sticky note");
			await Screenshot("refusal");

			// The chart card of somebody else's record.
			var chart = Nodes(GetTree().Root).OfType<ChartUI>().First();
			var card = Nodes(chart).OfType<ChartDetailPanel>().First();
			slip.Hide(); panel.Hide();
			chart.Visible = true; chart.OpenChart(); await Frame();
			var rival = manager.GetCurrentChart().First(r => !r.baseRecord.isPlayerOwned);
			card.Show(rival); await Frame();
			string text = Visible(card);
			Check(text.Contains(rival.baseRecord.title) && text.Contains("The label keeps its own count.") && !text.Contains("units") && !text.Contains("Total sales"), "a rival's card gives the trade's word and no count");
			await Screenshot("rival-card");
			card.Close();

			rival.baseRecord.isPlayerOwned = true;
			card.Show(rival); await Frame();
			text = Visible(card);
			Check(text.Contains("units this week") && text.Contains("Total sales"), "the player's own card keeps its figures");
			await Screenshot("own-card");
			card.Close();
			rival.baseRecord.isPlayerOwned = false;

			foreach (var region in manager.GetAllRegions()) {
				var rows = TradeCharts.Build(TradeChartKind.Regional, region.regionId, clock.CurrentDate).Rows;
				Check(rows.Where(r => !r.Record.baseRecord.isPlayerOwned).All(r => !r.Evidence.Contains("copies")), $"no rival copies printed in {region.regionName}");
			}

			// The R&B list's gap, at its two edges.
			GameDate real = manager.ChartWeekEndingDate;
			int Rows(GameDate issue) { manager.RestoreChartWeekEndingDate(issue); return TradeCharts.Build(TradeChartKind.RnB, null, issue).Rows.Count; }
			int hot = manager.GetCurrentChart().Count;
			Check(Rows(new GameDate(1963, 11, 23)) > 0, "Nov 23, 1963 prints the R&B list");
			Check(Rows(new GameDate(1963, 11, 30)) == 0 && Rows(new GameDate(1965, 1, 23)) == 0, "Nov 30, 1963 to Jan 23, 1965 print none");
			Check(Rows(new GameDate(1965, 1, 30)) > 0 && TradeCharts.Build(TradeChartKind.RnB, null, real).Rows.All(r => r.LastRank == -1), "Jan 30, 1965 prints it again with no last week");
			Check(Rows(new GameDate(1965, 2, 6)) > 0 && TradeCharts.Build(TradeChartKind.RnB, null, real).Rows.Any(r => r.LastRank > 0), "the week after has a last week again");
			manager.RestoreChartWeekEndingDate(new GameDate(1964, 6, 6));
			Check(TradeCharts.Build(TradeChartKind.Country, null, real).Rows.Count > 0 && manager.GetCurrentChart().Count == hot, "Country and the Hot 100 are untouched in the gap");
			await Press(chart, "R&B");
			Check(Visible(chart).Contains("NO R&B LIST SINCE"), "the sheet says why the page is empty");
			await Screenshot("rnb-gap");
			manager.RestoreChartWeekEndingDate(real);

			// Words that print.
			Check(!Enum.GetValues<LabelTier>().Select(LabelNameFormatter.Tier).Concat(Enum.GetValues<LabelArchetype>().Select(LabelNameFormatter.Archetype))
				.Any(w => w.Contains("outique", StringComparison.Ordinal) || w.Contains("MidTier", StringComparison.Ordinal)), "no label is printed as a boutique or a MidTier");
			var small = CompetitorManager.Instance.GetAllLabels().First(l => l.tier == LabelTier.Boutique);
			UIManager.Instance.OpenLabel(small.labelId); await Frame();
			Check(Visible(GetTree().Root).Contains("Specialty house") && !Visible(GetTree().Root).Contains("outique"), "a Boutique-tier label's file calls it a specialty house");
			await Screenshot("label-file");
			GD.Print($"PERIOD_FIT_CHECKS_PASS checks={checks}");
			GetTree().Quit(0);
		} catch (Exception ex) {
			GD.PrintErr($"PERIOD_FIT_CHECKS_FAIL after {checks} checks: {ex.Message}\n{ex.StackTrace}");
			GetTree().Quit(1);
		}
	}
}
