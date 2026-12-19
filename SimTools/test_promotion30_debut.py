import unittest

import pandas as pd

from first_session_capacity import match_calendar, visible_slots
from promotion30_debut import followups, timing


class DebutChecks(unittest.TestCase):
    def test_boundaries(self):
        data = pd.DataFrame(dict(first=[7, 8, 18, 51, 52], route=["single", "LP", "LP", "both", "neither"],
                                 single=[7, None, 22, 51, 52], lp=[None, 8, 18, 51, None],
                                 chosenAt=[1, None, 15, 38, None], ReadyAt=[5, None, 17, 45, None]))
        result = timing(data)
        self.assertEqual([result[f"by{w}"] for w in (8,13,26,52)], [1,2,3,4])
        self.assertEqual(result["lpFirstAt18"], 1)
        self.assertEqual(result["noSingleChoiceIdle"], 1)

    def test_followup_requires_a_later_same_label_launch_and_full_window(self):
        singles = pd.DataFrame(dict(artistId=["a"]*5, labelId=["x","x","y","x","z"],
                                    singleId=list("ABCDE"), week=[10, 12, 13, 38, 80]))
        chart = pd.DataFrame(dict(recordId=list("AABE"), week=[12,13,14,80], currentPosition=[40,39,2,3]))
        hits = followups(singles, chart)
        self.assertEqual(hits.singleId.tolist(), ["A"])
        self.assertEqual(hits.gap.tolist(), [26])

    def test_slots_are_unique_and_the_deadline_is_for_preparation(self):
        acts = pd.DataFrame(dict(artist=["a","b","c"], label=["x"]*3, signed=[10]*3))
        slots = pd.DataFrame(dict(artist=["a","y","z"], label=["x"]*3, slot=list("123"),
                                  week=[9,11,12], intended=[17,19,20]))
        new = match_calendar(acts, slots, 8, False)
        self.assertEqual(new.matched.sum(), 1)
        self.assertEqual(new.session.dropna().tolist(), [18])
        all_slots = match_calendar(acts, slots, 8, True)
        self.assertEqual(all_slots.matched.sum(), 2)
        self.assertEqual(all_slots.same.sum(), 1)
        self.assertEqual(all_slots.prior.sum(), 1)

    def test_visible_dates_use_only_the_signing_close(self):
        acts = pd.DataFrame(dict(artist=["a","b"], label=["x","x"], signed=[10,10]))
        slots = pd.DataFrame(dict(artist=list("vwxyz"), label=["x"]*5, slot=list("12345"),
                                  week=[8,8,8,8,11], intended=[16,16,16,16,19]))
        roster = pd.DataFrame(dict(artist=list("vwxyz"), label=["x"]*5, week=[10]*5, hits=[0,1,0,0,0]))
        moved = pd.DataFrame(dict(label=["x","x"], slot=["1","3"], event=["Ready","Ready"],
                                  reason=["paid","paid"], week=[12,10]))
        material = pd.DataFrame(dict(labelId=["x"], slotId=["4"], week=[9]))
        # The later action on slot 1 is unknown. Slot 5 is still unplanned.
        self.assertEqual(visible_slots(acts, slots, moved, material, roster), (2, 1, 0))


if __name__ == "__main__":
    unittest.main()
