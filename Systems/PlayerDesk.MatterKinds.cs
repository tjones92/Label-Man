using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

// ============================================================================================
// THE OTHER MATTERS (SimTools/EncounterDirective.md slice 3): a secret affair, a credit you owed somebody, and a story you
// told to get an act signed. Same ledger and same moves as "someone is using" (PlayerDesk.Matters.cs).
//
//   Affair      subject: the one having it.   Hurt: the bandmate whose husband, wife or steady it is.
//   CreditOwed  subject: the one you owed.    You did it, so you always know; they find out by a real route.
//   Bluff       subject: the one you told.    Whether it is ever found out was drawn when you told it (BluffWillBeFoundOut).
// ============================================================================================
public partial class PlayerDesk {
	private const float CreditFoundTrust = -0.10f, CreditHidTrust = -0.10f, LabelSlipTrust = -0.06f, LieFoundTrust = -0.12f;
	private const float BluffSurfacesPerWeek = 0.15f, CreditTalkPerWeek = 0.12f;

	private static MemberRelation SecretOf(SimulatedArtist a, string personId, bool wronged) => a?.relations?.FirstOrDefault(e =>
		e.secret && e.Involves(personId) && (e.secretAgainstPersonId == personId) == wronged);
	private static string CreditKey(string personId) => "credit|" + personId;
	private KnownFact YouKnow(string subjectId, FactAbout about) => matters.Find(KnownFact.You, subjectId, about);
	/// <summary>Whether this person already knows that you knew.</summary>
	private KnownFact KnowsYouKnew(string personId, string subjectId, FactAbout about) => matters.Find(personId, subjectId, FactAbout.YouKnow, of: about);

	private KnownFact LearnAffair(SimulatedArtist a, Musician subject, FactRoute route, string fromId = null, string fromName = null) {
		if (SecretOf(a, subject.personId, wronged: false) is not { } affair) return null;
		return matters.Learn(new KnownFact { About = FactAbout.Affair, ArtistId = a.artistId, SubjectId = subject.personId, KnowerId = KnownFact.You,
			OtherId = affair.secretAgainstPersonId, Route = route, FromId = fromId, FromName = fromName, Day = SceneDay });
	}

	private void LearnYouKnew(SimulatedArtist a, string knowerId, string subjectId, FactAbout of, FactRoute route) =>
		matters.Learn(new KnownFact { About = FactAbout.YouKnow, Of = of, ArtistId = a.artistId, SubjectId = subjectId, KnowerId = knowerId, Route = route, Day = SceneDay });

	// ---- a credit you owed -----------------------------------------------------------------------------------

	/// <summary>An original has been cut. A promised song that carries their name is kept; one that doesn't passes them over, and
	/// the promise still stands. A finished song's writers are fixed, so this is settled here and not when it is credited.</summary>
	internal void SettlePromisedCredit(SimulatedArtist a, SongComposition song) {
		if (a == null || song == null || song.originArtistId != a.artistId) return;
		var credited = song.credits.Where(c => c.writerType == WriterEntityType.Musician && c.writerId != null).Select(c => c.writerId).ToList();
		if (credited.Count == 0) return;
		foreach (KnownFact f in matters.Facts.Where(f => f.About == FactAbout.CreditOwed && f.KnowerId == KnownFact.You && f.ArtistId == a.artistId &&
			f.Route == FactRoute.YouDid).ToList()) {
			if (credited.Contains(f.SubjectId)) {
				matters.Close(f.SubjectId, FactAbout.CreditOwed);
				foreach (BandVisit v in bandVisits.Where(v => PendingCreditTalk(v, f.SubjectId))) v.resolved = true;   // they got their song
			}
			else if (f.ThingId == null) { f.ThingId = song.songId; f.Thing = song.title; f.OtherId = credited[0]; }
		}
		if (!promisedCredit.TryGetValue(a.artistId, out string promised)) return;
		if (credited.Contains(promised)) { promisedCredit.Remove(a.artistId); keptCredit[promised] = song.songId; }
		else PassOver(a, promised, credited[0], song);
	}

	private static bool PendingCreditTalk(BandVisit v, string personId) =>
		!v.resolved && v.kind == BandVisitKind.MatterConfront && v.matter == FactAbout.CreditOwed && v.personId == personId;

