import unittest

import pandas as pd

from cell_demand_trace import audit_pool, peaks, post_peak_top40
from single_debut_control import debuts, distribution


class DemandAgeChecks(unittest.TestCase):
    def test_pool_uses_prior_settled_anonymous_sales(self):
        rows = pd.DataFrame(dict(recordId=["a", "a"], region=["r", "r"], age=[1, 2],
                                 week=[52, 53], soundContinuity=[1, 1], awareBuyers=[100, 100],
                                 clearedUnits=[40, 10], fanPurchasedToDate=[6, 10],
                                 likePurchasedToDate=[4, 6], fanAnonymousRaw=[90, 70]))
        self.assertEqual(audit_pool(rows), 1)
        rows.loc[1, "fanAnonymousRaw"] = 75
        with self.assertRaises(ValueError):
            audit_pool(rows)
        self.assertEqual(audit_pool(rows, .5), 1)
        rows.loc[1, "fanAnonymousRaw"] = 88
        with self.assertRaises(ValueError):
            audit_pool(rows, .5)

    def test_post_peak_top40_includes_returns_and_zero_tails(self):
        rows = pd.DataFrame(dict(recordId=list("aaaaabcd"), week=[31, 30, 32, 33, 34, 80, 81, 30],
                                 age=[2, 1, 3, 4, 5, 1, 1, 1], position=[11, 40, 41, 11, 40, 40, 20, 10]))
        self.assertEqual(post_peak_top40(rows), 1)

    def test_debut_excludes_reentry_and_same_week_hit(self):
        panel = pd.DataFrame(dict(artist=["x"] * 5, week=[7, 1, 3, 3, 4],
                                  recordId=list("aaabc"), position=[2, 88, 40, 80, 90]))
        result = debuts(panel).set_index("recordId")
        self.assertEqual(result.loc["a", "week"], 1)
        self.assertEqual(result.loc["a", "peak"], 2)
        self.assertFalse(result.loc["b", "prior"])
        self.assertTrue(result.loc["c", "prior"])

    def test_age_boundaries(self):
        summary = distribution(pd.DataFrame(dict(age=[3, 4, 6, 7, 12, 13], peak=[60] * 6)))
        self.assertEqual(summary.late, 2 / 6)
        self.assertEqual(summary.later, 1 / 6)

    def test_first_peak_missing_sales_and_window_edges(self):
        rows = []
        for launch in (26, 27, 80, 81):
            for age in range(1, 27):
                units = {7: 3, 8: 4, 9: 4, 12: 1}.get(age, 0)
                rows.append((launch, launch + age - 1, age, units, 2 * units, 1))
        d = pd.DataFrame(rows, columns=["recordId", "week", "age", "clearedUnits",
                                        "serviceableDemand", "position"])
        result = peaks(d, d).loc["all"]
        self.assertEqual(result.n, 2)
        self.assertEqual(result.peak, 8)
        self.assertEqual(result.throughPeak, 7 / 12)
        self.assertEqual(result.intentThroughPeak, 7 / 12)
        self.assertEqual(result.plus4, .25)
        self.assertEqual(result.past4, 1 / 12)
