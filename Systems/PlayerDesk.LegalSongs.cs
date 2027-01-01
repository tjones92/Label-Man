using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>How a song came to be licensed. <see cref="Standard"/> pays on copies made and sold; <see cref="Notice"/> is the
/// statutory notice, two cents on every copy pressed; <see cref="Settled"/> came out of a claim.</summary>
public enum LicenceKind { Asked, Standard, Notice, OnFile, Settled, Refused }

public sealed record SongLicence {
	public string SongId { get; set; }
	public string Publisher { get; set; }
	public LicenceKind Kind { get; set; }
	public float Rate { get; set; }
	public float AskedRate { get; set; }
	public int AnswerDay { get; set; }
	public int Day { get; set; }
}

/// <summary>One side of a record that belongs to an outside publisher.</summary>
public sealed record LicensedSide(string RecordId, string SongId, string Title, bool BSide, string Publisher, SongLicence Licence) {
	/// <summary>Paper on file, so the copies are paid for as they sell or as they're pressed.</summary>
	public bool Licensed => Licence is { Kind: not (LicenceKind.Asked or LicenceKind.Refused) };
}

// ============================================================================================
// SONG LICENCES (LegalDepartmentDesign.md §3.1, §6).
//
// A cover belongs to its publisher. Before pressing it you can write to the publishers' agent for a licence (two cents a side
// on copies made and sold, sometimes a little less), or serve the statutory notice (two cents on every copy pressed, no
// permission needed), or do nothing and hope. Doing nothing costs nothing until the record sells enough for somebody to
// notice. How much that takes is fixed per publisher and song: a flop may never be noticed.
// ============================================================================================
public partial class PlayerDesk {
	public const int LicenceLetterMinutes = 10, NoticeMinutes = 15;
	public const float StatutoryRate = MechanicalRoyaltyService.RatePerCopy, CheaperRate = .015f;
	private const float UnlicensedMultiple = 4f, CarelessMultiple = 2.5f;

	private static bool CoverSource(SongMaterialSource source) => source is SongMaterialSource.CoverRecentHit or SongMaterialSource.CoverCatalogSong or
		SongMaterialSource.CoverStandard or SongMaterialSource.AdaptedTraditional;

	private string PublisherOf(string songId, string controllerLabelId) =>
		CompetitorManager.Instance?.GetLabel(controllerLabelId)?.labelName is { } label ? label + " Music"
		: CompositionCatalogService.GetSong(songId)?.rights?.publisherName is { Length: > 0 } name ? name : "The song's publisher";

	/// <summary>Whether somebody outside has to give leave for this side: it's a cover, somebody owns it, and that isn't the
	/// label or the act singing it. A song a publisher sent you comes with his leave.</summary>
	private bool OutsideCover(string songId, SongMaterialSource source, PublishingControlType control, string controllerLabelId, string controllerArtistId, string performerId) =>
		!string.IsNullOrEmpty(songId) && CoverSource(source) && control != PublishingControlType.PublicDomain &&
		!(control is PublishingControlType.LabelAffiliate or PublishingControlType.LabelBuyout && controllerLabelId == Label.labelId) &&
		!(control == PublishingControlType.ArtistControlled && controllerArtistId == performerId);

	private bool OutsideSide(Record r, bool bSide) => r != null && r.format == ReleaseFormat.Single && r.playerMasterDealId == null && (bSide
		? OutsideCover(r.bSideSongId, r.bSideSongSource, r.bSidePublishingControl, r.bSidePublishingControllerLabelId, r.bSidePublishingControllerArtistId, r.artistId)
		: OutsideCover(r.songId, r.songSource, r.publishingControl, r.publishingControllerLabelId, r.publishingControllerArtistId, r.artistId));

	public SongLicence LicenceFor(string songId) => secretary?.Account?.Legal?.Licences.FirstOrDefault(l => l.SongId == songId);

	/// <summary>The sides of a record that belong to somebody else, with whatever paper is on file.</summary>
	public List<LicensedSide> OutsideSides(string recordId) {
		var sides = new List<LicensedSide>();
		if (Label == null || recordId == null) return sides;
		void Add(Record r, bool fromFlip, bool bSide) {
			if (!OutsideSide(r, fromFlip)) return;
			string song = fromFlip ? r.bSideSongId : r.songId;
			sides.Add(new(recordId, song, fromFlip ? r.bSideTitle : r.title, bSide, PublisherOf(song, fromFlip ? r.bSidePublishingControllerLabelId : r.publishingControllerLabelId), LicenceFor(song)));
		}
		var release = planned.FirstOrDefault(p => p.Master?.Record?.recordId == recordId);
		var record = release?.Master.Record ?? FindPlayerRecord(recordId);
		Add(record, false, false);
		if (release?.BSide?.Record is { } flip) Add(flip, false, true);
		else Add(record, true, true);
		return sides;
	}

