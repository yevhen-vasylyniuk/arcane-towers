#!/bin/bash
# Малює всі кадри лицаря, кістяка й лучника в Assets/Art/Units: 5 боків × хода, удар, спокій × 2 команди (дві-три хвилини).
# Потрібен Blender (brew install --cask blender). Використання: Tools/art/models3d/render_units.sh [куди]
# Мірки моделей — units.py, рухи — unit_rig.py, готові ваги кісток — *_w.npz (перерахувати: prep.py у Blender, тоді weights.py).
cd "$(dirname "$0")" || exit 1
OUT="${1:-$PWD/../../../Assets/Art/Units}"; TMP="$(mktemp -d)"; mkdir -p "$OUT/Anim"
B=/Applications/Blender.app/Contents/MacOS/Blender
jobs=(); for yaw in 0 -45 -90 -135 -180; do jobs+=("walk:$yaw:38:384:20" "attack:$yaw:38:384:16" "idle:$yaw:38:384:8"); done
for unit in knight imp archer; do
  for team in blue red; do
    (
      "$B" -b -noaudio -P unit_rig.py -- $unit "$OUT/Anim/${unit}_$team" "${jobs[@]}" 2>&1 | grep "Error\|Trace"
      "$B" -b -noaudio -P unit_rig.py -- $unit "$TMP/${unit}_$team" idle:0:38:768:1 2>&1 | grep "Error\|Trace"
      # звичайний спрайт 512×512 — середина великого кадру, трохи нижче, щоб уміщалися ступні
      ffmpeg -loglevel error -y -i "$TMP/${unit}_${team}_d0_idle_0.png" -vf crop=512:512:128:140 -frames:v 1 -update 1 "$OUT/${unit}_$team.png"
    ) &
  done
  wait
done
