using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MindGarden
{
    // 캐릭터 꾸미기 화면
    //  - 작은 옷방에서 내 캐릭터를 크게 보여 줘요. 손가락으로 밀면 빙글 돌고, 위아래로 밀면 보는 높이가 바뀌어요.
    //  - 가진 것은 누르면 바로 바뀌고, 없는 것은 먼저 입어 본 다음 살 수 있어요. 입은 것을 한 번 더 누르면 벗어요.
    //  - 여러 부위를 섞어 입어 볼 수 있어요. [모두 사기]는 무엇을 사는지 먼저 보여 주고, 하나씩 뺄 수도 있어요.
    //  - 마음에 든 모습은 네 칸까지 담아 둬요. 작은 사진은 이 휴대폰에만 있고, 없으면 물건 그림으로 보여 줘요.
    //  - 위에서 [나]와 [몽이]를 바꿔 가며 꾸며요. 몽이는 모든 부위를 벗을 수 있고, 처음 모습으로 되돌릴 수 있어요.
    //  - 사지 않고 나가면 원래 모습으로 돌아가요. 한 번 산 것은 사라지지 않아요.
    public class AvatarUI : GardenUIBase
    {
        [Header("연결")]
        [SerializeField] private ShopKeeper keeper;
        [SerializeField] private PlayerMover3D mover;
        [SerializeField] private PortraitCameraRig rig;
        [SerializeField] private Camera cam;
        [SerializeField] private HomeUI home;
        [Tooltip("옷방. 꾸미는 동안에만 켜요")]
        [SerializeField] private GameObject stage;
        [Tooltip("옷방에 서 있는 캐릭터")]
        [SerializeField] private AvatarLook doll;
        [Tooltip("옷방에서 구경하는 몽이. [몽이]를 고르면 가운데로 와요")]
        [SerializeField] private MongiLook mongiDoll;
        [Tooltip("햇빛. 옷방에서는 얼굴이 환하게 앞쪽에서 비춰요")]
        [SerializeField] private Light sun;
        [SerializeField] private Sprite sunSprite;

        private static readonly AvatarSlot[] Slots =
        {
            AvatarSlot.Top, AvatarSlot.Hair, AvatarSlot.HairColor, AvatarSlot.Hat, AvatarSlot.Face, AvatarSlot.Hand, AvatarSlot.Skin,
        };
        private static readonly string[] SlotNames = { "옷", "머리", "머리색", "모자", "얼굴", "손", "피부" };
        private static readonly Color Background = new Color(0.76f, 0.84f, 0.78f);
        private const float TopTilt = 22f;          // 머리와 모자는 조금 위에서 봐요 (도). 나머지는 정면
        private const float DollYaw = 135f;         // 카메라를 마주 보는 방향

        private static readonly string[] MongiNames = { "머리", "얼굴", "목", "옷", "등", "손" };
        private const float PanelHeight = 900f, LowRow = 118f;
        private const int LookLayer = 30;       // 작은 사진을 찍는 한 프레임만 써요

        // 부위 하나: 위의 단추와 물건 목록
        private class Tab
        {
            public AvatarSlot slot;
            public MongiSlot mongi;
            public string name;
            public Image back;
            public Text label;
            public RectTransform page;
            public readonly List<ItemCard> cards = new List<ItemCard>();
        }

        private readonly Tab[][] all = { new Tab[Slots.Length], new Tab[PlayerShop.MongiSlots.Length] };      // 0 나, 1 몽이
        private readonly GameObject[] tabRows = new GameObject[2];
        private readonly Image[] whoBacks = new Image[2];
        private int who;
        private Spin spin;
        private RectTransform low;
        private readonly GameObject[] rows = new GameObject[3];        // 맨 아래 단추 줄: 0 입어 보는 중, 1 나, 2 몽이
        private GameObject infoBox, tryBox;
        private Text tryTitle, tryLine;

        // 아직 사지 않고 입어 보는 것 (부위 번호 → 물건). 나와 몽이를 따로 기억해요
        private readonly Dictionary<int, ShopItem>[] tries = { new Dictionary<int, ShopItem>(), new Dictionary<int, ShopItem>() };

        // 모두 사기, 담아 둔 모습, 나갈 때 물어보기
        private Window buy, looks, ask;
        private RectTransform buyPage, looksPage;
        private ScrollRect buyScroll;
        private Text buySum, buyNote, buyYesText;
        private bool replacing, leaveAfter;
        private Camera lookCam;
        private readonly List<Texture2D> pictures = new List<Texture2D>();
        private string mongiBefore;
        private Vector3 mongiSpot;
        private Quaternion mongiTurn;

        private GameObject root;
        private RectTransform panel;
        private ScrollRect scroll;
        private Text title, line, sunText, actText;
        private Button act;
        private int tab;
        private ShopItem focus;         // 방금 누른 것
        private string notice, before;
        private bool open, moving;
        private CameraClearFlags flags;
        private Color background;
        private Quaternion sunBefore;

        protected override int SortingOrder { get { return 25; } }

        /// <summary>꾸미기를 마쳤을 때 (모습이 바뀌었는지)</summary>
        public event Action<bool> Closed;
        /// <summary>몽이의 모습을 바꾸고 나갔을 때</summary>
        public event Action MongiDressed;

        private void OnEnable() { Sunshine.Changed += Refresh; }

        private void OnDisable()
        {
            Sunshine.Changed -= Refresh;
            if (open) Restore();
            moving = false;
        }

        // ---------- 열고 닫기 ----------

        /// <summary>옷방이 열려 있는지</summary>
        public bool IsOpen { get { return open; } }

        public void Open()
        {
            if (!open && !moving) StartCoroutine(Enter());
        }

        private IEnumerator Enter()
        {
            moving = true;
            mover.InputLocked = true;
            yield return home.Fade(1f, 0.25f);

            open = true;
            tries[0].Clear();
            tries[1].Clear();
            before = Outfit();
            mongiBefore = keeper.Shop.MongiOutfit;
            mongiSpot = mongiDoll.transform.localPosition;
            mongiTurn = mongiDoll.transform.localRotation;
            ShowOthers(false);
            flags = cam.clearFlags;
            background = cam.backgroundColor;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Background;
            sunBefore = sun.transform.rotation;
            sun.transform.rotation = Quaternion.LookRotation(new Vector3(-0.28f, -0.65f, 0.78f), Vector3.up);
            stage.SetActive(true);
            root.SetActive(true);
            Canvas.ForceUpdateCanvases();
            SelectWho(0);
            yield return null;      // 새 화면이 한 번 그려진 다음에 밝아져요

            yield return home.Fade(0f, 0.35f);
            moving = false;
        }

        // 입어 보기만 한 모습이 있으면, 담아 둘지 한 번 물어봐요
        private void Close()
        {
            if (!open || moving) return;
            for (int w = 0; w < 2; w++)
            {
                if (tries[w].Count == 0 || PlaceOf(w, LookNow(w)) >= 0) continue;
                if (who != w) SelectWho(w);
                ShowWindow(ask);
                return;
            }
            StartCoroutine(Leave());
        }

        private IEnumerator Leave()
        {
            moving = true;
            yield return home.Fade(1f, 0.25f);
            bool changed = before != Outfit();
            Restore();
            yield return null;
            yield return home.Fade(0f, 0.35f);
            moving = false;
            if (Closed != null) Closed(changed);
            if (!changed && mongiBefore != keeper.Shop.MongiOutfit && MongiDressed != null) MongiDressed();
        }

        private void Restore()
        {
            if (mongiDoll != null)
            {
                mongiDoll.transform.localPosition = mongiSpot;
                mongiDoll.transform.localRotation = mongiTurn;
            }
            if (doll != null) doll.gameObject.SetActive(true);
            tries[0].Clear();
            tries[1].Clear();
            replacing = leaveAfter = false;
            if (lookCam != null) lookCam.enabled = false;
            foreach (Window w in new[] { buy, looks, ask }) if (w != null && w.root != null) w.root.SetActive(false);
            DropPictures();
            open = false;
            focus = null;
            if (root != null) root.SetActive(false);
            if (stage != null) stage.SetActive(false);
            if (cam != null)
            {
                cam.clearFlags = flags;
                cam.backgroundColor = background;
            }
            if (sun != null) sun.transform.rotation = sunBefore;
            if (rig != null) rig.EndPortrait();
            if (mover != null) mover.InputLocked = false;
            ShowOthers(true);
        }

        // 지금 입은 것을 한 줄로 (바뀌었는지 견주는 데만 써요)
        private string Outfit()
        {
            string s = "";
            foreach (AvatarSlot slot in Slots)
            {
                ShopItem item = keeper.Shop.GetEquipped(slot);
                s += (item != null ? item.id : "-") + "/";
            }
            return s;
        }

        // ---------- 고르기 ----------

        private bool IsMongi { get { return who == 1; } }
        private Tab Now { get { return all[who][tab]; } }
        private ShopItem On(Tab t) { return IsMongi ? keeper.Shop.GetMongi(t.mongi) : keeper.Shop.GetEquipped(t.slot); }
        private static int SlotOf(ShopItem item) { return item.kind == ShopItemKind.Mongi ? (int)item.mongiSlot : (int)item.slot; }
        private int SlotOf(Tab t) { return IsMongi ? (int)t.mongi : (int)t.slot; }
        private ShopItem Trying(int w, int slot)
        {
            ShopItem item;
            return tries[w].TryGetValue(slot, out item) ? item : null;
        }
        private bool IsTrying(ShopItem item) { return Trying(who, SlotOf(item)) == item; }
        private bool Wearing(ShopItem item) { return IsMongi ? keeper.Shop.IsMongiOn(item) : keeper.Shop.IsEquipped(item); }
        private void Wear(ShopItem item) { if (IsMongi) keeper.DressMongi(item); else keeper.Wear(item); }

        // 나와 몽이를 바꿔요. 고른 쪽이 가운데에 서요
        private void SelectWho(int next)
        {
            who = next;
            doll.gameObject.SetActive(!IsMongi);
            mongiDoll.transform.localPosition = IsMongi ? doll.transform.localPosition : mongiSpot;
            mongiDoll.transform.localRotation = mongiTurn;
            spin.target = IsMongi ? mongiDoll.transform : doll.transform;
            for (int i = 0; i < 2; i++)
            {
                tabRows[i].SetActive(i == who);
                SetSliced(whoBacks[i], i == who ? buttonSprite : disabledSprite, 2f);
                foreach (Tab t in all[i]) t.page.gameObject.SetActive(false);
            }
            SelectTab(0);
        }

        private void SelectTab(int index)
        {
            tab = index;
            focus = Trying(who, SlotOf(Now)) ?? On(Now);
            notice = null;
            Tab[] mine = all[who];
            for (int i = 0; i < mine.Length; i++) mine[i].page.gameObject.SetActive(i == tab);
            scroll.StopMovement();
            scroll.content = mine[tab].page;
            mine[tab].page.anchoredPosition = Vector2.zero;
            // 등에 메는 것은 뒷모습부터 보여 줘요
            spin.target.localRotation = Quaternion.Euler(0f, DollYaw + (IsMongi && Now.mongi == MongiSlot.Back ? 155f : 0f), 0f);
            Refresh();
            Frame();
        }

        // 옷과 손은 온몸을, 나머지는 얼굴을 가까이 보여 줘요
        private void Frame()
        {
            Vector3[] c = new Vector3[4];
            panel.GetWorldCorners(c);
            float bottom = Mathf.Clamp01(c[1].y / Mathf.Max(1f, Screen.height));      // 아래 창이 가린 만큼
            float middle = Mathf.Lerp(bottom, 1f, 0.46f);
            // 짧은 화면에서도 머리부터 발까지 들어오게 거리를 맞춰요
            float room = Mathf.Max(0.3f, 1f - bottom - 0.10f);
            if (IsMongi)
            {
                MongiSlot m = Now.mongi;
                float height = m == MongiSlot.Face ? 0.33f : m == MongiSlot.Hat ? 0.36f : m == MongiSlot.Hand ? 0.31f : 0.25f;
                float size = m == MongiSlot.Face ? 0.42f : m == MongiSlot.Hat ? 0.56f : m == MongiSlot.Hand ? 0.78f : 0.62f;
                if (m == MongiSlot.Hat) rig.Portrait(mongiDoll.transform.position, height, size / room, middle, TopTilt);
                else rig.Portrait(mongiDoll.transform.position, height, size / room, middle);
                return;
            }
            AvatarSlot slot = Now.slot;
            bool whole = slot == AvatarSlot.Top || slot == AvatarSlot.Hand;
            float tall = whole ? 0.98f : slot == AvatarSlot.Hat ? 0.80f : 0.62f;        // 모자는 챙이 넓어서 조금 멀리서
            float at = whole ? 0.42f : slot == AvatarSlot.Hat ? 0.64f : 0.60f;
            bool top = slot == AvatarSlot.Hair || slot == AvatarSlot.HairColor || slot == AvatarSlot.Hat;
            if (top) rig.Portrait(doll.transform.position, at, tall / room, middle, TopTilt);
            else rig.Portrait(doll.transform.position, at, tall / room, middle);
        }

        // 가진 것은 바로 입고, 없는 것은 입어 봐요. 입은 것을 한 번 더 누르면 벗어요
        private void OnCard(ShopItem item)
        {
            int slot = SlotOf(item);
            bool again = focus == item;
            notice = null;
            focus = item;
            if (!keeper.Shop.IsOwned(item.id))
            {
                if (again && IsTrying(item)) { tries[who].Remove(slot); focus = On(Now); }
                else { tries[who][slot] = item; AudioManager.Play(SfxId.Equip); }
            }
            else
            {
                bool covered = tries[who].Remove(slot);         // 가진 것을 고르면 입어 보던 것은 벗어요
                if (!Wearing(item)) Wear(item);
                else if (again && !covered && !Must(item)) TakeOff(item);
            }
            Refresh();
        }

        private bool Must(ShopItem item) { return !IsMongi && PlayerShop.IsRequired(item.slot); }
        private void TakeOff(ShopItem item) { if (IsMongi) keeper.UndressMongi(item.mongiSlot); else keeper.TakeOff(item.slot); }

        private void OnAct()
        {
            if (focus == null || !keeper.Shop.IsOwned(focus.id)) return;
            notice = null;
            if (!Wearing(focus)) Wear(focus); else if (!Must(focus)) TakeOff(focus);
            Refresh();
        }

        private void DropTries()
        {
            tries[who].Clear();
            focus = On(Now);
            notice = "입어 본 것을 모두 벗었어요.";
            AudioManager.Play(SfxId.Equip);
            Refresh();
        }

        private void OnShuffle()
        {
            keeper.ShuffleMongi();
            focus = On(Now);
            notice = "가진 것 중에서 골라 입었어요.";
            Refresh();
        }

        private void OnFirst()
        {
            keeper.ResetMongi();
            focus = On(Now);
            notice = "처음 만난 날의 몽이예요.";
            Refresh();
        }

        private void Refresh()
        {
            if (!open) return;
            PlayerShop shop = keeper.Shop;
            Tab now = Now;
            sunText.text = Sunshine.Amount.ToString("N0");
            for (int i = 0; i < all[who].Length; i++) SetSliced(all[who][i].back, i == tab ? buttonSprite : disabledSprite, 2.6f);

            for (int i = 0; i < all[who].Length; i++)
            {
                Tab t = all[who][i];
                t.label.text = t.name + (Trying(who, SlotOf(t)) != null ? " •" : "");
            }
            ShopItem shown = Trying(who, SlotOf(now)) ?? On(now);
            foreach (ItemCard c in now.cards)
            {
                bool owned = shop.IsOwned(c.item.id), on = c.item == shown;
                SetCardLine(c, on ? (owned ? "지금 모습" : "입어 보는 중") : owned ? "가지고 있어요" : c.item.price.ToString(), !owned && !on);
                SetSliced(c.back, on ? buttonSprite : disabledSprite, 2.2f);
            }

            // 아직 사지 않은 것은 옷방에서만 입혀 봐요
            doll.Show(k => Trying(0, (int)k) ?? shop.GetEquipped(k));
            mongiDoll.Show(k => Trying(1, (int)k) ?? shop.GetMongi(k));

            int count = tries[who].Count;
            bool trying = count > 0;
            infoBox.SetActive(!trying);
            tryBox.SetActive(trying);
            rows[0].SetActive(trying);
            rows[1].SetActive(!trying && !IsMongi);
            rows[2].SetActive(!trying && IsMongi);
            tryTitle.text = "입어 보는 중 " + count + "가지";
            tryLine.text = notice != null ? notice : "모두 햇살 " + Cost(tries[who].Values);

            bool wearing = focus != null && Wearing(focus), must = focus != null && Must(focus);
            title.text = focus != null ? focus.displayName : now.name;
            line.text = notice != null ? notice
                : focus == null ? "마음에 드는 것을 골라 보세요."
                : wearing ? (must ? "지금 모습이에요.\n위아래, 좌우로 밀어서 돌려 봐요." : "지금 모습이에요.\n한 번 더 누르면 벗어요.") : "가지고 있어요.";
            act.gameObject.SetActive(focus != null && !(wearing && must));
            actText.text = wearing ? "벗기" : "입기";
        }

        private static int Cost(IEnumerable<ShopItem> items)
        {
            int sum = 0;
            foreach (ShopItem i in items) sum += i.price;
            return sum;
        }

        // ---------- 모두 사기 ----------

        private void OpenBuy()
        {
            if (tries[who].Count == 0) return;
            DrawBuy();
            ShowWindow(buy);
        }

        private void DrawBuy()
        {
            Clear(ref buyPage);
            buyPage = Page(buyScroll);
            float y = 0f;
            List<ShopItem> list = new List<ShopItem>(tries[who].Values);
            list.Sort((a, b) => SlotOf(a).CompareTo(SlotOf(b)));
            foreach (ShopItem one in list)
            {
                ShopItem item = one;
                RectTransform card = NewRect("Item", buyPage);
                TopRow(card, y, 162f, 0f);
                SetSliced(card.gameObject.AddComponent<Image>(), disabledSprite, 1.9f);
                Put(card, item.icon, new Vector2(140f, 126f), new Vector2(0f, 0.5f), new Vector2(24f, 3f));
                Side(Words(card, item.displayName, 39, 24f, 58f, TextAnchor.MiddleLeft, TextDark), 190f, 220f);
                Put(card, sunSprite, new Vector2(44f, 44f), new Vector2(0f, 1f), new Vector2(190f, -92f));
                Side(Words(card, item.price.ToString(), 34, 88f, 52f, TextAnchor.MiddleLeft, TextSoft), 244f, 220f);
                Button no = MakeButton("Drop", card, "빼기", pillSprite, null, new Vector2(164f, 94f));
                SetSliced(no.GetComponent<Image>(), pillSprite, 2.2f);
                FontLook.Size(no.GetComponentInChildren<Text>(), 35);
                Anchor(no.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(-26f, 3f));
                no.onClick.AddListener(() =>
                {
                    tries[who].Remove(SlotOf(item));
                    if (focus == item) focus = On(Now);
                    Refresh();
                    if (tries[who].Count == 0) buy.root.SetActive(false); else DrawBuy();
                });
                y += 176f;
            }
            buyPage.sizeDelta = new Vector2(0f, y);
            int sum = Cost(list), left = Sunshine.Amount - sum;
            buySum.text = "모두 햇살 " + sum.ToString("N0");
            buyNote.text = left >= 0 ? "사고 나면 햇살이 " + left.ToString("N0") + " 남아요." : "햇살이 " + (-left).ToString("N0") + " 더 필요해요. 천천히 모아도 괜찮아요.";
            buyYesText.text = left >= 0 ? "모두 사기" : "담아 두기";
        }

        private void OnBuy()
        {
            List<ShopItem> list = new List<ShopItem>(tries[who].Values);
            if (list.Count == 0) return;
            if (Cost(list) > Sunshine.Amount) { buy.root.SetActive(false); Keep(); return; }      // 모자라면 모습을 담아 둬요
            if (!keeper.TryBuyAll(list)) return;
            tries[who].Clear();
            buy.root.SetActive(false);
            focus = On(Now);
            notice = IsMongi ? "이제 몽이 거예요. 잘 어울려요!" : "이제 내 거예요. 잘 어울려요!";
            Refresh();
        }

        // ---------- 담아 둔 모습 ----------

        // 지금 옷방에 보이는 모습
        private List<EquippedEntry> LookNow(int w)
        {
            List<EquippedEntry> list = new List<EquippedEntry>();
            foreach (Tab t in all[w])
            {
                int slot = w == 1 ? (int)t.mongi : (int)t.slot;
                ShopItem item = Trying(w, slot) ?? (w == 1 ? keeper.Shop.GetMongi(t.mongi) : keeper.Shop.GetEquipped(t.slot));
                if (item != null) list.Add(new EquippedEntry { slot = slot, id = item.id });
            }
            return list;
        }

        // 똑같은 모습이 담겨 있는 칸. 없으면 -1
        private int PlaceOf(int w, List<EquippedEntry> look)
        {
            for (int p = 0; p < PlayerShop.LookPlaces; p++)
            {
                SavedLook l = keeper.Shop.LookAt(w, p);
                if (l != null && l.wear.Count == look.Count && look.TrueForAll(e => l.wear.Exists(x => x.slot == e.slot && x.id == e.id))) return p;
            }
            return -1;
        }

        private int EmptyPlace(int w)
        {
            for (int p = 0; p < PlayerShop.LookPlaces; p++) if (keeper.Shop.LookAt(w, p) == null) return p;
            return -1;
        }

        // 지금 모습을 빈칸에 담아요. 칸이 모두 찼으면 바꿀 칸을 골라요
        private void Keep()
        {
            if (moving) return;
            int same = PlaceOf(who, LookNow(who)), empty = EmptyPlace(who);
            if (same >= 0)
            {
                notice = "모습 " + (same + 1) + "에 이미 담겨 있어요.";
                Refresh();
                if (leaveAfter) { leaveAfter = false; Close(); }
            }
            else if (empty >= 0) StartCoroutine(KeepAt(empty));
            else OpenLooks(true);
        }

        private IEnumerator KeepAt(int place)
        {
            moving = true;
            int w = who;
            keeper.KeepLook(w, place, LookNow(w));
            AudioManager.Play(SfxId.Shutter);
            yield return Picture(w, place);
            moving = false;
            replacing = false;
            notice = "모습 " + (place + 1) + "에 담아 두었어요.";
            Refresh();
            if (leaveAfter)
            {
                leaveAfter = false;
                looks.root.SetActive(false);
                Close();
            }
            else if (looks.root.activeSelf) DrawLooks();
        }

        private void OpenLooks(bool replace)
        {
            replacing = replace;
            DrawLooks();
            ShowWindow(looks);
        }

        private void CloseLooks()
        {
            looks.root.SetActive(false);
            replacing = leaveAfter = false;
            DropPictures();
        }

        private void DrawLooks()
        {
            DropPictures();
            Clear(ref looksPage);
            looksPage = NewRect("Page", looks.panel);
            Fill(looksPage);
            looks.title.text = replacing ? "어느 칸에 담을까요?" : "담아 둔 모습";
            for (int i = 0; i < PlayerShop.LookPlaces; i++)
            {
                int place = i;
                SavedLook l = keeper.Shop.LookAt(who, place);
                Button b = MakeButton("Look_" + i, looksPage, null, disabledSprite, null, new Vector2(450f, 442f));
                SetSliced(b.GetComponent<Image>(), disabledSprite, 1.8f);
                Anchor(b.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2((i % 2 - 0.5f) * 462f, -206f - i / 2 * 458f));
                b.onClick.AddListener(() => OnPlace(place));
                if (l == null)
                {
                    Words(b.transform, "+", 90, 90f, 130f, TextAnchor.MiddleCenter, TextSoft);
                    Words(b.transform, "비어 있어요", 39, 302f, 58f, TextAnchor.MiddleCenter, TextDark);
                    Words(b.transform, "지금 모습을 담아요", 30, 360f, 46f, TextAnchor.MiddleCenter, TextSoft);
                    continue;
                }
                DrawPicture(b.transform, l);
                int lack = 0, cost = 0;
                foreach (EquippedEntry e in l.wear)
                {
                    ShopItem item = keeper.Shop.Catalog_Find(e.id);
                    if (item != null && !keeper.Shop.IsOwned(item.id)) { lack++; cost += item.price; }
                }
                Words(b.transform, "모습 " + (place + 1), 39, 302f, 58f, TextAnchor.MiddleCenter, TextDark);
                Words(b.transform, lack > 0 ? "없는 것 " + lack + "가지 · 햇살 " + cost : "모두 가지고 있어요", 30, 360f, 46f, TextAnchor.MiddleCenter, TextSoft);
                if (replacing) continue;
                Button no = MakeButton("Forget", b.transform, "지우기", pillSprite, null, new Vector2(118f, 66f));
                SetSliced(no.GetComponent<Image>(), pillSprite, 2.8f);
                FontLook.Size(no.GetComponentInChildren<Text>(), 26);
                Anchor(no.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-14f, -14f));
                no.onClick.AddListener(() =>
                {
                    keeper.ForgetLook(who, place);
                    Erase(who, place);
                    DrawLooks();
                });
            }
            Text foot = Words(looksPage, replacing ? "고른 칸의 모습이 지금 모습으로 바뀌어요." : "눌러서 다시 입어 봐요. 없는 것은 입어 보기로 보여요.", 31, 1128f, 50f, TextAnchor.MiddleCenter, TextSoft);
            Side(foot, 60f, 60f);
        }

        private void OnPlace(int place)
        {
            if (moving) return;
            SavedLook l = keeper.Shop.LookAt(who, place);
            if (replacing || l == null) { StartCoroutine(KeepAt(place)); return; }
            tries[who].Clear();
            foreach (ShopItem item in keeper.WearLook(l)) tries[who][SlotOf(item)] = item;
            looks.root.SetActive(false);
            DropPictures();
            focus = Trying(who, SlotOf(Now)) ?? On(Now);
            notice = tries[who].Count > 0 ? null : "담아 둔 모습으로 갈아입었어요.";
            Refresh();
        }

        // ---------- 작은 사진 (이 휴대폰에만 있어요) ----------

        private static string FileOf(int w, int place) { return Path.Combine(Application.persistentDataPath, "look_" + w + "_" + place + ".jpg"); }

        private static void Erase(int w, int place)
        {
            try { if (File.Exists(FileOf(w, place))) File.Delete(FileOf(w, place)); }
            catch (Exception e) { Debug.LogWarning("[꾸미기] 작은 사진을 지우지 못했어요: " + e.Message); }
        }

        // 따로 둔 카메라로 한 프레임만 찍어요. 고른 캐릭터만 비춰서 방과 옆에 선 친구는 나오지 않아요
        private IEnumerator Picture(int w, int place)
        {
            Erase(w, place);
            if (lookCam == null)
            {
                GameObject go = new GameObject("LookCamera");
                go.transform.SetParent(transform, false);
                lookCam = go.AddComponent<Camera>();
                lookCam.enabled = false;
                lookCam.clearFlags = CameraClearFlags.SolidColor;
                lookCam.backgroundColor = Background;
                lookCam.fieldOfView = 25f;
                lookCam.cullingMask = 1 << LookLayer;
            }
            Transform t = w == 1 ? mongiDoll.transform : doll.transform;
            float size = w == 1 ? 0.72f : 1.06f, height = w == 1 ? 0.30f : 0.46f, d = size * 2.255f;
            Vector3 look = t.position + Vector3.up * height, from = look + Quaternion.AngleAxis(-16f, Vector3.up) * t.forward * d + Vector3.up * d * 0.10f;
            lookCam.transform.SetPositionAndRotation(from, Quaternion.LookRotation(look - from, Vector3.up));
            lookCam.nearClipPlane = d - 0.7f;
            lookCam.farClipPlane = d + 0.7f;
            RenderTexture rt = new RenderTexture(360, 320, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            rt.antiAliasing = 4;
            lookCam.targetTexture = rt;
            Transform[] parts = t.GetComponentsInChildren<Transform>(true);
            int[] layers = new int[parts.Length];
            for (int i = 0; i < parts.Length; i++) { layers[i] = parts[i].gameObject.layer; parts[i].gameObject.layer = LookLayer; }
            lookCam.enabled = true;
            yield return new WaitForEndOfFrame();
            for (int i = 0; i < parts.Length; i++) if (parts[i] != null) parts[i].gameObject.layer = layers[i];
            lookCam.enabled = false;
            lookCam.targetTexture = null;
            RenderTexture before = RenderTexture.active;
            RenderTexture.active = rt;
            Texture2D shot = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            shot.ReadPixels(new Rect(0f, 0f, rt.width, rt.height), 0, 0);
            shot.Apply(false);
            RenderTexture.active = before;
            rt.Release();
            Destroy(rt);
            try { File.WriteAllBytes(FileOf(w, place), shot.EncodeToJPG(88)); }
            catch (Exception e) { Debug.LogWarning("[꾸미기] 작은 사진을 남기지 못했어요: " + e.Message); }
            Destroy(shot);
        }

        private void DrawPicture(Transform to, SavedLook l)
        {
            string file = FileOf(l.who, l.place);
            Texture2D t = null;
            try
            {
                if (File.Exists(file))
                {
                    t = new Texture2D(2, 2, TextureFormat.RGB24, false);
                    if (!t.LoadImage(File.ReadAllBytes(file))) { Destroy(t); t = null; }
                }
            }
            catch (Exception) { t = null; }
            if (t != null)
            {
                pictures.Add(t);
                RawImage raw = NewRect("Photo", to).gameObject.AddComponent<RawImage>();
                raw.texture = t;
                raw.raycastTarget = false;
                raw.rectTransform.sizeDelta = new Vector2(306f, 272f);
                Anchor(raw.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -26f));
                return;
            }
            // 휴대폰을 바꿔서 사진이 없으면 물건 그림으로 보여 줘요
            int n = 0;
            foreach (EquippedEntry e in l.wear)
            {
                ShopItem item = keeper.Shop.Catalog_Find(e.id);
                if (item == null || item.icon == null || (item.kind == ShopItemKind.Avatar && (item.slot == AvatarSlot.Skin || item.slot == AvatarSlot.HairColor))) continue;
                Put(to, item.icon, new Vector2(118f, 118f), new Vector2(0.5f, 1f), new Vector2((n % 3 - 1) * 124f, -34f - n / 3 * 128f));
                if (++n == 6) break;
            }
        }

        private void DropPictures()
        {
            foreach (Texture2D t in pictures) if (t != null) Destroy(t);
            pictures.Clear();
        }

        // ---------- 화면 만들기 ----------

        private class Spin : MonoBehaviour, IDragHandler
        {
            public Transform target;
            public PortraitCameraRig rig;

            // 좌우로 밀면 돌고, 위아래로 밀면 보는 높이가 바뀌어요. 비스듬히 밀 때는 많이 움직인 쪽만 따라가요
            public void OnDrag(PointerEventData e)
            {
                float x = Mathf.Abs(e.delta.x), y = Mathf.Abs(e.delta.y);
                if (rig != null && y > x) rig.TiltPortrait(-e.delta.y * 150f / Mathf.Max(1, Screen.height));
                else if (target != null) target.Rotate(0f, -e.delta.x * 360f / Mathf.Max(1, Screen.width), 0f, Space.World);
            }
        }

        protected override void Build(RectTransform canvas)
        {
            RectTransform whole = NewRect("Avatar", canvas);
            Fill(whole);
            root = whole.gameObject;

            // 화면 전체: 밀어서 캐릭터 돌리기 (정원을 눌러 버리지 않게 막는 일도 해요)
            RectTransform touch = NewRect("Spin", whole);
            Fill(touch);
            touch.gameObject.AddComponent<Image>().color = Color.clear;
            spin = touch.gameObject.AddComponent<Spin>();
            spin.target = doll.transform;
            spin.rig = rig;

            Transform safe = Safe;
            safe.SetParent(whole, false);

            Button x = MakeButton("Close", safe, null, null, null, new Vector2(120f, 120f));
            x.GetComponent<Image>().sprite = closeSprite;
            x.GetComponent<Image>().type = Image.Type.Simple;
            Anchor(x.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(Edge, -Edge));
            x.onClick.AddListener(Close);

            RectTransform pill = NewRect("Sunshine", safe);
            pill.sizeDelta = new Vector2(270f, 108f);
            Anchor(pill, new Vector2(1f, 1f), new Vector2(-Edge, -Edge));
            Image bg = pill.gameObject.AddComponent<Image>();
            SetSliced(bg, disabledSprite, 1.9f);
            bg.raycastTarget = false;
            RectTransform icon = NewRect("Icon", pill);
            icon.anchorMin = icon.anchorMax = new Vector2(0f, 0.5f);
            icon.sizeDelta = new Vector2(72f, 72f);
            icon.anchoredPosition = new Vector2(66f, 4f);
            Image si = icon.gameObject.AddComponent<Image>();
            si.sprite = sunSprite;
            si.raycastTarget = false;
            sunText = MakeText("Amount", pill, 42, TextAnchor.MiddleCenter);
            Fill(sunText.rectTransform);
            sunText.rectTransform.offsetMin = new Vector2(104f, 8f);
            sunText.rectTransform.offsetMax = new Vector2(-28f, 0f);

            // 누구를 꾸밀지
            string[] whoNames = { "나", "몽이" };
            for (int i = 0; i < 2; i++)
            {
                int index = i;
                Button b = MakeButton("Who_" + i, safe, whoNames[i], disabledSprite, null, new Vector2(196f, 104f));
                Anchor(b.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-338f - (1 - i) * 208f, -46f));
                b.transition = Selectable.Transition.None;
                FontLook.Size(b.GetComponentInChildren<Text>(), 40);
                b.onClick.AddListener(() => { if (who != index && !moving) SelectWho(index); });
                whoBacks[i] = b.GetComponent<Image>();
            }

            panel = MakePanel("AvatarPanel", PanelHeight);
            low = NewRect("Body", panel);
            Fill(low);
            low.offsetMin = new Vector2(0f, LowRow);
            RectTransform info = NewRect("Info", low), trial = NewRect("Trial", low);
            Fill(info);
            Fill(trial);
            infoBox = info.gameObject;
            tryBox = trial.gameObject;

            scroll = MakeItemList(low, 244f);
            for (int w = 0; w < 2; w++)
            {
                RectTransform row = NewRect(w == 0 ? "Tabs_Me" : "Tabs_Mongi", low);
                Fill(row);
                tabRows[w] = row.gameObject;
                int count = all[w].Length;
                float step = w == 0 ? 128f : 150f;
                for (int i = 0; i < count; i++)
                {
                    int index = i;
                    Tab t = all[w][i] = new Tab { name = w == 0 ? SlotNames[i] : MongiNames[i] };
                    if (w == 0) t.slot = Slots[i]; else t.mongi = PlayerShop.MongiSlots[i];
                    Button b = MakeButton("Tab_" + i, row, t.name, disabledSprite, null, new Vector2(step - 8f, 86f));
                    Anchor(b.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2((i - (count - 1) * 0.5f) * step, -PanelTop));
                    b.transition = Selectable.Transition.None;
                    Text label = b.GetComponentInChildren<Text>();
                    FontLook.Size(label, 34);
                    label.rectTransform.offsetMin = new Vector2(10f, 8f);
                    label.rectTransform.offsetMax = new Vector2(-10f, 0f);
                    FitText(label, 22);
                    b.onClick.AddListener(() => SelectTab(index));
                    t.back = b.GetComponent<Image>();
                    t.label = label;

                    List<ShopItem> items = w == 0 ? keeper.Catalog.GetAvatarItems(t.slot) : keeper.Catalog.GetMongiItems(t.mongi);
                    t.page = MakeItemPage(scroll, items.Count);
                    for (int k = 0; k < items.Count; k++)
                    {
                        ShopItem item = items[k];
                        t.cards.Add(MakeItemCard(t.page, item, k, sunSprite, () => OnCard(item)));
                    }
                }
            }

            title = MakeText("Name", info, 40, TextAnchor.MiddleLeft);
            Row(title.rectTransform, 178f, 58f, 84f);
            title.rectTransform.offsetMax = new Vector2(-460f, title.rectTransform.offsetMax.y);
            FitText(title, 26);
            line = MakeText("Line", info, 30, TextAnchor.UpperLeft);
            Row(line.rectTransform, 84f, 90f, 84f);
            line.rectTransform.offsetMax = new Vector2(-460f, line.rectTransform.offsetMax.y);
            FitText(line, 22);

            act = MakeButton("Act", info, "입기", buttonSprite, null, new Vector2(376f, 126f));
            SetSliced(act.GetComponent<Image>(), buttonSprite, 1.7f);
            Anchor(act.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-72f, 90f));
            actText = act.GetComponentInChildren<Text>();
            FontLook.Size(actText, 38);
            actText.rectTransform.offsetMin = new Vector2(18f, 8f);
            actText.rectTransform.offsetMax = new Vector2(-18f, 0f);
            FitText(actText, 26);
            act.onClick.AddListener(OnAct);

            // 입어 보는 중: 몇 가지인지와 값
            RectTransform bar = NewRect("Bar", trial);
            Row(bar, 66f, 168f, 72f);
            SetSliced(bar.gameObject.AddComponent<Image>(), disabledSprite, 1.9f);
            tryTitle = Words(bar, " ", 39, 20f, 62f, TextAnchor.MiddleLeft, TextDark);
            Side(tryTitle, 38f, 380f);
            tryLine = Words(bar, " ", 34, 84f, 56f, TextAnchor.MiddleLeft, TextSoft);
            Side(tryLine, 38f, 380f);
            Button every = MakeButton("BuyAll", bar, "모두 사기", buttonSprite, null, new Vector2(330f, 120f));
            SetSliced(every.GetComponent<Image>(), buttonSprite, 1.7f);
            Anchor(every.GetComponent<RectTransform>(), new Vector2(1f, 0.5f), new Vector2(-24f, 3f));
            every.onClick.AddListener(OpenBuy);

            rows[0] = LowButtons("Try", new[] { "담아 두기", "담아 둔 모습", "입어 본 것 벗기" }, new UnityEngine.Events.UnityAction[] { Keep, () => OpenLooks(false), DropTries });
            rows[1] = LowButtons("Me", new[] { "지금 모습 담아 두기", "담아 둔 모습" }, new UnityEngine.Events.UnityAction[] { Keep, () => OpenLooks(false) });
            rows[2] = LowButtons("Mongi", new[] { "담아 둔 모습", "알아서 골라 입기", "처음 모습으로" }, new UnityEngine.Events.UnityAction[] { () => OpenLooks(false), OnShuffle, OnFirst });

            root.SetActive(false);
            TrackWindow(root, Close);

            buy = MakeWindow(canvas, "이 모습으로 살까요?", 1130f, () => buy.root.SetActive(false));
            buyScroll = MakeItemList(buy.panel, 390f, 530f);
            buyScroll.horizontal = false;
            buyScroll.vertical = true;
            buyScroll.scrollSensitivity = 40f;
            buySum = Words(buy.panel, " ", 46, 756f, 66f, TextAnchor.MiddleCenter, TextDark);
            buyNote = Words(buy.panel, " ", 33, 826f, 52f, TextAnchor.MiddleCenter, TextSoft);
            Side(buyNote, 60f, 60f);
            Pair(buy.panel, "더 둘러보기", () => buy.root.SetActive(false), "모두 사기", OnBuy, out buyYesText);

            looks = MakeWindow(canvas, "담아 둔 모습", 1240f, CloseLooks);

            ask = MakeWindow(canvas, "입어 본 모습을 담아 둘까요?", 640f, () => ask.root.SetActive(false));
            FitText(ask.title, 30);
            Side(Words(ask.panel, "아직 사지 않은 것은 나가면 벗어요.\n담아 두면 다음에 다시 입어 볼 수 있어요.", 38, 220f, 130f, TextAnchor.MiddleCenter, TextDark), 70f, 70f);
            Text yes;
            Pair(ask.panel, "그냥 나가기", () =>
            {
                ask.root.SetActive(false);
                tries[who].Clear();
                Close();
            }, "담아 두기", () =>
            {
                ask.root.SetActive(false);
                leaveAfter = true;
                Keep();
            }, out yes);
        }

        // 맨 아래 단추 줄
        private GameObject LowButtons(string name, string[] labels, UnityEngine.Events.UnityAction[] acts)
        {
            RectTransform row = NewRect("Row_" + name, panel);
            Row(row, 72f, 100f, 72f);
            for (int i = 0; i < labels.Length; i++)
            {
                Button b = MakeButton("Low_" + i, row, labels[i], disabledSprite, null, Vector2.zero);
                SetSliced(b.GetComponent<Image>(), disabledSprite, 2f);
                RectTransform r = b.GetComponent<RectTransform>();
                r.anchorMin = new Vector2(i / (float)labels.Length, 0f);
                r.anchorMax = new Vector2((i + 1f) / labels.Length, 1f);
                r.offsetMin = new Vector2(i == 0 ? 0f : 6f, 0f);
                r.offsetMax = new Vector2(i == labels.Length - 1 ? 0f : -6f, 0f);
                Text t = b.GetComponentInChildren<Text>();
                FontLook.Size(t, 34);
                t.rectTransform.offsetMin = new Vector2(16f, 8f);
                t.rectTransform.offsetMax = new Vector2(-16f, 0f);
                FitText(t, 22);
                b.onClick.AddListener(acts[i]);
            }
            return row.gameObject;
        }

        private void Pair(RectTransform to, string no, UnityEngine.Events.UnityAction onNo, string yes, UnityEngine.Events.UnityAction onYes, out Text yesText)
        {
            yesText = null;
            for (int i = 0; i < 2; i++)
            {
                Button b = MakeButton(i == 0 ? "No" : "Yes", to, i == 0 ? no : yes, i == 0 ? disabledSprite : buttonSprite, null, new Vector2(410f, 128f));
                SetSliced(b.GetComponent<Image>(), i == 0 ? disabledSprite : buttonSprite, 1.7f);
                Anchor(b.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(i == 0 ? -218f : 218f, 78f));
                b.onClick.AddListener(i == 0 ? onNo : onYes);
                if (i == 1) yesText = b.GetComponentInChildren<Text>();
            }
        }

        private Text Words(Transform parent, string words, int size, float top, float height, TextAnchor at, Color color)
        {
            Text t = MakeText("Text", parent, size, at);
            t.text = words;
            t.color = color;
            TopRow(t.rectTransform, top, height, 20f);
            FitText(t, 20);
            return t;
        }

        private static void Side(Text t, float left, float right)
        {
            t.rectTransform.offsetMin = new Vector2(left, t.rectTransform.offsetMin.y);
            t.rectTransform.offsetMax = new Vector2(-right, t.rectTransform.offsetMax.y);
        }

        private static Image Put(Transform parent, Sprite sprite, Vector2 size, Vector2 corner, Vector2 at)
        {
            Image img = NewRect("Picture", parent).gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.rectTransform.sizeDelta = size;
            Anchor(img.rectTransform, corner, at);
            return img;
        }

        private static void Clear(ref RectTransform page)
        {
            if (page == null) return;
            page.gameObject.SetActive(false);
            Destroy(page.gameObject);
            page = null;
        }

        private static RectTransform Page(ScrollRect scroll)
        {
            RectTransform r = NewRect("Content", scroll.viewport);
            r.anchorMin = new Vector2(0f, 1f);
            r.anchorMax = Vector2.one;
            r.pivot = new Vector2(0.5f, 1f);
            r.sizeDelta = Vector2.zero;
            scroll.content = r;
            return r;
        }
    }
}
