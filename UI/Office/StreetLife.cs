using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The avenue outside the storefront going about its business: people walk by, stop at a window and move on, and cars pass,
/// pull out of the curb and pull in. Models come from Art/Office/build_street_life.py; the walk is worked out here.
///
/// It draws on its own fixed sequence and the engine's clock, never on a simulation stream, so none of it can move a seeded
/// run.
///
/// The office is a still picture, and drawing all of it takes far too long to do at every step somebody takes. So the view
/// through the glass is drawn apart, in two layers no bigger than the window: the shopfronts, which never change and always
/// stand behind everything, and the road with whatever moves on it. Only the road is drawn again, and only while something in
/// view is moving and the desk is not covered. street_window.gdshader puts the layers back together under the room.
/// Distances are metres across (X) and out from the shop (Deep, which is -Z), as in storefront_street.py.
/// </summary>
public partial class StreetLife : Node3D {
	private const float NearCurb = 8.7f, FarCurb = 22.2f, Offstage = 17f, Frame = 1f / 30f;
	private const uint RoomLayer = 1, ShopsLayer = 2, RoadLayer = 4;
	// The part of the 1656 x 950 picture that the window and the door take up.
	private static readonly Rect2I Glass = new(170, 0, 1070, 576);

	private readonly SubViewport room;
	private readonly TextureRect picture;
	private readonly Camera3D eye;
	private readonly Func<bool> watched;
	private readonly SubViewport shopsView, roadView;
	private readonly Camera3D shopsEye, roadEye;
	private readonly ShaderMaterial pane;
	private readonly Godot.Environment air;
	private Transform3D seenFrom;
	private float seenFov;
	private bool showing;

	/// <summary>Where the player sits when nothing has moved the view. From there only the glass needs drawing.</summary>
	public Transform3D Desk { get; set; }
	private readonly Random chance = new(1962);
	private readonly List<Walker> walkers = new();
	private readonly List<Car> cars = new();
	private readonly List<ShaderMaterial> finishes = new();
	private readonly Lane[] lanes = {
		new() { Deep = 13.2f, Way = 1, Wait = 6, Stall = new Vector2(4.55f, 10.05f) },
		new() { Deep = 17.4f, Way = -1, Wait = 2, Stall = new Vector2(-9.9f, 20.95f) },
	};
	private float walkWait, sinceFrame, crowd = 1;

	private sealed class Lane {
		public float Deep, Wait;
		public int Way;
		public Vector2 Stall;
		public Car Parked, Moving;
	}

	/// <summary>Builds the street for a room's view. Watched says whether the player can see it now.</summary>
	public StreetLife(TextureRect picture, SubViewport room, Func<bool> watched) {
		Name = "Street life";
		(this.picture, this.room, this.watched) = (picture, room, watched);
		eye = room.GetCamera3D();
		air = (Godot.Environment)room.GetNode<WorldEnvironment>("Environment").Environment.Duplicate();
		air.SsaoEnabled = false;
		(shopsView, shopsEye) = View("Shops view", ShopsLayer, false);
		(roadView, roadEye) = View("Road view", RoadLayer, true);
		pane = new ShaderMaterial { Shader = GD.Load<Shader>("res://UI/Office/street_window.gdshader") };

		(SubViewport, Camera3D) View(string name, uint layer, bool clear) {
			var view = new SubViewport { Name = name, TransparentBg = clear, Msaa3D = room.Msaa3D, GuiDisableInput = true,
				RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled };
			var camera = new Camera3D { Environment = air, CullMask = layer, Projection = Camera3D.ProjectionType.Frustum, Current = true };
			view.AddChild(camera);
			AddChild(view);
			return (view, camera);
		}
	}

	/// <summary>Sorts a street model into the layer it is drawn with. The sun is set to reach both.</summary>
	public static void Sort(Node3D model) {
		uint layer = model.Name.ToString() == "Street frontages" ? ShopsLayer : RoadLayer;
		foreach (var part in model.FindChildren("*", "VisualInstance3D", true, false).Append(model).OfType<VisualInstance3D>()) part.Layers = layer;
	}

	/// <summary>Puts the street behind the glass, or gives the picture back to the room upstairs.</summary>
	public void Show(bool on) {
		showing = on;
		room.TransparentBg = on;
		eye.CullMask = on ? RoomLayer : 0xFFFFF;
		picture.Material = on ? pane : null;
		if (on) Look();
	}

