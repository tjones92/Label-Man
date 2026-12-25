using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>What somebody tells you about a paper. <paramref name="Who"/> is a name or a voice.</summary>
public sealed record LegalReading(string Who, string Text, ExecutiveVoice Voice = ExecutiveVoice.None);

// ============================================================================================
// WHO CAN READ IT TO YOU (LegalDepartmentDesign.md §2).
//
// The words are always on the page. What they mean, and whether they're a bluff, depends on who is reading: nobody, a Suit who
// can be confidently wrong, the royalty clerk on song paper, or an attorney by the job. A kind of claim that has bitten you
// once is explained from then on. Nothing here changes a case; it only says what the folder already holds.
// ============================================================================================
public partial class PlayerDesk {
	private const int LawyerVisitMinutes = 45;

	/// <summary>A paper read by the job: $35 to $60, by the paper.</summary>
	public float ReviewFee(string paper) => 35f + 5f * (int)(MixedUnit($"{BandLife.WorldSeed}|attorney|{Label?.labelId}|{paper}") * 6f);
	/// <summary>A lawyer to write the letters and stand up in court.</summary>
	public static float CounselFee(LegalMatter m) => RulesFor(m.Kind).Weight switch { MatterWeight.Nuisance => 60f, MatterWeight.Costly => 150f, MatterWeight.Dangerous => 275f, _ => 450f };

	private string LawyerBlock(float fee) => !TradeDay(SceneDay) || NowMinute < 9 * 60 || NowMinute + LawyerVisitMinutes > 17 * 60 ? "The attorney keeps office hours: weekdays, nine to five."
		: Label.cashReserves < fee ? $"He wants ${fee:F0} for it." : null;

	public string ReviewBlock(LegalMatter m) => m.Explained ? "It's been read to you." : LawyerBlock(ReviewFee(m.LetterItem));

	public bool HaveMatterRead(int number, out string message) {
		if (!TryMatter(number, LawyerVisitMinutes, out var m, out message)) return false;
		if (ReviewBlock(m) is { } block) { message = block; return false; }
		float fee = ReviewFee(m.LetterItem);
		DeskSpendMinutes(LawyerVisitMinutes);
		OfficeExpense(fee);
		m.Explained = true;
		message = $"The attorney read it for ${fee:F0}. {AttorneyReading(m)}";
		m.Log.Add($"{DayText(SceneDay)}: {message}");
		AddOfficePaper("Attorney's opinion", message);
		Changed?.Invoke();
		return true;
	}

	public string CounselBlock(LegalMatter m) => m.Counsel ? "He's on it." : LawyerBlock(CounselFee(m));

	public bool HireCounsel(int number, out string message) {
		if (!TryMatter(number, LawyerVisitMinutes, out var m, out message)) return false;
		if (CounselBlock(m) is { } block) { message = block; return false; }
		DeskSpendMinutes(LawyerVisitMinutes);
		float fee = CounselFee(m);
		OfficeExpense(fee);
		m.Counsel = m.Explained = true;
		message = $"The attorney has the {m.Other} folder for ${fee:F0}. {AttorneyReading(m)}";
		m.Log.Add($"{DayText(SceneDay)}: {message}");
		AddOfficePaper("Attorney's retainer letter", message);
		Changed?.Invoke();
		return true;
	}

	// ---- readings ---------------------------------------------------------------------------------------------------

