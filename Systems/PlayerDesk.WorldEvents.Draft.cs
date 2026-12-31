using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

// ============================================================================================
// E4: VIETNAM & THE DRAFT (SimTools/WorldEventsDirective.md §4).
//
//  - 26 August 1965 (Visit): Johnson ends the exemption for childless married men at midnight.
//    Your bass player (or youngest eligible male on your roster) shows up at 5 p.m. with a girl
//    and no ring.
//  - Draft notice (Visit, triggered): cut everything before he goes, hold his chair, find a
//    replacement, or call the Fixer's doctor ($150, memory + risk).
//  - Service death (Visit, triggered by BandLifeService.OnPlayerServiceDeath under
//    --enable-service-deaths): arrives from whoever in the band got the call. If there is tape
//    of the act on the shelf, the Suit notes what it is worth.
//  - 1 December 1969 (Visit): the draft lottery. Keyed 1-366 draws for eligible roster members.
//
// Strictly player-only. All draws use MixedUnit (never the shared RNG).
// ============================================================================================
public partial class PlayerDesk {
	private bool worldEventServiceDeathAttached;

	private void AttachServiceDeathTrigger() {
		if (worldEventServiceDeathAttached) return;
		BandLifeService.OnPlayerServiceDeath += OnWorldEventPlayerServiceDeath;
		worldEventServiceDeathAttached = true;
	}

	private void DetachServiceDeathTrigger() {
		if (!worldEventServiceDeathAttached) return;
		BandLifeService.OnPlayerServiceDeath -= OnWorldEventPlayerServiceDeath;
		worldEventServiceDeathAttached = false;
	}

	private void OnWorldEventPlayerServiceDeath(SimulatedArtist act, Musician member, int year) {
		if (Label == null || IsGameOver || act == null || member == null) return;
		GameDate today = CurrentWorldEventDate;
		bool hasTape = masters.Any(m => m.ArtistId == act.artistId);
		string caller = act.members?.FirstOrDefault(m => m.isActive && m.personId != member.personId)?.FullName ?? "The bandleader";
		string body = hasTape
			? $"{caller} called from home. {member.FullName} of {act.stageName} isn't coming home. Quietly, the Suit points out you still have tape of him on the shelf."
			: $"{caller} called from home. {member.FullName} of {act.stageName} isn't coming home. Nobody says a word about the schedule.";

		var choices = hasTape
			? new List<WorldEventChoice> {
				new("hold_tape_quietly", "Leave the tape on the shelf"),
				new("release_tribute_tape", "Cut a tribute pressing from the tape")
			}
			: new List<WorldEventChoice> {
				new("acknowledge_service_death", "Take the date off the calendar")
			};

		var tokens = new Dictionary<string, string>(StringComparer.Ordinal) {
			["caller"] = caller,
			["member"] = member.FullName,
			["act"] = act.stageName
		};

		worldEvents.FiredTriggers.Add(new WorldEventTriggerRecord(
			WorldEvents.ServiceDeathVisitId + "_" + member.personId,
			WorldEventTriggerKind.None,
			today,
			member.personId,
			member.FullName,
			act.artistId,
			act.stageName));

		var def = WorldEvents.Find(WorldEvents.ServiceDeathVisitId);
		if (def == null) return;
		// Allow one distinct visit per dead member even if two deaths happen in a run.
		string cardId = WorldEvents.ServiceDeathVisitId + "_" + member.personId;
		if (HasSeenWorldEvent(cardId)) return;
		var uniqueDef = def with { Id = cardId };
		DeliverWorldEvent(uniqueDef, tokens, choices, body);
	}

