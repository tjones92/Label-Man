using System;
using System.Linq;
using Godot;

public partial class PlayerDesk {
	private (string From, string Said) IndustryCallDialogue(DecisionCallSaveData call, string title) {
		var act = call.ContactId == null ? null : ArtistManager.Instance?.GetArtist(call.ContactId);
		return call.Kind switch {
			DecisionCallKind.SongPlugger when call.Auditioned => ("The song plugger",
				$"You've heard ‘{CompositionCatalogService.GetSong(call.SubjectId)?.title}’. Want it for {act?.stageName ?? "your act"}?"),
			DecisionCallKind.SongPlugger => ("A song plugger", $"I've got a demo acetate for {act?.stageName ?? "your act"}. Five dollars and twenty minutes gets you a listen."),
			DecisionCallKind.StudioDeadHours => (studioVisits.LastOrDefault(v => v.RoomId == call.ContactId)?.RoomName ?? "The studio owner",
				$"My eleven-to-three cancelled. I'll hold the room tonight at half the evening rate. Four hours would be ${call.Cost:N0} for the room."),
			DecisionCallKind.CustomPressing => (call.ContactId, $"Can you get {call.Quantity:N0} copies made from our tape? We can put up ${call.Cost + 85f:N0} today. We'd need you to handle the plant and the paperwork."),
			DecisionCallKind.TeenAudition => ("A mother calling from a payphone", "My kid and the others have been singing together after school. They can get to your office this afternoon. Could you spare an hour?"),
			DecisionCallKind.RackJobber => ("A rack jobber", $"‘{title}’ is on the local chart in {ChartManager.Instance?.GetRegionById(call.ContactId)?.regionName ?? call.ContactId}. Send {call.Quantity:N0} at {RackUnitPrice:C2} each. I'll pay on sell-through and send every unsold copy back after two weeks."),
			DecisionCallKind.CodedDjPitch => ($"The program director at {ChartManager.Instance?.GetRadioStation(call.ContactId)?.callsign}",
				$"The boss isn't ready to add ‘{title}’. A hundred of your ‘promotional’ copies for a friend of mine might help him make up his mind."),
			DecisionCallKind.BootlegAlert => (GetStop(call.ContactId)?.DisplayName ?? "A dealer",
				$"We ran out of ‘{title}’ last week. Now a fellow's selling copies with your label spelled wrong. If you've got authorized stock coming, get it here fast."),
			DecisionCallKind.ParentIntervention => ($"A parent from {act?.stageName ?? "the act"}",
				$"They can't go to {SceneRoomCatalog.Get(call.SubjectId)?.Name ?? "that show"} tomorrow without a chaperone. Give me ${call.Cost:N0} for the trip or tell the booker they're staying home."),
			DecisionCallKind.TitleStrips => (GetStop(call.ContactId)?.DisplayName ?? "A jukebox operator",
				$"You sent ‘{title}’ without the right strips. Get me a corrected set before I service the route, or I'm pulling those 45s."),
			_ => ("The phone", "The line went dead.")
		};
	}

	private string IndustryCallAcceptText(DecisionCallSaveData call) => call.Kind switch {
		DecisionCallKind.SongPlugger when call.Auditioned => $"TAKE THE SONG (${PluggerLicenseCost(call):N0})",
		DecisionCallKind.SongPlugger => "HEAR THE DEMO ($5, 20m)",
		DecisionCallKind.StudioDeadHours => "HOLD THE ROOM",
		DecisionCallKind.CustomPressing => "TAKE THE JOB (+$85, 6h)",
		DecisionCallKind.TeenAudition => "HEAR THEM OUT (1h)",
		DecisionCallKind.RackJobber => $"SHIP {call.Quantity:N0} COPIES",
		DecisionCallKind.CodedDjPitch => $"SEND {call.Quantity:N0} PROMOS",
		DecisionCallKind.BootlegAlert => "RUSH A REPRESS",
		DecisionCallKind.ParentIntervention => $"PAY THE CHAPERONE (${call.Cost:N0})",
		DecisionCallKind.TitleStrips => $"PRINT & DELIVER (${call.Cost:N0}, 30m)",
		_ => "ACCEPT"
	};

	private static int DecisionActionMinutes(DecisionCallSaveData call, DecisionCallChoice choice) {
		if (choice == DecisionCallChoice.Decline) return 0;
		return call.Kind switch {
			DecisionCallKind.TradeAd => ActionCosts.Paperwork * 60,
			DecisionCallKind.SongPlugger => call.Auditioned ? 60 : 20,
			DecisionCallKind.CustomPressing => CustomPressMinutes,
			DecisionCallKind.TeenAudition => 60,
			DecisionCallKind.TitleStrips => 30,
			DecisionCallKind.BootlegAlert when choice == DecisionCallChoice.ContactDistributors => 30,
			DecisionCallKind.BootlegAlert when choice == DecisionCallChoice.TakeMasterOffer => MasterSignHours * 60,
			_ => 0
		};
	}

