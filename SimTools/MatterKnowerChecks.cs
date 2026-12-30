using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// The act's manager and your own staff as people who know things (SimTools/EncounterDirective.md slice 3), on the same band as
/// MatterChecks. Run as MatterChecks is, with --matter-knowers-check. Prints MATTER_KNOWERS_PASS, or throws MATTER_CHECK_FAIL.
/// </summary>
public static partial class MatterChecks {
	private static ManagerRead Mgr => ManagerIdentity.Read(act, desk.SceneDay);
	private static string MgrId => KnownFact.Manager + PlayerDesk.ManagerKey(Mgr);
	private static List<ManagerRapportEntry> Felt(RapportSourceKind kind) => desk.ReadRapport(act)?.Entries.Where(e => e.Kind == kind).ToList() ?? new();
	private const string DeskName = "June Parker";
	private static readonly string DeskId = KnownFact.Staff + DeskName;
	private static BandVisit Read => Pending(drummer, BandVisitKind.SubstanceRead);

	public static void RunKnowers() {
		BandLife.Switches saved = BandLife.CaptureSwitches();
		try {
			BandLife.ConfigureForProbe(cowritingOn: true, axesOn: true, observeOn: false, scope: LineupChurnScope.Roster);
			// A band whose keyed draw would give a teenager's relative the job, so the family cases can be played.
			SetUp(a => BandLife.Unit($"manager-identity|{a.artistId}|family") < ManagerIdentity.FamilyShare);
			KnowerWords();
			TheManagerTellsYou();
			YouRingTheManager();
			FamilyManagers();
			YouNameTheManager();
			YouSitOnIt();
			TheFrontDesk();
			AtTheSession();
			TheDeskAndTheCredit();
			WhatTheManagerHears();
			KnowersSaved();
		} finally { BandLife.RestoreSwitches(saved); }
		GD.Print($"MATTER_KNOWERS_PASS checks={checks}");
	}

	private static void KnowerWords() {
		var errors = MatterLines.Lint();
		Check(errors.Count == 0, "the new lines lint clean " + string.Join("; ", errors));
		Fresh(load: 0.7f);
		singer.partner = new MusicianPartner { name = "Pat", state = PartnerState.Married, sinceYear = 1958 };
		foreach (FactRoute via in new[] { FactRoute.ToldByBooker, FactRoute.ToldByManager, FactRoute.ToldByStaff })
			foreach (string moment in new[] { "hurt.named", "owner.named_booker", "affair.named_booker", "owner.came", "fork.hold", "owner.came_manager", "credit.went", "credit.came",
					"manager.confide", "manager.affair", "manager.told_using", "manager.told_own", "manager.told_affair", "manager.told_wronged", "manager.cold", "manager.waiting", "manager.credit", "manager.bluff",
					"staff.confide", "staff.affair", "staff.credit", "staff.cold" }) {
				var ring = new List<string>();
				for (int i = 0; i < 6; i++) {   // six times over, so the ring has worn through the best lines
					var lines = MatterLines.Say(moment, new MatterLines.Scene(drummer, singer, drummer, "Sal", SourceIsBooker: true, BookerNamed: true, Thing: "Blue", Via: via), ring, 48, "probe" + i);
					if (lines == null || lines.Count == 0 || lines.Any(l => l.Text.Contains('{'))) Check(false, $"{moment} has clean words");
					if (via != FactRoute.ToldByBooker && lines.Any(l => l.Text.Contains("the bar") || l.Text.Contains("friendly room"))) Check(false, $"{moment} puts {via} behind a bar");
				}
			}
		Check(true, "every moment has clean words for a booker, a manager and staff");
	}

	/// <summary>The same band with an ordinary manager, nobody's relative.</summary>
	private static void Managed(float load = 0.5f, ManagerArchetype kind = ManagerArchetype.Visionary, string name = "Morris Vane") {
		Fresh(load);
		act.manager = kind; act.managerName = name;
		if (Mgr == null || Mgr.Kind == ManagerKind.Family) Check(false, "the fixture manager is nobody's family: " + Mgr?.Title);
	}

	/// <summary>A manager who is this member's own family.</summary>
	private static bool ManagedByFamilyOf(Musician who, float load = 0.5f) {
		Fresh(load);
		act.manager = ManagerArchetype.LocalHustler; act.managerName = "Lou Tate";
		foreach (Musician m in act.members) m.birthYear = 1930;
		who.birthYear = TimeManager.Instance.CurrentDate.year - 18;
		foreach (Musician m in act.members) if (m.lastName == "Quillfeather") m.lastName = "Reese";
		who.lastName = "Quillfeather";
		return Mgr?.Kind == ManagerKind.Family && Mgr.Name.EndsWith("Quillfeather");
	}

