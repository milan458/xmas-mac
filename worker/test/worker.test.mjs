// Run: node --test worker/test/   (Node 22 or later; no packages needed)
// D1 is stood in for by node:sqlite with the real migration; Dodo and Resend are faked at fetch().
import { test, beforeEach } from 'node:test';
import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { DatabaseSync } from 'node:sqlite';
import worker from '../index.js';
import { verifyWebhook, hourly, cleanEmail, cleanRef, unsubLink } from '../lib.js';

const here = (p) => new URL(p, import.meta.url);
const MIGRATION = readFileSync(here('../migrations/0001_init.sql'), 'utf8');
const SECRET = 'whsec_' + Buffer.from('test-signing-key-0123456789abcdef').toString('base64');

// ---- A small D1 stand-in ----
function d1() {
  const db = new DatabaseSync(':memory:');
  db.exec(MIGRATION);
  const stmt = (sql, args = []) => ({
    bind: (...a) => stmt(sql, a),
    run: async () => { const r = db.prepare(sql).run(...args); return { meta: { changes: Number(r.changes) } }; },
    first: async () => db.prepare(sql).get(...args) ?? null,
    all: async () => ({ results: db.prepare(sql).all(...args) }),
  });
  return { prepare: (sql) => stmt(sql), raw: db };
}

// ---- Fake Dodo and Resend ----
let sent, dodoCalls, keys, failEmail;
const realFetch = globalThis.fetch;
globalThis.fetch = async (url, init = {}) => {
  url = String(url);
  const body = init.body ? JSON.parse(init.body) : null;
  if (url === 'https://api.resend.com/emails') {
    if (failEmail) return new Response('{"message":"down"}', { status: 500 });
    sent.push(body); return new Response('{"id":"em_1"}');
  }
  if (url.startsWith('https://test.dodopayments.com/')) {
    dodoCalls.push({ method: init.method, url, body });
    const path = url.slice('https://test.dodopayments.com'.length);
    if (path.startsWith('/license_keys')) return Response.json({ items: keys });
    if (path === '/discounts') return Response.json({ discount_id: 'dsc_1', code: body.code, ...body });
    if (path === '/checkouts') {
      if (body.discount_codes && body.discount_codes[0] === 'BADCODE') return Response.json({ code: 'NOT_FOUND', message: "Discount code 'BADCODE' doesn't exist" }, { status: 404 });
      return Response.json({ session_id: 'cks_1', checkout_url: 'https://test.checkout.dodopayments.com/session/cks_1' });
    }
  }
  return realFetch(url, init);
};

let env, waits;
const ctx = () => ({ waitUntil: (p) => waits.push(p) });
const settle = async () => { while (waits.length) await waits.shift(); };
beforeEach(() => {
  sent = []; dodoCalls = []; waits = []; failEmail = false;
  keys = [{ id: 'lic_1', key: 'KEY-FOR-GIFT', payment_id: 'pay_TEST_GIFT_1', customer_id: 'cus_TEST_2' }];
  env = { DB: d1(), DODO_API_KEY: 'k', DODO_WEBHOOK_SECRET: SECRET, EMAIL_API_KEY: 're_k', DODO_MODE: 'test',
    ASSETS: { fetch: async () => new Response('static file') } };
});

async function sign(body, ts = Math.floor(Date.now() / 1000), id = 'msg_1') {
  const key = Buffer.from(SECRET.slice(6), 'base64');
  const { createHmac } = await import('node:crypto');
  const sig = createHmac('sha256', key).update(`${id}.${ts}.${body}`).digest('base64');
  return new Headers({ 'webhook-id': id, 'webhook-timestamp': String(ts), 'webhook-signature': `v1,${sig}`, 'content-type': 'application/json' });
}
async function post(path, body, headers = { 'content-type': 'application/json', 'cf-connecting-ip': '1.2.3.4' }) {
  return worker.fetch(new Request('https://skydriftmac.app' + path, { method: 'POST', headers, body: typeof body === 'string' ? body : JSON.stringify(body) }), env, ctx());
}
async function deliver(fixture) {
  const body = readFileSync(here('fixtures/' + fixture), 'utf8');
  const res = await post('/api/dodo/webhook', body, await sign(body));
  await settle();
  return res;
}

