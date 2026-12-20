import unittest
import pandas as pd

from promotion30_memory import decisions


class SchedulingTests(unittest.TestCase):
    def setUp(self):
        self.rows = pd.DataFrame([
            dict(artist="veteran", rank=1, score=3, wait=-1, commitment=0, hits=.5, retention=0, buzz=0),
            dict(artist="new", rank=2, score=2, wait=1, commitment=1.375, hits=0, retention=0, buzz=1),
            dict(artist="old", rank=3, score=1, wait=12, commitment=2.75, hits=0, retention=0, buzz=0)
        ]).assign(week=13, label="test", slot="one", format="Single", due=False, selected=[False,False,True])

    def test_competing_plans(self):
        review = decisions(self.rows).iloc[0]
        self.assertEqual(review.artist, "old")
        self.assertEqual(review.without_ageOrder, "new")
        self.assertEqual(review.without_commitment, "veteran")

    def test_queue_jump(self):
        self.rows["selected"] = [False,True,False]
        with self.assertRaises(ValueError):
            decisions(self.rows)

    def test_second_pass_needs_an_ordinary_winner(self):
        rows = self.rows.assign(secondPass=True, selected=[False, True, False])
        with self.assertRaises(ValueError):
            decisions(rows)
        rows["retention"] = [.5, 0, 0]
        self.assertEqual(decisions(rows).iloc[0].without_retention, "old")
        rows.loc[0, "rightsRisk"] = 1
        rows["rightsRisk"] = rows.rightsRisk.fillna(0)
        rows["selected"] = [False, False, True]
        self.assertEqual(decisions(rows).iloc[0].artist, "old")

    def test_second_pass_tie_keeps_incumbent(self):
        rows = self.rows.assign(secondPass=True, selected=[True, False, False])
        rows["retention"] = [.875, 0, 0]
        self.assertEqual(decisions(rows).iloc[0].artist, "veteran")
        with self.assertRaises(ValueError):
            decisions(rows.assign(selected=[False, True, False]))

    def test_due(self):
        self.rows.loc[0,"due"] = True
        with self.assertRaises(ValueError):
            decisions(self.rows)

    def test_retention(self):
        self.rows.loc[0,"retention"] = 1
        self.rows["selected"] = [True,False,False]
        self.assertEqual(decisions(self.rows).iloc[0].without_retention, "old")

    def test_buzz(self):
        rows = self.rows.iloc[:2].copy()
        rows["selected"] = [False,True]
        self.assertEqual(decisions(rows).iloc[0].without_buzz, "veteran")

    def test_lp(self):
        self.rows["format"] = "Album"
        self.assertEqual(decisions(self.rows).iloc[0].without_ageOrder, "new")
