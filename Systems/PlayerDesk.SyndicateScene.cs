using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
using Godot;

// ============================================================================================
// THE UNINVITED VISITOR, IN THE ROOM (SimTools/EncounterDirective.md slice 4).
//
// The visit's triggers, prices and three endings are PlayerDesk.OrganizedCrime.cs, unchanged. This is the conversation in
// front of them: he says what brought him, you can find out how he knows, tell him he's out of date when he is, haggle, or
// lie about the District Attorney. What you say moves the odds of refusing him, which the button shows.
// ============================================================================================

/// <summary>What brought him. Saved by number: add at the end. Older saves: Unknown.</summary>
public enum MobCause { Unknown, Payola, Schemes, Debt, Germain }

/// <summary>What has passed between you, by how it went. Saved by number: add at the end.</summary>
public enum MobSaid { Asked, AskedWho, OutOfDate, HaggleWon, HaggleLost, BluffHeld, BluffCaught }

public enum MobMove { Ask, AskWho, OutOfDate, Haggle, Bluff, Pay, Refuse, Report, Later }

/// <summary>His words (<c>Data/syndicate_lines.json</c>), picked by true facts.</summary>
internal static class SyndicateLines {
	internal sealed class Def : IExchangeDef {
		[JsonPropertyName("id")] public string Id { get; set; }
		[JsonPropertyName("moment")] public string Moment { get; set; }
		[JsonPropertyName("family")] public string Family { get; set; }
		[JsonPropertyName("requires")] public List<string> Requires { get; set; } = new();
		[JsonPropertyName("lines")] public List<List<string>> Lines { get; set; } = new();
		[JsonIgnore] public IEnumerable<string> Texts => (Lines ?? new()).Where(l => l?.Count == 2).Select(l => l[1]);
	}

	private static readonly HashSet<string> Moments = new(StringComparer.Ordinal) {
		"open", "ask", "who", "out_of_date", "haggle_yes", "haggle_no", "bluff_held", "bluff_caught",
		"paid", "cut_in", "master", "refused_held", "refused_burned", "reported", "later", "read.pay", "read.refuse",
	};
	internal static readonly HashSet<string> Predicates = new(StringComparer.Ordinal) {
		"cause.payola", "cause.schemes", "cause.debt", "cause.germain", "again.paid", "again.refused", "has.record", "creditor.known",
		"price.cash", "price.cut", "price.master",
	};
	private static readonly HashSet<string> Tokens = new(StringComparer.Ordinal) { "who", "before", "title", "act", "amount", "creditor", "by" };
	private static readonly Lazy<Def[]> Loaded = new(() => ExchangeCore.Load<Def>("res://Data/syndicate_lines.json"));

	internal static List<string> Lint() {
		var errors = ExchangeCore.Lint(Loaded.Value, Moments, Predicates, Tokens);
		foreach (var e in Loaded.Value) {
			if (e.Lines == null || e.Lines.Count == 0 || e.Lines.Any(l => l == null || l.Count != 2 || l[0] is not ("him" or "direction" or "voice"))) errors.Add($"Malformed lines on {e.Id}");
			foreach (var (token, need) in new[] { ("{title}", "has.record"), ("{act}", "has.record"), ("{creditor}", "creditor.known") })
				if (e.Texts.Any(t => t.Contains(token)) && !e.Requires.Contains(need)) errors.Add($"{e.Id} says {token} without {need}");
			if (e.Texts.Any(t => t.Contains("{before}")) && !e.Requires.Any(r => r.StartsWith("again."))) errors.Add($"{e.Id} names somebody who may never have come");
		}
		foreach (string moment in Moments) {
			var here = Loaded.Value.Where(e => e.Moment == moment).ToList();
			if (!here.Any(e => e.Requires.Count == 0) && !new[] { "price.cash", "price.cut", "price.master" }.All(p => here.Any(e => e.Requires.SequenceEqual(new[] { p }))))
				errors.Add($"Nothing always sayable for {moment}");
		}
		return errors;
	}

	internal static List<(string Role, string Text)> Say(string moment, IReadOnlySet<string> facts, Func<string, string> fill, List<string> recent, int cap, string key) {
		Def pick = Loaded.Value.Where(e => e.Moment == moment && e.Requires.All(facts.Contains))
			.OrderBy(e => ExchangeCore.RecencyTier(recent, e.Id, e.Id) == 2 ? 1 : 0)
			.ThenByDescending(e => e.Requires.Sum(r => r.StartsWith("again.", StringComparison.Ordinal) ? 3 : 2))
			.ThenBy(e => BandLife.Unit($"syndicate|{key}|{e.Id}")).ThenBy(e => e.Id, StringComparer.Ordinal).FirstOrDefault();
		if (pick == null) return new();
		ExchangeCore.Expose(recent, pick.Id, pick.Id, cap);
		return pick.Lines.Select(l => (l[0], ExchangeCore.Fill(l[1], fill))).ToList();
	}
}

