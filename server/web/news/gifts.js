// 선물 고르기와 [선물 보내기] 탭
//  - 한 사람에게 보내는 선물은 careGifts/{id}에 두고, 받는 사람이 꺼내면 state가 taken으로 바뀌어요.
//  - 보내는 까닭은 받는 사람이 볼 수 없게 careNotes/{id}에 따로 둬요 (관리자만 읽어요).
import { collection, doc, getDoc, getDocs, limit, orderBy, query, serverTimestamp, Timestamp, updateDoc, where, writeBatch } from 'https://www.gstatic.com/firebasejs/13.5.1/firebase-firestore.js';
import { ITEMS } from './items.js';

const $ = id => document.getElementById(id);
const GROUPS = [
  ['햇살', 500, i => i[0] === 'sun'], ['씨앗', 20, i => i[0] === 'seed'], ['수확물', 20, i => i[0] === 'item'],
  ['꾸미기', 1, i => i[3] === 0], ['정원 가구', 5, i => i[3] === 1], ['방 가구', 5, i => i[3] === 2], ['벽지와 바닥', 1, i => i[3] >= 3],
];
const MOST = 3, DAYS = 30, KEEP_DAYS = 365;
const ROWS = Math.ceil(ITEMS.length / 12);

const itemOf = g => ITEMS.find(i => i[0] === g.type && i[1] === g.id);
const groupOf = g => GROUPS.findIndex(x => x[2](itemOf(g) || ITEMS[0]));

export function picture(g) {
  const p = document.createElement('span'), n = Math.max(0, ITEMS.indexOf(itemOf(g)));
  p.className = 'p';
  p.style.backgroundPosition = `${(n % 12) / 11 * 100}% ${Math.floor(n / 12) / Math.max(1, ROWS - 1) * 100}%`;
  return p;
}

export function nameOf(g) {
  const i = itemOf(g);
  if (!i) return '알 수 없는 물건';
  if (g.type === 'seed') return i[2] + ' 씨앗 ' + g.count;
  return g.type === 'shop' && g.count < 2 ? i[2] : i[2] + ' ' + g.count;
}

// 선물 고르는 칸. changed는 무엇이든 바뀌었을 때 불러요
export function picker(root, changed) {
  let parts = [];
  const list = root.querySelector('.g'), add = root.querySelector('.add');
  const make = (tag, more = {}) => Object.assign(document.createElement(tag), more);

  function draw() {
    list.replaceChildren(...parts.map((g, at) => {
      const li = make('li'), kind = make('select'), item = make('select'), n = make('div', { className: 'n' }), off = make('button', { type: 'button', textContent: '빼기' });
      const now = groupOf(g), most = GROUPS[now][1];
      kind.setAttribute('aria-label', '선물 종류');
      item.setAttribute('aria-label', '선물');
      kind.append(...GROUPS.map((x, i) => make('option', { value: i, textContent: x[0], selected: i === now })));
      item.append(...ITEMS.filter(GROUPS[now][2]).map(i => make('option', { value: i[1], textContent: i[2], selected: i[1] === g.id })));
      kind.onchange = () => {
        const first = ITEMS.find(GROUPS[kind.value][2]);
        parts[at] = { type: first[0], id: first[1], count: 1 };
        draw();
        changed();
      };
      item.onchange = () => { g.id = item.value; draw(); changed(); };
      if (most > 1) {
        const count = make('input', { type: 'number', min: 1, max: most, value: g.count, inputMode: 'numeric' });
        count.setAttribute('aria-label', '개수');
        count.oninput = () => { g.count = Number(count.value); changed(); };
        n.append(count, now === 0 ? '' : '개');
      } else n.textContent = '1개';
      off.onclick = () => { parts.splice(at, 1); draw(); changed(); };
      li.append(picture(g), kind, item, n, off);
      return li;
    }));
    add.hidden = parts.length >= MOST;
    add.textContent = parts.length ? '한 가지 더 넣기' : '선물 넣기';
  }
  add.onclick = () => { parts.push({ type: 'sun', id: '', count: 50 }); draw(); changed(); };
  draw();

  return {
    get: () => parts.map(g => ({ ...g })),
    set: next => { parts = (next || []).map(g => ({ type: g.type, id: g.id, count: g.count })); draw(); },
    wrong() {
      for (const g of parts) {
        if (!itemOf(g)) return '알 수 없는 선물이 있어요. 빼고 다시 골라 주세요.';
        const most = GROUPS[groupOf(g)][1];
        if (!Number.isInteger(g.count) || g.count < 1 || g.count > most) return itemOf(g)[2] + '의 개수는 1부터 ' + most + '까지 적어 주세요.';
      }
      const keys = parts.map(g => g.type + g.id);
      return new Set(keys).size < keys.length ? '같은 선물이 두 번 있어요. 하나로 모아 주세요.' : '';
    },
  };
}

