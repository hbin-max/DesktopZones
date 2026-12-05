// 70.0s (2100 frames @ 30fps, 120 BPM, 35 bars) — DesktopZones 70s Real-Ops Motion Showreel Timeline
export const DUR = 70.0;
export const BPM = 120;
export const b = (beats) => beats * (60 / BPM);
export const bar = (bars) => b(bars * 4);
export const revealOn = (hit, dur = 0.45, reveal = 0.35) => hit - dur * reveal;

export const SHOTS = [
  { id: 'S01', name: '01 痛点引入 · 桌面失控',                 start: 0.0,  end: 4.5,  at: 2.2 },
  { id: 'S02', name: '02 实操一 · 鼠标拉 1-4 框与拖入收纳',    start: 4.5,  end: 9.5,  at: 7.2 },
  { id: 'S03', name: '03 实操一续 · 命名打字 / 倒角 / 透明度', start: 9.5,  end: 13.5, at: 11.8 },
  { id: 'S04', name: '04 核心亮相 · 图1默认实景毛玻璃×图2壁纸', start: 13.5, end: 18.0, at: 15.8 },
  { id: 'S05', name: '05 实操二 · 边框拉伸缩放 / 多选与对齐',  start: 18.0, end: 25.0, at: 21.6 },
  { id: 'S06', name: '06 实操三 · 采样动态壁纸与材质卷帘',     start: 25.0, end: 32.5, at: 28.8 },
  { id: 'S07', name: '07 材质流变 · 磨砂 / 亚克力 / 镜面液态 / 相框 / 投影', start: 32.5, end: 39.5, at: 36.2 },
  { id: 'S08', name: '08 实操四 · 形状 / 位置 / 文字 / 边框动态精调', start: 39.5, end: 47.5, at: 43.8 },
  { id: 'S09', name: '09 实操五 · 内置底部状态栏七场景与材质切换', start: 47.5, end: 54.5, at: 51.0 },
  { id: 'S10', name: '10 实操六 · 全局快捷键与一键纯净壁纸',   start: 54.5, end: 59.5, at: 57.0 },
  { id: 'S11', name: '11 硬核实力 · 自动释放与极低内存占用',   start: 59.5, end: 64.5, at: 62.2 },
  { id: 'S12', name: '12 升华落版 · 把桌面还给专注',           start: 64.5, end: 70.0, at: 68.0 }
];

export const HOLDS = [2.2, 15.8, 68.0];
export const DROPS = [4.5, 25.0, 64.5];

if (typeof window !== 'undefined') {
  window.DUR = DUR;
  window.BPM = BPM;
  window.SHOTS = SHOTS;
  window.HOLDS = HOLDS;
  window.DROPS = DROPS;
}
