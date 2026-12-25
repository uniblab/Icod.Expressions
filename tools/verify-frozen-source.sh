#!/bin/sh
set -eu

cd "$(dirname "$0")/.."

pwsh -NoLogo -NoProfile -File tools/VerifySourceManifest.ps1
