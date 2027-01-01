using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

// ============================================================================================
// WHO ELSE KNOWS (SimTools/EncounterDirective.md slice 3): an act's manager, and the people who work for you.
//
//   Manager   sees what his act is up to and tells you, if he's not sore at you. Tell him something and he acts on it: he goes
//             to the member, or, when it's his own family that is being wronged, to them. What he learns about you moves his
//             rapport, so it turns up at the table.
//   Staff     your front desk sees who comes and goes; whoever ran the date sees who couldn't play. They tell you, and the
//             front desk either warns you that a writer is asking about a credit or lets it slip, by how loyal they are.
//
// Both tell you in confidence. Give the name away and that person tells you nothing more.
// ============================================================================================
public partial class PlayerDesk {
	private const float ManagerFamilyTrust = -0.10f, StaffSessionNotices = 0.35f;
	private const int LetItLieDays = 56, StoryTravelsDays = 56, LoyalStaff = 7, LooseStaff = 4;

	private static string ManagerId(ManagerRead m) => m == null ? null : KnownFact.Manager + ManagerKey(m);
	private static string StaffId(string name) => KnownFact.Staff + name;
	/// <summary>The manager is this member's own family. The relative was made with their surname.</summary>
	private static bool KinTo(ManagerRead m, Musician who) => m?.Kind == ManagerKind.Family && !string.IsNullOrWhiteSpace(who?.lastName) &&
		m.Name.EndsWith(" " + who.lastName.Trim(), StringComparison.OrdinalIgnoreCase);

	/// <summary>Something you did reaches the manager with this id, if that is who manages the act.</summary>
	private void FeltByManager(SimulatedArtist a, string id, RapportSourceKind kind, int points) {
		if (id?.StartsWith(KnownFact.Manager, StringComparison.Ordinal) != true || ManagerIdentity.Read(a, SceneDay) is not { } m || ManagerId(m) != id) return;
		AddRapport(a, kind, points, m);
	}

	private void Overheard(string name, string moment, MatterLines.Scene scene, string key) {
		if (BookerWords(moment, scene, key) is { } said) Note($"{name}: \"{said}\"");
	}

	// ---- being told ------------------------------------------------------------------------------------------

	/// <summary>They tell you, once per person and matter. News brings you a decision; the second to say it only backs up the first.</summary>
	private bool TellsYou(SimulatedArtist a, Musician subject, FactAbout about, FactRoute route, string id, string name, bool atSession = false) {
		if (Confided(subject.personId, about).Any(f => f.FromId == id)) return false;
		MemberRelation affair = about == FactAbout.Affair ? SecretOf(a, subject.personId, wronged: false) : null;
		Musician wronged = affair == null ? null : FindPerson(a, affair.secretAgainstPersonId);
		if (about == FactAbout.Affair && wronged == null) return false;
		bool news = YouKnow(subject.personId, about) == null;
		KnownFact told = about == FactAbout.Affair ? LearnAffair(a, subject, route, id, name) : LearnUsing(a, subject, route, id, name);
		told.AtSession = atSession;
		// Whoever tells you knows that you know.
		LearnYouKnew(a, id, subject.personId, about, FactRoute.Saw);
		if (news) Queue(a, subject, about == FactAbout.Affair ? BandVisitKind.AffairSecret : BandVisitKind.SubstanceRead,
			about == FactAbout.Affair ? StrainCause.Romance : StrainCause.Reliability, wronged, headline: $"{name} says something about {subject.firstName}.");
		else Overheard(name, (route == FactRoute.ToldByManager ? "manager." : "staff.") + (about == FactAbout.Affair ? "affair" : "confide"),
			new MatterLines.Scene(subject, wronged, null, name, Via: route, AtSession: atSession), $"{id}|{subject.personId}");
		return true;
	}

