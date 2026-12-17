-- SkyDrift backend tables (docs/CHANGE_PLAN.md 1.3).
-- Apply: npx wrangler d1 migrations apply skydrift --remote

-- One row per paid Dodo payment. Work left to do is read from the *_sent_at columns, so a repeated
-- webhook or the hourly cron can finish it without sending anything twice.
CREATE TABLE IF NOT EXISTS orders (
  payment_id      TEXT PRIMARY KEY,
  product         TEXT NOT NULL,             -- 'personal' | 'family' | 'other'
  email           TEXT NOT NULL,
  name            TEXT,
  customer_id     TEXT,
  is_gift         INTEGER NOT NULL DEFAULT 0,
  gift_to         TEXT,
  gift_from       TEXT,
  gift_note       TEXT,
  ref             TEXT,
  coupon_sent_at  TEXT,
  gift_sent_at    TEXT,
  attempts        INTEGER NOT NULL DEFAULT 0, -- failed tries at the pending work
  alerted_at      TEXT,                       -- support was told the work keeps failing
  created_at      TEXT NOT NULL
);
CREATE INDEX IF NOT EXISTS orders_email ON orders(email);
CREATE INDEX IF NOT EXISTS orders_created ON orders(created_at);

-- Gift codes emailed to buyers (1.6).
CREATE TABLE IF NOT EXISTS coupons (
  code              TEXT PRIMARY KEY,
  discount_id       TEXT,
  order_payment_id  TEXT NOT NULL UNIQUE,
  expires_at        TEXT NOT NULL,
  used_at           TEXT
);

-- Addresses left on the site: 'send-link' (1.7), 'waitlist' (1.12), 'unsubscribed'.
CREATE TABLE IF NOT EXISTS emails (
  id               INTEGER PRIMARY KEY AUTOINCREMENT,
  email            TEXT NOT NULL,
  kind             TEXT NOT NULL,
  ref              TEXT,
  created_at       TEXT NOT NULL,
  reminded_at      TEXT,
  unsubscribed_at  TEXT
);
CREATE INDEX IF NOT EXISTS emails_email ON emails(email);
CREATE UNIQUE INDEX IF NOT EXISTS emails_once ON emails(email, kind);

-- Anonymous daily counts (1.8). No cookie, no identifier, no IP.
CREATE TABLE IF NOT EXISTS events (
  day    TEXT NOT NULL,
  name   TEXT NOT NULL,
  ref    TEXT NOT NULL DEFAULT '',
  path   TEXT NOT NULL DEFAULT '',
  count  INTEGER NOT NULL DEFAULT 0,
  PRIMARY KEY (day, name, ref, path)
);

-- Form rate limits: a salted hash of IP, route and hour, deleted by the cron after two hours.
CREATE TABLE IF NOT EXISTS ratelimits (
  bucket  TEXT PRIMARY KEY,
  hour    INTEGER NOT NULL,
  count   INTEGER NOT NULL DEFAULT 0
);
