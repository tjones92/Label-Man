using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

/// <summary>
/// PlayerDesk.Callers in the real office: a shop's call rings while he waits at the desk, the receiver bounces in its cradle,
/// and a hotspot over the phone picks up. With the folder open the PICK UP button pulses beside the waits. Picking up shows
/// the caller's card and the receiver settles. A knock reads ANSWER THE DOOR. A note left in the door is tucked below the knob
/// and opens when clicked, and is gone after.
///   --path . --resolution 1600x900 SimTools/CallerUiChecks.tscn -- --seed=1001 --enable-genre-market-v2 --enable-artist-population-lifecycle
/// Screenshots go to SimLogs/caller-ui-*.png when not headless. Prints CALLER_UI_CHECKS_PASS / _FAIL.
/// </summary>
public partial class CallerUiChecks : Node {
	private PlayerDeskPanel panel;
	private int checks;

	private IEnumerable<Node> Nodes(Node root) {
		if (root.IsQueuedForDeletion()) yield break;
		yield return root;
		foreach (Node child in root.GetChildren()) foreach (var node in Nodes(child)) yield return node;
	}
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }
	private IEnumerable<Node> All() => Nodes(GetTree().Root);
	private static string TextOf(Node n) => n switch { Label l => l.Text, RichTextLabel r => r.Text, Button b => b.Text, _ => null };
	private bool Shows(string text) => All().OfType<CanvasItem>().Any(c => c.IsVisibleInTree() && TextOf(c)?.Contains(text, StringComparison.Ordinal) == true);
	private Button ButtonNamed(string text) => All().OfType<Button>().FirstOrDefault(b => b.IsVisibleInTree() && !b.Disabled && b.Text.Contains(text, StringComparison.Ordinal));
	private async Task Frame() {
		await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		await ToSignal(GetTree().CreateTimer(0.05), Timer.SignalName.Timeout);
	}
	private async Task Screenshot(string name, double settle = 0.6) {
		if (DisplayServer.GetName() == "headless") return;
		await ToSignal(GetTree().CreateTimer(settle), Timer.SignalName.Timeout);
		await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
		GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath("res://SimLogs/caller-ui-" + name + ".png"));
	}

	private void CheckFoley() {
		var reel = new System.Collections.Generic.List<byte>();
		int rate = 0;
		foreach (string name in new[] { "folder", "card", "paper", "calendar", "clock", "ashtray", "drawer-open",
				"drawer-close", "knock", "door", "ring", "receiver", "dial", "match",
				"office_entry", "sit", "cock", "uncock" }) {
			var clip = name switch {
				"office_entry" => GD.Load<AudioStreamWav>("res://UI/Office/office_entry.wav"),
				"sit" or "cock" or "uncock" => OfficeFoley.LoadSample(name),
				_ => OfficeFoley.Get(name)
			};
			if (clip == null || string.IsNullOrEmpty(clip.ResourcePath))
				throw new InvalidOperationException($"Missing recorded foley for {name}");
			if (clip.Stereo || clip.MixRate != 32000 || clip.Format != AudioStreamWav.FormatEnum.Format16Bits)
				throw new InvalidOperationException($"Expected 32 kHz mono PCM16 for {name}");
			byte[] samples = clip.Data;
			int peak = 0;
			for (int i = 0; i < samples.Length; i += 2)
				peak = Math.Max(peak, Math.Abs((int)BitConverter.ToInt16(samples, i)));
			if (peak < 500 || peak > 32000)
				throw new InvalidOperationException($"Unexpected foley level for {name}");
			rate = clip.MixRate;
			reel.AddRange(samples);
			reel.AddRange(new byte[rate/2]);
		}
		Check(rate > 0, "office foley renders without silence or clipping");
		if (OS.GetCmdlineUserArgs().Contains("--foley-preview")) {
			var preview = new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = rate, Data = reel.ToArray() };
			Check(preview.SaveToWav(ProjectSettings.GlobalizePath("res://SimLogs/office-foley.wav")) == Error.Ok, "foley preview saved");
		}
	}

	public override async void _Ready() {
		try {
			CheckFoley();
			PlayerDesk.AutosaveOffForChecks = true;
			await Frame();
			var desk = PlayerDesk.Instance; var clock = TimeManager.Instance;
			Check(desk.FoundLabel("Caller UI Checks", "detroit", out string message), "Found: " + message);
			desk.DismissLienMorning();
			AddChild(GD.Load<PackedScene>("res://MainMenu.tscn").Instantiate());
			await Frame();
			panel = Nodes(this).OfType<PlayerDeskPanel>().First(p => p.Name != "StudioWindow");
			void HidePaper() { if (GetTree().Root.FindChild("MorningPaper", true, false) is Control paper) paper.Visible = false; }
			async Task FoldPaper() {
				await Frame();
				typeof(UIManager).GetMethod("DismissMorningPaper", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!.Invoke(UIManager.Instance, null);
				await ToSignal(GetTree().CreateTimer(0.5), Timer.SignalName.Timeout);
			}
			async Task CloseFolder() {
				foreach (var m in All().OfType<PaperModal>().ToList()) m.Cancel();
				await FoldPaper();
				if (ButtonNamed("CLOSE  ×") is { } close) close.EmitSignal(Button.SignalName.Pressed);
				await Frame();
			}
			int Today() => LocalSceneRoomService.Day(clock.CurrentDate);
			var shop = desk.StopsInCity("detroit").First(s => s.Kind == PlayerDesk.StopKind.Shop);
			shop.LastVisitWeek = 1;
			desk.QueueRingForChecks(shop, "chk_ui_call");
			var ring = desk.PendingRingsForChecks.First(r => r.RecordId == "chk_ui_call");
			while (Today() < ring.Day) { clock.EndDay(); HidePaper(); }
			clock.RestoreClock(clock.CurrentDate, (ring.Tries[0] - 10) / 60, (ring.Tries[0] - 10) % 60);
			await CloseFolder();

			var phone = Nodes(GetTree().Root).OfType<Node3D>().FirstOrDefault(n => n.Name.ToString().Contains("telephone", StringComparison.OrdinalIgnoreCase));
			Check(phone != null, $"the office has its Bakelite phone ({phone?.Name})");
			var receiver = phone.GetParent().GetNodeOrNull<Node3D>("OfficePhoneReceiver");
			Check(receiver != null, "the phone has a separate receiver");
			var baseRest = phone.Transform;
			var receiverRest = receiver.Transform;
			var ashtray = All().OfType<Button>().Single(b => b.Name == "OfficeAshtray" && b.IsVisibleInTree());
			var ash = All().OfType<Node3D>().Where(n => n.Name.ToString().StartsWith("OfficeAshtrayWaste")).ToArray();
			Check(ash.Length == PlayerDesk.AshtrayCapacity && ash.All(n => !n.Visible), "the ashtray starts clean");
			Check(All().OfType<MeshInstance3D>().Any(m => m.Name == "Upstairs office sundries" && m.IsVisibleInTree()),
				"the upstairs desk details are loaded");
			await Screenshot("upstairs");
			var calendar = All().OfType<Button>().Single(b => b.Name == "CalendarBtn");
			calendar.EmitSignal(Button.SignalName.Pressed);
			await Frame();
			var waitMenu = All().OfType<PopupPanel>().Single(p => p.Name == "CalendarPopup");
			var options = waitMenu.GetNode<VBoxContainer>("Margin/Options");
			Check(waitMenu.Visible && !options.GetNode<Button>("WaitOne").Visible &&
				options.GetNode<Button>("EndDay").Visible && options.GetNode<Button>("Friday").Visible &&
				options.GetNode<Button>("NextEvent").Visible && ButtonNamed("SKIP 7 DAYS") != null,
				"the desk calendar advances days without hourly waits");
			waitMenu.Hide();
			await Frame();
			ashtray.EmitSignal(Button.SignalName.Pressed);
			await Frame();
			Check(!options.GetNode<Button>("EndDay").Visible && !options.GetNode<Button>("Friday").Visible &&
				!options.GetNode<Button>("NextEvent").Visible && ButtonNamed("SKIP 7 DAYS") == null,
				"the ashtray offers waits only");
			Check(waitMenu.Visible && !PaperModal.IsOpen && waitMenu.Position.Y + waitMenu.Size.Y <= ashtray.GetGlobalRect().Position.Y,
				"the shared calendar opens above the ashtray");
			Check(ButtonNamed("WAIT 1h") != null && Shows("WAIT FOR EVENING"), "the popover offers the other two waits");
			var buttons = Nodes(options).OfType<Button>().Where(b => b.IsVisibleInTree()).ToArray();
			Check(buttons.Length == 3 && buttons.Zip(buttons.Skip(1)).All(pair =>
				pair.First.GetGlobalRect().End.X <= pair.Second.GetGlobalRect().Position.X) &&
				!options.GetChildren().OfType<Label>().Any(l => l.Visible), "only three horizontal waits, without a date or header");
			Check(buttons[0].Text.EndsWith(PlayerDesk.ClockText(desk.NowMinute + desk.WaitMinutes(1))) &&
				buttons[1].Text.EndsWith(PlayerDesk.ClockText(desk.NowMinute + desk.WaitMinutes(3))) &&
				buttons[2].Text.EndsWith(PlayerDesk.ClockText(desk.NowMinute + desk.WaitMinutes(desk.HoursUntil(17)))),
				"each wait shows its destination time");
			await Screenshot("ashtray-wait");
			var wait = ButtonNamed("WAIT 3h");
			wait.EmitSignal(Button.SignalName.Pressed);
			Check(desk.Calling == PlayerDesk.CallerAt.Phone, "waiting in the room stops for the phone");
			await Frame();
			Check(!waitMenu.Visible && ash.Count(n => n.Visible) == 1 && desk.CaptureState().AshtrayBatches == 1,
				"the wait adds one visible batch to the current day's save");
			var vinyl = (ShaderMaterial)All().OfType<TextureRect>().Single(t => t.Name == "VinylPortrait").Material;
			Check(vinyl.GetShaderParameter("glint").AsSingle() > 0, "the vinyl highlight moves as the clock advances");
			var hotspot = All().OfType<Button>().FirstOrDefault(b => b.Name == "RingingPhone");
			//GD.Print($"  debug hotspot={hotspot != null} visible={hotspot?.Visible} inTree={hotspot?.IsVisibleInTree()} parent={hotspot?.GetParent()?.Name} parentVisible={(hotspot?.GetParent() as CanvasItem)?.IsVisibleInTree()} paper={(GetTree().Root.FindChild("MorningPaper", true, false) as Control)?.Visible} intro={(GetTree().Root.FindChild("OfficeIntro", true, false) as CanvasItem)?.Visible}");
			Check(hotspot is { } && hotspot.IsVisibleInTree(), "a hotspot sits over the ringing phone");
			float lowestLift = float.PositiveInfinity, highestLift = 0f;
			bool baseStill = true, receiverVertical = true, landed = false;
			// Contact lasts only 22 ms. Sample every rendered frame through a full hop
			// instead of polling on a timer that can skip the landing.
			for (double elapsed = 0; elapsed < 2; elapsed += GetProcessDeltaTime()) {
				await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
				Vector3 offset = receiver.Position - receiverRest.Origin;
				lowestLift = Mathf.Min(lowestLift, offset.Y);
				highestLift = Mathf.Max(highestLift, offset.Y);
				baseStill &= phone.Transform.IsEqualApprox(baseRest);
				receiverVertical &= Mathf.IsZeroApprox(offset.X) && Mathf.IsZeroApprox(offset.Z) && receiver.Basis.IsEqualApprox(receiverRest.Basis);
				landed |= highestLift > .006f && offset.Y < .001f;
				if (elapsed >= .3 && landed) break;
			}
			Check(baseStill && receiverVertical, "the base stays still and the receiver moves straight up and down");
			Check(landed && lowestLift >= 0f && highestLift is > .006f and < .01f,
				$"the receiver hops just off the cradle and lands again during the ring ({lowestLift*1000:F1}–{highestLift*1000:F1} mm)");
			await Screenshot("01-ringing", 0.2);

			panel.OpenAtTab("ROSTER"); await Frame();
			var pickUp = ButtonNamed("PICK UP THE PHONE");
			Check(pickUp != null, "with the folder open, PICK UP THE PHONE is beside the waits");
			Check(!hotspot.IsVisibleInTree(), "and the hotspot over the phone stands down (the folder can cover it)");
			await Screenshot("02-folder-ringing", 0.3);
			pickUp.EmitSignal(Button.SignalName.Pressed);
			await Frame();
			Check(Shows("THE PHONE") && Shows(shop.DisplayName) && desk.HasOpenCall(shop.StopId, "chk_ui_call"), "picked up: the card names the shop, and the call is open");
			var delivery = desk.AppointmentBook().Single(e => e.Kind == BookEntryKind.DealerOrder && e.RecordId == "chk_ui_call");
			Check(delivery.Window == "DUE BY" && delivery.Minute == null && delivery.Who == RolodexDirectory.DealerName(shop)
				&& LocalSceneRoomService.Date(delivery.Day).IsFriday, "The Book reads the answered order as a named delivery deadline");
			await Screenshot("03-card");
			Check(ButtonNamed("HANG UP") is { } hang, "the card hangs up");
			ButtonNamed("HANG UP").EmitSignal(Button.SignalName.Pressed);
			await Frame();
			Check(desk.Calling == PlayerDesk.CallerAt.None && ButtonNamed("PICK UP THE PHONE") == null && !hotspot.IsVisibleInTree(), "it's quiet: no button, no hotspot");
			Check(receiver.Transform.IsEqualApprox(receiverRest), "the receiver is back in its cradle");

			desk.QueueVisitForChecks("nobody", clock.CurrentHour * 60 + clock.CurrentMinute + 20);
			desk.PassTime(1, out _, stopForCallers: true);
			await Frame();
			Check(desk.Calling == PlayerDesk.CallerAt.Door && ButtonNamed("ANSWER THE DOOR") != null && !hotspot.IsVisibleInTree(), "a knock: ANSWER THE DOOR, and the phone stays still");
			ButtonNamed("ANSWER THE DOOR").EmitSignal(Button.SignalName.Pressed);
			await Frame();
			Check(Shows("AT THE DOOR"), "opening the door shows who was there");
			await CloseFolder();

			desk.LeaveDoorNoteForChecks("Sol Kramer", "Came by about the Rhythms. Nobody in. I can see you Monday at 3 or Tuesday at 10. Let me know which.");
			desk.LeaveDoorNoteForChecks("Jack Fitch", "Had a set open Thursday. Gave it to somebody else.");
			await Frame();
			var notes = All().OfType<Control>().Where(c => c.GetParent() is DoorNotesOnTheFloor && c.IsVisibleInTree()).OfType<Button>().ToList();
			Check(notes.Count == 2, $"two notes are tucked in the door ({notes.Count})");
			await Screenshot("04-door-notes");
			notes[0].EmitSignal(Button.SignalName.Pressed);
			await Frame();
			Check(Shows("LEFT IN THE DOOR") && Shows("Sol Kramer") && desk.DoorNotes.Count == 1, "picked up and read: the note opens, and one is left on the floor");
			await Screenshot("05-note");
			await CloseFolder();

			var roomViewport = All().OfType<SubViewport>().Single(v => v.Name == "RoomViewport");
			var camera = roomViewport.GetCamera3D();
			var wideShot = camera.GlobalTransform;
			var rolodexProp = All().OfType<Node3D>().Single(n => n.Name == "OfficeRolodex");
			Check(rolodexProp.IsVisibleInTree() && !camera.IsPositionBehind(rolodexProp.GlobalPosition), "the physical Rolodex sits in the 3D office");
			Check(roomViewport.GetNode<Node3D>("Office/Left record sleeves").IsVisibleInTree() &&
				!roomViewport.GetNode<Node3D>("Office/Right record sleeves").IsVisibleInTree(), "the Rolodex replaces the right stack and the left stack remains");
			var phoneButton = All().OfType<Button>().Single(b => b.Name == "OfficePhoneRolodex");
			Check(phoneButton.IsVisibleInTree(), "the phone and Rolodex share an office hotspot");
			phoneButton.EmitSignal(Button.SignalName.Pressed);
			await ToSignal(GetTree().CreateTimer(.25), Timer.SignalName.Timeout);
			Check(panel.RolodexOpen && !panel.FilesOpen && !camera.GlobalTransform.IsEqualApprox(wideShot), "the hotspot opens a standalone view and dollies the camera");
			Check(panel.FindChild("OfficeFolder", true, false) is PanelContainer folder && !folder.IsVisibleInTree(), "Files chrome is hidden in the phone view");
			var index = panel.FindChild("RolodexIndex", true, false);
			var tabs = index.GetChildren().OfType<Button>().ToArray();
			Check(tabs.Select(b => b.Text.Split("   ")[0]).SequenceEqual(new[] {
				"DEEJAYS", "PRESS & TV", "PUBLISHERS", "MANAGERS", "BOOKERS", "PLANT", "ENGINEERS", "DISTRIBUTOR", "SHOPS & OPS"
			}) && tabs.All(b => int.TryParse(b.Text.Split("   ").Last(), out _)), "vertical tabs are ordered by group and show every count");
			Check(desk.Rolodex.Count == 0 && Shows("TELEPHONE DIRECTORY"), "with no contacts the phone view opens straight to the directory");
			var allDirStations = desk.DirectoryStations().ToList();
			var localDirCount = allDirStations.Count(s => PlayerDesk.StationCity(s) == "detroit");
			var detroitShops = desk.StopsInCity("detroit").Where(s => s.Kind == PlayerDesk.StopKind.Shop).ToList();
			Button DirTab(string suffix) => All().OfType<Button>().Single(b => b.Name == "DirectoryTab_" + suffix && b.IsVisibleInTree());
			Check(DirTab("Local").Text.Contains(localDirCount.ToString()) &&
				DirTab("Yearbook").Text.Contains(allDirStations.Count.ToString()) &&
				DirTab("Marked").Text.Contains("0") &&
				DirTab("Shops").Text.Contains(detroitShops.Count.ToString()),
				"directory tabs display accurate listing counts");
			DirTab("Yearbook").EmitSignal(Button.SignalName.Pressed);
			await Frame();
			var dirSearch = All().OfType<LineEdit>().Single(e => e.Name == "DirectorySearch" && e.IsVisibleInTree());
			Check(Shows("Page 1 of ") && Shows("Long distance"), "yearbook paginates out-of-town stations with toll quotes");
			var nextPage = All().OfType<Button>().Single(b => b.Name == "DirectoryNext" && b.IsVisibleInTree());
			nextPage.EmitSignal(Button.SignalName.Pressed);
			await Frame();
			Check(Shows("Page 2 of "), "NEXT advances the directory page");
			dirSearch.Text = "chicago";
			dirSearch.EmitSignal(LineEdit.SignalName.TextChanged, "chicago");
			await Frame();
			var chicagoRow = allDirStations.Where(s => PlayerDesk.StationCity(s) == "chicago")
				.OrderBy(s => s.callsign, StringComparer.Ordinal).First();
			Check(Shows(chicagoRow.callsign) && Shows("hour there"), "searching Chicago filters to out-of-town station with local hour");
			var markBtn = All().OfType<Button>().Single(b => b.Name == $"DirectoryMark_{chicagoRow.stationId}" && b.IsVisibleInTree());
			markBtn.EmitSignal(Button.SignalName.Pressed);
			await Frame();
			Check(desk.PhoneNote(chicagoRow.stationId).Marked && DirTab("Marked").Text.Contains("1") && Shows("1 MARKED"),
				"marking updates the Marked tab count and Work the Phones dock button");
			DirTab("Marked").EmitSignal(Button.SignalName.Pressed);
			await Frame();
			Check(Shows(chicagoRow.callsign), "Marked tab lists the saved station");
			await Screenshot("06-directory");
			var dialChicago = All().OfType<Button>().Single(b => b.Name == $"DirectoryDial_{chicagoRow.stationId}" && b.IsVisibleInTree());
			dialChicago.EmitSignal(Button.SignalName.Pressed);
			await Frame();
			Check(desk.ActiveCall != null && desk.PhoneNote(chicagoRow.stationId).Attempts == 1,
				"dialing from the directory opens the live call state and records the attempt");
			var closeCallBtn = ButtonNamed("PUT THE PHONE DOWN") ?? ButtonNamed("HANG UP");
			Check(closeCallBtn != null, "active call offers a hang-up button");
			closeCallBtn.EmitSignal(Button.SignalName.Pressed);
			await Frame();
			Check(desk.ActiveCall == null && Shows("TELEPHONE DIRECTORY"), "hanging up returns to the directory");
			if (desk.PhoneNote(chicagoRow.stationId).Note is { } penciled)
				Check(Shows("Pencil (") && Shows(penciled), "directory row shows the dated pencil note after a call");
			DirTab("Shops").EmitSignal(Button.SignalName.Pressed);
			await Frame();
			dirSearch = All().OfType<LineEdit>().Single(e => e.Name == "DirectorySearch" && e.IsVisibleInTree());
			dirSearch.Text = "zzz-no-such-shop";
			dirSearch.EmitSignal(LineEdit.SignalName.TextChanged, "zzz-no-such-shop");
			await Frame();
			Check(Shows("No matching record shops."), "empty shop search displays explicit empty state");
			dirSearch.Text = "";
			dirSearch.EmitSignal(LineEdit.SignalName.TextChanged, "");
			await Frame();
			var firstShop = detroitShops[0];
			Check(Shows("No stock report yet."), "uncalled shop displays no stock report yet");
			var savedClockHour = clock.CurrentHour;
			var savedClockMinute = clock.CurrentMinute;
			clock.RestoreClock(clock.CurrentDate, 10, 5);
			DirTab("Shops").EmitSignal(Button.SignalName.Pressed);
			await Frame();
			var stockBtn = All().OfType<Button>().Single(b => b.Name == $"ShopStockDial_{firstShop.StopId}" && b.IsVisibleInTree());
			stockBtn.EmitSignal(Button.SignalName.Pressed);
			await Frame();
			Check(firstShop.StockReport?.ObservedDay == Today() && Shows("Last count "),
				"calling a shop for stock updates and displays its dated count");
			await Screenshot("06-directory-shops");
			clock.RestoreClock(clock.CurrentDate, savedClockHour, savedClockMinute);
			desk.MarkNumber(chicagoRow.stationId);
			tabs = index.GetChildren().OfType<Button>().ToArray();
			tabs[2].EmitSignal(Button.SignalName.Pressed);
			await Frame();
			var publishers = RolodexDirectory.Cards(desk, RolodexRole.Publisher);
			Check(publishers.Count > 1 && publishers.Any(card => card.Sitter.Female) &&
				publishers.Where(card => card.Sitter.Female).SelectMany(card => card.Facts).All(fact =>
					!System.Text.RegularExpressions.Regex.IsMatch(fact.Text, @"\b(he|him|his)\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase)),
				"female publisher traits contain no male pronouns");
			var dock = panel.FindChild("PhoneDock", true, false);
			Check(Nodes(dock).OfType<Button>().Any(b => b.Text.StartsWith("WORK THE PHONES") && b.IsVisibleInTree()),
				"cold calls stay in the phone dock with Publishers selected");
			var deck = Nodes(panel).OfType<RolodexDeck>().Single();
			int firstCard = deck.Focus;
			Input.ParseInputEvent(new InputEventKey { Keycode = Key.Right, Pressed = true });
			await ToSignal(GetTree().CreateTimer(.12), Timer.SignalName.Timeout);
			Check(deck.Focus == (firstCard + 1) % publishers.Count, "right arrow flips the front card");
			await Screenshot("06-phone-rolodex");
			Input.ParseInputEvent(new InputEventKey { Keycode = Key.Escape, Pressed = true });
			// The camera takes 0.2 s to pull back, longer when the machine drops frames.
			bool Returned() => !panel.Visible && phoneButton.IsVisibleInTree() && camera.GlobalTransform.IsEqualApprox(wideShot);
			ulong pressed = Time.GetTicksMsec();
			while (!Returned() && Time.GetTicksMsec() - pressed < 2000) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
			Check(Returned(), $"Esc returns to the wide office shot, in {Time.GetTicksMsec() - pressed} ms");

			clock.EndDay();
			await Frame();
			Check(desk.AshtrayBatches == 0 && ash.All(n => !n.Visible), "dawn clears the ashtray");

			await CloseFolder();
			desk.Label.cashReserves = 2000;
			var upstairs = desk.CaptureState();
			var staffed = desk.CaptureState();
			staffed.Secretary.Employee = new OfficeEmployment {
				Person = new OfficeApplicant { Id = "staff-ui", Name = "Marian Wallace", Trait = "Knows the neighborhood", Shift = OfficeShift.Morning },
				StartDay = Today() + 2, Guarantee = 22, LastCheck = new(Today(), Today() + 2, 22, 0)
			};
			staffed.Secretary.PaidThrough = Today() + 9;
			Check(desk.RestoreState(staffed, out message) && desk.NextOfficeCheck == 0, "a previously prepaid week is credited");
			panel.OpenAtTab("STAFF");
			await Frame();
			Check(Shows("Marian Wallace") && Shows("Already paid") && Nodes(panel).OfType<PortraitPhoto>().Any(p => p.IsVisibleInTree()),
				"the personnel card shows the employee, photo and prepaid status");
			await Screenshot("06-staff");
			// The front desk's duties fold out under the card.
			ButtonNamed("MARIAN’S DESK").EmitSignal(Button.SignalName.Pressed);
			await Frame();
			// Accounts sit between the phones and the mail, so the phones go down two places.
			ButtonNamed("↓").EmitSignal(Button.SignalName.Pressed);
			await Frame();
			All().OfType<Button>().Where(b => b.IsVisibleInTree() && b.Text == "↓").ElementAt(1).EmitSignal(Button.SignalName.Pressed);
			await Frame();
			Check(desk.OfficeEmployee.MailingFirst, "moving phones down prioritizes the mailing tray");
			Check(!Shows("The new office instructions are on file."), "priority changes do not post a confirmation");
			ButtonNamed("PERSONNEL FILE").EmitSignal(Button.SignalName.Pressed);
			await Frame();
			// Marian's skills are all unset, so the file says one thing about the lot.
			Check(All().OfType<PaperModal>().Any(m => Shows("Poor all round.")), "personnel file opens with a reference remark");
			await CloseFolder();
			Check(desk.RestoreState(upstairs, out message), message);
			var oldPhoneArea = phoneButton.GetRect();
			panel.OpenAtTab("STAFF");
			await Frame();
			All().OfType<Button>().First(b => b.IsVisibleInTree() && b.Text == "OFFICE").EmitSignal(Button.SignalName.Pressed);
			await Frame();
			ButtonNamed("MOVE TO STOREFRONT").EmitSignal(Button.SignalName.Pressed);
			await Frame();
			Check(Shows("$145 due at handover"), "Detroit lease discloses the deposit and moving fee");
			ButtonNamed("SIGN LEASE").EmitSignal(Button.SignalName.Pressed);
			await CloseFolder();
			Check(desk.Office.MoveDay.HasValue && !desk.Office.Storefront && phoneButton.GetRect() == oldPhoneArea,
				"signing leaves the player in the original room");
			var moved = desk.CaptureState();
			moved.Secretary.Account.MoveDay = null;
			moved.Secretary.Account.Storefront = true;
			Check(desk.RestoreState(moved, out message), message);
			await Frame();
			var shopFront = roomViewport.GetNode<Node3D>("Storefront/Storefront shell");
			Check(shopFront.IsVisibleInTree() && !receiver.IsVisibleInTree() && phoneButton.GetRect() != oldPhoneArea &&
				!camera.GlobalTransform.IsEqualApprox(wideShot), "loading a storefront switches the model, camera and phone hotspot");
			Check(All().OfType<Node3D>().Count(n => n.Name.ToString().StartsWith("OfficeAshtrayWaste") && n.IsVisibleInTree())
				== moved.AshtrayBatches, "the storefront shows only the saved ashtray contents");
			await Screenshot("07-storefront");
			Check(desk.RestoreState(upstairs, out message), message);
			await Frame();
			Check(!shopFront.IsVisibleInTree() && receiver.IsVisibleInTree() && phoneButton.GetRect() == oldPhoneArea &&
				camera.GlobalTransform.IsEqualApprox(wideShot), "loading the walk-up restores its controls and camera");

			GD.Print($"CALLER_UI_CHECKS_PASS checks={checks}");
			GetTree().Quit(0);
		} catch (Exception ex) {
			GD.PrintErr($"CALLER_UI_CHECKS_FAIL after {checks} checks: {ex.Message}\n{ex.StackTrace}");
			GetTree().Quit(1);
		}
	}
}
