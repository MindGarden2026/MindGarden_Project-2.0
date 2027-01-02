using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 꿈 수첩
    //  - [큰 꿈]: 이루고 싶은 꿈을 고르고, 원할 때 재료를 조금씩 담아요. 남은 양을 막대로 재촉하지 않아요.
    //  - [작은 꿈]: 지내다 보면 이뤄지는 추억. 몽이가 요즘 바라는 것과, 이뤄진 꿈만 보여요. 몇 가지인지는 적지 않아요.
    //  - [이야기]: 지난 이야기와 초원 잔치, 해마다 받은 생일 카드를 다시 봐요.
    //  - 여는 길: 몽이의 부탁 창, 초원의 연못, 찻집, 온실, 선착장, 식당 자리 (누르거나 가까이 가면 나오는 [꿈 수첩]).
    //  - 데크에서 만난 물고기를 알려 주는 작은 칸도 여기서 그려요.
    public class DreamUI : GardenUIBase
    {
        [SerializeField] private GardenPlants plants;
        [SerializeField] private HomeController home;
        [SerializeField] private SeedPickerUI messages;
        [SerializeField] private Sprite bookSprite, sunSprite, flowerSprite, cropSprite, cardSprite;
        [Tooltip("DreamBook.Big과 같은 순서의 몽이 그림")]
        [SerializeField] private Sprite[] drawings = new Sprite[0];
        [Tooltip("연못, 찻집, 온실, 선착장, 식당의 1~3단계 모습")]
        [SerializeField] private Sprite[] pondStages = new Sprite[0], teaStages = new Sprite[0], greenStages = new Sprite[0], pierStages = new Sprite[0], dinerStages = new Sprite[0];

        [SerializeField] private SmallDreamUI small;
        [SerializeField] private FishBookUI fishBook;
        [SerializeField] private Sprite mongiSprite, cakeSprite, tapeSprite;

        private const float Height = 1800f, Width = 1012f, Side = 92f;
        private static readonly Color TitleColor = new Color(0.41f, 0.26f, 0.16f);
        private static readonly Color Green = new Color(0.31f, 0.45f, 0.14f);

        private float listAt;       // 큰 꿈 목록을 넘겨 본 자리

        private enum Page { List, Dream, Pick, Story, Read, Small, One, Card }

        private Window window;
        private RectTransform body;
        private readonly Image[] tabs = new Image[3];
        private SmallInfo one;
        private int cardYear;
        private string readPhoto;
        private Page now;
        private DreamInfo dream;
        private PlantKind picking;
        private string say, readTitle;
        private string[] readText;
        private Texture2D photo;

        private GameObject near;
        private CanvasGroup fishCard;
        private Image fishIcon;
        private Text fishName, fishNote;
        private float fishTime;

        protected override int SortingOrder { get { return 13; } }
        protected override int RestingOrder { get { return 7; } }        // 초원의 단추는 산책 지도 아래에

        private void OnDestroy() { if (photo != null) Destroy(photo); }

        // ---------- 여닫기 ----------

        public void Open() { Turn(Page.List); }

        public void OpenDream(string id)
        {
            dream = DreamBook.Find(id);
            Turn(Page.Dream);
        }

        private void Turn(Page p)
        {
            bool shown = window.root.activeSelf;
            now = p;
            say = null;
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

        private string nearId;

        /// <summary>꿈을 이루는 자리 가까이에서 [꿈 수첩]을 보여 줘요</summary>
        public void ShowNear(string id, bool on)
        {
            if (on) nearId = id;
            else if (nearId == id) nearId = null;
            bool show = nearId != null;
            if (near.activeSelf != show) near.SetActive(show);
        }

        private Sprite[] Stages { get { return dream.id == DreamBook.Tea ? teaStages : dream.id == DreamBook.Green ? greenStages : dream.id == DreamBook.Pier ? pierStages : dream.id == DreamBook.Diner ? dinerStages : pondStages; } }

        // ---------- 그리기 ----------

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
            int tab = now == Page.Story || now == Page.Read || now == Page.Card ? 2 : now == Page.Small || now == Page.One ? 1 : 0;
            for (int i = 0; i < tabs.Length; i++) SetSliced(tabs[i], i == tab ? buttonSprite : disabledSprite, 2.2f);
            switch (now)
            {
                case Page.List: DrawList(); break;
                case Page.Dream: DrawDream(); break;
                case Page.Pick: DrawPick(); break;
                case Page.Story: DrawStories(); break;
                case Page.Read: DrawRead(); break;
                case Page.Small: DrawSmall(); break;
                case Page.One: DrawOne(); break;
                case Page.Card: DrawCard(); break;
            }
        }

        private void DrawList()
        {
            Words("우리의 꿈", 62, 84f, 88f, TitleColor, TextAnchor.MiddleLeft, 260f);
            Words("하나씩, 천천히. 안 해도 괜찮아요.", 34, 174f, 52f, TextSoft, TextAnchor.MiddleLeft);
            float[] turns = { 2.5f, -2f, 1.6f, -1.8f };
            const float step = 345f;
            ScrollRect scroll = MakeItemList(body, 196f, Height - 196f - 232f);      // 위아래로 넘겨 봐요
            RectTransform all = body, view = scroll.viewport;
            view.offsetMin = new Vector2(0f, view.offsetMin.y);
            view.offsetMax = new Vector2(0f, view.offsetMax.y);
            scroll.horizontal = false;
            scroll.vertical = true;
            RectTransform page = NewRect("Content", view);
            page.anchorMin = new Vector2(0f, 1f);
            page.anchorMax = Vector2.one;
            page.pivot = new Vector2(0.5f, 1f);
            page.sizeDelta = new Vector2(0f, DreamBook.Big.Length * step + 24f);
            page.anchoredPosition = new Vector2(0f, listAt);
            scroll.content = page;
            scroll.onValueChanged.AddListener(v => listAt = Mathf.Max(0f, page.anchoredPosition.y));
            body = page;
            for (int i = 0; i < DreamBook.Big.Length; i++)
            {
                DreamInfo d = DreamBook.Big[i];
                float top = 16f + i * step;
                Image pic = Picture(drawings[i], new Vector2(400f, 323f), new Vector2(Side - 16f, -top));
                pic.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -turns[i % turns.Length]);
                const float left = Side + 430f;
                Left(Words(d.name, 46, top + 30f, 66f, TextDark, TextAnchor.MiddleLeft), left);
                Left(Words(d.about, 33, top + 98f, 106f, TextSoft, TextAnchor.UpperLeft), left);
                string state = !d.ready ? "아직은 그림만 있어요" : MongiDreams.Done(d) ? "이룬 꿈 보기" : MongiDreams.Started(d) ? "돌보는 중" : "골라 보기";
                if (!d.ready)
                {
                    Left(Words(state, 31, top + 214f, 60f, TextSoft, TextAnchor.MiddleLeft), left);
                    continue;
                }
                Button b = Push(state, new Vector2(300f, 92f), new Vector2(0f, 1f), new Vector2(left, -top - 212f), MongiDreams.Started(d) ? buttonSprite : disabledSprite, 34);
                b.onClick.AddListener(() => OpenDream(d.id));
                Button whole = pic.gameObject.AddComponent<Button>();       // 그림을 눌러도 열려요
                whole.transition = Selectable.Transition.None;
                pic.raycastTarget = true;
                whole.onClick.AddListener(() => OpenDream(d.id));
            }
            body = all;
        }

        private void DrawDream()
        {
            BackTo(Page.List);
            int index = Array.IndexOf(DreamBook.Big, dream);
            if (MongiDreams.Done(dream)) { DrawDone(); return; }
            Middle(Picture(drawings[index], new Vector2(446f, 361f), Vector2.zero), 62f, 1.5f);
            Words(dream.name, 56, 428f, 78f, TitleColor, TextAnchor.MiddleCenter);
            DreamStep step = MongiDreams.Step(dream);
            DreamSave s = MongiDreams.Of(dream.id);
            Text t = Words(say ?? step.now, 35, 508f, 56f, TextSoft, TextAnchor.MiddleCenter);
            FitText(t, 24);

            if (MongiDreams.Full(dream)) { DrawFull(step); return; }
            float top = 588f;
            if (step.sun > 0) Need(ref top, sunSprite, "햇살", s.sun, step.sun, Mathf.Min(10, step.sun - s.sun) + " 담기", GiveSun);
            if (step.flower > 0) Need(ref top, flowerSprite, "아무 꽃", s.flower, step.flower, "꽃 고르기", () => Choose(PlantKind.Flower));
            if (step.crop > 0) Need(ref top, cropSprite, "채소나 열매", s.crop, step.crop, "골라 담기", () => Choose(PlantKind.Crop));
            Words("천천히 담아도 돼요. 담은 것은 그대로 있어요.", 33, top + 4f, 54f, TextSoft, TextAnchor.MiddleCenter);
            if (s.stage < Stages.Length)
            {
                float space = 1610f - top - 70f;
                float k = Mathf.Min(1f, (space - 60f) / 388f);
                Middle(Picture(Stages[s.stage], new Vector2(526f, 388f) * k, Vector2.zero), top + 74f, -1.5f);
                Words("다음에 생길 " + step.name, 32, top + 74f + 388f * k, 50f, TextSoft, TextAnchor.MiddleCenter);
            }
        }

        private void Need(ref float top, Sprite icon, string name, int have, int need, string label, UnityEngine.Events.UnityAction act)
        {
            RectTransform card = NewRect("Need", body);
            TopRow(card, top, 204f, Side);
            top += 222f;
            SetSliced(card.gameObject.AddComponent<Image>(), disabledSprite, 1.8f);
            Image img = NewRect("Icon", card).gameObject.AddComponent<Image>();
            img.sprite = icon;
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.rectTransform.sizeDelta = new Vector2(132f, 132f);
            Anchor(img.rectTransform, new Vector2(0f, 0.5f), new Vector2(44f, 4f));
            bool full = have >= need;
            Text a = MakeText("Name", card, 42, TextAnchor.MiddleLeft), b = MakeText("Have", card, 33, TextAnchor.UpperLeft);
            a.text = name;
            b.text = full ? "모두 담았어요" : have > 0 ? have + " 담았어요\n" + need + "이면 충분해요" : need + "이면 충분해요";
            b.color = full ? Green : TextSoft;
            foreach (Text t in new[] { a, b })
            {
                TopRow(t.rectTransform, t == a ? 22f : 86f, t == a ? 58f : 100f, 0f);
                t.rectTransform.offsetMin = new Vector2(208f, t.rectTransform.offsetMin.y);
                t.rectTransform.offsetMax = new Vector2(full ? -40f : -280f, t.rectTransform.offsetMax.y);
            }
            if (full) return;
            Button go = MakeButton("Give", card, label, buttonSprite, null, new Vector2(236f, 112f));
            SetSliced(go.GetComponent<Image>(), buttonSprite, 2f);
            FontLook.Size(go.GetComponentInChildren<Text>(), 38);
            Anchor(go.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(-30f, 3f));
            go.onClick.AddListener(act);
        }

        private void GiveSun()
        {
            int n = MongiDreams.GiveSun(dream, 10);
            say = n > 0 ? null : "햇살이 모자라요. 천천히 모아도 괜찮아요.";
            if (n > 0) AudioManager.Play(SfxId.Sunshine);
            Redraw();
        }

        private void DrawFull(DreamStep step)
        {
            bool here = MeadowController.Active;
            Words("필요한 것이 모두 모였어요!", 42, 612f, 64f, TextDark, TextAnchor.MiddleCenter);
            Words(here ? "몽이와 함께 돌봐 볼까요?" : dream.place + "에 가면 함께 돌볼 수 있어요.", 35, 678f, 56f, TextSoft, TextAnchor.MiddleCenter);
            Push(here ? "함께 돌보기" : "산책 가기", new Vector2(460f, 132f), new Vector2(0.5f, 1f), new Vector2(0f, -764f), buttonSprite, 44).onClick.AddListener(() =>
            {
                Close();
                if (MeadowController.Active)
                {
                    if (dream.id == DreamBook.Tea) { if (TeaHouse.Instance != null) TeaHouse.Instance.Tend(); }
                    else if (dream.id == DreamBook.Green) { if (GreenHouse.Instance != null) GreenHouse.Instance.Tend(); }
                    else if (dream.id == DreamBook.Diner) { if (SeaDiner.Instance != null) SeaDiner.Instance.Tend(); }
                    else if (dream.id == DreamBook.Pier) { if (PierDream.Instance != null) PierDream.Instance.Tend(); }
                    else if (PondDream.Instance != null) PondDream.Instance.Tend();
                }
                else if (home.Inside) messages.Toast("정원으로 나가면 산책을 갈 수 있어요.");
                else MeadowController.Instance.AskGo();
            });
            int s = MongiDreams.Of(dream.id).stage;
            if (s < Stages.Length)
            {
                Middle(Picture(Stages[s], new Vector2(700f, 516f), Vector2.zero), 950f, -1.5f);
                Words("다음에 생길 " + step.name, 32, 1470f, 50f, TextSoft, TextAnchor.MiddleCenter);
            }
        }

        private void DrawDone()
        {
            Words(dream.name, 56, 196f, 78f, TitleColor, TextAnchor.MiddleCenter);
            string day = MongiDreams.Of(dream.id).day;
            DateTime when;
            if (DateTime.TryParse(day, out when)) Words(when.Year + "년 " + when.Month + "월 " + when.Day + "일에 이룬 꿈", 35, 276f, 56f, TextSoft, TextAnchor.MiddleCenter);

            // 기념사진. 다른 휴대폰으로 옮겨 왔으면 사진 대신 그림을 붙여요
            if (!Photo(dream.id, 380f, 1f, -1.4f) && Stages.Length > 0) Middle(Picture(Stages[Stages.Length - 1], new Vector2(740f, 546f), Vector2.zero), 380f, 1.4f);

            Words(dream.done, 36, 980f, 120f, TextDark, TextAnchor.MiddleCenter);
            Push("그날 이야기 읽기", new Vector2(460f, 124f), new Vector2(0.5f, 1f), new Vector2(0f, -1150f), buttonSprite, 40).onClick.AddListener(() => Read(dream.storyTitle, dream.story, null));
            if (dream.id == DreamBook.Pier && FishLog.Any) Push("낚시 수첩 보기", new Vector2(460f, 124f), new Vector2(0.5f, 1f), new Vector2(0f, -1296f), disabledSprite, 40).onClick.AddListener(() => { Close(); fishBook.Open(); });
        }

        // 이 기기에 남은 기념사진을 붙여요. 없으면 false
        private bool Photo(string id, float top, float size, float turn)
        {
            if (photo != null) Destroy(photo);
            photo = null;
            string path = MongiDreams.PhotoPath(id);
            if (!File.Exists(path)) return false;
            try
            {
                photo = new Texture2D(2, 2, TextureFormat.RGB24, false);
                if (!photo.LoadImage(File.ReadAllBytes(path))) { Destroy(photo); photo = null; }
            }
            catch (Exception) { photo = null; }
            if (photo == null) return false;
            RectTransform paper = NewRect("Photo", body);
            paper.sizeDelta = new Vector2(780f, 548f) * size;
            Anchor(paper, new Vector2(0.5f, 1f), new Vector2(0f, -top));
            paper.localRotation = Quaternion.Euler(0f, 0f, turn);
            SetSliced(paper.gameObject.AddComponent<Image>(), cardSprite, 2.6f);
            RawImage shot = NewRect("Picture", paper).gameObject.AddComponent<RawImage>();
            Fill(shot.rectTransform);
            shot.rectTransform.offsetMin = Vector2.one * 24f * size;
            shot.rectTransform.offsetMax = Vector2.one * -24f * size;
            shot.texture = photo;
            shot.raycastTarget = false;
            return true;
        }

        // ---------- 꽃 고르기 ----------

        private void Choose(PlantKind kind)
        {
            picking = kind;
            Turn(Page.Pick);
        }

        private void DrawPick()
        {
            BackTo(Page.Dream);
            bool flower = picking == PlantKind.Flower;
            DreamStep step = MongiDreams.Step(dream);
            DreamSave s = MongiDreams.Of(dream.id);
            int have = step == null ? 0 : flower ? s.flower : s.crop, need = step == null ? 0 : flower ? step.flower : step.crop;
            Words(flower ? "어떤 꽃을 담을까요?" : "무엇을 담을까요?", 50, 196f, 74f, TitleColor, TextAnchor.MiddleCenter);
            Words(have >= need ? "모두 담았어요. 고마워요!" : have + " 담았어요. " + need + "이면 충분해요.", 35, 272f, 56f, have >= need ? Green : TextSoft, TextAnchor.MiddleCenter);

            List<PlantData> list = new List<PlantData>();
            foreach (PlantData p in plants.Types)
                if (p != null && p.kind == picking && p.IsHarvestable && !p.IsSpecial && plants.Seeds.GetItem(p.harvestItemId) > 0) list.Add(p);
            if (list.Count == 0)
            {
                Words(flower ? "바구니에 꽃이 없어요.\n정원에서 꽃을 거두면 담을 수 있어요." : "바구니가 비어 있어요.\n채소나 열매를 거두면 담을 수 있어요.", 36, 640f, 130f, TextSoft, TextAnchor.MiddleCenter);
                return;
            }
            const int columns = 3;
            const float gap = 16f, wide = (Width - Side * 2f - gap * (columns - 1)) / columns, tall = 262f;
            ScrollRect scroll = MakeItemList(body, 210f, 1230f);
            RectTransform view = scroll.viewport;
            view.offsetMin = new Vector2(Side, view.offsetMin.y);
            view.offsetMax = new Vector2(-Side, view.offsetMax.y);
            scroll.horizontal = false;
            scroll.vertical = true;
            RectTransform page = NewRect("Content", view);
            page.anchorMin = new Vector2(0f, 1f);
            page.anchorMax = Vector2.one;
            page.pivot = new Vector2(0.5f, 1f);
            page.sizeDelta = new Vector2(0f, Mathf.Ceil(list.Count / (float)columns) * (tall + gap));
            page.anchoredPosition = Vector2.zero;
            scroll.content = page;
            for (int i = 0; i < list.Count; i++)
            {
                PlantData p = list[i];
                Button b = MakeButton("Item_" + p.id, page, null, disabledSprite, null, new Vector2(wide, tall));
                SetSliced(b.GetComponent<Image>(), disabledSprite, 2.2f);
                Anchor(b.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(i % columns * (wide + gap), -(i / columns) * (tall + gap)));
                Image icon = NewRect("Icon", b.transform).gameObject.AddComponent<Image>();
                icon.sprite = p.GetHarvestSprite();
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                Row(icon.rectTransform, 84f, 152f, 18f);
                Text t = MakeText("Name", b.transform, 33, TextAnchor.MiddleCenter);
                t.text = p.harvestItemName + " " + plants.Seeds.GetItem(p.harvestItemId);
                Row(t.rectTransform, 32f, 48f, 10f);
                FitText(t, 20);
                b.onClick.AddListener(() =>
                {
                    if (!MongiDreams.GiveItem(dream, p, plants.Seeds)) return;
                    AudioManager.Play(SfxId.Harvest);
                    float at = page.anchoredPosition.y;
                    DreamStep left = MongiDreams.Step(dream);
                    DreamSave save = MongiDreams.Of(dream.id);
                    if (left == null || (picking == PlantKind.Flower ? save.flower >= left.flower : save.crop >= left.crop)) { Turn(Page.Dream); return; }
                    Redraw();
                    ScrollRect again = body.GetComponentInChildren<ScrollRect>();
                    if (again != null) again.content.anchoredPosition = new Vector2(0f, at);
                });
            }
        }

        // ---------- 이야기 ----------

        private void DrawStories()
        {
            Words("우리의 이야기", 62, 84f, 88f, TitleColor, TextAnchor.MiddleLeft, 260f);
            Words("지나온 이야기를 다시 읽어요.", 34, 174f, 52f, TextSoft, TextAnchor.MiddleLeft);
            bool party = !string.IsNullOrEmpty(ProgressStore.Data.partyDay);
            List<int> cards = Birthday.Cards;
            int count = 1 + (party ? 1 : 0) + cards.Count;
            foreach (DreamInfo d in DreamBook.Big) if (MongiDreams.Done(d)) count++;
            RectTransform page = ScrollPage(200f, 1320f, count * 150f);
            float top = 0f;
            StoryRow(page, ref top, DreamBook.FoundTitle, () => Read(DreamBook.FoundTitle, DreamBook.Found, null));
            foreach (DreamInfo d in DreamBook.Big)
            {
                DreamInfo it = d;
                if (MongiDreams.Done(it)) StoryRow(page, ref top, it.storyTitle, () => Read(it.storyTitle, it.story, null));
            }
            if (party) StoryRow(page, ref top, MeadowParty.StoryTitle, () => Read(MeadowParty.StoryTitle, MeadowParty.Story, MeadowParty.PhotoId));
            foreach (int y in cards)
            {
                int year = y;
                StoryRow(page, ref top, year + "년 생일 카드", () => { cardYear = year; Turn(Page.Card); });
            }
        }

        // 책장 안에서 위아래로 넘기는 자리
        private RectTransform ScrollPage(float bottom, float height, float content)
        {
            ScrollRect scroll = MakeItemList(body, bottom, height);
            RectTransform view = scroll.viewport;
            view.offsetMin = new Vector2(Side - 20f, view.offsetMin.y);
            view.offsetMax = new Vector2(-Side + 20f, view.offsetMax.y);
            scroll.horizontal = false;
            scroll.vertical = true;
            RectTransform page = NewRect("Content", view);
            page.anchorMin = new Vector2(0f, 1f);
            page.anchorMax = Vector2.one;
            page.pivot = new Vector2(0.5f, 1f);
            page.sizeDelta = new Vector2(0f, content);
            page.anchoredPosition = Vector2.zero;
            scroll.content = page;
            return page;
        }

        private void StoryRow(RectTransform page, ref float top, string title, UnityEngine.Events.UnityAction open)
        {
            Button b = MakeButton("Story", page, title, disabledSprite, null, new Vector2(Width - Side * 2f, 130f));
            SetSliced(b.GetComponent<Image>(), disabledSprite, 2f);
            Text t = b.GetComponentInChildren<Text>();
            FontLook.Size(t, 40);
            FitText(t, 24);
            Anchor(b.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0f, -top));
            b.onClick.AddListener(open);
            top += 150f;
        }

        // ---------- 생일 카드 ----------

        private void DrawCard()
        {
            BackTo(Page.Story);
            bool shot = Photo(Birthday.PhotoId(cardYear), 1040f, 0.72f, 1.6f);
            Sheet(cakeSprite, new Vector2(700f, 500f), 200f, -1.5f);
            Words(cardYear + "년 생일", 52, 736f, 76f, TitleColor, TextAnchor.MiddleCenter);
            Words("\"태어나 줘서 고마워요.\"", 40, 820f, 62f, TextDark, TextAnchor.MiddleCenter);
            Words(shot ? "그날의 사진" : "몽이가 준 카드예요.", 33, shot ? 966f : 896f, 52f, TextSoft, TextAnchor.MiddleCenter);
        }

        // 몽이 그림 한 장을 테이프로 붙여요
        private void Sheet(Sprite drawing, Vector2 size, float top, float turn)
        {
            RectTransform paper = NewRect("Sheet", body);
            paper.sizeDelta = size;
            Anchor(paper, new Vector2(0.5f, 1f), new Vector2(0f, -top));
            paper.localRotation = Quaternion.Euler(0f, 0f, -turn);
            Image back = paper.gameObject.AddComponent<Image>();
            SetSliced(back, cardSprite, 2.6f);
            back.raycastTarget = false;
            Put(paper, drawing, new Vector2(size.x - 60f, size.y - 56f), new Vector2(0.5f, 0.5f), Vector2.zero);
            Put(paper, tapeSprite, new Vector2(150f, 52f), new Vector2(0.5f, 1f), new Vector2(0f, 22f));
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

        // ---------- 작은 꿈 ----------

        private void DrawSmall()
        {
            Words("작은 꿈", 62, 84f, 88f, TitleColor, TextAnchor.MiddleLeft, 260f);
            Words("지내다 보면 하나씩 이뤄져요.", 34, 174f, 52f, TextSoft, TextAnchor.MiddleLeft);

            RectTransform memo = NewRect("Hopes", body);
            TopRow(memo, 254f, 350f, Side);
            Image back = memo.gameObject.AddComponent<Image>();
            SetSliced(back, cardSprite, 2.6f);
            back.color = new Color(1f, 0.955f, 0.78f);
            back.raycastTarget = false;
            Put(memo, mongiSprite, new Vector2(140f, 140f), new Vector2(0f, 1f), new Vector2(22f, -60f));
            List<SmallInfo> hopes = SmallDreams.Hopes(3);
            for (int i = 0; i < Mathf.Max(2, hopes.Count + 1); i++)
            {
                Text t = MakeText("Hope", memo, i == 0 ? 40 : 37, TextAnchor.MiddleLeft);
                t.text = i == 0 ? "몽이가 요즘 바라는 것" : hopes.Count == 0 ? "그냥 이렇게 같이 있는 거래요." : hopes[i - 1].name;
                t.color = i == 0 ? TextDark : TextSoft;
                TopRow(t.rectTransform, i == 0 ? 26f : 26f + i * 76f, 62f, 0f);
                t.rectTransform.offsetMin = new Vector2(184f, t.rectTransform.offsetMin.y);
                t.rectTransform.offsetMax = new Vector2(-30f, t.rectTransform.offsetMax.y);
                FitText(t, 24);
            }

            List<SmallInfo> kept = SmallDreams.Kept();
            if (kept.Count == 0)
            {
                Words("아직 이뤄진 꿈이 없어요.\n서두르지 않아도 괜찮아요.", 36, 900f, 130f, TextSoft, TextAnchor.MiddleCenter);
                return;
            }
            Words("이뤄진 작은 꿈", 42, 628f, 62f, TextDark, TextAnchor.MiddleLeft);
            const float tall = 436f, wide = 434f;
            RectTransform page = ScrollPage(200f, 900f, Mathf.Ceil(kept.Count / 2f) * tall);
            float[] turns = { 1.6f, -1.4f, -1.2f, 1.8f };
            for (int i = 0; i < kept.Count; i++)
            {
                SmallInfo s = kept[i];
                RectTransform cell = NewRect("Small_" + s.id, page);
                cell.sizeDelta = new Vector2(wide - 14f, tall - 16f);
                Anchor(cell, new Vector2(0f, 1f), new Vector2(i % 2 * wide, -(i / 2) * tall));
                cell.gameObject.AddComponent<Image>().color = Color.clear;
                Button b = cell.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.onClick.AddListener(() => { one = s; Turn(Page.One); });
                RectTransform paper = NewRect("Sheet", cell);
                paper.sizeDelta = new Vector2(370f, 282f);
                Anchor(paper, new Vector2(0.5f, 1f), new Vector2(0f, -10f));
                paper.localRotation = Quaternion.Euler(0f, 0f, turns[i % 4]);
                Image sheet = paper.gameObject.AddComponent<Image>();
                SetSliced(sheet, cardSprite, 3f);
                sheet.raycastTarget = false;
                Put(paper, small.DrawingOf(s), new Vector2(330f, 246f), new Vector2(0.5f, 0.5f), Vector2.zero);
                Text name = MakeText("Name", cell, 34, TextAnchor.MiddleCenter), day = MakeText("Day", cell, 28, TextAnchor.MiddleCenter);
                name.text = s.name;
                day.text = DayText(SmallDreams.DayOf(s), false);
                day.color = TextSoft;
                TopRow(name.rectTransform, 306f, 54f, 0f);
                TopRow(day.rectTransform, 358f, 44f, 0f);
                FitText(name, 20);
            }
        }

        private static string DayText(string day, bool whole)
        {
            DateTime d;
            if (!DateTime.TryParse(day, out d)) return whole ? "예전에 이뤄진 꿈" : "예전에";
            return whole ? d.Year + "년 " + d.Month + "월 " + d.Day + "일에 이뤄진 꿈" : d.Month + "월 " + d.Day + "일";
        }

        private void DrawOne()
        {
            BackTo(Page.Small);
            Sheet(small.DrawingOf(one), new Vector2(740f, 560f), 210f, -1.5f);
            FitText(Words(one.name, 56, 830f, 86f, TitleColor, TextAnchor.MiddleCenter), 32);
            Words(DayText(SmallDreams.DayOf(one), true), 34, 918f, 54f, TextSoft, TextAnchor.MiddleCenter);
            Image m = Picture(mongiSprite, new Vector2(190f, 190f), Vector2.zero);
            Middle(m, 1040f, 0f);
            Words("\"" + one.say + "\"", 44, 1260f, 150f, TextDark, TextAnchor.MiddleCenter);
        }

        private void Read(string title, string[] text, string photoId)
        {
            readPhoto = photoId;
            readTitle = title;
            readText = text;
            Turn(Page.Read);
        }

        private void DrawRead()
        {
            BackTo(Page.Story);
            Words(readTitle, 54, 210f, 80f, TitleColor, TextAnchor.MiddleCenter);
            bool shot = readPhoto != null && Photo(readPhoto, 1060f, 0.72f, -1.4f);
            Text t = Words(string.Join("\n\n", readText), 41, 310f, shot ? 720f : 1170f, TextDark, TextAnchor.MiddleCenter);
            FontLook.Lines(t, 1.2f);
            FitText(t, 28);
        }

        // ---------- 물고기 ----------

        /// <summary>다가온 물고기를 잠깐 알려 줘요</summary>
        public void ShowFish(Sprite icon, string name, bool first)
        {
            ShowNote(icon, KoreanJosa.Fill("{name:이가} 다가왔어요.", name), first ? "도감 [발견]에 담았어요." : "가만히 바라봐요.", first ? 6f : 4f);
        }

        /// <summary>앉아 쉬는 동안 화면 위에 잠깐 보여 주는 칸 (물고기, 찻집)</summary>
        public void ShowNote(Sprite icon, string title, string text, float seconds)
        {
            fishIcon.sprite = icon;
            fishName.text = title;
            fishNote.text = text;
            fishTime = seconds;
            fishCard.gameObject.SetActive(true);
        }

        protected override void Update()
        {
            base.Update();
            if (!fishCard.gameObject.activeSelf) return;
            fishTime -= Time.unscaledDeltaTime;
            if (!WalkRest.Resting) fishTime = Mathf.Min(fishTime, 0f);
            fishCard.alpha = Mathf.MoveTowards(fishCard.alpha, fishTime > 0f ? 1f : 0f, Time.unscaledDeltaTime * 2.5f);
            if (fishTime <= 0f && fishCard.alpha <= 0f) fishCard.gameObject.SetActive(false);
        }

        // ---------- 도구 ----------

        private Text Words(string text, int size, float top, float height, Color color, TextAnchor align, float right = Side)
        {
            Text t = MakeText("Text", body, size, align);
            t.text = text;
            t.color = color;
            TopRow(t.rectTransform, top, height, Side);
            t.rectTransform.offsetMax = new Vector2(-right, t.rectTransform.offsetMax.y);
            return t;
        }

        private static void Left(Text t, float left)
        {
            t.rectTransform.offsetMin = new Vector2(left, t.rectTransform.offsetMin.y);
            t.rectTransform.offsetMax = new Vector2(-66f, t.rectTransform.offsetMax.y);
            FitText(t, 24);
        }

        private Image Picture(Sprite s, Vector2 size, Vector2 at)
        {
            Image img = NewRect("Picture", body).gameObject.AddComponent<Image>();
            img.sprite = s;
            img.raycastTarget = false;
            img.preserveAspect = true;
            img.rectTransform.sizeDelta = size;
            Anchor(img.rectTransform, new Vector2(0f, 1f), at);
            return img;
        }

        private static void Middle(Image img, float top, float turn)
        {
            Anchor(img.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -top));
            img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, turn);
        }

        private Button Push(string label, Vector2 size, Vector2 corner, Vector2 at, Sprite sprite, int font)
        {
            Button b = MakeButton("Button", body, label, sprite, null, size);
            SetSliced(b.GetComponent<Image>(), sprite, 2f);
            Text t = b.GetComponentInChildren<Text>();
            FontLook.Size(t, font);
            FitText(t, 24);
            Anchor(b.GetComponent<RectTransform>(), corner, at);
            return b;
        }

        private void BackTo(Page page)
        {
            Button b = Push("목록", new Vector2(156f, 88f), new Vector2(0f, 1f), new Vector2(Side - 20f, -74f), disabledSprite, 34);
            if (page == Page.Dream || page == Page.Small) b.GetComponentInChildren<Text>().text = "뒤로";
            b.onClick.AddListener(() => Turn(page));
        }

        // ---------- 화면 만들기 ----------

        protected override void Build(RectTransform canvas)
        {
            window = MakeWindow(canvas, "", Height, Close);
            RectTransform p = window.panel;
            p.offsetMin = new Vector2((1080f - Width) * 0.5f, p.offsetMin.y);
            p.offsetMax = new Vector2(-(1080f - Width) * 0.5f, p.offsetMax.y);
            p.GetComponent<Image>().color = Color.clear;        // 누르는 것만 막고, 그림은 책이 대신해요
            window.title.gameObject.SetActive(false);
            RectTransform cover = NewRect("Book", p);           // 그림의 둘레에는 그림자 자리가 조금 있어요
            Fill(cover);
            cover.offsetMin = new Vector2(-40f, -70f);
            cover.offsetMax = new Vector2(40f, 40f);
            cover.SetAsFirstSibling();
            Image book = cover.gameObject.AddComponent<Image>();
            book.sprite = bookSprite;
            book.raycastTarget = false;

            string[] names = { "큰 꿈", "작은 꿈", "이야기" };
            for (int i = 0; i < tabs.Length; i++)
            {
                Page to = i == 0 ? Page.List : i == 1 ? Page.Small : Page.Story;
                Button b = MakeButton("Tab_" + i, p, names[i], disabledSprite, null, new Vector2(226f, 100f));
                Anchor(b.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(Side - 16f + i * 236f, 68f));
                b.transition = Selectable.Transition.None;
                FontLook.Size(b.GetComponentInChildren<Text>(), 38);
                b.onClick.AddListener(() => Turn(to));
                tabs[i] = b.GetComponent<Image>();
            }
            RectTransform x = (RectTransform)p.Find("Close");
            Anchor(x, new Vector2(1f, 0f), new Vector2(-66f, 64f));
            x.SetAsLastSibling();

            // 연못 가까이에서 나오는 단추 ([앉아서 쉬기]와 같은 자리)
            Button open = MakeButton("Near", Safe, "꿈 수첩", buttonSprite, null, new Vector2(340f, 132f));
            Anchor(open.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-Edge, 364f));
            open.onClick.AddListener(() => { if (nearId != null) OpenDream(nearId); });
            near = open.gameObject;
            near.transform.SetAsFirstSibling();
            near.SetActive(false);

            RectTransform card = NewRect("Fish", Safe);
            TopRow(card, 60f, 224f, 60f);
            Image back = card.gameObject.AddComponent<Image>();
            SetSliced(back, disabledSprite, 1.7f);
            back.raycastTarget = false;
            fishIcon = NewRect("Icon", card).gameObject.AddComponent<Image>();
            fishIcon.preserveAspect = true;
            fishIcon.raycastTarget = false;
            fishIcon.rectTransform.sizeDelta = new Vector2(190f, 190f);
            Anchor(fishIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(54f, 4f));
            fishName = MakeText("Name", card, 43, TextAnchor.MiddleLeft);
            fishNote = MakeText("Note", card, 33, TextAnchor.MiddleLeft);
            fishNote.color = TextSoft;
            foreach (Text t in new[] { fishName, fishNote })
            {
                TopRow(t.rectTransform, t == fishName ? 44f : 112f, 62f, 0f);
                t.rectTransform.offsetMin = new Vector2(284f, t.rectTransform.offsetMin.y);
                t.rectTransform.offsetMax = new Vector2(-44f, t.rectTransform.offsetMax.y);
                FitText(t, 24);
            }
            fishCard = card.gameObject.AddComponent<CanvasGroup>();
            fishCard.alpha = 0f;
            fishCard.blocksRaycasts = false;
            card.gameObject.SetActive(false);
        }
    }
}
