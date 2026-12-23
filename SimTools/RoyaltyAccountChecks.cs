using System;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Godot;

/// <summary>
/// Legal slice 0 (LegalDepartmentDesign.md §9, gaps 1 and 2): an act leaves, and the old label's records still pay the old
/// rate against the old balance, while the new label's contract is left alone.
///   --path . SimTools/RoyaltyAccountChecks.tscn -- --seed=1001 --enable-genre-market-v2 --enable-artist-population-lifecycle
/// Prints ROYALTY_ACCOUNT_CHECKS_PASS / _FAIL.
/// </summary>
public partial class RoyaltyAccountChecks : Node {
	private int checks;
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }

	public override void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			var desk = PlayerDesk.Instance; var clock = TimeManager.Instance;
			Check(desk.FoundLabel("Account Checks", "detroit", out string message), message);
			desk.DismissLienMorning();
			bool Near(float a, float b) => Math.Abs(a - b) < .01f;
			int year = clock.CurrentDate.year;
			string ours = desk.Label.labelId;
			var act = ArtistManager.Instance.GetAllArtists().First(a => a.isActive && string.IsNullOrEmpty(a.labelId));
			ContractTermSheet Paper(AILabel label, float advance, float rate) {
				var s = label.GenerateTermSheet(act, year);
				return new(advance, rate, 2, 6, s.LabelOwnsPublishing, s.ArtistCreativeControl, s.NegotiationDifficulty, s.Manager, s.ManagerName, s.DemandSummary);
			}
			void Sign(AILabel label, float advance, float rate) {
				label.SignArtist(act, year, Paper(label, advance, rate));
				ArtistManager.Instance.SignArtist(act, label.labelId, year);
			}
			void Leave(AILabel label) => ArtistManager.Instance.DropArtist(act, year, label, ArtistDropReason.ContractExpired);
			Record Side(string id) => new() { recordId = id, title = id, artistId = act.artistId, artistName = act.stageName,
				format = ReleaseFormat.Single, primaryGenre = act.primaryGenre, hookStrength = .5f, productionQuality = .5f };

			Sign(desk.Label, 40f, .05f);
			Check(CompetitorManager.Instance.ReleasePlayerRecord(desk.Label, act, Side("chk_old"), 0f, 0f, clock.CurrentDate) && act.contractReleases == 1,
				"a release counts toward the contract it was made under");
			var runtime = desk.ReleasedRecords.Single(r => r.baseRecord.recordId == "chk_old");
			var shop = desk.StopsInCity("detroit").First(s => s.Kind == PlayerDesk.StopKind.Shop);
			var sell = typeof(PlayerDesk).GetMethod("BookSale", BindingFlags.Instance | BindingFlags.NonPublic);
			void Sell(int units) => sell.Invoke(desk, new object[] { runtime, units, shop, true, 1f, null });
			float per = PlayerDesk.RoyaltyPerUnit(act, ours);
			float OwedToAct() => desk.Catalog.Owed.Where(o => o.ArtistId == act.artistId).Sum(o => o.Amount);
			Sell(100);
			Check(Near(act.unrecoupedAdvance, 40f - 100 * per), "sales earn the advance back");

			var rival = ChartManager.Instance.GetAllLabels().First(l => !l.isPlayerOwned && l.IsActive);
			Leave(desk.Label);
			Check(Near(RoyaltyAccounts.Unrecouped(act, ours), 40f - 100 * per), "a free agent's old account is still open");
			Sign(rival, 2000f, .03f);
			Check(Near(act.unrecoupedAdvance, 2000f) && Near(act.royaltyRate, .03f) && Near(RoyaltyAccounts.Unrecouped(act, ours), 40f - 100 * per) &&
				Near(PlayerDesk.RoyaltyPerUnit(act, ours), per), "signed elsewhere: their paper is the new label's, and your account keeps your rate and balance");
			float owed = OwedToAct();
			Sell(1000);
			Check(Near(act.unrecoupedAdvance, 2000f), "your sales don't touch the new label's advance");
			Check(RoyaltyAccounts.Unrecouped(act, ours) == 0f && Near(OwedToAct() - owed, 1100 * per - 40f), $"the act is owed what is left at your rate: ${OwedToAct() - owed:F2}");

			act.contractReleases = 0;
			Check(CompetitorManager.Instance.ReleasePlayerRecord(desk.Label, act, Side("chk_vault"), 0f, 0f, clock.CurrentDate) && act.contractReleases == 0,
				"a tape of yours issued after they left does not work off the new label's contract");

			var restored = JsonSerializer.Deserialize<SimulatedArtist>(JsonSerializer.Serialize(act, SaveGameService.TestJsonOptions), SaveGameService.TestJsonOptions);
			Check(restored.royaltyAccountLabelId == rival.labelId && restored.formerRoyaltyAccounts[ours].Rate == .05f, "the old account is in the save");

			RoyaltyAccounts.Adjust(act, ours, 75f);
			Leave(rival);
			Sign(desk.Label, 100f, .04f);
			Check(Near(act.unrecoupedAdvance, 175f) && Near(RoyaltyAccounts.Unrecouped(act, rival.labelId), 2000f), "back with you, what they still owed is still owed");

			var other = ChartManager.Instance.GetAllLabels().Where(l => !l.isPlayerOwned && l.IsActive).Skip(1).First();
			var third = ChartManager.Instance.GetAllLabels().Where(l => !l.isPlayerOwned && l.IsActive).Skip(2).First();
			act = ArtistManager.Instance.GetAllArtists().First(a => a.isActive && string.IsNullOrEmpty(a.labelId));
			Sign(other, 900f, .04f); Leave(other); Sign(third, 1500f, .06f);
			Check(act.formerRoyaltyAccounts == null && Near(RoyaltyAccounts.Unrecouped(act, other.labelId), 1500f), "between two other labels nothing changes while the switch is off");
			RoyaltyAccounts.SetForChecks(true);
			Leave(third); Sign(other, 100f, .05f);
			Check(Near(RoyaltyAccounts.Unrecouped(act, third.labelId), 1500f) && Near(RoyaltyAccounts.Rate(act, third.labelId), .06f), "and with it on they keep separate accounts too");
			RoyaltyAccounts.SetForChecks(false);

			GD.Print($"ROYALTY_ACCOUNT_CHECKS_PASS ({checks})");
			GetTree().Quit(0);
		} catch (Exception e) {
			GD.PrintErr("ROYALTY_ACCOUNT_CHECKS_FAIL: " + e);
			GetTree().Quit(1);
		}
	}
}
