// 정원지기 (관리자 페이지): 소식 쓰기. 선물 보내기는 gifts.js에 있어요
//  - [새 버전 알리기]도 버전 번호가 붙은 [업데이트] 소식 하나로 올라가요. 게임은 그 번호를 보고 업데이트 안내 창을 띄워요.
//  - 글은 newsPosts에 하나씩 두고(관리자만 읽어요), 올릴 때마다 지금 보일 것만 모아 news/board 한 장으로 만들어요. 게임은 이 한 장만 읽어요.
//  - 누가 쓸 수 있는지는 이 페이지가 아니라 server/firestore.rules가 정해요 (admins에 등록된 구글 계정).
import { initializeApp } from 'https://www.gstatic.com/firebasejs/13.5.1/firebase-app.js';
import { getAuth, GoogleAuthProvider, onAuthStateChanged, signInWithPopup, signOut } from 'https://www.gstatic.com/firebasejs/13.5.1/firebase-auth.js';
import { getFirestore, collection, doc, getDoc, getDocs, serverTimestamp, writeBatch } from 'https://www.gstatic.com/firebasejs/13.5.1/firebase-firestore.js';
import { nameOf, openCare, picker, picture, unsent } from './gifts.js';

const $ = id => document.getElementById(id);
const KINDS = { update: '업데이트', rest: '점검', info: '안내' };
const MOST = 30;                    // 게임에 보내는 가장 많은 소식 수
let auth, db, posts = [], now = null, dirty = false, busy = false, was = '';
const gifts = picker($('newsGifts'), () => { dirty = true; say(''); show(); });

// ---------- 들어오기 ----------

function gate(name, message = '') {
  $('app').hidden = name !== 'app';
  $('gate').hidden = name === 'app';
  for (const id of ['wait', 'signin', 'stranger']) $(id).hidden = id !== name;
  $('gateSay').textContent = message;
}

async function start() {
  try {
    const answer = await fetch('/__/firebase/init.json');
    if (!answer.ok) throw new Error('init ' + answer.status);
    const app = initializeApp(await answer.json());
    auth = getAuth(app);
    auth.languageCode = 'ko';
    db = getFirestore(app);
  } catch (e) {
    console.error(e);
    gate('wait', 'Firebase 설정을 읽지 못했어요. 웹 앱을 등록했는지 확인해 주세요. (server/README.md)');
    return;
  }
  onAuthStateChanged(auth, async user => {
    if (!user) return gate('signin');
    gate('wait');
    try {
      const me = await getDoc(doc(db, 'admins', user.uid));
      if (!me.exists()) {
        $('uid').textContent = user.uid;
        return gate('stranger');
      }
      $('who').textContent = user.email || '';
      await load();
      gate('app');
      open(posts[0] || null);
      openCare(db);
    } catch (e) {
      console.error(e);
      gate('signin', e.code === 'permission-denied' ? '서버 규칙이 아직 바뀌지 않았어요. 규칙을 먼저 올려 주세요.' : '불러오지 못했어요. 인터넷을 확인하고 다시 해 주세요.');
    }
  });
}

$('google').onclick = async () => {
  $('gateSay').textContent = '';
  try { await signInWithPopup(auth, new GoogleAuthProvider()); }
  catch (e) {
    console.error(e);
    if (e.code === 'auth/popup-closed-by-user' || e.code === 'auth/cancelled-popup-request') return;
    $('gateSay').textContent = e.code === 'auth/popup-blocked' ? '브라우저가 로그인 창을 막았어요. 팝업을 허용해 주세요.' : '로그인하지 못했어요. (' + (e.code || '알 수 없음') + ')';
  }
};
$('copy').onclick = async () => { await navigator.clipboard.writeText($('uid').textContent); $('copy').textContent = '복사했어요'; };
document.querySelectorAll('[data-out]').forEach(b => b.onclick = () => { if (leave()) { dirty = false; signOut(auth); } });

// ---------- 읽기와 쓰기 ----------

async function load() {
  const found = await getDocs(collection(db, 'newsPosts'));
  posts = found.docs.map(d => ({ ...blank(), ...d.data(), id: d.id }));
  posts.sort((a, b) => (b.updatedAt?.seconds || 0) - (a.updatedAt?.seconds || 0));
}

const blank = () => ({ id: null, kind: 'update', title: '', body: '', from: 0, until: 0, popup: false, version: '', must: false, gifts: [], rev: 1, state: 'draft' });
const seconds = () => Math.floor(Date.now() / 1000);

