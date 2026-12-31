/// <summary>
/// Opt-in scale on live single purchase conversion (default 1.0 = identity/off).
/// Brings upstream raw/serviceable singles demand closer to the weekly singles purse
/// so rationing and shelf clipping can be screened without changing the purse itself.
/// </summary>
public static class SingleDemandScale {
	public const string Switch = "--single-demand-scale";
	public const float Min = 0.01f;
	public const float Max = 2f;
	private static bool read;
	private static float scale = 1f;

	private static void Read() {
		if (read) return;
		scale = GameyAuditArguments.Value(Switch, Min, Max) ?? 1f;
		read = true;
	}

	internal static void SetForChecks(float value) {
		read = true;
		scale = value;
	}

	internal static void ResetForChecks() {
		read = false;
		scale = 1f;
	}

	public static float Scale {
		get {
			Read();
			return scale;
		}
	}

	public static bool Enabled {
		get {
			Read();
			return scale != 1f;
		}
	}

	public static float Apply(float value) {
		Read();
		return scale != 1f ? value * scale : value;
	}
}
