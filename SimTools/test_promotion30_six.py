import unittest

import pandas as pd

from promotion30_six import cohort, demand, stations, local_comparison


class SixWeeksTests(unittest.TestCase):
    def test_local_comparison_keeps_same_record_and_station_count(self):
        titles = pd.DataFrame(dict(seed=[1], recordId=["x"], firstHit=[4]))
        w = pd.DataFrame(dict(seed=1, recordId="x", age=range(1,6), owner="label", booked=True))
        r = w.merge(pd.DataFrame(dict(region=list("abc"), seats=[0,0,1])), how="cross")
        r = r.assign(weekStartStock=30, awaiting=0, covered=1, preRestock=20,
                     clearedUnits=r.age, ordinary=r.age, adds=0)
        r.loc[r.region.eq("a") & r.age.eq(4), "adds"] = 1
        r.loc[r.region.eq("a") & r.age.eq(5), "ordinary"] = 9
        _, matched = local_comparison(titles,w,r)
        self.assertEqual(matched.difference.tolist(), [4])
        w.loc[w.age.eq(4), "owner"] = "buyer"
        self.assertTrue(local_comparison(titles,w,r)[0].empty)

    def test_prior_and_observation_boundaries(self):
        chart = pd.DataFrame(dict(week=[0,2,3,28,29], act="a", rec=["x","y","z","z","z"],
                                  position=[5,40,77,15,1]))
        issues = pd.DataFrame(dict(singleId=["early","z","blank","late"], artistId="a", week=[2,3,79,80]))
        s = cohort(chart, issues)
        self.assertEqual(s.index.tolist(), ["z","blank"])
        self.assertEqual(s.loc["z","prior"], 2)
        self.assertEqual(s.loc["z","firstHit"], 26)
        self.assertEqual(s.result.tolist(), ["11-40","Uncharted"])

    def test_new_market_repeat_return_and_next_week(self):
        issues = pd.DataFrame(dict(week=[5]), index=["x"])
        seats = pd.DataFrame(dict(stationId=["a","a","b","c","a","b","b"],
                                  regionId=["m","m","m","n","m","m","m"],
                                  age=[1,2,2,2,4,6,7], tier="Light", source="trial", recordId="x"))
        seats["week"] = seats.age + 4
        panel = pd.MultiIndex.from_product([range(1,106), list("abc")], names=["week","stationId"]).to_frame(index=False)
        panel["recordId"] = "other"
        all_seats = pd.concat([seats, panel], ignore_index=True)
        w, trials, _ = stations(all_seats, issues)
        self.assertEqual(w.loc[("x",2), ["repeats","newMarketAdds","existingMarketAdds"]].tolist(), [1,1,1])
        self.assertEqual(w.loc[("x",4),"reentries"], 1)
        self.assertEqual(trials.nextWeek.sum(), 1)
        self.assertNotIn(("x",7), w.index)
        with self.assertRaises(ValueError):
            stations(pd.concat([all_seats, seats]), issues)

    def test_priority_subtracted_once_and_panel_needs_stock(self):
        d = pd.DataFrame(dict(recordId="x", age=1, region=range(7), listenerPanel=1,
                              clearedUnits=10, dieHardCleared=3, fanLaunchHeads=50, weekStartStock=range(7)))
        row = demand(d).iloc[0]
        self.assertEqual((row.ordinary, row.priority, row.tested), (49,21,6))
        with self.assertRaises(ValueError):
            demand(d.iloc[:-1])
