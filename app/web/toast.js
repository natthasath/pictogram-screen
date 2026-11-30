// Notification of PictogramScreen.exe, in place of the Windows balloon tip.
// Host → page: {type:'toast', kind:'info'|'warning', title, body, action, duration}
// Page → host: 'ready', {type:'size', height}, 'action', 'close'

const $ = (id) => document.getElementById(id);
const host = window.chrome.webview;

function show(msg) {
  const panel = $('panel');
  panel.dataset.kind = msg.kind;
  $('glyph').setAttribute('href', msg.kind === 'warning' ? '#i-alert' : '#i-lock');
  $('title').textContent = msg.title;
  $('body').textContent = msg.body;
  $('actions').hidden = !msg.action;
  $('action').textContent = msg.action || '';

  // The bar running out closes the notification; hovering pauses it (popup.css).
  const timer = $('timer');
  timer.classList.remove('is-running');
  panel.classList.remove('is-opening');
  void panel.offsetWidth; // restart both animations
  timer.style.setProperty('--duration', `${msg.duration}ms`);
  timer.classList.add('is-running');
  panel.classList.add('is-opening');
}

$('timer').addEventListener('animationend', () => host.postMessage('close'));
$('close').addEventListener('click', () => host.postMessage('close'));
$('action').addEventListener('click', () => host.postMessage('action'));
addEventListener('contextmenu', (e) => e.preventDefault());

// Measured directly as well, since a hidden window does not render and its ResizeObserver stays silent.
function sendSize() {
  host.postMessage({ type: 'size', height: Math.ceil($('panel').getBoundingClientRect().height) });
}
new ResizeObserver(sendSize).observe($('panel'));
document.fonts.ready.then(sendSize);

host.addEventListener('message', (e) => {
  if (e.data.type === 'toast') {
    show(e.data);
    sendSize();
  }
});

host.postMessage('ready');
