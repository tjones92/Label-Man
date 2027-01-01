using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

// ============================================================================================
// WHAT YOU TELL THE LAWYER (SimTools/EncounterDirective.md slice 4). The December sitting stays authored; this adds one
// question to it, only when you know something the holder would want to know: men wanting a share of the label, somebody
// using, or an affair that could split an act. Tell him and he trusts you more but won't lend further tonight. Tell him
// nothing and it is only a lie if it comes out: he hears by a real route, and brings it up at the next sitting.
// ============================================================================================

/// <summary>What the word was about. Saved by number: add at the end.</summary>
public enum LienWordAbout { Syndicate, Using, Affair }

/// <summary>What you said about it, and whether it has come out since. Field names are the save format.</summary>
public sealed record LienWord {
	public LienWordAbout About { get; set; }
	public string ArtistId { get; set; }
	public string ActName { get; set; }
	public string SubjectId { get; set; }
	public string Name { get; set; }
	public int Day { get; set; }
	public bool Told { get; set; }
	public bool CameOut { get; set; }
}

public partial class PlayerDesk {
	public const float LienWordTold = 0.05f, LienWordKept = 0.05f, LienWordLie = 0.15f;
	private const int LienWordNextSitting = 60;   // the sitting after a seizure is still this year's

	/// <summary>The heaviest thing you know that he'd want to hear and hasn't, or null.</summary>
	private LienWord SomethingToTellHim() {
		LienWord Of(LienWordAbout about, SimulatedArtist a = null, Musician m = null) => new() { About = about, ArtistId = a?.artistId, ActName = a?.stageName,
			SubjectId = m?.personId, Name = m?.firstName, Day = SceneDay };
		// Jack's friends are no news to Jack.
		bool men = !Legal.SyndicateReported && Legal.MobVisits.Any(v => (!v.Resolved || v.Outcome is MobVisitOutcome.Paid or MobVisitOutcome.CutIn or MobVisitOutcome.MasterHandedOver) &&
			!(v.Cause == MobCause.Germain && lien.Holder == LienHolder.Germain));
		bool Heard(LienWord w) => lien.Word is { } last && last.About == w.About && last.SubjectId == w.SubjectId;
		var all = new List<LienWord>();
		if (men) all.Add(Of(LienWordAbout.Syndicate));
		foreach (SimulatedArtist a in Roster) foreach (Musician m in a.members.Where(m => m.isActive && IsUsing(m) && KnowsUsing(m)).OrderByDescending(m => m.substanceLoad)) all.Add(Of(LienWordAbout.Using, a, m));
		foreach (SimulatedArtist a in Roster) foreach (Musician m in a.members.Where(m => m.isActive && YouKnow(m.personId, FactAbout.Affair) != null && SecretOf(a, m.personId, wronged: false) != null)) all.Add(Of(LienWordAbout.Affair, a, m));
		return all.FirstOrDefault(w => !Heard(w));
	}

	private void AskAtSitting(LienSittingLive live) {
		if (lien.IsReckoning || live.IsFloriaBuyout) return;
		ReadLastWord(live);
		// A lie he hasn't caught is still standing; he doesn't ask twice.
		if (lien.Word is { Told: false } || SomethingToTellHim() is not { } word) return;
		live.Question = word;
		live.Say("\"One more thing, for the file. Is there anything about this label my client should hear from you, and not from somebody else?\"", LienProfile.Lawyer);
		var inst = EffectiveInstinctProfile();
		if (inst.TheSuit >= 3) live.Say("Everything you own is on that paper. Tell him it's cracked and he won't lend you another dollar on it tonight.", "", ExecutiveVoice.Suit);
		if (inst.TheFixer >= 3) live.Say("It's a small question. He'll remember what you said to it.", "", ExecutiveVoice.Fixer);
	}

