using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 우리 동네 날씨: 왼쪽 위 작은 표시와, 지역을 고르는 창
    //  - 휴대폰의 위치는 묻지 않아요. 시·도를 고르고 시·군·구를 골라요.
    //  - 마음을 기록한 날에는 정원에 마음 날씨가 보여요. 표시에는 동네 날씨가 그대로 적혀 있어요.
    public class WeatherUI : GardenUIBase
    {
        [SerializeField] private GardenPlotEditor editor;
        [Tooltip("맑음, 구름, 비, 눈 순서")]
        [SerializeField] private Sprite[] icons = new Sprite[0];

        private const float Height = 1420f;

        private GameObject pill;
        private Image pillIcon;
        private Text pillText, body, listTitle;
        private Window window;
        private GameObject main, picker, onButtons;
        private Button chooseButton, backButton;
        private ScrollRect scroll;
        private float checkTime;

        [SerializeField] private AgeUI age;

        protected override int SortingOrder { get { return 14; } }
        protected override int RestingOrder { get { return 0; } }        // 왼쪽 위 표시는 다른 창 아래에

        private void OnEnable()
        {
            WeatherSettings.Changed += Refresh;
            EmotionRecords.Changed += Refresh;
            if (editor != null) editor.StateChanged += Refresh;
            MeadowController.Changed += Refresh;
            VisitController.Changed += Refresh;
        }

        private void OnDisable()
        {
            WeatherSettings.Changed -= Refresh;
            EmotionRecords.Changed -= Refresh;
            if (editor != null) editor.StateChanged -= Refresh;
            MeadowController.Changed -= Refresh;
            VisitController.Changed -= Refresh;
        }

        private void Start() { Refresh(); }

        protected override void Update()
        {
            base.Update();
            checkTime -= Time.unscaledDeltaTime;
            if (checkTime > 0f) return;
            checkTime = 1f;         // 받는 중인지, 몇 분 전에 받았는지를 가끔 다시 적어요
            if (window.root.activeSelf && main.activeSelf) Refresh();
        }

        // ---------- 표시 ----------

        private void Refresh()
        {
            if (pill == null) return;
            pill.SetActive((editor == null || !editor.IsBusy) && !MeadowController.Active && !VisitController.Active);
            bool on = WeatherSettings.Enabled;
            WeatherRegions.Region region = WeatherSettings.Region;
            string words = WeatherSettings.Words;
            pillText.text = !on ? "우리 동네 날씨" : words.Length > 0 ? region.name + " · " + words : region.name;
            EnvironmentId env;
            int icon = !WeatherSettings.TryGet(out env) || env == EnvironmentId.ClearMorning ? 0 : env == EnvironmentId.Snow ? 3 : env == EnvironmentId.RainyEvening || env == EnvironmentId.Shower ? 2 : 1;
            if (icon < icons.Length) pillIcon.sprite = icons[icon];

            onButtons.SetActive(on);
            chooseButton.gameObject.SetActive(!on);
            if (!on)
            {
                chooseButton.GetComponentInChildren<Text>().text = region != null ? region.Label + (region.name.EndsWith("군") ? "으로" : "로") + " 다시 켜기" : "지역 고르기";
                body.text = "고른 지역의 실제 날씨가 정원에 찾아와요.\n비가 오면 비가, 눈이 오면 눈이 내려요.\n\n"
                    + "마음을 기록한 날에는 지금처럼\n마음에 어울리는 날씨가 보여요.\n\n"
                    + "휴대폰의 위치는 묻지 않아요.\n고른 지역은 이 휴대폰에만 저장돼요. 날씨를 물을 때는\n지역의 칸 번호와 이름 없는 로그인 번호만 써요.";
                return;
            }
            bool mood = GardenWeather.FollowsMood;
            body.text = region.Label + "\n" + Status(words) + "\n\n"
                + (mood ? "오늘은 마음을 기록해서\n정원에 마음 날씨가 보이고 있어요.\n내일은 다시 동네 날씨로 돌아와요." : "지금 정원에 이 날씨가 보여요.")
                + "\n\n<size=30>날씨 자료: 기상청</size>";
        }

        private static string Status(string words)
        {
            WeatherService s = WeatherService.Instance;
            if (words.Length == 0) return s != null && s.Failed && !s.Busy ? "날씨를 받지 못했어요. 잠시 뒤에 다시 물어볼게요." : "날씨를 물어보고 있어요.";
            int ago = Mathf.FloorToInt((float)WeatherSettings.AgeMinutes);
            return words + "  <size=30>(" + (ago < 1 ? "방금" : ago + "분 전") + ")</size>";
        }

        public void Open()
        {
            Show(false);
            Refresh();
            ShowWindow(window);
        }

        // ---------- 고르기 ----------

        private void Show(bool picking)
        {
            main.SetActive(!picking);
            picker.SetActive(picking);
        }

        private void OnChoose()
        {
            if (WeatherSettings.Region != null) { WeatherSettings.SetEnabled(true); Ask(); }
            else PickSido();
        }

        private void PickSido()
        {
            Show(true);
            listTitle.text = "어느 지역에 계신가요?";
            backButton.onClick.RemoveAllListeners();
            backButton.onClick.AddListener(AudioManager.Tap);
            backButton.onClick.AddListener(() => Show(false));
            List<KeyValuePair<string, UnityEngine.Events.UnityAction>> list = new List<KeyValuePair<string, UnityEngine.Events.UnityAction>>();
            foreach (string one in WeatherRegions.Sidos)
            {
                string sido = one;
                list.Add(new KeyValuePair<string, UnityEngine.Events.UnityAction>(sido, () => PickRegion(sido)));
            }
            Fill(list, 3);
        }

        private void PickRegion(string sido)
        {
            listTitle.text = sido + "의 어디인가요?";
            backButton.onClick.RemoveAllListeners();
            backButton.onClick.AddListener(AudioManager.Tap);
            backButton.onClick.AddListener(PickSido);
            List<KeyValuePair<string, UnityEngine.Events.UnityAction>> list = new List<KeyValuePair<string, UnityEngine.Events.UnityAction>>();
            foreach (WeatherRegions.Region one in WeatherRegions.In(sido))
            {
                WeatherRegions.Region r = one;
                list.Add(new KeyValuePair<string, UnityEngine.Events.UnityAction>(r.name, () =>
                {
                    WeatherSettings.Choose(r);
                    Ask();
                    Show(false);
                    Refresh();
                }));
            }
            Fill(list, 2);
        }

        private static void Ask() { if (WeatherService.Instance != null) WeatherService.Instance.AskNow(); }

        private void Fill(List<KeyValuePair<string, UnityEngine.Events.UnityAction>> list, int columns)
        {
            const float width = 896f, row = 112f, gap = 14f;
            if (scroll.content != null)
            {
                scroll.content.gameObject.SetActive(false);
                Destroy(scroll.content.gameObject);
            }
            RectTransform page = NewRect("Content", scroll.viewport);
            page.anchorMin = new Vector2(0f, 1f);
            page.anchorMax = Vector2.one;
            page.pivot = new Vector2(0.5f, 1f);
            page.sizeDelta = new Vector2(0f, Mathf.CeilToInt((float)list.Count / columns) * (row + gap));
            page.anchoredPosition = Vector2.zero;
            scroll.content = page;
            float w = (width - gap * (columns - 1)) / columns;
            for (int i = 0; i < list.Count; i++)
            {
                Button b = MakeButton("Region_" + i, page, list[i].Key, disabledSprite, null, new Vector2(w, row));
                SetSliced(b.GetComponent<Image>(), disabledSprite, 2f);
                Text t = b.GetComponentInChildren<Text>();
                FontLook.Size(t, 38);
                t.rectTransform.offsetMin = new Vector2(16f, 6f);
                t.rectTransform.offsetMax = new Vector2(-16f, 0f);
                FitText(t, 24);
                RectTransform r = b.GetComponent<RectTransform>();
                r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
                r.anchoredPosition = new Vector2(i % columns * (w + gap), -(i / columns) * (row + gap));
                b.onClick.AddListener(list[i].Value);
            }
        }

        // ---------- 화면 만들기 ----------

        protected override void Build(RectTransform canvas)
        {
            // [오늘의 마음] 아래
            Button b = MakeButton("Weather", Safe, null, disabledSprite, null, new Vector2(430f, 84f));
            SetSliced(b.GetComponent<Image>(), disabledSprite, 2.4f);
            Anchor(b.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(Edge, -172f));
            b.onClick.AddListener(Open);
            pill = b.gameObject;
            pillIcon = NewRect("Icon", b.transform).gameObject.AddComponent<Image>();
            pillIcon.preserveAspect = true;
            pillIcon.raycastTarget = false;
            pillIcon.rectTransform.sizeDelta = new Vector2(64f, 64f);
            Anchor(pillIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(22f, 3f));
            pillText = MakeText("Text", b.transform, 32, TextAnchor.MiddleLeft);
            Fill(pillText.rectTransform);
            pillText.rectTransform.offsetMin = new Vector2(98f, 6f);
            pillText.rectTransform.offsetMax = new Vector2(-24f, 0f);
            FitText(pillText, 22);

            window = MakeWindow(canvas, "우리 동네 날씨", Height, () => window.root.SetActive(false));
            RectTransform m = NewRect("Main", window.panel), p = NewRect("Picker", window.panel);
            Fill(m);
            Fill(p);
            main = m.gameObject;
            picker = p.gameObject;

            body = MakeText("Body", m, 38, TextAnchor.MiddleCenter);
            FontLook.Lines(body, 1.15f);
            body.supportRichText = true;
            TopRow(body.rectTransform, PanelTop + 100f, 800f, 70f);
            chooseButton = MakeButton("Choose", m, "지역 고르기", buttonSprite, null, new Vector2(620f, 132f));
            FitText(chooseButton.GetComponentInChildren<Text>(), 28);
            Anchor(chooseButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 200f));
            chooseButton.onClick.AddListener(() => age.Check(OnChoose));
            RectTransform on = NewRect("OnButtons", m);
            Fill(on);
            onButtons = on.gameObject;
            Button change = MakeButton("Change", on, "지역 바꾸기", buttonSprite, null, new Vector2(400f, 132f));
            Anchor(change.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(-212f, 200f));
            change.onClick.AddListener(PickSido);
            Button off = MakeButton("Off", on, "끄기", pillSprite, null, new Vector2(400f, 132f));
            Anchor(off.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(212f, 200f));
            off.onClick.AddListener(() => WeatherSettings.SetEnabled(false));

            listTitle = MakeText("Title", p, 40, TextAnchor.MiddleCenter);
            TopRow(listTitle.rectTransform, PanelTop + 92f, 70f, 70f);
            scroll = MakeItemList(p, 214f, Height - PanelTop - 180f - 214f);
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.scrollSensitivity = 40f;
            backButton = MakeButton("Back", p, "뒤로", pillSprite, null, new Vector2(400f, 120f));
            Anchor(backButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 66f));
        }
    }
}
