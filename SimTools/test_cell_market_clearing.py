import unittest

import numpy as np

from cell_market_clearing import advantage, rate


class ClearingChecks(unittest.TestCase):
    def test_reclassifying_priority_preserves_orders_and_budget(self):
        # 100 serviceable orders, including 10 with priority. 30 total purchases.
        units, service, first = np.array([30]), np.array([100]), np.array([10])
        actual = rate(units, service, first)
        equal = rate(units, service, first * 0)
        np.testing.assert_allclose(actual, 20 / 90)
        np.testing.assert_allclose(equal, .30)
        net = advantage(np.array([18, 72]), np.array([10, 0]), actual, equal)
        np.testing.assert_allclose(net, [5.6, -5.6])
        partial = rate(units, service, first - 4)
        self.assertAlmostEqual(advantage(90, 4, actual, partial).item(), 0)

    def test_unconstrained_market(self):
        orders = np.array([100])
        actual = rate(orders, orders, np.array([10]))
        np.testing.assert_allclose(advantage(50, 10, actual, 1), 0)

    def test_invalid_priority(self):
        with self.assertRaises(ValueError):
            rate(np.array([10]), np.array([100]), np.array([11]))


if __name__ == "__main__":
    unittest.main()
