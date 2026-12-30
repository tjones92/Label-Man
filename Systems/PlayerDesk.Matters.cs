using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

// ============================================================================================
// "SOMEONE IS USING" (SimTools/EncounterDirective.md slice 2, the pilot): one true fact carried between a booker who saw
// it, the bandmate it is hardest on, and the member himself. Nothing here decides who uses or what it does to them; that
// is BandLifeService. This only decides who knows, who says so, and what it costs to have said it.
// ============================================================================================
public partial class PlayerDesk {
	/// <summary>Things you can say or ask in one sitting before they've had enough of the subject.</summary>
	private const int MatterMovesPerVisit = 2;
	private const float UsingLoad = 0.35f;      // the Band Room's own "is using" line
	private const float BookerNamedTrust = 0.10f, ToldTrust = 0.06f, PressedTrust = -0.04f, LieCaughtTrust = -0.10f;

	private MatterLedger matters = new();
	internal MatterLedger MattersForChecks => matters;

	private static bool IsUsing(Musician m) => m != null && m.substanceLoad > UsingLoad;
	public bool KnowsUsing(Musician m) => m != null && matters.Knows(KnownFact.You, m.personId);

	private KnownFact LearnUsing(SimulatedArtist a, Musician subject, FactRoute route, string fromId = null, string fromName = null) =>
		matters.Learn(new KnownFact { About = FactAbout.Using, ArtistId = a.artistId, SubjectId = subject.personId, KnowerId = KnownFact.You,
			Route = route, FromId = fromId, FromName = fromName, Day = SceneDay });

	/// <summary>Everybody who told you in confidence, first to last.</summary>
	private IEnumerable<KnownFact> Confided(string subjectId, FactAbout about) =>
		matters.Facts.Where(f => f.KnowerId == KnownFact.You && f.SubjectId == subjectId && f.About == about && f.InConfidence);
	private KnownFact SourceFor(string subjectId) => Confided(subjectId, FactAbout.Using).FirstOrDefault();

	private void SayMatter(BandRoomLive live, string moment, MatterLines.Scene scene, ExecutiveVoice voice = ExecutiveVoice.None, string speaker = null) {
		var lines = MatterLines.Say(moment, scene, Office.RecentDialogueIds ??= new(), DeskRecentDialogueCap, live.visit.visitId);
		foreach ((string role, string text) in lines ?? new())
			live.Say(voice != ExecutiveVoice.None ? RolodexSceneBeat.PassiveRead : RolodexSceneBeat.SituationRead,
				role == "them" ? $"\"{text}\"" : text, speaker: role == "them" ? speaker ?? scene.Speaker?.FullName : null, voice: voice);
	}

	// ---- the booker ------------------------------------------------------------------------------------------

	/// <summary>What he adds about a member he has watched, once you've asked him how the act goes over. Only after enough
	/// nights to judge, once per member, and never again to a man who gave his name away.</summary>
	private string BookerConfides(SceneRoomProfile room, SimulatedArtist act, bool thinning) {
		var burned = matters.Facts.FirstOrDefault(f => f.KnowerId == room.Id && f.About == FactAbout.YouNamedThem);
		if (burned != null) {
			// Said once, about the person he was named over; after that he just doesn't tell you things.
			Musician over = act.members.FirstOrDefault(m => m.isActive && m.personId == burned.SubjectId);
			if (burned.Used || over == null || burned.Of == FactAbout.Using && !IsUsing(over)) return null;
			burned.Used = true;
			return BookerWords("booker.cold", new MatterLines.Scene(over, null, null, room.ContactName), $"{room.Id}|{over.personId}");
		}
		// One thing at a time.
		return BookerOnUsing(room, act, thinning) ?? BookerOnAffair(room, act) ?? BookerWarns(room, act);
	}

	private string BookerWords(string moment, MatterLines.Scene scene, string key) =>
		MatterLines.Say(moment, scene, Office.RecentDialogueIds ??= new(), DeskRecentDialogueCap, key) is { } lines ? string.Join(" ", lines.Select(l => l.Text)) : null;