// ---- Routing and failing closed ----
test('non-API paths go to the static files', async () => {
  const r = await worker.fetch(new Request('https://skydriftmac.app/features/'), env, ctx());
  assert.equal(await r.text(), 'static file');
});

test('every route answers 503 while its secrets or database are missing', async () => {
  env = { ASSETS: env.ASSETS, DODO_MODE: 'test' };
  for (const [m, p] of [['POST', '/api/dodo/webhook'], ['POST', '/api/gift'], ['POST', '/api/send-link'], ['POST', '/api/waitlist'], ['POST', '/api/e'], ['GET', '/api/unsubscribe']]) {
    const r = await worker.fetch(new Request('https://skydriftmac.app' + p, { method: m, body: m === 'POST' ? '{}' : undefined }), env, ctx());
    assert.equal(r.status, 503, p);
  }
  const s = await (await worker.fetch(new Request('https://skydriftmac.app/api/status'), env, ctx())).json();
  assert.deepEqual(s, { gift: false, sendLink: false, waitlist: false, events: false, mode: 'test' });
});

test('status reports what is switched on', async () => {
  const s = await (await worker.fetch(new Request('https://skydriftmac.app/api/status'), env, ctx())).json();
  assert.deepEqual(s, { gift: true, sendLink: true, waitlist: true, events: true, mode: 'test' });
});

// ---- Webhook ----
test('signature: good, tampered, stale, and missing', async () => {
  const body = '{"type":"x"}';
  assert.equal(await verifyWebhook(SECRET, await sign(body), body), true);
  assert.equal(await verifyWebhook(SECRET, await sign(body), body + ' '), false);
  assert.equal(await verifyWebhook(SECRET, await sign(body, Math.floor(Date.now() / 1000) - 600), body), false);
  assert.equal(await verifyWebhook(SECRET, new Headers(), body), false);
  const r = await post('/api/dodo/webhook', body, new Headers({ 'webhook-id': 'm', 'webhook-timestamp': '1', 'webhook-signature': 'v1,AAAA' }));
  assert.equal(r.status, 401);
});

test('an own purchase stores the order with its ref and emails one gift code', async () => {
  assert.equal((await deliver('payment.succeeded.json')).status, 200);
  const o = env.DB.raw.prepare('SELECT * FROM orders').get();
  assert.equal(o.email, 'ada@example.com');
  assert.equal(o.ref, 'ig-plough-01');
  assert.equal(o.product, 'personal');
  assert.ok(o.coupon_sent_at);
  const disc = dodoCalls.find((c) => c.url.endsWith('/discounts'));
  assert.equal(disc.body.type, 'percentage');
  assert.equal(disc.body.amount, 3000);
  assert.equal(disc.body.usage_limit, 1);
  assert.deepEqual(disc.body.restricted_to, ['pdt_0Nu0Z7eOD01UIhPcVsqR8']);
  assert.equal(sent.length, 1);
  assert.match(sent[0].subject, /\$6\.99/);
  assert.match(sent[0].html, new RegExp(disc.body.code));
  assert.match(sent[0].html, /Unsubscribe/);
  assert.ok(sent[0].headers['List-Unsubscribe']);
});

test('a gift emails the friend the key, the buyer a confirmation and a code; a repeat sends nothing', async () => {
  await deliver('payment.succeeded.gift.json');
  const toFriend = sent.filter((m) => m.to[0] === 'cleo@example.com');
  assert.equal(toFriend.length, 1);
  assert.equal(toFriend[0].subject, 'Ben sent you SkyDrift');
  assert.match(toFriend[0].html, /KEY-FOR-GIFT/);
  assert.match(toFriend[0].html, /Merry Christmas &lt;3/);   // the note is escaped
  assert.doesNotMatch(toFriend[0].subject, /KEY/);
  const toBuyer = sent.filter((m) => m.to[0] === 'ben@example.com');
  assert.equal(toBuyer.length, 2);                          // confirmation + gift code
  assert.ok(toBuyer.every((m) => !/KEY-FOR-GIFT/.test(m.subject + m.html)));
  const before = sent.length;
  await deliver('payment.succeeded.gift.json');            // Dodo retries
  await deliver('payment.succeeded.gift.json');
  assert.equal(sent.length, before);
  assert.equal(env.DB.raw.prepare('SELECT COUNT(*) n FROM coupons').get().n, 1);
});

