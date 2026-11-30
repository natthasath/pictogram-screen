// Settings window of PictogramScreen.exe (SettingsForm.cs). The host posts {type:'init'} with the
// current settings; the page posts 'probe' (a hotkey to check), 'saveImage', 'save' and 'cancel'.
// state.screens[id] = {hotkey: "" for none, note, accent: null for the design's default}.

const $ = (id) => document.getElementById(id);
const host = window.chrome.webview;

let state = null;
let initial = '';
let defaults = null;
let unavailable = new Set();
let selected = SCREENS[0].id;
let capturing = null; // screen id whose hotkey is being recorded
let previewReady = false;

const defaultHotkey = (s) => `Ctrl+Alt+Shift+${s.key}`;
const designAccent = (s) => (state.design === 'dotmatrix' ? DOT_ACCENT : s.accent);
const accentOf = (s) => state.screens[s.id].accent || designAccent(s);
const who = () => [state.name, state.role].filter(Boolean).join(' · ');

// Rendering

function renderAll() {
  $('name').value = state.name;
  $('role').value = state.role;
  setSwitch($('lock'), state.lockOnDismiss);
  setSwitch($('startup'), state.startWithWindows);
  setSegmented($('design'), state.design);
  setSegmented($('theme'), state.theme);
  renderScreens();
  renderPreview();
  renderStatus();
}

function setSwitch(el, on) {
  el.setAttribute('aria-checked', String(on));
}

function setSegmented(group, value) {
  for (const b of group.querySelectorAll('.button')) b.setAttribute('aria-pressed', String(b.dataset.value === value));
}

function duplicates() {
  const owners = {};
  for (const s of SCREENS) {
    const hk = state.screens[s.id].hotkey;
    if (hk) (owners[hk] ??= []).push(s);
  }
  return owners;
}

function renderScreens() {
  const owners = duplicates();
  $('screen-list').replaceChildren(...SCREENS.map((s) => screenRow(s, owners)));
}

function screenRow(s, owners) {
  const pref = state.screens[s.id];
  const li = document.createElement('li');
  li.className = 'screen-row';
  li.dataset.id = s.id;
  li.setAttribute('aria-selected', String(s.id === selected));
  li.style.setProperty('--c', accentOf(s));

  const glyph = document.createElement('span');
  glyph.className = 'screen-glyph';
  glyph.innerHTML = `<svg viewBox="0 0 240 240" aria-hidden="true">${s.icon}</svg>`;

  const name = document.createElement('span');
  name.className = 'screen-name';
  name.innerHTML = '<b></b><small></small>';
  name.firstChild.textContent = s.th;
  name.lastChild.textContent = s.en;

  const hotkey = document.createElement('button');
  hotkey.type = 'button';
  hotkey.className = 'hotkey';
  const taken = pref.hotkey && unavailable.has(pref.hotkey);
  if (capturing === s.id) {
    hotkey.dataset.state = 'capturing';
    hotkey.textContent = 'กดปุ่ม… · Press keys';
  } else {
    hotkey.textContent = pref.hotkey || '—';
    hotkey.classList.toggle('is-empty', !pref.hotkey);
    hotkey.classList.toggle('is-taken', Boolean(taken));
    hotkey.title = taken ? 'ถูกโปรแกรมอื่นใช้อยู่ · Taken by another program' : 'คลิกเพื่อเปลี่ยน · Click to change';
  }
  hotkey.addEventListener('click', (e) => {
    e.stopPropagation();
    select(s.id);
    startCapture(s.id);
  });

  const swatch = document.createElement('label');
  swatch.className = 'swatch';
  swatch.title = 'สี · Accent';
  const color = document.createElement('input');
  color.type = 'color';
  color.value = accentOf(s).toLowerCase();
  color.addEventListener('input', () => {
    // The design's own default is stored as "no override", so it follows a design change.
    pref.accent = color.value.toLowerCase() === designAccent(s).toLowerCase() ? null : color.value;
    li.style.setProperty('--c', accentOf(s));
    changed();
  });
  swatch.append(color);

  const note = document.createElement('input');
  note.className = 'input note';
  note.value = pref.note;
  note.placeholder = s.note;
  note.addEventListener('input', () => {
    pref.note = note.value;
    changed();
  });

  li.append(glyph, name, hotkey, swatch, note);

  const others = pref.hotkey ? owners[pref.hotkey].filter((o) => o !== s) : [];
  if (others.length || taken) {
    const err = document.createElement('div');
    err.className = 'row-error';
    err.textContent = others.length
      ? `คีย์ลัดซ้ำกับ ${others[0].th} · Same hotkey as ${others[0].en}`
      : 'ถูกโปรแกรมอื่นใช้อยู่ ให้เปลี่ยนเป็นปุ่มอื่น · Taken by another program, pick another';
    li.append(err);
  }

  li.addEventListener('click', () => select(s.id));
  return li;
}

