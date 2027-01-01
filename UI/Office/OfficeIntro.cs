using System;
using System.Collections.Generic;
using Godot;

/// <summary>The morning of 1 January 1960 (inner-life §3.1): a hungover walk into the office, the lawyer's letter on the
/// desk, the drawer, the voice that talks him out of it, and then the desk camera, where "What do you remember?" opens
/// the founding pages. Nothing here touches the sim: the holder isn't picked until the founding answers are in.</summary>
public partial class OfficeIntro : Control {
	// The walk: door, threshold, past the credenza and round the desk to stand over the letter.
	// The clock is zero as he reaches for the door: before that he comes down the hall to it.
	private const float HallFrom = -2.1f, WalkDuration = 10.45f, LetterAt = 9.95f;
	// Seated timeline (s from the moment the letter goes down).
	private const float SitEnd = 1.3f, LookDrawer = 2.2f, DrawerOpens = 3.1f, ReachFrom = 3.6f, LiftFrom = 4.3f, LiftTo = 5.6f,
		CockAt = 5.9f, RaiseFrom = 6.3f, RaiseTo = 8.3f, VoiceAt = 7.75f;
	// Return timeline (s from the choice).
	private const float LowerTo = 1.0f, DropFrom = 1.3f, DropTo = 2.4f, AwayTo = 3.0f, TossFrom = 2.65f, TossTo = 3.3f,
		CloseFrom = 3.45f, CloseTo = 4.1f, ReturnEnd = 4.9f;
	private const float DrawerTravel = .32f;

	private enum Beat { Walk, Letter, Seat, Voice, Return }

	private readonly record struct Shot(float Time, Vector3 Position, Vector3 Target, float Roll, float Fov) {
		public Quaternion Facing => Look(Position, Target, Roll);
	}

	private static readonly Vector3 LetterSpot = new(-.05f, .849f, -.52f);
	private static readonly Vector3 LetterStand = new(-.42f, 1.52f, .02f);
	// The right-hand pedestal's top drawer, front face centre (build_office.py: x 0.88, front y .28, z .6515).
	private static readonly Vector3 DrawerFront = new(.88f, .6515f, -.268f);
	private static readonly Transform3D GunRest = new(Basis.FromEuler(new Vector3(0, Mathf.DegToRad(-62f), Mathf.DegToRad(90f))), new Vector3(.02f, -.036f, -.13f));
	// Where the letter ends up: thrown in on top of the gun.
	private static readonly Transform3D LetterAway = new(Basis.FromEuler(new Vector3(Mathf.DegToRad(3f), Mathf.DegToRad(8f), Mathf.DegToRad(-4f))), new Vector3(.028f, -.010f, -.20f));
	private static readonly Transform3D LetterRest = new(Basis.FromEuler(new Vector3(0, Mathf.DegToRad(9f), 0)), LetterSpot);
	private static readonly Vector3 Wrist = new(.010f, -.034f, .100f);
	private static readonly Transform3D GunHeld = new(Basis.FromEuler(new Vector3(Mathf.DegToRad(6f), Mathf.DegToRad(14f), Mathf.DegToRad(-6f))), new Vector3(.09f, -.11f, -.40f));
	private static readonly Vector3 GunNearFace = new(.01f, -.05f, -.28f), Mouth = new(0, -.075f, 0);

	private ColorRect fade, haze;
	private ShaderMaterial hazeMaterial;
	private Control letter, voicePanel;
	private VBoxContainer voiceLog, voiceOptions;
	private Button skip;
	private AudioStreamPlayer foley, sfx;
	private Camera3D deskCamera, camera;
	private Node3D door, set, props, doorDress, drawer, gun, cylinder, hammer, hand, sleeve, letterSheet, well;
	private CpuParticles3D dust;
	private MeshInstance3D desk, handSkin;
	private Mesh deskWhole;
	private OmniLight3D hallLight, ceilingLight;
	private Vector3 closedDoorRotation, seat, deskForward;
	private Viewport.Msaa deskMsaa;
	private Shot[] shots;
	private Action onSeated;
	private Beat beat;
	private float elapsed, beatTime, clock, deskFov;
	private float hazeNow = 1, vignetteNow = 1.1f, desatNow, hazeGoal = 1, vignetteGoal = 1.1f, desatGoal;
	private readonly HashSet<string> cues = new();
	private RichTextLabel typing;
	private float typed;
	private Action afterTyping;
	private bool bulletRefused;
	private readonly Dictionary<string, AudioStream> sounds = new();

	public SubViewport Room { get; init; }
	public bool IsPlaying { get; private set; }

