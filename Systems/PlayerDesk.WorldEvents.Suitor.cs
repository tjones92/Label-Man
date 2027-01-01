using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>Stages of the buyouts suitor contest (SimTools/WorldEventsDirective.md §5).
/// The Label Man never sells: the contest is about deflecting a sale into support or dodging the squeeze.</summary>
public enum SuitorStage { None, Noticed, Dinner, TheTurn, Squeeze, CoolsOff }

/// <summary>Persisted state for the active (or most recent) Major suitor.</summary>
public sealed class SuitorState {
	public SuitorStage Stage { get; set; }
	public string MajorId { get; set; }
	public string MajorName { get; set; }
	public int StartedDay { get; set; }
	public int LastMoveDay { get; set; }
	public int Refusals { get; set; }
	public int SqueezeMoves { get; set; }
	public bool HeardEarly { get; set; }
	public bool GotSupport { get; set; }
	public bool RedirectedToRival { get; set; }
	public bool ApproachedHolder { get; set; }
	public string HolderReaction { get; set; }
	public string Outcome { get; set; }

	public SuitorState Copy() => (SuitorState)MemberwiseClone();
}

// ============================================================================================
// BUYOUTS: THE SUITOR ARC (SimTools/WorldEventsDirective.md §5).
//
//  - One suitor at a time, a real Major with cash, drawn by real success (a Top 40 hit or a
//    renewal letter buyout clause).
//  - Stages: Noticed -> Dinner -> TheTurn -> Squeeze -> CoolsOff.
//  - The Turn uses a named 2d6 check (Fixer, Suit, or Ear) to talk him down from a sale to
//    distribution/advance support (which also creates dependency risk!).
//  - Holder paper-buyout interaction explicitly guards IrsTaxLienActive and PartnerDeadlockActive
//    and branches on each of the five holders' temperaments.
//  - Strictly player-only. Zero global RNG (keyed MixedUnit + CheckDice).
// ============================================================================================
public partial class PlayerDesk {
	public const float SuitorSupportAdvance = 150f;
	public const int SuitorCooldownDays = 180;
	public const string SuitorEventId = "buyout_suitor";

	public SuitorState ActiveSuitor => worldEvents.Suitor is { Stage: not SuitorStage.None } s ? s : null;

	private void UpdateSuitorAtDawn(GameDate date) {
		if (Label == null || IsGameOver) return;
		var cur = worldEvents.Suitor;
		if (cur != null && cur.Stage != SuitorStage.None && cur.Stage != SuitorStage.CoolsOff) return;
		if (cur != null && cur.Stage == SuitorStage.CoolsOff && SceneDay - cur.LastMoveDay < SuitorCooldownDays) return;

		bool drawnBySuccess = Label.top40Hits > 0 ||
			ReleasedRecords.Any(r => r.peakPosition is > 0 and <= 40) ||
			RenewalPaper is { BuyOut: > 0f, Signed: false };
		if (!drawnBySuccess) return;

		// Prefer the distributor offering a buyout in the renewal letter; otherwise pick a funded Major.
		AILabel major = null;
		if (RenewalPaper is { BuyOut: > 0f, Signed: false } paper)
			major = DistributorOf(paper.DistributorId);
		if (major == null && ChartManager.Instance != null) {
			major = ChartManager.Instance.GetAllLabels()
				.Where(l => l != null && l != Label && l.IsActive && !l.IsSubsidiary && l.tier == LabelTier.Major && l.cashReserves > 5000f)
				.OrderByDescending(l => l.cashReserves)
				.ThenBy(l => l.labelId, StringComparer.Ordinal)
				.FirstOrDefault();
		}
		if (major == null) return;

		StartSuitor(major);
	}