	/// <summary>One thing at a time: who is using, then who is seeing whom.</summary>
	private bool TellsYouSomething(SimulatedArtist a, FactRoute route, string id, string name, Func<Musician, bool> would, bool atSession = false) {
		foreach (Musician m in a.members.Where(m => m.isActive && IsUsing(m) && would(m)).OrderByDescending(m => m.substanceLoad).ThenBy(m => m.personId, StringComparer.Ordinal))
			if (TellsYou(a, m, FactAbout.Using, route, id, name, atSession)) return true;
		if (atSession) return false;   // nobody's affair shows from the console
		foreach (MemberRelation e in (a.relations ?? new()).Where(e => e.secret)) {
			Musician subject = a.members.FirstOrDefault(m => m.isActive && m.personId == e.Other(e.secretAgainstPersonId));
			Musician wronged = a.members.FirstOrDefault(m => m.isActive && m.personId == e.secretAgainstPersonId);
			// The wronged one's own family wouldn't come to you with it.
			if (subject != null && wronged != null && would(subject) && would(wronged) && TellsYou(a, subject, FactAbout.Affair, route, id, name)) return true;
		}
		return false;
	}

	/// <summary>You gave this person's name away. They say so once, about the one they were named to, and then tell you nothing.</summary>
	private bool GoneCold(string id, string name, string moment) {
		var burned = matters.Facts.Where(f => f.KnowerId == id && f.About == FactAbout.YouNamedThem).ToList();
		if (burned.Count == 0) return false;
		if (!burned.Any(f => f.Used) && Roster.SelectMany(a => a.members).FirstOrDefault(m => m.personId == burned[0].SubjectId) is { } over)
			Overheard(name, moment, new MatterLines.Scene(over, null, null, name), $"{id}|{over.personId}");
		foreach (KnownFact f in burned) f.Used = true;
		return true;
	}

	/// <summary>The visit that news brought opens with what they actually said.</summary>
	private void OpenWithWhoTold(BandRoomLive live) {
		BandRoomContext c = live.ctx;
		FactAbout about = c.visit.kind == BandVisitKind.AffairSecret ? FactAbout.Affair : FactAbout.Using;
		if (c.visit.kind is not (BandVisitKind.SubstanceRead or BandVisitKind.AffairSecret) || c.visit.said.Count > 0 || c.matterSource == null ||
			matters.Facts.FirstOrDefault(f => f.KnowerId == KnownFact.You && f.SubjectId == c.member.personId && f.About == about) is not
				{ Route: FactRoute.ToldByManager or FactRoute.ToldByStaff } told) return;
		SayMatter(live, (told.Route == FactRoute.ToldByManager ? "manager." : "staff.") + (about == FactAbout.Affair ? "affair" : "confide"),
			new MatterLines.Scene(c.member, c.other, null, told.FromName, Via: told.Route, AtSession: told.AtSession), speaker: told.FromName);
	}

	// ---- telling the manager ---------------------------------------------------------------------------------

	private void OfferTheirManager(BandRoomLive live, Musician subject, FactAbout about, List<BandOption> opts) {
		BandRoomContext c = live.ctx;
		if (ManagerIdentity.Read(c.artist, SceneDay) is not { } m || matters.Find(ManagerId(m), subject.personId, FactAbout.YouKnow, of: about) != null) return;
		Musician wronged = about == FactAbout.Affair ? c.other : null;
		string terms = KinTo(m, subject) ? $"{m.Name} is {subject.firstName}'s own family. It will be dealt with, and {subject.firstName} won't thank you."
			: KinTo(m, wronged) ? $"{m.Name} is {wronged.firstName}'s own family, and won't keep it from {wronged.firstName}."
			: $"{m.Name} will take it up with {subject.firstName}, who'll know it came from you.";
		opts.Add(new BandOption { matter = MatterMove.TellManager, sourceId = ManagerId(m), label = $"Ring {m.Name}, their manager", subLabel = terms });
	}

