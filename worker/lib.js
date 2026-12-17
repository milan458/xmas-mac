// SkyDrift's small backend (docs/CHANGE_PLAN.md 1.3 to 1.8), run by the same Worker that serves site/.
// The Worker's entry is worker/index.js, which exports only `handler`: Workers treats every named
// export of the entry module as an entry point, so the settings and helpers live here.
// Only /api/* reaches this code (wrangler.jsonc: assets.run_worker_first); every other path is a static
// file. Each route fails closed with HTTP 503 while the secrets or the database it needs are missing,
// and GET /api/status tells the pages which forms to show.
//
// Secrets (wrangler secret put): DODO_API_KEY, DODO_WEBHOOK_SECRET, EMAIL_API_KEY (Resend).
// Vars (wrangler.jsonc): DODO_MODE "test" | "live". Binding: DB (D1), ASSETS.

// ---- Settings: change these, not the code below. ----
export const COUPON_PERCENT = 30;            // off one gifted Personal licence: $9.99 -> $6.99
export const COUPON_DAYS = 14;               // the code expires this many days after the purchase
export const RATE_LIMIT_PER_HOUR = 5;        // per IP, per form
export const REMINDER_AFTER_HOURS = [20, 28];// send-link reminder window
export const ALERT_AFTER_ATTEMPTS = 3;       // tell support when a gift or coupon keeps failing
const SITE = 'https://skydriftmac.app';
const FROM = 'SkyDrift <hello@skydriftmac.app>';
const SUPPORT = 'business@inertiaprojects.info';
const DOWNLOAD = 'https://download.skydriftmac.app/SkyDrift.dmg';
export const PRODUCTS = {
  test: { personal: 'pdt_0Nu0Z7eOD01UIhPcVsqR8', family: 'pdt_0Nu0Z7iEDpKAxc4sCWdti' },
  live: { personal: 'pdt_0Nu3uEIG4IaBDBlscnsF0', family: 'pdt_0Nu3uEEN53MWUJ5Qkht3J' },
};
const PRICES = { personal: '$9.99', family: '$19.99' };
const COUPON_PRICE = '$6.99';
const EVENT_NAMES = new Set(['view', 'film', 'checkout', 'gift', 'download', 'send-link', 'waitlist']);

// What each route needs. A route with anything missing answers 503.
const NEEDS = {
  webhook: ['DB', 'DODO_API_KEY', 'DODO_WEBHOOK_SECRET', 'EMAIL_API_KEY'],
  gift: ['DB', 'DODO_API_KEY', 'DODO_WEBHOOK_SECRET', 'EMAIL_API_KEY'],
  sendLink: ['DB', 'EMAIL_API_KEY'],
  waitlist: ['DB'],
  events: ['DB'],
  unsubscribe: ['DB', 'EMAIL_API_KEY'],
};
const missing = (env, route) => NEEDS[route].filter((k) => !env[k]);

export const handler = {
  async fetch(request, env, ctx) {
    const url = new URL(request.url);
    if (!url.pathname.startsWith('/api/')) {
      return env.ASSETS ? env.ASSETS.fetch(request) : new Response('Not found', { status: 404 });
    }
    try {
      return await route(request, env, ctx, url);
    } catch (e) {
      console.error('api error', url.pathname, e && e.stack || e);
      return json({ error: 'Something went wrong. Please try again.' }, 500);
    }
  },
  async scheduled(event, env, ctx) {
    ctx.waitUntil(hourly(env));
  },
};

async function route(request, env, ctx, url) {
  const p = url.pathname.replace(/\/+$/, '');
  const m = request.method;
  const table = {
    'POST /api/dodo/webhook': ['webhook', webhook],
    'POST /api/gift': ['gift', gift],
    'POST /api/send-link': ['sendLink', sendLink],
    'POST /api/waitlist': ['waitlist', waitlist],
    'POST /api/e': ['events', countEvent],
    'GET /api/unsubscribe': ['unsubscribe', unsubscribe],
  };
  if (m === 'GET' && p === '/api/status') {
    return json({
      gift: missing(env, 'gift').length === 0,
      sendLink: missing(env, 'sendLink').length === 0,
      waitlist: missing(env, 'waitlist').length === 0,
      events: missing(env, 'events').length === 0,
      mode: env.DODO_MODE === 'live' ? 'live' : 'test',   // pages show the gift form to the public only in live
    }, 200, { 'Cache-Control': 'public, max-age=60' });
  }
  const hit = table[`${m} ${p}`];
  if (!hit) return json({ error: 'Not found' }, 404);
  const [name, handler] = hit;
  const gap = missing(env, name);
  if (gap.length) {
    console.error(`${p} is off: missing ${gap.join(', ')}`);
    return json({ error: 'This is not switched on yet.' }, 503);
  }
  return handler(request, env, ctx, url);
}

