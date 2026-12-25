#!/usr/bin/env bash
# Measures how much of the game's code the EditMode tests run. Unity's coverage package is added for this run only.
# Report: TestResults/coverage/Report/index.html. Exit codes as in tools/run-tests.sh.
set -uo pipefail
cd "$(dirname "$0")/.."
VERSION=1.3.0 # com.unity.testtools.codecoverage, Unity Companion License
KEEP=$(mktemp -d)
cp Packages/manifest.json Packages/packages-lock.json "$KEEP/"
OPTIONS=ProjectSettings/Packages/com.unity.testtools.codecoverage # written by the package
trap 'cp "$KEEP"/*.json Packages/; rm -rf "$KEEP" "$OPTIONS"' EXIT
sed -i.bak "s/\"dependencies\": {/&\n    \"com.unity.testtools.codecoverage\": \"$VERSION\",/" Packages/manifest.json && rm Packages/manifest.json.bak
rm -rf TestResults/coverage
CODE="+FlyZone.Core,+FlyZone.Drone,+FlyZone.Hangar,+FlyZone.Missions,+FlyZone.UI"
tools/run-tests.sh EditMode -debugCodeOptimization -enableCodeCoverage -coverageResultsPath "$PWD/TestResults/coverage" \
  -coverageOptions "generateHtmlReport;assemblyFilters:$CODE"
code=$?
SUMMARY=TestResults/coverage/Report/Summary.xml
[[ -f "$SUMMARY" ]] && grep -oE '<(Coveredlines|Coverablelines|Linecoverage)>[^<]*' "$SUMMARY" | tr -d '<' | tr '>' ' '
exit $code
