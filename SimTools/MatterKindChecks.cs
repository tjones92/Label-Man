using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Godot;

/// <summary>
/// Affairs, credits you owed and stories you told (SimTools/EncounterDirective.md slice 3), on the same band as MatterChecks.
/// Run as MatterChecks is, with --matter-kinds-check. Prints MATTER_KINDS_PASS, or throws MATTER_CHECK_FAIL.
/// </summary>
public static partial class MatterChecks {
	private static MemberRelation affair;
	private static ScoutingApproachStep lie;

	public static void RunKinds() {
		BandLife.Switches saved = BandLife.CaptureSwitches();
		try {
			BandLife.ConfigureForProbe(cowritingOn: true, axesOn: true, observeOn: false, scope: LineupChurnScope.Roster);
			SetUp();
			KindWords();
			AnAffair();
			DidYouKnow();
			AnAffairEnds();
			ACreditOwed();
			CutInTheStudio();
			LeftOffTheLabel();
			AStoryYouTold();
			ABookerWarnsYou();
			KindsSaved();
		} finally { BandLife.RestoreSwitches(saved); }
		GD.Print($"MATTER_KINDS_PASS checks={checks}");
	}

	private static void KindWords() {
		Check(MatterLines.Lint().Count == 0, "the new lines lint clean");
		Fresh(load: 0f);
		foreach (MemberVoice voice in Enum.GetValues<MemberVoice>()) {
			Talks(singer, voice); Talks(drummer, voice);
			foreach (string moment in new[] { "booker.affair", "booker.asking", "affair.went", "affair.ask", "affair.press_yes", "affair.press_no", "affair.named_booker", "affair.told", "affair.knew",
					"affair.own", "affair.silence", "affair.lie_caught", "affair.lie_held", "credit.came", "credit.told", "credit.own", "credit.lie_caught", "credit.lie_held",
					"bluff.came", "bluff.told", "bluff.own", "bluff.lie_caught", "bluff.lie_held" })
				foreach (bool leftOff in new[] { false, true }) foreach (CourtshipObjection o in Enum.GetValues<CourtshipObjection>()) {
					var lines = MatterLines.Say(moment, new MatterLines.Scene(drummer, singer, drummer, "Sal", SourceIsBooker: true, Thing: "Blue", LeftOffLabel: leftOff, Lie: o), new List<string>(), 48, "probe");
					if (lines == null || lines.Count == 0 || lines.Any(l => l.Text.Contains('{'))) Check(false, $"{moment} has clean words");
				}
		}
		Check(true, "every new moment has clean words");
	}

	/// <summary>The drummer, secretly, with the singer's wife or husband.</summary>
	private static void WithAffair(int street = 1, int fixer = 1, float drummerLoyalty = 0.5f) {
		Fresh(load: 0f, street: street, fixer: fixer);
		drummer.loyalty = drummerLoyalty;
		singer.partner = new MusicianPartner { name = "Pat", state = PartnerState.Married, sinceYear = 1958 };
		affair = BandLifeService.Edge(act, drummer, singer);
		affair.secret = true; affair.secretAgainstPersonId = singer.personId;
	}
	private static BandVisit AboutMoney(Musician m) => (BandVisit)Call("Queue", act, m, BandVisitKind.Grievance, StrainCause.Spotlight, m == singer ? drummer : singer, null, null);
	private static BandVisit Pending(Musician m, BandVisitKind kind) => desk.PendingVisits().FirstOrDefault(v => v.personId == m.personId && v.kind == kind);
	private static void Weeks(Func<bool> until, int max = 80) { for (int w = 0; w < max && !until(); w++) Call("ProcessMatters", 9000 + w); }
	private static void Verb(PlayerDesk.BandRoomLive live, BandVerb verb) => desk.ChooseBandVerb(live, desk.VisitOptions(live).First(o => o.verb == verb && o.matter == MatterMove.None), out _);

