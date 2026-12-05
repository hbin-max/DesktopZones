// Anonymized Real-Layout DesktopZones Optical Canvas Renderer
// Uses user's Image 2 wallpaper + exact 6-zone coordinates from layout.json
// Default look strictly matches user's Image 1:
//   Style: 实景毛玻璃 ('blur'), Fill: rgb(214,198,162), Opacity: 48%, BlurStrength: 2, Radius: 31px
// All file names and folder/app vector icons are 100% renamed & anonymized.

window.DESK_ZONES = [
  { id: 'comm',   name: '通讯站', x: 0.0449, y: 0.1008, w: 0.3145, h: 0.2134, cols: 6, items: [
    ['即时消息', '#10B981', 'chat'], ['在线会议', '#3B82F6', 'video'], ['协同文档', '#0EA5E9', 'doc'],
    ['企业邮箱', '#6366F1', 'mail'], ['语音房间', '#8B5CF6', 'mic'],  ['日程看板', '#F59E0B', 'cal'],
    ['文件快传', '#14B8A6', 'send'], ['消息提醒', '#EC4899', 'bell'], ['团队通讯录', '#64748B', 'users'],
    ['网页工作区', '#0284C7', 'globe'], ['待办便签', '#EAB308', 'note'], ['公告栏', '#EF4444', 'pin']
  ]},
  { id: 'folder', name: '文件夹', x: 0.4043, y: 0.1008, w: 0.5391, h: 0.2134, cols: 10, items: [
    ['方案文档', '#F59E0B', 'folder'], ['设计规范', '#3B82F6', 'folder'], ['季度汇报', '#10B981', 'slide'],
    ['数据统计', '#059669', 'sheet'],  ['会议纪要', '#6366F1', 'note'],   ['需求清单', '#8B5CF6', 'list'],
    ['图片归档', '#EC4899', 'img'],    ['参考书库', '#0EA5E9', 'book'],   ['合同模板', '#64748B', 'doc'],
    ['成片导出', '#14B8A6', 'film'],   ['预算表格', '#22C55E', 'sheet'],  ['版式草稿', '#F97316', 'pen'],
    ['音频素材', '#7C3AED', 'music'],  ['工程备份', '#2563EB', 'box'],    ['字体合集', '#475569', 'type'],
    ['图标库',   '#06B6D4', 'grid'],   ['项目档案', '#D97706', 'folder'], ['外部磁盘', '#0D9488', 'drive'],
    ['操作指南', '#3B82F6', 'book'],   ['今日待办', '#F59E0B', 'check']
  ]},
  { id: 'work',   name: '工作台', x: 0.0449, y: 0.4208, w: 0.2695, h: 0.5050, cols: 5, items: [
    ['代码工坊', '#2563EB', 'code'], ['命令终端', '#1E293B', 'term'],  ['极速浏览', '#0EA5E9', 'globe'],
    ['矢量画板', '#8B5CF6', 'pen'],  ['交互原型', '#EC4899', 'layers'],['接口调试', '#F97316', 'zap'],
    ['数据仓库', '#10B981', 'db'],   ['版本管理', '#EA580C', 'git'],   ['笔记库',   '#64748B', 'note'],
    ['知识图谱', '#334155', 'book'], ['思维导图', '#EAB308', 'share'], ['任务看板', '#06B6D4', 'grid'],
    ['性能分析', '#6366F1', 'cpu'],  ['容器沙箱', '#0284C7', 'box'],   ['文稿审阅', '#EF4444', 'doc'],
    ['取色吸管', '#14B8A6', 'drop'], ['截图标注', '#F59E0B', 'crop'],  ['归档打包', '#7C3AED', 'zip'],
    ['效率启动', '#3B82F6', 'bolt'], ['科学计算', '#475569', 'calc']
  ]},
  { id: 'ai',     name: 'AI之家', x: 0.3594, y: 0.6160, w: 0.2695, h: 0.3100, cols: 5, items: [
    ['智能助手', '#10B981', 'spark'], ['编程搭档', '#3B82F6', 'code'],  ['图像创意', '#EC4899', 'img'],
    ['语义检索', '#8B5CF6', 'search'],['语音合成', '#F59E0B', 'mic'],   ['长文摘要', '#0EA5E9', 'doc'],
    ['多语翻译', '#6366F1', 'globe'], ['本地推理', '#14B8A6', 'cpu'],   ['指令模板', '#F97316', 'list'],
    ['自动化流', '#06B6D4', 'share'], ['图表洞察', '#22C55E', 'chart'], ['动效工坊', '#E11D48', 'pen']
  ]},
  { id: 'infra',  name: '基建区', x: 0.7188, y: 0.4208, w: 0.2246, h: 0.2134, cols: 4, items: [
    ['云端同步', '#0EA5E9', 'cloud'], ['资源监控', '#10B981', 'cpu'],    ['网络节点', '#6366F1', 'globe'],
    ['空间清理', '#F59E0B', 'drive'], ['安全防护', '#3B82F6', 'shield'], ['远程控制', '#EC4899', 'screen'],
    ['驱动管家', '#64748B', 'gear'],  ['增量备份', '#14B8A6', 'box']
  ]},
  { id: 'fun',    name: '娱乐场', x: 0.7188, y: 0.7120, w: 0.2246, h: 0.2134, cols: 4, items: [
    ['无损音乐', '#EF4444', 'music'], ['私人影院', '#8B5CF6', 'film'], ['电子书架', '#F59E0B', 'book'],
    ['独立游戏', '#22C55E', 'game'],  ['直播频道', '#0EA5E9', 'tv'],   ['精选播客', '#EC4899', 'mic'],
    ['动态壁纸', '#3B82F6', 'img'],   ['时光相册', '#14B8A6', 'grid']
  ]}
];

