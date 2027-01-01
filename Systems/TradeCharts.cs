using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>The lists a 1960s trade paper actually printed.</summary>
public enum TradeChartKind { Hot100, TopLps, RnB, Country, EasyListening, Regional, RegionalCounter, TownSurvey, Breakouts }

/// <summary>One printed line of a trade list. <see cref="LastRank"/> is 0 for a new entry, -1 where the list has no
/// week-on-week memory (regional action), which prints a dash and never a NEW flag.</summary>
public sealed class TradeChartRow {
	public RecordRuntimeData Record;
	public int Rank, LastRank;
	public string Evidence;
	/// <summary>A short tag printed on the line itself (a town list's local acts, a breakout's town); null for none.</summary>
	public string Mark;
}

/// <summary>A list ready to print: its title, what it ranks, and the rows (empty with a note when the list is not
/// published yet).</summary>
public sealed class TradeChartView {
	public string Title, Noun, Note;
	/// <summary>What the record card calls this list ("Country", "Great Lakes"); null for the Hot 100 and Top LPs, whose positions are the record's own.</summary>
	public string ListName;
	public List<TradeChartRow> Rows = new();
}

/// <summary>
/// The genre and regional lists on the trade sheet, built from the same records the Hot 100 ranks.
///
/// Billboard in the 1960s printed a Hot 100 of singles, a Top LPs list, R&amp;B and Country singles lists, and from
/// July 1961 an Easy Listening list; a "regional action" box listed what was selling market by market. Those are the
/// lists here. Gospel, Jazz and the rest had no weekly singles list of their own in the decade, so they get none.
///
/// The genre and regional lists are VIEWS over this week's sales, not new simulation: nothing here writes to a record,
/// draws a random number or feeds back into the market, so building one cannot move a seeded stream. A genre list is
/// ranked on units sold this week; last week's rank is the same ranking over last week's units, which gives the
/// movement column without a stored history (and so without a save field).
/// </summary>
public static class TradeCharts {
	/// <summary>The one place the trade paper's masthead is spelled. A real trade name today; swap it for a house name
	/// here (and in nothing else) before anything ships.</summary>
	public const string TradeName = "BILLBOARD";

	/// <summary>Billboard's Easy Listening list began in July 1961.</summary>
	public static readonly GameDate EasyListeningFirstIssue = new(1961, 7, 17);

	/// <summary>Billboard ran no R&amp;B singles list between these two issues (last printed Nov 23, 1963; back Jan 30, 1965) and
	/// never said why. Nothing in the simulation reads the list, so only the printed page has the gap.</summary>
	public static readonly GameDate RnBLastIssue = new(1963, 11, 23), RnBReturnIssue = new(1965, 1, 30);
	public static bool RnBListSuspended(GameDate issue) => issue > RnBLastIssue && issue < RnBReturnIssue;

	public const int GenreListSize = 50, EasyListeningSize = 40, RegionalListSize = 30;

	public static string TabName(TradeChartKind kind) => kind switch {
		TradeChartKind.Hot100 => "HOT 100",
		TradeChartKind.TopLps => "TOP LPs",
		TradeChartKind.RnB => "R&B",
		TradeChartKind.Country => "COUNTRY",
		TradeChartKind.EasyListening => "EASY LISTENING",
		TradeChartKind.RegionalCounter => "COUNTER SALES",
		TradeChartKind.TownSurvey => "TOWN SURVEY",
		TradeChartKind.Breakouts => "BREAKOUTS",
		_ => "REGIONAL",
	};

	/// <summary>Which genres a list carries. Hot 100 and LPs carry everything.</summary>
	public static bool Carries(TradeChartKind kind, Genre genre) {
		switch (kind) {
			case TradeChartKind.RnB:
				return genre == Genre.Motown || (GenreCatalog.TryGet(genre, out GenreProfile rnb) && rnb.Family == GenreFamily.RhythmAndSoul);
			case TradeChartKind.Country:
				return GenreCatalog.TryGet(genre, out GenreProfile country) && country.Family == GenreFamily.Country;
			case TradeChartKind.EasyListening:
				return genre is Genre.EasyListening or Genre.TraditionalPop or Genre.BossaNova or Genre.BaroquePop or Genre.SunshinePop;
			default:
				return true;
		}
	}

