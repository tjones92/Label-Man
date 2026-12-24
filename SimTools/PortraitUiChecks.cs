using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

/// <summary>
/// The painted portraits in the game: one person keeps one face wherever they appear and ages with the calendar, a face
/// agrees with the name it carries, building the pictures leaves the world alone, and every photo gets its print. Windowed runs lay out
/// contact sheets of acts, managers and shop owners and photograph real pages.
///   --path . --resolution 1600x900 SimTools/PortraitUiChecks.tscn -- --seed=1001 --enable-genre-market-v2 --enable-artist-population-lifecycle
/// Screenshots go to SimLogs/portraits-*.png. Prints PORTRAIT_UI_CHECKS_PASS / _FAIL.
/// </summary>
public partial class PortraitUiChecks : Node {
	private int checks;
	private CanvasLayer sheet;

	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }
	private static IEnumerable<Node> Nodes(Node root) {
		if (root.IsQueuedForDeletion()) yield break;
		yield return root;
		foreach (Node child in root.GetChildren()) foreach (var node in Nodes(child)) yield return node;
	}
	private static bool Windowed => DisplayServer.GetName() != "headless";

	/// <summary>Waits for the studio, then for the last print to finish fading in.</summary>
	private async Task Developed() {
		ulong started = Time.GetTicksMsec(), last = started;
		float slowest = 0f;
		for (int i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
		while (!PortraitStudio.Idle) {
			await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
			ulong now = Time.GetTicksMsec();
			if (now - last > 250) GD.Print($"    {now - last} ms frame, {now - started} ms in");
			slowest = Mathf.Max(slowest, now - last);
			last = now;
			if (now - started > 40000) throw new InvalidOperationException("the studio did not finish in 40 seconds");
		}
		GD.Print($"  studio idle after {last - started} ms, longest frame {slowest:0} ms");
		await ToSignal(GetTree().CreateTimer(0.3), Timer.SignalName.Timeout);
	}

	private async Task Screenshot(string name) {
		await Developed();
		if (!Windowed) return;
		await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
		GetViewport().GetTexture().GetImage().SavePng(ProjectSettings.GlobalizePath($"res://SimLogs/portraits-{name}.png"));
	}

	private async Task Sheet(string name, IEnumerable<(PortraitPhoto Photo, string Caption)> photos) {
		sheet = new CanvasLayer { Layer = 90 };
		var paper = new ColorRect { Color = new Color("e6d3a0") };
		paper.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		sheet.AddChild(paper);
		var flow = new HFlowContainer { Theme = PaperTheme.Build() };
		flow.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect, Control.LayoutPresetMode.Minsize, 24);
		flow.AddThemeConstantOverride("h_separation", 18);
		flow.AddThemeConstantOverride("v_separation", 14);
		sheet.AddChild(flow);
		foreach (var (photo, caption) in photos) {
			var column = new VBoxContainer();
			column.AddChild(photo);
			var text = new Label { Text = caption, CustomMinimumSize = new Vector2(photo.CustomMinimumSize.X, 0), AutowrapMode = TextServer.AutowrapMode.WordSmart };
			text.AddThemeFontSizeOverride("font_size", 13);
			text.AddThemeColorOverride("font_color", PaperTheme.Ink);
			column.AddChild(text);
			flow.AddChild(column);
		}
		AddChild(sheet);
		await Screenshot(name);
		sheet.QueueFree();
	}

	public override async void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			var desk = PlayerDesk.Instance;
			var clock = TimeManager.Instance;
			await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
			Check(desk.FoundLabel("Portrait Checks", "detroit", FoundingArchetype.PromoMan, out string message), message);
			desk.DismissLienMorning();
			var acts = ArtistManager.Instance.GetAllArtists().Where(a => a.isActive && a.members.Count(m => m.isActive) > 0).ToList();

			// ── faces ──
			foreach (var act in acts.Take(400)) {
				var still = Portraits.Act(act);
				if (still.Count != Math.Min(4, act.members.Count(m => m.isActive)) || still.Any(s => act.members.All(m => Portraits.Member(act, m) != s)))
					throw new InvalidOperationException("the publicity still shows somebody else: " + act.stageName);
			}
			Check(true, "every publicity still shows the act's own members, as they look by themselves");
			var singer = acts[0].members[0];
			var date = clock.CurrentDate;
			var before = Portraits.Member(acts[0], singer);
			clock.RestoreClock(new GameDate(date.year + 8, date.month, date.day), clock.CurrentHour);
			var after = Portraits.Member(acts[0], singer);
			clock.RestoreClock(date, clock.CurrentHour);
			Check(after.Age == before.Age + 8 && after.Id == before.Id && after.Melanin == before.Melanin, "eight years on it is the same person, eight years older");
			var named = acts.SelectMany(a => a.members.Select(m => (Sitter: Portraits.Member(a, m), Background: NameGenerator.Instance.FirstNameBackground(m.firstName)))).ToList();
			GD.Print($"  {named.Count} musicians: names lean black {named.Count(n => n.Background > 0)}, white {named.Count(n => n.Background < 0)}, either {named.Count(n => n.Background == 0)}");
			Check(named.All(n => n.Background == 0 || n.Background > 0 == n.Sitter.Melanin >= 56), "complexion agrees with the name");
			var shops = desk.StopsInCity("detroit").Where(s => s.Kind == PlayerDesk.StopKind.Shop).ToList();
			Check(shops.Select(Portraits.Dealer).Distinct().Count() == shops.Count, "every shop has its own owner");

			var bookers = ArtistManager.Instance.GetAllArtists().Select(ManagerIdentity.Today).Where(w => w?.Kind == ManagerKind.ClubBooker).ToList();
			Check(bookers.Where(w => w.Name.StartsWith("Wilma ") || w.Name.StartsWith("Nell ")).All(w => w.Female) && bookers.Where(w => w.Name.StartsWith("Walt ")).All(w => !w.Female),
				"a booker's name and pronouns agree");

			// ── packing ──
			var plain = Image.CreateEmpty(420, 480, false, Image.Format.Rgba8);
			for (int y = 0; y < 480; y++) for (int x = 0; x < 420; x++) {
				float cover = Mathf.Clamp((x + y - 200) / 60f, 0f, 1f), tooth = ((x * 7 + y * 13) % 11 - 5) / 200f;
				plain.SetPixel(x, y, new Color((0.85f * y / 480f + tooth) * cover, (0.3f + 0.3f * x / 420f + tooth) * cover, (0.25f + tooth) * cover, cover));
			}
			plain.GenerateMipmaps();
			PortraitPacker.Pack(plain); // the first call also compiles it
			ulong packStart = Time.GetTicksUsec();
			var packed = PortraitPacker.Pack(plain);
			GD.Print($"  packed in {(Time.GetTicksUsec() - packStart) / 1000f:0.0} ms");
			Check(packed.GetData().Length < plain.GetData().Length / 3.9f, "a packed portrait takes a quarter of the memory");
			packed.Decompress();
			for (int level = 0; level < 5; level++) {
				byte[] was = plain.GetData(), now = packed.GetData();
				int from = (int)plain.GetMipmapOffset(level), size = (420 >> level) * (480 >> level) * 4, at = (int)packed.GetMipmapOffset(level);
				double miss = Enumerable.Range(0, size).Sum(i => Math.Pow(was[from + i] - now[at + i], 2)) / size;
				if (Math.Sqrt(miss) > 6) throw new InvalidOperationException($"packing changes the picture: level {level} is off by {Math.Sqrt(miss):0.0}");
				GD.Print($"  level {level} off by {Math.Sqrt(miss):0.00} of 255");
			}
			Check(true, "and still looks the same at every size");

			// ── painting ahead ──
			if (Windowed) {
				PortraitStudio.Open();
				ulong opened = Time.GetTicksMsec();
				while (!shops.All(s => PortraitStudio.Has(Portraits.Dealer(s))) && Time.GetTicksMsec() - opened < 30000) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
				Check(shops.All(s => PortraitStudio.Has(Portraits.Dealer(s))), $"the {shops.Count} shop owners in town are painted before anybody asks, in {Time.GetTicksMsec() - opened} ms");
			}

			// ── contact sheets ──
			PortraitPhoto Color(PortraitSitter sitter, Color backdrop) => new PortraitPhoto().Set(sitter, new Vector2(140, 175), PhotoFinish.Color, null, backdrop);
			var managed = acts.Select(a => (Act: a, Who: ManagerIdentity.Today(a))).Where(x => x.Who != null).GroupBy(x => x.Who.Kind).OrderBy(g => g.Key).ToList();
			await Sheet("managers", managed.SelectMany(g => g.Take(4)).Take(27).Select(x => {
				var sitter = Portraits.Manager(x.Act, x.Who);
				return (Color(sitter, Portraits.Backdrop(sitter.Id)), $"{x.Who.Name}, {sitter.Age}\n{x.Who.Kind}");
			}));
			await Sheet("owners", shops.Take(27).Select(s => (Color(Portraits.Dealer(s), Portraits.Backdrop(s.StopId)), $"{RolodexDirectory.DealerName(s)}\n{(s.Specialist ? s.Repertoire : "Broad stock")}")));
			await Sheet("acts", acts.GroupBy(a => a.primaryGenre).SelectMany(g => g.OrderByDescending(a => a.members.Count % 5).Take(2)).Take(27)
				.Select(a => (new PortraitPhoto().Set(Portraits.Act(a), new Vector2(140, 175), PhotoFinish.Glossy, a.artistId), $"{a.stageName}\n{a.primaryGenre}")));
			Check(PortraitStudio.Idle, "the studio finishes the sheets");

			// ── real pages ──
			var signed = acts.Where(a => string.IsNullOrEmpty(a.labelId)).OrderByDescending(a => a.members.Count == 4).ThenBy(a => a.artistId, StringComparer.Ordinal).Take(3).ToList();
			foreach (var act in signed) { act.labelId = desk.Label.labelId; desk.Label.roster.Add(act); }
			AddChild(GD.Load<PackedScene>("res://MainMenu.tscn").Instantiate());
			await Developed();
			var panel = Nodes(this).OfType<PlayerDeskPanel>().First(p => p.Name != "StudioWindow");
			foreach (string tab in new[] { "ROSTER", "BAND ROOM" }) {
				panel.OpenAtTab(tab);
				await Screenshot(tab.ToLowerInvariant().Replace(' ', '-'));
				var photos = Nodes(panel).OfType<PortraitPhoto>().Where(p => p.IsVisibleInTree()).ToList();
				Check(photos.Count > 0 && photos.All(p => p.Finish == PhotoFinish.Glossy), $"{tab} files its acts in black and white");
			}
			var detail = Nodes(GetTree().Root).OfType<ArtistDetailPanel>().First();
			detail.ShowArtist(signed[0].artistId, true);
			await Screenshot("act-file");
			detail.ClosePanel();
			var column = new HBoxContainer();
			column.AddChild(PaperExtras.PhotoSlot(signed[0]));
			sheet = new CanvasLayer { Layer = 90 };
			var newsprint = new ColorRect { Color = new Color("ece0c2") };
			newsprint.SetAnchorsPreset(Control.LayoutPreset.FullRect);
			sheet.AddChild(newsprint);
			column.Position = new Vector2(80, 60);
			column.Scale = new Vector2(2, 2);
			sheet.AddChild(column);
			AddChild(sheet);
			await Screenshot("newsprint");
			GD.Print($"PORTRAIT_UI_CHECKS_PASS ({checks} checks)");
			GetTree().Quit(0);
		} catch (Exception e) {
			GD.PrintErr("PORTRAIT_UI_CHECKS_FAIL: " + e);
			GetTree().Quit(1);
		}
	}
}
