using System;
using System.Collections.Generic;
using System.Linq;

public sealed record ConvictionShortHit(string RecordId, string Title, GameDate Date);

public sealed class ConvictionEarEvidence {
	public HashSet<string> SeenTop40 { get; set; } = new(StringComparer.Ordinal);
	public HashSet<string> SeenMartiniPlacings { get; set; } = new(StringComparer.Ordinal);
	public List<ConvictionShortHit> ShortHits { get; set; } = new();

	internal ConvictionEarEvidence Copy() => new() {
		SeenTop40 = new(SeenTop40 ?? new(), StringComparer.Ordinal),
		SeenMartiniPlacings = new(SeenMartiniPlacings ?? new(), StringComparer.Ordinal),
		ShortHits = new(ShortHits ?? new())
	};
}

public sealed record ConvictionEarWeek(int Polished, int PolishedTop40, int Rough, int RoughTop40,
	int ShortPlays, int ShortTiers, int LongPlays, int LongTiers, int Harmony, int Raw);

public partial class PlayerDesk {
	public const string CutItMonoId = "cut_it_hot_cut_it_mono";
	public const string ThreeMinutesId = "three_minutes_or_boring";
	public const string MartiniId = "martini_standard";
	internal const int CompactSideSeconds = 180;
	internal const float CompactSideHook = .65f;
	private const float TightMonoEnsemble = .65f;
	private const float PolishedVoice = .65f;
	private const float RawVoice = .52f;

	private static float MeasuredDuration(Record record) => record.durationSeconds > 0 ? record.durationSeconds :
		PolarSongMetadataService.Get(record.PlugMasterId)?.taxonomy?.durationSeconds ?? 0;

	private static bool IsNoveltySide(Record record) {
		var taxonomy = PolarSongMetadataService.Get(record.PlugMasterId)?.taxonomy;
		return taxonomy?.archetype == SongArchetype.Novelty ||
			(!record.bSideIsPlugSide && record.genreTagIds?.Contains("novelty", StringComparer.OrdinalIgnoreCase) == true) ||
			CompositionCatalogService.GetSong(record.bSideIsPlugSide ? record.bSideSongId : record.songId)
				?.genreTagIds?.Contains("novelty", StringComparer.OrdinalIgnoreCase) == true;
	}

	internal static bool CompactConvictionSingle(Record record) => record is { format: ReleaseFormat.Single, hookStrength: >= CompactSideHook } &&
		MeasuredDuration(record) is > 0 and <= CompactSideSeconds && !IsNoveltySide(record);

	private static float? LeadVocalCraft(SimulatedArtist act) => act is { instrumentalPerformance: false } ? act.members
		.Where(m => m.isLeadVocalist && m.isActive && m.lifeState == MemberLifeState.Active)
		.Select(m => (float?)MemberSinging(m)).Average() : null;

	private static bool HarmonyOrCrooner(SimulatedArtist act) => act != null &&
		(act.type == ArtistType.VocalGroup ||
			(act.type is ArtistType.SoloMale or ArtistType.SoloFemale && act.primaryGenre is Genre.TraditionalPop or Genre.EasyListening));

	private static bool HasVocalMaster(Record record) =>
		PolarSongMetadataService.Get(record.PlugMasterId)?.taxonomy?.vocalPresence != SongVocalPresence.Instrumental;

	private static bool MartiniAct(SimulatedArtist act) => HarmonyOrCrooner(act) && LeadVocalCraft(act) >= PolishedVoice;

	internal void MarkConvictionPayola(RecordRuntimeData runtime) {
		if (OwnsConvictionRecord(runtime)) runtime.baseRecord.hadPayola = true;
	}