	/// <summary>Makes room for a new slight when the last one has already been had out. False: it is still in the air.</summary>
	private bool NewSlight(string personId) {
		if (bandVisits.Any(v => PendingCreditTalk(v, personId))) return false;
		if (YouKnow(personId, FactAbout.CreditOwed) is { } old && (old.Used || KnowsYouKnew(personId, personId, FactAbout.CreditOwed) != null)) matters.Close(personId, FactAbout.CreditOwed);
		return true;
	}

	private void PassOver(SimulatedArtist a, string personId, string otherId, SongComposition song) {
		if (!NewSlight(personId)) return;
		KnownFact f = matters.Learn(new KnownFact { About = FactAbout.CreditOwed, ArtistId = a.artistId, SubjectId = personId, KnowerId = KnownFact.You,
			OtherId = otherId, Route = FactRoute.YouDid, Day = SceneDay });
		if (f.ThingId == null && song != null) { f.ThingId = song.songId; f.Thing = song.title; f.OtherId = otherId; }
	}

	/// <summary>Your initials were on a proof with a writer missing, and the copies came in that way.</summary>
	private void NoteLeftOffLabel(OfficeLabelProof proof) {
		if (!proof.SignedMinute.HasValue) return;
		SimulatedArtist a = ArtistManager.Instance?.GetArtist(FindReleasedRecord(proof.RecordId)?.baseRecord?.artistId ??
			planned.FirstOrDefault(p => p.Master?.Record?.recordId == proof.RecordId)?.Master.Record.artistId);
		if (a == null || a.labelId != Label?.labelId) return;
		Musician Named(string name) => a.members.FirstOrDefault(m => m.isActive && m.FullName == name);
		foreach (string name in (proof.WriterCredit ?? "").Split(", ", StringSplitOptions.RemoveEmptyEntries).Where(n => n != proof.PrintedCredit))
			if (Named(name) is { } missing && NewSlight(missing.personId))
				matters.Learn(new KnownFact { About = FactAbout.CreditOwed, ArtistId = a.artistId, SubjectId = missing.personId, KnowerId = KnownFact.You,
					OtherId = Named(proof.PrintedCredit)?.personId, Route = FactRoute.LeftOffLabel, ThingId = proof.Id, Thing = proof.BTitle, Day = SceneDay });
	}

	// ---- a story you told ------------------------------------------------------------------------------------

	private IEnumerable<ScoutingApproachStep> LandedLies(SimulatedArtist a) => scoutingKnowledge.Approaches?.Where(x => x.ArtistId == a.artistId)
		.SelectMany(x => x.Steps ?? new()).Where(s => s != null && s.Bluffed && s.Done && s.DoneDay < SceneDay && s.BluffFoundOutDay == null) ??
		Enumerable.Empty<ScoutingApproachStep>();

	/// <summary>Who you told it to: the one holding out, or whoever speaks for the band.</summary>
	private static Musician ToldTo(SimulatedArtist a, ScoutingApproachStep s) => s.PersonId != null
		? a.members.FirstOrDefault(m => m.personId == s.PersonId && m.isActive)
		: a.members.FirstOrDefault(m => m.isActive && m.isBandLeader) ?? a.members.FirstOrDefault(m => m.isActive);

	/// <summary>A story this member still believes. One that has since come true is nothing to own up to.</summary>
	private ScoutingApproachStep StandingLie(SimulatedArtist a, Musician m) => LandedLies(a).Where(s => ToldTo(a, s) == m && GroundedAnswer(s, a).Why != null)
		.OrderBy(s => s.DoneDay).FirstOrDefault();

	/// <summary>A booker who has had the act in says they've been asking about you: only when it is really coming out.</summary>
	private string BookerWarns(SceneRoomProfile room, SimulatedArtist act) {
		if (YouKnow(act.artistId, FactAbout.Bluff) != null || !LandedLies(act).Any(s => s.BluffWillBeFoundOut ?? BluffDiscoveryDraw(act, s))) return null;
		Musician speaker = act.members.FirstOrDefault(m => m.isActive);
		if (speaker == null || LocalSceneRoomService.ShowsAt(room.Id, act.artistId) == 0) return null;
		string said = BookerWords("booker.asking", new MatterLines.Scene(speaker, null, null, room.ContactName), $"{room.Id}|{act.artistId}");
		if (said != null) matters.Learn(new KnownFact { About = FactAbout.Bluff, ArtistId = act.artistId, SubjectId = act.artistId, KnowerId = KnownFact.You,
			Route = FactRoute.ToldByBooker, FromId = room.Id, FromName = room.ContactName, Day = SceneDay });
		return said;
	}

