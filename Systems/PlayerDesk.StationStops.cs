using System.Collections.Generic;
using System.Linq;
using Godot;

// ============================================================================================
// PROMO MECHANIC DIRECTIVE §4 -- THE STATION IS A STOP ON THE DAY SHEET.
//
// StopKind.Station stops are projected read-only from the real reporter stations ChartManager
// already runs (see PlayerDesk.EnsureStops) -- never invented, never a parallel random draw. The
// verbs here are the promo half of the trunk's Pitch/Consign/Service: they draw only from
// PressStock.PromoRemaining (never Remaining -- the two pools never convert into each other) and
// write only into RecordServicing, rapport, and the Rolodex -- never into OnHand or OpenBalance,
// which a Station stop doesn't have.
// ============================================================================================
public partial class PlayerDesk : Node {

	public const int DropOffMinutes = 20;
	public const int WaitForHimMinutes = 90;
	public const int LeaveWithReceptionistMinutes = 5;
	public const int AskSurveyMinutes = 10;
	public const int DeliverAcetateMinutes = 20;
	/// <summary>The TOP of the range a station will keep, not the flat amount it always takes -- see
	/// <see cref="DropOffAtStation"/>. A jock who wants a record keeps one for his own shift, one for
	/// the other jock, and one for the library; a jock doing you a favour keeps one.</summary>
	public const int DropOffMaxCopies = 4;

	private const float DropOffConviction = 0.75f;
	private const float WaitForHimConviction = 0.90f;
	private const float ReceptionistConviction = 0.35f;
	private const float DropOffRapportGain = 0.03f;
	private const float WaitForHimRapportGain = 0.07f;
	// Directive §4: "the pitch scene opens in person... and a bonus to the roll." Standing in the
	// lobby is worth roughly what a well-argued counter is worth (see PlayerDesk.RolodexVerbs.CounterWeight).
	private const float WaitForHimInPersonBonus = 0.18f;

	/// <summary>Promo copies sitting in the office, ready to carry to a station. (recordId, title,
	/// promo on hand) -- the servicing-verb equivalent of PressedSinglesOnHand's sellable pool.</summary>
	public IEnumerable<(string RecordId, string Title, int PromoOnHand)> PromoSinglesOnHand() {
		foreach (var kv in inventory)
			if (kv.Value.PromoRemaining > 0) yield return (kv.Key, TitleForRecord(kv.Key), kv.Value.PromoRemaining);
	}

	/// <summary>Shared gate for every station-stop verb: a real Station stop, in the city you're
	/// standing in, a real single with promo stock on hand to give him.</summary>
	private bool ValidateStationAction(string stopId, string recordId, out PlayerStop stop,
			out RadioStation station, out PressStock stockOnHand, out string message) {
		stop = null; station = null; stockOnHand = null; message = null;
		if (Label == null) { message = "You don't have a label yet."; return false; }
		stop = GetStop(stopId);
		if (stop == null || stop.Kind != StopKind.Station) { message = "No such station."; return false; }
		if (stop.CityId != CurrentCityId) { message = "You have to be in town to walk into that station."; return false; }
		station = ChartManager.Instance?.GetRadioStation(stop.StationId);
		if (station == null) { message = $"{stop.DisplayName} isn't on the air any more."; return false; }
		if (string.IsNullOrEmpty(recordId)) { message = "Pick a single to service."; return false; }
		if (IsMasterOut(recordId)) { message = $"\"{TitleForRecord(recordId)}\" isn't yours to service right now -- {OutReason(recordId)}."; return false; }
		stockOnHand = StockFor(recordId);
		if (stockOnHand == null || stockOnHand.PromoRemaining <= 0) { message = "No promo copies on hand -- press some, or strike a repress all-promo."; return false; }
		return BusinessOpen(LeaveWithReceptionistMinutes, out message);
	}

