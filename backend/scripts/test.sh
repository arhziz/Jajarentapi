#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
: "${JAJARENT_TEST_DATABASE:?Supply a PostgreSQL administrative connection to an isolated test server; tests create/drop their own random databases}"
dotnet restore JajaRent.slnx --locked-mode
dotnet test JajaRent.slnx -c Release --no-restore --logger trx
