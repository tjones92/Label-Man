using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

// ============================================================================================
// THE LABEL'S OWN COPIES, OUT OF TOWN.
//
// A wholesale house sells the copies the label had pressed: its opening order and every reorder come out of the
// office stock. A market covered only by a P&D deal is different, because the distributor presses there.
// A one-stop buys what it can move and no more. And a market the record never reached can't be proof of anything.
//
// Player only: no AI record, label or draw is touched. The sizes below are authored; no 1960 figure was found.
// ============================================================================================
public partial class PlayerDesk {
	// ---- the wholesale houses ------------------------------------------------------------------------------

	private const int HouseSmallLot = 25;

	/// <summary>One title's shipments to the houses this chart week. Not saved: a reload starts the week's count again.</summary>
	private sealed class HouseDraw { public int Week, Left, Shipped, Short; }
	private readonly Dictionary<string, HouseDraw> houseDraws = new(StringComparer.Ordinal);

	/// <summary>True where a house carries the label's own pressing, and no P&amp;D deal presses this record for the market.</summary>
	internal static bool HouseDrawsOnStock(AILabel label, string regionId, string recordId) =>
		label?.isPlayerOwned == true && label.independentDistributionRegions.Contains(regionId) &&
		!(label.RecordCoveredByActiveDeal(recordId) && (label.activeDeal.grantedRegions?.Contains(regionId) ?? false));

	private HouseDraw HouseDrawFor(string recordId) {
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		if (houseDraws.TryGetValue(recordId, out var draw) && draw.Week == week) return draw;
		int free = StockFor(recordId)?.Remaining ?? 0;
		// Half the free stock in a week, so the houses can't empty the office before the owner has a copy to carry.
		return houseDraws[recordId] = new HouseDraw { Week = week, Left = free <= HouseSmallLot ? free : (free + 1) / 2 };
	}

	/// <summary>Ships a house what it ordered, as far as the pressed copies go. Returns the copies sent.</summary>
	internal int ShipToHouse(string recordId, int wanted) {
		if (wanted <= 0) return 0;
		var draw = HouseDrawFor(recordId);
		PressStock stock = StockFor(recordId);
		int sent = Math.Min(wanted, Math.Min(draw.Left, stock?.Remaining ?? 0));
		if (sent > 0) { stock.Remaining -= sent; draw.Left -= sent; draw.Shipped += sent; }
		draw.Short += wanted - sent;
		return sent;
	}

	/// <summary>The opening orders for a new release: every house gets the same share of what it asked for.</summary>
	internal void ShipHouseLaunch(RecordRuntimeData record, AILabel label) {
		string id = record.baseRecord.recordId;
		var orders = record.regionalData.Values.Where(d => d != null && d.unitsInStores > 0 && HouseDrawsOnStock(label, d.regionId, id))
			.OrderBy(d => d.regionId, StringComparer.Ordinal).ToList();
		if (orders.Count == 0) return;
		long total = orders.Sum(d => (long)d.unitsInStores);
		int pool = HouseDrawFor(id).Left;
		foreach (var data in orders) {
			int wanted = data.unitsInStores;
			int share = total <= pool ? wanted : (int)(wanted * (long)pool / total);
			data.unitsInStores = ShipToHouse(id, share);
			houseDraws[id].Short += wanted - share;
		}
		ReportHouseDraws();
	}

	/// <summary>Boxes just came in: a house that took the line and never got its first copies gets them now.</summary>
	private void FillHouseOpenings(string recordId) {
		houseDraws.Remove(recordId);   // new stock, so a new week's half
		RecordRuntimeData record = FindReleasedRecord(recordId);
		if (record == null || Label == null) return;
		foreach (var data in record.regionalData.Values.Where(d => d != null && d.unitsInStores <= 0 && d.unitsSoldTotal <= 0 &&
				HouseDrawsOnStock(Label, d.regionId, recordId)).OrderBy(d => d.regionId, StringComparer.Ordinal))
			data.unitsInStores += ShipToHouse(recordId, ChartSimulator.CalculateInitialRegionalStock(Label, data.regionId, 1f,
				record.perceivedQualityMultiplier > 0f ? record.perceivedQualityMultiplier : 1f, recordId));
		ReportHouseDraws();
	}

	/// <summary>One line a title for what the houses took, and what they asked for that the office couldn't send.</summary>
	internal void ReportHouseDraws() {
		foreach (var (recordId, draw) in houseDraws.OrderBy(p => p.Key, StringComparer.Ordinal)) {
			if (draw.Shipped == 0 && draw.Short == 0) continue;
			string title = TitleForRecord(recordId);
			int left = StockFor(recordId)?.Remaining ?? 0;
			string sent = draw.Shipped > 0
				? $"{draw.Shipped:N0} {(draw.Shipped == 1 ? "copy" : "copies")} of \"{title}\" went out to your wholesale houses."
				: $"Your wholesale houses are asking for \"{title}\" and the office had none to send.";
			string shortfall = draw.Short <= 0 ? "" : left > 0 ? " They'd have taken more." : " There are none left in the office. Order another pressing.";
			Note(sent + shortfall);
			draw.Shipped = draw.Short = 0;
		}
	}

	// ---- the one-stops -------------------------------------------------------------------------------------

	private const int OneStopTrialQty = 25;
	private const float OneStopWeeklySellThrough = 0.25f;   // of what the warehouse still holds
	private const float OneStopNoticeBuzz = 0.15f;

