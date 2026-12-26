// Drive the WebGL build in headless Chrome, muted: keys, pointer, wheel, screenshots, console lines (PLAN §12.80).
//   node tools/browser/drive.mjs <url> <steps.json> <outDir>
// steps: [{"waitFor": "regex", "timeout": 120}, {"wait": 2}, {"key": "Enter"}, {"keyDown": "f"}, {"keyUp": "f"},
//         {"move": [x, y]}, {"click": [x, y]}, {"dblclick": [x, y]}, {"drag": [x1, y1, x2, y2]}, {"wheel": [x, y, dy, times]},
//         {"down": [x, y, "right"]}, {"up": [x, y, "right"]},
//         {"press": "right"}, {"release": "right"},
//         {"touch": [x1, y1, x2, y2]}: a finger put down, drawn there and lifted; {"touch": [x, y]}, a tap (with TOUCH),
//         {"shot": "name"}, {"grep": "regex", "cut": 600}, {"eval": "js"},
//         {"cast": "name"} ... {"castStop": true}: every frame the page shows, into <outDir>/<name>/ (PLAN §12.138)]
//                                                                          (x, y in CSS pixels of the window)
// Each run has a profile of its own under <outDir>, so a load is a cold one. The page is opened only once the
// throttles below are set, and a waitFor line says how long after the page was asked for it came.
//   WIN=1728,1000  the window in CSS pixels, the browser's own 87 at the top among them: at a device scale of 1.5 the page is
//                  the owner's 2592 x 1370 (1280,807 makes it 1920 x 1080)
//   DSF=2          the device scale (default 1.5); with ?dpr=2, a Retina screen at its full sharpness (PLAN §12.142)
//   FPS60=1        frames held to the display's rate, as a player sees them (otherwise as fast as they can be drawn)
//   CPU=4          the page's CPU slowed that many times (Chrome's own throttling): a slower machine
//   NET=25         the network held to that many megabits a second, with 40 ms of latency: a home line
//   TOUCH=844,390  a touch screen of that many CSS pixels, whatever the window: with DSF=2 and ?phone=1 in the address, a
//                  phone held sideways (phone.json's steps are for this one)
import { spawn } from 'node:child_process';
import fs from 'node:fs';

const [, , url, stepsFile, outDir] = process.argv;
if (!url || !stepsFile || !outDir) { console.error('node drive.mjs <url> <steps.json> <outDir>'); process.exit(2); }
const steps = JSON.parse(fs.readFileSync(stepsFile, 'utf8'));
fs.mkdirSync(outDir, { recursive: true });
const port = 9333 + Math.floor(Math.random() * 500);
// HEADFUL=1: a window on the screen, where the browser gives a pointer lock and full screen (headless refuses both).
const chromeBin = process.env.CHROME ?? '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome';
const chrome = spawn(chromeBin, [
  ...(process.env.HEADFUL ? [] : ['--headless=new']), `--user-data-dir=${outDir}/chrome-prof`, '--no-first-run', '--no-default-browser-check', '--mute-audio',
  ...(process.env.FPS60 ? [] : ['--disable-gpu-vsync', '--disable-frame-rate-limit']),
  '--disable-renderer-backgrounding', '--disable-background-timer-throttling',
  '--disable-backgrounding-occluded-windows',
  '--use-angle=metal', '--enable-gpu', '--ignore-gpu-blocklist', `--force-device-scale-factor=${process.env.DSF ?? '1.5'}`, `--window-size=${process.env.WIN ?? '1728,1000'}`,
  `--remote-debugging-port=${port}`, 'about:blank'], { stdio: ['ignore', 'ignore', 'ignore'] });
