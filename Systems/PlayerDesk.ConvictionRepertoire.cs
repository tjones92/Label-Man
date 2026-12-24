using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

public sealed record ConvictionRepertoireWeek(int BloodSlots, int BloodRecordWeeks, int RadioDrops, int StaffSlots,
	int ArtistSlots, int DanceSlots, bool Populated);
public sealed record ConvictionPublishingWeek(GameDate Date, float Publishing, float Income);
public sealed record ConvictionPublishingDispute(GameDate Date, string ArtistId);

public sealed class ConvictionRepertoireEvidence {
	public HashSet<string> SeenHits { get; set; } = new(StringComparer.Ordinal);
	public int StaffHits { get; set; }
	public int PendingRadioDrops { get; set; }
	public float PendingPlacementIncome { get; set; }
	// Outside covers' publishing money toward Ink Outlasts Flesh; starts over once the card is offered.
	public float OutsideRoyalties { get; set; }
	public List<ConvictionPublishingWeek> PublishingWeeks { get; set; } = new();
	public List<ConvictionPublishingDispute> PublishingDisputes { get; set; } = new();

	internal ConvictionRepertoireEvidence Copy() => new() {
		SeenHits = new(SeenHits ?? new(), StringComparer.Ordinal),
		StaffHits = StaffHits,
		PendingRadioDrops = PendingRadioDrops,
		PendingPlacementIncome = PendingPlacementIncome,
		OutsideRoyalties = OutsideRoyalties,
		PublishingWeeks = new(PublishingWeeks ?? new()),
		PublishingDisputes = new(PublishingDisputes ?? new())
	};
}

public partial class PlayerDesk {
	public const string BloodGroovesId = "blood_in_the_grooves";
	public const string PaintedMicrophonesId = "singers_painted_microphones";
	public const string TwoStepsId = "two_steps_to_gold";
	public const string InkOutlastsId = "ink_outlasts_flesh";
	// About 5,000 copies of somebody else's record at the publisher's penny.
	internal const float InkRoyaltyBar = 50f;

	private ConvictionRepertoireEvidence ConvictionRepertoire => ConvictionMarket.Repertoire;

	private static SongComposition PlugComposition(Record record) =>
		CompositionCatalogService.GetSong(record.bSideIsPlugSide ? record.bSideSongId : record.songId);

	private static SongTaxonomy PlugTaxonomy(Record record) =>
		PolarSongMetadataService.Get(record.PlugMasterId)?.taxonomy ?? PlugComposition(record)?.demoTaxonomy;

	private static bool DramaticBallad(SongTaxonomy taxonomy) => taxonomy?.archetype == SongArchetype.DramaticBalladBigBuild ||
		taxonomy?.archetype == SongArchetype.SlowBallad &&
		(taxonomy.mood is "yearning" or "dramatic" || taxonomy.lyricModes?.Contains(SongLyricMode.Narrative) == true);

	internal static bool IsDramaticTeenBallad(SongComposition song) => song?.primaryGenre == Genre.TeenPop &&
		DramaticBallad(song.demoTaxonomy);

	internal static bool IsDramaticTeenBallad(Record record) =>
		record is { format: ReleaseFormat.Single, primaryGenre: Genre.TeenPop } &&
		DramaticBallad(PlugTaxonomy(record));

	internal static bool IsNoveltyDanceSingle(Record record) => record is { format: ReleaseFormat.Single, danceability: >= .60f } &&
		(PlugTaxonomy(record)?.archetype is SongArchetype.Novelty or SongArchetype.DanceNumber || IsNoveltySide(record));

	private static SongMaterialSource PlugSongSource(Record record) => record.bSideIsPlugSide ? record.bSideSongSource : record.songSource;
	internal static bool StaffWrittenSingle(Record record) => PlugSongSource(record) switch {
		SongMaterialSource.LabelStaffWriter => true,
		SongMaterialSource.ExternalProfessional => PlugComposition(record)?.originKind == SongOriginKind.ProfessionalOffice,
		_ => false
	};

	private static bool EstablishedConvictionAct(SimulatedArtist artist) => artist?.careerState is
		CareerState.Established or CareerState.Star or CareerState.Superstar || artist?.top40Hits >= 3;

	private static bool ModestDanceAct(SimulatedArtist artist) => artist != null && !EstablishedConvictionAct(artist);

	internal float WriterConvictionRate(AILabel label) => label != null && Label?.labelId == label.labelId &&
		FindConviction(PaintedMicrophonesId) is { IsHeld: true } card ? card.Verdict == ConvictionVerdict.Vindicated ? .80f : .90f : 1f;

	public float CommissionConvictionQuote => CommissionFee * WriterConvictionRate(Label);

