using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Godot;
using static PlayerDesk;

/// <summary>
/// The uninvited visitor's scene and the lawyer's question (SimTools/EncounterDirective.md slice 4), on the real desk.
///   --path . SimTools/VisitorSceneChecks.tscn -- --seed=1001 --enable-genre-market-v2 --enable-artist-population-lifecycle
/// Prints the scenes it plays, then VISITOR_SCENE_CHECKS_PASS / _FAIL.
/// </summary>
public partial class VisitorSceneChecks : LegalCheckBase {
	protected override string Tag => "VISITOR_SCENE_CHECKS";
	private SimulatedArtist act;
	private Musician singer, drummer;
	private int visits;

	private object Call(string method, params object[] args) => typeof(PlayerDesk).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(desk, args);
	private static void Show(string title, IEnumerable<CallLine> lines) {
		GD.Print("--- " + title);
		foreach (var l in lines) GD.Print($"    {(l.isPlayer ? "YOU" : l.voice != ExecutiveVoice.None ? l.voice.ToString().ToUpperInvariant() : l.speaker?.ToUpperInvariant() ?? "")}: {l.text}");
	}
	private void Voices(int street, int fixer, int suit) { desk.SetInstinctForChecks(ExecutiveVoice.Street, street); desk.SetInstinctForChecks(ExecutiveVoice.Fixer, fixer); desk.SetInstinctForChecks(ExecutiveVoice.Suit, suit); }

	protected override void Run() {
		var errors = SyndicateLines.Lint();
		Check(errors.Count == 0, "his lines lint clean " + string.Join("; ", errors));
		EveryLineReads();
		act = Sign(0, a => a.type == ArtistType.Band && a.members.Count(m => m.isActive) >= 4);
		(singer, drummer) = (act.members.Where(m => m.isActive).First(), act.members.Where(m => m.isActive).Skip(1).First());
		foreach (var m in act.members) m.substanceLoad = 0f;
		Release(act, "vs1", "Copper Rain", 20000);
		desk.Label.totalReleases = 1;
		Morning();
		TheConversation();
		WhatYouSayMovesTheOdds();
		TheEndings();
		KeptOverASave();
		TheLawyerAsks();
		TheLieComesOut();
		AnswersThatHold();
	}

	private static void EveryLineReads() {
		foreach (string cause in new[] { "none", "cause.payola", "cause.schemes", "cause.debt", "cause.germain" })
			foreach (string again in new[] { "none", "again.paid", "again.refused" })
				foreach (string price in new[] { "price.cash", "price.cut", "price.master" })
					foreach (string moment in new[] { "open", "ask", "who", "out_of_date", "haggle_yes", "haggle_no", "bluff_held", "bluff_caught", "paid", "cut_in", "master", "refused_held", "refused_burned", "reported", "later", "read.pay", "read.refuse" }) {
						var said = SyndicateLines.Say(moment, new HashSet<string> { cause, again, price, "has.record", "creditor.known" }, t => "x", new List<string>(), 48, "probe");
						if (said.Count == 0 || said.Any(l => l.Text.Contains('{'))) throw new InvalidOperationException($"{moment} has clean words for {cause} {again} {price}");
					}
	}

	/// <summary>A visit of our choosing, with everything before it cleared away.</summary>
	private PlayerDesk.MobLive Visitor(MobCause cause, MobVisitKind kind = MobVisitKind.DebtCall, string record = "vs1", float amount = 500f, bool fresh = true) {
		if (fresh) { desk.Legal.MobVisits.Clear(); desk.Legal.SyndicateCut = 0f; desk.Legal.SyndicateReported = false; }
		desk.Label.cashReserves = 5000f;
		Morning();
		var v = (MobVisit)Call("OpenMobVisit", kind, record, amount, "probe", cause);
		v.Id = $"mob|probe|{++visits}";
		Check(desk.SeeMobVisit(v.Id, out message), "you go in to see him " + message);
		return desk.ActiveMobVisit;
	}
	private MobMove[] Moves(PlayerDesk.MobLive live) => desk.MobOptions(live).Select(o => o.Move).ToArray();
	private void Play(PlayerDesk.MobLive live, MobMove move) {
		int before = live.Transcript.Count;
		if (!desk.PlayMobMove(live, move, out message)) throw new InvalidOperationException($"{move}: {message}");
		if (live.Transcript.Count < before + 2) throw new InvalidOperationException($"{move} was met with silence");
	}