// ---------- 한 사람에게 보내기 ----------

// 게임의 PlayerProfile.cs, GuestbookCare.cs와 같아야 해요
const ADJ = ['졸린', '포근한', '느긋한', '수줍은', '반짝이는', '말랑한', '차분한', '든든한', '엉뚱한', '다정한', '조용한', '햇살 가득한'];
const ANIMAL = ['두더지', '다람쥐', '토끼', '고양이', '강아지', '여우', '곰', '오리', '고슴도치', '거북이', '수달', '참새'];
const WORDS = { sorry: '불편을 드려 미안해요.', report: '알려 줘서 고마워요.', event: '함께해 줘서 고마워요.', thanks: '늘 들러 줘서 고마워요.', gift: '작은 마음을 담아 보내요.' };
const nick = p => ADJ[p.adj] && ANIMAL[p.animal] ? ADJ[p.adj] + ' ' + ANIMAL[p.animal] : '작은 방문자';
const pretty = code => code.slice(0, 4) + '-' + code.slice(4);
const clean = v => v.toUpperCase().replace(/[^A-Z0-9]/g, '');
const day = t => t ? new Date(t.seconds * 1000).toLocaleDateString('ko-KR', { month: 'long', day: 'numeric' }) : '';

let db, person = null, sent = [], busy = false;
const parts = picker($('careGifts'), () => say(''));
$('words').append(...Object.entries(WORDS).map(([k, v]) => Object.assign(document.createElement('option'), { value: k, textContent: v })));

function say(text, bad = false) { $('careSay').textContent = text; $('careSay').className = bad ? 'say bad' : 'say'; }
function found(text, bad = false) { $('found').textContent = text; $('found').hidden = !text; $('found').className = bad ? 'found bad' : 'found'; }
function lock(on) { busy = on; for (const id of ['give', 'find']) $(id).disabled = on; }

export const unsent = () => !!(person || parts.get().length || $('reason').value.trim());

export async function openCare(store) {
  db = store;
  try { await dropOld(); } catch (e) { console.error(e); }       // 못 지웠으면 다음에 열 때 다시 해요
  try { await load(); } catch (e) { console.error(e); say('기록을 불러오지 못했어요. 인터넷을 확인하고 새로 고쳐 주세요.', true); }
}

// 개인정보 처리방침에 적은 보관 기간(1년)이 지난 선물 기록과 신고 기록을 지워요. 관리자 페이지를 열 때마다 해요
async function dropOld() {
  const old = Timestamp.fromMillis(Date.now() - KEEP_DAYS * 86400000);
  for (const c of ['careGifts', 'careNotes', 'reports']) {
    const found = await getDocs(query(collection(db, c), where('createdAt', '<', old), limit(300)));
    if (!found.docs.length) continue;
    const b = writeBatch(db);
    found.docs.forEach(d => b.delete(doc(db, c, d.id)));
    await b.commit();
  }
}

async function load() {
  const latest = c => getDocs(query(collection(db, c), orderBy('createdAt', 'desc'), limit(50)));
  const [gifts, notes] = await Promise.all([latest('careGifts'), latest('careNotes')]);
  const by = new Map(gifts.docs.map(d => [d.id, d.data()]));
  sent = [];
  for (const d of notes.docs) {
    let g = by.get(d.id);
    if (!g) {
      // 받은 사람이 서버 정보를 지우면 선물도 지워져요. 그때는 여기 남은 닉네임과 코드도 지워요
      const again = await getDoc(doc(db, 'careGifts', d.id));
      if (!again.exists()) {
        const b = writeBatch(db);
        b.delete(doc(db, 'careNotes', d.id));
        await b.commit();
        continue;
      }
      g = again.data();
    }
    sent.push({ ...d.data(), ...g, id: d.id });
  }
  draw();
}

