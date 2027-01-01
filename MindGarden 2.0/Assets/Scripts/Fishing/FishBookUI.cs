using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 낚시 수첩
    //  - [만난 친구]: 바다에서 만난 친구들. 아직 못 만난 친구의 빈칸이나 모두 몇 가지인지는 보여 주지 않아요.
    //  - 한 마리를 누르면 처음 만난 날과 곳, 가장 큰 크기, 내가 적은 한 줄과 사진이 나와요.
    //  - [몽이의 귀띔]: 아직 못 만난 친구가 언제 오는지 몽이가 살짝 알려 줘요. 날마다 조금씩 바뀌어요.
    //  - 여는 길: 낚시하는 화면, 몽이의 부탁 창(꿈 수첩 아래), 꿈 수첩의 선착장 쪽.
    public class FishBookUI : GardenUIBase
    {
        [SerializeField] private NoteUI notes;
        [SerializeField] private SeedPickerUI messages;
        [SerializeField] private Sprite bookSprite, rulerSprite, pointerSprite, cardSprite, tapeSprite, mongiSprite;
        [SerializeField] private Sprite[] washes = new Sprite[0];
        [Tooltip("CatchBook.All과 같은 순서의 그림")]
        [SerializeField] private Sprite[] pictures = new Sprite[0];

        private const float Height = 1800f, Width = 1012f, Side = 66f;
        private static readonly Color Navy = new Color(0.17f, 0.33f, 0.38f);
        private static readonly Color[] Wash =
        {
            new Color(0.745f, 0.871f, 0.910f), new Color(0.776f, 0.894f, 0.839f), new Color(0.957f, 0.871f, 0.769f), new Color(0.871f, 0.839f, 0.933f), new Color(0.965f, 0.831f, 0.816f),
        };
        private static readonly int[] Rulers = { 10, 20, 40, 80, 120, 240 };

        private enum Page { List, One, Hints }

        private Window window;
        private RectTransform body;
        private readonly Image[] tabs = new Image[2];
        private Page now;
        private CatchInfo one;
        private Texture2D photo;
        private float listAt;

        protected override int SortingOrder { get { return 13; } }

        private void OnDestroy() { if (photo != null) Destroy(photo); }

        /// <summary>물고기 그림 (바구니에서도 써요)</summary>
        public Sprite PictureOf(CatchInfo c)
        {
            int i = Array.IndexOf(CatchBook.All, c);
            return i >= 0 && i < pictures.Length ? pictures[i] : null;
        }

        // ---------- 여닫기 ----------

        public void Open()
        {
            listAt = 0f;
            Turn(Page.List);
        }

        private void Turn(Page p)
        {
            bool shown = window.root.activeSelf;
            now = p;
            Redraw();
            if (!shown) ShowWindow(window);
            AudioManager.Play(SfxId.PageTurn, 0f, 0.7f);
        }

        private void Close()
        {
            if (!window.root.activeSelf) return;
            window.root.SetActive(false);
            AudioManager.Play(SfxId.BookClose, 0f, 0.6f);
        }

        private void Redraw()
        {
            if (body != null)
            {
                body.gameObject.SetActive(false);
                Destroy(body.gameObject);
            }
            body = NewRect("Page", window.panel);
            Fill(body);
            body.SetSiblingIndex(1);
            for (int i = 0; i < tabs.Length; i++) SetSliced(tabs[i], (i == 1) == (now == Page.Hints) ? buttonSprite : disabledSprite, 2.2f);
            if (now == Page.List) DrawList();
            else if (now == Page.One) DrawOne();
            else DrawHints();
        }

        private void Title(string big, string small)
        {
            Words(big, 60, 72f, 84f, Navy, TextAnchor.MiddleLeft, 256f);
            Words(small, 34, 154f, 52f, TextSoft, TextAnchor.MiddleLeft, 256f);
        }

        // ---------- 만난 친구 ----------

        private void DrawList()
        {
            Title("낚시 수첩", "바다에서 만난 친구들");
            List<CatchInfo> friends = FishLog.Friends();
            if (friends.Count == 0)
            {
                Words("아직 만난 친구가 없어요.\n선착장 끝이나 배에 앉아서\n낚싯대를 드리워 보세요.", 38, 560f, 220f, TextSoft, TextAnchor.MiddleCenter, Side);
                return;
            }
            const float wide = 298f, tall = 424f;
            ScrollRect scroll = MakeItemList(body, 196f, Height - 196f - 226f);
            RectTransform view = scroll.viewport;
            view.offsetMin = new Vector2(Side - 8f, view.offsetMin.y);
            view.offsetMax = new Vector2(-Side + 8f, view.offsetMax.y);
            scroll.horizontal = false;
            scroll.vertical = true;
            RectTransform page = NewRect("Content", view);
            page.anchorMin = new Vector2(0f, 1f);
            page.anchorMax = Vector2.one;
            page.pivot = new Vector2(0.5f, 1f);
            page.sizeDelta = new Vector2(0f, Mathf.Ceil(friends.Count / 3f) * tall + 24f);
            page.anchoredPosition = new Vector2(0f, listAt);
            scroll.content = page;
            float[] turns = { -1.2f, 0.8f, -0.6f, 1.1f, -0.9f, 0.7f, -0.5f };
            for (int i = 0; i < friends.Count; i++)
            {
                CatchInfo c = friends[i];
                CatchSave s = FishLog.Of(c);
                RectTransform cell = NewRect("Fish_" + c.id, page);
                cell.sizeDelta = new Vector2(wide - 20f, tall - 30f);
                Anchor(cell, new Vector2(0f, 1f), new Vector2(i % 3 * wide + 6f, -(i / 3) * tall - 24f));
                cell.localRotation = Quaternion.Euler(0f, 0f, turns[i % turns.Length]);
                Image paper = cell.gameObject.AddComponent<Image>();
                SetSliced(paper, cardSprite, 2.8f);
                Button b = cell.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.onClick.AddListener(() =>
                {
                    listAt = page.anchoredPosition.y;
                    one = c;
                    Turn(Page.One);
                });
                Blot(cell, i, new Vector2(252f, 206f), new Vector2(0f, -38f));
                Fish(cell, c, s.glow, new Vector2(214f, 172f), new Vector2(0f, -56f));
                Put(cell, tapeSprite, new Vector2(126f, 44f), new Vector2(0.5f, 1f), new Vector2(0f, 20f)).rectTransform.localRotation = Quaternion.Euler(0f, 0f, i % 2 == 0 ? 6f : -5f);
                Text name = MakeText("Name", cell, 37, TextAnchor.MiddleCenter), day = MakeText("Day", cell, 29, TextAnchor.MiddleCenter);
                name.text = c.name;
                day.text = s.scene;
                day.color = TextSoft;
                TopRow(name.rectTransform, 262f, 54f, 12f);
                TopRow(day.rectTransform, 314f, 46f, 12f);
                FitText(name, 22);
                FitText(day, 20);
            }
        }

        // ---------- 한 마리 ----------

        private void DrawOne()
        {
            CatchSave s = FishLog.Of(one);
            if (s == null) { now = Page.List; DrawList(); return; }
            Button back = Push("목록", new Vector2(156f, 90f), new Vector2(0f, 1f), new Vector2(Side - 4f, -60f), disabledSprite);
            back.onClick.AddListener(() => Turn(Page.List));

            Blot(body, Array.IndexOf(CatchBook.All, one), new Vector2(760f, 430f), new Vector2(0f, -126f));
            Fish(body, one, s.glow, new Vector2(600f, 360f), new Vector2(0f, -166f));
            Words(one.name, 60, 574f, 84f, Navy, TextAnchor.MiddleCenter, Side);
            FitText(Words("\"" + one.say + "\"", 36, 656f, 58f, TextSoft, TextAnchor.MiddleCenter, Side), 24);
            DateTime d;
            string day = DateTime.TryParse(s.day, out d) ? d.Year + "년 " + d.Month + "월 " + d.Day + "일, " + s.scene : s.scene;
            Line(0, "처음 만난 날", day);
            Line(1, "만난 곳", s.sea ? "먼 바다, 배 위에서" : "선착장 끝에서");
            Line(2, "가장 큰 친구", CatchBook.SizeText(s.size) + (s.glow ? " · 노을빛도 만났어요" : ""));
            Ruler(s.size);

            bool shot = LoadPhoto();
            string note = FishLog.Note(one);
            Words("내가 적은 한 줄", 34, 1122f, 50f, TextSoft, TextAnchor.MiddleLeft, Side + 10f);
            RectTransform box = NewRect("Note", body);
            TopRow(box, 1178f, 224f, Side + 6f);
            box.offsetMax = new Vector2(shot ? -322f : -Side - 6f, box.offsetMax.y);
            Image paper = box.gameObject.AddComponent<Image>();
            SetSliced(paper, disabledSprite, 2.6f);
            Button edit = box.gameObject.AddComponent<Button>();
            edit.transition = Selectable.Transition.None;
            edit.onClick.AddListener(WriteNote);
            Text t = MakeText("Text", box, 37, TextAnchor.MiddleLeft);
            t.supportRichText = false;
            t.text = note.Length > 0 ? note : "비워 두어도 괜찮아요.";
            if (note.Length == 0) t.color = TextSoft;
            Fill(t.rectTransform);
            t.rectTransform.offsetMin = new Vector2(36f, 16f);
            t.rectTransform.offsetMax = new Vector2(-30f, -12f);
            FitText(t, 24);
            if (shot) Photo();

            Push(note.Length > 0 ? "고쳐 쓰기" : "한 줄 적기", new Vector2(300f, 100f), new Vector2(0f, 1f), new Vector2(Side + 6f, -1434f), buttonSprite).onClick.AddListener(WriteNote);
            Push(shot ? "사진 바꾸기" : "사진 붙이기", new Vector2(300f, 100f), new Vector2(0f, 1f), new Vector2(Side + 320f, -1434f), disabledSprite).onClick.AddListener(PickPhoto);
        }

        private void Line(int i, string name, string text)
        {
            float top = 752f + i * 76f;
            Words(name, 34, top, 56f, TextSoft, TextAnchor.MiddleLeft, Side + 10f);
            Text t = Words(text, 38, top, 56f, TextDark, TextAnchor.MiddleLeft, Side + 10f);
            t.rectTransform.offsetMin = new Vector2(Side + 274f, t.rectTransform.offsetMin.y);
            FitText(t, 24);
            RectTransform r = NewRect("Rule", body);
            TopRow(r, top + 62f, 3f, Side + 6f);
            Image img = r.gameObject.AddComponent<Image>();
            img.color = new Color(0.81f, 0.84f, 0.81f);
            img.raycastTarget = false;
        }

        // 크기를 재는 자. 자의 길이는 물고기마다 알맞게 골라요
        private void Ruler(float cm)
        {
            int whole = Rulers[Rulers.Length - 1];
            foreach (int r in Rulers) if (r >= one.big * 1.05f) { whole = r; break; }
            const float long_ = 860f;
            Put(body, rulerSprite, new Vector2(long_, 46f), new Vector2(0.5f, 1f), new Vector2(0f, -1014f));
            Put(body, pointerSprite, new Vector2(28f, 26f), new Vector2(0.5f, 1f), new Vector2(-long_ * 0.5f + 14f + (long_ - 28f) * Mathf.Clamp01(cm / whole), -990f));
            Words("0", 26, 1058f, 36f, TextSoft, TextAnchor.MiddleLeft, Side + 14f);
            Words(whole + "cm", 26, 1058f, 36f, TextSoft, TextAnchor.MiddleRight, Side + 14f);
        }

        private bool LoadPhoto()
        {
            if (photo != null) Destroy(photo);
            photo = null;
            string path = FishLog.PhotoPath(one);
            if (!File.Exists(path)) return false;
            try
            {
                photo = new Texture2D(2, 2, TextureFormat.RGB24, false);
                if (!photo.LoadImage(File.ReadAllBytes(path))) { Destroy(photo); photo = null; }
            }
            catch (Exception) { photo = null; }
            return photo != null;
        }

        private void Photo()
        {
            RectTransform paper = NewRect("Photo", body);
            paper.sizeDelta = new Vector2(250f, 262f);
            Anchor(paper, new Vector2(1f, 1f), new Vector2(-Side - 2f, -1146f));
            paper.localRotation = Quaternion.Euler(0f, 0f, -3f);
            Image back = paper.gameObject.AddComponent<Image>();
            SetSliced(back, cardSprite, 3f);
            back.raycastTarget = false;
            RawImage shot = NewRect("Picture", paper).gameObject.AddComponent<RawImage>();
            shot.rectTransform.sizeDelta = new Vector2(214f, 214f);
            Anchor(shot.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -18f));
            shot.texture = photo;
            shot.raycastTarget = false;
            float a = photo.width / (float)Mathf.Max(1, photo.height);      // 가운데를 네모나게 잘라 보여 줘요
            shot.uvRect = a > 1f ? new Rect((1f - 1f / a) * 0.5f, 0f, 1f / a, 1f) : new Rect(0f, (1f - a) * 0.5f, 1f, a);
            Put(paper, tapeSprite, new Vector2(112f, 40f), new Vector2(0.5f, 1f), new Vector2(0f, 18f));
        }

        private void WriteNote()
        {
            CatchInfo c = one;
            string had = FishLog.Note(c);
            notes.Open(new NoteUI.Request
            {
                title = KoreanJosa.Fill("{name:과와} 만난 날", c.name),
                note = "이 휴대폰에만 적어 둬요.",
                placeholder = "예: 몽이랑 소리 질렀다.",
                text = had,
                maxLength = FishLog.NoteLength,
                left = had.Length > 0 ? "한 줄 지우기" : "다음에요",
                onLeft = () => { if (had.Length > 0) Keep(c, ""); },
                onSave = text => Keep(c, text),
            });
        }

        private void Keep(CatchInfo c, string text)
        {
            FishLog.SetNote(c, text);
            if (window.root.activeSelf && now == Page.One) Redraw();
        }

        private void PickPhoto()
        {
            CatchInfo c = one;
            string path = PhoneFiles.Temp("mg_fish_pick.jpg");
            PhoneFiles.PickPhoto(path, answer =>
            {
                if (answer == PhoneFiles.Answer.Cancelled || this == null) return;
                bool kept = false;
                try { if (answer == PhoneFiles.Answer.Done) kept = FishLog.KeepPhoto(c, PhoneFiles.Shrink(File.ReadAllBytes(path), 640)); }
                catch (Exception e) { Debug.LogWarning("[낚시 수첩] 사진을 가져오지 못했어요: " + e.Message); }
                PhoneFiles.Forget(path);
                if (!kept) messages.Toast("사진을 가져오지 못했어요.\n다른 사진을 골라 주세요.");
                else if (window.root.activeSelf && now == Page.One) Redraw();
            });
        }

        // ---------- 몽이의 귀띔 ----------

        private void DrawHints()
        {
            Title("몽이의 귀띔", "바람이 들려준 이야기래요.");
            List<CatchInfo> hints = CatchBook.Hints(4);
            if (hints.Count == 0)
            {
                Words("이 바다의 친구들을 모두 만났어요.\n이제는 안부만 물으러 가요.", 38, 600f, 160f, TextSoft, TextAnchor.MiddleCenter, Side);
                return;
            }
            for (int i = 0; i < hints.Count; i++)
            {
                RectTransform r = NewRect("Hint", body);
                TopRow(r, 270f + i * 318f, 250f, Side);
                Image back = r.gameObject.AddComponent<Image>();
                SetSliced(back, disabledSprite, 2f);
                back.raycastTarget = false;
                Put(r, mongiSprite, new Vector2(150f, 150f), new Vector2(0f, 0.5f), new Vector2(40f, 4f));
                Put(r, tapeSprite, new Vector2(128f, 44f), new Vector2(i % 2, 1f), new Vector2(i % 2 == 0 ? 70f : -90f, 20f)).rectTransform.localRotation = Quaternion.Euler(0f, 0f, i % 2 == 0 ? 6f : -5f);
                Text t = MakeText("Text", r, 41, TextAnchor.MiddleLeft);
                t.text = "\"" + hints[i].hint + "\"";
                Fill(t.rectTransform);
                t.rectTransform.offsetMin = new Vector2(222f, 20f);
                t.rectTransform.offsetMax = new Vector2(-36f, -16f);
                FitText(t, 26);
            }
        }

        // ---------- 도구 ----------

        private void Blot(RectTransform parent, int i, Vector2 size, Vector2 at)
        {
            if (washes.Length == 0) return;
            i = Mathf.Abs(i);
            Image img = Put(parent, washes[i % washes.Length], size, new Vector2(0.5f, 1f), at);
            img.preserveAspect = false;
            img.color = Wash[i % Wash.Length];
        }

        private void Fish(RectTransform parent, CatchInfo c, bool glow, Vector2 size, Vector2 at)
        {
            Image img = Put(parent, PictureOf(c), size, new Vector2(0.5f, 1f), at);
            if (glow) img.color = new Color(1f, 0.84f, 0.64f);       // 노을빛 친구를 만났어요
        }

        private static Image Put(RectTransform parent, Sprite s, Vector2 size, Vector2 corner, Vector2 at)
        {
            Image img = NewRect("Picture", parent).gameObject.AddComponent<Image>();
            img.sprite = s;
            img.enabled = s != null;
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.rectTransform.sizeDelta = size;
            Anchor(img.rectTransform, corner, at);
            return img;
        }

        private Text Words(string text, int size, float top, float height, Color color, TextAnchor align, float side)
        {
            Text t = MakeText("Text", body, size, align);
            t.text = text;
            t.color = color;
            TopRow(t.rectTransform, top, height, side);
            return t;
        }

        private Button Push(string label, Vector2 size, Vector2 corner, Vector2 at, Sprite sprite)
        {
            Button b = MakeButton("Button", body, label, sprite, null, size);
            SetSliced(b.GetComponent<Image>(), sprite, 2f);
            Text t = b.GetComponentInChildren<Text>();
            FontLook.Size(t, 36);
            FitText(t, 24);
            Anchor(b.GetComponent<RectTransform>(), corner, at);
            return b;
        }

        protected override void Build(RectTransform canvas)
        {
            window = MakeWindow(canvas, "", Height, Close);
            RectTransform p = window.panel;
            p.offsetMin = new Vector2((1080f - Width) * 0.5f, p.offsetMin.y);
            p.offsetMax = new Vector2(-(1080f - Width) * 0.5f, p.offsetMax.y);
            p.GetComponent<Image>().color = Color.clear;        // 누르는 것만 막고, 그림은 수첩이 대신해요
            window.title.gameObject.SetActive(false);
            RectTransform cover = NewRect("Book", p);           // 그림의 둘레에는 그림자와 책갈피 자리가 있어요
            Fill(cover);
            cover.offsetMin = new Vector2(-40f, -40f);
            cover.offsetMax = new Vector2(40f, 40f);
            cover.SetAsFirstSibling();
            Image book = cover.gameObject.AddComponent<Image>();
            book.sprite = bookSprite;
            book.raycastTarget = false;

            string[] names = { "만난 친구", "몽이의 귀띔" };
            for (int i = 0; i < tabs.Length; i++)
            {
                Page to = i == 0 ? Page.List : Page.Hints;
                Button b = MakeButton("Tab_" + i, p, names[i], disabledSprite, null, new Vector2(312f, 100f));
                Anchor(b.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(Side - 6f + i * 328f, 70f));
                b.transition = Selectable.Transition.None;
                FontLook.Size(b.GetComponentInChildren<Text>(), 37);
                b.onClick.AddListener(() => Turn(to));
                tabs[i] = b.GetComponent<Image>();
            }
            RectTransform x = (RectTransform)p.Find("Close");
            Anchor(x, new Vector2(1f, 0f), new Vector2(-62f, 66f));
            x.SetAsLastSibling();
        }
    }
}
