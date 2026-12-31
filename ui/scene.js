// The page behind the desktop icons. It only receives { scene, paused, quality } and draws.
import { Scene } from './scenes.js';
import { modeOf } from './quality.js';
const s = new Scene(document.getElementById('c')); let m;
const draw = () => m && s.show(m.scene, m.paused, modeOf(m.quality));
window.chrome.webview.addEventListener('message', e => { m = e.data; draw(); });
addEventListener('resize', draw);