	public static TradeChartView Build(TradeChartKind kind, string regionId, GameDate today) {
		ChartManager manager = ChartManager.Instance;
		var view = new TradeChartView();
		if (manager == null) { view.Title = TradeName; view.Noun = "SINGLES"; return view; }

		switch (kind) {
			case TradeChartKind.Hot100:
				view.Title = $"{TradeName} HOT 100 — SINGLES";
				view.Noun = "SINGLES";
				foreach (RecordRuntimeData record in manager.GetCurrentChart())
					view.Rows.Add(new TradeChartRow { Record = record, Rank = record.currentPosition, LastRank = record.lastWeekPosition });
				return view;

			case TradeChartKind.TopLps:
				view.Title = $"{TradeName} TOP LPs";
				view.Noun = "LPs";
				foreach (RecordRuntimeData record in manager.GetCurrentAlbumChart())
					view.Rows.Add(new TradeChartRow { Record = record, Rank = record.currentPosition, LastRank = record.lastWeekPosition });
				return view;

			case TradeChartKind.Regional:
				return BuildRegional(manager, regionId, countersOnly: false);

			case TradeChartKind.RegionalCounter:
				return BuildRegional(manager, regionId, countersOnly: true);

			case TradeChartKind.TownSurvey:
				return BuildTownSurvey(manager, regionId);

			case TradeChartKind.Breakouts:
				return BuildBreakouts(manager);

			default:
				return BuildGenre(manager, kind);
		}
	}

	private static TradeChartView BuildGenre(ChartManager manager, TradeChartKind kind) {
		var view = new TradeChartView { Noun = "SINGLES" };
		int size = kind == TradeChartKind.EasyListening ? EasyListeningSize : GenreListSize;
		switch (kind) {
			case TradeChartKind.RnB: view.Title = $"{TradeName} HOT R&B SINGLES"; view.ListName = "R&B"; break;
			case TradeChartKind.Country: view.Title = $"{TradeName} HOT COUNTRY SINGLES"; view.ListName = "Country"; break;
			default: view.Title = $"{TradeName} EASY LISTENING"; view.ListName = "Easy Listening"; break;
		}
		GameDate issue = manager.ChartWeekEndingDate;
		if (kind == TradeChartKind.EasyListening && issue < EasyListeningFirstIssue) {
			view.Note = "THE TRADE DOES NOT PRINT AN EASY LISTENING LIST UNTIL JULY 17, 1961.";
			return view;
		}
		if (kind == TradeChartKind.RnB && RnBListSuspended(issue)) {
			view.Note = $"{TradeName} HAS PRINTED NO R&B LIST SINCE THE NOVEMBER 23, 1963 ISSUE.\nR&B RECORDS STILL PLACE ON THE HOT 100 AND IN REGIONAL ACTION.";
			return view;
		}
		// No previous list exists for an inaugural issue or the first one after a suspension.
		bool noPrevious = kind == TradeChartKind.EasyListening && issue.AddDays(-7) < EasyListeningFirstIssue ||
			kind == TradeChartKind.RnB && issue >= RnBReturnIssue && RnBListSuspended(issue.AddDays(-7));

		List<RecordRuntimeData> pool = manager.GetAllRecords()
			.Where(r => r.baseRecord != null && r.baseRecord.format != ReleaseFormat.Album && Carries(kind, r.baseRecord.primaryGenre))
			.ToList();
		List<RecordRuntimeData> now = pool.Where(r => r.unitsThisWeek > 0)
			.OrderByDescending(r => r.unitsThisWeek).ThenByDescending(r => r.totalUnitsSold).ThenBy(r => r.baseRecord.recordId, StringComparer.Ordinal)
			.Take(size).ToList();
		var before = new Dictionary<RecordRuntimeData, int>();
		int lastRank = 0;
		foreach (RecordRuntimeData record in pool.Where(r => r.unitsPreviousWeek > 0)
				.OrderByDescending(r => r.unitsPreviousWeek).ThenByDescending(r => r.totalUnitsSold).ThenBy(r => r.baseRecord.recordId, StringComparer.Ordinal))
			before[record] = ++lastRank;
		for (int i = 0; i < now.Count; i++)
			view.Rows.Add(new TradeChartRow { Record = now[i], Rank = i + 1, LastRank = noPrevious ? -1 : before.TryGetValue(now[i], out int was) && was <= size ? was : 0 });
		if (view.Rows.Count == 0) view.Note = "NOTHING OF THIS KIND SOLD THIS WEEK.";
		return view;
	}

