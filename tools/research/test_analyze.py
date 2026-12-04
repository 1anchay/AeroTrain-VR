from pathlib import Path
import tempfile
import unittest

from analyze import effect, load, power_assumption, weighted_kappa


class AnalysisTests(unittest.TestCase):
    def test_synthetic_and_qa_are_excluded_from_real(self):
        path = Path(__file__).with_name("synthetic-example.csv")
        rows, audit = load(path, "adaptive-demo-1", False)
        self.assertEqual(len(rows), 0)
        self.assertEqual(len(audit), 5)
        rows, audit = load(path, "adaptive-demo-1", True)
        self.assertEqual(len(rows), 4)
        self.assertEqual(len(audit), 1)
        with tempfile.TemporaryDirectory() as folder:
            duplicate = Path(folder) / "duplicate.csv"
            content = path.read_text()
            duplicate.write_text(content + content.splitlines()[1] + "\n")
            rows, audit = load(duplicate, "adaptive-demo-1", True)
            self.assertEqual(len(rows), 3)
            self.assertEqual(len(audit), 3)

    def test_effect_power_and_agreement(self):
        self.assertEqual(effect([1, 1], [0, 0], 4)["bootstrap_ci_95"], [-1, -1])
        self.assertIsNone(effect([1], [0], 4))
        self.assertGreater(power_assumption(.3, .8, .05, .1), power_assumption(.5, .8, .05, .1))
        self.assertEqual(weighted_kappa([0, 1, 2], [0, 1, 2], 3), 1)
        self.assertIsNone(weighted_kappa([1, 1], [1, 1], 3))


if __name__ == "__main__":
    unittest.main()