	private string BookerOnUsing(SceneRoomProfile room, SimulatedArtist act, bool thinning) {
		Musician user = act.members.Where(m => m.isActive && IsUsing(m)).OrderByDescending(m => m.substanceLoad)
			.ThenBy(m => m.personId, StringComparer.Ordinal).FirstOrDefault();
		if (user == null) return null;
		var scene = new MatterLines.Scene(user, null, null, room.ContactName, RoomThinning: thinning);
		if (matters.Find(KnownFact.You, user.personId, FactAbout.Using, FactRoute.ToldByBooker) is { } told && told.FromId == room.Id) return null;
		string said = BookerWords("booker.confide", scene, $"{room.Id}|{user.personId}");
		if (said == null) return null;
		bool news = !KnowsUsing(user);
		LearnUsing(act, user, FactRoute.ToldByBooker, room.Id, room.ContactName);
		if (news) Queue(act, user, BandVisitKind.SubstanceRead, StrainCause.Reliability, headline: $"{room.ContactName} says something about {user.firstName}.");
		return said;
	}

	// ---- the scenes ------------------------------------------------------------------------------------------

	/// <summary>The member being talked about in this visit, or null when it isn't that kind of visit.</summary>
	private static Musician MatterSubject(BandRoomContext c) =>
		OtherMatter(c.visit) != null ? null
		: c.visit.kind == BandVisitKind.MatterConfront ? c.member
		: c.visit.kind is BandVisitKind.Grievance or BandVisitKind.Ultimatum && c.visit.cause == StrainCause.Reliability &&
			c.other != null && c.other != c.member && c.other.isActive && IsUsing(c.other) ? c.other : null;

	private MatterLines.Scene MatterScene(BandRoomContext c) {
		Musician subject = MatterSubject(c);
		bool owner = c.visit.kind == BandVisitKind.MatterConfront;
		var source = SourceFor(subject.personId);
		var heard = matters.Find(subject.personId, subject.personId, FactAbout.YouKnow);
		bool fromManager = owner && FromTheirManager(c);
		string named = owner ? heard?.NamedName : null;
		return new MatterLines.Scene(subject, fromManager ? null : owner ? c.other : c.member, c.member, fromManager ? heard.FromName : named ?? source?.FromName,
			SourceIsBooker: source != null, BookerNamed: named != null, EdgeRaw: c.strain >= 0.6f,
			Via: fromManager ? FactRoute.ToldByManager : named != null ? KnownFact.ViaOf(heard.NamedId) : source?.Route ?? FactRoute.ToldByBooker,
			ManagerIsFamily: fromManager && KinTo(ManagerIdentity.Read(c.artist, SceneDay), subject));
	}

	/// <summary>The member is here because you rang their manager, and the manager went to them.</summary>
	private bool FromTheirManager(BandRoomContext c) => !c.visit.youWent &&
		matters.Find(c.member.personId, c.member.personId, FactAbout.YouKnow)?.Route == FactRoute.ToldByManager;

	/// <summary>Opens the matter, after the visit's own opening: what he came in with, or the two voices that want different
	/// things. At most two, and only when there is something to disagree about.</summary>
	private void OpenMatter(BandRoomLive live) {
		BandRoomContext c = live.ctx;
		OpenWithWhoTold(live);
		if (OpenOtherMatter(live) || MatterSubject(c) is not { } subject) return;
		if (EffectiveInstinct(ExecutiveVoice.Street) >= 2) LearnUsing(c.artist, subject, FactRoute.Saw);
		var scene = MatterScene(c);
		if (c.visit.kind == BandVisitKind.MatterConfront) {
			SayMatter(live, c.visit.youWent ? "owner.went" : FromTheirManager(c) ? "owner.came_manager" : "owner.came", scene);
			return;
		}
		if (!KnowsUsing(subject) || c.visit.said.Count > 0) return;
		if (EffectiveInstinct(ExecutiveVoice.Fixer) >= 3 && !IsVoiceSilenced(ExecutiveVoice.Fixer)) SayMatter(live, "fork.tell", scene, ExecutiveVoice.Fixer);
		if (EffectiveInstinct(ExecutiveVoice.Street) >= 3 && !IsVoiceSilenced(ExecutiveVoice.Street)) SayMatter(live, "fork.hold", scene, ExecutiveVoice.Street);
	}

