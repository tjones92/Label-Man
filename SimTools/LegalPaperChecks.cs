using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>LegalDepartmentDesign.md slices 4 and 5: two acts leave on different terms and it matters, and the birthday.
/// Prints LEGAL_PAPER_CHECKS_PASS / _FAIL.</summary>
public partial class LegalPaperChecks : LegalCheckBase {
	protected override string Tag => "LEGAL_PAPER_CHECKS";
	protected override string City => "new_york";

	protected override void Run() {
		desk.Legal.Since = Today - 400;
		var acts = ArtistManager.Instance.GetAllArtists();
		foreach (var type in Enum.GetValues<ManagerArchetype>()) {
			var sample = acts.Where(a => a.isActive).Take(60).ToList();
			var was = sample.Select(a => a.manager).ToList();
			foreach (var a in sample) a.manager = type;
			var strikes = sample.Select(a => PlayerDesk.ManagerStrikes(a).Count).ToList();
			Check(type == ManagerArchetype.None ? strikes.All(c => c == 0) : strikes.All(c => c is 1 or 2), $"{type} strikes {strikes.Min()} to {strikes.Max()} lines");
			for (int i = 0; i < sample.Count; i++) sample[i].manager = was[i];
		}

		// Two acts, two papers
		var plain = Sign(0, a => a.members.Count > 0 && !desk.MinorsOf(a).Any());
		var careful = Sign(0, a => a.members.Count > 0 && !desk.MinorsOf(a).Any() && a != plain);
		desk.Legal.ActPapers.Add(new() { ArtistId = careful.artistId, SignedDay = Today, Struck = new() { FinePrint.UnissuedMasters, FinePrint.Recutting } });
		Record Tape(SimulatedArtist a, string id) => new() { recordId = id, title = "Tape " + id, artistId = a.artistId, artistName = a.stageName, format = ReleaseFormat.Single, primaryGenre = a.primaryGenre,
			hookStrength = .6f, productionQuality = .6f, originality = .6f, publishingControl = PublishingControlType.PublicDomain };
		Check(!desk.ConsentNeeded(Tape(plain, "t1")) && !desk.ConsentNeeded(Tape(careful, "t2")), "while they're on the label neither has to be asked");
		foreach (var a in new[] { plain, careful }) ArtistManager.Instance.DropArtist(a, 1960, desk.Label, ArtistDropReason.Voluntary);
		Check(!desk.ConsentNeeded(Tape(plain, "t1")) && desk.ConsentNeeded(Tape(careful, "t2")), "gone, the first one's tapes are still yours to issue; the second has to be asked");
		foreach (var (a, id) in new[] { (plain, "t1"), (careful, "t2") }) desk.AddMasterForChecks(Tape(a, id));
		var vault = desk.Vault();
		Check(vault.Count(r => r.Departed) == 2 && vault.Single(r => r.RecordId == "t2").NeedsConsent && !vault.Single(r => r.RecordId == "t1").NeedsConsent, "the vault shows both, and which one needs a letter");
		Morning();
		Keep();
		string first = null;
		Check(desk.AskConsent("t2", true, out first), first);
		bool yes = !desk.ConsentNeeded(Tape(careful, "t2"));
		Check(yes || !desk.AskConsent("t2", true, out _), yes ? "consent is on file" : "a no holds for a quarter");
		Back();
		Check(desk.AskConsent("t2", true, out message) && message == first, "the same question the same morning gets the same answer");

		// Without asking
		Back();
		desk.ShipForChecks("t2", "t1");
		Rec("t2").totalUnitsSold = 2000;
		Check(desk.Legal.Unconsented.ContainsKey("t2") && !desk.Legal.Unconsented.ContainsKey("t1"), "it went out without the consent, and that's on the file");
		var m = Arrive(MatterKind.VaultRelease);
		int n = m.Number;
		Keep();
		Until(() => M(n).Stage == MatterStage.Filed, 40, "the suit");
		Until(() => desk.RecordStopped("t2"), 10, "the order");
		Until(() => M(n).Stage == MatterStage.Closed, 40, "the default");
		Check(desk.RecordPulled("t2") && desk.MasterGone("t2"), "THE GARNER CASE: recalled, and the tape goes back");
		Back();
		if (desk.PayMatter(n, false, out message) || desk.PayMatter(n, true, out message)) Check(!desk.RecordPulled("t2") && desk.Legal.Consents.Contains("t2"), "PAID: it stays out, with their consent: " + message);

		// The birthday
		int year = clock.CurrentDate.year;
		var young = Sign(0, a => a.members.Count(x => x.isActive) == 1 && a.members[0].birthYear > 0);
		string yid = young.artistId;
		var singer = young.members[0];
		var (month, dayOf) = PlayerDesk.BirthdayOf(singer);
		Check(PlayerDesk.BirthdayOf(singer) == (month, dayOf) && month is >= 1 and <= 12 && dayOf is >= 1 and <= 31, $"{singer.FullName}'s birthday is always {month}/{dayOf}");
		singer.birthYear = 1962 - 21;
		Check(desk.MinorsOf(young).Count() == 1 && desk.MinorNote(young).Contains("parent"), desk.MinorNote(young));
		desk.Legal.ActPapers.Add(new() { ArtistId = yid, SignedDay = Today, Minors = new() { singer.personId } });
		young.contractExpiresWeek = ChartManager.Instance.GetCurrentChartWeek() + 260; young.contractExpiresYear = 1965; young.royaltyRate = .02f;
		young.manager = ManagerArchetype.LocalHustler; young.managerName = "Aunt Ruth";
		Release(young, "yng", "Seventeen", 30000);
		Check(!desk.AskCourt(yid, out message) && message.Contains("no such law"), "1960: " + message);
		void Fix() { young = ArtistManager.Instance.GetArtist(yid); singer.birthYear = 1962 - 21; }
		foreach (var x in desk.Legal.Matters.Where(x => x.Stage != MatterStage.Closed)) { x.Stage = MatterStage.Closed; x.Outcome = MatterOutcome.Dropped; x.ClosedDay = Today; }
		Jump(new GameDate(1961, 9, 5)); Morning();
		Keep();
		int contract = young.contractExpiresWeek;

		// Approved
		Check(desk.AskCourt(yid, out message), message);
		for (int i = 0; i < 40 && !desk.PaperFor(yid).CourtApproved; i++) { NextDay(); if (!desk.Label.roster.Any(a => a.artistId == yid)) throw new InvalidOperationException($"left on {clock.CurrentDate.ToShortString()}: {string.Join(" | ", desk.Log.Take(6))} / {string.Join("; ", young.careerEvents.TakeLast(3))} over={desk.IsGameOver} {desk.GameOverReason}"); }
		Check(young.contractExpiresWeek < contract && young.royaltyRate >= .03f, "approved: three years at most, and a fair royalty");
		desk.OweRoyalty(yid, 400f);
		int quarter = desk.RoyaltyBills().Last().Quarter;
		Jump(LocalSceneRoomService.Date(PlayerDesk.RoyaltyDueDay(quarter) - 10)); Morning();
		float cash = desk.Label.cashReserves;
		Check(desk.PayRoyalties(quarter, out message) && Near(desk.PaperFor(yid).TrustHeld, 100f, 1f) && Near(cash - desk.Label.cashReserves, 300f, 1f), message);
		int birthday = LocalSceneRoomService.Day(new GameDate(1962, month, dayOf));
		if (birthday > Today) Jump(LocalSceneRoomService.Date(birthday - 1));
		else singer.birthYear = 1963 - 21;
		if (singer.birthYear == 1963 - 21) Jump(LocalSceneRoomService.Date(LocalSceneRoomService.Day(new GameDate(1963, month, dayOf)) - 1));
		NextDay();
		Check(desk.PaperFor(yid).TrustDueDay > Today, "twenty-one: the money you held falls due");
		Days(3);
		Check(!desk.Legal.Matters.Any(x => x.Kind == MatterKind.OfAge), "and the contract holds");
		Morning();
		Keep();
		Check(desk.PayTrust(yid, out message) && desk.PaperFor(yid).TrustHeld == 0f, message);
		Back(); Fix();
		Jump(LocalSceneRoomService.Date(desk.PaperFor(yid).TrustDueDay));
		m = Arrive(MatterKind.MissingTrust, 5);
		Check(m.Strength > .9f, "or it isn't there, and that's a bad one");

		// Not approved
		clock.RestoreClock(new GameDate(1961, 9, 5), 9);
		desk.Legal.ActPapers.Clear();
		foreach (var x in desk.Legal.Matters.Where(x => x.Stage != MatterStage.Closed)) { x.Stage = MatterStage.Closed; x.Outcome = MatterOutcome.Dropped; x.ClosedDay = Today; }
		singer.birthYear = 1962 - 21;
		desk.Legal.ActPapers.Add(new() { ArtistId = yid, SignedDay = Today - 300, Minors = new() { singer.personId } });
		young.contractExpiresWeek = ChartManager.Instance.GetCurrentChartWeek() + 260;
		Jump(LocalSceneRoomService.Date(birthday - 1));
		m = Arrive(MatterKind.OfAge, 6);
		n = m.Number;
		Keep();
		float royalty = young.royaltyRate;
		Check(desk.PayMatter(n, false, out message) || desk.PayMatter(n, true, out message), "SIGN AGAIN: " + message);
		Check(desk.Label.roster.Contains(young) && desk.PaperFor(yid).Minors.Count == 0, "signed of age, and it sticks");
		Back(); young = ArtistManager.Instance.GetArtist(yid);
		if (!desk.Label.roster.Contains(young)) desk.Label.roster.Add(young);
		desk.Legal.ActPapers.Last(p => p.ArtistId == yid).Minors.Add("x");
		Until(() => M(n).Stage == MatterStage.Closed, 80, "the birthday ignored");
		Check(M(n).Outcome == MatterOutcome.Default && !desk.Label.roster.Contains(young), "THE BIRTHDAY, IGNORED: they sign with somebody else");
	}
}
