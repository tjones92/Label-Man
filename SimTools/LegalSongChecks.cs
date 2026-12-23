using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// LegalDepartmentDesign.md slice 1: song licences and the unlicensed B-side, through the real desk. The same letter is
/// answered five ways from the same morning: pay, bargain, fight, stall, leave it in the basket.
/// Prints LEGAL_SONG_CHECKS_PASS / _FAIL.
/// </summary>
public partial class LegalSongChecks : Node {
	private int checks;
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }

	public override void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			var desk = PlayerDesk.Instance; var clock = TimeManager.Instance;
			Check(desk.FoundLabel("Legal Checks", "detroit", out string message), message);
			desk.DismissLienMorning();
			int Today() => LocalSceneRoomService.Day(clock.CurrentDate);
			void NextDay() {
				desk.Label.cashReserves = Math.Max(desk.Label.cashReserves, 3000f);
				clock.EndDay();
				if (GetTree().Root.FindChild("MorningPaper", true, false) is Control paper) paper.Visible = false;
			}
			void Morning() { while (LocalSceneRoomService.Date(Today()).DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) NextDay(); clock.RestoreClock(clock.CurrentDate, 9); }
			bool Near(float a, float b) => Math.Abs(a - b) < .02f;
			NextDay();
			Check(desk.Legal.Since > 0 && desk.Legal.Licences.Count == 0, "a new label opens an empty book");

			var songs = CompositionCatalogService.GetCoverableHitsForGenre(Genre.RnB).Concat(CompositionCatalogService.GetStandardsForGenre(Genre.RnB))
				.Where(s => s.rights?.controlType == PublishingControlType.ExternalPublisher).GroupBy(s => s.songId).Select(g => g.First()).Take(4).ToList();
			Check(songs.Count == 4, "four songs that belong to outside publishers");
			var act = ArtistManager.Instance.GetAllArtists().First(a => a.isActive && string.IsNullOrEmpty(a.labelId));
			act.labelId = desk.Label.labelId;
			desk.Label.roster.Add(act);
			void Release(string id, string title, SongComposition flip) {
				var record = new Record { recordId = id, title = title, artistId = act.artistId, artistName = act.stageName, labelId = desk.Label.labelId, format = ReleaseFormat.Single,
					primaryGenre = Genre.RnB, hookStrength = .5f, productionQuality = .5f,
					bSideSongId = flip.songId, bSideTitle = flip.title, bSideSongSource = SongMaterialSource.CoverCatalogSong, bSidePublishingControl = PublishingControlType.ExternalPublisher };
				Check(CompetitorManager.Instance.ReleasePlayerRecord(desk.Label, act, record, 0f, 0f, clock.CurrentDate), $"released “{title}” b/w somebody else's song");
			}
			RecordRuntimeData Run(string id) => desk.ReleasedRecords.First(r => r.baseRecord.recordId == id);
			Release("chk_story", "The Plug", songs[0]);
			desk.DebugSetPressStock("chk_story", 9000, 0, 9000, 0f);
			var side = desk.OutsideSides("chk_story").Single();
			Check(side.BSide && !side.Licensed && side.SongId == songs[0].songId, "the flip is somebody else's and there's no licence: " + side.Publisher);
			Check(PlayerDesk.MechanicalShare(Run("chk_story").baseRecord, true) == 0f && PlayerDesk.MechanicalShare(Run("chk_story").baseRecord, false) == 1f,
				"nothing is booked for a song nobody has licensed; the plug side is unchanged");

			// Paper done properly
			Morning();
			Release("chk_paper", "Paper Side", songs[1]);
			Check(desk.AskForLicence("chk_paper", songs[1].songId, false, out message) && !desk.AskForLicence("chk_paper", songs[1].songId, false, out _), "wrote for a licence, once: " + message);
			while (desk.LicenceFor(songs[1].songId).Kind == LicenceKind.Asked) NextDay();
			Check(desk.LicenceFor(songs[1].songId) is { Kind: LicenceKind.Standard, Rate: PlayerDesk.StatutoryRate } &&
				PlayerDesk.MechanicalShare(Run("chk_paper").baseRecord, true) == 1f, "the licence came by mail at two cents on copies sold");
			Morning();
			Release("chk_notice", "Notice Side", songs[2]);
			desk.DebugSetPressStock("chk_notice", 500, 0, 500, 0f);
			float owed = desk.RoyaltiesOwed;
			Check(desk.ServeNotice("chk_notice", songs[2].songId, out message) && Near(desk.RoyaltiesOwed - owed, 10f), "a notice owes two cents on all 500 pressed, sold or not: " + message);
			Check(PlayerDesk.MechanicalShare(Run("chk_notice").baseRecord, true) == 0f, "and nothing more as they sell");

			// The B-side sells, and nobody asked
			for (int i = 0; i < 10; i++) NextDay();
			Check(desk.Legal.Matters.Count == 0, "a flop with no licence brings no letter");
			Run("chk_story").totalUnitsSold = 12000;
			NextDay();
			Check(desk.Legal.Matters.Count == 1 && !desk.OpenMatters.Any(), "it sells, and a letter is in the mail; the folder isn't on the desk yet");
			var letterDay = desk.Office.Letters.Single(l => l.Item == desk.Legal.Matters[0].LetterItem).ArrivesDay;
			while (Today() < letterDay) NextDay();
			Morning();
			var letter = desk.UnopenedLetters.Single(l => l.Item == desk.Legal.Matters[0].LetterItem);
			Check(letter.Body[0].Contains(songs[0].title) && letter.Body[0].Contains("two cents"), "their letter: " + letter.Body[0]);
			desk.OpenLetter(letter);
			var m = desk.OpenMatters.Single();
			int number = m.Number;
			Check(m.Kind == MatterKind.UnlicensedSong && Near(m.Demand, 12000 * .02f) && m.Cause.Contains(songs[0].title), $"opened, the folder shows ${m.Demand:N2} and why: {m.Cause}");
			Check(desk.DeskBaskets().Any(p => p.Kind == DeskPaperKind.Matter && p.Tray == DeskTray.ForSignature), "it sits in For signature");
			string before = System.Text.Json.JsonSerializer.Serialize(desk.Legal);
			_ = desk.BargainRead(m, BargainOffer.LessMoney).Odds; _ = desk.DeskBaskets(); _ = desk.PayBlock(m, true);
			Check(System.Text.Json.JsonSerializer.Serialize(desk.Legal) == before, "reading it changes nothing");

			var start = desk.CaptureState(); var date = clock.CurrentDate;
			void Again() { clock.RestoreClock(date, 9); Check(desk.RestoreState(start, out message), "back to the morning it was opened"); desk.Label.cashReserves = 3000f; Run("chk_story").totalUnitsSold = 12000; }
			LegalMatter M() => desk.Matter(number);
			Check(System.Text.Json.JsonSerializer.Serialize(start.Secretary.Account.Legal) == before, "the save holds the folder whole");

			// 1. Pay
			Again();
			float cash = desk.Label.cashReserves;
			Check(desk.PayMatter(number, false, out message) && Near(cash - desk.Label.cashReserves, 240f) && M().Outcome == MatterOutcome.Paid, "PAY: " + message);
			Check(desk.LicenceFor(songs[0].songId).Kind == LicenceKind.Settled && PlayerDesk.MechanicalShare(Run("chk_story").baseRecord, true) == 1f, "and the song is licensed from here on");
			Again();
			Check(desk.PayMatter(number, true, out message) && desk.Label.cashReserves == 3000f && desk.Legal.Debts.Single().Remaining > 240f, "or by the month: " + message);
			float remaining = desk.LegalDebtOwed;
			for (int i = 0; i <= PlayerDesk.InstalmentDays; i++) NextDay();
			Check(desk.LegalDebtOwed < remaining, "the first payment goes out a month later");

			// 2. Bargain
			var offers = new[] { BargainOffer.LessMoney, BargainOffer.PullRecord };
			Again();
			Check(offers.All(o => desk.BargainBlock(M(), o) == null) && desk.BargainBlock(M(), BargainOffer.ReleaseAct) != null, "BARGAIN: less money, or pull the record; letting the act go is no use to them");
			Check(desk.BargainMatter(number, BargainOffer.LessMoney, out message), message);
			string first = message;
			Check(!desk.BargainMatter(number, BargainOffer.PullRecord, out _), "one offer, one answer");
			Again();
			Check(desk.BargainMatter(number, BargainOffer.LessMoney, out message) && message == first, "asked again from the same morning, they say the same");
			Again();
			Check(desk.BargainMatter(number, BargainOffer.PullRecord, out message), message);
			if (M().Outcome == MatterOutcome.Settled) Check(desk.IsMasterOut("chk_story") && !desk.OrderPressing("chk_story", 500, 0, out message), "the record's withdrawn: " + message);

			// 3. Fight
			Again();
			Check(desk.FightMatter(number, out message) && M().Denied && !desk.StallMatter(number, out _), "FIGHT: " + message);
			while (M().Stage != MatterStage.Filed) NextDay();
			Check(M().OrderDay > Today() && !desk.RecordStopped("chk_story"), "they file, and there are days to ship before the order lands");
			Morning();
			Check(M().HearingDay == 0 && desk.FightMatter(number, out message) && M().HearingDay > Today() + 30, message);
			while (Today() < M().OrderDay) NextDay();
			Check(desk.RecordStopped("chk_story") && !desk.OrderPressing("chk_story", 500, 0, out message), "the order stops the presses: " + message);
			Check(PlayerDesk.LegalDemand(Run("chk_story").baseRecord, "any") < 1f, "and the shops sell only what they have");
			Morning();
			cash = desk.Label.cashReserves;
			float bond = M().Demand;
			Check(desk.LiftOrder(number, true, out message) && !desk.RecordStopped("chk_story") && Near(cash - desk.Label.cashReserves, bond), "money put up lifts it: " + message);
			while (M().Stage != MatterStage.Closed) NextDay();
			Check(M().Outcome is MatterOutcome.Lost or MatterOutcome.Won && !desk.IsGameOver, $"the judge: {M().Log[^1]}");

			// 4. Stall
			Again();
			int due = M().DeadlineDay;
			Check(desk.StallMatter(number, out message) && M().DeadlineDay == due + PlayerDesk.StallDays && !desk.StallMatter(number, out _), "STALL: " + message);
			while (M().Stage == MatterStage.Letter) NextDay();
			Check(Today() == due + PlayerDesk.StallDays && M().Demand > 240f, "three weeks later the second letter wants more");

			// 5. Leave it
			Again();
			while (M().Stage != MatterStage.Closed) NextDay();
			Check(M().Outcome == MatterOutcome.Default && desk.Legal.Debts.Single().Remaining > 500f, $"LEAVE IT: {M().Log[^1]}");
			Check(!desk.IsGameOver && desk.RecordStopped("chk_story"), "a ruling is a debt, not an ending; the record stays stopped until the first payment");
			Morning();
			Check(desk.PayLegalDebt(number, true, out message) && !desk.RecordStopped("chk_story") && desk.Legal.Debts.Count == 0, message);
			Check(desk.Legal.Learned.Contains(MatterKind.UnlicensedSong), "and you know what that letter means now");

			GD.Print($"LEGAL_SONG_CHECKS_PASS ({checks})");
			GetTree().Quit(0);
		} catch (Exception e) {
			GD.PrintErr("LEGAL_SONG_CHECKS_FAIL: " + e);
			GetTree().Quit(1);
		}
	}
}
