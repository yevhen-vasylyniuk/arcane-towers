#!/bin/bash
# grab_video.sh <куди.mp4> — забирає найновіше відео, щойно завантажене з Gemini
# (лише файли gemini_generated_video_*.mp4, молодші за 3 хвилини; інші завантаження не чіпає).
for _ in $(seq 1 100); do
  f=$(find "$HOME/Downloads" -maxdepth 1 -name "gemini_generated_video_*.mp4" -mmin -3 -size +10k | head -1)
  if [ -n "$f" ]; then
    mv "$f" "$1" && ffprobe -v error -select_streams v -show_entries stream=width,height,nb_frames -of csv=p=0 "$1"
    exit 0
  fi
  sleep 0.5
done
echo "не знайдено" >&2
exit 1