// ---------------------------------------------------------------------------------------------
// Dodo webhook: payment.succeeded and license_key.created (Standard Webhooks signatures).

export async function verifyWebhook(secret, headers, body, nowSeconds = Math.floor(Date.now() / 1000)) {
  const id = headers.get('webhook-id'), ts = headers.get('webhook-timestamp'), sigs = headers.get('webhook-signature');
  if (!id || !ts || !sigs) return false;
  if (!/^\d+$/.test(ts) || Math.abs(nowSeconds - Number(ts)) > 300) return false;
  const raw = secret.startsWith('whsec_') ? secret.slice(6) : secret;
  let keyBytes;
  try { keyBytes = b64decode(raw); } catch (e) { keyBytes = new TextEncoder().encode(raw); }
  const key = await crypto.subtle.importKey('raw', keyBytes, { name: 'HMAC', hash: 'SHA-256' }, false, ['sign']);
  const mac = new Uint8Array(await crypto.subtle.sign('HMAC', key, new TextEncoder().encode(`${id}.${ts}.${body}`)));
  const expected = b64encode(mac);
  return sigs.split(' ').some((s) => {
    const [v, sig] = s.split(',');
    return v === 'v1' && sig && timingSafeEqual(sig, expected);
  });
}

async function webhook(request, env, ctx) {
  const body = await request.text();
  if (!(await verifyWebhook(env.DODO_WEBHOOK_SECRET, request.headers, body))) {
    console.error('webhook: bad signature');
    return json({ error: 'bad signature' }, 401);
  }
  const event = JSON.parse(body);
  const data = event.data || {};
  if (event.type === 'payment.succeeded') {
    const order = await recordOrder(env, data);
    if (order) ctx.waitUntil(finishOrder(env, order.payment_id).catch((e) => console.error('finishOrder', e)));
  } else if (event.type === 'license_key.created' && data.payment_id) {
    // The key exists now; a waiting gift can go out.
    ctx.waitUntil(finishOrder(env, data.payment_id).catch((e) => console.error('finishOrder', e)));
  }
  return json({ ok: true });
}

export function productKind(env, productId) {
  const ids = PRODUCTS[env.DODO_MODE === 'live' ? 'live' : 'test'];
  if (productId === ids.personal) return 'personal';
  if (productId === ids.family) return 'family';
  return 'other';
}

// Stores a paid order once. Returns the stored row (old or new), or null for payments of other products.
export async function recordOrder(env, p) {
  if (!p.payment_id || (p.status && p.status !== 'succeeded')) return null;
  const product = productKind(env, (p.product_cart && p.product_cart[0] && p.product_cart[0].product_id) || '');
  if (product === 'other') return null;     // another product on the same Dodo account
  const md = p.metadata || {};
  const c = p.customer || {};
  const giftTo = cleanEmail(md.gift_to);
  const isGift = md.gift === '1' && giftTo ? 1 : 0;
  await env.DB.prepare(
    `INSERT OR IGNORE INTO orders (payment_id, product, email, name, customer_id, is_gift, gift_to, gift_from, gift_note, ref, created_at)
     VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)`
  ).bind(p.payment_id, product, (c.email || '').toLowerCase(), c.name || null, c.customer_id || null, isGift,
    isGift ? giftTo : null, isGift ? clip(md.gift_from, 60) : null, isGift ? clip(md.gift_note, 200) : null,
    cleanRef(md.ref) || null, p.created_at || new Date().toISOString()).run();
  if (p.discount_id || (p.discounts && p.discounts.length)) {
    await env.DB.prepare(`UPDATE coupons SET used_at = ? WHERE discount_id = ? AND used_at IS NULL`)
      .bind(new Date().toISOString(), p.discount_id || null).run();
  }
  return env.DB.prepare(`SELECT * FROM orders WHERE payment_id = ?`).bind(p.payment_id).first();
}

