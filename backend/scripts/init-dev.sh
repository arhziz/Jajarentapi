#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
python3 - <<'PYTHON'
from pathlib import Path
import secrets,os
p=Path('.env')
if p.exists():
    raise SystemExit('.env already exists; no settings were changed.')
s=Path('.env.example').read_text()
s=s.replace('CHANGE_ME_RANDOM_SECRET_AT_LEAST_32_BYTES',secrets.token_urlsafe(48))
s=s.replace('CHANGE_ME',secrets.token_hex(24))
fd=os.open(p,os.O_WRONLY|os.O_CREAT|os.O_EXCL,0o600)
with os.fdopen(fd,'w') as f:f.write(s)
print('Created .env with random local secrets. No credentials printed.')
PYTHON