	/// <summary>Draws the whole street again from where the room is now seen.</summary>
	public void Look() {
		if (!showing) return;
		(seenFrom, seenFov) = (eye.GlobalTransform, eye.Fov);
		var whole = new Rect2I(Vector2I.Zero, room.Size);
		var part = seenFrom.IsEqualApprox(Desk) ? Glass : whole;
		float pixel = 2 * Mathf.Tan(Mathf.DegToRad(seenFov) / 2) / whole.Size.Y;
		var middle = (Vector2)part.Position + (Vector2)part.Size / 2 - (Vector2)whole.Size / 2;
		foreach (var (view, camera) in new[] { (shopsView, shopsEye), (roadView, roadEye) }) {
			view.Size = part.Size;
			camera.GlobalTransform = seenFrom;
			camera.SetFrustum(pixel * part.Size.Y * eye.Near, new Vector2(middle.X, -middle.Y) * pixel * eye.Near, eye.Near, eye.Far);
			view.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
		}
		pane.SetShaderParameter("shops", shopsView.GetTexture());
		pane.SetShaderParameter("road", roadView.GetTexture());
		pane.SetShaderParameter("pane", new Vector4((float)part.Position.X / whole.Size.X, (float)part.Position.Y / whole.Size.Y,
			(float)part.Size.X / whole.Size.X, (float)part.Size.Y / whole.Size.Y));
	}

	public override void _Ready() {
		var models = GD.Load<PackedScene>("res://UI/Office/street_life.glb").Instantiate<Node3D>();
		var paintwork = GD.Load<Shader>("res://UI/Office/street_car.gdshader");
		// The people are coloured on their vertices.
		StandardMaterial3D Painted(float roughness) => new() { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = roughness, MetallicSpecular = .4f };
		var skins = new Dictionary<string, Material> {
			["Street skin"] = Painted(.62f), ["Street hair"] = Painted(.58f), ["Street cloth"] = Painted(.95f), ["Street leather"] = Painted(.38f) };
		foreach (var rig in models.FindChildren("*", "Skeleton3D", true, false).OfType<Skeleton3D>().ToArray()) {
			var body = rig.GetParent<Node3D>();
			body.GetParent().RemoveChild(body);
			body.Owner = null;
			AddChild(body);
			foreach (var part in rig.GetChildren().OfType<MeshInstance3D>())
				for (int i = 0; i < part.Mesh.GetSurfaceCount(); i++)
					if (skins.TryGetValue(part.Mesh.SurfaceGetMaterial(i)?.ResourceName ?? "", out var skin)) part.SetSurfaceOverrideMaterial(i, skin);
			walkers.Add(new Walker(body, rig));
		}
		walkers.Sort((a, b) => string.CompareOrdinal(a.Body.Name, b.Body.Name));
		MeshInstance3D Model(string name) => models.GetNode<MeshInstance3D>(name);
		var wheel = Model("Wheel").Mesh;
		foreach (string style in new[] { "Sedan", "Finned sedan", "Wagon", "Cab", "Sedan", "Finned sedan", "Sedan" }) {
			var car = new Car(style, Model(style).Mesh, wheel, paintwork, cars.Count);
			AddChild(car.Body);
			finishes.AddRange(car.Finishes);
			cars.Add(car);
		}
		models.Free();
		foreach (var part in FindChildren("*", "VisualInstance3D", true, false).OfType<VisualInstance3D>()) part.Layers = RoadLayer;

		// Two cars stay at the far curb all day; one place on each side of the street changes hands.
		cars[2].Repaint(6, .55f);
		cars[2].Stand(.35f, 20.95f, -1);
		cars[1].Repaint(3, .85f);
		cars[1].Stand(6.7f, 20.9f, -1);
		Park(lanes[0], cars[0], 0, .45f);
		Park(lanes[1], cars[4], 1, .35f);
		// Walk the street in before anybody looks, so it never opens empty.
		for (int i = 0; i < 700; i++) Advance(.1f);
		Settle();
	}

	private static void Park(Lane lane, Car car, int colour, float wear) {
		car.Repaint(colour, wear);
		car.Stand(lane.Stall.X, lane.Stall.Y, lane.Way);
		lane.Parked = car;
	}