	private (SimulatedArtist Act, Musician Member)? FindEligibleDraftRosterMember(bool preferBass, int year) {
		if (Label?.roster == null || Label.roster.Count == 0) return null;
		var candidates = new List<(SimulatedArtist Act, Musician Member)>();
		foreach (var act in Label.roster) {
			if (act?.members == null) continue;
			foreach (var m in act.members) {
				if (!m.isActive || m.lifeState != MemberLifeState.Active || !m.isMale) continue;
				int age = year - m.birthYear;
				if (age < 18 || age > 28) continue;
				candidates.Add((act, m));
			}
		}
		if (candidates.Count == 0) return null;
		if (preferBass) {
			var bassist = candidates.FirstOrDefault(c => c.Member.primaryRole == MusicianRole.Bass);
			if (bassist.Member != null) return bassist;
		}
		return candidates.OrderByDescending(c => c.Member.birthYear).First();
	}

	private void DeliverMarriageExemptionVisit(WorldEventDef def, GameDate date) {
		var pick = FindEligibleDraftRosterMember(preferBass: true, date.year);
		string memberName = pick?.Member?.FullName ?? "Your bass player";
		string actName = pick?.Act?.stageName ?? "your band";

		var tokens = new Dictionary<string, string>(StringComparer.Ordinal) {
			["member"] = memberName,
			["act"] = actName
		};
		var choices = new List<WorldEventChoice> {
			new("drive_witness", "Drive them down and stand as witness"),
			new("lend_ring_money", $"Lend ${WorldEvents.MarriageRingLoanCost:F0} for the ring and license"),
			new("stay_out_of_it", "Stay out of it")
		};
		DeliverWorldEvent(def, tokens, choices, WorldEvents.Fill(def.Summary, tokens));
	}

	private void DeliverDraftNoticeVisit(SimulatedArtist act, Musician member, GameDate date) {
		string memberName = member?.FullName ?? "A band member";
		string actName = act?.stageName ?? "your act";
		string cardId = WorldEvents.DraftNoticeId + "_" + (member?.personId ?? "roster");
		if (HasSeenWorldEvent(cardId)) return;
		var baseDef = WorldEvents.Find(WorldEvents.DraftNoticeId);
		if (baseDef == null) return;

		var tokens = new Dictionary<string, string>(StringComparer.Ordinal) {
			["member"] = memberName,
			["act"] = actName
		};
		var choices = new List<WorldEventChoice> {
			new("cut_before_he_goes", "Book studio time before he reports"),
			new("hold_chair", "Hold his chair until he's back"),
			new("find_replacement", "Look for a temporary replacement"),
			new("fixers_doctor", $"Call the Fixer's doctor (${WorldEvents.DraftDoctorCost:F0})")
		};
		DeliverWorldEvent(baseDef with { Id = cardId }, tokens, choices, WorldEvents.Fill(baseDef.Summary, tokens));
	}

	private void DeliverDraftLotteryVisit(WorldEventDef def, GameDate date) {
		var numbers = new List<string>();
		int lowest = 367;
		string lowestName = null;
		if (Label?.roster != null) {
			foreach (var act in Label.roster) {
				if (act?.members == null) continue;
				foreach (var m in act.members) {
					if (!m.isActive || !m.isMale) continue;
					int age = date.year - m.birthYear;
					if (age < 19 || age > 26) continue;
					int draw = 1 + (int)(MixedUnit($"{BandLife.WorldSeed}|lottery-1969|{m.personId}") * 366f) % 366;
					worldEvents.LotteryNumbers[m.personId] = draw;
					if (draw < lowest) { lowest = draw; lowestName = m.FullName; }
					numbers.Add($"{m.FullName}: #{draw}");
				}
			}
		}

		string body = numbers.Count > 0
			? $"The whole band crowded round one television for the capsules. {string.Join(", ", numbers.Take(4))}." +
				(lowestName != null && lowest <= 195 ? $" Nobody talks much after {lowestName}'s number comes up." : " Everyone lets out a breath when the glass empties.")
			: "The whole band crowded round one television for the capsules, waiting on numbers for younger brothers and friends.";

		var choices = new List<WorldEventChoice> {
			new("watch_together", "Keep the television on until the end")
		};
		DeliverWorldEvent(def, null, choices, body);
	}

