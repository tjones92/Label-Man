using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Godot;

/// <summary>The follower buying switches (FollowerBuyingNotes.md): who asks for an LP, how long they wait, and a player
/// single's casual followers. Run with the game profile:
/// godot --headless --path . res://SimTools/FollowerPatienceChecks.tscn -- --default-simulation-profile</summary>
public partial class FollowerPatienceChecks : LegalCheckBase {
	protected override string Tag => "FOLLOWER_PATIENCE";

	protected override void Run() {
		Check(FollowerPatience.Split && FollowerPatience.Wait && FollowerPatience.PlayerSingles == !OS.GetCmdlineUserArgs().Contains("--no-player-single-follower-wait"),
			"the game profile has both LP switches and the player-single one on");
		Arithmetic();
		var act = Sign(0, a => a.fanbase == null);
		string region = DistanceModel.GetCityById(City).parentRegionId;
		int year = clock.CurrentDate.year;
		act.fanbase = new ArtistFanbaseData { regions = new() { [region] = new() { ["Youth"] = 3_000, ["AdultMOR"] = 1_000 } } };
		var (youngFans, adultFans) = ArtistFanbase.HeadsByAge(act.fanbase, region, year);
		Check(Math.Abs(youngFans + adultFans - 4_000f) < 1f && youngFans > 2_000f && adultFans > 800f,
			$"4,000 returning buyers split by age: {youngFans:F0} young, {adultFans:F0} adult");
		var following = new MediaFollowingState { ArtistId = act.artistId };
		following.Regions[region] = new FollowingRegion { Young = new() { [year] = 10_000f }, Adult = 5_000f };
		Books(act, region, year, following, youngFans, adultFans);
		FollowerPatience.SetForChecks();
	}

	private void Arithmetic() {
		FollowerPatience.SetForChecks();
		Check(FollowerPatience.AlbumIntent(1_000f, 1_000f, 500f, 350f) == (120f, 300f), "split off: 0.12 of the young and 0.30 of the adults, fans or not");
		FollowerPatience.SetForChecks(split: true);
		var none = FollowerPatience.AlbumIntent(1_000f, 1_000f, 0f, 0f);
		var usual = FollowerPatience.AlbumIntent(1_000f, 1_000f, 500f, 350f);
		var all = FollowerPatience.AlbumIntent(1_000f, 1_000f, 5_000f, 5_000f);
		Check(Near(none.Young, 30f) && Near(none.Adult, 190f), "a following that never bought: 3 teenagers in 100 ask for the LP");
		Check(Near(all.Young, 200f) && Near(all.Adult, 470f), "earned buyers ask most, and never outnumber the following");
		Check(usual.Young is > 105f and < 125f && usual.Adult is > 285f and < 315f, $"a typical following asks for about what it did ({usual.Young:F0} / {usual.Adult:F0})");

		Check(Math.Abs(FollowerPatience.Bought(4, 4f, 52) - .5) < .01 && Math.Abs(FollowerPatience.Bought(7, 7f, 52) - .5) < .01,
			"half the adults have the LP by week 4, half the teenagers by week 7");
		Check(FollowerPatience.Bought(3, 7f, 52) < .3 && FollowerPatience.Bought(52, 7f, 52) == 1, "most teenagers are still waiting after week 3, and none after a year");
		FollowerLaunch Book(float all, float young, float loss = 0f) => new() { Intent = new() { ["x"] = all }, YoungIntent = new() { ["x"] = young },
			YoungHalf = 7f, AdultHalf = 4f, OpenWeeks = 52, Loss = loss };
		float Sum(FollowerLaunch b) => Enumerable.Range(0, 60).Sum(w => FollowerPatience.WeekIntent(b, "x", w));
		Check(Sum(Book(40f, 30f)) == 40f && Sum(Book(50_000f, 20_000f)) == 50_000f, "the whole order is bought, a 40-copy one included");
		var big = Book(50_000f, 20_000f);
		Check(FollowerPatience.WeekIntent(big, "x", 3) > .8f * FollowerPatience.WeekIntent(big, "x", 2) && FollowerPatience.WeekIntent(big, "x", 52) == 0f
			&& FollowerPatience.WeekIntent(big, "x", -1) == 0f, "week four sells most of what week three did");
		Check(FollowerPatience.WeekIntent(Book(50_000f, 20_000f, .2f), "x", 0) == FollowerPatience.WeekIntent(big, "x", 0)
			&& Sum(Book(50_000f, 20_000f, .2f)) < 50_000f, "a disappointing LP loses people still waiting, never week one");
		string error = null;
		try { FollowerPatience.Configure(new[] { FollowerPatience.WaitSwitch + "=4" }, true); } catch (ArgumentException e) { error = e.Message; }
		Check(error != null, "a wait with one of its two numbers missing is refused");
		error = null;
		try { FollowerPatience.Configure(new[] { FollowerPatience.SplitSwitch }, false); } catch (ArgumentException e) { error = e.Message; }
		Check(error != null, "the switches are refused without follower buying");
		FollowerPatience.Configure(new[] { FollowerPatience.WaitSwitch + "=5,9" }, true);
		Check(FollowerPatience.Wait && !FollowerPatience.Split && !FollowerPatience.PlayerSingles, "each switch works alone");
	}