test('a gift whose key is not ready waits, then goes out from license_key.created', async () => {
  keys = [];
  await deliver('payment.succeeded.gift.json');
  assert.equal(sent.filter((m) => m.to[0] === 'cleo@example.com').length, 0);
  assert.equal(env.DB.raw.prepare('SELECT attempts FROM orders').get().attempts, 1);
  keys = [{ id: 'lic_1', key: 'KEY-FOR-GIFT', payment_id: 'pay_TEST_GIFT_1' }];
  const body = JSON.stringify({ type: 'license_key.created', data: { payload_type: 'LicenseKey', id: 'lic_1', payment_id: 'pay_TEST_GIFT_1' } });
  await post('/api/dodo/webhook', body, await sign(body, undefined, 'msg_2'));
  await settle();
  assert.equal(sent.filter((m) => m.to[0] === 'cleo@example.com').length, 1);
});

test('a key that never turns up alerts support once, from the cron', async () => {
  keys = [];
  await deliver('payment.succeeded.gift.json');
  for (let i = 0; i < 4; i++) await hourly(env, new Date());
  const alerts = sent.filter((m) => m.to[0] === 'business@inertiaprojects.info');
  assert.equal(alerts.length, 1);
});

test('when email is down the work is retried later, not lost', async () => {
  failEmail = true;
  await deliver('payment.succeeded.json');
  assert.equal(env.DB.raw.prepare('SELECT coupon_sent_at FROM orders').get().coupon_sent_at, null);
  failEmail = false;
  await hourly(env, new Date());
  assert.equal(sent.length, 1);
  assert.equal(env.DB.raw.prepare('SELECT COUNT(*) n FROM coupons').get().n, 1);   // the same code, not a second one
  assert.equal(dodoCalls.filter((c) => c.url.endsWith('/discounts')).length, 1);
});

test('payments for other products on the account are ignored', async () => {
  const f = JSON.parse(readFileSync(here('fixtures/payment.succeeded.json'), 'utf8'));
  f.data.product_cart[0].product_id = 'pdt_SOMETHING_ELSE';
  const body = JSON.stringify(f);
  await post('/api/dodo/webhook', body, await sign(body));
  await settle();
  assert.equal(env.DB.raw.prepare('SELECT COUNT(*) n FROM orders').get().n, 0);
  assert.equal(sent.length, 0);
});

// ---- Gift checkout ----
test('gift: makes a checkout with the gift metadata and the code', async () => {
  const r = await post('/api/gift', { name: 'Ben', email: 'ben@example.com', friend_email: 'cleo@example.com', note: 'Hi', plan: 'personal', code: 'gift1234', ref: 'ig-santa-01' });
  assert.equal(r.status, 200);
  assert.equal((await r.json()).url, 'https://test.checkout.dodopayments.com/session/cks_1');
  const c = dodoCalls.find((x) => x.url.endsWith('/checkouts')).body;
  assert.deepEqual(c.product_cart, [{ product_id: 'pdt_0Nu0Z7eOD01UIhPcVsqR8', quantity: 1 }]);
  assert.deepEqual(c.metadata, { gift: '1', gift_to: 'cleo@example.com', gift_from: 'Ben', gift_note: 'Hi', ref: 'ig-santa-01' });
  assert.deepEqual(c.discount_codes, ['GIFT1234']);
  assert.match(c.return_url, /\/thanks\?gift=1&to=cleo%40example\.com$/);
});