	/// <summary>Who warned you that this act has been asking, or null.</summary>
	public string WarnedAbout(string artistId) => YouKnow(artistId, FactAbout.Bluff)?.FromName;

	// ---- the booker on an affair -----------------------------------------------------------------------------

	private string BookerOnAffair(SceneRoomProfile room, SimulatedArtist act) {
		MemberRelation affair = act.relations?.FirstOrDefault(e => e.secret);
		Musician subject = affair == null ? null : act.members.FirstOrDefault(m => m.isActive && m.personId == affair.Other(affair.secretAgainstPersonId));
		Musician wronged = affair == null ? null : act.members.FirstOrDefault(m => m.isActive && m.personId == affair.secretAgainstPersonId);
		if (subject == null || wronged == null || matters.Find(KnownFact.You, subject.personId, FactAbout.Affair, FactRoute.ToldByBooker)?.FromId == room.Id) return null;
		string said = BookerWords("booker.affair", new MatterLines.Scene(subject, wronged, null, room.ContactName), $"{room.Id}|{subject.personId}");
		if (said == null) return null;
		bool news = YouKnow(subject.personId, FactAbout.Affair) == null;
		LearnAffair(act, subject, FactRoute.ToldByBooker, room.Id, room.ContactName);
		if (news) Queue(act, subject, BandVisitKind.AffairSecret, StrainCause.Romance, wronged, headline: $"{room.ContactName} says something about {subject.firstName}.");
		return said;
	}

	// ---- the scenes ------------------------------------------------------------------------------------------

	private static bool TheirOwnVisit(BandVisitKind k) => k is BandVisitKind.Grievance or BandVisitKind.Ultimatum or BandVisitKind.Request or BandVisitKind.FirstHit;

	/// <summary>Which of these matters this conversation can turn to, or null. At most one, the heaviest first.</summary>
	private FactAbout? FindOtherMatter(BandRoomContext c) {
		SimulatedArtist a = c.artist;
		Musician m = c.member;
		if (m == null || !a.members.Contains(m) || MatterSubject(c) != null) return null;
		if (c.visit.kind == BandVisitKind.AffairDiscovered)
			return c.other != null && YouKnow(c.other.personId, FactAbout.Affair) != null && KnowsYouKnew(m.personId, c.other.personId, FactAbout.Affair) == null
				? FactAbout.Affair : null;
		if (!TheirOwnVisit(c.visit.kind)) return null;
		if (SecretOf(a, m.personId, wronged: true) is { } affair && YouKnow(affair.Other(m.personId), FactAbout.Affair) != null &&
			FindPerson(a, affair.Other(m.personId)) != null) return FactAbout.Affair;
		if (YouKnow(m.personId, FactAbout.CreditOwed) is { ThingId: not null } && KnowsYouKnew(m.personId, m.personId, FactAbout.CreditOwed) == null) return FactAbout.CreditOwed;
		return StandingLie(a, m) != null ? FactAbout.Bluff : null;
	}

	/// <summary>The matter this visit is about, when it isn't the using one.</summary>
	private static FactAbout? OtherMatter(BandVisit v) => v.matter == FactAbout.Using ? null : v.matter;

	private MatterLines.Scene OtherScene(BandRoomContext c) {
		SimulatedArtist a = c.artist;
		Musician m = c.member;
		switch (OtherMatter(c.visit)) {
			case FactAbout.Affair: {
				bool withSubject = c.visit.kind == BandVisitKind.MatterConfront;
				Musician wronged = withSubject ? c.other : m;
				Musician subject = withSubject ? m : c.visit.kind == BandVisitKind.AffairDiscovered ? c.other
					: FindPerson(a, SecretOf(a, m.personId, wronged: true)?.Other(m.personId)) ?? c.other;
				if (subject == null) return null;
				var source = Confided(subject.personId, FactAbout.Affair).FirstOrDefault();
				return new MatterLines.Scene(subject, wronged, m, source?.FromName, SourceIsBooker: source != null, Via: source?.Route ?? FactRoute.ToldByBooker);
			}
			case FactAbout.CreditOwed: {
				var owed = YouKnow(m.personId, FactAbout.CreditOwed);
				if (owed == null) return null;
				var found = KnowsYouKnew(m.personId, m.personId, FactAbout.CreditOwed);
				return new MatterLines.Scene(m, FindPerson(a, owed.OtherId), m, found?.FromName, Thing: owed.Thing, LeftOffLabel: owed.Route == FactRoute.LeftOffLabel,
					ToldByMember: found?.Route == FactRoute.ToldByBandmate, ToldByStaff: found?.Route == FactRoute.ToldByStaff, Via: FactRoute.ToldByStaff);
			}
			case FactAbout.Bluff:
				return new MatterLines.Scene(m, null, m, WarnedAbout(a.artistId), Lie: c.visit.lie != CourtshipObjection.None ? c.visit.lie : StandingLie(a, m)?.Objection ?? CourtshipObjection.None);
			default: return null;
		}
	}