	private bool AcceptIndustryCall(DecisionCallSaveData call, DecisionCallChoice choice, out string message) {
		message = "That offer has closed.";
		switch (call.Kind) {
			case DecisionCallKind.SongPlugger: return HearOrTakePluggerSong(call, out message);
			case DecisionCallKind.StudioDeadHours:
				call.Reserved = true;
				call.DeadlineMinute = 24 * 60 + 1;
				message = "The room is held from 11 PM to 3 AM. Open the Studio tonight, choose that room and book an evening late-night session.";
				return true;
			case DecisionCallKind.CustomPressing:
				var order = CreatePressOrder(call.Id, call.Quantity, 0, call.Cost, TimeManager.Instance.CurrentDate);
				Label.cashReserves += 85f;
				Label.monthlyRevenue += call.Cost + 85f;
				Label.monthlyExpenses += call.Cost;
				industryJobs.Add(new() { Kind = call.Kind, RecordId = call.ContactId, Day = SceneDay, Quantity = call.Quantity,
					Until = LocalSceneRoomService.Day(order.Arrives) });
				SpendMinutes(CustomPressMinutes);
				message = $"The client paid ${call.Cost + 85f:N0} up front. You cleared $85 after the plant's bill. Delivery is due {order.Arrives.ToHeadlineString()}.";
				return true;
			case DecisionCallKind.TeenAudition: return HearTeenAudition(call, out message);
			case DecisionCallKind.RackJobber: return ShipRackCarton(call, out message);
			case DecisionCallKind.CodedDjPitch: return TakeCodedDjPitch(call, out message);
			case DecisionCallKind.BootlegAlert: return AnswerBootlegAlert(call, choice, out message);
			case DecisionCallKind.ParentIntervention:
				if (!LocalSceneRoomService.HasScheduledBooking(Label.labelId, call.SubjectId, call.ContactId, call.SubjectDay)) return false;
				if (!PayDecisionCallCost(call.Cost, out message)) return false;
				message = "You paid for a chaperone. The act can play the date.";
				return true;
			case DecisionCallKind.TitleStrips:
				if (OperatorStripLot(call) == null) return false;
				if (!PayDecisionCallCost(call.Cost, out message)) return false;
				SpendMinutes(30);
				message = GetStop(call.ContactId)?.CityId == Label.homeCityId
					? "You ran the corrected strips over to the operator. The record stays in the boxes."
					: "You sent the corrected strips by express to the operator. The record stays in the boxes.";
				return true;
			default: return false;
		}
	}

	private float PluggerLicenseCost(DecisionCallSaveData call) => ProfessionalWritingMarket.Enabled
		? ProfessionalWritingMarket.LicenseFee(CompositionCatalogService.GetSong(call.SubjectId), Label, ArtistManager.Instance?.GetArtist(call.ContactId)) : 25f;

	private bool HearOrTakePluggerSong(DecisionCallSaveData call, out string message) {
		var song = CompositionCatalogService.GetSong(call.SubjectId);
		var act = Roster.FirstOrDefault(a => a.artistId == call.ContactId && a.lifecycleStatus == ArtistLifecycleStatus.Active);
		message = "The tune or the act is off the table.";
		if (song == null || act == null) return false;
		if (call.Auditioned) {
			if (OutsideSongBlock(song) is { } shut) { message = shut; return false; }
			if (ProfessionalWritingMarket.Enabled) return LicenseProfessionalSong(act, song.songId, out message);
			if (RepertoireFor(act.artistId).Any(x => x.SongId == song.songId) || rehearsals.Any(r => r.ArtistId == act.artistId && r.SongId == song.songId)) return false;
			if (!PayDecisionCallCost(PluggerLicenseCost(call), out message)) return false;
			var date = TimeManager.Instance.CurrentDate;
			rehearsals.Add(new CoverRehearsal { ArtistId = act.artistId, SongId = song.songId, Title = song.title, Genre = song.primaryGenre,
				SourceTag = "licensed", IsCommission = true, Started = date, ReadyDate = date.AddDays(2),
				ReadHook = ProfessionalWritingMarket.DemoRead(song, Label, "hook", PlayerScoutingConfidence),
				ReadQuality = ProfessionalWritingMarket.DemoRead(song, Label, scoutingAbility: PlayerScoutingConfidence) });
			Spend(1);
			message = $"‘{song.title}’ goes to {act.stageName} for rehearsal. The writer keeps the publishing.";
			return true;
		}
		if (!PayDecisionCallCost(call.Cost, out message)) return false;
		call.Auditioned = true;
		DeskSpendMinutes(20);
		float hook = ProfessionalWritingMarket.DemoRead(song, Label, "hook", PlayerScoutingConfidence);
		string read = hook >= .72f ? "The refrain sticks on the first listen." : hook >= .48f ? "There's something in the refrain, if the act can find it." : "Competent, but the refrain doesn't stay with you.";
		message = $"You heard ‘{song.title}’. {read} The plugger will take your answer until {ClockText(call.DeadlineMinute)}.";
		return true;
	}

