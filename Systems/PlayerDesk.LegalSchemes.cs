using System;
using System.Collections.Generic;
using System.Linq;

public enum SchemeKind { SkippedLicence, NameOnSong, LostLetter, TwoSetsOfBooks, HadAWord, NeverSigned }

/// <summary>Something done on the Fixer's advice: when, how much it was worth, and who knew. It stays in the save for good.</summary>
public sealed record LegalScheme {
	public SchemeKind Kind { get; set; }
	public int Day { get; set; }
	public float Amount { get; set; }
	public string SubjectId { get; set; }
	public string RecordId { get; set; }
	public int Quarter { get; set; }
	public string What { get; set; }
	public List<string> Knew { get; set; } = new();
	/// <summary>Somebody who knew has left your employ.</summary>
	public string Loose { get; set; }
	public int FoundDay { get; set; }
}

/// <summary>The Fixer's offer and the Suit's answer to it.</summary>
public sealed record SchemeOffer(SchemeKind Kind, string Title, string Fixer, string Suit);

// ============================================================================================
// THE FIXER'S SCHEMES (LegalDepartmentDesign.md §2.1).
//
// Carelessness is open to everybody. A scheme is a shortcut the Fixer offers at the moment it would pay, and the Suit, at 3 and
// up, says what it's likely to cost. Every one is written down with its date, its amount and who knew. What catches you is
// somebody looking: an accountant, a clerk you let go, the writer hearing it on the radio. None is the only way through.
// ============================================================================================
public partial class PlayerDesk {
	public static int SchemeFixer(SchemeKind kind) => kind switch {
		SchemeKind.SkippedLicence => 2, SchemeKind.NameOnSong or SchemeKind.LostLetter => 3, SchemeKind.TwoSetsOfBooks or SchemeKind.HadAWord => 4, _ => 5
	};
	public bool SchemeOpen(SchemeKind kind) => EffectiveInstinct(ExecutiveVoice.Fixer) >= SchemeFixer(kind);
	private string SuitSays(string line) => EffectiveInstinct(ExecutiveVoice.Suit) >= 3 ? line : null;

	private LegalScheme WriteScheme(SchemeKind kind, string subject, string recordId, float amount, string what, params string[] knew) {
		var scheme = new LegalScheme { Kind = kind, Day = SceneDay, SubjectId = subject, RecordId = recordId, Amount = Money(amount), What = what };
		scheme.Knew.AddRange(knew.Where(k => k != null).Distinct());
		Legal.Schemes.Add(scheme);
		return scheme;
	}

	private LegalScheme SchemeOn(SchemeKind kind, string subject) => secretary?.Account?.Legal?.Schemes.LastOrDefault(s => s.Kind == kind && s.SubjectId == subject);
	/// <summary>The two people in the office who'd see the paper.</summary>
	private string FrontDeskName => OfficeEmployee?.Person.Name;
	private string RoyaltyClerkName => OfficeCrew(OfficeRole.Publishing)?.Name;

	/// <summary>Somebody you've let go knew about it.</summary>
	private void KnowerLeft(string name) {
		foreach (var scheme in Legal.Schemes.Where(s => s.Knew.Contains(name))) scheme.Loose = name;
	}

	// ---- they'll never miss it --------------------------------------------------------------------------------------

	public SchemeOffer SkipOffer(LicensedSide side) {
		if (side == null || side.Licensed || side.Licence?.Kind == LicenceKind.Asked || !SchemeOpen(SchemeKind.SkippedLicence) || SchemeOn(SchemeKind.SkippedLicence, side.SongId) != null) return null;
		float watch = PublisherWatch(side.Publisher);
		string who = watch < .9f ? $"{side.Publisher}? They'll never miss it. Nobody there has looked at a label copy since the war." : watch < 1.2f
			? $"{side.Publisher} gets round to it when a record's on the charts. Short of that, they'll never miss it."
			: $"{side.Publisher} has a man who does nothing else. Not this one.";
		return new(SchemeKind.SkippedLicence, "SAY NOTHING ABOUT IT", who, SuitSays("It's two cents. If they catch it, it's two cents and three times two cents again, and a judge who knows you knew."));
	}

