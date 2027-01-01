#!/usr/bin/env bash
# usage: bash Tools/make_gifs.sh <route.mp4> <out folder>   README GIFs cut from the recorded route of the release player.
set -u; in="$1"; out="$2"; mkdir -p "$out"
gif() { # name start seconds
  ffmpeg -y -loglevel error -ss "$2" -t "$3" -i "$in" -filter_complex "fps=25/2,scale=560:-1:flags=lanczos,split[a][b];[a]palettegen=max_colors=128:stats_mode=diff[p];[b][p]paletteuse=dither=bayer:bayer_scale=5:diff_mode=rectangle" "$out/$1.gif"; }
gif a_corridor 2.5 4.5 & gif b_pool_edge 23.5 6 & gif c_dive 50.5 5 & gif c_look_up 57 4.5 & gif b_surfacing 77.5 5 &
wait
