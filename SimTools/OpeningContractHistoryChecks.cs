using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>
/// --opening-contract-history: the spread of opening deals, that it agrees with each act's career, and that the switch off
/// leaves the opening world as it was. Run with the switch off; the checks turn it on for the loaded world.
///   --path . SimTools/OpeningContractHistoryChecks.tscn -- --seed=1001 --default-simulation-profile --enable-genre-market-v2 --enable-artist-population-lifecycle --no-opening-contract-history
/// </summary>
public partial class OpeningContractHistoryChecks : Node {
	private int checks;
	private void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException(why); checks++; GD.Print("ok: " + why); }

	private static string State(SimulatedArtist a) => string.Join(",", a.careerState, a.contractCompletedChartRuns, a.contractConsecutiveFlops,
		a.contractChartedRecords, a.contractReleases, a.consecutiveFlops, a.lastRunPeak, a.charted, a.totalReleases, a.weeksSinceLastRelease);

	public override void _Ready() {
		try {
			PlayerDesk.AutosaveOffForChecks = true;
			var labels = ChartManager.Instance.GetAllLabels();
			var acts = labels.Where(l => !l.isPlayerOwned).SelectMany(l => l.roster).ToList();
			var before = acts.ToDictionary(a => a, State);
			var eligible = acts.Where(OpeningContractHistory.Eligible).ToList();
			var others = acts.Except(eligible).ToList();
			GD.Print($"{acts.Count} acts on rival labels, {eligible.Count} on their first rung with no hit, {others.Count} others");
			Check(eligible.Count > 500, "the opening has many unproven acts to give a past");

			OpeningContractHistory.SetForChecks(false);
			OpeningContractHistory.Seed(labels, 1960);
			Check(acts.All(a => State(a) == before[a]), "switched off, no act changes");
			Check(eligible.All(a => a.contractCompletedChartRuns == 0 && a.contractConsecutiveFlops == 0 && a.contractReleases == 0),
				"and every unproven act opens with a clean deal");

			OpeningContractHistory.SetForChecks(true);
			var pending = eligible.ToDictionary(a => a, a => a.releaseHistory?.Count ?? 0);
			OpeningContractHistory.Seed(labels, 1960);
			Check(others.All(a => State(a) == before[a]), "stars, former stars, stamped careers and acts with hits are untouched");
			Check(eligible.All(a => a.careerState == CareerState.NewSigning && !a.ShouldDepartForCurrentContractPerformance()),
				"no act opens already at the drop bar");

			int[] flops = Enumerable.Range(0, 4).Select(n => eligible.Count(a => a.contractConsecutiveFlops == n)).ToArray();
			GD.Print($"flops in a row 0..3: {string.Join(" ", flops.Select(n => $"{n / (double)eligible.Count:P0}"))}; " +
				$"completed singles 0/1-3/4+: {eligible.Count(a => a.contractCompletedChartRuns == 0)}/" +
				$"{eligible.Count(a => a.contractCompletedChartRuns is > 0 and < 4)}/{eligible.Count(a => a.contractCompletedChartRuns >= 4)}");
			Check(flops.Sum() == eligible.Count, "nobody is more than three flops deep");
			Check(flops[0] + flops[1] + flops[2] > eligible.Count * .75f, "most acts have none, one or two");
			Check(flops[3] > eligible.Count * .03f && flops[3] < eligible.Count * .2f, "a few are one miss from the bar");
			Check(eligible.Count(a => a.contractCompletedChartRuns == 0) > eligible.Count * .03f &&
				eligible.Count(a => a.contractCompletedChartRuns >= 4) > eligible.Count * .1f, "some deals are new and some are old");

			Check(eligible.All(a => a.contractConsecutiveFlops <= a.contractCompletedChartRuns &&
				a.contractChartedRecords <= a.contractCompletedChartRuns && a.contractReleases <= a.totalReleases &&
				a.contractCompletedChartRuns <= a.totalReleases && (a.contractChartedRecords > 0 || a.contractConsecutiveFlops == a.contractCompletedChartRuns)),
				"runs, flops, chart entries and releases agree");
			Check(eligible.All(a => a.top40Hits == 0 && a.lastRunPeak is 0 or > 40), "no invented hit");
			var deals = eligible.ToDictionary(a => a, a => OpeningContractHistory.Draw(a.artistId, a.signedYear, a.contractLength, 1960, a.CalculateBaseQuality(), pending[a]));
			Check(eligible.All(a => deals[a].CompletedRuns == a.contractCompletedChartRuns && deals[a].ContractFlops == a.contractConsecutiveFlops),
				"the same act gives the same answer twice");
			Check(eligible.All(a => deals[a].Singles == 0 || pending[a] > 0 || a.weeksSinceLastRelease < deals[a].ElapsedWeeks),
				"no last single is older than the deal");
			Check(eligible.All(a => deals[a].Singles - pending[a] <= 1 + deals[a].ElapsedWeeks / OpeningContractHistory.GapMin),
				"no act has more singles than its time on the deal allows");

			GD.Print($"OpeningContractHistoryChecks: {checks} checks passed");
			GetTree().Quit(0);
		} catch (Exception e) { GD.PrintErr(e.ToString()); GetTree().Quit(1); }
	}
}
