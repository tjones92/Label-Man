using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>Who a remark came from. Saved by number: add at the end.</summary>
public enum RemarkSource { Takes, Producer, Booker, Road }

/// <summary>Something said or seen about an act, dated and signed. The booker's entries keep the room's running totals,
/// so he can compare then with now.</summary>
public sealed class ActRemark {
	public string ArtistId { get; set; }
	public int Day { get; set; }
	public RemarkSource Source { get; set; }
	public string From { get; set; }
	public string Text { get; set; }
	public string RoomId { get; set; }
	public int Sets { get; set; }
	public int Arrivals { get; set; }
	public float Stayed { get; set; }
}

/// <summary>
/// LiveTouringDirective.md §3.6, three more ways of hearing about an act (--rehearsal-room): what the takes showed, what a
/// hired producer thinks, and what a booker says about how they go in the room. Takes and the booker report facts; the
/// producer gives an opinion that can be wrong, and signs it. No numbers reach the page.
/// </summary>
public partial class PlayerDesk {
	public const int RemarksKept = 8;
	private readonly List<ActRemark> remarks = new();

	public IReadOnlyList<ActRemark> RemarksFor(string artistId) =>
		remarks.Where(r => r.ArtistId == artistId).OrderByDescending(r => r.Day).ToList();

	private void AddRemark(ActRemark remark) {
		remarks.Add(remark);
		var mine = remarks.Where(r => r.ArtistId == remark.ArtistId).ToList();
		if (mine.Count > RemarksKept) {
			// Keep each room's latest booker entry: it is what he compares against next time.
			var drop = mine.FirstOrDefault(r => r.Source != RemarkSource.Booker || mine.Any(n => n != r && n.RoomId == r.RoomId && n.Day >= r.Day));
			remarks.Remove(drop ?? mine[0]);
		}
	}

