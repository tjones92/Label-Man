using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>Opt-in behavior boundary. Scores are internal decisions; never player reads.</summary>
public static class PolarSongBehavior {
	// Material builders do not commit performances or change the act. Reuse pure
	// derivations only until that one source-selection call returns.
	private static MaterialEvaluation activeEvaluation;
	internal sealed class MaterialEvaluation : IDisposable {
		private readonly MaterialEvaluation previous;
		internal readonly Dictionary<(SimulatedArtist, AILabel, PolarSessionContext, PolarSongTable), ActProfile> Acts = new();
		internal readonly Dictionary<(Genre, PolarSongTable), MarketTasteSnapshot> Tastes = new();
		internal readonly Dictionary<(SongComposition, SongMasterMetadata, ActProfile, Genre, int, int, string), PolarArrangementProposal> Proposals = new();
		internal MaterialEvaluation() { previous = activeEvaluation; activeEvaluation = this; }
		public void Dispose() => activeEvaluation = previous;
	}
	internal static MaterialEvaluation EvaluateMaterial() => new();
	private static ActProfile ActFor(SimulatedArtist artist, AILabel label, PolarSessionContext session, PolarSongTable table) {
		if (activeEvaluation == null) return PolarActProfileDeriver.Derive(artist, label, session, table);
		var key = (artist, label, session, table);
		if (!activeEvaluation.Acts.TryGetValue(key, out var act))
			activeEvaluation.Acts.Add(key, act = PolarActProfileDeriver.Derive(artist, label, session, table));
		return act;
	}
	public static bool UsePolarFitSelection = true; // Normal new games; saves retain their own setting.
	// Headless causal probes only. Never persisted as gameplay settings.
	internal static bool AuditLegacyRealization, AuditLegacyPromotion;
	internal static bool AuditNoHookCeiling, AuditNoCapabilityPenalty, AuditNoCriticAdjustment, AuditNoMomentConversion;
	internal static bool AuditOriginalRealization;
	// Scoped, cached fixed-world probe adapters. Never set by gameplay or persisted.
	internal static Func<SongComposition, SimulatedArtist, MaterialFit?> AuditLiveFit;
	internal static Func<SongComposition, SimulatedArtist, PolarArrangementProposal> AuditLiveProposal;
	internal static float ExecutionFactor(float capability) {
		if (AuditNoCapabilityPenalty) return 1;
		var table = PolarSongTable.Current;
		// Minor fit uncertainty is not a universal execution tax. Severe mismatches
		// retain the original maximum loss; the original probe keeps its old curve.
		float shortfall = AuditOriginalRealization ? 1 - capability :
			Mathf.Clamp((table.N("executionFullCapability") - capability) / table.N("executionFullCapability"), 0, 1);
		return 1 - shortfall * table.N("executionPenalty");
	}
	internal static float RealizeHook(float performanceHook, float compositionHook) {
		var table = PolarSongTable.Current;
		// Composition craft is material for the performance, never a demand-axis bonus.
		// A hard min lost the upside of strong songs while taxing every weaker one.
		if (AuditOriginalRealization) return AuditNoHookCeiling ? performanceHook : Mathf.Min(performanceHook, compositionHook);
		float hook = Mathf.Lerp(performanceHook, compositionHook, table.N("recordingHookBlend"));
		return AuditNoHookCeiling ? hook : Mathf.Lerp(hook, Mathf.Min(hook, compositionHook), table.N("hookCeilingStrength"));
	}
	internal static float PromotionRealizationFactor(AlbumTrack track) {
		if (AuditOriginalRealization) return 1;
		var table = PolarSongTable.Current;
		float hookWeight = table.N("recordingQualityHookWeight"), productionWeight = table.N("recordingQualityProductionWeight");
		float quality = Mathf.Clamp(track.hookStrength * hookWeight + track.productionQuality * productionWeight +
			track.danceability * (1 - hookWeight - productionWeight), 0, 1);
		return Mathf.Lerp(1, quality, table.N("promotionRealizationWeight"));
	}
	private static Dictionary<Genre, MarketTasteSnapshot> tastes = new();
	private static readonly Dictionary<Genre, HashSet<string>> observedIdSets = new();
	private static readonly Dictionary<Genre, string[]> observedIdArrays = new();
	private static readonly Dictionary<(Genre Genre, PolarSongTable Table), MarketTasteSnapshot> shrunkTasteCache = new();
	public static Dictionary<Genre, MarketTasteSnapshot> CaptureTaste() => new(tastes);
	public static void RestoreTaste(Dictionary<Genre, MarketTasteSnapshot> saved) {
		tastes = new(saved ?? new());
		observedIdSets.Clear();
		observedIdArrays.Clear();
		shrunkTasteCache.Clear();
	}
	public static void ResetTaste() {
		tastes.Clear();
		observedIdSets.Clear();
		observedIdArrays.Clear();
		shrunkTasteCache.Clear();
	}
	public static MarketTasteSnapshot ShrinkTaste(MarketTasteSnapshot raw, Genre genre, PolarSongTable table, float? pseudoCount = null) {
		if (raw == null) return null; // No evidence retains the existing constant startup moment.
		float k = pseudoCount ?? table.N("tastePseudoCount");
		if (!float.IsFinite(k) || k <= 0) throw new ArgumentOutOfRangeException(nameof(pseudoCount));
		// Older saves did not retain IDs: their last-week count is a lower bound, not
		// additive evidence (the same singles may still be charting after loading).
		int n = raw.observationSchemaVersion > 0 ? Math.Max(raw.legacyObservationCount, raw.observedRecordIds?.Length ?? 0) : raw.observations;
		var center = table.Prior(genre).Identity;
		return new MarketTasteSnapshot { asOfWeek = raw.asOfWeek, observations = raw.observations,
			identity = Enumerable.Range(0, SongProfile.IdentityCount).Select(i => (n * raw.identity[i] + k * center[i]) / (n + k)).ToArray() };
	}
	private static MarketTasteSnapshot TasteFor(Genre genre, PolarSongTable table) {
		var key = (genre, table);
		if (activeEvaluation != null && activeEvaluation.Tastes.TryGetValue(key, out var cached)) return cached;
		MarketTasteSnapshot taste;
		if (PolarSongTable.AuditLegacyRepair) {
			taste = tastes.GetValueOrDefault(genre);
		} else {
			if (!shrunkTasteCache.TryGetValue(key, out taste)) {
				taste = ShrinkTaste(tastes.GetValueOrDefault(genre), genre, table);
				if (shrunkTasteCache.Count >= 1024) shrunkTasteCache.Clear();
				shrunkTasteCache[key] = taste;
			}
		}
		if (activeEvaluation != null) activeEvaluation.Tastes.Add(key, taste);
		return taste;
	}
	public static SongMasterMetadata Reference(SongComposition song, int year, string explicitId = null) {
		var master = PolarSongMetadataService.Get(explicitId);
		if (explicitId != null) return master != null && master.songId == song.songId && master.recordingYear <= year ? master : null;
		// Only known completed releases, never an unshipped master or a future outcome.
		// The latest recording (then the ordinal-first id) almost always qualifies, so find it in one pass and
		// sort the rest only when it does not. A popular standard carries many recordings; sorting them per
		// material choice was ~2% of a late window.
		var recordings = song.recordings;
		if (recordings == null || recordings.Count == 0) return null;
		SongRecordingMemory latest = null;
		foreach (var r in recordings)
			if (r.year <= year && (latest == null || r.year > latest.year ||
				r.year == latest.year && StringComparer.Ordinal.Compare(r.recordId, latest.recordId) < 0)) latest = r;
		if (latest == null) return null;
		master = PolarSongMetadataService.Get(latest.recordId);
		if (master != null && master.songId == song.songId && master.recordingYear <= year) return master;
		foreach (var memory in recordings.Where(r => r.year <= year)
			.OrderByDescending(r => r.year).ThenBy(r => r.recordId, StringComparer.Ordinal)) {
			master = PolarSongMetadataService.Get(memory.recordId);
			if (master != null && master.songId == song.songId && master.recordingYear <= year) return master;
		}
		return null; // Explicit demo inference for historical catalogue without a known master.
	}
	public static MaterialFit Fit(SongComposition song, SimulatedArtist artist, Genre genre, int year,
		string referenceId = null, PolarSessionContext session = null, AILabel label = null) {
		var cached = AuditLiveFit?.Invoke(song, artist);
		if (cached.HasValue) return cached.Value;
		var table = PolarSongTable.Current;
		var reference = Reference(song, year, referenceId);
		return PolarMaterialFit.Compute(SongProfileDeriver.Derive(song, reference?.taxonomy ?? song.demoTaxonomy, table),
			ActFor(artist, label ?? ChartManager.Instance?.GetLabelById(artist.labelId), session, table),
				TasteFor(genre, table), (ChartManager.Instance?.GetCurrentChartWeek() ?? 0) + 1, table);
	}
	internal static float SelectionScore(MaterialFit fit) {
		var table = PolarSongTable.Current;
		return fit.Capability * table.N("selectionCapability") + fit.Identity * table.N("selectionIdentity") + fit.Moment * table.N("selectionMoment");
	}
	// Same pure rule and standing as player booking. Callers supply the actual songbook state.
	internal static bool Refuses(MaterialFit fit, SimulatedArtist artist, bool emptySongbook, float thresholdScale = 1f) =>
		PolarMaterialFit.WouldRefuse(fit, artist.evolution?.artisticAmbition ?? .5f,
			PolarPlayerPerception.Standing(artist), emptySongbook, PolarSongTable.Current, thresholdScale);
	// Autonomous commission/live-set decision only; player catalogues do not call this ordering.
	internal static IEnumerable<SongComposition> SuitableSongs(IEnumerable<SongComposition> pool, SimulatedArtist artist, int year) =>
		pool.Where(s => s != null && s.originYear <= year).DistinctBy(s => s.songId)
			.Select(s => new { Song = s, Score = SelectionScore(Fit(s, artist, artist.primaryGenre, year)) })
			.OrderByDescending(x => x.Score)
			.ThenByDescending(x => LiveRepertoire.Preference(x.Song, artist, year, TimeManager.Instance?.CurrentDate.month ?? 1))
			.ThenBy(x => RepertoireTaxonomy.Hash(artist.artistId + "|collision|" + x.Song.songId)).Select(x => x.Song);
	internal static PolarArrangementProposal LiveProposal(SongComposition song, SimulatedArtist artist, int year) =>
		Prepare(new SelectedSongMaterial { Song = song, IsCover = true }, artist,
			SongMaterialSelectionService.LiveKey($"live:{artist.artistId}:{year}:{song.songId}", artist.primaryGenre), artist.primaryGenre, year).PolarProposal;
	internal static IEnumerable<SongComposition> RankLive(IEnumerable<SongComposition> pool, SimulatedArtist artist, int year) {
		if(LiveRepertoire.AuditPhase<3)return LegacyAuditRanking(pool,artist,year);
		int month = TimeManager.Instance?.CurrentDate.month ?? 1;
		var candidates=pool.Where(s=>s!=null&&s.originYear<=year&&LiveRepertoire.EligibleLive(s,artist)).DistinctBy(s=>s.songId).Select(s=>(
			Song: s,
			Score: SelectionScore(UsePolarFitSelection ? LiveProposal(s,artist,year).fit : Fit(s,artist,artist.primaryGenre,year)),
			Pref: LiveRepertoire.Preference(s,artist,year,month),
			Hash: RepertoireTaxonomy.Hash(artist.artistId+"|collision|"+s.songId),
			Ballad: s.demoTaxonomy?.pace=="slow"
		)).ToArray();
		if(candidates.Length==0)return Array.Empty<SongComposition>();
		float best=candidates[0].Score;
		for(int i=1;i<candidates.Length;i++) if(candidates[i].Score>best) best=candidates[i].Score;
		float window=PolarRepertoireTable.Current.N("suitabilityWindow");
		float balladBalance=PolarRepertoireTable.Current.N("balladBalance");
		bool smooth=LiveRepertoire.Affinity(artist)!=null&&LiveRepertoire.AuditSmoothRanking;
		return Ranked();
		System.Collections.Generic.IEnumerable<SongComposition> Ranked() {
			var remaining=new List<(SongComposition Song, float Score, float Pref, ulong Hash, bool Ballad)>(candidates);
			int chosen=0;bool hasBallad=false;
			while(remaining.Count>0) {
				if(hasBallad || (chosen>0 && balladBalance==0f)) {
					// Once a ballad is chosen (or bonus is zero), the ordering never changes again.
					remaining.Sort((a,b) => {
						float pa = smooth ? a.Score + window * a.Pref : -(int)((best - a.Score) / window);
						float pb = smooth ? b.Score + window * b.Pref : -(int)((best - b.Score) / window);
						int cmp = pb.CompareTo(pa);
						if(cmp!=0) return cmp;
						cmp = b.Pref.CompareTo(a.Pref);
						if(cmp!=0) return cmp;
						return a.Hash.CompareTo(b.Hash);
					});
					for(int i=0;i<remaining.Count;i++) yield return remaining[i].Song;
					yield break;
				}
				float bonus = chosen>0 ? balladBalance : 0f;
				int bestIdx = 0;
				float bestPref = remaining[0].Pref + (remaining[0].Ballad ? bonus : 0f);
				float bestPrimary = smooth ? remaining[0].Score + window * bestPref : -(int)((best - remaining[0].Score) / window);
				ulong bestHash = remaining[0].Hash;
				for(int i=1;i<remaining.Count;i++) {
					var c = remaining[i];
					float pref = c.Pref + (c.Ballad ? bonus : 0f);
					float primary = smooth ? c.Score + window * pref : -(int)((best - c.Score) / window);
					if(primary > bestPrimary || (primary == bestPrimary && (pref > bestPref || (pref == bestPref && c.Hash < bestHash)))) {
						bestIdx = i; bestPrimary = primary; bestPref = pref; bestHash = c.Hash;
					}
				}
				var next = remaining[bestIdx];
				remaining.RemoveAt(bestIdx);
				chosen++; hasBallad |= next.Ballad;
				yield return next.Song;
			}
		}
	}
	// Kept solely as the causal comparator; never reached by normal play.
	private static IEnumerable<SongComposition> LegacyAuditRanking(IEnumerable<SongComposition> pool,SimulatedArtist artist,int year)=>
		pool.Where(s=>s!=null&&s.originYear<=year).DistinctBy(s=>s.songId).OrderByDescending(s=>SelectionScore(Fit(s,artist,artist.primaryGenre,year)))
			.ThenByDescending(s=>s.primaryGenre==artist.primaryGenre).ThenBy(s=>s.songId,StringComparer.Ordinal);
	public static SelectedSongMaterial Prepare(SelectedSongMaterial material, SimulatedArtist artist, Record record,
		Genre genre, int year, AILabel label = null, PolarSessionContext session = null) {
		if (!UsePolarFitSelection || material?.Song == null) return material;
		if (record.recordId?.StartsWith("live:", StringComparison.Ordinal) == true && AuditLiveProposal != null) {
			material.PolarProposal = AuditLiveProposal(material.Song, artist);
			return material;
		}
		var reference = material.IsCover ? Reference(material.Song, year, material.ReferenceSubjectId ?? material.OriginalRecordId) : null;
		var table = PolarSongTable.Current;
		var act = ActFor(artist, label ?? ChartManager.Instance?.GetLabelById(artist.labelId), session, table);
		int week = (ChartManager.Instance?.GetCurrentChartWeek() ?? 0) + 1;
		var key = (material.Song, reference, act, genre, year, week, record.recordId);
		PolarArrangementProposal proposal;
		if (artist.projectSound != null || activeEvaluation == null || !activeEvaluation.Proposals.TryGetValue(key, out proposal)) {
			proposal = PolarCoverResolver.Propose(material.Song, reference, act, genre, year, week, record.recordId, TasteFor(genre, table), table,
				artist.projectSound, label?.productionQuality ?? artist.studioPerformance);
			if (artist.projectSound == null && activeEvaluation != null) activeEvaluation.Proposals.Add(key, proposal);
		}
		material.PolarProposal = proposal;
		material.ReferenceSubjectId = reference?.masterId ?? "demo:" + material.Song.songId;
		material.OriginalRecordId = reference?.masterId;
		material.OriginalArtistId = reference?.artistId;
		if (material.IsCover && !AuditLegacyRealization) material.ArrangementOriginality = proposal.fit.Stretch;
		return material;
	}
	public static void ObserveCompletedWeek(IEnumerable<RecordRuntimeData> chart, int week) {
		if (!UsePolarFitSelection) return;
		var table = PolarSongTable.Current;
		foreach (var group in chart.Where(r => r?.baseRecord?.format == ReleaseFormat.Single).GroupBy(r => r.baseRecord.primaryGenre)) {
			if (tastes.TryGetValue(group.Key, out var prior) && prior.asOfWeek >= week) continue;
			var profiles = group.Select(r => {
				var song = CompositionCatalogService.GetSong(r.baseRecord.songId);
				return song == null ? null : SongProfileDeriver.Derive(song, PolarSongMetadataService.Get(r.baseRecord.PlugMasterId)?.taxonomy ?? song.demoTaxonomy, table);
			}).Where(p => p != null).ToArray();
			if (profiles.Length == 0) continue;
			var taste = new MarketTasteSnapshot { asOfWeek = week, observations = profiles.Length };
			if (!PolarSongTable.AuditLegacyRepair) {
				taste.observationSchemaVersion = 1;
				taste.legacyObservationCount = prior == null ? 0 : prior.observationSchemaVersion > 0 ? prior.legacyObservationCount : prior.observations;
				if (!observedIdSets.TryGetValue(group.Key, out var idSet)) {
					idSet = new HashSet<string>(prior?.observedRecordIds ?? Array.Empty<string>(), StringComparer.Ordinal);
					observedIdSets[group.Key] = idSet;
				}
				bool added = false;
				foreach (var r in group) {
					if (idSet.Add(r.baseRecord.recordId)) added = true;
				}
				if (added || !observedIdArrays.TryGetValue(group.Key, out var sortedIds)) {
					sortedIds = new string[idSet.Count];
					idSet.CopyTo(sortedIds);
					Array.Sort(sortedIds, StringComparer.Ordinal);
					observedIdArrays[group.Key] = sortedIds;
				}
				taste.observedRecordIds = sortedIds;
			}
			for (int i = 0; i < SongProfile.IdentityCount; i++) {
				float mean = profiles.Average(p => p.axes[SongProfile.DemandCount + i]);
				taste.identity[i] = prior == null ? mean : SongProfileDeriver.Lerp(prior.identity[i], mean, table.N("tasteDrift"));
			}
			tastes[group.Key] = taste;
			// Invalidate cached shrunk snapshots for this genre (typically 1 entry per active table).
			if (shrunkTasteCache.Count > 0) {
				shrunkTasteCache.Remove((group.Key, table));
				if (shrunkTasteCache.Count > 0) {
					List<(Genre, PolarSongTable)> stale = null;
					foreach (var k in shrunkTasteCache.Keys)
						if (k.Genre == group.Key) (stale ??= new()).Add(k);
					if (stale != null) foreach (var k in stale) shrunkTasteCache.Remove(k);
				}
			}
		}
	}
	public static PolarFitSnapshot CommittedFit(Record record) => UsePolarFitSelection && record?.format == ReleaseFormat.Single
		? PolarSongMetadataService.Get(record.PlugMasterId)?.realizedFit : null;
	public static float CriticCraft(float craft, Record record) {
		if (AuditLegacyRealization || AuditNoCriticAdjustment) return craft;
		var fit = CommittedFit(record);
		return fit == null ? craft : Mathf.Clamp(craft * (1 - (1 - fit.identity) * PolarSongTable.Current.N("criticIdentityPenalty")), 0, 1);
	}
	public static float MomentMultiplier(Record record) {
		if (AuditLegacyRealization || AuditNoMomentConversion) return 1;
		var fit = CommittedFit(record);
		return fit == null || !fit.hasMarketEvidence ? 1 : 1 + (fit.moment - PolarSongTable.Current.N("neutralMoment")) * PolarSongTable.Current.N("momentConversionStrength");
	}
}
