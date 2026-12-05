// Drives a real headless browser (Edge or Chrome) through the dispatcher screen and saves the screenshots
// of the README. Also a smoke test: live update without reload, server outage, recovery, rejected token.
// No dependencies (Node 22+). The containers must be running. Optional: BROWSER=<path to the browser>.
import { execFile, spawn } from 'node:child_process';
import { createHash, X509Certificate } from 'node:crypto';
import { existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { promisify } from 'node:util';

const root = join(dirname(fileURLToPath(import.meta.url)), '..');
const output = join(root, 'docs', 'screenshots');
const app = process.env.APP_URL ?? 'https://localhost:7000';
const run = promisify(execFile);
const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms));

function demoPassword() {
  const envFile = join(root, '.env');
  const line = existsSync(envFile) && readFileSync(envFile, 'utf8').match(/^DEMO_USERS_PASSWORD=(.*)$/m);
  return (line && line[1].trim()) || 'ChangeMe_Demo_1';
}

function findBrowser() {
  const { env } = process;
  const candidates = [
    env.BROWSER,
    ...[env['ProgramFiles(x86)'], env.ProgramFiles, env.LOCALAPPDATA].filter(Boolean).flatMap((base) => [
      join(base, 'Microsoft', 'Edge', 'Application', 'msedge.exe'),
      join(base, 'Google', 'Chrome', 'Application', 'chrome.exe'),
    ]),
    '/usr/bin/chromium',
    '/usr/bin/google-chrome',
  ];
  const found = candidates.find((path) => path && existsSync(path));
  if (!found) throw new Error('No Edge or Chrome found. Set BROWSER to its path.');
  return found;
}

async function until(name, probe, timeoutMs = 30_000) {
  const deadline = Date.now() + timeoutMs;
  for (;;) {
    const value = await probe().catch(() => undefined);
    if (value) return value;
    if (Date.now() > deadline) throw new Error(`timed out: ${name}`);
    await sleep(250);
  }
}

async function openBrowser(profile) {
  // Trusts exactly the local demo certificate in this throwaway profile; the machine's trust store is untouched.
  const certificate = new X509Certificate(readFileSync(join(root, 'certs', 'api.crt')));
  const pin = createHash('sha256').update(certificate.publicKey.export({ type: 'spki', format: 'der' })).digest('base64');
  const flags = [
    '--headless=new', '--remote-debugging-port=0', `--user-data-dir=${profile}`, '--no-first-run',
    '--no-default-browser-check', '--hide-scrollbars', `--ignore-certificate-errors-spki-list=${pin}`,
    ...(process.getuid?.() === 0 ? ['--no-sandbox'] : []),
  ];
  const child = spawn(findBrowser(), [...flags, 'about:blank'], { stdio: 'ignore' });
  const portFile = join(profile, 'DevToolsActivePort');
  const port = await until('browser start', async () => readFileSync(portFile, 'utf8').split('\n')[0]);
  const page = await until('browser page', async () =>
    (await (await fetch(`http://127.0.0.1:${port}/json/list`)).json()).find((t) => t.type === 'page'));

  const socket = new WebSocket(page.webSocketDebuggerUrl);
  await new Promise((resolve, reject) => {
    socket.addEventListener('open', resolve);
    socket.addEventListener('error', () => reject(new Error('cannot attach to the browser')));
  });
  const pending = new Map();
  const errors = [];
  let lastId = 0;
  socket.addEventListener('message', ({ data }) => {
    const message = JSON.parse(data);
    if (message.method === 'Runtime.exceptionThrown') errors.push(message.params.exceptionDetails.text);
    const waiter = pending.get(message.id);
    if (!waiter) return;
    pending.delete(message.id);
    if (message.error) waiter.reject(new Error(message.error.message));
    else waiter.resolve(message.result);
  });
  const command = (method, params = {}) => new Promise((resolve, reject) => {
    pending.set(++lastId, { resolve, reject });
    socket.send(JSON.stringify({ id: lastId, method, params }));
  });

  await command('Runtime.enable');
  await command('Page.enable');
  await command('Emulation.setDeviceMetricsOverride', { width: 1200, height: 620, deviceScaleFactor: 1, mobile: false });
  await command('Emulation.setTimezoneOverride', { timezoneId: 'Asia/Jerusalem' });

  const evaluate = async (expression) =>
    (await command('Runtime.evaluate', { expression, returnByValue: true })).result.value;
  return {
    errors,
    evaluate,
    goto: (url) => command('Page.navigate', { url }),
    waitFor: (name, expression, timeoutMs) => until(name, () => evaluate(expression), timeoutMs),
    async screenshot(file) {
      await sleep(500);
      const { data } = await command('Page.captureScreenshot', { format: 'png' });
      writeFileSync(join(output, file), Buffer.from(data, 'base64'));
      console.log(`      saved docs/screenshots/${file}`);
    },
    close() {
      socket.close();
      child.kill();
    },
  };
}