	/// <summary>Copies of this title a one-stop would buy today: what its accounts could use, less what it still has.</summary>
	internal int OneStopWants(PlayerStop stop, string recordId) {
		RecordRuntimeData rec = FindReleasedRecord(recordId);
		if (stop?.Kind != StopKind.OneStop || rec?.baseRecord == null) return 0;
		// A carton they rang up for is a carton they'll take.
		int ordered = inboundCalls.Where(c => c.StopId == stop.StopId && c.RecordId == recordId).Select(c => c.RequestedQty).DefaultIfEmpty(0).Max();
		if (oneStopCartonSales.Any(s => s.StopId == stop.StopId && s.RecordId == recordId && s.Returned > 0)) return ordered;
		float buzz = RegionalBuzz(rec, stop.CityId), appeal = TrunkAppeal(rec, stop.CityId, 0f);
		if (appeal < EarFloorAppeal && buzz < OneStopNoticeBuzz) return ordered;
		float ear = Mathf.Clamp((appeal - EarFloorAppeal) / (EarCeilingAppeal - EarFloorAppeal), 0f, 1f);
		float useful = OneStopTrialQty + ear * (100f + 400f * buzz);
		int room = Mathf.FloorToInt((useful - OneStopHolds(stop, recordId)) / OneStopTrialQty + .001f) * OneStopTrialQty;
		return Math.Max(ordered, Math.Max(0, room));
	}

	private static float OneStopHolds(PlayerStop stop, string recordId) {
		if (!stop.TableCrowds.TryGetValue(recordId, out TableCrowd held)) return 0f;
		float weeks = Math.Max(0, DaysBetween(held.LastSale, TimeManager.Instance?.CurrentDate ?? GameDate.StartDate)) / 7f;
		return held.Bought * Mathf.Pow(1f - OneStopWeeklySellThrough, weeks);
	}

	/// <summary>Copies into the warehouse, or back out of it on a return. Kept in the stop's saved per-title count.</summary>
	private static void NoteOneStopStock(PlayerStop stop, string recordId, int copies) {
		if (stop == null) return;
		stop.TableCrowds[recordId] = new TableCrowd { Bought = Mathf.Max(0f, OneStopHolds(stop, recordId) + copies),
			LastSale = TimeManager.Instance?.CurrentDate ?? GameDate.StartDate };
	}

	// ---- markets the record never reached ------------------------------------------------------------------

	/// <summary>Copies sold in a market before what happens there says anything about it.</summary>
	internal const int RegionalProofCopies = 25;

	private static string RegionalSaleKey(string recordId, string regionId) => recordId + "|" + regionId;

	private void NoteRegionalSale(string recordId, string regionId, int units) {
		if (units <= 0) return;
		string key = RegionalSaleKey(recordId, regionId);
		ConvictionMarket.RegionalSales[key] = ConvictionMarket.RegionalSales.GetValueOrDefault(key) + units;
	}

	/// <summary>False when a player's record has never been on sale in a market to speak of: heard on the air there, perhaps, but not bought.</summary>
	internal bool HasSoldInRegion(RecordRuntimeData record, string regionId) {
		string id = record?.baseRecord?.recordId;
		if (id == null) return false;
		if (record.regionalData.TryGetValue(regionId, out var data) && data != null && (data.unitsSoldTotal > 0 || data.unitsInStores > 0)) return true;
		if (ConvictionMarket.RegionalSales.GetValueOrDefault(RegionalSaleKey(id, regionId)) >= RegionalProofCopies) return true;
		// A save from before the count was kept: what has gone off the shelves still standing there.
		return stops != null && stops.Values.Where(s => s.OnHand.ContainsKey(id) && DistanceModel.GetCityById(s.CityId)?.parentRegionId == regionId)
			.Sum(s => Math.Max(0, s.OnHand[id].Placed - s.OnHand[id].Remaining)) >= RegionalProofCopies;
	}

	// ---- the release date and the boxes --------------------------------------------------------------------

	/// <summary>True when a dated single can't go out this morning because no copy of it has ever been delivered.</summary>
	private bool HeldForCopies(PlannedRelease release, GameDate date) {
		string id = release.Master?.Record?.recordId;
		if (id == null || StockFor(id)?.TotalPressed > 0) return false;
		string title = release.Master.SongTitle;
		if (PressingOrderFor(id) == null) {
			release.Dated = false;
			Note($"\"{title}\" was due out today and there isn't a copy of it. It's off the calendar until you have it pressed.");
		} else if (release.Date.CompareTo(date) == 0)
			Note($"\"{title}\" was due out today. The boxes haven't come, so it goes out the day they do.");
		return true;
	}

	/// <summary>The plant has given a later day: a release dated ahead of it moves to the day after the boxes come.</summary>
	private void MoveReleaseBehindRun(PressOrder order) {
		if (StockFor(order.RecordId)?.TotalPressed > 0) return;   // a repress: there are copies already
		PlannedRelease waiting = planned.FirstOrDefault(p => p.Dated && p.Master?.Record?.recordId == order.RecordId);
		if (waiting == null || waiting.Date.CompareTo(order.Arrives) >= 0) return;
		waiting.Date = order.Arrives.AddDays(1);
		Note($"\"{waiting.Master.SongTitle}\" can't go out before the boxes come. The release moves to {waiting.Date.ToHeadlineString()}.");
	}

	internal void SlipRunForChecks(PressOrder order, int days) => SlipRun(order, days, told: true);
}