	private void Books(SimulatedArtist act, string region, int year, MediaFollowingState following, float youngFans, float adultFans) {
		var opts = new JsonSerializerOptions { IncludeFields = true };
		Record Rec(ReleaseFormat format, bool player) => new() { recordId = "fp_" + format + player, artistId = act.artistId, format = format, isPlayerOwned = player };
		FollowerLaunch Open(Record r, out bool filled) {
			var b = new FollowerLaunch { RecordId = r.recordId, ArtistId = r.artistId, Format = r.format };
			filled = FollowerPatience.Fill(b, r, following, year);
			return b;
		}
		FollowerPatience.SetForChecks();
		string plain = JsonSerializer.Serialize(Open(Rec(ReleaseFormat.Album, false), out bool off), opts);
		Check(!off && !plain.Contains("YoungIntent") && !plain.Contains("OpenWeeks") && !plain.Contains("FansApart"), "off: the ordinary book, saved as before");

		FollowerPatience.SetForChecks(split: true, wait: true, playerSingles: true);
		var lp = Open(Rec(ReleaseFormat.Album, false), out bool on);
		var want = FollowerPatience.AlbumIntent(10_000f, 5_000f, youngFans, adultFans);
		Check(on && Near(lp.Intent[region], want.Young + want.Adult, .5f) && Near(lp.YoungIntent[region], want.Young, .5f) && lp.OpenWeeks == 52,
			$"an LP's book reads the act's earned buyers ({lp.Intent[region]:F0} copies)");
		Check(Open(Rec(ReleaseFormat.Album, true), out _).Intent[region] == lp.Intent[region], "the player's LP gets the same book as a rival's");
		Open(Rec(ReleaseFormat.Single, false), out bool rival);
		Check(!rival, "a rival's single is left alone");
		var single = Open(Rec(ReleaseFormat.Single, true), out bool mine);
		float casual = (10_000f - youngFans) * .35f + (5_000f - adultFans) * .10f;
		Check(mine && single.FansApart && Near(single.Intent[region], casual, .5f) && single.OpenWeeks == 26, $"a player single's book holds only its casual followers ({casual:F0} copies)");
		Check(FollowerPatience.WeekIntent(single, region, 3) > 0f && FollowerPatience.WeekIntent(single, region, 12) > 0f, "they are still buying after week three");
		var back = JsonSerializer.Deserialize<FollowerLaunch>(JsonSerializer.Serialize(single, opts), opts);
		Check(back.FansApart && back.OpenWeeks == 26 && Enumerable.Range(0, 26).All(w =>
			FollowerPatience.WeekIntent(back, region, w) == FollowerPatience.WeekIntent(single, region, w)), "a waiting book survives a save");
	}
}
