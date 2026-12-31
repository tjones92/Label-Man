using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>The desk's side of LiveTouringDirective.md Phase 1 (--musician-work): each morning closes yesterday for the
/// player's acts. Dated club sets and studio time are credited where they happen; this adds the working life around them
/// (the local rooms, a residency or tour week, the rehearsal), then lets rust and time apart take their share.</summary>
public partial class PlayerDesk {
	private int musicianWorkDay = -1;

	private void MusicianWorkAtDawn(GameDate date) {
		if (!BandLife.MusicianWork || Label == null) return;
		// The clock settled yesterday's bills before the day turned (TimeManager.ProcessDayEnd).
		int today = LocalSceneRoomService.Day(date), day = today - 1;
		if (day < 0 || today <= musicianWorkDay) return;
		musicianWorkDay = today;
		int year = MusicianWorkService.GrowthYear(date.year), week = ChartWeekNow;
		if (BandLife.WorkTheTour) ReceiveTourStock(day);
		foreach (SimulatedArtist a in Roster.Where(a => a != null && a.isActive).OrderBy(a => a.artistId, StringComparer.Ordinal).ToList())
			CloseWorkDay(a, day, year, week);
		SettleTourTowns(today);
		TownShowsAtDawn(today);
		LateSixtiesAtDawn(today, year);
		RestTheDeparted();
		if (BandLife.RealTours) PruneTours(day);
	}

	/// <summary>Someone who has left the roster still sleeps: without this they would stay worn out for good.</summary>
	private void RestTheDeparted() {
		if (!BandLife.RehearsalRoom || ArtistManager.Instance == null) return;
		var ours = new HashSet<Musician>(Roster.Where(a => a != null && a.isActive).SelectMany(a => a.members.Where(m => m.isActive && m.observedGoneYear == 0)));
		foreach (SimulatedArtist a in ArtistManager.Instance.GetAllArtists())
			foreach (Musician m in a.members)
				if (m != null && (m.tiredness > 0.01f || m.voiceWear > 0.01f) && !ours.Contains(m)) RehearsalRoomRules.Rest(m, false);
	}

	private void CloseWorkDay(SimulatedArtist a, int day, int year, int week) {
		MusicianWorkService.SeedPairs(a, year);
		var everyone = a.members.Where(m => m != null && m.isActive && m.observedGoneYear == 0).ToList();
		RoadBooking booking = RoadBookingFor(a.artistId);
		bool timeOff = booking != null && booking.TimeOffUntilWeek >= week;
		bool booked = booking != null && booking.WeeksRemaining > 0 && !timeOff;
		bool tour = booked && booking.TourWeeks > booking.ResidencyWeeks;
		var stage = everyone.Where(m => m.lifeState == MemberLifeState.Active && m.personId != booking?.DryingOutPersonId).ToList();
		// On a real tour the dates are the work: no home rooms and no rehearsal until they're back.
		bool away = BandLife.RealTours && OnTheRoad(a.artistId, day);
		if (!timeOff && !away && stage.Count > 0) {
			var kind = tour ? WorkKind.OneNighter : booked ? WorkKind.Residency : WorkKind.ClubSet;
			float weekly = tour ? MusicianWorkService.TourWeekHours : booked ? MusicianWorkService.ResidencyWeekHours
				: (BandLifeService.IsClubFamilyGenre(a.primaryGenre) ? MemberGrowthService.ClubRoomHours : MemberGrowthService.OtherRoomHours) / 52f;
			// Only what the week so far is short of, so dated nights are inside the week's work, not on top of it.
			foreach (Musician m in stage) {
				MusicianWorkService.StartWeek(m, day / 7);
				// Signed mid-week: the days already gone belong to the January pass, not to this week.
				if (m.hoursByKind == null) m.weekStageHours = weekly * (day % 7) / 7f;
			}
			float shortfall = weekly * (day % 7 + 1) / 7f - stage.Max(m => m.weekStageHours);
			if (shortfall > 0f) {
				MusicianWorkService.Credit(a, stage, kind, shortfall, year);
				foreach (Musician m in stage) m.weekStageHours += shortfall;
			}
			if (!tour) MusicianWorkService.Credit(a, stage, WorkKind.Rehearsal, MusicianWorkService.RehearsalWeekHours / 7f
				* RehearsalRoomRules.Diligence(stage.Average(RehearsalRoomRules.Seriousness)), year);
		}
		RehearsalRoomDay(a, everyone, day, year, timeOff || tour || away);
		TourDay(a, day, year);
		if (BandLife.RehearsalRoom && (tour || away)) foreach (Musician m in stage) m.tiredness = Math.Min(1f, m.tiredness + RehearsalRoomRules.TourTravelPerDay);
		foreach (Musician m in everyone) {
			RehearsalRoomNight(a, m, day, timeOff);
			MusicianWorkService.EndDay(m);
			if (m.liveYear != year) { m.liveYear = year; m.liveCovered = 0f; }
			m.liveCovered = Math.Min(1f, m.liveCovered + 1f / BandLifeService.DaysPerYear);
		}
		MusicianWorkService.EndDay(a);
		a.RecalculateStats();
		if (BandLife.RealTours && !timeOff) OfferRoadWork(a, day);
	}

