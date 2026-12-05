#!/usr/bin/env bash
# Runs review.cs against a fake OpenAI-compatible server in five modes.
# Needs python and a .NET SDK that supports file-based apps (10 or later).
set -u
cd "$(dirname "$0")/.."
port=18200
fail=0
for pair in ok:0 truncated:2 lowusage:2 length:3 error:4; do
  mode="${pair%%:*}"; want="${pair##*:}"
  python tests/fake_server.py $port "$mode" & pid=$!
  sleep 1
  REVIEW_ENDPOINT="http://127.0.0.1:$port/v1" dotnet run review.cs -- tests/sample.diff >/dev/null 2>tests/.stderr
  got=$?
  kill $pid 2>/dev/null; wait $pid 2>/dev/null
  if [ "$got" = "$want" ]; then echo "PASS $mode exit $got"; else echo "FAIL $mode exit $got, wanted $want"; cat tests/.stderr; fail=1; fi
  port=$((port+1))
done
rm -f tests/.stderr
exit $fail
