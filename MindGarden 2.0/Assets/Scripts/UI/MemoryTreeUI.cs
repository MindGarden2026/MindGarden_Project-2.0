using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MindGarden
{
    // 추억 나무 들여다보기: 화면이 나무 가까이 가고, 잎을 누르면 그날이 떠요.
    //  - [그날 일기 열기]를 누르면 일기장이 펼쳐지고, 덮으면 다시 나무로 돌아와요. 화살표로 앞뒤 날도 볼 수 있어요.
    //  - 일기 잠금을 켰으면 비밀번호를 먼저 물어요. 잠긴 동안에는 날짜도 글도 보이지 않아요.
    //  - 처음 눌렀을 때는 몽이가 안내해 줘요 (MemoryTreeGuide).
    //  - 모두 며칠을 썼는지, 다음 모습까지 얼마나 남았는지는 보여 주지 않아요.
    public class MemoryTreeUI : GardenUIBase
    {
        [SerializeField] private MemoryTree tree;
        [SerializeField] private MemoryTreeGuide guide;
        [SerializeField] private PortraitCameraRig rig;
        [SerializeField] private Camera cam;
        [SerializeField] private PlayerMover3D mover;
        [SerializeField] private LockUI locker;
        [SerializeField] private DiaryBookUI book;
        [SerializeField] private DiaryWriteUI write;
        [SerializeField] private Sprite leafSprite;

        private const float Height = 560f, TapReach = 0.075f;       // 손가락에서 이만큼(화면 너비) 안의 잎을 골라요

        private GameObject root;
        private RectTransform canvasRect, panel, tag, holder;
        private Text title, line, openText, tagText;
        private GameObject prev, next;
        private bool away;                  // 일기장을 펼쳐 둔 동안
        private int picked = -1;            // 고른 날 (MemoryTree.Days의 번호)
        private float yaw, pitch, distance, awayTime;
        private Vector3 look;
        private int frames;

        protected override int SortingOrder { get { return 13; } }

        public MemoryTree Tree { get { return tree; } }
        public bool IsOpen { get; private set; }
        /// <summary>잎을 고른 적이 있는지 (안내가 기다려요)</summary>
        public bool Picked { get { return picked >= 0; } }
        /// <summary>아래 종이를 보여 줄지 (안내하는 동안 몽이 말풍선과 겹치지 않게)</summary>
        public bool PanelShown { set { panel.gameObject.SetActive(value); } }
        public RectTransform Buttons { get; private set; }

        // ---------- 열고 닫기 ----------

        /// <summary>정원에서 나무나 표지판을 눌렀으면 true. nearest보다 멀면 앞의 것이 먼저예요</summary>
        public bool OnTap(Ray ray, float nearest)
        {
            float d;
            if (!tree.Hit(ray, out d) || d > nearest) return false;
            Open(false);
            return true;
        }

        /// <summary>again이면 안내를 처음부터 다시 보여 줘요 ([설정 > 안내])</summary>
        public void Open(bool again)
        {
            if (IsOpen || !tree.Placed) return;
            locker.Guard("추억 나무를 볼까요?", () => OpenNow(again));
        }

        private void OpenNow(bool again)
        {
            if (IsOpen) return;
            IsOpen = true;
            tree.Watching = true;
            away = false;
            mover.InputLocked = true;
            ShowOthersIf(u => u is TutorialUI || u is DiaryBookUI || u is DiarySaveUI || u is ConfirmUI);
            root.SetActive(true);
            panel.gameObject.SetActive(true);
            Aim();
            // 지금 보던 자리에서 부드럽게 다가가요
            Transform c = cam.transform;
            if (!Accessibility.ReduceMotion) rig.Film(c.position + c.forward * 9f, Mathf.DeltaAngle(0f, c.eulerAngles.y), c.eulerAngles.x, 9f, 0f);
            frames = 0;
            Pick(-1);
            guide.Begin(again);
        }

        /// <summary>바로 닫아요 (잠금, 뒤로 가기)</summary>
        public void Shut()
        {
            if (!IsOpen) return;
            guide.Stop();
            IsOpen = false;
            away = false;
            picked = -1;
            tree.Light(-1);
            tree.Watching = false;
            root.SetActive(false);
            ShowOthers(true);
            rig.EndFilm();
            mover.InputLocked = false;
        }

        // ---------- 카메라 ----------

        // 나무와 표지판이 화면 위쪽에 모두 들어오게
        private void Aim()
        {
            Bounds b = tree.Body;
            b.Encapsulate(tree.SignPoint + Vector3.one * 0.3f * tree.SignScale);
            b.Encapsulate(tree.SignPoint - Vector3.one * 0.3f * tree.SignScale);
            float tall = Mathf.Max(b.size.y, 0.8f), half = Mathf.Tan(PortraitCameraRig.PhotoFieldOfView * 0.5f * Mathf.Deg2Rad);
            distance = Mathf.Max(b.size.x * 0.54f / (half * Mathf.Min(cam.aspect, 1f)), tall * 0.5f / (half * 0.60f)) + b.extents.z * 0.5f;
            distance = Mathf.Clamp(distance, 2.6f, 12f);
            look = new Vector3(b.center.x, tall * 0.5f, b.center.z);
            pitch = Mathf.Lerp(20f, 10f, tree.Grown);
            yaw = tree.OpenSide(look, pitch, distance);
        }

        protected override void Update()
        {
            base.Update();
            if (!IsOpen) return;
            if (++frames > 1) rig.Film(look, yaw, pitch, distance, 0.065f);
            if (away)
            {
                awayTime += Time.unscaledDeltaTime;
                if (awayTime < 0.3f || AnyWindowOpen) return;
                away = false;
                root.SetActive(true);       // 일기장을 덮으면 다시 나무로
            }
        }

        private void LateUpdate()
        {
            if (!IsOpen || away) return;
            int leaf = picked >= 0 ? tree.LeafOf(picked) : -1;
            Vector2 at = Vector2.zero;
            bool show = leaf >= 0 && ToCanvas(tree.LeafPoint(leaf), out at);
            if (tag.gameObject.activeSelf != show) tag.gameObject.SetActive(show);
            if (!show) return;
            float wide = canvasRect.rect.width * 0.5f - 190f;
            tag.anchoredPosition = new Vector2(Mathf.Clamp(at.x, -wide, wide), at.y + 128f);
        }

        private bool ToCanvas(Vector3 world, out Vector2 at)
        {
            Vector3 s = cam.WorldToScreenPoint(world);
            at = Vector2.zero;
            return s.z > 0f && RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, s, null, out at);
        }

        // ---------- 잎 고르기 ----------

        private void OnCover()
        {
            if (Pointer.current == null) return;
            int leaf = LeafAt(Pointer.current.position.ReadValue());
            if (leaf >= 0) Pick(tree.Days.Count - tree.LeafCount + leaf);
        }

        // 누른 자리에서 가장 가까운 잎. 비슷하면 앞에 있는 잎이 먼저예요
        private int LeafAt(Vector2 at)
        {
            float reach = Screen.width * TapReach, best = float.MaxValue;
            int found = -1;
            for (int i = 0; i < tree.LeafCount; i++)
            {
                Vector3 s = cam.WorldToScreenPoint(tree.LeafPoint(i));
                if (s.z <= 0f) continue;
                float far = Vector2.Distance(s, at);
                if (far > reach) continue;
                float score = far / reach + s.z * 0.35f;
                if (score < best) { best = score; found = i; }
            }
            return found;
        }

        /// <summary>안내에서 비춰 줄 잎: 화면 가운데 가까이, 앞쪽에 있는 잎</summary>
        public int EasyLeaf()
        {
            Vector2 middle = new Vector2(Screen.width * 0.5f, Screen.height * 0.62f);
            int found = -1;
            float best = float.MaxValue;
            for (int i = 0; i < tree.LeafCount; i++)
            {
                Vector3 s = cam.WorldToScreenPoint(tree.LeafPoint(i));
                float score = Vector2.Distance(s, middle) / Screen.width + s.z * 0.8f;
                if (s.z > 0f && score < best) { best = score; found = i; }
            }
            return found;
        }

        private void Pick(int day)
        {
            picked = day;
            bool any = tree.Days.Count > 0;
            tree.Light(day >= 0 ? tree.LeafOf(day) : -1);
            if (day >= 0) AudioManager.Play(SfxId.PetTap, 0f, 0.5f);
            prev.SetActive(day >= 0);
            next.SetActive(day >= 0);
            if (day < 0)
            {
                title.text = "추억 나무";
                line.text = any ? "잎을 누르면 그날의 일기가 떠올라요." : "첫 일기를 쓰면 첫 잎이 돋아나요.";
                openText.text = any ? "요즘 잎 보기" : "일기 쓰러 가기";
                return;
            }
            prev.GetComponent<Button>().interactable = day > 0;
            next.GetComponent<Button>().interactable = day < tree.Days.Count - 1;
            DateTime d = tree.Days[day];
            title.text = d.Year + "년 " + d.Month + "월 " + d.Day + "일 " + "일월화수목금토"[(int)d.DayOfWeek] + "요일";
            tagText.text = d.Month + "월 " + d.Day + "일";
            line.text = LineOf(d);
            openText.text = "그날 일기 열기";
        }

        // 그날 일기의 첫 줄
        private static string LineOf(DateTime day)
        {
            foreach (EmotionEntry e in EmotionRecords.OfDay(day))
            {
                string s = (e.memo ?? "").Trim();
                if (s.Length == 0) continue;
                int cut = s.IndexOf('\n');
                if (cut > 0) s = s.Substring(0, cut).Trim();
                return s.Length > 30 ? s.Substring(0, 29).TrimEnd() + "…" : s;
            }
            return DiaryStore.PageOf(day) != null ? "꾸민 쪽이 있어요." : "기분을 남긴 날이에요.";
        }

        private void Step(int dir)
        {
            int to = picked + dir;
            if (to >= 0 && to < tree.Days.Count) Pick(to);
        }

        private void OnOpen()
        {
            if (picked >= 0)
            {
                away = true;
                awayTime = 0f;
                root.SetActive(false);
                book.Open(tree.Days[picked]);
            }
            else if (tree.Days.Count > 0) Pick(tree.Days.Count - 1);
            else GoWrite();
        }

        public void GoWrite()
        {
            Shut();
            write.Write(DateTime.Now.Date);
        }

        // ---------- 안내가 비출 자리 (화면 픽셀) ----------

        public Rect? TreeArea()
        {
            Bounds b = tree.Body;
            return Around(b.min, b.max);
        }

        public Rect? SignArea()
        {
            Vector3 c = tree.SignPoint, h = new Vector3(0.32f, 0.20f, 0.02f) * tree.SignScale;
            return Around(c - h, c + h);
        }

        public Rect? LeafArea(int leaf)
        {
            if (leaf < 0 || leaf >= tree.LeafCount) return null;
            Vector3 h = Vector3.one * 0.09f;
            return Around(tree.LeafPoint(leaf) - h, tree.LeafPoint(leaf) + h);
        }

        private Rect? Around(Vector3 min, Vector3 max)
        {
            Rect r = new Rect();
            for (int i = 0; i < 8; i++)
            {
                Vector3 s = cam.WorldToScreenPoint(new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z));
                if (s.z <= 0f) return null;
                r = i == 0 ? new Rect(s, Vector2.zero) : Rect.MinMaxRect(Mathf.Min(r.xMin, s.x), Mathf.Min(r.yMin, s.y), Mathf.Max(r.xMax, s.x), Mathf.Max(r.yMax, s.y));
            }
            return r;
        }

        // ---------- 화면 만들기 ----------

        protected override void Build(RectTransform canvas)
        {
            canvasRect = canvas;
            RectTransform all = NewRect("Tree", canvas);
            Fill(all);
            root = all.gameObject;
            RectTransform cover = NewRect("Cover", all);
            Fill(cover);
            cover.gameObject.AddComponent<Image>().color = Color.clear;
            Button touch = cover.gameObject.AddComponent<Button>();
            touch.transition = Selectable.Transition.None;
            touch.onClick.AddListener(OnCover);

            tag = NewRect("Tag", all);
            tag.sizeDelta = new Vector2(320f, 92f);
            Image back = tag.gameObject.AddComponent<Image>();
            SetSliced(back, pillSprite, 2.2f);
            back.raycastTarget = false;
            tagText = MakeText("Day", tag, 40, TextAnchor.MiddleCenter);
            Fill(tagText.rectTransform);
            tagText.rectTransform.offsetMin = new Vector2(0f, 8f);
            tag.gameObject.SetActive(false);

            holder = NewRect("Safe", all);
            holder.pivot = new Vector2(0.5f, 0f);
            KeepSafe(holder);
            panel = MakePanel("Panel", Height);
            panel.SetParent(holder, false);

            Image leaf = NewRect("Leaf", panel).gameObject.AddComponent<Image>();
            leaf.sprite = leafSprite;
            leaf.preserveAspect = true;
            leaf.raycastTarget = false;
            leaf.rectTransform.sizeDelta = new Vector2(84f, 84f);
            Anchor(leaf.rectTransform, new Vector2(0f, 1f), new Vector2(84f, -PanelTop + 4f));
            title = MakeText("Title", panel, 44, TextAnchor.MiddleLeft);
            TopRow(title.rectTransform, PanelTop, 76f, 0f);
            title.rectTransform.offsetMin = new Vector2(186f, title.rectTransform.offsetMin.y);
            title.rectTransform.offsetMax = new Vector2(-160f, title.rectTransform.offsetMax.y);
            FitText(title, 30);
            Button x = MakeButton("Close", panel, null, null, null, new Vector2(110f, 110f));
            x.GetComponent<Image>().sprite = closeSprite;
            x.GetComponent<Image>().type = Image.Type.Simple;
            Anchor(x.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-34f, -76f));
            x.onClick.AddListener(Shut);

            RectTransform box = NewRect("Line", panel);
            TopRow(box, 200f, 140f, 62f);
            SetSliced(box.gameObject.AddComponent<Image>(), disabledSprite, 1.8f);
            line = MakeText("Text", box, 37, TextAnchor.MiddleCenter);
            Fill(line.rectTransform);
            line.rectTransform.offsetMin = new Vector2(32f, 8f);
            line.rectTransform.offsetMax = new Vector2(-32f, 0f);
            FitText(line, 26);

            Buttons = NewRect("Buttons", panel);
            TopRow(Buttons, 372f, 124f, 62f);
            prev = Arrow("Prev", 0f, -1);
            next = Arrow("Next", 1f, 1);
            Button open = MakeButton("Open", Buttons, " ", buttonSprite, null, new Vector2(556f, 124f));
            Anchor(open.GetComponent<RectTransform>(), new Vector2(0.5f, 0.5f), Vector2.zero);
            openText = open.GetComponentInChildren<Text>();
            open.onClick.AddListener(OnOpen);

            root.SetActive(false);
            TrackWindow(root, Shut);
        }

        private GameObject Arrow(string name, float side, int dir)
        {
            Button b = MakeButton(name, Buttons, dir < 0 ? "◀" : "▶", disabledSprite, null, new Vector2(150f, 124f));
            SetSliced(b.GetComponent<Image>(), disabledSprite, 1.8f);
            Anchor(b.GetComponent<RectTransform>(), new Vector2(side, 0.5f), Vector2.zero);
            ColorBlock c = b.colors;
            c.disabledColor = new Color(1f, 1f, 1f, 0.45f);
            b.colors = c;
            b.onClick.AddListener(() => Step(dir));
            return b.gameObject;
        }
    }
}