	/// <summary>--town-charts: one town's Top 40; <paramref name="cityId"/> travels in Build's region slot.</summary>
	private static TradeChartView BuildTownSurvey(ChartManager manager, string cityId) {
		MarketCity city = DistanceModel.GetCityById(cityId);
		string name = city?.name ?? "THE TOWNS";
		var view = new TradeChartView { Title = $"{TradeName} TOWN SURVEY — {name.ToUpperInvariant()}", Noun = "SINGLES", ListName = $"{name} survey" };
		IReadOnlyList<TownRow> rows = TownSales.List(cityId);
		for (int i = 0; i < rows.Count; i++) {
			RecordRuntimeData record = manager.GetRecordRuntimeData(rows[i].RecordId);
			if (record?.baseRecord == null) continue;
			bool own = record.baseRecord.isPlayerOwned;
			int was = TownSales.PreviousPlace(rows[i].RecordId, cityId), best = TownSales.Best(rows[i].RecordId, cityId);
			string evidence = $"#{i + 1} of {rows.Count} listed" + (rows[i].Local ? " · a local record" : "") +
				(own ? $" · about {rows[i].Copies:N0} copies here · best here #{best}" : "");
			view.Rows.Add(new TradeChartRow { Record = record, Rank = i + 1, LastRank = TownSales.Previous == null ? -1 : was,
				Evidence = evidence, Mark = own ? "YOURS" : rows[i].Local ? "LOCAL" : null });
		}
		if (view.Rows.Count == 0) view.Note = "NO LIST PRINTED FOR THIS TOWN THIS WEEK.";
		return view;
	}

	private static TradeChartView BuildBreakouts(ChartManager manager) {
		var view = new TradeChartView { Title = $"{TradeName} BREAKOUTS", Noun = "SINGLES", ListName = "Breakouts" };
		bool NeverCharted(string id) => manager.GetRecordRuntimeData(id) is { } r && r.peakPosition == 0;
		foreach (var (id, cityId, rank) in TownSales.Breakouts(NeverCharted)) {
			string town = DistanceModel.GetCityById(cityId)?.name ?? cityId;
			view.Rows.Add(new TradeChartRow { Record = manager.GetRecordRuntimeData(id), Rank = view.Rows.Count + 1, LastRank = -1,
				Mark = $"{town} No. {rank}", Evidence = $"Breaking in {town}: No. {rank} on the town survey, not yet on the Hot 100" });
		}
		if (view.Rows.Count == 0) view.Note = "NOTHING IS BREAKING OUT THIS WEEK.";
		return view;
	}

	private static int RegionalActionUnits(RecordRuntimeData record, string regionId, int week, bool countersOnly) {
		int trunk = PlayerDesk.Instance?.SettledRegionalTrunkUnits(record.baseRecord.recordId, regionId, week, countersOnly) ?? 0;
		return countersOnly ? trunk : trunk +
			LocalPromotion.Units(record.regionalData.GetValueOrDefault(regionId), LocalPromotion.FeedbackGroup.Audience);
	}

	private static TradeChartView BuildRegional(ChartManager manager, string regionId, bool countersOnly) {
		MarketRegion region = manager.GetRegionById(regionId) ?? manager.GetAllRegions().FirstOrDefault();
		string name = region?.regionName ?? "THE REGIONS";
		string list = countersOnly ? $"{name} Counter Sales" : name;
		string heading = countersOnly ? "REGIONAL ACTION · COUNTER SALES" : "REGIONAL ACTION";
		var view = new TradeChartView { Title = $"{TradeName} {heading} — {name.ToUpperInvariant()}", Noun = "SINGLES", ListName = list };
		if (region == null) return view;
		int week = manager.GetCurrentChartWeek();
		var top = manager.GetAllRecords()
			.Where(r => r.baseRecord != null && r.baseRecord.format != ReleaseFormat.Album)
			.Select(r => (Record: r, Units: RegionalActionUnits(r, region.regionId, week, countersOnly)))
			.Where(r => r.Units > 0)
			.OrderByDescending(r => r.Units).ThenBy(r => r.Record.baseRecord.recordId, StringComparer.Ordinal)
			.Take(RegionalListSize).ToList();
		for (int i = 0; i < top.Count; i++) {
			var (record, units) = top[i];
			// The copies behind a place are printed only for the player's own record; the trade never published a rival's count.
			bool own = record.baseRecord.isPlayerOwned;
			string evidence = $"#{i + 1} of {top.Count} listed" +
				(own ? $" · {units:N0} {(countersOnly ? "settled trunk copies" : "counted regional copies")}" : "");
			if (own && countersOnly && PlayerDesk.Instance is { } desk) {
				int previous = desk.SettledRegionalTrunkUnits(record.baseRecord.recordId, region.regionId, week - 1, true);
				if (previous > 0) evidence += $" · {previous:N0} last issue";
			}
			view.Rows.Add(new TradeChartRow { Record = record, Rank = i + 1, LastRank = -1, Evidence = evidence });
		}
		if (view.Rows.Count == 0) view.Note = countersOnly ? "NO TRUNK SALES REPORTED FROM THIS MARKET THIS WEEK." : "NO SALES REPORTED FROM THIS MARKET THIS WEEK.";
		return view;
	}
}
