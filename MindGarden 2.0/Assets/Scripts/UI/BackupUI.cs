using System;
using System.Collections;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 마음 기록 백업
    //  - [백업 만들기] 마음 기록과 일기, 꾸민 쪽과 사진을 비밀번호로 잠가 파일 하나에 담아요. 저장할 곳은 이용자가 골라요.
    //  - [백업 불러오기] 파일과 같은 비밀번호로 가져와요. 지금 있는 기록과 꾸민 날은 그대로 두고 없는 것만 더해요.
    //  - 예전에 만든 백업 코드(MGB1:로 시작하는 긴 글)도 붙여넣어서 열 수 있어요.
    //  - 파일과 비밀번호는 서버로 보내거나 저장하지 않아요. 비밀번호를 잊으면 아무도 열 수 없어요.
    public class BackupUI : GardenUIBase
    {
        [SerializeField] private SeedPickerUI messages;

        private Window window;
        private Text body, status, actText, otherText;
        private InputField first, second;
        private Button act, other;
        private GameObject paste;
        private bool making, busy;
        private string code = "";       // 붙여넣은 예전 코드
        private string file = "";       // 만든 파일 또는 고른 파일 (게임의 임시 폴더)

        protected override int SortingOrder { get { return 14; } }

        public void OpenMake() { Open(true); }
        public void OpenRestore() { Open(false); }

        private void Open(bool make)
        {
            if (busy) return;
            if (!DiaryStore.Ready) { messages.Toast("지금은 기록을 열 수 없어요.\n휴대폰을 다시 켠 뒤에 해 주세요."); return; }
            making = make;
            Forget();
            window.title.text = make ? "백업 만들기" : "백업 불러오기";
            body.text = make ? "마음 기록과 일기, 붙인 사진을 비밀번호로 잠가\n파일 하나에 담아요. 비밀번호를 잊으면 아무도 열 수 없어요."
                : "보관해 둔 백업 파일을 고르고\n만들 때 정한 비밀번호를 적어 주세요.";
            first.text = second.text = "";
            first.gameObject.SetActive(true);
            second.gameObject.SetActive(make);
            paste.SetActive(!make);
            status.text = make ? "비밀번호는 " + EmotionBackup.MinPasswordLength + "글자 이상으로 정해 주세요." : "아직 고른 파일이 없어요.";
            actText.text = make ? "만들기" : "불러오기";
            otherText.text = make ? "취소" : "파일 고르기";
            ShowWindow(window);
        }

        // 화면을 닫으면 비밀번호와 파일을 게임 안에 남기지 않아요
        private void Forget()
        {
            code = "";
            PhoneFiles.Forget(file);
            file = "";
        }

        private void Close()
        {
            if (busy) return;
            first.text = second.text = "";
            Forget();
            window.root.SetActive(false);
        }

        private void OnAct()
        {
            if (busy) return;
            if (making)
            {
                if (file.Length > 0) SaveFile();
                else if (EmotionRecords.Store.Entries.Count == 0 && !DiaryStore.HasAny) status.text = "아직 백업할 기록이 없어요.";
                else if (first.text.Length < EmotionBackup.MinPasswordLength) status.text = "비밀번호는 " + EmotionBackup.MinPasswordLength + "글자 이상으로 정해 주세요.";
                else if (first.text != second.text) status.text = "비밀번호 두 칸이 서로 달라요.";
                else StartCoroutine(Make(first.text));
            }
            else if (code.Length == 0 && file.Length == 0) status.text = "먼저 [파일 고르기]로 백업 파일을 골라 주세요.";
            else if (first.text.Length == 0) status.text = "백업할 때 정한 비밀번호를 적어 주세요.";
            else if (code.Length > 0) StartCoroutine(RestoreCode(first.text));
            else StartCoroutine(RestoreFile(first.text));
        }

        private void OnOther()
        {
            if (busy) return;
            if (making) Close(); else PickFile();
        }

        private void SetBusy(bool on)
        {
            busy = on;
            act.interactable = other.interactable = !on;
        }

        // ---------- 만들기 ----------

        private IEnumerator Make(string password)
        {
            SetBusy(true);
            status.text = "백업 파일을 만들고 있어요. 사진이 많으면 조금 걸려요.";
            yield return null;
            string path = PhoneFiles.Temp("mg_backup_new" + DiaryBackup.Extension);
            DiaryBackup.Source source = DiaryBackup.Collect();
            Task<int> work = Task.Run(() => DiaryBackup.Make(path, password, source));      // 계산하는 동안 화면이 멈추지 않게
            while (!work.IsCompleted) yield return null;
            SetBusy(false);
            if (work.IsFaulted)
            {
                Debug.LogWarning("[백업] 만들지 못했어요: " + work.Exception.GetBaseException().Message);
                PhoneFiles.Forget(path);
                status.text = "백업을 만들지 못했어요.\n휴대폰의 남은 공간을 확인하고 다시 해 주세요.";
                yield break;
            }
            file = path;
            first.text = second.text = "";
            first.gameObject.SetActive(false);
            second.gameObject.SetActive(false);
            body.text = "백업 파일을 만들었어요! (" + SizeOf(path) + (work.Result > 0 ? ", 사진 " + work.Result + "장" : "") + ")\n\n이제 저장할 곳을 골라 주세요. 휴대폰을 바꿀 때는\n구글 드라이브처럼 새 휴대폰에서도 열 수 있는\n나만 보는 곳이 좋아요.";
            status.text = "파일과 비밀번호가 모두 있어야 열 수 있어요.";
            actText.text = "저장할 곳 고르기";
        }

        private static string SizeOf(string path)
        {
            float mb = new System.IO.FileInfo(path).Length / 1048576f;
            return mb < 0.1f ? "0.1MB보다 작아요" : mb.ToString("0.0") + "MB";
        }

        private void SaveFile()
        {
            SetBusy(true);
            PhoneFiles.SaveFile(file, "MongiGarden_" + DateTime.Now.ToString("yyyyMMdd") + DiaryBackup.Extension, answer =>
            {
                SetBusy(false);
                if (answer == PhoneFiles.Answer.Cancelled) return;
                if (answer == PhoneFiles.Answer.Failed) { status.text = "저장하지 못했어요. 다른 곳을 골라 주세요."; return; }
                Close();
                messages.Toast("백업 파일을 저장했어요.\n비밀번호를 꼭 기억해 주세요.");
            });
        }

        // ---------- 불러오기 ----------

        private void PickFile()
        {
            SetBusy(true);
            string path = PhoneFiles.Temp("mg_backup_open" + DiaryBackup.Extension);
            PhoneFiles.OpenFile(path, answer =>
            {
                SetBusy(false);
                if (answer == PhoneFiles.Answer.Cancelled) return;
                bool good = false;
                try { good = answer == PhoneFiles.Answer.Done && DiaryBackup.Looks(path); }
                catch (Exception e) { Debug.LogWarning("[백업] " + e.Message); }
                if (!good)
                {
                    PhoneFiles.Forget(path);
                    status.text = "몽이네 정원의 백업 파일이 아니에요.\n이름이 " + DiaryBackup.Extension + "로 끝나는 파일을 골라 주세요.";
                    return;
                }
                code = "";
                file = path;
                status.text = "파일을 가져왔어요 (" + SizeOf(path) + ").\n비밀번호를 적고 [불러오기]를 눌러 주세요.";
            });
        }

        private void Paste()
        {
            if (busy) return;
            string t = (GUIUtility.systemCopyBuffer ?? "").Trim();
            bool good = t.StartsWith(EmotionBackup.Prefix, StringComparison.Ordinal);
            status.text = good ? "예전 코드를 붙여넣었어요 (" + t.Length + "글자).\n비밀번호를 적고 [불러오기]를 눌러 주세요."
                : "복사해 둔 백업 코드가 없어요.\n" + EmotionBackup.Prefix + "로 시작하는 글을 모두 복사해 주세요.";
            if (!good) return;
            Forget();
            code = t;
        }

        private IEnumerator RestoreCode(string password)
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
            Finish(EmotionRecords.Merge(entries), 0);
        }

        private IEnumerator RestoreFile(string password)
        {
            SetBusy(true);
            status.text = "기록을 여는 중이에요. 사진이 많으면 조금 걸려요.";
            yield return null;
            string path = file;

            // 1. 비밀번호를 확인하고 글을 읽어요
            Task<DiaryBackup.Content> look = Task.Run(() => DiaryBackup.Open(path, password, null));
            while (!look.IsCompleted) yield return null;
            if (look.IsFaulted) { Fail(look.Exception.GetBaseException()); yield break; }
            EmotionLog log = null;
            DiaryLog pages = null;
            try
            {
                log = JsonUtility.FromJson<EmotionLog>(Encoding.UTF8.GetString(look.Result.records));
                pages = JsonUtility.FromJson<DiaryLog>(Encoding.UTF8.GetString(look.Result.pages));
                DiaryStore.Fix(pages);
            }
            catch (Exception e) { Fail(e); yield break; }

            // 2. 이 휴대폰에서 꾸미지 않은 날의 사진만 가져와요
            HashSet<string> want = new HashSet<string>();
            foreach (DiaryPage p in pages.pages)
                if (!DiaryStore.All.pages.Exists(q => q.day == p.day))
                    foreach (DiaryItem i in p.items) if (i.kind == DiaryItem.Photo) want.Add(i.id);
            if (want.Count > 0)
            {
                DiaryStore.Vault vault = new DiaryStore.Vault();
                Task<DiaryBackup.Content> read = Task.Run(() => DiaryBackup.Open(path, password, (id, jpg) => { if (want.Contains(id)) vault.Write(id, jpg); }));
                while (!read.IsCompleted) yield return null;
                if (read.IsFaulted) { DiaryStore.Sweep(); Fail(read.Exception.GetBaseException()); yield break; }
            }

            // 3. 없는 것만 더해요
            SetBusy(false);
            int added = log != null && log.entries != null ? EmotionRecords.Merge(EmotionBackup.Sanitize(log.entries)) : 0;
            Finish(added, DiaryStore.Merge(pages));
        }

        private void Fail(Exception e)
        {
            SetBusy(false);
            Debug.LogWarning("[백업] 열지 못했어요: " + e.GetType().Name + " " + e.Message);
            status.text = e is CryptographicException ? "비밀번호가 맞지 않거나 파일이 손상됐어요."
                : e is System.IO.IOException ? "파일을 다 읽지 못했어요.\n휴대폰의 남은 공간을 확인하고 다시 해 주세요." : "파일을 여는 중 문제가 생겼어요.\n파일을 다시 골라 주세요.";
        }

        private void Finish(int entries, int pages)
        {
            Close();
            messages.Toast(entries + pages > 0 ? "마음 기록과 일기를 불러왔어요.\n원래 있던 것은 그대로예요." : "새로 더할 기록이 없었어요.\n이미 모두 이 휴대폰에 있어요.");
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
            TypingCare.Apply(f);
            return f;
        }

        protected override void Build(RectTransform canvas)
        {
            window = MakeWindow(canvas, "", 1060f, Close);
            KeepAboveKeyboard(window);
            RectTransform p = window.panel;
            body = MakeText("Body", p, 36, TextAnchor.UpperCenter);
            FontLook.Lines(body, 1.12f);
            TopRow(body.rectTransform, PanelTop + 104f, 380f, 60f);
            first = Password(p, "비밀번호", 338f);
            second = Password(p, "비밀번호 한 번 더", 462f);
            status = MakeText("Status", p, 32, TextAnchor.MiddleCenter);
            TopRow(status.rectTransform, 596f, 130f, 70f);
            FitText(status, 24);

            Button old = MakeButton("Paste", p, "예전 백업 코드 붙여넣기", disabledSprite, null, new Vector2(470f, 84f));
            SetSliced(old.GetComponent<Image>(), disabledSprite, 2.3f);
            FontLook.Size(old.GetComponentInChildren<Text>(), 31);
            Anchor(old.GetComponent<RectTransform>(), new Vector2(0.5f, 1f), new Vector2(0f, -478f));
            old.onClick.AddListener(Paste);
            paste = old.gameObject;

            other = MakeButton("Other", p, " ", pillSprite, null, new Vector2(400f, 132f));
            Anchor(other.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(80f, 90f));
            other.onClick.AddListener(OnOther);
            otherText = other.GetComponentInChildren<Text>();
            act = MakeButton("Act", p, " ", buttonSprite, disabledSprite, new Vector2(400f, 132f));
            Anchor(act.GetComponent<RectTransform>(), new Vector2(1f, 0f), new Vector2(-80f, 90f));
            act.onClick.AddListener(OnAct);
            actText = act.GetComponentInChildren<Text>();
            foreach (Text t in new[] { otherText, actText }) FitText(t, 28);
        }
    }
}
