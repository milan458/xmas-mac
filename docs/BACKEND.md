# Backend: setup for the owner

The site's Worker (`wrangler.jsonc`, code in `worker/`) serves `site/` and answers `/api/*`: the gift
checkout, Dodo's webhook, the buyer's gift code, "send the link to my Mac", the Windows waitlist and
anonymous counts (`docs/CHANGE_PLAN.md` 1.3 to 1.8). Until the steps below are done, every `/api/*`
route answers 503 and the pages hide the forms that need it. Nothing else on the site changes.

Do the steps in order. Each says what to send back to the website session (never a secret: those go
only into `wrangler secret put`).

## 1. Email (Resend)

1. Create an account at resend.com (free tier: about 3,000 emails a month, 100 a day; check their
   pricing page, it changes).
2. Domains › Add domain › `skydriftmac.app`. Resend shows three or four DNS records (a DKIM TXT
   record at `resend._domainkey`, and an MX and an SPF TXT record on a `send` subdomain). Add each in
   Cloudflare › skydriftmac.app › DNS › Records, exactly as shown, **DNS only** (grey cloud). Click
   Verify in Resend; it can take a few minutes.
3. Optional but good: a DMARC record, TXT at `_dmarc` with `v=DMARC1; p=none;`.
4. API Keys › Create API key, permission **Sending access**, domain `skydriftmac.app`. Keep it for step 4.

Mail goes out from `hello@skydriftmac.app` with replies to business@inertiaprojects.info. Nobody needs
to read `hello@`.

## 2. Database (Cloudflare D1)

On a Mac with Node installed, in the repository folder:

```
npx wrangler login
npx wrangler d1 create skydrift
```

It prints a `database_id`. **Send that id to the website session** (it is not a secret). The session
adds the `DB` binding to `wrangler.jsonc`, and then you run once:

```
npx wrangler d1 migrations apply skydrift --remote
```

(Or in the dashboard: Storage & Databases › D1 › Create, name `skydrift`, and send the id.)

## 3. Dodo: API key and webhook, test mode first

In the Dodo dashboard, switched to **Test mode**:

1. Developer › API Keys › create a key. Keep it for step 4.
2. Developer › Webhooks › Add endpoint: `https://skydriftmac.app/api/dodo/webhook`, events
   `payment.succeeded` and `license_key.created`. Copy its **signing secret** (starts `whsec_`).

## 4. Put the secrets on the Worker

```
npx wrangler secret put DODO_API_KEY          # the Dodo test key from step 3
npx wrangler secret put DODO_WEBHOOK_SECRET   # the whsec_ secret from step 3
npx wrangler secret put EMAIL_API_KEY         # the Resend key from step 1
```

(Or Cloudflare › Workers & Pages › skydrift › Settings › Variables and Secrets › Add, type Secret.)

Check: `https://skydriftmac.app/api/status` should then show `"gift": true` and `"mode": "test"`.
While the mode is test, the gift form shows only at `https://skydriftmac.app/gift?test=1`, so
visitors never meet a test checkout.

## 5. Test it

1. Open `/gift?test=1`, send a gift to a second address of yours, pay with card
   4242 4242 4242 4242 (any future date, any CVC).
2. The second address gets "<your name> sent you SkyDrift" with a test key; you get a confirmation and
   a gift code for $6.99. Within an hour, nothing is sent twice.
3. Tell the website session it worked (or what arrived).

## 6. Go live

1. In Dodo, switch to **Live mode** and repeat step 3 (live API key; a live webhook endpoint with the
   same URL; its own signing secret).
2. Replace two secrets with the live values:
   `npx wrangler secret put DODO_API_KEY` and `npx wrangler secret put DODO_WEBHOOK_SECRET`.
3. Tell the website session; it sets `DODO_MODE` to `"live"` in `wrangler.jsonc`, and the gift form
   and the gift pop-up appear for everyone.
4. Delete the test-mode webhook endpoint in Dodo, or it keeps posting test events to the live site
   (they would fail the signature check, harmlessly).

## What the Worker stores

- `orders`: payment id, product, buyer email and name, the gift recipient and note, the `?r=` the
  buyer came from, when the gift and the gift code were sent.
- `coupons`: the buyer's gift code and its expiry.
- `emails`: addresses left for "send the link to my Mac" and the Windows waitlist, and unsubscribes.
- `events`: anonymous counts per day, page and `?r=`. No cookie, no identifier, no IP.
- `ratelimits`: a salted hash of the visitor's IP per form per hour, deleted after two hours.

`privacy.html` is updated to say this before each part is switched on.

## Settings in code

At the top of `worker/lib.js`: `COUPON_PERCENT` (30), `COUPON_DAYS` (14), `RATE_LIMIT_PER_HOUR` (5),
the product ids for test and live, and the prices used in emails.

Tests: `node --test worker/test/*.test.mjs` (Node 22+, no packages).
