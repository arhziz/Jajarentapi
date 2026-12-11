"""Native release ordering and rollback using isolated fake server commands."""
import hashlib
import importlib.util
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import unittest

DEPLOY = Path(__file__).resolve().parents[1]
SHA = 'a' * 40
MOCK = r'''#!/usr/bin/env python3
import os, sys
from pathlib import Path
root = Path(os.environ['MOCK_ROOT'])
name, args = Path(sys.argv[0]).name, sys.argv[1:]
with (root/'calls').open('a') as f:
    f.write(name + ' ' + ' '.join(args) + '\n')
mode = os.environ.get('TEST_MODE', '')
if name == 'dotnet':
    if mode == 'reject-inherited-lock' and args[0] != '--list-sdks':
        try: os.fstat(9)
        except OSError: pass
        else: sys.exit(90)
    if args == ['--list-sdks']: print('10.0.404 [/usr/share/dotnet/sdk]')
    elif args[0] == 'restore' and mode == 'build-fails': sys.exit(1)
    elif args[0] == 'publish':
        out = Path(args[args.index('--output') + 1]); out.mkdir()
        (out/'JajaRent.Api.dll').touch()
    elif '--migrate' in args and mode == 'migration-fails': sys.exit(1)
if name == 'pg_dump':
    if mode == 'backup-fails': sys.exit(1)
    for arg in args:
        if arg.startswith('--file='): Path(arg.split('=', 1)[1]).write_text('test-backup')
if name == 'pg_restore' and mode == 'invalid-backup': sys.exit(1)
if name == 'curl' and mode == 'health-fails' and (root/'deployment/current').resolve().name == 'new': sys.exit(22)
if name == 'curl':
    if mode == 'gateway-placeholder' and (root/'deployment/current').resolve().name == 'new': print('{"status":"online"}')
    else: print('Healthy')
if name == 'sudo':
    if mode == 'restart-fails' and (root/'deployment/current').resolve().name == 'new': sys.exit(1)
if name == 'mv': os.replace(args[-2], args[-1])
if name == 'readlink': print(Path(args[-1]).resolve())
'''


class ReleaseTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.root = Path(self.temp.name).resolve()
        self.deployment = self.root/'deployment'
        self.release = self.deployment/'releases/new'
        deploy = self.release/'backend/deploy'
        deploy.mkdir(parents=True)
        for name in ['release.sh', 'run-with-env.py', 'migrations.sql']:
            shutil.copy2(DEPLOY/name, deploy/name)
        self.previous = self.deployment/'releases/old'
        (self.previous/'publish').mkdir(parents=True)
        (self.deployment/'current').symlink_to(self.previous)
        tools = self.root/'tools'
        tools.mkdir()
        for name in ['dotnet', 'pg_dump', 'pg_restore', 'curl', 'flock', 'sleep', 'systemctl', 'sudo', 'mv', 'readlink']:
            path = tools/name
            path.write_text(MOCK)
            path.chmod(0o755)
        (self.root/'keys').mkdir()
        for name in ['api.env', 'migration.env']:
            (self.root/name).write_text('ConnectionStrings__Database=Host=test;Database=test\n')
        config = self.root/'deploy.env'
        config.write_text('\n'.join([
            'PGSERVICE=test', 'PGSERVICEFILE=/test/service', 'PGPASSFILE=/test/pgpass',
            f'BACKUP_DIR={self.root}/backups', 'API_ORIGIN=https://api.example.test',
            'LOCAL_HEALTH_URL=http://127.0.0.1:8080/health/ready',
            f'JAJARENT_API_ENV={self.root}/api.env', f'JAJARENT_MIGRATION_ENV={self.root}/migration.env',
            f'DATA_PROTECTION_PATH={self.root}/keys',
        ]))
        self.env = dict(os.environ, PATH=str(tools)+os.pathsep+os.environ['PATH'],
            MOCK_ROOT=str(self.root), RELEASE_SHA=SHA, DEPLOY_ROOT=str(self.deployment),
            DEPLOY_CONFIG=str(config),
            EXPECTED_MIGRATIONS_SHA256=hashlib.sha256((deploy/'migrations.sql').read_bytes()).hexdigest())

    def tearDown(self): self.temp.cleanup()

    def run_release(self, mode=''):
        return subprocess.run(['bash', 'backend/deploy/release.sh'], cwd=self.release,
            env=dict(self.env, TEST_MODE=mode), text=True, capture_output=True)

    def calls(self): return (self.root/'calls').read_text()

    def assert_previous(self): self.assertEqual(self.previous, (self.deployment/'current').resolve())

    def test_build_backup_migration_activation_and_health_order(self):
        result = self.run_release()
        self.assertEqual(0, result.returncode, result.stderr)
        calls = self.calls()
        self.assertLess(calls.index('dotnet publish'), calls.index('pg_dump'))
        self.assertLess(calls.index('pg_dump'), calls.index('pg_restore'))
        self.assertLess(calls.index('pg_restore'), calls.index('--migrate'))
        self.assertLess(calls.index('--migrate'), calls.index('systemctl restart'))
        self.assertLess(calls.index('systemctl restart'), calls.index('curl'))
        self.assertEqual(SHA, (self.deployment/'current-commit.txt').read_text().strip())
        self.assertEqual(self.release, (self.deployment/'current').resolve())

    def test_runtime_environment_is_also_used_for_migrations_by_default(self):
        config = Path(self.env['DEPLOY_CONFIG'])
        config.write_text('\n'.join(line for line in config.read_text().splitlines()
                                    if not line.startswith('JAJARENT_MIGRATION_ENV=')))
        (self.root/'migration.env').unlink()
        result = self.run_release()
        self.assertEqual(0, result.returncode, result.stderr)

    def test_optional_deployment_configuration_file_is_not_required(self):
        config = Path(self.env['DEPLOY_CONFIG'])
        self.env.update(line.split('=', 1) for line in config.read_text().splitlines())
        config.unlink()
        result = self.run_release()
        self.assertEqual(0, result.returncode, result.stderr)

    def test_build_workers_do_not_inherit_the_deployment_lock(self):
        result = self.run_release('reject-inherited-lock')
        self.assertEqual(0, result.returncode, result.stderr)

    def test_build_failure_does_not_touch_database_or_service(self):
        self.assertNotEqual(0, self.run_release('build-fails').returncode)
        self.assertNotIn('pg_dump', self.calls())
        self.assertNotIn('systemctl restart', self.calls())
        self.assert_previous()

    def test_backup_failures_prevent_migration_and_activation(self):
        for mode in ['backup-fails', 'invalid-backup']:
            with self.subTest(mode=mode):
                if (self.release/'publish').exists(): shutil.rmtree(self.release/'publish')
                self.assertNotEqual(0, self.run_release(mode).returncode)
                self.assertNotIn('--migrate', self.calls())
                self.assertNotIn('systemctl restart', self.calls())
                self.assert_previous()

    def test_migration_failure_preserves_existing_api(self):
        self.assertNotEqual(0, self.run_release('migration-fails').returncode)
        self.assertNotIn('systemctl restart', self.calls())
        self.assert_previous()

    def test_failed_health_restores_previous_release_and_returns_failure(self):
        result = self.run_release('health-fails')
        self.assertNotEqual(0, result.returncode)
        self.assertIn('Previous API release restored', result.stderr)
        self.assert_previous()
        self.assertFalse((self.deployment/'current-commit.txt').exists())
        self.assertTrue(list((self.root/'backups').glob('*.dump')))

    def test_gateway_placeholder_cannot_pass_readiness(self):
        result = self.run_release('gateway-placeholder')
        self.assertNotEqual(0, result.returncode)
        self.assert_previous()

    def test_failed_restart_restores_previous_release(self):
        result = self.run_release('restart-fails')
        self.assertNotEqual(0, result.returncode)
        self.assertIn('Previous API release restored', result.stderr)
        self.assert_previous()

    def test_first_release_failure_does_not_claim_rollback(self):
        (self.deployment/'current').unlink()
        result = self.run_release('health-fails')
        self.assertNotEqual(0, result.returncode)
        self.assertIn('no previous API release', result.stderr)
        self.assertFalse((self.deployment/'current-commit.txt').exists())

    def test_unreviewed_sql_rejected_before_server_commands(self):
        self.env['EXPECTED_MIGRATIONS_SHA256'] = '0' * 64
        result = self.run_release()
        self.assertNotEqual(0, result.returncode)
        self.assertIn('checksum mismatch', result.stderr)
        self.assertFalse((self.root/'calls').exists())

    def test_existing_directory_is_preserved(self):
        (self.deployment/'current').unlink()
        (self.deployment/'current').mkdir()
        sentinel = self.deployment/'current/existing-website'
        sentinel.touch()
        self.assertNotEqual(0, self.run_release().returncode)
        self.assertTrue(sentinel.exists())
        self.assertNotIn('dotnet restore', self.calls())

    def test_environment_values_are_data_not_shell_commands(self):
        spec = importlib.util.spec_from_file_location('run_env', DEPLOY/'run-with-env.py')
        module = importlib.util.module_from_spec(spec)
        spec.loader.exec_module(module)
        config = self.root/'literal.env'
        value = f'Host=db;Password=$(touch {self.root}/executed);Other=`whoami`'
        config.write_text(f'ConnectionStrings__Database="{value}"\n')
        self.assertEqual(value, module.load(config)['ConnectionStrings__Database'])
        self.assertFalse((self.root/'executed').exists())


if __name__ == '__main__': unittest.main()
