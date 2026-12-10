from datetime import datetime, timezone, timedelta
import json
from pathlib import Path
import tempfile
import unittest
from recover_quota_deferrals import is_quota_deferral, recover


class RecoveryTests(unittest.TestCase):
    def setUp(self):
        self.now = datetime.now(timezone.utc)
        self.job = {'CreatedAt': (self.now - timedelta(hours=1)).isoformat(), 'Attempts': 0,
                    'NextAttemptAt': (self.now + timedelta(days=1)).replace(hour=0, minute=0, second=1, microsecond=0).isoformat(),
                    'Snapshot': {'MatchId': 'QA-synthetic'}}

    def test_only_recovers_future_quota_signature_within_retention(self):
        self.assertTrue(is_quota_deferral(self.job, self.now, 30))
        for changes in [{'Attempts': 4}, {'NextAttemptAt': '9999-12-31T23:59:59+00:00'},
                        {'NextAttemptAt': (self.now + timedelta(minutes=5)).isoformat()},
                        {'CreatedAt': (self.now - timedelta(days=31)).isoformat()},
                        {'NextAttemptAt': 'invalid'}, {'CreatedAt': '2026-01-01T01:00:00'}]:
            self.assertFalse(is_quota_deferral({**self.job, **changes}, self.now, 30))

    def test_dry_run_atomic_apply_preserves_snapshot_attempts_and_other_parks(self):
        with tempfile.TemporaryDirectory() as name:
            path = Path(name) / 'job.json'
            path.write_text(json.dumps(self.job))
            parked = {**self.job, 'Attempts': 4}
            other = Path(name) / 'parked.json'
            other.write_text(json.dumps(parked))
            self.assertEqual(1, recover(Path(name), 30))
            self.assertEqual(self.job, json.loads(path.read_text()))
            self.assertEqual(1, recover(Path(name), 30, True))
            recovered = json.loads(path.read_text())
            self.assertNotEqual(self.job['NextAttemptAt'], recovered['NextAttemptAt'])
            recovered['NextAttemptAt'] = self.job['NextAttemptAt']
            self.assertEqual(self.job, recovered)
            self.assertEqual(parked, json.loads(other.read_text()))
            self.assertEqual(0, recover(Path(name), 30, True))


if __name__ == '__main__':
    unittest.main()