// Does whatever is still undone for an order: the buyer's gift code, then the friend's gift.
// Safe to call any number of times; the cron calls it again for anything left over.
export async function finishOrder(env, paymentId, now = new Date()) {
  const o = await env.DB.prepare(`SELECT * FROM orders WHERE payment_id = ?`).bind(paymentId).first();
  if (!o) return { done: false, reason: 'no order' };
  let failed = false;

  if (o.is_gift && !o.gift_sent_at) {
    const key = await licenceKeyFor(env, o);
    if (!key) failed = true;
    else {
      const claimed = await claim(env, 'gift_sent_at', o.payment_id, now);
      if (claimed) {
        try {
          await sendEmail(env, o.gift_to, `${o.gift_from || 'A friend'} sent you SkyDrift`, ...giftEmail(o, key));
        } catch (e) {
          await unclaim(env, 'gift_sent_at', o.payment_id); failed = true; console.error('gift email', e);
        }
        // The buyer's note that it went out; never worth resending the friend's email over.
        if (!failed) await sendEmail(env, o.email, 'Your SkyDrift gift is on its way', ...giftConfirmEmail(o)).catch((e) => console.error('gift confirm', e));
      }
    }
  }

  if (!o.coupon_sent_at && o.email && !(await isUnsubscribed(env, o.email))) {
    const claimed = await claim(env, 'coupon_sent_at', o.payment_id, now);
    if (claimed) {
      try {
        const c = await couponFor(env, o, now);
        await sendEmail(env, o.email, `A gift code for a friend: SkyDrift for ${COUPON_PRICE}`, ...couponEmail(c, await unsubLink(env, o.email)));
      } catch (e) {
        await unclaim(env, 'coupon_sent_at', o.payment_id); failed = true; console.error('coupon', e);
      }
    }
  }

  if (failed) {
    await env.DB.prepare(`UPDATE orders SET attempts = attempts + 1 WHERE payment_id = ?`).bind(o.payment_id).run();
    const after = await env.DB.prepare(`SELECT attempts, alerted_at FROM orders WHERE payment_id = ?`).bind(o.payment_id).first();
    if (after.attempts >= ALERT_AFTER_ATTEMPTS && !after.alerted_at) {
      await env.DB.prepare(`UPDATE orders SET alerted_at = ? WHERE payment_id = ?`).bind(now.toISOString(), o.payment_id).run();
      await sendEmail(env, SUPPORT, `SkyDrift: order ${o.payment_id} needs a hand`,
        `<p>Tried ${after.attempts} times and could not finish order ${esc(o.payment_id)} (${o.is_gift ? 'gift to ' + esc(o.gift_to) : 'gift code'}). Check the Worker logs and Dodo, then send it by hand.</p>`,
        `Tried ${after.attempts} times and could not finish order ${o.payment_id}. Check the Worker logs and Dodo.`).catch(() => {});
    }
  }
  return { done: !failed };
}

// Sets a *_sent_at column only if it is still empty, so two runs can't both send.
async function claim(env, col, id, now) {
  const r = await env.DB.prepare(`UPDATE orders SET ${col} = ? WHERE payment_id = ? AND ${col} IS NULL`).bind(now.toISOString(), id).run();
  return (r.meta && r.meta.changes) === 1;
}
async function unclaim(env, col, id) {
  await env.DB.prepare(`UPDATE orders SET ${col} = NULL WHERE payment_id = ?`).bind(id).run();
}

// ---------------------------------------------------------------------------------------------
// Dodo API

export function dodoBase(env) {
  return env.DODO_MODE === 'live' ? 'https://live.dodopayments.com' : 'https://test.dodopayments.com';
}
async function dodo(env, method, path, body) {
  const r = await fetch(dodoBase(env) + path, {
    method,
    headers: { Authorization: `Bearer ${env.DODO_API_KEY}`, 'Content-Type': 'application/json' },
    body: body ? JSON.stringify(body) : undefined,
  });
  const text = await r.text();
  let data; try { data = text ? JSON.parse(text) : {}; } catch (e) { data = { message: text }; }
  if (!r.ok) { const err = new Error(`Dodo ${method} ${path}: ${r.status} ${data.message || ''}`); err.status = r.status; err.data = data; throw err; }
  return data;
}

