using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 마음 기록 백업
    //  - [백업 만들기] 비밀번호로 잠근 긴 코드를 만들어요. 복사하거나 공유해서 직접 보관해요.
    //  - [백업 불러오기] 복사한 코드와 같은 비밀번호로 기록을 가져와요. 지금 있는 기록은 지우지 않고 없는 것만 더해요.
    //  - 코드와 비밀번호는 서버로 보내거나 저장하지 않아요. 비밀번호를 잊으면 아무도 열 수 없어요.
    public class BackupUI : GardenUIBase
    {
        [SerializeField] private SeedPickerUI messages;

        private Window window;
        private Text body, status, actText, otherText;
        private InputField first, second;
        private Button act, other;
        private bool making, busy;
        private string code = "";       // 만든 코드 또는 붙여넣은 코드

        protected override int SortingOrder { get { return 14; } }

        public void OpenMake() { Open(true); }
        public void OpenRestore() { Open(false); }

        private void Open(bool make)
        {
            if (busy) return;
            making = make;
            code = "";
            window.title.text = make ? "백업 만들기" : "백업 불러오기";
            body.text = make ? "마음 기록과 일기를 비밀번호로 잠가 담아요.\n비밀번호를 잊으면 아무도 열 수 없어요."
                : "보관해 둔 백업 코드를 모두 복사한 뒤\n[붙여넣기]를 눌러 주세요.";
            first.text = second.text = "";
            first.gameObject.SetActive(true);
            second.gameObject.SetActive(make);
            status.text = make ? "비밀번호는 " + EmotionBackup.MinPasswordLength + "글자 이상으로 정해 주세요." : "아직 붙여넣은 코드가 없어요.";
            actText.text = make ? "만들기" : "불러오기";
            otherText.text = make ? "취소" : "붙여넣기";
            ShowWindow(window);
        }

        private void Close()
        {
            if (busy) return;
            first.text = second.text = code = "";       // 화면을 닫으면 비밀번호와 코드를 남기지 않아요
            window.root.SetActive(false);
        }

        private void OnAct()
        {
            if (busy) return;
            if (making)
            {
                if (code.Length > 0) Share();
                else if (EmotionRecords.Store.Entries.Count == 0) status.text = "아직 백업할 마음 기록이 없어요.";
                else if (first.text.Length < EmotionBackup.MinPasswordLength) status.text = "비밀번호는 " + EmotionBackup.MinPasswordLength + "글자 이상으로 정해 주세요.";
                else if (first.text != second.text) status.text = "비밀번호 두 칸이 서로 달라요.";
                else StartCoroutine(Make(first.text));
            }
            else if (code.Length == 0) status.text = "먼저 [붙여넣기]로 코드를 가져와 주세요.";
            else if (first.text.Length == 0) status.text = "백업할 때 정한 비밀번호를 적어 주세요.";
            else StartCoroutine(Restore(first.text));
        }

        private void OnOther()
        {
            if (busy) return;
            if (making)
            {
                if (code.Length == 0) { Close(); return; }
                GUIUtility.systemCopyBuffer = code;
                messages.Toast("백업 코드를 복사했어요.\n나만 보는 곳에 보관해 주세요.");
                return;
            }
            code = (GUIUtility.systemCopyBuffer ?? "").Trim();
            status.text = code.Length == 0 ? "복사해 둔 글이 없어요. 백업 코드를 먼저 복사해 주세요."
                : !code.StartsWith(EmotionBackup.Prefix) ? "백업 코드가 아닌 것 같아요. " + EmotionBackup.Prefix + "로 시작하는 글을 복사해 주세요."
                : "코드를 붙여넣었어요 (" + code.Length + "글자).\n비밀번호를 적고 [불러오기]를 눌러 주세요.";
            if (!code.StartsWith(EmotionBackup.Prefix)) code = "";
        }

        private void SetBusy(bool on)
        {
            busy = on;
            act.interactable = other.interactable = !on;
        }

        private IEnumerator Make(string password)
        {
            SetBusy(true);
            status.text = "백업 코드를 만들고 있어요.";
            yield return null;
            yield return null;      // 계산이 잠깐 걸려서 글이 먼저 보이게 해요
            int count = EmotionRecords.Store.Entries.Count;
            string made = "";
            try { made = EmotionBackup.CreateCode(EmotionRecords.Store.Entries, password); }
            catch (Exception e) { Debug.LogWarning("[백업] 코드를 만들지 못했어요: " + e.Message); }
            yield return null;
            // 만든 코드가 정말 열리는지 바로 확인해요 (못 여는 백업을 믿지 않게)
            List<EmotionEntry> check;
            string error;
            bool good = made.Length > 0 && EmotionBackup.TryRestore(made, password, out check, out error) && check.Count == count;
            SetBusy(false);
            if (!good) { status.text = "백업을 만들지 못했어요. 잠시 뒤에 다시 해 주세요."; yield break; }
            code = made;
            first.text = second.text = "";
            first.gameObject.SetActive(false);
            second.gameObject.SetActive(false);
            body.text = "백업 코드를 만들었어요!\n\n아주 긴 글이에요. 복사하거나 공유해서\n메모 앱이나 [나와의 채팅]처럼\n나만 보는 곳에 보관해 주세요.";
            status.text = "코드와 비밀번호가 모두 있어야 열 수 있어요.";
            actText.text = "공유하기";
            otherText.text = "복사하기";
        }

        private IEnumerator Restore(string password)
        {
            SetBusy(true);
            status.text = "기록을 여는 중이에요.";
            yield return null;
            yield return null;
            List<EmotionEntry> entries;
            string error;
            bool good = EmotionBackup.TryRestore(code, password, out entries, out error);
            SetBusy(false);
            if (!good) { status.text = error; yield break; }
            int added = EmotionRecords.Merge(entries);
            Close();
            messages.Toast(added > 0 ? "마음 기록을 불러왔어요.\n원래 있던 기록은 그대로예요." : "새로 더할 기록이 없었어요.\n이미 모두 이 기기에 있어요.");
        }

        private void Share()
        {
            if (TryShare(code)) return;
            GUIUtility.systemCopyBuffer = code;
            messages.Toast("공유 창을 열 수 없어서 복사했어요.");
        }

        // 안드로이드의 공유 창 (카카오톡 나와의 채팅, 메모, 메일 등)
        private static bool TryShare(string text)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (AndroidJavaClass player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (AndroidJavaObject activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (AndroidJavaObject intent = new AndroidJavaObject("android.content.Intent"))
                using (AndroidJavaClass intentClass = new AndroidJavaClass("android.content.Intent"))
                {
                    intent.Call<AndroidJavaObject>("setAction", "android.intent.action.SEND").Dispose();
                    intent.Call<AndroidJavaObject>("setType", "text/plain").Dispose();
                    intent.Call<AndroidJavaObject>("putExtra", "android.intent.extra.TEXT", text).Dispose();
                    using (AndroidJavaObject chooser = intentClass.CallStatic<AndroidJavaObject>("createChooser", intent, "백업 코드 보관하기"))
                        activity.Call("startActivity", chooser);
                }
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[백업] 공유 창을 열지 못했어요: " + e.Message);
                return false;
            }
#else
            return false;
#endif
        }

        // ---------- 화면 만들기 ----------

        private InputField Password(RectTransform panel, string hint, float top)
        {
            RectTransform box = NewRect("Password", panel);
            TopRow(box, top, 108f, 100f);
            Image bg = box.gameObject.AddComponent<Image>();
            SetSliced(bg, disabledSprite, 1.9f);
            Text empty = MakeText("Placeholder", box, 34, TextAnchor.MiddleLeft), text = MakeText("Text", box, 34, TextAnchor.MiddleLeft);
            empty.text = hint;
            empty.color = new Color(TextDark.r, TextDark.g, TextDark.b, 0.55f);
            text.supportRichText = false;
            foreach (Text t in new[] { empty, text })
            {
                Fill(t.rectTransform);
                t.rectTransform.offsetMin = new Vector2(44f, 12f);
                t.rectTransform.offsetMax = new Vector2(-44f, -8f);
            }
            InputField f = box.gameObject.AddComponent<InputField>();
            f.targetGraphic = bg;
            f.textComponent = text;
            f.placeholder = empty;
            f.contentType = InputField.ContentType.Password;
            f.characterLimit = 64;
            return f;
        }

        protected override void Build(RectTransform canvas)
        {
            window = MakeWindow(canvas, "", 1060f, Close);
            KeepAboveKeyboard(window);
            RectTransform p = window.panel;
            body = MakeText("Body", p, 36, TextAnchor.UpperCenter);
            FontLook.Lines(body, 1.12f);
            TopRow(body.rectTransform, PanelTop + 104f, 330f, 70f);
            first = Password(p, "비밀번호", 338f);
            second = Password(p, "비밀번호 한 번 더", 462f);
            status = MakeText("Status", p, 32, TextAnchor.MiddleCenter);
            TopRow(status.rectTransform, 596f, 150f, 70f);
            FitText(status, 24);

            other = MakeButton("Other", p, " ", pillSprite, null, new Vector2(400f, 132f));
            Anchor(other.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(80f, 90f));
            other.onClick.AddListener(OnOther);
            otherText = other.GetComponentInChildren<Text>();
            act = MakeButton("Act", p, " ", buttonSprite, disabledSprite, new Vector2(400f, 132f));
            Anchor(act.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-80f, 90f));
            act.onClick.AddListener(OnAct);
            actText = act.GetComponentInChildren<Text>();
        }
    }
}
