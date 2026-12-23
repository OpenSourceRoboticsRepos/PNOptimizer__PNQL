#!/bin/bash
# bench train|optimum|random <net> [runs]: runs PnqlBench in a scratch copy of the nets.
set -euo pipefail
work="${OUT_DIR:-$(mktemp -d)}"
cp /opt/nets/*_init.txt /opt/nets/*_matrix.txt "$work"
cd "$work"
exec dotnet /opt/bench/PnqlBench.dll "$@"