	private static void AnAffair() {
		WithAffair();
		Check(Moves(Open(AboutMoney(singer))).Length == 0, "you can't tell the singer what you don't know");
		string said = BookerSpeaks();
		Check(said != null && Ledger.Knows(KnownFact.You, drummer.personId, FactAbout.Affair), $"the booker tells you: {said}");
		var live = Open(Pending(drummer, BandVisitKind.AffairSecret));
		Check(live.transcript.Any(l => l.text.Contains(room.ContactName)) && Moves(live).Contains(MatterMove.GoToThem), "you know who told you, and you can go to the drummer");
		live = Open(AboutMoney(drummer));
		Check(!Moves(live).Any() && !live.transcript.Any(l => l.text.Contains("somebody else's car")), "the drummer's own complaint isn't the place to tell the singer");

		live = Open(AboutMoney(singer));
		Check(Moves(live).SequenceEqual(new[] { MatterMove.Tell, MatterMove.SayNothing }), "the singer comes in about something else, and you can say it or not");
		float trust = desk.TrustOf(singer.personId);
		Play(live, MatterMove.Tell);
		Show("The singer came in about something else, and you say it", live);
		Check(!affair.secret && desk.TrustOf(singer.personId) > trust && singer.partner.state == PartnerState.Divorced && live.visit.resolved, "it's out, on your word, and it ends the visit");
		live = Open(Pending(singer, BandVisitKind.AffairDiscovered));
		Check(Moves(live).Length == 0, "nobody asks whether you knew: you told them");

		WithAffair();
		BookerSpeaks();
		Play(Open(AboutMoney(singer)), MatterMove.SayNothing);
		trust = desk.TrustOf(singer.personId);
		BandLifeService.DiscoverAffair(act, affair, 1960);
		Check(desk.TrustOf(singer.personId) < trust - 0.2f, "you sat there and said nothing, and it comes out");

		WithAffair(street: 3);
		live = Open(AboutMoney(singer));
		Check(!live.transcript.Any(l => l.text.Contains("somebody else's car")), "the Street doesn't accuse the one being wronged");
	}

	private static void DidYouKnow() {
		foreach (bool confronted in new[] { true, false }) {
			int caught = 0;
			for (int i = 0; i < 40; i++) {
				WithAffair();
				BookerSpeaks();
				if (confronted) Open((BandVisit)Call("Queue", act, drummer, BandVisitKind.MatterConfront, StrainCause.Romance, singer, null, (Action<BandVisit>)(v => { v.youWent = true; v.matter = FactAbout.Affair; })));
				BandLifeService.DiscoverAffair(act, affair, 1960);
				BandVisit ask = Pending(singer, BandVisitKind.AffairDiscovered);
				ask.visitId = $"knew_{i}";
				var live = Open(ask);
				if (i == 0) Check(Moves(live).SequenceEqual(new[] { MatterMove.OwnUp, MatterMove.Deny, MatterMove.SayNothing }), "it came out, and the singer asks whether you knew");
				float trust = desk.TrustOf(singer.personId);
				if (i == 0 && confronted) { Play(live, MatterMove.OwnUp); Show("The singer asks whether you knew", live); Check(desk.TrustOf(singer.personId) < trust, "the truth costs a little"); continue; }
				Play(live, MatterMove.Deny);
				if (desk.TrustOf(singer.personId) < trust - 0.15f) caught++;
			}
			GD.Print($"  denied it, {(confronted ? "having talked to the drummer" : "having told nobody")}: caught {caught} of {(confronted ? 39 : 40)}");
			if (confronted) heardFromDrummer = caught; else Check(heardFromDrummer > caught + 5, "the lie is far likelier to fail if the drummer knows you knew");
		}
	}
	private static int heardFromDrummer;