// Finds the licence key Dodo made for this payment. Keys carry payment_id; filter on our side too.
export async function licenceKeyFor(env, o) {
  for (let page = 0; page < 5; page++) {
    const q = o.customer_id ? `customer_id=${encodeURIComponent(o.customer_id)}&` : '';
    let data;
    try { data = await dodo(env, 'GET', `/license_keys?${q}payment_id=${encodeURIComponent(o.payment_id)}&page_size=100&page_number=${page}`); }
    catch (e) { console.error('licence keys', e.message); return null; }
    const items = Array.isArray(data) ? data : (data.items || []);
    const k = items.find((x) => x.payment_id === o.payment_id && x.key);
    if (k) return k.key;
    if (items.length < 100) return null;
  }
  return null;
}

async function couponFor(env, o, now) {
  const have = await env.DB.prepare(`SELECT * FROM coupons WHERE order_payment_id = ?`).bind(o.payment_id).first();
  if (have) return have;
  const expires = new Date(now.getTime() + COUPON_DAYS * 864e5);
  expires.setUTCHours(23, 59, 59, 0);
  const code = 'GIFT' + randomCode(8);
  const d = await dodo(env, 'POST', '/discounts', {
    type: 'percentage', amount: COUPON_PERCENT * 100, code, name: `SkyDrift gift code (${o.payment_id})`,
    usage_limit: 1, restricted_to: [PRODUCTS[env.DODO_MODE === 'live' ? 'live' : 'test'].personal],
    expires_at: expires.toISOString(),
  });
  const row = { code: d.code || code, discount_id: d.discount_id || null, order_payment_id: o.payment_id, expires_at: expires.toISOString() };
  await env.DB.prepare(`INSERT OR IGNORE INTO coupons (code, discount_id, order_payment_id, expires_at) VALUES (?, ?, ?, ?)`)
    .bind(row.code, row.discount_id, row.order_payment_id, row.expires_at).run();
  return env.DB.prepare(`SELECT * FROM coupons WHERE order_payment_id = ?`).bind(o.payment_id).first();
}

// ---------------------------------------------------------------------------------------------
// POST /api/gift: make a Dodo checkout for a gift and hand back its URL.

async function gift(request, env, ctx) {
  const f = await formOf(request);
  if (!(await allowed(env, request, 'gift'))) return json({ error: 'Too many tries. Please wait an hour.' }, 429);
  const buyer = cleanEmail(f.email), friend = cleanEmail(f.friend_email);
  const name = clip(f.name, 60), note = clip(f.note, 200);
  const plan = f.plan === 'family' ? 'family' : 'personal';
  const code = String(f.code || '').trim().toUpperCase().replace(/[^A-Z0-9_-]/g, '').slice(0, 40);
  if (!name) return json({ error: 'Please add your name, so your friend knows who it is from.', field: 'name' }, 400);
  if (!buyer) return json({ error: 'Please check your email address.', field: 'email' }, 400);
  if (!friend) return json({ error: "Please check your friend's email address.", field: 'friend_email' }, 400);
  if (friend === buyer) return json({ error: "That's your own address. To buy for yourself, use the Buy button.", field: 'friend_email' }, 400);
  if (code && plan !== 'personal') return json({ error: 'Gift codes are for the Personal licence.', field: 'code' }, 400);
  const ids = PRODUCTS[env.DODO_MODE === 'live' ? 'live' : 'test'];
  const body = {
    product_cart: [{ product_id: ids[plan], quantity: 1 }],
    customer: { email: buyer, name },
    metadata: { gift: '1', gift_to: friend, gift_from: name, gift_note: note, ref: cleanRef(f.ref) || 'gift' },
    return_url: `${SITE}/thanks?gift=1&to=${encodeURIComponent(friend)}`,
  };
  if (code) body.discount_codes = [code];
  try {
    const s = await dodo(env, 'POST', '/checkouts', body);
    if (!s.checkout_url) throw new Error('no checkout_url');
    return json({ url: s.checkout_url });
  } catch (e) {
    if (code && (e.status === 404 || e.status === 400 || e.status === 422)) {
      return json({ error: "That gift code isn't valid any more. Check it, or leave it empty.", field: 'code' }, 400);
    }
    console.error('gift checkout', e.message);
    return json({ error: "Checkout didn't open. Please try again in a minute." }, 502);
  }
}

