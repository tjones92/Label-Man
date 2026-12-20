import unittest

import pandas as pd

from promotion30_protected import loss_counts, replay


def slate(*events):
    return pd.DataFrame(events, columns=["week","slot","artist","event","reason"]).assign(label="label",intended=20)


LOSS = (10,"first","old","passed","displaced-by-newcomer")
WIN = (11,"second","old","chosen","protected-repeat-winner")
BLOCK = (11,"second","new","passed","newcomer-blocked-by-protection")


class ProtectionTests(unittest.TestCase):
    def test_one_loss_then_protection_and_reset(self):
        decisions = slate(LOSS, WIN, BLOCK, (11,"third","old","passed","displaced-by-newcomer"))
        saves,repeats = replay(decisions,{},True)
        self.assertEqual([(s["artist"],s["blocked"],s["lossWeek"]) for s in saves],[("old","new",10)])
        self.assertFalse(repeats)

    def test_loss_without_a_selection_is_a_violation(self):
        decisions = slate(LOSS,(11,"second","old","passed","displaced-by-newcomer"))
        self.assertEqual(replay(decisions,{},False)[1],[(11,"label","old")])
        with self.assertRaises(ValueError):
            replay(decisions,{},True)
        self.assertFalse(replay(decisions,{"old":[11]},True)[1])

    def test_natural_win_ends_protection(self):
        with self.assertRaises(ValueError):
            replay(slate(LOSS,(10,"other","old","chosen","selected-best-score"),WIN,BLOCK),{},True)

    def test_paired_candidate_required(self):
        with self.assertRaises(ValueError):
            replay(slate(LOSS,BLOCK),{},True)

    def test_repeat_risk_window(self):
        pairs = pd.DataFrame(dict(original=["a","a","b","b","c"],week=[40,66,40,67,80],
                                  firstLoss=[True,False,True,False,True],observed=[65,39,65,38,25],
                                  original_single=[26,28,30,12,7],original_pick=[13,14,13,14,2]))
        result = loss_counts(pairs,26)
        self.assertEqual((result["repeatArtists"],result["repeatWithSingle"],result["selectionBy13"]),(1,1,2))


if __name__ == "__main__":
    unittest.main()