	private static void AnAffairEnds() {
		WithAffair(drummerLoyalty: 0.8f);
		BookerSpeaks();
		Play(Open(Pending(drummer, BandVisitKind.AffairSecret)), MatterMove.GoToThem);
		var live = desk.ActiveVisit;
		Check(live.visit.matter == FactAbout.Affair && live.visit.youWent && !desk.VisitOptions(live).Any(o => o.verb is BandVerb.DryOut or BandVerb.LookAway), "you go to the drummer, about this and not about drink");
		Play(live, MatterMove.Ask); Play(live, MatterMove.NameSource);
		Show("You go to the drummer about it", live);
		Check(BookerSpeaks()?.Contains("my name") == true && BookerSpeaks() == null, "the booker hears who gave him up, and is done confiding");
		desk.CloseVisit();
		Weeks(() => !affair.secret);
		Check(!affair.secret && singer.partner.state == PartnerState.Married && Pending(singer, BandVisitKind.AffairDiscovered) == null && !Ledger.Knows(KnownFact.You, drummer.personId, FactAbout.Affair),
			"knowing that you know, the drummer ends it, and the singer never hears");

		int ended = 0, endedAdmitted = 0;
		for (int i = 0; i < 40; i++) foreach (bool admitted in new[] { false, true }) {
			WithAffair();
			BookerSpeaks();
			if (admitted) Call("LearnAffair", act, drummer, FactRoute.Admitted, drummer.personId, drummer.firstName);
			var v = (BandVisit)Call("Queue", act, drummer, BandVisitKind.MatterConfront, StrainCause.Romance, singer, null, (Action<BandVisit>)(x => { x.youWent = true; x.matter = FactAbout.Affair; }));
			v.visitId = $"stop_{i}";
			Verb(Open(v), BandVerb.KeepApart);
			if (!affair.secret) { if (admitted) endedAdmitted++; else ended++; }
		}
		Check(endedAdmitted > ended && ended > 0 && endedAdmitted < 40, $"told to stop, {ended} of 40 do; having admitted it, {endedAdmitted}");
	}

	private static SongComposition Song(string id, string title, params Musician[] writers) => new() { songId = id, title = title, originArtistId = act.artistId,
		credits = writers.Select(w => new SongwriterCredit { writerType = WriterEntityType.Musician, writerId = w.personId, writerName = w.FullName, share = 1f / writers.Length }).ToList() };
	private static void Promise(Musician m) => Verb(Open((BandVisit)Call("Queue", act, m, BandVisitKind.Request, StrainCause.CreditAndMoney, null, null, (Action<BandVisit>)(v => v.request = BandRequest.SongOnRecord))), BandVerb.GiveThemASong);
	private static BandVisit CreditTalk => desk.PendingVisits().FirstOrDefault(v => v.kind == BandVisitKind.MatterConfront && v.matter == FactAbout.CreditOwed);

