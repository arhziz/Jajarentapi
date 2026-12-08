"""Exercise deployment ordering and rollback without SSH, Docker or a real server."""
import hashlib
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import unittest

DEPLOY = Path(__file__).resolve().parents[1]
IMAGE = 'ghcr.io/arhziz/jajarentapi@sha256:' + 'a' * 64
PREVIOUS = 'ghcr.io/arhziz/jajarentapi@sha256:' + 'b' * 64
MOCK = r'''#!/usr/bin/env python3
import json, os, sys
from pathlib import Path
root = Path(os.environ['MOCK_ROOT'])
name = Path(sys.argv[0]).name
args = sys.argv[1:]
with (root/'calls').open('a') as f:
    f.write(name + ' ' + ' '.join(args) + '\n')
mode = os.environ.get('TEST_MODE', '')
if name == 'docker':
    if args[0] == 'inspect':
        print((root/'image').read_text())
    elif 'ps' in args:
        if (root/'image').read_text(): print('api-container')
    elif 'run' in args:
        if mode == 'migration-fails': sys.exit(1)
    elif 'up' in args:
        (root/'image').write_text(os.environ['JAJARENT_IMAGE'])
    sys.exit(0)
if name == 'pg_dump':
    if mode == 'backup-fails': sys.exit(1)
    for arg in args:
        if arg.startswith('--file='): Path(arg.split('=', 1)[1]).write_text('test-only-backup')
if name == 'curl' and mode == 'health-fails' and (root/'image').read_text() == os.environ['TEST_IMAGE']:
    sys.exit(22)
'''


class ReleaseTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.root = Path(self.temp.name)
        self.release = self.root/'release'
        self.release.mkdir()
        for name in ['release.sh', 'compose.production.yaml', 'migrations.sql']:
            shutil.copy2(DEPLOY/name, self.release/name)
        tools = self.root/'tools'
        tools.mkdir()
        for name in ['docker', 'pg_dump', 'pg_restore', 'curl', 'flock', 'sleep']:
            path = tools/name
            path.write_text(MOCK)
            path.chmod(0o755)
        (self.root/'image').write_text(PREVIOUS)
        config = self.root/'deploy.env'
        config.write_text('\n'.join([
            'PGSERVICE=test',
            'PGSERVICEFILE=/test/service',
            'PGPASSFILE=/test/pgpass',
            f'BACKUP_DIR={self.root}/backups',
            'API_ORIGIN=https://api.example.test',
            'LOCAL_HEALTH_URL=http://127.0.0.1:8080/health/ready',
        ]))
        self.env = dict(os.environ,
            PATH=str(tools)+os.pathsep+os.environ['PATH'],
            MOCK_ROOT=str(self.root), TEST_IMAGE=IMAGE,
            JAJARENT_IMAGE=IMAGE, DEPLOY_ROOT=str(self.root/'deployment'),
            DEPLOY_CONFIG=str(config),
            EXPECTED_MIGRATIONS_SHA256=hashlib.sha256((self.release/'migrations.sql').read_bytes()).hexdigest())

    def tearDown(self):
        self.temp.cleanup()

    def run_release(self, mode=''):
        return subprocess.run(['bash', 'release.sh'], cwd=self.release,
            env=dict(self.env, TEST_MODE=mode), text=True, capture_output=True)

    def calls(self):
        return (self.root/'calls').read_text()

    def test_backup_precedes_migrations_and_health_verifies_digest(self):
        result = self.run_release()
        self.assertEqual(0, result.returncode, result.stderr)
        calls = self.calls()
        self.assertLess(calls.index('pg_dump'), calls.index(' run '))
        self.assertLess(calls.index('pg_restore'), calls.index(' run '))
        self.assertLess(calls.index(' run '), calls.index(' up '))
        self.assertEqual(IMAGE, (self.root/'deployment/current-image.txt').read_text().strip())

    def test_backup_failure_prevents_migrations_and_rollout(self):
        self.assertNotEqual(0, self.run_release('backup-fails').returncode)
        self.assertNotIn(' run ', self.calls())
        self.assertNotIn(' up ', self.calls())
        self.assertEqual(PREVIOUS, (self.root/'image').read_text())

    def test_migration_failure_preserves_existing_api(self):
        self.assertNotEqual(0, self.run_release('migration-fails').returncode)
        self.assertNotIn(' up ', self.calls())
        self.assertEqual(PREVIOUS, (self.root/'image').read_text())

    def test_failed_health_restores_previous_image_and_returns_failure(self):
        result = self.run_release('health-fails')
        self.assertNotEqual(0, result.returncode)
        self.assertIn('Previous API image restored', result.stderr)
        self.assertEqual(PREVIOUS, (self.root/'image').read_text())
        self.assertFalse((self.root/'deployment/current-image.txt').exists())
        self.assertTrue(list((self.root/'backups').glob('*.dump')))

    def test_first_release_failure_does_not_claim_a_rollback(self):
        (self.root/'image').write_text('')
        result = self.run_release('health-fails')
        self.assertNotEqual(0, result.returncode)
        self.assertIn('no previous API image', result.stderr)
        self.assertFalse((self.root/'deployment/current-image.txt').exists())

    def test_unreviewed_sql_is_rejected_before_server_commands(self):
        self.env['EXPECTED_MIGRATIONS_SHA256'] = '0' * 64
        result = self.run_release()
        self.assertNotEqual(0, result.returncode)
        self.assertIn('checksum mismatch', result.stderr)
        self.assertFalse((self.root/'calls').exists())


if __name__ == '__main__':
    unittest.main()
