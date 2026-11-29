const SETTINGS_KEY = 'Q'; // Ctrl+Alt+Shift+Q opens settings
const FULLSCREEN_KEY = 'F'; // Ctrl+Alt+Shift+F toggles fullscreen
const STORAGE = 'pictogram-screen';

const $ = (id) => document.getElementById(id);

const defaults = { name: '[ชื่อ-นามสกุล]', role: '[ตำแหน่ง · หน่วยงาน]', theme: 'dark', screens: {} };

function load() {
  try {
    return { ...defaults, ...JSON.parse(localStorage.getItem(STORAGE)) };
  } catch {
    return { ...defaults };
  }
}

function save() {
  try {
    localStorage.setItem(STORAGE, JSON.stringify(prefs));
  } catch {
    // Storage can be unavailable (private mode); settings then last for this session only.
  }
}

const prefs = load();
let current = SCREENS.find((s) => s.id === location.hash.slice(1)) ?? SCREENS[0];

function screenValue(screen, field) {
  return prefs.screens[screen.id]?.[field] ?? screen[field];
}

function render() {
  const root = document.documentElement;
  root.dataset.theme = prefs.theme;
  root.style.setProperty('--accent', screenValue(current, 'accent'));

  $('name').textContent = prefs.name;
  $('role').textContent = prefs.role;

  const icon = $('icon');
  icon.innerHTML = current.icon;
  icon.setAttribute('aria-label', current.en);
  $('title-th').textContent = current.th;
  $('title-en').textContent = current.en;
  $('note').textContent = screenValue(current, 'note');
  document.title = `${current.th} · ${current.en}`;
}

function tick() {
  const d = new Date();
  $('time').textContent = d.toLocaleTimeString('th-TH', { hour: '2-digit', minute: '2-digit' });
  $('date').textContent = d.toLocaleDateString('th-TH', { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' });
}

function fit() {
  const scale = Math.min(innerWidth / 1920, innerHeight / 1080);
  $('screen').style.setProperty('--scale', scale);
}

function show(screen) {
  current = screen;
  history.replaceState(null, '', `#${screen.id}`);
  render();
}

// Settings dialog

const dialog = $('settings');
const form = $('settings-form');

function openSettings() {
  form.elements.name.value = prefs.name;
  form.elements.role.value = prefs.role;
  form.elements.theme.value = prefs.theme;
  form.elements.note.value = screenValue(current, 'note');
  form.elements.accent.value = screenValue(current, 'accent');
  dialog.showModal();
}

form.addEventListener('submit', () => {
  const f = form.elements;
  prefs.name = f.name.value;
  prefs.role = f.role.value;
  prefs.theme = f.theme.value;
  const overrides = {};
  if (f.note.value !== current.note) overrides.note = f.note.value;
  if (f.accent.value.toLowerCase() !== current.accent.toLowerCase()) overrides.accent = f.accent.value;
  prefs.screens[current.id] = overrides;
  save();
  render();
});

$('settings-reset').addEventListener('click', () => {
  delete prefs.screens[current.id];
  save();
  render();
  dialog.close();
});

$('key-list').innerHTML = [
  ...SCREENS.map((s) => [s.key, `${s.th} · ${s.en}`]),
  [SETTINGS_KEY, 'ตั้งค่า · Settings'],
  [FULLSCREEN_KEY, 'เต็มจอ · Fullscreen'],
]
  .map(([key, label]) => `<li><kbd>Ctrl+Alt+Shift+${key}</kbd> ${label}</li>`)
  .join('');

// Keyboard: Ctrl+Alt+Shift+<letter>. Match on `code` so it works with a Thai keyboard layout too.

addEventListener('keydown', (e) => {
  if (!(e.ctrlKey && e.altKey && e.shiftKey) || !e.code.startsWith('Key')) return;
  const key = e.code.slice(3);

  if (key === SETTINGS_KEY) {
    e.preventDefault();
    dialog.open ? dialog.close() : openSettings();
    return;
  }
  if (key === FULLSCREEN_KEY) {
    e.preventDefault();
    document.fullscreenElement ? document.exitFullscreen() : document.documentElement.requestFullscreen();
    return;
  }
  const screen = SCREENS.find((s) => s.key === key);
  if (screen && !dialog.open) {
    e.preventDefault();
    show(screen);
  }
});

addEventListener('hashchange', () => {
  const screen = SCREENS.find((s) => s.id === location.hash.slice(1));
  if (screen) show(screen);
});
addEventListener('resize', fit);

render();
tick();
fit();
setInterval(tick, 10000);