window.WALLPAPER_IMG = null;
const _blurCache = { img: null, levels: {} };
let _noisePatternCanvas = null;

function getAcrylicNoiseCanvas() {
  if (_noisePatternCanvas) return _noisePatternCanvas;
  const c = document.createElement('canvas');
  c.width = 128; c.height = 128;
  const g = c.getContext('2d');
  const d = g.createImageData(128, 128);
  let seed = 20261206;
  for (let i = 0; i < d.data.length; i += 4) {
    seed = (seed * 1664525 + 1013904223) >>> 0;
    const v = (seed >>> 24) & 255;
    d.data[i] = v > 128 ? 255 : 20;
    d.data[i + 1] = v > 128 ? 255 : 22;
    d.data[i + 2] = v > 128 ? 255 : 28;
    d.data[i + 3] = v > 170 ? 11 : v < 75 ? 9 : 0;
  }
  g.putImageData(d, 0, 0);
  _noisePatternCanvas = c;
  return c;
}

function getBlurredWallpaperCanvas(blurRadius) {
  const img = window.WALLPAPER_IMG;
  if (!img || !img.complete || img.naturalWidth <= 0) return null;
  if (_blurCache.img !== img) {
    _blurCache.img = img;
    _blurCache.levels = {};
  }
  const bucket = Math.max(0, Math.min(18, Math.round(blurRadius)));
  if (bucket === 0) return img;
  if (_blurCache.levels[bucket]) return _blurCache.levels[bucket];
  // Scale down cleanly so Gaussian blur has smooth authentic TranslucentTB creaminess & zero edge artifacts
  const scale = bucket >= 6 ? 0.25 : 0.4;
  const cw = Math.max(160, Math.round(1920 * scale));
  const ch = Math.max(90, Math.round(1080 * scale));
  const pad = Math.ceil(bucket * 1.5);
  const tmp = document.createElement('canvas');
  tmp.width = cw; tmp.height = ch;
  const tg = tmp.getContext('2d');
  const fit = Math.max(cw / img.naturalWidth, ch / img.naturalHeight);
  const dw = img.naturalWidth * fit, dh = img.naturalHeight * fit;
  tg.drawImage(img, (cw - dw) * 0.5, (ch - dh) * 0.5, dw, dh);

  const out = document.createElement('canvas');
  out.width = cw; out.height = ch;
  const og = out.getContext('2d');
  og.filter = `blur(${(bucket * (bucket >= 6 ? 1.85 : 1.5)).toFixed(1)}px) saturate(1.18)`;
  og.drawImage(tmp, -pad, -pad, cw + pad * 2, ch + pad * 2);
  og.filter = 'none';
  _blurCache.levels[bucket] = out;
  return out;
}

