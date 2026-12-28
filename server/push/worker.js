// 몽이네 정원 친구 소식 중계 (Cloudflare Workers)
//  앱 → (로그인 확인표 + 받는 친구의 번호) → 이 Worker → Firebase → 친구의 휴대폰
//  - 정말 인사나 선물을 방금 남겼는지 Firestore에서 확인한 다음에만 보내요. 규칙(firestore.rules)이 친구인지, 차단했는지를 이미 살펴봤어요.
//  - 알림에는 누가, 무엇을 남겼는지 넣지 않아요. 받는 친구가 알림을 켰는지도 보낸 사람에게 알려 주지 않아요.
//  - 저장하는 것은 없어요. 같은 두 사람 사이에서는 한 시간에 한 번만 보내려고 잠깐 기억할 뿐이에요.
//  - 비밀 열쇠는 Cloudflare의 비밀값 SERVICE_ACCOUNT에만 있어요 (README.md).
const JWK_URL = 'https://www.googleapis.com/service_accounts/v1/jwk/securetoken@system.gserviceaccount.com';
const TOKEN_URL = 'https://oauth2.googleapis.com/token';
const SCOPES = 'https://www.googleapis.com/auth/datastore https://www.googleapis.com/auth/firebase.messaging';
const FRESH_MS = 10 * 60 * 1000, QUIET_SECONDS = 3600;

const json = (o, s = 200) => new Response(JSON.stringify(o), { status: s, headers: { 'content-type': 'application/json' } });
const enc = new TextEncoder();
const b64 = s => Uint8Array.from(atob(s.replace(/-/g, '+').replace(/_/g, '/')), c => c.charCodeAt(0));
const part = s => JSON.parse(new TextDecoder().decode(b64(s)));
const url64 = bytes => btoa(String.fromCharCode(...bytes)).replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');
const goodUid = s => typeof s === 'string' && /^[A-Za-z0-9]{10,128}$/.test(s);
const RSA = { name: 'RSASSA-PKCS1-v1_5', hash: 'SHA-256' };

// 앱이 보낸 로그인 확인표가 진짜인지 보고, 누구인지 돌려줘요
async function whoIs(token, projectId, ctx) {
  const [h, p, sig] = token.split('.');
  if (!sig) throw new Error('bad token');
  const head = part(h), pay = part(p), now = Date.now() / 1000;
  if (head.alg !== 'RS256') throw new Error('alg');
  if (pay.aud !== projectId || pay.iss !== `https://securetoken.google.com/${projectId}`) throw new Error('aud/iss');
  if (!(pay.exp > now) || !(pay.iat <= now + 60) || !goodUid(pay.sub)) throw new Error('time');

  const cache = caches.default, ck = new Request(JWK_URL);
  let res = await cache.match(ck);
  if (!res) {
    res = await fetch(JWK_URL);
    if (!res.ok) throw new Error('jwk');
    const copy = new Response(res.clone().body, res);
    copy.headers.set('Cache-Control', 'public, max-age=3600');
    ctx.waitUntil(cache.put(ck, copy));
  }
  const jwk = (await res.json()).keys.find(k => k.kid === head.kid);
  if (!jwk) throw new Error('kid');
  const key = await crypto.subtle.importKey('jwk', jwk, RSA, false, ['verify']);
  if (!await crypto.subtle.verify(RSA.name, key, b64(sig), enc.encode(`${h}.${p}`))) throw new Error('sig');
  return pay.sub;
}

