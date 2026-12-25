using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public sealed record OfficeMailing {
	public string RecordId { get; set; }
	public string RegionId { get; set; }
	public List<string> Stations { get; set; } = new();
	public int MinutesLeft { get; set; }
	public int DelayWeeks { get; set; }
	public float Postage { get; set; }
	public string RollKey { get; set; }
}

// ============================================================================================
// PROMO MECHANIC DIRECTIVE §5 -- THE MAILING.
//
// The office-bound, cheap, weak version of §4: the only way to touch a market you can't drive to.
// Draws only from PressStock.PromoRemaining (never Remaining) and writes only into
// RecordServicing and, on the rare unprompted callback, the Rolodex -- same discipline as the
// station-stop verbs in PlayerDesk.StationStops.cs. Reads ReporterStationsInRegion read-only; no
// new random draw beyond which stations get picked and whether each roll lands.
// ============================================================================================
public partial class PlayerDesk : Node {

	// Directive §5: "ActionCosts.Planning (2h) for up to ~25 pieces, plus an hour per further 25."
	public const int MailingFreePieces = 25;
	public const int MailingPiecesPerExtraHour = 25;
	// Directive §5: "~$0.14: a record mailer plus period postage."
	public const float MailerCostPerCopy = 0.14f;

	private const float MailingLandingBaseMin = 0.20f;
	private const float MailingLandingBaseMax = 0.35f;
	private const float MailingChartedHistoryBonus = 0.08f;
	private const float MailingRolodexRelationshipBonus = 0.07f;
	// Directive §5: "conviction ~ 0.2 -- enough to clear Objection.NotServiced and nothing more."
	private const float MailingServicedConviction = 0.20f;
	// Directive §5: "a small chance the jock's card enters the Rolodex unprompted."
	private const float MailingUnpromptedCallbackChance = 0.15f;

	/// <summary>Directive §5: the chance one mailed piece lands on a desk instead of the bin. The
	/// ~20-35% base is set by label reputation; charted history on this record, an existing Rolodex
	/// relationship with the station, and a live trade review pick or breakout listing (§6.1/§6.3 --
	/// "a mailing with a story behind it is a different object from a mailing without one") each raise
	/// it further.</summary>
	private float MailingLandingChance(string recordId, string stationId) {
		float chance = Mathf.Lerp(MailingLandingBaseMin, MailingLandingBaseMax, Mathf.Clamp(Label?.reputation ?? 0f, 0f, 1f));
		RecordRuntimeData rec = ReleasedRecords.FirstOrDefault(r => r.baseRecord?.recordId == recordId);
		if (rec != null && rec.peakPosition > 0) chance += MailingChartedHistoryBonus;
		if (rolodex.Any(e => e.stationId == stationId)) chance += MailingRolodexRelationshipBonus;
		chance += TradeMailingLandingBonus(recordId);
		chance += TradeSubscriptionMailingBonus;
		if (BoomExpanded) chance += 0.10f;
		// Post-Sept. 13, 1960: stations demanded written no-payola affidavits before trusting indie promo mailings.
		if (CriminalPayolaLaw) chance += HasNoPayolaAffidavit(stationId) ? 0.12f : -0.08f;
		return Mathf.Clamp(chance, 0f, 1f);
	}

	internal float MailingLandingChanceForChecks(string recordId, string stationId) => MailingLandingChance(recordId, stationId);

	// Bug report: "when mailing, it should NOT tell me how much 'mailed', how much 'landed', the
	// second I click to mail. I should not know for weeks, if ever." How long before a mailing's
	// fate is even findable -- see ResolvePendingMailings and PendingMailing.cs.
	private const int MailingResolveMinWeeks = 1;
	private const int MailingResolveMaxWeeks = 3;

	/// <summary>Directive §5: MailPromoCopies(recordId, regionId, count) -- home only. Up to `count`
	/// promo copies go out to up to `count` not-already-serviced reporter stations in the region.
	/// Deliberately a bad deal per copy (most of it lands in the bin) and an unbeatable deal per mile
	/// (it's the only way to touch a city you haven't driven to). The hours/cash/copies are spent now;
	/// the landing roll and any callback are deferred to <see cref="ResolvePendingMailings"/> so the
	/// player doesn't get told the outcome the instant they click the button -- a mailing was a letter
	/// dropped in a box, not a phone call.</summary>
	/// <summary>How many reporter stations in the region don't have this record yet: the most one mailing can send.
	/// (Playtest 2026-11-04: the form said 25 and the mailing sent 10 without saying why.)</summary>
	public int MailableStationCount(string recordId, string regionId) =>
		MailableStations(recordId, regionId).Count();

