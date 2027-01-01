using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

// ============================================================================================
// MATTERS (SimTools/EncounterDirective.md §5): something true that people would rather control, and who knows it.
//
// A matter is read from the sim, never invented: the first kind is a member who is using (Musician.substanceLoad). The
// ledger stores only what somebody was told or saw, with how they came by it, so nobody can speak of a thing without a
// route to it. Player-only: no AI code reads any of this, and no line or draw here touches the shared RNG.
// ============================================================================================

/// <summary>What a fact is about. Saved by number: add at the end.</summary>
public enum FactAbout {
	Using,          // the subject is using
	YouKnow,        // that the label man knows, or has been asking
	YouNamedThem,   // that the label man gave this person's name as his source
	Affair,         // the subject is seeing a bandmate's husband, wife or steady
	CreditOwed,     // the subject's name should be on a song and isn't
	Bluff,          // the subject was told a story to get them signed
}

/// <summary>How somebody came to know. Saved by number: add at the end.</summary>
public enum FactRoute { Saw, ToldByBooker, ToldByBandmate, Admitted, ToldByYou, YouPressed, YouDid, LeftOffLabel, ToldByManager, ToldByStaff }

/// <summary>One thing one person knows. Field names are the save format.</summary>
public sealed class KnownFact {
	public const string You = "you", Manager = "manager|", Staff = "staff|";
	/// <summary>Told you in confidence: naming them costs you what they would have told you next.</summary>
	[JsonIgnore] public bool InConfidence => Route is FactRoute.ToldByBooker or FactRoute.ToldByManager or FactRoute.ToldByStaff;
	/// <summary>What kind of person an id belongs to, as the route they would tell you by.</summary>
	public static FactRoute ViaOf(string id) => id?.StartsWith(Manager, StringComparison.Ordinal) == true ? FactRoute.ToldByManager
		: id?.StartsWith(Staff, StringComparison.Ordinal) == true ? FactRoute.ToldByStaff : FactRoute.ToldByBooker;
	public FactAbout About { get; set; }
	/// <summary>For <see cref="FactAbout.YouKnow"/> and <see cref="FactAbout.YouNamedThem"/>: which matter. Older saves: using.</summary>
	public FactAbout Of { get; set; }
	public string ArtistId { get; set; }
	public string SubjectId { get; set; }
	/// <summary>A person id, a room id for its booker, <see cref="Manager"/> or <see cref="Staff"/> plus who, or <see cref="You"/>.</summary>
	public string KnowerId { get; set; }
	public FactRoute Route { get; set; }
	public string FromId { get; set; }
	public string FromName { get; set; }
	/// <summary>The other person in it: whose partner it is, or whose name is on the song instead.</summary>
	public string OtherId { get; set; }
	/// <summary>The song, for a credit.</summary>
	public string ThingId { get; set; }
	public string Thing { get; set; }
	/// <summary>The booker whose name went along with it, if you gave one.</summary>
	public string NamedId { get; set; }
	public string NamedName { get; set; }
	public int Day { get; set; }
	/// <summary>Staff who saw it while running a date.</summary>
	public bool AtSession { get; set; }
	/// <summary>They have already acted on it (come to see you, told somebody).</summary>
	public bool Used { get; set; }
}

/// <summary>Who knows what. Small and saved whole.</summary>
public sealed class MatterLedger {
	public List<KnownFact> Facts { get; set; } = new();
	/// <summary>Checks that failed, by the state they were rolled on. A changed state is a new key, so it reopens.</summary>
	public List<string> FailedChecks { get; set; } = new();

	public KnownFact Find(string knowerId, string subjectId, FactAbout about, FactRoute? route = null, FactAbout of = FactAbout.Using) => Facts.FirstOrDefault(f =>
		f.KnowerId == knowerId && f.SubjectId == subjectId && f.About == about && f.Of == of && (route == null || f.Route == route));
	public bool Knows(string knowerId, string subjectId, FactAbout about = FactAbout.Using) => Find(knowerId, subjectId, about) != null;
	/// <summary>How many separate people have told you, yourself included.</summary>
	public int YourSources(string subjectId) => Facts.Count(f => f.KnowerId == KnownFact.You && f.SubjectId == subjectId && f.About == FactAbout.Using);

	/// <summary>Records a fact once per knower, matter and teller.</summary>
	public KnownFact Learn(KnownFact fact) {
		var had = Facts.FirstOrDefault(f => f.KnowerId == fact.KnowerId && f.SubjectId == fact.SubjectId && f.About == fact.About && f.Of == fact.Of &&
			f.Route == fact.Route && f.FromId == fact.FromId);
		if (had != null) { had.NamedId ??= fact.NamedId; had.NamedName ??= fact.NamedName; return had; }
		Facts.Add(fact);
		return fact;
	}

	/// <summary>The matter is over (clean, or gone). A booker who was named remembers it anyway.</summary>
	public void Close(string subjectId, FactAbout about = FactAbout.Using) {
		Facts.RemoveAll(f => f.SubjectId == subjectId && (f.About == about || f.About == FactAbout.YouKnow && f.Of == about));
		string checks = about == FactAbout.Using ? "matter|press|" : $"matter|{about}|";
		FailedChecks.RemoveAll(k => k.StartsWith(checks, StringComparison.Ordinal) && k.Contains($"|{subjectId}|", StringComparison.Ordinal));
	}
}