	private void CreditConvictionCommission(SongComposition song, string work) {
		CreditConvictionWork(PaintedMicrophonesId, 3, work);
		if (IsDramaticTeenBallad(song)) CreditConvictionWork(BloodGroovesId, 3, work);
	}

	internal float BloodRotationRisk(RecordRuntimeData runtime) => OwnsConvictionRecord(runtime) &&
		FindConviction(BloodGroovesId) is { IsHeld: true } card && IsDramaticTeenBallad(runtime.baseRecord)
			? card.Verdict == ConvictionVerdict.Contradicted ? 1.65f : 1.35f : 1f;

	internal void CountBloodRotationDrop(RecordRuntimeData runtime) {
		if (OwnsConvictionRecord(runtime) && IsDramaticTeenBallad(runtime.baseRecord))
			ConvictionRepertoire.PendingRadioDrops++;
	}

	internal float DanceAwarenessDecay(RecordRuntimeData runtime) => OwnsConvictionRecord(runtime) &&
		FindConviction(TwoStepsId) is { IsHeld: true } card && IsNoveltyDanceSingle(runtime.baseRecord) &&
		ModestDanceAct(ArtistManager.Instance?.GetArtist(runtime.baseRecord.artistId))
			? card.Verdict == ConvictionVerdict.Contradicted ? .88f : .94f : 1f;

	private float BloodPitchLift(Record record) => IsDramaticTeenBallad(record) &&
		FindConviction(BloodGroovesId) is { IsHeld: true } card ? card.Verdict == ConvictionVerdict.Vindicated ? .18f : .12f : 0f;

	private float DancePromotionScale(Record record, SimulatedArtist artist) => IsNoveltyDanceSingle(record) && ModestDanceAct(artist) &&
		FindConviction(TwoStepsId) is { IsHeld: true } card ? card.Verdict == ConvictionVerdict.Vindicated ? 1.40f : 1.25f : 1f;

	private void CreditRepertoirePitch(Record record, string station) {
		string work = $"pitching “{record.title}” at {station}";
		if (IsDramaticTeenBallad(record)) CreditConvictionWork(BloodGroovesId, 3, work);
		if (IsNoveltyDanceSingle(record)) CreditConvictionWork(TwoStepsId, 3, work);
	}

	private void OfferRepertoireHit(string id, string title, ExecutiveVoice voice, Record record, int rank, GameDate date, string reason) {
		if (!CanEarnConviction(id, date)) return;
		OfferConviction(new(id, title, voice, date, record.recordId, record.title),
			$"The {voice} offers {title}. “{record.title}” reached No. {rank} on the Hot 100. {reason}");
	}

	internal ConvictionRepertoireWeek ReadRepertoireWeek(ChartManager charts, List<RecordRuntimeData> chart, GameDate date) {
		var state = ConvictionRepertoire;
		int blood = 0, staff = 0, writers = 0, dance = 0;
		foreach (var runtime in chart.Where(runtime => runtime.currentPosition is > 0 and <= 40)) {
			Record record = runtime.baseRecord;
			bool staffWritten = StaffWrittenSingle(record), danceSingle = IsNoveltyDanceSingle(record);
			if (staffWritten) staff++;
			else if (PlugSongSource(record) is SongMaterialSource.ArtistWritten or SongMaterialSource.ArtistCowrittenWithProfessional) writers++;
			if (danceSingle) dance++;
			if (!OwnsConvictionRecord(runtime)) continue;
			bool dramatic = IsDramaticTeenBallad(record);
			if (dramatic) blood++;
			if (!state.SeenHits.Add(record.recordId) || runtime.lastWeekPosition is > 0 and <= 40) continue;
			if (dramatic) OfferRepertoireHit(BloodGroovesId, "Blood in the Grooves", ExecutiveVoice.Suit,
				record, runtime.currentPosition, date, "A dramatic teen ballad made it.");
			if (danceSingle) OfferRepertoireHit(TwoStepsId, "Two Steps to Gold", ExecutiveVoice.Fixer,
				record, runtime.currentPosition, date, "The novelty dance side caught on.");
			if (staffWritten && ++state.StaffHits >= 3)
				OfferRepertoireHit(PaintedMicrophonesId, "Singers Are Painted Microphones", ExecutiveVoice.Suit,
					record, runtime.currentPosition, date, $"That makes {state.StaffHits} distinct Top 40 singles written by staff or professional-office writers.");
		}
		int active = charts.GetRecordsForLabel(Label.labelId).Count(runtime => IsDramaticTeenBallad(runtime.baseRecord) &&
			(runtime.unitsThisWeek > 0 || runtime.currentPosition > 0 || runtime.regionalData.Values.Any(region => region.radioPlay > .01f)));
		int drops = state.PendingRadioDrops;
		state.PendingRadioDrops = 0;
		return new(blood, active, drops, staff, writers, dance, chart.Count > 0);
	}