function select(id) {
  if (selected === id) return;
  selected = id;
  for (const row of $('screen-list').children) row.setAttribute('aria-selected', String(row.dataset.id === id));
  renderPreview();
}

function renderPreview() {
  const s = SCREENS.find((x) => x.id === selected);
  $('preview-name').textContent = `${s.th} · ${s.en}`;
  if (!previewReady) return;
  $('preview').contentWindow.show({
    type: 'show',
    id: s.id,
    name: state.name,
    role: state.role,
    theme: state.theme,
    design: state.design,
    note: state.screens[s.id].note,
    accent: state.screens[s.id].accent,
  });
}

function renderStatus(message, error = false) {
  const status = $('status');
  const dirty = JSON.stringify(state) !== initial;
  status.className = 'save-status' + (error ? ' is-error' : !message && dirty ? ' is-dirty' : '');
  status.textContent = message || (dirty ? 'มีการเปลี่ยนแปลงที่ยังไม่ได้บันทึก · Unsaved changes' : '');
}

function changed() {
  renderPreview();
  renderStatus();
}

// Hotkey recording

function startCapture(id) {
  capturing = id;
  renderScreens();
  document.querySelector(`.screen-row[data-id="${id}"] .hotkey`).focus();
}

function stopCapture() {
  capturing = null;
  renderScreens();
  renderStatus();
}

addEventListener('keydown', (e) => {
  if (!capturing) {
    if (e.key === 'Escape') host.postMessage({ type: 'cancel' });
    return;
  }
  e.preventDefault();
  e.stopPropagation();
  const mods = e.ctrlKey || e.altKey || e.shiftKey;
  if (e.key === 'Escape' && !mods) return stopCapture();
  if ((e.key === 'Delete' || e.key === 'Backspace') && !mods) {
    state.screens[capturing].hotkey = '';
    return stopCapture();
  }
  if (['Control', 'Alt', 'Shift', 'Meta', 'AltGraph'].includes(e.key)) return;
  // The host turns the key into "Ctrl+Alt+Shift+M" and checks that no other program holds it.
  host.postMessage({ type: 'probe', id: capturing, keyCode: e.keyCode, ctrl: e.ctrlKey, alt: e.altKey, shift: e.shiftKey });
}, true);

addEventListener('mousedown', (e) => {
  if (capturing && !e.target.closest('.hotkey')) stopCapture();
});

// Host messages

const handlers = {
  init(m) {
    defaults = m.defaults;
    unavailable = new Set(m.unavailable);
    state = m.settings;
    initial = JSON.stringify(state);
    renderAll();
  },
  hotkey(m) {
    if (!m.text) {
      renderStatus('คีย์ลัดต้องมี Ctrl หรือ Alt · A hotkey needs Ctrl or Alt', true);
      return;
    }
    state.screens[m.id].hotkey = m.text;
    if (m.taken) unavailable.add(m.text);
    else unavailable.delete(m.text);
    stopCapture();
  },
  imageSaved(m) {
    renderStatus(`บันทึกรูปแล้ว · Saved ${m.path}`);
  },
  error(m) {
    renderStatus(m.message, true);
  },
};

host.addEventListener('message', (e) => handlers[e.data.type]?.(e.data));

// Controls

$('name').addEventListener('input', (e) => {
  state.name = e.target.value;
  changed();
});
$('role').addEventListener('input', (e) => {
  state.role = e.target.value;
  changed();
});
$('reset-who').addEventListener('click', () => {
  state.name = $('name').value = defaults.name;
  state.role = $('role').value = defaults.role;
  changed();
});

for (const [id, key] of [['lock', 'lockOnDismiss'], ['startup', 'startWithWindows']]) {
  $(id).addEventListener('click', () => {
    state[key] = !state[key];
    setSwitch($(id), state[key]);
    renderStatus();
  });
}

