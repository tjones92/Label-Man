using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>Diegetic newspaper slips (SetPiece / Situation) paperclipped onto the Morning Paper,
/// and ruled index notecards (Visit / personal deck) tucked right beneath the lead.</summary>
public partial class UIManager {
	private void RenderWorldEventAttachments(PlayerDesk desk, VBoxContainer host) {
		if (desk?.HasLabel != true || host == null) return;
		var pending = desk.PendingWorldEvents;
		if (pending.Count == 0) return;

		var slips = pending.Where(e => e.IsNewspaperSlip).ToList();
		var cards = pending.Where(e => !e.IsNewspaperSlip).ToList();

		// Paperclipped slips belong right at the top of the Morning Paper.
		int insertAt = 0;
		foreach (WorldEventRecord ev in slips) {
			Control slip = BuildWorldEventSlip(desk, ev);
			host.AddChild(slip);
			host.MoveChild(slip, insertAt++);
		}

		// Smaller visit / deck notecards sit right under the slip/headline band.
		int cardIndex = Math.Min(insertAt + 1, host.GetChildCount());
		foreach (WorldEventRecord ev in cards) {
			Control card = BuildWorldEventNotecard(desk, ev);
			host.AddChild(card);
			host.MoveChild(card, cardIndex++);
		}
	}

	internal Control BuildWorldEventAttachmentForChecks(PlayerDesk desk, WorldEventRecord ev) =>
		ev.IsNewspaperSlip ? BuildWorldEventSlip(desk, ev) : BuildWorldEventNotecard(desk, ev);

	private Control BuildWorldEventSlip(PlayerDesk desk, WorldEventRecord ev) {
		bool setPiece = ev.Size == WorldEventSize.SetPiece;
		Color fill = setPiece ? new Color("f3e8ce") : new Color("f4ead0");
		Color border = setPiece ? new Color("7b3a2e") : new Color("8a7048");
		Color accent = setPiece ? PaperTheme.Oxblood : PaperTheme.Rust;

		var panel = new PanelContainer {
			Name = $"WorldEventSlip_{ev.Id}",
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			MouseFilter = MouseFilterEnum.Stop
		};
		panel.AddThemeStyleboxOverride("panel", PaperStyleBox.Sheet(fill, 22, 16, 16, border).Decorated(clip: true, ring: false, seed: 11 + ev.ArrivedDay % 7));
		var body = BuildWorldEventContent(desk, ev, setPiece ? "CLIPPED TO THE PAPER  ·  URGENT" : "CLIPPED TO THE PAPER", accent, true);
		panel.AddChild(body);
		return panel;
	}

	private Control BuildWorldEventNotecard(PlayerDesk desk, WorldEventRecord ev) {
		var panel = new PanelContainer {
			Name = $"WorldEventCard_{ev.Id}",
			SizeFlagsHorizontal = SizeFlags.ExpandFill,
			MouseFilter = MouseFilterEnum.Stop
		};
		panel.AddThemeStyleboxOverride("panel", PaperStyleBox.Sheet(new Color("f9f2e1"), 20, 14, 14, new Color("9b835b")));
		var body = BuildWorldEventContent(desk, ev, $"NOTECARD  ·  {(ev.Sender ?? "DESK").ToUpperInvariant()}", PaperTheme.Rust, false);
		panel.AddChild(body);
		return panel;
	}

	private VBoxContainer BuildWorldEventContent(PlayerDesk desk, WorldEventRecord ev, string tagText, Color accent, bool isSlip) {
		var box = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		box.AddThemeConstantOverride("separation", 6);

		var header = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		var tag = new Label { Text = tagText, SizeFlagsHorizontal = SizeFlags.ExpandFill };
		tag.AddThemeFontOverride("font", PaperTheme.SansSemiBold);
		tag.AddThemeFontSizeOverride("font_size", 11);
		tag.AddThemeColorOverride("font_color", accent);
		header.AddChild(tag);

		if (isSlip && !string.IsNullOrEmpty(ev.Sender)) {
			var sender = new Label { Text = ev.Sender, HorizontalAlignment = HorizontalAlignment.Right };
			sender.AddThemeFontOverride("font", PaperTheme.Typed);
			sender.AddThemeFontSizeOverride("font_size", 11);
			sender.AddThemeColorOverride("font_color", PaperTheme.Fade);
			header.AddChild(sender);
		}
		box.AddChild(header);

		box.AddChild(PaperRule(isSlip ? 2 : 1, new Color(accent, 0.65f)));

		var title = PaperText(ev.Title ?? "", isSlip ? 20 : 17, PaperTheme.Ink, isSlip ? PaperTheme.SerifBold : PaperTheme.Elite);
		box.AddChild(title);

		var body = PaperText(ev.Body ?? "", 15, new Color("3f3629"), PaperTheme.Serif);
		box.AddChild(body);

		if (!string.IsNullOrEmpty(ev.SlipVerbs)) {
			var verbs = PaperText(ev.SlipVerbs, 13, PaperTheme.Fade, PaperTheme.Typed);
			box.AddChild(verbs);
		}

		var actionRow = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
		actionRow.AddThemeConstantOverride("h_separation", 8);
		actionRow.AddThemeConstantOverride("v_separation", 6);
		box.AddChild(actionRow);

		void ShowResolution(string message) {
			foreach (Node child in actionRow.GetChildren()) child.QueueFree();
			var done = PaperText(message ?? "Noted.", 14, accent, PaperTheme.SerifItalic);
			actionRow.AddChild(done);
			UpdateMainHud();
		}

		if (ev.Choices != null && ev.Choices.Count > 0) {
			foreach (WorldEventChoice choice in ev.Choices) {
				string capturedId = choice.Id;
				var btn = new Button { Text = choice.Label };
				btn.Pressed += () => {
					if (desk.AnswerWorldEvent(ev.Id, capturedId, out string msg)) {
						OfficeFoley.Play(this, "paper", -14f);
						ShowResolution(msg);
					} else {
						ShowResolution(msg);
					}
				};
				actionRow.AddChild(btn);
			}
			// Ignoring is also an answer on non-set-piece cards: allow setting the slip aside without forcing a pick.
			if (ev.Size != WorldEventSize.SetPiece) {
				var later = new Button { Text = "Set aside" };
				later.Pressed += () => {
					desk.DismissWorldEvent(ev.Id);
					ShowResolution("Set aside.");
				};
				actionRow.AddChild(later);
			}
		} else {
			var dismiss = new Button { Text = "Noted" };
			dismiss.Pressed += () => {
				desk.DismissWorldEvent(ev.Id);
				ShowResolution("Noted.");
			};
			actionRow.AddChild(dismiss);
		}

		return box;
	}
}