	private void ConsiderPublishingSigning(SimulatedArtist artist, ContractTermSheet sheet, ContractTermSheet? ask) {
		if (sheet.LabelOwnsPublishing)
			CreditConvictionWork(InkOutlastsId, 3, $"closing publishing terms with {artist.stageName}");
		// Most acts leave the publishing with the label unasked, so only publishing the act wanted to keep earns the card.
		if (CanEarnConviction(InkOutlastsId, ConvictionDate) && sheet.LabelOwnsPublishing && ask?.LabelOwnsPublishing == false) {
			OfferConviction(new(InkOutlastsId, "Ink Outlasts Flesh", ExecutiveVoice.Fixer, ConvictionDate, artist.artistId, artist.stageName),
				$"The Fixer offers Ink Outlasts Flesh. {artist.stageName} wanted to keep the publishing, and signed it over.");
		}
	}

	internal void RecordOutsideCoverRoyalty(string songId, string title, string buyer, float amount) {
		if (amount <= 0f || Label == null || !CanEarnConviction(InkOutlastsId, ConvictionDate)) return;
		ConvictionRepertoire.OutsideRoyalties += amount;
		float total = ConvictionRepertoire.OutsideRoyalties;
		if (total < InkRoyaltyBar) return;
		ConvictionRepertoire.OutsideRoyalties = 0f;
		OfferConviction(new(InkOutlastsId, "Ink Outlasts Flesh", ExecutiveVoice.Fixer, ConvictionDate, songId, title),
			$"The Fixer offers Ink Outlasts Flesh. Other labels’ records of your songs have paid you ${total:N2} in publishing money, the latest from {buyer} for “{title}”.");
	}

	private void CreditPublishingNegotiation(ContractTalk talk, ContractTermSheet offer) {
		if (offer.LabelOwnsPublishing || talk.ask.LabelOwnsPublishing != offer.LabelOwnsPublishing)
			CreditConvictionWork(InkOutlastsId, 3, $"negotiating publishing with {talk.Artist.stageName}");
	}

	private void RecordPublishingDispute(ContractTalk talk) {
		if (FindConviction(InkOutlastsId) is not { Slot: >= 0, IsClearing: false } || talk.Artist == null) return;
		var dispute = new ConvictionPublishingDispute(ConvictionDate, talk.Artist.artistId);
		if (!ConvictionRepertoire.PublishingDisputes.Contains(dispute)) ConvictionRepertoire.PublishingDisputes.Add(dispute);
	}

	private static bool OwnMaterialAct(SimulatedArtist artist) => artist?.songwritingAbility >= .65f ||
		artist?.members?.Any(member => member.isActive && member.isPrimaryWriter) == true;

	private float RepertoireAdvancePremium(SimulatedArtist artist) {
		float premium = 1f;
		if (OwnMaterialAct(artist) && FindConviction(PaintedMicrophonesId) is { IsHeld: true } writers)
			premium += writers.Verdict == ConvictionVerdict.Contradicted ? .15f : .10f;
		if (EstablishedConvictionAct(artist) && FindConviction(InkOutlastsId) is { IsHeld: true } ink)
			premium += ink.Verdict == ConvictionVerdict.Contradicted ? .15f : .10f;
		return premium;
	}

	private ContractTermSheet RepertoireTerms(SimulatedArtist artist, ContractTermSheet ask) {
		float premium = RepertoireAdvancePremium(artist);
		if (premium == 1f) return ask;
		float advance = Mathf.Ceil(ask.Advance * premium / 5f) * 5f;
		return new ContractTermSheet(advance, ask.RoyaltyRate, ask.TermYears, ask.SinglesObligation, ask.LabelOwnsPublishing,
			ask.ArtistCreativeControl, ask.NegotiationDifficulty, ask.Manager, ask.ManagerName,
			AILabel.BuildDemandSummary(ask.Manager, advance, ask.RoyaltyRate, ask.LabelOwnsPublishing, ask.ArtistCreativeControl) +
			" They want more up front before working with this label.");
	}

	private float PublishingPlacementAdvance(float baseAdvance) => FindConviction(InkOutlastsId) is { IsHeld: true } card
		? Round5(baseAdvance * (card.Verdict == ConvictionVerdict.Vindicated ? 1.25f : 1.15f)) : baseAdvance;

	public string StaffWriterArgument => ConvictionSceneArgument(PaintedMicrophonesId,
		"Ask for a lower first-refusal retainer based on your track record with staff songs.");