// 이 Worker가 Firebase에 들어갈 때 쓰는 출입증 (한 시간짜리라서 잠깐 다시 써요)
let pass = null;
async function accessToken(env) {
  const now = Math.floor(Date.now() / 1000);
  if (pass && pass.until > now + 300) return pass.token;
  if (!env.SERVICE_ACCOUNT) throw new Error('SERVICE_ACCOUNT is missing');
  const sa = JSON.parse(env.SERVICE_ACCOUNT.replace(/^\uFEFF/, ''));
  const der = b64(sa.private_key.replace(/-----[^-]+-----/g, '').replace(/\s/g, ''));
  const key = await crypto.subtle.importKey('pkcs8', der, RSA, false, ['sign']);
  const body = url64(enc.encode(JSON.stringify({ alg: 'RS256', typ: 'JWT' }))) + '.' +
    url64(enc.encode(JSON.stringify({ iss: sa.client_email, scope: SCOPES, aud: TOKEN_URL, iat: now, exp: now + 3600 })));
  const sig = url64(new Uint8Array(await crypto.subtle.sign(RSA.name, key, enc.encode(body))));
  const res = await fetch(TOKEN_URL, {
    method: 'POST',
    headers: { 'content-type': 'application/x-www-form-urlencoded' },
    body: `grant_type=${encodeURIComponent('urn:ietf:params:oauth:grant-type:jwt-bearer')}&assertion=${body}.${sig}`,
  });
  if (!res.ok) throw new Error('oauth ' + res.status);
  const got = await res.json();
  pass = { token: got.access_token, until: now + (got.expires_in || 3600) };
  return pass.token;
}

async function read(env, token, path) {
  const res = await fetch(`https://firestore.googleapis.com/v1/projects/${env.FIREBASE_PROJECT_ID}/databases/(default)/documents/${path}`, { headers: { Authorization: 'Bearer ' + token } });
  if (res.status === 404) return null;
  if (!res.ok) throw new Error('firestore ' + res.status);
  return (await res.json()).fields || {};
}

async function deliver(env, from, to, kind) {
  const once = new Request(`https://cache.local/push/${to}/${from}`);
  if (await caches.default.match(once)) return 'already';
  const token = await accessToken(env);
  const left = await read(env, token, `${kind === 'gift' ? 'gifts' : 'guestbooks'}/${to}/entries/${from}`);
  const at = left && left.createdAt ? Date.parse(left.createdAt.timestampValue) : 0;
  if (!(Math.abs(Date.now() - at) < FRESH_MS)) return 'nothing new';
  const place = await read(env, token, `pushTokens/${to}`);
  const phone = place && place.token && place.token.stringValue;
  if (!phone) return 'not listening';

  const res = await fetch(`https://fcm.googleapis.com/v1/projects/${env.FIREBASE_PROJECT_ID}/messages:send`, {
    method: 'POST',
    headers: { Authorization: 'Bearer ' + token, 'content-type': 'application/json' },
    body: JSON.stringify({ message: { token: phone, data: { kind: 'mail' }, android: { priority: 'NORMAL', ttl: '86400s', collapse_key: 'mail' } } }),
  });
  if (res.status === 404) return 'phone is gone';       // 앱을 지웠거나 알림 주소가 바뀌었어요
  if (!res.ok) throw new Error('fcm ' + res.status);
  await caches.default.put(once, new Response('1', { headers: { 'Cache-Control': `public, max-age=${QUIET_SECONDS}` } }));
  return 'sent';
}

export default {
  async fetch(req, env, ctx) {
    if (req.method !== 'POST') return json({ ok: false }, 405);
    let from, body;
    try {
      const m = /^Bearer (.+)$/.exec(req.headers.get('Authorization') || '');
      if (!m) return json({ ok: false }, 401);
      from = await whoIs(m[1], env.FIREBASE_PROJECT_ID, ctx);
    } catch (e) {
      return json({ ok: false }, 401);
    }
    try { body = JSON.parse((await req.text()).slice(0, 500)); } catch (e) { return json({ ok: false }, 400); }
    if (!body || !goodUid(body.to) || body.to === from || (body.kind !== 'gift' && body.kind !== 'greeting')) return json({ ok: false }, 400);
    try {
      console.log('push: ' + await deliver(env, from, body.to, body.kind));      // 누구인지는 남기지 않아요 (wrangler tail로 볼 수 있어요)
      return json({ ok: true });
    } catch (e) {
      console.log('push failed: ' + (e && e.message));
      return json({ ok: false }, 502);
    }
  },
};