	/// <summary>Opens one of these matters, after the visit's own opening. True when the visit is about one.</summary>
	private bool OpenOtherMatter(BandRoomLive live) {
		BandRoomContext c = live.ctx;
		BandVisit v = c.visit;
		if (v.kind == BandVisitKind.AffairSecret) {
			if (YouKnow(c.member.personId, FactAbout.Affair) == null) LearnAffair(c.artist, c.member, FactRoute.Saw);
			return true;
		}
		if (v.kind != BandVisitKind.MatterConfront && v.said.Count == 0) v.matter = FindOtherMatter(c) ?? FactAbout.Using;
		if (OtherMatter(v) is not { } about || OtherScene(c) is not { } scene) return false;
		bool opening = v.said.Count == 0;
		if (about == FactAbout.Affair) {
			if (v.kind == BandVisitKind.MatterConfront) {
				SayMatter(live, "affair.went", scene);
				LearnYouKnew(c.artist, c.member.personId, c.member.personId, FactAbout.Affair, FactRoute.ToldByYou);
			} else if (v.kind == BandVisitKind.AffairDiscovered) { if (opening) SayMatter(live, "affair.knew", scene); }
			else if (opening) {
				if (EffectiveInstinct(ExecutiveVoice.Fixer) >= 3 && !IsVoiceSilenced(ExecutiveVoice.Fixer)) SayMatter(live, "affair.fork_hold", scene, ExecutiveVoice.Fixer);
				if (EffectiveInstinct(ExecutiveVoice.Street) >= 3 && !IsVoiceSilenced(ExecutiveVoice.Street)) SayMatter(live, "affair.fork_tell", scene, ExecutiveVoice.Street);
			}
		} else if (v.kind == BandVisitKind.MatterConfront) {
			if (about != FactAbout.CreditOwed || !v.youWent || opening) SayMatter(live, about != FactAbout.CreditOwed ? "bluff.came" : v.youWent ? "credit.went" : "credit.came", scene);
		}
		return true;
	}

	private CheckRead AffairPressRead(BandRoomContext c) {
		Musician m = c.member;
		var read = new CheckRead { Voice = ExecutiveVoice.Street, Difficulty = CheckDifficulty.Medium, Instinct = EffectiveInstinct(ExecutiveVoice.Street) };
		void Mod(bool on, string why, int points) { if (on) read.Modifiers.Add((why, points)); }
		Mod(c.trust > 0.65f, "trusts you", 1);
		Mod(c.trust < 0.35f, "doesn't trust you", -2);
		Mod(matters.Facts.Count(f => f.KnowerId == KnownFact.You && f.SubjectId == m.personId && f.About == FactAbout.Affair) >= 2, "you've heard it twice", 1);
		Mod(m.loyalty > 0.6f, "ashamed of it", 1);
		Mod(c.voice == MemberVoice.Evasive, "never gives a straight answer", -1);
		read.Key = $"matter|{FactAbout.Affair}|press|{m.personId}|{read.Bonus}";
		if (matters.FailedChecks.Contains(read.Key)) read.Locked = "You've pushed, and nothing has changed since.";
		return read;
	}