window.drawWallpaper = function(ctx, W, H) {
  const img = window.WALLPAPER_IMG;
  if (img && img.complete && img.naturalWidth > 0) {
    const s = Math.max(W / img.naturalWidth, H / img.naturalHeight);
    const dw = img.naturalWidth * s, dh = img.naturalHeight * s;
    ctx.drawImage(img, (W - dw) * 0.5, (H - dh) * 0.5, dw, dh);
    return;
  }
  const g = ctx.createLinearGradient(0, 0, 0, H);
  g.addColorStop(0, '#1D74D2');
  g.addColorStop(0.55, '#62B6F6');
  g.addColorStop(1, '#71B44A');
  ctx.fillStyle = g;
  ctx.fillRect(0, 0, W, H);
};

window.drawMiniGlyph = function(ctx, cx, cy, s, kind) {
  ctx.save();
  ctx.strokeStyle = '#FFFFFF';
  ctx.fillStyle = '#FFFFFF';
  ctx.lineWidth = Math.max(1.3, s * 0.11);
  ctx.lineCap = 'round';
  ctx.lineJoin = 'round';
  const r = s * 0.34;
  if (kind === 'folder') {
    ctx.beginPath();
    ctx.moveTo(cx - r, cy - r * 0.58);
    ctx.lineTo(cx - r * 0.22, cy - r * 0.58);
    ctx.lineTo(cx, cy - r * 0.26);
    ctx.lineTo(cx + r, cy - r * 0.26);
    ctx.lineTo(cx + r, cy + r * 0.65);
    ctx.lineTo(cx - r, cy + r * 0.65);
    ctx.closePath();
    ctx.stroke();
  } else if (kind === 'code') {
    ctx.beginPath();
    ctx.moveTo(cx - r * 0.28, cy - r * 0.45);
    ctx.lineTo(cx - r * 0.8, cy);
    ctx.lineTo(cx - r * 0.28, cy + r * 0.45);
    ctx.moveTo(cx + r * 0.28, cy - r * 0.45);
    ctx.lineTo(cx + r * 0.8, cy);
    ctx.lineTo(cx + r * 0.28, cy + r * 0.45);
    ctx.stroke();
  } else if (kind === 'spark') {
    ctx.beginPath();
    ctx.moveTo(cx, cy - r);
    ctx.quadraticCurveTo(cx, cy, cx + r, cy);
    ctx.quadraticCurveTo(cx, cy, cx, cy + r);
    ctx.quadraticCurveTo(cx, cy, cx - r, cy);
    ctx.quadraticCurveTo(cx, cy, cx, cy - r);
    ctx.fill();
  } else if (kind === 'globe') {
    ctx.beginPath();
    ctx.arc(cx, cy, r * 0.82, 0, Math.PI * 2);
    ctx.moveTo(cx - r * 0.82, cy);
    ctx.lineTo(cx + r * 0.82, cy);
    ctx.ellipse(cx, cy, r * 0.4, r * 0.82, 0, 0, Math.PI * 2);
    ctx.stroke();
  } else if (kind === 'chat') {
    ctx.beginPath();
    ctx.roundRect(cx - r * 0.8, cy - r * 0.65, r * 1.6, r * 1.15, r * 0.35);
    ctx.stroke();
    ctx.beginPath();
    ctx.moveTo(cx - r * 0.3, cy + r * 0.5);
    ctx.lineTo(cx - r * 0.55, cy + r * 0.85);
    ctx.lineTo(cx + r * 0.05, cy + r * 0.5);
    ctx.stroke();
  } else if (kind === 'video' || kind === 'film') {
    ctx.beginPath();
    ctx.roundRect(cx - r * 0.8, cy - r * 0.56, r * 1.6, r * 1.12, r * 0.22);
    ctx.stroke();
    ctx.beginPath();
    ctx.moveTo(cx - r * 0.2, cy - r * 0.28);
    ctx.lineTo(cx + r * 0.32, cy);
    ctx.lineTo(cx - r * 0.2, cy + r * 0.28);
    ctx.closePath();
    ctx.fill();
  } else if (kind === 'music') {
    ctx.beginPath();
    ctx.arc(cx - r * 0.35, cy + r * 0.42, r * 0.25, 0, Math.PI * 2);
    ctx.arc(cx + r * 0.38, cy + r * 0.28, r * 0.25, 0, Math.PI * 2);
    ctx.fill();
    ctx.beginPath();
    ctx.moveTo(cx - r * 0.12, cy + r * 0.42);
    ctx.lineTo(cx - r * 0.12, cy - r * 0.52);
    ctx.lineTo(cx + r * 0.6, cy - r * 0.68);
    ctx.lineTo(cx + r * 0.6, cy + r * 0.28);
    ctx.stroke();
  } else if (kind === 'cloud') {
    ctx.beginPath();
    ctx.arc(cx - r * 0.3, cy + r * 0.1, r * 0.42, Math.PI * 0.5, Math.PI * 1.65);
    ctx.arc(cx + r * 0.05, cy - r * 0.2, r * 0.48, Math.PI * 1.05, Math.PI * 1.95);
    ctx.arc(cx + r * 0.42, cy + r * 0.12, r * 0.36, Math.PI * 1.45, Math.PI * 0.5);
    ctx.closePath();
    ctx.stroke();
  } else if (kind === 'shield') {
    ctx.beginPath();
    ctx.moveTo(cx, cy - r * 0.85);
    ctx.lineTo(cx + r * 0.72, cy - r * 0.52);
    ctx.quadraticCurveTo(cx + r * 0.7, cy + r * 0.45, cx, cy + r * 0.88);
    ctx.quadraticCurveTo(cx - r * 0.7, cy + r * 0.45, cx - r * 0.72, cy - r * 0.52);
    ctx.closePath();
    ctx.stroke();
  } else if (kind === 'chart' || kind === 'cpu') {
    ctx.beginPath();
    ctx.moveTo(cx - r * 0.45, cy + r * 0.55); ctx.lineTo(cx - r * 0.45, cy + r * 0.05);
    ctx.moveTo(cx, cy + r * 0.55);           ctx.lineTo(cx, cy - r * 0.55);
    ctx.moveTo(cx + r * 0.45, cy + r * 0.55); ctx.lineTo(cx + r * 0.45, cy - r * 0.22);
    ctx.stroke();
  } else {
    ctx.beginPath();
    ctx.roundRect(cx - r * 0.72, cy - r * 0.56, r * 1.44, r * 1.12, r * 0.24);
    ctx.stroke();
    ctx.beginPath();
    ctx.moveTo(cx - r * 0.38, cy - r * 0.12);
    ctx.lineTo(cx + r * 0.38, cy - r * 0.12);
    ctx.moveTo(cx - r * 0.38, cy + r * 0.22);
    ctx.lineTo(cx + r * 0.18, cy + r * 0.22);
    ctx.stroke();
  }
  ctx.restore();
};