	private static void ACreditOwed() {
		Fresh(load: 0f);
		Promise(singer);
		Check(desk.PromisedCreditFor(act.artistId) == singer.personId, "you promise the singer the next one");
		desk.SettlePromisedCredit(act, Song("s1", "Mine", singer));
		Check(desk.PromisedCreditFor(act.artistId) == null && desk.CaptureState().BandRoom.KeptCredit.ContainsKey(singer.personId) && Ledger.Facts.Count == 0, "cut one of the singer's songs, and the promise is kept");

		Fresh(load: 0f);
		Promise(singer);
		desk.SettlePromisedCredit(act, Song("s2", "Not Mine", drummer));
		Check(desk.PromisedCreditFor(act.artistId) == singer.personId && Ledger.Find(KnownFact.You, singer.personId, FactAbout.CreditOwed)?.Thing == "Not Mine", "cut the drummer's instead, and you still owe the singer");
		Check(!Moves(Open(AboutMoney(drummer))).Any(), "the drummer has nothing to be told");
		var live = Open(AboutMoney(singer));
		Check(Moves(live).SequenceEqual(new[] { MatterMove.Tell, MatterMove.SayNothing }), "the singer comes in, and you can say it first");
		Play(live, MatterMove.Tell);
		Show("You tell the singer before anybody else does", live);
		Weeks(() => CreditTalk != null, 30);
		Check(CreditTalk == null, "told by you, there's nothing left to find out");
		desk.SettlePromisedCredit(act, Song("s3", "Not Mine Either", drummer));
		Check(Ledger.Find(KnownFact.You, singer.personId, FactAbout.CreditOwed) is { Thing: "Not Mine Either", Used: false }, "pass them over again, and it's a new slight");

		float[] cost = new float[2];
		foreach (bool hid in new[] { false, true }) {
			Fresh(load: 0f);
			Promise(singer);
			desk.SettlePromisedCredit(act, Song("s4", "Whose", drummer));
			if (hid) Play(Open(AboutMoney(singer)), MatterMove.SayNothing);
			float trust = desk.TrustOf(singer.personId);
			Weeks(() => CreditTalk != null);
			Check(CreditTalk?.otherPersonId == drummer.personId, "the drummer lets it slip, and the singer comes in");
			cost[hid ? 1 : 0] = trust - desk.TrustOf(singer.personId);
		}
		Check(cost[1] > cost[0] + 0.05f, "it costs more if you sat there and didn't say");
		live = Open(CreditTalk);
		Check(Moves(live).SequenceEqual(new[] { MatterMove.OwnUp, MatterMove.Deny }), "own up, or blame the drummer");
		Play(live, MatterMove.OwnUp);
		Show("The singer has seen whose name is on it", live);
		Verb(live, BandVerb.GiveThemASong);
		Check(!Ledger.Knows(KnownFact.You, singer.personId, FactAbout.CreditOwed) && desk.PromisedCreditFor(act.artistId) == singer.personId, "promise again, and the slate is clean until you break it");

		bool held = false;
		for (int i = 0; i < 40 && !held; i++) {
			Fresh(load: 0f);
			Promise(singer);
			desk.SettlePromisedCredit(act, Song("s5", "Blamed", drummer));
			Weeks(() => CreditTalk != null);
			BandVisit v = CreditTalk; v.visitId = $"blame_{i}";
			float strain = BandLifeService.Edge(act, singer, drummer).strain;
			Play(Open(v), MatterMove.Deny);
			held = BandLifeService.Edge(act, singer, drummer).strain > strain;
		}
		Check(held, "a lie that holds puts it on the drummer");

		Fresh(load: 0f);
		Promise(singer);
		BandVisit ask = (BandVisit)Call("Queue", act, drummer, BandVisitKind.Request, StrainCause.CreditAndMoney, null, null, (Action<BandVisit>)(v => v.request = BandRequest.SongOnRecord));
		live = Open(ask);
		Check(desk.VisitOptions(live).First(o => o.verb == BandVerb.GiveThemASong).subLabel.Contains($"already promised it to {singer.firstName}"), "the button says it's already promised");
		Verb(live, BandVerb.GiveThemASong);
		Check(!Moves(Open(AboutMoney(singer))).Any(), "promised twice, but nothing has been cut yet");
		desk.SettlePromisedCredit(act, Song("s6", "Twice Promised", drummer));
		Check(Moves(Open(AboutMoney(singer))).Contains(MatterMove.Tell), "the one you promised first is the one you owe");
		desk.SettlePromisedCredit(act, Song("s7", "At Last", singer, drummer));
		Check(!Ledger.Knows(KnownFact.You, singer.personId, FactAbout.CreditOwed), "a song with their name on it settles it");
	}

