import unittest
import pandas as pd

from promotion30_group_taste import exposure
from promotion30_local_age import rep_results
from promotion30_relationships import consecutive, contrast


class ResponseTests(unittest.TestCase):
    def test_only_one_booked_station_and_no_forced_add(self):
        rows = pd.DataFrame(dict(record=["r","r"], week=4, age=4, region="west",
                                 station=["a","b"], dose=.5, oldTier=None, rejection=None))
        visits = rows.loc[:0,["record","week","region","station","dose"]].assign(
            reason="audition", bid=.3, before=None, after="Light", displaced="x")
        self.assertEqual(rep_results(visits,rows).loc["audition","adds"],1)
        with self.assertRaises(ValueError):
            rep_results(pd.concat([visits,visits]),rows)
        with self.assertRaises(ValueError):
            rep_results(visits.assign(reason="no-bid"),rows)
        with self.assertRaises(ValueError):
            rep_results(visits.assign(dose=.6),rows)

    def test_only_arrivals_by_six(self):
        rows = pd.DataFrame(dict(recordId="x", region=list("abcdefg"),
                                 fitExposureAge=[0,0,1,6,7,999,999],
                                 fitExposureCause=["launch","launch","station-requests","neighbour-sales",
                                                   "neighbour-requests",None,None]))
        self.assertEqual(exposure(rows), dict(observed=1, held=5, arrived=2, requests=1, spreadTitles=1))
        with self.assertRaises(ValueError):
            exposure(rows.iloc[:-1])
        with self.assertRaises(ValueError):
            exposure(pd.concat([rows,rows.iloc[:1]]))

    def test_no_overlap_or_ambiguous_previous_record(self):
        rows = pd.DataFrame(dict(artistId=list("aaaaabb"), singleId=list("ABCDEFG"),
                                 week=[1,4,8,8,16,1,5]))
        self.assertEqual(consecutive(rows).previous.tolist(), ["F"])

    def test_within_title_ties_excluded(self):
        x = pd.DataFrame(dict(singleId=list("aaabb"), uptake=[1,2,4,9,9],
                              recognitionChange=[1,100,5,6,9], likeGrowth=0, fanGrowth=0,
                              likeIntent=0, fanIntent=0, priorityIntent=0, contact=0))
        self.assertEqual(contrast(x).recognitionChange.to_dict(), {"a":4})
