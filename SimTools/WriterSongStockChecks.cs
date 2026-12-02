using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

/// <summary>
/// --writer-song-stock-check (SimTools/WriterSongStockDirective.md §6): song identity from book to master, save/load and
/// LP promotion (solo, a two-writer pair, a member beside a professional commission); keyed determinism; a co-written song
/// leaves every book once; inactive, departed and drafted members contribute nothing; the chooser spends nothing; the
/// desk writing clock; and the switch off leaves the legacy craft and spends nothing. Draws nothing from GameRandom.
/// </summary>
public static class WriterSongStockChecks {
	public static void Run() {
		int checks = 0;
		void Check(bool value, string message) { if (!value) throw new InvalidOperationException("WRITER_SONG_STOCK_CHECK failed: " + message); checks++; }
		ulong rng = GameRandom.State;
		bool wasEnabled = WriterSongStock.Enabled;
		var saved = new WorldSaveData();
		WriterSongStock.CaptureWorld(saved);
		try {
			int today = WriterSongStock.Today;
			int year = WriterSongStock.YearOf(today);
			var label = ChartManager.Instance.GetAllLabels().First(l => !l.isPlayerOwned && l.roster.Count > 0);

			// ---- switch off: legacy craft, no books, nothing spent --------------------------------------------------
			WriterSongStock.SetForChecks(false);
			WriterSongStock.Reset();
			var group = Act("wsc_group", ArtistType.VocalGroup, Genre.DooWop,
				Member("wsc_g1", 0.50f, writer: true), Member("wsc_g2", 0.95f, writer: false), Member("wsc_g3", 0.90f, writer: true, active: false));
			float legacy = SongMaterialSelectionService.ArtistWriterCraft(group);
			Check(Near(legacy, group.songwritingAbility * 0.6f + 0.95f * 0.4f), "Off: craft is the legacy max over every listed member");
			Check(WriterSongStock.ActBook(group).Count == 0 && !WriterSongStock.HasState, "Off: no book is built");

			WriterSongStock.SetForChecks(true);
			WriterSongStock.Reset();
			Check(SaveGameService.WritingVersion == 38, "On: the save is version 38");

			// ---- §4.4 credited writers ---------------------------------------------------------------------------------
			var writers = WriterSongStock.CreditedWriters(group, out bool flagged);
			Check(flagged && writers.Count == 1 && writers[0].personId == "wsc_g1", "Only the active flagged writer is credited; the departed one is not");
			Check(Near(SongMaterialSelectionService.ArtistWriterCraft(group), group.songwritingAbility * 0.6f + 0.50f * 0.4f),
				"Act craft reads the credited writer, not the most creative member");
			group.members[0].lifeState = MemberLifeState.Drafted;
			writers = WriterSongStock.CreditedWriters(group, out flagged);
			Check(!flagged && writers.Count == 1 && writers[0].personId == "wsc_g2", "A drafted writer gives way to the most creative available member");
			Check(Near(WriterSongStock.PersonCraft(writers[0], flagged), 0.95f * WriterSongStock.UnflaggedCraftScale), "...at the 80% discount");
			var drafted = WriterSongStock.EnsureWriter(group.members[0], group, today);
			int before = drafted.Written;
			WriterSongStock.Advance(drafted, group.members[0], group, today + 3 * 365);
			Check(drafted.Written == before && WriterSongStock.Counters.GetValueOrDefault("clock-away") > 0, "A drafted writer writes nothing while away");
			group.members[0].lifeState = MemberLifeState.Active;

			// ---- keyed determinism and the opening book -------------------------------------------------------------
			var solo = Act("wsc_solo", ArtistType.SoloMale, Genre.RockAndRoll, Member("wsc_s1", 0.62f, writer: true));
			string Snapshot(SimulatedArtist a) => string.Join(";", WriterSongStock.ActBook(a, today + 400).Select(s => $"{s.SongId}:{s.Hook:R}:{s.Title}"));
			WriterSongStock.Reset();
			string first = Snapshot(solo);
			WriterSongStock.Reset();
			string second = Snapshot(solo);
			Check(first.Length > 0 && first == second, "A writer's book is a pure function of the keys");
			WriterSongStock.Reset();
			var book = WriterSongStock.EnsureWriter(solo.members[0], solo, today);
			Check(book.Book.Count == WriterSongStock.OpeningBook && book.Drafts >= WriterSongStock.OpeningBook, "The opening book keeps the best B of k drafts");
			Check(book.Book.All(id => WriterSongStock.Get(id).Opening), "Opening songs are marked");
			float openingMean = book.Book.Average(id => WriterSongStock.Get(id).Hook);
			WriterSongStock.Advance(book, solo.members[0], solo, today + 20 * 365);
			var clock = WriterSongStock.Songs.Values.Where(s => !s.Opening && s.Writers[0] == "wsc_s1").ToList();
			Check(book.Written - WriterSongStock.OpeningBook >= 20, "The clock keeps writing over twenty years");
			Check(book.Book.Count <= WriterSongStock.BookCap, "The book is capped");
			// The clock songs that survive the cap are biased up; the spread of all drafted songs is σ around the craft hook.
			var draws = Enumerable.Range(0, 4000).Select(i => WriterSongStock.Normal($"check-normal|{i}")).ToList();
			double mean = draws.Average(), sd = Math.Sqrt(draws.Average(z => (z - mean) * (z - mean)));
			Check(Math.Abs(mean) < 0.06 && Math.Abs(sd - 1) < 0.05 && draws.Count(z => z > 3) > 0, "The song draw is a standard normal with real tails");
			Check(openingMean > 0f && clock.Count > 0, "Opening and clock songs both exist");

			// ---- construct-before-choose ----------------------------------------------------------------------------
			WriterSongStock.Reset();
			BookSong best = WriterSongStock.Best(solo);
			var key = new Record { recordId = "wsc_rec1", primaryGenre = Genre.RockAndRoll, format = ReleaseFormat.Single, danceability = 0.6f };
			SongComposition preview = WriterSongStock.Preview(best, key, solo, label, year);
			WriterSongStock.Preview(best, key, solo, label, year);
			Check(CompositionCatalogService.GetSong(best.SongId) == null && WriterSongStock.Spendable(best.SongId), "A preview registers and spends nothing");
			Check(preview.songId == best.SongId && preview.commercialHook == best.Hook && preview.compositionQuality == best.Craft, "A preview carries the book traits");

			// ---- identity: solo, heard -> signed -> printed -> saved -> promoted -------------------------------------
			var set = new List<PlayerDesk.RepertoireItem> { new() { Title = "placeholder", IsOriginal = true, SourceTag = "their own" },
				new() { Title = "A standard", SongId = "std", IsOriginal = false } };
			PlayerDesk.AttachBookSongs(set, solo, v => v);
			Check(set[0].SongId == best.SongId && set[0].Title == best.Title && set[0].ReadHook == best.Hook, "A heard original is the best book song, by ID and title");
			var signed = set.Select(i => new PlayerDesk.RepertoireItem { Title = i.Title, SongId = i.SongId, IsOriginal = i.IsOriginal }).ToList();
			Check(signed[0].SongId == best.SongId, "Signing copies the song ID");
			var master = new Record { recordId = "wsc_master1", primaryGenre = Genre.RockAndRoll, format = ReleaseFormat.Single, isPlayerOwned = true, danceability = 0.6f };
			SongComposition cut = WriterSongStock.Take(signed[0].SongId, master, solo, label, year, master.recordId);
			Check(cut != null && CompositionCatalogService.GetSong(best.SongId) == cut && cut.commercialHook == best.Hook, "Printing registers the same composition");
			Check(cut.credits.Count == 1 && cut.credits[0].writerId == "wsc_s1" && cut.credits[0].isArtistMember, "It is credited to its writer");
			Check(WriterSongStock.Take(best.SongId, master, solo, label, year, "other") == null, "A held song cannot be cut twice");
			CompositionCatalogService.ApplyToRecord(master, cut, SongMaterialSource.ArtistWritten, false, null, null, 0f, cut.originality, 0f);
			long spentBefore = SpentCount();
			WriterSongStock.CommitRecord(master);
			Check(WriterSongStock.Get(best.SongId).State == BookSongState.Recorded && WriterSongStock.Get(best.SongId).RecordId == master.recordId,
				"Committing the master spends the song");
			Check(!WriterSongStock.Writers["wsc_s1"].Book.Contains(best.SongId) && SpentCount() == spentBefore + 1, "...once, out of the book");
			string json = RoundTrip(out var restored);
			Check(restored.Songs[best.SongId].Hook == best.Hook && restored.Songs[best.SongId].State == BookSongState.Recorded, "Save/load keeps the song");
			Check(json == RoundTrip(out _), "Save/load is byte-stable");
			var promo = new Record { recordId = "wsc_promo1", format = ReleaseFormat.Single };
			CompositionCatalogService.ApplyToRecord(promo, cut, SongMaterialSource.ArtistWritten, false, null, null, 0f, cut.originality, 0f);
			WriterSongStock.CommitRecord(promo);
			Check(promo.songId == best.SongId && SpentCount() == spentBefore + 1, "LP promotion reuses the composition and spends nothing new");

			// ---- reservation dropped at week end ---------------------------------------------------------------------
			WriterSongStock.ActBook(solo, today + 365);   // let the clock finish more songs (B may be 1)
			BookSong next = WriterSongStock.Best(solo);
			var unreleased = new Record { recordId = "wsc_never", primaryGenre = Genre.RockAndRoll, format = ReleaseFormat.Single, danceability = 0.5f };
			SongComposition held = WriterSongStock.Take(next.SongId, unreleased, solo, label, year, unreleased.recordId);
			Check(!WriterSongStock.Spendable(next.SongId), "A held song is out of the book");
			WriterSongStock.AfterCompletedWeek();
			Check(WriterSongStock.Spendable(next.SongId), "A master that never issued returns its song");
			Check(WriterSongStock.Take(next.SongId, unreleased, solo, label, year, "again") == held, "...as the same composition");
			var placed = new Record { recordId = "again", songId = "someone-elses-song", format = ReleaseFormat.Single };
			WriterSongStock.CommitRecord(placed);
			Check(WriterSongStock.Spendable(next.SongId), "A master cut with other material does not spend the held song");

			// ---- a two-writer pair: one song, both books, spent once ------------------------------------------------
			var pair = Act("wsc_pair", ArtistType.Duo, Genre.Folk, Member("wsc_p1", 0.70f, writer: true), Member("wsc_p2", 0.80f, writer: true));
			WriterSongStock.ActBook(pair, today);
			BookSong co = null;
			for (int d = 30; co == null && d < 20 * 365; d += 30) {
				WriterSongStock.ActBook(pair, today + d);
				co = WriterSongStock.Songs.Values.FirstOrDefault(s => s.Writers.Count == 2 && s.State == BookSongState.Unrecorded &&
					WriterSongStock.Writers[s.Writers[0]].Book.Contains(s.SongId) && WriterSongStock.Writers[s.Writers[1]].Book.Contains(s.SongId));
			}
			Check(co != null, "A pair writes together");
			var pairMaster = new Record { recordId = "wsc_pair_master", primaryGenre = Genre.Folk, format = ReleaseFormat.Single, danceability = 0.5f };
			SongComposition pairSong = WriterSongStock.Take(co.SongId, pairMaster, pair, label, year, pairMaster.recordId);
			Check(pairSong.credits.Count == 2 && pairSong.credits.All(c => Near(c.share, 0.5f)), "A co-write is credited to both writers");
			pairMaster.songId = pairSong.songId;
			long pairBefore = SpentCount();
			WriterSongStock.CommitRecord(pairMaster);
			WriterSongStock.CommitRecord(pairMaster);
			Check(SpentCount() == pairBefore + 1 && co.Writers.All(p => !WriterSongStock.Writers[p].Book.Contains(co.SongId)), "A co-written song leaves every book, once");

			// ---- a member beside a professional commission: the book is untouched ----------------------------------
			SongComposition pro = CompositionCatalogService.AllSongs.FirstOrDefault(s => s.originKind == SongOriginKind.ProfessionalOffice);
			if (pro != null) {
				int bookBefore = WriterSongStock.Writers["wsc_p1"].Book.Count;
				Check(WriterSongStock.Claim(pro, pair, "wsc_pro_master", year), "A professional song is not a book song");
				var proMaster = new Record { recordId = "wsc_pro_master", songId = pro.songId, format = ReleaseFormat.Single };
				long proBefore = SpentCount();
				WriterSongStock.CommitRecord(proMaster);
				Check(SpentCount() == proBefore && WriterSongStock.Writers["wsc_p1"].Book.Count == bookBefore, "A commission spends nothing from the member's book");
			}

			// ---- the desk writing clock -------------------------------------------------------------------------------
			WriterSongStock.Reset();
			var deskWriter = solo.members[0];
			var deskBook = WriterSongStock.EnsureWriter(deskWriter, solo, today - 100);
			deskBook.NextSongDay = today + 30;
			BookSong desk = WriterSongStock.WritingSession(solo, new[] { deskWriter }, today, out int toGo);
			Check(desk == null && toGo == 23 && deskBook.NextSongDay == today + 23, "A session banks a week: nothing new yet");
			int sessions = 1;
			while (desk == null && sessions < 10) { desk = WriterSongStock.WritingSession(solo, new[] { deskWriter }, today, out toGo); sessions++; }
			Check(desk != null && sessions == 5 && desk.Writers.Single() == deskWriter.personId, "Enough focused sessions finish the song");
			Check(WriterSongStock.WritingSession(solo, new[] { deskWriter }, today, out toGo) == null && toGo > 0, "No second song the same day");
			for (int i = 0; i < 20; i++) WriterSongStock.WritingSession(solo, new[] { deskWriter }, today, out toGo);
			Check(deskBook.NextSongDay >= today + WriterSongStock.MinSongGapDays, "Pressing harder cannot beat the minimum gap");
			var pairBook = WriterSongStock.EnsureWriter(pair.members[0], pair, today - 100);
			WriterSongStock.EnsureWriter(pair.members[1], pair, today - 100);
			pairBook.NextSongDay = today + 3; WriterSongStock.Writers["wsc_p2"].NextSongDay = today + 90;
			BookSong band = WriterSongStock.WritingSession(pair, pair.members, today, out _);
			Check(band != null && band.Writers.Count == 2 && band.Writers[0] == "wsc_p1", "A Band Room pair writes on the due writer's clock, together");

			// ---- opening career: self-written sides spend the best songs --------------------------------------------
			WriterSongStock.Reset();
			var veteran = Act("wsc_veteran", ArtistType.SoloMale, Genre.Folk, Member("wsc_v1", 0.92f, writer: true));
			var history = Enumerable.Range(0, 12).Select(i => new PublicReleaseEntry { year = 1957 + i / 4, format = ReleaseFormat.Single, title = "h" + i }).ToList();
			WriterSongStock.ReplayOpeningCareer(veteran, history, 1957, 1960);
			var spent = WriterSongStock.Songs.Values.Where(s => s.RecordId?.StartsWith("opening:wsc_veteran:") == true).ToList();
			Check(spent.Count > 0 && spent.All(s => s.State == BookSongState.Recorded), "A self-writing history spends book songs");
			Check(WriterSongStock.Writers["wsc_v1"].EntryDay == WriterSongStock.DayOf(new GameDate(1957, 1, 1)), "The writer entered at the career's start");
			string replay = string.Join(";", spent.Select(s => s.SongId));
			WriterSongStock.Reset();
			WriterSongStock.ReplayOpeningCareer(veteran, history, 1957, 1960);
			Check(replay == string.Join(";", WriterSongStock.Songs.Values.Where(s => s.RecordId?.StartsWith("opening:wsc_veteran:") == true).Select(s => s.SongId)),
				"The opening replay is keyed");

			Check(GameRandom.State == rng, "Nothing here draws from GameRandom");
			GD.Print($"WRITER_SONG_STOCK_CHECK passed checks={checks}");
		} finally {
			WriterSongStock.RehydrateWorld(saved);
			WriterSongStock.SetForChecks(wasEnabled);
		}
	}