	private void TellTheirManager(BandRoomLive live, BandOption option) {
		BandRoomContext c = live.ctx;
		SimulatedArtist a = c.artist;
		Musician subject = c.member;
		ManagerRead m = ManagerIdentity.Read(a, SceneDay);
		FactAbout about = c.visit.kind == BandVisitKind.AffairSecret ? FactAbout.Affair : FactAbout.Using;
		Musician wronged = about == FactAbout.Affair ? c.other : null;
		bool own = KinTo(m, subject), ownWronged = !own && KinTo(m, wronged);   // family to both keeps it in the family
		c.visit.said.Add(option.matter);
		live.Say(RolodexSceneBeat.PlayerPitch, option.label, isPlayer: true);
		SayMatter(live, own ? "manager.told_own" : ownWronged ? "manager.told_wronged" : about == FactAbout.Affair ? "manager.told_affair" : "manager.told_using",
			new MatterLines.Scene(subject, wronged, null, m.Name, Via: FactRoute.ToldByManager, ManagerIsFamily: own || ownWronged), speaker: m.Name);
		LearnYouKnew(a, ManagerId(m), subject.personId, about, FactRoute.ToldByYou);   // and he acts on it: ProcessKnowers
		knewAndHid.Remove(about == FactAbout.Affair ? AffairKey(subject.personId, wronged?.personId ?? "") : SubstanceKey(subject.personId));
		AddRapport(a, RapportSourceKind.CameToHim, 1, m);
		live.Say(RolodexSceneBeat.RelationshipAftermath, ownWronged ? $"It's out of your hands now." : $"{m.Name} has it now. {subject.firstName} will hear about it.");
	}

	/// <summary>How hard it is to get somebody to dry out, with their manager behind you or not.</summary>
	private float ManagerPushes(SimulatedArtist a, Musician who) => ManagerIdentity.Read(a, SceneDay) is { } m &&
		matters.Find(ManagerId(m), who.personId, FactAbout.YouKnow, FactRoute.ToldByYou) != null ? KinTo(m, who) ? 0.6f : 0.9f : 1.5f;

	/// <summary>You did something about it, so whoever told you has nothing to hold against you.</summary>
	private void ManagerSeesYouAct(Musician who) {
		foreach (KnownFact f in matters.Facts.Where(f => f.SubjectId == who.personId && f.About == FactAbout.YouKnow && f.Of == FactAbout.Using &&
			f.KnowerId.StartsWith(KnownFact.Manager, StringComparison.Ordinal) && f.Route == FactRoute.Saw)) f.Used = true;
	}

	// ---- how it travels --------------------------------------------------------------------------------------

	/// <summary>Weekly, after the matters themselves: managers act on what they were told, and people tell you things.</summary>
	private void ProcessKnowers(int week) {
		foreach (SimulatedArtist a in Roster.ToList()) {
			if (ManagerIdentity.Read(a, SceneDay) is { } m) {
				ManagerActs(a, m);
				ManagerHearsAboutYou(a, m, week);
				float chance = ReadRapport(m)?.Level switch { RapportLevel.Close => .12f, RapportLevel.Warm => .09f, RapportLevel.Neutral => .05f, _ => 0f };
				if (HasSomethingToSay(a) && BandLife.Chance($"matter|manager|{a.artistId}|{week}", chance) && !GoneCold(ManagerId(m), m.Name, "manager.cold"))
					TellsYouSomething(a, FactRoute.ToldByManager, ManagerId(m), m.Name, who => !KinTo(m, who));
			}
			if (FrontDesk is { } desk && HasSomethingToSay(a) &&
				BandLife.Chance($"matter|desk|{a.artistId}|{week}", 0.02f + 0.006f * LoyaltyOf(desk)) && !GoneCold(StaffId(desk.Person.Name), desk.Person.Name, "staff.cold"))
				TellsYouSomething(a, FactRoute.ToldByStaff, StaffId(desk.Person.Name), desk.Person.Name, _ => true);
		}
	}