	/// <summary>What a kind of claim is, in plain words, with nothing about how good this one is.</summary>
	public static string KindInPlainWords(MatterKind kind) => kind switch {
		MatterKind.UnlicensedSong => "The song belongs to a publisher, and you pressed it without his licence or a notice. The law gives him two cents on every copy pressed. Leave it and a court can add up to three times that again and stop the record until you pay.",
		MatterKind.SoundAlike => "They say your song copies theirs. If a judge agrees they get a share of the song's money. Anybody with an older song can write this letter.",
		MatterKind.RealWriter => "The person who wrote the song says you took credit for it. The usual cure is the credit back and the money that went with it.",
		MatterKind.LivingSource => "“Traditional” only holds if nobody living wrote it. Somebody says they did.",
		MatterKind.UnpaidRoyalties => "You sold the records and didn't pay the act its quarter. That's a broken contract. If a judge says so, the act can walk away and record for anybody.",
		MatterKind.Audit => "Their accountant has been through your books and says the statements came out low. If they were shaded, the gap is all there on paper.",
		MatterKind.MissingTrust => "You signed to hold a young singer's money. They want to see it.",
		MatterKind.OfAge => "Nobody under twenty-one can be held to a contract. Unless a court approved it, a singer can walk away from it on that birthday.",
		MatterKind.TwoContracts => "Two labels have paper on one act. Whoever signed first usually wins, and the records wait while it's argued.",
		MatterKind.VaultRelease => "The contract said the act had to agree before the tape came out. They can have the record called back.",
		MatterKind.ActName => "Two sets of people say they're the act. It turns on what the contract says about the name.",
		MatterKind.RivalUnit => "Somebody else is working under your act's name.",
		MatterKind.Counterfeit => "Somebody is pressing your record and keeping the money.",
		MatterKind.UnpaidBill => "It's an unpaid bill with a lawyer's letter on top. If they win they can come after the masters.",
		MatterKind.MastersClause => "The distribution paper said the masters made under it were theirs if you left.",
		MatterKind.Payola => "The government wants to know who you paid to play your records. What it has done so far is order labels to stop.",
		MatterKind.Libel => "They say the song tells a lie about a real person. It's rare for one of these to be lost over a record, and rarer for anybody to want to find out.",
		MatterKind.Sleeve => "You printed somebody's face or name without asking. It's fixed with money and new sleeves.",
		MatterKind.LooseTalk => "Something you or the act said in print. An apology usually ends it.",
		MatterKind.WalkOut => "The act is under contract to you and recording for somebody else. A judge can stop that, sometimes.",
		MatterKind.IrsTax => "Unpaid federal manufacturer's excise tax (pre-mid-1965) or Form 941 payroll withholdings. Paying other creditors ahead of Form 941 triggers 100% personal officer liability under IRC § 6672, and a federal tax lien blocks selling the label.",
		_ => "A distributor's figures don't agree with what was shipped."
	};

	private string AttorneyReading(LegalMatter m) {
		float s = m.Strength;
		string odds = m.Yours
			? s >= .7f ? "You've a good case." : s >= .45f ? "It could go either way." : "I'd save the filing fee."
			: s >= .85f ? "They have you. The only question is how much." : s >= .6f ? "They'd probably win it." : s >= .35f ? "It could go either way." : "It's a bluff. I'd write back that you owe them nothing.";
		string money = m.Yours ? $"The most a judge would give you is about ${m.Exposure:N0}."
			: m.Exposure > m.Demand * 1.05f ? $"They're asking ${m.Demand:N0}. The most a judge would give them is about ${m.Exposure:N0}." : $"${m.Demand:N0} is as bad as it gets.";
		string order = RulesFor(m.Kind) is var r && (r.StopsRecord && m.RecordId != null || r.StopsAct && m.ArtistId != null) && m.Stage < MatterStage.Filed && !m.Yours
			? $" If they file, expect an order stopping {(r.StopsRecord && m.RecordId != null ? "the record" : "the act")} inside a week." : "";
		return $"{KindInPlainWords(m.Kind)} {odds} {money}{order}";
	}