	/// <summary>What you said last time, now that he has heard how it went.</summary>
	private void ReadLastWord(LienSittingLive live) {
		if (lien.Word is not { } w || SceneDay - w.Day < LienWordNextSitting) return;
		SimulatedArtist a = ActOf(w.ArtistId);
		Musician m = a?.members.FirstOrDefault(x => x.personId == w.SubjectId && x.isActive);
		string lawyer = LienProfile.Lawyer;
		bool out_ = w.CameOut || w.About switch {
			// He reads the papers, and he can count a band.
			LienWordAbout.Syndicate => Legal.SyndicateReported || Legal.MobVisits.Any(v => v.Outcome == MobVisitOutcome.Burned && v.Day > w.Day),
			LienWordAbout.Using => m == null || BookingFor(a) is { } road && road.DryingOutPersonId == w.SubjectId &&
				road.DryOutUntilWeek - 8 >= ChartWeekNow - (SceneDay - w.Day) / 7,   // since you said it, not some earlier time
			_ => false };
		if (out_ && !w.Told) {
			lien.Standing = Mathf.Max(0f, lien.Standing - LienWordLie);
			live.Say(w.About switch {
				LienWordAbout.Syndicate => "\"Last time I asked you if there was anything. You said everything was in order. Since then I've heard about some men who come to see you.\"",
				LienWordAbout.Using => m == null ? $"\"I asked if there was anything. You said no. {w.Name} isn't in {w.ActName} any more. I'd have called that something.\""
					: $"\"I asked if there was anything. You said no. Then you took {w.Name} off the road to dry out.\"",
				_ => $"\"I asked if there was anything. You said no. All of {w.ActName} knows better now, and so do I.\"" }, lawyer);
			live.Say("He writes one word in the margin and doesn't show you.");
			lien.Word = null;
		} else if (w.Told && (out_ || w.About == LienWordAbout.Using && m != null && !IsUsing(m))) {
			lien.Standing = Mathf.Min(1f, lien.Standing + LienWordKept);
			live.Say(w.About == LienWordAbout.Using && m != null && !IsUsing(m) ? $"\"You told me about {w.Name}. I hear {w.Name} is well. My client was glad to be told.\""
				: "\"What you told me last time came out, as you'd expect. My client already knew. He noticed that.\"", lawyer);
			lien.Word = null;
		} else if (w.About == LienWordAbout.Affair && SecretOf(a, w.SubjectId, wronged: false) == null || w.About == LienWordAbout.Using && m != null && !IsUsing(m)) lien.Word = null;   // over, and nobody the wiser
	}

	private IEnumerable<LienOption> LienWordOptions(LienSittingLive live) {
		if (live.Question is not { } w) yield break;
		yield return new LienOption { verb = LienVerb.TellHim, label = w.About switch {
				LienWordAbout.Syndicate => "\"Some men want a share of the label.\"",
				LienWordAbout.Using => $"\"One of {w.ActName} is on something.\"",
				_ => $"\"There's trouble in {w.ActName}. It's private, and it could split them.\"" },
			subLabel = "He'll think better of you, and he won't write anything more onto the paper tonight." };
		yield return new LienOption { verb = LienVerb.TellHimNothing, isBluff = true, label = "\"Nothing. Everything's in order.\"",
			subLabel = "Not true. If it comes out, he'll remember you said so." };
	}

	private void AnswerTheLawyer(LienSittingLive live, bool told) {
		LienWord w = live.Question;
		live.Question = null;
		w.Told = told;
		lien.Word = w;
		live.ToldHim = told;
		if (told) {
			lien.Standing = Mathf.Min(1f, lien.Standing + LienWordTold);
			live.Say("He writes for longer than the sentence took.");
			live.Say("\"I'll tell him you said so yourself. He'll ask me that first.\"", LienProfile.Lawyer);
		} else live.Say("\"Nothing,\" he repeats, writing it down. It's a short word, and it's in ink.", LienProfile.Lawyer);
	}

	/// <summary>An affair came out in the band: the kind of thing that gets round.</summary>
	private void LienWordComesOut(LienWordAbout about, string subjectId) {
		if (lien?.Word is { } w && w.About == about && w.SubjectId == subjectId) w.CameOut = true;
	}
}