/// <summary>What the player can do in a conversation about a matter.</summary>
public enum MatterMove { None, Ask, Tell, NameSource, Press, SayNothing, GoToThem, Deny, OwnUp, TellManager }

/// <summary>The words for a matter (<c>Data/matter_lines.json</c>), picked by true facts: most specific first, then not lately heard.</summary>
internal static class MatterLines {
	internal sealed class Def : IExchangeDef {
		[JsonPropertyName("id")] public string Id { get; set; }
		[JsonPropertyName("moment")] public string Moment { get; set; }
		[JsonPropertyName("family")] public string Family { get; set; }
		[JsonPropertyName("requires")] public List<string> Requires { get; set; } = new();
		[JsonPropertyName("lines")] public List<List<string>> Lines { get; set; } = new();
		[JsonIgnore] public IEnumerable<string> Texts => (Lines ?? new()).Where(l => l?.Count == 2).Select(l => l[1]);
	}

	/// <summary>The true facts a line may lean on. Booker is whoever told you: Via says whether that is a booker, their manager or your staff.</summary>
	internal sealed record Scene(Musician Subject, Musician Member, Musician Speaker, string Booker = null,
		bool SourceIsBooker = false, bool BookerNamed = false, bool RoomThinning = false, bool EdgeRaw = false,
		string Thing = null, bool LeftOffLabel = false, bool ToldByMember = false, CourtshipObjection Lie = CourtshipObjection.None,
		FactRoute Via = FactRoute.ToldByBooker, bool ManagerIsFamily = false, bool ToldByStaff = false, bool AtSession = false);

	private static readonly HashSet<string> Moments = new(StringComparer.Ordinal) {
		"booker.confide", "booker.cold", "fork.tell", "fork.hold", "hurt.ask", "hurt.told", "hurt.named", "hurt.press_yes", "hurt.press_no",
		"owner.came", "owner.went", "owner.ask", "owner.press_yes", "owner.press_no", "owner.lie_caught", "owner.lie_held", "owner.named_booker", "owner.named_member",
		"booker.affair", "booker.asking", "affair.fork_tell", "affair.fork_hold", "affair.went", "affair.ask", "affair.press_yes", "affair.press_no", "affair.named_booker",
		"affair.told", "affair.knew", "affair.own", "affair.silence", "affair.lie_caught", "affair.lie_held",
		"credit.came", "credit.told", "credit.own", "credit.lie_caught", "credit.lie_held",
		"bluff.came", "bluff.told", "bluff.own", "bluff.lie_caught", "bluff.lie_held",
		"owner.came_manager", "credit.went",
		"manager.confide", "manager.affair", "manager.told_using", "manager.told_own", "manager.told_affair", "manager.told_wronged",
		"manager.cold", "manager.waiting", "manager.credit", "manager.bluff",
		"staff.confide", "staff.affair", "staff.credit", "staff.cold",
	};
	private static readonly HashSet<string> Predicates = new(StringComparer.Ordinal) {
		"voice.blunt", "voice.evasive", "voice.apologetic", "voice.measured", "subject.heavy", "subject.has_kids",
		"source.booker", "source.manager", "source.staff", "named.booker", "named.manager", "named.staff", "via.booker", "via.manager", "via.staff",
		"manager.family", "at.session", "told.by_staff", "room.thinning", "edge.raw",
		"told.by_member", "credit.label", "credit.other", "partner.married", "lie.songs", "lie.road", "lie.money", "lie.trust", "lie.school", "lie.fun", "lie.cheated",
	};
	private static readonly HashSet<string> Tokens = new(StringComparer.Ordinal) { "subject", "member", "booker", "source", "role", "he", "He", "him", "his", "partner", "thing", "label" };
	private static readonly Lazy<Def[]> Loaded = new(() => ExchangeCore.Load<Def>("res://Data/matter_lines.json"));

	internal static List<string> Lint() {
		var errors = ExchangeCore.Lint(Loaded.Value, Moments, Predicates, Tokens);
		foreach (var e in Loaded.Value)
			if (e.Lines == null || e.Lines.Count == 0 || e.Lines.Any(l => l == null || l.Count != 2 || l[0] is not ("them" or "direction" or "voice")))
				errors.Add($"Malformed lines on {e.Id}");
		// Every moment needs a line anybody can say, or one for each way of talking.
		foreach (string moment in Moments) {
			var here = Loaded.Value.Where(e => e.Moment == moment).ToList();
			bool Says(string need) => here.Any(e => e.Requires.Count == 0 || e.Requires.Count == 1 && e.Requires[0] == need);
			if (!here.Any(e => e.Requires.Count == 0) && !new[] { "via.booker", "via.manager", "via.staff" }.All(Says) && !new[] { "voice.blunt", "voice.evasive", "voice.apologetic", "voice.measured" }.All(Says))
				errors.Add($"Nothing always sayable for {moment}");
		}
		return errors;
	}

