(() => {
  'use strict';

  // Calibrated live on ZEB-MAX NINJA 200 (FW 05.05, yc500, ID 0x02B4)
  // Flag 0x07 = Fixed Custom RGB, Flag 0x08 = Dazzle / Rainbow
  // Inactive/unused modes (3, 20, 22, 25) removed.
  const MODES = [
    { id: 0, name: 'Off', ext: false },
    { id: 1, name: 'Constant', ext: false },
    { id: 2, name: 'Breathing', ext: false },
    { id: 4, name: 'Wave (L→R)', ext: false },
    { id: 5, name: 'Ripple', ext: false },
    { id: 6, name: 'Raindrop', ext: false },
    { id: 7, name: 'Snake (Zig-Zag)', ext: false },
    { id: 8, name: 'Reactive', ext: false },
    { id: 9, name: 'Converge', ext: false },
    { id: 10, name: 'Spiral', ext: false },
    { id: 11, name: 'Center Outward', ext: false },
    { id: 12, name: 'Line Wave', ext: false },
    { id: 13, name: 'User Picture', ext: false },
    { id: 14, name: 'Laser', ext: false },
    { id: 15, name: 'Split Wave', ext: false },
    { id: 16, name: 'Twinkle', ext: false },
    { id: 17, name: 'Diagonal Drop', ext: false },
    { id: 18, name: 'Meteor', ext: true },
    { id: 19, name: 'Static', ext: true },
    { id: 21, name: 'Static (Alt)', ext: true },
    { id: 23, name: 'Ping-Pong Wave', ext: true },
    { id: 24, name: 'Bottom-Left Wave', ext: true }
  ];

  const THEMES = [
    { id: 'cyberpunk', name: 'Cyberpunk Cyan', mode: 1, speed: 2, brightness: 4, flag: 7, variant: 0, hex: '#00FFFF', grad: 'linear-gradient(90deg,#00ffff,#ff00aa)' },
    { id: 'vapor', name: 'Vaporwave', mode: 4, speed: 2, brightness: 4, flag: 7, variant: 0, hex: '#FF2A9D', grad: 'linear-gradient(90deg,#ff2a9d,#7c3aed,#00e5ff)' },
    { id: 'blwave', name: 'Corner Wave', mode: 24, speed: 3, brightness: 4, flag: 7, variant: 0, hex: '#FFAA00', grad: 'linear-gradient(90deg,#ff3b30,#ffaa00,#00ffff)' },
    { id: 'meteor', name: 'Meteor Shower', mode: 18, speed: 3, brightness: 4, flag: 7, variant: 0, hex: '#60A5FA', grad: 'linear-gradient(90deg,#1d4ed8,#60a5fa,#e0f2fe)' },
    { id: 'matrix', name: 'Emerald Drop', mode: 17, speed: 3, brightness: 4, flag: 7, variant: 0, hex: '#00FF66', grad: 'linear-gradient(90deg,#052e16,#00ff66,#86efac)' },
    { id: 'lava', name: 'Molten Amber', mode: 2, speed: 1, brightness: 4, flag: 7, variant: 0, hex: '#FF5500', grad: 'linear-gradient(90deg,#7f1d1d,#ff5500,#facc15)' },
    { id: 'arctic', name: 'Arctic Studio', mode: 1, speed: 1, brightness: 3, flag: 7, variant: 0, hex: '#CFE8FF', grad: 'linear-gradient(90deg,#60a5fa,#cfe8ff,#ffffff)' },
    { id: 'blood', name: 'Blood Moon', mode: 2, speed: 1, brightness: 4, flag: 7, variant: 0, hex: '#FF1133', grad: 'linear-gradient(90deg,#450a0a,#ff1133,#fb7185)' },
    { id: 'violet', name: 'Split Violet', mode: 15, speed: 2, brightness: 4, flag: 7, variant: 0, hex: '#A855F7', grad: 'linear-gradient(90deg,#4c1d95,#a855f7,#ec4899)' },
    { id: 'gold', name: 'Royal Gold', mode: 1, speed: 1, brightness: 4, flag: 7, variant: 0, hex: '#FFB700', grad: 'linear-gradient(90deg,#78350f,#ffb700,#fef08a)' },
    { id: 'rainbow', name: 'Prism Wave', mode: 4, speed: 3, brightness: 4, flag: 8, variant: 0, hex: '#00E5FF', grad: 'linear-gradient(90deg,#ef4444,#eab308,#22c55e,#06b6d4,#8b5cf6)' },
    { id: 'stealth', name: 'Stealth Desk', mode: 1, speed: 0, brightness: 1, flag: 7, variant: 0, hex: '#FF9E44', grad: 'linear-gradient(90deg,#291808,#ff9e44,#523112)' }
  ];

  const SWATCHES = ['#00FFFF', '#FF00AA', '#00FF66', '#FF5500', '#FFB700', '#A855F7', '#3B82F6', '#FF1133', '#FFFFFF', '#CFE8FF', '#84CC16', '#EC4899'];

  // 84-key 75% ZEB-MAX NINJA 200 layout. Each row sums to 64 grid units (16u * 4).
  // Exact matrixCol / matrixRow read from live hardware GET_KEYMATRIX (0x89) — yc500 slot = col * 6 + row (128 slots).
  const LAYOUT_ROWS = [
    [
      ['Esc',4,0,0,'Escape'],['F1',4,1,0,'F1'],['F2',4,2,0,'F2'],['F3',4,3,0,'F3'],
      ['F4',4,4,0,'F4'],['F5',4,5,0,'F5'],['F6',4,6,0,'F6'],['F7',4,7,0,'F7'],
      ['F8',4,8,0,'F8'],['F9',4,9,0,'F9'],['F10',4,10,0,'F10'],['F11',4,11,0,'F11'],
      ['F12',4,12,0,'F12'],['Prt',4,13,0,'PrintScreen'],['Pau',4,14,0,'Pause'],['Del',4,14,1,'Delete']
    ],
    [
      ['`',4,0,1,'Backquote'],['1',4,1,1,'Digit1'],['2',4,2,1,'Digit2'],['3',4,3,1,'Digit3'],
      ['4',4,4,1,'Digit4'],['5',4,5,1,'Digit5'],['6',4,6,1,'Digit6'],['7',4,7,1,'Digit7'],
      ['8',4,8,1,'Digit8'],['9',4,9,1,'Digit9'],['0',4,10,1,'Digit0'],['-',4,11,1,'Minus'],
      ['=',4,12,1,'Equal'],['Bksp',8,13,1,'Backspace'],['Home',4,14,2,'Home']
    ],
    [
      ['Tab',6,0,2,'Tab'],['Q',4,1,2,'KeyQ'],['W',4,2,2,'KeyW'],['E',4,3,2,'KeyE'],
      ['R',4,4,2,'KeyR'],['T',4,5,2,'KeyT'],['Y',4,6,2,'KeyY'],['U',4,7,2,'KeyU'],
      ['I',4,8,2,'KeyI'],['O',4,9,2,'KeyO'],['P',4,10,2,'KeyP'],['[',4,11,2,'BracketLeft'],
      [']',4,12,2,'BracketRight'],['\\',6,13,2,'Backslash'],['PgUp',4,14,4,'PageUp']
    ],
    [
      ['Caps',7,0,3,'CapsLock'],['A',4,1,3,'KeyA'],['S',4,2,3,'KeyS'],['D',4,3,3,'KeyD'],
      ['F',4,4,3,'KeyF'],['G',4,5,3,'KeyG'],['H',4,6,3,'KeyH'],['J',4,7,3,'KeyJ'],
      ['K',4,8,3,'KeyK'],['L',4,9,3,'KeyL'],[';',4,10,3,'Semicolon'],["'",4,11,3,'Quote'],
      ['Enter',9,13,3,'Enter'],['PgDn',4,14,5,'PageDown']
    ],
    [
      ['Shift',9,0,4,'ShiftLeft'],['Z',4,2,4,'KeyZ'],['X',4,3,4,'KeyX'],['C',4,4,4,'KeyC'],
      ['V',4,5,4,'KeyV'],['B',4,6,4,'KeyB'],['N',4,7,4,'KeyN'],['M',4,8,4,'KeyM'],
      [',',4,9,4,'Comma'],['.',4,10,4,'Period'],['/',4,11,4,'Slash'],['Shift',7,12,4,'ShiftRight'],
      ['↑',4,13,4,'ArrowUp'],['End',4,14,3,'End']
    ],
    [
      ['Ctrl',5,0,5,'ControlLeft'],['Win',5,2,5,'MetaLeft'],['Alt',5,3,5,'AltLeft'],
      ['Space',25,6,5,'Space'],['Alt',4,8,5,'AltRight'],['Fn',4,9,5,'Fn'],
      ['Ctrl',4,10,5,'ControlRight'],['←',4,11,5,'ArrowLeft'],['↓',4,12,5,'ArrowDown'],['→',4,13,5,'ArrowRight']
    ]
  ];

  const state = {
    connected: false,
    mode: 1,
    speed: 2,
    brightness: 4,
    flag: 7,
    variant: 0,
    hex: '#00FFFF',
    sideMode: 1,
    activeTab: 'studio',
    modeFilter: 'all',
    paintTool: 'paint',
    paintHex: '#FF00AA',
    isPainting: false,
    keyColors: [], // length 84, hex strings
    ripples: [],   // { x, y, t, rgb }
    profiles: [],
    rotatorTimer: null,
    rotatorIdx: 0,
    cooldownTimer: null,
    cooldownUntil: 0,
    applyDebounce: null,
    keys: []
  };

  // Helpers
  const $ = (sel) => document.querySelector(sel);
  const hexToRgb = (hex) => {
    const clean = (hex || '#00ffff').replace('#', '').padEnd(6, '0').slice(0, 6);
    const n = parseInt(clean, 16);
    if (Number.isNaN(n)) return [0, 255, 255];
    return [(n >> 16) & 255, (n >> 8) & 255, n & 255];
  };
  const rgbToHex = (r, g, b) =>
    '#' + [r, g, b].map(v => Math.max(0, Math.min(255, Math.round(v))).toString(16).padStart(2, '0')).join('').toUpperCase();
  const hslToRgb = (h, s, l) => {
    const c = (1 - Math.abs(2 * l - 1)) * s;
    const x = c * (1 - Math.abs(((h / 60) % 2) - 1));
    const m = l - c / 2;
    let r = 0, g = 0, b = 0;
    if (h < 60) [r, g, b] = [c, x, 0];
    else if (h < 120) [r, g, b] = [x, c, 0];
    else if (h < 180) [r, g, b] = [0, c, x];
    else if (h < 240) [r, g, b] = [0, x, c];
    else if (h < 300) [r, g, b] = [x, 0, c];
    else [r, g, b] = [c, 0, x];
    return [Math.round((r + m) * 255), Math.round((g + m) * 255), Math.round((b + m) * 255)];
  };
  const lerp = (a, b, t) => a + (b - a) * t;
  const lerpRgb = (c1, c2, t) => [lerp(c1[0], c2[0], t), lerp(c1[1], c2[1], t), lerp(c1[2], c2[2], t)];
  const hexByte = (n) => (n & 255).toString(16).toUpperCase().padStart(2, '0');

  function toast(msg, isErr = false) {
    const el = document.createElement('div');
    el.className = 'toast' + (isErr ? ' err' : '');
    el.textContent = msg;
    $('#toast-region').appendChild(el);
    setTimeout(() => el.remove(), 3200);
  }

  async function apiGet(url) {
    const r = await fetch(url, { cache: 'no-store' });
    return r.json();
  }
  async function apiPost(url, data) {
    const r = await fetch(url, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', 'X-Studio': '1' },
      body: JSON.stringify(data || {})
    });
    return r.json();
  }

  function syncSliderVars(el) {
    el.style.setProperty('--attr-min', el.min || 0);
    el.style.setProperty('--attr-max', el.max || 100);
    el.style.setProperty('--control-value', el.value);
  }

  // Build 84-key visual board
  function buildKeyboard() {
    const grid = $('#keyboard-grid');
    grid.innerHTML = '';
    state.keys = [];
    state.keyColors = [];
    let idx = 0;
    LAYOUT_ROWS.forEach((row, rIdx) => {
      const rowEl = document.createElement('div');
      rowEl.className = 'kb-row';
      let xCursor = 0;
      row.forEach(([label, span, col, matRow, code]) => {
        const el = document.createElement('button');
        el.type = 'button';
        el.className = 'keycap' + (label.length >= 3 ? ' sub-label' : '');
        el.style.gridColumn = `span ${span}`;
        el.textContent = label;
        el.dataset.idx = String(idx);
        el.dataset.code = code;
        el.title = `${label} (slot col ${col}, row ${matRow})`;

        const cx = (xCursor + span / 2) / 64;
        const cy = (rIdx + 0.5) / LAYOUT_ROWS.length;
        xCursor += span;

        const keyObj = { idx, el, label, col, row: matRow, code, cx, cy, visRow: rIdx };
        state.keys.push(keyObj);
        state.keyColors.push('#00FFFF');

        el.addEventListener('pointerdown', (e) => {
          e.preventDefault();
          if (state.activeTab === 'perkey') {
            state.isPainting = true;
            applyPaint(keyObj.idx);
          } else {
            triggerRipple(keyObj);
          }
        });
        el.addEventListener('pointerenter', () => {
          if (state.activeTab === 'perkey' && state.isPainting) {
            applyPaint(keyObj.idx);
          }
        });
        rowEl.appendChild(el);
        idx++;
      });
      grid.appendChild(rowEl);
    });

    window.addEventListener('pointerup', () => { state.isPainting = false; });
    window.addEventListener('keydown', (e) => {
      if (e.target.tagName === 'INPUT' || e.target.tagName === 'SELECT' || e.target.tagName === 'TEXTAREA') return;
      const k = state.keys.find(item => item.code === e.code);
      if (k) {
        k.el.classList.add('pressed');
        triggerRipple(k);
        setTimeout(() => k.el.classList.remove('pressed'), 130);
      }
    });

    applyPerKeyPreset('cyber_split');
  }

  function triggerRipple(k) {
    state.ripples.push({ x: k.cx, y: k.cy, t: performance.now(), rgb: hexToRgb(state.hex) });
    if (state.ripples.length > 6) state.ripples.shift();
  }

  function applyPaint(idx) {
    if (state.paintTool === 'pick') {
      state.paintHex = state.keyColors[idx];
      $('#paint-color').value = state.paintHex;
      $('#paint-hex-label').textContent = state.paintHex;
      setPaintTool('paint');
      return;
    }
    state.keyColors[idx] = state.paintTool === 'erase' ? '#000000' : state.paintHex;
  }

  function setPaintTool(tool) {
    state.paintTool = tool;
    document.querySelectorAll('[data-tool]').forEach(b => {
      const on = b.dataset.tool === tool;
      b.classList.toggle('active', on);
      b.classList.toggle('btn-secondary', on);
      b.classList.toggle('btn-ghost', !on);
    });
  }

  // Per-key presets
  const PK_PRESETS = [
    { id: 'cyber_split', name: 'Cyberpunk Split' },
    { id: 'fps_wasd', name: 'FPS Gold WASD' },
    { id: 'coding', name: 'Coding Zones' },
    { id: 'vapor_grad', name: 'Vaporwave Fade' },
    { id: 'ocean', name: 'Oceanic Gradient' },
    { id: 'all_white', name: 'Studio White' }
  ];

  function applyPerKeyPreset(presetId) {
    state.keys.forEach((k) => {
      let c = '#000000';
      if (presetId === 'cyber_split') {
        const rgb = lerpRgb([0, 255, 255], [255, 0, 170], k.cx);
        c = rgbToHex(rgb[0], rgb[1], rgb[2]);
        if (['KeyW', 'KeyA', 'KeyS', 'KeyD'].includes(k.code)) c = '#FFFFFF';
      } else if (presetId === 'fps_wasd') {
        c = '#1438FF';
        if (['KeyW', 'KeyA', 'KeyS', 'KeyD', 'ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight'].includes(k.code)) c = '#FFAA00';
        else if (['Digit1','Digit2','Digit3','Digit4','KeyR','KeyE','KeyQ','Space','ShiftLeft','ControlLeft'].includes(k.code)) c = '#00FFFF';
        else if (k.code === 'Escape') c = '#FF1133';
      } else if (presetId === 'coding') {
        if (k.visRow === 0) c = '#A855F7';
        else if (k.visRow === 1) c = '#3B82F6';
        else if (['Enter','Tab','Backspace','Escape'].includes(k.code)) c = '#FF5500';
        else if (['ShiftLeft','ShiftRight','ControlLeft','ControlRight','AltLeft','AltRight','MetaLeft','Fn','CapsLock'].includes(k.code)) c = '#00FFFF';
        else if (['ArrowUp','ArrowDown','ArrowLeft','ArrowRight'].includes(k.code)) c = '#00FF66';
        else c = '#CFE8FF';
      } else if (presetId === 'vapor_grad') {
        const rgb = lerpRgb([255, 42, 157], [0, 229, 255], (k.cx * 0.7 + k.cy * 0.3));
        c = rgbToHex(rgb[0], rgb[1], rgb[2]);
      } else if (presetId === 'ocean') {
        const rgb = lerpRgb([14, 165, 233], [16, 185, 129], k.cx);
        c = rgbToHex(rgb[0], rgb[1], rgb[2]);
      } else if (presetId === 'all_white') {
        c = '#FFFFFF';
      }
      state.keyColors[k.idx] = c;
    });
  }

  // Real-time preview renderer (runs smoothly at display refresh rate, zero USB writes)
  function renderPreview(now) {
    const t = now * 0.001;
    const speedFactor = 0.55 + state.speed * 0.65;
    const bri = state.brightness / 4;
    const baseRgb = hexToRgb(state.hex);
    const isDazzle = state.flag === 8;
    const showPaint = state.activeTab === 'perkey' || state.mode === 13 || state.mode === 25;

    // Trim old ripples
    state.ripples = state.ripples.filter(r => now - r.t < 1100);

    let undRgb = baseRgb;
    if (isDazzle || state.mode === 3 || state.mode === 16 || state.mode === 4) {
      undRgb = hslToRgb((t * 60 * speedFactor) % 360, 1, 0.5);
    }
    const underglow = $('#chassis-underglow');
    underglow.style.background = `rgba(${undRgb[0]}, ${undRgb[1]}, ${undRgb[2]}, ${0.15 + bri * 0.5})`;
    underglow.style.opacity = state.mode === 0 ? '0' : String(0.25 + bri * 0.6);

    for (let i = 0; i < state.keys.length; i++) {
      const k = state.keys[i];
      let rgb = baseRgb;
      let a = bri;

      if (showPaint) {
        rgb = hexToRgb(state.keyColors[i]);
        const isBlack = rgb[0] === 0 && rgb[1] === 0 && rgb[2] === 0;
        a = isBlack ? 0 : Math.max(0.2, bri);
        k.el.classList.toggle('paint-mode', state.activeTab === 'perkey');
      } else {
        k.el.classList.remove('paint-mode');
        switch (state.mode) {
          case 0:
          case 3:
          case 20:
          case 22:
          case 25:
            a = 0; break;
          case 1:
          case 19:
          case 21:
            rgb = isDazzle ? hslToRgb((t * 50 * speedFactor) % 360, 1, 0.5) : baseRgb; break;
          case 2: {
            const p = 0.2 + 0.8 * (0.5 + 0.5 * Math.sin(t * 2.2 * speedFactor));
            rgb = isDazzle ? hslToRgb((t * 35 * speedFactor) % 360, 1, 0.5) : baseRgb;
            a = bri * p;
            break;
          }
          case 4:
          case 12: {
            const w = 0.5 + 0.5 * Math.sin(k.cx * 7 - t * 3.8 * speedFactor);
            rgb = isDazzle ? hslToRgb(((k.cx * 320) - t * 110 * speedFactor + 3600) % 360, 1, 0.5) : baseRgb;
            a = isDazzle ? bri : bri * (0.15 + 0.85 * w);
            break;
          }
          case 23: {
            const pos = 0.5 + 0.5 * Math.sin(t * 2.2 * speedFactor);
            const dist = Math.abs(k.cx - pos);
            a = bri * Math.max(0.08, 1 - dist * 4.2);
            rgb = isDazzle ? hslToRgb((k.cx * 300 + t * 90) % 360, 1, 0.5) : baseRgb;
            break;
          }
          case 24: {
            const diag = ((k.cx + (1 - k.cy)) * 0.5);
            const w = 0.5 + 0.5 * Math.sin(diag * 7 - t * 3.8 * speedFactor);
            a = bri * (0.12 + 0.88 * w);
            rgb = isDazzle ? hslToRgb((diag * 320 - t * 100 + 3600) % 360, 1, 0.5) : baseRgb;
            break;
          }
          case 10: {
            const dx = k.cx - 0.5, dy = (k.cy - 0.5) * 0.7;
            const ang = Math.atan2(dy, dx) * 57.3;
            const d = Math.hypot(dx, dy);
            const w = 0.5 + 0.5 * Math.sin((ang * 0.05) + d * 8 - t * 4.2 * speedFactor);
            a = bri * (0.15 + 0.85 * w);
            rgb = isDazzle ? hslToRgb(((d * 420 + ang - t * 140 * speedFactor) % 360 + 360) % 360, 1, 0.5) : baseRgb;
            break;
          }
          case 11: {
            const d = Math.abs(k.cx - 0.5) * 2;
            const s = 0.5 + 0.5 * Math.sin(d * 7 - t * 3.8 * speedFactor);
            a = bri * (0.15 + 0.85 * s);
            rgb = isDazzle ? hslToRgb((d * 280 - t * 110 + 3600) % 360, 1, 0.5) : baseRgb;
            break;
          }
          case 9: {
            const d = Math.abs(k.cx - 0.5) * 2;
            const s = 0.5 + 0.5 * Math.sin(d * 7 + t * 3.8 * speedFactor);
            a = bri * (0.15 + 0.85 * s);
            rgb = isDazzle ? hslToRgb((d * 280 + t * 110) % 360, 1, 0.5) : baseRgb;
            break;
          }
          case 15: {
            const dir = k.cx < 0.5 ? 1 : -1;
            const w = 0.5 + 0.5 * Math.sin(k.cy * 7 + dir * t * 3.8 * speedFactor);
            a = bri * (0.15 + 0.85 * w);
            rgb = isDazzle ? hslToRgb((k.cy * 260 + dir * t * 90 + 3600) % 360, 1, 0.5) : baseRgb;
            break;
          }
          case 16:
          case 6: {
            const sp = (Math.sin(t * (state.mode === 16 ? 5 : 3.2) * speedFactor + k.col * 2.3 + k.visRow * 4.1) * 0.5 + 0.5);
            a = bri * (sp > 0.72 ? 1 : sp * 0.18);
            rgb = isDazzle ? hslToRgb((k.col * 45 + k.visRow * 70 + t * 80) % 360, 1, 0.55) : baseRgb;
            break;
          }
          case 17: {
            const drop = (((k.cx * 0.6 + k.cy * 1.4) * 3 - t * 1.8 * speedFactor) % 1 + 1) % 1;
            a = bri * (drop < 0.25 ? 1 : Math.max(0.08, 1 - drop * 1.4));
            rgb = isDazzle ? hslToRgb((k.col * 28 + t * 60) % 360, 1, 0.55) : baseRgb;
            break;
          }
          case 18: {
            const head = ((t * 0.8 * speedFactor + k.visRow * 0.37) % 1.25) - 0.1;
            const dist = head - k.cx;
            a = bri * (dist >= 0 && dist < 0.30 ? 1 - dist / 0.30 : 0.08);
            rgb = isDazzle ? hslToRgb((k.visRow * 60 + t * 90) % 360, 1, 0.55) : baseRgb;
            break;
          }
          case 7: {
            const snakeIdx = Math.floor((t * 16 * speedFactor) % state.keys.length);
            const delta = (i - snakeIdx + state.keys.length) % state.keys.length;
            a = bri * (delta < 14 ? 1 - delta / 14 : 0.06);
            rgb = isDazzle ? hslToRgb((i * 12 + t * 80) % 360, 1, 0.55) : baseRgb;
            break;
          }
          default:
            a = bri * (state.mode === 5 || state.mode === 8 || state.mode === 14 ? 0.18 : 0.85);
            break;
        }
      }

      // Overlay interactive typing ripples
      for (const r of state.ripples) {
        const age = (now - r.t) / 1000;
        const d = Math.hypot(k.cx - r.x, (k.cy - r.y) * 0.65);
        const band = Math.abs(d - age * 0.85);
        if (band < 0.09) {
          const boost = (1 - age / 1.1) * (1 - band / 0.09);
          if (boost > 0.05) {
            rgb = lerpRgb(rgb, r.rgb, Math.min(1, boost));
            a = Math.min(1, a + boost * 0.9);
          }
        }
      }

      k.el.style.setProperty('--k-rgb', `${Math.round(rgb[0])}, ${Math.round(rgb[1])}, ${Math.round(rgb[2])}`);
      k.el.style.setProperty('--k-a', a.toFixed(2));
    }

    requestAnimationFrame(renderPreview);
  }

  // UI Rendering
  function updateThemeAccent() {
    const [r, g, b] = hexToRgb(state.hex);
    const root = document.documentElement;
    // Keep UI readable even if user picks pure black/dark color
    const lum = (0.299 * r + 0.587 * g + 0.114 * b);
    const uiHex = lum < 55 ? '#00E5FF' : state.hex;
    const [ur, ug, ub] = hexToRgb(uiHex);
    root.style.setProperty('--accent', uiHex);
    root.style.setProperty('--accent-rgb', `${ur}, ${ug}, ${ub}`);
    const uiLum = (0.299 * ur + 0.587 * ug + 0.114 * ub);
    root.style.setProperty('--accent-text', uiLum > 145 ? '#07131a' : '#f8fafc');
  }

  function updateSummaryUI() {
    const m = MODES.find(x => x.id === state.mode) || { id: state.mode, name: 'Custom' };
    const option = ((state.variant & 0x0F) << 4) | (state.flag & 0x0F);
    const wireSpeed = 4 - state.speed;
    const [r, g, b] = hexToRgb(state.hex);

    $('#hero-mode-label').textContent = `Mode ${m.id} · ${m.name}`;
    $('#hero-color-label').textContent = state.hex.toUpperCase();
    $('#hero-swatch').style.background = state.hex;
    $('#hero-swatch').style.boxShadow = `0 0 8px ${state.hex}`;
    $('#hero-bs-label').textContent = `${state.brightness} / ${state.speed}`;
    $('#val-brightness').textContent = `${state.brightness} / 4`;
    $('#val-speed').textContent = `${state.speed} / 4`;
    $('#rgb-tuple').textContent = `${r}, ${g}, ${b}`;
    $('#input-color').value = state.hex.toLowerCase();
    $('#input-hex').value = state.hex.toUpperCase();
    $('#input-brightness').value = String(state.brightness);
    $('#input-speed').value = String(state.speed);
    $('#select-flag').value = String(state.flag);
    $('#select-variant').value = String(state.variant);
    $('#select-side-mode').value = String(state.sideMode);

    syncSliderVars($('#input-brightness'));
    syncSliderVars($('#input-speed'));

    $('#packet-preview').textContent =
      `07 ${hexByte(state.mode)} ${hexByte(wireSpeed)} ${hexByte(state.brightness)} ${hexByte(option)} ${hexByte(r)} ${hexByte(g)} ${hexByte(b)}`;

    document.querySelectorAll('.mode-btn').forEach(btn => {
      btn.classList.toggle('active', Number(btn.dataset.mode) === state.mode);
    });
    updateThemeAccent();
  }

  function renderModes() {
    const grid = $('#modes-grid');
    grid.innerHTML = '';
    const list = state.modeFilter === 'ext' ? MODES.filter(m => m.ext) : MODES;
    list.forEach(m => {
      const btn = document.createElement('button');
      btn.type = 'button';
      btn.className = 'mode-btn' + (m.id === state.mode ? ' active' : '');
      btn.dataset.mode = String(m.id);
      btn.innerHTML =
        `<span class="mode-top"><span>#${m.id}</span>${m.ext ? '<span class="badge badge-ext">EXT</span>' : ''}</span>` +
        `<span class="mode-name">${m.name}</span>`;
      btn.addEventListener('click', () => {
        state.mode = m.id;
        updateSummaryUI();
        scheduleAutoApply();
      });
      grid.appendChild(btn);
    });
  }

  function renderThemes() {
    const grid = $('#theme-grid');
    const rot = $('#rotator-themes');
    grid.innerHTML = '';
    rot.innerHTML = '';
    THEMES.forEach((th, idx) => {
      const btn = document.createElement('button');
      btn.type = 'button';
      btn.className = 'theme-btn';
      btn.style.setProperty('--t-color', th.hex);
      btn.style.setProperty('--t-grad', th.grad);
      btn.innerHTML = `<span class="theme-bar"></span><span class="theme-name">${th.name}</span><span class="theme-sub">M${th.mode} · ${th.hex}</span>`;
      btn.addEventListener('click', () => {
        applyThemeObject(th);
        applyMainToHardware();
      });
      grid.appendChild(btn);

      if (idx < 8) {
        const lbl = document.createElement('label');
        lbl.className = 'rot-chip';
        lbl.innerHTML = `<input type="checkbox" value="${th.id}" ${idx < 4 ? 'checked' : ''}><span>${th.name}</span>`;
        rot.appendChild(lbl);
      }
    });
  }

  function applyThemeObject(th) {
    state.mode = th.mode;
    state.speed = th.speed;
    state.brightness = th.brightness;
    state.flag = th.flag;
    state.variant = th.variant;
    state.hex = th.hex.toUpperCase();
    updateSummaryUI();
  }

  function renderSwatches() {
    const s1 = $('#quick-swatches');
    const s2 = $('#paint-swatches');
    SWATCHES.forEach(hex => {
      const b1 = document.createElement('button');
      b1.type = 'button';
      b1.className = 'swatch-dot';
      b1.style.background = hex;
      b1.title = hex;
      b1.setAttribute('aria-label', `Color ${hex}`);
      b1.addEventListener('click', () => {
        state.hex = hex;
        state.flag = 7;
        updateSummaryUI();
        scheduleAutoApply();
      });
      s1.appendChild(b1);

      const b2 = document.createElement('button');
      b2.type = 'button';
      b2.className = 'swatch-dot';
      b2.style.background = hex;
      b2.title = `Brush ${hex}`;
      b2.setAttribute('aria-label', `Brush color ${hex}`);
      b2.addEventListener('click', () => {
        state.paintHex = hex;
        $('#paint-color').value = hex.toLowerCase();
        $('#paint-hex-label').textContent = hex;
        setPaintTool('paint');
      });
      s2.appendChild(b2);
    });
  }

  function renderPkPresets() {
    const el = $('#pk-preset-list');
    el.innerHTML = '';
    PK_PRESETS.forEach(p => {
      const b = document.createElement('button');
      b.type = 'button';
      b.className = 'btn btn-secondary';
      b.textContent = p.name;
      b.addEventListener('click', () => {
        applyPerKeyPreset(p.id);
        toast(`Loaded preview: ${p.name}`);
      });
      el.appendChild(b);
    });
  }

  // Tabs (Modern Web Guidance pattern + arrow-key fallback)
  function initTabs() {
    const tabs = Array.from(document.querySelectorAll('[role="tab"]'));
    const panels = Array.from(document.querySelectorAll('[role="tabpanel"]'));

    function selectTab(targetTab, moveFocus = false) {
      tabs.forEach(tab => {
        const selected = tab === targetTab;
        tab.setAttribute('aria-selected', selected ? 'true' : 'false');
        tab.toggleAttribute('focusgroupstart', selected);
        tab.tabIndex = selected ? 0 : -1;
      });
      panels.forEach(p => {
        const match = p.getAttribute('aria-labelledby') === targetTab.id;
        if (match) {
          p.hidden = false;
          p.tabIndex = 0;
        } else {
          p.hidden = 'until-found';
          p.removeAttribute('tabindex');
        }
      });
      state.activeTab = targetTab.dataset.tab;
      $('#hero-hint').textContent = state.activeTab === 'perkey'
        ? 'Click or drag keys to paint · Upload to write Slot 0 (Mode 13)'
        : 'Type any key to preview ripple · Switch to Per-Key RGB tab to paint keys';
      if (moveFocus) targetTab.focus();
      targetTab.scrollIntoView({ block: 'nearest', inline: 'nearest' });
    }

    tabs.forEach((tab, idx) => {
      tab.tabIndex = tab.getAttribute('aria-selected') === 'true' ? 0 : -1;
      tab.addEventListener('click', () => selectTab(tab));
      tab.addEventListener('keydown', (e) => {
        if (e.key === 'ArrowRight') {
          e.preventDefault();
          selectTab(tabs[(idx + 1) % tabs.length], true);
        } else if (e.key === 'ArrowLeft') {
          e.preventDefault();
          selectTab(tabs[(idx - 1 + tabs.length) % tabs.length], true);
        } else if (e.key === 'Home') {
          e.preventDefault();
          selectTab(tabs[0], true);
        } else if (e.key === 'End') {
          e.preventDefault();
          selectTab(tabs[tabs.length - 1], true);
        }
      });
    });

    panels.forEach(panel => {
      panel.addEventListener('beforematch', () => {
        const tab = document.getElementById(panel.getAttribute('aria-labelledby'));
        if (tab) selectTab(tab);
      });
    });
  }

  // Hardware Sync & Actions
  async function refreshStatus(silent = false) {
    try {
      const s = await apiGet('/api/status');
      const pill = $('#status-pill');
      if (s.connected) {
        state.connected = true;
        pill.dataset.state = 'ok';
        $('#status-text').textContent = `Connected · FW ${s.firmware}`;
        $('#device-subtitle').textContent = `RongYuan ${s.vidPid} · ${s.interface} · ID ${s.deviceId} · FW ${s.firmware}`;
        if (s.led) {
          state.mode = s.led.mode;
          state.speed = s.led.speed;
          state.brightness = s.led.brightness;
          state.flag = s.led.flag;
          state.variant = s.led.variant;
          state.hex = s.led.hex;
        }
        if (s.sled) {
          state.sideMode = Math.min(5, s.sled.mode);
        }
        updateSummaryUI();
        if (s.userPicCooldownSec > 0) startCooldown(s.userPicCooldownSec);

        // Diagnostics panel
        $('#d-vidpid').textContent = s.vidPid;
        $('#d-iface').textContent = s.interface;
        $('#d-devid').textContent = s.deviceId;
        $('#d-fw').textContent = s.firmware;
        $('#d-prof').textContent = String(s.profile);
        $('#d-led').textContent = s.rawLed || '—';
        $('#d-sled').textContent = s.rawSled || '—';
        $('#diag-log').textContent =
          `PATH: ${s.path}\nGET_USB_VERSION (0x8F): ${s.rawVer}\nGET_REV         (0x80): ${s.rawRev}\nGET_LEDPARAM    (0x87): ${s.rawLed}\nGET_SLEDPARAM   (0x88): ${s.rawSled}`;
        if (!silent) toast('Synced live state from keyboard');
      } else {
        state.connected = false;
        pill.dataset.state = 'err';
        $('#status-text').textContent = 'Disconnected';
        $('#diag-log').textContent = s.error || 'Keyboard not detected.';
        if (!silent) toast(s.error || 'Keyboard not connected', true);
      }
    } catch (err) {
      $('#status-pill').dataset.state = 'err';
      $('#status-text').textContent = 'Backend offline';
      if (!silent) toast('Could not reach Studio backend: ' + err.message, true);
    }
  }

  function scheduleAutoApply() {
    if (!$('#chk-auto-apply').checked) return;
    clearTimeout(state.applyDebounce);
    state.applyDebounce = setTimeout(() => { applyMainToHardware(true); }, 180);
  }

  async function applyMainToHardware(silent = false) {
    const [r, g, b] = hexToRgb(state.hex);
    const option = ((state.variant & 0x0F) << 4) | (state.flag & 0x0F);
    try {
      const res = await apiPost('/api/led', {
        mode: state.mode,
        wireSpeed: 4 - state.speed,
        brightness: state.brightness,
        option,
        r, g, b
      });
      if (res.ok) {
        $('#d-led').textContent = res.rx || '';
        if (!silent) toast(`Applied Mode ${state.mode} (${state.hex})`);
      } else {
        toast(res.error || 'Failed to apply RGB', true);
      }
    } catch (err) {
      toast('Error: ' + err.message, true);
    }
  }

  async function applySideToHardware() {
    const [r, g, b] = hexToRgb(state.hex);
    const option = ((state.variant & 0x0F) << 4) | (state.flag & 0x0F);
    try {
      const res = await apiPost('/api/sled', {
        mode: state.sideMode,
        wireSpeed: 4 - state.speed,
        brightness: state.brightness,
        option,
        r, g, b
      });
      if (res.ok) {
        $('#d-sled').textContent = res.rx || '';
        toast(`Applied Side Zone Mode ${state.sideMode}`);
      } else {
        toast(res.error || 'Failed to apply side LEDs', true);
      }
    } catch (err) {
      toast('Error: ' + err.message, true);
    }
  }

  async function restoreOriginal() {
    stopRotator();
    try {
      const res = await apiPost('/api/restore');
      if (res.ok) {
        state.mode = 11;
        state.speed = 0;
        state.brightness = 1;
        state.flag = 8;
        state.variant = 0;
        state.hex = '#FFFFFF';
        updateSummaryUI();
        $('#d-led').textContent = res.rx || '';
        toast('Restored original state (Mode 11, #FFFFFF, Bri 1)');
      } else {
        toast(res.error || 'Restore failed', true);
      }
    } catch (err) {
      toast('Error: ' + err.message, true);
    }
  }

  // Per-key upload with 10s safety cooldown
  function startCooldown(seconds) {
    state.cooldownUntil = Date.now() + seconds * 1000;
    const btn = $('#btn-pk-upload');
    const lbl = $('#upload-cooldown');
    btn.disabled = true;
    clearInterval(state.cooldownTimer);
    const tick = () => {
      const left = Math.ceil((state.cooldownUntil - Date.now()) / 1000);
      if (left <= 0) {
        clearInterval(state.cooldownTimer);
        btn.disabled = false;
        lbl.textContent = 'Ready';
      } else {
        lbl.textContent = `Cooldown ${left}s`;
      }
    };
    tick();
    state.cooldownTimer = setInterval(tick, 250);
  }

  async function uploadPerKey() {
    const rgb = new Array(384).fill(0);
    state.keys.forEach(k => {
      const slot = k.col * 6 + k.row;
      if (slot >= 0 && slot < 128) {
        const [r, g, b] = hexToRgb(state.keyColors[k.idx]);
        rgb[slot * 3] = r;
        rgb[slot * 3 + 1] = g;
        rgb[slot * 3 + 2] = b;
      }
    });
    $('#btn-pk-upload').disabled = true;
    $('#upload-cooldown').textContent = 'Uploading 7 pages…';
    $('#pk-log').textContent = 'Sending yc500 SET_USERPIC (0x0C, 384 bytes, 105 ms spacing between pages)…';
    try {
      const res = await apiPost('/api/userpic/upload', {
        brightness: state.brightness,
        switchToMode13: true,
        rgb
      });
      if (res.ok) {
        state.mode = 13;
        state.flag = 0;
        state.variant = 0;
        updateSummaryUI();
        $('#pk-log').textContent = (res.logs || []).join('\n') + '\n\nUpload complete. Mode 13 activated.';
        toast('Uploaded per-key design (yc500 Mode 13)');
        startCooldown(res.cooldownSec || 10);
      } else {
        $('#pk-log').textContent = 'ERROR: ' + (res.error || 'Upload failed') + (res.logs ? '\n' + res.logs.join('\n') : '');
        toast(res.error || 'Upload failed', true);
        if (res.cooldownSec) startCooldown(res.cooldownSec);
        else $('#btn-pk-upload').disabled = false;
      }
    } catch (err) {
      $('#pk-log').textContent = 'ERROR: ' + err.message;
      $('#btn-pk-upload').disabled = false;
      $('#upload-cooldown').textContent = 'Ready';
    }
  }

  // Profiles
  async function loadProfiles() {
    try {
      const arr = await apiGet('/api/profiles');
      state.profiles = Array.isArray(arr) ? arr : [];
    } catch {
      state.profiles = [];
    }
    renderProfiles();
  }

  async function saveProfilesToDisk() {
    await apiPost('/api/profiles', state.profiles);
  }

  function renderProfiles() {
    const list = $('#profiles-list');
    $('#profile-count').textContent = `${state.profiles.length} saved`;
    list.innerHTML = '';
    if (!state.profiles.length) {
      list.innerHTML = '<div class="card-note">No saved profiles yet. Save your current Studio look above!</div>';
      return;
    }
    state.profiles.forEach((p, i) => {
      const safeHex = /^#[0-9a-fA-F]{6}$/.test(p.hex || '') ? p.hex.toUpperCase() : '#00FFFF';
      const card = document.createElement('div');
      card.className = 'profile-card';
      card.innerHTML =
        `<div class="profile-head">` +
          `<div class="profile-title"><span class="chip-swatch" style="background:${safeHex};box-shadow:0 0 8px ${safeHex}"></span><span></span></div>` +
        `</div>` +
        `<div class="profile-meta"></div>` +
        `<div class="profile-actions">` +
          `<button type="button" class="btn btn-sm btn-secondary">Apply</button>` +
          `<button type="button" class="btn btn-sm btn-ghost">Delete</button>` +
        `</div>`;
      card.querySelector('.profile-title span:last-child').textContent = String(p.name || 'Untitled');
      card.querySelector('.profile-meta').textContent = `M${Number(p.mode) || 0} · Bri ${Number(p.brightness) || 0} · Spd ${Number(p.speed) || 0} · ${safeHex}`;
      const [applyBtn, delBtn] = card.querySelectorAll('button');
      applyBtn.addEventListener('click', () => {
        state.mode = p.mode;
        state.speed = p.speed;
        state.brightness = p.brightness;
        state.flag = p.flag;
        state.variant = p.variant;
        state.hex = p.hex;
        if (Array.isArray(p.keyColors) && p.keyColors.length === state.keys.length) {
          state.keyColors = p.keyColors.slice();
        }
        updateSummaryUI();
        applyMainToHardware();
      });
      delBtn.addEventListener('click', async () => {
        state.profiles.splice(i, 1);
        await saveProfilesToDisk();
        renderProfiles();
        toast(`Deleted profile "${p.name}"`);
      });
      list.appendChild(card);
    });
  }

  // Gentle Mood Rotator
  function stopRotator() {
    clearInterval(state.rotatorTimer);
    state.rotatorTimer = null;
    $('#chk-rotator').checked = false;
    $('#rotator-status').textContent = 'Idle';
  }

  function startRotator() {
    stopRotator();
    const chosenIds = Array.from(document.querySelectorAll('#rotator-themes input:checked')).map(i => i.value);
    const chosen = THEMES.filter(t => chosenIds.includes(t.id));
    if (chosen.length < 2) {
      toast('Select at least 2 themes for the mood rotator', true);
      return;
    }
    const sec = Math.max(15, Number($('#select-rotator-interval').value) || 30);
    $('#chk-rotator').checked = true;
    const step = () => {
      const th = chosen[state.rotatorIdx % chosen.length];
      state.rotatorIdx++;
      applyThemeObject(th);
      applyMainToHardware(true);
      $('#rotator-status').textContent = `Active: ${th.name} (every ${sec}s)`;
    };
    step();
    state.rotatorTimer = setInterval(step, sec * 1000);
  }

  // Wire events
  function bindEvents() {
    $('#btn-refresh').addEventListener('click', () => refreshStatus(false));
    $('#btn-diag-refresh').addEventListener('click', () => refreshStatus(false));
    $('#btn-restore').addEventListener('click', restoreOriginal);
    $('#btn-apply-main').addEventListener('click', () => applyMainToHardware(false));
    $('#btn-apply-side').addEventListener('click', applySideToHardware);
    $('#btn-sync-side').addEventListener('click', () => {
      state.sideMode = Math.min(5, state.mode);
      $('#select-side-mode').value = String(state.sideMode);
      applySideToHardware();
    });

    $('#btn-quit').addEventListener('click', async () => {
      try { await apiPost('/api/quit'); } catch {}
      window.close();
    });

    $('#input-color').addEventListener('input', (e) => {
      state.hex = e.target.value.toUpperCase();
      updateSummaryUI();
      scheduleAutoApply();
    });

    $('#input-hex').addEventListener('change', (e) => {
      let v = e.target.value.trim();
      if (!v.startsWith('#')) v = '#' + v;
      if (/^#[0-9a-fA-F]{6}$/.test(v)) {
        state.hex = v.toUpperCase();
        updateSummaryUI();
        scheduleAutoApply();
      } else {
        e.target.value = state.hex;
        toast('Enter a 6-digit hex color like #00FFFF', true);
      }
    });

    $('#input-brightness').addEventListener('input', (e) => {
      state.brightness = Number(e.target.value);
      updateSummaryUI();
      scheduleAutoApply();
    });

    $('#input-speed').addEventListener('input', (e) => {
      state.speed = Number(e.target.value);
      updateSummaryUI();
      scheduleAutoApply();
    });

    $('#select-flag').addEventListener('change', (e) => {
      state.flag = Number(e.target.value);
      updateSummaryUI();
      scheduleAutoApply();
    });

    $('#select-variant').addEventListener('change', (e) => {
      state.variant = Number(e.target.value);
      updateSummaryUI();
      scheduleAutoApply();
    });

    $('#select-side-mode').addEventListener('change', (e) => {
      state.sideMode = Number(e.target.value);
    });

    document.querySelectorAll('[data-mode-filter]').forEach(btn => {
      btn.addEventListener('click', () => {
        state.modeFilter = btn.dataset.modeFilter;
        document.querySelectorAll('[data-mode-filter]').forEach(b => b.classList.toggle('active', b === btn));
        renderModes();
      });
    });

    $('#chk-rotator').addEventListener('change', (e) => {
      if (e.target.checked) startRotator();
      else stopRotator();
    });
    $('#select-rotator-interval').addEventListener('change', () => {
      if ($('#chk-rotator').checked) startRotator();
    });

    // Per-key
    $('#paint-color').addEventListener('input', (e) => {
      state.paintHex = e.target.value.toUpperCase();
      $('#paint-hex-label').textContent = state.paintHex;
      setPaintTool('paint');
    });
    document.querySelectorAll('[data-tool]').forEach(btn => {
      btn.addEventListener('click', () => setPaintTool(btn.dataset.tool));
    });
    $('#btn-pk-fill').addEventListener('click', () => {
      state.keyColors.fill(state.paintHex);
    });
    $('#btn-pk-clear').addEventListener('click', () => {
      state.keyColors.fill('#000000');
    });
    $('#btn-pk-wasd').addEventListener('click', () => {
      state.keys.forEach(k => {
        if (['KeyW','KeyA','KeyS','KeyD'].includes(k.code)) state.keyColors[k.idx] = state.paintHex;
      });
    });
    $('#btn-pk-arrows').addEventListener('click', () => {
      state.keys.forEach(k => {
        if (['ArrowUp','ArrowDown','ArrowLeft','ArrowRight'].includes(k.code)) state.keyColors[k.idx] = state.paintHex;
      });
    });
    $('#btn-pk-frow').addEventListener('click', () => {
      state.keys.forEach(k => {
        if (k.visRow === 0) state.keyColors[k.idx] = state.paintHex;
      });
    });
    $('#btn-pk-upload').addEventListener('click', uploadPerKey);

    // Profiles
    $('#save-profile-form').addEventListener('submit', async (e) => {
      e.preventDefault();
      const name = $('#profile-name').value.trim();
      if (!name) return;
      state.profiles.push({
        name,
        mode: state.mode,
        speed: state.speed,
        brightness: state.brightness,
        flag: state.flag,
        variant: state.variant,
        hex: state.hex,
        keyColors: state.keyColors.slice()
      });
      await saveProfilesToDisk();
      $('#profile-name').value = '';
      renderProfiles();
      toast(`Saved profile "${name}"`);
    });

    $('#btn-export-profiles').addEventListener('click', () => {
      const blob = new Blob([JSON.stringify(state.profiles, null, 2)], { type: 'application/json' });
      const a = document.createElement('a');
      a.href = URL.createObjectURL(blob);
      a.download = 'zeb-max-ninja-200-profiles.json';
      a.click();
      URL.revokeObjectURL(a.href);
    });

    $('#input-import-profiles').addEventListener('change', async (e) => {
      const file = e.target.files[0];
      if (!file) return;
      try {
        const text = await file.text();
        const data = JSON.parse(text);
        if (!Array.isArray(data)) throw new Error('Expected a JSON array');
        state.profiles = data;
        await saveProfilesToDisk();
        renderProfiles();
        toast(`Imported ${data.length} profiles`);
      } catch (err) {
        toast('Import failed: ' + err.message, true);
      }
      e.target.value = '';
    });

    $('#btn-read-userpic').addEventListener('click', async () => {
      $('#diag-log').textContent = 'Reading GET_USERPIC (0x8C) yc500 pages 0..5…';
      try {
        const r = await apiGet('/api/userpic/read');
        if (r.ok) {
          const nzSummary = (r.nonZero || []).map(x => `p${x.page}[${x.offset}]=${x.value}`).join(', ');
          $('#diag-log').textContent =
            `Non-zero entries (${(r.nonZero || []).length}): ${nzSummary || 'none'}\n\n` +
            r.pages.map((p, i) => `P${i}: ${p}`).join('\n');
        } else {
          $('#diag-log').textContent = r.error || 'Read failed';
        }
      } catch (err) {
        $('#diag-log').textContent = 'Error: ' + err.message;
      }
    });
  }

  // ===== Smart Automation Tab =====
  let autoConfig = null;

  function populateThemeOptions(selectEl, selectedName) {
    selectEl.innerHTML = '';
    THEMES.forEach(t => {
      const opt = document.createElement('option');
      opt.value = t.id;
      opt.textContent = `${t.name} (M${t.mode})`;
      if (t.name === selectedName || t.id === selectedName) opt.selected = true;
      selectEl.appendChild(opt);
    });
  }

  function renderAutomationUI(data) {
    if (!data || !data.config) return;
    autoConfig = data.config;
    $('#chk-auto-switch').checked = !!autoConfig.autoSwitchEnabled;
    $('#chk-idle-dim').checked = !!autoConfig.idleDimEnabled;
    $('#input-idle-min').value = String(autoConfig.idleMinutes || 5);
    $('#input-idle-bri').value = String(autoConfig.idleBrightness != null ? autoConfig.idleBrightness : 0);
    $('#chk-hotkeys-enabled').checked = autoConfig.hotkeysEnabled !== false;
    $('#chk-startup').checked = !!data.startup;
    $('#auto-status-text').textContent = data.statusText || 'Idle';
    $('#auto-fg-label').textContent = 'Foreground: ' + (data.foreground || '—');

    const hkList = $('#hotkey-list');
    hkList.innerHTML = '';
    (autoConfig.hotkeys || []).forEach(slot => {
      const row = document.createElement('div');
      row.className = 'hotkey-row';
      const kbd = document.createElement('span');
      kbd.className = 'hotkey-kbd';
      kbd.textContent = slot.combo;
      const sel = document.createElement('select');
      populateThemeOptions(sel, slot.label);
      sel.addEventListener('change', () => {
        const th = THEMES.find(t => t.id === sel.value);
        if (th) {
          slot.label = th.name; slot.mode = th.mode; slot.speed = th.speed;
          slot.brightness = th.brightness; slot.flag = th.flag; slot.variant = th.variant; slot.hex = th.hex;
        }
      });
      const chk = document.createElement('input');
      chk.type = 'checkbox';
      chk.setAttribute('switch', '');
      chk.setAttribute('role', 'switch');
      chk.checked = !!slot.enabled;
      chk.addEventListener('change', () => { slot.enabled = chk.checked; });
      row.append(kbd, sel, chk);
      hkList.appendChild(row);
    });

    const rList = $('#rules-list');
    rList.innerHTML = '';
    if (!autoConfig.rules || !autoConfig.rules.length) {
      rList.innerHTML = '<div class="card-note">No app rules yet. Add a game or app above!</div>';
      return;
    }
    autoConfig.rules.forEach((rule, idx) => {
      const safeHex = /^#[0-9a-fA-F]{6}$/.test(rule.hex || '') ? rule.hex : '#00FFFF';
      const row = document.createElement('div');
      row.className = 'rule-row';
      const chk = document.createElement('input');
      chk.type = 'checkbox';
      chk.checked = !!rule.enabled;
      chk.addEventListener('change', () => { rule.enabled = chk.checked; });
      const info = document.createElement('div');
      const strong = document.createElement('strong');
      strong.className = 'mono';
      strong.textContent = rule.process;
      const sub = document.createElement('div');
      sub.className = 'card-note';
      sub.textContent = `→ ${rule.label || 'Custom'} (M${rule.mode}, Bri ${rule.brightness}, ${safeHex})`;
      info.append(strong, sub);
      const sw = document.createElement('span');
      sw.className = 'chip-swatch';
      sw.style.background = safeHex;
      const del = document.createElement('button');
      del.type = 'button';
      del.className = 'btn btn-sm btn-ghost';
      del.textContent = 'Delete';
      del.addEventListener('click', () => {
        autoConfig.rules.splice(idx, 1);
        renderAutomationUI({ config: autoConfig, startup: $('#chk-startup').checked, statusText: $('#auto-status-text').textContent, foreground: '' });
      });
      row.append(chk, info, sw, del);
      rList.appendChild(row);
    });
  }

  async function loadAutomation() {
    try {
      const data = await apiGet('/api/automation');
      renderAutomationUI(data);
    } catch {}
  }

  function bindAutomationEvents() {
    populateThemeOptions($('#rule-theme'), 'cyberpunk');
    $('#btn-detect-apps').addEventListener('click', async () => {
      try {
        const res = await apiGet('/api/apps');
        const dl = $('#open-apps-list');
        dl.innerHTML = '';
        (res.apps || []).forEach(a => {
          const opt = document.createElement('option');
          opt.value = a;
          dl.appendChild(opt);
        });
        toast(`Found ${(res.apps || []).length} open apps — pick from the box`);
      } catch (err) {
        toast('Could not detect apps: ' + err.message, true);
      }
    });

    $('#add-rule-form').addEventListener('submit', (e) => {
      e.preventDefault();
      if (!autoConfig) return;
      const proc = $('#rule-process').value.trim().replace(/\.exe$/i, '');
      if (!proc) return;
      const th = THEMES.find(t => t.id === $('#rule-theme').value) || THEMES[0];
      autoConfig.rules.push({
        process: proc, enabled: true, label: th.name,
        mode: th.mode, speed: th.speed, brightness: th.brightness, flag: th.flag, variant: th.variant, hex: th.hex
      });
      $('#rule-process').value = '';
      renderAutomationUI({ config: autoConfig, startup: $('#chk-startup').checked, statusText: $('#auto-status-text').textContent, foreground: '' });
    });

    $('#chk-startup').addEventListener('change', async (e) => {
      try {
        const res = await apiPost('/api/startup', { enabled: e.target.checked });
        e.target.checked = !!res.enabled;
        toast(res.enabled ? 'Enabled Start with Windows (tray mode)' : 'Disabled Start with Windows');
      } catch (err) {
        toast('Startup toggle failed: ' + err.message, true);
      }
    });

    $('#btn-auto-save').addEventListener('click', async () => {
      if (!autoConfig) return;
      autoConfig.autoSwitchEnabled = $('#chk-auto-switch').checked;
      autoConfig.idleDimEnabled = $('#chk-idle-dim').checked;
      autoConfig.idleMinutes = Number($('#input-idle-min').value) || 5;
      autoConfig.idleBrightness = Number($('#input-idle-bri').value) || 0;
      autoConfig.hotkeysEnabled = $('#chk-hotkeys-enabled').checked;
      try {
        const res = await apiPost('/api/automation', autoConfig);
        if (res.ok) {
          renderAutomationUI(res.state);
          toast('Saved automation & global hotkeys (Ctrl+Alt+1..5)');
        } else {
          toast(res.error || 'Save failed', true);
        }
      } catch (err) {
        toast('Save error: ' + err.message, true);
      }
    });
  }

  // ===== Hardware Tweaks Tab (yc500) =====
  async function loadHardware(silent = false) {
    try {
      const h = await apiGet('/api/hardware');
      if (!h.ok) {
        $('#hw-log').textContent = h.error || 'Hardware read failed.';
        return;
      }
      $('#input-debounce').value = String(h.debounceMs);
      $('#val-debounce').textContent = `${h.debounceMs} ms`;
      syncSliderVars($('#input-debounce'));
      $('#chk-hw-winlock').checked = !!h.winLock;
      $('#chk-hw-wasdswap').checked = !!h.wasdSwap;
      $('#chk-hw-autoos').checked = !!h.autoOs;
      $('#chk-hw-ledoff').checked = !!h.ledOff;
      $('#chk-hw-sidedoff').checked = !!h.sideLedOff;
      $('#hw-mac-badge').textContent = 'Mac Mode: ' + (h.macMode ? 'On' : 'Off');
      $('#input-sleep-bt').value = String(h.sleepBtSec);
      $('#input-sleep-24').value = String(h.sleep24gSec);
      $('#input-deep-bt').value = String(h.deepBtSec);
      $('#input-deep-24').value = String(h.deep24gSec);
      $('#hw-log').textContent =
        `Family: yc500 | Profile: ${h.profile} | Raw flags: 0x${h.rawFlags.toString(16).toUpperCase().padStart(2,'0')}\n` +
        `GET_DEBOUNCE  (0x91): ${h.rawDeb}\nGET_SLEEPTIME (0x92): ${h.rawSleep}\nGET_KBOPTION  (0x86): ${h.rawOpt}\nGET_AUTO_OS   (0x97): ${h.rawOs}`;
      if (!silent) toast('Loaded live yc500 hardware settings');
    } catch (err) {
      $('#hw-log').textContent = 'Error: ' + err.message;
    }
  }

  function bindHardwareEvents() {
    $('#input-debounce').addEventListener('input', (e) => {
      $('#val-debounce').textContent = `${e.target.value} ms`;
      syncSliderVars(e.target);
    });
    $('#btn-hw-refresh').addEventListener('click', () => loadHardware(false));
    $('#btn-hw-save-debounce').addEventListener('click', async () => {
      const ms = Number($('#input-debounce').value) || 1;
      const res = await apiPost('/api/hardware/debounce', { debounceMs: ms });
      if (res.ok) toast(`Debounce set to ${res.debounceMs} ms`);
      else toast(res.error || 'Failed', true);
      loadHardware(true);
    });

    const saveOpts = async () => {
      const res = await apiPost('/api/hardware/options', {
        winLock: $('#chk-hw-winlock').checked,
        wasdSwap: $('#chk-hw-wasdswap').checked,
        ledOff: $('#chk-hw-ledoff').checked,
        sideLedOff: $('#chk-hw-sidedoff').checked
      });
      if (res.ok) toast('Updated keyboard options');
      else toast(res.error || 'Failed', true);
    };
    $('#chk-hw-winlock').addEventListener('change', saveOpts);
    $('#chk-hw-wasdswap').addEventListener('change', saveOpts);
    $('#chk-hw-ledoff').addEventListener('change', saveOpts);
    $('#chk-hw-sidedoff').addEventListener('change', saveOpts);
    $('#chk-hw-autoos').addEventListener('change', async (e) => {
      const res = await apiPost('/api/hardware/autoos', { autoOs: e.target.checked });
      if (res.ok) toast(`Auto-OS detection ${res.autoOs ? 'enabled' : 'disabled'}`);
      else toast(res.error || 'Failed', true);
    });

    $('#btn-hw-sleep-default').addEventListener('click', () => {
      $('#input-sleep-bt').value = '120';
      $('#input-sleep-24').value = '120';
      $('#input-deep-bt').value = '1800';
      $('#input-deep-24').value = '1800';
    });
    $('#btn-hw-save-sleep').addEventListener('click', async () => {
      const res = await apiPost('/api/hardware/sleep', {
        sleepBtSec: parseInt($('#input-sleep-bt').value, 10) || 0,
        sleep24gSec: parseInt($('#input-sleep-24').value, 10) || 0,
        deepBtSec: parseInt($('#input-deep-bt').value, 10) || 0,
        deep24gSec: parseInt($('#input-deep-24').value, 10) || 0
      });
      if (res.ok) toast('Updated wireless sleep timers');
      else toast(res.error || 'Failed', true);
      loadHardware(true);
    });

    $('#btn-hw-read-matrix').addEventListener('click', async () => {
      $('#hw-log').textContent = 'Reading GET_KEYMATRIX (0x89) pages 0..7…';
      try {
        const m = await apiGet('/api/hardware/matrix');
        if (m.ok) {
          const lines = (m.slots || []).map(s => `[${s.slot}:c${s.col}r${s.row}=${s.bytes}]`);
          $('#hw-log').textContent = `Mapped slots (${m.count}):\n` + lines.join(' ');
        } else {
          $('#hw-log').textContent = m.error || 'Read failed';
        }
      } catch (err) {
        $('#hw-log').textContent = 'Error: ' + err.message;
      }
    });
  }

  // Boot (serialize hardware reads to avoid overlapping yc500 HID control transfers)
  buildKeyboard();
  renderThemes();
  renderModes();
  renderSwatches();
  renderPkPresets();
  initTabs();
  bindEvents();
  bindAutomationEvents();
  bindHardwareEvents();
  updateSummaryUI();
  (async () => {
    await refreshStatus(true);
    await loadHardware(true);
    await loadAutomation();
    await loadProfiles();
  })();
  requestAnimationFrame(renderPreview);
})();
