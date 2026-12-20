import unittest
import pandas as pd

from promotion30_development import replay, funnel, check_advances


class DevelopmentTests(unittest.TestCase):
    def setUp(self):
        self.events = pd.DataFrame([
            dict(week=1, action="assigned", attempt=0),
            dict(week=2, action="funded", attempt=1, slot="one", held=2000),
            dict(week=9, action="recut", attempt=1, slot="one", paid=2000, held=0, record="a"),
            dict(week=10, action="funded", attempt=2, slot="two", held=2000),
            dict(week=17, action="approve", attempt=2, slot="two", paid=2000, held=0, record="b"),
            dict(week=18, action="issued-through-existing-finance-and-catalogue", attempt=2, slot="two", record="b"),
        ]).assign(artist="x", label="y", sequence=1, desk=1, signed=1, tier="MidTier", purpose="ImmediateSingle")

    def test_paid_recut(self):
        replay(self.events)
        cohort = funnel(self.events.iloc[:1][["artist","label","signed","tier"]].assign(first=17), self.events)
        self.assertEqual(cohort.issuedPlan.sum(), 1)
        self.assertEqual(cohort.recorded.sum(), 1)

    def test_no_free_recut(self):
        self.events.loc[3,"held"] = 0
        with self.assertRaises(ValueError):
            replay(self.events)

    def test_advance_cancels_booking_without_inventing_session(self):
        events = self.events.iloc[:3].copy()
        events.loc[2, ["action","paid","record","advanceIssue"]] = ["fulfilled-via-advance",0,None,"promo"]
        replay(events)
        launches = pd.DataFrame([dict(week=9, labelId="y", artistId="x", strategy="AlbumWithPromo", singleId="promo")])
        slate = pd.DataFrame([dict(week=9, label="y", artist="x", slot="one", event="Cancelled", reason="fulfilled-via-advance")])
        check_advances(events, launches, slate)
        with self.assertRaises(ValueError):
            check_advances(events, launches.assign(artistId="other"), slate)
        with self.assertRaises(ValueError):
            check_advances(events, launches, pd.concat([slate, slate.assign(event="Ready")]))
        cohort = funnel(events.iloc[:1][["artist","label","signed","tier"]].assign(first=8), events)
        self.assertEqual((cohort.viaAdvance.sum(), cohort.issuedPlan.sum(), cohort.recorded.sum()), (1, 0, 0))

    def test_no_slot_reuse(self):
        self.events.loc[3:,"slot"] = "one"
        with self.assertRaises(ValueError):
            replay(self.events)

    def test_no_issue_of_rejected_master(self):
        self.events.loc[5,"record"] = "a"
        with self.assertRaises(ValueError):
            replay(self.events)

    def test_one_session_per_desk(self):
        start = self.events.iloc[:2]
        with self.assertRaises(ValueError):
            replay(pd.concat([start, start.assign(artist="z", slot="another")]))
