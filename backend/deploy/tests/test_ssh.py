"""Verify encrypted-key automation with an ephemeral test key and no network."""
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import unittest

DEPLOY = Path(__file__).resolve().parents[1]
SHA = 'a' * 40
MOCK = r'''#!/usr/bin/env python3
import json, os, subprocess, sys
from pathlib import Path
root = Path(os.environ['MOCK_ROOT'])
args = sys.argv[1:]
if Path(sys.argv[0]).name == 'git':
    if args[-1] == '--show-toplevel': print(root)
    elif args[-1] == 'HEAD': print(os.environ['GITHUB_SHA'])
    else: print('test archive')
else:
    assert 'SSH_KEY_PASSPHRASE' not in os.environ
    assert 'SSH_PRIVATE_KEY' not in os.environ
    subprocess.run(['ssh-add', '-l'], check=True, stdout=subprocess.DEVNULL)
    key = args[args.index('-i') + 1]
    assert Path(key).exists()
    with (root/'calls').open('a') as log:
        log.write(json.dumps({'key': key, 'socket': os.environ['SSH_AUTH_SOCK']}) + '\n')
    if 'tar -xzf' in args[-1]: sys.stdin.read()
'''


class SshTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.root = Path(self.temp.name).resolve()
        self.deploy = self.root/'backend/deploy'
        self.deploy.mkdir(parents=True)
        for name in ['deploy-over-ssh.sh', 'migrations.sql']:
            shutil.copy2(DEPLOY/name, self.deploy/name)
        self.key = self.root/'test-key'
        subprocess.run(['ssh-keygen', '-q', '-t', 'ed25519', '-N', 'test-only-passphrase',
                        '-f', str(self.key)], check=True)
        mocks = self.root/'tools'
        mocks.mkdir()
        for name in ['git', 'ssh']:
            path = mocks/name
            path.write_text(MOCK)
            path.chmod(0o755)
        self.env = dict(os.environ, PATH=str(mocks)+os.pathsep+os.environ['PATH'],
            MOCK_ROOT=str(self.root), SSH_HOST='server.example.test', SSH_USER='test', SSH_PORT='22',
            SSH_PRIVATE_KEY=self.key.read_text(), SSH_KEY_PASSPHRASE='test-only-passphrase',
            SSH_KNOWN_HOSTS='test-known-host-placeholder', DEPLOY_PATH='/var/test-api',
            APPROVED_MIGRATIONS_SHA256=hashlib.sha256((self.deploy/'migrations.sql').read_bytes()).hexdigest(),
            GITHUB_SHA=SHA, GITHUB_RUN_ID='1', GITHUB_RUN_ATTEMPT='1')

    def tearDown(self): self.temp.cleanup()

    def run_deploy(self):
        return subprocess.run(['bash', str(self.deploy/'deploy-over-ssh.sh')], env=self.env,
                              input='', text=True, capture_output=True, timeout=20)

    def test_encrypted_key_unlocked_without_secret_forwarding_and_cleaned_up(self):
        result = self.run_deploy()
        self.assertEqual(0, result.returncode, result.stderr)
        calls = [json.loads(line) for line in (self.root/'calls').read_text().splitlines()]
        self.assertEqual(2, len(calls))
        for call in calls:
            self.assertFalse(Path(call['key']).exists())
            self.assertFalse(Path(call['socket']).exists())
        self.assertNotIn('test-only-passphrase', result.stdout + result.stderr)

    def test_agent_start_failure_is_reported(self):
        agent = self.root/'tools/ssh-agent'
        agent.write_text('#!/bin/sh\nexit 1\n')
        agent.chmod(0o755)
        self.assertNotEqual(0, self.run_deploy().returncode)
        self.assertFalse((self.root/'calls').exists())

    def test_wrong_passphrase_prevents_source_transfer(self):
        self.env['SSH_KEY_PASSPHRASE'] = 'incorrect-test-value'
        result = self.run_deploy()
        self.assertNotEqual(0, result.returncode)
        self.assertFalse((self.root/'calls').exists())
        self.assertNotIn('incorrect-test-value', result.stdout + result.stderr)


if __name__ == '__main__': unittest.main()
