import unittest

from expert_agreement import demo_records, measure


class AgreementTests(unittest.TestCase):
    def test_demo_matrix_and_bootstrap_are_reproducible(self):
        records = list(demo_records())
        result = measure(records, ("demo-a", "demo-b"), 0)
        self.assertEqual(result, measure(reversed(records), ("demo-a", "demo-b"), 0))
        self.assertEqual(result["pairs"], 24)
        self.assertAlmostEqual(result["exact_agreement"], 19 / 24)
        self.assertIsNotNone(result["bootstrap_ci_95"])

    def test_missing_duplicate_and_incompatible_are_excluded(self):
        first, second = list(demo_records())[:2]
        for rows, reason in (
            ([first], "missing counterpart"),
            ([first, second, ("new", dict(first[1]))], "ambiguous or duplicate rating"),
            ([first, (second[0], dict(second[1], instruction="unsupported"))], "missing or incompatible data"),
            ([first, (second[0], dict(second[1], possible_unblinding=True))], "cannot rate or potentially unblinded"),
        ):
            with self.subTest(reason=reason):
                result = measure(rows, ("demo-a", "demo-b"), 0)
                self.assertEqual(result["pairs"], 0)
                self.assertEqual(result["exclusions"][reason], 1 if "duplicate" not in reason else 2)
                self.assertIsNone(result["weighted_kappa"])
                self.assertIsNone(result["exact_agreement"])