	private static bool HasSomethingToSay(SimulatedArtist a) => a.members.Any(m => m.isActive && IsUsing(m)) || a.relations?.Any(e => e.secret) == true;
	private OfficeEmployment FrontDesk => OfficeEmployee is { Paused: false, Person: not null } e && SceneDay >= e.StartDay ? e : null;
	private static int LoyaltyOf(OfficeEmployment e) => e.Person.Loyalty > 0 ? e.Person.Loyalty : 5;   // taken on before anybody rated it

	/// <summary>What he was told, he takes to the member. What he told you and you let lie, he holds against you.</summary>
	private void ManagerActs(SimulatedArtist a, ManagerRead m) {
		string id = ManagerId(m);
		foreach (KnownFact f in matters.Facts.Where(f => f.KnowerId == id && f.ArtistId == a.artistId && f.About == FactAbout.YouKnow && !f.Used).ToList()) {
			Musician subject = a.members.FirstOrDefault(x => x.personId == f.SubjectId && x.isActive);
			if (subject == null) { f.Used = true; continue; }
			if (f.Route == FactRoute.Saw) {
				if (f.Of != FactAbout.Using || SceneDay - f.Day < LetItLieDays) continue;
				f.Used = true;
				// Anything said to the member or a bandmate counts as doing something.
				if (matters.Facts.Any(o => o.SubjectId == f.SubjectId && o.About == FactAbout.YouKnow && o.Of == f.Of && a.members.Any(x => x.personId == o.KnowerId))) continue;
				AddRapport(a, RapportSourceKind.LetItLie, -1, m);
				Overheard(m.Name, "manager.waiting", new MatterLines.Scene(subject, null, null, m.Name, Via: FactRoute.ToldByManager), $"{id}|{subject.personId}");
				continue;
			}
			f.Used = true;
			MemberRelation affair = f.Of == FactAbout.Affair ? SecretOf(a, subject.personId, wronged: false) : null;
			if (f.Of == FactAbout.Affair && affair == null) continue;
			void Hears(Musician who) => matters.Learn(new KnownFact { About = FactAbout.YouKnow, Of = f.Of, ArtistId = a.artistId, SubjectId = subject.personId,
				KnowerId = who.personId, Route = FactRoute.ToldByManager, FromId = id, FromName = m.Name, Day = SceneDay });
			if (affair != null && FindPerson(a, affair.secretAgainstPersonId) is { } wronged && KinTo(m, wronged) && !KinTo(m, subject)) {
				Hears(wronged);   // so nobody asks you whether you knew
				BandLifeService.DiscoverAffair(a, affair, YearNow);
				continue;
			}
			Hears(subject);
			AddTrust(subject, KinTo(m, subject) ? ManagerFamilyTrust : PressedTrust);
			if (f.Of == FactAbout.Using && IsUsing(subject))
				Queue(a, subject, BandVisitKind.MatterConfront, StrainCause.Reliability, headline: $"{subject.firstName} has had {m.Name} on the telephone.");
		}
	}