// Render one zone with optical backdrop blur, Acrylic micro-grain, Mirror sweep, Frame wire, or Elevation shadow
window.drawSingleOpticalZone = function(ctx, W, H, rect, opts = {}) {
  const {
    name = '桌面分区',
    style = 'blur',        // 'blur' (Image 1 default!) | 'frosted' | 'acrylic' | 'mirror' | 'liquid' | 'frame' | 'card'
    fillRgb = [214, 198, 162], // Exact Image 1 warm-sand default tint!
    opacityPct = 48,       // Image 1 default: 48%
    blurStrength = 2,      // Image 1 default: 2
    radius = 31,           // Image 1 default: 31px (scaled relative to 1920x1080)
    borderWidth = 1.4,
    borderAlpha = 0.55,
    shadowStrength = 0,
    titleSizeScale = 1,
    titleStyle = 'plain',  // 'plain' | 'bar' | 'pill'
    highlight = false,
    items = [],
    cols = 5,
    showIcons = true,
    t = 0
  } = opts;

  const { x: zx, y: zy, w, h } = rect;
  const rad = Math.max(0, Math.min(Math.min(w, h) * 0.48, radius));
  const op = Math.max(0.05, Math.min(0.95, opacityPct / 100));

  // Elevation Drop Shadow layer
  const effShadow = style === 'card' ? Math.max(1.2, shadowStrength) : shadowStrength;
  if (effShadow > 0.02 || highlight) {
    ctx.save();
    ctx.beginPath();
    ctx.roundRect(zx, zy, w, h, rad);
    ctx.shadowColor = highlight ? 'rgba(37, 99, 235, 0.50)' : `rgba(8, 14, 28, ${(0.36 * Math.min(1.5, effShadow)).toFixed(2)})`;
    ctx.shadowBlur = highlight ? 28 : (18 * effShadow);
    ctx.shadowOffsetY = highlight ? 6 : (10 * effShadow);
    ctx.fillStyle = `rgba(${fillRgb[0]},${fillRgb[1]},${fillRgb[2]},0.25)`;
    ctx.fill();
    ctx.restore();
  }

  // Clipped Optical Surface
  ctx.save();
  ctx.beginPath();
  ctx.roundRect(zx, zy, w, h, rad);
  ctx.clip();

  // Layer 1: Optical Blurred Wallpaper Slice (eliminates blurry-over-sharp ghosting!)
  let effectiveBlur = blurStrength;
  if (style === 'frosted') effectiveBlur = Math.max(4, blurStrength + 3);
  else if (style === 'acrylic') effectiveBlur = Math.max(8, blurStrength + 7);
  else if (style === 'frame') effectiveBlur = Math.min(1, blurStrength);
  else if (style === 'liquid' || style === 'mirror') effectiveBlur = Math.max(2, blurStrength + 1);

  if (effectiveBlur > 0.2) {
    const blurred = getBlurredWallpaperCanvas(effectiveBlur);
    if (blurred) {
      const sx = (zx / W) * blurred.width;
      const sy = (zy / H) * blurred.height;
      const sw = (w / W) * blurred.width;
      const sh = (h / H) * blurred.height;
      ctx.drawImage(blurred, sx, sy, sw, sh, zx, zy, w, h);
    }
  }

  // Layer 2: Style Tint Wash / Luminosity Coat
  if (style === 'frame') {
    ctx.fillStyle = `rgba(${fillRgb[0]}, ${fillRgb[1]}, ${fillRgb[2]}, ${(op * 0.16).toFixed(2)})`;
    ctx.fillRect(zx, zy, w, h);
  } else if (style === 'card') {
    const cg = ctx.createLinearGradient(zx, zy, zx, zy + h);
    cg.addColorStop(0, `rgba(38, 46, 66, ${(Math.min(0.92, op + 0.25)).toFixed(2)})`);
    cg.addColorStop(1, `rgba(18, 24, 38, ${(Math.min(0.95, op + 0.30)).toFixed(2)})`);
    ctx.fillStyle = cg;
    ctx.fillRect(zx, zy, w, h);
  } else if (style === 'acrylic') {
    const ag = ctx.createLinearGradient(zx, zy, zx + w, zy + h);
    ag.addColorStop(0, `rgba(${Math.min(255, fillRgb[0] + 18)},${Math.min(255, fillRgb[1] + 18)},${Math.min(255, fillRgb[2] + 20)},${(op * 0.56).toFixed(2)})`);
    ag.addColorStop(1, `rgba(${Math.max(0, fillRgb[0] - 18)},${Math.max(0, fillRgb[1] - 14)},${Math.max(0, fillRgb[2] - 10)},${(op * 0.44).toFixed(2)})`);
    ctx.fillStyle = ag;
    ctx.fillRect(zx, zy, w, h);
    // Genuine Acrylic micro-noise tile
    const noisePat = ctx.createPattern(getAcrylicNoiseCanvas(), 'repeat');
    if (noisePat) {
      ctx.fillStyle = noisePat;
      ctx.fillRect(zx, zy, w, h);
    }
  } else if (style === 'frosted') {
    ctx.fillStyle = `rgba(244, 248, 255, ${(Math.min(0.86, op * 0.68)).toFixed(2)})`;
    ctx.fillRect(zx, zy, w, h);
  } else if (style === 'mirror' || style === 'liquid') {
    const lg = ctx.createLinearGradient(zx, zy, zx + w, zy + h);
    lg.addColorStop(0, `rgba(255, 255, 255, ${(op * 0.58).toFixed(2)})`);
    lg.addColorStop(0.45, `rgba(210, 238, 255, ${(op * 0.24).toFixed(2)})`);
    lg.addColorStop(1, `rgba(180, 218, 255, ${(op * 0.48).toFixed(2)})`);
    ctx.fillStyle = lg;
    ctx.fillRect(zx, zy, w, h);
    // Animated mirror / crystal diagonal specular sheen beam
    const sweep = ((t * 0.65) % 1.6) - 0.3;
    const bx = zx + sweep * w;
    const beam = ctx.createLinearGradient(bx - w * 0.28, zy, bx + w * 0.28, zy + h * 0.85);
    beam.addColorStop(0, 'rgba(255,255,255,0)');
    beam.addColorStop(0.5, style === 'mirror' ? 'rgba(255,255,255,0.62)' : 'rgba(255,255,255,0.42)');
    beam.addColorStop(1, 'rgba(255,255,255,0)');
    ctx.fillStyle = beam;
    ctx.fillRect(zx, zy, w, h);
  } else {
    // 'blur' = Default Image 1 Real-Scene Blur: warm-sand luminous wash over crisp Gaussian-blurred wallpaper
    ctx.fillStyle = `rgba(${fillRgb[0]}, ${fillRgb[1]}, ${fillRgb[2]}, ${(op * 0.56).toFixed(2)})`;
    ctx.fillRect(zx, zy, w, h);
  }

  // Layer 3: Subtle upper glass sheen
  if (style !== 'card' && style !== 'frame') {
    const sh = ctx.createLinearGradient(zx, zy, zx, zy + h * 0.26);
    sh.addColorStop(0, 'rgba(255,255,255,0.18)');
    sh.addColorStop(1, 'rgba(255,255,255,0)');
    ctx.fillStyle = sh;
    ctx.fillRect(zx, zy, w, h * 0.26);
  }

  // Layer 4: Title Header Typography (Plain / Top Bar / Floating Pill)
  const hdrH = Math.max(20, H * 0.036);
  if (titleStyle === 'bar') {
    ctx.fillStyle = 'rgba(255,255,255,0.16)';
    ctx.fillRect(zx, zy, w, hdrH);
    ctx.strokeStyle = 'rgba(255,255,255,0.22)';
    ctx.lineWidth = 1;
    ctx.beginPath();
    ctx.moveTo(zx, zy + hdrH);
    ctx.lineTo(zx + w, zy + hdrH);
    ctx.stroke();
  } else if (titleStyle === 'pill') {
    const pw = Math.min(w * 0.65, Math.max(88, name.length * 18 * titleSizeScale + 28));
    const ph = hdrH * 0.82;
    ctx.fillStyle = 'rgba(255,255,255,0.24)';
    ctx.beginPath();
    ctx.roundRect(zx + (w - pw) * 0.5, zy + 5, pw, ph, ph * 0.5);
    ctx.fill();
  }

  ctx.save();
  ctx.fillStyle = 'rgba(255, 255, 255, 0.96)';
  ctx.font = `700 ${Math.round(hdrH * 0.58 * titleSizeScale)}px "AlibabaPuHuiTi", "Microsoft YaHei", sans-serif`;
  ctx.textAlign = 'center';
  ctx.textBaseline = 'middle';
  ctx.shadowColor = 'rgba(15, 20, 32, 0.45)';
  ctx.shadowBlur = 5;
  ctx.shadowOffsetY = 1;
  ctx.fillText(name, zx + w * 0.5, zy + hdrH * 0.56);
  ctx.restore();

  // Layer 5: Anonymized Desktop Icons inside Zone
  if (showIcons && items.length > 0) {
    const padX = w * 0.04;
    const padY = hdrH + h * 0.045;
    const innerW = w - padX * 2;
    const cellW = innerW / cols;
    const iconS = Math.min(cellW * 0.52, H * 0.036);
    const rowH = iconS * 1.92;

    items.forEach((item, idx) => {
      const col = idx % cols;
      const row = Math.floor(idx / cols);
      const cy = zy + padY + row * rowH + iconS * 0.52;
      if (cy + iconS * 0.85 > zy + h - 4) return;
      const cx = zx + padX + col * cellW + cellW * 0.5;
      const [label, color, kind] = item;

      ctx.save();
      const ig = ctx.createLinearGradient(cx - iconS * 0.5, cy - iconS * 0.5, cx + iconS * 0.5, cy + iconS * 0.5);
      ig.addColorStop(0, color);
      ig.addColorStop(1, color + 'CC');
      ctx.fillStyle = ig;
      ctx.shadowColor = 'rgba(0,0,0,0.28)';
      ctx.shadowBlur = 5;
      ctx.shadowOffsetY = 2;
      ctx.beginPath();
      ctx.roundRect(cx - iconS * 0.5, cy - iconS * 0.5, iconS, iconS, iconS * 0.25);
      ctx.fill();
      ctx.restore();

      window.drawMiniGlyph(ctx, cx, cy, iconS, kind);

      ctx.save();
      ctx.fillStyle = 'rgba(255,255,255,0.95)';
      ctx.font = `500 ${Math.max(8, Math.round(iconS * 0.34))}px "AlibabaPuHuiTi", "Microsoft YaHei", sans-serif`;
      ctx.textAlign = 'center';
      ctx.textBaseline = 'top';
      ctx.shadowColor = 'rgba(0,0,0,0.65)';
      ctx.shadowBlur = 4;
      ctx.fillText(label, cx, cy + iconS * 0.58);
      ctx.restore();
    });
  }

  ctx.restore(); // remove clip

  // Outer Border / Specular / Fresnel Chromatic Rim
  if (borderWidth > 0.05 || highlight) {
    ctx.save();
    ctx.beginPath();
    ctx.roundRect(zx, zy, w, h, rad);
    if (highlight) {
      ctx.strokeStyle = '#2563EB';
      ctx.lineWidth = Math.max(2.6, borderWidth + 1.2);
    } else if (style === 'liquid' || style === 'mirror') {
      const rim = ctx.createLinearGradient(zx, zy, zx + w, zy + h);
      rim.addColorStop(0, 'rgba(255,255,255,0.95)');
      rim.addColorStop(0.32, 'rgba(135,206,255,0.60)');
      rim.addColorStop(0.68, 'rgba(255,220,245,0.48)');
      rim.addColorStop(1, 'rgba(255,255,255,0.88)');
      ctx.strokeStyle = rim;
      ctx.lineWidth = Math.max(1.8, borderWidth);
    } else if (style === 'frame') {
      ctx.strokeStyle = `rgba(255, 255, 255, ${Math.min(0.98, borderAlpha + 0.35)})`;
      ctx.lineWidth = Math.max(2.0, borderWidth);
    } else {
      ctx.strokeStyle = `rgba(255, 255, 255, ${borderAlpha})`;
      ctx.lineWidth = borderWidth;
    }
    ctx.stroke();
    ctx.restore();
  }
};