	/// <summary>Opens the suitor contest directly from the distributor's renewal letter buyout clause.</summary>
	public bool OpenSuitorFromRenewalPaper(out string message) {
		if (Label == null || IsGameOver) { message = "No active label."; return false; }
		if (RenewalPaper is not { BuyOut: > 0f, Signed: false } paper) {
			message = "Nobody has made an offer to buy the label.";
			return false;
		}
		var major = DistributorOf(paper.DistributorId);
		if (major == null) { message = "The distributor isn't answering calls."; return false; }
		if (worldEvents.Suitor == null || worldEvents.Suitor.Stage is SuitorStage.None or SuitorStage.CoolsOff)
			StartSuitor(major);
		message = $"{major.labelName} wants to talk about the letter. You don't sell — answer them at dinner.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	private void StartSuitor(AILabel major) {
		worldEvents.Suitor = new SuitorState {
			Stage = SuitorStage.Noticed,
			MajorId = major.labelId,
			MajorName = major.labelName,
			StartedDay = SceneDay,
			LastMoveDay = SceneDay
		};
		string line = $"Word reaches the desk: somebody from {major.labelName} in New York has been asking about {Label.labelName}.";
		tradeNews.Add($"THE SUITOR: {line}");
		Note(line);
		FlagWorldEventStop($"{major.labelName} is asking about your label", EventType.NewsBreak, WorldEventSize.Visit, SuitorEventId);
	}

