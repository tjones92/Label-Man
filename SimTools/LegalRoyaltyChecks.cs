using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>LegalDepartmentDesign.md slice 3: the quarter that wasn't paid, breach, two sets of books, audits, walk-outs, debts
/// taken in kind, and the last two schemes. "The Vee-Jay chain can happen, and can be avoided."
/// Prints LEGAL_ROYALTY_CHECKS_PASS / _FAIL.</summary>
public partial class LegalRoyaltyChecks : LegalCheckBase {
	protected override string Tag => "LEGAL_ROYALTY_CHECKS";
	private void Voice(ExecutiveVoice v, int n) => desk.SetInstinctForChecks(v, n);
	private void Quiet() { foreach (var m in desk.Legal.Matters.Where(m => m.Stage != MatterStage.Closed)) { m.Stage = MatterStage.Closed; m.Outcome = MatterOutcome.Dropped; m.ClosedDay = Today; } }

	protected override void Run() {
		foreach (var v in PlayerDesk.InstinctVoices) Voice(v, 1);
		var act = Sign(0, a => RosterManager.Instance.FindRivalToPlayer(a, clock.CurrentDate) != null);
		string id = act.artistId;
		void Bind() { act = Reseat(id); act.contractExpiresWeek = ChartManager.Instance.GetCurrentChartWeek() + 150; act.manager = ManagerArchetype.Shark; act.managerName = "Sol Kramer"; act.royaltyRate = .04f; }
		Bind();
		Release(act, "roy_hit", "Three Million Seller", 60000);
		desk.Legal.Since = Today - 400;
		desk.OweRoyalty(id, 900f);
		int quarter = desk.RoyaltyBills().Single().Quarter;
		int due = PlayerDesk.RoyaltyDueDay(quarter);

		// Avoided: the cheque goes out
		Jump(LocalSceneRoomService.Date(due - 2)); Morning();
		Keep();
		Check(desk.PayRoyalties(quarter, out message), "AVOIDED: " + message);
		Jump(LocalSceneRoomService.Date(due + 11)); Days(2);
		Check(!desk.Legal.Matters.Any(), "the act was paid, and nobody writes");

		// It happens: nobody signs the cheque
		Back(); Bind(); desk.Legal.Since = Today - 400;
		Jump(LocalSceneRoomService.Date(due + 10));
		var m = Arrive(MatterKind.UnpaidRoyalties, 4);
		int n = m.Number;
		Check(m.Other == "Sol Kramer" && Near(m.Demand, 900f) && m.Cause.Contains("never went out"), "their manager writes, with the quarter in the letter");
		Bind(); Keep();
		float cost = desk.Label.monthlyExpenses;
		Check(desk.PayMatter(n, false, out message) && desk.RoyaltiesOwed == 0f && Near(desk.Label.monthlyExpenses, cost), "PAID LATE: " + message + " The back quarter is settled and isn't booked as a cost twice");
		Back(); Bind();
		Check(desk.PayRoyalties(quarter, out _), "or the cheque goes through the files");
		NextDay();
		Check(M(n).Outcome == MatterOutcome.Paid, "and the folder closes itself");
		Back(); Bind();
		Check(desk.BargainBlock(M(n), BargainOffer.BetterRoyalty) == null && desk.BargainBlock(M(n), BargainOffer.ReleaseAct) == null && desk.BargainBlock(M(n), BargainOffer.Masters) == null,
			"they'd look at a better royalty, their release, or " + desk.OfferDetail(M(n), BargainOffer.Masters));

		// Ignored: breach, and the act is somebody else's
		Until(() => M(n).Stage == MatterStage.Filed, 40, "the suit");
		Until(() => desk.ActStopped(id), 10, "the order");
		Check(true, "the court keeps them out of your studio while it waits");
		Until(() => M(n).Stage == MatterStage.Closed, 40, "the default");
		Check(M(n).Outcome == MatterOutcome.Default && desk.Label.roster.All(a => a.artistId != id) && desk.Legal.Debts.Count == 1, "IGNORED: the contract's broken, the act is gone, and there's a debt: " + desk.LegalDebtText(desk.Legal.Debts[0]));
		Check(desk.Vault().Any(r => r.Departed && r.RecordId == "roy_hit"), "their record is still in your vault");
		var other = ArtistManager.Instance.GetAllArtists().First(a => a.isActive && string.IsNullOrEmpty(a.labelId) && a.artistId != id);
		Check(desk.ContractOutlookLines(other, false).Any(l => l.Contains("go to a lawyer to get paid")), "and other acts have heard");

		// The debt that can't be paid
		desk.Label.cashReserves = 0f;
		for (int i = 0; i < 75 && desk.Legal.Debts.Count > 0 && !desk.Legal.Debts[0].SwapOffered; i++) { desk.Label.cashReserves = Math.Min(desk.Label.cashReserves, 5f); clock.EndDay(); desk.Label.cashReserves = Math.Clamp(desk.Label.cashReserves, 0f, 5f); }
		Check(desk.Legal.Debts.Count == 1 && desk.Legal.Debts[0].Missed == 2 && desk.SwapText(desk.Legal.Debts[0]) != null, "two payments missed, and they name something else: " + desk.SwapText(desk.Legal.Debts[0]));
		desk.Label.cashReserves = 500f;
		Morning();
		int matter = desk.Legal.Debts[0].Matter;
		Check(desk.TakeSwap(matter, out message) && (desk.Legal.Debts.Count == 0 || desk.Legal.Debts[0].Remaining < 1100f) && desk.MasterGone("roy_hit") && desk.Label.cashReserves >= 450f, message);

		// Two sets of books
		Back(); Bind(); Quiet();
		desk.PayRoyalties(quarter, out _);
		desk.OweRoyalty(id, 1200f);
		Voice(ExecutiveVoice.Fixer, 3);
		Check(!desk.ShadeReads().Any(), "a Fixer at 3 keeps one set of books");
		Voice(ExecutiveVoice.Fixer, 4); Voice(ExecutiveVoice.Suit, 3);
		int next = desk.RoyaltyBills().Single().Quarter;
		Jump(LocalSceneRoomService.Date(PlayerDesk.RoyaltyDueDay(next) - 40)); Morning();
		var read = desk.ShadeReads().Single();
		Check(Near(read.Cut, 300f) && desk.ShadeOffer(read).Suit.Contains("three times"), "the Fixer and the Suit: " + desk.ShadeOffer(read).Suit);
		Check(desk.ShadeStatement(next, id, out message) && Near(desk.RoyaltiesOwed, 900f) && Near(desk.ShadedFrom(id), 300f), message);
		Keep();
		Check(desk.MakeStatementGood(id, out message) && desk.ShadedFrom(id) == 0f && Near(desk.RoyaltiesOwed, 1200f), "it can be put right: " + message);
		bool audited = false;
		for (int skew = 0; skew < 6 && !audited; skew++) {
			// The accountant comes twenty days after a quarter closes, if he comes. Try the quarters until one does.
			Back(); Bind(); Quiet();
			Jump(LocalSceneRoomService.Date(PlayerDesk.RoyaltyDueDay(next + skew) - PlayerDesk.RoyaltyGraceDays + 1 + 20 - 2));
			desk.PayRoyalties(next, out _);
			Days(3);
			audited = desk.Legal.Matters.Any(x => x.Kind == MatterKind.Audit && x.Stage != MatterStage.Closed);
		}
		Check(audited, "sooner or later a Shark sends an accountant");
		m = Arrive(MatterKind.Audit, 2);
		n = m.Number;
		Check(Near(m.Principal, 300f) && Near(m.Demand, 475f) && m.Exposure >= 1300f - .1f, "he found the three hundred, and a judge could give them four times it");
		Bind(); Keep();
		Check(desk.HaveAWord(n, out message) && M(n).Outcome == MatterOutcome.Settled && act.members.Where(x => x.isActive).All(x => x.loyalty <= .85f) && desk.Legal.Schemes.Any(s => s.Kind == SchemeKind.HadAWord), "HAVE A WORD: " + message);

		// The forged paper
		Back(); Bind(); Quiet();
		Voice(ExecutiveVoice.Fixer, 5);
		desk.OweRoyalty(id, 700f);
		int late = desk.RoyaltyBills().Last().Quarter;
		Jump(LocalSceneRoomService.Date(PlayerDesk.RoyaltyDueDay(late) + 10));
		m = Arrive(MatterKind.UnpaidRoyalties, 6);
		n = m.Number;
		Check(desk.NeverSignedOffer(m) == null, "there's no paper to forge until there's a judge to show it to");
		Until(() => M(n).Stage == MatterStage.Filed, 40, "the suit"); Morning();
		Check(desk.NeverSignedOffer(M(n))?.Suit?.Contains("forged") == true && desk.SayItWasNeverSigned(n, out message) && desk.FightMatter(n, out _), "IT WAS NEVER SIGNED: " + message);
		float exposure = M(n).Exposure;
		Until(() => M(n).Stage == MatterStage.Closed, 220, "the hearing");
		Check(M(n).Outcome is MatterOutcome.Won or MatterOutcome.Lost or MatterOutcome.Default && !desk.IsGameOver, $"the hearing: {M(n).Outcome}; {(M(n).Exposure > exposure * 2f ? "the paper was found out, at three times the money" : "the paper held up")}: {M(n).Log[^1]}");

		// The act that walks
		Back(); Bind(); Quiet();
		foreach (var member in act.members) member.loyalty = .05f;
		desk.PayRoyalties(next, out _);
		for (int i = 0; i < 100 && !desk.Legal.WalkOuts.Any(); i++) { foreach (var member in act.members) member.loyalty = .05f; if (desk.RoyaltyBills().FirstOrDefault(b => b.Closed) is { } bill) desk.PayRoyalties(bill.Quarter, out _); NextDay(); }
		if (desk.Legal.WalkOuts.Count == 0) { throw new InvalidOperationException($"nobody took them: copies {Rec("roy_hit").totalUnitsSold}, on roster {desk.Label.roster.Contains(act)}, weeks {act.contractExpiresWeek - ChartManager.Instance.GetCurrentChartWeek()}, {clock.CurrentDate.ToShortString()}, over {desk.IsGameOver}"); }
		var w = desk.Legal.WalkOuts.Single();
		Check(!w.InBreach && act.labelId == w.RivalId, $"with no loyalty left they walk to {w.Rival}");
		Morning();
		Check(desk.SueWalkOut(id, out message) && desk.Legal.Matters[^1] is { Yours: true } suit && suit.Strength > .6f, "you can sue: " + message);
		n = desk.Legal.Matters[^1].Number;
		Until(() => M(n).Stage == MatterStage.Closed, 220, "your hearing");
		Check(M(n).Outcome is MatterOutcome.Won or MatterOutcome.Lost, M(n).Log[^1]);
		if (M(n).Outcome == MatterOutcome.Won) Check(M(n).Paid > 0f, "the money came out of their bank");
	}
}
