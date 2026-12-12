#!/usr/bin/env bash
# Starts a published Studio build and checks it is still running after a few seconds.
# Usage: smoke-start.sh <executable> [seconds]
# On Linux without a display, run it under xvfb-run: xvfb-run -a smoke-start.sh <executable>
set -euo pipefail

exe="${1:?usage: smoke-start.sh <executable> [seconds]}"
seconds="${2:-15}"

if [[ ! -x "$exe" ]]; then
  echo "Not an executable file: $exe" >&2
  exit 1
fi

log="$(mktemp)"
trap 'rm -f "$log"' EXIT

"$exe" >"$log" 2>&1 &
pid=$!

for ((i = 1; i <= seconds; i++)); do
  sleep 1
  if ! kill -0 "$pid" 2>/dev/null; then
    status=0
    wait "$pid" || status=$?
    echo "The Studio exited within ${i}s with status $status. Its output:" >&2
    cat "$log" >&2
    exit 1
  fi
done

# Stop it: TERM first, then KILL if it is still running after 5 seconds.
kill "$pid" 2>/dev/null || true
for ((i = 0; i < 5; i++)); do
  kill -0 "$pid" 2>/dev/null || break
  sleep 1
done
if kill -0 "$pid" 2>/dev/null; then
  echo "The Studio ignored TERM, so it was killed." >&2
  kill -9 "$pid" 2>/dev/null || true
fi
wait "$pid" 2>/dev/null || true

echo "The Studio was still running after ${seconds}s. The end of its output:"
tail -n 20 "$log"
