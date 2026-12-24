#!/bin/bash
# Images de CinemaStudio.Films (.superpowers/film) -> vidéos des écrans de chargement. Demande ffmpeg.
cd "$(dirname "$0")/.." || exit 1
out=Assets/VRFPS/Resources/VRFPS/Cinema; mkdir -p "$out"
for d in .superpowers/film/*/; do
  n=$(basename "$d")
  # Aube et crépuscule éclaircis : la scène se lit aussi sur un petit écran.
  case $n in Town) g=2.1;; Clearing) g=1.75;; *) g=1.4;; esac
  ffmpeg -v error -y -framerate 25 -i "$d/%04d.jpg" -vf "eq=gamma=$g:contrast=1.06:saturation=0.92,vignette=PI/5,noise=alls=5:allf=t,format=yuv420p" \
    -c:v libx264 -profile:v main -preset slow -crf 27 -movflags +faststart -an "$out/$n.mp4" </dev/null || exit 1
  ls -l "$out/$n.mp4" | awk '{print $5, $9}'
done
