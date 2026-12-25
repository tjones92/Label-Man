#!/usr/bin/env bash
# Opening hit audit: can a player score a hit? Player bots on the game's own profile, by founding city, under the new wholesale
# pitch and the old flat 40% (--flat-cold-line-pitch). Build Debug first. One job per line of the jobs file; finished runs are
# skipped, so it can be stopped and restarted. Summarise with SimTools/opening_hit_summary.py TAG.
#   SimTools/run-opening-hit.sh TAG JOBSFILE    (P=lanes, default 1: the box has 7.6 GB and may be shared)
# Job line: NAME SEED TOWN ARCHETYPE POLICY PUSH DAYS [extra args...]
set -u
cd "$(dirname "$0")/.."
export TAG=${1:?tag} GODOT=${GODOT:-/c/Users/grohl/Downloads/Godot_v4.7-stable_mono_win64/Godot_v4.7-stable_mono_win64/Godot_v4.7-stable_mono_win64_console.exe}
run_one() {
  read -r name seed town arch policy push days extra <<<"$1"
  run="oh-$TAG-$name-$seed-${town//_/-}"
  [ -f "SimLogs/$run-opening.json" ] && return 0
  # Wait for room: a run needs about 0.6 GB, and another session may be running sims of its own.
  for _ in $(seq 1 60); do
    free=$(powershell -NoProfile -Command "[int]((Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory/1KB)" | tr -d '\r')
    [ "${free:-0}" -ge "${MINFREE:-700}" ] && break; sleep 20
  done
  [ "${free:-0}" -ge "${MINFREE:-700}" ] || { echo "SKIP $run (no room for 20 minutes; run again)"; return 0; }
  timeout "${LIMIT:-1800}" "$GODOT" --headless --path . SimTools/OpeningCashLockRunner.tscn -- --default-simulation-profile --seed=$seed --archetype=$arch \
    --town=$town --policy=$policy --sell=working --push=$push --days=$days --run=$run $extra > "SimLogs/$run.log" 2>&1
  grep -q OPENING_CASH_LOCK_DONE "SimLogs/$run.log" && echo "ok   $run" || echo "FAIL $run"
}
export -f run_one
grep -vE '^\s*(#|$)' "$2" | tr -d '\r' | xargs -P "${P:-1}" -d '\n' -n1 bash -c 'run_one "$0"'