	private static SecretarySaveData Secretary => (SecretarySaveData)typeof(PlayerDesk).GetField("secretary", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(desk);
	private static void Hire(int loyalty) {
		Secretary.Employee = new OfficeEmployment { StartDay = desk.SceneDay, Person = new OfficeApplicant { Id = "probe", Name = DeskName, Shift = OfficeShift.FullWeek, Loyalty = loyalty } };
	}

	private static void TheManagerTellsYou() {
		Managed();
		Weeks(() => Read != null, 400);
		Check(Read != null && Ledger.Find(KnownFact.You, drummer.personId, FactAbout.Using)?.Route == FactRoute.ToldByManager, "their manager comes to you about the drummer");
		var live = Open(Read);
		Show("Their manager says something about the drummer", live);
		Check(live.transcript.Any(l => l.speaker == Mgr.Name) && !Moves(live).Contains(MatterMove.TellManager), "the manager says it, and there's no ringing somebody who already knows");

		Managed();
		Call("AddRapport", act, RapportSourceKind.TalksBrokeDown, -4, Mgr);
		Weeks(() => Read != null, 200);
		Check(Read == null, "a manager who is sore at you doesn't mention it");

		Managed(load: 0f);
		Weeks(() => Ledger.Facts.Count > 0, 100);
		Check(Ledger.Facts.Count == 0, "with nothing wrong, nobody says anything");
	}

	private static void YouRingTheManager() {
		Managed();
		BookerSpeaks();
		var live = Open(Read);
		Check(desk.VisitOptions(live).Single(o => o.matter == MatterMove.TellManager).label.Contains(Mgr.Name), "you can ring the manager");
		Play(live, MatterMove.TellManager);
		Show("You ring the manager", live);
		Check(!Moves(live).Contains(MatterMove.TellManager) && Felt(RapportSourceKind.CameToHim).Count == 1, "once, and it counts with them");
		Check((float)Call("ManagerPushes", act, drummer) < 1f, "with the manager behind you, the drummer is likelier to go and dry out");
		desk.CloseVisit();
		float trust = desk.TrustOf(drummer.personId);
		Call("ProcessMatters", 9000);
		Check(Confront != null && desk.TrustOf(drummer.personId) < trust, "and the drummer comes to see you about it");
		live = Open(Confront);
		Show("The drummer has heard from the manager", live);
		Check(!Moves(live).Contains(MatterMove.Deny) && !live.transcript.Any(l => l.text.Contains("somebody")), "there's no denying a call you made, and no bandmate is blamed for it");
		Check(Moves(live).Contains(MatterMove.NameSource), "you can still say who told you");
	}

	private static void FamilyManagers() {
		Check(ManagedByFamilyOf(drummer), "the drummer's family manages the band");
		Weeks(() => Read != null, 200);
		Check(Read == null, "the drummer's family doesn't come to you about their own");
		BookerSpeaks();
		var live = Open(Read);
		Check(desk.VisitOptions(live).Single(o => o.matter == MatterMove.TellManager).subLabel.Contains("own family"), "the button says whose family it is");
		Play(live, MatterMove.TellManager);
		Show("You ring the drummer's own family", live);
		desk.CloseVisit();
		float trust = desk.TrustOf(drummer.personId);
		Call("ProcessMatters", 9000);
		Check(desk.TrustOf(drummer.personId) < trust - 0.08f, "and the drummer takes that harder");

		Check(ManagedByFamilyOf(singer, load: 0f), "the same manager, the singer's family");
		singer.partner = new MusicianPartner { name = "Pat", state = PartnerState.Married, sinceYear = 1958 };
		affair = BandLifeService.Edge(act, drummer, singer);
		affair.secret = true; affair.secretAgainstPersonId = singer.personId;
		BookerSpeaks();
		live = Open(Pending(drummer, BandVisitKind.AffairSecret));
		Play(live, MatterMove.TellManager);
		Show("You tell the singer's family about the affair", live);
		Check(live.transcript.Any(l => l.text.Contains("said goodbye")), "whose family it is decides what they say");
		desk.CloseVisit();
		Call("ProcessMatters", 9000);
		Check(!affair.secret && Pending(singer, BandVisitKind.AffairDiscovered) != null, "they tell the singer, and it's out");
		Check(Moves(Open(Pending(singer, BandVisitKind.AffairDiscovered))).Length == 0, "nobody asks whether you knew: the family said where it came from");
	}

	private static void YouNameTheManager() {
		Managed();
		Check((bool)Call("TellsYou", act, drummer, FactAbout.Using, FactRoute.ToldByManager, MgrId, Mgr.Name, false), "the manager tells you");
		BookerSpeaks();
		var live = Open(SingerComesIn());
		var names = desk.VisitOptions(live).Where(o => o.matter == MatterMove.NameSource).ToList();
		Check(names.Count == 2 && names.Any(o => o.sourceId == MgrId) && names.Any(o => o.sourceId == room.Id), "two people told you, and you choose whose name to give");
		desk.ChooseBandVerb(live, names.First(o => o.sourceId == MgrId), out _);
		Show("You give the singer the manager's name", live);
		desk.CloseVisit();
		Weeks(() => Confront != null);
		Check(Ledger.Find(MgrId, drummer.personId, FactAbout.YouNamedThem) != null && Felt(RapportSourceKind.NamedHim).Count == 1, "it gets back to the manager, who remembers it");
		Show("The drummer knows who talked", Open(Confront));
		desk.CloseVisit();
		Check(desk.ReadRapport(act).Level <= RapportLevel.Cool && PlayerDesk.RapportTableLine(desk.ReadRapport(act), Mgr) is { } line && line.Contains(':'), "and says so at the table: " + PlayerDesk.RapportTableLine(desk.ReadRapport(act), Mgr));
		Check(BookerSpeaks()?.Contains("my name") != true, "the booker you didn't name has nothing to complain of");
	}

	private static void YouSitOnIt() {
		Managed();
		Call("TellsYou", act, drummer, FactAbout.Using, FactRoute.ToldByManager, MgrId, Mgr.Name, false);
		Call("ManagerActs", act, Mgr);
		Check(Felt(RapportSourceKind.LetItLie).Count == 0, "the manager gives you time");
		Ledger.Find(MgrId, drummer.personId, FactAbout.YouKnow).Day -= 60;
		Call("ManagerActs", act, Mgr); Call("ManagerActs", act, Mgr);
		Check(Felt(RapportSourceKind.LetItLie).Count == 1, "and holds it against you, once, if you do nothing");

		Managed();
		Call("TellsYou", act, drummer, FactAbout.Using, FactRoute.ToldByManager, MgrId, Mgr.Name, false);
		Play(Open(SingerComesIn()), MatterMove.Tell);
		Ledger.Find(MgrId, drummer.personId, FactAbout.YouKnow).Day -= 60;
		Call("ManagerActs", act, Mgr);
		Check(Felt(RapportSourceKind.LetItLie).Count == 0, "saying something to a bandmate counts as doing something");
	}

	private static void TheFrontDesk() {
		Fresh(); act.manager = ManagerArchetype.None;
		Weeks(() => Read != null, 200);
		Check(Read == null, "with no manager and nobody at the desk, nobody tells you");
		Hire(8);
		Weeks(() => Read != null, 400);
		Check(Read != null, "your front desk tells you");
		var live = Open(Read);
		Show("The front desk says something", live);
		Check(live.transcript.Any(l => l.speaker == DeskName) && !Moves(live).Contains(MatterMove.TellManager), "in their own words, and there's no manager to ring");
		Play(live, MatterMove.GoToThem);
		desk.ChooseBandVerb(desk.ActiveVisit, desk.VisitOptions(desk.ActiveVisit).First(o => o.sourceId == DeskId), out _);
		desk.CloseVisit();
		Check((bool)Call("GoneCold", DeskId, DeskName, "staff.cold"), "name them, and they tell you nothing more");
		Fresh(); act.manager = ManagerArchetype.None; Hire(8);
		Secretary.Employee.Paused = true;
		Weeks(() => Read != null, 200);
		Check(Read == null, "somebody off the payroll tells you nothing");
	}

	private static void AtTheSession() {
		Fresh(); act.manager = ManagerArchetype.None;
		var others = act.members.Where(m => m.isActive && m != drummer).Select(m => m.personId).ToList();
		for (int i = 0; i < 40; i++) Call("NoticedAtSession", act, "Walter Bell", others, "away" + i);
		Check(Read == null, "nobody at the session saw a drummer who wasn't there");
		int dates = 0;
		while (Read == null && dates < 40) Call("NoticedAtSession", act, "Walter Bell", others.Append(drummer.personId).ToList(), "date" + dates++);
		Check(Read != null, $"whoever ran the date tells you (date {dates})");
		var live = Open(Read);
		Show("The one who ran the date says something", live);
		Check(live.transcript.Any(l => l.speaker == "Walter Bell" && l.text.Contains("tape")), "and says where they saw it");
	}

	/// <summary>The singer was promised a song, and somebody else's was cut.</summary>
	private static void Shorted(int loyalty) {
		Fresh(load: 0f); act.manager = ManagerArchetype.None;
		Hire(loyalty);
		Promise(singer);
		desk.SettlePromisedCredit(act, Song("k1", "Paper Moon Road", drummer));
	}

	private static void TheDeskAndTheCredit() {
		BandVisit Credit() => Pending(singer, BandVisitKind.MatterConfront);
		// The other writer may mention it first; only the desk is on trial here, so ask it directly.
		int Asked(int from) { for (int w = from; w < from + 80; w++) { if ((bool)Call("AskedAtTheFrontDesk", act, singer, Ledger.Find(KnownFact.You, singer.personId, FactAbout.CreditOwed), w)) return 1; if (Credit() != null) return 2; } return 0; }
		Shorted(9);
		Check(Asked(9000) == 2 && Credit().youWent, "a loyal front desk warns you the singer is asking");
		var live = Open(Credit());
		Check(Moves(live).SequenceEqual(new[] { MatterMove.Tell, MatterMove.SayNothing }), "and you can go and say it first");
		float trust = desk.TrustOf(singer.personId);
		Play(live, MatterMove.Tell);
		Show("The front desk warned you, so you go first", live);
		Check(trust - desk.TrustOf(singer.personId) < 0.05f, "which costs little");
		Shorted(6);
		Check(Asked(9000) == 0, "an ordinary one says they don't know, and leaves it");
		Shorted(3);
		Check(Asked(9000) == 1, "a careless one tells the singer");

		Shorted(3);
		int slips = 0;
		for (int i = 0; i < 30 && slips == 0; i++) {
			Shorted(3);
			for (int w = 0; w < 80 && Credit() == null; w++) Call("ProcessMatters", 9000 + i * 100 + w);
			if (Ledger.Find(singer.personId, singer.personId, FactAbout.YouKnow, of: FactAbout.CreditOwed)?.Route == FactRoute.ToldByStaff) slips++;
		}
		Check(slips == 1, "and the singer comes to you with it");
		live = Open(Credit());
		Show("The front desk let it slip", live);
		Check(live.transcript.Any(l => l.text.Contains("June")) && Moves(live).SequenceEqual(new[] { MatterMove.OwnUp, MatterMove.Deny }), "saying who told them");
	}

	private static void WhatTheManagerHears() {
		void Found(FactRoute route) {
			Managed(load: 0f);
			Promise(singer);
			desk.SettlePromisedCredit(act, Song("k2", "Nickel Wine", drummer));
			Call("LearnYouKnew", act, singer.personId, singer.personId, FactAbout.CreditOwed, route);
			Ledger.Find(KnownFact.You, singer.personId, FactAbout.CreditOwed).Used = true;
		}
		void Hears() { for (int w = 0; w < 60; w++) Call("ManagerHearsAboutYou", act, Mgr, 9000 + w); }
		Found(FactRoute.Saw); Hears();
		Check(Felt(RapportSourceKind.ShortedACredit).Count == 1, "a singer who caught you out tells the manager, once");
		Found(FactRoute.ToldByYou); Hears();
		Check(Felt(RapportSourceKind.ShortedACredit).Count == 0, "one who heard it from you doesn't");
		Found(FactRoute.Saw); Ledger.Close(singer.personId, FactAbout.CreditOwed); Hears();
		Check(Felt(RapportSourceKind.ShortedACredit).Count == 0, "nor does one you've squared it with");

		foreach (bool owned in new[] { false, true }) {
			WithLie(CourtshipObjection.Cheated, comesOut: true);
			act.manager = ManagerArchetype.Visionary; act.managerName = "Morris Vane";
			lie.BluffFoundOutDay = desk.SceneDay - 1; lie.BluffOwnedUp = owned;
			Hears();
			Check(Felt(RapportSourceKind.ToldAStory).Count == (owned ? 0 : 1), owned ? "a story you owned up to stays between you" : "a story that came apart reaches the manager, once");
		}
	}

	private static void KnowersSaved() {
		Managed();
		Call("TellsYou", act, drummer, FactAbout.Using, FactRoute.ToldByManager, MgrId, Mgr.Name, false);
		Play(Open(Read), MatterMove.GoToThem);
		desk.CloseVisit();
		int facts = Ledger.Facts.Count;
		string id = MgrId;
		Restore(Copy(desk.CaptureState()));
		Check(Ledger.Facts.Count == facts && Ledger.Knows(id, drummer.personId, FactAbout.YouKnow), "who told you, and what they know, survive a save");
	}
}
