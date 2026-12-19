import unittest
import pandas as pd
from promotion30_mechanisms import choice_sets, policy


class RoutingTests(unittest.TestCase):
    def setUp(self):
        self.routes = pd.DataFrame([
            ("a","s-00",False,1.,False,True),
            ("a","s-01",True,.9,True,False),
            ("a","s-02",True,.9,False,True),
            ("a","s-03",True,.8,False,False),
            ("b","s-00",False,1.,True,True)],
            columns=["record","station","recent","fit","selected","won"]).assign(
                seed=1,week=4,format="FullService",reason="eligible",reach=.1)

    def test_hierarchy(self):
        pools = choice_sets(self.routes)
        self.assertEqual(set(pools["equal top"].query("record=='a'").station),{"s-01","s-02"})
        self.assertEqual(len(pools["recent pool"]),4)
        self.assertEqual(len(pools["actual"]),2)

    def test_one_weight_per_visit(self):
        tied = policy(choice_sets(self.routes)["equal top"])
        self.assertEqual(tied.won.sum(),1.5)
        self.assertEqual(tied.won.mean(),.75)

    def test_wrong_tie_selection(self):
        self.routes.loc[[1,2],"selected"] = [False,True]
        with self.assertRaisesRegex(ValueError,"first exact tie"):
            choice_sets(self.routes)

    def test_duplicate_station(self):
        with self.assertRaisesRegex(ValueError,"Invalid choice set"):
            choice_sets(pd.concat([self.routes,self.routes.iloc[[0]]]))