	/// <summary>The same promise through the real console, on songs from the writers' own books, as the game runs.</summary>
	private static void CutInTheStudio() {
		bool stock = WriterSongStock.Enabled;
		WriterSongStock.SetForChecks(true);
		try {
			Fresh(load: 0f);
			var hands = act.members.Where(m => m.isActive).ToList();
			int day = WriterSongStock.DayOf(TimeManager.Instance.CurrentDate);
			for (int d = 0; d < 400 && desk.NewBookSongsFor(act).Count() < 2; d++) WriterSongStock.WritingSession(act, new[] { hands[d % hands.Count] }, day + d, out _);
			var book = desk.NewBookSongsFor(act).Take(2).ToList();
			Check(book.Count == 2, $"the band has finished songs: {string.Join(", ", book.Select(b => b.Title))}");
			void Cut(PlayerDesk.MaterialChoice choice) => Check((bool)Call("PrintMaster", act, choice, new PlayerDesk.SessionTake { Hook = 0.5f, Production = 0.5f }, 50f, TimeManager.Instance.CurrentDate, 1960, 1, null, null), $"“{choice.Title}” is cut");
			Check(book.All(b => b.Detail.StartsWith("their own, by ")), "the studio list says who wrote each: " + book[0].Detail);
			List<string> Writers(PlayerDesk.MaterialChoice c) => WriterSongStock.Songs[c.WrittenSong?.SongId ?? c.SongId].Writers.ToList();
			Musician left = act.members.First(m => m.isActive && !Writers(book[0]).Contains(m.personId));
			Promise(left);
			Cut(book[0]);
			Check(desk.PromisedCreditFor(act.artistId) == left.personId && Ledger.Find(KnownFact.You, left.personId, FactAbout.CreditOwed)?.Thing != null, $"cutting somebody else's song passes {left.firstName} over");
			Musician writer = act.members.First(m => m.personId == Writers(book[1])[0]);
			Promise(writer);
			Cut(book[1]);
			Check(desk.PromisedCreditFor(act.artistId) == null && desk.CaptureState().BandRoom.KeptCredit.ContainsKey(writer.personId), $"cutting {writer.firstName}'s own keeps the promise");
		} finally { WriterSongStock.SetForChecks(stock); }
	}

	private static void LeftOffTheLabel() {
		foreach (bool signed in new[] { true, false }) {
			Fresh(load: 0f);
			var rec = ChartManager.Instance.GetAllRecords().First();
			var (owner, label) = (rec.baseRecord.artistId, rec.baseRecord.labelId);
			try {
				rec.baseRecord.artistId = act.artistId; rec.baseRecord.labelId = desk.Label.labelId;
				Call("NoteLeftOffLabel", new OfficeLabelProof("p1", 1, 900, rec.baseRecord.recordId, 500, 50f, "A", "The Flip", $"{drummer.FullName}, {singer.FullName}", "you",
					SignedMinute: signed ? 600 : null, ReceivedMinute: 700, PrintedCredit: drummer.FullName));
			} finally { rec.baseRecord.artistId = owner; rec.baseRecord.labelId = label; }
			if (!signed) { Check(Ledger.Facts.Count == 0, "without your initials on the proof, it isn't yours to answer for"); continue; }
			Weeks(() => CreditTalk != null, 1);
			Check(CreditTalk?.personId == singer.personId, "the copies come in without the singer's name, and the singer has one");
			var live = Open(CreditTalk);
			Play(live, MatterMove.Deny);
			Show("Left off the label, and you blame the printer", live);
			Check(live.transcript.Any(l => l.text.Contains("The Flip")), "it's about that song");
		}
	}

