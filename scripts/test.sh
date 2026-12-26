#!/usr/bin/env bash
# Canonical unit-test run with readable failure output.
# Usage: scripts/test.sh                          -> full suite
#        scripts/test.sh ClassName [Class2 ...]   -> filtered; accepts FQN or bare class name
# Exit code mirrors dotnet test. On failure prints the end of the run: the failed
# assertions, or the message of a crashed test process, without runtime stack frames.
set -uo pipefail
cd "$(dirname "$0")/.."

proj=tests/UnitTests/UnitTests.csproj

scripts/build.sh "$proj" || exit $?

. scripts/resolve-class.sh

filter_args=()
for c in "$@"; do
    fqn=$(resolve_class tests/UnitTests "$c")
    [ "$fqn" != "$c" ] && echo "resolved: $c -> $fqn"
    # "+*" also takes the classes nested in it: a static class may group a matrix of test classes.
    filter_args+=(--filter-class "$fqn" --filter-class "$fqn+*")
done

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

# 8 is MTP's "zero tests ran"; a crashed test process also reports total 0, with its own exit code.
if [ $code -eq 8 ]; then
    echo "NO TESTS MATCHED the filter - check the class name(s): $*"
    exit $code
fi

echo "TESTS FAILED (exit $code)"
# A crash prints a stack of some hundred runtime frames after its message; the test's own frames stay.
printf '%s\n' "$output" | grep -vE '^\s+at (System|Xunit|Microsoft)\.' | tail -60
exit $code