// 게임이 읽는 한 장. 기간이 끝난 것은 빼고, 예약한 것은 시각과 함께 보내서 게임이 때맞춰 보여 줘요
export function board(list, at) {
  const items = list.filter(p => p.state === 'live' && (!p.until || p.until > at)).sort((a, b) => b.from - a.from).slice(0, MOST)
    .map(({ id, kind, title, body, from, until, popup, version, must, gifts, rev }) => ({ id, kind, title, body, from, until, popup, version, must: !!must, gifts, rev }));
  return JSON.stringify({ items });
}

// change: 바꿀 글 (null이면 removeId를 지워요). 글과 게시판이 함께 바뀌거나, 함께 안 바뀌어요
async function commit(change, removeId = null) {
  await load();
  const batch = writeBatch(db);
  let list = posts.filter(p => p.id !== (change ? change.id : removeId));
  if (change) {
    const { id, updatedAt, ...rest } = change;
    batch.set(doc(db, 'newsPosts', id), { ...rest, updatedAt: serverTimestamp() });
    list.push(change);
  } else batch.delete(doc(db, 'newsPosts', removeId));
  batch.set(doc(db, 'news', 'board'), { json: board(list, seconds()), updatedAt: serverTimestamp() });
  await batch.commit();
  await load();
}

async function act(work, done, nextId) {
  if (busy) return;
  busy = true;
  buttons();
  say('저장하고 있어요.');
  try {
    await work();
    dirty = false;
    open(posts.find(p => p.id === nextId) || posts[0] || null);
    say(done);
  } catch (e) {
    console.error(e);
    say(e.code === 'permission-denied' ? '서버가 막았어요. 관리자 등록과 규칙을 확인해 주세요.' : '저장하지 못했어요. 적은 글은 그대로 있어요. 다시 눌러 주세요.', true);
  }
  busy = false;
  buttons();
}

// ---------- 적는 칸 ----------

