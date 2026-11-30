// Tray flyout of PictogramScreen.exe, opened by clicking the tray icon.
// Host → page: {type:'state', name, role, design, theme, lockOnDismiss, startWithWindows, screens:{id:{hotkey, accent}}}
// Page → host: 'ready', {type:'size', height}, {type:'show', id}, {type:'set', key, value}, 'settings', 'exit', 'close'

const $ = (id) => document.getElementById(id);
const host = window.chrome.webview;

let state = null;

function send(msg) {
  host.postMessage(msg);
}

function tile(screen) {
  const pref = state.screens[screen.id] || {};
  const b = document.createElement('button');
  b.type = 'button';
  b.className = 'tile';
  b.style.setProperty('--tile-accent', pref.accent || screen.accent);
  b.setAttribute('aria-label', `${screen.th} · ${screen.en}${pref.hotkey ? ` (${pref.hotkey})` : ''}`);
  b.innerHTML = `<span class="tile-glyph"><svg viewBox="0 0 240 240" aria-hidden="true">${screen.icon}</svg></span><span class="tile-name"></span>`;
  b.querySelector('.tile-name').textContent = screen.th;
  b.addEventListener('click', () => send({ type: 'show', id: screen.id }));
  b.addEventListener('pointerenter', () => detail(screen));
  b.addEventListener('focus', () => detail(screen));
  b.addEventListener('pointerleave', () => detail(null));
  return b;
}

// The line under the tiles names the screen under the pointer and its hotkey.
function detail(screen) {
  const line = $('detail');
  const key = $('detail-key');
  line.classList.toggle('is-active', !!screen);
  if (!screen) {
    $('detail-text').textContent = 'ชี้ที่หน้าจอเพื่อดูคีย์ลัด · Point at a screen to see its hotkey';
    key.hidden = true;
    return;
  }
  const hotkey = (state.screens[screen.id] || {}).hotkey;
  $('detail-text').textContent = `${screen.th} · ${screen.en}`;
  key.hidden = false;
  key.textContent = hotkey || 'ไม่มีคีย์ลัด · No hotkey';
  key.classList.toggle('is-empty', !hotkey);
}

function render() {
  $('who').textContent = [state.name, state.role].filter(Boolean).join(' · ') || 'หน้าจอพักสำหรับโต๊ะทำงาน · Desk lock screen';
  $('tiles').replaceChildren(...SCREENS.map(tile));
  detail(null);
  for (const group of ['design', 'theme']) {
    for (const b of $(group).querySelectorAll('.button')) {
      b.setAttribute('aria-pressed', String(b.dataset.value === state[group]));
    }
  }
  $('lock').setAttribute('aria-checked', String(state.lockOnDismiss));
  $('startup').setAttribute('aria-checked', String(state.startWithWindows));
}

function set(key, value) {
  state[key] = value;
  render();
  send({ type: 'set', key, value });
}

for (const group of ['design', 'theme']) {
  $(group).addEventListener('click', (e) => {
    const b = e.target.closest('.button');
    if (b && b.dataset.value !== state[group]) set(group, b.dataset.value);
  });
}
$('lock').addEventListener('click', () => set('lockOnDismiss', !state.lockOnDismiss));
$('startup').addEventListener('click', () => set('startWithWindows', !state.startWithWindows));
$('open-settings').addEventListener('click', () => send('settings'));
$('exit').addEventListener('click', () => send('exit'));

addEventListener('keydown', (e) => {
  if (e.key === 'Escape') send('close');
});
addEventListener('contextmenu', (e) => e.preventDefault());

// The host sizes the window to the panel, in CSS pixels. Measured directly as well, since a
// hidden window does not render and its ResizeObserver stays silent until it is shown.
function sendSize() {
  send({ type: 'size', height: Math.ceil($('panel').getBoundingClientRect().height) });
}
new ResizeObserver(sendSize).observe($('panel'));
document.fonts.ready.then(sendSize);

host.addEventListener('message', (e) => {
  const msg = e.data;
  if (msg.type === 'state') {
    state = msg;
    render();
    sendSize();
  } else if (msg.type === 'opened') {
    const panel = $('panel');
    panel.classList.remove('is-opening');
    void panel.offsetWidth; // restart the animation
    panel.classList.add('is-opening');
    // WebView2 moves focus to the first tile when the window takes focus; Tab still reaches it.
    document.activeElement?.blur();
    detail(null);
  }
});

send('ready');
