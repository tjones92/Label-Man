using System;
using System.Collections.Generic;
using System.Linq;

// ============================================================================================
// E3: PERSONAL-EVENT DECK (5-card validation slice, SimTools/WorldEventsDirective.md §6).
//
// Each card needs:
//   - a true cause in live player state (no random misfortune),
//   - a real person (shopkeeper, mother, act, student reporter, plant foreman),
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
// ============================================================================================
public partial class PlayerDesk {
	private static readonly string[] DeckSliceIds = {
		WorldEvents.DeckBSideMistakeId,
		WorldEvents.DeckMotherPhonesId,
		WorldEvents.DeckSameDressId,
		WorldEvents.DeckHighSchoolPaperId,
		WorldEvents.DeckMislabelled300Id
	};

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
		_ => false
	};

	private void DeliverDeckCard(string id, GameDate date) {
		WorldEventDef def;
		List<WorldEventChoice> choices;
		string body;
		var tokens = new Dictionary<string, string>(StringComparer.Ordinal);

		switch (id) {
			case WorldEvents.DeckBSideMistakeId: {
				var rec = ReleasedRecords.First(r => r?.baseRecord?.format == ReleaseFormat.Single).baseRecord;
				var stop = EnsureStops().Values.FirstOrDefault(s => s.Kind == StopKind.Shop);
				string shop = stop?.DisplayName ?? "A corner shopkeeper";
				tokens["title"] = rec.title;
				tokens["shop"] = shop;
				def = new WorldEventDef(id, $"He's been spinning the flip of \"{rec.title}\"",
					WorldEventKind.Triggered, WorldEventSize.Visit, WorldEventChannel.Phone,
					shop, "E3", "", RequiresPlayerChoice: true, Implemented: true);
				body = $"{shop} called to say he's had \"{rec.title}\" on the wrong side all week — and three kids came back asking for it again.";
				choices = new() {
					new("push_flip", "Tell him to keep playing the flip"),
					new("leave_alone", "Leave it be"),
					new("send_stock", "Promise a fresh carton")
				};
				break;
			}
			case WorldEvents.DeckMotherPhonesId: {
				var rec = ReleasedRecords.First(r => !string.IsNullOrEmpty(r?.baseRecord?.artistName)).baseRecord;
				tokens["act"] = rec.artistName;
				def = new WorldEventDef(id, $"{rec.artistName}'s mother is on the line",
					WorldEventKind.Triggered, WorldEventSize.Visit, WorldEventChannel.Phone,
					"An act's mother", "E3", "", RequiresPlayerChoice: true, Implemented: true);
				body = $"The mother of one of {rec.artistName} telephoned from home. She wants to know why the record's on the radio and the check hasn't reached the kitchen table.";
				choices = new() {
					new("send_statement", $"Send a note & ${WorldEvents.DeckMotherGoodwillCost:F0} goodwill"),
					new("promise_visit", "Promise to sit down with the act"),
					new("put_her_off", "Tell her statements run quarterly")
				};
				break;
			}
			case WorldEvents.DeckSameDressId: {
				var a = Label.roster[0];
				var b = Label.roster[1];
				bool allMale = ActAllMale(a) && ActAllMale(b);
				bool allFemale = ActAllFemale(a) && ActAllFemale(b);
				string garment = allMale ? "suit" : allFemale ? "dress" : "outfit";
				string spare = allMale ? "a spare suit" : allFemale ? "a spare dress" : "a spare outfit";
				tokens["actA"] = a.stageName;
				tokens["actB"] = b.stageName;
				tokens["garment"] = garment;
				def = new WorldEventDef(id, $"Same {garment} before doors",
					WorldEventKind.Triggered, WorldEventSize.Visit, WorldEventChannel.Phone,
					"The promoter", "E3", "", RequiresPlayerChoice: true, Implemented: true);
				body = $"Both {a.stageName} and {b.stageName} walked into the venue in the exact same {garment}. Nobody's going on until somebody blinks.";
				choices = new() {
					new("buy_outfit", $"Buy {spare} (${WorldEvents.DeckSecondDressCost:F0})"),
					new("back_headliner", $"Tell {b.stageName} to change"),
					new("split_nights", "Book them on separate nights")
				};
				break;
			}
			case WorldEvents.DeckHighSchoolPaperId: {
				var rec = ReleasedRecords.First().baseRecord;
				tokens["title"] = rec.title;
				def = new WorldEventDef(id, "The high-school paper calls",
					WorldEventKind.Triggered, WorldEventSize.Visit, WorldEventChannel.Phone,
					"Student reporter", "E3", "", RequiresPlayerChoice: true, Implemented: true);
				body = $"A sixteen-year-old reporter from the school paper rang about \"{rec.title}\". Her questions are sharper than the trades'.";
				choices = new() {
					new("grant_interview", "Give her ten honest minutes"),
					new("send_promo", "Mail her a promo copy"),
					new("duck_call", "Tell her you're in a meeting")
				};
				break;
			}
			case WorldEvents.DeckMislabelled300Id: {
				var firstRel = ReleasedRecords.FirstOrDefault()?.baseRecord;
				string title = firstRel?.title ?? TitleForRecord(inventory.First(kv => kv.Value.TotalPressed > 0).Key);
				tokens["title"] = title;
				def = new WorldEventDef(id, "300 mislabelled copies",
					WorldEventKind.Triggered, WorldEventSize.Visit, WorldEventChannel.Phone,
					"The pressing plant", "E3", "", RequiresPlayerChoice: true, Implemented: true);
				body = $"The foreman says 300 copies of \"{title}\" went out with the wrong center label. A record shop already rang to ask if it's a limited pressing.";
				choices = new() {
					new("collector_oddity", "Let them ride as a curiosity"),
					new("pull_relabel", $"Pull & relabel (${WorldEvents.DeckRelabelCost:F0})"),
					new("call_plant", "Lean on the foreman for credit")
				};
				break;
			}
			default:
				return;
		}

		DeliverWorldEvent(def, tokens, choices, body);
	}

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
				if (choiceId == "send_statement") {
					if (Label.cashReserves < WorldEvents.DeckMotherGoodwillCost) {
						message = $"Sending a goodwill note takes ${WorldEvents.DeckMotherGoodwillCost:F0}.";
						return false;
					}
					OfficeExpense(WorldEvents.DeckMotherGoodwillCost);
					Label.reputation = Math.Min(1f, Label.reputation + 0.01f);
					worldEvents.DeckMemories.Add($"Sent ${WorldEvents.DeckMotherGoodwillCost:F0} goodwill when an act's mother rang.");
					message = $"You mailed a polite note and ${WorldEvents.DeckMotherGoodwillCost:F0}. She'll remember you answered.";
				} else if (choiceId == "promise_visit") {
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
				if (choiceId == "buy_outfit") {
					if (Label.cashReserves < WorldEvents.DeckSecondDressCost) {
						message = $"A spare {garment} off the rack costs ${WorldEvents.DeckSecondDressCost:F0}.";
						return false;
					}
					OfficeExpense(WorldEvents.DeckSecondDressCost);
					Label.reputation = Math.Min(1f, Label.reputation + 0.01f);
					worldEvents.DeckMemories.Add($"Paid $15 for a spare {garment} before showtime.");
					message = $"The promoter sent a runner down the block (${WorldEvents.DeckSecondDressCost:F0}). Both acts went on smiling.";
				} else if (choiceId == "back_headliner") {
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
				} else if (choiceId == "pull_relabel") {
					if (Label.cashReserves < WorldEvents.DeckRelabelCost) {
						message = $"Pulling and relabelling costs ${WorldEvents.DeckRelabelCost:F0}.";
						return false;
					}
					OfficeExpense(WorldEvents.DeckRelabelCost);
					worldEvents.DeckMemories.Add("Paid $20 to pull and relabel 300 misprinted copies.");
					message = $"Paid ${WorldEvents.DeckRelabelCost:F0} to resticker the batch. Clean stock, thinner margin.";
				} else {
					Label.cashReserves += 10f;
					worldEvents.DeckMemories.Add("Took a $10 plant credit for 300 mislabelled copies.");
					message = "The foreman grumbled and knocked $10 off your next ticket.";
				}
				return true;

			default:
				message = "Noted.";
				return false;
		}
	}

	private static bool ActAllMale(SimulatedArtist a) =>
		a?.members != null && a.members.Count > 0 && a.members.Where(m => m.isActive).DefaultIfEmpty(a.members[0]).All(m => m.isMale);

	private static bool ActAllFemale(SimulatedArtist a) =>
		a?.members != null && a.members.Count > 0 && a.members.Where(m => m.isActive).DefaultIfEmpty(a.members[0]).All(m => !m.isMale);

	// Check seam: force a specific or eligible deck card without waiting for the dawn roll.
	internal bool TryDrawDeckCardForChecks(GameDate date, bool force = false) => TryDrawDeckCardAtDawn(date, force);
	internal void DeliverDeckCardForChecks(string cardId, GameDate date) {
		DeliverDeckCard(cardId, date);
		worldEvents.LastDeckCardDay = SceneDay;
		worldEvents.DeckCardsShown++;
	}
}