public partial class PlayerDesk {
	/// <summary>Things you can say before he wants his answer.</summary>
	private const int MobMovesPerVisit = 2;
	private const float MobHaggle = 0.7f;

	public sealed class MobOption {
		public MobMove Move;
		public CallOption Show;
	}

	/// <summary>The live scene. Not persisted: what was said is on the visit, so coming back doesn't start it over.</summary>
	public sealed class MobLive {
		public MobVisit Visit;
		public bool Over;
		public readonly List<CallLine> Transcript = new();
		public void Say(string text, string speaker = null, ExecutiveVoice voice = ExecutiveVoice.None, bool isPlayer = false) =>
			Transcript.Add(new CallLine { beat = isPlayer ? RolodexSceneBeat.PlayerPitch : voice != ExecutiveVoice.None ? RolodexSceneBeat.PassiveRead : RolodexSceneBeat.SituationRead,
				text = text, speaker = speaker, voice = voice, isPlayer = isPlayer });
	}

	private MobLive activeMobVisit;
	public MobLive ActiveMobVisit => activeMobVisit;

	/// <summary>Whether what brought him is still so. Favors off the books don't come undone.</summary>
	private bool MobCauseHolds(MobCause cause) => cause switch {
		MobCause.Payola => (ChartManager.Instance?.PayolaExposure(Label.labelId) ?? 0f) >= MobPayolaExposureThreshold,
		MobCause.Debt => MobDelinquent,
		MobCause.Germain => lien?.Holder == LienHolder.Germain && !GermainLedgerFrozen,
		_ => true,
	};
	private bool MobDelinquent => CreditorsActive || Legal.Matters.Any(m => Live(m) && !m.Yours && m.Kind == MatterKind.UnpaidBill);

	private bool MobTakesMaster(MobVisit v) => v.Kind == MobVisitKind.MasterBidWarning && !string.IsNullOrEmpty(v.RecordId) && !IsMasterOut(v.RecordId);
	private bool MobWantsCash(MobVisit v) => !MobCutInAvailable(v) && !MobTakesMaster(v);

	private void MobSays(MobLive live, string moment, ExecutiveVoice voice = ExecutiveVoice.None) {
		MobVisit v = live.Visit;
		MobVisit before = Legal.MobVisits.Where(o => o != v && o.Resolved && o.Who != v.Who).OrderByDescending(o => o.Day).FirstOrDefault();
		string creditor = Legal.Matters.FirstOrDefault(m => Live(m) && !m.Yours && m.Kind == MatterKind.UnpaidBill)?.Other;
		var record = FindReleasedRecord(v.RecordId)?.baseRecord;
		var facts = new HashSet<string>(StringComparer.Ordinal) { MobTakesMaster(v) ? "price.master" : MobCutInAvailable(v) ? "price.cut" : "price.cash" };
		void Fact(bool on, string name) { if (on) facts.Add(name); }
		Fact(v.Cause == MobCause.Payola, "cause.payola"); Fact(v.Cause == MobCause.Schemes, "cause.schemes");
		Fact(v.Cause == MobCause.Debt, "cause.debt"); Fact(v.Cause == MobCause.Germain, "cause.germain");
		Fact(before?.Outcome is MobVisitOutcome.Paid or MobVisitOutcome.CutIn or MobVisitOutcome.MasterHandedOver, "again.paid");
		Fact(before?.Outcome is MobVisitOutcome.Defused, "again.refused");
		Fact(record != null, "has.record"); Fact(!string.IsNullOrWhiteSpace(creditor), "creditor.known");
		foreach ((string role, string text) in SyndicateLines.Say(moment, facts, token => token switch {
				"who" => v.Who, "before" => before?.Who.Split(' ')[0], "title" => record == null ? null : TitleForRecord(v.RecordId),
				"act" => ActOf(record?.artistId)?.stageName ?? "your act", "amount" => $"${v.Amount:N0}", "creditor" => creditor, "by" => DayText(v.AnswerBy), _ => null },
				Office.RecentDialogueIds ??= new(), DeskRecentDialogueCap, v.Id))
			live.Say(role == "him" ? $"\"{text}\"" : text, role == "him" ? v.Who : null, voice);
	}

