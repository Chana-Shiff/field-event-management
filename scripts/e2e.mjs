// End-to-end check of the flow: signed source -> Agent -> Api -> SQL Server -> SignalR.
// No dependencies (Node 22+). Run with Docker only:  docker compose run --rm e2e
//
//   check                 the full scenario (default)
//   wait                  until the Api and the Agent answer
//   send <tag> <count>    send events and expect 202 (used while the Api is down)
//   expect <tag> <count>  wait until exactly <count> events with <tag> are stored
//   health                print the Agent health report
import { createHmac, randomUUID } from 'node:crypto';

const config = {
  api: process.env.API_URL ?? 'https://localhost:7000',
  agent: process.env.AGENT_URL ?? 'https://localhost:7001',
  sourceId: process.env.SOURCE_ID ?? 'sensor-01',
  secret: process.env.SOURCE_SECRET,
  password: process.env.DEMO_PASSWORD,
  agentApiKey: process.env.AGENT_API_KEY,
};

const separator = '\u001e';
const sleep = (ms) => new Promise((resolve) => setTimeout(resolve, ms));
let failures = 0;

function report(ok, name, detail = '') {
  console.log(`${ok ? 'PASS' : 'FAIL'}  ${name}${!ok && detail ? `  (${detail})` : ''}`);
  if (!ok) failures += 1;
}

async function until(probe, timeoutMs, intervalMs = 500) {
  const deadline = Date.now() + timeoutMs;
  for (;;) {
    const value = await probe().catch(() => undefined);
    if (value) return value;
    if (Date.now() > deadline) return undefined;
    await sleep(intervalMs);
  }
}

async function send(body, { secret = config.secret, sourceId = config.sourceId, skew = 0 } = {}) {
  const text = typeof body === 'string' ? body : JSON.stringify(body);
  const timestamp = String(Math.floor(Date.now() / 1000) + skew);
  const signature = createHmac('sha256', secret).update(`${timestamp}.${text}`).digest('hex');
  const response = await fetch(`${config.agent}/sources/${sourceId}/events`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', 'X-Timestamp': timestamp, 'X-Signature': signature },
    body: text,
  });
  return response.status;
}

async function login() {
  const response = await fetch(`${config.api}/api/auth/login`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify({ userName: 'dispatcher', password: config.password }),
  });
  if (!response.ok) throw new Error(`login failed: HTTP ${response.status}`);
  return (await response.json()).accessToken;
}

async function listEvents(token) {
  const response = await fetch(`${config.api}/api/events`, { headers: { Authorization: `Bearer ${token}` } });
  if (!response.ok) throw new Error(`list failed: HTTP ${response.status}`);
  return response.json();
}

const titled = async (token, tag) => (await listEvents(token)).filter((e) => e.title.includes(tag));

/** A minimal SignalR client (JSON protocol over WebSocket), acting as the dispatcher's browser. */
async function connectHub(token) {
  const negotiation = await fetch(`${config.api}/hubs/events/negotiate?negotiateVersion=1`, {
    method: 'POST',
    headers: { Authorization: `Bearer ${token}` },
  });
  if (!negotiation.ok) throw new Error(`negotiate failed: HTTP ${negotiation.status}`);
  const { connectionToken } = await negotiation.json();

  const url = `${config.api.replace(/^http/, 'ws')}/hubs/events`
    + `?id=${encodeURIComponent(connectionToken)}&access_token=${encodeURIComponent(token)}`;
  const socket = new WebSocket(url);
  const received = [];
  let keepAlive;

  await new Promise((resolve, reject) => {
    const timer = setTimeout(() => reject(new Error('hub handshake timed out')), 10_000);
    socket.addEventListener('open', () => socket.send(`{"protocol":"json","version":1}${separator}`));
    socket.addEventListener('error', () => reject(new Error('hub connection failed')));
    socket.addEventListener('message', ({ data }) => {
      for (const frame of String(data).split(separator).filter(Boolean)) {
        const message = JSON.parse(frame);
        if (message.type === undefined) {
          clearTimeout(timer);
          if (message.error) reject(new Error(message.error));
          else resolve();
        } else if (message.type === 1 && message.target === 'notification') {
          received.push(message.arguments[0]);
        }
      }
    });
  });

  keepAlive = setInterval(() => socket.send(`{"type":6}${separator}`), 10_000);
  return {
    notificationsFor: (title) => received.filter((n) => n.type === 'eventCreated' && n.body === title),
    close: () => {
      clearInterval(keepAlive);
      socket.close();
    },
  };
}

function event(title, extra = {}) {
  return {
    title,
    description: 'Pressure drop',
    location: 'Site 4',
    priority: 'High',
    occurredAt: new Date().toISOString(),
    ...extra,
  };
}

