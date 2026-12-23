using Godot;

/// <summary>The plant's side of a run on the desk: the test pressing that comes in the mail, and the owner's call to ask when
/// the boxes will come (Systems/PlayerDesk.PlantDates.cs).</summary>
public partial class PlayerDeskPanel {
	private void PlantControls(PlayerDesk desk, PlayerDesk.PressOrder order, GameDate today) {
		if (order == null) return;
		if (desk.TestPressingOpen(order)) TestPressingButton(desk, order);
		string blocked = desk.PlantCallBlocked();
		var ring = Btn($"RING THE PLANT · {PlayerDesk.PlantCallCostText}");
		ring.CustomMinimumSize = new Vector2(260, 36);
		ring.Disabled = blocked != null;
		ring.TooltipText = blocked ?? "Ask when the run will really be here. The toll goes on the next phone bill.";
		ring.Pressed += () => Act(() => {
			bool ok = desk.RingThePlant(order.RecordId, out string message);
			Say(message, ok);
			return ok;
		});
		content.AddChild(ring);
	}

	private void TestPressingButton(PlayerDesk desk, PlayerDesk.PressOrder order) =>
		OfficeButton(desk, $"TEST PRESSING · {desk.TitleForRecord(order.RecordId).ToUpperInvariant()}", () => OpenTestPressing(desk, order.RecordId));

	private void OpenTestPressing(PlayerDesk desk, string recordId) {
		var order = desk.PressingOrderFor(recordId);
		if (order == null || !desk.TestPressingOpen(order)) { Say("The plant has already gone ahead with that run.", false); return; }
		var paper = PaperModal.Open(this, "SAMPLE · NOT FOR SALE", 600);
		paper.AddText($"A white label with \"{desk.TitleForRecord(recordId)}\" on it in grease pencil. The lacquer number is scratched in the run-out.");
		if (!order.SampleHeard) {
			paper.AddText($"The plant runs {order.Quantity:N0} like this one after {LocalSceneRoomService.Date(desk.TestPressingAnswerBy(order)).ToHeadlineString()} unless it hears from you.");
			paper.AddButton("PUT IT ASIDE", null);
			var play = paper.AddButton($"PLAY IT ({PlayerDesk.TestPressingListenMinutes}m)", () => {
				bool ok = desk.PlayTestPressing(recordId, out string message);
				Refresh();
				if (ok) OpenTestPressing(desk, recordId); else Say(message, false);
			}, PaperModal.ButtonKind.Primary);
			play.Disabled = !desk.AtOfficeDesk;
			return;
		}
		paper.AddText(desk.TestPressingSound(order));
		paper.AddText("Sending it back holds the job up while the plant looks for the trouble. " +
			$"With no word by {LocalSceneRoomService.Date(desk.TestPressingAnswerBy(order)).ToHeadlineString()}, they press it as it is.");
		void Answer(string label, System.Func<(bool Ok, string Message)> act, bool enabled, PaperModal.ButtonKind kind, string tip = null) {
			var button = paper.AddButton(label, () => Act(() => { var (ok, message) = act(); Say(message, ok); return ok; }), kind);
			button.Disabled = !enabled;
			if (tip != null) button.TooltipText = tip;
		}
		paper.AddButton("PUT IT ASIDE", null);
		if (desk.CanMailTestPressingBack(order))
			Answer("MAIL IT BACK", () => (desk.ReturnTestPressing(recordId, true, out string m), m), desk.AtOfficeDesk, PaperModal.ButtonKind.Secondary,
				"No toll, but the slip takes two working days to get there.");
		Answer($"RING AND REJECT IT · {PlayerDesk.PlantCallCostText}", () => (desk.ReturnTestPressing(recordId, false, out string m), m),
			desk.PlantCallBlocked() == null, PaperModal.ButtonKind.Secondary, desk.PlantCallBlocked());
		Answer("PASS IT", () => (desk.PassTestPressing(recordId, out string m), m), desk.AtOfficeDesk, PaperModal.ButtonKind.Primary);
	}
}
