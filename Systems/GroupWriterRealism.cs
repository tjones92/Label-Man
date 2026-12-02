using System.Collections.Generic;
using System.Linq;

/// <summary>
/// --group-writer-realism (2026-12-01, SimTools/WriterSongStockDirective.md §10, "Conversion trace"), off unless named.
/// A group's writing is its writer's, not its best member's:
///   1. An act with no flagged writer takes its songwriting from its lead singer (creativity × .8), not from the most
///      creative of all its active members (first screened as --lead-singer-writing-fallback, runs lsw104-*).
///   2. A vocal group that has a writer (the existing 30% roll) makes its most creative member the writer with
///      probability <see cref="MostCreativeWriterShare"/>; otherwise another member, keyed, and the passed-over member
///      starts with <see cref="PassedOverStrain"/> credit-and-money strain toward the writer.
///   3. A member who is away (drafted, jailed, injured) writes nothing for the act until home.
/// Draws only keyed units (<see cref="BandLife.Unit"/>), never the generation stream. Off: unchanged.
/// </summary>
public static class GroupWriterRealism {
	public const string Switch = "--group-writer-realism";
	public static readonly bool Enabled = SimulationArguments.Get().Contains(Switch);
	/// <summary>--group-writer-craft (needs the base switch): no best-member reads in the craft chain either.
	///   4. The act's writer craft is its credited writers' own craft, not blended with the act-level songwriting score.
	///   5. With no flagged writer, the writer book is the lead singer's (×.8), not the most creative member's.
	///   6. Record originality and interpretive reach read the lead-weighted creativity (½ lead, ½ member mean), not the
	///      most creative member.</summary>
	public const string CraftSwitch = "--group-writer-craft";
	public static readonly bool CraftEnabled = Enabled && SimulationArguments.Get().Contains(CraftSwitch);
	public const float MostCreativeWriterShare = 0.85f;
	/// <summary>--group-writer-roll (needs the base switch; 2026-12-01, directive §10 "Writer roll"):
	///   7. A vocal group that has a writer (the same 30% roll) takes it from a member drawn without regard to creativity,
	///      keyed, so the writer's talent is one draw, as a solo's is, not the best of 3-6. A passed-over member who could
	///      write (creativity at least <see cref="SimulatedArtist.MinorWriterCreativityFloor"/>) and writes better than the
	///      chosen one starts with <see cref="PassedOverStrain"/> credit-and-money strain, as under part 2.</summary>
	public const string RollSwitch = "--group-writer-roll";
	public static readonly bool RollEnabled = Enabled && SimulationArguments.Get().Contains(RollSwitch);

	/// <summary>Part 6: half the lead singer's creativity, half the members' mean. A solo reads its own creativity.</summary>
	internal static float LeadWeightedCreativity(IReadOnlyCollection<Musician> members) {
		if (members == null || members.Count == 0) return 0.4f;
		Musician lead = members.FirstOrDefault(m => m.isLeadVocalist) ?? members.First();
		return 0.5f * lead.creativity + 0.5f * members.Average(m => m.creativity);
	}
	public const float PassedOverStrain = 0.15f;

	/// <summary>The members whose creativity counts toward the act's songwriting: active and not away.</summary>
	internal static List<Musician> WritingMembers(List<Musician> activeMembers) {
		var present = activeMembers.Where(m => m.lifeState is MemberLifeState.Active or MemberLifeState.StudioOnly).ToList();
		return present.Count > 0 ? present : activeMembers;
	}

	/// <summary>Part 2: the writer of a vocal group that has one. Called after the lineup is complete.</summary>
	internal static void FlagVocalGroupWriter(SimulatedArtist artist, int year) {
		var byCreativity = artist.members.OrderByDescending(m => m.creativity).ThenBy(m => m.personId, System.StringComparer.Ordinal).ToList();
		Musician smartest = byCreativity[0];
		if (RollEnabled) {
			var byId = artist.members.OrderBy(m => m.personId, System.StringComparer.Ordinal).ToList();
			Musician drawn = byId[System.Math.Min(byId.Count - 1, (int)(BandLife.Unit($"gwr|{artist.artistId}|roll") * byId.Count))];
			drawn.isPrimaryWriter = true;
			if (smartest != drawn && smartest.creativity >= SimulatedArtist.MinorWriterCreativityFloor && smartest.creativity > drawn.creativity)
				BandLifeService.AddStrain(BandLifeService.Edge(artist, smartest, drawn), StrainCause.CreditAndMoney, PassedOverStrain, year);
			return;
		}
		if (byCreativity.Count == 1 || BandLife.Unit($"gwr|{artist.artistId}|writer") < MostCreativeWriterShare) {
			smartest.isPrimaryWriter = true;
			return;
		}
		var others = byCreativity.Skip(1).ToList();
		Musician writer = others[System.Math.Min(others.Count - 1, (int)(BandLife.Unit($"gwr|{artist.artistId}|who") * others.Count))];
		writer.isPrimaryWriter = true;
		BandLifeService.AddStrain(BandLifeService.Edge(artist, smartest, writer), StrainCause.CreditAndMoney, PassedOverStrain, year);
	}

	/// <summary>Part 3: an away or returning member changes who is writing. Off: nothing (stats keep their legacy timing).</summary>
	internal static void OnPresenceChanged(SimulatedArtist artist) {
		if (Enabled) artist?.RecalculateStats();
	}
}
