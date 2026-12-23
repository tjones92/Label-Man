using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public sealed record DecisionCallSaveData {
	public string Id { get; set; }
	public PlayerDesk.DecisionCallKind Kind { get; set; }
	public string RecordId { get; set; }
	public string ContactId { get; set; }
	public int Day { get; set; }
	public int DeadlineMinute { get; set; }
	public bool Answered { get; set; }
	public bool Reserved { get; set; }
	public bool Auditioned { get; set; }
	public string SubjectId { get; set; }
	public int SubjectDay { get; set; }
	public int Quantity { get; set; }
	public int PressOrderedDay { get; set; }
	public int PressArrivalDay { get; set; }
	public int DelayDays { get; set; }
	public float Cost { get; set; }
	public string Lead { get; set; }
}

public partial class PlayerDesk {
	public enum DecisionCallKind { PressingPlant, TradeAd, Flip, ArtistAdvance, SongPlugger, StudioDeadHours, CustomPressing,
		TeenAudition, RackJobber, CodedDjPitch, BootlegAlert, ParentIntervention, TitleStrips, LabelProof }
	public enum DecisionCallChoice { Accept, FullPage, Decline, ContactDistributors, TakeMasterOffer }

	private const int DecisionCallbackMinutes = 10;
	private const float ArtistAdvanceAsk = 100f;
	private readonly List<DecisionCallSaveData> decisionCalls = new();

	private void QueueDecisionCallsAtDawn() {
		if (IsGameOver) return;
		QueueIndustryCallsAtDawn();
		if (FirstWeekActive) return;
		QueuePressingCall();
		if (LocalSceneRoomService.Date(SceneDay).DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) return;

		var records = ReleasedRecords.Where(r => r?.baseRecord?.format == ReleaseFormat.Single &&
			!IsMasterOut(r.baseRecord.recordId)).OrderBy(r => r.baseRecord.recordId, StringComparer.Ordinal).ToList();
		foreach (var rec in records) {
			var record = rec.baseRecord;
			string id = record.recordId;
			if (ActiveTradeAd(id) == null && (OpenCallDemand(id) >= 100 || rec.regionalData.Values.Any(r => r?.awareness >= .30f))) {
				int day = SceneDay;
				while (LocalSceneRoomService.Date(day).DayOfWeek != DayOfWeek.Thursday) day++;
				QueueDecisionCall(new() { Kind = DecisionCallKind.TradeAd, Id = $"trade-ad|{id}", RecordId = id, Day = day },
					10 * 60, 15 * 60, 17 * 60);
			}

			bool climbing = rec.currentPosition > 0 && (rec.lastWeekPosition == 0 || rec.currentPosition < rec.lastWeekPosition);
			if (!climbing && rec.weeksSinceRelease >= 3 && CanReverseTheSides(id)) {
				var caller = rolodex.OrderBy(e => e.stationId, StringComparer.Ordinal).FirstOrDefault(e => {
					var station = ChartManager.Instance?.GetRadioStation(e.stationId);
					return station != null && IsServiced(id, e.stationId) &&
						(record.bSideHookStrength > record.hookStrength + .08f ||
						StationNetwork.FormatFitForGenre(record.bSidePrimaryGenre, station.format) >
						StationNetwork.FormatFitForGenre(record.primaryGenre, station.format) + .12f);
				});
				if (caller != null) {
					var shift = RolodexShifts.ShiftOf(ChartManager.Instance?.GetDeejay(caller.djId));
					var (from, to) = shift switch {
						Daypart.Morning => (9, 11), Daypart.Midday => (13, 15), Daypart.Afternoon => (18, 20),
						Daypart.Evening => (19, 21), _ => (9, 10)
					};
					QueueDecisionCall(new() { Kind = DecisionCallKind.Flip, Id = $"flip|{id}", RecordId = id, ContactId = caller.stationId, Day = SceneDay },
						from * 60, to * 60, 21 * 60);
				}
			}

			if (rec.weeksSinceRelease > 8 || !rec.regionalData.Values.Any(r => r?.radioPlay >= .15f || r?.unitsSoldThisWeek >= 100)) continue;
			var artist = Roster.FirstOrDefault(a => a?.artistId == record.artistId && a.lifecycleStatus == ArtistLifecycleStatus.Active);
			if (artist == null || (artist.totalRoyaltyEarnings >= ArtistAdvanceAsk && artist.unrecoupedAdvance <= 0f)) continue;
			QueueDecisionCall(new() { Kind = DecisionCallKind.ArtistAdvance, Id = $"record-advance|{artist.artistId}",
				RecordId = id, ContactId = artist.artistId, Day = SceneDay, Cost = ArtistAdvanceAsk },
				11 * 60, 13 * 60, 20 * 60, secondWindow: (16 * 60, 18 * 60));
		}
	}

