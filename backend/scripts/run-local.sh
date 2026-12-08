#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
# Parse dotenv as data, not executable shell code (connection strings contain semicolons).
exec python3 - "$@" <<'PYTHON'
import os,sys
from pathlib import Path
for line in Path('.env').read_text().splitlines():
    if not line.strip() or line.lstrip().startswith('#'):continue
    key,value=line.split('=',1);os.environ[key]=value
os.execvp('dotnet',['dotnet','run','--project','src/JajaRent.Api','--',*sys.argv[1:]])
PYTHON