	internal IEnumerable<(string RecordId, string Title, int PromoOnHand)> MailingRecords() {
		var records = PromoSinglesOnHand().Select(record => record.RecordId)
			.Concat(pendingMailings.Select(mailing => mailing.RecordId))
			.Concat(ReleasedRecords.Where(record => record.baseRecord?.format == ReleaseFormat.Single)
				.Select(record => record.baseRecord.recordId));
		if (secretary.Mailing is { } queued) records = records.Append(queued.RecordId);
		return records.Distinct(StringComparer.Ordinal).Where(id => !IsMasterOut(id))
			.Select(id => (id, TitleForRecord(id), StockFor(id)?.PromoRemaining ?? 0));
	}

	private bool MailingQueued(string recordId, string stationId) =>
		secretary.Mailing is { } mailing && mailing.RecordId == recordId && mailing.Stations.Contains(stationId);

	private bool MailingInTransit(string recordId, string stationId) =>
		pendingMailings.Any(m => m.RecordId == recordId && m.StationIds.Contains(stationId));

	public (int Unsent, int Queued, int Transit, int Serviced) MailingStatus(string recordId, string regionId) {
		int unsent = 0, queued = 0, inTransit = 0, serviced = 0;
		foreach (var station in ChartManager.Instance?.ReporterStationsInRegion(regionId) ?? Array.Empty<RadioStation>()) {
			if (station == null) continue;
			if (IsServiced(recordId, station.stationId)) serviced++;
			else if (MailingInTransit(recordId, station.stationId)) inTransit++;
			else if (MailingQueued(recordId, station.stationId)) queued++;
			else unsent++;
		}
		return (unsent, queued, inTransit, serviced);
	}

	private IEnumerable<RadioStation> MailableStations(string recordId, string regionId) =>
		(ChartManager.Instance?.ReporterStationsInRegion(regionId) ?? Array.Empty<RadioStation>())
			.Where(s => s != null && !IsServiced(recordId, s.stationId) &&
				!MailingQueued(recordId, s.stationId) && !MailingInTransit(recordId, s.stationId));

	public bool MailPromoCopies(string recordId, string regionId, int count, out string message) =>
		PreparePromoMailing(recordId, regionId, count, delegateToOffice: false, out message);

	public bool AssignOfficeMailing(string recordId, string regionId, int count, out string message) =>
		PreparePromoMailing(recordId, regionId, count, delegateToOffice: true, out message);

	public OfficeMailing OfficeMailingInTray => secretary.Mailing;
	public bool CanAssignOfficeMailing => AtHome && !IsGameOver && HasSecretary && OfficeEmployee.Person.Shift != OfficeShift.Legacy && secretary.Mailing == null;