	private void TheConversation() {
		Voices(3, 2, 3);
		var live = Visitor(MobCause.Debt);
		Check(live.Transcript.Any(l => l.text.Contains("Copper Rain")) && live.Transcript.Any(l => l.voice == ExecutiveVoice.Suit) && live.Transcript.Any(l => l.voice == ExecutiveVoice.Street),
			"he says why he came, and two voices want different things");
		int minute = clock.CurrentHour * 60 + clock.CurrentMinute;
		Play(live, MobMove.Ask); Play(live, MobMove.AskWho);
		Check(Moves(live).SequenceEqual(new[] { MobMove.Pay, MobMove.Refuse, MobMove.Report, MobMove.Later }), "after two questions he wants his answer");
		Check(clock.CurrentHour * 60 + clock.CurrentMinute == minute, "talking costs no time");
		Play(live, MobMove.Pay);
		Show("A debt call, paid", live.Transcript);
		Check(live.Over && live.Visit.Outcome == MobVisitOutcome.Paid && Near(desk.Label.cashReserves, 4500f) && Moves(live).Length == 0, "you pay, and it's over");

		Voices(3, 2, 1);
		live = Visitor(MobCause.Payola, fresh: false);
		Check(live.Visit.Who == desk.Legal.MobVisits[0].Who || live.Transcript.Any(l => l.text.Contains("sends his best")), "the next man has heard that you pay");
		Play(live, MobMove.Later);
		Check(!live.Visit.Resolved && live.Over, "you can put him off, and he'll be back for it");
		desk.CloseMobVisit();

		live = Visitor(MobCause.Schemes);
		Check(!Moves(live).Contains(MobMove.OutOfDate), "favors off the books don't come undone, so there's nothing out of date to say");
		desk.Label.cashReserves = 100f;
		Check(!desk.MobOptions(live).Single(o => o.Move == MobMove.Pay).Show.enabled && !desk.PlayMobMove(live, MobMove.Pay, out _) && !live.Visit.Resolved, "you can't pay him what you haven't got");
	}

	private void WhatYouSayMovesTheOdds() {
		Voices(3, 3, 1);
		int Bonus(PlayerDesk.MobLive l) => desk.MobResistRead(l.Visit).Bonus;
		var live = Visitor(MobCause.Debt);
		int plain = Bonus(live);
		Check(!desk.CreditorsActive && Moves(live).Contains(MobMove.OutOfDate), "the bills he came about are paid, and you can say so");
		Play(live, MobMove.OutOfDate);
		Show("He came on old news", live.Transcript);
		Check(Bonus(live) == plain + 2, "which makes him easier to refuse");

		int held = 0, caught = 0, won = 0, lost = 0;
		for (int i = 0; i < 40; i++) {
			live = Visitor(MobCause.Schemes);
			Play(live, MobMove.Bluff);
			bool c = live.Visit.Said.Contains(MobSaid.BluffCaught);
			if (c) caught++; else held++;
			if (Bonus(live) != plain + (c ? -2 : 2)) throw new InvalidOperationException("the lie moves the odds the way it went");
			live = Visitor(MobCause.Schemes);
			Play(live, MobMove.Haggle);
			bool w = live.Visit.Said.Contains(MobSaid.HaggleWon);
			if (w) won++; else lost++;
			if (!Near(live.Visit.Amount, w ? 350f : 500f) || Bonus(live) != plain - (w ? 0 : 1) || Moves(live).Contains(MobMove.Haggle)) throw new InvalidOperationException("haggling moves the price once, or costs you");
		}
		Check(held > 5 && caught > 5, $"a lie about the District Attorney holds or doesn't: {held} held, {caught} caught, and the odds move both ways");
		Check(won > 5 && lost > 5, $"haggling works or doesn't: {won} and {lost}");
	}