async function check() {
  const run = randomUUID().slice(0, 8);
  const token = await login();
  report(true, 'dispatcher can log in');
  const hub = await connectHub(token);
  report(true, 'dispatcher joins the SignalR hub');

  // The flow itself.
  const title = `E2E ${run} main`;
  const body = event(title, { externalId: `${run}-main` });
  const started = Date.now();
  report((await send(body)) === 202, 'Agent accepts a signed event (202)');
  const first = await until(async () => hub.notificationsFor(title)[0], 30_000, 100);
  report(Boolean(first), 'dispatcher is notified in real time', 'no notification within 30s');
  if (first) console.log(`      notification arrived after ${Date.now() - started} ms`);
  let stored = await titled(token, title);
  report(stored.length === 1 && stored[0].status === 'New' && stored[0].id === first?.eventId,
    'event is stored once, with status New', JSON.stringify(stored));

  // Idempotency.
  report((await send(body)) === 202, 'the same event sent again is accepted by the Agent');
  const noKeyTitle = `E2E ${run} no-external-id`;
  const noKey = JSON.stringify(event(noKeyTitle));
  await send(noKey);
  await send(noKey);
  // Keys that differ only in case are different events (binary collation).
  const caseTitle = `E2E ${run} case`;
  await send(event(caseTitle, { externalId: `${run}-case-a` }));
  await send(event(caseTitle, { externalId: `${run}-CASE-A` }));
  await until(async () => (await titled(token, caseTitle)).length === 2, 30_000);
  await sleep(5000);
  report((await titled(token, title)).length === 1, 'a repeated externalId creates no second event');
  report(hub.notificationsFor(title).length === 1, 'a duplicate sends no second notification');
  report((await titled(token, noKeyTitle)).length === 1, 'a repeat without externalId creates no second event');
  report((await titled(token, caseTitle)).length === 2, 'external ids differing only in case stay separate');

  // Order: an event that happened earlier but arrives later is listed after the newer one (ADR-04).
  const newerTitle = `E2E ${run} order newer`;
  const olderTitle = `E2E ${run} order older`;
  await send(event(newerTitle, { externalId: `${run}-newer` }));
  await until(async () => (await titled(token, newerTitle)).length === 1, 30_000);
  const hourAgo = new Date(Date.now() - 3_600_000).toISOString();
  await send(event(olderTitle, { externalId: `${run}-older`, occurredAt: hourAgo }));
  await until(async () => (await titled(token, olderTitle)).length === 1, 30_000);
  const order = (await titled(token, `E2E ${run} order`)).map((e) => e.title);
  report(order.join('|') === `${newerTitle}|${olderTitle}`, 'the list is ordered by the time the event happened',
    order.join(' | '));

  // Authentication and validation at the Agent.
  const rejected = event(`E2E ${run} rejected`, { externalId: `${run}-rejected` });
  report((await send(rejected, { secret: 'wrong-secret' })) === 401, 'wrong signature -> 401');
  report((await send(rejected, { skew: -600 })) === 401, 'stale timestamp -> 401');
  report((await send(rejected, { sourceId: 'unknown-source' })) === 401, 'unknown source -> 401');
  report((await send(rejected, { sourceId: 'legacy-01' })) === 401, 'inactive source -> 401');
  report((await send({ title: rejected.title })) === 400, 'no externalId and no occurredAt -> 400');
  report((await send({ ...rejected, priority: 'Urgent' })) === 400, 'unknown priority -> 400');

  // Channel separation on the server.
  const internal = await fetch(`${config.api}/api/internal/v1/events`, {
    method: 'POST',
    headers: { 'Content-Type': 'application/json', Authorization: `Bearer ${token}` },
    body: '{}',
  });
  report(internal.status === 401, 'a user token cannot call the Agent endpoint', `HTTP ${internal.status}`);
  const asAgent = await fetch(`${config.api}/api/events`, { headers: { 'X-Agent-Api-Key': config.agentApiKey } });
  report(asAgent.status === 401, 'the Agent key cannot read user endpoints', `HTTP ${asAgent.status}`);
  const anonymous = await fetch(`${config.api}/api/events`);
  report(anonymous.status === 401, 'anonymous requests are refused', `HTTP ${anonymous.status}`);

  report((await titled(token, rejected.title)).length === 0, 'nothing rejected reached the database');
  hub.close();
}

async function waitForServices() {
  for (const [name, url] of [['Api', config.api], ['Agent', config.agent]]) {
    const up = await until(async () => (await fetch(`${url}/health`)).ok, 180_000, 2000);
    report(Boolean(up), `${name} is healthy`, url);
  }
}

async function sendMany(tag, count) {
  for (let i = 1; i <= count; i += 1) {
    const status = await send(event(`E2E ${tag} #${i}`, { externalId: `${tag}-${i}` }));
    report(status === 202, `Agent accepts event ${i} of ${count} while the Api is down`, `HTTP ${status}`);
  }
}

async function expectStored(tag, count) {
  const token = await until(login, 60_000, 2000);
  const found = token && (await until(async () => {
    const events = await titled(token, tag);
    return events.length >= count && events;
  }, 150_000, 2000));
  report(found?.length === count, `all ${count} events arrived exactly once after the outage`,
    `found ${found?.length ?? 0}`);
}

async function agentHealth() {
  const response = await fetch(`${config.agent}/health`);
  console.log(`HTTP ${response.status} ${await response.text()}`);
}

const [mode = 'check', tag, count] = process.argv.slice(2);
const modes = {
  check,
  wait: waitForServices,
  send: () => sendMany(tag, Number(count)),
  expect: () => expectStored(tag, Number(count)),
  health: agentHealth,
};

try {
  await modes[mode]();
} catch (error) {
  report(false, `${mode} stopped`, `${error.message} ${error.cause?.message ?? ''}`);
}
process.exit(failures === 0 ? 0 : 1);
