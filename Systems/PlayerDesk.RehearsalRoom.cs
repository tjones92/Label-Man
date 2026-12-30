using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>A paid week of rehearsal with a purpose.</summary>
public sealed class RehearsalWeek {
	public string ArtistId { get; set; }
	public RehearsalFocus Focus { get; set; }
	public int FromDay { get; set; }
	public int ThroughDay { get; set; }
}

/// <summary>A course with a teacher, or a standing arrangement for session work, for one person.</summary>
public sealed class MemberArrangement {
	public string ArtistId { get; set; }
	public string PersonId { get; set; }
	public LessonSubject Subject { get; set; }
	public int ThroughDay { get; set; }
}

/// <summary>
/// LiveTouringDirective.md Phase 2 on the desk (--rehearsal-room): pay for a rehearsal week with a purpose, pay a teacher,
/// get a player session work, send an act home; and each morning, tiredness, colds and tired voices.
/// </summary>
public partial class PlayerDesk {
	/// <summary>Booking a rehearsal week or setting what a session works on.</summary>
	public const int RehearsalBookingMinutes = 10;

	public const float RehearsalWeekEvenings = 5f, LessonCourseFee = 48f, SessionWorkPay = 14f;
	public const int LessonCourseDays = 56, RehearsalWeekDays = 7;
	/// <summary>An evening's rehearsal, a week's lesson with the practising it asks for, a session.</summary>
	public const float FocusEveningHours = 3f, LessonWeekHours = 4f, SessionHours = 3f;

	private readonly List<RehearsalWeek> rehearsalWeeks = new();
	private readonly List<MemberArrangement> lessons = new();
	private readonly List<MemberArrangement> sessionWork = new();

	public float RehearsalWeekFee => MathF.Round(RehearsalFee * RehearsalWeekEvenings, 2);
	public float LessonFee => MathF.Round(LessonCourseFee * OfficeWageIndex(Label.homeCityId), 2);

	public static string FocusWord(RehearsalFocus focus) => focus switch {
		RehearsalFocus.NewSongs => "new songs", RehearsalFocus.TightenSet => "tighten the set", RehearsalFocus.Harmonies => "harmonies",
		RehearsalFocus.BreakIn => "break in the new player", _ => "get ready for the studio"
	};

	public RehearsalWeek RehearsalWeekFor(string artistId) => rehearsalWeeks.FirstOrDefault(w => w.ArtistId == artistId && w.ThroughDay >= SceneDay);
	public MemberArrangement LessonFor(string personId) => lessons.FirstOrDefault(l => l.PersonId == personId && l.ThroughDay >= SceneDay);
	public bool DoesSessionWork(string personId) => sessionWork.Any(s => s.PersonId == personId);
	public bool IsSentHome(string artistId) => RoadBookingFor(artistId) is { } b && b.TimeOffUntilWeek >= ChartWeekNow;

	private bool RoomAct(SimulatedArtist a, out string message) {
		message = !BandLife.RehearsalRoom ? "That isn't available." : a == null || a.labelId != Label?.labelId ? "That act isn't on your roster." : null;
		return message == null;
	}

