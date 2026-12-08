using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

/// <summary>
/// --voice-change (control --no-voice-change): the public notices when a group's voice is gone.
/// <para>
/// Before this switch a lead singer could quit, be replaced from the pool, and the act's very next single launched on
/// exactly the same recognition, heat, returning fans, following and hit record: only <c>vocalPower</c> moved, and a
/// pool replacement is matched on skill, so the audience never noticed. History says it did. The Teenagers after Frankie
/// Lymon, the Crests after Johnny Maestro and the Penguins after the label split never charted again; Mercury would not
/// issue Platters records without Tony Williams; the Belmonts without Dion managed two minor hits. The exception is a
/// manager-owned name with its production team intact (the Drifters after 1958 and after Ben E. King), where loyalty
/// attached to the name and the records.
/// </para>
/// <para>
/// When a departure takes the act's only lead vocalist and the act carries on, the share of the act that was that voice
/// is lost from every audience-side store:
/// <list type="bullet">
/// <item>public recognition, momentum, the returning-buyer fanbase (every region and segment) and the media following
/// (young cohorts and adults, every region) are multiplied by <c>retained = 1 - Strength × voiceShare</c>;</item>
/// <item>the act's hit record (the recency of its last Top 40 / Top 10, which the follow-up lane, the act-record term
/// and hit-act hype read) is aged so that its 26-week half-life record reads <c>retained</c> of what it did.</item>
/// </list>
/// <c>voiceShare</c> is the departed lead's share of the members' personal recognition, at least
/// <see cref="LeadFloor"/> (the public knows a group by its lead long before it knows the name). A name-owned act keeps
/// <see cref="NameOwnedShare"/> of the loss off. Writers' songs are not handled here: --writer-song-stock already sends
/// a departing writer's unrecorded book with them. Members who are not the voice change nothing here.
/// </para>
/// Deterministic, no RNG, no new saved state (it writes existing fields once, at the departure).
/// </summary>
public static class VoiceChange {
	public const string Switch = "--voice-change";
	public const string ControlSwitch = "--no-voice-change";
	public const string StrengthPrefix = "--voice-change-strength=";
	public const float LeadFloor = 0.5f;
	public const float NameOwnedShare = 0.4f;

	private static bool configured;
	public static bool Enabled { get; private set; }
	public static float Strength { get; private set; } = 0.6f;

	public static void Configure(IEnumerable<string> arguments) {
		if (configured) return;
		bool on = false, off = false;
		float strength = 0.6f;
		foreach (string argument in arguments ?? Array.Empty<string>()) {
			if (argument == Switch) on = true;
			else if (argument == ControlSwitch) off = true;
			else if (argument.StartsWith(StrengthPrefix, StringComparison.Ordinal)) {
				if (!float.TryParse(argument.Substring(StrengthPrefix.Length), NumberStyles.Float, CultureInfo.InvariantCulture, out strength) ||
					strength < 0f || strength > 1f)
					throw new ArgumentException(StrengthPrefix + " takes a number in [0, 1].");
				on = true;
			}
		}
		Enabled = on && !off;
		Strength = strength;
		configured = true;
		if (Enabled) Godot.GD.Print($"VOICE_CHANGE on strength={Strength.ToString(CultureInfo.InvariantCulture)}");
	}

	internal static void SetForChecks(bool value, float strength = 0.6f) { configured = true; Enabled = value; Strength = strength; }

	/// <summary>The departed member's share of the act's voice, 0 when they were not its only lead singer.</summary>
	public static float VoiceShare(SimulatedArtist a, Musician leaver, IEnumerable<Musician> remaining, LineupConstitution constitution) {
		if (a == null || leaver == null || !leaver.isLeadVocalist || a.instrumentalPerformance) return 0f;
		var rest = (remaining ?? Enumerable.Empty<Musician>()).Where(m => m != null && m != leaver).ToList();
		if (rest.Count == 0 || rest.Any(m => m.isLeadVocalist)) return 0f;
		float total = leaver.personalRecognition + rest.Sum(m => m.personalRecognition);
		float spot = total > 0.005f ? leaver.personalRecognition / total : 0f;
		float share = Math.Max(LeadFloor, spot);
		if (constitution == LineupConstitution.NameOwned) share *= 1f - NameOwnedShare;
		return Math.Clamp(share, 0f, 1f);
	}

	/// <summary>Applies the loss for a voice that has just left an act that carries on. Returns the retained share
	/// (1 when nothing happened).</summary>
	public static float OnVoiceLost(SimulatedArtist a, Musician leaver, IEnumerable<Musician> remaining, LineupConstitution constitution) {
		if (!Enabled || a == null) return 1f;
		float share = VoiceShare(a, leaver, remaining, constitution);
		if (share <= 0f) return 1f;
		float retained = Math.Clamp(1f - Strength * share, 0f, 1f);
		Apply(a, retained);
		return retained;
	}

	internal static void Apply(SimulatedArtist a, float retained) {
		ArtistRecognitionService.RetainPublicRecognition(a, retained);
		a.momentum *= retained;
		if (a.fanbase?.regions != null) {
			foreach (string region in a.fanbase.regions.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList()) {
				Dictionary<string, double> segments = a.fanbase.regions[region];
				foreach (string segment in segments.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList()) {
					double before = segments[segment];
					segments[segment] = before * retained;
					a.fanbase.departedHeads += before - segments[segment];
				}
			}
		}
		if (MediaAtmosphereService.FollowingFor(a.artistId) is MediaFollowingState following) {
			foreach (FollowingRegion region in following.Regions.Values) {
				foreach (int cohort in region.Young.Keys.OrderBy(k => k).ToList()) region.Young[cohort] *= retained;
				region.Adult *= retained;
			}
			foreach (string key in following.Regard.Keys.OrderBy(k => k, StringComparer.Ordinal).ToList()) following.Regard[key] *= retained;
		}
		// The hit record: age it so the 26-week half-life reads `retained` of what it did. A record already outside its
		// window, or never set, is left alone.
		int shift = retained >= 1f ? 0 : (int)Math.Round(SingleCommercialFit.ActRecordHalfLifeWeeks * Math.Log(1d / Math.Max(retained, 0.01f), 2d));
		if (shift > 0) {
			a.hitCadenceLastTop40Week = HitActHype.AgeClock(a.hitCadenceLastTop40Week, shift);
			a.hypeLastTop40Week = HitActHype.AgeClock(a.hypeLastTop40Week, shift);
			a.hypeLastTop10Week = HitActHype.AgeClock(a.hypeLastTop10Week, shift);
			a.seniorCoolingLastTop40Week = HitActHype.AgeClock(a.seniorCoolingLastTop40Week, shift);
		}
	}
}
