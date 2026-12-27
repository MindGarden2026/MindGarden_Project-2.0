using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 설정 단추 왼쪽에 지금 가진 햇살을 보여 줘요. 늘어나면 살짝 커졌다 돌아와요.
    public class SunshineUI : GardenUIBase
    {
        [SerializeField] private Sprite sunSprite;

        private Text amount;
        private RectTransform icon;
        private GameObject box;
        private int shown = -1;
        private float bump;

        private void OnEnable()
        {
            Sunshine.Changed += Refresh;
            MeadowController.Changed += OnWalk;
            VisitController.Changed += OnWalk;
        }

        private void OnDisable()
        {
            Sunshine.Changed -= Refresh;
            MeadowController.Changed -= OnWalk;
            VisitController.Changed -= OnWalk;
        }

        // 산책 중이거나 친구 정원에서는 화면을 비워요
        private void OnWalk() { box.SetActive(!MeadowController.Active && !VisitController.Active); }

        private void Start() { Refresh(); }

        private void Refresh()
        {
            if (amount == null) return;
            int now = Sunshine.Amount;
            if (shown >= 0 && now > shown) bump = 1f;
            shown = now;
            amount.text = now.ToString("N0");
        }

        protected override void Update()
        {
            base.Update();
            if (bump <= 0f) return;
            bump = Mathf.Max(0f, bump - Time.unscaledDeltaTime * 2.5f);
            icon.localScale = Vector3.one * (1f + 0.35f * Mathf.Sin(bump * 3.14159f));
        }

        protected override void Build(RectTransform canvas)
        {
            RectTransform back = NewRect("Sunshine", Safe);
            box = back.gameObject;
            Spots["sunshine"] = back;
            back.sizeDelta = new Vector2(330f, 108f);
            Anchor(back, new Vector2(1f, 1f), new Vector2(-146f, -28f));
            Image bg = back.gameObject.AddComponent<Image>();
            SetSliced(bg, pillSprite, 1.9f);
            bg.raycastTarget = false;

            icon = NewRect("Icon", back);
            icon.anchorMin = icon.anchorMax = new Vector2(0f, 0.5f);
            icon.sizeDelta = new Vector2(72f, 72f);
            icon.anchoredPosition = new Vector2(66f, 4f);
            Image img = icon.gameObject.AddComponent<Image>();
            img.sprite = sunSprite;
            img.raycastTarget = false;

            amount = MakeText("Amount", back, 42, TextAnchor.MiddleCenter);
            Fill(amount.rectTransform);
            amount.rectTransform.offsetMin = new Vector2(104f, 8f);
            amount.rectTransform.offsetMax = new Vector2(-28f, 0f);
        }
    }
}