	/// <summary>He's in the outer office. Going in costs nothing; giving him an answer does.</summary>
	public bool SeeMobVisit(string id, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		MobVisit visit = Legal.MobVisits.FirstOrDefault(v => v.Id == id && !v.Resolved);
		if (visit == null) { message = "That visitor has already moved on."; return false; }
		var live = new MobLive { Visit = visit };
		if (visit.Said.Count == 0) MobSays(live, "open");
		else live.Say($"{visit.Who} is where you left him.");
		if (EffectiveInstinct(ExecutiveVoice.Suit) >= 3 && !IsVoiceSilenced(ExecutiveVoice.Suit)) MobSays(live, "read.pay", ExecutiveVoice.Suit);
		if (EffectiveInstinct(ExecutiveVoice.Street) >= 3 && !IsVoiceSilenced(ExecutiveVoice.Street)) MobSays(live, "read.refuse", ExecutiveVoice.Street);
		activeMobVisit = live;
		Changed?.Invoke();
		return true;
	}

	public void CloseMobVisit() { activeMobVisit = null; Changed?.Invoke(); }

	internal CheckRead MobHaggleRead(MobVisit v) {
		var read = new CheckRead { Voice = ExecutiveVoice.Fixer, Instinct = EffectiveInstinct(ExecutiveVoice.Fixer), Difficulty = CheckDifficulty.Medium,
			Key = $"{BandLife.WorldSeed}|mob-haggle|{Label.labelId}|{v.Id}" };
		if (Legal.SyndicateCut > 0f) read.Modifiers.Add(("you paid them before", -1));
		if (v.Said.Contains(MobSaid.OutOfDate)) read.Modifiers.Add(("he came on old news", 1));
		if (v.Said.Contains(MobSaid.BluffHeld)) read.Modifiers.Add(("he thinks you've been talking", 1));
		if (v.Said.Contains(MobSaid.BluffCaught)) read.Modifiers.Add(("he caught you lying", -2));
		return read;
	}

	public List<MobOption> MobOptions(MobLive live) {
		var list = new List<MobOption>();
		if (live == null || live.Over || live.Visit.Resolved) return list;
		MobVisit v = live.Visit;
		void Offer(MobMove move, string label, string sub, ExecutiveVoice voice = ExecutiveVoice.None, bool bluff = false, bool enabled = true, string why = null) =>
			list.Add(new MobOption { Move = move, Show = new CallOption { label = label, subLabel = sub, voice = voice, isBluff = bluff, bluffNote = bluff ? "" : null, enabled = enabled, disabledReason = why } });
		bool Said(params MobSaid[] any) => any.Any(v.Said.Contains);
		if (v.Said.Count < MobMovesPerVisit) {
			if (!Said(MobSaid.Asked)) Offer(MobMove.Ask, "\"What is it you do, exactly?\"", "Let him say it.");
			if (!Said(MobSaid.AskedWho)) Offer(MobMove.AskWho, "\"Who sent you up here?\"", "How he heard about you.");
			if (!Said(MobSaid.OutOfDate) && !MobCauseHolds(v.Cause))
				Offer(MobMove.OutOfDate, v.Cause == MobCause.Debt ? "\"Those bills are paid.\"" : v.Cause == MobCause.Germain ? "\"I don't take favors from Jack any more.\"" : "\"That was a while ago. It's stopped.\"",
					"True, and he can check it. It makes him easier to refuse.");
			if (MobWantsCash(v) && ChecksOpen && !Said(MobSaid.HaggleWon, MobSaid.HaggleLost)) {
				CheckRead read = MobHaggleRead(v);
				Offer(MobMove.Haggle, $"\"${v.Amount:N0} is too much.\"", CheckSummary(read), read.Voice);
			}
			if (!Said(MobSaid.BluffHeld, MobSaid.BluffCaught))
				Offer(MobMove.Bluff, "\"I've already talked to the District Attorney.\"", "Not true. If he believes it, he's easier to refuse. If he doesn't, he's harder.", bluff: true);
		}
		if (MobTakesMaster(v)) Offer(MobMove.Pay, $"Give him “{TitleForRecord(v.RecordId)}”  (30m)", "The master and every copy you have. It stops being your record.");
		else if (MobCutInAvailable(v)) Offer(MobMove.Pay, $"Put a name on “{TitleForRecord(v.RecordId)}”  (30m)", "A quarter of the writer's share, for good. It comes out of the writers' part.");
		else Offer(MobMove.Pay, $"Pay him ${v.Amount:N0}  (30m)", "He goes away. They'll know you pay.", enabled: Label.cashReserves >= v.Amount, why: $"You have ${Math.Max(0f, Label.cashReserves):N0}.");
		CheckRead refuse = MobResistRead(v);
		Offer(MobMove.Refuse, "\"No.\"  (30m)", $"{CheckSummary(refuse)} If it goes badly, two local stations cool on your records.", refuse.Voice);
		Offer(MobMove.Report, "Let him go, and ring the District Attorney  (45m)", "None of them comes back. Two local stations will hold it against you.");
		Offer(MobMove.Later, "\"I'll think about it.\"", $"He wants an answer by {DayText(v.AnswerBy)}.");
		return list;
	}

