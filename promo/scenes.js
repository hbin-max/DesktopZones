// DesktopZones 70s Real-Ops Motion Choreography Engine (Comic-Pop + Mechanical Callouts)
// Pure deterministic function of t: zero Math.random, zero Date.now, zero CSS transitions.

(function() {
  const clamp = (v, lo = 0, hi = 1) => Math.max(lo, Math.min(hi, v));
  const lerp = (a, b, t) => a + (b - a) * clamp(t);
  const easeOut = (t) => 1 - Math.pow(1 - clamp(t), 3);
  const easeInOut = (t) => {
    const x = clamp(t);
    return x < 0.5 ? 4 * x * x * x : 1 - Math.pow(-2 * x + 2, 3) / 2;
  };
  const spring = (t, freq = 9, damp = 6.5) => {
    const x = clamp(t);
    if (x === 0) return 0;
    if (x === 1) return 1;
    return 1 - Math.exp(-damp * x) * Math.cos(freq * x);
  };
  const seg = (t, a, b) => clamp((t - a) / Math.max(0.001, b - a));
  const wave010 = (t, a, b, c) => t <= b ? seg(t, a, b) : 1 - seg(t, b, c);

  // Comic halftone + speed-line background
  function comicBgHTML(accent = '#2B6CEE', speedLines = false, t = 0) {
    let lines = '';
    if (speedLines) {
      const step = Math.floor(t * 10);
      for (let i = 0; i < 24; i++) {
        const ang = (i / 24) * Math.PI * 2 + (step % 3) * 0.045;
        const r1 = 560 + ((i * 53 + step * 19) % 150);
        const r2 = 1220;
        const x1 = (960 + Math.cos(ang) * r1).toFixed(1);
        const y1 = (540 + Math.sin(ang) * r1).toFixed(1);
        const x2 = (960 + Math.cos(ang) * r2).toFixed(1);
        const y2 = (540 + Math.sin(ang) * r2).toFixed(1);
        lines += `<line x1="${x1}" y1="${y1}" x2="${x2}" y2="${y2}" stroke="#141416" stroke-width="${(i % 3) + 1.4}" opacity="0.13"/>`;
      }
    }
    return `
      <svg width="1920" height="1080" style="position:absolute;inset:0;pointer-events:none;">
        <defs>
          <pattern id="comicHalftone" width="18" height="18" patternUnits="userSpaceOnUse">
            <circle cx="9" cy="9" r="2.3" fill="${accent}" opacity="0.13"/>
          </pattern>
        </defs>
        <rect width="1920" height="1080" fill="#FAF7F0"/>
        <rect width="1920" height="1080" fill="url(#comicHalftone)"/>
        ${lines}
      </svg>
    `;
  }

  function cursorSVG(x, y, clicking = false, accent = '#FF4D2E') {
    const sc = clicking ? 0.85 : 1.0;
    const ring = clicking ? `<circle cx="3" cy="3" r="22" fill="rgba(255,77,46,0.18)" stroke="${accent}" stroke-width="3.2"/>` : '';
    return `
      <g transform="translate(${x.toFixed(1)}, ${y.toFixed(1)}) scale(${sc})">
        ${ring}
        <path d="M 0 0 L 0 34 L 9 26 L 16 39 L 22 36 L 15 23 L 26 22 Z"
          fill="#FFFFFF" stroke="#141416" stroke-width="3" stroke-linejoin="round"/>
      </g>
    `;
  }

  // Hand-drawn comic arrow with bold black ink outline & elastic pop tip
  function handArrowSVG(x1, y1, cx, cy, x2, y2, color = '#FF4D2E', p = 1) {
    const k = clamp(p);
    if (k <= 0.02) return '';
    const len = 700;
    const off = (len * (1 - easeOut(k))).toFixed(1);
    const ang = Math.atan2(y2 - cy, x2 - cx);
    const a1 = ang + 2.55, a2 = ang - 2.55;
    const tip = k > 0.72
      ? `<polygon points="${x2},${y2} ${(x2 + Math.cos(a1) * 21).toFixed(1)},${(y2 + Math.sin(a1) * 21).toFixed(1)} ${(x2 + Math.cos(a2) * 21).toFixed(1)},${(y2 + Math.sin(a2) * 21).toFixed(1)}" fill="${color}" stroke="#141416" stroke-width="3" stroke-linejoin="round"/>`
      : '';
    return `
      <g>
        <path d="M ${x1} ${y1} Q ${cx} ${cy} ${x2} ${y2}" fill="none" stroke="#141416" stroke-width="11" stroke-linecap="round"
          stroke-dasharray="${len}" stroke-dashoffset="${off}"/>
        <path d="M ${x1} ${y1} Q ${cx} ${cy} ${x2} ${y2}" fill="none" stroke="${color}" stroke-width="6" stroke-linecap="round"
          stroke-dasharray="${len}" stroke-dashoffset="${off}"/>
        ${tip}
      </g>
    `;
  }

  // Mechanical comic callout tag with reticle target -> elbow line -> ink-bordered badge
  function mechCalloutSVG(tx, ty, bx, by, text, bg = '#FACC15', fg = '#141416', p = 1) {
    const k = clamp(p);
    if (k <= 0.02) return '';
    const w = Math.max(210, text.length * 20 + 40);
    const rx = bx >= tx ? bx : bx - w;
    const elbowY = by + 23;
    return `
      <g opacity="${clamp(k * 2.2).toFixed(2)}">
        <circle cx="${tx}" cy="${ty}" r="15" fill="rgba(43,108,238,0.16)" stroke="#141416" stroke-width="3"/>
        <circle cx="${tx}" cy="${ty}" r="5" fill="${bg === '#141416' ? '#FACC15' : bg}" stroke="#141416" stroke-width="2"/>
        <polyline points="${tx},${ty} ${tx},${elbowY} ${bx},${elbowY}" fill="none" stroke="#141416" stroke-width="3.5" stroke-linejoin="round"/>
        <rect x="${rx + 4}" y="${by + 4}" width="${w}" height="46" rx="4" fill="#141416"/>
        <rect x="${rx}" y="${by}" width="${w}" height="46" rx="4" fill="${bg}" stroke="#141416" stroke-width="3.2"/>
        <text x="${rx + w * 0.5}" y="${by + 30}" text-anchor="middle" fill="${fg}" font-size="20" font-weight="900" font-family="AlibabaBlack">${text}</text>
      </g>
    `;
  }

  // Flexible subtitle badge/card that can dock top, top-right, left, bottom, or float in corners
  function flexSubtitleHTML({ x, y, w, tag, tagBg = '#FF4D2E', headline, sub, pill = '', pillBg = '#2B6CEE', enter = 1, rot = 0 }) {
    const sc = lerp(0.92, 1, spring(enter, 8.5, 7));
    const op = clamp(enter * 2.4).toFixed(2);
    return `
      <div style="position:absolute;left:${x}px;top:${y}px;width:${w}px;background:#FFFFFF;border:4.5px solid #141416;
        box-shadow:8px 8px 0 #141416;padding:16px 24px;display:flex;align-items:center;justify-content:space-between;gap:18px;
        transform:scale(${sc.toFixed(3)}) rotate(${rot}deg);opacity:${op};z-index:26;">
        <div style="min-width:0;flex:1;">
          ${tag ? `<div style="display:inline-block;background:${tagBg};color:#FFF;border:2.5px solid #141416;padding:2px 11px;font-family:'AlibabaBlack';font-size:16px;margin-bottom:6px;">${tag}</div>` : ''}
          <div style="font-family:'AlibabaBlack';font-size:33px;color:#141416;line-height:1.18;">${headline}</div>
          ${sub ? `<div style="font-size:18px;font-weight:700;color:#3F3F46;margin-top:4px;line-height:1.35;">${sub}</div>` : ''}
        </div>
        ${pill ? `<div style="background:${pillBg};color:#FFF;border:3.5px solid #141416;box-shadow:4px 4px 0 #141416;padding:10px 20px;font-family:'AlibabaBlack';font-size:22px;white-space:nowrap;transform:rotate(1.4deg);">${pill}</div>` : ''}
      </div>
    `;
  }

  function topChapterBarHTML(numTag, title, tagBg = '#FF4D2E', enter = 1) {
    const y = lerp(-44, 0, easeOut(enter));
    return `
      <div style="position:absolute;left:52px;top:30px;display:flex;align-items:center;gap:14px;transform:translateY(${y.toFixed(1)}px);opacity:${clamp(enter * 2).toFixed(2)};z-index:25;">
        <div style="background:${tagBg};color:#FFF;border:3.5px solid #141416;box-shadow:5px 5px 0 #141416;
          padding:7px 18px;font-family:'AlibabaBlack';font-size:20px;transform:rotate(-1.2deg);">${numTag}</div>
        <div style="background:#FFF;border:3.5px solid #141416;box-shadow:5px 5px 0 #141416;
          padding:7px 22px;font-family:'AlibabaBlack';font-size:27px;color:#141416;">${title}</div>
      </div>
    `;
  }

  // Synchronous crisp UI image painter (zero DOM <img> async decode latency)
  function drawUiContain(canvasId, img) {
    const el = document.getElementById(canvasId);
    if (!el || !img || !img.complete || !img.naturalWidth) return;
    const ctx = el.getContext('2d');
    const W = el.width, H = el.height;
    ctx.clearRect(0, 0, W, H);
    const sc = Math.min(W / img.naturalWidth, H / img.naturalHeight);
    const dw = img.naturalWidth * sc, dh = img.naturalHeight * sc;
    ctx.imageSmoothingEnabled = true;
    ctx.imageSmoothingQuality = 'high';
    ctx.drawImage(img, (W - dw) * 0.5, (H - dh) * 0.5, dw, dh);
  }

  // ==================== 12 CHOREOGRAPHED SHOTS ====================

  // S01 (0.0 - 4.5s): Pain Point — Chaotic cluttered desktop + ugly sluggish windows
  function renderS01(stage, lt, IMGS) {
    const enter = lt / 0.45;
    const slam = spring((lt - 0.55) / 0.5, 10, 6);
    const slash = seg(lt, 4.18, 4.50);

    stage.innerHTML = `
      ${comicBgHTML('#FF4D2E', lt > 3.5, lt)}
      ${topChapterBarHTML('01 · 桌面痛点', '文件乱堆 · 窗口遮挡 · 老工具笨重卡顿', '#FF4D2E', enter)}

      <div style="position:absolute;left:52px;top:114px;width:1816px;height:756px;border:5px solid #141416;box-shadow:10px 10px 0 #141416;overflow:hidden;background:#1A1D24;">
        <canvas id="sc01" width="1816" height="756" style="width:1816px;height:756px;display:block;"></canvas>
        <div style="position:absolute;left:46px;top:36px;background:#FACC15;color:#141416;border:4px solid #141416;box-shadow:5px 5px 0 #141416;
          padding:10px 20px;font-family:'AlibabaBlack';font-size:25px;transform:scale(${spring((lt - 0.35) / 0.45).toFixed(3)}) rotate(-2deg);">
          ? 这些文件刚才存哪去了
        </div>
        <div style="position:absolute;right:46px;top:34px;background:#FF4D2E;color:#FFF;border:4px solid #141416;box-shadow:6px 6px 0 #141416;
          padding:12px 24px;font-family:'AlibabaBlack';font-size:32px;transform:scale(${slam.toFixed(3)}) rotate(2.4deg);">
          ERROR · 桌面彻底失控！
        </div>
      </div>

      <svg width="1920" height="1080" style="position:absolute;inset:0;pointer-events:none;z-index:28;">
        ${handArrowSVG(1590, 230, 1340, 310, 1180, 440, '#FF4D2E', (lt - 0.7) / 0.55)}
        ${handArrowSVG(440, 240, 350, 360, 490, 480, '#FACC15', (lt - 1.15) / 0.55)}
        ${mechCalloutSVG(1150, 620, 1390, 740, '传统桌面工具：占用 300MB+ 卡顿', '#141416', '#FACC15', (lt - 1.6) / 0.5)}
      </svg>

      ${flexSubtitleHTML({
        x: 52, y: 904, w: 1816,
        tag: 'BEFORE', tagBg: '#141416',
        headline: '满屏散落、找个文件全靠缘分，还想保留清爽动态壁纸？',
        sub: '传统分类软件要嘛死板不透、要嘛吃满内存 —— 我们需要更优雅轻量的新解法',
        pill: '一招立序 →', pillBg: '#FF4D2E',
        enter
      })}

      ${slash > 0 ? `<div style="position:absolute;inset:0;background:linear-gradient(125deg, #2B6CEE 0%, #38BDF8 60%, #FACC15 100%);border-left:10px solid #141416;transform:translateX(${lerp(1960, 1280, easeInOut(slash)).toFixed(1)}px) skewX(-8deg);z-index:50;"></div>` : ''}
    `;

    const ctx = document.getElementById('sc01').getContext('2d');
    const W = 1816, H = 756;
    window.drawWallpaper(ctx, W, H);
    ctx.fillStyle = 'rgba(15, 20, 30, 0.35)';
    ctx.fillRect(0, 0, W, H);

    // Messy anonymized icons overlapping across the wallpaper
    const messy = ['文档最终版', '未命名(4)', '新建文件夹', '会议草稿', '截屏08', '表格备份', '打包zip', '临时目录', '安装包2', '资料(1)'];
    const cols = ['#EF4444', '#F59E0B', '#3B82F6', '#8B5CF6', '#10B981', '#64748B'];
    for (let i = 0; i < 42; i++) {
      const rx = ((i * 197 + 61) % 860) / 1000 * W + W * 0.05;
      const ry = ((i * 271 + 91) % 720) / 1000 * H + H * 0.1;
      const jit = Math.sin(lt * 5 + i) * 3;
      ctx.save();
      ctx.fillStyle = cols[i % cols.length];
      ctx.beginPath(); ctx.roundRect(rx + jit, ry, 44, 44, 10); ctx.fill();
      ctx.strokeStyle = '#141416'; ctx.lineWidth = 2.2; ctx.stroke();
      window.drawMiniGlyph(ctx, rx + jit + 22, ry + 22, 44, i % 3 === 0 ? 'folder' : 'doc');
      ctx.fillStyle = '#FFF';
      ctx.font = '700 13px AlibabaPuHuiTi';
      ctx.textAlign = 'center';
      ctx.shadowColor = 'rgba(0,0,0,0.85)'; ctx.shadowBlur = 4;
      ctx.fillText(messy[i % messy.length], rx + 22 + jit, ry + 60);
      ctx.restore();
    }
    // Red warning boxes pulsing
    const pulse = 0.55 + 0.45 * Math.sin(lt * 10);
    ctx.save();
    ctx.strokeStyle = `rgba(255, 77, 46, ${pulse})`;
    ctx.lineWidth = 4.5; ctx.setLineDash([12, 8]);
    ctx.strokeRect(W * 0.12, H * 0.18, W * 0.30, H * 0.42);
    ctx.strokeRect(W * 0.53, H * 0.34, W * 0.35, H * 0.40);
    ctx.restore();
  }

  // S02 (4.5 - 9.5s): Hands-on 1 — Mouse drags out Box 1 -> 2 -> 3 -> 4, then desktop folders fly in neatly
  function renderS02(stage, lt) {
    const boxes = [
      { id: 1, name: '通讯站', x: 100,  y: 96,  w: 580, h: 205, t0: 0.15, items: [['即时消息','#10B981','chat'],['在线会议','#3B82F6','video'],['协同文档','#0EA5E9','doc'],['企业邮箱','#6366F1','mail'],['语音房间','#8B5CF6','mic']], cols: 5 },
      { id: 2, name: '文件夹', x: 740,  y: 96,  w: 960, h: 205, t0: 0.85, items: [['方案文档','#F59E0B','folder'],['设计规范','#3B82F6','folder'],['季度汇报','#10B981','slide'],['数据统计','#059669','sheet'],['会议纪要','#6366F1','note'],['图片归档','#EC4899','img'],['参考书库','#0EA5E9','book'],['成片导出','#14B8A6','film']], cols: 8 },
      { id: 3, name: '工作台', x: 100,  y: 345, w: 500, h: 350, t0: 1.55, items: [['代码工坊','#2563EB','code'],['命令终端','#1E293B','term'],['矢量画板','#8B5CF6','pen'],['交互原型','#EC4899','layers'],['性能分析','#6366F1','cpu'],['笔记库','#64748B','note'],['图表洞察','#22C55E','chart'],['思维导图','#EAB308','share']], cols: 4 },
      { id: 4, name: 'AI之家', x: 660,  y: 380, w: 520, h: 315, t0: 2.25, items: [['智能助手','#10B981','spark'],['编程搭档','#3B82F6','code'],['图像创意','#EC4899','img'],['语音合成','#F59E0B','mic'],['自动化流','#06B6D4','share'],['本地推理','#14B8A6','cpu']], cols: 4 }
    ];

    let curX = 1480, curY = 580, clicking = false;
    for (const b of boxes) {
      if (lt >= b.t0 && lt < b.t0 + 0.65) {
        const p = easeInOut((lt - b.t0) / 0.56);
        curX = 52 + lerp(b.x, b.x + b.w, p);
        curY = 114 + lerp(b.y, b.y + b.h, p);
        clicking = p < 0.92;
      }
    }
    if (lt >= 3.0) {
      const fp = easeInOut(seg(lt, 3.0, 4.4));
      curX = 52 + lerp(1480, 960, fp);
      curY = 114 + lerp(560, 210, fp);
      clicking = fp > 0.05 && fp < 0.92;
    }

    const drawnCount = boxes.filter(b => lt >= b.t0).length;
    const isDropPhase = lt >= 3.0;
    const revealWipe = seg(lt, 0, 0.35);

    stage.innerHTML = `
      ${comicBgHTML('#2B6CEE', false, lt)}
      ${topChapterBarHTML('02 · 实操一：拉框归位', isDropPhase ? '拖入散落文件夹 · 自动对齐成网格' : `按住鼠标连拉第 ${Math.max(1, drawnCount)} / 4 个分区框`, '#2B6CEE', lt / 0.35)}

      <div style="position:absolute;left:52px;top:114px;width:1816px;height:756px;border:5px solid #141416;box-shadow:10px 10px 0 #141416;overflow:hidden;background:#182032;">
        <canvas id="sc02" width="1816" height="756" style="width:1816px;height:756px;display:block;"></canvas>
        <div style="position:absolute;right:26px;top:22px;background:#FACC15;color:#141416;border:3.5px solid #141416;box-shadow:5px 5px 0 #141416;
          padding:8px 18px;font-family:'AlibabaBlack';font-size:22px;">
          ${isDropPhase ? '文件夹自动落位中…' : `已拉出分区：${drawnCount} / 4`}
        </div>
      </div>

      <svg width="1920" height="1080" style="position:absolute;inset:0;pointer-events:none;z-index:29;">
        ${lt >= 3.05 ? handArrowSVG(1560, 680, 1340, 500, 1060, 290, '#FF4D2E', (lt - 3.05) / 0.55) : ''}
        ${lt >= 3.35 ? handArrowSVG(1450, 740, 1100, 680, 860, 560, '#2B6CEE', (lt - 3.35) / 0.55) : ''}
        ${cursorSVG(curX, curY, clicking, '#2B6CEE')}
      </svg>

      ${flexSubtitleHTML({
        x: 52, y: 904, w: 1816,
        tag: 'STEP 01 · DRAG & ORGANIZE', tagBg: '#2B6CEE',
        headline: '桌面上直接框选建区 1 → 2 → 3 → 4，文件夹一拖即整齐归位',
        sub: '无需新建目录搬运文件，直接在图 2 原生壁纸层上无痛划分工作领地',
        pill: `BOX ${Math.max(1, drawnCount)} / 4`, pillBg: '#141416',
        enter: lt / 0.35
      })}

      ${revealWipe < 1 ? `<div style="position:absolute;inset:0;background:linear-gradient(125deg, #2B6CEE 0%, #38BDF8 65%, #FACC15 100%);border-right:10px solid #141416;transform:translateX(${lerp(0, -1980, easeOut(revealWipe)).toFixed(1)}px) skewX(-6deg);z-index:50;"></div>` : ''}
    `;

    const ctx = document.getElementById('sc02').getContext('2d');
    const W = 1816, H = 756;
    window.drawWallpaper(ctx, W, H);

    // Draw the 4 dragged boxes continuously growing, then receiving animated flying folders
    for (const b of boxes) {
      if (lt < b.t0) continue;
      const p = clamp((lt - b.t0) / 0.56);
      const isDone = lt >= b.t0 + 0.56;
      const cw = b.w * (isDone ? 1 : easeInOut(p));
      const ch = b.h * (isDone ? 1 : easeInOut(p));
      if (isDone) {
        const dropProgress = seg(lt, 3.0 + b.id * 0.14, 4.35);
        window.drawSingleOpticalZone(ctx, W, H, { x: b.x, y: b.y, w: b.w, h: b.h }, {
          name: b.name,
          style: 'blur',
          fillRgb: [214, 198, 162],
          opacityPct: 44,
          blurStrength: 2,
          radius: 14,
          borderWidth: 1.8,
          items: dropProgress > 0.85 ? b.items : [],
          cols: b.cols,
          showIcons: dropProgress > 0.85,
          t: lt
        });
      } else {
        ctx.save();
        ctx.beginPath(); ctx.roundRect(b.x, b.y, Math.max(20, cw), Math.max(20, ch), 10);
        ctx.fillStyle = 'rgba(43, 108, 238, 0.25)'; ctx.fill();
        ctx.strokeStyle = '#FFFFFF'; ctx.lineWidth = 3; ctx.setLineDash([10, 6]); ctx.stroke();
        ctx.restore();
      }
    }

    // Loose folders scattered on right-bottom that fly into zones sequentially between t=2.95 and 4.4s
    const loosePool = [
      ['方案文档', '#F59E0B', 'folder', 1380, 420, 795, 190, 0],
      ['设计规范', '#3B82F6', 'folder', 1500, 460, 910, 190, 1],
      ['季度汇报', '#10B981', 'slide',  1620, 410, 1030, 190, 2],
      ['图片归档', '#EC4899', 'img',    1430, 560, 1150, 190, 3],
      ['代码工坊', '#2563EB', 'code',   1570, 600, 165, 430, 4],
      ['矢量画板', '#8B5CF6', 'pen',    1690, 530, 390, 430, 5],
      ['智能助手', '#10B981', 'spark',  1320, 640, 725, 470, 6],
      ['在线会议', '#3B82F6', 'video',  1490, 340, 275, 190, 7]
    ];
    for (const [label, col, kind, sx, sy, tx, ty, idx] of loosePool) {
      const fStart = 2.95 + idx * 0.14;
      const fp = easeInOut(seg(lt, fStart, fStart + 0.68));
      if (fp >= 0.99) continue; // landed inside zone grid
      const arc = Math.sin(fp * Math.PI) * -75;
      const fx = lerp(sx, tx, fp);
      const fy = lerp(sy, ty, fp) + arc;
      ctx.save();
      ctx.fillStyle = col;
      ctx.shadowColor = 'rgba(0,0,0,0.35)'; ctx.shadowBlur = 8;
      ctx.beginPath(); ctx.roundRect(fx - 22, fy - 22, 44, 44, 11); ctx.fill();
      window.drawMiniGlyph(ctx, fx, fy, 44, kind);
      ctx.fillStyle = '#FFF'; ctx.font = '700 13px AlibabaPuHuiTi'; ctx.textAlign = 'center';
      ctx.shadowColor = 'rgba(0,0,0,0.75)'; ctx.shadowBlur = 4;
      ctx.fillText(label, fx, fy + 28);
      ctx.restore();
    }
  }

  // S03 (9.5 - 13.5s): Typing box names + Continuous bevel radius & overall opacity tuning landing on Image 1 look
  function renderS03(stage, lt) {
    // 0.0-1.4s: typing names in all 4 boxes; 1.4-2.8s: bevel radius sweep 8->54->31px; 2.6-4.0s: opacity sweep 18%->76%->48%
    const namesDone = seg(lt, 0.1, 1.35);
    const liveRadius = lt < 1.3 ? 12 : (lt < 2.2 ? Math.round(lerp(12, 54, easeInOut(seg(lt, 1.3, 2.2)))) : Math.round(lerp(54, 31, easeInOut(seg(lt, 2.2, 3.0)))));
    const liveOpacity = lt < 2.3 ? 44 : (lt < 3.2 ? Math.round(lerp(44, 78, easeInOut(seg(lt, 2.3, 3.2)))) : Math.round(lerp(78, 48, easeInOut(seg(lt, 3.2, 3.9)))));

    // Cursor moves smoothly between the two slider thumbs on right inspector
    const curX = lt < 1.3 ? 980 : (lt < 2.4 ? lerp(1460, 1730, seg(lt, 1.3, 2.2)) : lerp(1480, 1660, seg(lt, 2.4, 3.6)));
    const curY = lt < 1.3 ? 210 : (lt < 2.4 ? 515 : 615);

    stage.innerHTML = `
      ${comicBgHTML('#FF4D2E', false, lt)}
      ${topChapterBarHTML('03 · 实操续：命名与手感', '逐框打字命名 · 连续调节倒角圆角与整体透明度', '#FF4D2E', lt / 0.35)}

      <div style="position:absolute;left:52px;top:114px;width:1300px;height:756px;border:5px solid #141416;box-shadow:10px 10px 0 #141416;overflow:hidden;background:#182032;">
        <canvas id="sc03" width="1300" height="756" style="width:1300px;height:756px;display:block;"></canvas>
      </div>

      <!-- Right synced comic parameter card -->
      <div style="position:absolute;left:1380px;top:114px;width:488px;height:756px;background:#FFF;border:5px solid #141416;box-shadow:10px 10px 0 #2B6CEE;padding:24px;display:flex;flex-direction:column;justify-content:space-between;">
        <div>
          <div style="background:#141416;color:#FFF;padding:6px 14px;display:inline-block;font-family:'AlibabaBlack';font-size:17px;margin-bottom:14px;">实时属性控制台</div>
          <div style="font-family:'AlibabaBlack';font-size:28px;color:#141416;line-height:1.25;">一拉即可，名字、倒角与通透度所见即所得</div>
        </div>

        <div style="background:#FAF7F0;border:3.5px solid #141416;padding:18px;">
          <div style="font-size:16px;font-weight:700;color:#475569;margin-bottom:6px;">01 · 框标题命名中</div>
          <div style="background:#FFF;border:3px solid #141416;padding:10px 14px;font-family:'AlibabaBlack';font-size:24px;color:#2B6CEE;">
            ${['通讯站','文件夹','工作台','AI之家'][Math.min(3, Math.floor(lt * 2.8) % 4)]}${lt < 1.4 && Math.floor(lt * 6) % 2 === 0 ? '|' : ''}
          </div>
        </div>

        <div style="background:#EFF6FF;border:3.5px solid #141416;padding:18px;">
          <div style="display:flex;justify-content:space-between;font-family:'AlibabaBlack';font-size:20px;color:#141416;margin-bottom:10px;">
            <span>02 · 倒角圆角半径</span><span style="color:#2B6CEE;font-family:'ConsolasBold';">${liveRadius} px</span>
          </div>
          <div style="position:relative;height:14px;background:#CBD5E1;border:2.5px solid #141416;border-radius:99px;">
            <div style="width:${Math.round(liveRadius / 60 * 100)}%;height:100%;background:#2B6CEE;border-radius:99px;"></div>
            <div style="position:absolute;top:-7px;left:calc(${Math.round(liveRadius / 60 * 100)}% - 12px);width:24px;height:24px;background:#FFF;border:3.5px solid #141416;border-radius:50%;"></div>
          </div>
        </div>

        <div style="background:#FEF2F2;border:3.5px solid #141416;padding:18px;">
          <div style="display:flex;justify-content:space-between;font-family:'AlibabaBlack';font-size:20px;color:#141416;margin-bottom:10px;">
            <span>03 · 整体玻璃透明度</span><span style="color:#FF4D2E;font-family:'ConsolasBold';">${liveOpacity}%</span>
          </div>
          <div style="position:relative;height:14px;background:#CBD5E1;border:2.5px solid #141416;border-radius:99px;">
            <div style="width:${liveOpacity}%;height:100%;background:#FF4D2E;border-radius:99px;"></div>
            <div style="position:absolute;top:-7px;left:calc(${liveOpacity}% - 12px);width:24px;height:24px;background:#FFF;border:3.5px solid #141416;border-radius:50%;"></div>
          </div>
        </div>

        <div style="background:#FACC15;border:3.5px solid #141416;padding:14px 16px;font-family:'AlibabaBlack';font-size:19px;color:#141416;">
          默认预设已就绪：实景毛玻璃 · 48% · 31px
        </div>
      </div>

      <svg width="1920" height="1080" style="position:absolute;inset:0;pointer-events:none;z-index:29;">
        ${lt < 1.5 ? handArrowSVG(1440, 290, 1210, 210, 880, 195, '#2B6CEE', lt / 0.5) : handArrowSVG(1380, 560, 1250, 510, 1080, 440, '#FF4D2E', (lt - 1.5) / 0.5)}
        ${cursorSVG(curX, curY, lt >= 1.3, '#FF4D2E')}
      </svg>

      ${flexSubtitleHTML({
        x: 52, y: 904, w: 1816,
        tag: 'STEP 02 · CONTINUOUS TUNING', tagBg: '#141416',
        headline: '连续调节每个分区的倒角、整体透明度与命名，定格图 1 高级质感',
        sub: '所有参数滑动零卡顿，瞬间定型为你最舒服的「实景毛玻璃 · 48% · 31px 圆角」',
        pill: `R ${liveRadius}px · ${liveOpacity}%`, pillBg: '#2B6CEE',
        enter: lt / 0.35
      })}
    `;

    const ctx = document.getElementById('sc03').getContext('2d');
    const W = 1300, H = 756;
    window.drawWallpaper(ctx, W, H);
    const fourIds = ['comm', 'folder', 'work', 'ai'];
    const fourRects = {
      comm:   { x: 65,  y: 78,  w: 410, h: 200 },
      folder: { x: 525, y: 78,  w: 710, h: 200 },
      work:   { x: 65,  y: 325, w: 365, h: 375 },
      ai:     { x: 485, y: 360, w: 420, h: 340 }
    };
    fourIds.forEach((id, idx) => {
      const z = window.DESK_ZONES.find(d => d.id === id);
      const typingProgress = clamp((lt - idx * 0.28) / 0.45);
      const shownTitle = z.name.slice(0, Math.max(1, Math.round(z.name.length * typingProgress))) + (typingProgress < 1 ? '|' : '');
      window.drawSingleOpticalZone(ctx, W, H, fourRects[id], {
        name: shownTitle,
        style: 'blur',
        fillRgb: [214, 198, 162],
        opacityPct: liveOpacity,
        blurStrength: 2,
        radius: liveRadius * (W / 1920),
        borderWidth: 1.5,
        items: z.items.slice(0, 12),
        cols: Math.min(z.cols, 7),
        showIcons: true,
        t: lt
      });
    });
  }

  // S04 (13.5 - 18.0s): Core Reveal — User's Image 1 default Look × Image 2 Wallpaper across ALL 6 real zones
  function renderS04(stage, lt) {
    const enter = lt / 0.45;
    const zoom = lerp(0.95, 1.0, easeOut(lt / 2.2));
    stage.innerHTML = `
      ${comicBgHTML('#2B6CEE', false, lt)}
      ${topChapterBarHTML('04 · 核心默认预设', '图 2 清新壁纸 × 图 1 实景毛玻璃：6 大分区完全体亮相', '#2B6CEE', enter)}

      <div style="position:absolute;left:52px;top:114px;width:1260px;height:756px;border:5px solid #141416;box-shadow:10px 10px 0 #141416;overflow:hidden;transform:scale(${zoom.toFixed(4)});background:#111;">
        <canvas id="sc04" width="1260" height="756" style="width:1260px;height:756px;display:block;"></canvas>
      </div>

      <div style="position:absolute;left:1340px;top:114px;width:528px;height:756px;border:5px solid #141416;box-shadow:10px 10px 0 #FF4D2E;background:#FFF;padding:18px;display:flex;flex-direction:column;gap:14px;">
        <div style="display:flex;justify-content:space-between;align-items:center;">
          <span style="background:#FF4D2E;color:#FFF;border:3px solid #141416;padding:4px 12px;font-family:'AlibabaBlack';font-size:17px;">默认图 1 实景配置</span>
          <span style="font-family:'ConsolasBold';font-size:15px;color:#2B6CEE;">ui-pic1.jpg</span>
        </div>
        <div style="border:3px solid #141416;background:#FAF7F0;padding:4px;">
          <canvas id="ui04" width="484" height="330" style="width:100%;height:330px;display:block;"></canvas>
        </div>
        <div style="flex:1;background:#FAF7F0;border:3.5px solid #141416;padding:16px;display:flex;flex-direction:column;justify-content:space-between;">
          <div style="font-family:'AlibabaBlack';font-size:23px;color:#141416;">6 大分区已就位 · 图标全脱敏</div>
          <div style="font-size:17px;color:#3F3F46;font-weight:700;line-height:1.45;">
            通讯站 / 文件夹 / 工作台 / AI之家 / 基建区 / 娱乐场 —— 完美贴合桌面壁纸透光色泽，图标零遮挡。
          </div>
          <div style="display:flex;gap:8px;flex-wrap:wrap;font-family:'ConsolasBold';font-size:14px;">
            <span style="background:#EFF6FF;border:2px solid #141416;padding:4px 10px;">浓度 48%</span>
            <span style="background:#FEF3C7;border:2px solid #141416;padding:4px 10px;">背景模糊 2</span>
            <span style="background:#ECFDF5;border:2px solid #141416;padding:4px 10px;">圆角 31px</span>
          </div>
        </div>
      </div>

      <svg width="1920" height="1080" style="position:absolute;inset:0;pointer-events:none;z-index:29;">
        ${mechCalloutSVG(1445, 198, 1180, 62, '选中材质：实景毛玻璃', '#FACC15', '#141416', (lt - 0.6) / 0.5)}
        ${handArrowSVG(1410, 415, 1290, 360, 1180, 290, '#2B6CEE', (lt - 1.1) / 0.55)}
      </svg>

      ${flexSubtitleHTML({
        x: 52, y: 904, w: 1816,
        tag: 'DEFAULT PRESET · 图1 × 图2', tagBg: '#FF4D2E',
        headline: '暖沙实景毛玻璃温柔融入吉卜力蓝天壁纸，秩序与通透一步到位',
        sub: '所有图标替换为通用脱敏工作流图标，真实屏幕比例 1:1 映射桌面布局',
        pill: '6 ZONES ACTIVE', pillBg: '#141416',
        enter
      })}
    `;

    const ctx = document.getElementById('sc04').getContext('2d');
    window.drawDesktopZonesScene(ctx, 1260, 756, {
      t: lt, style: 'blur', fillRgb: [214, 198, 162], opacityPct: 48, blurStrength: 2, radius: 31, borderWidth: 1.5, taskbarMode: 'acrylic'
    });
    drawUiContain('ui04', IMGS.u1);
  }

  // S05 (18.0 - 25.0s): Hands-on 2 — Border Drag Window Resize + Multi-Select & Shape/Position Live Alignment
  function renderS05(stage, lt) {
    // 0-2.6s: Settings window resizes cleanly by dragging right/bottom edge (800->1020px);
    // 2.6-7.0s: Multi-select zone alignment morphs shape (w/h) & slides positions cleanly along snap guides!
    const resizeP = easeInOut(seg(lt, 0.35, 2.2));
    const alignP = easeInOut(seg(lt, 3.0, 6.2));
    const curX = lt < 2.5 ? lerp(890, 1080, resizeP) : (lt < 3.6 ? lerp(1080, 560, seg(lt, 2.5, 3.6)) : lerp(560, 420, seg(lt, 3.6, 5.2)));
    const curY = lt < 2.5 ? lerp(730, 820, resizeP) : lerp(820, 685, seg(lt, 2.5, 4.0));
    const winW = Math.round(lerp(760, 960, resizeP));
    const winH = Math.round(lerp(600, 725, resizeP));

    // Synchronized shape + position offsets cleanly animating from skewed -> crisp grid alignment
    const posOffsets = {
      folder: { dx: lerp(-0.02, 0, alignP), dy: lerp(-0.015, 0, alignP), dw: lerp(-0.03, 0, alignP), dh: 0 },
      work:   { dx: 0, dy: lerp(0.025, 0, alignP), dw: lerp(-0.025, 0, alignP), dh: lerp(-0.04, 0, alignP) },
      infra:  { dx: lerp(0.015, 0, alignP), dy: lerp(0.02, 0, alignP), dw: lerp(-0.02, 0, alignP), dh: 0 }
    };

    stage.innerHTML = `
      ${comicBgHTML('#2B6CEE', false, lt)}
      ${topChapterBarHTML('05 · 实操二：窗口拉伸与智能对齐', lt < 2.6 ? '真实设置界面边框自由拖拽 · 不遮挡任务栏' : '多选分区形状 / 位置动态齐平 · 磁吸参考线实时锁定', '#2B6CEE', lt / 0.35)}

      <!-- Left: Resizable Real Settings Window (page0-single -> page0-multi-bottom) -->
      <div style="position:absolute;left:52px;top:114px;width:${winW}px;height:${winH}px;border:5px solid #141416;box-shadow:10px 10px 0 #141416;border-radius:14px;background:#FFF;overflow:hidden;z-index:18;">
        <canvas id="ui05" width="${winW}" height="${winH}" style="width:100%;height:100%;display:block;background:#FFF;"></canvas>
        <!-- Highlighted resize corner handle indicator -->
        <div style="position:absolute;right:0;bottom:0;width:28px;height:28px;background:#FF4D2E;border-left:3px solid #141416;border-top:3px solid #141416;display:flex;align-items:center;justify-content:center;color:#FFF;font-family:'ConsolasBold';font-size:15px;">↘</div>
      </div>

      <!-- Right: Live Synchronized Desktop Viewport showing dynamic shape & alignment -->
      <div style="position:absolute;right:52px;top:128px;width:850px;height:560px;border:5px solid #141416;box-shadow:10px 10px 0 #FF4D2E;overflow:hidden;background:#111;z-index:16;">
        <canvas id="sc05" width="850" height="560" style="width:850px;height:560px;display:block;"></canvas>
        <div style="position:absolute;left:16px;top:16px;background:#FACC15;border:3px solid #141416;padding:4px 12px;font-family:'AlibabaBlack';font-size:17px;color:#141416;">
          ${alignP < 0.95 ? '正在连续调整尺寸与位置…' : '对齐完成 · 网格零误差'}
        </div>
      </div>

      ${flexSubtitleHTML({
        x: 1038, y: 716, w: 830,
        tag: 'RESIZE + ALIGNMENT', tagBg: '#2B6CEE',
        headline: '设置窗任意拉伸缩放，多选分区一键等宽齐平',
        sub: '实时磁吸参考线校准边界与大小，拒绝歪斜重叠',
        pill: `${winW}×${winH} ↔ SNAP`, pillBg: '#141416',
        enter: lt / 0.35
      })}

      <svg width="1920" height="1080" style="position:absolute;inset:0;pointer-events:none;z-index:30;">
        ${lt < 2.6 ? mechCalloutSVG(52 + winW - 8, 114 + winH - 8, 52 + winW - 180, 114 + winH + 22, '8 方向边缘自由拖拽缩放', '#FACC15', '#141416', (lt - 0.3) / 0.5) : ''}
        ${lt >= 2.7 ? handArrowSVG(690, 560, 890, 490, 1160, 390, '#FF4D2E', (lt - 2.7) / 0.5) : ''}
        ${cursorSVG(curX, curY, lt < 2.2 || (lt > 3.2 && lt < 5.5), '#FF4D2E')}
      </svg>
    `;

    const ctx = document.getElementById('sc05').getContext('2d');
    const W = 850, H = 560;
    drawUiContain('ui05', lt < 2.7 ? IMGS.p0 : IMGS.p0m);
    window.drawDesktopZonesScene(ctx, W, H, {
      t: lt, style: 'blur', fillRgb: [214, 198, 162], opacityPct: 48, blurStrength: 2, radius: 31,
      posOffsets, highlightIds: lt >= 2.7 ? ['folder', 'work', 'infra'] : [], taskbarMode: 'acrylic'
    });
    if (lt >= 2.8) {
      ctx.save();
      ctx.strokeStyle = '#38BDF8';
      ctx.lineWidth = 2.4;
      ctx.setLineDash([8, 6]);
      ctx.beginPath();
      ctx.moveTo(W * 0.0449, 0); ctx.lineTo(W * 0.0449, H);
      ctx.moveTo(0, H * 0.1008); ctx.lineTo(W, H * 0.1008);
      ctx.moveTo(0, H * 0.4208); ctx.lineTo(W, H * 0.4208);
      ctx.stroke();
      ctx.restore();
    }
  }

  // S06 (25.0 - 32.5s): Live Wallpaper Sample Click + Continuous Wipe across Real Blur -> Frosted -> Acrylic
  function renderS06(stage, lt) {
    // 0-1.6s: Cursor clicks '采样动态壁纸' on ui-pic1.jpg -> cyan ripple over desktop;
    // 1.6-7.5s: Continuous vertical wipe slider sweeps smoothly from Blur 2 (Img1) -> Frosted Glass (磨砂) -> Acrylic (亚克力微粒)
    const sampleHit = seg(lt, 0.85, 1.85);
    const wipePhase = lt < 1.8 ? 0 : easeInOut(seg(lt, 1.8, 4.6));
    const wipePhase2 = lt < 4.6 ? 0 : easeInOut(seg(lt, 4.6, 7.2));

    const leftMode  = lt < 4.6 ? { key: 'blur',    label: '实景毛玻璃 (默认图1 · 模糊2)', fill: [214,198,162], blur: 2, op: 48 }
                               : { key: 'frosted', label: '极简磨砂玻璃 (深雾柔霜)',    fill: [244,248,255], blur: 9, op: 64 };
    const rightMode = lt < 4.6 ? { key: 'frosted', label: '极简磨砂玻璃 (深雾柔霜)',    fill: [244,248,255], blur: 9, op: 64 }
                               : { key: 'acrylic', label: 'Fluent 亚克力 (128px 微噪点)', fill: [224,236,248], blur: 12, op: 56 };

    const splitRatio = lt < 1.8 ? 1.0 : (lt < 4.6 ? lerp(1.0, 0.0, wipePhase) : lerp(1.0, 0.0, wipePhase2));
    const splitPx = Math.round(1240 * splitRatio);

    stage.innerHTML = `
      ${comicBgHTML('#2B6CEE', false, lt)}
      ${topChapterBarHTML('06 · 实操三：动态壁纸采样与质感卷帘', '一键抓帧适配动态壁纸 · 实景毛玻璃 ↔ 磨砂 ↔ 亚克力连续对比', '#2B6CEE', lt / 0.35)}

      <!-- Main Optical Wipe Stage -->
      <div style="position:absolute;left:52px;top:114px;width:1240px;height:756px;border:5px solid #141416;box-shadow:10px 10px 0 #141416;overflow:hidden;background:#111;">
        <canvas id="sc06" width="1240" height="756" style="width:1240px;height:756px;display:block;"></canvas>
        ${lt >= 1.8 ? `
          <div style="position:absolute;left:22px;top:20px;background:#FFF;border:3.5px solid #141416;padding:6px 14px;font-family:'AlibabaBlack';font-size:19px;color:#141416;">${leftMode.label}</div>
          <div style="position:absolute;right:22px;top:20px;background:#2B6CEE;border:3.5px solid #141416;padding:6px 14px;font-family:'AlibabaBlack';font-size:19px;color:#FFF;">${rightMode.label}</div>
        ` : ''}
      </div>

      <!-- Right Real UI Panel + Capture Trigger Highlight -->
      <div style="position:absolute;left:1322px;top:114px;width:546px;height:560px;border:5px solid #141416;box-shadow:10px 10px 0 #FF4D2E;background:#FFF;padding:14px;display:flex;flex-direction:column;gap:12px;">
        <canvas id="ui06" width="514" height="350" style="width:100%;height:350px;display:block;border:2px solid #E2E8F0;background:#FFF;"></canvas>
        <div style="background:#FAF7F0;border:3px solid #141416;padding:14px 16px;flex:1;display:flex;flex-direction:column;justify-content:center;gap:6px;">
          <div style="font-family:'AlibabaBlack';font-size:21px;color:#141416;">动态壁纸也能真毛玻璃！</div>
          <div style="font-size:16px;font-weight:700;color:#475569;">点按黑色「采样动态壁纸」，0.4 秒抓帧后，高斯模糊与 Fluent 微粒噪点全部实时还原壁纸本色。</div>
        </div>
      </div>

      ${flexSubtitleHTML({
        x: 1322, y: 700, w: 546,
        tag: 'OPTICAL MATERIAL', tagBg: '#FF4D2E',
        headline: '拒绝假透明，每一寸都在真实模糊壁纸',
        sub: '实景毛玻璃 / 极简磨砂 / 亚克力无缝卷帘渐变',
        enter: lt / 0.35
      })}

      ${flexSubtitleHTML({
        x: 52, y: 904, w: 1240,
        tag: 'CONTINUOUS WIPE', tagBg: '#141416',
        headline: '连续卷帘实时对比：默认模糊 → 深雾磨砂 → 细腻亚克力',
        sub: '告别生硬切图对比，随光线与颗粒实时过渡',
        pill: lt >= 4.6 ? 'ACRYLIC' : lt >= 1.8 ? 'FROSTED' : 'SAMPLING', pillBg: '#2B6CEE',
        enter: lt / 0.35
      })}

      <svg width="1920" height="1080" style="position:absolute;inset:0;pointer-events:none;z-index:30;">
        ${lt < 2.2 ? handArrowSVG(1560, 560, 1690, 520, 1790, 418, '#FF4D2E', lt / 0.5) : ''}
        ${lt >= 1.8 ? mechCalloutSVG(52 + splitPx, 490, 52 + Math.min(920, Math.max(260, splitPx)), 198, '实时光学材质卷帘分割线', '#FACC15', '#141416', (lt - 1.8) / 0.4) : ''}
        ${cursorSVG(lt < 1.8 ? 1796 : 52 + splitPx, lt < 1.8 ? 416 : 490, lt >= 0.7 && lt <= 1.2, '#FF4D2E')}
      </svg>
    `;

    const ctx = document.getElementById('sc06').getContext('2d');
    const W = 1240, H = 756;
    drawUiContain('ui06', IMGS.u1);

    // Left clip
    ctx.save();
    ctx.beginPath(); ctx.rect(0, 0, splitPx, H); ctx.clip();
    window.drawDesktopZonesScene(ctx, W, H, {
      t: lt, style: leftMode.key, fillRgb: leftMode.fill, opacityPct: leftMode.op, blurStrength: leftMode.blur, radius: 31, taskbarMode: 'acrylic'
    });
    ctx.restore();

    // Right clip
    if (splitPx < W) {
      ctx.save();
      ctx.beginPath(); ctx.rect(splitPx, 0, W - splitPx, H); ctx.clip();
      window.drawDesktopZonesScene(ctx, W, H, {
        t: lt, style: rightMode.key, fillRgb: rightMode.fill, opacityPct: rightMode.op, blurStrength: rightMode.blur, radius: 31, taskbarMode: 'acrylic'
      });
      ctx.restore();

      // Comic wipe divider handle
      ctx.fillStyle = '#FACC15';
      ctx.strokeStyle = '#141416';
      ctx.lineWidth = 4;
      ctx.fillRect(splitPx - 3, 0, 6, H);
      ctx.beginPath(); ctx.arc(splitPx, H * 0.5, 22, 0, Math.PI * 2); ctx.fill(); ctx.stroke();
      ctx.fillStyle = '#141416'; ctx.font = '900 18px ConsolasBold'; ctx.textAlign = 'center'; ctx.textBaseline = 'middle';
      ctx.fillText('↔', splitPx, H * 0.5);
    }

    // Sampling flash wave over wallpaper when clicked
    if (sampleHit > 0 && sampleHit < 1) {
      ctx.save();
      ctx.strokeStyle = `rgba(56, 189, 248, ${(1 - sampleHit).toFixed(2)})`;
      ctx.lineWidth = 10 * (1 - sampleHit) + 2;
      ctx.beginPath();
      ctx.arc(W * 0.5, H * 0.5, sampleHit * W * 0.78, 0, Math.PI * 2);
      ctx.stroke();
      ctx.restore();
    }
  }

  // S07 (32.5 - 39.5s): Continuous Morphing: Liquid Mirror Glass (sweeping light) -> Classic Picture Frame -> Floating Soft Shadow Card
  function renderS07(stage, lt) {
    // 0-2.5s: 镜面/液态玻璃 (sweeping reflection + chromatic bevel);
    // 2.5-4.7s: 普通相框 (极清线框 Outline, crystal transparency + growing frame border);
    // 4.7-7.0s: 投影卡片 (柔光卡片 + continuous shadow blur & elevation ramp!)
    let curStyle = 'mirror', cardTag = '镜面液态玻璃 · 扫光折光', blurAmt = 3, borderW = 2.2, shadowAmt = 0.25, elevDy = 0, opPct = 44;
    if (lt >= 2.5 && lt < 4.7) {
      const p = easeInOut(seg(lt, 2.5, 3.2));
      curStyle = 'frame';
      cardTag = '普通相框 · 极清线框';
      blurAmt = lerp(3, 0, p);
      borderW = lerp(1.5, 4.6, wave010(lt, 2.6, 3.8, 4.65));
      opPct = lerp(44, 16, p);
      shadowAmt = 0.1;
    } else if (lt >= 4.7) {
      const p = easeInOut(seg(lt, 4.7, 6.2));
      curStyle = 'card';
      cardTag = '投影质感 · 立体渐强浮起';
      blurAmt = lerp(0, 6, p);
      borderW = 1.6;
      opPct = lerp(35, 68, p);
      shadowAmt = lerp(0.1, 2.2, p);
      elevDy = lerp(0, -0.016, p);
    }

    const activeCardIdx = lt < 2.5 ? 2 : lt < 4.7 ? 4 : 5;
    const posOffsets = elevDy !== 0 ? {
      comm: { dy: elevDy }, folder: { dy: elevDy }, work: { dy: elevDy }, ai: { dy: elevDy }, infra: { dy: elevDy }, fun: { dy: elevDy }
    } : null;

    stage.innerHTML = `
      ${comicBgHTML('#FF4D2E', false, lt)}
      ${topChapterBarHTML('07 · 材质流变：镜面 · 相框 · 投影', `当前动态效果：${cardTag}`, '#FF4D2E', lt / 0.35)}

      <div style="position:absolute;left:52px;top:114px;width:1280px;height:756px;border:5px solid #141416;box-shadow:10px 10px 0 #141416;overflow:hidden;background:#111;">
        <canvas id="sc07" width="1280" height="756" style="width:1280px;height:756px;display:block;"></canvas>
        <div style="position:absolute;left:22px;top:20px;background:#141416;color:#FACC15;border:3.5px solid #FACC15;padding:7px 16px;font-family:'AlibabaBlack';font-size:21px;">
          ${cardTag}
        </div>
      </div>

      <!-- Right synced Real Material Selector (page1-appearance.png) + live metrics -->
      <div style="position:absolute;left:1360px;top:114px;width:508px;height:756px;border:5px solid #141416;box-shadow:10px 10px 0 #2B6CEE;background:#FFF;padding:18px;display:flex;flex-direction:column;gap:14px;">
        <div style="font-family:'AlibabaBlack';font-size:22px;color:#141416;">真实「视觉材质」六选一</div>
        <div style="border:3px solid #141416;background:#F8FAFC;padding:6px;">
          <canvas id="ui07" width="456" height="348" style="width:100%;height:348px;display:block;background:#FFF;"></canvas>
        </div>
        <div style="display:grid;grid-template-columns:1fr 1fr;gap:10px;font-family:'AlibabaBlack';font-size:17px;">
          ${[
            ['纯净半透明', false], ['亚克力玻璃', false],
            ['液态镜面', activeCardIdx === 2], ['实景毛玻璃', false],
            ['极清相框', activeCardIdx === 4], ['柔光投影', activeCardIdx === 5]
          ].map(([nm, on]) => `
            <div style="border:3px solid #141416;padding:10px 12px;background:${on ? '#2B6CEE' : '#FAF7F0'};color:${on ? '#FFF' : '#141416'};">${on ? '▶ ' : ''}${nm}</div>
          `).join('')}
        </div>
        <div style="flex:1;background:#FAF7F0;border:3px solid #141416;padding:14px 16px;font-size:16px;font-weight:700;color:#3F3F46;display:flex;align-items:center;">
          ${lt < 2.5 ? '镜面高光斜扫 + 彩虹色散玻璃亮边' : lt < 4.7 ? '壁纸零模糊直透 + 线框粗细连续加粗' : `柔光外投影连续放大至 ${(shadowAmt * 16).toFixed(0)}px，卡片浮起立体感`}
        </div>
      </div>

      <svg width="1920" height="1080" style="position:absolute;inset:0;pointer-events:none;z-index:30;">
        ${handArrowSVG(1355, 385, 1180, 320, 990, 260, '#FACC15', (lt - 0.3) / 0.5)}
        ${cursorSVG(lt < 2.5 ? 1740 : lt < 4.7 ? 1605 : 1765, lt < 2.5 ? 275 : 325, true, '#2B6CEE')}
      </svg>

      ${flexSubtitleHTML({
        x: 52, y: 904, w: 1816,
        tag: 'MATERIAL EVOLUTION', tagBg: '#141416',
        headline: '镜面流光 ↔ 极清画框 ↔ 立体投影：每种玻璃质感都平滑演进',
        sub: '拒绝静态两图硬切！镜面高光随时间扫过，线框与外投影连续蓄力释放',
        pill: curStyle.toUpperCase(), pillBg: '#FF4D2E',
        enter: lt / 0.35
      })}
    `;

    const ctx = document.getElementById('sc07').getContext('2d');
    drawUiContain('ui07', IMGS.p1);
    window.drawDesktopZonesScene(ctx, 1280, 756, {
      t: lt, style: curStyle, fillRgb: [214, 198, 162], opacityPct: opPct, blurStrength: blurAmt, radius: 31,
      borderWidth: borderW, shadowStrength: shadowAmt, posOffsets, taskbarMode: 'acrylic'
    });
  }

  // S08 (39.5 - 47.5s): Continuous Real-Time Dynamic Sliders (Shape/Position/Title/CornerRadius/Opacity/BorderWidth)
  function renderS08(stage, lt) {
    // 0-2.0s: Corner radius 0 -> 58 -> 31;
    // 2.0-4.0s: Border width 0.5 -> 5.0 -> 1.4;
    // 4.0-6.0s: Opacity 14% -> 80% -> 48%;
    // 6.0-8.0s: Title font scale 0.78 -> 1.35 -> 1.0 + Title style pill/bar morph + subtle shape breathing!
    const rad = lt < 2.0 ? Math.round(lerp(0, 58, wave010(lt, 0, 1.0, 2.0)) * 0.5 + lerp(6, 56, seg(lt, 0.2, 1.3))) : 31;
    const effRad = lt < 2.0 ? Math.round(lerp(4, 58, Math.sin(seg(lt, 0, 2.0) * Math.PI))) : 31;
    const effBw = lt >= 2.0 && lt < 4.0 ? Number(lerp(0.4, 5.2, Math.sin(seg(lt, 2.0, 4.0) * Math.PI)).toFixed(1)) : 1.5;
    const effOp = lt >= 4.0 && lt < 6.0 ? Math.round(lerp(16, 82, Math.sin(seg(lt, 4.0, 6.0) * Math.PI))) : 48;
    const effTitleScale = lt >= 6.0 ? Number(lerp(0.85, 1.38, Math.sin(seg(lt, 6.0, 8.0) * Math.PI)).toFixed(2)) : 1.0;
    const titleStyle = lt < 6.4 ? 'plain' : lt < 7.2 ? 'bar' : 'pill';
    const shapeBreathing = lt >= 6.0 ? Math.sin(seg(lt, 6.0, 8.0) * Math.PI) * 0.025 : 0;

    const focusRow = lt < 2.0 ? 0 : lt < 4.0 ? 1 : lt < 6.0 ? 2 : 3;

    stage.innerHTML = `
      ${comicBgHTML('#2B6CEE', false, lt)}
      ${topChapterBarHTML('08 · 实操四：全维度连续调节', '圆角 · 边框粗细 · 整体透明度 · 标题排版与形状全动态联动', '#2B6CEE', lt / 0.35)}

      <!-- Left: Synced Parameter Console with Real UI Header -->
      <div style="position:absolute;left:52px;top:114px;width:540px;height:756px;border:5px solid #141416;box-shadow:10px 10px 0 #141416;background:#FFF;padding:20px;display:flex;flex-direction:column;justify-content:space-between;">
        <div style="border:3px solid #141416;padding:4px;background:#FAF7F0;">
          <canvas id="ui08" width="490" height="200" style="width:100%;height:200px;display:block;background:#FFF;"></canvas>
        </div>

        ${[
          ['圆角角度（0–60 px）', `${effRad} px`, (effRad / 60) * 100, '#2B6CEE', focusRow === 0],
          ['边框粗细（0–5 px）', `${effBw.toFixed(1)} px`, (effBw / 5.2) * 100, '#FF4D2E', focusRow === 1],
          ['整体透明度（10–85%）', `${effOp} %`, effOp, '#10B981', focusRow === 2],
          ['标题字号 & 样式', `${Math.round(22 * effTitleScale)} px · ${titleStyle.toUpperCase()}`, ((effTitleScale - 0.8) / 0.65) * 100, '#8B5CF6', focusRow === 3]
        ].map(([label, val, pct, col, active]) => `
          <div style="border:3.5px solid #141416;padding:13px 16px;background:${active ? '#FEF9C3' : '#FAF7F0'};box-shadow:${active ? '5px 5px 0 #141416' : 'none'};">
            <div style="display:flex;justify-content:space-between;font-family:'AlibabaBlack';font-size:18px;color:#141416;margin-bottom:8px;">
              <span>${active ? '▶ ' : ''}${label}</span>
              <span style="font-family:'ConsolasBold';color:${col};">${val}</span>
            </div>
            <div style="position:relative;height:12px;background:#E2E8F0;border:2px solid #141416;border-radius:99px;">
              <div style="width:${clamp(pct / 100, 0, 1) * 100}%;height:100%;background:${col};border-radius:99px;"></div>
              <div style="position:absolute;top:-6px;left:calc(${clamp(pct / 100, 0, 1) * 100}% - 10px);width:20px;height:20px;background:#FFF;border:3px solid #141416;border-radius:50%;"></div>
            </div>
          </div>
        `).join('')}
      </div>

      <!-- Right: Large Real-time Desktop Canvas reacting smoothly every frame -->
      <div style="position:absolute;left:620px;top:114px;width:1248px;height:756px;border:5px solid #141416;box-shadow:10px 10px 0 #2B6CEE;overflow:hidden;background:#111;">
        <canvas id="sc08" width="1248" height="756" style="width:1248px;height:756px;display:block;"></canvas>
      </div>

      <svg width="1920" height="1080" style="position:absolute;inset:0;pointer-events:none;z-index:30;">
        ${handArrowSVG(560, 385 + focusRow * 124, 610, 370 + focusRow * 110, 740, 290 + focusRow * 65, '#FF4D2E', 1)}
        ${cursorSVG(120 + clamp(([effRad/60, effBw/5.2, effOp/100, (effTitleScale-0.8)/0.65][focusRow]), 0, 1) * 400, 412 + focusRow * 122, true, '#2B6CEE')}
      </svg>

      ${flexSubtitleHTML({
        x: 52, y: 904, w: 1816,
        tag: 'ZERO STATIC JUMP-CUTS', tagBg: '#FF4D2E',
        headline: '滑块推到哪，桌面框实时变到哪：位置 · 大小 · 文字 · 圆角 · 边框同步响应',
        sub: '所调即所得的真实过程演示，每一帧参数变化都能在右侧壁纸桌面清晰看见',
        pill: ['RADIUS', 'BORDER', 'OPACITY', 'TITLE'][focusRow], pillBg: '#141416',
        enter: lt / 0.35
      })}
    `;

    const ctx = document.getElementById('sc08').getContext('2d');
    drawUiContain('ui08', IMGS.p1b);
    window.drawDesktopZonesScene(ctx, 1248, 756, {
      t: lt,
      style: 'blur',
      fillRgb: [214, 198, 162],
      opacityPct: effOp,
      blurStrength: 2,
      radius: effRad,
      borderWidth: effBw,
      titleSizeScale: effTitleScale,
      titleStyle,
      posOffsets: shapeBreathing > 0 ? { folder: { dw: -shapeBreathing, dh: shapeBreathing * 0.8 }, ai: { dx: -shapeBreathing * 0.5, dw: shapeBreathing } } : null,
      taskbarMode: 'acrylic'
    });
  }

  // S09 (47.5 - 54.5s): Built-in Bottom Status Bar / Taskbar Control (7 States + Live TranslucentTB Morph)
  function renderS09(stage, lt) {
    // Taskbar continuously steps through Normal -> Clear -> Blur -> Acrylic (+ show_line toggle off)
    const tbModes = [
      { key: 'normal',  label: '正常 Normal (默认实色)', alpha: 0.88, line: true  },
      { key: 'clear',   label: '透明 Clear (壁纸草坪直透)', alpha: 0.08, line: false },
      { key: 'blur',    label: '模糊 Blur (柔和毛玻璃)',    alpha: 0.45, line: false },
      { key: 'acrylic', label: '亚克力 Acrylic (高级质感)', alpha: 0.54, line: false }
    ];
    const modeIdx = Math.min(3, Math.floor(lt / 1.72));
    const curTb = tbModes[modeIdx];
    const sceneIdx = Math.min(4, Math.floor(lt / 1.35));
    const scenes = ['在桌面时', '打开窗口', '最大化时', '开始菜单', '搜索菜单'];

    // Subtitle placed flexibly at LEFT-TOP/CENTER leaving bottom taskbar zoom lens 100% visible!
    stage.innerHTML = `
      ${comicBgHTML('#10B981', false, lt)}
      ${topChapterBarHTML('09 · 实操五：内置状态栏美化', '免翻找第三方软件！内置 TranslucentTB 七大场景实时调控', '#10B981', lt / 0.35)}

      <!-- Left: Flexible Floating Info & Telemetry -->
      <div style="position:absolute;left:52px;top:114px;width:540px;height:508px;display:flex;flex-direction:column;justify-content:space-between;">
        <div style="background:#FFF;border:5px solid #141416;box-shadow:10px 10px 0 #10B981;padding:22px;">
          <div style="background:#10B981;color:#FFF;border:3px solid #141416;display:inline-block;padding:4px 12px;font-family:'AlibabaBlack';font-size:17px;margin-bottom:8px;">TASKBAR ENGINE</div>
          <div style="font-family:'AlibabaBlack';font-size:32px;color:#141416;line-height:1.2;">底部状态栏 7 大状态一键切换</div>
          <div style="font-size:17px;font-weight:700;color:#475569;margin-top:8px;line-height:1.45;">
            一键自动化安装便携版并实时热重载，独立设定正常、不透明、纯透明、毛玻璃、亚克力及细线显隐。
          </div>
          <div style="display:flex;gap:8px;flex-wrap:wrap;margin-top:14px;">
            ${scenes.map((sn, i) => `
              <span style="border:3px solid #141416;padding:6px 12px;font-family:'AlibabaBlack';font-size:15px;background:${i === sceneIdx ? '#141416' : '#FAF7F0'};color:${i === sceneIdx ? '#FACC15' : '#141416'};">${sn}</span>
            `).join('')}
          </div>
        </div>

        <div style="background:#FACC15;border:5px solid #141416;box-shadow:6px 6px 0 #141416;padding:14px 20px;">
          <div style="font-family:'AlibabaBlack';font-size:21px;color:#141416;">当前状态栏材质 ▶ ${curTb.label}</div>
        </div>
      </div>

      <!-- Right: Real Settings Panel (page1-appearance-bottom) + Mini Desktop preview -->
      <div style="position:absolute;left:620px;top:114px;width:1248px;height:508px;border:5px solid #141416;box-shadow:10px 10px 0 #141416;background:#FFF;overflow:hidden;display:flex;">
        <div style="width:520px;height:100%;padding:12px;background:#FAF7F0;border-right:4px solid #141416;">
          <canvas id="ui09" width="496" height="486" style="width:100%;height:100%;display:block;background:#FFF;"></canvas>
        </div>
        <div style="flex:1;position:relative;background:#111;">
          <canvas id="sc09Main" width="724" height="510" style="width:100%;height:100%;display:block;"></canvas>
        </div>
      </div>

      <!-- Bottom Full-Width Zoomed Taskbar Magnifier Lens! -->
      <div style="position:absolute;left:52px;bottom:34px;width:1816px;height:386px;border:5px solid #141416;box-shadow:10px 10px 0 #2B6CEE;overflow:hidden;background:#0F172A;">
        <canvas id="sc09Zoom" width="1816" height="386" style="width:1816px;height:386px;display:block;"></canvas>
        <div style="position:absolute;left:24px;top:20px;background:#2B6CEE;color:#FFF;border:3.5px solid #141416;padding:6px 16px;font-family:'AlibabaBlack';font-size:21px;">
          任务栏实景放大镜 (2.5× ZOOM) · ${curTb.label}
        </div>
      </div>

      <svg width="1920" height="1080" style="position:absolute;inset:0;pointer-events:none;z-index:30;">
        ${handArrowSVG(1510, 585, 1340, 640, 1080, 790, '#FF4D2E', (lt - 0.3) / 0.5)}
        ${cursorSVG(660 + modeIdx * 90, 555, true, '#10B981')}
      </svg>
    `;

    const cMain = document.getElementById('sc09Main').getContext('2d');
    drawUiContain('ui09', IMGS.p1b);
    window.drawDesktopZonesScene(cMain, 724, 510, {
      t: lt, style: 'blur', fillRgb: [214, 198, 162], opacityPct: 48, blurStrength: 2, radius: 31,
      taskbarMode: curTb.key, taskbarAlpha: curTb.alpha, taskbarShowLine: curTb.line
    });

    // Draw zoomed bottom strip of Image 2 desktop + oversized crisp taskbar for crystal-clear material demo!
    const cz = document.getElementById('sc09Zoom').getContext('2d');
    const ZW = 1816, ZH = 386;
    const temp = document.createElement('canvas');
    temp.width = 1920; temp.height = 1080;
    const tc = temp.getContext('2d');
    window.drawDesktopZonesScene(tc, 1920, 1080, {
      t: lt, style: 'blur', fillRgb: [214, 198, 162], opacityPct: 48, blurStrength: 2, radius: 31,
      taskbarMode: curTb.key, taskbarAlpha: curTb.alpha, taskbarShowLine: curTb.line
    });
    cz.drawImage(temp, 0, 905, 1920, 175, 0, 0, ZW, ZH);
  }

  // S10 (54.5 - 59.5s): Global Shortcuts (Ctrl+Alt+H / Ctrl+Alt+B Pure Wallpaper to admire Image 2!)
  function renderS10(stage, lt) {
    // 0-1.6s: Show Shortcuts settings UI + Ctrl+Alt+H toggles zones only;
    // 1.8-4.2s: Ctrl+Alt+B Pure Wallpaper mode! Both zones & icons glide out cleanly leaving pure Image 2!;
    // 4.2-5.0s: Snap back!
    const hideZonesOnly = lt >= 0.7 && lt < 1.8;
    const pureMode = lt >= 2.0 && lt < 4.3;
    const zoneAlpha = hideZonesOnly ? clamp(1 - seg(lt, 0.7, 1.0)) : (pureMode ? clamp(1 - seg(lt, 2.0, 2.35)) : (lt >= 4.3 ? easeOut(seg(lt, 4.3, 4.75)) : 1));
    const showIcons = !pureMode || lt < 2.25 || lt >= 4.4;
    const tbHide = pureMode ? easeInOut(seg(lt, 2.0, 2.4)) * (1 - easeInOut(seg(lt, 4.2, 4.6))) : 0;
    const keyPress = lt >= 2.0 ? 'Ctrl + Alt + B' : 'Ctrl + Alt + H';

    stage.innerHTML = `
      ${comicBgHTML('#8B5CF6', false, lt)}
      ${topChapterBarHTML('10 · 实操六：全局快捷键与纯净壁纸', '随时隐藏分区，一键隐去图标独占图 2 绝美壁纸', '#8B5CF6', lt / 0.35)}

      <!-- Left: Real page3-shortcuts.png + Mechanical Keycaps -->
      <div style="position:absolute;left:52px;top:114px;width:620px;height:756px;border:5px solid #141416;box-shadow:10px 10px 0 #141416;background:#FFF;padding:18px;display:flex;flex-direction:column;gap:16px;">
        <div style="border:3px solid #141416;padding:4px;background:#FAF7F0;">
          <canvas id="ui10" width="570" height="420" style="width:100%;height:420px;display:block;background:#FFF;"></canvas>
        </div>
        <div style="background:#141416;color:#FFF;border:4px solid #141416;padding:18px;flex:1;display:flex;flex-direction:column;justify-content:space-between;">
          <div style="font-family:'AlibabaBlack';font-size:20px;color:#FACC15;">${lt >= 1.9 ? '⚡ 按下纯净壁纸热键：' : '⚡ 按下隐显分区热键：'}</div>
          <div style="display:flex;gap:10px;align-items:center;">
            ${keyPress.split(' + ').map(k => `
              <div style="background:#FFF;color:#141416;border:3.5px solid #141416;box-shadow:0 6px 0 #94A3B8;border-radius:10px;padding:10px 18px;font-family:'ConsolasBold';font-size:24px;transform:translateY(${(lt >= 0.7 && lt <= 1.1) || (lt >= 2.0 && lt <= 2.4) ? 4 : 0}px);">${k}</div>
            `).join('<span style="font-family:ConsolasBold;font-size:24px;color:#38BDF8;">+</span>')}
          </div>
          <div style="font-size:16px;color:#CBD5E1;">支持全热键自定义与一键冲突检测，不抢微信 / 系统按键</div>
        </div>
      </div>

      <!-- Right: Full Pure Wallpaper Demo Canvas -->
      <div style="position:absolute;left:700px;top:114px;width:1168px;height:756px;border:5px solid #141416;box-shadow:10px 10px 0 #8B5CF6;overflow:hidden;background:#111;">
        <canvas id="sc10" width="1168" height="756" style="width:1168px;height:756px;display:block;"></canvas>
        ${pureMode && lt > 2.35 && lt < 4.25 ? `
          <div style="position:absolute;right:26px;top:24px;background:#FACC15;color:#141416;border:4px solid #141416;box-shadow:5px 5px 0 #141416;padding:8px 18px;font-family:'AlibabaBlack';font-size:22px;">
            纯净壁纸模式 ON · 分区与图标全隐！
          </div>
        ` : ''}
      </div>

      <svg width="1920" height="1080" style="position:absolute;inset:0;pointer-events:none;z-index:30;">
        ${handArrowSVG(630, 560, 740, 520, 860, 440, '#FACC15', (lt - 0.5) / 0.5)}
      </svg>

      ${flexSubtitleHTML({
        x: 52, y: 904, w: 1816,
        tag: 'GLOBAL HOTKEYS', tagBg: '#8B5CF6',
        headline: '一键切换「隐显分区」或「纯净壁纸」，100% 独占高清动态壁纸',
        sub: '全热键列表开放自定义，想赏图、录屏、专注时一秒清空桌面干扰',
        pill: keyPress, pillBg: '#141416',
        enter: lt / 0.35
      })}
    `;

    const ctx = document.getElementById('sc10').getContext('2d');
    drawUiContain('ui10', IMGS.p3);
    window.drawDesktopZonesScene(ctx, 1168, 756, {
      t: lt, style: 'blur', fillRgb: [214, 198, 162], opacityPct: 48, blurStrength: 2, radius: 31,
      zoneAlpha, zoneScale: lerp(0.88, 1, zoneAlpha), showIcons, taskbarMode: 'acrylic', taskbarHide: tbHide
    });
  }

  // S11 (59.5 - 64.5s): Ultra-Lightweight Native C#/.NET Performance (65.0 MB -> 2.4 MB animated odometer)
  function renderS11(stage, lt) {
    // Animate closing settings -> auto memory trim rolling odometer 65.0 -> 2.4 MB!
    const trimP = easeInOut(seg(lt, 0.9, 2.8));
    const memMB = lerp(65.0, 2.4, trimP);
    const barW = lerp(65, 3, trimP);
    const slamBadge = spring(seg(lt, 2.8, 3.4), 10, 5.5);

    stage.innerHTML = `
      ${comicBgHTML('#10B981', lt > 2.75, lt)}
      ${topChapterBarHTML('11 · 轻量极速：告别臃肿', '关闭设置窗口自动释放工作集 · 常驻仅 ~2 MB 零感知', '#10B981', lt / 0.35)}

      <!-- Left: Real page4-general.png highlighting lightweight memory trim -->
      <div style="position:absolute;left:52px;top:114px;width:960px;height:756px;border:5px solid #141416;box-shadow:10px 10px 0 #141416;background:#FFF;padding:10px;">
        <canvas id="ui11" width="930" height="726" style="width:100%;height:100%;display:block;background:#FFF;"></canvas>
      </div>

      <!-- Right: Animated Mechanical Memory Telemetry & Advantages -->
      <div style="position:absolute;left:1042px;top:114px;width:826px;height:756px;display:flex;flex-direction:column;justify-content:space-between;">
        <div style="background:#141416;color:#FFF;border:5px solid #141416;box-shadow:10px 10px 0 #10B981;padding:30px 34px;">
          <div style="font-family:'ConsolasBold';font-size:18px;color:#34D399;letter-spacing:0.06em;">LIVE WORKING SET // 关闭设置后自动释放</div>
          <div style="display:flex;align-items:baseline;gap:16px;margin:14px 0;">
            <span style="font-family:'ConsolasBold';font-size:94px;color:${trimP > 0.85 ? '#34D399' : '#FACC15'};line-height:1;">${memMB.toFixed(1)}</span>
            <span style="font-family:'AlibabaBlack';font-size:36px;color:#CBD5E1;">MB</span>
            <span style="margin-left:auto;background:#10B981;color:#141416;padding:8px 18px;font-family:'AlibabaBlack';font-size:24px;transform:scale(${slamBadge.toFixed(3)});">轻若无物！</span>
          </div>
          <div style="height:18px;background:#334155;border:3px solid #FFF;border-radius:99px;overflow:hidden;">
            <div style="width:${barW.toFixed(1)}%;height:100%;background:#34D399;"></div>
          </div>
        </div>

        <div style="display:grid;grid-template-columns:1fr 1fr;gap:18px;">
          <div style="background:#FFF;border:4.5px solid #141416;box-shadow:7px 7px 0 #141416;padding:24px;">
            <div style="font-family:'ConsolasBold';font-size:44px;color:#2B6CEE;">0%</div>
            <div style="font-family:'AlibabaBlack';font-size:22px;color:#141416;margin-top:6px;">待机 CPU 占用</div>
            <div style="font-size:16px;font-weight:700;color:#475569;margin-top:4px;">纯原生 Win32 + C# 消息驱动，后台静默零轮询</div>
          </div>
          <div style="background:#FFF;border:4.5px solid #141416;box-shadow:7px 7px 0 #141416;padding:24px;">
            <div style="font-family:'ConsolasBold';font-size:44px;color:#FF4D2E;">100–250%</div>
            <div style="font-family:'AlibabaBlack';font-size:22px;color:#141416;margin-top:6px;">DPI 自适应锐利</div>
            <div style="font-size:16px;font-weight:700;color:#475569;margin-top:4px;">多屏切换与高分屏不发虚、开机极速自启</div>
          </div>
        </div>

        <div style="background:#FEF9C3;border:4.5px solid #141416;box-shadow:7px 7px 0 #141416;padding:22px 26px;">
          <div style="font-family:'AlibabaBlack';font-size:24px;color:#141416;">对比 Electron 类桌面美化工具动辄 300MB+：</div>
          <div style="font-size:18px;font-weight:700;color:#3F3F46;margin-top:6px;">把全部性能留给你的游戏、创作与 AI 工作流，而非桌面工具本身。</div>
        </div>
      </div>

      <svg width="1920" height="1080" style="position:absolute;inset:0;pointer-events:none;z-index:30;">
        ${handArrowSVG(820, 610, 960, 480, 1120, 290, '#10B981', (lt - 0.5) / 0.6)}
      </svg>

      ${flexSubtitleHTML({
        x: 52, y: 904, w: 1816,
        tag: 'LIGHTWEIGHT NATIVE', tagBg: '#10B981',
        headline: '不仅好看顺手，更轻到像系统自带：常驻内存可压缩至约 2.4 MB',
        sub: '支持开机静默护航自启，关闭配置面板立即回收资源',
        pill: `${memMB.toFixed(1)} MB`, pillBg: '#141416',
        enter: lt / 0.35
      })}
    `;
    drawUiContain('ui11', IMGS.p4);
  }

  // S12 (64.5 - 70.0s): Climax & Final Brand Hold — Elevate the Desktop into Pure Art
  function renderS12(stage, lt) {
    // 0-1.8s: Smooth pull-back from full-screen desktop to framed hero showcase with crisp title lockup;
    // 1.8-5.5s: Calm serene hold (> 1.8s readable hold!) on Image 2 + Image 1 Default Look + Hero Slogan
    const pullP = easeInOut(seg(lt, 0, 1.5));
    const padX = Math.round(lerp(0, 120, pullP));
    const padT = Math.round(lerp(0, 76, pullP));
    const winW = 1920 - padX * 2;
    const winH = Math.round(lerp(1080, 720, pullP));
    const lockEnter = seg(lt, 1.25, 2.1);

    stage.innerHTML = `
      ${comicBgHTML('#2B6CEE', false, lt)}

      <div style="position:absolute;left:${padX}px;top:${padT}px;width:${winW}px;height:${winH}px;
        border:${pullP > 0.1 ? '5px solid #141416' : '0px solid transparent'};
        box-shadow:${pullP > 0.1 ? '12px 12px 0 #141416' : 'none'};overflow:hidden;background:#111;">
        <canvas id="sc12" width="${winW}" height="${winH}" style="width:${winW}px;height:${winH}px;display:block;"></canvas>
      </div>

      ${lockEnter > 0.01 ? `
        <div style="position:absolute;left:120px;bottom:48px;width:1680px;height:186px;background:#FFFFFF;border:5px solid #141416;
          box-shadow:10px 10px 0 #141416;padding:24px 38px;display:flex;align-items:center;justify-content:space-between;
          transform:translateY(${lerp(50, 0, spring(lockEnter, 8, 7)).toFixed(1)}px);opacity:${clamp(lockEnter * 2).toFixed(2)};z-index:26;">
          <div style="display:flex;align-items:center;gap:24px;">
            <div style="width:74px;height:74px;background:#141416;border-radius:18px;display:grid;grid-template-columns:1fr 1fr;gap:8px;padding:16px;">
              <div style="background:#FFF;border-radius:4px;"></div><div style="background:#38BDF8;border-radius:4px;"></div>
              <div style="background:#FACC15;border-radius:4px;"></div><div style="background:#FF4D2E;border-radius:4px;"></div>
            </div>
            <div>
              <div style="font-family:'AlibabaBlack';font-size:48px;color:#141416;line-height:1.1;">DesktopZones · 让桌面成为秩序，而非负担</div>
              <div style="font-size:21px;font-weight:700;color:#475569;margin-top:8px;">自由拉框 × 真实光学玻璃 × 内置状态栏控制 × 全局快捷键 × ~2MB 极轻量</div>
            </div>
          </div>
          <div style="background:#2B6CEE;color:#FFF;border:4px solid #141416;box-shadow:5px 5px 0 #141416;
            padding:14px 30px;font-family:'AlibabaBlack';font-size:28px;white-space:nowrap;">
            把桌面还给专注
          </div>
        </div>
      ` : ''}
    `;

    const ctx = document.getElementById('sc12').getContext('2d');
    window.drawDesktopZonesScene(ctx, winW, winH, {
      t: lt, style: 'blur', fillRgb: [214, 198, 162], opacityPct: 48, blurStrength: 2, radius: 31, borderWidth: 1.5, taskbarMode: 'acrylic'
    });
  }

  window.SHOT_RENDERERS = {
    s01: { start: 0.0,  end: 4.5,  fn: renderS01 },
    s02: { start: 4.5,  end: 9.5,  fn: renderS02 },
    s03: { start: 9.5,  end: 13.5, fn: renderS03 },
    s04: { start: 13.5, end: 18.0, fn: renderS04 },
    s05: { start: 18.0, end: 25.0, fn: renderS05 },
    s06: { start: 25.0, end: 32.5, fn: renderS06 },
    s07: { start: 32.5, end: 39.5, fn: renderS07 },
    s08: { start: 39.5, end: 47.5, fn: renderS08 },
    s09: { start: 47.5, end: 54.5, fn: renderS09 },
    s10: { start: 54.5, end: 59.5, fn: renderS10 },
    s11: { start: 59.5, end: 64.5, fn: renderS11 },
    s12: { start: 64.5, end: 70.0, fn: renderS12 }
  };

  window.renderMasterScene = function(stage, t, IMGS) {
    const cl = clamp(t, 0, 70.0);
    for (const [id, info] of Object.entries(window.SHOT_RENDERERS)) {
      if (cl < info.end || id === 's12') {
        const lt = clamp(cl - info.start, 0, info.end - info.start);
        return info.fn(stage, lt, IMGS);
      }
    }
  };
})();