	internal float StaffWriterCounterRate(string writerId) {
		if (FindConviction(PaintedMicrophonesId)?.Verdict == ConvictionVerdict.Vindicated) return .90f;
		return StableUnit($"{BandLife.WorldSeed}|conviction-writer|{Label.labelId}|{writerId}|{ConvictionDate}") < .35f ? .95f : 1f;
	}

	public string InkNegotiationArgument(ContractTalk talk) => talk is { stage: ContractTalkStage.Objection } &&
		talk.objectionAxis == ContractAxis.Publishing && CurrentOffer(talk).LabelOwnsPublishing && !HardLineBroken(talk, CurrentOffer(talk)).HasValue
			? ConvictionSceneArgument(InkOutlastsId, "Cite the catalogue and re-table the publishing terms.") : null;

	private void BookConvictionPublishingWeek(GameDate date, float trunkNet) {
		var state = ConvictionRepertoire;
		float placement = state.PendingPlacementIncome;
		state.PendingPlacementIncome = 0f;
		state.PublishingWeeks.Add(new(date, Label.weeklyPublishingReceipts + placement, Label.weeklyNetRevenue + trunkNet + placement));
	}

	private (ConvictionVerdict Verdict, string Evidence) ReadRepertoireVerdict(ConvictionCardSaveData card,
		ConvictionMarketWeek[] weeks, GameDate start, GameDate end) {
		if (card.Offer.Id == InkOutlastsId) {
			var samples = ConvictionRepertoire.PublishingWeeks.Where(week => week.Date >= start && week.Date <= end).ToArray();
			float publishing = samples.Sum(week => week.Publishing), income = samples.Sum(week => week.Income);
			int disputes = ConvictionRepertoire.PublishingDisputes.Where(dispute => dispute.Date >= start && dispute.Date >= card.AdoptedOn &&
				dispute.Date <= end).Select(dispute => dispute.ArtistId).Distinct().Count();
			string receipt = $"Outside publishing paid ${publishing:N0} against ${income:N0} in booked label income. {disputes} act(s) disputed publishing terms since adoption.";
			if (disputes >= 2) return (ConvictionVerdict.Contradicted, receipt);
			if (samples.Length < 8 || income <= 0f) return (ConvictionVerdict.Unproven, receipt + " The paper needs eight weeks and positive income.");
			float share = publishing / income;
			return (share >= .20f && disputes == 0 ? ConvictionVerdict.Vindicated :
				share <= .05f && disputes > 0 ? ConvictionVerdict.Contradicted : ConvictionVerdict.Unproven, receipt);
		}
		int drought = card.NoveltyDroughtQuarters;
		var reading = ScoreRepertoireQuarter(card.Offer.Id, weeks, ref drought);
		card.NoveltyDroughtQuarters = drought;
		return reading;
	}

	internal static (ConvictionVerdict Verdict, string Evidence) ScoreRepertoireQuarter(string id,
		IEnumerable<ConvictionMarketWeek> weeks, ref int drought) {
		var rows = weeks.Where(week => week.Repertoire != null).Select(week => week.Repertoire).ToArray();
		int issues = rows.Count(row => row.Populated);
		if (id == TwoStepsId) {
			int slots = rows.Sum(row => row.DanceSlots);
			drought = issues >= 8 && slots == 0 ? drought + 1 : 0;
			return (issues < 8 ? ConvictionVerdict.Unproven : slots > 0 ? ConvictionVerdict.Vindicated :
				drought >= 2 ? ConvictionVerdict.Contradicted : ConvictionVerdict.Unproven,
				$"Novelty dance singles took {slots} Top 40 slots across {issues} issues. Consecutive measured quarters without a slot: {drought}.");
		}
		if (id == BloodGroovesId) {
			int hits = rows.Sum(row => row.BloodSlots), drops = rows.Sum(row => row.RadioDrops), exposure = rows.Sum(row => row.BloodRecordWeeks);
			return (issues < 8 || exposure < 4 ? ConvictionVerdict.Unproven : drops >= 2 && hits == 0 ? ConvictionVerdict.Contradicted :
				hits >= 3 && drops == 0 ? ConvictionVerdict.Vindicated : ConvictionVerdict.Unproven,
				$"The label’s dramatic teen ballads logged {exposure} active record-weeks, {hits} Top 40 slots and {drops} regional rotation drops.");
		}
		int staff = rows.Sum(row => row.StaffSlots), artist = rows.Sum(row => row.ArtistSlots);
		return (issues < 8 || staff + artist < 60 ? ConvictionVerdict.Unproven : staff >= (staff + artist) * .55 ? ConvictionVerdict.Vindicated :
			staff <= (staff + artist) * .45 ? ConvictionVerdict.Contradicted : ConvictionVerdict.Unproven,
			$"Across {issues} issues, staff and professional-office writers filled {staff} Top 40 slots and acts writing their own material filled {artist}.");
	}
}