// ---------------------------------------------------------------------------------------------
// POST /api/send-link (1.7) and /api/waitlist (1.12)

async function sendLink(request, env) {
  const f = await formOf(request);
  if (!(await allowed(env, request, 'send-link'))) return json({ error: 'Too many tries. Please wait an hour.' }, 429);
  const email = cleanEmail(f.email);
  if (!email) return json({ error: 'Please check the email address.', field: 'email' }, 400);
  const now = new Date().toISOString();
  const r = await env.DB.prepare(`INSERT OR IGNORE INTO emails (email, kind, ref, created_at) VALUES (?, 'send-link', ?, ?)`)
    .bind(email, cleanRef(f.ref) || null, now).run();
  if ((r.meta && r.meta.changes) === 1 && !(await isUnsubscribed(env, email))) {
    await sendEmail(env, email, 'SkyDrift: the link for your Mac', ...sendLinkEmail(false, await unsubLink(env, email)));
  }
  return json({ ok: true });   // same answer either way: the form does not reveal who signed up
}

async function waitlist(request, env) {
  const f = await formOf(request);
  if (!(await allowed(env, request, 'waitlist'))) return json({ error: 'Too many tries. Please wait an hour.' }, 429);
  const email = cleanEmail(f.email);
  if (!email) return json({ error: 'Please check the email address.', field: 'email' }, 400);
  // One list for now: "tell me if SkyDrift comes to Windows".
  await env.DB.prepare(`INSERT OR IGNORE INTO emails (email, kind, ref, created_at) VALUES (?, 'waitlist', ?, ?)`)
    .bind(email, cleanRef(f.ref) || null, new Date().toISOString()).run();
  return json({ ok: true });
}

// ---------------------------------------------------------------------------------------------
// POST /api/e (1.8): one anonymous count. Nothing about the visitor is stored.

async function countEvent(request, env) {
  let f; try { f = await formOf(request); } catch (e) { return new Response(null, { status: 204 }); }
  const name = String(f.n || '');
  if (!EVENT_NAMES.has(name)) return new Response(null, { status: 204 });
  const path = String(f.p || '/').split('?')[0].replace(/[^a-z0-9/_.-]/gi, '').slice(0, 80) || '/';
  const day = new Date().toISOString().slice(0, 10);
  await env.DB.prepare(`INSERT INTO events (day, name, ref, path, count) VALUES (?, ?, ?, ?, 1)
    ON CONFLICT(day, name, ref, path) DO UPDATE SET count = count + 1`).bind(day, name, cleanRef(f.r) || '', path).run();
  return new Response(null, { status: 204 });
}

// ---------------------------------------------------------------------------------------------
// GET /api/unsubscribe?e=&t=

export async function unsubToken(env, email) {
  const key = await crypto.subtle.importKey('raw', new TextEncoder().encode('unsub:' + env.EMAIL_API_KEY),
    { name: 'HMAC', hash: 'SHA-256' }, false, ['sign']);
  const mac = new Uint8Array(await crypto.subtle.sign('HMAC', key, new TextEncoder().encode(email.toLowerCase())));
  return b64encode(mac).replace(/[+/=]/g, '').slice(0, 22);
}
export async function unsubLink(env, email) {
  return `${SITE}/api/unsubscribe?e=${encodeURIComponent(email)}&t=${await unsubToken(env, email)}`;
}