	/// <summary>The check for pushing: the Fixer on the bandmate, the Street on the member.</summary>
	internal CheckRead PressRead(BandRoomContext c) {
		Musician subject = MatterSubject(c), m = c.member;
		bool owner = subject == m;
		var read = new CheckRead { Voice = owner ? ExecutiveVoice.Street : ExecutiveVoice.Fixer, Difficulty = CheckDifficulty.Medium };
		read.Instinct = EffectiveInstinct(read.Voice);
		void Mod(bool on, string why, int points) { if (on) read.Modifiers.Add((why, points)); }
		Mod(c.trust > 0.65f, "trusts you", 1);
		Mod(c.trust < 0.35f, "doesn't trust you", -2);
		if (owner) {
			Mod(subject.substanceLoad > 0.55f, "it's getting hard to hide", 1);
			Mod(matters.YourSources(subject.personId) >= 2, "more than one person has told you", 1);
			Mod(c.voice == MemberVoice.Evasive, "never gives a straight answer", -1);
		} else {
			Mod(c.strain >= 0.6f, "worn out with it", 1);
			Mod(m.loyalty > 0.6f, "won't tell tales", -1);
		}
		read.Key = $"matter|press|{m.personId}|{subject.personId}|{read.Bonus}";
		if (matters.FailedChecks.Contains(read.Key)) read.Locked = "You've pushed, and nothing has changed since.";
		return read;
	}

	/// <summary>What can be said about the matter, on top of the visit's own decisions.</summary>
	private void OfferMatterMoves(BandRoomLive live, List<BandOption> opts) {
		BandRoomContext c = live.ctx;
		Musician m = c.member;
		string him = m.isMale ? "him" : "her";
		void Offer(MatterMove move, string label, string sub, ExecutiveVoice voice = ExecutiveVoice.None, bool bluff = false, string locked = null, string source = null) =>
			opts.Add(new BandOption { matter = move, sourceId = source, label = label, subLabel = sub, voice = voice, isBluff = bluff, enabled = locked == null, disabledReason = locked });
		if (c.visit.kind == BandVisitKind.SubstanceRead) {
			Offer(MatterMove.GoToThem, $"Go and talk to {m.firstName}", $"{(m.isMale ? "He" : "She")}'ll know you know.");
			OfferTheirManager(live, m, FactAbout.Using, opts);
			return;
		}
		if (MatterSubject(c) is not { } subject) {
			OfferOtherMoves(live, (move, label, sub, voice, bluff, locked) => Offer(move, label, sub, voice, bluff, locked), opts);
			return;
		}
		var said = c.visit.said;
		if (said.Count >= MatterMovesPerVisit) return;
		var sources = Confided(subject.personId, FactAbout.Using).ToList();
		bool Said(params MatterMove[] any) => any.Any(said.Contains);
		void Press(string label) {
			CheckRead read = PressRead(c);
			Offer(MatterMove.Press, label, CheckSummary(read), read.Voice, locked: read.Locked);
		}

		if (subject != m) {   // the bandmate it's hardest on
			if (Said(MatterMove.Tell, MatterMove.NameSource, MatterMove.SayNothing, MatterMove.Press)) return;
			if (!Said(MatterMove.Ask)) Offer(MatterMove.Ask, $"\"What's going on with {subject.firstName}?\"", $"Let {m.firstName} say as much as {(m.isMale ? "he" : "she")} wants to.");
			if (KnowsUsing(subject)) {
				Offer(MatterMove.Tell, $"\"I know what's wrong with {subject.firstName}.\"", $"{m.firstName} doesn't have to say it. {subject.firstName} may hear that you did.");
				foreach (KnownFact source in sources) Offer(MatterMove.NameSource, $"\"I know what's wrong with {subject.firstName}. {source.FromName} has seen it.\"",
					$"{m.firstName} will believe you at once. {source.FromName} told you that in confidence.", source: source.FromId);
				Offer(MatterMove.SayNothing, "Keep what you know to yourself", "If it comes out that you knew, it costs you.");
			} else if (ChecksOpen) Press("\"You know what it is. Tell me.\"");
			return;
		}

		// The member himself.
		if (!Said(MatterMove.Ask)) Offer(MatterMove.Ask, "\"How are you holding up?\"", "Ask, and leave it there.");
		if (!Said(MatterMove.Press, MatterMove.Deny) && ChecksOpen) Press("\"I'm asking what you're taking.\"");
		if (!c.visit.youWent && !FromTheirManager(c) && !Said(MatterMove.Deny, MatterMove.Press, MatterMove.NameSource))
			Offer(MatterMove.Deny, "\"Nobody's said anything to me.\"", $"Not true, and {c.other?.firstName ?? "somebody"} has already told {him} otherwise.", bluff: true);
		var heard = matters.Find(m.personId, m.personId, FactAbout.YouKnow);
		var teller = matters.Find(KnownFact.You, m.personId, FactAbout.Using, FactRoute.ToldByBandmate);
		if (!Said(MatterMove.NameSource, MatterMove.Deny) && heard?.NamedId == null)
			foreach (KnownFact from in sources.Append(teller).Where(f => f != null && !(heard?.Route == FactRoute.ToldByManager && f.FromId == heard.FromId)))
				Offer(MatterMove.NameSource, $"\"{from.FromName} told me.\"", $"Straight, and {m.firstName} will take it straight. {from.FromName} won't thank you.", source: from.FromId);
	}