	/// <summary>The part of the two cents that is booked as each copy sells: nothing without a licence (nobody is billing you
	/// yet), nothing under a notice (it was paid on the pressing), the agreed rate under a licence.</summary>
	public static float MechanicalShare(Record r, bool bSide) {
		var desk = Instance;
		if (desk?.Label == null || r == null || r.labelId != desk.Label.labelId || desk.Legal.Since == 0 || !desk.OutsideSide(r, bSide)) return 1f;
		return desk.LicenceFor(bSide ? r.bSideSongId : r.songId) switch {
			null or { Kind: LicenceKind.Asked or LicenceKind.Refused or LicenceKind.Notice } => 0f,
			var licence => licence.Rate / StatutoryRate
		};
	}

	/// <summary>The first morning with the book: whatever is already pressed or on order is taken as licensed.</summary>
	private void StartLegalBook() {
		Legal.Since = SceneDay;
		foreach (string id in inventory.Keys.Concat(pressOrders.Select(o => o.RecordId)).Concat(ReleasedRecords.Select(r => r.baseRecord?.recordId))
				.Where(id => id != null).Distinct(StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal).ToList())
			foreach (var side in OutsideSides(id)) SetLicence(side, LicenceKind.OnFile, StatutoryRate);
	}

	private SongLicence SetLicence(LicensedSide side, LicenceKind kind, float rate) {
		Legal.Licences.RemoveAll(l => l.SongId == side.SongId);
		var licence = new SongLicence { SongId = side.SongId, Publisher = side.Publisher, Kind = kind, Rate = rate, Day = SceneDay };
		Legal.Licences.Add(licence);
		return licence;
	}

	private LicensedSide SideOf(string recordId, string songId) => OutsideSides(recordId).FirstOrDefault(s => s.SongId == songId);

	public string LicenceBlock(LicensedSide side) => side == null ? "That song isn't somebody else's."
		: side.Licensed ? "There's a licence on file."
		: side.Licence?.Kind == LicenceKind.Asked ? $"You've written. An answer should come by {DayText(side.Licence.AnswerDay)}."
		: Legal.Matters.Any(m => Live(m) && m.Kind == MatterKind.UnlicensedSong && m.SongId == side.SongId && MatterKnown(m)) ? "It's past asking. Answer their letter." : null;

