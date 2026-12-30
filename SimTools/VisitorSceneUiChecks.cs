using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Godot;
using static PlayerDesk;

/// <summary>
/// The uninvited visitor on the real STAFF → LEGAL page, and the lawyer's question on the sitting's stage: drawn and clicked.
///   --path . --resolution 1600x902 SimTools/VisitorSceneUiChecks.tscn -- --seed=1001 --enable-genre-market-v2 --enable-artist-population-lifecycle
/// Screenshots go to SimLogs/visitor-scene-*.png when not headless. Prints VISITOR_SCENE_UI_CHECKS_PASS / _FAIL.
/// </summary>
public partial class VisitorSceneUiChecks : Node {
	private PlayerDeskPanel panel;
	private int checks;

	private IEnumerable<Node> Nodes(Node root) {
		if (root.IsQueuedForDeletion()) yield break;
		yield return root;
		foreach (Node child in root.GetChildren()) foreach (var node in Nodes(child)) yield return node;
	}
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }
	private IEnumerable<Node> All() => Nodes(panel).Concat(Nodes(GetTree().Root).OfType<CanvasLayer>().SelectMany(Nodes)).Distinct();
	private static string TextOf(Node n) => n switch { Label l => l.Text, RichTextLabel r => r.Text, Button b => b.Text, _ => null };
	private bool Shows(string text) => All().OfType<CanvasItem>().Any(c => c.IsVisibleInTree() && TextOf(c)?.Contains(text, StringComparison.Ordinal) == true);
	private async Task Frame() {
		await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		await ToSignal(GetTree().CreateTimer(0.05), Timer.SignalName.Timeout);
	}
	private async Task Click(string text) {
		var button = All().OfType<Button>().FirstOrDefault(b => b.IsVisibleInTree() && !b.Disabled && b.Text.Contains(text, StringComparison.Ordinal));
		Check(button != null, $"there's a button for {text}");
		button.EmitSignal(BaseButton.SignalName.Pressed);
		await Frame();
	}
	private async Task Screenshot(string name, double settle = 0.8) {
		if (DisplayServer.GetName() == "headless") return;
		await ToSignal(GetTree().CreateTimer(settle), Timer.SignalName.Timeout);
		await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
		GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://SimLogs/visitor-scene-" + name + ".png"));
	}

	public override async void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			await Frame();
			var desk = PlayerDesk.Instance;
			var clock = TimeManager.Instance;
			Check(desk.FoundLabel("Visitor UI", "detroit", FoundingArchetype.PromoMan, null, new PartyMemory { Where = PartyWhere.BarBackRoom, Who = PartyWho.RouteMan, Brag = PartyBrag.TheLabel, End = PartyEnd.Car }, out string message), "Found: " + message);
			desk.DismissLienMorning();
			AddChild(GD.Load<PackedScene>("res://MainMenu.tscn").Instantiate());
			await Frame();
			panel = Nodes(this).OfType<PlayerDeskPanel>().Single();
			desk.Label.cashReserves = 5000f;
			desk.Label.totalReleases = 1;
			foreach (var v in new[] { ExecutiveVoice.Street, ExecutiveVoice.Suit, ExecutiveVoice.Fixer }) desk.SetInstinctForChecks(v, 3);
			clock.RestoreClock(new GameDate(1960, 1, 6), 10);
			typeof(PlayerDesk).GetMethod("OpenMobVisit", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(desk, new object[] { MobVisitKind.UninvitedPartner, null, 400f, "He heard about the favors.", MobCause.Schemes });

			panel.OpenAtTab("STAFF"); await Frame();
			typeof(PlayerDeskPanel).GetMethod("OpenLegal", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(panel, null); await Frame();
			Check(Shows("UNINVITED VISITOR") && Shows("He heard about the favors."), "the Legal page says he's waiting");
			await Click("SEE HIM");
			Check(Shows("I'm in the same one") && Shows("District Attorney") && Shows("is too much") && !Shows("SEE HIM"), "he talks, and your answers are under it");
			await Screenshot("room");
			await Click("Who sent you up here?");
			Check(Shows("I buy the coffee"), "he answers");
			await Click("Pay him $400");
			Check(Shows("Now we both sleep") && desk.Legal.SyndicateCut > 0f, "you pay him on the page");
			await Screenshot("paid");
			await Click("BACK TO THE FOLDERS");
			Check(!Shows("UNINVITED VISITOR") && Shows("OPEN FOLDERS"), "and the page goes back to the folders");

			desk.Lien.Deadline = LocalSceneRoomService.Date(LocalSceneRoomService.Day(clock.CurrentDate) + 5); desk.Lien.PendingDeadline = null; desk.Lien.BarYear = 1961;
			Check(desk.OpenLienSitting(out message), "the lawyer sits down: " + message);
			panel.OpenAtTab("OFFICE"); await Frame();
			for (int i = 0; i < 40 && !Shows("Some men want a share"); i++) await Frame();
			Check(Shows("Some men want a share") && Shows("Everything's in order") && Shows("WHAT DO YOU TELL HIM"), "both answers to his question are on the stage");
			await Screenshot("lawyer", 16);
			await Click("Some men want a share");
			Check(desk.Lien.Word?.Told == true && desk.ActiveSitting?.Question == null, "answering it is heard");
			for (int i = 0; i < 40 && !Shows("SHOW"); i++) await Frame();
			Check(!Shows("Everything's in order"), "and the question goes away");
			GD.Print($"VISITOR_SCENE_UI_CHECKS_PASS ({checks} checks)");
			GetTree().Quit(0);
		} catch (Exception e) {
			GD.PrintErr($"VISITOR_SCENE_UI_CHECKS_FAIL after {checks}: " + e);
			GetTree().Quit(1);
		}
	}
}