	private void PlayMatterMove(BandRoomLive live, BandOption option, out string message) {
		message = "";
		BandRoomContext c = live.ctx;
		SimulatedArtist a = c.artist;
		Musician m = c.member;
		// The offer is read again from the live state: a button drawn before something changed can't be played after it.
		var now = new List<BandOption>();
		OfferMatterMoves(live, now);
		if (!now.Any(o => o.matter == option.matter && o.sourceId == option.sourceId && o.enabled)) { message = "That's not on the table any more."; return; }

		if (option.matter == MatterMove.GoToThem) {
			FinishVisit(live);
			bool affair = c.visit.kind == BandVisitKind.AffairSecret;
			BandVisit talk = Queue(a, m, BandVisitKind.MatterConfront, affair ? StrainCause.Romance : StrainCause.Reliability, affair ? c.other : null,
				fill: v => { v.youWent = true; v.matter = affair ? FactAbout.Affair : FactAbout.Using; });
			OpenVisit(talk.visitId, out message);
			return;
		}

		if (option.matter == MatterMove.TellManager) { TellTheirManager(live, option); Changed?.Invoke(); return; }
		if (OtherMatter(c.visit) != null) { PlayOtherMove(live, option); Changed?.Invoke(); return; }
		Musician subject = MatterSubject(c);
		MatterLines.Scene scene = MatterScene(c);
		bool owner = subject == m;
		c.visit.said.Add(option.matter);
		live.Say(RolodexSceneBeat.PlayerPitch, option.label, isPlayer: true);
		void Aftermath(string text) => live.Say(RolodexSceneBeat.RelationshipAftermath, text);
		MemberRelation edge = owner ? null : c.edge;
		// The bandmate now knows you know, and may tell him (ProcessMatters).
		void Told(FactRoute route, KnownFact named = null) => matters.Learn(new KnownFact { About = FactAbout.YouKnow, ArtistId = a.artistId,
			SubjectId = subject.personId, KnowerId = m.personId, Route = route, NamedId = named?.FromId, NamedName = named?.FromName, Day = SceneDay });
		void Lighten(float amount) {
			if (edge == null) return;
			float before = edge.strain;
			edge.strain = Mathf.Max(0f, before - amount);
			for (int i = 0; i < edge.causeWeight.Length; i++) edge.causeWeight[i] *= before <= 0f ? 1f : edge.strain / before;
		}

		switch (option.matter) {
			case MatterMove.Ask:
				SayMatter(live, owner ? "owner.ask" : "hurt.ask", scene);
				break;
			case MatterMove.Tell:
				SayMatter(live, "hurt.told", scene);
				Told(FactRoute.ToldByYou);
				knewAndHid.Remove(SubstanceKey(subject.personId));
				AddTrust(m, ToldTrust); Lighten(0.08f);
				Aftermath($"{m.firstName} isn't carrying it alone now.");
				break;
			case MatterMove.NameSource when !owner: {
				var source = Confided(subject.personId, FactAbout.Using).First(f => f.FromId == option.sourceId);
				SayMatter(live, "hurt.named", scene with { Booker = source.FromName, Via = source.Route });
				Told(FactRoute.ToldByYou, source);
				knewAndHid.Remove(SubstanceKey(subject.personId));
				AddTrust(m, BookerNamedTrust); Lighten(0.10f);
				Aftermath($"{m.firstName} believes you. {source.FromName}'s name is in it now.");
				break;
			}
			case MatterMove.SayNothing:
				knewAndHid.Add(SubstanceKey(subject.personId));
				Aftermath($"{m.firstName} waits a moment for you to say something. You don't.");
				break;
			case MatterMove.NameSource: {
				var from = matters.Facts.First(f => f.KnowerId == KnownFact.You && f.SubjectId == m.personId && f.About == FactAbout.Using && f.FromId == option.sourceId);
				bool booker = from.InConfidence;
				Musician teller = booker ? null : FindPerson(a, from.FromId);
				SayMatter(live, booker ? "owner.named_booker" : "owner.named_member", scene with { Booker = booker ? from.FromName : scene.Booker, Via = booker ? from.Route : scene.Via, Member = teller ?? scene.Member });
				AddTrust(m, ToldTrust);
				if (booker) { NameTheBooker(a, m, from.FromId, from.FromName); Aftermath($"You gave up {from.FromName}, who will hear about it from {m.firstName}."); }
				else if (teller != null && a.members.Contains(teller)) {
					AddTrust(teller, -0.12f);
					BandLifeService.AddStrain(BandLifeService.Edge(a, m, teller), StrainCause.Reliability, 0.08f, YearNow);
					Aftermath($"By tonight {teller.firstName} will know you said so.");
				}
				break;
			}
			case MatterMove.Press: {
				CheckRead read = PressRead(c);
				(int d1, int d2) = CheckDice(read.Key);
				bool made = CheckPasses(d1, d2, read.Bonus, (int)read.Difficulty);
				live.Say(RolodexSceneBeat.ActiveCheckPrompt, $"{read.Voice}: {d1} + {d2} + {read.Bonus} against {(int)read.Difficulty}. {(made ? "It lands." : "It doesn't.")}", voice: read.Voice);
				if (!made) matters.FailedChecks.Add(read.Key);
				SayMatter(live, (owner ? "owner" : "hurt") + (made ? ".press_yes" : ".press_no"), scene);
				if (made && owner) {
					LearnUsing(a, subject, FactRoute.Admitted, m.personId, m.firstName);
					AddTrust(m, 0.05f);
					Aftermath($"{(m.isMale ? "He" : "She")} said it out loud. If you mean to do something, {(m.isMale ? "he" : "she")}'s likelier to let you.");
				} else if (made) {
					LearnUsing(a, subject, FactRoute.ToldByBandmate, m.personId, m.firstName);
					Lighten(0.05f);
					Aftermath($"Now you know, and you know who told you.");
				} else {
					AddTrust(m, PressedTrust);
					if (!owner) { Told(FactRoute.YouPressed); Aftermath($"{m.firstName} knows now that there's something you're looking for."); }
					else Aftermath("The door's shut on that for now.");
				}
				break;
			}
			case MatterMove.Deny: {
				float catchChance = Mathf.Clamp(0.45f + 0.30f * (1f - m.loyalty) + 0.20f * m.ego - 0.05f * c.instincts.TheFixer, 0.1f, 0.9f);
				bool caught = BandLife.Unit($"matter|{c.visit.visitId}|deny") < catchChance;
				SayMatter(live, caught ? "owner.lie_caught" : "owner.lie_held", scene);
				if (caught) { AddTrust(m, LieCaughtTrust); Aftermath($"{m.firstName} knows you lied, and still doesn't know what you'll do."); }
				else { knewAndHid.Add(SubstanceKey(m.personId)); Aftermath("It holds. Now you're keeping it for both of you."); FinishVisit(live); message = "He took your word for it.".Replace("He", m.isMale ? "He" : "She"); }
				break;
			}
		}
		Changed?.Invoke();
	}

	/// <summary>The member goes and has it out with whoever told you, who learns where a confidence went.</summary>
	private void NameTheBooker(SimulatedArtist a, Musician subject, string roomId, string bookerName, FactAbout of = FactAbout.Using) {
		if (roomId == null) return;
		if (matters.Find(roomId, subject.personId, FactAbout.YouNamedThem, of: of) == null) FeltByManager(a, roomId, RapportSourceKind.NamedHim, -2);
		matters.Learn(new KnownFact { About = FactAbout.YouNamedThem, Of = of, ArtistId = a.artistId, SubjectId = subject.personId, KnowerId = roomId,
			Route = FactRoute.ToldByBandmate, FromId = subject.personId, FromName = subject.firstName, NamedId = roomId, NamedName = bookerName, Day = SceneDay });
	}

	// ---- how it travels --------------------------------------------------------------------------------------

	/// <summary>Weekly: a closed matter is forgotten, and a bandmate who knows you know may go and say so to him.</summary>
	private void ProcessMatters(int week) {
		foreach (string id in matters.Facts.Where(f => f.About == FactAbout.Using || f.About == FactAbout.YouKnow && f.Of == FactAbout.Using).Select(f => f.SubjectId).Distinct().ToList()) {
			Musician subject = Roster.SelectMany(a => a.members).FirstOrDefault(m => m.personId == id && m.isActive);
			if (subject == null || subject.substanceLoad < 0.05f) matters.Close(id);
		}
		foreach (KnownFact f in matters.Facts.Where(f => f.About == FactAbout.YouKnow && f.Of == FactAbout.Using && !f.Used && f.KnowerId != f.SubjectId &&
			!f.KnowerId.StartsWith(KnownFact.Manager, StringComparison.Ordinal)).ToList()) {
			SimulatedArtist a = Roster.FirstOrDefault(x => x.artistId == f.ArtistId);
			Musician teller = a?.members.FirstOrDefault(m => m.personId == f.KnowerId && m.isActive);
			Musician subject = a?.members.FirstOrDefault(m => m.personId == f.SubjectId && m.isActive);
			if (teller == null || subject == null) { f.Used = true; continue; }
			// Pushed for a name, they go and ask him. Told in confidence, the loyal ones hold it longest.
			float chance = f.Route == FactRoute.YouPressed ? 1f : 0.20f + 0.35f * (1f - teller.loyalty);
			if (!BandLife.Chance($"matter|tells|{f.KnowerId}|{f.SubjectId}|{week}", chance)) continue;
			f.Used = true;
			matters.Learn(new KnownFact { About = FactAbout.YouKnow, ArtistId = a.artistId, SubjectId = subject.personId, KnowerId = subject.personId,
				Route = FactRoute.ToldByBandmate, FromId = teller.personId, FromName = teller.firstName, NamedId = f.NamedId, NamedName = f.NamedName, Day = SceneDay });
			if (f.NamedId != null) NameTheBooker(a, subject, f.NamedId, f.NamedName);
			if (!IsUsing(subject)) continue;
			Queue(a, subject, BandVisitKind.MatterConfront, StrainCause.Reliability, teller);
		}
		ProcessOtherMatters(week);
		ProcessKnowers(week);
	}
}
