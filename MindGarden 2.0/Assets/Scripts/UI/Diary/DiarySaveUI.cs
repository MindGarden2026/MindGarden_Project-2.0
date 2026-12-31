using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 하루의 일기를 사진으로 만들어 휴대폰 앨범에 저장해요.
    //  - 꾸민 날은 꾸민 쪽 그대로, 꾸미지 않은 날은 줄 공책에 글을 적은 모습으로 저장해요.
    //  - 글이 길어 한 장에 다 들어가지 않으면 글만 적은 쪽을 더 저장해요. 일기 글을 빼고 저장할 수도 있어요.
    //  - 앨범에 저장한 사진은 게임이 잠가 주지 못해요. 그래서 저장하기 전에 알려 줘요.
    // 찍는 방법은 PhotoUI의 인화실과 같아요: 정원에서 아주 먼 곳의 종이를 카메라로 한 번 찍어요.
    public class DiarySaveUI : GardenUIBase
    {
        [SerializeField] private DiaryArt art;
        [SerializeField] private SeedPickerUI messages;

        private const float Sharp = 1.5f, SmallWidth = 430f, WordsTop = 205f;
        private const int PaperLayer = 5, MostSheets = 10;

        private Window window;
        private RectTransform small;
        private DiaryPageView smallView, paperView;
        private Text wordsText, countText, saveText;
        private Button saveButton, wordsButton;
        private DateTime day;
        private bool words, busy;

        private class Sheet { public DiaryPage page; public string own; }
        private readonly List<Sheet> sheets = new List<Sheet>();

        private GameObject darkroom;
        private Camera paperCam;
        private RectTransform paper;

        protected override int SortingOrder { get { return 18; } }

        public void Open(DateTime date)
        {
            if (busy) return;
            day = date.Date;
            words = true;
            saveText.text = "앨범에 저장";
            saveButton.interactable = true;
            ShowWindow(window);
            Refresh();
        }

        public bool IsOpen { get { return window.root.activeSelf; } }
        public void Shut() { if (IsOpen) Close(); }

        private void Close()
        {
            StopAllCoroutines();
            busy = false;
            darkroom.SetActive(false);
            paperCam.targetTexture = null;
            DiaryPageView.Clear(small);
            DiaryPageView.Clear(paper);
            window.root.SetActive(false);
        }

        // ---------- 저장할 쪽 정하기 ----------

        private void Refresh()
        {
            Collect();
            smallView.own = sheets[0].own;
            smallView.Draw(small, sheets[0].page, day);
            bool any = EmotionRecords.OfDay(day).Exists(e => !string.IsNullOrEmpty(e.memo));
            wordsButton.gameObject.SetActive(any);
            wordsText.text = words ? "일기 글 넣기: 켜짐" : "일기 글 넣기: 꺼짐";
            countText.text = sheets.Count > 1 ? "글이 길어서 " + sheets.Count + "장으로 저장해요." : "";
        }

        private void Collect()
        {
            sheets.Clear();
            StringBuilder sb = new StringBuilder();
            foreach (EmotionEntry e in EmotionRecords.OfDay(day))
                if (!string.IsNullOrEmpty(e.memo)) sb.Append(sb.Length > 0 ? "\n\n" : "").Append(string.IsNullOrEmpty(e.ask) ? "" : e.ask + "\n").Append(e.memo);
            string all = words ? sb.ToString() : "";

            DiaryPage made = DiaryStore.PageOf(day);
            if (made != null)
            {
                DiaryPage p = made.Clone();
                bool auto = p.AutoWords;
                if (!words)
                {
                    p.noWords = true;
                    p.items.RemoveAll(i => i.kind == DiaryItem.Words && i.entry != 0);
                }
                sheets.Add(new Sheet { page = p });
                // 꾸민 쪽에 다 들어가면 그 한 장으로 끝이에요. 일부러 골라 붙인 날도 고른 글만 저장해요
                if (!auto || all.Length == 0 || TextRuler.Room(countText, all, 24, 710f, DiaryPage.Height - 46f - p.textTop) >= all.Length) return;
            }
            const float high = DiaryPage.Height - 46f - WordsTop;
            while (sheets.Count < MostSheets && (all.Length > 0 || sheets.Count == 0))
            {
                string part = all;
                if (all.Length > 0 && TextRuler.Room(countText, all, 28, 710f, high) < all.Length)
                {
                    int n = Mathf.Clamp(TextRuler.Room(countText, all, 32, 710f, high), 1, all.Length), gap = all.LastIndexOfAny(new[] { ' ', '\n' }, n - 1);
                    if (gap > n / 2) n = gap + 1;       // 낱말 가운데서 끊지 않아요
                    part = all.Substring(0, n);
                }
                all = all.Substring(part.Length).TrimStart();
                sheets.Add(new Sheet { page = new DiaryPage { textTop = WordsTop, paper = made != null ? made.paper : "line" }, own = part.TrimEnd() });
            }
        }

        // ---------- 저장하기 ----------

        private void Save()
        {
            if (!busy) StartCoroutine(SaveAll());
        }

        private IEnumerator SaveAll()
        {
            busy = true;
            saveButton.interactable = false;
            saveText.text = "만들고 있어요";
            string name = "MongiDiary_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
            PhotoStore.Result result = PhotoStore.Result.Done;
            int w = Mathf.RoundToInt(DiaryPage.Width * Sharp), h = Mathf.RoundToInt(DiaryPage.Height * Sharp);
            for (int i = 0; i < sheets.Count && result == PhotoStore.Result.Done; i++)
            {
                RenderTexture film = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                film.antiAliasing = 4;
                paperCam.targetTexture = film;
                darkroom.SetActive(true);
                paperView.own = sheets[i].own;
                paperView.Draw(paper, sheets[i].page, day);
                foreach (Transform t in paper.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = PaperLayer;
                yield return null;
                Canvas.ForceUpdateCanvases();
                yield return new WaitForEndOfFrame();

                RenderTexture before = RenderTexture.active;
                RenderTexture.active = film;
                Texture2D shot = new Texture2D(w, h, TextureFormat.RGB24, false);
                shot.ReadPixels(new Rect(0f, 0f, w, h), 0, 0);
                shot.Apply(false);
                RenderTexture.active = before;
                paperCam.targetTexture = null;
                darkroom.SetActive(false);
                film.Release();
                Destroy(film);
                byte[] jpg = shot.EncodeToJPG(92);
                Destroy(shot);
                yield return PhotoStore.Save(jpg, name + (sheets.Count > 1 ? "_" + (i + 1) : "") + ".jpg", r => result = r);
            }
            busy = false;
            if (result == PhotoStore.Result.Done)
            {
                int many = sheets.Count;
                Close();
                AudioManager.Play(SfxId.Success);
                messages.Toast((many > 1 ? many + "장을 " : "") + "휴대폰 앨범에 저장했어요.\n[몽이네 정원] 폴더에 있어요.");
                yield break;
            }
            saveText.text = "앨범에 저장";
            saveButton.interactable = true;
            messages.Toast(result == PhotoStore.Result.NoPermission ? "사진 저장을 허용하면 담을 수 있어요." : "저장하지 못했어요.\n휴대폰의 남은 공간을 확인해 주세요.");
        }

        // ---------- 화면 만들기 ----------

        protected override void Build(RectTransform canvas)
        {
            window = MakeWindow(canvas, "사진으로 저장", 1240f, Close);
            RectTransform p = window.panel;
            RectTransform box = NewRect("Box", p);
            box.sizeDelta = new Vector2(SmallWidth, SmallWidth * DiaryPage.Height / DiaryPage.Width);
            Anchor(box, new Vector2(0.5f, 1f), new Vector2(0f, -204f));
            RectTransform sh = NewRect("Shade", box);
            Fill(sh);
            sh.offsetMin = new Vector2(-18f, -26f);
            sh.offsetMax = new Vector2(18f, 12f);
            Image shade = sh.gameObject.AddComponent<Image>();
            shade.sprite = art.shadow;
            shade.color = new Color(0.24f, 0.15f, 0.07f, 0.4f);
            shade.raycastTarget = false;
            small = NewRect("Page", box);
            small.sizeDelta = new Vector2(DiaryPage.Width, DiaryPage.Height);
            Anchor(small, new Vector2(0f, 1f), Vector2.zero);
            small.localScale = Vector3.one * (SmallWidth / DiaryPage.Width);
            small.gameObject.AddComponent<RectMask2D>();
            smallView = new DiaryPageView(art, MakeText);

            countText = MakeText("Count", p, 31, TextAnchor.MiddleCenter);
            TopRow(countText.rectTransform, 776f, 46f, 70f);
            wordsButton = MakeButton("Words", p, " ", disabledSprite, null, new Vector2(460f, 92f));
            SetSliced(wordsButton.GetComponent<Image>(), disabledSprite, 2.1f);
            Anchor(wordsButton.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0f, -828f));
            wordsText = wordsButton.GetComponentInChildren<Text>();
            FontLook.Size(wordsText, 34);
            wordsButton.onClick.AddListener(() => { if (busy) return; words = !words; Refresh(); });

            Text tell = MakeText("Tell", p, 30, TextAnchor.MiddleCenter);
            tell.text = "앨범의 사진은 잠기지 않아요.\n이 휴대폰을 함께 보는 사람이 볼 수 있어요.";
            tell.color = TextSoft;
            TopRow(tell.rectTransform, 930f, 92f, 60f);
            saveButton = MakeButton("Save", p, "앨범에 저장", buttonSprite, disabledSprite, new Vector2(620f, 134f));
            Anchor(saveButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 64f));
            saveText = saveButton.GetComponentInChildren<Text>();
            saveButton.onClick.AddListener(Save);
            BuildDarkroom();
        }

        private void OnDestroy() { if (darkroom != null) Destroy(darkroom); }

        private void BuildDarkroom()
        {
            const float unit = 0.01f;
            darkroom = new GameObject("DiaryDarkroom");
            darkroom.transform.position = new Vector3(0f, -3200f, 0f);
            paperCam = new GameObject("PaperCamera").AddComponent<Camera>();
            paperCam.transform.SetParent(darkroom.transform, false);
            paperCam.transform.localPosition = new Vector3(0f, 0f, -5f);
            paperCam.orthographic = true;
            paperCam.orthographicSize = DiaryPage.Height * unit * 0.5f;
            paperCam.nearClipPlane = 0.1f;
            paperCam.farClipPlane = 10f;
            paperCam.clearFlags = CameraClearFlags.SolidColor;
            paperCam.backgroundColor = Color.white;
            paperCam.cullingMask = 1 << PaperLayer;

            GameObject go = new GameObject("Paper", typeof(Canvas), typeof(CanvasScaler));
            go.layer = PaperLayer;
            go.transform.SetParent(darkroom.transform, false);
            Canvas c = go.GetComponent<Canvas>();
            c.renderMode = RenderMode.WorldSpace;
            c.worldCamera = paperCam;
            go.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;      // 크게 찍어도 글자가 흐려지지 않게
            RectTransform r = go.GetComponent<RectTransform>();
            r.sizeDelta = new Vector2(DiaryPage.Width, DiaryPage.Height);
            r.localScale = Vector3.one * unit;
            paper = NewRect("Page", r);
            Fill(paper);
            paper.gameObject.layer = PaperLayer;
            paperView = new DiaryPageView(art, MakeText);
            darkroom.SetActive(false);
        }
    }
}