	/// <summary>Studio time teaches the people on the floor (§3.2's "recording their own record").</summary>
	private void CreditStudioWork(PendingSession session, int minutes) {
		if (!BandLife.MusicianWork || session == null) return;
		SimulatedArtist a = ArtistManager.Instance?.GetArtist(session.ArtistId);
		if (a == null || a.labelId != Label?.labelId) return;
		var floor = a.members.Where(m => m.isActive && session.ParticipantIds.Contains(m.personId)).ToList();
		MusicianWorkService.Credit(a, floor, WorkKind.Recording, minutes / 60f, MusicianWorkService.GrowthYear(YearNow));
	}

	/// <summary>What rust and time apart add to or take from a take. Zero with the switch off.</summary>
	private (float Vocal, float Ensemble) StudioConditionEffect(PendingSession session, SimulatedArtist act) {
		if (!BandLife.MusicianWork || act == null || act.playedTogether == null) return (0f, 0f);
		var floor = act.members.Where(m => m.isActive && session.ParticipantIds.Contains(m.personId)).ToList();
		if (floor.Count == 0) return (0f, 0f);
		var voices = floor.Where(m => m.isLeadVocalist).ToList();
		float vocal = -(voices.Count > 0 ? voices : floor).Average(MusicianWorkService.HandPenalty);
		float ensemble = -floor.Average(MusicianWorkService.HandPenalty);
		if (floor.Count > 1) ensemble += (MusicianWorkService.Tightness(act) - 0.5f) * 0.08f;
		if (BandLife.RehearsalRoom) {
			vocal -= (voices.Count > 0 ? voices : floor).Average(m => RehearsalRoomRules.HoarsePenalty(m) + RehearsalRoomRules.TiredPenalty(m));
			ensemble -= floor.Average(RehearsalRoomRules.TiredPenalty);
			// A week spent getting ready for the studio shows on the first dates after it.
			if (rehearsalWeeks.Any(w => w.ArtistId == act.artistId && w.Focus == RehearsalFocus.StudioPrep && SceneDay - w.ThroughDay <= 14)) ensemble += 0.025f;
		}
		return (vocal, ensemble);
	}

	/// <summary>
	/// "Last spring... tonight..." (§3.6). Only two sets you heard yourself are compared, at least a month apart, and only
	/// what the two readings can honestly carry: a small difference is "about the same".
	/// </summary>
	internal static string SinceLastHeard(ScoutingDossier dossier) {
		if (!BandLife.MusicianWork || dossier == null) return null;
		var heard = ScoutingComparison.Performances(dossier).Where(o => o.Interpretation != null && o.Coverage >= .5f).ToList();
		if (heard.Count < 2) return null;
		var now = heard[^1];
		var then = heard.LastOrDefault(o => o.OccurredDay <= now.OccurredDay - SinceGapDays);
		if (then == null) return null;
		var changes = new List<string>();
		void Compare(float delta, string better, string worse) {
			if (delta >= HeardChange) changes.Add(better); else if (delta <= -HeardChange) changes.Add(worse);
		}
		// A house band's playing says nothing about how the act has come along.
		if (!now.Interpretation.HouseBand && !then.Interpretation.HouseBand)
			Compare(now.Interpretation.Execution - then.Interpretation.Execution, "the playing was surer", "the playing was rougher");
		Compare(now.Interpretation.Communication - then.Interpretation.Communication, "they held the room better", "they held the room less");
		if (now.Interpretation.Vocals is { } v && then.Interpretation.Vocals is { } w)
			Compare(v - w, "the singing was stronger", "the singing was weaker");
		string when = LocalSceneRoomService.Date(then.OccurredDay.Value).ToHeadlineString();
		bool sameLineup = then.PersonIds.OrderBy(i => i, StringComparer.Ordinal).SequenceEqual(now.PersonIds.OrderBy(i => i, StringComparer.Ordinal));
		string text = changes.Count == 0 ? $"Since {when}: they sounded about the same to you." : $"Since {when}, to your ear {string.Join(", and ", changes)}.";
		return sameLineup ? text : text + " The line-up had changed between those nights.";
	}

	public const int SinceGapDays = 28;
	public const float HeardChange = 0.12f;
}
public partial class PlayerDesk {
	/// <summary>Checks only: send an act home for some weeks.</summary>
	internal void GiveTimeOffForChecks(SimulatedArtist a, int weeks) => BookingFor(a).TimeOffUntilWeek = ChartWeekNow + weeks;
}