	private ConvictionEarWeek ReadEarWeek(ChartManager charts, List<RecordRuntimeData> chart, GameDate date) {
		int polished = 0, polishedTop = 0, rough = 0, roughTop = 0, harmony = 0, raw = 0;
		foreach (var runtime in chart) {
			Record record = runtime.baseRecord;
			if (record.format != ReleaseFormat.Single) continue;
			bool top40 = runtime.currentPosition is > 0 and <= 40;
			if (record.productionQuality >= .65f) { polished++; if (top40) polishedTop++; }
			if (record.productionQuality is > 0 and <= .50f) { rough++; if (top40) roughTop++; }
			var artist = ArtistManager.Instance?.GetArtist(record.artistId);
			if (HasVocalMaster(record)) {
				float? voice = LeadVocalCraft(artist);
				if (voice >= PolishedVoice && HarmonyOrCrooner(artist)) harmony++;
				if (voice <= RawVoice) raw++;
			}
			if (!OwnsConvictionRecord(runtime)) continue;
			if (top40) ReadEarTop40(charts, runtime, date);
			ConsiderMartiniOffer(runtime, artist, date, $"No. {runtime.currentPosition} on the Hot 100");
		}

		var regions = ConvictionMarket.RecentRegional.Where(row => row.Week == ConvictionMarket.LastWeek && row.ChartUnits > 0 &&
			!ConvictionMarket.Ear.SeenMartiniPlacings.Contains(row.RecordId) &&
			MartiniAct(ArtistManager.Instance?.GetArtist(charts.GetRecordRuntimeData(row.RecordId)?.baseRecord.artistId)))
			.Select(row => row.Region).Distinct().OrderBy(id => id, StringComparer.Ordinal).ToArray();
		foreach (string region in regions) {
			var trade = TradeCharts.Build(TradeChartKind.Regional, region, date);
			foreach (var row in trade.Rows) {
				if (!OwnsConvictionRecord(row.Record)) continue;
				var artist = ArtistManager.Instance?.GetArtist(row.Record.baseRecord.artistId);
				ConsiderMartiniOffer(row.Record, artist, date, $"No. {row.Rank} in Regional Action for {trade.ListName}");
			}
		}

		int shortPlays = 0, shortTiers = 0, longPlays = 0, longTiers = 0;
		var measured = new Dictionary<string, int>(StringComparer.Ordinal);
		foreach (var station in charts.AllReporterStations) {
			if (station.format != StationFormat.Top40 || station.rt == null) continue;
			foreach (var (id, tier) in station.rt.playlist) {
				if (tier == SpinTier.None) continue;
				if (!measured.TryGetValue(id, out int group)) {
					var record = charts.GetRecordRuntimeData(id)?.baseRecord;
					group = record?.format != ReleaseFormat.Single ? 0 : CompactConvictionSingle(record) ? 1 :
						MeasuredDuration(record) > CompactSideSeconds ? -1 : 0;
					measured.Add(id, group);
				}
				if (group == 1) { shortPlays++; shortTiers += (int)tier; }
				if (group == -1) { longPlays++; longTiers += (int)tier; }
			}
		}
		return new(polished, polishedTop, rough, roughTop, shortPlays, shortTiers, longPlays, longTiers, harmony, raw);
	}

	internal void ReadEarTop40(ChartManager charts, RecordRuntimeData runtime, GameDate date) {
		if (!OwnsConvictionRecord(runtime) || runtime.currentPosition is not (> 0 and <= 40)) return;
		var record = runtime.baseRecord;
		if (!ConvictionMarket.Ear.SeenTop40.Add(record.recordId) || runtime.lastWeekPosition is > 0 and <= 40) return;
		if (record.monoTakeEnsemble >= TightMonoEnsemble && !record.hadPayola && !charts.HasRecordedPayola(record.recordId) &&
			CanEarnConviction(CutItMonoId, date))
			OfferConviction(new(CutItMonoId, "Cut It Hot, Cut It Mono", ExecutiveVoice.Ear, date, record.recordId, record.title),
				$"The Ear offers Cut It Hot, Cut It Mono. The tight mono take of “{record.title}” reached No. {runtime.currentPosition} without recorded payola.");

		if (!CanEarnConviction(ThreeMinutesId, date) || !CompactConvictionSingle(record)) return;
		var hits = ConvictionMarket.Ear.ShortHits;
		hits.Add(new(record.recordId, record.title, date));
		if (hits.Count < 2) return;
		string source = $"“{hits[0].Title}” and “{record.title}”";
		OfferConviction(new(ThreeMinutesId, "Three Minutes or You’re Boring Me", ExecutiveVoice.Ear, date, record.recordId, source),
			$"The Ear offers Three Minutes or You’re Boring Me. {source} both reached the Top 40 with a strong hook and a running time of three minutes or less.");
		hits.Clear();
	}

	internal void ConsiderMartiniOffer(RecordRuntimeData runtime, SimulatedArtist artist, GameDate date, string placing) {
		if (!OwnsConvictionRecord(runtime) || !MartiniAct(artist)) return;
		var record = runtime.baseRecord;
		if (!HasVocalMaster(record) ||
			!ConvictionMarket.Ear.SeenMartiniPlacings.Add(record.recordId) || !CanEarnConviction(MartiniId, date)) return;
		OfferConviction(new(MartiniId, "The Martini Standard", ExecutiveVoice.Ear, date, record.recordId, record.title),
			$"The Ear offers The Martini Standard. {artist.stageName} sang “{record.title}” to {placing}.");
	}