async function unsubscribe(request, env, ctx, url) {
  const email = cleanEmail(url.searchParams.get('e'));
  const ok = email && timingSafeEqual(url.searchParams.get('t') || '', await unsubToken(env, email));
  if (ok) {
    const now = new Date().toISOString();
    await env.DB.prepare(`UPDATE emails SET unsubscribed_at = ? WHERE email = ? AND unsubscribed_at IS NULL`).bind(now, email).run();
    await env.DB.prepare(`INSERT OR IGNORE INTO emails (email, kind, created_at, unsubscribed_at) VALUES (?, 'unsubscribed', ?, ?)`).bind(email, now, now).run();
  }
  const msg = ok ? "You're unsubscribed. SkyDrift won't email you again, except for receipts and gifts you buy."
    : "That link didn't work. Write to " + SUPPORT + " and we'll take you off by hand.";
  return new Response(`<!doctype html><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>SkyDrift</title><body style="font:17px/1.5 -apple-system,system-ui,sans-serif;background:#0b1530;color:#fff;display:grid;place-items:center;min-height:90vh;margin:0;padding:24px"><p style="max-width:28em">${esc(msg)} <a style="color:#fff" href="${SITE}">skydriftmac.app</a></p>`,
    { status: ok ? 200 : 400, headers: { 'Content-Type': 'text/html; charset=utf-8' } });
}

async function isUnsubscribed(env, email) {
  return !!(await env.DB.prepare(`SELECT 1 FROM emails WHERE email = ? AND unsubscribed_at IS NOT NULL LIMIT 1`).bind(email).first());
}

// ---------------------------------------------------------------------------------------------
// Hourly: finish leftover orders, send-link reminders, tidy rate limits.

export async function hourly(env, now = new Date()) {
  if (missing(env, 'webhook').length === 0) {
    const since = new Date(now.getTime() - 7 * 864e5).toISOString();
    const { results } = await env.DB.prepare(`SELECT payment_id FROM orders WHERE created_at > ? AND attempts < 24
      AND ((is_gift = 1 AND gift_sent_at IS NULL) OR coupon_sent_at IS NULL) LIMIT 50`).bind(since).all();
    for (const r of results || []) await finishOrder(env, r.payment_id, now).catch((e) => console.error('cron order', e));
  }
  if (missing(env, 'sendLink').length === 0) {
    const from = new Date(now.getTime() - REMINDER_AFTER_HOURS[1] * 36e5).toISOString();
    const to = new Date(now.getTime() - REMINDER_AFTER_HOURS[0] * 36e5).toISOString();
    const { results } = await env.DB.prepare(`SELECT e.id, e.email FROM emails e WHERE e.kind = 'send-link'
      AND e.reminded_at IS NULL AND e.unsubscribed_at IS NULL AND e.created_at BETWEEN ? AND ?
      AND NOT EXISTS (SELECT 1 FROM orders o WHERE o.email = e.email)
      AND NOT EXISTS (SELECT 1 FROM emails u WHERE u.email = e.email AND u.unsubscribed_at IS NOT NULL) LIMIT 100`).bind(from, to).all();
    for (const r of results || []) {
      const c = await env.DB.prepare(`UPDATE emails SET reminded_at = ? WHERE id = ? AND reminded_at IS NULL`).bind(now.toISOString(), r.id).run();
      if ((c.meta && c.meta.changes) !== 1) continue;
      await sendEmail(env, r.email, 'SkyDrift: still want snow on your Mac?', ...sendLinkEmail(true, await unsubLink(env, r.email))).catch((e) => console.error('reminder', e));
    }
  }
  if (env.DB) {
    const hour = Math.floor(now.getTime() / 36e5);
    await env.DB.prepare(`DELETE FROM ratelimits WHERE hour < ?`).bind(hour - 1).run();
  }
}

// ---------------------------------------------------------------------------------------------
// Email (Resend). Plain and short.

export async function sendEmail(env, to, subject, html, text, unsub) {
  const headers = {};
  if (unsub) { headers['List-Unsubscribe'] = `<${unsub}>`; headers['List-Unsubscribe-Post'] = 'List-Unsubscribe=One-Click'; }
  const r = await fetch('https://api.resend.com/emails', {
    method: 'POST',
    headers: { Authorization: `Bearer ${env.EMAIL_API_KEY}`, 'Content-Type': 'application/json' },
    body: JSON.stringify({ from: FROM, to: [to], reply_to: SUPPORT, subject, html: wrap(html, unsub), text: text + (unsub ? `\n\nUnsubscribe: ${unsub}` : ''), headers }),
  });
  if (!r.ok) throw new Error(`email ${r.status} ${await r.text()}`);
}

