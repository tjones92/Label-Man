using System;
using System.Collections.Generic;
using System.Linq;

public enum SigningPurpose { ImmediateSingle, DevelopingPerformer, LpArtist, FinishedMaster }

// Only outstanding work lives here. The slate owns the money, material and paid master.
public sealed class ArtistDevelopmentPlan {
	public string Label, Artist, Tier, Slot;
	public int Sequence, Signed, Desk, Earliest, Attempts;
	public SigningPurpose Purpose;
	public ReleaseFormat Format => Purpose == SigningPurpose.LpArtist ? ReleaseFormat.Album : ReleaseFormat.Single;
	internal bool OrdinaryLp(ReleaseFormat format, bool enabled) =>
		enabled && format == ReleaseFormat.Album && Format == ReleaseFormat.Single;

	internal static SigningPurpose Classify(SimulatedArtist artist, bool finished, bool albums) =>
		finished ? SigningPurpose.FinishedMaster :
		albums && (artist.primaryGenre == Genre.Jazz || artist.musicianship >= .75f && artist.songwritingAbility >= .65f)
			? SigningPurpose.LpArtist :
		artist.studioPerformance >= .6f || artist.momentum > 0 ? SigningPurpose.ImmediateSingle : SigningPurpose.DevelopingPerformer;

	internal static string Verdict(float read, float expected, int attempts, ReleaseFormat format) {
		if (read >= expected - .10f) return "approve";
		return attempts == 1 && format == ReleaseFormat.Single && read >= expected - .20f ? "recut" : "shelve";
	}
}

// Each point is on the ordinary slate score scale. No forecasts of later chart performance.
internal readonly record struct LabelMemoryRead(int Wait, float Commitment, float Hits, float Retention, float Buzz, float RightsRisk = 0) {
	internal float Bonus => Commitment + Hits + Retention + Buzz - RightsRisk;
	internal static LabelMemoryRead Read(SimulatedArtist artist, int week, int intended, int signed,
		bool alreadyBooked, float orders, float liveDraw = 0, bool rightsPenalty = false, bool rightsRetention = false, bool coolHits = false) {
		int wait = signed < 0 ? -1 : Math.Max(0, week - signed);
		float commitment = wait < 0 ? 0 : 1.25f + Math.Min(3f, wait / 8f);
		float hits = Math.Min(1f, (artist.top40Hits + artist.top10Hits) / 4f);
		if (coolHits && artist.consecutiveFlops >= 3) hits *= .5f;
		// Keep renewable terms in contention. Price the loss of room for slippage over one campaign.
		int margin = artist.contractExpiresWeek - intended;
		float risk = (rightsPenalty || rightsRetention) && artist.contractExpiresWeek > 0 ?
			Math.Clamp(1f - margin / (float)LabelReleaseProgramme.CampaignWeeks, 0f, 1f) : 0f;
		int left = artist.contractExpiresWeek - week;
		float retention = wait >= 0 || alreadyBooked || artist.contractExpiresWeek < intended || left > 26 ? 0 :
			Math.Clamp((artist.weeksSinceLastRelease - 13) / 13f, 0, 1) * (26 - left) / 13f;
		float buzz = wait < 0 ? 0 : Math.Max(0, 1 - wait / 13f) *
			Math.Clamp(artist.momentum + orders / MediaFollowerDemand.BookFloor, 0, 1);
		return new(wait, commitment, hits, rightsRetention ? retention * (1 - risk) : retention, wait < 0 ? 0 : Math.Max(buzz, liveDraw), rightsPenalty ? risk : 0);
	}

	// Input is in ordinary score order. Preserve that order on ties.
	internal static int Choose(IReadOnlyList<(float Score, LabelMemoryRead Read)> slate, bool due, bool album, bool secondPass = false) {
		if (due || slate.Count == 0) return 0;
		int oldest = slate.Max(c => c.Read.Wait);
		float best = float.NegativeInfinity;
		int winner = 0;
		for (int i = 0; i < slate.Count; i++) {
			var (score, read) = slate[i];
			if (read.Wait < oldest && (album || read.Wait >= 0)) continue;
			float adjusted = album ? score : score + read.Bonus;
			if (adjusted > best) { best = adjusted; winner = i; }
		}
		if (secondPass && !album && oldest >= 0 && slate[winner].Read.Wait < 0) {
			for (int i = 0; i < slate.Count; i++) {
				var (score, read) = slate[i];
				if (read.Wait < 0 || read.Wait >= oldest) continue;
				float adjusted = score + read.Bonus;
				if (adjusted > best) { best = adjusted; winner = i; }
			}
		}
		return winner;
	}
}

public partial class CompetitorManager {
	// Only a funded first-single launch on this exact deal can be fulfilled by the LP.
	internal ReleaseSlateItem LinkedSingle(ReleaseSlateItem album) {
		if (album?.Format != ReleaseFormat.Album ||
			ProgrammeState?.Development?.GetValueOrDefault(album.ArtistId) is not { Slot: not null } p ||
			p.Format != ReleaseFormat.Single || p.Label != album.LabelId || p.Sequence != album.ContractSequence) return null;
		return ProgrammeState.ItemsForArtist(p.Artist).FirstOrDefault(i => i.Id == p.Slot &&
			i.Format == ReleaseFormat.Single && LabelReleaseProgramme.IsOpen(i) && DevelopmentFor(i) == p);
	}

	internal void FulfilViaAdvance(ReleaseSlateItem album, string singleId) {
		if (string.IsNullOrEmpty(singleId) || LinkedSingle(album) is not { } single) return;
		// The advance owns the issue and the LP still awaits delivery. Cancel only the redundant
		// session, retaining its original record ID for the shelf and its actual paid cost.
		single.AdvanceIssueId = singleId;
		ReviewSlate(single, ReleaseSlateState.Cancelled, "fulfilled-via-advance");
	}
	internal event Action<ArtistDevelopmentPlan,int,string,ReleaseSlateItem,float,float> OnDevelopment;

