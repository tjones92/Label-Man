using System;
using System.Linq;
using Godot;

/// <summary>What a rehearsal week is for (LiveTouringDirective.md §3.7). Saved by number: add at the end.</summary>
public enum RehearsalFocus { NewSongs, TightenSet, Harmonies, BreakIn, StudioPrep }

/// <summary>What a teacher teaches. Saved by number: add at the end.</summary>
public enum LessonSubject { Voice, Reading, Movement }

/// <summary>
/// LiveTouringDirective.md Phase 2 rules (--rehearsal-room, the player's acts): tiredness on a daily clock, voice wear,
/// how seriously a band takes itself, and reading that can be learned. Pure functions over a person; keyed chances are
/// drawn by the desk. All numbers are proposed starting points for playtest.
/// </summary>
public static class RehearsalRoomRules {
	// ---- diligence -------------------------------------------------------------------------------------------

	/// <summary>0..1: how seriously this person takes the band. Ambition and reliability.</summary>
	public static float Seriousness(Musician m) => Mathf.Clamp(0.5f * m.ambition + 0.5f * m.reliability, 0f, 1f);

	/// <summary>Multiplier on the hours a person or a band puts in unasked: a sloppy bar band about .4, an average one
	/// about .9, a driven one 1.3.</summary>
	public static float Diligence(float seriousness) => Mathf.Clamp(0.15f + 1.5f * seriousness, 0.3f, 1.5f);

	// ---- tiredness ---------------------------------------------------------------------------------------------

	/// <summary>Daily recovery share; each lifetime road year slows it, as for the yearly fatigue level.</summary>
	public const float RestRate = 0.06f, TiredPerStageHour = 0.0045f, TiredPerRehearsalHour = 0.003f, TiredPerStudioHour = 0.004f;
	/// <summary>A day on a tour, before a note is played: the drive and the strange bed.</summary>
	public const float TourTravelPerDay = 0.030f;
	public const float FreshBelow = 0.35f, SpentAbove = 0.80f, SpentLearning = 0.1f;

	public static float Learning(float tiredness) =>
		Mathf.Clamp(1f - (tiredness - FreshBelow) / (SpentAbove - FreshBelow), SpentLearning, 1f);

	/// <summary>What tiredness takes off tonight. Nothing until half way to spent.</summary>
	public static float TiredPenalty(Musician m) => Mathf.Max(0f, m.tiredness - 0.5f) * 0.15f;

	// ---- the voice ---------------------------------------------------------------------------------------------

	public const float VoiceRest = 0.08f, VoiceWarnAt = 0.55f, VoiceScarAt = 0.75f, ScarChancePerDay = 0.02f, ScarCost = 0.03f;
	/// <summary>Extra wear for singing in a club or a roadhouse.</summary>
	public const float LoudRoomExtra = 0.5f;
	public const float ColdChancePerWeek = 0.03f, ColdWear = 0.30f;

	public static float VoicePerHour(WorkKind kind) => kind switch {
		WorkKind.ClubSet => 0.008f, WorkKind.Residency => 0.009f, WorkKind.OneNighter => 0.012f,
		WorkKind.Rehearsal => 0.003f, WorkKind.Recording => 0.004f, WorkKind.SessionWork => 0.003f, _ => 0f
	};

	/// <summary>Technique protects: a controlled voice wears about half as fast as a ragged one.</summary>
	public static float VoiceCare(Musician m) => Mathf.Clamp(1.4f - m.vocalControl, 0.5f, 1.3f);

	public static float HoarsePenalty(Musician m) => Mathf.Max(0f, m.voiceWear - 0.35f) * 0.25f;

	public static bool Sings(Musician m) => MemberAxesService.IsSinger(m);

	/// <summary>Wear one stretch of work puts on a person.</summary>
	public static void Wear(Musician m, WorkKind kind, float hours) {
		float perHour = kind is WorkKind.Rehearsal or WorkKind.Lesson ? TiredPerRehearsalHour
			: kind is WorkKind.Recording or WorkKind.SessionWork ? TiredPerStudioHour : TiredPerStageHour;
		m.tiredness = Mathf.Min(1f, m.tiredness + hours * perHour);
		if (Sings(m)) m.voiceWear = Mathf.Min(1f, m.voiceWear + hours * VoicePerHour(kind) * VoiceCare(m));
	}

	/// <summary>The night's rest. A day off the road and at home recovers twice as much.</summary>
	public static void Rest(Musician m, bool sentHome) {
		m.tiredness *= 1f - RestRate * (sentHome ? 2f : 1f) / (1f + BandLifeService.FatigueWear * m.roadYears);
		m.voiceWear *= 1f - VoiceRest * (sentHome ? 1.5f : 1f);
		m.dawnTiredness = m.tiredness;
	}

	// ---- reading ------------------------------------------------------------------------------------------------

	public const float ReadingHoursScale = 150f;

	/// <summary>Reading gets a hidden ceiling of its own the first time it is taught, keyed on the person.</summary>
	public static void EnsureReading(Musician m, int year) {
		if (m.ceilingReading > 0f) return;
		float youth = Mathf.Clamp((30f - Mathf.Max(14, m.GetAge(year))) / 12f, 0f, 1f);
		m.formationReading = m.sightReading;
		m.ceilingReading = Mathf.Clamp(m.sightReading + (1f - m.sightReading) *
			(0.15f + 0.65f * BandLife.Unit($"reading|{m.personId}")) * (0.5f + 0.5f * youth), 0.01f, 1f);
	}

	public static void LearnToRead(Musician m, float hours, int year) {
		EnsureReading(m, year);
		m.readingHours += hours;
		m.sightReading = m.formationReading + Mathf.Max(0f, m.ceilingReading - m.formationReading) *
			(1f - Mathf.Exp(-m.readingHours / ReadingHoursScale));
	}
}