	public override void _Process(double delta) {
		if (!showing) return;
		if (eye.GlobalTransform != seenFrom || eye.Fov != seenFov) Look();
		if (!watched()) return;
		sinceFrame += (float)delta;
		if (sinceFrame < Frame) return;
		Advance(Mathf.Min(sinceFrame, .1f));
		sinceFrame = 0;
		if (Settle()) roadView.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
	}

	/// <summary>Sets the light the paint mirrors, and how busy the street is at this hour.</summary>
	public void Light(float day, float sunset, Color sun, Vector3 sunFrom) {
		crowd = Mathf.Lerp(.45f, 1f, day);
		var sky = new Color(.035f, .045f, .085f).Lerp(new Color(.72f, .84f, 1f).Lerp(new Color(1f, .72f, .50f), sunset * .8f), day);
		var walls = new Color(.05f, .055f, .08f).Lerp(sun * 1.1f, day);
		foreach (var finish in finishes) {
			finish.SetShaderParameter("sky", new Vector3(sky.R, sky.G, sky.B));
			finish.SetShaderParameter("daylight", new Vector3(walls.R, walls.G, walls.B));
			finish.SetShaderParameter("sun", new Vector3(sun.R, sun.G, sun.B) * day);
			finish.SetShaderParameter("sun_from", sunFrom);
			finish.SetShaderParameter("shop_lights", Mathf.Lerp(.95f, .22f, day));
		}
		foreach (var car in cars) car.Lamps(1 - Mathf.SmoothStep(.25f, .7f, day));
		var indoors = room.GetNode<WorldEnvironment>("Environment").Environment;
		(air.FogEnabled, air.FogLightColor, air.AmbientLightEnergy) = (true, indoors.FogLightColor, indoors.AmbientLightEnergy);
		Look();
	}

	private float Between(float low, float high) => low + (high - low) * chance.NextSingle();

	private void Advance(float dt) {
		foreach (var walker in walkers) walker.Advance(dt, this);
		walkWait -= dt;
		if (walkWait <= 0) {
			walkWait = Between(2f, 7f) / crowd;
			if (walkers.Count(w => w.Out) < Mathf.RoundToInt(5 * crowd)) SendWalker();
		}
		foreach (var lane in lanes) {
			lane.Moving?.Advance(dt);
			if (lane.Moving is { Busy: false }) {
				if (!lane.Moving.Out) lane.Moving = null;
				else (lane.Parked, lane.Moving) = (lane.Moving, null);
			}
			if (lane.Moving != null || (lane.Wait -= dt) > 0) continue;
			lane.Wait = Between(5f, 17f) / crowd;
			SendCar(lane);
		}
	}

	private void SendWalker() {
		var idle = walkers.Where(w => !w.Out).ToArray();
		if (idle.Length == 0) return;
		var walker = idle[chance.Next(idle.Length)];
		int way = chance.Next(2) == 0 ? 1 : -1;
		// People keep to the right, and nobody shares a line, so no two ever walk through each other.
		bool near = chance.Next(3) == 0;
		float[] lines = near ? way > 0 ? new[] { 7.95f, 7.5f } : new[] { 6.2f, 6.65f }
			: way > 0 ? new[] { 23.15f, 23.55f } : new[] { 24.0f, 24.45f };
		float line = lines.FirstOrDefault(l => !walkers.Any(w => w.Out && w.Line == l));
		if (line == 0) return;
		bool browse = !near && chance.Next(3) == 0;
		(float west, float east) = near ? (-5.2f, 3.9f) : (-14.5f, 10f);   // just out of sight at either end
		walker.Send(way > 0 ? west : east, line, way, way > 0 ? east : west, browse ? Between(-9f, 6f) : null, Between(9f, 26f), Between(.93f, 1.08f));
	}

	private void SendCar(Lane lane) {
		bool shift = chance.Next(5) == 0;
		if (lane.Parked != null && shift) {
			lane.Moving = lane.Parked;
			lane.Parked = null;
			lane.Moving.Leave(lane.Stall, lane.Deep, lane.Way);
			return;
		}
		var idle = cars.Where(c => !c.Out).ToArray();
		if (idle.Length == 0) return;
		var car = idle[chance.Next(idle.Length)];
		car.Repaint(chance.Next(Car.Colours.Length), Between(.15f, .9f));
		lane.Moving = car;
		if (lane.Parked == null && chance.Next(2) == 0 && car.Style != "Cab") car.Arrive(lane.Stall, lane.Deep, lane.Way);
		else car.Pass(lane.Deep, lane.Way, Between(7f, 10f));
	}

