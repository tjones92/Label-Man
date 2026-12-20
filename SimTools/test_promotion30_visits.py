import unittest
import pandas as pd

from promotion30_visits import check_calendar


class VisitCalendarTests(unittest.TestCase):
    def setUp(self):
        self.visit = pd.DataFrame([dict(week=4,label="one",record="x",share=.25,arm="move",
            station="b",target="b",original="a",stock=50,inbound=0,value=1.,sales=5,
            outcome="declined",won=0)])

    def test_refusal_and_hold_spend_the_visit(self):
        hold = self.visit.assign(record="y",arm="hold",station="a")
        self.assertEqual(len(check_calendar(hold,"one",False)),1)
        with self.assertRaises(ValueError):
            check_calendar(pd.concat([hold,self.visit]),"one",False)

    def test_reference_retains_station(self):
        ref = self.visit.assign(arm="reference",station="a")
        self.assertEqual(len(check_calendar(ref,"one",True)),1)
        with self.assertRaises(ValueError):
            check_calendar(ref.assign(station="b"),"one",True)

    def test_invalid_allocations(self):
        for change in [dict(label="two"),dict(share=0),dict(stock=0),dict(inbound=10),
                       dict(station="a"),dict(won=1),dict(value=0)]:
            with self.subTest(change=change), self.assertRaises(ValueError):
                check_calendar(self.visit.assign(**change),"one",False)

    def test_multiple_labels(self):
        other = self.visit.assign(label="two",record="y")
        self.assertEqual(len(check_calendar(pd.concat([self.visit,other]),"all",False)),2)
