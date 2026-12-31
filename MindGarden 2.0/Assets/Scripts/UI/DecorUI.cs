using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 가구 꾸미기 아래 창: 안내 한 줄, 옆으로 넘기는 가구 목록, [방향 바꾸기] [창고에 넣기] [완료]
    //  - 방과 정원이 하나씩 써요. 정원에는 밭 놓기로 바로 넘어가는 버튼이 하나 더 있어요.
    //  - 창고에 있는 가구는 누르면 바로 놓을 수 있고, 없는 가구는 살지 물어봐요.
    //  - 한 번 산 가구는 사라지지 않아요.
    //  - 방에는 위에 [가구] [벽지] [바닥] 칸이 있어요. 벽지와 바닥은 누르면 방에 바로 발라 보고 나서 살 수 있어요.
    public class DecorUI : GardenUIBase
    {
        [SerializeField] private DecorEditor editor;
        [SerializeField] private ConfirmUI confirm;
        [SerializeField] private Sprite sunSprite;

        private readonly List<ItemCard> cards = new List<ItemCard>();
        private GameObject panel;
        private Text hint;
        private Button turnButton, stowButton, buyButton;

        private static readonly ShopItemKind[] Tabs = { ShopItemKind.RoomFurniture, ShopItemKind.Wallpaper, ShopItemKind.Floor };
        private static readonly string[] TabNames = { "가구", "벽지", "바닥" };
        private readonly Image[] tabs = new Image[Tabs.Length];
        private readonly RectTransform[] pages = new RectTransform[Tabs.Length];
        private readonly List<ItemCard> covers = new List<ItemCard>();
        private RoomEditor room;        // 정원 꾸미기에서는 null
        private ScrollRect scroll;

        protected override int SortingOrder { get { return 6; } }

        private void OnEnable()
        {
            if (editor != null) editor.StateChanged += Refresh;
            Sunshine.Changed += Refresh;
        }

        private void OnDisable()
        {
            if (editor != null) editor.StateChanged -= Refresh;
            Sunshine.Changed -= Refresh;
        }

        private void Start() { Refresh(); }

        private void Refresh()
        {
            if (panel == null) return;
            panel.SetActive(editor.IsActive);
            if (!editor.IsActive) return;

            PlayerShop shop = editor.Furniture.Shop;
            bool covering = room != null && room.Tab != ShopItemKind.RoomFurniture;
            if (room != null)
            {
                for (int i = 0; i < Tabs.Length; i++)
                {
                    bool on = Tabs[i] == room.Tab;
                    SetSliced(tabs[i], on ? buttonSprite : pillSprite, 2.2f);
                    pages[i].gameObject.SetActive(on);
                    if (on) scroll.content = pages[i];
                }
                turnButton.gameObject.SetActive(!covering);
                stowButton.gameObject.SetActive(!covering);
                buyButton.gameObject.SetActive(covering);
                if (covering) { RefreshCovers(shop); return; }
            }
            foreach (ItemCard c in cards)
            {
                int left = shop.FurnitureAvailable(c.item.id), have = shop.FurnitureOwnedCount(c.item.id);
                bool sell = left <= 0 && c.item.price > 0;
                SetCardLine(c, c.item.unlimited ? "마음껏 놓아요" : left > 0 ? "창고에 " + left + "개" : sell ? c.item.price.ToString() : "놓여 있어요", sell);
                SetSliced(c.back, editor.Picked == c.item ? buttonSprite : disabledSprite, 2.2f);
            }

            bool picked = editor.Picked != null, selected = editor.Selected != null;
            turnButton.interactable = picked || selected;
            stowButton.interactable = selected;
            if (editor.Notice != null) hint.text = editor.Notice;
            else if (picked) hint.text = editor.Picked.displayName + ": 밝은 칸을 눌러 놓아 주세요.";
            else if (selected) hint.text = editor.Selected.item.displayName + ": 옮길 칸을 누르거나, 방향을 바꾸거나, 창고에 넣을 수 있어요.";
            else hint.text = "아래에서 가구를 고르거나, 놓인 가구를 눌러 옮겨 보세요.";
        }

        private void RefreshCovers(PlayerShop shop)
        {
            ShopItem now = shop.GetSurface(room.Tab), trying = room.Trying;
            foreach (ItemCard c in covers)
            {
                if (c.item.kind != room.Tab) continue;
                bool have = shop.HasSurface(c.item);
                SetCardLine(c, c.item == now ? "지금 방" : have ? "가지고 있어요" : c.item.price.ToString(), !have);
                SetSliced(c.back, c.item == (trying != null ? trying : now) ? buttonSprite : disabledSprite, 2.2f);
            }
            buyButton.interactable = trying != null;
            if (editor.Notice != null) hint.text = editor.Notice;
            else if (trying != null) hint.text = trying.displayName + ": 미리 바른 모습이에요. 마음에 들면 [사기]를 눌러 주세요.";
            else hint.text = room.Tab == ShopItemKind.Wallpaper ? "벽지를 누르면 방에 바로 발라 볼 수 있어요." : "바닥을 누르면 방에 바로 깔아 볼 수 있어요.";
        }

        private void OnBuyCover()
        {
            ShopItem item = room.Trying;
            if (item == null) return;
            int have = Sunshine.Amount;
            if (have < item.price)
            {
                editor.Say("햇살 " + (item.price - have) + "만 더 모으면 돼요. 천천히 모아도 괜찮아요.");
                return;
            }
            confirm.Open(item.displayName + ", 살까요?",
                "햇살 " + item.price + "을 써요. (내 햇살 " + have + ")\n한 번 사면 언제든 바꿀 수 있어요.",
                "사기", "나중에", room.BuyTrying);
        }

        private void OnCard(ShopItem item)
        {
            if (editor.Furniture.Shop.FurnitureAvailable(item.id) > 0) { editor.Pick(item); return; }
            if (item.price <= 0) { editor.Say(item.displayName + ": 이미 놓여 있어요. 눌러서 옮길 수 있어요."); return; }
            int have = Sunshine.Amount;
            if (have < item.price)
            {
                editor.Say("햇살 " + (item.price - have) + "만 더 모으면 돼요. 천천히 모아도 괜찮아요.");
                return;
            }
            bool again = editor.Furniture.Shop.FurnitureOwnedCount(item.id) > 0;
            confirm.Open(item.displayName + (again ? ", 하나 더 살까요?" : ", 살까요?"),
                "햇살 " + item.price + "을 써요. (내 햇살 " + have + ")\n한 번 사면 계속 내 것이에요.",
                "사기", "나중에", () => editor.Buy(item));
        }

        // ---------- 화면 만들기 ----------

        protected override void Build(RectTransform canvas)
        {
            RectTransform p = MakePanel("DecorPanel", 720f);
            panel = p.gameObject;

            hint = MakeText("Hint", p, 34, TextAnchor.MiddleCenter);
            TopRow(hint.rectTransform, PanelTop, 84f, 90f);
            FitText(hint, 26);

            List<ShopItem> items = editor.Furniture.Items;
            scroll = MakeItemList(p, 196f);
            RectTransform page = MakeItemPage(scroll, items.Count);
            for (int i = 0; i < items.Count; i++)
            {
                ShopItem item = items[i];
                cards.Add(MakeItemCard(page, item, i, sunSprite, () => OnCard(item)));
            }

            room = editor as RoomEditor;
            if (room != null) MakeTabs(p, page);

            bool more = editor.SwitchLabel != null;
            int count = more ? 4 : 3, at = 0;
            if (more) Bottom("Switch", p, editor.SwitchLabel, pillSprite, at++, count, editor.Switch);
            turnButton = Bottom("Turn", p, "방향 바꾸기", disabledSprite, at++, count, editor.Turn);
            stowButton = Bottom("Stow", p, "창고에 넣기", disabledSprite, at++, count, editor.Stow);
            Bottom("Done", p, "완료", buttonSprite, at, count, editor.Exit);
            if (room != null) buyButton = Bottom("Buy", p, "사기", pillSprite, 0.5f, count, OnBuyCover, 2f);
            panel.SetActive(false);
        }

        // 패널 위에 얹는 [가구] [벽지] [바닥]
        private void MakeTabs(RectTransform panelRect, RectTransform furniturePage)
        {
            pages[0] = furniturePage;
            for (int i = 0; i < Tabs.Length; i++)
            {
                ShopItemKind kind = Tabs[i];
                Button t = MakeButton("Tab_" + kind, panelRect, TabNames[i], pillSprite, null, new Vector2(228f, 96f));
                RectTransform r = t.GetComponent<RectTransform>();
                r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f);
                r.pivot = new Vector2(0.5f, 0f);
                r.anchoredPosition = new Vector2((i - 1) * 244f, 10f);
                t.transition = Selectable.Transition.None;
                Text label = t.GetComponentInChildren<Text>();
                FontLook.Size(label, 38);
                FitText(label, 26);
                t.onClick.AddListener(() => room.OpenTab(kind));
                tabs[i] = t.GetComponent<Image>();
                if (i == 0) continue;

                List<ShopItem> list = editor.Furniture.Keeper.Catalog.GetSurfaces(kind);
                pages[i] = MakeItemPage(scroll, list.Count);
                for (int k = 0; k < list.Count; k++)
                {
                    ShopItem item = list[k];
                    covers.Add(MakeItemCard(pages[i], item, k, sunSprite, () => room.Choose(item)));
                }
            }
        }

        private Button Bottom(string name, Transform parent, string label, Sprite sprite, float index, int count, UnityEngine.Events.UnityAction act, float span = 1f)
        {
            float step = 906f / count;
            Button b = MakeButton(name, parent, label, sprite, null, new Vector2(step * span - 14f, 122f));
            SetSliced(b.GetComponent<Image>(), sprite, 1.7f);
            Anchor(b.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2((index - (count - 1) * 0.5f) * step, 58f));
            Text t = b.GetComponentInChildren<Text>();
            FontLook.Size(t, 38);
            t.rectTransform.offsetMin = new Vector2(16f, 8f);
            t.rectTransform.offsetMax = new Vector2(-16f, 0f);
            FitText(t, 26);
            ColorBlock c = b.colors;
            c.disabledColor = new Color(1f, 1f, 1f, 0.45f);
            b.colors = c;
            b.onClick.AddListener(act);
            return b;
        }
    }
}
