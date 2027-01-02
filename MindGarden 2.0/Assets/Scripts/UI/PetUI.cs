using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 반려동물 화면 두 가지
    //  - 데려오기: 종류 → 털 색 → 이름을 고르고 [함께 지내기]. 이름을 누르면 직접 지을 수 있어요. 첫 친구는 무료예요.
    //  - 프로필: 반려동물을 누르면 열려요. 얼마나 친한지 보고 먹이를 줘요.
    // 못 데려와도, 먹이를 안 줘도 아무 일 없어요. 재촉하지 않아요.
    public class PetUI : GardenUIBase
    {
        [SerializeField] private PetKeeper pets;
        [SerializeField] private SeedPickerUI messages;
        [SerializeField] private NoteUI note;        // 이름을 적는 창
        [SerializeField] private Sprite sunSprite;

        // 데려오기
        private Window adopt;
        private Text friends, hint, nameText, adoptText;
        private Button adoptButton;
        private GameObject choices;
        private readonly List<Button> kinds = new List<Button>();
        private readonly List<Text> prices = new List<Text>();
        private readonly List<GameObject> suns = new List<GameObject>();
        private readonly Button[] coats = new Button[3];
        private readonly Image[] coatIcons = new Image[3];
        private readonly Text[] coatNames = new Text[3];
        private int kind, color, nameIndex;
        private string notice;
        private string myName;          // 직접 지은 이름 (없으면 꾸밈말 이름)

        // 프로필
        private Window profile;
        private Image face;
        private Text info, stage, say, feedText;
        private RectTransform bar;
        private Button feedButton;
        private Pet who;

        protected override int SortingOrder { get { return 11; } }

        private PetCatalog Catalog { get { return pets.Catalog; } }
        private PetDefinition Kind { get { return Catalog.pets[kind]; } }

        private void Start()
        {
            if (note == null) note = FindAnyObjectByType<NoteUI>();
        }

        // ---------- 데려오기 ----------

        public void OpenAdopt()
        {
            notice = null;
            myName = null;
            nameIndex = Random.Range(0, Mathf.Max(1, Catalog.adjectives.Length));
            color = 0;
            RefreshAdopt();
            ShowWindow(adopt);
        }

        private void CloseAdopt() { adopt.root.SetActive(false); }

        private void PickKind(int i)
        {
            kind = i;
            color = 0;
            notice = null;
            RefreshAdopt();
        }

        private void PickColor(int i)
        {
            color = i;
            notice = null;
            RefreshAdopt();
        }

        private void NextName(int step)
        {
            int n = Mathf.Max(1, Catalog.adjectives.Length);
            nameIndex = ((nameIndex + step) % n + n) % n;
            myName = null;
            RefreshAdopt();
        }

        private void NameNewPet()
        {
            AskName(myName, s => { myName = PetNames.Clean(s); RefreshAdopt(); });
        }

        private void AskName(string now, System.Action<string> save)
        {
            note.Open(new NoteUI.Request
            {
                title = "이름을 지어 볼까요?",
                note = "이 휴대폰에 저장해요. (" + PetNames.MaxLength + "글자까지)\n구글 계정을 연결했다면 나만 볼 수 있게 서버에도 저장해요.",
                placeholder = "예: 콩이",
                text = now ?? "",
                maxLength = PetNames.MaxLength,
                singleLine = true,
                left = "처음 이름으로",
                onLeft = () => save(null),
                onSave = save
            });
        }

        private void Adopt()
        {
            int cost = pets.CostOf(Kind);
            if (Sunshine.Amount < cost)
            {
                notice = "햇살 " + (cost - Sunshine.Amount) + "만 더 모으면 돼요. 천천히 모아도 괜찮아요.";
                RefreshAdopt();
                return;
            }
            Pet p = pets.TryAdopt(Kind, color, nameIndex, myName);
            if (p == null) return;
            CloseAdopt();
            p.Cheer(Catalog.heartSprite);
            string name = pets.NameOf(p.Entry);
            messages.Toast(name + (KoreanJosa.HasBatchim(name) ? "과" : "와") + " 함께 지내게 됐어요!");
        }

        private void RefreshAdopt()
        {
            bool full = pets.IsFull;
            List<string> names = new List<string>();
            foreach (Pet p in pets.Pets) names.Add(pets.NameOf(p.Entry));
            friends.text = names.Count == 0 ? "아직 함께 지내는 친구가 없어요."
                : "함께 지내는 친구 " + names.Count + "/" + Catalog.maxPets + " · " + string.Join(", ", names);

            for (int i = 0; i < kinds.Count; i++)
            {
                int cost = pets.CostOf(Catalog.pets[i]);
                prices[i].text = full ? "" : cost <= 0 ? "무료" : cost.ToString();
                suns[i].SetActive(!full && cost > 0);
                prices[i].rectTransform.offsetMin = new Vector2(cost > 0 ? 52f : 8f, prices[i].rectTransform.offsetMin.y);
                SetSliced(kinds[i].GetComponent<Image>(), i == kind && !full ? buttonSprite : disabledSprite, 2.2f);
            }

            choices.SetActive(!full);
            hint.text = full ? "지금 있는 친구들과 충분히 즐거워 보여요.\n친구를 눌러 쓰다듬거나 먹이를 줄 수 있어요."
                : notice ?? "이름을 누르면 직접 지을 수 있어요.";
            Place(hint.rectTransform, full);
            if (full) return;

            for (int i = 0; i < coats.Length; i++)
            {
                bool has = i < Kind.CoatCount;
                coats[i].gameObject.SetActive(has);
                if (!has) continue;
                coatIcons[i].sprite = Kind.IconOf(i);
                coatNames[i].text = i < Kind.coatNames.Length ? Kind.coatNames[i] : "";
                SetSliced(coats[i].GetComponent<Image>(), i == color ? buttonSprite : disabledSprite, 2.2f);
            }
            nameText.text = myName ?? Catalog.DisplayName(Kind, nameIndex);
            int price = pets.CostOf(Kind);
            adoptText.text = price <= 0 ? "함께 지내기 · 무료" : "함께 지내기 · 햇살 " + price;
        }

        // 가득 찼을 때는 가운데 크게, 평소에는 버튼 위 한 줄
        private static void Place(RectTransform r, bool full) { Row(r, full ? 300f : 190f, full ? 140f : 36f, 70f); }

        // ---------- 프로필 ----------

        public void OpenProfile(Pet p)
        {
            who = p;
            p.Face(true);
            AudioManager.Play(GardenSounds.VoiceOf(p));
            p.Cheer(Catalog.heartSprite);
            WishNotes.Tell("pet_look");
            RefreshProfile(pets.IsHungry(p.Entry) ? "" : "배가 꺼지면 머리 위에 밥그릇이 떠요.");
            ShowWindow(profile);
        }

        private void CloseProfile()
        {
            profile.root.SetActive(false);
            if (who != null) who.Face(false);
            who = null;
        }

        private void RenamePet()
        {
            Pet p = who;
            if (p == null) return;
            string mine = pets.NameOf(p.Entry), first = Catalog.DisplayName(p.Entry);
            AskName(mine == first ? null : mine, s =>
            {
                pets.Rename(p.Entry, s);
                p.Cheer(Catalog.heartSprite);
                RefreshProfile("좋은 이름이에요!");
            });
        }

        private void Feed()
        {
            if (who == null) return;
            bool best = pets.Closeness(who.Entry) >= 1f;
            int reward;
            if (!pets.Feed(who, out reward)) return;
            RefreshProfile(reward > 0 ? "가장 좋은 친구가 됐어요! 선물로 햇살 " + reward + "을 받았어요."
                : best ? "이미 가장 좋은 친구예요. 간식은 언제든 괜찮아요." : "맛있게 먹었어요!");
        }

        private void RefreshProfile(string message)
        {
            PetEntry e = who.Entry;
            profile.title.text = pets.NameOf(e);
            face.sprite = who.Definition.IconOf(e.color);
            info.text = who.Definition.profileText;
            bar.anchorMax = new Vector2(Mathf.Max(0.04f, pets.Closeness(e)), 1f);
            stage.text = Catalog.StageText(e.affinity);
            say.text = message;
            ShowFeed();
        }

        private void ShowFeed()
        {
            bool hungry = pets.IsHungry(who.Entry);
            if (feedButton.interactable != hungry) feedButton.interactable = hungry;
            feedText.text = !hungry ? "지금은 배불러요" : pets.Closeness(who.Entry) >= 1f ? "간식 주기" : "먹이 주기";
        }

        protected override void Update()
        {
            base.Update();
            if (who != null && profile.root.activeSelf) ShowFeed();     // 창을 열어 둔 사이에 배가 꺼질 수도 있어요
        }

        // ---------- 화면 만들기 ----------

        protected override void Build(RectTransform canvas)
        {
            BuildAdopt(canvas);
            BuildProfile(canvas);
        }

        private void BuildAdopt(RectTransform canvas)
        {
            adopt = MakeWindow(canvas, "함께 지낼 친구", 1130f, CloseAdopt);
            RectTransform p = adopt.panel;
            friends = MakeText("Friends", p, 32, TextAnchor.MiddleCenter);
            TopRow(friends.rectTransform, PanelTop + 82f, 50f, 70f);
            FitText(friends, 22);

            int n = Catalog.pets.Length;
            float step = Mathf.Min(232f, 912f / n);
            for (int i = 0; i < n; i++)
            {
                int index = i;
                PetDefinition def = Catalog.pets[i];
                Button b = Cell("Kind_" + def.id, p, new Vector2(step - 12f, 300f), (i - (n - 1) * 0.5f) * step, PanelTop + 146f, () => PickKind(index));
                Picture(b.transform, 118f, 166f).sprite = def.IconOf(0);
                Text name = MakeText("Name", b.transform, 34, TextAnchor.MiddleCenter);
                name.text = def.displayName;
                Row(name.rectTransform, 70f, 46f, 12f);
                Text price = MakeText("Price", b.transform, 30, TextAnchor.MiddleCenter);
                Row(price.rectTransform, 28f, 42f, 8f);
                RectTransform sun = NewRect("Sun", b.transform);
                sun.anchorMin = sun.anchorMax = new Vector2(0.5f, 0f);
                sun.sizeDelta = new Vector2(38f, 38f);
                sun.anchoredPosition = new Vector2(-26f, 49f);
                Image si = sun.gameObject.AddComponent<Image>();
                si.sprite = sunSprite;
                si.raycastTarget = false;
                kinds.Add(b);
                prices.Add(price);
                suns.Add(sun.gameObject);
            }

            RectTransform box = NewRect("Choices", p);
            Fill(box);
            choices = box.gameObject;
            for (int i = 0; i < coats.Length; i++)
            {
                int index = i;
                Button b = Cell("Coat_" + i, box, new Vector2(288f, 236f), (i - 1) * 304f, PanelTop + 464f, () => PickColor(index));
                coatIcons[i] = Picture(b.transform, 72f, 146f);
                coatNames[i] = MakeText("Name", b.transform, 32, TextAnchor.MiddleCenter);
                Row(coatNames[i].rectTransform, 24f, 46f, 12f);
                FitText(coatNames[i], 24);
                coats[i] = b;
            }

            Button naming = Cell("PetName", box, new Vector2(608f, 92f), 0f, PanelTop + 718f, NameNewPet);
            nameText = MakeText("Name", naming.transform, 42, TextAnchor.MiddleCenter);
            Fill(nameText.rectTransform);
            nameText.rectTransform.offsetMin = new Vector2(24f, 8f);
            nameText.rectTransform.offsetMax = new Vector2(-24f, 0f);
            FitText(nameText, 28);
            Arrow(box, "◀", -1f, () => NextName(-1));
            Arrow(box, "▶", 1f, () => NextName(1));

            adoptButton = MakeButton("Adopt", box, "함께 지내기", buttonSprite, null, new Vector2(620f, 128f));
            SetSliced(adoptButton.GetComponent<Image>(), buttonSprite, 1.7f);
            Anchor(adoptButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 60f));
            adoptText = adoptButton.GetComponentInChildren<Text>();
            FitText(adoptText, 28);
            adoptButton.onClick.AddListener(Adopt);

            hint = MakeText("Note", p, 32, TextAnchor.MiddleCenter);
            FitText(hint, 22);
        }

        private void BuildProfile(RectTransform canvas)
        {
            profile = MakeWindow(canvas, "", 720f, CloseProfile);
            RectTransform p = profile.panel;
            RectTransform f = NewRect("Face", p);
            f.sizeDelta = new Vector2(300f, 300f);
            Anchor(f, new Vector2(0f, 1f), new Vector2(64f, -PanelTop - 92f));
            face = f.gameObject.AddComponent<Image>();
            face.preserveAspect = true;
            face.raycastTarget = false;

            info = Line(p, "Info", 34, 96f, 96f);
            stage = Line(p, "Stage", 34, 272f, 50f);
            say = Line(p, "Say", 30, 330f, 84f);
            say.color = TextSoft;

            // 친한 정도 막대 (숫자는 보여 주지 않아요)
            RectTransform back = NewRect("Bar", p);
            TopRow(back, PanelTop + 210f, 46f, 0f);
            back.offsetMin = new Vector2(392f, back.offsetMin.y);
            back.offsetMax = new Vector2(-80f, back.offsetMax.y);
            SetSliced(back.gameObject.AddComponent<Image>(), disabledSprite, 3.4f);
            RectTransform inner = NewRect("Inner", back);
            Fill(inner);
            inner.offsetMin = new Vector2(8f, 9f);
            inner.offsetMax = new Vector2(-8f, -7f);
            bar = NewRect("Fill", inner);
            bar.anchorMin = Vector2.zero;
            bar.anchorMax = Vector2.one;
            bar.offsetMin = bar.offsetMax = Vector2.zero;
            bar.gameObject.AddComponent<Image>().color = new Color(0.95f, 0.50f, 0.55f);

            feedButton = MakeButton("Feed", p, "먹이 주기", buttonSprite, disabledSprite, new Vector2(500f, 128f));
            Anchor(feedButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(182f, 62f));
            feedText = feedButton.GetComponentInChildren<Text>();
            feedButton.onClick.AddListener(Feed);

            Button rename = MakeButton("Rename", p, "이름 바꾸기", pillSprite, null, new Vector2(346f, 128f));
            Anchor(rename.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(-259f, 62f));
            rename.onClick.AddListener(RenamePet);
        }

        private Text Line(RectTransform p, string name, int size, float top, float height)
        {
            Text t = MakeText(name, p, size, TextAnchor.MiddleLeft);
            TopRow(t.rectTransform, PanelTop + top, height, 0f);
            t.rectTransform.offsetMin = new Vector2(396f, t.rectTransform.offsetMin.y);
            t.rectTransform.offsetMax = new Vector2(-70f, t.rectTransform.offsetMax.y);
            FitText(t, 22);
            return t;
        }

        // 고르는 칸 하나 (top: 패널 위에서 내려온 거리)
        private Button Cell(string name, Transform parent, Vector2 size, float x, float top, UnityEngine.Events.UnityAction act)
        {
            Button b = MakeButton(name, parent, null, disabledSprite, null, size);
            SetSliced(b.GetComponent<Image>(), disabledSprite, 2.2f);
            Anchor(b.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(x, -top));
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(act);
            return b;
        }

        private static Image Picture(Transform parent, float bottom, float height)
        {
            RectTransform r = NewRect("Icon", parent);
            Row(r, bottom, height, 16f);
            Image img = r.gameObject.AddComponent<Image>();
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        private void Arrow(Transform parent, string mark, float side, UnityEngine.Events.UnityAction act)
        {
            Button b = MakeButton(side < 0f ? "Prev" : "Next", parent, mark, disabledSprite, null, new Vector2(112f, 92f));
            SetSliced(b.GetComponent<Image>(), disabledSprite, 2.4f);
            Anchor(b.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(side * 370f, -PanelTop - 718f));
            b.onClick.AddListener(act);
        }
    }
}
