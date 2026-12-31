using System;
using System.Linq;
using Godot;

/// <summary>--player-fanbase: a player single sold from the trunk earns returning buyers, the next release finds them,
/// and they shop at stocked counters. Run with the game profile:
/// godot --headless --path . res://SimTools/PlayerFanbaseChecks.tscn -- --default-simulation-profile</summary>
public partial class PlayerFanbaseChecks : LegalCheckBase {
	protected override string Tag => "PLAYER_FANBASE";

	protected override void Run() {
		Check(ArtistFanbase.PlayerActs, "the game profile has --player-fanbase on");
		var act = Sign(0, a => a.fanbase == null && a.publicHistory?.Any(e => e.year < 1960) != true);
		string region = DistanceModel.GetCityById(City).parentRegionId;
		Morning();
		Single(act, "fan_one", "First Side");
		Stock("fan_one");
		Check(act.fanbase == null || ArtistFanbase.Heads(act.fanbase) == 0, "a new act has no returning buyers");
		Until(() => ArtistFanbase.Heads(act.fanbase) > 0, 45, "trunk sales earn a fanbase");
		double heads = ArtistFanbase.Heads(act.fanbase);
		Check(act.fanbase.regions.ContainsKey(region), $"{heads:F1} returning buyers, in the region the trunk was worked");
		Check(Rec("fan_one").totalUnitsSold > heads, $"fewer fans than copies sold ({Rec("fan_one").totalUnitsSold})");

		Days(14);
		heads = ArtistFanbase.Heads(act.fanbase);
		Morning();
		Single(act, "fan_two", "Second Side");
		var audience = Rec("fan_two").fanAudience;
		Check(audience?.soundContinuity > 0 && audience.regions.TryGetValue(region, out var found) && found.initial.Values.Sum() > 0,
			"the next release launches to the act's returning buyers");
		var cohort = audience.regions[region];
		// --player-act-recognition gives a player record the knows and likes rungs a rival's has; off, only its fans.
		Check((cohort.likeHeads != null) == FanAttachment.PlayerActs, $"a player record has the knows and likes rungs only with recognition on ({FanAttachment.PlayerActs})");

		var market = ChartManager.Instance.GetAllRegions().First(r => r.regionId == region);
		double weekly = ArtistFanbase.TrunkWeeklyIntent(Rec("fan_two"), cohort, market.GetRecordBuyingPopulation(), 1);
		Check(weekly > 0 && weekly < cohort.initial.Values.Sum(), $"they want {weekly:F1} copies in week one, fewer than there are fans");
		var own = new RecordRuntimeData(Rec("fan_two").baseRecord) { fanAudience = audience };
		cohort.fanRaw = 30; cohort.priorityRaw = 10;
		Check(ArtistFanbase.FollowerIntentBeyondFans(own, region, 100f) == 60f && ArtistFanbase.FollowerIntentBeyondFans(own, region, 25f) == 0f,
			"followers add only what exceeds fan demand");

		Stock("fan_two");
		double bought = 0;
		Until(() => (bought = cohort.purchased.Values.Sum()) > 0, 14, "fans buy the new side at the counter");
		Check(bought <= cohort.initial.Values.Sum(), $"{bought:F2} fan copies taken from the cohort");
		Until(() => act.fanbase.returningPurchasesThisWeek > 0, 21, "the weekly settlement counts them as returning buyers");

		ArtistFanbase.SetForChecks(true, ArtistFanbase.TrialRate, playerActs: false);
		heads = ArtistFanbase.Heads(act.fanbase);
		Morning();
		Single(act, "fan_three", "Third Side");
		Check(Rec("fan_three").fanAudience == null, "switch off: a player release gets no fan cohort");
		Stock("fan_three");
		Days(14);
		Check(ArtistFanbase.Heads(act.fanbase) == heads, "switch off: the player's fanbase neither grows nor decays");
	}

	private void Single(SimulatedArtist act, string id, string title) =>
		Release(act, id, title, shape: r => { r.hookStrength = .9f; r.productionQuality = .9f; });

	private void Stock(string id) {
		desk.DebugSetPressStock(id, 3000, 10, 3010, 0f);
		foreach (var shop in desk.StopsInCity(City).Where(s => s.Kind == PlayerDesk.StopKind.Shop))
			desk.StageFieldStockForChecks(id, shop, 150);
	}
}