	private bool PreparePromoMailing(string recordId, string regionId, int count, bool delegateToOffice, out string message) {
		message = null;
		if (Label == null) { message = "You don't have a label yet."; return false; }
		if (!RequireHome(out message)) return false;
		if (delegateToOffice && !CanAssignOfficeMailing) { message = "The office must have an employee on the schedule and an empty mailing tray."; return false; }
		if (string.IsNullOrEmpty(recordId)) { message = "Pick a single to mail."; return false; }
		if (IsMasterOut(recordId)) { message = $"\"{TitleForRecord(recordId)}\" isn't yours to mail right now -- {OutReason(recordId)}."; return false; }
		MarketRegion region = ChartManager.Instance?.GetRegionById(regionId);
		if (region == null) { message = "No such region."; return false; }
		if (count <= 0) { message = "Mail at least one copy."; return false; }

		PressStock stock = StockFor(recordId);
		int available = stock?.PromoRemaining ?? 0;
		if (available <= 0) { message = "No promo copies on hand -- press some, or strike a repress all-promo."; return false; }

		string officeKey = delegateToOffice ? $"{BandLife.WorldSeed}|office-mail|{Label.labelId}|{SceneDay}|{NowMinute}|{recordId}|{regionId}" : null;
		var stations = MailableStations(recordId, regionId);
		var targets = (delegateToOffice ? stations.OrderBy(s => MixedUnit(officeKey + "|" + s.stationId))
				: stations.OrderBy(_ => GameRandom.Randf()))
			.Take(Mathf.Min(count, available))
			.ToList();
		if (targets.Count == 0) { message = $"No unserviced stations in {region.regionName} are available to mail. Check the queued and in-transit counts."; return false; }

		int hours = ActionCosts.Planning
			+ Mathf.CeilToInt(Mathf.Max(0, targets.Count - MailingFreePieces) / (float)MailingPiecesPerExtraHour);
		if (!delegateToOffice && !Require(hours, out message)) return false;
		float cost = targets.Count * MailerCostPerCopy;
		if (Label.cashReserves < cost) { message = $"You're ${cost - Label.cashReserves:N0} short of the ${cost:N0} mailing."; return false; }

		if (!delegateToOffice) DeskSpend(hours);
		stock.PromoRemaining -= targets.Count;
		var ids = targets.Select(s => s.stationId).ToList();
		if (delegateToOffice) {
			AdvanceOfficeWork(SceneDay * MinutesPerDay + NowMinute);
			// Open cartons on the only desk slow the paperwork.
			double clutter = !Office.Storefront && Office.PickTickets.Count > 0 ? 1.2 : 1.0;
			int minutes = (int)Math.Ceiling(hours * 60 * (1.25 - OfficeEmployee.Person.AdminSpeed * .05) * clutter
				* (OwnsFixture(OfficeFixture.Typewriter) ? .8 : 1) - 1e-9);
			secretary.Mailing = new OfficeMailing { RecordId = recordId, RegionId = regionId, Stations = ids,
				MinutesLeft = minutes, Postage = cost, DelayWeeks = 1 + (int)(StableUnit(officeKey) * 3), RollKey = officeKey };
			Label.cashReserves -= cost; // Cash and promo copies are placed in the signed job envelope until dispatch.
			message = $"Signed a mailing for {targets.Count} stations with ${cost:F2} for postage.";
			Note(message);
		} else {
			OfficeExpense(cost);
			DispatchPromoMailing(recordId, regionId, ids, GameRandom.RandRange(MailingResolveMinWeeks, MailingResolveMaxWeeks), cost);
			message = $"{targets.Count:N0} mailed, ${cost:N0} gone. Could be weeks before you hear anything back.";
		}
		Changed?.Invoke();
		return true;
	}

	private void DispatchPromoMailing(string recordId, string regionId, List<string> ids, int delayWeeks, float cost, string officeRollKey = null) {
		string title = TitleForRecord(recordId);
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		pendingMailings.Add(new PendingMailing {
			RecordId = recordId, RegionId = regionId, StationIds = ids,
			MailedWeek = week, ResolveWeek = week + delayWeeks, OfficeRollKey = officeRollKey,
		});
		string region = ChartManager.Instance?.GetRegionById(regionId)?.regionName ?? regionId;
		Note($"Mailed {ids.Count:N0} promo cop{(ids.Count == 1 ? "y" : "ies")} of \"{title}\" around {region} for ${cost:N2}. Now you wait.");
	}

	public void CancelOfficeMailing() {
		if (!RequireOfficeStaffAction(out _) || secretary.Mailing == null) return;
		ReturnOfficeMailing();
		Changed?.Invoke();
	}

	private void ReturnOfficeMailing() {
		var mailing = secretary.Mailing;
		secretary.Mailing = null;
		Label.cashReserves += mailing.Postage;
		if (StockFor(mailing.RecordId) is { } stock && !MasterGone(mailing.RecordId)) stock.PromoRemaining += mailing.Stations.Count;
	}