	/// <summary>Everybody who has something to say about this folder. Pure: the same folder and the same people say the same.</summary>
	public List<LegalReading> MatterReadings(LegalMatter m) {
		var said = new List<LegalReading>();
		if (m == null) return said;
		if (m.Explained || m.Counsel) { said.Add(new("The attorney", AttorneyReading(m))); return said; }
		if (OfficeCrew(OfficeRole.Publishing) is { Paused: false } clerk && SceneDay >= clerk.StartDay && RulesFor(m.Kind).SongPaper)
			said.Add(new(clerk.Name, KindInPlainWords(m.Kind) + (m.Principal > 0f && !m.Yours ? m.Demand > m.Principal * 1.1f ? $" By our books it's ${m.Principal:N2}, not ${m.Demand:N2}." : " Their figure agrees with our books." : "")));
		else if (Legal.Learned.Contains(m.Kind)) said.Add(new("You've seen one of these", KindInPlainWords(m.Kind)));
		int suit = EffectiveInstinct(ExecutiveVoice.Suit), fixer = EffectiveInstinct(ExecutiveVoice.Fixer);
		bool bluff = m.Strength < .35f;
		if (suit >= 3 && !m.Yours) {
			// Below 5 he can be confidently wrong: a third of the time at 3, a sixth at 4.
			bool wrong = suit < 5 && MatterUnit(m, "suit-read") < (suit == 3 ? .34f : .17f);
			said.Add(new("The Suit", bluff != wrong ? "That's a fishing letter. There's nothing behind it but the letterhead." : "Look at how short it is. People who are sure of themselves write short letters.", ExecutiveVoice.Suit));
		}
		if (fixer >= 5 && bluff && !m.Yours) said.Add(new("The Fixer", "I've sent this letter. You send it to twenty people and three of them pay.", ExecutiveVoice.Fixer));
		return said;
	}

	// ---- claims that may be nothing ---------------------------------------------------------------------------------

	private const int HitCopies = 15000, SongHitCopies = 20000;

	/// <summary>Another old song near enough to yours for its publisher to write. The nearest by tune and beat, never a draw.</summary>
	private static SongComposition NearestOlderSong(SongComposition ours, Genre genre) {
		if (ours == null) return null;
		static float Gap(SongComposition a, SongComposition b) => Math.Abs(a.melodicStrength - b.melodicStrength) + Math.Abs(a.rhythmicAppeal - b.rhythmicAppeal) + Math.Abs(a.commercialHook - b.commercialHook);
		return CompositionCatalogService.AllSongs.Where(s => s.primaryGenre == genre && s.originYear < ours.originYear && !s.isPublicDomain && s.songId != ours.songId &&
			s.rights?.controlType == PublishingControlType.ExternalPublisher).OrderBy(s => Gap(ours, s)).ThenBy(s => s.songId, StringComparer.Ordinal).FirstOrDefault();
	}