	private static int DevelopmentDesks(AILabel label) {
		var ar = label.company?.departments.Find(d => d.department == LabelDepartment.ArtistRepertoire);
		return ar == null ? 0 : (int)Math.Floor(ar.employees + ar.founderEquivalent);
	}

	private int AssignDesk(AILabel label) => Enumerable.Range(1, DevelopmentDesks(label))
		.OrderBy(n => ProgrammeState.Development.Values.Count(p => p.Label == label.labelId && p.Desk == n))
		.FirstOrDefault();

	internal void AssignDevelopment(SimulatedArtist artist, int week, bool finishedMaster = false) {
		var label = GetLabel(artist?.labelId);
		if (label == null || label.isPlayerOwned || label.tier is not (LabelTier.Major or LabelTier.MidTier)) return;
		ProgrammeState ??= new();
		ProgrammeState.Development ??= new(StringComparer.Ordinal);
		var purpose = ArtistDevelopmentPlan.Classify(artist, finishedMaster, enableAlbums);
		var plan = new ArtistDevelopmentPlan { Label = label.labelId, Artist = artist.artistId, Tier = label.tier.ToString(),
			Sequence = artist.contractSequence, Signed = week, Desk = AssignDesk(label), Purpose = purpose,
			Earliest = week + (purpose == SigningPurpose.DevelopingPerformer ? 4 : 0) };
		OnDevelopment?.Invoke(plan, week, "assigned", null, 0, 0);
		// SaleWithAct has already cleared the buyer's read and has its own paid delivery contract.
		if (finishedMaster) {
			ProgrammeState.Development.Remove(plan.Artist);
			OnDevelopment?.Invoke(plan, week, "master-deal", null, 0, 0);
		} else ProgrammeState.Development[plan.Artist] = plan;
	}

	private void MaintainDevelopment() {
		if (ProgrammeState.Development == null) return;
		foreach (var p in ProgrammeState.Development.Values.ToArray()) {
			if (p.Slot != null) continue;
			var label = GetLabel(p.Label);
			bool active = label?.IsActive == true && !label.isPlayerOwned &&
				label.roster.Any(a => a.artistId == p.Artist && a.contractSequence == p.Sequence);
			if (!active || pipelineWeek - p.Signed >= 26) {
				OnDevelopment?.Invoke(p, pipelineWeek, active ? "returned-to-roster" : "rights-ended", null, 0, 0);
				ProgrammeState.Development.Remove(p.Artist);
			} else if (p.Desk == 0 || p.Desk > DevelopmentDesks(label)) p.Desk = AssignDesk(label);
		}
	}

	private ArtistDevelopmentPlan DevelopmentFor(ReleaseSlateItem item) =>
		ProgrammeState?.Development?.GetValueOrDefault(item.ArtistId) is { } p && p.Slot == item.Id &&
		p.Label == item.LabelId && p.Sequence == item.ContractSequence ? p : null;

	// A quote lives only for this one ordinary slot. Losing bids never hold cash.
	private string DevelopmentBid(AILabel label, SimulatedArtist artist, ReleaseFormat format, GameDate intended,
		bool financed, Dictionary<string,float> bids, HashSet<(string Label, int Desk)> busyDesks = null) {
		if (ProgrammeState.Development?.GetValueOrDefault(artist.artistId) is not { } p ||
			p.Label != label.labelId || p.Sequence != artist.contractSequence) return null;
		if (p.OrdinaryLp(format, LabelReleaseProgramme.ParallelLp)) return null;
		if (p.Slot != null || financed || format != p.Format || pipelineWeek < p.Earliest) return "development-plan";
		if (p.Desk == 0) return "development-desk-busy";
		if (busyDesks != null) {
			if (busyDesks.Contains((p.Label, p.Desk))) return "development-desk-busy";
		} else {
			foreach (var q in ProgrammeState.Development.Values)
				if (q.Label == p.Label && q.Desk == p.Desk && q.Slot != null) return "development-desk-busy";
		}
		var decision = BuildDecisionContext(label, artist, intended.year, intended.month);
		float cost = format == ReleaseFormat.Single ? decision.singleProductionCost :
			CalculateAlbumPriorCost(label, artist, intended.year, decision);
		if (!(cost > 0 && label.cashReserves - ProgrammeCommitmentReserve(label) >= cost)) return "development-cash";
		bids.Add(p.Artist, cost);
		return null;
	}

	private void ReviewDevelopmentMaster(AILabel label, SimulatedArtist artist, ReleaseSlateItem item) {
		if (DevelopmentFor(item) is not { } p) return;
		float noise = .30f - .20f * Math.Clamp(label.scoutingAbility, 0, 1);
		float read = Math.Clamp(MasterQuality(item.PreparedRecord) +
			(float)(2 * ProgrammeRoll(label, artist, item.Id + "|desk|" + p.Desk, pipelineWeek, 94) - 1) * noise, 0, 1);
		float expected = artist.CalculateBaseQuality();
		string action = ArtistDevelopmentPlan.Verdict(read, expected, p.Attempts, item.Format);
		OnDevelopment?.Invoke(p, pipelineWeek, action, item, read, expected);
		if (action == "approve") return;
		// A recut consumes a fresh dated slot and fresh money. Keep the first payment sunk.
		if (action == "recut") {
			p.Slot = null;
			p.Earliest = pipelineWeek + 1;
		}
		ReviewSlate(item, ReleaseSlateState.Cancelled, "development-" + action);
	}
}