	public bool BookRehearsalWeek(SimulatedArtist a, RehearsalFocus focus, out string message) {
		if (!RoomAct(a, out message)) return false;
		if (RoadBlock(a.artistId, SceneDay) is { } road1) { message = road1; return false; }
		if (RehearsalWeekFor(a.artistId) != null) { message = "They already have a week booked."; return false; }
		if (IsSentHome(a.artistId)) { message = "They've been sent home. Let them be."; return false; }
		if (RoadBookingFor(a.artistId) is { WeeksRemaining: > 0 } road && road.TourWeeks > road.ResidencyWeeks) { message = "They're on the road; there's no room to rehearse in."; return false; }
		float fee = RehearsalWeekFee;
		if (Label.cashReserves < fee) { message = $"A week's room is ${fee:F2}."; return false; }
		if (!RequireMinutes(RehearsalBookingMinutes, out message)) return false;
		SpendMinutes(RehearsalBookingMinutes);
		OfficeExpense(fee);
		rehearsalWeeks.RemoveAll(w => w.ArtistId == a.artistId);
		rehearsalWeeks.Add(new RehearsalWeek { ArtistId = a.artistId, Focus = focus, FromDay = SceneDay, ThroughDay = SceneDay + RehearsalWeekDays - 1 });
		if (focus == RehearsalFocus.NewSongs)
			foreach (var song in rehearsals.Where(r => r.ArtistId == a.artistId && !r.IsCommission)) {
				GameDate tomorrow = LocalSceneRoomService.Date(SceneDay + 1), sooner = song.ReadyDate.AddDays(-3);
				song.ReadyDate = sooner < tomorrow ? tomorrow : sooner;
			}
		message = $"A week's room for {a.stageName} to {(focus == RehearsalFocus.BreakIn ? FocusWord(focus) : "work on " + (focus == RehearsalFocus.TightenSet ? "the set" : focus == RehearsalFocus.StudioPrep ? "the studio" : FocusWord(focus)))}, ${fee:F2}.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	public bool PayTeacher(SimulatedArtist a, Musician m, LessonSubject subject, out string message) {
		if (!RoomAct(a, out message)) return false;
		if (m == null || !a.members.Contains(m) || m.lifeState != MemberLifeState.Active) { message = "They can't take lessons just now."; return false; }
		if (subject == LessonSubject.Voice && !RehearsalRoomRules.Sings(m)) { message = $"{m.firstName} doesn't sing."; return false; }
		if (LessonFor(m.personId) != null) { message = $"{m.firstName} is already seeing someone."; return false; }
		if (requestCooldownWeek.TryGetValue("lesson|" + m.personId, out int asked) && ChartWeekNow - asked < 4) { message = $"{m.firstName} has already said no. Give it a month."; return false; }
		float fee = LessonFee;
		if (Label.cashReserves < fee) { message = $"The course is ${fee:F2}."; return false; }
		// Some are insulted: a proud player takes the suggestion badly, and no money changes hands.
		if (BandLife.Chance($"lesson-insult|{m.personId}|{(int)subject}|{SceneDay / 28}", Mathf.Max(0f, m.ego - 0.6f) * 1.5f)) {
			AddTrust(m, -0.04f);
			requestCooldownWeek["lesson|" + m.personId] = ChartWeekNow;
			message = $"{m.firstName} won't hear of it. \"You think I can't {(subject == LessonSubject.Voice ? "sing" : subject == LessonSubject.Reading ? "play" : "work a room")}?\"";
			Changed?.Invoke();
			return false;
		}
		OfficeExpense(fee);
		lessons.RemoveAll(l => l.PersonId == m.personId);
		lessons.Add(new MemberArrangement { ArtistId = a.artistId, PersonId = m.personId, Subject = subject, ThroughDay = SceneDay + LessonCourseDays - 1 });
		message = $"{m.firstName} starts {(subject == LessonSubject.Voice ? "singing" : subject == LessonSubject.Reading ? "music-reading" : "movement")} lessons, eight weeks, ${fee:F2}.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>Why nobody would call this person for a date, or null.</summary>
	public static string SessionWorkBlock(Musician m) =>
		m == null || m.lifeState != MemberLifeState.Active ? "They aren't around." :
		m.technicalSkill < 0.55f ? $"Nobody will call {m.firstName} for sessions yet." :
		m.sightReading < 0.35f ? $"{m.firstName} can't read well enough to get called." : null;

	public bool SetSessionWork(SimulatedArtist a, Musician m, bool on, out string message) {
		if (!RoomAct(a, out message)) return false;
		if (!on) {
			sessionWork.RemoveAll(s => s.PersonId == m.personId);
			message = $"{m.firstName} is off the session list."; Changed?.Invoke(); return true;
		}
		if (SessionWorkBlock(m) is { } block) { message = block; return false; }
		if (DoesSessionWork(m.personId)) { message = $"{m.firstName} is already taking dates."; return false; }
		if (!RequireMinutes(RehearsalBookingMinutes, out message)) return false;
		SpendMinutes(RehearsalBookingMinutes);
		sessionWork.Add(new MemberArrangement { ArtistId = a.artistId, PersonId = m.personId, ThroughDay = int.MaxValue });
		message = $"You put {m.firstName}'s name about for session work. The pay is {(m.isMale ? "his" : "hers")}.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>Stop the working week for a while. Booked nights already on a bill still stand.</summary>
	public bool SendHome(SimulatedArtist a, int weeks, out string message) {
		if (!RoomAct(a, out message)) return false;
		if (OpenTour(a.artistId)?.Status == TourStatus.Booked) { message = "They have dates booked. Ask their manager to call it off."; return false; }
		RoadBooking b = BookingFor(a);
		if (b.TimeOffUntilWeek >= ChartWeekNow) { message = "They're already at home."; return false; }
		b.TimeOffUntilWeek = ChartWeekNow + weeks;
		rehearsalWeeks.RemoveAll(w => w.ArtistId == a.artistId);
		a.momentum = Mathf.Clamp(a.momentum - 0.01f * weeks, 0f, 1f);
		message = $"You send {a.stageName} home for {weeks} weeks. Anything already on a bill still stands.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>The day's rehearsal, lessons and sessions for one act, before it is closed.</summary>
	private void RehearsalRoomDay(SimulatedArtist a, List<Musician> everyone, int day, int year, bool away) {
		if (!BandLife.RehearsalRoom) return;
		var here = everyone.Where(m => m.lifeState == MemberLifeState.Active).ToList();
		RehearsalWeek week = rehearsalWeeks.FirstOrDefault(w => w.ArtistId == a.artistId && w.FromDay <= day && w.ThroughDay >= day);
		// Five evenings out of the seven paid for, if the band turns up: the serious ones stay late.
		if (week != null && !away && here.Count > 0 && (day - week.FromDay) % 7 < 5) {
			float hours = FocusEveningHours * RehearsalRoomRules.Diligence(here.Average(RehearsalRoomRules.Seriousness));
			MusicianWorkService.Credit(a, here, WorkKind.Rehearsal, hours, year, week.Focus);
		}
		foreach (Musician m in here) {
			MemberArrangement lesson = lessons.FirstOrDefault(l => l.PersonId == m.personId && l.ThroughDay >= day);
			if (lesson != null && !away && day % 7 == 2) {
				float hours = LessonWeekHours * RehearsalRoomRules.Diligence(RehearsalRoomRules.Seriousness(m));
				MusicianWorkService.Lesson(a, m, lesson.Subject, hours, year);
			}
			if (!away && DoesSessionWork(m.personId) && day % 7 is 1 or 3 && SessionWorkBlock(m) == null) {
				MusicianWorkService.Session(a, m, SessionHours, year);
				m.wealth += MathF.Round(SessionWorkPay * OfficeWageIndex(Label.homeCityId), 2);
			}
		}
	}

	/// <summary>The night: rest, colds, and a voice that was sung on when it shouldn't have been.</summary>
	private void RehearsalRoomNight(SimulatedArtist a, Musician m, int day, bool sentHome) {
		if (!BandLife.RehearsalRoom) return;
		if (RehearsalRoomRules.Sings(m)) {
			if (day % 7 == 0 && BandLife.Chance($"cold|{m.personId}|{day}", RehearsalRoomRules.ColdChancePerWeek)) {
				m.voiceWear = Mathf.Min(1f, m.voiceWear + RehearsalRoomRules.ColdWear);
				Note($"{a.stageName}: {m.firstName} has a cold.");
			}
			// A warning always comes first; the damage only follows singing on through it.
			if (m.voiceWear >= RehearsalRoomRules.VoiceScarAt && m.voiceWarned && m.dayStageHours > 0f &&
				BandLife.Chance($"scar|{m.personId}|{day}", RehearsalRoomRules.ScarChancePerDay)) {
				m.formationVocalControl = Mathf.Max(0f, m.formationVocalControl - RehearsalRoomRules.ScarCost);
				m.vocalControl = Mathf.Max(0f, m.vocalControl - RehearsalRoomRules.ScarCost);
				m.ceilingVocal = Mathf.Max(m.formationVocalControl, m.ceilingVocal - RehearsalRoomRules.ScarCost);
				Note($"{a.stageName}: something has gone in {m.firstName}'s voice, and it may not come all the way back.");
			} else if (m.voiceWear >= RehearsalRoomRules.VoiceWarnAt && !m.voiceWarned) {
				m.voiceWarned = true;
				Note($"{a.stageName}: {m.firstName}'s voice is going. Rest it.");
			}
			if (m.voiceWear < 0.35f) m.voiceWarned = false;
		}
		RehearsalRoomRules.Rest(m, sentHome);
	}

	/// <summary>What anyone in the room could see or hear about the act today (§3.6: words, never numbers).</summary>
	public IReadOnlyList<string> ConditionNotes(SimulatedArtist a) {
		var lines = new List<string>();
		if (!BandLife.MusicianWork || a == null) return lines;
		foreach (Musician m in a.members.Where(m => m.isActive && m.lifeState == MemberLifeState.Active)) {
			if (BandLife.RehearsalRoom && m.voiceWear >= RehearsalRoomRules.VoiceWarnAt) lines.Add($"{m.firstName} is hoarse.");
			else if (BandLife.RehearsalRoom && m.voiceWear >= 0.4f) lines.Add($"{m.firstName}'s voice sounds rough around the edges.");
			if (BandLife.RehearsalRoom && m.tiredness >= RehearsalRoomRules.SpentAbove) lines.Add($"{m.firstName} is worn right out.");
			else if (BandLife.RehearsalRoom && m.tiredness >= 0.55f) lines.Add($"{m.firstName} looks tired.");
			if (MusicianWorkService.HandPenalty(m) >= 0.05f) lines.Add($"{m.firstName} is badly out of practice.");
			else if (MusicianWorkService.HandPenalty(m) >= 0.02f) lines.Add($"{m.firstName} is a bit rusty.");
		}
		return lines;
	}
}
