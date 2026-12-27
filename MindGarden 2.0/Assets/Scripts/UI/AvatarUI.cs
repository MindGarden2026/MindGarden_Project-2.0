using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MindGarden
{
    // 캐릭터 꾸미기 화면
    //  - 작은 옷방에서 내 캐릭터를 크게 보여 줘요. 손가락으로 밀면 빙글 돌아요.
    //  - 가진 것은 누르면 바로 바뀌고, 없는 것은 먼저 입어 본 다음 살 수 있어요.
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
        [Tooltip("햇빛. 옷방에서는 얼굴이 환하게 앞쪽에서 비춰요")]
        [SerializeField] private Light sun;
        [SerializeField] private Sprite sunSprite;

        private static readonly AvatarSlot[] Slots =
        {
            AvatarSlot.Top, AvatarSlot.Hair, AvatarSlot.HairColor, AvatarSlot.Hat, AvatarSlot.Face, AvatarSlot.Hand, AvatarSlot.Skin,
        };
        private static readonly string[] SlotNames = { "옷", "머리", "머리색", "모자", "얼굴", "손", "피부" };
        private static readonly Color Background = new Color(0.76f, 0.84f, 0.78f);
        private const float DollYaw = 135f;         // 카메라를 마주 보는 방향

        private readonly List<ItemCard>[] cards = new List<ItemCard>[Slots.Length];
        private readonly RectTransform[] pages = new RectTransform[Slots.Length];
        private readonly Image[] tabs = new Image[Slots.Length];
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
            before = Outfit();
            ShowOthers(false);
            flags = cam.clearFlags;
            background = cam.backgroundColor;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Background;
            sunBefore = sun.transform.rotation;
            sun.transform.rotation = Quaternion.LookRotation(new Vector3(-0.28f, -0.65f, 0.78f), Vector3.up);
            stage.SetActive(true);
            doll.transform.localRotation = Quaternion.Euler(0f, DollYaw, 0f);
            root.SetActive(true);
            Canvas.ForceUpdateCanvases();
            SelectTab(0);
            yield return null;      // 새 화면이 한 번 그려진 다음에 밝아져요

            yield return home.Fade(0f, 0.35f);
            moving = false;
        }

        private void Close()
        {
            if (open && !moving) StartCoroutine(Leave());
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
        }

        private void Restore()
        {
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

        private void SelectTab(int index)
        {
            tab = index;
            focus = keeper.Shop.GetEquipped(Slots[tab]);
            notice = null;
            for (int i = 0; i < pages.Length; i++) pages[i].gameObject.SetActive(i == tab);
            scroll.StopMovement();
            scroll.content = pages[tab];
            pages[tab].anchoredPosition = Vector2.zero;
            Refresh();
            Frame();
        }

        // 옷과 손은 온몸을, 나머지는 얼굴을 가까이 보여 줘요
        private void Frame()
        {
            AvatarSlot slot = Slots[tab];
            bool whole = slot == AvatarSlot.Top || slot == AvatarSlot.Hand;
            Vector3[] c = new Vector3[4];
            panel.GetWorldCorners(c);
            float bottom = Mathf.Clamp01(c[1].y / Mathf.Max(1f, Screen.height));      // 아래 창이 가린 만큼
            float middle = Mathf.Lerp(bottom, 1f, 0.46f);
            // 짧은 화면에서도 머리부터 발까지 들어오게 거리를 맞춰요
            float room = Mathf.Max(0.3f, 1f - bottom - 0.10f);
            float tall = whole ? 0.98f : slot == AvatarSlot.Hat ? 0.80f : 0.62f;        // 모자는 챙이 넓어서 조금 멀리서
            rig.Portrait(doll.transform.position, whole ? 0.42f : slot == AvatarSlot.Hat ? 0.64f : 0.60f, tall / room, middle);
        }

        private void OnCard(ShopItem item)
        {
            focus = item;
            notice = null;
            if (keeper.Shop.IsOwned(item.id) && !keeper.Shop.IsEquipped(item)) keeper.Wear(item);
            Refresh();
        }

        private void OnAct()
        {
            if (focus == null) return;
            if (keeper.Shop.IsEquipped(focus)) keeper.TakeOff(focus.slot);
            else if (keeper.Shop.IsOwned(focus.id)) keeper.Wear(focus);
            else if (Sunshine.Amount < focus.price)
                notice = "햇살 " + (focus.price - Sunshine.Amount) + "만 더 모으면 돼요.\n천천히 모아도 괜찮아요.";
            else if (keeper.TryBuyAvatar(focus))
            {
                keeper.Wear(focus);
                notice = "이제 내 거예요. 잘 어울려요!";
            }
            Refresh();
        }

        private void Refresh()
        {
            if (!open) return;
            PlayerShop shop = keeper.Shop;
            AvatarSlot slot = Slots[tab];
            sunText.text = Sunshine.Amount.ToString("N0");
            for (int i = 0; i < tabs.Length; i++) SetSliced(tabs[i], i == tab ? buttonSprite : disabledSprite, 2.6f);

            foreach (ItemCard c in cards[tab])
            {
                bool owned = shop.IsOwned(c.item.id), on = shop.IsEquipped(c.item);
                SetCardLine(c, on ? "지금 모습" : owned ? "가지고 있어요" : c.item.price.ToString(), !owned);
                SetSliced(c.back, c.item == focus || (focus == null && on) ? buttonSprite : disabledSprite, 2.2f);
            }

            // 아직 사지 않은 것은 캐릭터에게만 입혀 봐요
            bool trying = focus != null && !shop.IsOwned(focus.id);
            doll.Show(s => trying && focus.slot == s ? focus : shop.GetEquipped(s));

            bool wearing = focus != null && shop.IsEquipped(focus), must = PlayerShop.IsRequired(slot);
            title.text = focus != null ? focus.displayName : SlotNames[tab];
            line.text = notice != null ? notice
                : focus == null ? "마음에 드는 것을 골라 보세요."
                : trying ? "입어 보는 중이에요.\n한 번 사면 계속 내 것이에요."
                : wearing ? "지금 모습이에요.\n손가락으로 밀면 빙글 돌아봐요." : "가지고 있어요.";
            act.gameObject.SetActive(focus != null && !(wearing && must));
            actText.text = trying ? "사기 · 햇살 " + focus.price : wearing ? "벗기" : "입기";
        }

        // ---------- 화면 만들기 ----------

        private class Spin : MonoBehaviour, IDragHandler
        {
            public Transform target;

            public void OnDrag(PointerEventData e)
            {
                if (target != null) target.Rotate(0f, -e.delta.x * 360f / Mathf.Max(1, Screen.width), 0f, Space.World);
            }
        }

        protected override void Build(RectTransform canvas)
        {
            RectTransform all = NewRect("Avatar", canvas);
            Fill(all);
            root = all.gameObject;

            // 화면 전체: 밀어서 캐릭터 돌리기 (정원을 눌러 버리지 않게 막는 일도 해요)
            RectTransform touch = NewRect("Spin", all);
            Fill(touch);
            touch.gameObject.AddComponent<Image>().color = Color.clear;
            touch.gameObject.AddComponent<Spin>().target = doll.transform;

            Transform safe = Safe;
            safe.SetParent(all, false);

            Button x = MakeButton("Close", safe, null, null, null, new Vector2(120f, 120f));
            x.GetComponent<Image>().sprite = closeSprite;
            x.GetComponent<Image>().type = Image.Type.Simple;
            Anchor(x.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(30f, -30f));
            x.onClick.AddListener(Close);

            RectTransform pill = NewRect("Sunshine", safe);
            pill.sizeDelta = new Vector2(270f, 108f);
            Anchor(pill, new Vector2(1f, 1f), new Vector2(-30f, -30f));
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

            panel = MakePanel("AvatarPanel", 782f);

            const float tabStep = 128f;
            for (int i = 0; i < Slots.Length; i++)
            {
                int index = i;
                Button t = MakeButton("Tab_" + Slots[i], panel, SlotNames[i], disabledSprite, null, new Vector2(tabStep - 8f, 86f));
                Anchor(t.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2((i - (Slots.Length - 1) * 0.5f) * tabStep, -PanelTop));
                t.transition = Selectable.Transition.None;
                Text label = t.GetComponentInChildren<Text>();
                FontLook.Size(label, 34);
                label.rectTransform.offsetMin = new Vector2(10f, 8f);
                label.rectTransform.offsetMax = new Vector2(-10f, 0f);
                FitText(label, 22);
                t.onClick.AddListener(() => SelectTab(index));
                tabs[i] = t.GetComponent<Image>();
            }

            scroll = MakeItemList(panel, 244f);
            for (int i = 0; i < Slots.Length; i++)
            {
                List<ShopItem> items = keeper.Catalog.GetAvatarItems(Slots[i]);
                pages[i] = MakeItemPage(scroll, items.Count);
                cards[i] = new List<ItemCard>();
                for (int k = 0; k < items.Count; k++)
                {
                    ShopItem item = items[k];
                    cards[i].Add(MakeItemCard(pages[i], item, k, sunSprite, () => OnCard(item)));
                }
            }

            title = MakeText("Name", panel, 40, TextAnchor.MiddleLeft);
            Row(title.rectTransform, 178f, 58f, 84f);
            title.rectTransform.offsetMax = new Vector2(-460f, title.rectTransform.offsetMax.y);
            FitText(title, 26);
            line = MakeText("Line", panel, 30, TextAnchor.UpperLeft);
            Row(line.rectTransform, 84f, 90f, 84f);
            line.rectTransform.offsetMax = new Vector2(-460f, line.rectTransform.offsetMax.y);
            FitText(line, 22);

            act = MakeButton("Act", panel, "입기", buttonSprite, null, new Vector2(376f, 126f));
            SetSliced(act.GetComponent<Image>(), buttonSprite, 1.7f);
            Anchor(act.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-72f, 90f));
            actText = act.GetComponentInChildren<Text>();
            FontLook.Size(actText, 38);
            actText.rectTransform.offsetMin = new Vector2(18f, 8f);
            actText.rectTransform.offsetMax = new Vector2(-18f, 0f);
            FitText(actText, 26);
            act.onClick.AddListener(OnAct);

            root.SetActive(false);
            TrackWindow(root, Close);
        }
    }
}