	/// <summary>Puts everything where it now is, and says whether any of it moved in view.</summary>
	private bool Settle() {
		bool InView(Vector3 at, float half) => roadEye.IsPositionInFrustum(at)
			|| roadEye.IsPositionInFrustum(at + Vector3.Right * half) || roadEye.IsPositionInFrustum(at + Vector3.Left * half);
		bool moved = false;
		foreach (var walker in walkers) moved |= walker.Settle() && InView(walker.Body.Position + Vector3.Up, .6f);
		foreach (var car in cars) moved |= car.Settle() && InView(car.Body.Position + Vector3.Up * .8f, 2.8f);
		return moved;
	}

	/// <summary>The road is crowned, and drops a curb's height below the walks.</summary>
	private static float Ground(float deep) => deep is <= NearCurb or >= FarCurb ? 0
		: -.13f + .10f * Mathf.Min(deep - NearCurb, FarCurb - deep) / ((FarCurb - NearCurb) / 2);

	// ---- walking ------------------------------------------------------------------------------------------

	private sealed class Walker {
		// Joint angles through one stride of an ordinary walk, in degrees, every tenth of it from the heel landing.
		private static readonly float[] Hip = { 25, 22, 14, 5, -4, -10, -5, 10, 22, 27 };
		private static readonly float[] Knee = { 4, 14, 17, 12, 7, 11, 35, 58, 47, 16 };
		private static readonly float[] Ankle = { 0, -4, 2, 6, 9, 6, -15, -8, 0, 1 };
		private static readonly float[] Toes = { 0, 0, 0, 0, 4, 20, 22, 4, 0, 0 };

		// The models hold their arms out by SPREAD in street_people.py, less a little so they hang clear of the hips.
		private const float ArmSpread = .40f - .05f;

		public readonly Node3D Body;
		public bool Out { get; private set; }
		public float Line { get; private set; }
		private readonly Skeleton3D rig;
		private readonly Dictionary<string, int> bones = new();
		private readonly Quaternion[] before, after;
		private readonly Vector3 root;
		private readonly float size, reach, stride, pace;
		private readonly bool leftBag, rightBag;
		private float x, end, speed, brisk = 1, phase, heading, bearing, stay;
		private float? stop;
		private int way;
		private bool standing, drawn;

		public Walker(Node3D body, Skeleton3D rig) {
			Body = body;
			this.rig = rig;
			size = body.Scale.X;
			before = new Quaternion[rig.GetBoneCount()];
			after = new Quaternion[rig.GetBoneCount()];
			for (int i = 0; i < rig.GetBoneCount(); i++) {
				bones[rig.GetBoneName(i).ToString().Replace('_', '.')] = i;
				int parent = rig.GetBoneParent(i);
				var above = parent < 0 ? Quaternion.Identity : rig.GetBoneGlobalRest(parent).Basis.GetRotationQuaternion();
				before[i] = above.Inverse();
				after[i] = rig.GetBoneGlobalRest(i).Basis.GetRotationQuaternion();
			}
			root = rig.GetBoneRest(bones["pelvis"]).Origin;
			int number = int.Parse(new string(body.Name.ToString().Where(char.IsDigit).ToArray()));
			bool woman = number is 1 or 4 or 6 or 8 or 10;
			reach = woman ? .80f : 1f;
			rightBag = number is 1 or 6;
			leftBag = number is 3 or 4 or 8 or 10;
			// The standing foot travels back this far in the middle four tenths of a stride, so the shoe never skates.
			stride = (Foot(.06f).X - Foot(.42f).X) / .36f * size;
			pace = stride * (woman ? .98f : .92f);
			body.Hide();
		}

		public void Send(float from, float line, int way, float to, float? stop, float stay, float brisk) {
			(x, Line, this.way, end, this.stop, this.stay, this.brisk) = (from, line, way, to, stop, stay, brisk);
			Out = true;
			standing = false;
			speed = pace * brisk;
			heading = bearing = way > 0 ? 0 : Mathf.Pi;
		}