	private void QueuePressingCall() {
		int today = SceneDay;
		foreach (var order in pressOrders.OrderBy(p => p.Arrives)) {
			int proofDay = LocalSceneRoomService.Day(order.QueueComplete);
			while (LocalSceneRoomService.Date(proofDay).DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) proofDay--;
			if (Office.Storefront && today == proofDay && proofDay > LocalSceneRoomService.Day(order.Ordered))
				QueueLabelProof(order);
			int arrival = LocalSceneRoomService.Day(order.Arrives);
			// Look back from delivery so weekends never put the factory call after the shipment.
			int day = arrival - 1;
			while (LocalSceneRoomService.Date(day).DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) day--;
			if (day != today) continue;
			int ordered = LocalSceneRoomService.Day(order.Ordered);
			string key = $"plant-bottleneck|{order.RecordId}|{ordered}";
			float draw = MixedUnit($"{BandLife.WorldSeed}|{Label.labelId}|{key}");
			var rec = FindReleasedRecord(order.RecordId);
			bool underPressure = OpenCallDemand(order.RecordId) >= 100 ||
				(rec?.regionalData.Values.Any(r => r?.unitsBackordered >= 100) ?? false);
			if (draw >= (underPressure ? .35f : .07f)) continue;
			float fee = Mathf.Max(25f, Mathf.Ceil(order.Cost * .15f / 5f) * 5f);
			QueueDecisionCall(new() { Kind = DecisionCallKind.PressingPlant, Id = key, RecordId = order.RecordId, Day = day,
				PressOrderedDay = ordered, PressArrivalDay = arrival, DelayDays = draw < .035f ? 14 : 7, Cost = fee },
				9 * 60, 10 * 60 + 30, 17 * 60, secondWindow: (14 * 60, 16 * 60));
		}
	}

	private void QueueDecisionCall(DecisionCallSaveData call, int from, int to, int cutoff, (int From, int To)? secondWindow = null) {
		if (decisionCalls.Any(c => c.Kind == call.Kind) || callKeys.Any(k => k.Key == call.Id)) return;
		string key = $"{BandLife.WorldSeed}|{Label.labelId}|{call.Id}|{call.Day}";
		bool afternoon = secondWindow.HasValue && StableUnit(key + "|window") >= .5f;
		if (afternoon && secondWindow is { } window) (from, to) = window;
		var clock = TimeManager.Instance;
		from = Math.Max(from, clock.WorkdayStartHour * 60);
		if (call.Day == SceneDay) from = Math.Max(from, NowMinute + 1);
		cutoff = Math.Min(cutoff, clock.HardStopHour * 60);
		to = Math.Min(to, cutoff - PickUpMinutes);
		if (to <= from) return;

		if (call.Kind == DecisionCallKind.PressingPlant)
			call.Lead = $"The plant is checking the run of \"{TitleForRecord(call.RecordId)}\". The foreman said he'd know {(afternoon ? "this afternoon" : "this morning")}.";
		call.DeadlineMinute = cutoff;
		decisionCalls.Add(call);
		callKeys.Add(new() { Key = call.Id, Day = call.Day });
		int minute = from + (int)(StableUnit(key + "|minute") * (to - from));
		pendingRings.Add(new PendingRing { Kind = RingKind.Decision, DecisionCallId = call.Id, Day = call.Day, Tries = new() { minute } });
	}

	private bool DecisionCallCanRing(PendingRing ring) => decisionCalls.Any(c => c.Id == ring.DecisionCallId && DecisionCallIsOpen(c));
	private bool DecisionCallCanRing(PendingRing ring, int day, int minute) =>
		decisionCalls.Any(c => c.Id == ring.DecisionCallId && c.Day == day && minute < c.DeadlineMinute);
	private bool DecisionCallIsOpen(DecisionCallSaveData call) => call.Day == SceneDay && NowMinute < call.DeadlineMinute;
	public IEnumerable<DecisionCallSaveData> AnsweredDecisionCalls => decisionCalls.Where(c =>
		c.Kind != DecisionCallKind.LabelProof && c.Answered && !c.Reserved && DecisionCallIsOpen(c));
	private IEnumerable<string> PressingCallLeads() => decisionCalls.Where(c => c.Kind == DecisionCallKind.PressingPlant && c.Lead != null && !c.Answered && DecisionCallIsOpen(c))
		.Select(c => c.Lead);