	private void AdvanceOfficeWork(int until) {
		ApplyStandingOrder();
		AdvanceBackRoom(until);
		AdvanceField(until);
		int from = secretary.WorkCursor;
		if (until <= from) return;
		secretary.WorkCursor = until;
		if (OfficeEmployee is not { Paused: false } employee || secretary.PaidThrough is not int paid) return;
		from = Math.Max(from, employee.StartDay * MinutesPerDay + OfficeShiftHours(employee.Person.Shift).Start);
		until = Math.Min(until, paid * MinutesPerDay);
		if (secretary.Mailing is { } queued && IsMasterOut(queued.RecordId)) {
			string why = OutReason(queued.RecordId);
			ReturnOfficeMailing();
			Note($"The signed mailing was returned: {why}.");
		}
		for (int instant = from; instant < until && (secretary.Mailing != null || Office.PickTickets.Count > 0 ||
				instant < secretary.BusyUntil || NextAccountsJob() != null); instant++) {
			int day = instant / MinutesPerDay;
			int minute = instant % MinutesPerDay;
			if (!OfficeOpenAt(instant) || !SecretaryShiftAt(day, minute, out int extra)) continue;
			// A call or a walk already under way runs out first.
			if (instant < secretary.BusyUntil) { employee.ProductiveMinutes++; employee.ExtraMinutes += extra; continue; }
			// Then whatever stands highest on the list that has something waiting. After hours only the mail is worked.
			foreach (var duty in DutiesOf(employee)) {
				if (duty == OfficeDuty.Mail && secretary.Mailing is { } mailing) {
					employee.ProductiveMinutes++;
					employee.ExtraMinutes += extra;
					if (--mailing.MinutesLeft > 0) break;
					secretary.Mailing = null;
					Label.monthlyExpenses += mailing.Postage;
					DispatchPromoMailing(mailing.RecordId, mailing.RegionId, mailing.Stations, mailing.DelayWeeks, mailing.Postage, mailing.RollKey);
					break;
				}
				if (extra > 0) continue;
				if (duty == OfficeDuty.Packing && DeskPacks(day) && SecretaryLifts) {
					int away = WorkPickTicket(employee.Person.Name, employee.Person.BackroomGrit * 10, instant + 1);
					if (away < 0) continue;
					employee.ProductiveMinutes++;
					if (away > 0) secretary.BusyUntil = instant + 1 + away;
					break;
				}
				if (duty == OfficeDuty.Accounts && NextAccountsJob() is { } job) {
					int minutes = Math.Max(1, (int)Math.Ceiling(job.Minutes * (1.25 - employee.Person.Bookkeeping * .05)));
					if (!SecretaryShiftAt(day, minute + minutes - 1, out _)) continue;
					job.Do();
					secretary.BusyUntil = instant + minutes;
					employee.ProductiveMinutes++;
					break;
				}
			}
		}
	}

	/// <summary>Rolls the landing chance for every mailing whose wait is up, weeks after the copies
	/// actually went in the mail -- see MailPromoCopies. Reports one aggregate line per mailing
	/// (how many of what you sent actually landed), same "it arrives as news" shape as
	/// ResolveTradeSubmissions and ScanForCoversOfOwnSongs, not a per-station breakdown up front.</summary>
	private void ResolvePendingMailings() {
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		foreach (PendingMailing mailing in pendingMailings.Where(m => week >= m.ResolveWeek).ToList()) {
			pendingMailings.Remove(mailing);
			string title = TitleForRecord(mailing.RecordId);
			MarketRegion region = ChartManager.Instance?.GetRegionById(mailing.RegionId);
			var stationsById = (ChartManager.Instance?.ReporterStationsInRegion(mailing.RegionId) ?? Array.Empty<RadioStation>())
				.Where(s => s != null).ToDictionary(s => s.stationId, StringComparer.Ordinal);

			int landed = 0;
			foreach (string stationId in mailing.StationIds) {
				if (!stationsById.TryGetValue(stationId, out RadioStation station)) continue; // station gone (era turnover) -- silently in the bin
				float Roll(string purpose) => mailing.OfficeRollKey == null ? GameRandom.Randf()
					: StableUnit(mailing.OfficeRollKey + "|" + stationId + "|" + purpose);
				if (Roll("landing") >= MailingLandingChance(mailing.RecordId, stationId)) continue; // in the bin
				landed++;
				ServiceStation(mailing.RecordId, stationId, MailingServicedConviction, ServicingSource.Mailed);
				// A jock who liked it rings the office once (PlayerDesk.Phone). If nobody picks up, the spin is gone and he never knows.
				if (!rolodex.Any(e => e.stationId == stationId) && Roll("callback") < MailingUnpromptedCallbackChance
					&& InterestedInMailing(station, mailing.RecordId))
					QueueRing(new PendingRing { Kind = RingKind.DjCallback, StationId = stationId, RegionId = mailing.RegionId, RecordId = mailing.RecordId, Week = week });
			}

			string regionName = region?.regionName ?? mailing.RegionId;
			Note(landed > 0
					? $"Word's back on the \"{title}\" mailing to {regionName}: {landed} of {mailing.StationIds.Count} landed."
					: $"Nothing came back on the \"{title}\" mailing to {regionName}. Most of it never does.");
		}
	}
}