	private bool ApplyDraftChoice(string eventId, string choiceId, out string message) {
		if (eventId == WorldEvents.MarriageExemption1965Id) {
			switch (choiceId) {
				case "drive_witness":
					Label.reputation = Math.Min(1f, Label.reputation + 0.01f);
					worldEvents.DeckMemories.Add("Drove a band member to a midnight courthouse wedding in August 1965.");
					message = "You made the courthouse steps with twenty minutes to spare and signed as witness.";
					return true;
				case "lend_ring_money":
					if (Label.cashReserves < WorldEvents.MarriageRingLoanCost) {
						message = $"Lending ring and license money takes ${WorldEvents.MarriageRingLoanCost:F0}.";
						return false;
					}
					OfficeExpense(WorldEvents.MarriageRingLoanCost);
					Label.reputation = Math.Min(1f, Label.reputation + 0.01f);
					worldEvents.DeckMemories.Add("Lent $25 for the midnight marriage-exemption wedding in August 1965.");
					message = $"You peeled off ${WorldEvents.MarriageRingLoanCost:F0} from petty cash. They made it before midnight.";
					return true;
				default:
					worldEvents.DeckMemories.Add("Stayed out of the August 1965 midnight wedding rush.");
					message = "You wished him luck and closed the office door before dark.";
					return true;
			}
		}

		if (eventId.StartsWith(WorldEvents.DraftNoticeId, StringComparison.Ordinal)) {
			switch (choiceId) {
				case "cut_before_he_goes":
					worldEvents.DeckMemories.Add("Tried to cut extra sides before a member reported for the draft.");
					message = "You cleared the calendar to put as much tape on the shelf as you could before he left.";
					return true;
				case "hold_chair":
					Label.reputation = Math.Min(1f, Label.reputation + 0.015f);
					worldEvents.DeckMemories.Add("Held a drafted member's chair while he was in uniform.");
					message = "You told him his chair stays open until his two years are up. The band heard you say it.";
					return true;
				case "find_replacement":
					worldEvents.DeckMemories.Add("Brought in a replacement while a drafted member served.");
					message = "You told the band to start asking round for a sideman who can learn the book fast.";
					return true;
				case "fixers_doctor":
					if (Label.cashReserves < WorldEvents.DraftDoctorCost) {
						message = $"The Fixer's doctor wants ${WorldEvents.DraftDoctorCost:F0}.";
						return false;
					}
					OfficeExpense(WorldEvents.DraftDoctorCost);
					worldEvents.DeckMemories.Add("Paid the Fixer's doctor after a draft notice arrived.");
					message = $"Paid ${WorldEvents.DraftDoctorCost:F0} in cash. The Fixer said never to write the doctor's name in a ledger.";
					return true;
				default:
					message = "Noted.";
					return false;
			}
		}

		if (eventId.StartsWith(WorldEvents.ServiceDeathVisitId, StringComparison.Ordinal)) {
			if (choiceId == "release_tribute_tape") {
				var report = EvaluateAndApplyOutcry(eventId, "Tribute tape pressing", OutcryCause.RushedDays, CurrentWorldEventDate);
				worldEvents.DeckMemories.Add("Pressed a tribute side from a fallen draftee's shelf tape.");
				message = $"You pulled the tape from the shelf. {report.Summary}";
			} else {
				worldEvents.DeckMemories.Add("Left a fallen draftee's tape quietly on the shelf.");
				message = "You left the box where it sat and closed the tape closet.";
			}
			return true;
		}

		if (eventId == WorldEvents.DraftLottery1969Id) {
			worldEvents.DeckMemories.Add("Watched the December 1969 draft lottery with the band.");
			message = "Nobody talked about the reckoning that night. You turned the set off when the last capsule dropped.";
			return true;
		}

		message = "Noted.";
		return false;
	}

	// Check seam for E4 draft notice.
	internal void DeliverDraftNoticeForChecks(SimulatedArtist act, Musician member, GameDate date) =>
		DeliverDraftNoticeVisit(act, member, date);
}