	private void AnswerDecisionCall(PendingRing ring, int minute) {
		var call = decisionCalls.FirstOrDefault(c => c.Id == ring.DecisionCallId && c.Day == ring.Day && minute < c.DeadlineMinute);
		if (call == null) return;
		call.Answered = true;
		if (call.Kind == DecisionCallKind.LabelProof) {
			ReceiveLabelProof(call, officeMessageTaker ?? "Owner");
			FlagSkipStop("A label proof needs your initials", EventType.IncomingCall);
		}
		var card = DecisionCallCard(call);
		Said(card.From, card.Said, card.After);
		if (lastCallerCard != null) lastCallerCard.DecisionCallId = call.Id;
		Note($"The phone: {card.From}. {card.Said}");
		FlagSkipStop($"{card.From} called the office", EventType.IncomingCall, officeOnly: true);
	}

	public CallerCard DecisionCallCard(DecisionCallSaveData call) {
		string title = TitleForRecord(call.RecordId);
		string flip = FindReleasedRecord(call.RecordId)?.baseRecord?.bSideTitle ?? "the other side";
		string until = ClockText(call.DeadlineMinute);
		var (from, said) = call.Kind switch {
			DecisionCallKind.PressingPlant => ("The pressing plant", $"A big job bumped ‘{title}’. For ${call.Cost:N0} I can put a crew on overtime and keep your delivery. Otherwise you're looking at another {call.DelayDays} days."),
			DecisionCallKind.LabelProof => ("The label printer", $"The proof for ‘{title}’ came back without the writer credit on ‘{call.Lead}’. I need your initialed copy by {until}. Check the signature basket."),
			DecisionCallKind.TradeAd => ("Cash Box advertising", $"I'm closing the next issue and I've got room for ‘{title}’. A quarter page is ${TradeAdCost(TradeAdTier.QuarterPage):N0}, or take the full page for ${TradeAdCost(TradeAdTier.FullPage):N0}."),
			DecisionCallKind.Flip => (rolodex.FirstOrDefault(e => e.stationId == call.ContactId)?.displayName ?? "The station", $"I turned ‘{title}’ over and the kids are asking for ‘{flip}’. Are you going to work that side?"),
			DecisionCallKind.ArtistAdvance => (ArtistManager.Instance?.GetArtist(call.ContactId)?.stageName ?? "The bandleader", $"‘{title}’ is getting around. Could you let us have ${call.Cost:N0} against the royalties? The rent won't wait for a statement."),
			_ => IndustryCallDialogue(call, title)
		};
		return new() { From = from, Said = $"\"{said}\"", After = $"Give them an answer by {until}.", DecisionCallId = call.Id };
	}

	public string DecisionAcceptText(DecisionCallSaveData call) => call.Kind switch {
		DecisionCallKind.PressingPlant => $"KEEP THE SLOT (${call.Cost:N0})",
		DecisionCallKind.TradeAd => $"QUARTER PAGE (${TradeAdCost(TradeAdTier.QuarterPage):N0})",
		DecisionCallKind.Flip => $"WORK THE FLIP (${PlayerPressingQuote(MinimumPressRun(call.RecordId), true):N0})",
		DecisionCallKind.ArtistAdvance => $"SEND ${call.Cost:N0}",
		_ => IndustryCallAcceptText(call)
	};

	public string DecisionDeclineText(DecisionCallKind kind) => kind switch {
		DecisionCallKind.PressingPlant => "TAKE THE DELAY",
		DecisionCallKind.Flip => "KEEP THE A-SIDE",
		DecisionCallKind.ArtistAdvance => "TELL THEM TO WAIT",
		DecisionCallKind.ParentIntervention => "PULL THE ACT",
		DecisionCallKind.TitleStrips => "LET IT GO",
		_ => "PASS"
	};

	public bool ResolveDecisionCall(string id, DecisionCallChoice choice, bool callback, out string message) {
		var call = AnsweredDecisionCalls.FirstOrDefault(c => c.Id == id);
		if (call == null || IsGameOver) { message = "That offer has closed."; return false; }
		if (!RequireHome(out message)) return false;
		int callbackMinutes = callback ? DecisionCallbackMinutes : 0;
		int actionMinutes = DecisionActionMinutes(call, choice);
		if (NowMinute + callbackMinutes >= call.DeadlineMinute ||
			!TimeManager.Instance.CanAffordMinutes(callbackMinutes + actionMinutes)) {
			message = "There isn't time to get them back on the line.";
			return false;
		}

		bool auditioned = call.Auditioned;
		// Once terms are agreed, their paperwork or errand can run past the reply deadline.
		// Keep the call out of the expiry sweep while that action moves the clock.
		decisionCalls.Remove(call);
		if (choice == DecisionCallChoice.Decline) {
			if (call.Kind == DecisionCallKind.ArtistAdvance && ArtistManager.Instance?.GetArtist(call.ContactId) is { } act && act.labelId == Label.labelId)
				act.morale = Mathf.Max(BandLifeService.MoraleMin, act.morale - .06f);
			message = call.Kind == DecisionCallKind.PressingPlant ? DelayPressing(call, told: true) : DeclineIndustryCall(call);
		} else if (!AcceptDecisionCall(call, choice, out message)) {
			if (DecisionCallIsOpen(call)) decisionCalls.Add(call);
			else ExpireIndustryCall(call);
			return false;
		}

		if ((call.Reserved || call.Auditioned != auditioned) && DecisionCallIsOpen(call)) decisionCalls.Add(call);
		if (callback) DeskSpendMinutes(callbackMinutes);
		Note(message);
		Changed?.Invoke();
		return true;
	}

