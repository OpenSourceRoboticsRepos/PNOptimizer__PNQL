#!/bin/bash
# Demo on ChenFig5_11, the default net of upstream Main.cs, with the authors' settings.
# 1. the unmodified upstream program, once;  2. exact optimum and random dispatching;
# 3. RUNS (default 10) independent trainings.
# PASS: the upstream program and at least 90 % of the trainings reach the makespan 21 that the
# authors obtained (commit 0755fc8, "makespan result.csv"), and 21 is the exact optimum.
set -euo pipefail
runs="${RUNS:-10}"
expected=21
net=ChenFig5_11
OUT_DIR="${OUT_DIR:-$(mktemp -d)}"
export OUT_DIR
cp /opt/nets/*_init.txt /opt/nets/*_matrix.txt "$OUT_DIR"
cd "$OUT_DIR"

echo "[demo] upstream program, unmodified (10000 episodes)"
dotnet /opt/pnql/PNQL.dll > upstream.log
grep -a 'Search result' upstream.log
upstream=$(cut -d, -f2 'makespan result.csv')

bench optimum "$net" | tee optimum.log
bench random "$net" 10000
bench train "$net" "$runs" | tee train.log

optimum=$(sed -n 's/.* makespan=\([0-9]*\) .*/\1/p' optimum.log)
good=$(grep -c " makespan=$expected replay=$expected " train.log || true)
echo "[demo] upstream makespan $upstream, optimum $optimum, trainings with makespan $expected: $good/$runs"
if [ "$upstream" = "$expected" ] && [ "$optimum" = "$expected" ] && [ $((good * 10)) -ge $((runs * 9)) ]; then
    echo "[demo] RESULT: PASS"
else
    echo "[demo] RESULT: FAIL"
    exit 1
fi