	private void TheEndings() {
		Voices(3, 2, 1);
		bool heldShown = false, burnedShown = false;
		for (int i = 0; i < 60 && !(heldShown && burnedShown); i++) {
			var live = Visitor(MobCause.Schemes);
			Play(live, MobMove.Refuse);
			bool held = live.Visit.Outcome == MobVisitOutcome.Defused;
			if (held ? heldShown : burnedShown) continue;
			Show(held ? "You refuse, and it holds" : "You refuse, and it doesn't", live.Transcript);
			if (held) heldShown = true; else burnedShown = true;
		}
		Check(heldShown && burnedShown, "refusing him can go either way, and he says so");

		var cut = Release(act, "vs2", "Tin Whistle", 9000, r => { r.songwriterIds = new[] { singer.personId }; r.songwriterShares = new[] { 1f }; });
		Morning();
		var scene = Visitor(MobCause.Payola, MobVisitKind.UninvitedPartner, "vs2");
		Check(!Moves(scene).Contains(MobMove.Haggle) && desk.MobOptions(scene).Single(o => o.Move == MobMove.Pay).Show.label.Contains("Tin Whistle"), "he wants a name on the song, and there's no price to haggle over");
		Play(scene, MobMove.Pay);
		Show("A name on the song", scene.Transcript);
		Check(scene.Visit.Outcome == MobVisitOutcome.CutIn && Rec("vs2").baseRecord.songwriterIds.Contains(PlayerDesk.SyndicateWriterId), "and he gets it");

		scene = Visitor(MobCause.Germain, MobVisitKind.MasterBidWarning, "vs2");
		Play(scene, MobMove.Pay);
		Show("The master", scene.Transcript);
		Check(scene.Visit.Outcome == MobVisitOutcome.MasterHandedOver && desk.IsMasterOut("vs2"), "or the master itself");

		scene = Visitor(MobCause.Schemes);
		Play(scene, MobMove.Report);
		Show("The District Attorney", scene.Transcript);
		Check(desk.Legal.SyndicateReported, "or the District Attorney hears about him");
	}

