import unittest
from types import SimpleNamespace as Row

import pandas as pd

from promotion30_priority import decisions, gaps, summarize


class PriorityChecks(unittest.TestCase):
    def setUp(self):
        self.pairs = pd.DataFrame([dict(label="l", slot="b", week=7, intended=15, original="old",
                                        newcomer="new", rank=3, score=1, originalScore=2, due=False)])
        self.slots = pd.DataFrame([
            ("a","old","chosen","selected-best-score"),
            ("a","old","Proposed","programme-review"),
            ("b","old","passed","displaced-by-newcomer"),
            ("b","new","chosen","selected-newcomer-priority"),
            ("b","new","Proposed","programme-review"),
        ], columns=["slot","artist","event","reason"]).assign(label="l",week=7,intended=15)

    def test_active_work_and_reassignments(self):
        self.assertEqual(decisions(self.slots,self.pairs).otherOpen.tolist(), [1])
        self.slots.loc[1, "artist"] = "other"
        self.assertEqual(decisions(self.slots,self.pairs).otherOpen.tolist(), [0])
        self.slots.loc[1, "artist"] = "new"
        with self.assertRaises(ValueError):
            decisions(self.slots,self.pairs)

    def test_protected_and_unpaired(self):
        with self.assertRaises(ValueError):
            decisions(self.slots,self.pairs.assign(due=True))
        with self.assertRaises(ValueError):
            decisions(self.slots.drop(index=2),self.pairs)

    def test_distinguish_earlier_work_same_week_rebooking_and_reassigned_issue(self):
        p = Row(week=10, label="l", order=6)
        picks = {("l","old"): [Row(Index=i, week=10, intended=18, slot=i) for i in (3,8,9)]}
        records = {("l","old"): [Row(week=10, hit=11), Row(week=13, hit=20)]}
        issued = {("l",3): Row(week=13,artist="old"), ("l",8): Row(week=16,artist="other"),
                  ("l",9): Row(week=19,artist="old")}
        out = gaps(p,"old",picks,records,{}, {},issued, {})
        self.assertEqual((out["pick"],out["single"],out["replacementIssue"],out["top40"]), (0,3,9,10))

    def test_censoring_repeated_loss_and_exact_deadline(self):
        rows = pd.DataFrame(dict(week=[79,79,80],observed=[26,26,25],firstLoss=[True,False,True],
                                 otherOpen=0,issueWeek=105,lastArtist="n",newcomer="n",slotHit=106,
                                 original_present26=True))
        for role in ("newcomer","original"):
            for key in ("pick","single","lp","top40","replacementIssue","otherLabelSingle"):
                rows[role+"_"+key] = [26,26,26]
        out = summarize(rows,26)
        self.assertEqual((out["changes"],out["artists"],out["assignedIssued"],out["assignedTop40"]), (2,1,2,0))
        self.assertEqual(out["original_single"], 1)


if __name__ == "__main__":
    unittest.main()