	/// <summary>A date at the console is over, printed or scrapped.</summary>
	internal void StudioDateRemarks(PendingSession session) {
		if (session?.Room?.Id != null && session.Room.Id == OwnedRoomId && OfficeCrew(OfficeRole.Engineer) is { Paused: false } own)
			NoticedAtSession(ArtistManager.Instance?.GetArtist(session.ArtistId), own.Name, session.ParticipantIds, session.SessionId);
		if (!BandLife.RehearsalRoom || session == null) return;
		SimulatedArtist act = ArtistManager.Instance?.GetArtist(session.ArtistId);
		if (act == null || act.labelId != Label?.labelId) return;
		var lines = new List<string>();
		foreach (SessionCut cut in session.Cuts) {
			// Passes the band played; overdubs, splices and processing are not takes of the band.
			var passes = cut.Takes.Where(t => t.Work == null || t.Work.Derivation == StudioDerivation.None).ToList();
			if (passes.Count == 0) continue;
			var broke = passes.Where(t => t.Incomplete && !t.FalseStart).ToList();
			string line = $"\u201c{cut.Choice.Title}\u201d: {(passes.Count == 1 ? "one take" : $"{passes.Count} takes")}";
			var worst = broke.Where(t => t.FaultPersonId != null).GroupBy(t => t.FaultPersonId)
				.OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal).FirstOrDefault();
			string who = worst == null ? null : act.members.FirstOrDefault(m => m.personId == worst.Key)?.firstName;
			if (broke.Count == 0) line += passes.Count == 1 ? ", and it held together." : ", none of them broke down.";
			else {
				line += $", {(broke.Count == 1 ? "one broke down" : $"{broke.Count} broke down")}";
				line += who == null ? "." : worst.Count() == broke.Count ? $", on {who}'s part."
					: worst.Count() > 1 ? $", more than once on {who}'s part." : $", one of them on {who}'s part.";
			}
			lines.Add(line);
		}
		if (lines.Count == 0) return;
		AddRemark(new ActRemark { ArtistId = act.artistId, Day = SceneDay, Source = RemarkSource.Takes, From = "In the studio", Text = string.Join(" ", lines) });
		ProducerRemark(session, act);
	}

	private void ProducerRemark(PendingSession session, SimulatedArtist act) {
		var hire = session.Hires.FirstOrDefault(h => h.Kind == StudioHireKind.Producer);
		if (hire == null || session.Cuts.Sum(c => c.Takes.Count) < 2) return;
		Musician producer = ArtistManager.Instance?.GetMusician(hire.PersonId);
		var floor = act.members.Where(m => m.isActive && session.ParticipantIds.Contains(m.personId) && m.personId != hire.PersonId)
			.OrderBy(m => m.personId, StringComparer.Ordinal).ToList();
		if (producer == null || floor.Count == 0) return;
		string key = $"remark|{hire.PersonId}|{session.SessionId}";
		float doubt = 0.04f + 0.18f * (1f - Mathf.Clamp(hire.Skill, 0f, 1f));
		// What they listen for comes from who they are, as their leaning does.
		bool ideas = producer.creativity > .70f, reader = !ideas && producer.sightReading > .75f;
		float Heard(Musician m) => (ideas ? m.creativity : reader ? (m.isLeadVocalist ? m.vocalControl : m.instrumentalSkill) : m.stagePresence)
			+ doubt * BandLife.Normal(key + "|" + m.personId);
		var ranked = floor.Select(m => (m, score: Heard(m))).OrderByDescending(x => x.score).ThenBy(x => x.m.personId, StringComparer.Ordinal).ToList();
		bool praise = floor.Count == 1 ? ranked[0].score >= .5f : BandLife.Unit(key + "|which") < .5f;
		Musician pick = praise ? ranked[0].m : ranked[^1].m;
		string opinion = ideas
			? praise ? $"{pick.firstName} is where your ideas will come from." : $"{pick.firstName} waits to be told what to play."
			: reader
				? praise ? $"{pick.firstName} is the one I'd build the record around." : $"{pick.firstName} is the weak chair in that band."
				: praise ? $"{pick.firstName} plays like there's a room full of people." : $"The red light gets to {pick.firstName}.";
		// A guess about what is still to come: it can be wrong, and nobody is ever told they have arrived.
		var young = floor.Where(m => m.ceilingInstrumental > 0f && m.GetAge(YearNow) <= 24)
			.Select(m => (m, room: m.ceilingInstrumental - m.instrumentalSkill + 1.5f * doubt * BandLife.Normal(key + "|ceil|" + m.personId)))
			.Where(x => x.room > .18f).OrderByDescending(x => x.room).Select(x => x.m).FirstOrDefault();
		if (young != null) opinion += $" {young.firstName} is {young.GetAge(YearNow)} and hasn't found the top of it.";
		AddRemark(new ActRemark { ArtistId = act.artistId, Day = SceneDay, Source = RemarkSource.Producer, From = hire.Name, Text = opinion });
	}

	/// <summary>His words for the room's running record, against what it showed when he last spoke. Null: nothing new.</summary>
	internal static string BookerSays((int Sets, int Arrivals, float Stayed) now, ActRemark last) {
		if (now.Sets < 3) return null;
		if (last == null || last.Sets == 0) {
			float stayed = now.Stayed / now.Sets;
			return stayed >= .65f ? "They hold my room." : stayed < .50f ? "Half the room talks over them."
				: "They do all right. Nobody comes for them and nobody leaves on their account.";
		}
		// Too few nights since he last said anything.
		if (now.Sets - last.Sets < 2) return null;
		float before = last.Stayed / last.Sets, since = (now.Stayed - last.Stayed) / (now.Sets - last.Sets);
		float came = (float)last.Arrivals / last.Sets, comes = (float)(now.Arrivals - last.Arrivals) / (now.Sets - last.Sets);
		return since - before >= .07f ? "They used to thin my room out. Now people stay."
			: before - since >= .07f ? "People used to stay for them. Lately they drift to the bar."
			: came >= 1f && comes >= came * 1.25f ? "More people are coming in asking for them."
			: "About what they always do.";
	}

	/// <summary>What the booker says when you ask him about an act he has had in: only what his own nights show.</summary>
	private string BookerRemark(SceneRoomProfile room, SimulatedArtist act) {
		if (!BandLife.RehearsalRoom || act.labelId != Label?.labelId) return null;
		var now = LocalSceneRoomService.DrawTotals(room.Id, act.artistId);
		var last = remarks.Where(r => r.ArtistId == act.artistId && r.Source == RemarkSource.Booker && r.RoomId == room.Id)
			.OrderByDescending(r => r.Day).FirstOrDefault();
		string said = BookerSays(now, last);
		if (said == null) return null;
		AddRemark(new ActRemark { ArtistId = act.artistId, Day = SceneDay, Source = RemarkSource.Booker, From = room.ContactName,
			RoomId = room.Id, Text = said, Sets = now.Sets, Arrivals = now.Arrivals, Stayed = now.Stayed });
		bool thinning = last is { Sets: > 0 } && said.Contains("drift to the bar", StringComparison.Ordinal);
		if (BookerConfides(room, act, thinning) is { } aside) said += " " + aside;
		return $"{room.ContactName}: \"{said}\"";
	}
}
