using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// Opt-in Stage 5 fix (SimTools/Promotion30.md, "Correct renewal eligibility in its own change"):
/// CareerState lists Declining, Dropped, Disbanded and Retired after Superstar, so the ordinal check
/// <c>careerState &gt;= CareerState.Star</c> renewed Declining acts before the explicit refusal and
/// gave Declining/Dropped acts the Star release cooldown on the legacy path.
/// When enabled, terminal/inactive acts are rejected first, Star/Superstar membership is explicit,
/// and separate earned-retention (HitActCadence.ShouldRenew) and affordability checks are preserved.
/// </summary>
public static class RenewalEligibilityFix {
	public const string Switch = "--renewal-declining-fix";
	public const string OffSwitch = "--no-renewal-declining-fix";
	private static bool configured;
	public static bool Enabled { get; private set; }

	public static void Configure(IEnumerable<string> arguments) {
		if (configured) return;
		var args = arguments ?? Array.Empty<string>();
		Enabled = args.Contains(Switch) && !args.Contains(OffSwitch);
		configured = true;
		if (Enabled) GD.Print("RENEWAL_ELIGIBILITY_FIX enabled=True");
	}

	internal static void SetForChecks(bool enabled) { configured = true; Enabled = enabled; }
	internal static void ResetForChecks() { configured = false; Enabled = false; }

	internal static bool IsExplicitStar(CareerState state) => state is CareerState.Star or CareerState.Superstar;

	internal static bool IsRejectedBeforeRenewal(SimulatedArtist artist) =>
		artist == null || artist.lifecycleStatus != ArtistLifecycleStatus.Active
			|| artist.careerState is CareerState.Dropped or CareerState.Disbanded or CareerState.Retired;
}