	public override void _Ready() {
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		MouseFilter = MouseFilterEnum.Stop;
		set = Room?.GetNodeOrNull<Node3D>("Office/OfficeIntroSet");
		set?.Hide();

		hazeMaterial = new ShaderMaterial { Shader = new Shader { Code = HazeShader } };
		haze = new ColorRect { Name = "Hangover", Material = hazeMaterial, MouseFilter = MouseFilterEnum.Ignore };
		AddChild(haze);
		haze.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		fade = new ColorRect { Name = "Fade", Color = Colors.Black, MouseFilter = MouseFilterEnum.Ignore };
		AddChild(fade);
		fade.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

		letter = BuildLetter();
		AddChild(letter);
		voicePanel = BuildVoicePanel();
		AddChild(voicePanel);

		skip = new Button { Name = "SkipIntro", Text = "SKIP INTRO  ·  ESC", MouseDefaultCursorShape = CursorShape.PointingHand };
		skip.AddThemeFontOverride("font", PaperTheme.SansBold);
		skip.AddThemeFontSizeOverride("font_size", 16);
		AddChild(skip);
		skip.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomRight);
		skip.OffsetLeft = -216;
		skip.OffsetRight = -28;
		skip.OffsetTop = -67;
		skip.OffsetBottom = -25;
		skip.Pressed += Skip;
		foley = new AudioStreamPlayer { Stream = GD.Load<AudioStream>("res://UI/Office/office_entry.wav"), VolumeDb = -5f };
		AddChild(foley);
		sfx = new AudioStreamPlayer { VolumeDb = -4f, MaxPolyphony = 4 };
		AddChild(sfx);
		BuildSounds();
		SetProcess(false);
		SetProcessInput(false);
		Hide();
	}

	public bool Play(Action finished) {
		if (Visible || Room == null) return false;
		deskCamera = Room.GetCamera3D();
		door = Room.GetNodeOrNull<Node3D>("Office/OfficeDoorHinge");
		desk = Room.GetNodeOrNull<MeshInstance3D>("Office/Desk and credenza");
		var model = GD.Load<PackedScene>("res://UI/Office/intro_props.glb");
		Node3D seatEye = Room.GetNodeOrNull<Node3D>("Office/OfficeSeatEye");
		hallLight = Room.GetNodeOrNull<OmniLight3D>("IntroHallLight");
		ceilingLight = Room.GetNodeOrNull<OmniLight3D>("IntroCeilingLight");
		if (deskCamera == null || door == null || seatEye == null || set == null || desk == null || model == null) return false;

		closedDoorRotation = door.RotationDegrees;
		if (set is MeshInstance3D mesh) mesh.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
		set.Show();
		hallLight?.Show();
		ceilingLight?.Show();
		camera = new Camera3D { Name = "IntroCamera", Near = .025f, Far = deskCamera.Far };
		Room.AddChild(camera);
		seat = seatEye.GlobalPosition;
		deskForward = -deskCamera.GlobalTransform.Basis.Z;
		deskFov = deskCamera.Fov;
		shots = EntranceShots();
		PlaceProps(model.Instantiate<Node3D>());
		onSeated = finished;
		elapsed = HallFrom;
		beatTime = clock = 0;
		beat = Beat.Walk;
		cues.Clear();
		bulletRefused = false;
		hazeNow = hazeGoal = 1; vignetteNow = vignetteGoal = 1.1f; desatNow = desatGoal = 0;
		IsPlaying = true;
		skip.Disabled = false;
		skip.Show();
		fade.Color = Colors.Black;
		haze.Show();
		letter.Hide();
		voicePanel.Hide();
		Show();
		SetProcess(true);
		SetProcessInput(true);
		PlaceWalk(HallFrom);
		camera.MakeCurrent();
		// The desk is rendered once with MSAA; the walk renders every frame, where FXAA costs a third less on
		// integrated GPUs under the Compatibility renderer (24 -> 34 fps measured on an AMD APU).
		deskMsaa = Room.Msaa3D;
		Room.Msaa3D = Viewport.Msaa.Disabled;
		Room.ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Fxaa;
		Room.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
		return true;
	}

	// ── input ───────────────────────────────────────────────────────────────────────────────────────

	public override void _Input(InputEvent input) {
		if (input.IsEcho() || !input.IsPressed()) return;
		if (input.IsActionPressed("ui_cancel")) {
			GetViewport().SetInputAsHandled();
			if (IsPlaying && !skip.Disabled) Skip();
			return;
		}
		if (beat == Beat.Letter && letter.Visible && input.IsActionPressed("ui_accept")) {
			GetViewport().SetInputAsHandled();
			SetLetterDown();
		} else if (beat == Beat.Voice) {
			if (typing != null && (input.IsActionPressed("ui_accept") || input is InputEventMouseButton)) {
				FinishTyping();
				GetViewport().SetInputAsHandled();
			} else if (input is InputEventKey key && key.Keycode is >= Key.Key1 and <= Key.Key9) {
				int index = (int)(key.Keycode - Key.Key1);
				if (index < voiceOptions.GetChildCount() && voiceOptions.GetChild(index) is Button { Disabled: false } option) {
					GetViewport().SetInputAsHandled();
					option.EmitSignal(BaseButton.SignalName.Pressed);
				}
			}
		}
	}

	// ── the clock ───────────────────────────────────────────────────────────────────────────────────

	public override void _Process(double delta) {
		float dt = (float)delta;
		clock += dt;
		beatTime += dt;
		switch (beat) {
			case Beat.Walk:
				elapsed = Mathf.Min(elapsed + dt, WalkDuration);
				PlaceWalk(elapsed);
				Cue("hall-1", -1.55f, elapsed, "step");
				Cue("hall-2", -.80f, elapsed, "step");
				if (elapsed >= 0 && cues.Add("entry")) foley.Play();   // the latch, the walk and the chair are one recording
				// Eyes open slowly on the door, and shut once on the way across the room.
				float open = 1f - Mathf.SmoothStep(HallFrom + .15f, -1.0f, elapsed);
				float blink = Bump(6.30f, 6.48f, 6.80f, elapsed) * .88f;
				fade.Color = new Color(0, 0, 0, Mathf.Max(open, blink));
				skip.Modulate = new Color(1, 1, 1, Mathf.SmoothStep(HallFrom + .4f, HallFrom + 1.1f, elapsed));
				hazeGoal = 1f - .3f * Mathf.SmoothStep(3f, 9f, elapsed);
				vignetteGoal = .62f + .6f * (1f - Mathf.SmoothStep(HallFrom, -.6f, elapsed));
				if (elapsed >= LetterAt) PickUpLetter();
				break;
			case Beat.Letter:
				PlaceWalk(WalkDuration, .7f);
				break;
			case Beat.Seat:
			case Beat.Voice:
				SeatedBeat(beat == Beat.Voice ? Mathf.Min(beatTime, RaiseTo) : beatTime);
				if (beat == Beat.Seat && beatTime >= VoiceAt) OpenVoice();
				if (beat == Beat.Voice) {
					// Colour comes back while he talks: paradise awaits.
					desatGoal = .12f;
					vignetteGoal = .8f;
					hazeGoal = .45f;
					Type(dt);
				}
				break;
			case Beat.Return:
				ReturnBeat(beatTime);
				break;
		}
		float k = 1f - Mathf.Exp(-dt * 2.5f);
		hazeNow = Mathf.Lerp(hazeNow, hazeGoal, k);
		vignetteNow = Mathf.Lerp(vignetteNow, vignetteGoal, k);
		desatNow = Mathf.Lerp(desatNow, desatGoal, k);
		hazeMaterial.SetShaderParameter("haze", hazeNow);
		hazeMaterial.SetShaderParameter("vignette", vignetteNow);
		hazeMaterial.SetShaderParameter("desat", desatNow);
		hazeMaterial.SetShaderParameter("t", clock);
	}

	// ── the walk ────────────────────────────────────────────────────────────────────────────────────

	private void PlaceWalk(float time, float sway = 1f) {
		int i = 0;
		while (i < shots.Length - 2 && time >= shots[i + 1].Time) i++;
		Shot a = shots[i], b = shots[i + 1];
		Shot before = shots[Math.Max(0, i - 1)], after = shots[Math.Min(i + 2, shots.Length - 1)];
		float span = b.Time - a.Time;
		float t = Mathf.Clamp((time - a.Time) / span, 0, 1);
		float ease = Mathf.SmoothStep(0, 1, t);
		float stride = (Mathf.SmoothStep(HallFrom, HallFrom + .4f, time) * (1 - Mathf.SmoothStep(-.75f, -.25f, time)))
			+ (Mathf.SmoothStep(.85f, 1.3f, time) * (1 - Mathf.SmoothStep(2.75f, 3.10f, time)))
			+ (Mathf.SmoothStep(4.15f, 4.6f, time) * (1 - Mathf.SmoothStep(9.38f, 9.98f, time)));
		float gait = Mathf.Sin((time - .75f) * Mathf.Tau / .64f);
		Vector3 position = a.Position.CubicInterpolateInTime(b.Position, before.Position, after.Position,
			t, span, before.Time - a.Time, after.Time - a.Time);
		// A heavy, uneven step: the low beat lands harder on one foot than the other.
		position += Vector3.Up * (.034f * stride * gait) + Vector3.Down * (.012f * stride * Mathf.Max(0, Mathf.Sin((time - .75f) * Mathf.Tau / 1.28f)));
		// He catches himself once, lurching into the room off the bookcase side.
		float lurch = Bump(5.05f, 5.35f, 5.95f, time);
		position += new Vector3(.07f, -.06f, .02f) * lurch;
		PlaceCamera(position, a.Facing.Slerp(b.Facing, ease), Mathf.Lerp(a.Fov, b.Fov, ease), sway, 6f * lurch, -5f * lurch);
		// Fully open before the first step across; shut and latched before the walk passes in front of it.
		float swing = Mathf.SmoothStep(.25f, 1.30f, time) * (1 - Mathf.SmoothStep(3.05f, 4.15f, time));
		door.RotationDegrees = closedDoorRotation + Vector3.Up * (-91f * swing);
	}

	/// <summary>Every pose goes through here: a slow, seasick drift on top, in the camera's own frame.</summary>
	private void PlaceCamera(Vector3 position, Quaternion facing, float fov, float sway, float extraRoll = 0, float extraPitch = 0) {
		float t = clock;
		var basis = new Basis(facing);
		Vector3 drift = new(Mathf.Sin(t * 1.13f) * .020f + Mathf.Sin(t * .47f + 1.3f) * .013f, Mathf.Sin(t * .83f + .4f) * .008f, 0);
		float roll = (Mathf.Sin(t * .91f + .7f) * 2.0f + Mathf.Sin(t * .37f) * 1.3f) * sway + extraRoll;
		float yaw = Mathf.Sin(t * .61f + 2f) * 1.1f * sway;
		float pitch = Mathf.Sin(t * .73f) * .8f * sway + extraPitch;
		basis *= Basis.FromEuler(new Vector3(Mathf.DegToRad(pitch), Mathf.DegToRad(yaw), Mathf.DegToRad(roll)));
		camera.GlobalTransform = new Transform3D(basis, position + basis * drift * sway);
		camera.Fov = fov;
	}

	// ── the letter ──────────────────────────────────────────────────────────────────────────────────

	private void PickUpLetter() {
		beat = Beat.Letter;
		beatTime = 0;
		letterSheet.Hide();
		Play("paper");
		skip.Modulate = Colors.White;
		letter.Show();
		letter.Modulate = new Color(1, 1, 1, 0);
		letter.Position = new Vector2(0, 120);
		var rise = CreateTween().SetParallel().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out);
		rise.TweenProperty(letter, "position:y", 0f, .65f);
		rise.TweenProperty(letter, "modulate:a", 1f, .45f);
		hazeGoal = .55f;
		vignetteGoal = .75f;
	}

	private void SetLetterDown() {
		if (beat != Beat.Letter) return;
		beat = Beat.Seat;
		beatTime = 0;
		letterSheet.Show();
		Play("paper");
		var drop = CreateTween().SetParallel().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.In);
		drop.TweenProperty(letter, "position:y", 160f, .45f);
		drop.TweenProperty(letter, "modulate:a", 0f, .40f);
		drop.Chain().TweenCallback(Callable.From(letter.Hide));
		hazeGoal = .6f;
		vignetteGoal = .7f;
	}

	// ── the chair, the drawer ───────────────────────────────────────────────────────────────────────

	private Quaternion SeatFacing(Vector3 target) => Look(seat, target, 0);
	private Vector3 DrawerLook => DrawerFront + new Vector3(0, -.03f, DrawerTravel * .55f);
	private Vector3 HeldLook => seat + deskForward.Slide(Vector3.Up).Normalized() + Vector3.Down * .42f;

	private void SeatedBeat(float t) {
		float sit = Mathf.SmoothStep(0, SitEnd, t);
		Vector3 position = LetterStand.Lerp(seat, sit) + Vector3.Down * (.05f * Bump(.85f, 1.05f, 1.45f, t));
		Quaternion facing = Look(LetterStand, LetterSpot, 0).Slerp(SeatFacing(seat + deskForward), Mathf.SmoothStep(.1f, 1.4f, t));
		facing = facing.Slerp(SeatFacing(DrawerLook), Mathf.SmoothStep(LookDrawer, LookDrawer + 1.1f, t));
		facing = facing.Slerp(SeatFacing(HeldLook), Mathf.SmoothStep(LiftFrom + .2f, LiftTo, t));
		// The room narrows as the gun comes up.
		float raise = Mathf.SmoothStep(RaiseFrom, RaiseTo, t);
		PlaceCamera(position, facing, Mathf.Lerp(Mathf.Lerp(52f, deskFov, sit), deskFov - 7f, raise), Mathf.Lerp(.7f, .3f, sit));

		Cue("sit", .75f, t, "sit");
		Cue("drawer", DrawerOpens, t, "drawer-open");
		SetDrawer(Mathf.SmoothStep(DrawerOpens, DrawerOpens + .85f, t));

		Transform3D rest = drawer.GlobalTransform * GunRest;
		if (t < LiftFrom) gun.GlobalTransform = rest;
		else if (t < LiftTo) gun.GlobalTransform = Arc(rest, Held(), Mathf.SmoothStep(LiftFrom, LiftTo, t), .07f);
		else gun.GlobalTransform = Held().InterpolateWith(NearFace(beat == Beat.Voice ? 1f : 0f), raise);
		// The hand comes in open from below the frame and closes on the butt.
		float reach = Mathf.SmoothStep(ReachFrom, LiftFrom - .08f, t);
		PlaceHand(t >= ReachFrom, 1f - reach, 1f - Mathf.SmoothStep(LiftFrom - .35f, LiftFrom + .05f, t), raise);
		Cue("cock", CockAt, t, "cock");
		float back = Mathf.SmoothStep(CockAt, CockAt + .14f, t);
		Cock(back, back, Mathf.SmoothStep(CockAt - .45f, CockAt - .06f, t) * (1f - Mathf.SmoothStep(CockAt + .16f, CockAt + .6f, t)));

		if (beat == Beat.Seat && t > RaiseFrom) {
			desatGoal = .6f * raise;
			vignetteGoal = .7f + .6f * raise;
			hazeGoal = .6f - .3f * raise;
		}
	}

	private void ReturnBeat(float t) {
		Quaternion facing = SeatFacing(HeldLook).Slerp(SeatFacing(DrawerLook), Mathf.SmoothStep(DropFrom, DropTo - .1f, t));
		facing = facing.Slerp(SeatFacing(seat + deskForward), Mathf.SmoothStep(CloseFrom + .15f, ReturnEnd - .1f, t));
		PlaceCamera(seat, facing, Mathf.Lerp(deskFov - 7f, deskFov, Mathf.SmoothStep(0, LowerTo, t)), .3f * (1f - Mathf.SmoothStep(CloseTo, ReturnEnd - .2f, t)));

		Transform3D rest = drawer.GlobalTransform * GunRest;
		if (t < LowerTo) gun.GlobalTransform = NearFace(0).InterpolateWith(Held(), Mathf.SmoothStep(0, LowerTo, t));
		else if (t < DropFrom) gun.GlobalTransform = Held();
		else gun.GlobalTransform = Arc(Held(), rest, Mathf.SmoothStep(DropFrom, DropTo, t), .06f);
		Cue("uncock", LowerTo, t, "uncock");
		Cock(1f - Mathf.SmoothStep(LowerTo - .1f, LowerTo + .12f, t), 1f,
			Mathf.SmoothStep(LowerTo - .55f, LowerTo - .12f, t) * (1f - Mathf.SmoothStep(LowerTo + .14f, LowerTo + .5f, t)));
		float away = Mathf.SmoothStep(DropTo + .05f, AwayTo, t);
		PlaceHand(t < AwayTo, away, Mathf.SmoothStep(DropTo - .1f, DropTo + .25f, t), 1f - Mathf.SmoothStep(0, LowerTo, t));

		// The letter goes in after it. Out of sight; that is the whole of the plan.
		Cue("toss", TossFrom, t, "paper");
		float toss = Mathf.SmoothStep(TossFrom, TossTo, t);
		Transform3D letterPose = Arc(LetterRest, drawer.GlobalTransform * LetterAway, toss, .16f);
		letterPose.Basis *= new Basis(Vector3.Back, Mathf.DegToRad(-24f) * Mathf.Sin(Mathf.Pi * toss));
		letterSheet.GlobalTransform = letterPose;

		Cue("close", CloseFrom, t, "drawer-close");
		SetDrawer(1f - Mathf.SmoothStep(CloseFrom, CloseTo, t));
		desatGoal = 0;
		vignetteGoal = .5f;
		hazeGoal = .35f;
		if (t >= ReturnEnd) SeatPlayer();
	}

	private Transform3D Held() => camera.GlobalTransform * GunHeld;

	/// <summary>Muzzle toward the mouth, stopped short. While the voice talks the hand shakes.</summary>
	private Transform3D NearFace(float shake) {
		Vector3 at = GunNearFace + new Vector3(Mathf.Sin(clock * 23f) * .0012f, Mathf.Sin(clock * 17f + 1f) * .0010f, Mathf.Sin(clock * 11f) * .0015f) * shake;
		var local = new Transform3D(Basis.LookingAt(Mouth - at, Vector3.Up), at);
		return camera.GlobalTransform * local;
	}

	private static Transform3D Arc(Transform3D from, Transform3D to, float w, float lift) {
		Transform3D x = from.InterpolateWith(to, w);
		x.Origin += Vector3.Up * (lift * Mathf.Sin(Mathf.Pi * w));
		return x;
	}

	private void SetDrawer(float open) => drawer.GlobalPosition = DrawerFront + new Vector3(0, 0, DrawerTravel * open);

	private void Cock(float back, float turned, float thumb) {
		hammer.Rotation = new Vector3(Mathf.DegToRad(36f) * back, 0, 0);
		cylinder.Rotation = new Vector3(0, 0, Mathf.DegToRad(60f) * turned);
		handSkin.Set("blend_shapes/Thumb", thumb);
	}

	/// <summary>The hand rides on the gun. Away from it (<paramref name="away"/> 1) it waits below the right of the frame.</summary>
	private void PlaceHand(bool shown, float away, float open, float raised) {
		hand.Visible = sleeve.Visible = shown;
		if (!shown) return;
		Transform3D off = new(gun.GlobalBasis, camera.GlobalTransform * new Vector3(.40f, -.52f, -.34f));
		hand.GlobalTransform = away <= 0 ? gun.GlobalTransform : Arc(gun.GlobalTransform, off, away, .05f);
		handSkin.Set("blend_shapes/Open", open);
		Vector3 wrist = hand.GlobalTransform * Wrist;
		// The elbow swings out to the side as the wrist turns back on itself.
		Vector3 elbow = camera.GlobalTransform * new Vector3(.34f, -.52f, -.05f).Lerp(new Vector3(.36f, -.40f, -.30f), raised);
		Vector3 along = ((elbow - wrist).Normalized() + hand.GlobalBasis.Z.Normalized() * .35f).Normalized();
		Vector3 side = hand.GlobalBasis.X.Slide(along).Normalized();
		sleeve.GlobalTransform = new Transform3D(new Basis(side, along, side.Cross(along)), wrist);
	}

	// ── the voice ───────────────────────────────────────────────────────────────────────────────────

	private const string VoiceName = "A VOICE, SOMEWHERE BEHIND THE HANGOVER";
	private static readonly Color VoiceInk = new("e0a94a"), NarrationInk = new("cbbfa6"), YouInk = new("8fb3c9");

	private void OpenVoice() {
		beat = Beat.Voice;
		foreach (Node child in voiceLog.GetChildren()) child.QueueFree();
		ClearOptions();
		voicePanel.Show();
		voicePanel.Modulate = new Color(1, 1, 1, 0);
		CreateTween().TweenProperty(voicePanel, "modulate:a", 1f, .25f);
		Say(VoiceName, VoiceInk,
			"Whoa, whoa, hold on there, buddy! We're not gonna let you do that. Listen, this is the deal: paradise awaits. " +
			"We have a whole new decade before us—unlimited potential. Are you gonna let one bad deal take that from you? " +
			"Now, calm down, and let's make a smart choice. You can either put that bullet in our head, or you can offer " +
			"yourself up to the ever-hungry maw of infinite, living possibility. What's it gonna be, [i]Label Man[/i]?",
			ShowChoice);
	}

	private void ShowChoice() {
		ClearOptions();
		AddOption("Put that bullet in our head.", bulletRefused, () => {
			bulletRefused = true;
			ClearOptions();
			Say(null, NarrationInk, "Your hand won't do it. Your hand, it turns out, has plans for the decade.", ShowChoice);
		});
		AddOption("Offer yourself up to the ever-hungry maw of infinite, living possibility.", false, () => {
			ClearOptions();
			Say("YOU", YouInk, "\"Okay. Okay. The maw.\"", () =>
				Say(VoiceName, VoiceInk, "Atta boy. Now put that thing back in the drawer, nice and slow. We've got a label to start.", () =>
					AddOption("[Put it back in the drawer.]", false, PutItBack)));
		});
	}

	private void PutItBack() {
		ClearOptions();
		var close = CreateTween();
		close.TweenProperty(voicePanel, "modulate:a", 0f, .35f);
		close.TweenCallback(Callable.From(voicePanel.Hide));
		beat = Beat.Return;
		beatTime = 0;
	}

	private void Say(string speaker, Color ink, string text, Action then) {
		var line = new RichTextLabel {
			BbcodeEnabled = true, FitContent = true, ScrollActive = false, SizeFlagsHorizontal = SizeFlags.ExpandFill,
			MouseFilter = MouseFilterEnum.Ignore, AutowrapMode = TextServer.AutowrapMode.WordSmart,
		};
		line.AddThemeFontOverride("normal_font", PaperTheme.Serif);
		line.AddThemeFontOverride("italics_font", PaperTheme.SerifItalic);
		line.AddThemeFontOverride("bold_font", PaperTheme.SansBold);
		line.AddThemeFontSizeOverride("normal_font_size", 19);
		line.AddThemeFontSizeOverride("italics_font_size", 19);
		line.AddThemeFontSizeOverride("bold_font_size", 15);
		line.AddThemeColorOverride("default_color", new Color("ece3cf"));
		string head = speaker == null ? "" : $"[color=#{ink.ToHtml(false)}][b]{speaker}[/b][/color] — ";
		line.Text = speaker == null ? $"[color=#{ink.ToHtml(false)}][i]{text}[/i][/color]" : head + text;
		line.VisibleCharacters = speaker == null ? 0 : speaker.Length + 3;
		voiceLog.AddChild(line);
		typing = line;
		typed = line.VisibleCharacters;
		afterTyping = then;
	}

	private void Type(float dt) {
		if (typing == null) return;
		typed += dt * 62f;
		typing.VisibleCharacters = (int)typed;
		if (typed >= typing.GetTotalCharacterCount()) FinishTyping();
	}

	private void FinishTyping() {
		if (typing == null) return;
		typing.VisibleCharacters = -1;
		typing = null;
		Action then = afterTyping;
		afterTyping = null;
		then?.Invoke();
	}

	private void ClearOptions() {
		foreach (Node child in voiceOptions.GetChildren()) {
			voiceOptions.RemoveChild(child);
			child.QueueFree();
		}
	}

	private void AddOption(string text, bool spent, Action pick) {
		int number = voiceOptions.GetChildCount() + 1;
		var option = new Button {
			Text = $"{number}.  {text}", Disabled = spent, Alignment = HorizontalAlignment.Left,
			AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill,
			MouseDefaultCursorShape = CursorShape.PointingHand, FocusMode = FocusModeEnum.None,
		};
		option.AddThemeFontOverride("font", PaperTheme.SansSemiBold);
		option.AddThemeFontSizeOverride("font_size", 17);
		option.AddThemeColorOverride("font_color", new Color("d8643a"));
		option.AddThemeColorOverride("font_hover_color", new Color("ffd7a1"));
		option.AddThemeColorOverride("font_pressed_color", new Color("ffd7a1"));
		option.AddThemeColorOverride("font_disabled_color", new Color(1, 1, 1, .28f));
		var flat = new StyleBoxFlat { BgColor = Colors.Transparent, ContentMarginTop = 6, ContentMarginBottom = 6, ContentMarginLeft = 4 };
		var hover = new StyleBoxFlat { BgColor = new Color(1, 1, 1, .06f), ContentMarginTop = 6, ContentMarginBottom = 6, ContentMarginLeft = 4 };
		foreach (string state in new[] { "normal", "pressed", "disabled", "focus" }) option.AddThemeStyleboxOverride(state, flat);
		option.AddThemeStyleboxOverride("hover", hover);
		option.Pressed += () => { if (!option.Disabled) pick(); };
		voiceOptions.AddChild(option);
	}

	// ── skip and hand-off ───────────────────────────────────────────────────────────────────────────

	private void Skip() {
		if (!IsPlaying || skip.Disabled) return;
		SetProcess(false);
		skip.Disabled = true;
		foley.Stop();
		sfx.Stop();
		var cut = CreateTween();
		cut.TweenProperty(fade, "color:a", 1f, .21f);
		cut.TweenCallback(Callable.From(SeatPlayer));
	}

	private void SeatPlayer() {
		if (!IsPlaying) return;
		SetProcess(false);
		skip.Hide();
		foley.Stop();
		letter.Hide();
		voicePanel.Hide();
		haze.Hide();
		typing = null;
		afterTyping = null;
		deskCamera.MakeCurrent();
		camera.QueueFree();
		foreach (Node prop in new Node[] { props, doorDress, well, dust }) prop?.QueueFree();
		props = doorDress = drawer = gun = cylinder = hammer = hand = sleeve = letterSheet = well = null;
		handSkin = null;
		dust = null;
		desk.Mesh = deskWhole;
		deskWhole = null;
		door.RotationDegrees = closedDoorRotation;
		set.Hide();
		hallLight?.Hide();
		ceilingLight?.Hide();
		Room.Msaa3D = deskMsaa;
		Room.ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Disabled;
		Room.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
		IsPlaying = false;
		onSeated?.Invoke();
		onSeated = null;

		if (fade.Color.A < .001f) {
			EndTransition();
			return;
		}
		var reveal = CreateTween();
		reveal.TweenProperty(fade, "color:a", 0f, .43f).SetTrans(Tween.TransitionType.Sine);
		reveal.TweenCallback(Callable.From(EndTransition));
	}

	private void EndTransition() {
		Hide();
		SetProcessInput(false);
	}

	// ── shots ───────────────────────────────────────────────────────────────────────────────────────

	private static Quaternion Look(Vector3 from, Vector3 to, float roll) =>
		(Basis.LookingAt(to - from) * new Basis(Vector3.Back, Mathf.DegToRad(roll))).GetRotationQuaternion();

	private static float Bump(float rise, float peak, float fall, float t) =>
		Mathf.SmoothStep(rise, peak, t) * (1f - Mathf.SmoothStep(peak, fall, t));

	private Shot[] EntranceShots() => new Shot[] {
		// Wait in the hall while the door swings in, step through into the pocket right of its arc (clear of the
		// credenza and the guest chair) and glance at the credenza while it swings shut behind, then walk left past
		// it once it has latched. The door's edge never comes within a quarter metre of the eye, nor into view.
		// The last leg comes round the left of the chair and stops over the letter instead of sitting down.
		new(HallFrom, new(-1.80f, 1.60f, -4.16f), new(-1.72f, 1.46f, -2.74f), 5.0f, 51f),
		new(-.85f, new(-1.73f, 1.56f, -3.74f), new(-1.71f, 1.44f, -2.74f), 1.5f, 51f),
		new(0.00f, new(-1.70f, 1.57f, -3.58f), new(-1.60f, 1.28f, -2.74f), -4.2f, 51f),
		new(.75f, new(-1.70f, 1.56f, -3.50f), new(-1.62f, 1.28f, -2.72f), -1.1f, 51f),
		new(1.60f, new(-1.66f, 1.60f, -3.02f), new(-1.40f, 1.40f, -1.10f), 3.4f, 54f),
		new(2.35f, new(-1.30f, 1.57f, -2.50f), new(-1.05f, 1.60f, -.40f), -2.4f, 54f),
		new(3.05f, new(-1.00f, 1.55f, -2.36f), new(.45f, 1.13f, -2.30f), 2.5f, 54f),
		new(3.85f, new(-1.02f, 1.56f, -2.35f), new(-.30f, 1.23f, -1.00f), -2.0f, 54f),
		new(4.75f, new(-1.95f, 1.58f, -2.25f), new(-2.94f, 1.46f, -1.05f), -3.1f, 52f),
		new(5.42f, new(-2.48f, 1.53f, -1.91f), new(-2.19f, 1.04f, -.72f), -3.8f, 52f),
		new(6.16f, new(-2.52f, 1.57f, -1.31f), new(-1.70f, 1.20f, -.22f), 3.4f, 52f),
		new(6.88f, new(-2.50f, 1.56f, -.59f), seat + new Vector3(0, -.44f, .11f), -2.4f, 53f),
		new(7.61f, new(-2.28f, 1.53f, .19f), seat + new Vector3(0, -.60f, .07f), 2.5f, 52f),
		new(8.39f, new(-1.56f, 1.51f, .29f), seat + new Vector3(.06f, -.49f, .13f), -2.9f, 52f),
		new(9.20f, new(-.90f, 1.53f, .24f), LetterSpot + new Vector3(0, .05f, 0), 1.4f, 52f),
		new(LetterAt, LetterStand, LetterSpot, -1.2f, 52f),
		new(WalkDuration, LetterStand, LetterSpot, 0f, 52f),
	};

	// ── props ───────────────────────────────────────────────────────────────────────────────────────

	/// <summary>The models only this scene uses (Art/Office/build_intro_props.py). They are let go when he is seated.</summary>
	private void PlaceProps(Node3D model) {
		props = model;
		props.Name = "IntroProps";
		Room.AddChild(props);
		Node3D Piece(string name) => props.GetNode<Node3D>(name);
		foreach (Node child in props.GetChildren())
			if (child is GeometryInstance3D still && !child.Name.ToString().StartsWith("Intro", StringComparison.Ordinal))
				still.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
		// The door's hall side swings with the leaf.
		doorDress = Piece("IntroDoorDress");
		((GeometryInstance3D)doorDress).CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
		doorDress.Reparent(door);

		gun = Piece("IntroRevolver");
		cylinder = Piece("IntroCylinder");
		hammer = Piece("IntroHammer");
		cylinder.Reparent(gun);
		hammer.Reparent(gun);
		hand = Piece("IntroHand");
		handSkin = (MeshInstance3D)hand;
		handSkin.MaterialOverride = new StandardMaterial3D { VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true, Roughness = .56f, MetallicSpecular = .4f };
		sleeve = Piece("IntroSleeve");
		letterSheet = Piece("IntroLetter");
		letterSheet.GlobalTransform = LetterRest;

		drawer = new Node3D { Name = "IntroDrawer" };
		props.AddChild(drawer);
		SetDrawer(0);
		Node3D box = Piece("IntroDrawerBox");
		box.Reparent(drawer, false);
		box.Position = Vector3.Zero;
		LiftDrawerFront();
		gun.GlobalTransform = drawer.GlobalTransform * GunRest;
		hand.Hide();
		sleeve.Hide();

		// Motes in the light from the window. They drift on their own clock and draw as one batch.
		dust = new CpuParticles3D { Name = "IntroDust", Amount = 90, Lifetime = 9, Preprocess = 9, Position = new Vector3(-1.3f, 1.42f, .10f),
			EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(.75f, .55f, .55f),
			Gravity = Vector3.Zero, Direction = new Vector3(.3f, -.4f, -1f), Spread = 60, InitialVelocityMin = .010f, InitialVelocityMax = .035f,
			ScaleAmountMin = .5f, ScaleAmountMax = 1.3f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			Mesh = new QuadMesh { Size = new Vector2(.005f, .005f), Material = new StandardMaterial3D { AlbedoColor = new Color(1f, .93f, .80f, .55f),
				AlbedoTexture = new GradientTexture2D { Width = 16, Height = 16, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(.5f, .5f), FillTo = new Vector2(.5f, 0),
					Gradient = new Gradient { Colors = new[] { Colors.White, new Color(1, 1, 1, 0) }, Offsets = new[] { .1f, 1f } } },
				DistanceFadeMode = BaseMaterial3D.DistanceFadeModeEnum.PixelAlpha, DistanceFadeMinDistance = .45f, DistanceFadeMaxDistance = 1.1f,
				ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
				BillboardMode = BaseMaterial3D.BillboardModeEnum.Particles } } };
		Room.AddChild(dust);
	}

	/// <summary>Takes the desk's own top right-hand drawer front, pull and all, off the desk and hangs it on the moving drawer, so
	/// the one that opens is the one that was there. The desk gets its whole mesh back afterwards.</summary>
	private void LiftDrawerFront() {
		deskWhole = desk.Mesh;
		var bounds = new Aabb(DrawerFront - new Vector3(.21f, .080f, .025f) - desk.GlobalPosition, new Vector3(.42f, .160f, .08f));
		ArrayMesh rest = new(), front = new();
		for (int surface = 0; surface < deskWhole.GetSurfaceCount(); surface++) {
			var arrays = deskWhole.SurfaceGetArrays(surface);
			Vector3[] points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
			int[] corners = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
			List<int> stays = new(corners.Length), goes = new();
			for (int i = 0; i < corners.Length; i += 3)
				(bounds.HasPoint(points[corners[i]]) && bounds.HasPoint(points[corners[i + 1]]) && bounds.HasPoint(points[corners[i + 2]]) ? goes : stays)
					.AddRange(new[] { corners[i], corners[i + 1], corners[i + 2] });
			foreach (var (mesh, indices) in new[] { (rest, stays), (front, goes) }) {
				if (indices.Count == 0) continue;
				arrays[(int)Mesh.ArrayType.Index] = indices.ToArray();
				mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
				mesh.SurfaceSetMaterial(mesh.GetSurfaceCount() - 1, deskWhole.SurfaceGetMaterial(surface));
			}
		}
		desk.Mesh = rest;
		var face = new MeshInstance3D { Name = "DrawerFront", Mesh = front };
		drawer.AddChild(face);
		face.GlobalTransform = desk.GlobalTransform;
		// Behind it, the dark of the pedestal.
		well = new MeshInstance3D { Name = "IntroDrawerWell", Mesh = new QuadMesh { Size = new Vector2(.402f, .150f) }, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
			MaterialOverride = new StandardMaterial3D { AlbedoColor = new Color("0d0805"), ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded } };
		Room.AddChild(well);
		well.GlobalPosition = new Vector3(DrawerFront.X, DrawerFront.Y, -.2892f);
	}

	// ── overlays ────────────────────────────────────────────────────────────────────────────────────

	private Control BuildLetter() {
		var root = new Control { Name = "Letter", MouseFilter = MouseFilterEnum.Ignore };
		root.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		root.Theme = PaperTheme.Build();
		var center = new CenterContainer { MouseFilter = MouseFilterEnum.Ignore };
		center.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		root.AddChild(center);
		var sheet = new PanelContainer { CustomMinimumSize = new Vector2(620, 0) };
		var stock = PaperStyleBox.Sheet(new Color("f4ecd8"), 56, 30, 28, new Color("cdbf9e"));
		stock.ShadowAlpha = .55f;
		stock.ShadowOffset = new Vector2(0, 12);
		sheet.AddThemeStyleboxOverride("panel", stock);
		// It came folded in three: each fold has a rubbed ridge and a soft shadow under it.
		sheet.Draw += () => {
			foreach (float third in new[] { 1 / 3f, 2 / 3f }) {
				float y = Mathf.Round(sheet.Size.Y * third);
				sheet.DrawRect(new Rect2(1, y - 1, sheet.Size.X - 2, 1), new Color(1f, .98f, .92f, .65f));
				for (int i = 0; i < 9; i++) sheet.DrawRect(new Rect2(1, y + i, sheet.Size.X - 2, 1), new Color(.35f, .27f, .15f, .15f * (1f - i / 9f)));
			}
		};
		center.AddChild(sheet);
		var column = new VBoxContainer();
		column.AddThemeConstantOverride("separation", 10);
		sheet.AddChild(column);

		var pen = new Color("23407a");
		column.AddChild(Text("Congrats on the office!", PaperTheme.Lettering(LetteringStyle.Script), 40, pen));
		var date = Text("1 January 1960", PaperTheme.Typed, 15, PaperTheme.Ink);
		date.HorizontalAlignment = HorizontalAlignment.Right;
		column.AddChild(date);
		column.AddChild(Text("Dear Sir,", PaperTheme.Typed, 15, PaperTheme.Ink));
		column.AddChild(Text("Further to the instrument you executed in the small hours of this morning, in the presence of a witness, " +
			"I enclose your copy. It is a LIEN upon everything you now own, and upon everything the record company you have " +
			"undertaken to form shall ever own, securing the sum of", PaperTheme.Typed, 15, PaperTheme.Ink));
		var sum = Text("$20,000.00", PaperTheme.TypedBold, 34, PaperTheme.Ink);
		sum.HorizontalAlignment = HorizontalAlignment.Center;
		column.AddChild(sum);
		column.AddChild(Text("together with interest at the rate agreed, due and payable in full on the first day of January, 1961. " +
			"The instrument does not admit of early payment. Application for an extension may be made at a sitting in the " +
			"last two weeks of December, when my client will hear you.", PaperTheme.Typed, 15, PaperTheme.Ink));
		column.AddChild(Text("My client asks me to say that he very much enjoyed your company.", PaperTheme.Typed, 15, PaperTheme.Ink));
		column.AddChild(Text("Yours faithfully,", PaperTheme.Typed, 15, PaperTheme.Ink));
		var scrawl = new Control { CustomMinimumSize = new Vector2(240, 36), MouseFilter = MouseFilterEnum.Ignore };
		var ink = new Line2D { Width = 2.2f, DefaultColor = pen, JointMode = Line2D.LineJointMode.Round, Antialiased = true };
		for (int i = 0; i <= 60; i++) {
			float x = 6 + i * 3.6f;
			ink.AddPoint(new Vector2(x, 20 + Mathf.Sin(i * .9f) * 11 * Mathf.Sin(i * .11f + .3f) - i * .12f));
		}
		scrawl.AddChild(ink);
		column.AddChild(scrawl);
		column.AddChild(Text("Counsel, for the holder", PaperTheme.Typed, 15, PaperTheme.Ink));

		var row = new HBoxContainer();
		row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
		var down = new Button { Text = "SET  IT  DOWN", ThemeTypeVariation = PaperTheme.Primary, CustomMinimumSize = new Vector2(190, 42),
			MouseDefaultCursorShape = CursorShape.PointingHand };
		down.Pressed += SetLetterDown;
		row.AddChild(down);
		column.AddChild(row);
		root.Hide();
		return root;
	}

	private Control BuildVoicePanel() {
		var panel = new PanelContainer { Name = "Voice", MouseFilter = MouseFilterEnum.Stop };
		panel.SetAnchorsAndOffsetsPreset(LayoutPreset.RightWide);
		panel.OffsetLeft = -560;
		panel.OffsetRight = -36;
		panel.OffsetTop = 70;
		panel.OffsetBottom = -96;
		panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat {
			BgColor = new Color(.05f, .04f, .03f, .86f), BorderColor = new Color(.88f, .66f, .29f, .35f), BorderWidthLeft = 2,
			ContentMarginLeft = 30, ContentMarginRight = 28, ContentMarginTop = 28, ContentMarginBottom = 24,
		});
		panel.GuiInput += input => {
			if (input is InputEventMouseButton { Pressed: true } && typing != null) FinishTyping();
		};
		var column = new VBoxContainer { Alignment = BoxContainer.AlignmentMode.End };
		column.AddThemeConstantOverride("separation", 18);
		panel.AddChild(column);
		voiceLog = new VBoxContainer();
		voiceLog.AddThemeConstantOverride("separation", 16);
		column.AddChild(voiceLog);
		voiceOptions = new VBoxContainer();
		voiceOptions.AddThemeConstantOverride("separation", 2);
		column.AddChild(voiceOptions);
		panel.Hide();
		return panel;
	}

	private static Label Text(string text, Font font, int size, Color color) {
		var label = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart, SizeFlagsHorizontal = SizeFlags.ExpandFill };
		label.AddThemeFontOverride("font", font);
		label.AddThemeFontSizeOverride("font_size", size);
		label.AddThemeColorOverride("font_color", color);
		return label;
	}

	// ── sound ───────────────────────────────────────────────────────────────────────────────────────

	private void Cue(string key, float at, float t, string sound) {
		if (t < at || !cues.Add(key)) return;
		Play(sound);
	}

	private void Play(string sound) {
		if (!sounds.TryGetValue(sound, out AudioStream stream)) return;
		sfx.Stream = stream;
		sfx.Play();
	}

	/// <summary>Load the intro cues before playback. Synthesize missing chair and hammer sounds only.</summary>
	private void BuildSounds() {
		const float rate = 22050;
		var noise = new Random(1959);
		float N() => (float)(noise.NextDouble() * 2 - 1);
		float Tick(float t, float at, float pitch, float gain) {
			if (t < at) return 0;
			float s = t - at;
			return gain * (N() * Mathf.Exp(-s * 900) + .5f * Mathf.Sin(Mathf.Tau * pitch * s) * Mathf.Exp(-s * 380));
		}
		float Thunk(float t, float at, float pitch, float gain) {
			if (t < at) return 0;
			float s = t - at;
			return gain * (Mathf.Sin(Mathf.Tau * pitch * s) * Mathf.Exp(-s * 28) + .3f * N() * Mathf.Exp(-s * 90));
		}
		float low = 0;
		float Rumble(float cut) => low += (N() - low) * cut;

		sounds["cock"] = OfficeFoley.LoadSample("cock") ??
			Synth(.25f, t => Tick(t, .005f, 3400, .7f) + Tick(t, .085f, 2700, 1f));
		sounds["uncock"] = OfficeFoley.LoadSample("uncock") ?? Synth(.2f, t => Tick(t, .005f, 2300, .55f));
		sounds["drawer-open"] = OfficeFoley.Get("drawer-open");
		sounds["drawer-close"] = OfficeFoley.Get("drawer-close");
		sounds["sit"] = OfficeFoley.LoadSample("sit") ??
			Synth(.9f, t => Thunk(t, 0, 70, .8f) + Rumble(.05f) * 2.2f * Bump(0, .1f, .5f, t)
			+ .18f * Mathf.Sin(Mathf.Tau * (520 - 140 * t) * t) * Bump(.15f, .3f, .7f, t) * (.6f + .4f * Mathf.Sin(t * 70)));
		sounds["paper"] = OfficeFoley.Get("paper");
		sounds["step"] = Synth(.3f, t => Thunk(t, .004f, 84, .34f) + Rumble(.12f) * .5f * Bump(0, .04f, .24f, t));

		AudioStreamWav Synth(float seconds, Func<float, float> wave) {
			int count = (int)(seconds * rate);
			var data = new byte[count * 2];
			low = 0;
			for (int i = 0; i < count; i++) {
				short v = (short)(Mathf.Clamp(wave(i / rate), -1f, 1f) * 30000);
				data[2 * i] = (byte)(v & 0xff);
				data[2 * i + 1] = (byte)((v >> 8) & 0xff);
			}
			return new AudioStreamWav { Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = (int)rate, Stereo = false, Data = data };
		}
	}

	// ── the hangover ────────────────────────────────────────────────────────────────────────────────

	/// <summary>The hangover look, shared with the founding pages (the headache lifts as the questions go by).</summary>
	public const string HazeShader = @"