const sleep = (s) => new Promise((r) => setTimeout(r, s * 1000));
let ws, id = 0, cast = null, castN = 0;
let traceEvents = [], traceName = null, traceDone = null;
const pending = new Map();
const lines = [];
async function connect() {
  for (let i = 0; i < 60; i++) {
    try {
      const list = await (await fetch(`http://127.0.0.1:${port}/json/list`)).json();
      const page = list.find((t) => t.type === 'page');
      if (page) { ws = new WebSocket(page.webSocketDebuggerUrl); break; }
    } catch (e) { /* not up yet */ }
    await sleep(0.5);
  }
  if (!ws) throw new Error('no page to drive');
  await new Promise((r) => ws.addEventListener('open', r));
  ws.addEventListener('message', (m) => {
    const msg = JSON.parse(m.data);
    if (msg.id && pending.has(msg.id)) { pending.get(msg.id)(msg); pending.delete(msg.id); }
    if (msg.method === 'Tracing.dataCollected') { traceEvents.push(...msg.params.value); return; }
    if (msg.method === 'Tracing.tracingComplete') { traceDone?.(); return; }
    if (msg.method === 'Page.screencastFrame') {
      ws.send(JSON.stringify({ id: ++id, method: 'Page.screencastFrameAck', params: { sessionId: msg.params.sessionId } }));
      if (cast) {
        const t = msg.params.metadata.timestamp.toFixed(3);
        fs.writeFileSync(`${outDir}/${cast}/${String(castN++).padStart(4, '0')}_${t}.jpg`, Buffer.from(msg.params.data, 'base64'));
      }
    }
    if (msg.method === 'Runtime.consoleAPICalled') {
      const text = msg.params.args.map((a) => a.value ?? a.description ?? '').join(' ');
      lines.push(text);
      fs.appendFileSync(`${outDir}/console.txt`, text + '\n');
    }
  });
}
const send = (method, params = {}) => new Promise((r) => { const i = ++id; pending.set(i, r); ws.send(JSON.stringify({ id: i, method, params })); });
const keys = {
  Enter: ['Enter', 'Enter', 13], Escape: ['Escape', 'Escape', 27], Tab: ['Tab', 'Tab', 9], ' ': [' ', 'Space', 32],
  ']': [']', 'BracketRight', 221], '[': ['[', 'BracketLeft', 219], Shift: ['Shift', 'ShiftLeft', 16],
};
function keyInfo(k) {
  if (keys[k]) return keys[k];
  if (/^[a-z]$/.test(k)) return [k, `Key${k.toUpperCase()}`, k.toUpperCase().charCodeAt(0)];
  if (/^[0-9]$/.test(k)) return [k, `Digit${k}`, k.charCodeAt(0)];
  throw new Error('key ' + k);
}
async function key(type, k, modifiers = 0) {
  const [kk, code, vk] = keyInfo(k);
  await send('Input.dispatchKeyEvent', { type, key: kk, code, windowsVirtualKeyCode: vk, nativeVirtualKeyCode: vk, modifiers,
    text: type === 'keyDown' && kk.length === 1 ? kk : undefined });
}
async function main() {
  await connect();
  await send('Runtime.enable');
  await send('Page.enable');
  await send('Network.enable');
  await send('Emulation.setFocusEmulationEnabled', { enabled: true });
  const cpu = Number(process.env.CPU ?? 0);
  if (cpu > 1) await send('Emulation.setCPUThrottlingRate', { rate: cpu });
  // UA='…': the page as another browser sees it (a phone's, for the page that says the game needs a computer).
  if (process.env.UA) await send('Network.setUserAgentOverride', { userAgent: process.env.UA });
  if (process.env.TOUCH) {
    const [width, height] = process.env.TOUCH.split(',').map(Number);
    await send('Emulation.setDeviceMetricsOverride', { width, height, deviceScaleFactor: Number(process.env.DSF ?? 1.5), mobile: true });
    await send('Emulation.setTouchEmulationEnabled', { enabled: true, maxTouchPoints: 5 });
  }
  const net = Number(process.env.NET ?? 0);
  if (net > 0) await send('Network.emulateNetworkConditions', { offline: false, latency: 40,
    downloadThroughput: net * 125000, uploadThroughput: Math.min(net, 10) * 125000 });
  console.log(`  url ${url}${cpu > 1 ? `, CPU slowed ${cpu}x` : ''}${net > 0 ? `, network ${net} Mbit/s` : ''}`);
  let pointer = [864, 456];
  const t0 = Date.now();
  await send('Page.navigate', { url });
  const stamp = () => ((Date.now() - t0) / 1000).toFixed(1).padStart(6);
  for (const s of steps) {
    if (s.waitFor) {
      const re = new RegExp(s.waitFor), until = Date.now() + (s.timeout ?? 120) * 1000;
      while (!lines.some((l) => re.test(l)) && Date.now() < until) await sleep(0.25);
      console.log(`${stamp()} waitFor ${s.waitFor}: ${lines.some((l) => re.test(l)) ? 'seen' : 'TIMED OUT'}`);
    } else if (s.wait) await sleep(s.wait);
    else if (s.key) { await key('keyDown', s.key, s.mod ?? 0); await sleep(0.05); await key('keyUp', s.key, s.mod ?? 0); }
    else if (s.keyDown) await key('keyDown', s.keyDown, s.mod ?? 0);
    else if (s.keyUp) await key('keyUp', s.keyUp, s.mod ?? 0);
    else if (s.move) {
      pointer = s.move;
      await send('Input.dispatchMouseEvent', { type: 'mouseMoved', x: s.move[0], y: s.move[1] });
    } else if (s.click) {
      pointer = s.click;
      await send('Input.dispatchMouseEvent', { type: 'mouseMoved', x: s.click[0], y: s.click[1] });
      await send('Input.dispatchMouseEvent', { type: 'mousePressed', x: s.click[0], y: s.click[1], button: 'left', clickCount: 1 });
      await sleep(0.05);
      await send('Input.dispatchMouseEvent', { type: 'mouseReleased', x: s.click[0], y: s.click[1], button: 'left', clickCount: 1 });
    } else if (s.dblclick) {
      const [x, y] = s.dblclick;
      await send('Input.dispatchMouseEvent', { type: 'mouseMoved', x, y });
      for (const n of [1, 2]) {
        await send('Input.dispatchMouseEvent', { type: 'mousePressed', x, y, button: 'left', clickCount: n, buttons: 1 });
        await sleep(0.03);
        await send('Input.dispatchMouseEvent', { type: 'mouseReleased', x, y, button: 'left', clickCount: n });
        await sleep(0.06);
      }
    } else if (s.down || s.up) {
      // A button held down and let go again later: {"down": [x, y, "right"]} ... {"up": [x, y, "right"]} (the sights, a burst).
      const [x, y, button] = s.down ?? s.up;
      pointer = [x, y];
      // (Moved there first, as a hand does: the game reads where the pointer is from its moves.)
      await send('Input.dispatchMouseEvent', { type: 'mouseMoved', x, y, buttons: s.down ? 0 : (button === 'right' ? 2 : 1) });
      await send('Input.dispatchMouseEvent', { type: s.down ? 'mousePressed' : 'mouseReleased', x, y, button: button ?? 'left', clickCount: 1,
        buttons: s.down ? (button === 'right' ? 2 : 1) : 0 });
    } else if (s.press || s.release) {
      // A button held or let go where the pointer is: {"press": "right"} ... {"release": "right"} (aiming down the sights).
      const b = s.press || s.release;
      await send('Input.dispatchMouseEvent', { type: s.press ? 'mousePressed' : 'mouseReleased', x: pointer[0], y: pointer[1], button: b, clickCount: 1, buttons: s.press ? (b === 'right' ? 2 : 1) : 0 });
    } else if (s.drag) {
      const [x1, y1, x2, y2] = s.drag;
      await send('Input.dispatchMouseEvent', { type: 'mouseMoved', x: x1, y: y1 });
      await send('Input.dispatchMouseEvent', { type: 'mousePressed', x: x1, y: y1, button: 'left', clickCount: 1 });
      for (let i = 1; i <= 10; i++) {
        await sleep(0.03);
        await send('Input.dispatchMouseEvent', { type: 'mouseMoved', x: x1 + (x2 - x1) * i / 10, y: y1 + (y2 - y1) * i / 10, buttons: 1 });
      }
      await send('Input.dispatchMouseEvent', { type: 'mouseReleased', x: x2, y: y2, button: 'left', clickCount: 1 });
    } else if (s.touch) {
      const [x1, y1, x2 = x1, y2 = y1] = s.touch, at = (x, y) => [{ x, y, id: 1 }];
      await send('Input.dispatchTouchEvent', { type: 'touchStart', touchPoints: at(x1, y1) });
      for (let i = 1; i <= 10 && (x2 !== x1 || y2 !== y1); i++) {
        await sleep(0.03);
        await send('Input.dispatchTouchEvent', { type: 'touchMove', touchPoints: at(x1 + (x2 - x1) * i / 10, y1 + (y2 - y1) * i / 10) });
      }
      await sleep(0.05);
      await send('Input.dispatchTouchEvent', { type: 'touchEnd', touchPoints: [] });
    } else if (s.wheel) {
      const [x, y, dy, times] = s.wheel;
      for (let i = 0; i < (times ?? 1); i++) {
        await send('Input.dispatchMouseEvent', { type: 'mouseWheel', x, y, deltaX: 0, deltaY: dy });
        await sleep(0.04);
      }
    } else if (s.shot) {
      const r = await send('Page.captureScreenshot', { format: 'jpeg', quality: 82 });
      fs.writeFileSync(`${outDir}/${s.shot}.jpg`, Buffer.from(r.result.data, 'base64'));
      console.log(`${stamp()} shot ${s.shot}`);
    } else if (s.cast) {
      cast = s.cast; castN = 0; fs.mkdirSync(`${outDir}/${cast}`, { recursive: true });
      await send('Page.startScreencast', { format: 'jpeg', quality: 70, everyNthFrame: 1, maxWidth: 1296, maxHeight: 685 });
      console.log(`${stamp()} cast ${cast}`);
    } else if (s.trace) {
      traceName = s.trace; traceEvents = [];
      await send('Tracing.start', { transferMode: 'ReportEvents', traceConfig: { includedCategories: ['devtools.timeline', 'disabled-by-default-devtools.timeline', 'disabled-by-default-devtools.timeline.frame', 'gpu', 'v8.execute', 'blink.user_timing', 'toplevel'] } });
      console.log(`${stamp()} trace ${traceName}`);
    } else if (s.traceStop) {
      const done = new Promise((r) => { traceDone = r; });
      await send('Tracing.end'); await done;
      fs.writeFileSync(`${outDir}/${traceName}.json`, JSON.stringify({ traceEvents }));
      console.log(`${stamp()} trace stopped, ${traceEvents.length} events`);
    } else if (s.castStop) {
      await send('Page.stopScreencast'); console.log(`${stamp()} cast stopped, ${castN} frames`); cast = null;
    } else if (s.grep) {
      const re = new RegExp(s.grep);
      for (const l of lines.filter((l) => re.test(l))) console.log(l.slice(0, s.cut ?? 600));
    } else if (s.eval) {
      const r = await send('Runtime.evaluate', { expression: s.eval, returnByValue: true, awaitPromise: true });
      console.log(`${stamp()} eval`, JSON.stringify(r.result?.result?.value));
    }
  }
  ws.close();
  chrome.kill('SIGTERM');
}
main().catch((e) => { console.error(e); chrome.kill('SIGKILL'); process.exit(1); });
