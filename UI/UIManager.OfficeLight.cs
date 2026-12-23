using Godot;

/// <summary>
/// The light in the office through the day. By day it is mostly soft skylight from the window behind the desk, with a weak
/// sun; by night the desk lamp carries the room. Everything is a function of the clock hour, and the view eases from one
/// hour to the next.
/// </summary>
public partial class UIManager {
	private float officeLitHour = 12f;
	private Tween officeLightTween;

	// Tint the canvas overlays with the room as the window light changes through the day.
	private static readonly (float Hour, Color Tint)[] OfficeLightKeys = {
		(9f,  new Color(1.00f, 1.00f, 1.00f)),
		(15f, new Color(1.00f, 1.00f, 1.00f)),
		(17f, new Color(1.00f, 0.93f, 0.82f)),   // low sun through the blinds
		(19f, new Color(0.84f, 0.74f, 0.74f)),   // dusk
		(21f, new Color(0.52f, 0.56f, 0.76f)),   // night
	};

	public static Color OfficeTint(float hour) {
		if (hour <= OfficeLightKeys[0].Hour) return OfficeLightKeys[0].Tint;
		for (int i = 1; i < OfficeLightKeys.Length; i++) {
			if (hour > OfficeLightKeys[i].Hour) continue;
			var (h0, c0) = OfficeLightKeys[i - 1];
			var (h1, c1) = OfficeLightKeys[i];
			return c0.Lerp(c1, (hour - h0) / (h1 - h0));
		}
		return OfficeLightKeys[^1].Tint;
	}

	/// <summary>How much daylight reaches the office: up through the morning, full by half past ten, gone after dusk.</summary>
	public static float DaylightStrength(float hour) =>
		Mathf.SmoothStep(7f, 10.5f, hour) * (1f - Mathf.SmoothStep(17.5f, 19.5f, hour));

	private void ApplyOfficeLight(bool animate) {
		if (officeViewport == null || TimeManager.Instance == null) return;
		float hour = TimeManager.Instance.CurrentHour + TimeManager.Instance.CurrentMinute / 60f;
		officeLightTween?.Kill();
		if (!animate) {
			LightOffice(hour);
			officeViewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Once;
			return;
		}
		officeViewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Always;
		officeLightTween = CreateTween();
		officeLightTween.TweenMethod(Callable.From<float>(LightOffice), officeLitHour, hour, 0.8);
		officeLightTween.TweenCallback(Callable.From(() =>
			officeViewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Once));
	}

	private void LightOffice(float hour) {
		officeLitHour = hour;
		float day = DaylightStrength(hour);
		float sunset = Mathf.SmoothStep(15f, 18.5f, hour);
		float arc = Mathf.Clamp((hour - 8f) / 11f, 0f, 1f);
		var sun = officeViewport.GetNode<DirectionalLight3D>("Daylight");
		sun.LightEnergy = day * .14f;
		sun.LightColor = new Color(1f, .91f, .78f).Lerp(new Color(1f, .68f, .43f), sunset);
		sun.RotationDegrees = new Vector3(-16f - 16f * Mathf.Sin(arc * Mathf.Pi), Mathf.Lerp(-47f, -16f, arc), 0f);
		var window = officeViewport.GetNode<OmniLight3D>("WindowLight");
		window.LightEnergy = Mathf.Lerp(.08f, .55f, day);
		window.LightColor = new Color(.62f, .72f, 1f).Lerp(new Color(1f, .97f, .91f).Lerp(new Color(1f, .80f, .60f), sunset), day);
		officeViewport.GetNode<SpotLight3D>("DeskLamp").LightEnergy = Mathf.Lerp(.42f, .25f, day);
		var air = officeViewport.GetNode<WorldEnvironment>("Environment").Environment;
		air.AmbientLightEnergy = Mathf.Lerp(.36f, .62f, day);
		air.FogEnabled = showingStorefront;
		if (showingStorefront) LightStorefront(day, sunset, arc, air);
		paintedLayer.Modulate = OfficeTint(hour);
	}

	/// <summary>The storefront looks out on a whole street, so the sun and sky fall on that and only soft light comes in.
	/// After dark the street is left to its shop windows, and the lamp and ceiling light carry the room.</summary>
	private void LightStorefront(float day, float sunset, float arc, Godot.Environment air) {
		var lights = officeViewport.GetNode<Node3D>("StorefrontLights");
		var gold = new Color(1f, .94f, .84f).Lerp(new Color(1f, .70f, .44f), sunset);
		var night = new Color(.46f, .56f, .86f);
		var sun = lights.GetNode<DirectionalLight3D>("StreetSun");
		sun.LightEnergy = day * .82f;
		sun.LightColor = gold;
		sun.RotationDegrees = new Vector3(-34f - 20f * Mathf.Sin(arc * Mathf.Pi), Mathf.Lerp(-58f, 22f, arc), 0f);
		var sky = lights.GetNode<DirectionalLight3D>("StreetSky");
		sky.LightEnergy = Mathf.Lerp(.03f, .60f, day);
		sky.LightColor = night.Lerp(new Color(.82f, .90f, 1f), day);
		var window = lights.GetNode<OmniLight3D>("ShopWindow");
		window.LightEnergy = Mathf.Lerp(.06f, .60f, day);
		window.LightColor = night.Lerp(new Color(.96f, .98f, 1f).Lerp(new Color(1f, .82f, .64f), sunset), day);
		lights.GetNode<OmniLight3D>("ShopCeiling").LightEnergy = Mathf.Lerp(.45f, .90f, day);
		lights.GetNode<SpotLight3D>("ShopLamp").LightEnergy = Mathf.Lerp(.50f, .35f, day);
		air.FogLightColor = new Color(.05f, .06f, .10f).Lerp(new Color(.80f, .84f, .86f).Lerp(new Color(.90f, .74f, .58f), sunset), day);
		streetLife?.Light(day, sunset, gold, sun.Transform.Basis.Z);
	}
}
