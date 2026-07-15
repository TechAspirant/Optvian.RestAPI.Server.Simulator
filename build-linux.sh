#!/usr/bin/env bash
# Build a self-contained single-file Ubuntu (linux-x64) executable.
# Output: publish/linux-x64/optvian-simulator
set -euo pipefail
cd "$(dirname "$0")"

rm -rf publish/linux-x64
dotnet publish -c Release -r linux-x64 -o publish/linux-x64

chmod +x publish/linux-x64/optvian-simulator || true
echo
echo "Built: publish/linux-x64/optvian-simulator"
echo "Run:   ./publish/linux-x64/optvian-simulator --port 8080"