	private static bool Meets(string predicate, Scene s) => predicate switch {
		"voice.blunt" => s.Speaker != null && PlayerDesk.VoiceOf(s.Speaker) == MemberVoice.Blunt,
		"voice.evasive" => s.Speaker != null && PlayerDesk.VoiceOf(s.Speaker) == MemberVoice.Evasive,
		"voice.apologetic" => s.Speaker != null && PlayerDesk.VoiceOf(s.Speaker) == MemberVoice.Apologetic,
		"voice.measured" => s.Speaker != null && PlayerDesk.VoiceOf(s.Speaker) == MemberVoice.Measured,
		"subject.heavy" => s.Subject.substanceLoad > 0.55f,
		"subject.has_kids" => s.Subject.hasChildren,
		"source.booker" => s.SourceIsBooker && s.Booker != null && s.Via == FactRoute.ToldByBooker,
		"source.manager" => s.SourceIsBooker && s.Booker != null && s.Via == FactRoute.ToldByManager,
		"source.staff" => s.SourceIsBooker && s.Booker != null && s.Via == FactRoute.ToldByStaff,
		"named.booker" => s.BookerNamed && s.Booker != null && s.Via == FactRoute.ToldByBooker,
		"named.manager" => s.BookerNamed && s.Booker != null && s.Via == FactRoute.ToldByManager,
		"named.staff" => s.BookerNamed && s.Booker != null && s.Via == FactRoute.ToldByStaff,
		"via.booker" => s.Booker != null && s.Via == FactRoute.ToldByBooker,
		"via.manager" => s.Booker != null && s.Via == FactRoute.ToldByManager,
		"via.staff" => s.Booker != null && s.Via == FactRoute.ToldByStaff,
		"manager.family" => s.ManagerIsFamily,
		"at.session" => s.AtSession,
		"told.by_staff" => s.ToldByStaff && s.Booker != null,
		"room.thinning" => s.RoomThinning,
		"edge.raw" => s.EdgeRaw,
		"told.by_member" => s.ToldByMember && s.Member != null,
		"credit.label" => s.LeftOffLabel,
		"credit.other" => !s.LeftOffLabel && s.Member != null,
		"partner.married" => s.Member?.partner?.state == PartnerState.Married,
		"lie.songs" => s.Lie == CourtshipObjection.Songs,
		"lie.road" => s.Lie == CourtshipObjection.Road,
		"lie.money" => s.Lie == CourtshipObjection.Money,
		"lie.trust" => s.Lie == CourtshipObjection.Trust,
		"lie.school" => s.Lie == CourtshipObjection.School,
		"lie.fun" => s.Lie == CourtshipObjection.Fun,
		"lie.cheated" => s.Lie == CourtshipObjection.Cheated,
		_ => false, // fail closed
	};

	/// <summary>The lines for a moment, filled in, and exposed on the desk's ring so the next one differs. Null: nothing fits.</summary>
	internal static List<(string Role, string Text)> Say(string moment, Scene s, List<string> recent, int cap, string key) {
		Def pick = Loaded.Value.Where(e => e.Moment == moment && e.Requires.All(r => Meets(r, s)))
			.OrderBy(e => ExchangeCore.RecencyTier(recent, e.Id, e.Id) == 2 ? 1 : 0)
			// A fact outweighs a way of talking: he says who told him before he says it his way.
			.ThenByDescending(e => e.Requires.Sum(r => r.StartsWith("voice.", StringComparison.Ordinal) ? 2 : 3))
			.ThenBy(e => BandLife.Unit($"matter|{key}|{e.Id}"))
			.ThenBy(e => e.Id, StringComparer.Ordinal).FirstOrDefault();
		if (pick == null) return null;
		ExchangeCore.Expose(recent, pick.Id, pick.Id, cap);
		bool man = s.Subject.isMale;
		return pick.Lines.Select(l => (l[0], ExchangeCore.Fill(l[1], token => token switch {
			"subject" => s.Subject.firstName, "member" => s.Member?.firstName ?? "somebody", "booker" => s.Booker ?? "the booker", "source" => s.Booker == null ? "somebody" : s.Via == FactRoute.ToldByStaff ? s.Booker.Split(' ')[0] : s.Booker,
			"partner" => s.Member?.partner?.name ?? "somebody", "thing" => s.Thing ?? "that song", "label" => PlayerDesk.Instance?.Label?.labelName ?? "the label",
			"role" => s.Subject.primaryRole switch {
				MusicianRole.Drums => "drummer", MusicianRole.Bass => "bass player", MusicianRole.LeadGuitar or MusicianRole.RhythmGuitar => "guitar player",
				MusicianRole.Piano or MusicianRole.Organ => "piano player", MusicianRole.LeadVocals => "singer", _ => "friend " + s.Subject.firstName },
			"he" => man ? "he" : "she", "He" => man ? "He" : "She", "him" => man ? "him" : "her", "his" => man ? "his" : "her", _ => null,
		}))).ToList();
	}
}