test('gift: Family Pack uses the family product and refuses a code', async () => {
  let r = await post('/api/gift', { name: 'Ben', email: 'ben@example.com', friend_email: 'cleo@example.com', plan: 'family' });
  assert.equal(r.status, 200);
  assert.equal(dodoCalls.at(-1).body.product_cart[0].product_id, 'pdt_0Nu0Z7iEDpKAxc4sCWdti');
  r = await post('/api/gift', { name: 'Ben', email: 'ben@example.com', friend_email: 'cleo@example.com', plan: 'family', code: 'X1234' });
  assert.equal(r.status, 400);
});

test('gift: bad input and a bad code get a plain answer', async () => {
  let r = await post('/api/gift', { name: 'Ben', email: 'nope', friend_email: 'cleo@example.com' });
  assert.equal((await r.json()).field, 'email');
  r = await post('/api/gift', { name: 'Ben', email: 'ben@example.com', friend_email: 'ben@example.com' });
  assert.equal((await r.json()).field, 'friend_email');
  r = await post('/api/gift', { name: 'Ben', email: 'ben@example.com', friend_email: 'cleo@example.com', code: 'BADCODE' });
  assert.equal(r.status, 400);
  assert.equal((await r.json()).field, 'code');
});

test('forms are rate-limited per IP', async () => {
  const codes = [];
  for (let i = 0; i < 7; i++) codes.push((await post('/api/waitlist', { email: `w${i}@example.com` })).status);
  assert.deepEqual(codes, [200, 200, 200, 200, 200, 429, 429]);
  const other = await post('/api/waitlist', { email: 'x@example.com' }, { 'content-type': 'application/json', 'cf-connecting-ip': '5.6.7.8' });
  assert.equal(other.status, 200);
});

// ---- Send link, reminder, unsubscribe ----
test('send-link emails once, reminds once a day later, and never if they bought', async () => {
  await post('/api/send-link', { email: 'phone@example.com', ref: 'ig-plough-01' });
  await post('/api/send-link', { email: 'phone@example.com' });
  await post('/api/send-link', { email: 'buyer@example.com' });
  assert.equal(sent.length, 2);
  env.DB.raw.exec(`INSERT INTO orders (payment_id, product, email, created_at) VALUES ('pay_x', 'personal', 'buyer@example.com', '2026-12-17T00:00:00Z')`);
  const later = new Date(Date.now() + 22 * 36e5);
  await hourly(env, later);
  await hourly(env, new Date(later.getTime() + 36e5));
  const reminders = sent.filter((m) => /still want snow/.test(m.subject));
  assert.equal(reminders.length, 1);
  assert.equal(reminders[0].to[0], 'phone@example.com');
  assert.match(reminders[0].subject, /still want snow/);
});

test('unsubscribe link works, stops reminders and coupons, and rejects a forged token', async () => {
  await post('/api/send-link', { email: 'phone@example.com' });
  const link = await unsubLink(env, 'phone@example.com');
  const bad = await worker.fetch(new Request(link.replace(/t=[^&]+/, 't=forged')), env, ctx());
  assert.equal(bad.status, 400);
  const ok = await worker.fetch(new Request(link), env, ctx());
  assert.equal(ok.status, 200);
  await hourly(env, new Date(Date.now() + 22 * 36e5));
  assert.equal(sent.length, 1);
});

test('events: counted per day, name, ref and path; unknown names dropped', async () => {
  await post('/api/e', { n: 'view', p: '/features/?x=1', r: 'ig-plough-01' });
  await post('/api/e', { n: 'view', p: '/features/', r: 'ig-plough-01' });
  await post('/api/e', { n: 'evil', p: '/' });
  const rows = env.DB.raw.prepare('SELECT name, ref, path, count FROM events').all();
  assert.deepEqual(rows.map((r) => ({ ...r })), [{ name: 'view', ref: 'ig-plough-01', path: '/features/', count: 2 }]);
});

test('input cleaning', () => {
  assert.equal(cleanEmail(' A@B.co '), 'a@b.co');
  assert.equal(cleanEmail('a@b'), '');
  assert.equal(cleanEmail('a b@c.de'), '');
  assert.equal(cleanRef('IG Plough_01!'), 'ig-plough-01');
});