	/// <summary>An act that caught you out tells its manager. Put it right first and there's nothing to tell.</summary>
	private void ManagerHearsAboutYou(SimulatedArtist a, ManagerRead m, int week) {
		string id = ManagerId(m);
		foreach (KnownFact f in matters.Facts.Where(f => f.KnowerId == KnownFact.You && f.About == FactAbout.CreditOwed && f.ArtistId == a.artistId && f.Used).ToList()) {
			Musician owed = a.members.FirstOrDefault(x => x.personId == f.SubjectId && x.isActive);
			if (owed == null || matters.Find(owed.personId, owed.personId, FactAbout.YouKnow, of: FactAbout.CreditOwed) is not { } found || found.Route == FactRoute.ToldByYou ||
				matters.Find(id, owed.personId, FactAbout.CreditOwed) != null || !BandLife.Chance($"matter|manager|credit|{owed.personId}|{week}", KinTo(m, owed) ? .6f : .3f)) continue;
			matters.Learn(new KnownFact { About = FactAbout.CreditOwed, ArtistId = a.artistId, SubjectId = owed.personId, KnowerId = id, Route = FactRoute.ToldByBandmate,
				FromId = owed.personId, FromName = owed.firstName, ThingId = f.ThingId, Thing = f.Thing, Day = SceneDay });
			AddRapport(a, RapportSourceKind.ShortedACredit, KinTo(m, owed) ? -2 : -1, m);
			Overheard(m.Name, "manager.credit", new MatterLines.Scene(owed, null, null, m.Name, Thing: f.Thing, Via: FactRoute.ToldByManager), $"{id}|{owed.personId}");
		}
		var stories = (scoutingKnowledge.Approaches ?? new()).Where(x => x.ArtistId == a.artistId).SelectMany(x => x.Steps ?? new())
			.Where(s => s is { Bluffed: true, BluffOwnedUp: false, BluffFoundOutDay: { } day } && day < SceneDay && SceneDay - day <= StoryTravelsDays).ToList();
		foreach (ScoutingApproachStep s in stories) {
			if (RapportLedger.Any(e => e.Key == ManagerKey(m) && e.ArtistId == a.artistId && e.Kind == RapportSourceKind.ToldAStory && e.Day >= s.BluffFoundOutDay) ||
				!BandLife.Chance($"matter|manager|bluff|{a.artistId}|{s.Kind}|{s.RaisedDay}|{week}", .25f) || ToldTo(a, s) is not { } heard) continue;
			AddRapport(a, RapportSourceKind.ToldAStory, -1, m);
			Overheard(m.Name, "manager.bluff", new MatterLines.Scene(heard, null, null, m.Name, Via: FactRoute.ToldByManager), $"{id}|{a.artistId}");
		}
	}

	/// <summary>A writer you passed over asks at your front desk. True: they were told there.</summary>
	private bool AskedAtTheFrontDesk(SimulatedArtist a, Musician owed, KnownFact credit, int week) {
		if (FrontDesk is not { } desk || matters.Find(StaffId(desk.Person.Name), owed.personId, FactAbout.CreditOwed) != null ||
			!BandLife.Chance($"matter|desk|credit|{owed.personId}|{week}", 0.20f)) return false;
		string name = desk.Person.Name, id = StaffId(name);
		matters.Learn(new KnownFact { About = FactAbout.CreditOwed, ArtistId = a.artistId, SubjectId = owed.personId, KnowerId = id, Route = FactRoute.Saw,
			ThingId = credit.ThingId, Thing = credit.Thing, Day = SceneDay });
		if (LoyaltyOf(desk) <= LooseStaff) return true;
		// Somebody you gave away before says nothing to you either way.
		if (LoyaltyOf(desk) < LoyalStaff || GoneCold(id, name, "staff.cold")) return false;
		Overheard(name, "staff.credit", new MatterLines.Scene(owed, null, null, name, Thing: credit.Thing, Via: FactRoute.ToldByStaff), $"{id}|{owed.personId}");
		Queue(a, owed, BandVisitKind.MatterConfront, StrainCause.CreditAndMoney, FindPerson(a, credit.OtherId),
			fill: v => { v.matter = FactAbout.CreditOwed; v.youWent = true; });
		return false;
	}

	/// <summary>Whoever of yours ran the date saw who couldn't play.</summary>
	private void NoticedAtSession(SimulatedArtist a, string name, IReadOnlyCollection<string> present, string key) {
		if (a == null || name == null || a.labelId != Label?.labelId || !a.members.Any(m => m.isActive && IsUsing(m) && present.Contains(m.personId)) ||
			!BandLife.Chance($"matter|session|{name}|{key}", StaffSessionNotices) || GoneCold(StaffId(name), name, "staff.cold")) return;
		TellsYouSomething(a, FactRoute.ToldByStaff, StaffId(name), name, m => present.Contains(m.personId), atSession: true);
	}
}