	public bool PlayMobMove(MobLive live, MobMove move, out string message) {
		message = "";
		// Read again from the live state: a button drawn before something changed can't be played after it.
		if (MobOptions(live).FirstOrDefault(o => o.Move == move && o.Show.enabled) is not { } option) { message = "That's not on the table any more."; return false; }
		MobVisit v = live.Visit;
		if (move is MobMove.Pay or MobMove.Refuse or MobMove.Report) {
			string price = MobTakesMaster(v) ? "master" : MobCutInAvailable(v) ? "cut_in" : "paid";
			int at = live.Transcript.Count;
			live.Say(option.Show.label, isPlayer: true);
			// He speaks before the papers move, while the price he names is still the price.
			CheckRead read = MobResistRead(v);
			bool ok = move == MobMove.Pay ? AcceptMobVisit(v.Id, out message) : move == MobMove.Refuse ? ResistMobVisit(v.Id, out message) : ReportMobVisit(v.Id, out message);
			if (!ok) { live.Transcript.RemoveRange(at, live.Transcript.Count - at); return false; }
			if (move == MobMove.Refuse) {
				(int a, int b) = CheckDice(read.Key);
				live.Say($"{a} + {b} {(read.Bonus < 0 ? "−" : "+")} {Math.Abs(read.Bonus)} against {(int)read.Difficulty}. {(v.Outcome == MobVisitOutcome.Defused ? "It lands." : "It doesn't.")}", voice: read.Voice);
			}
			MobSays(live, move == MobMove.Pay ? price : move == MobMove.Report ? "reported" : v.Outcome == MobVisitOutcome.Defused ? "refused_held" : "refused_burned");
			live.Say(v.OutcomeText);
			live.Over = true;
			Changed?.Invoke();
			return true;
		}
		live.Say(option.Show.label, isPlayer: true);
		switch (move) {
			case MobMove.Ask: v.Said.Add(MobSaid.Asked); MobSays(live, "ask"); break;
			case MobMove.AskWho: v.Said.Add(MobSaid.AskedWho); MobSays(live, "who"); break;
			case MobMove.OutOfDate: v.Said.Add(MobSaid.OutOfDate); MobSays(live, "out_of_date"); break;
			case MobMove.Haggle: {
				CheckRead read = MobHaggleRead(v);
				(int a, int b) = CheckDice(read.Key);
				bool made = CheckPasses(a, b, read.Bonus, (int)read.Difficulty);
				live.Say($"{a} + {b} {(read.Bonus < 0 ? "−" : "+")} {Math.Abs(read.Bonus)} against {(int)read.Difficulty}. {(made ? "It lands." : "It doesn't.")}", voice: read.Voice);
				v.Said.Add(made ? MobSaid.HaggleWon : MobSaid.HaggleLost);
				if (made) v.Amount = Money(v.Amount * MobHaggle);
				MobSays(live, made ? "haggle_yes" : "haggle_no");
				break;
			}
			case MobMove.Bluff: {
				float risk = Mathf.Clamp(0.60f - 0.07f * EffectiveInstinct(ExecutiveVoice.Fixer) + (Legal.SyndicateCut > 0f ? 0.20f : 0f), 0.10f, 0.90f);
				bool caught = MixedUnit($"{BandLife.WorldSeed}|mob-bluff|{Label.labelId}|{v.Id}") < risk;
				v.Said.Add(caught ? MobSaid.BluffCaught : MobSaid.BluffHeld);
				MobSays(live, caught ? "bluff_caught" : "bluff_held");
				break;
			}
			case MobMove.Later: MobSays(live, "later"); live.Over = true; break;
		}
		Changed?.Invoke();
		return true;
	}
}