	private void OfferOtherMoves(BandRoomLive live, Action<MatterMove, string, string, ExecutiveVoice, bool, string> offer, List<BandOption> opts) {
		BandRoomContext c = live.ctx;
		BandVisit v = c.visit;
		Musician m = c.member;
		var said = v.said;
		void Offer(MatterMove move, string label, string sub, bool bluff = false) => offer(move, label, sub, ExecutiveVoice.None, bluff, null);
		if (v.kind == BandVisitKind.AffairSecret) {
			if (c.secretAffair != null) Offer(MatterMove.GoToThem, $"Go and talk to {m.firstName}", $"{(m.isMale ? "He" : "She")}'ll know you know.");
			if (c.secretAffair != null) OfferTheirManager(live, m, FactAbout.Affair, opts);
			return;
		}
		if (said.Count >= MatterMovesPerVisit || OtherScene(c) is not { } scene) return;
		bool Said(params MatterMove[] any) => any.Any(said.Contains);
		switch (OtherMatter(v)) {
			case FactAbout.Affair when v.kind == BandVisitKind.MatterConfront: {
				if (!Said(MatterMove.Ask)) Offer(MatterMove.Ask, $"\"How are you and {scene.Member?.firstName ?? "the others"} getting on?\"", "Ask, and leave it there.");
				if (!Said(MatterMove.Press) && ChecksOpen) {
					CheckRead read = AffairPressRead(c);
					offer(MatterMove.Press, "\"I'm not asking whether. I'm asking how long.\"", CheckSummary(read), read.Voice, false, read.Locked);
				}
				if (!Said(MatterMove.NameSource)) foreach (KnownFact source in Confided(m.personId, FactAbout.Affair)) opts.Add(new BandOption {
					matter = MatterMove.NameSource, sourceId = source.FromId, label = $"\"{source.FromName} told me.\"", subLabel = $"{source.FromName} won't thank you." });
				break;
			}
			case FactAbout.Affair when v.kind == BandVisitKind.AffairDiscovered:
				if (said.Count > 0) break;
				Offer(MatterMove.OwnUp, "\"Yes. I knew.\"", "It costs you a little, and it's over.");
				Offer(MatterMove.Deny, "\"I'd no idea.\"", KnowsYouKnew(scene.Subject.personId, scene.Subject.personId, FactAbout.Affair) != null
					? $"Not true, and {scene.Subject.firstName} knows it isn't." : "Not true.", bluff: true);
				Offer(MatterMove.SayNothing, "Say nothing", "That's an answer too.");
				break;
			case FactAbout.Affair:
				if (said.Count > 0) break;
				Offer(MatterMove.Tell, $"\"There's something about {scene.Subject.firstName} you should hear from me.\"", $"It comes out now, on your word. {m.firstName} will trust you for it.");
				Offer(MatterMove.SayNothing, "Keep what you know to yourself", "If it comes out that you knew, it costs you.");
				break;
			case FactAbout.CreditOwed when v.kind == BandVisitKind.MatterConfront && !v.youWent:
				if (said.Count > 0) break;
				Offer(MatterMove.OwnUp, "\"You're right. That one's on me.\"", "No excuse.");
				Offer(MatterMove.Deny, scene.LeftOffLabel ? "\"The printer's mistake. I never saw a proof.\"" : $"\"{scene.Member?.firstName ?? "Somebody"} wouldn't share it.\"",
					scene.LeftOffLabel ? "Not true: your initials are on it." : $"Not true. If it holds, {scene.Member?.firstName ?? "somebody else"} gets the blame.", bluff: true);
				break;
			case FactAbout.CreditOwed:
				if (said.Count > 0) break;
				Offer(MatterMove.Tell, $"\"Before anybody else tells you: “{scene.Thing}” hasn't got your name on it.\"", $"{m.firstName} hears it from you first.");
				Offer(MatterMove.SayNothing, $"Don't mention “{scene.Thing}”", $"{m.firstName} will see the label sooner or later, and know you sat here.");
				break;
			case FactAbout.Bluff when v.kind == BandVisitKind.MatterConfront:
				if (said.Count > 0) break;
				Offer(MatterMove.OwnUp, "\"It wasn't true. I wanted you on the label.\"", "No excuse.");
				Offer(MatterMove.Deny, "\"It was true when I said it.\"", "It wasn't.", bluff: true);
				break;
			case FactAbout.Bluff:
				if (said.Count > 0) break;
				Offer(MatterMove.OwnUp, "\"Something I told you before you signed wasn't true.\"", scene.Booker != null
					? $"{scene.Booker} says they've been asking. {m.firstName} hears it from you first." : $"{m.firstName} may never find out. This way it's done with.");
				break;
		}
	}

