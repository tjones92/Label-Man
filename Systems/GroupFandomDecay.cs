using System;
using System.Collections.Generic;

/// <summary>
/// --group-fandom-decay (control --no-group-fandom-decay): the live half of <see cref="OpeningCareers.GroupFandom"/>.
/// The opening switch makes a youth group's January 1960 fame a short fad, but every weekly decay after that was
/// type-blind, so a group kept its fans, name and heat like a solo idol from 1960 on (SimTools/AstraGroupFandomHandoff.md,
/// "No fade after January 1960"). Fans of a 1950s rock and roll, doo-wop or R&amp;B group followed the records more
/// than the people. With this switch on, a youth group's following losses, returning-buyer fanbase, public recognition
/// and artist momentum fade at the group rates the opening prewarm already uses:
/// <list type="bullet">
/// <item>following: drift and silence losses at <see cref="FollowingLossMultiplier"/>× the annual rate (the prewarm keeps
/// 0.5 of a group's following a year against 0.75, i.e. twice the loss). Switching, age-out, cold and disappointment
/// are untouched.</item>
/// <item>ArtistFanbase: half-life × <see cref="FanbaseHalfLifeShare"/> (prewarm 1.5 against 3 years).</item>
/// <item>public recognition: half-life <see cref="OpeningCareers.GroupRecognitionHalfLifeWeeks"/> weeks (solo ~277).
/// Members' own fame and cultural standing keep the ordinary rate.</item>
/// <item>momentum: half-life × <see cref="MomentumHalfLifeShare"/>, only when --artist-momentum-half-life is named.</item>
/// </list>
/// Rates only: no RNG, no saved state. A youth group is a Band, Trio or VocalGroup whose genre's teen fit is at least
/// R&amp;B's, the same rule as the opening switch, but this switch does not need the opening one. Every new group,
/// not only the 1960 roster, is covered.
/// </summary>
public static class GroupFandomDecay {
	public const string Switch = "--group-fandom-decay";
	public const string ControlSwitch = "--no-group-fandom-decay";
	public const float FollowingLossMultiplier = 2f;
	public const double FanbaseHalfLifeShare = 0.5;
	public const double MomentumHalfLifeShare = 0.5;

	private static bool configured;
	public static bool Enabled { get; private set; }

	/// <summary>Weekly retention of a group's public recognition: half-life of <see cref="OpeningCareers.GroupRecognitionHalfLifeWeeks"/> weeks.</summary>
	public static readonly float GroupRecognitionRetention = (float)Math.Pow(0.5, 1.0 / OpeningCareers.GroupRecognitionHalfLifeWeeks);

	public static void Configure(IEnumerable<string> arguments) {
		if (configured) return;
		bool on = false, off = false;
		foreach (string argument in arguments ?? Array.Empty<string>()) {
			if (argument == Switch) on = true;
			if (argument == ControlSwitch) off = true;
		}
		Enabled = on && !off;
		configured = true;
		if (Enabled) Godot.GD.Print("GROUP_FANDOM_DECAY on");
	}

	internal static void SetForChecks(bool value) { configured = true; Enabled = value; }

	/// <summary>A youth group whose fandom fades on the group clock; false for everyone when the switch is off.</summary>
	public static bool Applies(SimulatedArtist artist) => Enabled && OpeningCareers.IsYouthGroupAct(artist);

	internal static readonly float YoungWeeklyDrift = MediaFollowing.Weekly(MediaFollowing.YoungDriftYear * FollowingLossMultiplier);
	internal static readonly float AdultWeeklyDrift = MediaFollowing.Weekly(MediaFollowing.AdultDriftYear * FollowingLossMultiplier);
	internal static readonly float YoungWeeklySilence = MediaFollowing.Weekly(MediaFollowing.SilenceYoungYear * FollowingLossMultiplier);
	internal static readonly float AdultWeeklySilence = MediaFollowing.Weekly(MediaFollowing.SilenceAdultYear * FollowingLossMultiplier);

	public static double FanbaseHalfLife(double soloHalfLife, SimulatedArtist artist) =>
		Applies(artist) ? soloHalfLife * FanbaseHalfLifeShare : soloHalfLife;
}