	private bool HearTeenAudition(DecisionCallSaveData call, out string message) {
		var act = ArtistManager.Instance?.GetArtist(call.ContactId);
		message = "They're already spoken for.";
		if (act == null || !string.IsNullOrEmpty(act.labelId) || act.lifecycleStatus != ArtistLifecycleStatus.Active) return false;
		var voices = act.members.Where(m => m.isActive && m.lifeState == MemberLifeState.Active && m.isLeadVocalist).ToList();
		if (voices.Count == 0) return false;
		int start = NowMinute;
		DeskSpendMinutes(60);
		var sample = new ScenePerformanceSnapshot { Id = call.Id, Vocals = voices.Average(m => m.axesVersion > 0 ? (m.vocalPower + m.vocalControl) / 2 : m.technicalSkill),
			Execution = act.livePerformance };
		var read = ScenePerformanceService.InterpretAt(sample, Label.labelId, EarNoise, StreetNoise, .55f,
			readKey: FatigueReadKey(call.Id), vocalNoiseScale: MartiniVocalNoise(act));
		var dossier = Dossier(act.artistId, act.stageName);
		dossier.Observations.Add(new() { Id = $"office-audition|{Label.labelId}|{call.Id}", EventId = call.Id, LabelId = Label.labelId,
			ArtistId = act.artistId, ArtistName = act.stageName, Kind = ScoutingEvidenceKind.RehearsalSample,
			SourceName = "Office audition", RoomName = "Your office", PersonIds = voices.Select(v => v.personId).ToList(),
			OccurredDay = SceneDay, AcquiredDay = SceneDay, AcquiredMinute = NowMinute, StartMinute = start, EndMinute = NowMinute,
			Coverage = .55f, Interpretation = read, Conditions = "One song under office conditions.", Credibility = "short private audition" });
		message = $"You heard {act.stageName}. {AxisDescription(read.Vocals ?? read.Execution)}. The audition is in the scouting notebook.";
		return true;
	}

	private bool TakeCodedDjPitch(DecisionCallSaveData call, out string message) {
		var chart = ChartManager.Instance;
		var station = chart?.GetRadioStation(call.ContactId);
		var stock = StockFor(call.RecordId);
		message = $"You need {call.Quantity:N0} promotional copies on hand.";
		if ((stock?.PromoRemaining ?? 0) < call.Quantity) return false;
		if (station?.rt == null || station.rt.TierOf(call.RecordId) != SpinTier.None || IsMasterOut(call.RecordId)) {
			message = "The station no longer wants that arrangement."; return false;
		}
		var actions = chart.PlacePromoterNetwork($"coded-dj|{Label.labelId}|{call.ContactId}", "Coded promo arrangement", call.RecordId, Label.labelId,
			new[] { call.ContactId }, .58f, .25f, 0f, 2);
		if (actions?.Count is null or 0) { message = "The DJ won't go through with it."; return false; }
		stock.PromoRemaining -= call.Quantity;
		message = $"{call.Quantity:N0} promos went to {station.callsign}. There will be a push for rotation, and the arrangement carries payola exposure.";
		return true;
	}

	private ConsignmentLot OperatorStripLot(DecisionCallSaveData call) => GetStop(call.ContactId) is { Kind: StopKind.Op } stop &&
		stop.OnHand.TryGetValue(call.RecordId, out var lot) ? lot : null;

	private string DeclineIndustryCall(DecisionCallSaveData call) {
		ExpireIndustryCall(call);
		return call.Kind switch {
			DecisionCallKind.ParentIntervention => "You pulled the act. The room will have to fill the date.",
			DecisionCallKind.TitleStrips => "The operator is pulling the record from the route.",
			_ => "You told them to leave it for now."
		};
	}

	private void ExpireIndustryCall(DecisionCallSaveData call) {
		if (call.Kind == DecisionCallKind.ParentIntervention)
			LocalSceneRoomService.CancelBooking(Label.labelId, call.SubjectId, call.ContactId, call.SubjectDay, "The young act could not travel without a chaperone.");
		if (call.Kind != DecisionCallKind.TitleStrips || OperatorStripLot(call) is not { } lot) return;
		var stop = GetStop(call.ContactId);
		if (StockFor(call.RecordId) is { } stock) stock.Remaining += lot.Remaining;
		lot.Remaining = 0;
		stop.Relationship = Mathf.Max(0f, stop.Relationship - .05f);
		string region = DistanceModel.GetCityById(stop.CityId)?.parentRegionId;
		if (region != null && FindReleasedRecord(call.RecordId)?.regionalData.TryGetValue(region, out var market) == true)
			market.jukeboxPlay = Mathf.Max(0f, market.jukeboxPlay - .035f);
	}
}