		public void Advance(float dt, StreetLife street) {
			if (!Out) return;
			float left = stop is float spot ? (spot - x) * way : float.MaxValue;
			if (standing) {
				if ((stay -= dt) <= 0) (standing, stop) = (false, null);
			} else if (left <= .02f) standing = true;
			float wanted = standing ? 0 : Mathf.Min(pace * brisk, Mathf.Sqrt(Mathf.Max(0, left) * 1.6f) + .05f);
			speed = Mathf.MoveToward(speed, wanted, dt * 2.2f);
			// Someone at a shop window turns to face it.
			bearing = standing ? Mathf.Pi / 2 + way * .22f : way > 0 ? 0 : Mathf.Pi;
			float turned = Mathf.MoveToward(heading, bearing, dt * 2.6f);
			moving = speed > .001f || turned != heading;
			heading = turned;
			x += way * speed * dt;
			phase = Mathf.PosMod(phase + speed * dt / stride, 1f);
			if ((x - end) * way > 0) Out = false;
		}

		private bool moving;

		public bool Settle() {
			bool changed = moving && Out || Out != drawn;
			Body.Visible = drawn = Out;
			if (!Out || !changed) return changed;
			Body.Position = new Vector3(x, 0, -Line);
			Body.Rotation = new Vector3(0, heading, 0);
			Body.Scale = Vector3.One * size;
			Pose(Mathf.Clamp(speed / (pace * .8f), 0, 1));
			return true;
		}

		private static float At(float[] keys, float t) {
			t = Mathf.PosMod(t, 1f) * keys.Length;
			int i = (int)t % keys.Length, n = keys.Length;
			return Mathf.DegToRad(Mathf.CubicInterpolate(keys[i], keys[(i + 1) % n], keys[(i + n - 1) % n], keys[(i + 2) % n], t - (int)t));
		}

		private void Turn(string bone, float forward, float twist = 0, float lean = 0) {
			int i = bones[bone];
			var turn = new Quaternion(Vector3.Up, twist) * new Quaternion(Vector3.Back, forward) * new Quaternion(Vector3.Right, lean);
			rig.SetBonePoseRotation(i, (before[i] * turn * after[i]).Normalized());
		}

		/// <summary>Bends an arm at the elbow or wrist as if it had been modelled hanging straight.</summary>
		private void Bend(string bone, float forward, float lower) {
			int i = bones[bone];
			var down = new Quaternion(Vector3.Right, lower);
			rig.SetBonePoseRotation(i, (before[i] * down.Inverse() * new Quaternion(Vector3.Back, forward) * down * after[i]).Normalized());
		}

		/// <summary>The lowest point of a shoe below the hip, walking straight ahead: X is how far forward it is.</summary>
		private Vector2 Foot(float t, float walk = 1) {
			float hip = At(Hip, t) * reach * walk, knee = hip - At(Knee, t) * walk, foot = knee + At(Ankle, t) * walk;
			static Vector2 Swing(float angle, float ahead, float down) =>
				new(ahead * Mathf.Cos(angle) + down * Mathf.Sin(angle), ahead * Mathf.Sin(angle) - down * Mathf.Cos(angle));
			var ankle = Swing(hip, .004f, .43f) + Swing(knee, -.004f, .405f);
			var heel = ankle + Swing(foot, -.05f, .083f);
			var ball = ankle + Swing(foot, .115f, .083f);
			var tip = ball + Swing(foot + At(Toes, t) * walk, .075f, 0);
			var low = heel.Y < ball.Y ? heel : ball;
			return new Vector2(ankle.X, Mathf.Min(low.Y, tip.Y));
		}

		private void Pose(float walk) {
			float sway = Mathf.Sin(phase * Mathf.Tau), wide = Mathf.Cos(phase * Mathf.Tau);
			float low = Mathf.Min(Foot(phase, walk).Y, Foot(phase + .5f, walk).Y);
			rig.SetBonePosePosition(bones["pelvis"], root + new Vector3(0, -low - .918f, -.018f * sway * walk));
			Turn("pelvis", 0, .07f * wide * walk, .025f * sway * walk);
			Turn("spine", -.03f * walk, -.06f * wide * walk, -.02f * sway * walk);
			Turn("chest", -.02f * walk, -.09f * wide * walk, -.01f * sway * walk);
			Turn("neck", .03f * walk, .04f * wide * walk);
			Turn("head", .02f * walk, .04f * wide * walk);
			Leg("L", phase);
			Leg("R", phase + .5f);
			Arm("L", -wide, leftBag);
			Arm("R", wide, rightBag);

			void Leg(string side, float t) {
				Turn("thigh." + side, At(Hip, t) * reach * walk);
				Turn("shin." + side, -At(Knee, t) * walk);
				Turn("foot." + side, At(Ankle, t) * walk);
				Turn("toe." + side, At(Toes, t) * walk);
			}
			void Arm(string side, float swing, bool bag) {
				float far = bag ? .13f : .36f * reach;
				float lower = side == "L" ? -ArmSpread : ArmSpread;
				Turn("upperarm." + side, (swing * far + .02f) * walk + .03f, 0, lower);
				Bend("forearm." + side, bag ? .10f : (.24f + .20f * swing) * walk + .12f, lower);
				Bend("hand." + side, bag ? -.10f - swing * far * walk * .8f : .05f, lower);
			}
		}
	}