	private bool AcceptDecisionCall(DecisionCallSaveData call, DecisionCallChoice choice, out string message) {
		switch (call.Kind) {
			case DecisionCallKind.TradeAd:
				return BuyTradeAd(call.RecordId, choice == DecisionCallChoice.FullPage ? TradeAdTier.FullPage : TradeAdTier.QuarterPage, out message);
			case DecisionCallKind.Flip:
				return ReverseTheSidesManually(call.RecordId, out message);
			case DecisionCallKind.PressingPlant:
				var run = PressOrderForCall(call);
				if (run == null) { message = "That run is already out of the plant."; return false; }
				if (!PayDecisionCallCost(call.Cost, out message)) return false;
				message = $"The plant put a crew on overtime. ‘{TitleForRecord(call.RecordId)}’ " +
					(HearPlantDate(run) ? $"comes {run.Arrives.ToHeadlineString()}." : "keeps its original delivery date.");
				return true;
			case DecisionCallKind.ArtistAdvance:
				var artist = ArtistManager.Instance?.GetArtist(call.ContactId);
				if (artist == null || artist.labelId != Label.labelId || artist.lifecycleStatus != ArtistLifecycleStatus.Active) {
					message = "That act is no longer on the roster."; return false;
				}
				if (!PayDecisionCallCost(call.Cost, out message)) return false;
				artist.unrecoupedAdvance += call.Cost;
				artist.morale = Mathf.Min(BandLifeService.MoraleMax, artist.morale + .05f);
				message = $"Sent {artist.stageName} ${call.Cost:N0} against royalties.";
				return true;
			default: return AcceptIndustryCall(call, choice, out message);
		}
	}

	private bool PayDecisionCallCost(float cost, out string message) {
		message = null;
		if (Label.cashReserves < cost) { message = $"You're ${cost - Label.cashReserves:N0} short."; return false; }
		Label.cashReserves -= cost;
		Label.monthlyExpenses += cost;
		return true;
	}

	private PressOrder PressOrderForCall(DecisionCallSaveData call) => pressOrders.FirstOrDefault(p =>
		p.RecordId == call.RecordId && LocalSceneRoomService.Day(p.Ordered) == call.PressOrderedDay &&
		LocalSceneRoomService.Day(p.Arrives) == call.PressArrivalDay);

	private string DelayPressing(DecisionCallSaveData call, bool told) {
		var order = PressOrderForCall(call);
		if (order == null) return "That run is already out of the plant.";
		SlipRun(order, call.DelayDays, told, call.Kind == DecisionCallKind.LabelProof);
		return $"The pressing plant moved ‘{TitleForRecord(order.RecordId)}’ to {order.Arrives.ToHeadlineString()}.";
	}

	private void ExpireDecisionCalls() {
		foreach (var call in decisionCalls.Where(c => c.Day < SceneDay || c.Day == SceneDay && NowMinute >= c.DeadlineMinute).ToList()) {
			if (call.Kind == DecisionCallKind.LabelProof) ExpireOfficeProof(call);
			else if (call.Kind == DecisionCallKind.PressingPlant) {
				// Heard the foreman out and never rang back: he said what would happen. Missed him altogether: nobody knows.
				string moved = DelayPressing(call, told: call.Answered);
				if (call.Answered) Note(moved);
			}
			else ExpireIndustryCall(call);
			decisionCalls.Remove(call);
			pendingRings.RemoveAll(r => r.DecisionCallId == call.Id);
		}
	}

	internal void QueuePressingCallForChecks(PressOrder order) => QueueDecisionCall(new() {
		Kind = DecisionCallKind.PressingPlant, Id = $"plant-check|{order.RecordId}", RecordId = order.RecordId,
		Day = SceneDay, PressOrderedDay = LocalSceneRoomService.Day(order.Ordered),
		PressArrivalDay = LocalSceneRoomService.Day(order.Arrives), DelayDays = 7, Cost = 25f
	}, 10 * 60, 11 * 60, 17 * 60);
}