function wrap(inner, unsub) {
  return `<div style="font:16px/1.55 -apple-system,BlinkMacSystemFont,system-ui,sans-serif;color:#0b1530;max-width:520px">${inner}` +
    `<p style="color:#667;font-size:13px;margin-top:28px">SkyDrift · made by Inertia Projects · <a href="${SITE}" style="color:#667">skydriftmac.app</a>` +
    (unsub ? ` · <a href="${unsub}" style="color:#667">Unsubscribe</a>` : '') + `</p></div>`;
}
const btn = (href, label) => `<p><a href="${href}" style="display:inline-block;background:#0b1530;color:#fff;text-decoration:none;padding:12px 20px;border-radius:999px;font-weight:600">${label}</a></p>`;
const STEPS_HTML = `<ol><li>Download SkyDrift and drag it to Applications (macOS 14 Sonoma or later).</li><li>Open it, then click the SkyDrift icon in the menu bar.</li><li>Choose Enter Licence Key and paste the key above.</li></ol>`;
const STEPS_TEXT = `1. Download SkyDrift and drag it to Applications (macOS 14 Sonoma or later).\n2. Open it, then click the SkyDrift icon in the menu bar.\n3. Choose Enter Licence Key and paste the key above.`;

export function giftEmail(o, key) {
  const from = o.gift_from || 'A friend';
  const macs = o.product === 'family' ? 'up to 6 Macs' : '2 Macs';
  const note = o.gift_note ? `<blockquote style="margin:16px 0;padding:12px 16px;background:#f1f3f8;border-radius:12px">${esc(o.gift_note)}</blockquote>` : '';
  const html = `<p><b>${esc(from)}</b> sent you SkyDrift: snow, rain and the seasons on your Mac desktop, for ${macs}.</p>${note}` +
    `<p>Your licence key:</p><p style="font:600 17px ui-monospace,Menlo,monospace;background:#f1f3f8;padding:12px 16px;border-radius:12px;word-break:break-all">${esc(key)}</p>` +
    btn(DOWNLOAD, 'Download SkyDrift') + STEPS_HTML +
    `<p>Questions? Just reply to this email.</p>`;
  const text = `${from} sent you SkyDrift: snow, rain and the seasons on your Mac desktop, for ${macs}.\n\n` +
    (o.gift_note ? `"${o.gift_note}"\n\n` : '') + `Your licence key: ${key}\n\nDownload: ${DOWNLOAD}\n\n${STEPS_TEXT}\n\nQuestions? Just reply to this email.`;
  return [html, text];
}

export function giftConfirmEmail(o) {
  const html = `<p>Your gift of SkyDrift has been sent to <b>${esc(o.gift_to)}</b>, with the download link and their licence key.</p>` +
    `<p>If it doesn't turn up (it may be in their spam folder), Dodo's receipt page also showed you the key, so you can forward it yourself, or reply here and we'll resend it.</p>`;
  const text = `Your gift of SkyDrift has been sent to ${o.gift_to}, with the download link and their licence key.\n\nIf it doesn't turn up (it may be in their spam folder), Dodo's receipt page also showed you the key, so you can forward it yourself, or reply here and we'll resend it.`;
  return [html, text];
}

export function couponEmail(c, unsub) {
  const until = new Date(c.expires_at).toLocaleDateString('en-GB', { day: 'numeric', month: 'long', year: 'numeric', timeZone: 'UTC' });
  const link = `${SITE}/gift?code=${encodeURIComponent(c.code)}`;
  const html = `<p>Thank you for buying SkyDrift.</p><p>Know someone who'd like snow on their Mac? This code takes ${COUPON_PERCENT}% off a Personal licence you give them, so it costs ${COUPON_PRICE}:</p>` +
    `<p style="font:600 20px ui-monospace,Menlo,monospace;letter-spacing:0.06em">${esc(c.code)}</p>` + btn(link, 'Send SkyDrift as a gift') +
    `<p>One use, for a gift, until ${until}.</p>`;
  const text = `Thank you for buying SkyDrift.\n\nKnow someone who'd like snow on their Mac? This code takes ${COUPON_PERCENT}% off a Personal licence you give them, so it costs ${COUPON_PRICE}:\n\n${c.code}\n\nSend it: ${link}\n\nOne use, for a gift, until ${until}.`;
  return [html, text, unsub];
}