	private void PlayOtherMove(BandRoomLive live, BandOption option) {
		BandRoomContext c = live.ctx;
		SimulatedArtist a = c.artist;
		BandVisit v = c.visit;
		Musician m = c.member;
		MatterLines.Scene scene = OtherScene(c);
		Musician subject = scene.Subject;
		bool confront = v.kind == BandVisitKind.MatterConfront;
		v.said.Add(option.matter);
		live.Say(RolodexSceneBeat.PlayerPitch, option.label, isPlayer: true);
		void Aftermath(string text) => live.Say(RolodexSceneBeat.RelationshipAftermath, text);
		bool Caught(float risk) => BandLife.Unit($"matter|{v.visitId}|{v.matter}|deny") <
			Mathf.Clamp(risk + 0.20f * (1f - m.loyalty) + 0.15f * m.ego - 0.05f * c.instincts.TheFixer, 0.05f, 0.95f);

		switch (OtherMatter(v), option.matter) {
			case (FactAbout.Affair, MatterMove.Ask): SayMatter(live, "affair.ask", scene); break;
			case (FactAbout.Affair, MatterMove.Press): {
				CheckRead read = AffairPressRead(c);
				(int d1, int d2) = CheckDice(read.Key);
				bool made = CheckPasses(d1, d2, read.Bonus, (int)read.Difficulty);
				live.Say(RolodexSceneBeat.ActiveCheckPrompt, $"{read.Voice}: {d1} + {d2} + {read.Bonus} against {(int)read.Difficulty}. {(made ? "It lands." : "It doesn't.")}", voice: read.Voice);
				SayMatter(live, made ? "affair.press_yes" : "affair.press_no", scene);
				if (made) {
					LearnAffair(a, m, FactRoute.Admitted, m.personId, m.firstName);
					AddTrust(m, 0.04f);
					Aftermath($"{m.firstName} has said it to somebody now. Asked to stop, {(m.isMale ? "he" : "she")}'s likelier to.");
				} else {
					matters.FailedChecks.Add(read.Key);
					AddTrust(m, PressedTrust);
					Aftermath($"{m.firstName} will be more careful now, which isn't the same as stopping.");
				}
				break;
			}
			case (FactAbout.Affair, MatterMove.NameSource): {
				var source = Confided(m.personId, FactAbout.Affair).First(f => f.FromId == option.sourceId);
				SayMatter(live, "affair.named_booker", scene with { Booker = source.FromName, Via = source.Route });
				NameTheBooker(a, m, source.FromId, source.FromName, FactAbout.Affair);
				Aftermath($"You gave up {source.FromName}, who will hear about it from {m.firstName}.");
				break;
			}
			case (FactAbout.Affair, MatterMove.Tell):
				SayMatter(live, "affair.told", scene);
				RevealAffair(a, SecretOf(a, m.personId, wronged: true), m);
				AddTrust(m, 0.15f);
				Aftermath($"Whatever {m.firstName} came in about can wait. {m.firstName} heard it from you, and will remember that.");
				FinishVisit(live);
				break;
			case (FactAbout.Affair, MatterMove.SayNothing) when v.kind != BandVisitKind.AffairDiscovered:
				knewAndHid.Add(AffairKey(m.personId, subject.personId));
				Aftermath($"You let {m.firstName} talk about something else.");
				break;
			case (FactAbout.Affair, MatterMove.OwnUp):
			case (FactAbout.Affair, MatterMove.SayNothing):
				SayMatter(live, option.matter == MatterMove.OwnUp ? "affair.own" : "affair.silence", scene);
				AddTrust(m, option.matter == MatterMove.OwnUp ? -0.06f : -0.12f);
				LearnYouKnew(a, m.personId, subject.personId, FactAbout.Affair, FactRoute.ToldByYou);
				Aftermath(option.matter == MatterMove.OwnUp ? $"{m.firstName} would rather have heard it sooner. But that was the truth." : $"{m.firstName} has the answer.");
				break;
			case (FactAbout.Affair, MatterMove.Deny): {
				bool toldThem = KnowsYouKnew(subject.personId, subject.personId, FactAbout.Affair) != null;
				bool caught = Caught(toldThem ? 0.55f : 0.10f);
				SayMatter(live, caught ? "affair.lie_caught" : "affair.lie_held", scene);
				if (caught) { AddTrust(m, -0.20f); LearnYouKnew(a, m.personId, subject.personId, FactAbout.Affair, FactRoute.Saw); Aftermath("Now it's two people who lied."); }
				else Aftermath($"{m.firstName} believes you.");
				break;
			}

			case (FactAbout.CreditOwed, MatterMove.Tell):
				SayMatter(live, "credit.told", scene);
				LearnYouKnew(a, m.personId, m.personId, FactAbout.CreditOwed, FactRoute.ToldByYou);
				knewAndHid.Remove(CreditKey(m.personId));
				AddTrust(m, -0.03f);
				Aftermath($"{m.firstName} isn't happy, but didn't have to find out from a label.");
				break;
			case (FactAbout.CreditOwed, MatterMove.SayNothing):
				knewAndHid.Add(CreditKey(m.personId));
				Aftermath("You talk about other things.");
				break;
			case (FactAbout.CreditOwed, MatterMove.OwnUp):
				SayMatter(live, "credit.own", scene);
				AddTrust(m, 0.04f);
				Aftermath($"That's some of it back. What {m.firstName} wants to know is what you'll do about it.");
				break;
			case (FactAbout.CreditOwed, MatterMove.Deny): {
				bool caught = Caught(scene.LeftOffLabel ? 0.30f : scene.ToldByMember ? 0.60f : 0.35f);
				SayMatter(live, caught ? "credit.lie_caught" : "credit.lie_held", scene);
				if (caught) { AddTrust(m, LieCaughtTrust); Aftermath($"{m.firstName} knows whose doing it was, and now knows this about you too."); }
				else if (!scene.LeftOffLabel && scene.Member != null && a.members.Contains(scene.Member)) {
					BandLifeService.AddStrain(BandLifeService.Edge(a, m, scene.Member), StrainCause.CreditAndMoney, 0.12f, YearNow);
					Aftermath($"It holds. {scene.Member.firstName} will be wondering what {(scene.Member.isMale ? "he" : "she")} did.");
				} else { AddTrust(m, 0.04f); Aftermath("It holds. There's a printer somewhere with a bad name."); }
				break;
			}

			case (FactAbout.Bluff, MatterMove.OwnUp): {
				if (!confront && StandingLie(a, m) is { } lie) {
					v.lie = lie.Objection; lie.BluffFoundOutDay = SceneDay; lie.BluffOwnedUp = true;
					if (!LandedLies(a).Any()) matters.Close(a.artistId, FactAbout.Bluff);
				}
				SayMatter(live, confront ? "bluff.own" : "bluff.told", scene);
				AddTrust(m, confront ? 0.04f : -0.05f);
				Aftermath(confront ? $"{m.firstName} nods slowly. It's a start." : $"It's out, and it came from you.");
				break;
			}
			case (FactAbout.Bluff, MatterMove.Deny): {
				bool caught = Caught(0.45f);
				SayMatter(live, caught ? "bluff.lie_caught" : "bluff.lie_held", scene);
				AddTrust(m, caught ? LieCaughtTrust : 0.05f);
				Aftermath(caught ? "That's two." : $"{m.firstName} would rather it were a mistake than a lie, and takes it as one.");
				break;
			}
		}
	}

	/// <summary>It comes out on your word: they know you knew because you are the one telling them.</summary>
	private void RevealAffair(SimulatedArtist a, MemberRelation affair, Musician wronged) {
		if (affair == null) return;
		if (wronged != null) {
			LearnYouKnew(a, wronged.personId, affair.Other(wronged.personId), FactAbout.Affair, FactRoute.ToldByYou);
			knewAndHid.Remove(AffairKey(affair.personA, affair.personB));
		}
		BandLifeService.DiscoverAffair(a, affair, YearNow);
	}

	/// <summary>The decision that ends a confrontation settles what was owed.</summary>
	private void SettleOtherMatter(BandVisit v) {
		if (v.kind != BandVisitKind.MatterConfront) return;
		if (OtherMatter(v) == FactAbout.CreditOwed) matters.Close(v.personId, FactAbout.CreditOwed);
	}

	// ---- how it travels --------------------------------------------------------------------------------------

	/// <summary>Weekly: affairs end or stay hidden, the one you passed over sees the label or hears, and a story comes apart.</summary>
	private void ProcessOtherMatters(int week) {
		foreach (KnownFact f in matters.Facts.Where(f => f.KnowerId == KnownFact.You && f.About == FactAbout.Affair).ToList()) {
			SimulatedArtist a = Roster.FirstOrDefault(x => x.artistId == f.ArtistId);
			Musician m = a?.members.FirstOrDefault(x => x.personId == f.SubjectId && x.isActive);
			MemberRelation affair = m == null ? null : SecretOf(a, m.personId, wronged: false);
			if (affair == null) {
				// It came out, or it's over. The one who was wronged may still ask what you knew.
				if (!bandVisits.Any(v => !v.resolved && v.kind == BandVisitKind.AffairDiscovered && v.personId == f.OtherId)) matters.Close(f.SubjectId, FactAbout.Affair);
				continue;
			}
			// Knowing that you know is a reason to stop, for somebody with a conscience.
			if (KnowsYouKnew(m.personId, m.personId, FactAbout.Affair) == null || !BandLife.Chance($"matter|ends|{m.personId}|{week}", 0.02f + 0.08f * m.loyalty)) continue;
			EndAffair(affair);
			matters.Close(m.personId, FactAbout.Affair);
			Note($"{m.firstName} stops you on the stairs. \"That thing. It's finished.\"");
		}

		foreach (KnownFact f in matters.Facts.Where(f => f.KnowerId == KnownFact.You && f.About == FactAbout.CreditOwed).ToList()) {
			SimulatedArtist a = Roster.FirstOrDefault(x => x.artistId == f.ArtistId);
			Musician m = a?.members.FirstOrDefault(x => x.personId == f.SubjectId && x.isActive);
			if (m == null) { matters.Close(f.SubjectId, FactAbout.CreditOwed); continue; }
			if (f.Used || f.ThingId == null) continue;
			// Told by you already: there is nothing left to find out.
			if (KnowsYouKnew(m.personId, m.personId, FactAbout.CreditOwed) != null) { f.Used = true; continue; }
			Musician other = a.members.FirstOrDefault(x => x.personId == f.OtherId && x.isActive);
			bool leftOff = f.Route == FactRoute.LeftOffLabel;
			bool label = leftOff || ReleasedRecords.Any(r => r?.baseRecord != null && (r.baseRecord.songId == f.ThingId || r.baseRecord.bSideSongId == f.ThingId));
			bool slipped = !label && AskedAtTheFrontDesk(a, m, f, week);
			if (!label && !slipped && (other == null || !BandLife.Chance($"matter|credit|{m.personId}|{week}", CreditTalkPerWeek))) continue;
			f.Used = true;
			matters.Learn(new KnownFact { About = FactAbout.YouKnow, Of = FactAbout.CreditOwed, ArtistId = a.artistId, SubjectId = m.personId, KnowerId = m.personId, Day = SceneDay,
				Route = label ? FactRoute.Saw : slipped ? FactRoute.ToldByStaff : FactRoute.ToldByBandmate, FromName = slipped ? FrontDesk.Person.Name : null });
			AddTrust(m, (leftOff ? LabelSlipTrust : CreditFoundTrust) + (knewAndHid.Remove(CreditKey(m.personId)) ? CreditHidTrust : 0f));
			Queue(a, m, BandVisitKind.MatterConfront, StrainCause.CreditAndMoney, other, fill: v => v.matter = FactAbout.CreditOwed);
		}

		foreach (SimulatedArtist a in Roster.ToList())
			foreach (ScoutingApproachStep s in LandedLies(a).ToList()) {
				Musician m = ToldTo(a, s);
				if (m == null || GroundedAnswer(s, a).Why == null || !(s.BluffWillBeFoundOut ?? BluffDiscoveryDraw(a, s))) continue;
				if (!BandLife.Chance($"matter|bluff|{a.artistId}|{s.Kind}|{s.RaisedDay}|{week}", BluffSurfacesPerWeek)) continue;
				s.BluffFoundOutDay = SceneDay;
				if (!LandedLies(a).Any()) matters.Close(a.artistId, FactAbout.Bluff);
				AddTrust(m, LieFoundTrust);
				Queue(a, m, BandVisitKind.MatterConfront, StrainCause.Outsider, fill: v => { v.matter = FactAbout.Bluff; v.lie = s.Objection; });
			}
	}

	/// <summary>Over, and nobody hurt by it knows. The history between the two of them stays as it was.</summary>
	private static void EndAffair(MemberRelation e) { e.secret = false; e.secretAgainstPersonId = null; }

	/// <summary>What a member's own visit about a matter is headed.</summary>
	public static string MatterHeadline(BandVisit v, string name) => (OtherMatter(v), v.youWent) switch {
		(FactAbout.CreditOwed, true) => $"{name} has been asking whose name is on a song.",
		(FactAbout.CreditOwed, _) => $"{name} has seen whose name is on the record.",
		(FactAbout.Bluff, _) => $"{name} has found out something you said wasn't true.",
		(_, true) => $"You go to see {name}.",
		_ => $"{name} wants to know what you've been saying."
	};
}
