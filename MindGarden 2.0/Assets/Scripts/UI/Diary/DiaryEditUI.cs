using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MindGarden
{
    // 일기 꾸미기: 하루에 한 장, 종이 위에 사진과 스티커, 말린 꽃, 테이프를 붙여요.
    //  - 누르면 골라지고, 끌면 옮겨져요. 초록 단추를 끌거나 두 손가락으로 벌리고 돌리면 크기와 방향이 바뀌어요.
    //  - 일기 글은 저절로 들어가고 위아래로 옮길 수 있어요. [글]에서 골라 붙이면 고른 글만 보여요.
    //  - [되돌리기]로 30번까지 앞으로 돌아가요.
    //  - 사진은 하루 세 장까지. 휴대폰에만 잠가서 저장하고 서버에는 보내지 않아요.
    //  - [다 했어요]를 눌러야 남아요. 사진을 고르러 나갈 때는 꾸미던 것을 잠깐 저장해 둬요 (게임이 꺼져도 잃지 않게).
    //  - 꾸며도 햇살은 들지 않아요. 갖지 못한 스티커가 몇 개인지도 보여 주지 않아요.
    public class DiaryEditUI : GardenUIBase
    {
        [SerializeField] private DiaryArt art;
        [SerializeField] private ConfirmUI confirm;
        [SerializeField] private SeedPickerUI messages;
        [SerializeField] private PhotoUI photos;
        [SerializeField] private Sprite turnSprite, wideSprite;
        [SerializeField] private NoteUI note;

        private const float TabTop = 92f;
        private static readonly string[] TabNames = { "사진", "글", "스티커", "말린 꽃", "테이프", "종이" };
        private const int Steps = 30;

        private GameObject root;
        private RectTransform rootRect, safe, pageBox, page_, over, tabRow, panel, content;
        private readonly Image[] tabs = new Image[TabNames.Length];
        private ScrollRect scroll;
        private Text title, hint, empty;
        private RectTransform frame;
        private GameObject wide, rewrite;
        private Button undoButton;
        private Window pick;
        private ScrollRect mine;
        private Text mineEmpty;

        private DiaryPageView view;
        private DateTime day;
        private DiaryPage page, before;
        private DiaryItem chosen;
        private int tab = 2;
        private bool picking;
        private readonly List<DiaryPage> steps = new List<DiaryPage>();     // 되돌릴 모습 (오래된 것이 앞)
        private bool deep;              // 되돌릴 수 있는 것보다 더 많이 바꿨는지
        private bool kept;              // 꾸미던 것을 잠깐 저장해 두었는지
        private bool moving;            // 지금 끄는 동작을 이미 기억했는지
        private bool Dirty { get { return steps.Count > 0 || deep; } }
        private string tapeNow = "dot";
        private Vector2 laid;
        private readonly List<Texture2D> thumbs = new List<Texture2D>();

        // 끄는 동안
        private Vector2 grab;
        private float grabSize, grabAngle, grabTop, grabFont;
        // 두 손가락
        private bool pinching, waitUp;
        private Vector2 pinchFrom, pinchMid, pinchAt;
        private DiaryItem dropped;      // 방금 빈 곳을 눌러 놓은 것. 곧바로 두 번째 손가락이 닿으면 다시 골라요
        private float droppedAt;

        protected override int SortingOrder { get { return 16; } }

        public bool IsOpen { get { return root.activeSelf; } }

        // ---------- 열고 닫기 ----------

        public void Open(DateTime date)
        {
            if (!DiaryStore.Ready) { messages.Toast("지금은 일기장을 꾸밀 수 없어요.\n휴대폰을 다시 켠 뒤에 들러 주세요."); return; }
            day = date.Date;
            DiaryPage saved = DiaryStore.PageOf(day);
            before = saved != null ? saved.Clone() : null;
            page = saved != null ? saved.Clone() : new DiaryPage();
            chosen = null;
            picking = deep = kept = moving = pinching = waitUp = false;
            dropped = null;
            steps.Clear();
            title.text = day.Month + "월 " + day.Day + "일";
            root.SetActive(true);
            laid = Vector2.zero;
            Lay();
            Redraw();
            ShowTab(2);
            AudioManager.Play(SfxId.PageTurn);
        }

        private void Hide()
        {
            StopAllCoroutines();
            ClosePick();
            picking = false;
            chosen = null;
            root.SetActive(false);
        }

        /// <summary>꾸미던 것을 저장하고 닫아요 (잠금)</summary>
        public void Shut()
        {
            if (!IsOpen) return;
            Keep();
            Hide();
            DiaryStore.Sweep();
        }

        private void Done()
        {
            if (picking) return;
            bool changed = Dirty, ok = Keep();
            Hide();
            DiaryStore.Sweep();
            if (changed) AudioManager.Play(SfxId.Write);
            if (!ok) messages.Toast("저장하지 못했어요.\n휴대폰의 남은 공간을 확인해 주세요.");
        }

        private void Cancel()
        {
            if (picking) return;
            if (!Dirty) { Leave(); return; }
            confirm.Open("꾸미기를 그만둘까요?", "이번에 꾸민 것은 남지 않아요.\n일기 글은 그대로예요.", "그만두기", "계속 꾸미기", Leave);
        }

        private void Leave()
        {
            if (kept) DiaryStore.SetPage(day, before);     // 잠깐 저장해 둔 것이 있으면 되돌려요
            Hide();
            DiaryStore.Sweep();
        }

        // 지금 모습을 저장해요. 아무것도 붙이지 않은 기본 종이는 꾸미지 않은 날로 남겨요
        private bool Keep()
        {
            if (!Dirty && !kept) return true;
            kept = true;
            bool blank = page.items.Count == 0 && page.paper == "line" && !page.noWords;
            return DiaryStore.SetPage(day, blank ? null : page);
        }

        private void OnApplicationPause(bool paused) { if (paused && root != null && root.activeSelf) Keep(); }

        // ---------- 되돌리기 ----------

        // 바꾸기 바로 전에 불러요
        private void Remember()
        {
            steps.Add(page.Clone());
            if (steps.Count > Steps) { steps.RemoveAt(0); deep = true; }
            undoButton.interactable = true;
        }

        // 끄는 동안에는 처음 한 번만 기억해요
        private void RememberMove()
        {
            if (moving) return;
            moving = true;
            Remember();
        }

        private void Undo()
        {
            if (steps.Count == 0) return;
            int at = chosen != null ? page.items.IndexOf(chosen) : -1;
            string paper = page.paper;
            page = steps[steps.Count - 1];
            steps.RemoveAt(steps.Count - 1);
            undoButton.interactable = steps.Count > 0;
            chosen = at >= 0 && at < page.items.Count ? page.items[at] : null;
            Redraw();
            if (tab == 1 || paper != page.paper) ShowTab(tab);
        }

        // ---------- 그리기 ----------

        private void Redraw()
        {
            view.Draw(page_, page, day);
            view.paper.raycastTarget = true;
            Grip(view.paper.gameObject, null, p => { if (Busy) return; dropped = chosen; droppedAt = Time.unscaledTime; Choose(null); }, null);
            if (view.words != null)
            {
                view.words.GetComponent<Text>().raycastTarget = true;
                Grip(view.words.gameObject, null, p => { if (Busy) return; Choose(null); moving = false; grab = At(p); grabTop = page.textTop; }, p =>
                {
                    if (Busy) return;
                    RememberMove();
                    page.textTop = Mathf.Clamp(grabTop - (At(p).y - grab.y), 200f, 1040f);
                    view.PlaceWords(page);
                });
            }
            foreach (DiaryItem i in page.items) Hold(i);
            if (chosen != null && !page.items.Contains(chosen)) chosen = null;
            Mark();
        }

        private void Hold(DiaryItem i)
        {
            RectTransform r = view.items[i];
            r.GetChild(i.kind == DiaryItem.Photo ? 1 : 0).GetComponent<Image>().raycastTarget = true;
            Grip(r.gameObject, null, p => { if (Busy) return; Choose(i); moving = false; grab = At(p) - new Vector2(i.x, -i.y); }, p =>
            {
                if (Busy) return;
                RememberMove();
                Vector2 to = At(p) - grab;
                i.x = Mathf.Clamp(to.x, 0f, DiaryPage.Width);
                i.y = Mathf.Clamp(-to.y, 0f, DiaryPage.Height);
                Moved(i);
            });
        }

        private static DiaryGrip Grip(GameObject g, bool? eager, Action<Vector2> pressed, Action<Vector2> dragged)
        {
            DiaryGrip grip = g.AddComponent<DiaryGrip>();
            grip.Pressed = pressed;
            grip.Dragged = dragged;
            grip.eager = eager ?? false;
            return grip;
        }

        // 화면의 자리를 종이 위의 자리로 (왼쪽 위가 0, 아래로 갈수록 작아져요)
        private Vector2 At(Vector2 screen)
        {
            Vector2 p;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(page_, screen, null, out p);
            return p;       // page_의 pivot이 왼쪽 위예요
        }

        private void Moved(DiaryItem i)
        {
            view.Move(i);
            if (i == chosen) Mark();
        }

        private void Choose(DiaryItem i)
        {
            if (chosen == i) return;
            chosen = i;
            Mark();
        }

        // 고른 것 둘레의 점선과 단추
        private void Mark()
        {
            frame.gameObject.SetActive(chosen != null);
            if (chosen == null) return;
            wide.SetActive(chosen.kind == DiaryItem.Words);
            rewrite.SetActive(chosen.kind == DiaryItem.Words && !string.IsNullOrEmpty(chosen.text));
            const float room = 14f;
            frame.anchoredPosition = view.items[chosen].anchoredPosition;       // 줄에 맞춘 글은 보이는 자리에
            frame.localRotation = Quaternion.Euler(0f, 0f, chosen.angle);
            frame.sizeDelta = new Vector2(Mathf.Max(110f, chosen.size + room * 2f), Mathf.Max(90f, chosen.size * view.Shape(chosen) + room * 2f));
        }

        // ---------- 고른 것 바꾸기 ----------

        private void GrabTurn(Vector2 p)
        {
            if (chosen == null || Busy) return;
            moving = false;
            grab = At(p) - new Vector2(chosen.x, -chosen.y);
            KeepSize();
        }

        private void KeepSize()
        {
            grabSize = chosen.size;
            grabAngle = chosen.angle;
            grabFont = chosen.font;
        }

        private void Turn(Vector2 p)
        {
            if (chosen == null || Busy || grab.sqrMagnitude < 1f) return;
            Vector2 now = At(p) - new Vector2(chosen.x, -chosen.y);
            if (now.sqrMagnitude < 1f) return;
            RememberMove();
            Resize(now.magnitude / grab.magnitude, Vector2.SignedAngle(grab, now));
        }

        // 잡았을 때의 크기와 방향에서 k배, turn도만큼
        private void Resize(float k, float turn)
        {
            float min = chosen.kind == DiaryItem.Photo ? 160f : chosen.kind == DiaryItem.Sticker ? 56f : chosen.kind == DiaryItem.Words ? 120f : 90f;
            float max = chosen.kind == DiaryItem.Photo || chosen.kind == DiaryItem.Words ? 860f : chosen.kind == DiaryItem.Sticker ? 460f : 680f;
            if (chosen.kind == DiaryItem.Words) k = Mathf.Clamp(k, 20f / grabFont, 80f / grabFont);      // 글자 크기도 함께 바뀌어요
            chosen.size = Mathf.Clamp(grabSize * k, min, max);
            if (chosen.kind == DiaryItem.Words) chosen.font = Mathf.Clamp(grabFont * k, 20f, 80f);
            float a = Mathf.Repeat(grabAngle + turn + 180f, 360f) - 180f;
            foreach (float straight in new[] { 0f, 90f, -90f, 180f, -180f }) if (Mathf.Abs(a - straight) < 3f) a = straight;     // 반듯한 각도에 살짝 붙어요
            chosen.angle = a;
            Moved(chosen);
        }

        // 글의 너비만 바꿔요
        private float Reach(Vector2 p)
        {
            Vector2 d = At(p) - new Vector2(chosen.x, -chosen.y);
            float a = chosen.angle * Mathf.Deg2Rad;
            return d.x * Mathf.Cos(a) + d.y * Mathf.Sin(a);
        }

        private void GrabWide(Vector2 p)
        {
            if (chosen == null || Busy) return;
            moving = false;
            grab = new Vector2(Reach(p), 0f);
            KeepSize();
        }

        private void Widen(Vector2 p)
        {
            if (chosen == null || Busy) return;
            RememberMove();
            chosen.size = Mathf.Clamp(grabSize + (Reach(p) - grab.x) * 2f, 120f, 860f);
            Moved(chosen);
        }

        // ---------- 두 손가락 ----------

        private bool Busy { get { return pinching || waitUp || Fingers() > 1; } }

        private static Vector2 one, two;

        private static int Fingers()
        {
            Touchscreen ts = Touchscreen.current;
            int n = 0;
            if (ts != null)
                foreach (var t in ts.touches)
                {
                    if (!t.press.isPressed) continue;
                    if (n == 0) one = t.position.ReadValue(); else if (n == 1) two = t.position.ReadValue();
                    n++;
                }
            return n;
        }

        private void Pinch()
        {
            int n = Fingers();
            if (n == 0) waitUp = false;
            if (n < 2)
            {
                if (pinching) waitUp = n > 0;       // 한 손가락이 남아 있는 동안에는 물건이 튀지 않게 기다려요
                pinching = false;
                return;
            }
            Vector2 a = At(one), b = At(two);
            if (!pinching)
            {
                if (waitUp || picking || confirm.IsOpen || note.IsOpen || pick.root.activeSelf) return;
                Rect area = page_.rect;
                if (!area.Contains((a + b) * 0.5f)) return;
                if (chosen == null && dropped != null && Time.unscaledTime - droppedAt < 0.5f && page.items.Contains(dropped)) Choose(dropped);
                if (chosen == null) return;
                pinching = true;
                moving = false;
                pinchFrom = b - a;
                pinchMid = (a + b) * 0.5f;
                pinchAt = new Vector2(chosen.x, chosen.y);
                KeepSize();
                return;
            }
            if (chosen == null || pinchFrom.sqrMagnitude < 1f) return;
            Vector2 mid = (a + b) * 0.5f - pinchMid;
            if (!moving && ((b - a) - pinchFrom).sqrMagnitude < 60f && mid.sqrMagnitude < 60f) return;
            RememberMove();
            chosen.x = Mathf.Clamp(pinchAt.x + mid.x, 0f, DiaryPage.Width);
            chosen.y = Mathf.Clamp(pinchAt.y - mid.y, 0f, DiaryPage.Height);
            Resize((b - a).magnitude / pinchFrom.magnitude, Vector2.SignedAngle(pinchFrom, b - a));
        }

        private void Remove()
        {
            if (chosen == null) return;
            Remember();
            page.items.Remove(chosen);
            chosen = null;
            Redraw();
            if (tab == 1) ShowTab(1);
        }

        private void ToFront()
        {
            if (chosen == null || page.items[page.items.Count - 1] == chosen) return;
            Remember();
            page.items.Remove(chosen);
            page.items.Add(chosen);
            view.items[chosen].SetAsLastSibling();
        }

        // ---------- 붙이기 ----------

        private DiaryItem Put(int kind, string id, float size)
        {
            if (page.items.Count >= DiaryPage.MaxItems) { messages.Toast("한 쪽이 가득 찼어요."); return null; }
            Remember();
            int n = page.items.Count;
            DiaryItem i = new DiaryItem
            {
                kind = kind, id = id, size = size,
                x = 460f + (n * 137 % 5 - 2) * 62f, y = 560f + (n * 89 % 5 - 2) * 54f,      // 같은 자리에 겹쳐 쌓이지 않게
                angle = (n * 53 % 7 - 3) * 3f,
            };
            page.items.Add(i);
            return i;
        }

        private void Show(DiaryItem i)
        {
            if (i == null) return;
            view.Add(page_, i);
            Hold(i);
            Choose(i);
            AudioManager.Play(SfxId.Card);
        }

        private void PutTape(string id)
        {
            tapeNow = id;
            if (chosen != null && chosen.kind == DiaryItem.Photo)       // 사진을 골라 두었으면 그 사진의 테이프를 바꿔요
            {
                if (chosen.tape == id) return;
                Remember();
                chosen.tape = id;
                Redraw();
                return;
            }
            Show(Put(DiaryItem.Tape, id, 260f));
        }

        private void PutPhoto(byte[] jpg)
        {
            string id = jpg != null ? DiaryStore.AddPhoto(jpg) : null;
            Texture2D t = id != null ? DiaryStore.Photo(id) : null;
            if (t == null) { messages.Toast("사진을 가져오지 못했어요.\n다른 사진으로 해 보세요."); return; }
            int n = page.Photos;
            DiaryItem i = Put(DiaryItem.Photo, id, 0f);
            if (i == null) return;
            // 테두리까지 넣은 모양. 아주 길거나 납작한 사진은 가운데만 보여요
            i.aspect = Mathf.Clamp(t.height / (float)t.width, 0.62f, 1.4f) * 0.92f + 0.08f;
            i.size = i.aspect > 1.05f ? 400f : 430f;
            i.x = n == 0 ? 310f : n == 1 ? 650f : 330f;
            i.y = n == 0 ? 445f : n == 1 ? 575f : 850f;
            i.angle = n == 0 ? 4f : n == 1 ? -5f : 3f;
            i.tape = n == 0 ? tapeNow : DiaryArt.Tapes[(Array.IndexOf(DiaryArt.Tapes, tapeNow) + n) % DiaryArt.Tapes.Length];
            Show(i);
        }

        // ---------- 글 ----------

        // entry: 어느 일기에서 왔는지 (0이면 따로 적은 글), text: 고른 부분 (비우면 일기 그대로)
        private void PutWords(long entry, string text)
        {
            bool auto = page.AutoWords;
            float top = page.textTop;
            DiaryItem i = Put(DiaryItem.Words, "words", entry != 0 ? 710f : 420f);
            if (i == null) return;
            i.entry = entry;
            i.text = text;
            i.angle = 0f;
            i.font = entry != 0 ? 36f : 42f;
            if (entry != 0) i.x = 465f;
            view.Add(page_, i);
            while (entry != 0 && i.font > 24f && i.size * view.Shape(i) > 420f) { i.font -= 2f; view.Move(i); }     // 긴 글은 조금 작게
            float h = i.size * view.Shape(i);
            if (entry != 0) i.y = Mathf.Clamp(auto ? top + h * 0.5f : i.y + 200f, 0f, DiaryPage.Height - 40f);
            chosen = i;
            Redraw();
            ShowTab(1);
            AudioManager.Play(SfxId.Card);
        }

        private void AskWords()
        {
            note.Open(new NoteUI.Request
            {
                title = "짧은 글",
                note = "꾸민 쪽에만 붙는 글이에요. 일기에는 들어가지 않아요.",
                placeholder = "예: 올해 마지막 노을",
                maxLength = 200,
                left = "그만두기",
                onSave = t => { if (t.Length > 0 && IsOpen) PutWords(0, t); }
            });
        }

        private void AskPart(EmotionEntry e)
        {
            note.Open(new NoteUI.Request
            {
                title = "붙일 부분만 남겨 주세요",
                note = "필요 없는 글을 지우면 돼요. 일기는 그대로 있어요.",
                text = e.memo,
                maxLength = Mathf.Max(EncryptedEmotionStore.MaxMemoLength, e.memo.Length),
                left = "그만두기",
                onSave = t => { if (t.Length > 0 && IsOpen) PutWords(e.createdUnixSeconds, t == e.memo.Trim() ? "" : t); }
            });
        }

        private void Rewrite()
        {
            DiaryItem i = chosen;
            if (i == null || i.kind != DiaryItem.Words) return;
            note.Open(new NoteUI.Request
            {
                title = "붙인 글 고치기",
                note = i.entry != 0 ? "꾸민 쪽의 글만 바뀌어요. 일기는 그대로 있어요." : "",
                text = i.text,
                maxLength = Mathf.Max(200, i.text.Length),
                left = "그대로 두기",
                onSave = t =>
                {
                    if (t.Length == 0 || t == i.text || !IsOpen || !page.items.Contains(i)) return;
                    Remember();
                    i.text = t;
                    Redraw();
                }
            });
        }

        private float WordsTab()
        {
            const float w = 912f;
            Button free = MakeButton("Free", content, "짧은 글 쓰기", buttonSprite, null, new Vector2(w * 0.5f - 12f, 100f));
            SetSliced(free.GetComponent<Image>(), buttonSprite, 2.1f);
            FontLook.Size(free.GetComponentInChildren<Text>(), 35);
            Anchor(free.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(6f, 0f));
            free.onClick.AddListener(AskWords);
            float y = 116f;
            bool any = false, picked = page.items.Exists(i => i.kind == DiaryItem.Words && i.entry != 0);
            foreach (EmotionEntry entry in EmotionRecords.OfDay(day))
            {
                if (string.IsNullOrEmpty(entry.memo)) continue;
                EmotionEntry e = entry;
                any = true;
                RectTransform card = NewRect("Entry", content);
                TopRow(card, y, 148f, 6f);
                SetSliced(card.gameObject.AddComponent<Image>(), disabledSprite, 2f);
                Text head = MakeText("Head", card, 28, TextAnchor.MiddleLeft), line = MakeText("Line", card, 33, TextAnchor.MiddleLeft);
                head.text = e.LocalTime.ToString("HH:mm") + "  " + e.Emotion.ToKorean();
                head.color = TextSoft;
                line.supportRichText = false;
                string flat = e.memo.Replace('\n', ' ');
                line.text = flat.Length > 22 ? flat.Substring(0, 22) + "…" : flat;
                foreach (Text t in new[] { head, line })
                {
                    TopRow(t.rectTransform, t == head ? 16f : 62f, 50f, 0f);
                    t.rectTransform.offsetMin = new Vector2(36f, t.rectTransform.offsetMin.y);
                    t.rectTransform.offsetMax = new Vector2(-400f, t.rectTransform.offsetMax.y);
                    FitText(t, 22);
                }
                for (int k = 0; k < 2; k++)
                {
                    Button b = MakeButton("Put", card, k == 0 ? "모두 붙이기" : "골라 붙이기", k == 0 ? buttonSprite : pillSprite, null, new Vector2(180f, 88f));
                    SetSliced(b.GetComponent<Image>(), k == 0 ? buttonSprite : pillSprite, 2.4f);
                    FontLook.Size(b.GetComponentInChildren<Text>(), 29);
                    Anchor(b.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(k == 0 ? -206f : -18f, 3f));
                    if (k == 0) b.onClick.AddListener(() => PutWords(e.createdUnixSeconds, ""));
                    else b.onClick.AddListener(() => AskPart(e));
                }
                y += 160f;
            }
            if (any && !picked)
            {
                Button auto = MakeButton("Auto", content, page.noWords ? "일기 글 보이기" : "일기 글 감추기", disabledSprite, null, new Vector2(w * 0.5f - 12f, 100f));
                SetSliced(auto.GetComponent<Image>(), disabledSprite, 2.1f);
                FontLook.Size(auto.GetComponentInChildren<Text>(), 35);
                Anchor(auto.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-6f, 0f));
                auto.onClick.AddListener(() => { Remember(); page.noWords = !page.noWords; Redraw(); ShowTab(1); });
            }
            Text foot = MakeText("Foot", content, 29, TextAnchor.MiddleCenter);
            foot.text = !any ? "일기를 쓰면 여기에서 골라 붙일 수 있어요." : picked ? "골라 붙인 글만 보여요. 모두 떼면 일기 글이 다시 저절로 들어가요." : "골라 붙이면 저절로 들어간 글은 사라지고 고른 글만 보여요.";
            foot.color = TextSoft;
            TopRow(foot.rectTransform, y, 54f, 0f);
            FitText(foot, 20);
            return y + 60f;
        }

        // ---------- 아래 칸 ----------

        private void ShowTab(int index)
        {
            if (index == 0) { OpenPick(); return; }
            tab = index;
            for (int i = 0; i < tabs.Length; i++) SetSliced(tabs[i], i == index ? buttonSprite : disabledSprite, 2.4f);
            for (int i = content.childCount - 1; i >= 0; i--) { content.GetChild(i).gameObject.SetActive(false); Destroy(content.GetChild(i).gameObject); }
            hint.text = index == 1 ? "붙인 글은 사진처럼 옮기고, 옆 단추로 너비를 바꿔요." : index == 4 ? "사진을 고르고 누르면 그 사진의 테이프가 바뀌어요." : index == 5 ? "마음에 드는 종이를 골라 주세요." : "두 손가락이나 초록 단추로 크기와 방향을 바꿔요.";
            empty.text = "";
            int n = 0;
            if (index == 1) content.sizeDelta = new Vector2(0f, WordsTab());
            else if (index == 2)
            {
                foreach (string s in DiaryArt.Stickers) Cell(n++, 5, 172f, art.Sticker(s), null, () => Show(Put(DiaryItem.Sticker, s, 130f)));
                foreach (FindInfo f in WalkFinds.Book)
                    if (ProgressStore.Data.metFinds.Contains(f.id)) Cell(n++, 5, 172f, art.Sticker(f.id), null, () => Show(Put(DiaryItem.Sticker, f.id, 140f)));
                Rows(n, 5, 172f, "산책길에서 주운 것도 스티커가 돼요.");
            }
            else if (index == 3)
            {
                for (int i = 0; i < DiaryArt.Flowers.Length; i++)
                {
                    string id = DiaryArt.Flowers[i];
                    if (ProgressStore.Data.pressed.Contains(id)) Cell(n++, 4, 278f, art.Flower(id), DiaryArt.FlowerNames[i], () => Show(Put(DiaryItem.Flower, id, 200f)));
                }
                if (n == 0) empty.text = "아직 말린 꽃이 없어요.\n정원에서 꽃을 거두면 여기에 생겨요.";
                Rows(n, 4, 278f, n > 0 ? "정원에서 꽃을 거두면 말린 꽃이 생겨요." : "");
            }
            else if (index == 4)
            {
                foreach (string t in DiaryArt.Tapes) Cell(n++, 3, 140f, art.Tape(t), null, () => PutTape(t));
                Rows(n, 3, 140f, "");
            }
            else
            {
                for (int i = 0; i < DiaryArt.Papers.Length; i++)
                {
                    string id = DiaryArt.Papers[i];
                    Cell(n++, 4, 300f, art.Paper(id), DiaryArt.PaperNames[i], () => { if (page.paper == id) return; Remember(); page.paper = id; Redraw(); ShowTab(5); }, page.paper == id);
                }
                Rows(n, 4, 300f, "");
            }
            scroll.verticalNormalizedPosition = 1f;
        }

        private void Cell(int index, int columns, float height, Sprite sprite, string name, Action act, bool on = false)
        {
            float step = 912f / columns;
            Button b = MakeButton("Cell", content, null, on ? buttonSprite : disabledSprite, null, new Vector2(step - 14f, height - 14f));
            SetSliced(b.GetComponent<Image>(), on ? buttonSprite : disabledSprite, 2.2f);
            Anchor(b.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(index % columns * step + 7f, -(index / columns) * height));
            b.onClick.AddListener(() => act());
            RectTransform pic = NewRect("Picture", b.transform);
            Fill(pic);
            pic.offsetMin = new Vector2(18f, name != null ? 70f : 22f);
            pic.offsetMax = new Vector2(-18f, -16f);
            Image img = pic.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            if (name == null) return;
            Text t = MakeText("Name", b.transform, 31, TextAnchor.MiddleCenter);
            t.text = name;
            Row(t.rectTransform, 22f, 46f, 10f);
            FitText(t, 20);
        }

        private void Rows(int count, int columns, float height, string foot)
        {
            float h = Mathf.CeilToInt(count / (float)columns) * height;
            if (foot.Length > 0)
            {
                Text t = MakeText("Foot", content, 29, TextAnchor.MiddleCenter);
                t.text = foot;
                t.color = TextSoft;
                TopRow(t.rectTransform, h + 4f, 54f, 10f);
                h += 64f;
            }
            content.sizeDelta = new Vector2(0f, h);
        }

        // ---------- 사진 고르기 ----------

        private void OpenPick()
        {
            if (page.Photos >= DiaryPage.MaxPhotos) { messages.Toast("사진은 하루에 세 장까지 붙일 수 있어요."); return; }
            ShowWindow(pick);
            StartCoroutine(LoadMine());
        }

        private void ClosePick()
        {
            StopAllCoroutines();
            pick.root.SetActive(false);
            for (int i = mine.content.childCount - 1; i >= 0; i--) Destroy(mine.content.GetChild(i).gameObject);
            foreach (Texture2D t in thumbs) Destroy(t);
            thumbs.Clear();
        }

        // 게임에서 찍어 앨범에 저장한 사진들. 한 프레임에 하나씩 읽어요
        private IEnumerator LoadMine()
        {
            const float step = 206f;
            for (int i = mine.content.childCount - 1; i >= 0; i--) Destroy(mine.content.GetChild(i).gameObject);
            mine.content.sizeDelta = Vector2.zero;
            mineEmpty.text = "";
            yield return null;
            int n = 0;
            foreach (string photo in PhoneFiles.MyPhotos(20))
            {
                byte[] jpg = PhoneFiles.Read(photo, 320);
                if (jpg != null)
                {
                    Texture2D t = new Texture2D(2, 2, TextureFormat.RGB24, false);
                    t.LoadImage(jpg, true);
                    thumbs.Add(t);
                    RectTransform r = NewRect("Mine", mine.content);
                    Anchor(r, new Vector2(0f, 1f), new Vector2(n * step + 6f, -8f));
                    r.sizeDelta = new Vector2(188f, 232f);
                    r.gameObject.AddComponent<Image>().color = new Color(1f, 0.992f, 0.973f);
                    r.gameObject.AddComponent<Shadow>().effectColor = new Color(0.24f, 0.15f, 0.07f, 0.35f);
                    RectTransform inner = NewRect("Picture", r);
                    Fill(inner);
                    inner.offsetMin = new Vector2(8f, 8f);
                    inner.offsetMax = new Vector2(-8f, -8f);
                    RawImage img = inner.gameObject.AddComponent<RawImage>();
                    img.texture = t;
                    img.raycastTarget = false;
                    float own = t.height / (float)t.width, room = 216f / 172f;
                    img.uvRect = own > room ? new Rect(0f, (1f - room / own) * 0.5f, 1f, room / own) : new Rect((1f - own / room) * 0.5f, 0f, own / room, 1f);
                    Button b = r.gameObject.AddComponent<Button>();
                    b.onClick.AddListener(AudioManager.Tap);
                    b.onClick.AddListener(() => { ClosePick(); PutPhoto(PhoneFiles.Read(photo, PhoneFiles.PhotoSide)); });
                    n++;
                    mine.content.sizeDelta = new Vector2(n * step + 6f, 0f);
                }
                yield return null;
            }
            if (n == 0) mineEmpty.text = "앨범에 저장한 정원 사진이 여기에 보여요.";
        }

        private void FromAlbum()
        {
            ClosePick();
            Keep();                 // 고르는 동안 게임이 꺼져도 꾸미던 것이 남게
            picking = true;
            string path = PhoneFiles.Temp("mg_pick.jpg");
            PhoneFiles.PickPhoto(path, answer =>
            {
                picking = false;
                byte[] jpg = null;
                try { if (answer == PhoneFiles.Answer.Done) jpg = System.IO.File.ReadAllBytes(path); }
                catch (Exception e) { Debug.LogWarning("[일기 꾸미기] " + e.Message); }
                PhoneFiles.Forget(path);
                if (answer != PhoneFiles.Answer.Cancelled && IsOpen) PutPhoto(jpg);
            });
        }

        private void FromCamera()
        {
            ClosePick();
            Keep();
            if (!photos.OpenFor(jpg => { if (jpg != null && IsOpen) PutPhoto(PhoneFiles.Shrink(jpg, PhoneFiles.PhotoSide)); }))
                messages.Toast("지금은 사진을 찍을 수 없어요.\n잠시 뒤에 다시 해 주세요.");
        }

        // ---------- 화면 만들기 ----------

        protected override void Update()
        {
            base.Update();
            if (!root.activeSelf) return;
            Lay();
            Pinch();
        }

        // 화면 높이에 맞춰 종이와 아래 칸의 크기를 나눠요
        private void Lay()
        {
            Vector2 size = safe.rect.size;
            if (size.y < 1f || (laid - size).sqrMagnitude < 0.5f) return;
            laid = size;
            const float top = 184f;
            float low = Mathf.Clamp(size.y * 0.32f, 520f, 700f), room = size.y - top - low - TabTop - 30f;
            float k = Mathf.Min(0.95f, room / DiaryPage.Height, (size.x - 60f) / DiaryPage.Width);
            Row(panel, 14f, low, 14f);
            Row(tabRow, low - 4f, TabTop, 30f);
            pageBox.localScale = new Vector3(k, k, 1f);
            pageBox.anchoredPosition = new Vector2(-DiaryPage.Width * k * 0.5f, -top - Mathf.Max(0f, room - DiaryPage.Height * k) * 0.5f);
        }

        protected override void Build(RectTransform canvas)
        {
            rootRect = NewRect("Edit", canvas);
            Fill(rootRect);
            root = rootRect.gameObject;
            rootRect.gameObject.AddComponent<Image>().color = new Color(0.98f, 0.937f, 0.851f);
            safe = NewRect("Safe", rootRect);
            KeepSafe(safe);

            title = MakeText("Title", safe, 48, TextAnchor.MiddleCenter);
            TopRow(title.rectTransform, 50f, 92f, 250f);
            title.rectTransform.offsetMin = new Vector2(380f, title.rectTransform.offsetMin.y);
            FitText(title, 32);
            Button x = MakeButton("Close", safe, null, null, null, new Vector2(110f, 110f));
            x.GetComponent<Image>().sprite = closeSprite;
            Anchor(x.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(34f, -42f));
            x.onClick.AddListener(Cancel);
            Button done = MakeButton("Done", safe, "다 했어요", buttonSprite, null, new Vector2(206f, 100f));
            SetSliced(done.GetComponent<Image>(), buttonSprite, 2.1f);
            FontLook.Size(done.GetComponentInChildren<Text>(), 37);
            Anchor(done.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-34f, -46f));
            done.onClick.AddListener(Done);

            undoButton = MakeButton("Undo", safe, "되돌리기", disabledSprite, null, new Vector2(214f, 100f));
            SetSliced(undoButton.GetComponent<Image>(), disabledSprite, 2.1f);
            FontLook.Size(undoButton.GetComponentInChildren<Text>(), 34);
            Anchor(undoButton.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(158f, -46f));
            undoButton.interactable = false;
            undoButton.onClick.AddListener(Undo);

            // 종이: 그림자, 잘리는 자리(Page), 그 위의 점선과 단추(Over)
            pageBox = NewRect("PageBox", safe);
            pageBox.anchorMin = pageBox.anchorMax = new Vector2(0.5f, 1f);
            pageBox.pivot = new Vector2(0f, 1f);
            pageBox.sizeDelta = new Vector2(DiaryPage.Width, DiaryPage.Height);
            RectTransform shade = NewRect("Shade", pageBox);
            Fill(shade);
            shade.offsetMin = new Vector2(-34f, -46f);
            shade.offsetMax = new Vector2(34f, 26f);
            Image si = shade.gameObject.AddComponent<Image>();
            si.sprite = art.shadow;
            si.color = new Color(0.24f, 0.15f, 0.07f, 0.4f);
            si.raycastTarget = false;
            page_ = NewRect("Page", pageBox);
            page_.pivot = new Vector2(0f, 1f);
            Fill(page_);
            page_.gameObject.AddComponent<RectMask2D>();
            over = NewRect("Over", pageBox);
            over.pivot = new Vector2(0f, 1f);
            Fill(over);
            BuildFrame();
            view = new DiaryPageView(art, MakeText);

            tabRow = NewRect("Tabs", safe);
            for (int i = 0; i < TabNames.Length; i++)
            {
                int index = i;
                Button t = MakeButton("Tab_" + i, tabRow, TabNames[i], disabledSprite, null, new Vector2(164f, TabTop));
                Anchor(t.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), new Vector2((i - 2.5f) * 170f, 0f));
                t.transition = Selectable.Transition.None;
                FontLook.Size(t.GetComponentInChildren<Text>(), 33);
                t.onClick.AddListener(() => ShowTab(index));
                tabs[i] = t.GetComponent<Image>();
                SetSliced(tabs[i], disabledSprite, 2.4f);
            }
            panel = NewRect("Panel", safe);
            SetSliced(panel.gameObject.AddComponent<Image>(), panelSprite, 1.6f);
            tabRow.SetAsLastSibling();
            hint = MakeText("Hint", panel, 30, TextAnchor.MiddleCenter);
            hint.color = TextSoft;
            TopRow(hint.rectTransform, 58f, 50f, 60f);
            FitText(hint, 22);
            RectTransform list = NewRect("List", panel);
            Fill(list);
            list.offsetMin = new Vector2(70f, 58f);
            list.offsetMax = new Vector2(-70f, -116f);
            list.gameObject.AddComponent<Image>().color = Color.clear;
            RectMask2D mask = list.gameObject.AddComponent<RectMask2D>();
            content = NewRect("Content", list);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = content.pivot = new Vector2(1f, 1f);
            content.sizeDelta = Vector2.zero;
            scroll = list.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = list;
            scroll.content = content;
            scroll.horizontal = false;
            ListFade.Add(scroll, mask);
            empty = MakeText("Empty", list, 36, TextAnchor.MiddleCenter);
            Fill(empty.rectTransform);

            TrackWindow(root, Cancel);
            BuildPick(canvas);
            root.SetActive(false);
        }

        private void BuildFrame()
        {
            frame = NewRect("Chosen", over);
            frame.anchorMin = frame.anchorMax = new Vector2(0f, 1f);
            frame.pivot = new Vector2(0.5f, 0.5f);
            DashFrame dash = frame.gameObject.AddComponent<DashFrame>();
            dash.color = new Color(0.37f, 0.55f, 0.24f);
            dash.raycastTarget = false;

            Button gone = MakeButton("Remove", frame, null, null, null, new Vector2(80f, 80f));
            gone.GetComponent<Image>().sprite = closeSprite;
            Corner(gone.GetComponent<RectTransform>(), new Vector2(1f, 1f));
            gone.onClick.AddListener(Remove);

            RectTransform turn = NewRect("Turn", frame);
            turn.sizeDelta = new Vector2(92f, 92f);
            Corner(turn, new Vector2(1f, 0f));
            SetSliced(turn.gameObject.AddComponent<Image>(), buttonSprite, 3f);
            RectTransform arrow = NewRect("Arrow", turn);
            Fill(arrow);
            arrow.offsetMin = new Vector2(22f, 26f);
            arrow.offsetMax = new Vector2(-22f, -18f);
            Image ai = arrow.gameObject.AddComponent<Image>();
            ai.sprite = turnSprite;
            ai.preserveAspect = true;
            ai.raycastTarget = false;
            Grip(turn.gameObject, true, GrabTurn, Turn);

            RectTransform side = NewRect("Wide", frame);
            side.sizeDelta = new Vector2(84f, 84f);
            Corner(side, new Vector2(1f, 0.5f));
            SetSliced(side.gameObject.AddComponent<Image>(), pillSprite, 3f);
            RectTransform both = NewRect("Arrow", side);
            Fill(both);
            both.offsetMin = new Vector2(16f, 22f);
            both.offsetMax = new Vector2(-16f, -16f);
            Image bi = both.gameObject.AddComponent<Image>();
            bi.sprite = wideSprite;
            bi.preserveAspect = true;
            bi.raycastTarget = false;
            Grip(side.gameObject, true, GrabWide, Widen);
            wide = side.gameObject;

            Button again = MakeButton("Rewrite", frame, "고치기", disabledSprite, null, new Vector2(126f, 72f));
            SetSliced(again.GetComponent<Image>(), disabledSprite, 2.8f);
            FontLook.Size(again.GetComponentInChildren<Text>(), 28);
            Corner(again.GetComponent<RectTransform>(), new Vector2(0f, 1f));
            again.onClick.AddListener(Rewrite);
            rewrite = again.gameObject;

            Button front = MakeButton("Front", frame, "앞으로", disabledSprite, null, new Vector2(126f, 72f));
            SetSliced(front.GetComponent<Image>(), disabledSprite, 2.8f);
            FontLook.Size(front.GetComponentInChildren<Text>(), 28);
            Corner(front.GetComponent<RectTransform>(), new Vector2(0f, 0f));
            front.onClick.AddListener(ToFront);
        }

        private static void Corner(RectTransform r, Vector2 at)
        {
            r.anchorMin = r.anchorMax = at;
            r.pivot = new Vector2(0.5f, 0.5f);
            r.anchoredPosition = Vector2.zero;
        }

        private void BuildPick(RectTransform canvas)
        {
            pick = MakeWindow(canvas, "사진 붙이기", 1010f, ClosePick);
            Choice(0, art.albumSprite, "휴대폰 사진첩에서", "사진 하나만 골라 와요. 다른 사진은 보지 않아요.", FromAlbum);
            Choice(1, art.cameraSprite, "지금 여기서 찍기", "몽이와 함께 찍어서 바로 붙여요.", FromCamera);
            Text head = MakeText("Head", pick.panel, 35, TextAnchor.MiddleLeft);
            head.text = "게임에서 찍은 사진";
            TopRow(head.rectTransform, 566f, 56f, 74f);
            mine = MakeItemList(pick.panel, 124f, 256f);
            MakeItemPage(mine, 0);
            mineEmpty = MakeText("Empty", mine.viewport, 32, TextAnchor.MiddleCenter);
            mineEmpty.color = TextSoft;
            Fill(mineEmpty.rectTransform);
            Text foot = MakeText("Foot", pick.panel, 30, TextAnchor.MiddleCenter);
            foot.text = "하루에 세 장까지 붙일 수 있어요. 이 휴대폰에만 잠가서 저장해요.";
            foot.color = TextSoft;
            Row(foot.rectTransform, 64f, 50f, 60f);
            FitText(foot, 22);
        }

        private void Choice(int index, Sprite sprite, string name, string about, UnityEngine.Events.UnityAction act)
        {
            Button b = MakeButton("Choice_" + index, pick.panel, null, index == 0 ? buttonSprite : disabledSprite, null, new Vector2(100f, 162f));
            SetSliced(b.GetComponent<Image>(), index == 0 ? buttonSprite : disabledSprite, 1.8f);
            TopRow(b.GetComponent<RectTransform>(), 206f + index * 176f, 162f, 62f);
            b.onClick.AddListener(act);
            RectTransform pic = NewRect("Picture", b.transform);
            pic.sizeDelta = new Vector2(108f, 108f);
            Anchor(pic, new Vector2(0f, 0.5f), new Vector2(34f, 4f));
            Image img = pic.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            Text t = MakeText("Name", b.transform, 40, TextAnchor.MiddleLeft), s = MakeText("About", b.transform, 31, TextAnchor.MiddleLeft);
            t.text = name;
            s.text = about;
            s.color = TextSoft;
            foreach (Text q in new[] { t, s })
            {
                TopRow(q.rectTransform, q == t ? 24f : 82f, q == t ? 60f : 48f, 0f);
                q.rectTransform.offsetMin = new Vector2(164f, q.rectTransform.offsetMin.y);
                q.rectTransform.offsetMax = new Vector2(-30f, q.rectTransform.offsetMax.y);
                FitText(q, 22);
            }
        }
    }
}
