using System;
using System.Linq;
using Godot;

/// <summary>
/// SimTools/TownHitsDesign.md phase 4: a small label with a single in its home town's Top 20 may take its line to a house
/// in one neighbouring market. The house's ordinary capacity and terms apply, and the line is an ordinary one (the label's,
/// as every wholesale line is). One keyed roll per record at the usual monthly chance, so no draw is taken from the stream.
/// --town-rivals: on in the default profile (control: --no-town-rivals).
/// </summary>
public partial class CompetitorManager {
	private void PlaceTownHitLines() {
		if (!TownSales.RivalsRead) return;
		int week = ChartManager.Instance?.GetCurrentChartWeek() ?? 0;
		foreach (string recordId in TownSales.HomeTop20Records().ToList()) {
			Record record = ChartManager.Instance?.GetRecordRuntimeData(recordId)?.baseRecord;
			if (record == null || record.isPlayerOwned) continue;
			AILabel label = GetLabel(record.labelId);
			if (label?.tier is not (LabelTier.Small or LabelTier.Boutique) || !CanPursueIndependentDistribution(label)) continue;
			if (GetDeterministicIndependentDistributionRoll(label.labelId, "town" + recordId, 0) >= independentDistributionMonthlyChance) continue;
			string home = CityReach.HomeCityId(label, ArtistManager.Instance?.GetArtist(record.artistId));
			var neighbours = DistanceModel.GetAdjacentRegions(DistanceModel.GetCityById(home)?.parentRegionId)
				.Where(r => GetIndependentDistributorsInRegion(r).Count() > 0).OrderBy(r => r, StringComparer.Ordinal).ToList();
			if (neighbours.Count == 0) continue;
			string target = neighbours[Mathf.Clamp((int)(GetDeterministicIndependentDistributionRoll(label.labelId, "townpick" + recordId, 0)
				* neighbours.Count), 0, neighbours.Count - 1)];
			if (!CanPlaceLineIn(label, target)) continue;
			IndependentDistributor house = SelectIndependentHouse(label, target, week);
			if (house == null || !house.AddClient(label.labelId)) continue;
			RecordIndependentLine(label, house, target, false, week);
			GD.Print($"TOWN_RIVAL_LINE week={week} record={recordId} label={label.labelId} region={target}");
		}
	}
}
