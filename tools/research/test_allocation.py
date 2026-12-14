from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch

from allocation import AllocationLedger


class AllocationTests(unittest.TestCase):
    def test_authority_is_required_before_creating_storage(self):
        with tempfile.TemporaryDirectory() as folder:
            path = Path(folder) / "assignments.db"
            with self.assertRaises(PermissionError):
                AllocationLedger(path, "digest", "invalid-scope")
            self.assertFalse(path.exists())

    def test_fixture_assignment_is_idempotent_and_deviation_is_separate(self):
        with tempfile.TemporaryDirectory() as folder, patch("allocation.TRUSTED_SCOPES", {("fixture", "desktop")}):
            path = Path(folder) / "assignments.db"
            ledger = AllocationLedger(path, "fixture", "desktop")
            first = ledger.assign("fixture-p", "fixture-consent")
            self.assertEqual(first, AllocationLedger(path, "fixture", "desktop").assign("fixture-p", "fixture-consent"))
            with self.assertRaises(ValueError):
                ledger.assign("fixture-p", "different-consent")
            self.assertNotEqual(ledger.record_deviation("fixture-p", "technical_stop"),
                                ledger.record_deviation("fixture-p", "technical_stop"))