window.drawDesktopZonesScene = function(ctx, W, H, opts = {}) {
  const {
    t = 0,
    style = 'blur',        // Image 1 Default!
    fillRgb = [214, 198, 162],
    opacityPct = 48,
    blurStrength = 2,
    radius = 31,           // Image 1 31px at 1920px scale
    borderWidth = 1.4,
    borderAlpha = 0.55,
    shadowStrength = 0,
    titleSizeScale = 1,
    titleStyle = 'plain',
    showZones = true,
    zoneScale = 1,
    zoneAlpha = 1,
    highlightIds = [],
    posOffsets = null,
    titleOverrides = null,
    styleOverrides = null,
    showIcons = true,
    // Bottom taskbar TranslucentTB status controls
    taskbarMode = 'acrylic', // 'normal' | 'opaque' | 'clear' | 'blur' | 'acrylic'
    taskbarAlpha = 0.50,
    taskbarShowLine = false,
    taskbarHide = 0
  } = opts;

  window.drawWallpaper(ctx, W, H);
  const scaleFactor = W / 1920;

  if (showZones && zoneAlpha > 0.01) {
    ctx.save();
    ctx.globalAlpha = zoneAlpha;
    for (const z of window.DESK_ZONES) {
      const ov = (posOffsets && posOffsets[z.id]) || {};
      const zw = (z.w + (ov.dw || 0)) * W;
      const zh = (z.h + (ov.dh || 0)) * H;
      const zx = (z.x + (ov.dx || 0)) * W + zw * (1 - zoneScale) * 0.5;
      const zy = (z.y + (ov.dy || 0)) * H + zh * (1 - zoneScale) * 0.5;
      const w = zw * zoneScale;
      const h = zh * zoneScale;
      const zStyle = (styleOverrides && styleOverrides[z.id]) || style;
      const zName = (titleOverrides && titleOverrides[z.id]) || z.name;

      window.drawSingleOpticalZone(ctx, W, H, { x: zx, y: zy, w, h }, {
        name: zName,
        style: zStyle,
        fillRgb,
        opacityPct,
        blurStrength,
        radius: radius * scaleFactor,
        borderWidth: borderWidth * scaleFactor,
        borderAlpha,
        shadowStrength,
        titleSizeScale,
        titleStyle,
        highlight: highlightIds.includes(z.id),
        items: z.items,
        cols: z.cols,
        showIcons,
        t
      });
    }
    ctx.restore();
  }

  // Windows 11 Taskbar at bottom with real TranslucentTB material physics
  if (taskbarHide < 0.99) {
    const tbH = H * 0.048;
    const tbY = H - tbH * (1 - taskbarHide);
    ctx.save();
    ctx.globalAlpha = Math.max(0, 1 - taskbarHide);

    if (taskbarMode === 'blur' || taskbarMode === 'acrylic') {
      const tbBlur = getBlurredWallpaperCanvas(taskbarMode === 'acrylic' ? 12 : 7);
      if (tbBlur) {
        const sy = (tbY / H) * tbBlur.height;
        const sh = (tbH / H) * tbBlur.height;
        ctx.drawImage(tbBlur, 0, sy, tbBlur.width, sh, 0, tbY, W, tbH);
      }
      ctx.fillStyle = `rgba(20, 24, 34, ${(taskbarAlpha * (taskbarMode === 'acrylic' ? 0.62 : 0.45)).toFixed(2)})`;
      ctx.fillRect(0, tbY, W, tbH);
      if (taskbarMode === 'acrylic') {
        const pat = ctx.createPattern(getAcrylicNoiseCanvas(), 'repeat');
        if (pat) { ctx.fillStyle = pat; ctx.fillRect(0, tbY, W, tbH); }
      }
    } else if (taskbarMode === 'clear') {
      ctx.fillStyle = 'rgba(20, 24, 34, 0.05)';
      ctx.fillRect(0, tbY, W, tbH);
    } else if (taskbarMode === 'opaque') {
      ctx.fillStyle = `rgba(24, 28, 38, ${Math.max(0.86, taskbarAlpha).toFixed(2)})`;
      ctx.fillRect(0, tbY, W, tbH);
    } else {
      // Windows 11 Normal frosted light/dark pill bar
      ctx.fillStyle = 'rgba(244, 246, 250, 0.86)';
      ctx.fillRect(0, tbY, W, tbH);
    }

    if (taskbarShowLine) {
      ctx.strokeStyle = taskbarMode === 'normal' ? 'rgba(0,0,0,0.12)' : 'rgba(255,255,255,0.28)';
      ctx.lineWidth = Math.max(1, scaleFactor);
      ctx.beginPath();
      ctx.moveTo(0, tbY);
      ctx.lineTo(W, tbY);
      ctx.stroke();
    }

    // Search pill + anonymized dock icons
    const pillS = tbH * 0.56;
    const gap = pillS * 0.52;
    const searchW = pillS * 3.6;
    const dockCount = 7;
    const totalDockW = searchW + gap + dockCount * pillS + (dockCount - 1) * gap;
    const startX = (W - totalDockW) * 0.5;
    // Start icon
    ctx.fillStyle = '#38BDF8';
    ctx.beginPath();
    ctx.roundRect(startX, tbY + (tbH - pillS) * 0.5, pillS, pillS, pillS * 0.22);
    ctx.fill();
    // Search capsule
    ctx.fillStyle = taskbarMode === 'normal' ? 'rgba(255,255,255,0.92)' : 'rgba(255,255,255,0.20)';
    ctx.beginPath();
    ctx.roundRect(startX + pillS + gap * 0.7, tbY + (tbH - pillS) * 0.5, searchW - pillS, pillS, pillS * 0.5);
    ctx.fill();
    const dockColors = ['#38BDF8', '#10B981', '#F59E0B', '#6366F1', '#EC4899', '#8B5CF6', '#2563EB'];
    let curX = startX + searchW + gap;
    for (let i = 0; i < dockCount; i++) {
      ctx.fillStyle = dockColors[i];
      ctx.beginPath();
      ctx.roundRect(curX, tbY + (tbH - pillS) * 0.5, pillS, pillS, pillS * 0.24);
      ctx.fill();
      curX += pillS + gap;
    }
    ctx.restore();
  }
};
