using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MindGarden
{
    // 낚시하는 동안의 화면
    //  - 기다리는 동안에는 [그만하기]와 [낚시 수첩]만 보여요. 화면을 밀면 그대로 둘러볼 수 있어요.
    //  - 안내 글은 처음 몇 번만 보여요. 익숙해지면 저절로 사라져요.
    //  - 남은 시간이나 힘을 보여 주는 막대는 두지 않아요.
    public class FishingUI : GardenUIBase
    {
        [SerializeField] private FishBookUI book;

        private const string SeenKey = "fish_hint_seen";
        private const int Lessons = 4;      // 이만큼 만나면 안내가 사라져요

        private GameObject quit, notes, bubble, card, pad;
        private RectTransform bubbleRect, canvasRect;
        private CanvasGroup hint, face;
        private Text hintBig, hintSmall, name_, size, say, tip, letText;
        private RectTransform letGo, keep;
        private Hold hold;
        private Camera cam;
        private Action onQuit, onTap;
        private Action<bool> onAnswer;
        private bool on, biting, hinting;
        private float cardTime;

        protected override int SortingOrder { get { return 9; } }

        /// <summary>화면을 누르고 있는지</summary>
        public bool Held { get { return hold != null && hold.gameObject.activeSelf && hold.Down; } }

        // 손가락으로 누르고 있는 자리
        private class Hold : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
        {
            public Action Pressed;
            private int finger = int.MinValue;
            public bool Down { get { return finger != int.MinValue; } }
            public void OnPointerDown(PointerEventData e)
            {
                finger = e.pointerId;
                if (Pressed != null) Pressed();
            }
            public void OnPointerUp(PointerEventData e) { if (e.pointerId == finger) finger = int.MinValue; }
            private void OnDisable() { finger = int.MinValue; }
            private void OnApplicationPause(bool paused) { if (paused) finger = int.MinValue; }
        }

        public void Begin(Action stop, Action tap)
        {
            onQuit = stop;
            onTap = tap;
            on = true;
            biting = false;
            hint.alpha = 0f;
            hinting = false;
            card.SetActive(false);
            pad.SetActive(false);
            bubble.SetActive(false);
            quit.SetActive(true);
            notes.SetActive(FishLog.Any);
        }

        public void End()
        {
            on = biting = false;
            onAnswer = null;
            foreach (GameObject g in new[] { quit, notes, bubble, card, pad }) g.SetActive(false);
            hint.alpha = 0f;
            hinting = false;
        }

        private static bool Learning { get { return PlayerPrefs.GetInt(SeenKey, 0) < Lessons; } }

        /// <summary>아래쪽 안내. 비우면 사라져요</summary>
        public void Hint(string big, string small)
        {
            if (!Learning && big != "다시 드리울게요") big = null;
            hinting = !string.IsNullOrEmpty(big);
            if (!hinting) return;
            hintBig.text = big;
            hintSmall.text = small ?? "";
            TopRow(hintBig.rectTransform, string.IsNullOrEmpty(small) ? 62f : 30f, 64f, 40f);
        }

        /// <summary>입질이 왔을 때: 말풍선을 띄우고, 화면 어디를 눌러도 받아요</summary>
        public void Bite(bool now)
        {
            biting = now;
            pad.SetActive(now);
            bubble.SetActive(now);
            notes.SetActive(false);
            if (now) Place();
        }

        /// <summary>줄을 감는 동안 누르고 있는 자리</summary>
        public void Pad(bool now) { pad.SetActive(now); }

        /// <summary>만난 친구. keep이 true면 바구니에 담아요</summary>
        public void Meet(CatchInfo c, float cm, bool glow, bool first, bool bigger, Action<bool> answer)
        {
            onAnswer = answer;
            quit.SetActive(false);
            if (Learning) PlayerPrefs.SetInt(SeenKey, PlayerPrefs.GetInt(SeenKey, 0) + 1);
            name_.text = KoreanJosa.Fill("{name:을를} 만났어요!", (glow ? "노을빛 " : "") + c.name);
            string more = glow ? " · 아주 드문 색이에요" : bigger ? KoreanJosa.Fill(" · 지금까지 만난 {name} 중 가장 커요", c.name) : first ? " · 처음 만난 친구예요" : "";
            size.text = CatchBook.SizeText(cm) + more;
            say.text = "\"" + c.say + "\"";
            tip.text = c.letGo ? "이 친구는 바다로 돌려보내요. 낚시 수첩에는 남아요." : "놓아줘도 낚시 수첩에는 남아요.";
            keep.gameObject.SetActive(!c.letGo);
            letGo.anchoredPosition = new Vector2(c.letGo ? 0f : -225f, 142f);
            letText.text = c.letGo ? "인사하고 놓아주기" : "놓아주기";
            card.SetActive(true);
            cardTime = 0f;
            face.alpha = 0f;
        }

        private void Answer(bool take)
        {
            if (onAnswer == null || cardTime < 0.35f) return;      // 감던 손가락이 단추를 바로 누르지 않게
            Action<bool> act = onAnswer;
            onAnswer = null;
            card.SetActive(false);
            quit.SetActive(true);
            act(take);
            notes.SetActive(FishLog.Any);
        }

        protected override void Update()
        {
            base.Update();
            if (GardenWeather.Raining)      // 비 갠 뒤에 오는 친구를 위해 가끔 적어 둬요
            {
                rain -= Time.unscaledDeltaTime;
                if (rain <= 0f) { rain = 60f; CatchBook.NoteRain(); }
            }
            float want = on && hinting && !AnyWindowOpen ? 1f : 0f;
            hint.alpha = Mathf.MoveTowards(hint.alpha, want, Time.unscaledDeltaTime * 4f);
            if (card.activeSelf)
            {
                cardTime += Time.unscaledDeltaTime;
                face.alpha = Mathf.Clamp01(cardTime * 4f);
            }
        }

        private float rain;

        private void LateUpdate() { if (biting) Place(); }

        private void Place()
        {
            if (cam == null) cam = Camera.main;
            if (Fishing.Instance == null || cam == null) return;
            Vector3 s = cam.WorldToScreenPoint(Fishing.Instance.FloatAt + Vector3.up * 0.22f);
            Vector2 at;
            if (s.z <= 0f || !RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, s, null, out at)) return;
            Rect r = canvasRect.rect;
            at.x = Mathf.Clamp(at.x, r.xMin + 160f, r.xMax - 160f);
            at.y = Mathf.Clamp(at.y, r.yMin + 360f, r.yMax - 320f);
            bubbleRect.anchoredPosition = at;
            float beat = Accessibility.ReduceMotion ? 0f : Mathf.Abs(Mathf.Sin(Time.unscaledTime * 5f)) * 0.08f;
            bubbleRect.localScale = Vector3.one * (1f + beat);
        }

        // ---------- 화면 만들기 ----------

        protected override void Build(RectTransform canvas)
        {
            canvasRect = canvas;
            RectTransform p = NewRect("Pad", canvas);
            Fill(p);
            p.SetAsFirstSibling();
            p.gameObject.AddComponent<Image>().color = Color.clear;
            hold = p.gameObject.AddComponent<Hold>();
            hold.Pressed = () => { if (biting && onTap != null) onTap(); };
            pad = p.gameObject;

            Button stop = MakeButton("Quit", Safe, "그만하기", pillSprite, null, new Vector2(262f, 112f));
            FontLook.Size(stop.GetComponentInChildren<Text>(), 38);
            Anchor(stop.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-Edge, -48f));
            stop.onClick.AddListener(() => { if (onQuit != null) onQuit(); });
            quit = stop.gameObject;
            Button open = MakeButton("Book", Safe, "낚시 수첩", pillSprite, null, new Vector2(262f, 112f));
            FontLook.Size(open.GetComponentInChildren<Text>(), 38);
            Anchor(open.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-Edge, -176f));
            open.onClick.AddListener(() => book.Open());
            notes = open.gameObject;

            bubbleRect = NewRect("Bubble", canvas);
            bubbleRect.sizeDelta = new Vector2(262f, 124f);
            bubbleRect.pivot = new Vector2(0.5f, 0f);
            Image b = bubbleRect.gameObject.AddComponent<Image>();
            SetSliced(b, disabledSprite, 1.7f);
            b.raycastTarget = false;
            Text t = MakeText("Text", bubbleRect, 56, TextAnchor.MiddleCenter);
            t.text = "톡톡!";
            Fill(t.rectTransform);
            t.rectTransform.offsetMin = new Vector2(0f, 8f);
            bubble = bubbleRect.gameObject;

            RectTransform h = NewRect("Hint", Safe);
            Row(h, 120f, 188f, 120f);
            Image back = h.gameObject.AddComponent<Image>();
            SetSliced(back, disabledSprite, 1.7f);
            back.raycastTarget = false;
            hint = h.gameObject.AddComponent<CanvasGroup>();
            hint.alpha = 0f;
            hint.blocksRaycasts = false;
            hintBig = MakeText("Big", h, 42, TextAnchor.MiddleCenter);
            TopRow(hintBig.rectTransform, 30f, 64f, 40f);
            FitText(hintBig, 26);
            hintSmall = MakeText("Small", h, 33, TextAnchor.MiddleCenter);
            hintSmall.color = TextSoft;
            TopRow(hintSmall.rectTransform, 96f, 54f, 40f);
            FitText(hintSmall, 24);

            RectTransform c = MakePanel("Meet", 640f);
            card = c.gameObject;
            face = card.AddComponent<CanvasGroup>();
            name_ = MakeText("Name", c, 56, TextAnchor.MiddleCenter);
            TopRow(name_.rectTransform, 88f, 84f, 70f);
            FitText(name_, 34);
            size = MakeText("Size", c, 36, TextAnchor.MiddleCenter);
            size.color = TextSoft;
            TopRow(size.rectTransform, 176f, 58f, 70f);
            FitText(size, 24);
            say = MakeText("Say", c, 36, TextAnchor.MiddleCenter);
            TopRow(say.rectTransform, 240f, 64f, 70f);
            FitText(say, 24);
            Button a = MakeButton("LetGo", c, "놓아주기", buttonSprite, null, new Vector2(424f, 130f));
            letGo = a.GetComponent<RectTransform>();
            Anchor(letGo, new Vector2(0.5f, 0f), new Vector2(-225f, 142f));
            letText = a.GetComponentInChildren<Text>();
            FitText(letText, 28);
            a.onClick.AddListener(() => Answer(false));
            Button k = MakeButton("Keep", c, "바구니에 담기", buttonSprite, null, new Vector2(424f, 130f));
            keep = k.GetComponent<RectTransform>();
            Anchor(keep, new Vector2(0.5f, 0f), new Vector2(225f, 142f));
            k.onClick.AddListener(() => Answer(true));
            tip = MakeText("Tip", c, 32, TextAnchor.MiddleCenter);
            tip.color = TextSoft;
            Row(tip.rectTransform, 74f, 54f, 70f);
            FitText(tip, 22);
            End();
        }
    }
}
