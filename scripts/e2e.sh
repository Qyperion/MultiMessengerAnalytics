#!/usr/bin/env bash
# Browser tests: builds the solution (the host runs from its own build), then runs tests/E2ETests with E2E=1.
# Usage: scripts/e2e.sh                          -> every browser test
#        scripts/e2e.sh ClassName [Class2 ...]   -> filtered; accepts FQN or bare class name
# Environment: E2E_BROWSER_CHANNEL=chrome|chromium (default chrome, the installed one), E2E_HEADED=1 to watch.
# Exit code mirrors dotnet test. On failure prints the failed assertions and where each failed test left its
# Playwright trace and page.
set -uo pipefail
cd "$(dirname "$0")/.."

proj=tests/E2ETests/E2ETests.csproj
bin=tests/E2ETests/bin/Debug/net11.0
results=$bin/TestResults/e2e

scripts/build.sh || exit $?

. scripts/resolve-class.sh

filter_args=()
for c in "$@"; do
    fqn=$(resolve_class tests/E2ETests "$c")
    [ "$fqn" != "$c" ] && echo "resolved: $c -> $fqn"
    filter_args+=(--filter-class "$fqn")
done

mkdir -p "$results"
started=$(mktemp)
trap 'rm -f "$started"' EXIT

export E2E=1 E2E_CONFIGURATION=Debug
if [ ${#filter_args[@]} -gt 0 ]; then
    output=$(dotnet test --project "$proj" --no-build 2>&1 -- "${filter_args[@]}")
else
    output=$(dotnet test --project "$proj" --no-build 2>&1)
fi
code=$?

if [ $code -eq 0 ]; then
    printf '%s\n' "$output" | grep -E 'Test run summary|total: |succeeded: |skipped: |duration: ' | sed 's/^ *//'
    exit 0
fi

if [ $code -eq 8 ]; then
    echo "NO TESTS MATCHED the filter - check the class name(s): $*"
    exit $code
fi

echo "E2E FAILED (exit $code)"
printf '%s\n' "$output" | grep -vE '^\s+at (System|Xunit|Microsoft)\.' | tail -60
traces=$(find "$results" -name trace.zip -newer "$started" 2>/dev/null)
if [ -n "$traces" ]; then
    echo
    echo "Traces of the failed tests (page.png beside each):"
    printf '%s\n' "$traces" | sed 's/^/  /'
    echo "Open one with: pwsh $bin/playwright.ps1 show-trace <trace.zip>"
fi
host_log=$(ls -t "$results"/host-*.log 2>/dev/null | head -1)
[ -n "$host_log" ] && echo "Host output: $host_log"
exit $code
