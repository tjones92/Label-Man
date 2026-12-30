using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Godot;

/// <summary>
/// "Someone is using" (SimTools/EncounterDirective.md slice 2), played through the real desk: a booker, a bandmate and the member.
///   Godot_console.exe --headless --path . SimTools/SaveLoadRoundTripRunner.tscn -- --seed=1002 \
///     --enable-genre-market-v2 --enable-artist-population-lifecycle --matter-check
/// Prints the scenes it plays, then MATTER_CHECKS_PASS, or throws MATTER_CHECK_FAIL.
/// </summary>
public static partial class MatterChecks {
	private static int checks;
	private static void Check(bool ok, string label) {
		if (!ok) throw new InvalidOperationException("MATTER_CHECK_FAIL: " + label);
		checks++; GD.Print("ok: " + label);
	}

	private static PlayerDesk desk;
	private static SimulatedArtist act;
	private static Musician singer, drummer;
	private static SceneRoomProfile room;
	private static PlayerSaveData clean;

	private static object Call(string method, params object[] args) => typeof(PlayerDesk).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(desk, args);
	private static PlayerSaveData Copy(PlayerSaveData s) => JsonSerializer.Deserialize<PlayerSaveData>(JsonSerializer.Serialize(s, SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions);
	private static MatterLedger Ledger => desk.MattersForChecks;

	private static void Restore(PlayerSaveData s) {
		Check(desk.RestoreState(Copy(s), out string why), "state restores " + why);
		act = desk.Roster.First(a => a.artistId == act.artistId);
		singer = act.members.First(m => m.personId == singer.personId);
		drummer = act.members.First(m => m.personId == drummer.personId);
	}

	/// <summary>A fresh telling: the same band, with only what the scenario changes.</summary>
	private static void Fresh(float load = 0.5f, MemberVoice singerTalks = MemberVoice.Measured, MemberVoice drummerTalks = MemberVoice.Evasive, int street = 1, int fixer = 1) {
		Restore(clean);
		Talks(singer, singerTalks); Talks(drummer, drummerTalks);
		drummer.substanceLoad = load; drummer.hasChildren = false;
		desk.SetInstinctForChecks(ExecutiveVoice.Street, street); desk.SetInstinctForChecks(ExecutiveVoice.Fixer, fixer);
		desk.Label.totalReleases = 1;
	}

	private static void Talks(Musician m, MemberVoice voice) {
		(m.ego, m.temperament, m.reliability, m.loyalty) = voice switch {
			MemberVoice.Blunt => (0.7f, 0.3f, 0.6f, 0.5f), MemberVoice.Evasive => (0.4f, 0.5f, 0.3f, 0.5f),
			MemberVoice.Apologetic => (0.2f, 0.5f, 0.6f, 0.8f), _ => (0.4f, 0.5f, 0.6f, 0.5f) };
		if (PlayerDesk.VoiceOf(m) != voice) throw new InvalidOperationException("MATTER_CHECK_FAIL: probe voice " + voice);
	}

	private static BandVisit SingerComesIn(StrainCause cause = StrainCause.Reliability) =>
		(BandVisit)Call("Queue", act, singer, BandVisitKind.Grievance, cause, drummer, null, null);
	private static PlayerDesk.BandRoomLive Open(BandVisit v) { Check(desk.OpenVisit(v.visitId, out string why), "the visit opens " + why); return desk.ActiveVisit; }
	private static MatterMove[] Moves(PlayerDesk.BandRoomLive live) => desk.VisitOptions(live).Where(o => o.matter != MatterMove.None).Select(o => o.matter).ToArray();
	private static void Play(PlayerDesk.BandRoomLive live, MatterMove move) {
		int before = live.transcript.Count;
		desk.ChooseBandVerb(live, desk.VisitOptions(live).First(o => o.matter == move), out _);
		if (desk.ActiveVisit == live && live.transcript.Count < before + 2) throw new InvalidOperationException($"MATTER_CHECK_FAIL: {move} was met with silence");
	}
	private static BandVisit Confront => desk.PendingVisits().FirstOrDefault(v => v.personId == drummer.personId && v.kind == BandVisitKind.MatterConfront);
	private static void WeeksUntilHeComes() { for (int w = 0; w < 60 && Confront == null; w++) Call("ProcessMatters", 9000 + w); }
	private static string BookerSpeaks(bool thinning = false) => (string)Call("BookerConfides", room, act, thinning);
	private static void Show(string title, PlayerDesk.BandRoomLive live) {
		GD.Print($"--- {title}");
		foreach (CallLine l in live.transcript)
			GD.Print($"    {(l.isPlayer ? "YOU" : l.voice != ExecutiveVoice.None ? l.voice.ToString().ToUpperInvariant() : l.speaker?.ToUpperInvariant() ?? "")}: {l.text}");
	}

	public static void Run() {
		BandLife.Switches saved = BandLife.CaptureSwitches();
		try {
			BandLife.ConfigureForProbe(cowritingOn: true, axesOn: true, observeOn: false, scope: LineupChurnScope.Roster);
			SetUp();
			Words();
			NobodyKnowsWithoutARoute();
			TheBookersStory();
			TheSingersStory();
			TheDrummersStory();
			FailureMovesThings();
			SavedAndClosed();
		} finally { BandLife.RestoreSwitches(saved); }
		GD.Print($"MATTER_CHECKS_PASS checks={checks}");
	}

	private static void SetUp(Func<SimulatedArtist, bool> suits = null) {
		desk = PlayerDesk.Instance;
		var cities = DistanceModel.GetCities();
		Check(desk.FoundLabel("Matter Probe", cities[0].cityId, FoundingArchetype.ExMusician, out string why), "found a label " + why);
		int year = TimeManager.Instance.CurrentDate.year;
		act = ArtistManager.Instance.GetUnsignedArtists().Where(a => a.type == ArtistType.Band && a.members.Count(m => m.isActive) >= 4 && suits?.Invoke(a) != false)
			.OrderBy(a => a.artistId, StringComparer.Ordinal).First();
		desk.Label.SignArtist(act, year, desk.Label.GenerateTermSheet(act, year));
		ArtistManager.Instance.SignArtist(act, desk.Label.labelId, year);
		var band = act.members.Where(m => m.isActive).ToList();
		(singer, drummer) = (band[0], band[1]);
		foreach (Musician m in band) m.substanceLoad = 0f;
		drummer.primaryRole = MusicianRole.Drums;
		BandLifeService.Edge(act, singer, drummer).strain = 0.4f;
		room = SceneRoomCatalog.All.First(r => r.IsPerformance);
		clean = Copy(desk.CaptureState());
	}

	private static void Words() {
		var errors = MatterLines.Lint();
		Check(errors.Count == 0, "matter lines lint clean " + string.Join("; ", errors));
		Fresh(load: 0.7f);
		foreach (MemberVoice voice in Enum.GetValues<MemberVoice>()) {
			Talks(singer, voice); Talks(drummer, voice);
			foreach (string moment in new[] { "hurt.ask", "hurt.told", "hurt.named", "hurt.press_yes", "hurt.press_no", "owner.came", "owner.went", "owner.ask",
					"owner.press_yes", "owner.press_no", "owner.lie_caught", "owner.lie_held", "owner.named_booker", "owner.named_member" }) {
				var lines = MatterLines.Say(moment, new MatterLines.Scene(drummer, singer, moment.StartsWith("hurt") ? singer : drummer, "Sal"), new List<string>(), 48, "probe");
				if (lines == null || lines.Count == 0 || lines.Any(l => l.Text.Contains('{'))) Check(false, $"{moment} has clean words for {voice}");
			}
		}
		Check(true, "every moment has clean words for every way of talking");
		var ring = new List<string>();
		string First() => MatterLines.Say("booker.confide", new MatterLines.Scene(drummer, null, null, "Sal"), ring, 48, "probe")[0].Text;
		Check(First() != First(), "the same moment doesn't use the same words twice running");
	}

	private static void NobodyKnowsWithoutARoute() {
		Fresh();
		var live = Open(SingerComesIn());
		Check(!Moves(live).Any(m => m is MatterMove.Tell or MatterMove.NameSource or MatterMove.SayNothing) && Moves(live).Contains(MatterMove.Press),
			"with nothing learned you can only ask or push");
		Check(!live.transcript.Any(l => l.text.Contains("using", StringComparison.OrdinalIgnoreCase)), "and nobody has told you what it is");
		Fresh(); desk.Label.totalReleases = 0;
		Check(!Moves(Open(SingerComesIn())).Contains(MatterMove.Press), "no check before the first record is out");
		Fresh(load: 0.1f);
		Check(BookerSpeaks() == null && Moves(Open(SingerComesIn())).Length == 0, "if nobody is using, nobody hints at it");
		Fresh();
		Check(Moves(Open(SingerComesIn(StrainCause.CreditAndMoney))).Length == 0, "a complaint about money isn't about the drummer");
		Fresh(street: 3, fixer: 3);
		live = Open(SingerComesIn());
		Check(Moves(live).Contains(MatterMove.Tell) && !Moves(live).Contains(MatterMove.NameSource) && Ledger.Find(KnownFact.You, drummer.personId, FactAbout.Using).Route == FactRoute.Saw,
			"a sharp Street sees it for itself, and has nobody to name");
		var voices = live.transcript.Where(l => l.beat == RolodexSceneBeat.PassiveRead && l.voice is ExecutiveVoice.Fixer or ExecutiveVoice.Street).Select(l => l.voice).Distinct().Count();
		Check(voices == 2, "the Fixer and the Street disagree at the fork");
	}

	private static void TheBookersStory() {
		Fresh();
		string said = BookerSpeaks(thinning: true);
		Check(said != null && said.Contains("drummer") && desk.KnowsUsing(drummer), $"the booker tells you: {said}");
		Check(BookerSpeaks(thinning: true) == null, "and tells you once");
		BandVisit think = desk.PendingVisits().First(v => v.personId == drummer.personId && v.kind == BandVisitKind.SubstanceRead);
		Check(Open(think).transcript.Any(l => l.text.Contains(room.ContactName)), "thinking it over, you know who told you");

		var live = Open(SingerComesIn());
		Play(live, MatterMove.Ask);
		float trust = desk.TrustOf(singer.personId);
		Play(live, MatterMove.NameSource);
		Show("You name the booker to the singer", live);
		Check(desk.TrustOf(singer.personId) > trust && Moves(live).Length == 0 && !live.visit.resolved, "naming him is believed, and ends the subject, not the visit");
		WeeksUntilHeComes();
		Check(Confront?.otherPersonId == singer.personId, "the drummer hears it from the singer and comes in");
		live = Open(Confront);
		Check(live.transcript.Any(l => l.text.Contains(room.ContactName)) && !Moves(live).Contains(MatterMove.NameSource), "he already has the booker's name");
		Play(live, MatterMove.Ask);
		Show("The drummer comes in, with the booker's name", live);
		string cold = BookerSpeaks();
		Check(cold != null && cold.Contains("my name") && BookerSpeaks() == null, $"the booker is done confiding: {cold}");
	}

	private static void TheSingersStory() {
		Fresh(singerTalks: MemberVoice.Apologetic);
		BookerSpeaks();
		var live = Open(SingerComesIn());
		Play(live, MatterMove.Tell);
		Show("You say it for the singer", live);
		Check(Ledger.Find(singer.personId, drummer.personId, FactAbout.YouKnow) is { NamedId: null }, "she knows you know, and not from whom");
		WeeksUntilHeComes();
		Check(!Open(Confront).transcript.Any(l => l.text.Contains(room.ContactName)), "so the booker's name never reaches the drummer");
		Check(Moves(desk.ActiveVisit).Contains(MatterMove.NameSource), "unless you give it to him yourself");

		Fresh();
		BookerSpeaks();
		live = Open(SingerComesIn());
		Play(live, MatterMove.SayNothing);
		float[] before = act.members.Select(m => desk.TrustOf(m.personId)).ToArray();
		Call("OnBandLifeSignal", new BandLifeEvent { artistId = act.artistId, personId = drummer.personId, eventType = "bust", playerOwned = true });
		Check(act.members.Where((m, i) => desk.TrustOf(m.personId) < before[i] - 0.2f).Single() == singer, "you kept it from the singer, and the singer finds out when he's busted");
		Fresh();
		BookerSpeaks();
		Play(Open(SingerComesIn()), MatterMove.SayNothing);
		for (int w = 0; w < 60; w++) Call("ProcessMatters", 9000 + w);
		Check(Confront == null, "what you didn't say doesn't travel");
	}

	private static void TheDrummersStory() {
		Fresh(load: 0.7f, drummerTalks: MemberVoice.Blunt);
		BookerSpeaks();
		BandVisit think = desk.PendingVisits().First(v => v.personId == drummer.personId);
		Play(Open(think), MatterMove.GoToThem);
		var live = desk.ActiveVisit;
		Check(live.visit.kind == BandVisitKind.MatterConfront && live.visit.youWent && think.resolved && !Moves(live).Contains(MatterMove.Deny),
			"you go to him, and there is nothing to deny");
		Play(live, MatterMove.NameSource);
		Show("You go to the drummer and give up the booker", live);
		Check(BookerSpeaks()?.Contains("my name") == true, "the booker hears about it");

		foreach (bool held in new[] { true, false }) {
			for (int i = 0; ; i++) {
				if (i == 80) Check(false, $"a lie that {(held ? "holds" : "fails")} turns up");
				Fresh();
				Call("Queue", act, drummer, BandVisitKind.MatterConfront, StrainCause.Reliability, singer, null, null);
				BandVisit v = Confront; v.visitId = $"lie_{i}";
				float trust = desk.TrustOf(drummer.personId);
				live = Open(v);
				Play(live, MatterMove.Deny);
				if (v.resolved != held) continue;
				Check(held ? desk.CaptureState().BandRoom.KnewAndHid.Contains("substance|" + drummer.personId) : desk.TrustOf(drummer.personId) < trust && desk.VisitOptions(live).Any(o => o.verb == BandVerb.DryOut),
					held ? "a lie that holds is a secret you now keep" : "a lie he catches costs you, and he's still in the room");
				break;
			}
		}
	}

	/// <summary>Both ends of every check lead somewhere, a failed one shuts, and it opens again when something real changes.</summary>
	private static void FailureMovesThings() {
		foreach (bool owner in new[] { false, true }) foreach (bool makes in new[] { true, false }) {
			bool found = false;
			for (int strength = 0; strength <= 6 && !found; strength++) foreach (float strain in new[] { 0.4f, 0.7f }) foreach (float load in new[] { 0.5f, 0.7f }) {
				Fresh(load: load, street: owner ? strength : 1, fixer: strength);
				BandLifeService.Edge(act, singer, drummer).strain = strain;
				if (owner) Call("Queue", act, drummer, BandVisitKind.MatterConfront, StrainCause.Reliability, singer, null, null);
				var live = Open(owner ? Confront : SingerComesIn());
				CheckRead read = desk.PressRead(live.ctx);
				(int d1, int d2) = PlayerDesk.CheckDice(read.Key);
				if (PlayerDesk.CheckPasses(d1, d2, read.Bonus, (int)read.Difficulty) != makes) continue;
				Play(live, MatterMove.Press);
				if (!owner) Show(makes ? "You push the singer, and it lands" : "You push the singer, and it doesn't", live);
				string who = owner ? "the drummer" : "the singer";
				if (makes) Check(Ledger.Find(KnownFact.You, drummer.personId, FactAbout.Using, owner ? FactRoute.Admitted : FactRoute.ToldByBandmate) != null, $"pushing {who} works: you know, and from whom");
				else {
					Check(desk.PressRead(live.ctx).Locked != null, $"pushing {who} fails, and that door is shut");
					if (!owner) {
						Check(!desk.KnowsUsing(drummer), "you still don't know");
						WeeksUntilHeComes();
						Check(Confront != null, "but the drummer hears you were asking, and comes to you");
					}
					desk.SetInstinctForChecks(read.Voice, read.Instinct + 1);
					Check(desk.PressRead(live.ctx).Locked == null, "a better instinct opens it again");
				}
				found = true; break;
			}
			if (!found) Check(false, $"a press on the {(owner ? "drummer" : "singer")} that {(makes ? "lands" : "misses")} turns up");
		}
	}

	private static void SavedAndClosed() {
		Fresh();
		BookerSpeaks();
		BandVisit v = SingerComesIn();
		var live = Open(v);
		Play(live, MatterMove.Ask); Play(live, MatterMove.Tell);
		int facts = Ledger.Facts.Count;
		desk.CloseVisit();
		Restore(Copy(desk.CaptureState()));
		Check(Ledger.Facts.Count == facts && desk.KnowsUsing(drummer), "who knows what survives a save");
		Check(Moves(Open(desk.PendingVisits().First(x => x.visitId == v.visitId))).Length == 0, "leaving and coming back doesn't restart the conversation");
		PlayerSaveData old = Copy(desk.CaptureState());
		old.BandRoom.Matters = null;
		foreach (BandVisit x in old.BandRoom.Visits) x.said = null;
		Restore(old);
		Check(!desk.KnowsUsing(drummer) && Open(desk.PendingVisits().First(x => x.visitId == v.visitId)) != null, "an older save loads with nothing known");
		Fresh();
		BookerSpeaks();
		drummer.substanceLoad = 0f;
		Call("ProcessMatters", 9000);
		Check(!desk.KnowsUsing(drummer), "once he's clean, it's over");
	}
}