	/// <summary>Stage 1 (Noticed -> Dinner): optionally check the Street to hear about the approach early.</summary>
	public bool AdvanceSuitorFromNoticed(bool checkStreet, out string message) {
		if (worldEvents.Suitor is not { Stage: SuitorStage.Noticed } s) {
			message = "No suitor is circling right now.";
			return false;
		}
		if (checkStreet) {
			var (a, b) = CheckDice($"{BandLife.WorldSeed}|suitor-street|{s.MajorId}|{SceneDay}");
			s.HeardEarly = CheckPasses(a, b, EffectiveInstinct(ExecutiveVoice.Street), (int)CheckDifficulty.Medium);
		}
		s.Stage = SuitorStage.Dinner;
		s.LastMoveDay = SceneDay;
		message = s.HeardEarly
			? $"Street tip confirmed it: {s.MajorName} lost an act last quarter and wants your catalogue. They invited you to dinner."
			: $"{s.MajorName} invited you to a good restaurant, their treat. They haven't said \"buy\" yet.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>Stage 2 (Dinner -> TheTurn or Squeeze): go to dinner or stall.</summary>
	public bool AnswerSuitorDinner(bool attend, out string message) {
		if (worldEvents.Suitor is not { Stage: SuitorStage.Dinner } s) {
			message = "There's no dinner invitation on the desk.";
			return false;
		}
		s.LastMoveDay = SceneDay;
		if (attend) {
			s.Stage = SuitorStage.TheTurn;
			message = $"Over coffee, {s.MajorName}'s man lays it out: he wants the label. You want his trucks.";
		} else {
			s.Refusals++;
			if (s.Refusals >= 2) {
				s.Stage = SuitorStage.Squeeze;
				message = $"You stalled {s.MajorName} twice. He stopped sending dinner invitations and started calling people you do business with.";
			} else {
				message = $"You begged off dinner with {s.MajorName}. He sounded polite and promised to call again.";
			}
		}
		Note(message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>Stage 3 (TheTurn): named 2d6 check (Fixer, Suit, or Ear) to talk him down from a sale to support.</summary>
	public bool TalkSuitorDownToSupport(ExecutiveVoice angle, out string message) {
		if (worldEvents.Suitor is not { Stage: SuitorStage.TheTurn } s) {
			message = "You're not at the table with a suitor.";
			return false;
		}
		if (angle is not (ExecutiveVoice.Fixer or ExecutiveVoice.Suit or ExecutiveVoice.Ear)) {
			message = "Pick Fixer, Suit, or Ear for your pitch.";
			return false;
		}
		s.LastMoveDay = SceneDay;
		string key = $"{BandLife.WorldSeed}|suitor-turn|{s.MajorId}|{angle}|{SceneDay}";
		var (a, b) = CheckDice(key);
		int bonus = EffectiveInstinct(angle) + (s.HeardEarly ? 1 : 0);
		bool passed = CheckPasses(a, b, bonus, (int)CheckDifficulty.Medium);

		if (passed) {
			s.GotSupport = true;
			s.Stage = SuitorStage.CoolsOff;
			s.Outcome = $"Talked down to support ({angle})";
			Label.cashReserves += SuitorSupportAdvance;
			worldEvents.DeckMemories.Add($"Talked {s.MajorName} down from buying the label to ${SuitorSupportAdvance:F0} support ({angle}).");
			message = $"Your {angle} pitch landed: {s.MajorName} dropped the buyout talk and backed a ${SuitorSupportAdvance:F0} advance instead. Every record his trucks carry ties you closer to him.";
		} else {
			s.Refusals++;
			s.Stage = SuitorStage.Squeeze;
			s.Outcome = $"Refused sale ({angle} check missed)";
			message = $"{s.MajorName} smiled right through your {angle} pitch. You said no to selling — now comes the squeeze.";
		}
		Note(message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>Stage 4 (Squeeze): answer pressure moves — stand firm, check the holder reaction, or redirect him to a rival.</summary>
	public bool AnswerSuitorSqueeze(string move, out string message) {
		if (worldEvents.Suitor is not { Stage: SuitorStage.Squeeze } s) {
			message = "Nobody is squeezing you right now.";
			return false;
		}
		s.LastMoveDay = SceneDay;
		s.SqueezeMoves++;

		switch (move) {
			case "stand_firm":
				s.Refusals++;
				if (s.Refusals >= 3) {
					s.Stage = SuitorStage.CoolsOff;
					s.Outcome = "Cooled off after repeated refusals";
					worldEvents.DeckMemories.Add($"Fended off {s.MajorName} until they cooled off.");
					message = $"{s.MajorName} decided you were too expensive and moved down the list. Until the next one.";
				} else {
					message = $"You stood your ground against {s.MajorName}. Word is they're looking at your renewal terms and your holder.";
				}
				break;

			case "holder_approach":
				s.ApproachedHolder = true;
				if (IrsTaxLienActive) {
					s.HolderReaction = "Blocked by federal tax lien (NFTL).";
					message = $"{s.MajorName}'s lawyer checked the filings and backed off — the IRS tax lien blocks transferring the paper.";
				} else if (PartnerDeadlockActive) {
					s.HolderReaction = "Blocked by partner deadlock.";
					message = $"{s.MajorName}'s lawyer hit a wall — your partner deadlock blocks any transfer of the paper.";
				} else {
					LienHolder h = lien?.Holder ?? LienHolder.Sawyer;
					s.HolderReaction = h switch {
						LienHolder.Floria => "Welcomes the bid — Floria listens carefully.",
						LienHolder.Kubiak => "Plays both sides — asks what the Major pays over face.",
						LienHolder.Germain => "Plays both sides — enjoys being courted by New York.",
						LienHolder.Winters => "Refuses — wants the songs, not a quick exit.",
						_ => "Refuses — Sawyer likes holding the leash himself."
					};
					message = $"{s.MajorName} sent a lawyer to your holder. Result: {s.HolderReaction}";
				}
				break;

			case "redirect_to_rival":
				s.RedirectedToRival = true;
				s.Stage = SuitorStage.CoolsOff;
				s.Outcome = "Redirected suitor to a rival label";
				worldEvents.DeckMemories.Add($"Redirected {s.MajorName} toward a rival indie who would sell.");
				message = $"You dropped a rival's name over lunch. {s.MajorName} cooled off on you — and your rival's angry phone call is yours to live with.";
				break;

			default:
				message = "Unknown squeeze response.";
				return false;
		}

		Note(message);
		Changed?.Invoke();
		return true;
	}

	// Check seam: open a suitor directly on a chosen Major.
	internal void StartSuitorForChecks(AILabel major) => StartSuitor(major);
}