const stamp = v => v ? Math.floor(new Date(v).getTime() / 1000) : 0;
function field(sec) {
  if (!sec) return '';
  const d = new Date(sec * 1000), p = n => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}T${p(d.getHours())}:${p(d.getMinutes())}`;
}
const when = sec => new Date(sec * 1000).toLocaleString('ko-KR', { month: 'long', day: 'numeric', hour: 'numeric', minute: '2-digit' });

function status(p) {
  if (p.state === 'draft') return '임시 저장';
  if (p.state === 'down') return '내림';
  if (p.until && p.until <= seconds()) return '기간이 끝남';
  return p.from > seconds() ? when(p.from) + ' 예약' : '보이는 중';
}

function read() {
  return {
    ...now,
    kind: document.querySelector('[name=kind]:checked').value,
    title: $('title').value.trim(), body: $('body').value.replace(/\r/g, '').trim(),
    from: stamp($('from').value), until: stamp($('until').value),
    popup: $('popup').checked, gifts: gifts.get(),
    version: document.querySelector('[name=kind]:checked').value === 'update' ? $('version').value.trim() : '',
    must: document.querySelector('[name=kind]:checked').value === 'update' && $('must').checked,
  };
}

function wrong(p) {
  if (!p.title) return '제목을 적어 주세요.';
  if (!p.body) return '내용을 적어 주세요.';
  if (p.version && !/^\d+(\.\d+){0,3}$/.test(p.version)) return '버전은 1.1.0처럼 숫자와 점으로 적어 주세요.';
  if (p.must && !p.version) return '꼭 필요한 업데이트면 새 버전 번호를 적어 주세요.';
  if (gifts.wrong()) return gifts.wrong();
  if (p.gifts.length && !p.until) return '선물을 붙이면 끝나는 때를 꼭 적어 주세요.';
  if (p.until && p.until <= Math.max(p.from, seconds())) return '끝나는 때를 시작과 지금보다 뒤로 정해 주세요.';
  return '';
}

function open(p) {
  now = p ? { ...p } : { ...blank(), id: doc(collection(db, 'newsPosts')).id, fresh: true };
  document.querySelector(`[name=kind][value=${now.kind}]`).checked = true;
  $('title').value = now.title;
  $('body').value = now.body;
  $('from').value = field(now.from);
  $('until').value = field(now.until);
  $('popup').checked = now.popup;
  $('version').value = now.version;
  $('must').checked = now.must;
  gifts.set(now.gifts);
  was = JSON.stringify(gifts.get());
  $('again').checked = false;
  dirty = false;
  say('');
  buttons();
  list();
  told();
  show();
}

function list() {
  $('list').replaceChildren(...posts.map(p => {
    const li = document.createElement('li'), b = document.createElement('button'), t = document.createElement('b'), s = document.createElement('small'), st = document.createElement('span');
    if (p.id === now.id) li.setAttribute('aria-current', 'true');
    t.textContent = p.title || '(제목 없음)';
    st.textContent = status(p);
    if (st.textContent === '보이는 중') st.className = 'live';
    s.append(KINDS[p.kind] + (p.gifts.length ? ' · 선물 ' + p.gifts.length : '') + ' · ', st);
    b.append(t, s);
    b.onclick = () => { if (leave()) open(p); };
    li.append(b);
    return li;
  }));
  if (!posts.length) {
    const li = document.createElement('li');
    li.className = 'empty';
    li.textContent = '아직 쓴 소식이 없어요.';
    $('list').append(li);
  }
}

function buttons() {
  const live = now?.state === 'live';
  $('post').textContent = live ? '고쳐서 올리기' : '올리기';
  $('save').textContent = now?.state === 'down' ? '저장' : '임시 저장';
  $('save').hidden = live;
  $('down').hidden = !live;
  $('remove').hidden = !!now?.fresh;
  $('againBox').hidden = !live;
  for (const id of ['post', 'save', 'down', 'remove', 'new']) $(id).disabled = busy;
}

function show() {
  const p = read();
  $('versionBox').hidden = p.kind !== 'update';
  $('titleCount').textContent = $('title').value.length + ' / 24자';
  $('bodyCount').textContent = $('body').value.length + ' / 500자. 첫 줄은 목록에도 작게 보여요.';
  $('pic').src = p.kind + '.png';
  $('pKind').textContent = KINDS[p.kind];
  $('pKind').className = 'k ' + p.kind;
  $('pTitle').textContent = p.title || '제목';
  $('pBody').textContent = p.body || '내용';
  $('pGifts').hidden = !p.gifts.length;
  $('pGifts').replaceChildren(...p.gifts.map(g => { const d = document.createElement('div'); d.append(picture(g), nameOf(g)); return d; }));
  $('pOk').textContent = p.gifts.length ? '선물 받기' : '알겠어요';
  $('where').textContent = (p.popup ? '게임을 켜면 이 창이 한 번 떠요. ' : '창은 뜨지 않고, 우편함과 [소식]에서 읽을 수 있어요. ')
    + (p.from > seconds() ? when(p.from) + '부터 보여요.' : '올리면 게임을 새로 켠 사람부터 보여요.');
}

function say(text, bad = false) { $('say').textContent = text; $('say').className = bad ? 'say bad' : 'say'; }
function leave() { return !dirty || confirm('저장하지 않은 글이 있어요. 그대로 나갈까요?'); }

$('form').addEventListener('input', () => { dirty = true; say(''); show(); });
$('form').onsubmit = e => {
  e.preventDefault();
  const p = read(), why = wrong(p);
  if (why) return say(why, true);
  if (p.gifts.length && JSON.stringify(p.gifts) !== (now.state === 'live' ? was : '')
    && !confirm('모든 사람이 한 번씩 받을 수 있어요.\n' + p.gifts.map(nameOf).join(', ') + '\n\n이대로 올릴까요? 이미 받은 사람은 다시 받지 않아요.')) return;
  if (!p.from) p.from = seconds();
  if (now.state === 'live' && $('again').checked) p.rev = (now.rev || 1) + 1;
  p.state = 'live';
  if (p.must && !(now.state === 'live' && now.must && now.version === p.version) && !confirm(MUST(p.version))) return;
  delete p.fresh;
  act(() => commit(p), p.from > seconds() ? '예약했어요. ' + when(p.from) + '부터 보여요.' : '올렸어요. 게임을 새로 켜면 보여요.', p.id);
};
$('save').onclick = () => {
  const p = read();
  if (!p.title) return say('제목을 적어 주세요.', true);
  if (gifts.wrong()) return say(gifts.wrong(), true);
  delete p.fresh;
  act(() => commit(p), '저장했어요. 아직 아무에게도 보이지 않아요.', p.id);
};
$('down').onclick = () => {
  if (!confirm('이 소식을 내릴까요? 게임을 새로 켠 사람부터 보이지 않아요.')) return;
  act(() => commit({ ...posts.find(p => p.id === now.id), state: 'down' }), '내렸어요.', now.id);
};
$('remove').onclick = () => {
  if (!confirm('이 소식을 완전히 지울까요? 되돌릴 수 없어요.')) return;
  act(() => commit(null, now.id), '지웠어요.', null);
};
$('new').onclick = () => { if (leave()) { open(null); $('title').focus(); } };

// ---------- 새 버전 알리기 ----------

const MUST = v => v + '보다 낮은 버전으로는 게임을 할 수 없게 돼요.\n스토어에 ' + v + '이 정말 보이나요?';
const higher = (a, b) => {
  const x = a.split('.').map(Number), y = b.split('.').map(Number);
  for (let i = 0; i < 4; i++) if ((x[i] || 0) !== (y[i] || 0)) return (x[i] || 0) > (y[i] || 0);
  return false;
};
const upSay = (text, bad = false) => { $('upSay').textContent = text; $('upSay').className = bad ? 'say bad' : 'say'; };

function told() {
  const found = posts.filter(p => p.version && p.state !== 'draft').sort((a, b) => higher(a.version, b.version) ? -1 : 1);
  $('upLog').replaceChildren(...found.map(p => {
    const li = document.createElement('li'), v = document.createElement('div'), t = document.createElement('div'), s = document.createElement('div'), st = document.createElement('span');
    v.textContent = p.version;
    t.textContent = p.must ? '꼭 필요한 업데이트' : p.title;
    s.className = 's';
    st.textContent = status(p);
    if (st.textContent === '보이는 중') st.className = 'taken';
    s.append(st);
    li.append(v, t, s);
    return li;
  }));
  if (!found.length) $('upLog').innerHTML = '<li>아직 알린 버전이 없어요.</li>';
}

$('upForm').addEventListener('input', () => upSay(''));
$('upForm').onsubmit = async e => {
  e.preventDefault();
  if (busy) return;
  const version = $('upVersion').value.trim(), must = $('upMust').checked;
  const lines = $('upLines').value.split('\n').map(l => l.trim()).filter(Boolean);
  if (!/^\d+(\.\d+){1,3}$/.test(version)) return upSay('버전은 0.2.0처럼 숫자와 점으로 적어 주세요.', true);
  if (!lines.length) return upSay('바뀐 점을 한 줄 넘게 적어 주세요.', true);
  if (lines.length > 3) return upSay('바뀐 점은 세 줄까지예요. 더 적고 싶으면 [소식 쓰기]를 써 주세요.', true);
  if (posts.some(p => p.state === 'live' && p.version && !higher(version, p.version))) return upSay('이미 알린 버전보다 높은 번호를 적어 주세요. 고치려면 [소식 쓰기]에서 그 글을 골라요.', true);
  if (!$('upSeen').checked) return upSay('스토어에 새 버전이 보이는지 먼저 확인해 주세요.', true);
  if (!leave()) return;
  if (must && !confirm(MUST(version))) return;
  const p = { ...blank(), id: doc(collection(db, 'newsPosts')).id, title: '새 버전 ' + version, body: lines.join('\n'), from: seconds(), version, must, state: 'live' };
  busy = true;
  $('tell').disabled = true;
  buttons();
  upSay('알리고 있어요.');
  try {
    await commit(p);
    $('upForm').reset();
    open(posts.find(q => q.id === p.id) || posts[0] || null);
    upSay('알렸어요. 게임을 새로 켜면 안내 창이 떠요.');
  } catch (error) {
    console.error(error);
    upSay(error.code === 'permission-denied' ? '서버가 막았어요. 규칙을 먼저 올려 주세요. (npx firebase-tools deploy)' : '알리지 못했어요. 적은 글은 그대로 있어요. 다시 눌러 주세요.', true);
  }
  busy = false;
  $('tell').disabled = false;
  buttons();
};

const TABS = { tabNews: 'news', tabGift: 'care', tabUp: 'up' };
for (const id in TABS) $(id).onclick = () => {
  for (const other in TABS) {
    $(TABS[other]).hidden = other !== id;
    $(other).setAttribute('aria-selected', other === id);
  }
};
addEventListener('beforeunload', e => { if (dirty || unsent() || $('upLines').value.trim()) e.preventDefault(); });

start();
