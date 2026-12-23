using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;

/// <summary>Everything that decides a face. The Id carries the bones, so one person keeps one face everywhere they appear;
/// age moves with the calendar. Hair and outfit are one-based rows of portrait_dna.gd's tables.</summary>
public readonly record struct PortraitSitter(string Id, bool Female, int Age, int Melanin, int Hair, int Outfit);

/// <summary>
/// The game's side of the painted portraits (Portraits/README.md). Paints one sitter at a time through
/// portrait_renderer.gd, keeps the recent ones, and hands the texture to whichever photos are waiting for it. It draws from
/// no random stream and stores nothing in a save. Headless runs have no display to paint with, so photos stay on their
/// backdrop there.
/// </summary>
public partial class PortraitStudio : Node {
	/// <summary>A painted sitter, color premultiplied, and the lowest row (0 to 1) before the bust's torn edge.</summary>
	public sealed record Print(ImageTexture Texture, float Foot);

	private const string RendererPath = "res://Portraits/portrait_renderer.gd";
	private const int CacheLimit = 72;
	private static readonly Vector2I PrintSize = new(420, 480);
	private static PortraitStudio instance;

	private readonly Dictionary<PortraitSitter, Print> prints = new();
	private readonly LinkedList<PortraitSitter> recent = new();
	private readonly Dictionary<PortraitSitter, List<PortraitPhoto>> waiting = new();
	private readonly Queue<PortraitSitter> queue = new();
	private GodotObject dna;
	private Node renderer;
	private bool painting;

	/// <summary>True when nothing is left to paint. Checks wait on this before a screenshot.</summary>
	public static bool Idle => !Live || instance.waiting.Count == 0;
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
			var loading = ResourceLoader.LoadThreadedGetStatus(RendererPath);
			if (loading == ResourceLoader.ThreadLoadStatus.InProgress) return;
			if (loading != ResourceLoader.ThreadLoadStatus.Loaded || ((GDScript)ResourceLoader.LoadThreadedGet(RendererPath)).New().AsGodotObject() is not Node loaded) {
				GD.PushError("The portrait renderer did not load. Open the project in the editor once to import Portraits/Paint.");
				waiting.Clear();
				queue.Clear();
				SetProcess(false);
				return;
			}
			renderer = loaded;
			dna = GD.Load<GDScript>("res://Portraits/portrait_dna.gd");
			AddChild(renderer);
			// The studio keeps finished prints, so the booth needn't hold its large captures.
			renderer.Call("set_cache_limit", 1);
			return;
		}
		if (!painting && queue.Count > 0) PaintNext();
	}

	private async void PaintNext() {
		PortraitSitter sitter = queue.Dequeue();
		var photos = waiting[sitter];
		photos.RemoveAll(photo => !IsInstanceValid(photo) || photo.IsQueuedForDeletion());
		// A page that was redrawn or closed meanwhile no longer needs its people.
		if (photos.Count == 0) { waiting.Remove(sitter); return; }
		painting = true;
		try {
			int[] genes = dna.Call("from_seed", sitter.Id).AsInt32Array();
			genes[0] = Math.Clamp(sitter.Age, 18, 80);
			genes[1] = sitter.Melanin;
			genes[12] = sitter.Female ? 1 : 0;
			const int candidPose = -360;
			renderer.Call("request_portrait", genes, candidPose, sitter.Id, sitter.Hair, sitter.Outfit);
			var painted = await ToSignal(renderer, "portrait_ready");
			Image image = painted[0].As<Texture2D>().GetImage();
			// Off the main thread, so a page keeps moving while its photos come in.
			float foot = await Task.Run(() => {
				image.PremultiplyAlpha();
				image.Resize(PrintSize.X, PrintSize.Y, Image.Interpolation.Cubic);
				float row = FootOf(image);
				image.GenerateMipmaps();
				return row;
			});
			var print = new Print(ImageTexture.CreateFromImage(image), foot);
			prints[sitter] = print;
			recent.AddLast(sitter);
			while (recent.Count > CacheLimit) { prints.Remove(recent.First.Value); recent.RemoveFirst(); }
			waiting.Remove(sitter);
			foreach (PortraitPhoto photo in photos)
				if (IsInstanceValid(photo) && !photo.IsQueuedForDeletion()) photo.Develop(sitter, print);
		} catch (Exception e) {
			waiting.Remove(sitter);
			GD.PushError($"Portrait of {sitter.Id} failed: {e.Message}");
		} finally { painting = false; }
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
