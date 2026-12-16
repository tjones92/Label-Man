import unittest

import numpy as np
import pandas as pd

from cell_career_conversion import KINK, curves, match_acts, quality_ratio, retime, timing
from cell_conversion_threshold import marginal, required


class ConversionChecks(unittest.TestCase):
    def test_conversion_threshold(self):
        # 20 of 100 ordinary orders win 10 units. Adding 25 orders gives
        # 45 of 125 orders and 18 units with the same budget of 50.
        self.assertEqual(marginal(25, 20, 30, 100, 50), 8)
        self.assertEqual(marginal(25, 20, 0, 100, 50), 0)
        inputs = [np.full((3, 1), value, dtype=float) for value in (10, 20, 30, 100, 50)]
        lift = required(np.array([0, 8, 10]), *inputs)
        np.testing.assert_allclose(lift, [0, 2.5, np.inf])

    def test_match_only_within_world_by_quality_then_week(self):
        titles = pd.DataFrame(dict(arm=["circle"] * 4 + ["confirm"], act="1001/a",
                                   recordId=list("abcde"), week=[1, 3, 7, 9, 11],
                                   runtimeQuality=[.7, .9, .71, .71, .7],
                                   positive=[False, True, True, True, True],
                                   hit=[False, True, False, True, True], durable=False,
                                   fans=1, fit=1, per1000=1, ordinaryFill=1, priority4=0))
        pairs = match_acts(titles)
        self.assertEqual(list(zip(pairs.recordIdLow, pairs.recordIdHigh)), [("a", "c")])

    def test_thresholds_and_order(self):
        z = np.linspace(-2, 2, 4001)
        for continuity in (0, .5, 1):
            p = curves(z, .55, continuity)
            for response in p.values():
                self.assertTrue((np.diff(response) >= 0).all())
                np.testing.assert_allclose(response[z >= KINK], np.exp(z[z >= KINK] - KINK))
            for low, high in zip(("cold", "stranger", "earlier", "known", "familiar"),
                                 ("stranger", "earlier", "known", "familiar", "discount")):
                self.assertTrue((p[high] >= p[low] - 1e-12).all())
            self.assertTrue((p["cold"][z <= 0] == p["stranger"][z <= 0]).all())
        self.assertEqual(curves(.25, .5, 1)["known"], 1)
        self.assertAlmostEqual(curves(0, .5, 1)["cold"], np.exp(-2.5 * KINK))
        self.assertAlmostEqual(curves(0, .5, 1)["known"], np.exp(-2.5 * .25))

    def test_quality_pivot(self):
        for power in (2, 3, 4):
            self.assertEqual(quality_ratio(.68, power), 1)
            self.assertAlmostEqual(.8**4 * quality_ratio(.8, power), .68**4 * (.8 / .68)**power)
        self.assertGreater(quality_ratio(.6, 3), 1)
        self.assertLess(quality_ratio(.8, 3), 1)

    def test_stock_and_conservation(self):
        units = np.array([[100, 50, 10], [1, 5, 3]])
        room = np.array([[12, 10, 0], [0, 0, 0]])
        np.testing.assert_array_equal(retime(units, room, True), [[12, -7, -5], [0, 0, 0]])
        np.testing.assert_array_equal(retime(units, room, False), [[-50, 25, 25], [0, -2, 2]])

    def test_unscored_week_cannot_cross(self):
        d = pd.DataFrame(dict(recordId="a", region="r", age=[4, 5, 6], dieHardCleared=[0, 60, 0],
                              clearedUnits=[80, 80, 80], weekStartStock=110))
        span = pd.DataFrame(dict(recordId=["a"], age=[4], week=10, chartPoints=80, surveySample=1,
                                 unitsThisWeek=80, currentPosition=50))
        chart = pd.DataFrame(dict(week=[10], chartPoints=[100], currentPosition=[40]))
        out = timing(d, span, chart).loc["a"]
        self.assertEqual((out.scored, out.base40, out.early40, out.late40), (1, 0, 1, 0))


if __name__ == "__main__":
    unittest.main()
