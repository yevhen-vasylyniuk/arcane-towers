#!/bin/bash
# Малює всі кадри голема в Assets/Art/Units: 5 боків × хода, удар, спокій × 2 команди (приблизно хвилина).
# Потрібен Blender (brew install --cask blender). Використання: Tools/art/models3d/render_golem.sh [куди]
cd "$(dirname "$0")" || exit 1
OUT="${1:-$PWD/../../../Assets/Art/Units}"; TMP="$(mktemp -d)"; mkdir -p "$OUT/Anim"
B=/Applications/Blender.app/Contents/MacOS/Blender
for team in blue red; do
  (
    jobs=()
    for yaw in 0 -45 -90 -135 -180; do jobs+=("walk:$yaw:38:384:20" "attack:$yaw:38:384:16" "idle:$yaw:38:384:8"); done
    "$B" -b -noaudio -P golem_rig.py -- golem.glb "$OUT/Anim/golem_$team" "${jobs[@]}" 2>&1 | grep "Error\|Trace"
    "$B" -b -noaudio -P golem_rig.py -- golem.glb "$TMP/golem_$team" idle:0:38:768:1 2>&1 | grep "Error\|Trace"
    # звичайний спрайт 512×512 — середина великого кадру
    ffmpeg -loglevel error -y -i "$TMP/golem_${team}_d0_idle_0.png" -vf crop=512:512 -frames:v 1 "$OUT/golem_$team.png"
  ) &
done
wait
