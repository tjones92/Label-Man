using System;
using System.Linq;
using Godot;

/// <summary>
/// --fame-monotonicity-probe: observe only. Whenever a single's broad response (strangers + knows-only heads) is read
/// with any knows-only heads, it is recomputed two ways and compared with the actual:
///   A  the knows-only heads answer as strangers (same familiarity shift): does the knows rung respond below a stranger?
///   B  no fame at all: no knows-only heads and recognition 0 (no stranger shift either).
/// Knowing an act's name should never lower demand, so any count of "actual below counterfactual" is a defect.
/// Recomputing draws no RNG and writes nothing to the record.
/// </summary>
internal static class FameMonotonicityProbe {
	internal const string Switch = "--fame-monotonicity-probe";
	internal static bool Enabled { get; private set; }
	private static long reads, belowA, belowB;
	private static double sumLogA, sumLogB, worstA = 1, worstB = 1;
	private static string worstAAt = "", worstBAt = "";

	internal static void Configure(string[] args) {
		Enabled = args.Contains(Switch);
		reads = belowA = belowB = 0; sumLogA = sumLogB = 0; worstA = worstB = 1; worstAAt = worstBAt = "";
	}

	internal static void Observe(RecordRuntimeData record, string regionId, AILabel label, double continuity, FanReleaseRegion cohort,
		double broadShare, double knowsShare, float actualBroad, double familiarity, double slope, double halfSaturation) {
		if (!(actualBroad > 0f) || broadShare <= 0) return;
		var a = SingleCommercialFit.AudienceResponse(record, regionId, label, continuity, cohort.fanTaste, false, false, false,
			cohort.knowsShare, familiarity, slope, halfSaturation, cohort.nameFloor, cohort.cellCurrency);
		var b = SingleCommercialFit.AudienceResponse(record, regionId, label, continuity, cohort.fanTaste, false, false, false,
			0, familiarity, slope, halfSaturation, 0, 0);
		double cfA = broadShare * a.Stranger, cfB = broadShare * b.Stranger;
		reads++;
		Note(actualBroad / cfA, ref belowA, ref sumLogA, ref worstA, ref worstAAt, record, regionId, knowsShare);
		Note(actualBroad / cfB, ref belowB, ref sumLogB, ref worstB, ref worstBAt, record, regionId, knowsShare);
	}

	private static void Note(double ratio, ref long below, ref double sumLog, ref double worst, ref string at,
		RecordRuntimeData record, string regionId, double knowsShare) {
		if (!double.IsFinite(ratio) || ratio <= 0) return;
		sumLog += Math.Log(ratio);
		if (ratio < 1 - 1e-5) below++;
		if (ratio < worst) {
			worst = ratio;
			at = FormattableString.Invariant($"{record.baseRecord.recordId}@{regionId}/wk{record.weeksSinceRelease}/knows{knowsShare:0.###}");
		}
	}

	internal static void Report() {
		if (!Enabled) return;
		GD.Print(FormattableString.Invariant(
			$"FAME_MONOTONICITY reads={reads} belowKnowsAsStrangers={belowA} belowNoFame={belowB} meanRatioA={(reads > 0 ? Math.Exp(sumLogA / reads) : 1):0.####} meanRatioB={(reads > 0 ? Math.Exp(sumLogB / reads) : 1):0.####} worstA={worstA:0.####} ({worstAAt}) worstB={worstB:0.####} ({worstBAt})"));
	}
}
