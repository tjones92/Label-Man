using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Godot;

/// <summary>Everything that decides a face. The Id carries the bones, so one person keeps one face everywhere they appear;
/// age moves with the calendar. Hair and outfit are one-based rows of portrait_dna.gd's tables.</summary>
public readonly record struct PortraitSitter(string Id, bool Female, int Age, int Melanin, int Hair, int Outfit);

/// <summary>
/// The game's side of the painted portraits (Portraits/README.md). Paints one sitter at a time through
/// portrait_renderer.gd, keeps the recent ones, and hands the texture to whichever photos are waiting for it. Paint files
/// load in the background for the next few sitters while one is painted. When nobody is waiting it paints the people the
/// player is likely to meet, at a pace that leaves the frame rate alone. It draws from no random stream and stores nothing
/// in a save. Headless runs have no display to paint with, so photos stay on their backdrop there.
/// </summary>
public partial class PortraitStudio : Node {
	/// <summary>A painted sitter, color premultiplied, and the lowest row (0 to 1) before the bust's torn edge.</summary>
	public sealed record Print(ImageTexture Texture, float Foot);
	private sealed record Order(PortraitSitter Sitter, int[] Genes, string[] Files, bool Early = false);

	private const string RendererPath = "res://Portraits/portrait_renderer.gd";
	// Prints are packed to 0.27 MB each, so this is about 70 MB.
	private const int CacheLimit = 256, AheadLimit = 160;
	private const double AheadPause = 0.1;
	// Up to four files apiece of hair and clothes, within what portrait_shelf.gd keeps.
	private const int LoadAhead = 4;
	private static readonly Vector2I PrintSize = new(420, 480);
	/// <summary>Painted once at the start and shown to nobody, so the shaders are built before the first real face.</summary>
	private static readonly PortraitSitter Rehearsal = new("rehearsal", false, 40, 50, 1, 5);
	private static PortraitStudio instance;

	private readonly Dictionary<PortraitSitter, Print> prints = new();
	private readonly LinkedList<PortraitSitter> recent = new();
	private readonly Dictionary<PortraitSitter, List<PortraitPhoto>> waiting = new();
	private readonly Queue<PortraitSitter> queue = new();
	private readonly List<Order> next = new();
	private readonly Queue<PortraitSitter> ahead = new();
	private (GameDate Date, string City) aheadFor, now;
	private double quiet, settled;
	private GodotObject dna, shelf;
	private Node renderer;
	private SubViewport printer;
	private ViewportTexture proof;
	private bool painting;

	/// <summary>True when nothing is left to paint. Checks wait on this before a screenshot.</summary>
	public static bool Idle => !Live || instance.waiting.Count == 0;
	/// <summary>Whether this person's print is already on hand.</summary>
	internal static bool Has(PortraitSitter sitter) => Live && instance.prints.ContainsKey(sitter);
	private static bool Live => instance != null && IsInstanceValid(instance);

	/// <summary>Loads the paint in the background. The office calls this as it opens, so the first face doesn't stall a page.</summary>
	public static void Open() {
		if (Live || DisplayServer.GetName() == "headless" || Engine.GetMainLoop() is not SceneTree tree) return;
		instance = new PortraitStudio { Name = "PortraitStudio", ProcessMode = ProcessModeEnum.Always };
		tree.Root.CallDeferred(Node.MethodName.AddChild, instance);
	}

	/// <summary>The finished print, or null while it is painted; the photo is told when it's ready.</summary>
	internal static Print Request(PortraitSitter sitter, PortraitPhoto photo) {
		Open();
		return Live ? instance.Find(sitter, photo) : null;
	}

	private Print Find(PortraitSitter sitter, PortraitPhoto photo) {
		if (prints.TryGetValue(sitter, out Print print)) {
			recent.Remove(sitter);
			recent.AddLast(sitter);
			return print;
		}
		if (!waiting.TryGetValue(sitter, out var photos)) {
			waiting[sitter] = photos = new List<PortraitPhoto>();
			queue.Enqueue(sitter);
		}
		photos.Add(photo);
		return null;
	}

	public override void _Ready() => ResourceLoader.LoadThreadedRequest(RendererPath);

	public override void _Process(double delta) {
		if (renderer == null) {
			var loadingRenderer = ResourceLoader.LoadThreadedGetStatus(RendererPath);
			if (loadingRenderer == ResourceLoader.ThreadLoadStatus.InProgress) return;
			if (loadingRenderer != ResourceLoader.ThreadLoadStatus.Loaded || ((GDScript)ResourceLoader.LoadThreadedGet(RendererPath)).New().AsGodotObject() is not Node loaded) {
				GD.PushError("The portrait renderer did not load. Open the project in the editor once to import Portraits/Paint.");
				waiting.Clear();
				queue.Clear();
				SetProcess(false);
				return;
			}
			renderer = loaded;
			dna = GD.Load<GDScript>("res://Portraits/portrait_dna.gd");
			SetUp();
			return;
		}
		while (next.Count < LoadAhead && queue.Count > 0) {
			PortraitSitter sitter = queue.Dequeue();
			if (Wanted(sitter)) next.Add(Prepare(sitter));
		}
		if (painting) return;
		if (next.Count == 0) { PaintAhead(delta); return; }
		quiet = 0;
		if (!shelf.Call("ready", next[0].Files).AsBool()) return;
		Order order = next[0];
		next.RemoveAt(0);
		if (order.Sitter == Rehearsal || order.Early || Wanted(order.Sitter)) Paint(order);
	}