	internal static (ConvictionVerdict Verdict, string Evidence) ReadEarVerdict(string id, IEnumerable<ConvictionMarketWeek> weeks) {
		var samples = weeks.Where(w => w.Ear != null).Select(w => w.Ear).ToArray();
		if (id == CutItMonoId) {
			int polished = samples.Sum(w => w.Polished), rough = samples.Sum(w => w.Rough);
			int polishedTop = samples.Sum(w => w.PolishedTop40), roughTop = samples.Sum(w => w.RoughTop40);
			int issues = samples.Count(w => w.Polished + w.Rough > 0);
			string evidence = $"Across {issues} Hot 100 issues, polished recordings held {polishedTop} Top 40 slots out of {polished} Hot 100 slots. Rougher recordings held {roughTop} out of {rough}.";
			if (issues < 8 || Math.Min(polished, rough) < 40 || polishedTop + roughTop == 0)
				return (ConvictionVerdict.Unproven, evidence + " Need eight issues, 40 slots per group and at least one Top 40 placing.");
			double polishedRate = (double)polishedTop / polished, roughRate = (double)roughTop / rough;
			return (polishedRate >= 1.25 * roughRate ? ConvictionVerdict.Vindicated :
				polishedRate <= .80 * roughRate ? ConvictionVerdict.Contradicted : ConvictionVerdict.Unproven, evidence);
		}
		if (id == ThreeMinutesId) {
			int compact = samples.Sum(w => w.ShortPlays), longer = samples.Sum(w => w.LongPlays);
			int issues = samples.Count(w => w.ShortPlays + w.LongPlays > 0);
			string evidence = $"Across {issues} weeks on Top 40 station playlists, measured compact hook-led sides filled {compact} entries and sides over three minutes filled {longer}.";
			if (issues < 4 || Math.Min(compact, longer) < 12)
				return (ConvictionVerdict.Unproven, evidence + " Need four weeks and 12 entries per group with known runtimes.");
			double shortTier = (double)samples.Sum(w => w.ShortTiers) / compact, longTier = (double)samples.Sum(w => w.LongTiers) / longer;
			double difference = shortTier - longTier;
			return (difference >= .25 ? ConvictionVerdict.Vindicated : difference <= -.25 ? ConvictionVerdict.Contradicted : ConvictionVerdict.Unproven,
				evidence + $" Average rotation on a light-to-high scale of 1 to 3 was {shortTier:F2} for compact sides and {longTier:F2} for long sides.");
		}

		int harmony = samples.Sum(w => w.Harmony), raw = samples.Sum(w => w.Raw);
		int vocalIssues = samples.Count(w => w.Harmony + w.Raw > 0);
		string vocalEvidence = $"Across {vocalIssues} Hot 100 issues, skilled harmony acts and crooners took {harmony} slots and rough-voiced acts took {raw}.";
		if (vocalIssues < 8 || harmony + raw < 40)
			return (ConvictionVerdict.Unproven, vocalEvidence + " Need eight issues and 40 slots across the two groups.");
		double share = (double)harmony / (harmony + raw);
		return (share >= .55 ? ConvictionVerdict.Vindicated : share <= .45 ? ConvictionVerdict.Contradicted : ConvictionVerdict.Unproven,
			vocalEvidence + $" Harmony acts and crooners accounted for {share:P0} of those slots.");
	}

	private float CutItMonoTakeLift(PendingSession session) => session.Work is { Layout: StudioLayout.Together } &&
		FindConviction(CutItMonoId) is { IsHeld: true } card ? card.Verdict == ConvictionVerdict.Vindicated ? .09f : .06f : 0;

	public float CutItMonoRoomMultiplier => FindConviction(CutItMonoId) is { IsHeld: true } card
		? card.Verdict == ConvictionVerdict.Contradicted ? 1.30f : 1.20f : 1;

	public float StudioBookingRoomCost(StudioRoomSnapshot room, int hours, int days, bool evening) =>
		Godot.Mathf.Round(StudioRoomCost(room, hours) * StudioLockoutFactor(days) * (evening ? StudioEveningRateFactor : 1) * CutItMonoRoomMultiplier);

	internal float CompactRotationMultiplier(Record record, StationFormat format) => format == StationFormat.Top40 &&
		record?.labelId == Label?.labelId && FindConviction(ThreeMinutesId) is { IsHeld: true } card &&
		CompactConvictionSingle(record) ? card.Verdict == ConvictionVerdict.Vindicated ? 1.30f : 1.20f : 1;

	private float LongSideTension(StudioSongStructure structure) => structure?.DurationSeconds > CompactSideSeconds &&
		FindConviction(ThreeMinutesId) is { IsHeld: true } card ? card.Verdict == ConvictionVerdict.Contradicted ? .12f : .08f : 0;

	private float MartiniVocalNoise(SimulatedArtist artist, bool followingVocals = false) {
		if (FindConviction(MartiniId) is not { IsHeld: true } card) return 1;
		float? voice = LeadVocalCraft(artist);
		if (voice >= PolishedVoice) {
			float scale = card.Verdict == ConvictionVerdict.Vindicated ? .625f : .75f;
			return scale - (followingVocals ? EarCounterStrength(MartiniId) * 2 : 0);
		}
		if (voice <= RawVoice) return card.Verdict == ConvictionVerdict.Contradicted ? 1.375f : 1.25f;
		return 1;
	}

	private float EarCounterStrength(string id) => FindConviction(id) is { IsHeld: true } card ? card.Verdict switch {
		ConvictionVerdict.Vindicated => .04f,
		ConvictionVerdict.Unproven => .02f,
		_ => 0
	} : 0;

	public string EarCounterArgument(string id, string suggestion) {
		if (FindConviction(id) is not { IsHeld: true } card || card.Verdict == ConvictionVerdict.Contradicted) return null;
		return card.Verdict == ConvictionVerdict.Vindicated ? card.Verdicts.Last().Evidence + " " + suggestion : "Bluff. " + suggestion;
	}
}