	/// <summary>The band has signed, and somebody in it was told a story to get there.</summary>
	private static void WithLie(CourtshipObjection o, bool comesOut, bool signed = true) {
		Fresh(load: 0f);
		lie = new ScoutingApproachStep { Kind = ScoutingApproachStepKind.Holdout, Who = singer.firstName, PersonId = singer.personId, Raised = true, RaisedDay = 1, Objection = o,
			Done = true, DoneDay = LocalSceneRoomService.Day(TimeManager.Instance.CurrentDate) - 5, Bluffed = true, BluffWillBeFoundOut = comesOut };
		var k = (ScoutingKnowledgeSaveData)typeof(PlayerDesk).GetField("scoutingKnowledge", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(desk);
		k.Approaches = new() { new ScoutingDirectApproach { ArtistId = act.artistId, ArtistName = act.stageName, Status = ScoutingApproachStatus.Agreed, Steps = new() { lie } } };
	}
	private static BandVisit LieTalk => desk.PendingVisits().FirstOrDefault(v => v.kind == BandVisitKind.MatterConfront && v.matter == FactAbout.Bluff);

	private static void AStoryYouTold() {
		foreach (CourtshipObjection o in new[] { CourtshipObjection.Cheated, CourtshipObjection.School }) {
			WithLie(o, comesOut: true);
			float trust = desk.TrustOf(singer.personId);
			Weeks(() => LieTalk != null);
			Check(LieTalk?.personId == singer.personId && desk.TrustOf(singer.personId) < trust && lie.BluffFoundOutDay != null, $"a story about {o} follows you past the signing");
			var live = Open(LieTalk);
			Play(live, o == CourtshipObjection.Cheated ? MatterMove.OwnUp : MatterMove.Deny);
			Show($"They signed on a story ({o})", live);
			Verb(live, BandVerb.HearThemOut);
			Weeks(() => LieTalk != null, 30);
			Check(LieTalk == null, "and it's found out once");
		}
		WithLie(CourtshipObjection.Cheated, comesOut: false);
		Weeks(() => LieTalk != null);
		Check(LieTalk == null, "a story that holds is never raised");
		foreach (bool comesOut in new[] { true, false }) {
			WithLie(CourtshipObjection.Cheated, comesOut);
			Check(!Moves(Open(AboutMoney(drummer))).Any(), "you didn't tell it to the drummer");
			var live = Open(AboutMoney(singer));
			var option = desk.VisitOptions(live).Single(x => x.matter == MatterMove.OwnUp);
			Check(option.subLabel.Contains("may never find out"), "you can own up, and nothing shows whether it was coming out");
			Play(live, MatterMove.OwnUp);
			Weeks(() => LieTalk != null);
			Check(lie.BluffOwnedUp && LieTalk == null, "owned up to, it's done with");
		}
	}

	private static void ABookerWarnsYou() {
		WithLie(CourtshipObjection.Cheated, comesOut: false);
		Check(Call("BookerWarns", room, act) == null, "nobody warns you about a story that holds");
		WithLie(CourtshipObjection.Cheated, comesOut: true);
		if (LocalSceneRoomService.ShowsAt(room.Id, act.artistId) == 0) {
			Check(Call("BookerWarns", room, act) == null, "a booker who has never had them in knows nothing");
			// The fixture band has played nowhere: write down what a booker who had them in would have passed on.
			Ledger.Learn(new KnownFact { About = FactAbout.Bluff, ArtistId = act.artistId, SubjectId = act.artistId, KnowerId = KnownFact.You, Route = FactRoute.ToldByBooker, FromId = room.Id, FromName = room.ContactName });
		} else Check(Call("BookerWarns", room, act) != null, "a booker who has had them in says they've been asking");
		Check(desk.VisitOptions(Open(AboutMoney(singer))).Single(x => x.matter == MatterMove.OwnUp).subLabel.Contains(room.ContactName), "what the booker told you is there when the singer comes in");
	}

	private static void KindsSaved() {
		WithAffair();
		BookerSpeaks();
		Promise(singer);
		desk.SettlePromisedCredit(act, Song("s8", "Kept Quiet", drummer));
		Play(Open(AboutMoney(singer)), MatterMove.SayNothing);
		int facts = Ledger.Facts.Count;
		string visit = desk.ActiveVisit.visit.visitId;
		desk.CloseVisit();
		Restore(Copy(desk.CaptureState()));
		Check(Ledger.Facts.Count == facts && Ledger.Find(KnownFact.You, singer.personId, FactAbout.CreditOwed)?.Thing == "Kept Quiet" &&
			desk.CaptureState().BandRoom.KnewAndHid.Count == 1, "all of it survives a save");
		Check(Moves(Open(desk.PendingVisits().First(v => v.visitId == visit))).Length == 0, "coming back doesn't restart the conversation");
	}
}