	/// <summary>Writes to the publishers' agent. The answer comes by mail; the copies aren't covered until it does.</summary>
	public bool AskForLicence(string recordId, string songId, bool cheaper, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		var side = SideOf(recordId, songId);
		if (LicenceBlock(side) is { } block) { message = block; return false; }
		if (Label.cashReserves < StampToday) { message = "You haven't got the stamp."; return false; }
		if (!DeskSpendMinutes(LicenceLetterMinutes)) { message = "There isn't time to write it today."; return false; }
		OfficeExpense(StampToday);
		var licence = SetLicence(side, LicenceKind.Asked, 0f);
		licence.AskedRate = cheaper ? CheaperRate : StatutoryRate;
		licence.AnswerDay = MailDay(PostingDay, 4 + (int)(MixedUnit($"{BandLife.WorldSeed}|licence|{songId}|{SceneDay}|days") * 4));
		message = $"You've written to the publishers' agent for “{side.Title}”{(cheaper ? " at a cent and a half" : "")}. Expect an answer about {DayText(licence.AnswerDay)}.";
		Note(message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>The statutory notice: no permission asked, two cents on every copy pressed from here on, and on any already made.</summary>
	public bool ServeNotice(string recordId, string songId, out string message) {
		if (!RequirePhysicalOffice(out message)) return false;
		var side = SideOf(recordId, songId);
		if (side?.Licence?.Kind != LicenceKind.Asked && LicenceBlock(side) is { } block) { message = block; return false; }
		if (Label.cashReserves < StampToday * 2f) { message = "You haven't got the postage."; return false; }
		if (!DeskSpendMinutes(NoticeMinutes)) { message = "There isn't time to type it today."; return false; }
		OfficeExpense(StampToday * 2f);
		SetLicence(side, LicenceKind.Notice, StatutoryRate);
		int made = StockFor(recordId)?.TotalPressed ?? 0;
		OwePressedSide(recordId, songId, made);
		message = $"Notice posted to {side.Publisher} and the Copyright Office for “{side.Title}”: two cents on every copy pressed" +
			(made > 0 ? $", starting with the {made:N0} already made (${made * StatutoryRate:N2})." : ".");
		AddOfficePaper("Notice of intention to use", message);
		Note(message);
		Changed?.Invoke();
		return true;
	}

	/// <summary>Copies made under a notice: the money is owed the day they're pressed, sold or not.</summary>
	private void OwePressedSide(string recordId, string songId, int copies) {
		if (copies <= 0) return;
		OweRoyalty("", copies * StatutoryRate);
		Label.monthlyExpenses += copies * StatutoryRate;
		// Not part of any week's sales, so it isn't part of what the week kept back.
		Catalog.KeptThisWeek -= copies * StatutoryRate;
	}

	private void OwePressing(string recordId, int copies) {
		if (Legal.Since == 0) return;
		foreach (var side in OutsideSides(recordId).Where(s => s.Licence?.Kind == LicenceKind.Notice)) OwePressedSide(recordId, side.SongId, copies);
	}

	/// <summary>The agent's answer. He says no to a label that's behind with its publishers, or that he has caught before; a
	/// lower rate goes to a label that asks nicely, some of the time.</summary>
	private void LicenceMailAtDawn() {
		foreach (var licence in Legal.Licences.Where(l => l.Kind == LicenceKind.Asked && SceneDay >= l.AnswerDay).ToList()) {
			string title = CompositionCatalogService.GetSong(licence.SongId)?.title ?? "the song";
			string text;
			bool caught = RecentMatters(MatterOutcome.Default) > 0 && Legal.Matters.Any(m => m.Kind == MatterKind.UnlicensedSong && m.Outcome == MatterOutcome.Default);
			if (RoyaltiesInArrears || caught) {
				licence.Kind = LicenceKind.Refused;
				text = $"no licence for “{title}”: {(RoyaltiesInArrears ? "your royalties are in arrears" : "they remember the last one")}. The statutory notice needs nobody's leave.";
			} else {
				bool cheaper = licence.AskedRate < StatutoryRate &&
					MixedUnit($"{BandLife.WorldSeed}|licence|{licence.SongId}|{Label.labelId}|rate") < .25f + .07f * EffectiveInstinct(ExecutiveVoice.Suit) - (KnownToFight ? .15f : 0f);
				licence.Kind = LicenceKind.Standard;
				licence.Rate = cheaper ? CheaperRate : StatutoryRate;
				licence.Day = SceneDay;
				// The licence runs from the first copy, so what has already sold is owed.
				int sold = ReleasedRecords.Where(r => r.baseRecord != null && (r.baseRecord.songId == licence.SongId || r.baseRecord.bSideSongId == licence.SongId)).Sum(r => (int)r.totalUnitsSold);
				if (sold > 0) { OweRoyalty("", sold * licence.Rate); Label.monthlyExpenses += sold * licence.Rate; Catalog.KeptThisWeek -= sold * licence.Rate; }
				text = $"the licence for “{title}” is on file: {(cheaper ? "a cent and a half" : "two cents")} on every copy made and sold, with the quarter's cheques." +
					(licence.AskedRate < StatutoryRate && !cheaper ? " They wouldn't take less." : "") + (sold > 0 ? $" ${sold * licence.Rate:N2} is owed on copies already sold." : "");
			}
			Note($"The publishers' agent wrote: {text}");
			AddOfficePaper("Mechanical licence", char.ToUpperInvariant(text[0]) + text[1..]);
		}
	}

	// ---- the unlicensed song ----------------------------------------------------------------------------------------

	/// <summary>How closely this publisher watches: .6 for one who never looks, 1.5 for one with a man on it.</summary>
	private static float PublisherWatch(string publisher) => .6f + .9f * MixedUnit($"{BandLife.WorldSeed}|publisher|{publisher}|watch");

	/// <summary>Copies sold before the publisher hears of it.</summary>
	private int NoticedAt(LicensedSide side, RecordRuntimeData rec) {
		float at = (1500f + 5000f * MixedUnit($"{BandLife.WorldSeed}|unlicensed|{Label.labelId}|{side.SongId}")) / PublisherWatch(side.Publisher);
		if (rec.peakPosition is > 0 and <= 40) at *= .5f;   // it's in the trades every week
		return (int)(at * SkipCover(side.SongId));
	}

	private void FindSongMatters() {
		foreach (var rec in ReleasedRecords.Where(r => r.baseRecord != null).OrderBy(r => r.baseRecord.recordId, StringComparer.Ordinal).ToList()) {
			string id = rec.baseRecord.recordId;
			foreach (var side in OutsideSides(id).Where(s => !s.Licensed)) {
				if (HasMatter(MatterKind.UnlicensedSong, songId: side.SongId) || rec.totalUnitsSold < NoticedAt(side, rec) || !RoomForMatter()) continue;
				int pressed = CopiesMade(id, rec);
				float fee = Money(pressed * StatutoryRate);
				OpenMatter(new LegalMatter {
					Kind = MatterKind.UnlicensedSong, Other = side.Publisher, RecordId = id, SongId = side.SongId, ArtistId = rec.baseRecord.artistId,
					Cause = $"“{side.Title}” went out {(side.BSide ? $"on the back of “{rec.baseRecord.title}”" : "as a plug side")} with no licence and no notice.",
					Claim = $"It has come to our attention that you have manufactured and sold phonograph records embodying the musical composition “{side.Title}”, of which we are the copyright proprietor. " +
						$"We find no record of any license having issued to you, nor of any notice of intention to use having been served. We are advised that not fewer than {pressed:N0} copies have been manufactured, " +
						$"upon which royalties at the statutory rate of two cents (2¢) per copy amount to ${fee:N2}. We must ask what you intend to do.",
					Principal = fee, Demand = fee, Exposure = fee * (SkippedKnowingly(side.SongId) ? UnlicensedMultiple : CarelessMultiple), Strength = .95f
				}, "Copyright Department");
				return;
			}
		}
	}

	/// <summary>Copies made: what your plant pressed, or what has sold if a P&amp;D distributor pressed its own.</summary>
	private int CopiesMade(string recordId, RecordRuntimeData rec) => Math.Max(StockFor(recordId)?.TotalPressed ?? 0, (int)(rec?.totalUnitsSold ?? 0));

	/// <summary>By the time they file, more copies have been made.</summary>
	private void RefigureLicenceClaim(LegalMatter m) {
		m.Principal = Money(Math.Max(m.Principal, CopiesMade(m.RecordId, FindReleasedRecord(m.RecordId)) * StatutoryRate));
		m.Exposure = Money(m.Principal * (SkippedKnowingly(m.SongId) ? UnlicensedMultiple : CarelessMultiple));
	}

	/// <summary>However it ended, the song is licensed at two cents from here, unless they let it drop or you pulled the record.</summary>
	private void SettleLicenceClaim(LegalMatter m) {
		if (m.Outcome is MatterOutcome.Dropped or MatterOutcome.Withdrawn || SideOf(m.RecordId, m.SongId) is not { } side) return;
		SetLicence(side, LicenceKind.Settled, StatutoryRate);
	}

	// ---- a share of the song ----------------------------------------------------------------------------------------

	public const float ConcededShare = .5f;

	/// <summary>Gives the other side their part of the song. Your own name comes off a song you didn't write; anybody else gets
	/// half of what the song earns from here on.</summary>
	private string GiveSongShare(LegalMatter m) {
		var record = FindReleasedRecord(m.RecordId)?.baseRecord;
		if (m.Kind == MatterKind.RealWriter) {
			string mine = CowritingService.LabelWriterId(Label.labelId);
			int at = record?.songwriterIds == null ? -1 : Array.IndexOf(record.songwriterIds, mine);
			if (at < 0 || record.songwriterShares == null || at >= record.songwriterShares.Length) return null;
			float share = record.songwriterShares[at];
			record.songwriterShares[at] = 0f;
			int first = Array.FindIndex(record.songwriterIds, id => id != mine);
			if (first >= 0 && first < record.songwriterShares.Length) record.songwriterShares[first] += share;
			return $"your name is off “{record.title}”";
		}
		if (Legal.Shares.Any(s => s.SongId == m.SongId)) return null;
		Legal.Shares.Add(new() { SongId = m.SongId, RecordId = m.RecordId, Payee = m.Other, Share = ConcededShare, Counted = (int)(FindReleasedRecord(m.RecordId)?.totalUnitsSold ?? 0) });
		return $"they have half of “{TitleForRecord(m.RecordId)}” from here on";
	}

	private void PaySongShares() {
		foreach (var share in Legal.Shares) {
			int sold = (int)(FindReleasedRecord(share.RecordId)?.totalUnitsSold ?? 0);
			if (sold <= share.Counted) continue;
			float amount = (sold - share.Counted) * StatutoryRate * share.Share;
			share.Counted = sold;
			OweRoyalty("", amount);
			Label.monthlyExpenses += amount;
			Catalog.KeptThisWeek -= amount;
		}
	}
}
