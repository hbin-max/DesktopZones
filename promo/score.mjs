// 70.0s (2100 frames, 120 BPM = 35 bars) — DesktopZones 70s Real-Ops Synth & UI Foley Score
// Key: D Major / Lydian (warm, bright, tactile comic-tech groove)
import { DUR, BPM, DROPS } from './timeline.js';
export { DUR };

export default function score(S) {
  S.tempo(BPM);
  S.space({ room: 0.34, damp: 0.55, width: 0.85 });

  const drums = S.bus('drums', { gain: 0.80, lowpass: 4200 });
  const bass  = S.bus('bass',  { gain: 0.65, duck: 0.50, highpass: 38 });
  const music = S.bus('music', { gain: 0.48, reverb: 0.22, duck: 0.34, lowpass: 4800 });
  const sfx   = S.bus('sfx',   { gain: 0.86, reverb: 0.14, lowpass: 4500 });

  const scD = S.scale('D4', 'major');
  const prog = [
    ['G3', 'maj7'], ['A3', 'add9'], ['F#3', 'min7'], ['B3', 'min7'],
    ['E3', 'min7'], ['A3', '7sus4'], ['D3', 'maj9'], ['D3', 'maj7']
  ];

  const dropSet = new Set(DROPS);
  const inBreath = (t) => DROPS.some(d => d - t > 0.01 && d - t <= 0.36);

  // Beat grid (120 BPM): bars 2.25 .. 32.0 with genuine breath silence before major drops
  for (let beatIdx = 9; beatIdx < 128; beatIdx++) {
    const t = S.beat(beatIdx);
    if (inBreath(t)) continue;
    if ((t >= 56.5 && t <= 58.6) || (t >= 61.9 && t <= 62.45)) continue;

    if (beatIdx % 2 === 0) {
      drums.add(S.kick({ pitch: 52, decay: 0.16, click: 0.35 }), t, 0.88);
      S.duck(t, 0.45);
    } else {
      drums.add(S.snare({ tone: 200, decay: 0.10, snappy: 0.45 }), t, 0.65);
    }
    if (!inBreath(t + 0.25)) drums.add(S.hat({ decay: 0.025, tone: 0.7 }), t + 0.25, 0.13);
    if (beatIdx % 4 === 0 && !inBreath(t + 0.05)) drums.add(S.hat({ decay: 0.025, tone: 0.7 }), t, 0.14);
  }

  for (let barIdx = 0; barIdx < 35; barIdx++) {
    const bt = S.bar(barIdx);
    const [root, qual] = prog[barIdx % prog.length];

    if (barIdx < 2) {
      // Rhythmic suspenseful low pulse across S01 (0-4.1s) before 0.35s breath into 4.5s drop
      if (barIdx === 0) music.add(S.pad(S.chord('B3', 'sus4'), 3.6, { release: 0.35 }), 0.05, 0.32);
      if (barIdx === 0) bass.add(S.bass('B2', 1.4, { wave: 'saw', cutoff: 420 }), 0.1, 0.45);
      if (barIdx === 1) bass.add(S.bass('B2', 1.5, { wave: 'saw', cutoff: 520 }), 2.0, 0.55);
      continue;
    }

    if (barIdx >= 2 && barIdx < 32) {
      // Shorten pad & bass cleanly before drops so the final half-beat breathes (-8dB+ dip)
      const cutDur = (barIdx === 11 || barIdx === 31) ? 1.55 : 1.85;
      const padGain = (barIdx >= 24 && barIdx < 30) ? 0.22 : 0.28;
      music.add(S.pad(S.chord(root, qual), cutDur), bt, padGain);

      if (!inBreath(bt)) bass.add(S.bass(root, 0.26, { wave: 'saw', cutoff: 580, sub: 0.55 }), bt, 0.64);
      if (!inBreath(bt + 0.75)) bass.add(S.bass(root, 0.20, { wave: 'saw', cutoff: 700, sub: 0.45 }), bt + 0.75, 0.50);
      if (!inBreath(bt + 1.50)) bass.add(S.bass(root, 0.22, { wave: 'saw', cutoff: 640, sub: 0.50 }), bt + 1.50, 0.52);

      const pattern = barIdx % 2 === 0 ? [0, 2, 4, 6, 4, 2, 7, 4] : [1, 3, 5, 7, 5, 3, 6, 4];
      for (let i = 0; i < 8; i++) {
        const nt = bt + i * 0.25;
        if (nt >= 56.5 && nt <= 58.6) continue;
        if (inBreath(nt)) continue;
        const note = scD(pattern[i]);
        if (barIdx >= 12 && barIdx < 24) {
          music.add(S.pluck(note, 0.22, { bright: 0.50 }), nt, 0.34);
        } else {
          music.add(S.mallet(note, 0.18, { material: 'marimba' }), nt, 0.36);
        }
      }
    }
  }

  // S01 pain-point ticks (stopping well before 4.5s breath)
  for (let i = 0; i < 7; i++) {
    sfx.add(S.tick({ tone: 0.75 + i * 0.05 }), 0.35 + i * 0.50, 0.36);
  }

  // Soft transition swipes across mid-act cuts
  const midCuts = [9.5, 13.5, 18.0, 32.5, 39.5, 47.5, 54.5, 59.5];
  for (const mc of midCuts) {
    sfx.add(S.swipe(0.26, { tone: 0.85 }), mc - 0.14, 0.38);
    sfx.add(S.pop('D5'), mc, 0.44);
  }

  // 3 Major DROPS (4.5s, 25.0s, 64.5s) with clean breath before & punchy landing impact
  for (const d of DROPS) {
    sfx.add(S.whoosh(0.28, { peak: 0.90 }), d - 0.28, d === 4.5 ? 0.22 : 0.36);
    sfx.add(S.impact({ size: d === 64.5 ? 0.82 : 0.65 }), d, d === 64.5 ? 0.96 : 0.82);
    S.duck(d, 0.55);
  }

  // S02: Dragging Box 1..4 + Folder swooshes
  [4.65, 5.35, 6.05, 6.75].forEach((t, idx) => {
    sfx.add(S.click({ tone: 0.95 + idx * 0.06 }), t, 0.58);
    sfx.add(S.pop('D6'), t + 0.52, 0.42);
  });
  for (let i = 0; i < 6; i++) {
    sfx.add(S.swipe(0.20, { tone: 0.9 }), 7.45 + i * 0.16, 0.32);
    sfx.add(S.pop(scD(i % 5)), 7.98 + i * 0.15, 0.36);
  }

  // S03: Typing + Sliders
  for (let i = 0; i < 6; i++) sfx.add(S.click({ tone: 1.15 }), 9.65 + i * 0.18, 0.40);
  for (let i = 0; i < 7; i++) sfx.add(S.tick({ tone: 0.95 }), 10.95 + i * 0.30, 0.28);

  // S05: Resize & grid snap
  sfx.add(S.click({ tone: 0.95 }), 18.4, 0.52);
  sfx.add(S.pop('F#5'), 21.0, 0.48);

  // S06: Sample dynamic wallpaper click + wipe
  sfx.add(S.click({ tone: 1.1 }), 25.85, 0.62);
  sfx.add(S.swipe(0.35, { tone: 0.8 }), 26.8, 0.36);
  sfx.add(S.swipe(0.35, { tone: 0.8 }), 29.6, 0.36);

  // S07: Liquid Mirror -> Frame -> Card Elevation
  sfx.add(S.click({ tone: 1.0 }), 35.0, 0.55);
  sfx.add(S.click({ tone: 1.05 }), 37.2, 0.55);
  sfx.add(S.bell('D6', 0.55, { ratio: 3.0 }), 38.7, 0.30);

  // S08: Four interactive sliders
  [39.7, 41.7, 43.7, 45.7].forEach((t, idx) => {
    sfx.add(S.click({ tone: 0.95 + idx * 0.06 }), t, 0.55);
    for (let k = 1; k <= 3; k++) sfx.add(S.tick({ tone: 1.0 + k * 0.04 }), t + k * 0.40, 0.22);
  });

  // S09: Taskbar 4-mode toggle
  [47.7, 49.22, 50.94, 52.66].forEach((t, idx) => {
    sfx.add(S.click({ tone: 1.05 }), t, 0.58);
    sfx.add(S.pop(scD(idx * 2)), t + 0.04, 0.42);
  });

  // S10: Ctrl+Alt+H & Ctrl+Alt+B Pure Wallpaper
  sfx.add(S.rim({ tone: 0.95 }), 55.2, 0.50);
  sfx.add(S.rim({ tone: 1.05 }), 56.5, 0.55);
  sfx.add(S.pop('D6'), 58.8, 0.48);

  // S11: Memory 65.0 -> 2.4 MB
  for (let i = 0; i < 6; i++) sfx.add(S.tick({ tone: 1.2 - i * 0.06 }), 60.45 + i * 0.25, 0.30);
  sfx.add(S.bell('D5', 1.2, { ratio: 2.0 }), 62.35, 0.60);

  // S12 (64.5 - 70.0s): Strong warm arrival + Dmaj9 resolution hold
  drums.add(S.kick({ pitch: 48, decay: 0.24, click: 0.4 }), 64.50, 0.95);
  bass.add(S.bass('D3', 1.4, { wave: 'saw', cutoff: 520, sub: 0.7 }), 64.50, 0.78);
  music.add(S.pad(S.chord('D3', 'maj9'), 5.2), 64.50, 0.52);
  music.add(S.keys(S.chord('D4', 'maj9'), 3.4), 65.05, 0.36);
  sfx.add(S.bell('F#5', 2.4, { ratio: 2.0 }), 65.65, 0.48);
  sfx.add(S.bell('D6', 2.6, { ratio: 2.0 }), 66.25, 0.34);
}