function draw() {
  $('log').replaceChildren(...sent.map(s => {
    const li = document.createElement('li'), a = document.createElement('div'), b = document.createElement('div'), c = document.createElement('div');
    const small = t => Object.assign(document.createElement('small'), { textContent: t }), bold = (t, k = '') => Object.assign(document.createElement('b'), { textContent: t, className: k });
    const late = s.state === 'waiting' && s.until * 1000 <= Date.now();
    a.append(bold(nick(s)), small(pretty(s.code)));
    b.append(s.gifts.map(nameOf).join(', '), small(s.reason));
    c.className = 's';
    c.append(late ? bold('기간이 끝남') : bold({ waiting: '기다리는 중', taken: '받음', back: '거둠' }[s.state] || s.state, s.state), small(day(s.state === 'waiting' ? s.createdAt : s.takenAt)));
    if (s.state === 'waiting' && !late) c.append(Object.assign(document.createElement('button'), { type: 'button', textContent: '거두기', onclick: () => takeBack(s) }));
    li.append(a, b, c);
    return li;
  }));
  if (!sent.length) $('log').append(Object.assign(document.createElement('li'), { className: 'empty', textContent: '아직 보낸 선물이 없어요.' }));
}

async function find() {
  person = null;
  say('');
  const code = clean($('code').value);
  if (!/^[A-HJ-NP-Z2-9]{8}$/.test(code)) return found('친구 코드 여덟 글자를 확인해 주세요. 0, 1, O, I는 쓰지 않아요.', true);
  lock(true);
  try {
    const owner = await getDoc(doc(db, 'friendCodes', code));
    const who = owner.exists() ? await getDoc(doc(db, 'users', owner.data().uid)) : null;
    if (!who || !who.exists()) found('이 코드를 쓰는 사람이 없어요.', true);
    else {
      person = { uid: owner.data().uid, code, adj: who.data().adj, animal: who.data().animal };
      found('"' + nick(person) + '" 님에게 보내요. 문의한 분의 닉네임과 같은지 확인해 주세요.');
    }
  } catch (e) { console.error(e); found('찾지 못했어요. 인터넷을 확인하고 다시 눌러 주세요.', true); }
  lock(false);
}

$('find').onclick = find;
$('code').oninput = () => { person = null; found(''); };
$('code').onkeydown = e => { if (e.key === 'Enter') { e.preventDefault(); find(); } };

$('careForm').onsubmit = async e => {
  e.preventDefault();
  if (busy) return;
  const gifts = parts.get(), reason = $('reason').value.trim();
  if (!person) return say('친구 코드를 적고 [찾기]를 눌러 주세요.', true);
  if (!gifts.length) return say('선물을 넣어 주세요.', true);
  if (parts.wrong()) return say(parts.wrong(), true);
  if (!reason) return say('보내는 까닭을 적어 주세요. 나중에 기록을 볼 때 필요해요.', true);
  if (!confirm(nick(person) + ' (' + pretty(person.code) + ') 님에게\n' + gifts.map(nameOf).join(', ') + '\n\n보낼까요? 받은 뒤에는 되돌릴 수 없어요.')) return;
  lock(true);
  say('보내고 있어요.');
  try {
    const place = doc(collection(db, 'careGifts')), batch = writeBatch(db);
    batch.set(place, { to: person.uid, gifts, words: $('words').value, state: 'waiting', until: Math.floor(Date.now() / 1000) + DAYS * 86400, createdAt: serverTimestamp() });
    batch.set(doc(db, 'careNotes', place.id), { code: person.code, adj: person.adj, animal: person.animal, reason, createdAt: serverTimestamp() });
    await batch.commit();
    const name = nick(person);
    person = null;
    parts.set([]);
    $('careForm').reset();
    found('');
    await load().catch(console.error);
    say(name + ' 님에게 보냈어요. 게임을 켜면 우편함으로 가요.');
  } catch (err) {
    console.error(err);
    say(err.code === 'permission-denied' ? '서버가 막았어요. 규칙을 새로 올렸는지 확인해 주세요.' : '보냈는지 알 수 없어요. 새로 고쳐서 기록에 있는지 먼저 확인해 주세요.', true);
  }
  lock(false);
};

async function takeBack(s) {
  if (busy || !confirm(nick(s) + ' 님에게 보낸 선물을 거둘까요?')) return;
  lock(true);
  try {
    await updateDoc(doc(db, 'careGifts', s.id), { state: 'back', takenAt: serverTimestamp() });
    say('거뒀어요.');
  } catch (e) {
    console.error(e);
    say(e.code === 'permission-denied' ? '그사이에 이미 받았어요.' : '거두지 못했어요. 다시 눌러 주세요.', true);
  }
  await load().catch(console.error);
  lock(false);
}