	/// <summary>Leaves a song unlicensed on purpose, filed where nobody will see it. It takes half again as many sales to notice.</summary>
	public bool SkipLicence(string recordId, string songId, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		var side = SideOf(recordId, songId);
		if (SkipOffer(side) == null) { message = "There's nothing to keep quiet about."; return false; }
		if (!DeskSpendMinutes(5)) { message = "There isn't time today."; return false; }
		WriteScheme(SchemeKind.SkippedLicence, songId, recordId, 0f, $"“{side.Title}” went out with no licence, on purpose.", FrontDeskName, RoyaltyClerkName);
		message = $"“{side.Title}” is filed where nobody will look.";
		Changed?.Invoke();
		return true;
	}

	/// <summary>A skip done on the Fixer's advice is quieter than one done by not thinking about it, until somebody who knew leaves.</summary>
	private float SkipCover(string songId) => SchemeOn(SchemeKind.SkippedLicence, songId) is not { } s ? 1f : s.Loose != null ? .7f : 1.6f;
	private bool SkippedKnowingly(string songId) => SchemeOn(SchemeKind.SkippedLicence, songId) != null;

	// ---- put your name on it ----------------------------------------------------------------------------------------

	/// <summary>Why the label can't take a share of this act's songs, or null.</summary>
	public string CutInBlock(SimulatedArtist a) => a == null || a.labelId != Label?.labelId ? "That act isn't on your roster."
		: !SchemeOpen(SchemeKind.NameOnSong) ? $"The Fixer would have to talk you into it. (Fixer {SchemeFixer(SchemeKind.NameOnSong)})" : null;

	public SchemeOffer NameOffer(SimulatedArtist a) => CutInBlock(a) != null ? null : new(SchemeKind.NameOnSong, "PUT YOUR NAME ON IT",
		"Put your name on it. A quarter of the song, as long as it sells. Everybody on Broadway does it.",
		SuitSays("They'll do it because they want the record out. If it hits, they'll remember who wrote it, and so will a lawyer."));

	// ---- lose the letter --------------------------------------------------------------------------------------------

	public SchemeOffer LoseLetterOffer(LegalMatter m) => m == null || m.Yours || !Live(m) || m.LetterLost || m.HearingDay > 0 || m.Denied || !SchemeOpen(SchemeKind.LostLetter) ? null
		: new(SchemeKind.LostLetter, "LOSE THE LETTER", m.Stage == MatterStage.Filed
				? "We never got served. The kid gave it to somebody on the stairs. That's six weeks right there."
				: "What letter? The mail's terrible. The record sells for another six weeks, and then we find it.",
			SuitSays("It doesn't go away. It comes back, and they're angrier, and you've still got to answer it."));

	/// <summary>Six weeks without an answer and without a default. They're a good deal sorer when it turns up.</summary>
	public bool LoseTheLetter(int number, out string message) {
		if (!TryMatter(number, 5, out var m, out message)) return false;
		if (LoseLetterOffer(m) == null) { message = "It won't work on this one."; return false; }
		DeskSpendMinutes(5);
		m.LetterLost = true;
		m.DeadlineDay += LostLetterDays;
		m.Mood = Math.Min(1f, m.Mood + .3f);
		WriteScheme(SchemeKind.LostLetter, m.LetterItem, m.RecordId, m.Demand, $"{m.Other}'s letter was lost on purpose.", FrontDeskName);
		message = $"The letter from {m.Other} has gone missing until about {DayText(m.DeadlineDay)}.";
		m.Log.Add($"{DayText(SceneDay)}: {message}");
		Changed?.Invoke();
		return true;
	}
	public const int LostLetterDays = 42;
}