	// ---- driving ------------------------------------------------------------------------------------------

	private sealed class Car {
		// Bodies and roofs in the lacquers of the time.
		public static readonly (string Body, string Roof, float Flake)[] Colours = {
			("2b4f57", "c4beaa", .75f), ("b8b19d", "b8b19d", .15f), ("22375a", "22375a", .8f), ("571d1c", "571d1c", .6f), ("1c2129", "bfb9a6", .5f),
			("7c8185", "454a4f", .9f), ("7b8d78", "c6c0ad", .6f), ("9c8355", "9c8355", .85f), ("151517", "151517", .3f), ("643023", "c4beaa", .7f) };
		private const string Taxi = "c8901f";

		public readonly Node3D Body = new();
		public readonly string Style;
		public readonly List<ShaderMaterial> Finishes = new();
		public bool Out { get; private set; }
		public bool Busy { get; private set; }
		private readonly MeshInstance3D shell;
		private readonly Node3D[] hubs = new Node3D[4];
		private readonly ShaderMaterial paint, roof, headlamp, tailLamp, sign;
		private float x, speed, cruise, rolled, lane, lean;
		private Vector2 stall;
		private int way;
		private enum Trip { Pass, Leave, Arrive }
		private Trip trip;
		private bool drawn, changed;

		public Car(string style, Mesh mesh, Mesh wheel, Shader paintwork, int number) {
			Style = style;
			Body.Name = $"Car {number + 1}";
			shell = new MeshInstance3D { Mesh = mesh };
			Body.AddChild(shell);
			ShaderMaterial Finish(string tone, float mirror, float rim, float body = 0) {
				var made = new ShaderMaterial { Shader = paintwork };
				made.SetShaderParameter("tone", new Color(tone));
				made.SetShaderParameter("mirror", mirror);
				made.SetShaderParameter("rim", rim);
				made.SetShaderParameter("body", body);
				made.SetShaderParameter("seed", number * 1.37f);
				Finishes.Add(made);
				return made;
			}
			paint = Finish("808080", .27f, .95f, 1);
			roof = Finish("808080", .20f, .92f, 1);
			headlamp = Finish("e8e6da", .22f, .8f);
			tailLamp = Finish("8e1f1a", .10f, .7f);
			sign = Finish("e6d9ae", .05f, .5f);
			var made = new Dictionary<string, ShaderMaterial> {
				["Car paint"] = paint, ["Car roof"] = roof, ["Car headlamp"] = headlamp, ["Car tail lamp"] = tailLamp, ["Car sign"] = sign,
				["Car chrome"] = Finish("dfe2e4", .85f, 1f), ["Car glass"] = Finish("0d1214", .12f, .85f), ["Car shadow"] = Finish("101012", 0, .05f),
				["Car tire"] = Finish("19191a", 0, .06f), ["Car whitewall"] = Finish("c9c4b4", 0, .06f), ["Car plate"] = Finish("b88f34", .03f, .3f) };
			void Dress(MeshInstance3D part) {
				for (int i = 0; i < part.Mesh.GetSurfaceCount(); i++)
					if (made.TryGetValue(part.Mesh.SurfaceGetMaterial(i)?.ResourceName ?? "", out var finish)) part.SetSurfaceOverrideMaterial(i, finish);
			}
			Dress(shell);
			for (int i = 0; i < 4; i++) {
				bool left = i % 2 == 0;
				hubs[i] = new Node3D { Position = new Vector3(i < 2 ? 1.60f : -1.42f, .345f, left ? -.80f : .80f) };
				var tire = new MeshInstance3D { Mesh = wheel };
				Dress(tire);
				hubs[i].AddChild(tire);
				Body.AddChild(hubs[i]);
			}
			Body.Hide();
		}

