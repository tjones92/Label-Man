#!/usr/bin/env bash
# TownHitsDesign.md phase 4: paired rival runs, --town-rivals off (ctl) and on. Build Debug first; finished runs are skipped.
#   SimTools/run-town-rivals.sh PREFIX WEEKS SEED [SEED ...]     logs in SimLogs/PREFIX/{ctl,on}-SEED.log
# Summarise: python SimTools/score_town_rivals.py PREFIX ctl on SimLogs/PREFIX SEED ...
set -u
cd "$(dirname "$0")/.."
G=${GODOT:-/c/Users/grohl/Downloads/Godot_v4.7-stable_mono_win64/Godot_v4.7-stable_mono_win64/Godot_v4.7-stable_mono_win64_console.exe}
prefix=$1 weeks=$2; shift 2
mkdir -p "SimLogs/$prefix"
for seed in "$@"; do
  for arm in ctl on; do
    log="SimLogs/$prefix/$arm-$seed.log"
    grep -q "CHART_AUDIT_COMPLETE" "$log" 2>/dev/null && continue
    for _ in $(seq 1 120); do
      free=$(powershell -NoProfile -Command "[int]((Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory/1KB)" | tr -d '\r')
      [ "${free:-0}" -ge "${MINFREE:-600}" ] && break; sleep 20
    done
    extra=--no-town-rivals; [ "$arm" = on ] && extra=--town-rivals
    t=$(date +%s)
    timeout "${LIMIT:-21600}" "$G" --headless --path . SimTools/ChartAuditRunner.tscn -- --default-simulation-profile --weeks="$weeks" \
      --seed="$seed" --run="$prefix-$arm-$seed" --calibration --gzip-telemetry $extra < /dev/null > "$log" 2>&1
    echo "$arm $seed exit $? $(( $(date +%s) - t ))s"
  done
done
