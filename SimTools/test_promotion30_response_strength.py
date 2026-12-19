import unittest
import pandas as pd
from promotion30_response_strength import concordance, link, summary


class StrengthTests(unittest.TestCase):
    def setUp(self):
        key = dict(seed=5101, week=52, station="s")
        self.reviews = pd.DataFrame([dict(**key, record="a", extra=True, displaced="b",
            support=50, regionalConversion=.014, checked=True, backed=True)])
        self.events = pd.DataFrame([dict(**key, record=record, role=role, station1=None,
            station2=None, station3=None, station4=None, local0=0, national0=0,
            national1=None, national2=None, national3=None, national4=None)
            for record,role in [("a","continued"),("b","displaced")]])

    def test_censoring_and_cutoffs(self):
        rows = link(self.reviews, self.events)
        rows["sample"] = "original"
        rows["win_first40"] = rows["lost_first40"] = None
        table = summary(rows)
        self.assertTrue(table.high.all())
        self.assertTrue(table.graduatedN.eq(0).all())
        self.assertTrue(table.silentN.eq(0).all())
        self.assertTrue(table.noOther.eq(1).all())

    def test_ambiguous_pair(self):
        with self.assertRaisesRegex(ValueError,"Multiple extensions"):
            link(pd.concat([self.reviews]*2), self.events)

    def test_displacement_identity(self):
        with self.assertRaisesRegex(ValueError,"Mismatched"):
            link(self.reviews.assign(displaced="c"), self.events)

    def test_concordance(self):
        result = pd.Series([True,False,False])
        self.assertEqual(concordance(pd.Series([2,1,2]), result),.75)
        self.assertEqual(concordance(pd.Series([0,1,2]), result),0)
        self.assertTrue(pd.isna(concordance(pd.Series([1,2]),pd.Series([True,True]))))
