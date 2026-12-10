import io
import json
from pathlib import Path
import runpy
import tempfile
import unittest
from unittest.mock import patch
from urllib.error import HTTPError

SCRIPT = Path(__file__).with_name('seed_matches.py')


class SeederTests(unittest.TestCase):
    def run_replay(self, error=None, replay=None, delay='45'):
        with tempfile.TemporaryDirectory() as name:
            state = Path(name) / 'state.json'
            original = {'current': 'LA1_123', 'seen': ['LA1_123'], 'players': [], 'pool': [], 'platform': 'la1', 'base': 'http://localhost:9999'}
            state.write_text(json.dumps(original))
            queue = Path(name) / 'replay.json'
            queue.write_text(json.dumps(replay if replay is not None else ['LA1_123', 'LA1_123']))
            response = io.BytesIO(json.dumps({'teams': [{'participants': [{'puuid': 'synthetic-' + str(i)} for i in range(10)]}]}).encode())
            argv = [str(SCRIPT), '--base-url', original['base'], '--target', '1', '--state', str(state), '--replay-file', str(queue), '--delay', delay]
            with patch('sys.argv', argv), patch('urllib.request.urlopen', return_value=response, side_effect=error) as request, patch('time.sleep') as sleep:
                if error or replay is not None or delay != '45':
                    with self.assertRaises(SystemExit):
                        runpy.run_path(str(SCRIPT), run_name='__main__')
                else:
                    runpy.run_path(str(SCRIPT), run_name='__main__')
                return original, json.loads(state.read_text()), request, sleep

    def test_replays_once_before_discovery_and_keeps_checkpoint_and_delay(self):
        original, final, request, sleep = self.run_replay()
        self.assertEqual(64, len(final.pop('replayBatch')))
        self.assertEqual({**original, 'replay': []}, final)
        self.assertEqual(1, request.call_count)
        self.assertIn('/api/v1/matches/LA1_123?', request.call_args.args[0].full_url)
        sleep.assert_called_once_with(45)

    def test_restarting_same_replay_batch_keeps_completed_progress(self):
        with tempfile.TemporaryDirectory() as name:
            state = Path(name) / 'state.json'
            state.write_text(json.dumps({'current': 'LA1_123', 'seen': ['LA1_123'], 'players': [], 'pool': [], 'platform': 'la1', 'base': 'http://localhost:9999'}))
            queue = Path(name) / 'replay.json'
            queue.write_text(json.dumps(['LA1_123']))
            argv = [str(SCRIPT), '--base-url', 'http://localhost:9999', '--target', '1', '--state', str(state), '--replay-file', str(queue)]
            response = io.BytesIO(json.dumps({'teams': [{'participants': [{'puuid': 'synthetic-' + str(i)} for i in range(10)]}]}).encode())
            with patch('sys.argv', argv), patch('urllib.request.urlopen', return_value=response) as request, patch('time.sleep'):
                runpy.run_path(str(SCRIPT), run_name='__main__')
                runpy.run_path(str(SCRIPT), run_name='__main__')
                self.assertEqual(1, request.call_count)
                self.assertEqual([], json.loads(state.read_text())['replay'])

    def test_authorization_failure_retains_replay_without_bypassing_error(self):
        _, final, request, sleep = self.run_replay(error=HTTPError('http://localhost', 403, 'Forbidden', {}, None))
        self.assertEqual(['LA1_123'], final['replay'])
        self.assertEqual(1, request.call_count)
        sleep.assert_not_called()

    def test_cannot_replay_another_platform_or_unseen_id(self):
        self.run_replay(replay=['NA1_123'])
        self.run_replay(replay=['LA1_456'])

    def test_cannot_reduce_delay(self):
        self.run_replay(delay='44')


if __name__ == '__main__':
    unittest.main()
