using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>An open 14-day pop-culture topical window where the player can cut a rush acetate.</summary>
public sealed class TopicalWindow {
	public string EventId { get; set; }
	public string Title { get; set; }
	public int OpenedDay { get; set; }
	public int ExpiresDay { get; set; }
	public bool Used { get; set; }
	public bool RivalBeatYou { get; set; }
	public float Payout { get; set; }

	public TopicalWindow Copy() => (TopicalWindow)MemberwiseClone();
}

// ============================================================================================
// E3: PERSONAL-EVENT DECK (20 true-fact-gated cards) & TOPICAL RUSH ACETATE PASS
// (SimTools/WorldEventsDirective.md §6).
//
// Each card needs:
//   - a true cause in live player state (no random misfortune),
//   - a real person (shopkeeper, mother, act, student reporter, foreman, jock, barber, etc.),
//   - something to do (2-3 plain choices),
//   - a memory persisted on WorldEventsSaveData.DeckMemories.
//
// Pacing rules:
//   - At most one stop per week from the deck (7-day cooldown).
//   - None in the first week (SceneDay < 7).
//   - None within 3 days of a SetPiece or a December lien sitting.
//   - No card twice in a run (HasSeenWorldEvent).
//   - Weighted toward quiet/selling mornings after the first release.
//   - Strictly keyed draws (MixedUnit), never the shared RNG.
//
// Topical records:
//   - Pop-culture headlines open a 14-day TopicalWindow (never stop a skip).
//   - CutTopicalRushAcetate cuts dubs immediately ($40) to beat normal pressing lead time,
//     pays fast topical cash, and directly feeds EvaluateAndApplyOutcry.
// ============================================================================================
public partial class PlayerDesk {
	private static readonly string[] DeckSliceIds = {
		WorldEvents.DeckBSideMistakeId,
		WorldEvents.DeckMotherPhonesId,
		WorldEvents.DeckSameDressId,
		WorldEvents.DeckHighSchoolPaperId,
		WorldEvents.DeckMislabelled300Id,
		WorldEvents.DeckImposterBandId,
		WorldEvents.DeckDjDaughterWeddingId,
		WorldEvents.DeckExActNewSingleId,
		WorldEvents.DeckNyeLostItemId,
		WorldEvents.DeckCoffeeOnLedgerId,
		WorldEvents.DeckPayphoneDimesId,
		WorldEvents.DeckDemoShoeboxId,
		WorldEvents.DeckSleeveTypoId,
		WorldEvents.DeckBarberRadioId,
		WorldEvents.DeckJukeboxRepairId,
		WorldEvents.DeckLandlordNoiseId,
		WorldEvents.DeckWrongRoyaltyStubId,
		WorldEvents.DeckFanLetterBusId,
		WorldEvents.DeckBorrowedVanId,
		WorldEvents.DeckLateNightEngineerId
	};

	public static int DeckCardCount => DeckSliceIds.Length;
	public TopicalWindow ActiveTopicalWindow =>
		worldEvents.TopicalWindow is { Used: false } w && SceneDay <= w.ExpiresDay ? w : null;

	// ── Topical Record / Rush Acetate Pass ───────────────────────────────────────────────────────────

	private void OpenTopicalWindow(WorldEventDef def, GameDate date) {
		bool rivalBeat = MixedUnit($"{BandLife.WorldSeed}|topical-rival|{def.Id}|{Label.labelId}") < 0.25f;
		worldEvents.TopicalWindow = new TopicalWindow {
			EventId = def.Id,
			Title = def.Title,
			OpenedDay = SceneDay,
			ExpiresDay = SceneDay + WorldEvents.TopicalWindowDays,
			Used = false,
			RivalBeatYou = rivalBeat
		};
		Note($"A writer phones about \"{def.Title}\" — about two weeks to rush an acetate before it goes cold."
			+ (rivalBeat ? " Word is another label already booked a room tonight." : ""));
	}

