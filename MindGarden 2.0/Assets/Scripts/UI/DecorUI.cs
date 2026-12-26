using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 가구 꾸미기 아래 창: 안내 한 줄, 옆으로 넘기는 가구 목록, [돌리기] [창고에 넣기] [완료]
    //  - 방과 정원이 하나씩 써요. 정원에는 밭 놓기로 바로 넘어가는 버튼이 하나 더 있어요.
    //  - 창고에 있는 가구는 누르면 바로 놓을 수 있고, 없는 가구는 살지 물어봐요.
    //  - 한 번 산 가구는 사라지지 않아요.
    public class DecorUI : GardenUIBase
    {
        [SerializeField] private DecorEditor editor;
        [SerializeField] private ConfirmUI confirm;
        [SerializeField] private Sprite sunSprite;

        private class Card
        {
            public ShopItem item;
            public Image back;
            public Text line;
            public GameObject sun;
        }

        private readonly List<Card> cards = new List<Card>();
        private GameObject panel;
        private Text hint;
        private Button turnButton, stowButton;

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
            foreach (Card c in cards)
            {
                int left = shop.FurnitureAvailable(c.item.id), have = shop.FurnitureOwnedCount(c.item.id);
                bool sell = left <= 0 && c.item.price > 0;
                c.line.text = c.item.unlimited ? "마음껏 놓아요" : left > 0 ? "창고에 " + left + "개" : sell ? c.item.price.ToString() : "놓여 있어요";
                c.sun.SetActive(sell);
                c.line.rectTransform.offsetMin = new Vector2(sell ? 52f : 8f, c.line.rectTransform.offsetMin.y);
                SetSliced(c.back, editor.Picked == c.item ? buttonSprite : disabledSprite, 2.2f);
            }

            bool picked = editor.Picked != null, selected = editor.Selected != null;
            turnButton.interactable = picked || selected;
            stowButton.interactable = selected;
            if (editor.Notice != null) hint.text = editor.Notice;
            else if (picked) hint.text = editor.Picked.displayName + ": 밝은 칸을 눌러 놓아 주세요.";
            else if (selected) hint.text = editor.Selected.item.displayName + ": 옮길 칸을 누르거나, 돌리거나, 창고에 넣을 수 있어요.";
            else hint.text = "아래에서 가구를 고르거나, 놓인 가구를 눌러 옮겨 보세요.";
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

            // 옆으로 넘기는 목록
            RectTransform view = NewRect("List", p);
            Row(view, 196f, 326f, 62f);
            Image touch = view.gameObject.AddComponent<Image>();
            touch.color = Color.clear;          // 빈 곳을 잡고도 넘길 수 있게
            view.gameObject.AddComponent<RectMask2D>();
            RectTransform content = NewRect("Content", view);
            content.anchorMin = new Vector2(0f, 0f);
            content.anchorMax = new Vector2(0f, 1f);
            content.pivot = new Vector2(0f, 0.5f);
            ScrollRect scroll = view.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = view;
            scroll.vertical = false;
            scroll.movementType = ScrollRect.MovementType.Elastic;

            const float step = 246f;
            List<ShopItem> items = editor.Furniture.Items;
            for (int i = 0; i < items.Count; i++)
            {
                ShopItem item = items[i];
                Button b = MakeButton("Item_" + item.id, content, null, disabledSprite, null, new Vector2(232f, 316f));
                RectTransform r = b.GetComponent<RectTransform>();
                r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 0.5f);
                r.anchoredPosition = new Vector2(i * step + 4f, 0f);
                b.transition = Selectable.Transition.None;      // 칸 색은 "고른 가구" 표시로 써요
                b.onClick.AddListener(() => OnCard(item));

                RectTransform icon = NewRect("Icon", b.transform);
                Row(icon, 124f, 168f, 24f);
                Image img = icon.gameObject.AddComponent<Image>();
                img.sprite = item.icon;
                img.preserveAspect = true;
                img.raycastTarget = false;

                Text name = MakeText("Name", b.transform, 32, TextAnchor.MiddleCenter);
                name.text = item.displayName;
                Row(name.rectTransform, 76f, 48f, 14f);
                FitText(name, 22);

                Card c = new Card { item = item, back = b.GetComponent<Image>() };
                c.line = MakeText("Line", b.transform, 30, TextAnchor.MiddleCenter);
                Row(c.line.rectTransform, 32f, 44f, 8f);
                FitText(c.line, 22);
                RectTransform sun = NewRect("Sun", b.transform);
                sun.anchorMin = sun.anchorMax = new Vector2(0.5f, 0f);
                sun.sizeDelta = new Vector2(40f, 40f);
                sun.anchoredPosition = new Vector2(-28f, 54f);
                Image si = sun.gameObject.AddComponent<Image>();
                si.sprite = sunSprite;
                si.raycastTarget = false;
                c.sun = sun.gameObject;
                cards.Add(c);
            }
            content.sizeDelta = new Vector2(items.Count * step + 4f, 0f);
            content.anchoredPosition = Vector2.zero;

            bool more = editor.SwitchLabel != null;
            int count = more ? 4 : 3, at = 0;
            if (more) Bottom("Switch", p, editor.SwitchLabel, pillSprite, at++, count, editor.Switch);
            turnButton = Bottom("Turn", p, "돌리기", disabledSprite, at++, count, editor.Turn);
            stowButton = Bottom("Stow", p, "창고에 넣기", disabledSprite, at++, count, editor.Stow);
            Bottom("Done", p, "완료", buttonSprite, at, count, editor.Exit);
            panel.SetActive(false);
        }

        private Button Bottom(string name, Transform parent, string label, Sprite sprite, int index, int count, UnityEngine.Events.UnityAction act)
        {
            float step = 906f / count;
            Button b = MakeButton(name, parent, label, sprite, null, new Vector2(step - 14f, 122f));
            SetSliced(b.GetComponent<Image>(), sprite, 1.7f);
            Anchor(b.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2((index - (count - 1) * 0.5f) * step, 58f));
            Text t = b.GetComponentInChildren<Text>();
            t.fontSize = 38;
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
