#!/bin/bash
# Prepare existing Mac review captures locally. Never upload or change the originals.
set -euo pipefail
folder=${1:-}
if [[ -z "$folder" ]]; then
  folder=$(osascript -e 'POSIX path of (choose folder with prompt "Select the Mac review folder with PNG screenshots")')
fi
cd "$folder"
shopt -s nullglob nocaseglob
files=(./*.png)
if [[ ${#files[@]} -eq 0 ]]; then
  echo "No PNG screenshots in $PWD" >&2
  exit 1
fi
out=$(mktemp -d "$PWD/Share-XXXXXX")
for file in "${files[@]}"; do
  name=${file##*/}
  sips -Z 1920 -s format jpeg -s formatOptions 80 "$file" --out "$out/${name%.*}.jpg" >/dev/null
done
(cd "$out" && zip -q -X -0 Share.zip ./*.jpg)
echo "Ready to share: $out/Share.zip"
open -R "$out/Share.zip"
