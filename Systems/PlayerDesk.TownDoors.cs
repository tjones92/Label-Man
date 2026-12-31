using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// A town place opens doors (SimTools/TownHitsDesign.md phase 3), for the player only: wholesale houses elsewhere doubt
/// the label less, disc jockeys in nearby towns listen, a house pays sooner on a single that is placing in its market, and
/// master buyers call on the places held. A place counts while it is on a list and for four weeks after. No draws.
/// --town-doors, on in the default profile (control: --no-town-doors); it needs --town-charts.
/// </summary>
public partial class PlayerDesk {
	public const string TownDoorsSwitch = "--town-doors";
	private static bool? townDoors;
	public static bool TownDoors => (townDoors ??= SimulationArguments.Get().Contains(TownDoorsSwitch)) && TownSales.Enabled;
	/// <summary>Checks only; null reads the command line again.</summary>
	internal static void SetTownDoorsForChecks(bool? on) => townDoors = on;

	internal const float SurveyMiles = 250f;
	internal const int FasterPayRank = 20, FasterPayWeeks = 8;

	/// <summary>How much a place says: a Top 40 place half, a Top 20 most, a Top 10 all of it.</summary>
	internal static float PlaceStrength(int rank) => rank <= 0 ? 0f : rank <= 10 ? 1f : rank <= 20 ? 0.8f : rank <= TownSales.ListSize ? 0.5f : 0f;


	/// <summary>The best recent place that bears on a market, 0-1. A town there or next door counts in full, one further off 60%.</summary>
	private (float Proof, TownPlace Place) TownProofFor(string recordId, string regionId) {
		if (!TownDoors || recordId == null) return (0f, null);
		var next = DistanceModel.GetAdjacentRegions(regionId);
		return TownSales.RecentPlaces(recordId)
			.Select(p => (Town: DistanceModel.GetCityById(p.CityId)?.parentRegionId, Place: p))
			.Select(x => (Proof: PlaceStrength(x.Place.Rank) * (x.Town == regionId || next.Contains(x.Town) ? 1f : LineFarProof), x.Place))
			.OrderByDescending(x => x.Proof).ThenBy(x => x.Place.Rank).FirstOrDefault();
	}

	/// <summary>The survey the player can put in front of a disc jockey: the best recent place in a town within 250 miles.</summary>
	internal (float Proof, string Town, int Rank) SurveyFor(string recordId, RadioStation station) {
		if (!TownDoors || recordId == null || DistanceModel.GetCityByName(station?.cityName)?.cityId is not { } city) return (0f, null, 0);
		var best = TownSales.RecentPlaces(recordId)
			.Where(p => p.CityId == city || DistanceModel.GetRoadMilesBetween(city, p.CityId) <= SurveyMiles)
			.OrderBy(p => p.Rank).ThenBy(p => p.CityId, StringComparer.Ordinal).FirstOrDefault();
		return best == null ? (0f, null, 0) : (PlaceStrength(best.Rank), TownName(best.CityId), best.Rank);
	}

	/// <summary>Whether a house in this market pays its bill for this single early: it made the Top 20 in a town there.</summary>
	internal bool TownPaysSooner(string recordId, string regionId) => TownDoors && TownSales.RecentPlaces(recordId)
		.Any(p => p.Rank <= FasterPayRank && DistanceModel.GetCityById(p.CityId)?.parentRegionId == regionId);

	private static int MarketCount(IEnumerable<string> cityIds) =>
		cityIds.Select(id => DistanceModel.GetCityById(id)?.parentRegionId).Where(r => r != null).Distinct().Count();

	/// <summary>The markets a master buyer sees the record breaking in: where a town has it Top 20, or without the switch
	/// the breakout stage.</summary>
	internal int PlayerBreakoutMarkets(RecordRuntimeData rec) => !TownDoors ? BreakoutMarkets(rec) : rec?.baseRecord == null ? 0
		: MarketCount(TownSales.RecentPlaces(rec.baseRecord.recordId).Where(p => p.Rank <= TownSales.BreakoutRank).Select(p => p.CityId));

	/// <summary>The same, never falling: what reopens a buyer who passed, or brings another call.</summary>
	private int BreakoutMarketsSoFar(RecordRuntimeData rec) => !TownDoors ? BreakoutMarkets(rec)
		: rec?.baseRecord == null ? 0 : MarketCount(TownSales.TownsEverTop20(rec.baseRecord.recordId));

	/// <summary>The first time a house owes the label money, say that the bill can be sold.</summary>
	private void TellAboutInvoices() {
		if (!TownDoors || Label == null || TownSales.InvoiceTold || Label.wholesaleReceivables.Count == 0) return;
		TownSales.InvoiceTold = true;
		const string words = "The wholesale house pays when it pays. If you can't wait, the invoice can be sold for 70 to 85 cents on the dollar: see Accounts.";
		Note(words);
		AddOfficePaper("About your invoices", words);
	}
}
