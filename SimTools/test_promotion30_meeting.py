import unittest
import numpy as np
import pandas as pd
from pandas.testing import assert_frame_equal

from promotion30_meeting import issue_terms, propose, rank, responses


def reports():
    rows = []
    for week in range(1, 8):
        for record in ["a", "b", "peer"]:
            rows.append(dict(week=week, label="l", record=record, region="r", genre="g",
                             stocked=True, observed=True, weekStartStock=6000, sellout=False,
                             sold=week * 200, play=.1 if record == "peer" else 0.,
                             preRestock=5000, stock=5000, inTransit=0, awaiting=0,
                             shipped=0, requested=0, rank=0, net=20 * week, booked=True, expiring=False))
    return pd.DataFrame(rows)


def decisions(f, **overrides):
    resource = dict(label="l", tier="Independent", cash=100, reserve=30, holds=40,
                    room=30, promoEmployees=.1, founder=0)
    resource.update(overrides)
    r = pd.DataFrame([dict(resource, week=w) for w in f.week.unique()])
    return rank(propose(f), r)


class MeetingTests(unittest.TestCase):
    def test_issue_before_same_week_exit(self):
        roster = pd.DataFrame([dict(week=3, artist="a", label="l", sequence=1, netStart=1, expires=4),
                               dict(week=4, artist="a", label="m", sequence=2, netStart=4, expires=56)])
        first = pd.DataFrame([dict(week=4, artist="a", label="l", sequence=1, record="old"),
                              dict(week=4, artist="a", label="m", sequence=2, record="new"),
                              dict(week=4, artist="a", label="l", sequence=2, record="unknown")])
        terms = issue_terms(first, roster)
        self.assertEqual(terms.loc["old", "netStart"], 1)
        self.assertTrue(terms.loc["old", "lastClose"])
        self.assertEqual(terms.loc["new", "netStart"], 4)
        self.assertTrue(pd.isna(terms.loc["unknown", "netStart"]))

    def test_no_lookahead_or_hidden_demand(self):
        f = reports()
        prefix = f[f.week.le(4)].copy()
        f.loc[f.week.gt(4), ["sold", "net", "stock", "play"]] = 100000
        f["requested"] = 99999
        cols = ["record", "week", "action", "cost", "increment", "best_record", "reason"]
        assert_frame_equal(decisions(prefix)[cols], decisions(f).query("week <= 4")[cols])

    def test_competition_and_limits(self):
        f = reports()
        d = decisions(f.sample(frac=1, random_state=71)).query("week == 3").set_index("record")
        self.assertEqual(d.loc["a", "reason"], "preferred")
        self.assertEqual(d.loc["b", "reason"], "outbid")
        self.assertEqual(d.loc["b", "best_record"], "a")
        self.assertEqual(d.loc["peer", "action"], "self-sustaining")
        self.assertEqual(d.loc["a", "donorRecord"], "peer")
        self.assertTrue(decisions(f.assign(expiring=True)).donorRecord.isna().all())
        for change, reason in [({"room": 0}, "bookings"), ({"cash": 80}, "cash"),
                               ({"promoEmployees": 0}, "staff"), ({"reserve": np.nan}, "unknown-resources")]:
            self.assertEqual(decisions(f, **change).query("week == 3 and record == 'a'").reason.item(), reason)

    def test_stockout_inbound_and_zero_lift(self):
        f = reports()
        i = f.record.eq("a") & f.week.eq(3)
        f.loc[i, ["preRestock", "stock"]] = 0
        f.loc[i, "sellout"] = True
        d = decisions(f).loc[i].iloc[0]
        self.assertEqual(d.action, "replenish")
        self.assertEqual(d.visits, 0)
        self.assertEqual(d.copies, 400)
        self.assertEqual(d.zeroLift, -d.cost)
        self.assertEqual(d.increment, 7)
        f.loc[i, "inTransit"] = 550
        self.assertEqual(decisions(f).loc[i, "action"].item(), "in-transit")
        f.loc[i, "inTransit"] = 0
        f.loc[i, "stock"] = 3000
        self.assertEqual(decisions(f).loc[i, "action"].item(), "service")

    def test_unreported_is_not_zero(self):
        f = reports()
        i = f.record.eq("a") & f.week.eq(3)
        f.loc[i, "play"] = np.nan
        self.assertEqual(decisions(f).loc[i, "action"].item(), "no-panel")
        f.loc[i, "awaiting"] = 1
        self.assertEqual(decisions(f).loc[i, "action"].item(), "awaiting-arrival")
        f.loc[i, "awaiting"] = 0
        f.loc[i, "weekStartStock"] = np.nan
        self.assertEqual(decisions(f).loc[i, "action"].item(), "unknown")

    def test_transfer_and_gap_break_observation(self):
        f = reports()
        f.loc[f.week.eq(4) & f.record.eq("a"), "label"] = "other"
        f = f[~(f.week.eq(4) & f.record.eq("b"))]
        d = responses(propose(f)).set_index(["record", "week"])
        for rec in ["a", "b"]:
            self.assertEqual(d.loc[(rec, 5), "action"], "build-history")
            self.assertTrue(pd.isna(d.loc[(rec, 3), "soldAfter2"]))
            self.assertTrue(pd.isna(d.loc[(rec, 7), "soldAfter1"]))
        self.assertEqual(d.loc[("peer", 3), "soldAfter4"], 1400)


if __name__ == "__main__":
    unittest.main()
