import unittest

import pandas as pd

from promotion30_local_age import summarize, validate
from promotion30_appeal import pairs


class LocalAgeTests(unittest.TestCase):
    def setUp(self):
        self.seats = pd.DataFrame(dict(record=["played"],station=["other"],region=["east"],week=[3],tier=["Mid"]))
        self.rows = pd.DataFrame(dict(record=["first","return","return","played"],region="east",
                    station="a",week=[6,1,6,6],age=[6,1,6,6],scenario=["deferred","booked","deferred","deferred"],
                    localAge=[1,1,6,4],dose=.5,globalFactor=[.3,1,.3,.7],localFactor=[1,1,.3,.7],
                    oldScore=1.,newScore=[1.03,1.,1.,1.],oldTier=None,newTier=[None,None,None,None],rejection=None))

    def test_first_repeat_and_independent_play(self):
        validate(self.rows,self.seats)
        result = summarize(self.rows)
        self.assertEqual(result.changed.sum(),1)
        self.assertEqual(result.tierChanges.sum(),0)
        self.rows.loc[3,"localAge"] = 6
        with self.assertRaises(ValueError):
            validate(self.rows,self.seats)

    def test_no_free_repeat_or_rejected_boost(self):
        self.rows.loc[2,"newScore"] = 1.03
        with self.assertRaises(ValueError):
            validate(self.rows,self.seats)
        self.rows.loc[2,"newScore"] = 1.
        self.rows.loc[0,"rejection"] = "format"
        with self.assertRaises(ValueError):
            validate(self.rows,self.seats)

    def test_comparison_does_not_choose_pairs_by_outcome(self):
        a = pd.DataFrame(dict(seed=[1,1,1,1,2], artistId="act",labelId=["a","a","a","b","a"],
                              recordId=list("abcde"),residual=[1,-1,-1,2,2],runtimeQuality=[.75,.74,.69,.75,.75],
                              audible=0.,hit=[True,True,False,False,False]))
        selected = pairs(a)
        self.assertEqual(len(selected),2)
        self.assertEqual(selected[selected.closest].recordIdLo.tolist(),["b"])