	private void KeptOverASave() {
		var live = Visitor(MobCause.Schemes);
		Play(live, MobMove.Ask); Play(live, MobMove.Bluff);
		var book = JsonSerializer.Deserialize<LegalBook>(JsonSerializer.Serialize((LegalBook)typeof(PlayerDesk).GetMethod("CopyLegal", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, new object[] { desk.Legal }), SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions);
		Check(book.MobVisits.Last().Said.SequenceEqual(live.Visit.Said) && book.MobVisits.Last().Cause == MobCause.Schemes, "what was said is in the save");
		desk.CloseMobVisit();
		Check(desk.SeeMobVisit(live.Visit.Id, out _) && !Moves(desk.ActiveMobVisit).Any(m => m is MobMove.Ask or MobMove.Bluff or MobMove.AskWho), "going out and coming back doesn't start it over");
		desk.CloseMobVisit();
		desk.Legal.MobVisits.Clear(); desk.Legal.SyndicateCut = 0f; desk.Legal.SyndicateReported = false;
	}

	// ---- the lawyer ------------------------------------------------------------------------------------------

	private PlayerDesk.LienSittingLive Sitting() {
		Morning();
		var d = clock.CurrentDate;
		var due = LocalSceneRoomService.Date(Today + 5);
		var lien = desk.Lien;
		lien.Deadline = due; lien.PendingDeadline = null; lien.Extended = false; lien.LastWasWrittenOn = false; lien.BarYear = 1961;
		clock.RestoreClock(d, 10);
		Check(desk.OpenLienSitting(out message), "the lawyer sits down " + message);
		return desk.ActiveSitting;
	}
	private bool Asked(PlayerDesk.LienSittingLive live) => desk.LienSittingOptions(live).Any(o => o.verb == PlayerDesk.LienVerb.TellHim);
	private void Answer(PlayerDesk.LienSittingLive live, bool tell) =>
		Check(desk.ChooseLienOption(live, desk.LienSittingOptions(live).Single(o => o.verb == (tell ? PlayerDesk.LienVerb.TellHim : PlayerDesk.LienVerb.TellHimNothing)), out message), tell ? "you tell him" : "you tell him nothing");
	private void KnowTheDrummer() {
		drummer.substanceLoad = .5f;
		Call("LearnUsing", act, drummer, FactRoute.ToldByBooker, "room", "Sal");
	}
	private void Later() { desk.CloseLienSitting(); desk.Lien.Word.Day -= 330; }

	private void TheLawyerAsks() {
		Voices(1, 3, 3);
		if (desk.Lien == null) desk.FoundLienForChecks(new PartyMemory(), LienHolder.Sawyer);
		drummer.substanceLoad = .5f;
		Check(!Asked(Sitting()), "you don't know anything, so there's nothing for him to ask");
		KnowTheDrummer();
		var live = Sitting();
		Check(Asked(live) && live.Question.About == LienWordAbout.Using, "you know about the drummer, and he asks if there's anything");
		float standing = desk.Lien.Standing;
		Answer(live, tell: true);
		Show("The lawyer asks, and you tell him", live.transcript);
		Check(desk.Lien.Standing > standing && !Asked(live) && live.stage == CallStage.Open, "he thinks better of you, and the sitting goes on");
		var write = desk.LienSittingOptions(live).FirstOrDefault(o => o.verb == PlayerDesk.LienVerb.WriteItOn);
		Check(write == null || !write.enabled && write.disabledReason.Contains("told him"), "but he won't lend you any more tonight");
		desk.CloseLienSitting();
		Check(!Asked(Sitting()), "he doesn't ask about what he's already been told");
		drummer.substanceLoad = 0f;
		Later();
		standing = desk.Lien.Standing;
		live = Sitting();
		Check(desk.Lien.Standing > standing && live.transcript.Any(l => l.text.Contains(drummer.firstName)), "and if the drummer is well by next December, he says so");
	}

	private void TheLieComesOut() {
		desk.Lien.Word = null;
		KnowTheDrummer();
		var live = Sitting();
		Answer(live, tell: false);
		Later();
		float standing = desk.Lien.Standing;
		live = Sitting();
		Check(Near(desk.Lien.Standing, standing) && !Asked(live) && desk.Lien.Word != null, "a lie that hasn't come out isn't raised, and he doesn't ask twice");
		desk.CloseLienSitting();
		var saved = JsonSerializer.Deserialize<LienSaveData>(JsonSerializer.Serialize(desk.CaptureLienForChecks(), SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions);
		Check(saved.Word == desk.Lien.Word, "it's in the save");
		drummer.isActive = false;
		live = Sitting();
		Show("The lawyer has heard since", live.transcript);
		Check(desk.Lien.Standing < standing - .1f && live.transcript.Any(l => l.text.Contains("You said no")) && desk.Lien.Word == null, "the drummer is gone, and he remembers what you said");
		drummer.isActive = true; drummer.substanceLoad = 0f;
		desk.CloseLienSitting();

		desk.Legal.MobVisits.Clear();
		Visitor(MobCause.Schemes);
		desk.CloseMobVisit();
		live = Sitting();
		Check(live.Question?.About == LienWordAbout.Syndicate, "men wanting a share is the first thing he'd want to know");
		Answer(live, tell: false);
		Later();
		desk.Legal.SyndicateReported = true;
		standing = desk.Lien.Standing;
		live = Sitting();
		Check(desk.Lien.Standing < standing - .1f && live.transcript.Any(l => l.text.Contains("some men")), "you went to the District Attorney, and he reads the papers");
		desk.CloseLienSitting();
		desk.Legal.MobVisits.Clear(); desk.Legal.SyndicateReported = false;
	}

	private void AnswersThatHold() {
		singer.partner = new MusicianPartner { name = "Pat", state = PartnerState.Married, sinceYear = 1958 };
		var affair = BandLifeService.Edge(act, drummer, singer);
		void Secret() { affair.secret = true; affair.secretAgainstPersonId = singer.personId; Call("LearnAffair", act, drummer, FactRoute.ToldByBooker, "room", "Sal"); }
		Secret();
		var live = Sitting();
		Check(live.Question?.About == LienWordAbout.Affair, "an affair could split the act, so he'd want to hear of it");
		Answer(live, tell: false);
		Later();
		affair.secret = false; affair.secretAgainstPersonId = null;
		float standing = desk.Lien.Standing;
		Sitting(); desk.CloseLienSitting();
		Check(Near(desk.Lien.Standing, standing) && desk.Lien.Word == null, "it ended quietly, so the lie holds for good");

		Secret();
		live = Sitting();
		Answer(live, tell: false);
		Later();
		BandLifeService.DiscoverAffair(act, affair, clock.CurrentDate.year);
		Check(desk.Lien.Word.CameOut, "it comes out in the band");
		live = Sitting();
		Show("The affair came out", live.transcript);
		Check(desk.Lien.Standing < standing - .1f, "and he has heard");
		desk.CloseLienSitting();
	}
}
