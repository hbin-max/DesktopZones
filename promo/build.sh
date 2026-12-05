#!/bin/sh
# One-command rebuild of the 70s DesktopZones film + technical acceptance.
set -e
HERE=$(cd "$(dirname "$0")" && pwd)
SKILL="${SKILL:-$HOME/.gemini/config/skills/motion-showreel}"
FPS=${FPS:-30}
SIZE=${SIZE:-1920x1080}
AUDIO=${AUDIO:-synth}
AUDIO_FILE=${AUDIO_FILE:-audio/final.wav}
LOOP=${LOOP:-0}
DETERMINISM=${DETERMINISM:-1}
TEXTCHECK=${TEXTCHECK:-1}
cd "$HERE"
export PATH="$HERE/.bin:$PATH"

DUR=$(node --input-type=module -e 'import { pathToFileURL } from "node:url"; const m = await import(pathToFileURL(process.argv[1]).href); console.log(m.DUR ?? "")' "$HERE/timeline.js")
node --input-type=module -e '
import { execFileSync } from "node:child_process";
const [raw, fps, mode, file] = process.argv.slice(1), dur = Number(raw);
if (!Number.isFinite(dur) || dur <= 0 || dur > 1200) throw new Error("timeline DUR must be positive and at most 1200 seconds");
if (mode === "file") {
  const n = Number(execFileSync("ffprobe", ["-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", file], {encoding:"utf8"}).trim());
  if (!Number.isFinite(n) || Math.abs(n - dur) > 1.5 / Number(fps)) throw new Error("prepared audio duration conflicts with timeline");
}
' "$DUR" "$FPS" "$AUDIO" "$AUDIO_FILE"

need() { [ -f "$1" ] || { echo "✗ AUDIO=$AUDIO needs $1"; exit 1; }; }
audio() { node "$SKILL/scripts/audio.mjs" "$@"; }
case "$AUDIO" in
  synth) need score.mjs; audio build score.mjs --out audio/music.wav ;;
  file)  need "$AUDIO_FILE" ;;
  *) echo "✗ AUDIO must be synth or file"; exit 1 ;;
esac

if [ "$AUDIO" = file ]; then FINAL_AUDIO=$AUDIO_FILE; else FINAL_AUDIO=audio/music.wav; fi
EXPECT_AUDIO=required
if [ "$DETERMINISM" = 1 ]; then node "$SKILL/scripts/render.mjs" . --fps "$FPS" --size "$SIZE" --determinism; fi
node "$SKILL/scripts/render.mjs" . --fps "$FPS" --size "$SIZE" --out out/final.mp4 --audio "$FINAL_AUDIO" "$@"
if [ "$TEXTCHECK" = 1 ]; then node "$SKILL/scripts/render.mjs" . --size "$SIZE" --text-check --out qa/text || true; fi
node "$SKILL/scripts/inspect.mjs" qa out/final.mp4 --out qa/final --expect-size "$SIZE" --expect-fps "$FPS" --audio "$EXPECT_AUDIO" --expect-duration "$DUR"