	/// <summary>Expedited rush acetate cut during an open 14-day topical window.
	/// Beats normal pressing lead time ($40), pays fast topical cash, and directly feeds Outcry.</summary>
	public bool CutTopicalRushAcetate(out string message) {
		message = null;
		if (Label == null || IsGameOver) { message = "No active label."; return false; }
		var window = ActiveTopicalWindow;
		if (window == null) { message = "There's no topical headline open right now."; return false; }
		if (Label.cashReserves < WorldEvents.TopicalRushAcetateCost) {
			message = $"Cutting a rush acetate takes ${WorldEvents.TopicalRushAcetateCost:F0}.";
			return false;
		}

		OfficeExpense(WorldEvents.TopicalRushAcetateCost);
		int ageDays = Math.Max(0, SceneDay - window.OpenedDay);
		bool early = ageDays <= 7;
		float roll = MixedUnit($"{BandLife.WorldSeed}|topical-pay|{window.EventId}|{Label.labelId}");
		float payout = (early, window.RivalBeatYou) switch {
			(true, false) => 95f + MathF.Round(roll * 40f),
			(true, true) => 45f + MathF.Round(roll * 20f),
			(false, false) => 55f + MathF.Round(roll * 25f),
			(false, true) => 25f + MathF.Round(roll * 15f)
		};

		Label.cashReserves += payout;
		window.Used = true;
		window.Payout = payout;

		OutcryCause causes = OutcryCause.RushedDays;
		if (ageDays <= 3) causes |= OutcryCause.PoorRecording;
		if (window.EventId == WorldEvents.TopicalMarilynId) causes |= OutcryCause.BraggedProfit;

		var report = EvaluateAndApplyOutcry(window.EventId, $"Topical rush acetate: {window.Title}", causes, CurrentWorldEventDate);
		worldEvents.DeckMemories.Add($"Rushed an acetate off \"{window.Title}\" (${payout:F0} gross).");
		message = $"Rush acetate for \"{window.Title}\" shipped to local radio (+${payout:F0} after ${WorldEvents.TopicalRushAcetateCost:F0} cut)."
			+ (window.RivalBeatYou ? " A rival hit the counters first." : "")
			+ $" The Ear hated it. {report.Summary}";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	// ── Pacing & Gating ──────────────────────────────────────────────────────────────────────────────

	/// <summary>True when a quiet morning is eligible to draw one personal-event deck card.</summary>
	public bool CanDrawDeckCard(GameDate date) {
		if (Label == null || IsGameOver) return false;
		if (SceneDay < WorldEvents.DeckFirstWeekGuardDays) return false;
		if (SceneDay - worldEvents.LastDeckCardDay < WorldEvents.DeckCooldownDays) return false;
		if (skipStopEntries.Count > 0) return false; // Never crowd an operational, visit, or set-piece morning.
		if (!ReleasedRecords.Any() && (Label.roster?.Count ?? 0) < 2) return false;
		if (NearSetPieceOrSitting(date)) return false;
		return true;
	}

	private bool NearSetPieceOrSitting(GameDate date) {
		foreach (var ev in WorldEvents.All) {
			if (ev.Size != WorldEventSize.SetPiece || !ev.Date.HasValue) continue;
			if (Math.Abs(DaysBetween(date, ev.Date.Value)) <= WorldEvents.DeckSetPieceGuardDays) return true;
		}
		if (lien != null && lien.Ending == null) {
			GameDate sittingDate = lien.PendingDeadline ?? lien.Deadline;
			GameDate windowOpens = sittingDate.AddDays(-LienWindowDays);
			if (Math.Abs(DaysBetween(date, windowOpens)) <= WorldEvents.DeckSetPieceGuardDays ||
				(date >= windowOpens && date <= sittingDate))
				return true;
		}
		return false;
	}

	private bool TryDrawDeckCardAtDawn(GameDate date, bool forceForChecks = false) {
		if (!forceForChecks) {
			if (!CanDrawDeckCard(date)) return false;
			// Selling weeks after the first release get a gentle ~28% daily draw chance once off cooldown.
			float roll = MixedUnit($"{BandLife.WorldSeed}|deck-roll|{Label.labelId}|{SceneDay}");
			float threshold = ReleasedRecords.Any() ? 0.28f : 0.14f;
			if (roll >= threshold) return false;
		}

		var candidates = DeckSliceIds.Where(id => !HasSeenWorldEvent(id) && DeckCardEligible(id)).ToList();
		if (candidates.Count == 0) return false;

		int pickIdx = (int)(MixedUnit($"{BandLife.WorldSeed}|deck-pick|{Label.labelId}|{SceneDay}") * candidates.Count) % candidates.Count;
		string chosenId = candidates[pickIdx];
		DeliverDeckCard(chosenId, date);
		worldEvents.LastDeckCardDay = SceneDay;
		worldEvents.DeckCardsShown++;
		return true;
	}

	private bool DeckCardEligible(string id) => id switch {
		WorldEvents.DeckBSideMistakeId => ReleasedRecords.Any(r => r?.baseRecord?.format == ReleaseFormat.Single),
		WorldEvents.DeckMotherPhonesId => ReleasedRecords.Any(r => !string.IsNullOrEmpty(r?.baseRecord?.artistName)),
		WorldEvents.DeckSameDressId => (Label?.roster?.Count ?? 0) >= 2,
		WorldEvents.DeckHighSchoolPaperId => ReleasedRecords.Any(),
		WorldEvents.DeckMislabelled300Id => ReleasedRecords.Any() || inventory.Any(kv => kv.Value.TotalPressed > 0),
		WorldEvents.DeckImposterBandId => (Label?.roster?.Count ?? 0) >= 1,
		WorldEvents.DeckDjDaughterWeddingId => (Label?.roster?.Count ?? 0) >= 1 && HasAnyReporterStation(),
		WorldEvents.DeckExActNewSingleId => rosterDepartures.Count > 0,
		WorldEvents.DeckNyeLostItemId => lien != null,
		WorldEvents.DeckCoffeeOnLedgerId => Label != null,
		WorldEvents.DeckPayphoneDimesId => HasAnyReporterStation(),
		WorldEvents.DeckDemoShoeboxId => ReleasedRecords.Any(),
		WorldEvents.DeckSleeveTypoId => ReleasedRecords.Any() || inventory.Any(kv => kv.Value.TotalPressed > 0),
		WorldEvents.DeckBarberRadioId => ReleasedRecords.Any(),
		WorldEvents.DeckJukeboxRepairId => ReleasedRecords.Any(r => r?.baseRecord?.format == ReleaseFormat.Single),
		WorldEvents.DeckLandlordNoiseId => masters.Count > 0 || ReleasedRecords.Any(),
		WorldEvents.DeckWrongRoyaltyStubId => Label != null,
		WorldEvents.DeckFanLetterBusId => ReleasedRecords.Any(),
		WorldEvents.DeckBorrowedVanId => (Label?.roster?.Count ?? 0) >= 1,
		WorldEvents.DeckLateNightEngineerId => masters.Count > 0 || ReleasedRecords.Any(),
		_ => false
	};

	private bool HasAnyReporterStation() => ChartManager.Instance?.AllReporterStations?.Any() == true;

	// ── Card Delivery ────────────────────────────────────────────────────────────────────────────────

	private void DeliverDeckCard(string id, GameDate date) {
		WorldEventDef def;
		List<WorldEventChoice> choices;
		string body;
		var tokens = new Dictionary<string, string>(StringComparer.Ordinal);
		string firstAct = Label?.roster?.FirstOrDefault()?.stageName ?? "your act";
		string firstTitle = ReleasedRecords.FirstOrDefault()?.baseRecord?.title
			?? (inventory.Any(kv => kv.Value.TotalPressed > 0) ? TitleForRecord(inventory.First(kv => kv.Value.TotalPressed > 0).Key) : "your last side");
		var firstStation = ChartManager.Instance?.AllReporterStations?.FirstOrDefault();
		string stationCall = firstStation?.callsign ?? "the local station";
		string djName = firstStation != null ? ChartManager.Instance?.GetDeejay(firstStation.leadDjId)?.djName ?? "the jock" : "the jock";

		switch (id) {
			case WorldEvents.DeckBSideMistakeId: {
				var rec = ReleasedRecords.First(r => r?.baseRecord?.format == ReleaseFormat.Single).baseRecord;
				var stop = EnsureStops().Values.FirstOrDefault(s => s.Kind == StopKind.Shop);
				string shop = stop?.DisplayName ?? "A corner shopkeeper";
				def = CardDef(id, $"He's been spinning the flip of \"{rec.title}\"", shop);
				body = $"{shop} called to say he's had \"{rec.title}\" on the wrong side all week — and three kids came back asking for it again.";
				choices = new() { new("push_flip", "Tell him to keep playing the flip"), new("leave_alone", "Leave it be"), new("send_stock", "Promise a fresh carton") };
				break;
			}
			case WorldEvents.DeckMotherPhonesId: {
				var rec = ReleasedRecords.First(r => !string.IsNullOrEmpty(r?.baseRecord?.artistName)).baseRecord;
				def = CardDef(id, $"{rec.artistName}'s mother is on the line", "An act's mother");
				body = $"The mother of one of {rec.artistName} telephoned from home. She wants to know why the record's on the radio and the check hasn't reached the kitchen table.";
				choices = new() { new("send_statement", $"Send a note & ${WorldEvents.DeckMotherGoodwillCost:F0} goodwill"), new("promise_visit", "Promise to sit down with the act"), new("put_her_off", "Tell her statements run quarterly") };
				break;
			}
			case WorldEvents.DeckSameDressId: {
				var a = Label.roster[0];
				var b = Label.roster[1];
				bool allMale = ActAllMale(a) && ActAllMale(b);
				bool allFemale = ActAllFemale(a) && ActAllFemale(b);
				string garment = allMale ? "suit" : allFemale ? "dress" : "outfit";
				string spare = allMale ? "a spare suit" : allFemale ? "a spare dress" : "a spare outfit";
				def = CardDef(id, $"Same {garment} before doors", "The promoter");
				body = $"Both {a.stageName} and {b.stageName} walked into the venue in the exact same {garment}. Nobody's going on until somebody blinks.";
				choices = new() { new("buy_outfit", $"Buy {spare} (${WorldEvents.DeckSecondDressCost:F0})"), new("back_headliner", $"Tell {b.stageName} to change"), new("split_nights", "Book them on separate nights") };
				break;
			}
			case WorldEvents.DeckHighSchoolPaperId:
				def = CardDef(id, "The high-school paper calls", "Student reporter");
				body = $"A sixteen-year-old reporter from the school paper rang about \"{firstTitle}\". Her questions are sharper than the trades'.";
				choices = new() { new("grant_interview", "Give her ten honest minutes"), new("send_promo", "Mail her a promo copy"), new("duck_call", "Tell her you're in a meeting") };
				break;
			case WorldEvents.DeckMislabelled300Id:
				def = CardDef(id, "300 mislabelled copies", "The pressing plant");
				body = $"The foreman says 300 copies of \"{firstTitle}\" went out with the wrong center label. A record shop already rang to ask if it's a limited pressing.";
				choices = new() { new("collector_oddity", "Let them ride as a curiosity"), new("pull_relabel", $"Pull & relabel (${WorldEvents.DeckRelabelCost:F0})"), new("call_plant", "Lean on the foreman for credit") };
				break;
			case WorldEvents.DeckImposterBandId:
				def = CardDef(id, $"Another \"{firstAct}\" downstate", "A club manager");
				body = $"A club manager two states over rang to complain about \"{firstAct}\" showing up late. Problem is, the real {firstAct} are sitting right across the hall.";
				choices = new() { new("send_wire", "Wire the club and warn the trades"), new("call_lawyer", "Have counsel draft a letter ($20)"), new("let_it_burn", "Shrug it off as free talk") };
				break;
			case WorldEvents.DeckDjDaughterWeddingId:
				def = CardDef(id, $"{djName}'s daughter's wedding", stationCall);
				body = $"{djName} from {stationCall} needs a band by Saturday night — the combo he booked fell through. He mentions it twice while holding your single.";
				choices = new() { new("send_band", $"Send {firstAct} for free"), new("politely_decline", "Say the van's booked") };
				break;
			case WorldEvents.DeckExActNewSingleId: {
				string exName = rosterDepartures.FirstOrDefault()?.ArtistName ?? "Your ex-act";
				def = CardDef(id, $"{exName} sent a copy", "The morning mail");
				body = $"A white-label promo of {exName}'s new single landed on the blotter with no note. You put the needle down. It's good.";
				choices = new() { new("send_congrats", "Drop a polite postcard"), new("shelf_it", "Put it in the back rack") };
				break;
			}
			case WorldEvents.DeckNyeLostItemId:
				def = CardDef(id, "Found in the coatroom", "A stranger");
				body = "A stranger drops a scratched cigarette lighter and a folded cocktail napkin on your desk — says you left both behind on New Year's Eve.";
				choices = new() { new("keep_napkin", "Read the napkin and pocket the lighter"), new("toss_it", "Thank him and throw it away") };
				break;
			case WorldEvents.DeckCoffeeOnLedgerId:
				def = CardDef(id, "Coffee on the ledger", "The front desk");
				body = "Somebody bumped the mug and put black coffee straight through Tuesday's column. You can still make out most of the cents.";
				choices = new() { new("recopy_page", "Recopy the page clean"), new("leave_stain", "Leave the ring where it dried") };
				break;
			case WorldEvents.DeckPayphoneDimesId:
				def = CardDef(id, "Collect call from a payphone", stationCall);
				body = $"{djName} calls collect from a turnpike booth — claims a rival's single is stalling out in two towns and drops off the line before the operator asks for more dimes.";
				choices = new() { new("accept_call", "Accept the charges ($2)"), new("decline_call", "Refuse the collect call") };
				break;
			case WorldEvents.DeckDemoShoeboxId:
				def = CardDef(id, "A shoebox with no return address", "The postman");
				body = "The postman leaves a tied shoebox holding four cracked acetates and a pencilled lyric sheet. No stamp, no return address, just your street.";
				choices = new() { new("listen_through", "Play all four before lunch"), new("stack_shelf", "Add it to the pile by the radiator") };
				break;
			case WorldEvents.DeckSleeveTypoId:
				def = CardDef(id, "Wrong spelling on 200 sleeves", "The printer");
				body = $"The printer admits 200 inner sleeves for \"{firstTitle}\" dropped a letter from your label name. He offers a tiny discount if you take them anyway.";
				choices = new() { new("take_discount", "Take the sleeves and the $10 discount"), new("demand_reprint", "Make him reprint the lot") };
				break;
			case WorldEvents.DeckBarberRadioId:
				def = CardDef(id, "Notes from the barber chair", "The barber");
				body = $"The barber down the block spins \"{firstTitle}\" all Saturday and stops you on the sidewalk to explain why the intro takes four seconds too long.";
				choices = new() { new("buy_him_coffee", "Hear him out over coffee"), new("nod_and_walk", "Smile and keep walking") };
				break;
			case WorldEvents.DeckJukeboxRepairId:
				def = CardDef(id, "Slot C7 at three diners", "A jukebox mechanic");
				body = $"A mechanic says he'll slip \"{firstTitle}\" into slot C7 at three busy diners if you cover his lunch tab this week ($8).";
				choices = new() { new("cover_tab", "Cover the $8 tab"), new("pass_mechanic", "Tell him you'll go through the operator") };
				break;
			case WorldEvents.DeckLandlordNoiseId:
				def = CardDef(id, "The tenant downstairs", "The landlord");
				body = "The tailor downstairs says your playback speaker shakes pins straight off his counter every afternoon at four.";
				choices = new() { new("turn_it_down", "Promise to lower it after three"), new("buy_felt", "Slip a square of felt under the speaker ($5)") };
				break;
			case WorldEvents.DeckWrongRoyaltyStubId:
				def = CardDef(id, "Wrong envelope in the box", "The postman");
				body = "A wholesale statement meant for a rival label upstairs landed in your mail slot, unsealed. Nobody's looking.";
				choices = new() { new("return_unread", "Hand it back unopened"), new("peek_then_return", "Read the top line, then hand it back") };
				break;
			case WorldEvents.DeckFanLetterBusId:
				def = CardDef(id, "Fan mail in a Greyhound bag", "The bus depot");
				body = $"Twelve pencilled letters about \"{firstTitle}\" arrived together in a canvas depot sack from two states over.";
				choices = new() { new("answer_all", "Send signed postcards ($5 postage)"), new("show_band", "Pin them on the studio wall") };
				break;
			case WorldEvents.DeckBorrowedVanId:
				def = CardDef(id, "Flat tire outside town", firstAct);
				body = $"{firstAct}'s borrowed station wagon blew a tire twenty miles out. The garage wants $12 cash before they drop the jack.";
				choices = new() { new("wire_repair", "Wire the $12 repair money"), new("tell_them_hitch", "Tell them to call their cousin") };
				break;
			case WorldEvents.DeckLateNightEngineerId:
				def = CardDef(id, "A cleaner mono dub on the door", "Studio engineer");
				body = "The night engineer hung a plain brown envelope on your doorknob with a note: \"Cut the mud out of the bottom end. On the house.\"";
				choices = new() { new("thank_engineer", "Slip him a $5 tip next session"), new("keep_original", "Stick with the approved master") };
				break;
			default:
				return;
		}

		DeliverWorldEvent(def, tokens, choices, body);
	}

	private static WorldEventDef CardDef(string id, string title, string sender) =>
		new(id, title, WorldEventKind.Triggered, WorldEventSize.Visit, WorldEventChannel.Phone,
			sender, "E3", "", RequiresPlayerChoice: true, Implemented: true);

	private bool ApplyDeckCardChoice(string eventId, string choiceId, out string message) {
		switch (eventId) {
			case WorldEvents.DeckBSideMistakeId:
				if (choiceId == "push_flip") {
					BumpHomeStationRapport(0.02f, 1);
					worldEvents.DeckMemories.Add("Let a shopkeeper turn a mistaken B-side spin into word of mouth.");
					message = "You told him to keep spinning the flip. Kids remember the side they didn't expect.";
				} else if (choiceId == "send_stock") {
					BumpHomeStationRapport(0.01f, 1);
					worldEvents.DeckMemories.Add("Sent a shopkeeper fresh stock after he broke the B-side.");
					message = "You promised him another carton by Friday. He wrote it on the counter pad.";
				} else {
					worldEvents.DeckMemories.Add("Left the mistaken B-side spin alone.");
					message = "You let it sit where it was. Nobody lost sleep over it.";
				}
				return true;

			case WorldEvents.DeckMotherPhonesId:
				if (choiceId == "send_statement") return SpendDeckCash(WorldEvents.DeckMotherGoodwillCost, 0.01f,
					"Sent $10 goodwill when an act's mother rang.", "You mailed a polite note and $10. She'll remember you answered.", out message);
				if (choiceId == "promise_visit") {
					worldEvents.DeckMemories.Add("Promised an act's mother a straight talk with the band.");
					message = "You promised to walk through the numbers with the act this week.";
				} else {
					Label.reputation = Math.Max(0.05f, Label.reputation - 0.01f);
					worldEvents.DeckMemories.Add("Brushed off an act's mother with quarterly-statement talk.");
					message = "She thanked you coldly and hung up first. Mothers have long memories.";
				}
				return true;

			case WorldEvents.DeckSameDressId: {
				bool bothMale = Label?.roster?.Count >= 2 && ActAllMale(Label.roster[0]) && ActAllMale(Label.roster[1]);
				bool bothFemale = Label?.roster?.Count >= 2 && ActAllFemale(Label.roster[0]) && ActAllFemale(Label.roster[1]);
				string garment = bothMale ? "suit" : bothFemale ? "dress" : "outfit";
				if (choiceId == "buy_outfit") return SpendDeckCash(WorldEvents.DeckSecondDressCost, 0.01f,
					$"Paid $15 for a spare {garment} before showtime.", "The promoter sent a runner down the block ($15). Both acts went on smiling.", out message);
				if (choiceId == "back_headliner") {
					worldEvents.DeckMemories.Add($"Made the opener change when two acts turned up in the same {garment}.");
					message = $"The headliner kept the {garment}. The opener didn't forget the tone you used.";
				} else {
					worldEvents.DeckMemories.Add("Split two acts onto separate nights after a wardrobe clash.");
					message = "You promised separate dates next month. Everyone calmed down.";
				}
				return true;
			}

			case WorldEvents.DeckHighSchoolPaperId:
				if (choiceId == "grant_interview") {
					Label.reputation = Math.Min(1f, Label.reputation + 0.015f);
					worldEvents.DeckMemories.Add("Gave an honest interview to a high-school paper.");
					message = "She took notes faster than Billboard does. The school runs the piece on Friday.";
				} else if (choiceId == "send_promo") {
					worldEvents.DeckMemories.Add("Mailed a promo copy to a student reporter.");
					message = "You dropped a promo sleeve in the outgoing tray with her name pencilled in the corner.";
				} else {
					worldEvents.DeckMemories.Add("Ducked a high-school reporter's call.");
					message = "You told the desk you were in a meeting. She thanked you and moved on.";
				}
				return true;

			case WorldEvents.DeckMislabelled300Id:
				if (choiceId == "collector_oddity") {
					Label.reputation = Math.Min(1f, Label.reputation + 0.01f);
					worldEvents.DeckMemories.Add("Left 300 mislabelled copies circulating as an oddity.");
					message = "You left the misprints in the bins. Collectors already started asking for them.";
				} else if (choiceId == "pull_relabel") return SpendDeckCash(WorldEvents.DeckRelabelCost, 0f,
					"Paid $20 to pull and relabel 300 misprinted copies.", "Paid $20 to resticker the batch. Clean stock, thinner margin.", out message);
				else {
					Label.cashReserves += 10f;
					worldEvents.DeckMemories.Add("Took a $10 plant credit for 300 mislabelled copies.");
					message = "The foreman grumbled and knocked $10 off your next ticket.";
				}
				return true;

			case WorldEvents.DeckImposterBandId:
				if (choiceId == "call_lawyer") return SpendDeckCash(20f, 0.01f,
					"Sent a lawyer's letter after an imposter band used your act's name.", "Counsel mailed a sharp letter ($20). The fake band vanished by Tuesday.", out message);
				worldEvents.DeckMemories.Add(choiceId == "send_wire" ? "Wired a warning about an imposter band." : "Shrugged off an imposter band booking.");
				message = choiceId == "send_wire" ? "You wired the club and tipped the trades." : "You figured confusion beats silence.";
				return true;

			case WorldEvents.DeckDjDaughterWeddingId:
				if (choiceId == "send_band") {
					BumpHomeStationRapport(0.05f, 1);
					worldEvents.DeckMemories.Add("Sent a band free to play a jock's daughter's wedding.");
					message = "The band ate cold roast beef and played two hours of standards. The jock owes you one.";
				} else {
					BumpHomeStationRapport(-0.02f, 1);
					worldEvents.DeckMemories.Add("Declined to send a band to a jock's daughter's wedding.");
					message = "He said he understood, in a voice that meant he didn't.";
				}
				return true;

			case WorldEvents.DeckExActNewSingleId:
				worldEvents.DeckMemories.Add(choiceId == "send_congrats" ? "Sent a polite postcard praising an ex-act's new single." : "Shelved an ex-act's promo single.");
				if (choiceId == "send_congrats") Label.reputation = Math.Min(1f, Label.reputation + 0.005f);
				message = choiceId == "send_congrats" ? "You dropped a postcard in the tray and meant half of it." : "You slid it between two dusty acetates.";
				return true;

			case WorldEvents.DeckNyeLostItemId:
				worldEvents.DeckMemories.Add(choiceId == "keep_napkin" ? "Kept the New Year's Eve napkin returned by a stranger." : "Threw away the New Year's Eve napkin.");
				message = choiceId == "keep_napkin" ? "You read a phone number in your own handwriting you don't recognize, and put the lighter in the drawer." : "Some nights are better left unexamined.";
				return true;

			case WorldEvents.DeckCoffeeOnLedgerId:
				worldEvents.DeckMemories.Add(choiceId == "recopy_page" ? "Recopied a coffee-stained ledger page clean." : "Left a coffee ring on the ledger page.");
				message = choiceId == "recopy_page" ? "Ten quiet minutes with a fresh nib and a straight ruler." : "At least you can tell which week it was.";
				return true;

			case WorldEvents.DeckPayphoneDimesId:
				if (choiceId == "accept_call") return SpendDeckCash(2f, 0.005f,
					"Paid $2 for a jock's collect tip from a highway payphone.", "Two dollars for a real tip on a rival fading in two towns.", out message);
				worldEvents.DeckMemories.Add("Declined a jock's collect call.");
				message = "The operator clicked off. You kept your two dollars.";
				return true;

			case WorldEvents.DeckDemoShoeboxId:
				worldEvents.DeckMemories.Add(choiceId == "listen_through" ? "Listened through an unmarked shoebox of demos." : "Left an unmarked shoebox of demos by the radiator.");
				message = choiceId == "listen_through" ? "Three duds and one chorus you couldn't shake until supper." : "It waits in the stack with everything else.";
				return true;

			case WorldEvents.DeckSleeveTypoId:
				if (choiceId == "take_discount") {
					Label.cashReserves += 10f;
					worldEvents.DeckMemories.Add("Took 200 misspelled sleeves for a $10 printer discount.");
					message = "You pocketed the $10 discount. Hardly anyone reads the inner sleeve anyway.";
				} else {
					worldEvents.DeckMemories.Add("Made the printer reprint 200 misspelled sleeves.");
					message = "He sighed and promised clean stock on Friday.";
				}
				return true;

			case WorldEvents.DeckBarberRadioId:
				if (choiceId == "buy_him_coffee") Label.reputation = Math.Min(1f, Label.reputation + 0.005f);
				worldEvents.DeckMemories.Add(choiceId == "buy_him_coffee" ? "Heard the neighborhood barber's notes on a single." : "Walked past the barber's radio notes.");
				message = choiceId == "buy_him_coffee" ? "He might actually be right about the intro." : "You tipped your hat and kept moving.";
				return true;

			case WorldEvents.DeckJukeboxRepairId:
				if (choiceId == "cover_tab") {
					if (Label.cashReserves < 8f) { message = "The mechanic's lunch tab runs $8."; return false; }
					OfficeExpense(8f);
					BumpHomeStationRapport(0.015f, 1);
					worldEvents.DeckMemories.Add("Covered a jukebox mechanic's lunch tab ($8) for slot C7.");
					message = "Three diners now spin your side right beside the coffee cups.";
				} else {
					worldEvents.DeckMemories.Add("Declined the jukebox mechanic's lunch-tab deal.");
					message = "He shrugged and walked back to the truck.";
				}
				return true;

			case WorldEvents.DeckLandlordNoiseId:
				if (choiceId == "buy_felt") return SpendDeckCash(5f, 0.005f,
					"Bought felt ($5) to quiet the office speaker for the tailor downstairs.", "Five dollars of felt and the tailor stopped banging on the ceiling.", out message);
				worldEvents.DeckMemories.Add("Promised the tailor downstairs to turn the speaker down.");
				message = "You turned the dial down two clicks and called it diplomacy.";
				return true;

			case WorldEvents.DeckWrongRoyaltyStubId:
				if (choiceId == "return_unread") Label.reputation = Math.Min(1f, Label.reputation + 0.005f);
				worldEvents.DeckMemories.Add(choiceId == "return_unread" ? "Returned a rival's misdelivered statement unopened." : "Peeked at the top line of a rival's statement.");
				message = choiceId == "return_unread" ? "Your neighbor upstairs looked faintly surprised when you handed it over sealed." : "Now you know how much they're leaning on one distributor.";
				return true;

			case WorldEvents.DeckFanLetterBusId:
				if (choiceId == "answer_all") return SpendDeckCash(5f, 0.01f,
					"Spent $5 mailing postcard replies to fan letters.", "Twelve stamps, twelve happy kids.", out message);
				worldEvents.DeckMemories.Add("Pinned a bag of fan letters on the studio wall.");
				message = "The band read every one twice before the next take.";
				return true;

			case WorldEvents.DeckBorrowedVanId:
				if (choiceId == "wire_repair") return SpendDeckCash(12f, 0.01f,
					"Wired $12 to fix an act's blown tire outside town.", "The van rolled back onto the highway before dark.", out message);
				worldEvents.DeckMemories.Add("Refused to wire $12 for an act's flat tire.");
				message = "They made it back late and remembered who didn't send the twelve.";
				return true;

			case WorldEvents.DeckLateNightEngineerId:
				if (choiceId == "thank_engineer") return SpendDeckCash(5f, 0.01f,
					"Tipped the night engineer $5 for a cleaner mono dub.", "He pocketed the five and grinned. That cut hits cleaner.", out message);
				worldEvents.DeckMemories.Add("Kept the approved master over the engineer's late-night mono dub.");
				message = "You labelled his dub and parked it on the shelf.";
				return true;

			default:
				message = "Noted.";
				return false;
		}
	}

	private bool SpendDeckCash(float cost, float repGain, string memory, string okText, out string message) {
		if (Label.cashReserves < cost) {
			message = $"That takes ${cost:F0}.";
			return false;
		}
		OfficeExpense(cost);
		if (repGain > 0f) Label.reputation = Math.Min(1f, Label.reputation + repGain);
		worldEvents.DeckMemories.Add(memory);
		message = okText;
		return true;
	}

	private static bool ActAllMale(SimulatedArtist a) =>
		a?.members != null && a.members.Count > 0 && a.members.Where(m => m.isActive).DefaultIfEmpty(a.members[0]).All(m => m.isMale);

	private static bool ActAllFemale(SimulatedArtist a) =>
		a?.members != null && a.members.Count > 0 && a.members.Where(m => m.isActive).DefaultIfEmpty(a.members[0]).All(m => !m.isMale);

	// Check seams
	internal bool TryDrawDeckCardForChecks(GameDate date, bool force = false) => TryDrawDeckCardAtDawn(date, force);
	internal void DeliverDeckCardForChecks(string cardId, GameDate date) {
		DeliverDeckCard(cardId, date);
		worldEvents.LastDeckCardDay = SceneDay;
		worldEvents.DeckCardsShown++;
	}
	internal static IReadOnlyList<string> AllDeckCardIdsForChecks => DeckSliceIds;
}
