// Page shown by PictogramScreen.exe. The host posts {type:'show', ...} messages;
// the page posts 'dismiss' back on real user input, like a screen saver.

const $ = (id) => document.getElementById(id);
const host = window.chrome.webview;

const GRACE_MS = 700; // ignore input right after the hotkey was pressed
const MOVE_PX = 24; // mouse jitter allowed before dismissing

let shownAt = 0;
let origin = null;

function render(msg) {
  const screen = SCREENS.find((s) => s.id === msg.id) ?? SCREENS[0];
  const root = document.documentElement;
  const dotMatrix = msg.design === 'dotmatrix';
  root.dataset.theme = msg.theme;
  root.dataset.design = dotMatrix ? 'dotmatrix' : 'pictogram';
  root.style.setProperty('--accent', msg.accent || (dotMatrix ? DOT_ACCENT : screen.accent));

  $('name').textContent = msg.name;
  $('role').textContent = msg.role;
  const icon = $('icon');
  icon.innerHTML = screen.icon;
  icon.setAttribute('aria-label', screen.en);
  $('title-th').textContent = screen.th;
  $('title-en').textContent = screen.en;
  $('note').textContent = msg.note ?? screen.note;
  renderDotMatrix(screen, msg.note ?? screen.note, [msg.name, msg.role].filter(Boolean).join(' · '));
}

function tick() {
  const d = new Date();
  $('time').textContent = d.toLocaleTimeString('th-TH', { hour: '2-digit', minute: '2-digit' });
  $('date').textContent = d.toLocaleDateString('th-TH', { weekday: 'long', day: 'numeric', month: 'long', year: 'numeric' });
  tickDotMatrix(d, shownAt);
}

function fit() {
  document.documentElement.style.setProperty('--scale', Math.min(innerWidth / 1920, innerHeight / 1080));
}

function dismiss() {
  if (Date.now() - shownAt < GRACE_MS) return;
  host.postMessage('dismiss');
}

host.addEventListener('message', (e) => {
  if (e.data.type !== 'show') return;
  render(e.data);
  shownAt = Date.now();
  tick();
  origin = null;
});

// Holding modifiers alone (part of a Ctrl+Alt+Shift hotkey) must not dismiss.
addEventListener('keydown', (e) => {
  e.preventDefault();
  if (!['Control', 'Alt', 'Shift', 'Meta'].includes(e.key)) dismiss();
});
addEventListener('mousedown', dismiss);
addEventListener('wheel', dismiss);
addEventListener('mousemove', (e) => {
  if (!origin) {
    origin = { x: e.screenX, y: e.screenY };
    return;
  }
  if (Math.hypot(e.screenX - origin.x, e.screenY - origin.y) > MOVE_PX) dismiss();
});
addEventListener('contextmenu', (e) => e.preventDefault());
addEventListener('resize', fit);

fit();
tick();
setInterval(tick, 1000);
host.postMessage('ready');
