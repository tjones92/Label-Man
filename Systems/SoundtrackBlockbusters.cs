using System;
using Godot;

/// <summary>
/// How big soundtracks last and arrive (SimTools/SoundtrackBlockbusterNotes.md). Five switches, no extra draws; the game
/// profile has four on since 2026-12-24 and the pace since 2026-12-25:
///   --rack-soundtrack-fade              racks fade a soundtrack on the same box-office path stores use. Without it rack demand
///                                       has no time decay, and --soundtrack-hit-tail renews it as fast as it is spent, so a hit
///                                       sells the same number on racks every week for ever.
///   --soundtrack-blockbuster-pace=P     P blockbusters a year on average, whatever the number of soundtracks that year. Without
///                                       it each soundtrack has a 3.5% chance, which spends the decade's cap by about 1961.
///   --soundtrack-blockbuster-appeal=F   a blockbuster's record has appeal between F and 0.95. Without it about half have less
///                                       than 0.84 and never reach the top 20.
///   --soundtrack-blockbuster-renews     a blockbuster keeps finding new buyers wherever it peaks. Without it the renewal
///                                       (--soundtrack-hit-tail) waits for the top 20, so one that stalls at #22 never recovers.
///   --opening-soundtrack-spent=S        a soundtrack already old at the start has sold S of its audience as renewed since release,
///                                       in stores and on racks: 0.2 in the game profile. Without it stores
///                                       have sold half of one audience and racks none, so a three-year-old LP sells like a new one.
/// </summary>
public static class SoundtrackBlockbusters {
	public const string FadeSwitch = "--rack-soundtrack-fade", PaceSwitch = "--soundtrack-blockbuster-pace", AppealSwitch = "--soundtrack-blockbuster-appeal",
		RenewsSwitch = "--soundtrack-blockbuster-renews", SpentSwitch = "--opening-soundtrack-spent";
	public const float LegacyChance = 0.035f, BestAppeal = 0.95f;
	private static bool read, fade, renews;
	private static float pace, appeal, spent;
	private static void Read() {
		if (read) return;
		fade = GameyAuditArguments.Has(FadeSwitch);
		pace = GameyAuditArguments.Value(PaceSwitch, 0f, 5f) ?? 0f;
		appeal = GameyAuditArguments.Value(AppealSwitch, 0f, BestAppeal) ?? 0f;
		renews = GameyAuditArguments.Has(RenewsSwitch);
		spent = GameyAuditArguments.Value(SpentSwitch, 0f, 5f) ?? 0f;
		read = true;
	}
	internal static void SetForChecks(bool rackFade = false, float perYear = 0f, float appealFloor = 0f, bool alwaysRenews = false, float openingSpent = 0f) {
		read = true; fade = rackFade; pace = perYear; appeal = appealFloor; renews = alwaysRenews; spent = openingSpent;
	}
	public static bool RenewsAnywhere(ExternalMediaProfile profile) { Read(); return renews && profile?.isBlockbuster == true; }
	/// <summary>Share of its audience an opening soundtrack has sold; 0 when off.</summary>
	public static float OpeningSpent(RecordRuntimeData record) { Read(); return spent * SoundtrackHitTail.Renewal(record); }

	/// <summary>The chance that one new soundtrack is a blockbuster, given how many the year is expected to bring.</summary>
	public static float Chance(int year) {
		Read();
		return pace <= 0f ? LegacyChance : Mathf.Clamp(pace / Mathf.Max(1f, ExternalMediaService.OriginationsForYear(year) * SoundtrackOriginationEarly.Scale(year)), 0f, 1f);
	}

	/// <summary>A soundtrack's appeal: <paramref name="usual"/> unless it is a blockbuster and the floor is on, when the same draw
	/// (<paramref name="luck"/>, 0 to 1) places it between the floor and the best.</summary>
	public static float Appeal(ExternalMediaProfile profile, float usual, float luck) {
		Read();
		return appeal <= 0f || !profile.isBlockbuster ? usual : Mathf.Lerp(appeal, BestAppeal, Mathf.Clamp(luck, 0f, 1f));
	}

	/// <summary>What is left of a soundtrack's rack demand at its age: the store path. 1 when off or not a profiled soundtrack.</summary>
	public static float RackFade(RecordRuntimeData record, int month) {
		Read();
		if (!fade) return 1f;
		Album album = record?.baseRecord?.album;
		return album?.albumFormat == AlbumFormat.Soundtrack && album.externalMedia != null
			? AlbumSimulator.GetSoundtrackBoxOfficeMultiplier(album.externalMedia, record.weeksSinceRelease, month) : 1f;
	}
}