export function sendLinkEmail(reminder, unsub) {
  const html = (reminder ? `<p>Yesterday you asked for SkyDrift's link. Here it is again, in case the moment passed.</p>`
    : `<p>Here's the link you asked for. Open it on your Mac.</p>`) +
    `<p><a href="${SITE}/?r=send-link"><img src="${SITE}/assets/media/film.jpg" alt="Snow settling on a Mac desktop" width="480" style="width:100%;max-width:480px;border-radius:12px"></a></p>` +
    btn(`${SITE}/?r=send-link`, 'Open SkyDrift on your Mac') +
    `<p>Snow that settles on your windows and Dock, rain, live weather and the seasons. For macOS 14 Sonoma or later.</p>`;
  const text = (reminder ? `Yesterday you asked for SkyDrift's link. Here it is again.\n\n` : `Here's the link you asked for. Open it on your Mac.\n\n`) +
    `${SITE}/?r=send-link\n\nSnow that settles on your windows and Dock, rain, live weather and the seasons. For macOS 14 Sonoma or later.`;
  return [html, text, unsub];
}

// ---------------------------------------------------------------------------------------------
// Helpers

async function formOf(request) {
  const type = request.headers.get('content-type') || '';
  if (type.includes('application/json')) return (await request.json()) || {};
  const fd = await request.formData();
  return Object.fromEntries(fd.entries());
}

async function allowed(env, request, name, now = Date.now()) {
  const ip = request.headers.get('cf-connecting-ip') || 'unknown';
  const hour = Math.floor(now / 36e5);
  const salt = env.DODO_WEBHOOK_SECRET || env.EMAIL_API_KEY || 'skydrift';
  const digest = new Uint8Array(await crypto.subtle.digest('SHA-256', new TextEncoder().encode(`${salt}|${ip}|${name}|${hour}`)));
  const bucket = b64encode(digest).slice(0, 24);
  await env.DB.prepare(`INSERT INTO ratelimits (bucket, hour, count) VALUES (?, ?, 1)
    ON CONFLICT(bucket) DO UPDATE SET count = count + 1`).bind(bucket, hour).run();
  const row = await env.DB.prepare(`SELECT count FROM ratelimits WHERE bucket = ?`).bind(bucket).first();
  return row.count <= RATE_LIMIT_PER_HOUR;
}

export function cleanEmail(v) {
  const s = String(v || '').trim().toLowerCase();
  return s.length <= 254 && /^[^\s@<>()",;:]+@[^\s@<>()",;:]+\.[a-z]{2,}$/.test(s) ? s : '';
}
export function cleanRef(v) {
  return String(v || '').toLowerCase().replace(/[^a-z0-9-]+/g, '-').replace(/^-+|-+$/g, '').slice(0, 40);
}
function clip(v, n) { return String(v || '').replace(/[\u0000-\u001f\u007f]/g, ' ').trim().slice(0, n); }
export function esc(s) {
  return String(s).replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
}
function json(obj, status = 200, extra = {}) {
  return new Response(JSON.stringify(obj), { status, headers: { 'Content-Type': 'application/json', 'Cache-Control': 'no-store', ...extra } });
}
function randomCode(n) {
  const abc = 'ABCDEFGHJKLMNPQRSTUVWXYZ23456789';
  const b = crypto.getRandomValues(new Uint8Array(n));
  return Array.from(b, (x) => abc[x % abc.length]).join('');
}
function timingSafeEqual(a, b) {
  if (a.length !== b.length) return false;
  let d = 0;
  for (let i = 0; i < a.length; i++) d |= a.charCodeAt(i) ^ b.charCodeAt(i);
  return d === 0;
}
function b64encode(bytes) { let s = ''; for (const x of bytes) s += String.fromCharCode(x); return btoa(s); }
function b64decode(s) { const bin = atob(s); return Uint8Array.from(bin, (c) => c.charCodeAt(0)); }