	/// <summary>
	/// --writer-song-stock-desk-check (§4.6, Phase 4): the real desk with the switch on. A signed act's songbook offers its
	/// writers' book songs; Write a New Song banks work until the clock finishes a song (honest "nothing new yet"); a Band
	/// Room pair session writes on the pair's clock; the studio resolves the book song itself and the cut spends it.
	/// Run in its own process: it founds a player label.
	/// </summary>
	public static void RunDesk() {
		int checks = 0;
		void Check(bool value, string message) { if (!value) throw new InvalidOperationException("WRITER_SONG_STOCK_DESK_CHECK failed: " + message); checks++; }
		WriterSongStock.SetForChecks(true);
		PlayerDesk desk = PlayerDesk.Instance;
		var cities = DistanceModel.GetCities();
		Check(desk != null && desk.FoundLabel("Book Probe", cities[0].cityId, FoundingArchetype.ExMusician, out _), "found a player label");
		int year = TimeManager.Instance.CurrentDate.year;
		SimulatedArtist act = ArtistManager.Instance.GetUnsignedArtists()
			.Where(a => a.members.Count(m => m.isActive && m.isPrimaryWriter) >= 2)
			.OrderBy(a => a.artistId, StringComparer.Ordinal).FirstOrDefault();
		Check(act != null, "an unsigned act with two flagged writers exists");
		desk.Label.SignArtist(act, year, desk.Label.GenerateTermSheet(act, year));
		ArtistManager.Instance.SignArtist(act, desk.Label.labelId, year);
		desk.Label.cashReserves = 5000f;

		var book = WriterSongStock.ActBook(act);
		var options = desk.MaterialOptionsFor(act).Where(o => o.Kind == PlayerDesk.MaterialKind.Original).ToList();
		Check(book.Count > 0 && book.All(s => options.Count(o => o.SongId == s.SongId) == 1), "The songbook offers every unspent book song, once");

		// Write a New Song: work is banked until a song is finished; no song per press.
		TimeManager.Instance.RestoreClock(TimeManager.Instance.CurrentDate, 9);
		int written = desk.Songs.Count, presses = 0;
		string message = "", said = "";
		while (desk.Songs.Count == written && presses < 6 && desk.WriteSongs(act, out message)) { presses++; said = message; }
		Check(presses >= 1, "Write a New Song can be pressed");
		var fresh = desk.Songs.Skip(written).ToList();
		Check(fresh.Count <= 1, "At most one song per finished clock, never one per press");
		if (fresh.Count == 1) {
			BookSong s = WriterSongStock.Get(fresh[0].SongId);
			Check(s != null && s.Hook == fresh[0].Hook && s.State == BookSongState.Unrecorded, "A desk song is a book song with its stored hook");
			Check(desk.MaterialOptionsFor(act).Count(o => (o.WrittenSong?.SongId ?? o.SongId) == s.SongId) == 1, "...listed once in the studio");
		} else Check(said.Contains("Nothing new yet") || said.Contains("Nothing worth keeping"), "An unfinished session says so: " + said);

		// The Band Room pair session lands through the daily step on the pair's clock.
		var pair = act.members.Where(m => m.isActive && m.isPrimaryWriter).OrderBy(m => m.personId, StringComparer.Ordinal).Take(2).ToList();
		// Both clocks a little past the delivery day, so the session's focused week is what finishes the song.
		foreach (Musician m in pair) {
			WriterBook w = WriterSongStock.EnsureWriter(m, act, WriterSongStock.Today - 100);
			w.NextSongDay = WriterSongStock.Today + 35;
		}
		int songsBefore = desk.Songs.Count;
		TimeManager.Instance.RestoreClock(TimeManager.Instance.CurrentDate, 9);
		Check(desk.BookWritingSession(act, pair[0], pair[1], false, out message), "Book a pair writing session: " + message);
		var process = typeof(PlayerDesk).GetMethod("ProcessWritingSessions", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
		process.Invoke(desk, new object[] { TimeManager.Instance.CurrentDate.AddDays(30) });
		var band = desk.Songs.Skip(songsBefore).ToList();
		Check(band.Count == 1 && WriterSongStock.Get(band[0].SongId)?.Writers.Count == 2, "The pair's song is a co-written book song");

		// The studio cuts the book song itself, and the cut spends it.
		BookSong cutSong = WriterSongStock.ActBook(act).First();
		var record = new Record { recordId = "player_wss_check", primaryGenre = act.primaryGenre, format = ReleaseFormat.Single, isPlayerOwned = true, danceability = 0.6f };
		var resolve = typeof(PlayerDesk).GetMethod("ResolveBookOriginal", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
		var material = (SelectedSongMaterial)resolve.Invoke(desk, new object[] { cutSong.SongId, act, record, year });
		Check(material?.Song?.songId == cutSong.SongId && material.Song.commercialHook == cutSong.Hook, "The studio prints the book song with its stored traits");
		SongMaterialApplicationService.Apply(record, material, desk.Label, act);
		WriterSongStock.CommitRecord(record);
		Check(cutSong.State == BookSongState.Recorded && desk.MaterialOptionsFor(act).All(o => (o.WrittenSong?.SongId ?? o.SongId) != cutSong.SongId),
			"Once cut, it leaves the songbook");
		GD.Print($"WRITER_SONG_STOCK_DESK_CHECK passed checks={checks} presses={presses} deskSong={fresh.Count}");
	}

	private static long SpentCount() => WriterSongStock.Counters.Where(p => p.Key.StartsWith("spent:", StringComparison.Ordinal)).Sum(p => p.Value);

	private static string RoundTrip(out WriterSongStockSaveData restored) {
		var world = new WorldSaveData();
		WriterSongStock.CaptureWorld(world);
		string json = JsonSerializer.Serialize(world.WriterSongStock, SaveGameService.TestJsonOptions);
		restored = JsonSerializer.Deserialize<WriterSongStockSaveData>(json, SaveGameService.TestJsonOptions);
		WriterSongStock.RehydrateWorld(new WorldSaveData { WriterSongStock = restored });
		return json;
	}

	private static bool Near(float a, float b) => Math.Abs(a - b) < 1e-4f;

	private static Musician Member(string id, float creativity, bool writer, bool active = true) => new(id, "Wsc", id, true, 1938) {
		creativity = creativity, isPrimaryWriter = writer, isActive = active, technicalSkill = 0.6f, stagePresence = 0.6f,
		studioEfficiency = 0.6f, reliability = 0.6f, ego = 0.4f, loyalty = 0.6f, temperament = 0.6f, musicalVersatility = 0.6f,
		joinedYear = 1958, isFoundingMember = true
	};

	private static SimulatedArtist Act(string id, ArtistType type, Genre genre, params Musician[] members) {
		var artist = new SimulatedArtist { artistId = id, stageName = id, type = type, primaryGenre = genre, formedYear = 1958 };
		artist.members.AddRange(members);
		artist.RecalculateStats();
		return artist;
	}
}