	/// <summary>One likely face at a time, a moment apart. The list is drawn up again each day and in each town,
	/// once the clock has stopped running.</summary>
	private void PaintAhead(double delta) {
		quiet += delta;
		if (quiet < AheadPause) return;
		quiet = 0;
		if (PlayerDesk.Instance is not { Label: not null } desk || TimeManager.Instance is not { } clock) return;
		var here = (clock.CurrentDate, desk.CurrentCityId);
		settled = here.Equals(now) ? settled + AheadPause : 0;
		now = here;
		if (settled < 1) return;
		if (!here.Equals(aheadFor)) {
			aheadFor = here;
			ahead.Clear();
			foreach (PortraitSitter sitter in Portraits.Likely(desk).Distinct().Take(AheadLimit)) if (!prints.ContainsKey(sitter)) ahead.Enqueue(sitter);
			return;
		}
		while (ahead.TryDequeue(out PortraitSitter sitter)) {
			if (prints.ContainsKey(sitter) || waiting.ContainsKey(sitter)) continue;
			next.Add(Prepare(sitter) with { Early = true });
			return;
		}
	}

	/// <summary>The printer is a viewport around the renderer. Godot draws inner viewports first, so the sitter, the finish
	/// and the print all come out of one frame.</summary>
	private void SetUp() {
		printer = new SubViewport { Size = PrintSize, TransparentBg = true, RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled };
		printer.AddChild(renderer);
		printer.AddChild(new TextureRect {
			ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, Size = PrintSize, Texture = ((SubViewport)renderer).GetTexture(),
			Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Portraits/portrait_shrink.gdshader") }
		});
		AddChild(printer);
		proof = printer.GetTexture();
		// A scrap that nobody sees builds the shader every photo is shown through.
		var scrap = new SubViewport { Size = new(8, 8), RenderTargetUpdateMode = SubViewport.UpdateMode.Once };
		scrap.AddChild(new ColorRect { Size = new(8, 8), Material = new ShaderMaterial { Shader = GD.Load<Shader>("res://Portraits/portrait_print.gdshader") } });
		AddChild(scrap);
		shelf = GD.Load<GDScript>("res://Portraits/portrait_shelf.gd").New().AsGodotObject();
		next.Insert(0, Prepare(Rehearsal));
		shelf.Call("fetch_faces");
	}

	/// <summary>A page that was redrawn or closed meanwhile no longer needs its people.</summary>
	private bool Wanted(PortraitSitter sitter) {
		if (!waiting.TryGetValue(sitter, out var photos)) return false;
		photos.RemoveAll(photo => !IsInstanceValid(photo) || photo.IsQueuedForDeletion());
		if (photos.Count == 0) waiting.Remove(sitter);
		return photos.Count > 0;
	}

	private Order Prepare(PortraitSitter sitter) {
		int[] genes = dna.Call("from_seed", sitter.Id).AsInt32Array();
		genes[0] = Math.Clamp(sitter.Age, 18, 80);
		genes[1] = sitter.Melanin;
		genes[12] = sitter.Female ? 1 : 0;
		string[] files = renderer.Call("paint_files", genes, sitter.Id, sitter.Hair, sitter.Outfit).AsStringArray();
		shelf.Call("fetch", files);
		return new Order(sitter, genes, files);
	}

	// ---- one sitter ---------------------------------------------------------------------------------------

	private async void Paint(Order order) {
		PortraitSitter sitter = order.Sitter;
		painting = true;
		bool seated = true;
		try {
			const int candidPose = -360;
			renderer.Call("request_portrait", order.Genes, candidPose, sitter.Id, sitter.Hair, sitter.Outfit);
			printer.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
			await ToSignal(renderer, "portrait_ready");
			// Reading at once would stall until the graphics card catches up. By the next frame it has.
			await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
			Image shot = proof.GetImage();
			// The next sitter can take the chair while this one dries.
			painting = seated = false;
			float foot = await Task.Run(() => {
				float row = FootOf(shot);
				shot.GenerateMipmaps();
				return row;
			});
			var finished = new Print(ImageTexture.CreateFromImage(shot), foot);
			prints[sitter] = finished;
			recent.Remove(sitter);
			recent.AddLast(sitter);
			while (recent.Count > CacheLimit) { prints.Remove(recent.First.Value); recent.RemoveFirst(); }
			if (waiting.Remove(sitter, out var photos))
				foreach (PortraitPhoto photo in photos)
					if (IsInstanceValid(photo) && !photo.IsQueuedForDeletion()) photo.Develop(sitter, finished);
			// Packing takes longer than the rest, so the photo goes up first and its texture shrinks in place.
			if (OS.HasFeature("s3tc")) finished.Texture.SetImage(await Task.Run(() => PortraitPacker.Pack(shot)));
		} catch (Exception e) {
			if (seated) painting = false;
			waiting.Remove(sitter);
			GD.PushError($"Portrait of {sitter.Id} failed: {e.Message}");
		}
	}

	/// <summary>The lowest row that is solid cloth across the middle half of the picture.</summary>
	private static float FootOf(Image image) {
		byte[] pixels = image.GetData();
		int width = image.GetWidth(), height = image.GetHeight();
		for (int y = height - 1; y > height / 2; y--) {
			int solid = 0;
			for (int x = width / 4; x < width * 3 / 4; x++) if (pixels[(y * width + x) * 4 + 3] > 245) solid++;
			if (solid > width * 47 / 100) return (y - 3f) / height;
		}
		return 0.9f;
	}
}