const docker = (...args) => run('docker', ['compose', ...args], { cwd: root, timeout: 180_000 });
let sent = 0;
async function send(title, location, priority) {
  const { stdout } = await docker('run', '--rm', '-T', '-e', `TITLE=${title}`, '-e', `LOCATION=${location}`,
    '-e', `PRIORITY=${priority}`, 'send', `shot-${Date.now()}-${++sent}`);
  if (!stdout.includes('HTTP 202')) throw new Error(`the Agent did not accept "${title}": ${stdout}`);
}

const shows = (text) => `document.querySelector('tbody')?.textContent.includes(${JSON.stringify(text)})`;
const connectionIs = (state) => `!!document.querySelector('[data-testid=connection].${state}')`;
const notReloaded = 'window.sameDocument === true';
const pass = (name) => console.log(`PASS  ${name}`);

const profile = mkdtempSync(join(tmpdir(), 'field-events-browser-'));
let browser;
let apiStopped = false;
try {
  mkdirSync(output, { recursive: true });
  await send('תקלה במשאבה', 'אתר 4', 'Normal');
  await send('ירידת לחץ בקו המים', 'תחנה 2', 'High');

  browser = await openBrowser(profile);
  await browser.goto(`${app}/login`);
  await browser.waitFor('login screen', `!!document.querySelector('#userName')`);
  await browser.screenshot('01-login.png');

  await browser.evaluate(`document.querySelector('#userName').value = 'dispatcher';
    document.querySelector('#password').value = ${JSON.stringify(demoPassword())};
    document.querySelector('button[type=submit]').click();`);
  await browser.waitFor('live connection', connectionIs('connected'));
  await browser.waitFor('stored events', shows('ירידת לחץ בקו המים'), 60_000);
  pass('dispatcher logs in and sees the stored events');
  await browser.screenshot('02-dispatcher.png');

  await browser.evaluate('window.sameDocument = true');
  await send('דליפת גז', 'מבנה 7', 'Critical');
  await browser.waitFor('live event', shows('דליפת גז'));
  await browser.waitFor('no reload', notReloaded);
  pass('a new event appears without a reload');
  await browser.screenshot('03-live-event.png');

  await browser.evaluate(`document.querySelector('[data-testid=new-banner] button').click()`);
  await browser.waitFor('highlighted row', `document.querySelector('tbody tr.unseen').getAnimations().length > 0`, 1500);
  pass('the show button highlights the row of the new event');

  await docker('stop', 'api');
  apiStopped = true;
  await browser.waitFor('disconnected state', connectionIs('reconnecting'), 60_000);
  await browser.waitFor('stale warning', `!!document.querySelector('.banner.error')`, 60_000);
  await send('הפסקת חשמל', 'אתר 9', 'High');
  pass('while the server is down the screen says so and keeps the list');
  await browser.screenshot('04-server-down.png');

  await docker('start', 'api');
  apiStopped = false;
  await browser.waitFor('reconnect', connectionIs('connected'), 150_000);
  await browser.waitFor('event from the outage', shows('הפסקת חשמל'), 150_000);
  await browser.waitFor('no reload', notReloaded);
  pass('after the server returns the screen reconnects and shows the missed event');
  await browser.screenshot('05-recovered.png');

  await browser.evaluate(`const key = 'field-events.session';
    const session = JSON.parse(sessionStorage.getItem(key));
    sessionStorage.setItem(key, JSON.stringify({ ...session, accessToken: 'rejected' }));
    location.reload();`);
  await browser.waitFor('back to login', `location.search.includes('reason=expired') && !!document.querySelector('#userName')`);
  pass('a rejected token returns to the login screen');

  if (browser.errors.length) throw new Error(`browser errors: ${browser.errors.join('; ')}`);
  pass('no uncaught errors in the browser');
} catch (error) {
  console.log(`FAIL  ${error.message}`);
  await browser?.screenshot('failure.png').catch(() => {});
  process.exitCode = 1;
} finally {
  if (apiStopped) await docker('start', 'api').catch(() => {});
  browser?.close();
  await sleep(1000);
  try {
    rmSync(profile, { recursive: true, force: true });
  } catch {
    // The browser may still hold files for a moment; it is a folder in the temp directory.
  }
}
