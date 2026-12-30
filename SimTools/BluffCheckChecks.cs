using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Godot;

/// <summary>
/// The Fixer's bluff (SigningExperienceAudit §3.12; inner-life directive §2 principle 2, amended 2026-11-26): an objection
/// whose true answer can't be said yet can be answered with that line anyway, as a white check. Checks that
///   - the dice: 2d6 + bonus against the difficulty, double 1 fails and double 6 passes, the odds exact, the keyed dice
///     fair and the same for the same key;
///   - no check before your first record is out (a new player's first signing runs on reads alone);
///   - once open, The Talk offers the bluff under the greyed true answer, with the instinct, modifiers, difficulty and odds;
///   - the same state gives the same key, and the Fixer, regard and nights heard change it;
///   - a failed bluff shuts on that state, costs a point of regard, and opens again when something real changes;
///     a bluff that lands answers the objection; both survive a save.
/// The fixture is an unsigned act heard on the first day, given a yes with a holdout who has raised an objection.
///   --path . SimTools/BluffCheckChecks.tscn -- --seed=1001 --enable-genre-market-v2 --enable-artist-population-lifecycle [--set-city=detroit]
/// Prints BLUFF_CHECK_CHECKS_PASS / _FAIL.
/// </summary>
public partial class BluffCheckChecks : Node {
	private int checks;
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }

	public override void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			// ── The dice ──
			Check(Math.Abs(PlayerDesk.CheckOdds(1, 10) - 10 / 36f) < 1e-6f, "Bonus 1 against 10 passes 10 in 36 (Disco Elysium's Medium at skill 1)");
			Check(Math.Abs(PlayerDesk.CheckOdds(20, 10) - 35 / 36f) < 1e-6f && Math.Abs(PlayerDesk.CheckOdds(-20, 10) - 1 / 36f) < 1e-6f,
				"Double 1 always fails and double 6 always passes");
			Check(PlayerDesk.CheckPasses(6, 6, -50, 18) && !PlayerDesk.CheckPasses(1, 1, 50, 2), "Boxcars and snake eyes override the sum");
			var counts = new int[7];
			for (int i = 0; i < 6000; i++) { var (a, b) = PlayerDesk.CheckDice("fairness|" + i); counts[a]++; counts[b]++; }
			Check(counts.Skip(1).All(c => c > 1800 && c < 2200), "The keyed dice are fair: " + string.Join(" ", counts.Skip(1)));
			Check(PlayerDesk.CheckDice("same") == PlayerDesk.CheckDice("same"), "The same key rolls the same");
			Check(Enumerable.Range(1, 6).Select(PlayerDesk.BluffDiscoveryPercent).SequenceEqual(new[] { 70, 60, 50, 40, 30, 20 }) &&
				PlayerDesk.BluffDiscoveryPercent(0) == 70 && PlayerDesk.BluffDiscoveryPercent(7) == 20,
				"Discovery risk falls from 70% to 20% across Fixer tiers and stays bounded");
			foreach (var d in new[] { CheckDifficulty.Easy, CheckDifficulty.Medium, CheckDifficulty.Challenging, CheckDifficulty.Formidable })
				GD.Print($"  {d} {(int)d}: Fixer 1..6 passes " + string.Join(" ", Enumerable.Range(1, 6).Select(f => PlayerDesk.CheckOdds(f, (int)d).ToString("P0"))));

			// ── The fixture ──
			var desk = PlayerDesk.Instance; var clock = TimeManager.Instance;
			string city = OS.GetCmdlineUserArgs().FirstOrDefault(a => a.StartsWith("--set-city="))?.Substring("--set-city=".Length) ?? "nashville";
			Check(desk.FoundLabel("Bluff Check Checks", city, out string message), message);
			desk.DismissLienMorning();
			SimulatedArtist act = null;
			foreach (var bill in LocalSceneRoomService.Calendar(city, clock.CurrentDate).Where(b => b.Status == SceneBillStatus.Scheduled).OrderBy(b => b.StartHour).ToList())
				foreach (var slot in bill.Appearances.Where(a => a.EndHour <= clock.HardStopHour).OrderBy(a => a.StartHour)) {
					if (act != null || slot.StartHour < clock.CurrentHour) continue;
					clock.RestoreClock(LocalSceneRoomService.Date(bill.Day), slot.StartHour);
					if (!desk.ListenSceneAppearance(bill.Id, ScenePerformanceService.EventId(bill, slot), out message)) continue;
					var heard = ArtistManager.Instance.GetArtist(slot.ArtistId);
					if (string.IsNullOrEmpty(heard?.labelId) && heard.members.Count(m => m.isActive) >= 1 &&
						LocalScenePersistenceService.SceneIdFor(heard.geography?.basePlaceId) == LocalScenePersistenceService.SceneIdFor(desk.CurrentCityId)) act = heard;
				}
			Check(act != null, $"An unsigned act from {city} heard on the first day: {act?.stageName}");
			var member = act.members.First(m => m.isActive && m.lifeState == MemberLifeState.Active);
			var step = new ScoutingApproachStep { Kind = ScoutingApproachStepKind.Holdout, Who = member.firstName, PersonId = member.personId,
				Raised = true, RaisedDay = LocalSceneRoomService.Day(clock.CurrentDate), Objection = CourtshipObjection.Cheated, ObjectionLine = "Labels cheat you." };
			var knowledge = (ScoutingKnowledgeSaveData)typeof(PlayerDesk).GetField("scoutingKnowledge", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(desk);
			knowledge.Approaches ??= new();
			knowledge.Approaches.Add(new ScoutingDirectApproach { ArtistId = act.artistId, ArtistName = act.stageName, Day = LocalSceneRoomService.Day(clock.CurrentDate),
				Status = ScoutingApproachStatus.Agreed, UntilDay = LocalSceneRoomService.Day(clock.CurrentDate), Steps = new() { step } });
			Check(desk.PendingObjection(act) == step, $"{step.Who} holds out: \"{step.ObjectionLine}\"");
			Check(desk.GroundedAnswer(step, act).Why != null, "No act of yours has been paid, so the true answer is greyed: " + desk.GroundedAnswer(step, act).Why);

			// ── Not in the first signing ──
			Check(!desk.ChecksOpen && desk.ObjectionBluff(step, act) == null, "No record out: no check");
			Check(!desk.BuildTalkScene(act.artistId).Options.Any(o => o.Verb == TalkVerb.Bluff), "The Talk offers no bluff before the first record");
			Check(!desk.AnswerObjection(act.artistId, ObjectionAnswer.Bluff, out message) && !step.Done, "Bluffing is refused: " + message);

			int releases = desk.Label.totalReleases;
			var profile = desk.BaseInstinctProfile; int fixerBefore = profile.TheFixer;
			try {
				desk.Label.totalReleases = 1;   // fixture: the first record is out
				var bluff = desk.ObjectionBluff(step, act);
				Check(desk.ChecksOpen && bluff != null && bluff.Difficulty == CheckDifficulty.Challenging && bluff.Voice == ExecutiveVoice.Fixer,
					"First record out: \"labels cheat\" can be bluffed, Challenging, on the Fixer");
				var option = desk.BuildTalkScene(act.artistId).Options.SingleOrDefault(o => o.Verb == TalkVerb.Bluff);
				Check(option != null && option.Bluff && option.Line == desk.GroundedAnswer(step, act).Line && option.Cost.Contains(bluff.Odds.ToString("P0")) &&
					option.Cost.Contains($"{PlayerDesk.BluffDiscoveryPercent(bluff.Instinct)}% chance they'll find out") &&
					option.Cost.Contains("Challenging 12"), "The Talk offers it under the true answer, with the odds: " + option?.Cost);
				Check(desk.ObjectionBluff(step, act).Key == bluff.Key, "The same state gives the same key");
				var keys = new HashSet<string>();
				for (int f = 1; f <= 6; f++) { profile.TheFixer = f; keys.Add(desk.ObjectionBluff(step, act).Key); }
				Check(keys.Count == 6, "Each Fixer level is its own state");
				for (int f = 1; f < 6; f++) { profile.TheFixer = f; float lo = desk.ObjectionBluff(step, act).Odds; profile.TheFixer = f + 1;
					Check(desk.ObjectionBluff(step, act).Odds > lo, $"Fixer {f + 1} has better odds than {f}"); }

				// Find a Fixer the dice fail and one they pass on this state.
				bool Passes(int f) { profile.TheFixer = f; var c = desk.ObjectionBluff(step, act); var (a, b) = PlayerDesk.CheckDice(c.Key); return PlayerDesk.CheckPasses(a, b, c.Bonus, (int)c.Difficulty); }
				var outcome = Enumerable.Range(1, 6).ToDictionary(f => f, Passes);
				GD.Print("  this holdout, Fixer 1..6: " + string.Join(" ", outcome.Select(p => $"{p.Key}:{(p.Value ? "pass" : "fail")}")));
				int fail = outcome.Where(p => !p.Value).Select(p => p.Key).DefaultIfEmpty(0).First();
				if (fail == 0) GD.Print("note: this state didn't give a failing Fixer; the failure leg was skipped");
				else {
					profile.TheFixer = fail;
					int regardBefore = desk.ReadRegard(act).Score;
					Check(desk.SayInTalk(act.artistId, TalkVerb.Bluff, out message, out _) && !step.Done && step.BluffFailedDay == LocalSceneRoomService.Day(clock.CurrentDate),
						$"Fixer {fail}: they don't buy it: " + message);
					Check(desk.ReadRegard(act).Score == regardBefore - 1 && desk.ReadRegard(act).Has(RegardSourceKind.CaughtBluffing), "Being caught costs a point of regard");
					var shut = desk.ObjectionBluff(step, act);
					Check(shut.Locked != null && !desk.AnswerObjection(act.artistId, ObjectionAnswer.Bluff, out message) && !step.Done,
						"The same state can't try again: " + message);
					Check(desk.BuildTalkScene(act.artistId).Options.Single(o => o.Verb == TalkVerb.Bluff) is { Enabled: false } greyed && greyed.Why == shut.Locked,
						"The Talk shows it shut, and why");
					string saved = JsonSerializer.Serialize(desk.CaptureState(), SaveGameService.TestJsonOptions);
					Check(saved.Contains(step.BluffFailedKey), "The failed bluff is in the save");
					// Being caught cost regard, which can cost the roll a point: find the pass as they stand now.
					int pass = Enumerable.Range(fail + 1, 6 - fail).FirstOrDefault(Passes);
					Check(pass > fail, "A better Fixer passes this holdout even after being caught");
					profile.TheFixer = pass;
					Check(desk.ObjectionBluff(step, act).Locked == null, $"With a better Fixer ({pass}), it's open again");
					Check(desk.SayInTalk(act.artistId, TalkVerb.Bluff, out message, out _) && step.Done && step.Bluffed && desk.PendingObjection(act) == null,
						$"Fixer {pass}: it holds, and {step.Who} is in: " + message);
					Check(step.BluffWillBeFoundOut.HasValue, "A landed bluff has a saved discovery outcome");
					Check(!desk.BuildTalkScene(act.artistId).Options.Any(o => o.Verb == TalkVerb.ConfrontBluff), "The lie is not discovered on the same day");
					knowledge.ActNumbers = new() { new ScoutingActNumber { ArtistId = act.artistId, PersonId = member.personId, PersonName = member.firstName, Source = "the act" } };
					clock.RestoreClock(LocalSceneRoomService.Date(step.DoneDay + 1), 12);
					desk.EndTalk(act.artistId);
					bool fate = step.BluffWillBeFoundOut.Value;
					bool firstReveal = desk.BuildTalkScene(act.artistId).Options.Any(o => o.Verb == TalkVerb.ConfrontBluff);
					profile.TheFixer = pass == 6 ? 1 : 6;
					Check(firstReveal == fate && desk.BuildTalkScene(act.artistId).Options.Any(o => o.Verb == TalkVerb.ConfrontBluff) == fate,
						"The saved outcome survives repeated conversations and a Fixer change");
					step.BluffWillBeFoundOut = false;
					Check(!desk.BuildTalkScene(act.artistId).Options.Any(o => o.Verb == TalkVerb.ConfrontBluff), "An undiscovered bluff stays undiscovered in a later conversation");
					step.BluffWillBeFoundOut = true;
					var beforeScene = JsonSerializer.Serialize(desk.CaptureState(), SaveGameService.TestJsonOptions);
					var confrontation = desk.BuildTalkScene(act.artistId);
					Check(confrontation.Options.Count == 1 && confrontation.Options[0].Verb == TalkVerb.ConfrontBluff &&
						confrontation.Lines.Any(l => l.text != null && l.text.Contains("hadn't paid")), "At the next conversation they reveal the specific lie");
					Check(beforeScene == JsonSerializer.Serialize(desk.CaptureState(), SaveGameService.TestJsonOptions), "Previewing the confrontation does not change the save");
					int beforeDiscovery = desk.ReadRegard(act).Score;
					Check(desk.SayInTalk(act.artistId, TalkVerb.ConfrontBluff, out message, out _) && step.BluffFoundOutDay == step.DoneDay + 1 &&
						desk.ReadRegard(act).Score == beforeDiscovery - 2, "Confrontation costs two regard");
					Check(!desk.SayInTalk(act.artistId, TalkVerb.ConfrontBluff, out message, out _) && desk.ReadRegard(act).Score == beforeDiscovery - 2,
						"The same lie cannot be charged twice");
					Check(JsonSerializer.Serialize(desk.CaptureState(), SaveGameService.TestJsonOptions).Contains("BluffFoundOutDay"), "The discovery is saved");
					Check(desk.ReadRegard(act, step.BluffFoundOutDay.Value + PlayerDesk.RegardGrudgeDays).Score > desk.ReadRegard(act, step.BluffFoundOutDay.Value + PlayerDesk.RegardGrudgeDays - 1).Score,
						"The discovery's cost fades after half a year");
					// A booker warned you first (EncounterDirective.md slice 3).
					foreach (bool first in new[] { true, false }) {
						step.BluffFoundOutDay = null; step.BluffOwnedUp = false;
						desk.EndTalk(act.artistId);
						desk.MattersForChecks.Learn(new KnownFact { About = FactAbout.Bluff, ArtistId = act.artistId, SubjectId = act.artistId, KnowerId = KnownFact.You,
							Route = FactRoute.ToldByBooker, FromId = "room", FromName = "Sal" });
						var warned = desk.BuildTalkScene(act.artistId);
						Check(warned.Options.Select(o => o.Verb).SequenceEqual(new[] { TalkVerb.OwnUpFirst, TalkVerb.ConfrontBluff }) && warned.Options[0].Cost.Contains("Sal") &&
							!warned.Lines.Any(l => l.text != null && l.text.Contains("hadn't paid")), "Warned by a booker, you can get in before they say it");
						int was = desk.ReadRegard(act).Score;
						Check(desk.SayInTalk(act.artistId, first ? TalkVerb.OwnUpFirst : TalkVerb.ConfrontBluff, out message, out _) && desk.ReadRegard(act).Score == was - (first ? 1 : 2) &&
							desk.WarnedAbout(act.artistId) == null, $"{(first ? "Said first, it costs one" : "Left to them, it costs two")}: " + message);
					}
				}
			} finally { desk.Label.totalReleases = releases; profile.TheFixer = fixerBefore; }
			GD.Print($"BLUFF_CHECK_CHECKS_PASS {checks}");
			GetTree().Quit(0);
		} catch (Exception e) {
			GD.PrintErr("BLUFF_CHECK_CHECKS_FAIL " + e.Message + "\n" + e.StackTrace);
			GetTree().Quit(1);
		}
	}
}
