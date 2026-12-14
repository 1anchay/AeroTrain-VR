"""Curator-side allocation ledger. The Phase 11 release has no trusted protocols."""
from datetime import datetime, timezone
from pathlib import Path
import re
import secrets
import sqlite3
import uuid


# A controlled curator deployment needs an independently reviewed digest and
# its matching enrollment scope here. JSON input cannot supply this authority.
TRUSTED_SCOPES = frozenset()
IDENTIFIER = re.compile(r"[A-Za-z0-9_][A-Za-z0-9_-]{2,79}\Z")


class AllocationLedger:
    def __init__(self, path: Path, protocol_digest: str, scope: str):
        if (protocol_digest, scope) not in TRUSTED_SCOPES:
            raise PermissionError("Allocation requires independent approval of this protocol and scope")
        self._path = path
        self._digest = protocol_digest
        self._scope = scope

    def connect(self):
        database = sqlite3.connect(self._path, timeout=10)
        database.execute("PRAGMA foreign_keys = ON")
        database.executescript("""
            CREATE TABLE IF NOT EXISTS assignment (
                protocol TEXT NOT NULL, participant TEXT NOT NULL, scope TEXT NOT NULL,
                condition TEXT NOT NULL CHECK (condition IN ('A', 'B')),
                consent_ref TEXT NOT NULL, allocated_utc TEXT NOT NULL,
                PRIMARY KEY (protocol, participant)
            );
            CREATE TABLE IF NOT EXISTS deviation (
                id TEXT PRIMARY KEY, protocol TEXT NOT NULL, participant TEXT NOT NULL,
                category TEXT NOT NULL, recorded_utc TEXT NOT NULL,
                FOREIGN KEY (protocol, participant) REFERENCES assignment(protocol, participant)
            );
        """)
        return database

    def assign(self, participant: str, verified_consent_ref: str):
        """Call only inside a curator service after verifying consent and eligibility."""
        if not IDENTIFIER.fullmatch(participant) or not IDENTIFIER.fullmatch(verified_consent_ref):
            raise ValueError("Expected pseudonymous participant and verified consent reference")
        database = self.connect()
        try:
            with database:
                database.execute("BEGIN IMMEDIATE")
                existing = database.execute(
                    "SELECT scope, condition, consent_ref FROM assignment WHERE protocol=? AND participant=?",
                    (self._digest, participant)).fetchone()
                if existing:
                    if existing[0] != self._scope or existing[2] != verified_consent_ref:
                        raise ValueError("Existing assignment requires a deviation record")
                    return existing[1]
                condition = secrets.choice(("A", "B"))
                database.execute("INSERT INTO assignment VALUES (?, ?, ?, ?, ?, ?)",
                                 (self._digest, participant, self._scope, condition, verified_consent_ref, utc()))
                return condition
        finally:
            database.close()

    def record_deviation(self, participant: str, category: str):
        if not IDENTIFIER.fullmatch(participant) or not IDENTIFIER.fullmatch(category):
            raise ValueError("Expected pseudonymous participant and controlled category")
        record = uuid.uuid4().hex
        database = self.connect()
        try:
            with database:
                database.execute(
                    "INSERT INTO deviation VALUES (?, ?, ?, ?, ?)",
                    (record, self._digest, participant, category, utc()))
        finally:
            database.close()
        return record


def utc():
    return datetime.now(timezone.utc).isoformat()
