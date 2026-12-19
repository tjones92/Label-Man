"""Regression tests for same-meeting replay and censored follow-up."""
import unittest
from unittest.mock import patch
import pandas as pd
import promotion30_visit_requests as audit


class ReviewTests(unittest.TestCase):
    def setUp(self):
        self.seats = pd.DataFrame([
            (4,"s","a","trial"), (5,"s","a","request-continued"),
            (6,"s","a","graduated"), (6,"t","b","trial")],
            columns=["week","stationId","recordId","source"]).assign(regionId="r")
        self.control = self.seats.copy()
        self.control.loc[1,["recordId","source"]] = ["b","trial"]
        self.tables = {
            "gatekeeper-seats": self.seats,
            "p30-visits": pd.DataFrame([dict(week=4, station="s",record="a",won=1,arm="move")]),
            "p30-reviews": pd.DataFrame([dict(week=5,station="s",record="a",support=4,
                seat="request-continued",without=None,displaced="b",source="trial")]),
            "listener-requests": pd.DataFrame([dict(week=5,stationId="s",recordId="a",
                supported=1,expectedRequests=4,regionalConversion=.02)]),
            "records": pd.DataFrame([dict(week=6,recordId="b",currentPosition=37,title="Second")]),
            "lifecycles": pd.DataFrame(dict(recordId=["a","b"],title=["First","Second"])),
            "song-material": pd.DataFrame(dict(recordId=["a","b"],artistId=["x","y"])),
        }

    def score(self):
        def read(run, name, cols=None):
            return self.control if run.startswith("p31D") else self.tables[name]
        log = "PROMOTION_VISIT_REQUESTS enabled\nCHART_AUDIT_COMPLETE run=test-live-requests-1 weeks=6"
        with patch.object(audit, "source", read), patch("pathlib.Path.read_text", return_value=log):
            return audit.score("test",1,6)

    def test_followup(self):
        reviews, events = self.score()
        self.assertEqual(reviews.extra.sum(),1)
        lost = events.set_index("role").loc["displaced"]
        self.assertEqual(lost.station1,"absent")
        self.assertEqual(lost.local1,1)
        self.assertTrue(lost.top40_1)
        self.assertTrue(pd.isna(lost.station2))

    def test_no_change(self):
        self.seats.loc[1,["recordId","source"]] = ["b","trial"]
        self.tables["p30-reviews"].loc[0,["seat","source","displaced"]] = None
        reviews, events = self.score()
        self.assertTrue(events.empty)
        self.assertEqual(reviews.backed.sum(),1)

    def test_wrong_loss(self):
        self.tables["p30-reviews"].loc[0,"displaced"] = "c"
        with self.assertRaisesRegex(ValueError,"archived control"):
            self.score()

    def test_no_third_week_by_request(self):
        self.seats.loc[2,"source"] = "request-continued"
        with self.assertRaisesRegex(ValueError,"Repeated extension"):
            self.score()