	/// <summary>A hit whose tune isn't very new, one with your name on somebody else's song, and a "traditional" song somebody wrote.</summary>
	private void FindAuthorshipMatters() {
		foreach (var rec in ReleasedRecords.Where(r => r.baseRecord is { format: ReleaseFormat.Single } b && b.playerMasterDealId == null && r.totalUnitsSold >= HitCopies)
				.OrderBy(r => r.baseRecord.recordId, StringComparer.Ordinal).ToList()) {
			if (!RoomForMatter()) return;
			var r = rec.baseRecord;
			var song = CompositionCatalogService.GetSong(r.songId);
			if (song == null) continue;
			float poolMoney = Money((int)rec.totalUnitsSold * StatutoryRate);
			if (MechanicalRoyaltyService.LabelCutInShare(r, Label) is > 0f and var share && rec.totalUnitsSold >= SongHitCopies && !HasMatter(MatterKind.RealWriter, songId: r.songId) &&
					ArtistManager.Instance?.GetArtist(r.artistId) is { } writer && WriterResents(writer)) {
				float taken = Money(poolMoney * share * .5f);
				OpenMatter(new LegalMatter { Kind = MatterKind.RealWriter, Other = writer.stageName, RecordId = r.recordId, SongId = r.songId, ArtistId = r.artistId,
					Cause = $"Your label's name is on {share:P0} of “{r.title}”, and {writer.stageName} wrote it.",
					Claim = $"We represent the author of the musical composition “{r.title}”. {Label.labelName} is credited with a {share:P0} interest in the said composition, to which it contributed neither words nor music. " +
						$"We demand correction of the registration and an accounting for all sums received by reason of the said credit, which we put at not less than ${taken * 1.5f:N2}.",
					Principal = taken, Demand = taken * 1.5f, Exposure = taken * 4f + 200f, Strength = .7f }, "Attorneys at Law");
				continue;
			}
			bool ownSong = PublishesSong(r.publishingControl, r.publishingControllerLabelId, true) && !CoverSource(r.songSource) && r.songSource != SongMaterialSource.TraditionalPublicDomain;
			if (ownSong && !HasMatter(MatterKind.SoundAlike, songId: r.songId)) {
				// The fact is in the song: how much of it is new. A label that pays up draws thinner claims.
				float strength = (.55f - r.originality) * 1.7f;
				if (strength >= (KnownToPay ? .1f : .2f) && NearestOlderSong(song, song.primaryGenre) is { } older) {
					OpenMatter(new LegalMatter { Kind = MatterKind.SoundAlike, Other = PublisherOf(older.songId, null), RecordId = r.recordId, SongId = r.songId, ArtistId = r.artistId,
						Cause = $"“{r.title}” is built a good deal like “{older.title}” ({older.originYear}), and it's selling.",
						Claim = $"We are the proprietors of the copyright in the musical composition “{older.title}”, published in {older.originYear}. It is the opinion of those we have consulted that your “{r.title}” " +
							"appropriates the melody and character of our said composition in substantial part. We are prepared to protect our rights. We should prefer to dispose of the matter amicably.",
						Principal = Money(poolMoney * .5f), Demand = Money(poolMoney * .5f), Exposure = Money(poolMoney * 1.5f + 150f), Strength = strength }, "Copyright Department");
					continue;
				}
			}
			if (song.isTraditional && r.publishingControl == PublishingControlType.PublicDomain && song.originYear >= LivingAuthorYear && !HasMatter(MatterKind.LivingSource, songId: r.songId)) {
				string author = LivingAuthor(song);
				OpenMatter(new LegalMatter { Kind = MatterKind.LivingSource, Other = author, RecordId = r.recordId, SongId = r.songId, ArtistId = r.artistId,
					Cause = $"You put “{r.title}” out as traditional. It dates from about {song.originYear}, and {author} says it's theirs.",
					Claim = $"I have heard your phonograph record of “{r.title}”, which the label gives as Traditional. I made that song in {song.originYear} and sang it before many people who will say so. I would like to know who is being paid for it.",
					Principal = poolMoney, Demand = poolMoney, Exposure = Money(poolMoney * 2f + 100f), Strength = Math.Clamp((song.originYear - LivingAuthorYear) / 45f + .25f, .25f, .85f) }, "");
			}
		}
	}

	private const int LivingAuthorYear = 1905;
	private static string LivingAuthor(SongComposition song) {
		string key = $"{BandLife.WorldSeed}|source|{song.songId}|";
		string first = new[] { "Ada", "Elijah", "Hattie", "Moses", "Cora", "Silas", "Della", "Amos" }[(int)(MixedUnit(key + "first") * 8)];
		return first + " " + new[] { "Pettway", "Goins", "Tackett", "Crowe", "Maddox", "Sizemore", "Vance", "Whitlow" }[(int)(MixedUnit(key + "last") * 8)];
	}

	/// <summary>Writers put up with a cut-in until the song is worth money and somebody in the act has stopped trusting you.</summary>
	private bool WriterResents(SimulatedArtist act) => act.members.Any(m => m.isActive && TrustOf(m.personId) < DefaultTrust);
}
