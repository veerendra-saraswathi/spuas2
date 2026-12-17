#!/bin/bash
# Run alongside Profile fleet twice. Read-only, UTC wall clock, percentages.
set -eu
echo 'utc,cpu_speed_limit,cpu_scheduler_limit,available_cpus'
for ((i=0; i<${1:-36}; i++)); do
    stamp=$(date -u +%Y-%m-%dT%H:%M:%SZ)
    pmset -g therm | awk -v stamp="$stamp" '
        /CPU_Speed_Limit/ {speed=$NF}
        /CPU_Scheduler_Limit/ {scheduler=$NF}
        /CPU_Available_CPUs/ {cpus=$NF}
        END {print stamp "," speed "," scheduler "," cpus}'
    sleep 5
done