shader_type canvas_item;
uniform sampler2D screen_tex : hint_screen_texture, filter_linear;
uniform float haze = 1.0;
uniform float vignette = 0.6;
uniform float desat = 0.0;
uniform float t = 0.0;

void fragment() {
	vec2 uv = SCREEN_UV;
	vec2 c = uv - 0.5;
	c.x *= SCREEN_PIXEL_SIZE.y / SCREEN_PIXEL_SIZE.x;
	float d = length(c);
	// Soft at the edges, swimming a little: eight taps on a ring that turns.
	float r = haze * (0.0015 + 0.010 * smoothstep(0.12, 0.75, d));
	vec3 col = texture(screen_tex, uv).rgb * 0.2;
	for (int i = 0; i < 8; i++) {
		float a = float(i) * 0.785398 + t * 0.3;
		col += texture(screen_tex, uv + vec2(cos(a), sin(a)) * r).rgb * 0.1;
	}
	// Double vision that drifts in and out.
	float drift = 0.5 + 0.5 * sin(t * 0.55);
	vec2 g = vec2(0.009 * (0.4 + 0.6 * drift), 0.003 * sin(t * 0.63 + 1.0)) * haze;
	col = mix(col, texture(screen_tex, uv + g).rgb, 0.32 * haze * (0.5 + 0.5 * drift));
	// Daylight hurts: highlights bloom warm.
	col += vec3(0.07, 0.05, 0.02) * haze * smoothstep(0.35, 0.9, dot(col, vec3(0.333)));
	float lum = dot(col, vec3(0.299, 0.587, 0.114));
	col = mix(col, vec3(lum) * vec3(1.02, 1.0, 0.97), desat);
	// The edges close in on the pulse. A squared-off falloff that follows the frame (a superellipse in screen
	// space), so the dark comes in from all four sides rather than as a porthole.
	float beat = pow(max(sin(t * 2.3), 0.0), 14.0) + 0.6 * pow(max(sin(t * 2.3 - 0.45), 0.0), 14.0);
	vec2 q = abs(uv - 0.5) * 2.0;
	float edge = pow(pow(q.x, 3.5) + pow(q.y, 3.5), 1.0 / 3.5);
	float v = 1.0 - smoothstep(0.5, 1.3, edge * (0.72 + 0.42 * vignette + 0.08 * beat * vignette));
	col *= mix(0.05, 1.0, v);
	COLOR = vec4(col, 1.0);
}";
}