		public void Repaint(int colour, float wear) {
			var (body, top, flake) = Colours[colour];
			if (Style == "Cab") (body, top, flake, wear) = (Taxi, Taxi, .1f, .6f);
			paint.SetShaderParameter("tone", new Color(body));
			roof.SetShaderParameter("tone", new Color(top));
			paint.SetShaderParameter("flake", flake);
			roof.SetShaderParameter("flake", top == body ? flake : .1f);
			foreach (var finish in Finishes) finish.SetShaderParameter("wear", wear);
		}

		public void Lamps(float dark) {
			headlamp.SetShaderParameter("glow", dark * 2.2f);
			tailLamp.SetShaderParameter("glow", dark * 1.6f);
			sign.SetShaderParameter("glow", dark * 1.1f);
		}

		public void Stand(float x, float deep, int way) {
			(this.x, stall, this.way, lane, speed, trip) = (x, new Vector2(x, deep), way, deep, 0, Trip.Arrive);
			Out = changed = true;
		}

		public void Pass(float lane, int way, float cruise) {
			(x, this.lane, this.way, this.cruise, speed, trip) = (-way * (Offstage + 3), lane, way, cruise, cruise, Trip.Pass);
			Out = Busy = true;
		}

		public void Leave(Vector2 stall, float lane, int way) {
			(this.stall, this.lane, this.way, cruise, speed, trip) = (stall, lane, way, 8f, 0, Trip.Leave);
			Busy = true;
		}

		public void Arrive(Vector2 stall, float lane, int way) {
			Pass(lane, way, 7f);
			(this.stall, trip) = (stall, Trip.Arrive);
		}

		/// <summary>How far out from the shop the car runs at a place along its way: over to or from the curb in one easy bend.</summary>
		private float Deep(float at) {
			if (trip == Trip.Pass) return lane;
			float along = (at - stall.X) * way * (trip == Trip.Leave ? 1 : -1);
			return Mathf.Lerp(stall.Y, lane, Mathf.SmoothStep(.4f, 9.5f, along));
		}

		public void Advance(float dt) {
			if (!Busy) return;
			float was = speed;
			if (trip == Trip.Arrive) {
				float left = (stall.X - x) * way;
				speed = Mathf.Min(speed, Mathf.Sqrt(Mathf.Max(0, left) * 2 * 1.5f) + .03f);
				if (left < .02f) { speed = 0; Busy = false; }
			} else speed = Mathf.MoveToward(speed, cruise, dt * 1.7f);
			lean = Mathf.Lerp(lean, Busy ? Mathf.Clamp((speed - was) / dt, -2f, 2f) * .006f : 0, Mathf.Min(1, dt * 5));
			x += way * speed * dt;
			rolled = Mathf.PosMod(rolled + speed * dt / .345f, Mathf.Tau);
			changed = true;
			if (x * way > Offstage + 3) Out = Busy = false;
		}

		public bool Settle() {
			bool shown = changed || Out != drawn;
			changed = false;
			Body.Visible = drawn = Out;
			if (!Out || !shown) return shown;
			// The back wheels follow the bend a wheelbase behind the front ones, which steer into it.
			float front = Deep(x + 1.60f * way), back = Deep(x - 1.42f * way);
			float slope = Mathf.Atan2(front - back, 3.02f * way);
			float steer = Mathf.Atan2(Deep(x + 2.4f * way) - Deep(x + 1.0f * way), 1.4f * way) - slope;
			float deep = Mathf.Lerp(back, front, 1.42f / 3.02f);
			Body.Position = new Vector3(x, Ground(deep) - .012f, -deep);
			Body.Rotation = new Vector3(0, slope, 0);
			shell.Rotation = new Vector3(0, 0, lean);
			for (int i = 0; i < 4; i++) {
				bool left = i % 2 == 0;
				hubs[i].Rotation = new Vector3(0, (i < 2 ? Mathf.Clamp(steer * 1.8f, -.5f, .5f) : 0) + (left ? 0 : Mathf.Pi), 0);
				((Node3D)hubs[i].GetChild(0)).Rotation = new Vector3(0, 0, left ? -rolled : rolled);
			}
			return true;
		}
	}
}
