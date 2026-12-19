import unittest

import pandas as pd

from career30_screen import event_chart, score
from career30 import live_appeal
from promotion30 import climb


class CareerScreenChecks(unittest.TestCase):
    def test_climb_excludes_reentries_debuts_and_gaps(self):
        c = pd.DataFrame([
            ("x", "a", 1, 70), ("x", "a", 2, 60), ("x", "a", 3, 58), ("x", "a", 10, 40),
            ("x", "b", 2, 45), ("x", "b", 3, 45), ("x", "b", 5, 43),
            ("x", "c", 1, 10), ("x", "c", 2, 70), ("x", "c", 3, 50),
            ("x", "d", 97, 65), ("x", "d", 98, 44)
        ], columns=["act", "rec", "week", "position"])
        a = climb(c)
        self.assertEqual(list(a.index), ["a"])
        self.assertEqual(a.loc["a", "week"], 2)
        self.assertEqual(a.loc["a", "weeks8"], 1)

    def test_logged_appeal_is_shared_across_regions(self):
        log = "FAME_PAIR a,east,Pop,-0.25,1\nFAME_PAIR a,west,Pop,-0.25,2\n"
        self.assertEqual(live_appeal(log), {"a": -.25})
        with self.assertRaises(ValueError):
            live_appeal(log + "FAME_PAIR a,west,Pop,0.25,2")

    def test_events_merge_chains_keep_best_side_each_week(self):
        c = pd.DataFrame([
            ("x", "a", 1, 60), ("x", "b", 1, 80), ("x", "b", 4, 39),
            ("x", "c", 4, 32), ("x", "d", 7, 70), ("x", "e", 11, 50),
            ("y", "f", 1, 22)
        ], columns=["act", "rec", "week", "position"])
        result = event_chart(c.sample(frac=1, random_state=10))
        self.assertEqual(result.rec.nunique(), 3)
        self.assertEqual(result[result.act == "x"].position.tolist(), [60, 32, 70, 50])

    def test_milestone_and_followup_windows(self):
        c = pd.DataFrame([
            ("x", "a", 1, 21), ("x", "b", 67, 17),
            ("x", "c", 93, 51), ("x", "c", 105, 9),
            ("y", "d", 1, 5), ("y", "e", 68, 20), ("y", "f", 94, 10),
            ("z", "g", 1, 30), ("z", "h", 80, 20)
        ], columns=["act", "rec", "week", "position"])
        result = score(c, "test", 1, "title")
        self.assertEqual(result["eligible2"], 2)
        self.assertEqual(result["advance2"], 1)
        self.assertEqual(result["full2"], 1)
        self.assertEqual(result["returns2"], 1)
        self.assertEqual(result["convert2"], 1)
        self.assertEqual(result["multiTen"], 1)


if __name__ == "__main__":
    unittest.main()
