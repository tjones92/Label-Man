using System;
using System.Linq;
using Godot;

/// <summary>LegalDepartmentDesign.md slices 7 and 8: a rival unit, the manager who keeps the name, the retainer, the house
/// counsel, and falling slowly. Prints LEGAL_FALL_CHECKS_PASS / _FAIL.</summary>
public partial class LegalFallChecks : LegalCheckBase {
	protected override string Tag => "LEGAL_FALL_CHECKS";

	protected override void Run() {
		desk.Legal.Since = Today - 400;
		foreach (var v in PlayerDesk.InstinctVoices) desk.SetInstinctForChecks(v, 1);
		var act = Sign(0, a => a.members.Count(m => m.isActive) >= 4 && a.members.Any(m => m.isActive && m.isLeadVocalist) && !desk.MinorsOf(a).Any());
		string id = act.artistId;
		act.manager = ManagerArchetype.Svengali; act.managerName = "George Tread";
		Release(act, "fall_1", "First One", 40000);
		Release(act, "fall_2", "Second One", 24000);

		// The Drifters move
		Check(desk.NameMoveBlock(id) != null, "while the name's the act's: " + desk.NameMoveBlock(id));
		desk.Legal.ActPapers.Add(new() { ArtistId = id, SignedDay = Today, Struck = new() { FinePrint.ActName } });
		foreach (var m in act.members) m.loyalty = .9f;
		Check(desk.NameMoveBlock(id) != null, desk.NameMoveBlock(id));
		foreach (var m in act.members) m.loyalty = .1f;
		var before = act.members.Where(m => m.isActive).Select(m => m.personId).ToList();
		string name = act.stageName;
		Morning();
		Check(desk.LetManagerReplaceThem(id, out message) && act.stageName == name && !act.members.Where(m => m.isActive).Any(m => before.Contains(m.personId)) && act.members.Count(m => m.isActive) == before.Count, "THE DRIFTERS MOVE: " + message);
		Check(act.members.Any(m => m.isLeadVocalist) && desk.Label.roster.Contains(act), "somebody sings lead, and the act is still yours");
		// Whoever sang lead may go out under the name: keyed, so try each of the old ones
		foreach (var gone in act.alumni) gone.wasLeadVocalist = true;
		Days(120);
		Check(desk.RivalUnits.Any(), $"{desk.RivalUnits.Count()} of the old ones are out as {name}");
		var unit = desk.RivalUnits.First();
		Check(PlayerDesk.LegalDemand(Rec("fall_1").baseRecord, "deepsouth") < 1f, "and it costs you something at the counter");
		Morning();
		Check(desk.SueUnit(unit.PersonId, out message), message);
		int n = desk.Legal.Matters[^1].Number;
		Until(() => M(n).Stage == MatterStage.Closed, 160, "the hearing");
		Check((M(n).Outcome == MatterOutcome.Won) == (desk.Legal.Units.First(u => u.PersonId == unit.PersonId).StoppedDay > 0), M(n).Log[^1]);

		// The retainer
		LegalMatter Folder(float demand, float strength) {
			desk.OpenMatterForChecks(new LegalMatter { Kind = MatterKind.SoundAlike, Other = "Hill Songs", RecordId = "fall_1", Cause = "check", Claim = "check", Principal = demand, Demand = demand, Exposure = demand * 2f, Strength = strength });
			return desk.Legal.Matters[^1];
		}
		void Clear() { foreach (var m in desk.Legal.Matters.Where(m => m.Stage != MatterStage.Closed)) { m.Stage = MatterStage.Closed; m.Outcome = MatterOutcome.Dropped; m.ClosedDay = Today; } }
		Clear(); Morning(); Keep();
		Check(desk.RetainerFee is >= 75f and <= 150f && desk.SignRetainer(out message), message);
		n = Folder(400f, .6f).Number;
		NextDay();
		Check(M(n).Explained, "read before you've seen the envelope");
		Until(() => M(n).Stalled, 20, "a letter for time");
		Until(() => M(n).Stage == MatterStage.Filed, 80, "the suit");
		Until(() => M(n).HearingDay > 0, 25, "an answer");
		Check(M(n).Stage == MatterStage.Filed, "nobody opened a thing, and it wasn't lost by default");
		Check(desk.ReleaseRisks("fall_1") != null && desk.SomebodyReadsFirst, "and he reads the release sheet");

		// The house counsel
		Back(); Clear();
		desk.CrewForChecks(OfficeRole.Legal, "Ida Marsh", 70);
		desk.SetHouseLimit(250f, out _);
		int bluff = Folder(500f, .1f).Number, small = Folder(180f, .8f).Number, big = Folder(2000f, .8f).Number;
		Days(16);
		Check(M(bluff).Denied || M(bluff).Outcome == MatterOutcome.Dropped, "a bluff gets a no");
		Check(M(small).Outcome is MatterOutcome.Paid or MatterOutcome.Settled, M(small).Log[^1]);
		Check(M(big).Stage != MatterStage.Closed && desk.Office.Papers.Count(p => p.Title == "For your signature") == 1, desk.Office.Papers.First(p => p.Title == "For your signature").Text);

		// Whoever leaves knows what they saw, let go or walked out
		foreach (bool quit in new[] { false, true }) {
			Back(); Clear(); Morning();
			desk.CrewForChecks(OfficeRole.Publishing, "Roy Tate", 50);
			desk.Legal.Schemes.Add(new() { Kind = SchemeKind.SkippedLicence, SubjectId = "check", Day = Today, Knew = new() { "Roy Tate" } });
			if (quit) { var man = desk.OfficeCrew(OfficeRole.Publishing); man.Paused = true; man.Arrears = 40f; man.PausedDay = Today - 14; NextDay(); }
			else desk.DismissCrewMember(OfficeRole.Publishing);
			Check(desk.OfficeCrew(OfficeRole.Publishing) == null && desk.Legal.Schemes[^1].Loose == "Roy Tate", quit ? "a clerk who quit unpaid can talk" : "a clerk you let go can talk");
		}

		// The plant's bill
		Back(); Clear();
		desk.DebugSetPlantCredit(new PlayerDesk.PlantCredit { RecordId = "fall_1", Amount = 300f, DueWeek = 0 });
		desk.Label.cashReserves = 5000f;
		desk.PlantBillForChecks();
		Check(Near(desk.Label.cashReserves, 4700f) && desk.PlantCreditOwed == null, "with the money there the plant is simply paid");
		desk.DebugSetPlantCredit(new PlayerDesk.PlantCredit { RecordId = "fall_1", Amount = 300f, DueWeek = 0 });
		desk.Label.cashReserves = 100f;
		desk.PlantBillForChecks();
		Check(desk.Label.cashReserves == 100f && desk.Legal.Matters[^1].Kind == MatterKind.UnpaidBill, "without it, it's a letter and not an overdraft");
		Check(!desk.RequestPlantCredit("fall_1", out message), message);

		// Ordinary overspending keeps its own rules
		Back(); Clear();
		desk.Label.cashReserves = desk.CreditFloor - 50f;
		Keep(); Back(desk.CreditFloor - 50f);
		desk.MonthEndForChecks();
		Check(desk.IsGameOver && !desk.CreditorsActive, "ORDINARY RUIN: " + desk.GameOverReason);

		// A ruling brings the creditors instead
		Back(desk.CreditFloor - 50f);
		Check(!desk.IsGameOver, "again, with a ruling owed");
		desk.OweForChecks("Hill Songs", 1500f);
		desk.MonthEndForChecks();
		Check(!desk.IsGameOver && desk.CreditorsActive && desk.Label.cashReserves == 0f && desk.Legal.Creditors.Claims.Count == 2, $"THE MEETING: ${desk.CreditorsOwed:N2} between {string.Join(" and ", desk.Legal.Creditors.Claims.Select(c => c.Payee))}");
		Morning();
		Keep();
		Check(desk.Legal.Creditors.Claims.Count == 2 && desk.AnswerCreditors(false, out message), "SIXTY CENTS: " + message);
		string said = message;
		Back();
		Check(desk.AnswerCreditors(false, out message) && message == said, "asked again the same morning, the same answer");
		Back();
		Check(desk.AnswerCreditors(true, out message), "IN FULL: " + message);
		Check(!desk.PlantCreditEligible("fall_1"), "and no credit from the plant");
		Check(System.Text.Json.JsonSerializer.Serialize(System.Text.Json.JsonSerializer.Deserialize<LegalBook>(System.Text.Json.JsonSerializer.Serialize(desk.Legal, SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions) == System.Text.Json.JsonSerializer.Serialize(desk.Legal, SaveGameService.TestJsonOptions), "the book reads back from a save file as it was written");
		var sheet = desk.BuildCashSheet();
		Check(sheet.Committed.Concat(sheet.AfterCheck).Any(l => l.Kind == CashKind.Legal && l.Name == "Your creditors"), "the cash sheet carries the creditors");
		Keep();
		int due = desk.Legal.Creditors.DueDay;
		Until(() => Today >= due, 35, "the first payment");
		Check(desk.Legal.Creditors.PaidSoFar > 0f && desk.Legal.Creditors.Missed == 0, $"paid ${desk.Legal.Creditors.PaidSoFar:N2}, ${desk.Legal.Creditors.Remaining:N2} to go");
		Morning();
		desk.Label.cashReserves = 9000f;
		Check(desk.PayCreditors(true, out message) && !desk.CreditorsActive, "THE CLIMB OUT: " + message);

		// The slow fall. The clock runs by hand, with the bank kept empty.
		Back(0f);
		int masters = desk.Vault().Count(r => r.Issued), days = 0;
		while (!desk.IsGameOver && days < 400) { desk.Label.cashReserves = Math.Min(desk.Label.cashReserves, 0f); desk.LegalDawnForChecks(); clock.RestoreClock(LocalSceneRoomService.Date(Today + 1), 9); days++; }
		Check(desk.IsGameOver && days > 120 && !desk.Vault().Any(r => r.Issued), $"THE SLOW FALL: {days} days and {masters} masters later. {desk.GameOverReason}");
	}
}
