import unittest
from unittest.mock import patch

import pandas as pd

from promotion30_isolation import delivery_counts, first_change, first_year, format_bridge, paired


class IsolationTests(unittest.TestCase):
    def test_only_issues_before_original_expiry_count_as_rescues(self):
        slots = pd.DataFrame(dict(termRisk=[True, True, True, False], expires=[8]*4,
                                  masterWeek=[6, 7, None, 5],
                                  issueWeek=[7, 8, None, 6], rights=[False, False, True, False]))
        slots["issued"] = slots.issueWeek.notna()
        self.assertEqual(delivery_counts(slots), dict(bookings=4, issuedSlots=3, unavailable=1,
                         termRisk=3, riskIssued=2, riskUnavailable=1, riskReadyInTime=1, riskBeforeExpiry=1))

    def test_volume_and_yield_reconcile(self):
        # Orders rise but a lower yield more than offsets the extra units.
        volume, price = format_bridge(100, 300, 120, 240)
        self.assertEqual((volume, price), (50, -110))
        self.assertEqual(format_bridge(120, 240, 100, 300), (-volume, -price))
        with self.assertRaises(ValueError):
            format_bridge(0, 0, 1, 5)

    def test_incremental_hearing_uses_link_reference(self):
        link = dict(seed=1, arm="link", AlbumUnits=10, SingleUnits=10, AlbumNet=20, SingleNet=10, net=34)
        hear = dict(link, arm="hear", SingleNet=12, AlbumNet=18, net=35)
        diff = paired(link, hear)
        self.assertEqual((diff["reference"], diff["SingleNet"], diff["otherNet"]), ("link", 2, 1))
        with self.assertRaises(ValueError):
            paired(link, dict(hear, seed=2))

    def test_first_change(self):
        x = pd.Series([3,4,5], index=[1,2,3])
        self.assertIsNone(first_change(x, x))
        self.assertEqual(first_change(x, x.replace(4, 8)), 2)

    @patch("promotion30_isolation.source")
    def test_first_year_includes_signing_week_and_excludes_later_labels(self, source):
        source.side_effect = [
            pd.DataFrame(dict(eventType="signing", week=[54,54,54,55], labelTier="Major",
                              artistId=list("abcd"), labelId="firm")),
            pd.DataFrame(dict(recordId=["lp"], artistId=["c"]))]
        projects = pd.DataFrame(dict(terminalState=["Released"], currentLabelId=["firm"],
                                     albumRecordId=["lp"], dropWeek=[105]))
        singles = pd.DataFrame(dict(labelId=["firm","firm","other","firm"], artistId=list("abbc"),
                                    week=[54,53,60,106]))
        acts, _ = first_year("test", projects, singles)
        self.assertEqual(acts.single.tolist(), [True,False,False])
        self.assertEqual(acts.lp.tolist(), [False,False,True])
