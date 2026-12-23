using System;
using System.Linq;
using Godot;

/// <summary>LegalDepartmentDesign.md slices 2 and 2b: the same letter with and without an attorney, a bluff, and the Fixer's
/// first schemes with the Suit arguing back. Prints LEGAL_COUNSEL_CHECKS_PASS / _FAIL.</summary>
public partial class LegalCounselChecks : LegalCheckBase {
	protected override string Tag => "LEGAL_COUNSEL_CHECKS";
	protected override void Run() {
		var act = Sign();
		void Voice(ExecutiveVoice v, int n) => desk.SetInstinctForChecks(v, n);
		foreach (var v in PlayerDesk.InstinctVoices) Voice(v, 1);
		var own = CompositionCatalogService.AllSongs.First(s => s.primaryGenre == Genre.RnB && s.originYear >= 1955 && s.rights != null);
		Release(act, "chk_hit", "Like The Other One", 30000, r => { r.songId = own.songId; r.originality = .4f; r.songSource = SongMaterialSource.ArtistWritten;
			r.publishingControl = PublishingControlType.LabelAffiliate; r.publishingControllerLabelId = desk.Label.labelId; });

		// Slice 2: a bluff
		var m = Arrive(MatterKind.SoundAlike);
		int n = m.Number;
		Check(m.Strength < .35f, $"the case is thin ({m.Strength:P0}), and nothing on the page says so");
		Check(desk.MatterReadings(m).Count == 0, "alone, with no Suit to speak of, there's only their letter");
		Voice(ExecutiveVoice.Suit, 5);
		Check(desk.MatterReadings(m) is [{ Who: "The Suit" }] && desk.MatterReadings(m)[0].Text.Contains("fishing"), "a sharp Suit smells it");
		Voice(ExecutiveVoice.Suit, 1);
		Keep();
		float cash = desk.Label.cashReserves;
		Check(desk.HaveMatterRead(n, out message) && desk.Label.cashReserves <= cash - 35f && desk.Label.cashReserves >= cash - 60f, "the attorney's hour: " + message);
		Check(desk.MatterReadings(M(n)) is [{ Who: "The attorney" }] && message.Contains("bluff") && !desk.HaveMatterRead(n, out _), "the same letter reads differently with him");
		Check(desk.FightMatter(n, out message), message);
		Until(() => M(n).Stage != MatterStage.Letter, 30, "their answer");
		Check(M(n).Outcome == MatterOutcome.Dropped || M(n).Stage == MatterStage.Filed, $"told no: {M(n).Log[^1]}");
		Back();
		float bare = desk.BargainRead(M(n), BargainOffer.LessMoney).Odds;
		Check(desk.HireCounsel(n, out message) && desk.BargainRead(M(n), BargainOffer.LessMoney).Odds > bare, "with him writing the letters you bargain better");
		Back();
		Check(desk.BargainBlock(M(n), BargainOffer.SongCredit) == null, "a share of the song can be offered");
		for (int suit = 1; suit <= 6 && M(n).Stage != MatterStage.Closed; suit++) { Back(); Voice(ExecutiveVoice.Suit, suit); desk.HireCounsel(n, out _); desk.BargainMatter(n, BargainOffer.SongCredit, out message); }
		Voice(ExecutiveVoice.Suit, 1);
		if (M(n).Outcome == MatterOutcome.Settled) {
			float owed = desk.RoyaltiesOwed;
			Rec("chk_hit").totalUnitsSold += 1000;
			NextDay();
			Check(desk.Legal.Shares.Count == 1 && desk.RoyaltiesOwed - owed >= 9.9f, "half the song's two cents goes to them on what sells next: " + message);
		}

		// Slice 2b: the skip
		var cover = CompositionCatalogService.GetCoverableHitsForGenre(Genre.RnB).First(s => s.rights?.controlType == PublishingControlType.ExternalPublisher && s.songId != own.songId);
		Morning();
		Release(act, "chk_skip", "Skip Side", 0, r => { r.bSideSongId = cover.songId; r.bSideTitle = cover.title; r.bSideSongSource = SongMaterialSource.CoverCatalogSong; r.bSidePublishingControl = PublishingControlType.ExternalPublisher; });
		LicensedSide Side() => desk.OutsideSides("chk_skip").Single();
		Check(desk.SkipOffer(Side()) == null && !desk.SkipLicence("chk_skip", cover.songId, out _), "a green Fixer has nothing to say; you can still not bother with a licence");
		Voice(ExecutiveVoice.Fixer, 2);
		Check(desk.SkipOffer(Side()) is { Suit: null } offer, "at 2 he offers it: " + desk.SkipOffer(Side()).Fixer);
		Voice(ExecutiveVoice.Suit, 3);
		Check(desk.SkipOffer(Side()).Suit != null, "and the Suit argues: " + desk.SkipOffer(Side()).Suit);
		Check(desk.SkipLicence("chk_skip", cover.songId, out message) && desk.Legal.Schemes.Single() is { Kind: SchemeKind.SkippedLicence } s1 && s1.Day == Today && s1.RecordId == "chk_skip", message);
		Keep(); Back();
		Check(desk.Legal.Schemes.Count == 1 && desk.Legal.Schemes[0].SubjectId == cover.songId, "the save remembers it");
		foreach (var old in desk.Legal.Matters) { old.Stage = MatterStage.Closed; if (old.Outcome == MatterOutcome.Open) old.Outcome = MatterOutcome.Dropped; old.ClosedDay = Today; }
		desk.Legal.Since = Today - 400;
		Rec("chk_skip").totalUnitsSold = 40000;
		m = Arrive(MatterKind.UnlicensedSong);
		n = m.Number;
		Check(Near(m.Exposure, m.Principal * 4f, 1f), "knowing you knew, a judge can give four times the fee");

		// Losing the letter
		Check(desk.LoseLetterOffer(m) == null, "a Fixer at 2 doesn't lose letters");
		Voice(ExecutiveVoice.Fixer, 3);
		int due = m.DeadlineDay;
		Check(desk.LoseLetterOffer(m) is { Suit: not null } && desk.LoseTheLetter(n, out message) && M(n).DeadlineDay == due + PlayerDesk.LostLetterDays && M(n).Mood > 0f, message);
		Check(!desk.LoseTheLetter(n, out _) && desk.Legal.Schemes.Count == 2, "once, and it's written down");

		// Your name on it
		Check(desk.CutInBlock(act) == null && desk.NameOffer(act) is { Suit: not null } && desk.CutInOnSongs(act, out message), message);
		string mine = CowritingService.LabelWriterId(desk.Label.labelId);
		foreach (var member in act.members) for (int i = 0; i < 3; i++) desk.AddTrustForChecks(member, -.1f);
		foreach (var old in desk.Legal.Matters) { old.Stage = MatterStage.Closed; if (old.Outcome == MatterOutcome.Open) old.Outcome = MatterOutcome.Dropped; old.ClosedDay = Today; }
		var written = CompositionCatalogService.AllSongs.First(s => s.primaryGenre == Genre.RnB && s.songId != own.songId && s.songId != cover.songId);
		Release(act, "chk_name", "Whose Song", 40000, r => { r.songId = written.songId; r.songSource = SongMaterialSource.ArtistWritten; r.originality = .8f; r.publishingControl = PublishingControlType.LabelAffiliate;
			r.publishingControllerLabelId = desk.Label.labelId; r.songwriterIds = new[] { "chk_writer", mine }; r.songwriterNames = new[] { "The Writer", desk.Label.labelName }; r.songwriterShares = new[] { .75f, .25f }; });
		m = Arrive(MatterKind.RealWriter);
		n = m.Number;
		Keep();
		for (int suit = 1; suit <= 6 && M(n).Stage != MatterStage.Closed; suit++) { Back(); Voice(ExecutiveVoice.Suit, suit); desk.HireCounsel(n, out _); desk.BargainMatter(n, BargainOffer.SongCredit, out message); }
		if (M(n).Outcome == MatterOutcome.Settled)
			Check(MechanicalRoyaltyService.LabelCutInShare(Rec("chk_name").baseRecord, desk.Label) == 0f && Near(Rec("chk_name").baseRecord.songwriterShares.Sum(), 1f), "the writer has the song back: " + message);
	}
}
