using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>--midtier-opening-realism-check: --workload-scaled-staffing, --defer-british-labels, --midtier-national-ar and --midtier-going-concern-cash change only what they name.</summary>
public static class MidTierOpeningRealismChecks {
	public static void Run() {
		int checks = 0;
		void Check(bool ok, string why) { if (!ok) throw new InvalidOperationException("MidTier opening realism: " + why); checks++; }
		bool staffingWas = WorkloadStaffing.Enabled, britishWas = BritishLabelDeferral.Enabled;
		bool nationalWas = MidTierNationalAr.Enabled, nationalRuntimeWas = MidTierNationalAr.Runtime, cashWas = MidTierGoingConcernCash.Enabled;
		float monthsWas = MidTierGoingConcernCash.Months;
		bool distressWas = MidTierDistressCuts.Enabled;
		string[] london = { "Parlophone", "Pye", "EMI", "Decca UK" };
		try {
			// Staffing: the MidTier tier term follows the roster; other tiers and full rosters are untouched.
			LabelCorporateModel.SetForChecks(true, staff: true, premises: true);
			AILabel Firm(LabelTier tier, int acts) => new() { labelId = $"realism-{tier}-{acts}", labelName = "Realism Check",
				tier = tier, homeCityId = "chicago", cashReserves = 50000f, releasesPerMonth = 2f,
				roster = Enumerable.Range(0, acts).Select(i => new SimulatedArtist { artistId = $"act-{i}" }).ToList(),
				company = new LabelCompanyState { ownership = tier == LabelTier.Major ? LabelOwnershipForm.PublicCorporation : LabelOwnershipForm.PrivateCorporation } };
			double Payroll(LabelTier tier, int acts, bool on) {
				WorkloadStaffing.SetEnabledForChecks(on);
				var firm = Firm(tier, acts);
				LabelCorporateModel.InitializeOpeningOrganization(firm);
				return firm.company.payrollQuote;
			}
			double thinOff = Payroll(LabelTier.MidTier, 8, false), thinOn = Payroll(LabelTier.MidTier, 8, true);
			Check(thinOn < thinOff * .8, $"an 8-act MidTier must pay materially less with the switch ({thinOn:F0} vs {thinOff:F0})");
			Check(Payroll(LabelTier.MidTier, 15, true) == Payroll(LabelTier.MidTier, 15, false), "a reference-size MidTier is unchanged");
			Check(Payroll(LabelTier.MidTier, 30, true) == Payroll(LabelTier.MidTier, 30, false), "the tier term is never raised");
			Check(Payroll(LabelTier.MidTier, 0, true) > 0 && Payroll(LabelTier.MidTier, 0, true) < Payroll(LabelTier.MidTier, 0, false),
				"an empty MidTier keeps a skeleton office");
			Check(Payroll(LabelTier.Major, 8, true) == Payroll(LabelTier.Major, 8, false), "Majors are untouched");
			Check(Payroll(LabelTier.Independent, 8, true) == Payroll(LabelTier.Independent, 8, false), "Independents are untouched");
			Check(Payroll(LabelTier.MidTier, 12, true) > Payroll(LabelTier.MidTier, 8, true), "payroll still rises with the roster");

			// Going-concern cash: a MidTier opens with at least three months of its own overhead; nothing else moves.
			float Opening(LabelTier tier, int acts, float cash, bool on, float months = MidTierGoingConcernCash.DefaultMonths) {
				MidTierGoingConcernCash.SetEnabledForChecks(on, months);
				var firm = Firm(tier, acts); firm.cashReserves = cash;
				LabelCorporateModel.InitializeOpeningOrganization(firm);
				MidTierGoingConcernCash.ApplyOpening(firm);
				return firm.cashReserves / Math.Max(1f, firm.GetMonthlyOverhead());
			}
			Check(Opening(LabelTier.MidTier, 20, 20000f, false) < 3f, "off, a $20k 20-act MidTier opens below the Struggling line");
			Check(Math.Abs(Opening(LabelTier.MidTier, 20, 20000f, true) - 3f) < .001f, "on, it opens with exactly three months' cover");
			Check(Opening(LabelTier.MidTier, 8, 500000f, true) == Opening(LabelTier.MidTier, 8, 500000f, false), "cash above the floor is never touched");
			Check(Opening(LabelTier.Independent, 20, 2000f, true) == Opening(LabelTier.Independent, 20, 2000f, false), "Independents are untouched");
			Check(Opening(LabelTier.Major, 20, 2000f, true) == Opening(LabelTier.Major, 20, 2000f, false), "Majors are untouched");
			// --midtier-opening-cash-months: a higher floor for the same firms, 3 when absent, and nothing outside 3-12.
			Check(Math.Abs(Opening(LabelTier.MidTier, 20, 20000f, true, 5f) - 5f) < .001f, "at 5 months, it opens with exactly five months' cover");
			Check(Opening(LabelTier.MidTier, 20, 20000f, false, 5f) == Opening(LabelTier.MidTier, 20, 20000f, false), "the months value does nothing without the base switch");
			Check(Opening(LabelTier.MidTier, 8, 500000f, true, 5f) == Opening(LabelTier.MidTier, 8, 500000f, false), "at 5 months, cash above the floor is never touched");
			Check(Opening(LabelTier.Independent, 20, 2000f, true, 5f) == Opening(LabelTier.Independent, 20, 2000f, false), "at 5 months, Independents are untouched");
			Check(Opening(LabelTier.Major, 20, 2000f, true, 5f) == Opening(LabelTier.Major, 20, 2000f, false), "at 5 months, Majors are untouched");
			Check(MidTierGoingConcernCash.ParseMonths(new[] { MidTierGoingConcernCash.Switch }) == 3f, "the floor is three months unless named");
			Check(MidTierGoingConcernCash.ParseMonths(new[] { MidTierGoingConcernCash.MonthsSwitch + "5" }) == 5f, "the named floor is read");
			foreach (string bad in new[] { "2", "13", "NaN", "five", "" }) {
				bool refused = false;
				try { MidTierGoingConcernCash.ParseMonths(new[] { MidTierGoingConcernCash.MonthsSwitch + bad }); } catch (ArgumentException) { refused = true; }
				Check(refused, $"a floor of '{bad}' must be refused");
			}

			// Distress cuts: only an independent, failing, cash-burning MidTier acts, and only downwards.
			AILabel Failing(LabelTier tier, LabelStatus status, float flow, int acts = 16) {
				MidTierDistressCuts.SetEnabledForChecks(false);
				var firm = Firm(tier, acts); firm.cashReserves = 20000f;
				LabelCorporateModel.InitializeOpeningOrganization(firm);
				firm.status = status; firm.recentMonthlyCashFlows = new List<float> { flow, flow, flow };
				MidTierDistressCuts.SetEnabledForChecks(true);
				return firm;
			}
			var failing = Failing(LabelTier.MidTier, LabelStatus.Struggling, -9000f);
			Check(MidTierDistressCuts.Cuts(failing) && !failing.CanAffordToSign(-1e9f), "a failing MidTier cuts and signs nobody");
			Check(!MidTierDistressCuts.Cuts(Failing(LabelTier.MidTier, LabelStatus.Stable, -9000f)), "a stable MidTier does not cut");
			Check(!MidTierDistressCuts.Cuts(Failing(LabelTier.MidTier, LabelStatus.Dying, 500f)), "a MidTier taking in more than it spends does not cut");
			Check(!MidTierDistressCuts.InDistress(Failing(LabelTier.Independent, LabelStatus.Dying, -9000f)) &&
				!MidTierDistressCuts.InDistress(Failing(LabelTier.Major, LabelStatus.Dying, -9000f)), "other tiers are untouched");
			var owned = Failing(LabelTier.MidTier, LabelStatus.Dying, -9000f); owned.ownerLabelId = "parent";
			Check(!MidTierDistressCuts.InDistress(owned), "a subsidiary is its parent's to carry");
			Check(MidTierDistressCuts.ActsToRelease(failing, 60, _ => false).Count == 4, "a quarter of a 16-act roster goes in a month");
			Check(MidTierDistressCuts.ActsToRelease(failing, 60, _ => true).Count == 0, "an act with a live single or a waiting master stays");
			Check(MidTierDistressCuts.ActsToRelease(Failing(LabelTier.MidTier, LabelStatus.Dying, -9000f, 8), 60, _ => false).Count == 0, "the roster stops at eight acts");
			failing.roster[3].consecutiveFlops = 5;
			Check(MidTierDistressCuts.ActsToRelease(failing, 60, _ => false)[0] == failing.roster[3], "the worst run goes first");
			failing.roster[3].careerState = CareerState.Star;
			Check(!MidTierDistressCuts.ActsToRelease(failing, 60, _ => false).Contains(failing.roster[3]), "a star stays");
			Check(MidTierDistressCuts.ProtectsSingle(failing, 3) && !MidTierDistressCuts.ProtectsSingle(failing, 4), "four singles a quarter are protected");
			double before = failing.company.payrollQuote; float cashBefore = failing.cashReserves;
			for (int month = 0; month < 6; month++) LabelCorporateModel.ReviewOrganization(failing, 1960 * 12 + 24 + month, 0, 1);
			double officeOnly = failing.company.payrollQuote;
			Check(officeOnly < before * .9, $"payroll falls with the roster unchanged ({before:F0} to {officeOnly:F0})");
			failing.roster.RemoveRange(8, 8);
			for (int month = 6; month < 12; month++) LabelCorporateModel.ReviewOrganization(failing, 1960 * 12 + 24 + month, 0, 1);
			Check(failing.company.payrollQuote < before * .7, $"and by more as the roster shrinks ({before:F0} to {failing.company.payrollQuote:F0})");
			Check(failing.cashReserves < cashBefore, "severance is paid");
			Check(failing.company.departments.All(d => d.employees >= d.requiredEmployees * MidTierDistressCuts.OfficeFloor - 1e-6), "no department is emptied");
			MidTierDistressCuts.SetEnabledForChecks(false);
			Check(!MidTierDistressCuts.InDistress(failing) && !MidTierDistressCuts.ProtectsSingle(failing, 0) && failing.CanAffordToSign(-1e9f), "off, nothing applies");

			// British deferral: the four London templates leave; nothing replaces them; the US set is unchanged.
			List<AILabel> Generate(bool on) { BritishLabelDeferral.SetEnabledForChecks(on); GameRandom.Seed(17017); return AILabelFactory.GenerateAllLabels(600); }
			bool IsLondon(AILabel l) => l.isHistorical && london.Any(n => l.labelName == n || l.labelName.StartsWith(n + " ", StringComparison.Ordinal));
			var off = Generate(false);
			var on = Generate(true);
			Check(off.Count == 600 && off.Count(IsLondon) == 4, $"off must keep the four London templates ({off.Count(IsLondon)})");
			Check(on.Count == 596 && on.Count(IsLondon) == 0, $"on must drop exactly the London templates ({on.Count}, {on.Count(IsLondon)})");
			Check(on.All(l => l.headquartersCity != "London"), "on must open no London label");
			string Traits(AILabel l) => $"{l.labelId}|{(l.isHistorical ? l.labelName : "procedural")}|{l.tier}|{l.headquartersCity}|{l.budgetLevel}|{l.nationalReach}|{l.releasesPerMonth}|{l.maxRosterSize}|{l.cashReserves}";
			var twins = off.Where(l => !IsLondon(l)).ToList();
			for (int i = 0; i < twins.Count; i++) Check(Traits(on[i]) == Traits(twins[i]), $"every other label must keep its id and traits ({Traits(twins[i])} vs {Traits(on[i])})");
			Check(on.Count(l => l.isHistorical) == off.Count(l => l.isHistorical) - 4, "no historical template may be added");

			// National A&R: a capable MidTier reaches beyond 650 road miles only where the switch says, and nobody else gains.
			AILabel Scout(LabelTier tier, float scouting = .75f, float reach = .8f) => new() { labelId = "realism-scout", tier = tier,
				scoutingAbility = scouting, nationalReach = reach, geography = new GeographicIdentity { basePlaceId = "new_york" } };
			var seattle = new SimulatedArtist { artistId = "realism-seattle", geography = new GeographicIdentity { basePlaceId = "seattle", originPlaceId = "seattle" } };
			var boston = new SimulatedArtist { artistId = "realism-boston", geography = new GeographicIdentity { basePlaceId = "boston", originPlaceId = "boston" } };
			string Route(AILabel label, SimulatedArtist act, bool launch) {
				string route = null;
				if (launch) MidTierNationalAr.RunLaunchAllocation(() => route = SceneRecruitmentService.Explain(label, act, 0).Route, routeOpen: true);
				else route = SceneRecruitmentService.Explain(label, act, 0).Route;
				return route;
			}
			MidTierNationalAr.SetEnabledForChecks(false);
			Check(Route(Scout(LabelTier.MidTier), seattle, true) == "OutsideReach", "off, a MidTier keeps its 650-mile radius at launch");
			MidTierNationalAr.SetEnabledForChecks(true);
			Check(Route(Scout(LabelTier.MidTier), seattle, true) == "NationalAr", "on, a capable MidTier reaches nationally at launch");
			Check(Route(Scout(LabelTier.MidTier), seattle, false) == "OutsideReach", "launch-only leaves weekly recruitment unchanged");
			Check(Route(Scout(LabelTier.MidTier), boston, true) == "RoadCircuit", "road-circuit acts keep their nearer route");
			Check(Route(Scout(LabelTier.MidTier, scouting: .4f), seattle, true) == "OutsideReach", "weak scouting confers no national A&R");
			Check(Route(Scout(LabelTier.MidTier, reach: .4f), seattle, true) == "OutsideReach", "weak national reach confers no national A&R");
			Check(Route(Scout(LabelTier.Independent), seattle, true) == "OutsideReach", "Independents are untouched");
			Check(Route(Scout(LabelTier.Major), seattle, false) == "NationalAr", "Majors keep national A&R");
			string gated = null; bool waits = false;
			MidTierNationalAr.RunLaunchAllocation(() => {
				gated = SceneRecruitmentService.Explain(Scout(LabelTier.MidTier), seattle, 0).Route;
				waits = MidTierNationalAr.WaitsForLaunchRoute(Scout(LabelTier.MidTier));
			});
			Check(gated == "OutsideReach" && waits, "the launch route stays shut, and a dry MidTier waits, until the Majors are done");
			Check(!MidTierNationalAr.LaunchRouteOpen, "the launch route closes when allocation ends");
			MidTierNationalAr.SetEnabledForChecks(false, runtime: true);
			Check(Route(Scout(LabelTier.MidTier), seattle, false) == "NationalAr", "the runtime switch keeps the route open after launch");
		} finally {
			WorkloadStaffing.SetEnabledForChecks(staffingWas);
			BritishLabelDeferral.SetEnabledForChecks(britishWas);
			MidTierNationalAr.SetEnabledForChecks(nationalWas, nationalRuntimeWas);
			MidTierGoingConcernCash.SetEnabledForChecks(cashWas, monthsWas);
			MidTierDistressCuts.SetEnabledForChecks(distressWas);
		}
		GD.Print($"MIDTIER_OPENING_REALISM_CHECKS passed={checks}");
	}
}