for (const [id, key] of [['design', 'design'], ['theme', 'theme']]) {
  $(id).addEventListener('click', (e) => {
    const b = e.target.closest('.button');
    if (!b) return;
    state[key] = b.dataset.value;
    setSegmented($(id), state[key]);
    if (key === 'design') renderScreens(); // swatches show the new design's default accent
    changed();
  });
}

$('reset-screens').addEventListener('click', () => {
  for (const s of SCREENS) state.screens[s.id] = { hotkey: defaultHotkey(s), note: s.note, accent: null };
  renderScreens();
  changed();
});

$('cancel').addEventListener('click', () => host.postMessage({ type: 'cancel' }));

$('save').addEventListener('click', () => {
  const owners = duplicates();
  const dup = Object.keys(owners).find((hk) => owners[hk].length > 1);
  if (dup) {
    renderStatus(`คีย์ลัด ${dup} ซ้ำกัน · Duplicate hotkey`, true);
    document.querySelector(`.screen-row[data-id="${owners[dup][1].id}"]`).scrollIntoView({ block: 'center', behavior: 'smooth' });
    return;
  }
  host.postMessage({ type: 'save', settings: state });
});

// Sidebar: highlight the section in view.

const scroll = $('scroll');
const navItems = [...document.querySelectorAll('.settings-nav-item')];
scroll.addEventListener('scroll', () => {
  const top = scroll.getBoundingClientRect().top + 80;
  let current = navItems[0];
  for (const a of navItems) {
    if (document.querySelector(a.getAttribute('href')).getBoundingClientRect().top <= top) current = a;
  }
  if (scroll.scrollTop + scroll.clientHeight >= scroll.scrollHeight - 2) current = navItems[navItems.length - 1];
  for (const a of navItems) {
    if (a === current) a.setAttribute('aria-current', 'location');
    else a.removeAttribute('aria-current');
  }
});
for (const a of navItems) {
  a.addEventListener('click', (e) => {
    e.preventDefault();
    document.querySelector(a.getAttribute('href')).scrollIntoView({ behavior: 'smooth' });
  });
}

// Preview and Save image

$('preview').addEventListener('load', () => {
  previewReady = true;
  if (state) renderPreview();
});

function imageSizes() {
  const w = Math.round(screen.width * devicePixelRatio);
  const h = Math.round(screen.height * devicePixelRatio);
  const sizes = [{ w, h, label: `หน้าจอนี้ · This screen ${w} × ${h}` }];
  for (const [sw, sh, name] of [[1920, 1080, 'Full HD'], [2560, 1440, 'QHD'], [3840, 2160, '4K']]) {
    if (sw !== w || sh !== h) sizes.push({ w: sw, h: sh, label: `${sw} × ${sh} ${name}` });
  }
  return sizes;
}

const sizes = imageSizes();
$('size').replaceChildren(...sizes.map((s, i) => new Option(s.label, i)));

$('save-image').addEventListener('click', () => {
  const size = sizes[$('size').value];
  host.postMessage({
    type: 'saveImage',
    width: size.w,
    height: size.h,
    fileName: `${selected}-${state.design}-${size.w}x${size.h}.png`,
  });
});

// Called by the host around Page.captureScreenshot: the preview takes the image's aspect ratio,
// and the returned clip with `scale` renders it at exactly width x height pixels.
function beginCapture(width, height) {
  const frame = $('preview');
  frame.parentElement.classList.add('is-capturing');
  frame.style.aspectRatio = `${width} / ${height}`;
  frame.scrollIntoView({ block: 'nearest' });
  const r = frame.getBoundingClientRect();
  frame.contentWindow.fit();
  // Stay two device pixels inside the frame so its antialiased edges don't show, keeping the aspect ratio.
  const w = r.width - 4 / devicePixelRatio;
  const h = (w * height) / width;
  // Chromium multiplies the scale by the display scale (125%, 150%...), so divide it out.
  return { x: r.left + (r.width - w) / 2, y: r.top + (r.height - h) / 2, width: w, height: h, scale: width / w / devicePixelRatio };
}

function endCapture() {
  const frame = $('preview');
  frame.parentElement.classList.remove('is-capturing');
  frame.style.aspectRatio = '';
  frame.contentWindow.fit();
}

host.postMessage({ type: 'ready' });