	/// <summary>The Rolodex card for this station's lead jock, creating one (a discovery) when
	/// requested and none exists yet. Leave with the Receptionist passes discover:false -- directive
	/// §4: "No rapport, no discovery." <paramref name="discoveryLogLine"/> lets a non-visit discovery
	/// (directive §5's unprompted mail callback) log something truthful instead of the default
	/// in-person line.</summary>
	private RolodexEntry EnsureStationEntry(RadioStation station, bool discover, string discoveryLogLine = null) {
		RolodexEntry entry = CurrentDjCard(station);
		if (entry != null || !discover) return entry;
		Deejay dj = ChartManager.Instance?.GetDeejay(station.leadDjId);
		if (dj == null) return null;
		entry = new RolodexEntry {
			djId = dj.djId, stationId = station.stationId,
			state = DiscoveryState.Introduced,
			displayName = SynthesizeDJName(dj, station), portraitKey = dj.archetype.ToString(),
			shiftKnown = false,
		};
		entry.log.Add($"{Today()} — {discoveryLogLine ?? $"Met him in person at {station.callsign}."}");
		rolodex.Add(entry);
		NoteWintersOnNewCard(entry);
		return entry;
	}

	/// <summary>Directive §4: "Drop off a copy" -- 20 min, conviction ~0.75. A small rapport tick, and a
	/// discovery if this jock isn't in the book yet.
	///
	/// Bug report: "I'm handing out 2 copies to every record station? And they always accept them? I
	/// don't have to fight for them?" Both halves were literally true -- the verb took the flat
	/// DropOffMaxCopies with no roll of any kind, so a Top 40 station took exactly as many copies of a
	/// gospel side from a stranger as an R&amp;B station took of a hot local record from a man it knew.
	/// It reads the room now (see <see cref="StationInterest"/>): the format, the jock's own taste, what
	/// rapport you've built, and what the record is. He can wave you off -- and that refusal is what
	/// WAIT FOR HIM and LEAVE W/ DESK are for.</summary>
	public bool DropOffAtStation(string stopId, string recordId, out string message) {
		if (!ValidateStationAction(stopId, recordId, out PlayerStop stop, out RadioStation station, out PressStock stockOnHand, out message)) return false;
		if (!RequireMinutes(DropOffMinutes, out message)) return false;

		SpendMinutes(DropOffMinutes);
		stop.LastVisitWeek = ChartManager.Instance?.GetCurrentChartWeek() ?? stop.LastVisitWeek;
		string title = TitleForRecord(recordId);
		float interest = StationInterest(station, recordId, out string coolReason);

		if (GameRandom.Randf() > Mathf.Clamp(DropOffBaseChance + interest * DropOffInterestWeight, 0.06f, 0.96f)) {
			// A no still put you in front of him -- he knows the label's name now, and nothing else.
			RolodexEntry met = EnsureStationEntry(station, discover: true);
			met?.log.Insert(0, $"{Today()} — Wouldn't take \"{title}\" off my hands.");
			Note($"{station.callsign} wouldn't take \"{title}\" -- {coolReason}.");
			GameDate date = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate;
			message = StationPassDialogue(station.callsign, title, coolReason, date);
			Changed?.Invoke();
			return true;
		}

		// How many he'll actually keep: a jock taking a record he has no intention of playing keeps one
		// for the pile; a jock who likes it keeps a spare for the other shift and one for the library.
		int copies = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(1f, DropOffMaxCopies, interest)), 1, stockOnHand.PromoRemaining);
		stockOnHand.PromoRemaining -= copies;
		// Conviction is what he'll actually give it, not a flat number for walking in the door.
		ServiceStation(recordId, station.stationId, Mathf.Lerp(DropOffConvictionCool, DropOffConviction, interest), ServicingSource.HandDelivered);

		RolodexEntry entry = EnsureStationEntry(station, discover: true);
		if (entry != null) {
			float after = ApplyRapport(entry, DropOffRapportGain * Mathf.Lerp(0.5f, 1.5f, interest));
			entry.MaybePromoteState(after);
			entry.log.Insert(0, $"{Today()} — Dropped off \"{title}\" in person, {copies} cop{(copies == 1 ? "y" : "ies")}.");
		}
		Note($"Dropped {copies} promo cop{(copies == 1 ? "y" : "ies")} of \"{title}\" at {station.callsign}.");
		message = copies > 1
			? $"{station.callsign} took {copies} -- he wanted a spare for the other shift."
			: $"Left one with {station.callsign}. It's in the pile.";
		message += TownPlacementLine(recordId, station);
		Changed?.Invoke();
		return true;
	}

	// What a cold walk-in is worth on its own, and how much the room adds on top.
	private const float DropOffBaseChance = 0.22f;
	private const float DropOffInterestWeight = 0.72f;
	private const float DropOffConvictionCool = 0.45f;

	internal static string StationPassDialogue(string callsign, string title, string coolReason, GameDate date) {
		string climate = RadioEra.RegulatoryHeat(date.year, date.month) >= 0.8f
			? " \"Since the payola hearings, the office wants every pitch aboveboard. Leave it with reception, not money with me.\""
			: "";
		return $"{callsign} passed on \"{title}\" -- {coolReason}.{climate} You can wait for him ({TaskTime(WaitForHimMinutes)}), or leave a promo with reception ({TaskTime(LeaveWithReceptionistMinutes)}).";
	}

	/// <summary>How much this station wants this record, 0-1 -- the one place the station verbs ask that
	/// question. Built only from things that already exist: the real <see cref="ChartManager.FormatAdmittanceFor"/>
	/// the weekly playlist meeting scores with, the jock's own genre affinity, the rapport the player has
	/// actually cultivated, and the record's hook. No new station stat, and no parallel taste model.
	/// <paramref name="coolReason"/> comes back with the biggest thing standing in the way, so a refusal
	/// tells the player something he can act on rather than reading as a coin flip.</summary>
	private float StationInterest(RadioStation station, string recordId, out string coolReason, Record preview = null) {
		coolReason = "he's just not interested";
		var record = ReleasedRecords.FirstOrDefault(r => r.baseRecord?.recordId == recordId)?.baseRecord ?? preview;
		if (record == null) return 0.3f;
		var chart = ChartManager.Instance;
		int year = TimeManager.Instance?.CurrentDate.year ?? 1960;
		Genre genre = record.primaryGenre;

		float format = Mathf.Clamp(chart?.FormatAdmittanceFor(genre, station, year) ?? 0.5f, 0f, 1f);
		Deejay dj = chart?.GetDeejay(station.leadDjId);
		float affinity = Mathf.Clamp((dj?.GenreAffinity(genre) ?? 1f) * 0.5f, 0f, 1f);
		float rapport = Mathf.Clamp(station.rt?.Rapport(Label?.labelId ?? "") ?? 0f, 0f, 1f);
		float hook = Mathf.Clamp(record.hookStrength, 0f, 1f);
		// A name he knows gets the record taken: the act's fame and the label's own record. Both 0 for an unknown.
		float fame = ActFame01(ArtistManager.Instance?.GetArtist(record.artistId)), name = Label == null ? 0f : LabelName01(), town = Mathf.Max(TownSales01(recordId, station), SurveyFor(recordId, station).Proof);

		if (format < 0.25f) coolReason = $"a {GenreNameFormatter.Format(genre)} side isn't what {station.callsign} programmes";
		else if (rapport < 0.10f && fame < 0.25f && name < 0.35f && town < 0.5f) coolReason = "he's never heard of you and the stack's already full";
		else if (hook < 0.45f) coolReason = "he listened to eight bars and handed it back";

		return Mathf.Clamp(format * 0.35f + affinity * 0.15f + rapport * 0.20f + hook * 0.30f + fame * 0.12f + name * 0.12f + town * 0.12f, 0f, 1f);
	}

	/// <summary>Directive §4: "Wait for him" -- 90 min, 1-2 promo copies, conviction ~0.90, and the pitch
	/// scene opens in person: the RolodexCall beats run with the connect roll skipped and a bonus to
	/// the roll, because you're standing in the lobby, not hoping the switchboard puts you through.</summary>
	public RolodexCall WaitForHimAtStation(string stopId, string recordId, out string message) {
		if (!ValidateStationAction(stopId, recordId, out PlayerStop stop, out RadioStation station, out PressStock stockOnHand, out message)) return null;
		if (ActiveCall != null || TodayAt(station.stationId).Reached == station.leadDjId) {
			message = "You've already had your conversation. Leave a copy at the desk instead.";
			return null;
		}
		if (!RequireMinutes(WaitForHimMinutes, out message)) return null;

		RolodexEntry entry = rolodex.FirstOrDefault(e => e.stationId == station.stationId && e.djId == station.leadDjId && e.appointmentRecordId == recordId)
			?? EnsureStationEntry(station, discover: true);
		if (entry == null) { message = "There's nobody here to wait for -- the station has no lead jock on record."; return null; }

		SpendMinutes(WaitForHimMinutes);
		// No refusal roll here -- you waited him out, so he takes it and the pitch scene IS the fight.
		// How many he keeps still reads the room, the same as a drop-off.
		float interest = StationInterest(station, recordId, out _);
		int copies = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(1f, DropOffMaxCopies, interest)), 1, stockOnHand.PromoRemaining);
		stockOnHand.PromoRemaining -= copies;
		ServiceStation(recordId, station.stationId, WaitForHimConviction, ServicingSource.HandDelivered);
		stop.LastVisitWeek = ChartManager.Instance?.GetCurrentChartWeek() ?? stop.LastVisitWeek;
		// You showed up -- the promise is kept, whether or not it was ever made.
		if (entry.appointmentRecordId == recordId) { entry.appointmentRecordId = ""; entry.appointmentExpiresWeek = 0; }

		float after = ApplyRapport(entry, WaitForHimRapportGain);
		entry.MaybePromoteState(after);
		string title = TitleForRecord(recordId);
		entry.log.Insert(0, $"{Today()} — Waited him out at {station.callsign} and put \"{title}\" in his hands.");
		Note($"Waited for {entry.displayName} at {station.callsign} -- \"{title}\" serviced in person.");
		// Standing in front of him IS your conversation with him today -- no phoning him again after this.
		RadioReached(entry);

		RolodexCallContext ctx = BuildCallContext(entry, recordId);
		ctx.inPerson = true;
		var call = new RolodexCall { entry = entry, ctx = ctx, recordId = recordId, stage = CallStage.Open, inPersonBonus = WaitForHimInPersonBonus };
		EnsureDelivery(entry, ctx.dj);
		call.Say(RolodexSceneBeat.Opening, $"He takes the record out of your hand and looks at the label before he looks at you. \"All right,\" he says. \"You drove out here, so I'm listening. What is it?\"");
		ApplyOpeningReturn(call);
		foreach (CallLine read in PassiveReads(ctx)) call.transcript.Add(read);
		string situation = SituationRead(ctx);
		if (situation != null) call.Say(RolodexSceneBeat.SituationRead, situation);
		ActiveCall = call;
		message = $"He's listening, in person, at {station.callsign}." + TownPlacementLine(recordId, station);
		Changed?.Invoke();
		return call;
	}

	/// <summary>Directive §4: "Leave it with the receptionist" -- 5 min, 1 promo copy, conviction
	/// ~0.35. No rapport, no discovery -- what you do when you're behind schedule.</summary>
	public bool LeaveWithReceptionist(string stopId, string recordId, out string message) {
		if (!ValidateStationAction(stopId, recordId, out PlayerStop stop, out RadioStation station, out PressStock stockOnHand, out message)) return false;
		if (TimeManager.Instance?.CanAffordMinutes(LeaveWithReceptionistMinutes) != true) {
			message = "Not enough of the day left for even that."; return false;
		}

		SpendMinutes(LeaveWithReceptionistMinutes);
		stockOnHand.PromoRemaining -= 1;
		ServiceStation(recordId, station.stationId, ReceptionistConviction, ServicingSource.HandDelivered);

		string title = TitleForRecord(recordId);
		Note($"Left a copy of \"{title}\" with the front desk at {station.callsign} -- nobody you could put a name to.");
		message = $"Left with the desk at {station.callsign}. It's in the building, for what that's worth." + TownPlacementLine(recordId, station);
		Changed?.Invoke();
		return true;
	}

	/// <summary>Directive §4: "Ask what's on the survey" -- 10 min, free. Two reads, and the second is the
	/// one that matters: this station's current spin tiers for the player's own records, AND "which local
	/// dealers report to it" (§7.1). That second half is the setup for everything in §7 -- the honest
	/// report verb and the hype both turn on knowing WHICH counter the survey is actually compiled from.
	/// Free information, and the cheapest way to find it.</summary>
	public bool AskWhatsOnSurvey(string stopId, out string message) {
		message = null;
		if (Label == null) { message = "You don't have a label yet."; return false; }
		PlayerStop stop = GetStop(stopId);
		if (stop == null || stop.Kind != StopKind.Station) { message = "No such station."; return false; }
		if (stop.CityId != CurrentCityId) { message = "You have to be in town to ask."; return false; }
		var chart = ChartManager.Instance;
		RadioStation station = chart?.GetRadioStation(stop.StationId);
		if (station == null) { message = $"{stop.DisplayName} isn't on the air any more."; return false; }
		if (!BusinessOpen(AskSurveyMinutes, out message)) return false;
		if (TimeManager.Instance?.CanAffordMinutes(AskSurveyMinutes) != true) { message = "Not enough of the day left."; return false; }

		SpendMinutes(AskSurveyMinutes);
		var lines = new List<string>();
		foreach (RecordRuntimeData rec in ReleasedRecords) {
			if (rec?.baseRecord == null) continue;
			SpinTier tier = chart.SpinTierOf(station.stationId, rec.baseRecord.recordId);
			if (tier == SpinTier.None) continue;
			var record = rec.baseRecord;
			string sides = (HasSplitSideAirplay(record) || record.bSideIsPlugSide) && !string.IsNullOrEmpty(record.bSideTitle)
				? HasSplitSideAirplay(record) ? $" / \"{record.bSideTitle}\" (split action across markets)"
					: $" / \"{record.bSideTitle}\" (other side)"
				: "";
			lines.Add($"\"{record.title}\"{sides} — {TierWord(tier)} rotation");
		}

		// Directive §7.1: the other half of the verb -- which dealers this station compiles its survey
		// from. Newly-learned names are called out by name; ones the player already worked out for
		// himself across the counter aren't repeated back at him.
		var newlyLearned = new List<string>();
		foreach (PlayerStop dealer in EnsureStops().Values) {
			if (dealer.Kind != StopKind.Shop || !dealer.ReportsToStationIds.Contains(stop.StationId)) continue;
			if (!KnowsWhoReports(dealer.StopId)) newlyLearned.Add(dealer.DisplayName);
			LearnWhoReports(dealer);
		}

		string sheet = lines.Count > 0
			? $"{station.callsign}'s sheet: {string.Join("; ", lines)}."
			: $"Nothing of yours is on {station.callsign}'s sheet right now.";
		string reporters = newlyLearned.Count > 0
			? $" He mentions the numbers come off {NaturalList(newlyLearned)} — that's whose counter the survey is."
			: "";
		message = sheet + reporters;
		Note($"Asked what's on the survey at {station.callsign}."
			+ (newlyLearned.Count > 0 ? $" Learned {station.callsign} compiles it off {NaturalList(newlyLearned)}." : ""));
		Changed?.Invoke();
		return true;
	}

	/// <summary>"Kaplan's", "Kaplan's and Vogel's", "Kaplan's, Vogel's and Byrne's" -- a spoken list, since
	/// this is a jock talking, not a readout.</summary>
	private static string NaturalList(IReadOnlyList<string> names) =>
		names.Count switch {
			0 => "",
			1 => names[0],
			_ => string.Join(", ", names.Take(names.Count - 1)) + " and " + names[names.Count - 1]
		};
}
