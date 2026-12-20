using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

// Replay probe (GenreRollAndFameHandoff.md, phase F0). Prices what each of an act's fame inputs is worth to its next
// records by running the same world with one input removed from one act at one week. Runs on one seed are identical up
// to that week, so every arm shares the masters, keyed draws, labels and competing slate until the first decision the
// removed input changes. (The game profile cannot be saved and resumed today: local consumption, record clubs and the
// local retail list refuse it, so each arm runs from 1960.)
//
//   --replay-act=<artistId>       the act to change; prints its fame inputs at the replay week (alone: the control)
//   --replay-week=N               the audit week whose start the change lands on (before that week is simulated)
//   --replay-strip=fans,followers,recognition,hitdates   what to remove
//
//   fans         ArtistFanbase heads, cells and claims (returning buyers)
//   followers    media following heads (young and adult); regard is kept, it is a quality read
//   recognition  the act's publicRecognition and culturalStanding (members' own fame is kept)
//   hitdates     the in-run Top 40 / Top 10 clocks: cadence and cooling unset (an opening career reseeds them from its
//                pre-1960 history, as at the run start), hype "never hit"
//
//   --replay-plan=PATH            instead of one act: a CSV of week,artistId (SimTools/replay_plan.py writes it from a
//                                 control run). Each act is stripped at the start of its week, so a whole launch cohort
//                                 is priced in one arm. Records are paired with the control by id, title, act and
//                                 quality (same master, same keyed draw): SimTools/replay_cohort.py.
//
// The control is the same run with --replay-act and --replay-week and no strip; it must match the plain run byte for
// byte. Compare single-act arms with SimTools/replay_compare.py.
public partial class ChartAuditRunner {
	private static readonly string[] ReplayInputs = { "fans", "followers", "recognition", "hitdates" };
	private int replayWeek = -1;
	private string replayActId;
	private readonly SortedSet<string> replayStrip = new(StringComparer.Ordinal);
	private readonly SortedDictionary<int, List<string>> replayPlan = new();

	private void ParseReplayArguments() {
		string plan = null;
		foreach (string argument in OS.GetCmdlineUserArgs()) {
			if (argument.StartsWith("--replay-week=", StringComparison.Ordinal))
				replayWeek = int.Parse(argument["--replay-week=".Length..], System.Globalization.CultureInfo.InvariantCulture);
			else if (argument.StartsWith("--replay-act=", StringComparison.Ordinal)) replayActId = argument["--replay-act=".Length..];
			else if (argument.StartsWith("--replay-plan=", StringComparison.Ordinal)) plan = argument["--replay-plan=".Length..];
			else if (argument.StartsWith("--replay-strip=", StringComparison.Ordinal))
				foreach (string input in argument["--replay-strip=".Length..].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) {
					if (!ReplayInputs.Contains(input)) throw new ArgumentException($"--replay-strip: unknown input '{input}' (use {string.Join(",", ReplayInputs)}).");
					replayStrip.Add(input);
				}
		}
		if ((replayActId != null) != (replayWeek > 0)) throw new ArgumentException("--replay-act and --replay-week go together.");
		if (plan != null && replayActId != null) throw new ArgumentException("--replay-plan replaces --replay-act and --replay-week.");
		if (replayStrip.Count > 0 && replayActId == null && plan == null) throw new ArgumentException("--replay-strip needs --replay-act and --replay-week, or --replay-plan.");
		if (replayActId != null) replayPlan[replayWeek] = new List<string> { replayActId };
		if (plan != null) {
			foreach (string line in System.IO.File.ReadLines(plan).Skip(1)) {
				if (string.IsNullOrWhiteSpace(line)) continue;
				string[] f = line.Split(',');
				int week = int.Parse(f[0], System.Globalization.CultureInfo.InvariantCulture);
				if (!replayPlan.TryGetValue(week, out var acts)) replayPlan[week] = acts = new List<string>();
				acts.Add(f[1].Trim().Trim('"'));
			}
			GD.Print($"REPLAY_PLAN path={plan} acts={replayPlan.Values.Sum(v => v.Count)} weeks={replayPlan.Count} strip={(replayStrip.Count == 0 ? "none" : string.Join(",", replayStrip))}");
		}
	}

	/// <summary>Week top: the acts planned for this week print their fame inputs and lose the chosen ones. Draws no RNG.</summary>
	private void MaybeApplyReplay(int auditWeek) {
		if (!replayPlan.TryGetValue(auditWeek, out var acts)) return;
		foreach (string id in acts) {
			SimulatedArtist a = ArtistManager.Instance?.GetArtist(id);
			if (a == null) {
				if (replayActId != null) throw new ArgumentException($"--replay-act: no artist '{id}' at week {auditWeek}.");
				GD.Print($"REPLAY_ACT_MISSING week={auditWeek} id={id}");
				continue;
			}
			StripReplayInputs(a, auditWeek);
		}
	}

	private void StripReplayInputs(SimulatedArtist a, int auditWeek) {
		var fs = MediaAtmosphereService.FollowingFor(a.artistId);
		double fans = a.fanbase?.regions.Values.Sum(r => r.Values.Sum()) ?? 0;
		double followers = fs?.Regions.Values.Sum(r => r.Young.Values.Sum() + r.Adult) ?? 0;
		string strip = replayStrip.Count == 0 ? "none" : string.Join(",", replayStrip);
		GD.Print(FormattableString.Invariant(
			$"REPLAY_ACT week={auditWeek} id={a.artistId} name={a.stageName} fans={fans:0} followers={followers:0} recognition={a.publicRecognition:0.000} standing={a.culturalStanding:0.000} cadenceTop40={a.hitCadenceLastTop40Week} hypeTop40={a.hypeLastTop40Week} hypeTop10={a.hypeLastTop10Week} coolingTop40={a.seniorCoolingLastTop40Week} strip={strip}"));
		if (replayStrip.Contains("fans") && a.fanbase != null) {
			foreach (var region in a.fanbase.regions.Values) foreach (string seg in region.Keys.ToList()) region[seg] = 0;
			foreach (var region in a.fanbase.cells.Values) foreach (var cell in region.Values) Array.Clear(cell);
			a.fanbase.claims = null;
		}
		if (replayStrip.Contains("followers") && fs != null)
			foreach (FollowingRegion region in fs.Regions.Values) {
				foreach (int cohort in region.Young.Keys.ToList()) region.Young[cohort] = 0;
				region.Adult = 0;
			}
		if (replayStrip.Contains("recognition")) { a.publicRecognition = 0; a.culturalStanding = 0; }
		if (replayStrip.Contains("hitdates")) {
			a.hitCadenceLastTop40Week = HitActCadence.Unset;
			a.seniorCoolingLastTop40Week = SeniorCooling.Unset;
			a.hypeLastTop40Week = a.hypeLastTop10Week = HitActHype.NeverHit;
		}
	}
}
