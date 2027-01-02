using System;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace MindGarden
{
    // 구글 계정 연결과 정원 저장의 안내 창. 설정 창, 시작 화면, 저장(CloudSave)이 같이 써요.
    //  - 기다리는 동안에는 버튼 없이 글만 보여요.
    //  - 정원이 두 개면 언제나 물어보고, 묻지 않고 덮어쓰지 않아요.
    public class AccountUI : GardenUIBase
    {
        [SerializeField] private CloudSave cloud;
        [SerializeField] private AgeUI age;

        private GameObject window;
        private Text title, body, yesText, noText;
        private Button yes, no;
        private Action onYes, onNo;
        private CloudSave.Remote found;
        private bool working;

        protected override int SortingOrder { get { return 58; } }

        public CloudSave Cloud { get { return cloud; } }

        private void OnEnable() { cloud.ConflictFound += OnConflict; }
        private void OnDisable() { cloud.ConflictFound -= OnConflict; }

        private void OnConflict(CloudSave.Remote r) { found = r; }

        // 다른 휴대폰의 정원을 찾은 것은 다른 창이나 시작 화면, 튜토리얼이 끝난 뒤에 물어봐요
        protected override void Update()
        {
            base.Update();
            if (found == null || working || AnyWindowOpen || Hidden || TutorialState.Running || MeadowController.Active || VisitController.Active) return;
            CloudSave.Remote r = found;
            found = null;
            if (cloud.Now != CloudSave.State.Conflict) return;      // 그 사이에 이미 골랐어요
            Choose(r, null);
        }

        // ---------- 설정: 연결하기 ----------

        public void Connect()
        {
            if (working) return;
            if (ProgressStore.IsTesting) { Tell("시험용 정원이에요", "원래 정원으로 돌아간 뒤에\n연결해 주세요."); return; }
            age.CheckGoogle(ConnectNow);
        }

        private async void ConnectNow()
        {
            if (working) return;
            Wait("구글 계정에 연결하고 있어요.");
            LinkAnswer a = await AccountService.LinkAsync();
            if (this == null) return;
            if (a == LinkAnswer.UsedElsewhere)
            {
                Ask("이미 쓰던 계정이에요", "이 계정으로 바꾸면 이 휴대폰에서 맺은 친구 정보는 지워져요.\n마음 기록은 그대로 남아 있어요.", "바꾸기", "그만두기", () => Switch(null), Close);
                return;
            }
            if (a != LinkAnswer.Linked) { Explain(a); return; }
            await Look(null);
        }

        // ---------- 시작 화면: 이어하기 ----------

        /// <summary>새 휴대폰에서 원래 정원을 되찾아요. 저장된 정원이 없으면 startNew를 불러요.</summary>
        public void Continue(Action startNew)
        {
            if (working) return;
            if (ProgressStore.IsTesting) { Tell("시험용 정원이에요", "원래 정원으로 돌아간 뒤에\n눌러 주세요."); return; }
            age.CheckGoogle(() => ContinueNow(startNew));
        }

        private async void ContinueNow(Action startNew)
        {
            if (working) return;
            Wait("구글 계정에서 정원을 찾고 있어요.");
            LinkAnswer a = await AccountService.LinkAsync();
            if (this == null) return;
            if (a == LinkAnswer.UsedElsewhere) { Switch(startNew); return; }
            if (a != LinkAnswer.Linked) { Explain(a); return; }
            await Look(startNew);
        }

        private async void Switch(Action startNew)
        {
            Wait("원래 계정으로 바꾸고 있어요.");
            bool ok = await AccountService.SwitchAsync();
            if (this == null) return;
            if (!ok) { Tell("바꾸지 못했어요", "인터넷을 확인하고\n다시 해 주세요."); return; }
            await Look(startNew);
        }

        // 연결된 계정에 저장된 정원이 있는지 봐요
        private async Task Look(Action startNew)
        {
            Wait("저장된 정원을 찾고 있어요.");
            CloudSave.Remote r;
            try { r = await cloud.FetchAsync(); }
            catch (Exception e)
            {
                Debug.LogWarning("[계정] 저장된 정원을 확인하지 못했어요: " + e.Message);
                if (this != null) Tell("정원을 확인하지 못했어요", "인터넷을 확인하고\n다시 해 주세요.");
                return;
            }
            if (this == null) return;
            if (r != null)
            {
                if (startNew != null && !r.tooNew) Load(r); else Choose(r, startNew);
                return;
            }
            if (startNew != null)
            {
                Ask("저장된 정원이 없어요", "이 계정으로 연결해 두었어요.\n새 정원을 시작할까요?", "시작하기", null, async () =>
                {
                    Close();
                    startNew();
                    await cloud.UseThisAsync(0);
                }, null);
                return;
            }
            await Keep(0);
        }

        // ---------- 어느 정원을 쓸지 ----------

        private void Choose(CloudSave.Remote r, Action startNew)
        {
            if (r.tooNew)
            {
                Tell("앱을 업데이트해 주세요", "저장된 정원을 이 버전에서는 읽을 수 없어요.\n업데이트할 때까지 덮어쓰지 않을게요.");
                return;
            }
            Ask("어느 정원을 쓸까요?", "저장된 정원\n" + r.garden.Summary + "\n\n이 휴대폰의 정원\n" + CloudGarden.Now().Summary, "저장된 정원", "이 휴대폰 정원",
                () => Ask("저장된 정원을 불러올까요?", "이 휴대폰의 정원은 저장된 정원으로 바뀌어요.\n마음 기록은 그대로예요.", "불러오기", "뒤로", () => Load(r), () => Choose(r, startNew)),
                () => Ask("이 휴대폰의 정원을 쓸까요?", "서버에 저장된 정원은 사라지고\n되돌릴 수 없어요.", "쓰기", "뒤로", async () => await Keep(r.rev), () => Choose(r, startNew)));
        }

        private async void Load(CloudSave.Remote r)
        {
            Wait("정원을 불러오고 있어요.\n곧 게임이 다시 시작돼요.");
            try { await cloud.UseRemoteAsync(r); }
            catch (Exception e)
            {
                Debug.LogWarning("[계정] 정원을 불러오지 못했어요: " + e.Message);
                if (this != null) Tell("불러오지 못했어요", "인터넷을 확인하고\n다시 해 주세요.");
            }
        }

        private async Task Keep(long over)
        {
            Wait("정원을 저장하고 있어요.");
            bool ok = await cloud.UseThisAsync(over);
            if (this == null) return;
            if (ok) Tell("정원을 저장했어요", "이제 휴대폰을 바꿔도\n같은 구글 계정으로 되찾을 수 있어요.");
            else Tell("연결은 되었어요", "아직 정원을 저장하지 못했어요.\n인터넷이 되면 저절로 저장할게요.");
        }

        // ---------- 설정: 지금 저장, 끊기, 지우기 ----------

        public async void SaveNow()
        {
            if (working) return;
            if (cloud.Now == CloudSave.State.Conflict) { await Look(null); return; }
            Wait("정원을 저장하고 있어요.");
            bool ok = await cloud.SaveNowAsync();
            if (this == null) return;
            if (ok) Tell("정원을 저장했어요", "마지막 저장  " + CloudSave.LastSaved);
            else Tell("저장하지 못했어요", "인터넷을 확인해 주세요.\n나중에 저절로 다시 저장할게요.");
        }

        public void AskDisconnect()
        {
            Ask("연결을 끊을까요?", "서버에 저장한 정원은 지워지고\n이 휴대폰의 정원과 친구는 그대로예요.", "끊기", "그대로 두기", async () =>
            {
                Wait("연결을 끊고 있어요.");
                bool ok = await cloud.StopAsync() && await AccountService.UnlinkAsync();
                if (this == null) return;
                if (ok) Tell("연결을 끊었어요", "이제 정원은\n이 휴대폰에만 저장돼요.");
                else Tell("끊지 못했어요", "인터넷을 확인하고\n다시 해 주세요.");
            }, Close);
        }

        public void AskDelete()
        {
            Ask("계정을 지울까요?", "서버에 저장한 정원, 친구, 받은 인사가\n모두 사라지고 되돌릴 수 없어요.\n이 휴대폰의 정원과 마음 기록은 그대로예요.", "지우기", "그대로 두기", async () =>
            {
                Wait("지우고 있어요.\n본인 확인을 위해 구글 계정을 한 번 더 골라 주세요.");
                LinkAnswer a = await AccountService.DeleteAsync();
                if (this == null) return;
                if (a == LinkAnswer.Linked)
                {
                    cloud.Forget();
                    Tell("계정을 지웠어요", "서버에 있던 것을 모두 지웠어요.");
                }
                else if (a == LinkAnswer.UsedElsewhere) Tell("다른 계정이에요", "연결했던 구글 계정을 골라 주세요.");
                else Explain(a);
            }, Close);
        }

        private void Explain(LinkAnswer a)
        {
            if (a == LinkAnswer.Cancelled) Close();
            else if (a == LinkAnswer.NoAccount) Tell("구글 계정이 없어요", "휴대폰 설정에서 구글 계정을\n먼저 추가해 주세요.");
            else if (a == LinkAnswer.NotReady) Tell("지금은 쓸 수 없어요", "이 버전에서는 구글 로그인을\n쓸 수 없어요.");
            else if (a == LinkAnswer.Offline) Tell("인터넷이 되지 않아요", "연결을 확인하고\n다시 해 주세요.");
            else Tell("잘 되지 않았어요", "잠시 뒤에 다시 해 주세요.\n계속 안 되면 [설정 > 안내]에서 문의해 주세요." + (string.IsNullOrEmpty(AccountService.Trouble) ? "" : "\n(번호 " + AccountService.Trouble + ")"));
        }

        // ---------- 창 ----------

        private void Wait(string text)
        {
            working = true;
            Show("잠시만요", text, null, null, null, null);
        }

        private void Tell(string head, string text) { Ask(head, text, "확인", null, Close, null); }

        private void Ask(string head, string text, string yesLabel, string noLabel, Action accepted, Action refused)
        {
            working = false;
            Show(head, text, yesLabel, noLabel, accepted, refused);
        }

        private void Show(string head, string text, string yesLabel, string noLabel, Action accepted, Action refused)
        {
            title.text = head;
            body.text = text;
            onYes = accepted;
            onNo = refused;
            yes.gameObject.SetActive(yesLabel != null);
            no.gameObject.SetActive(noLabel != null);
            yesText.text = yesLabel;
            noText.text = noLabel;
            RectTransform y = yes.GetComponent<RectTransform>();
            Anchor(y, new Vector2(noLabel != null ? 1f : 0.5f, 0f), new Vector2(noLabel != null ? -80f : 0f, 60f));
            window.SetActive(true);
        }

        // 뒤로 가기: 왼쪽 버튼과 같아요. 버튼이 하나면 그 버튼, 저장하거나 불러오는 중이면 그대로 기다려요
        private void OnBack()
        {
            if (no.gameObject.activeSelf) { if (onNo != null) onNo(); }
            else if (yes.gameObject.activeSelf && onYes != null) onYes();
        }

        private void Close()
        {
            working = false;
            window.SetActive(false);
        }

        protected override void Build(RectTransform canvas)
        {
            RectTransform root = NewRect("Window", canvas);
            Fill(root);
            window = root.gameObject;
            root.gameObject.AddComponent<Image>().color = new Color(0.1f, 0.12f, 0.06f, 0.42f);      // 뒤는 누를 수 없어요
            RectTransform holder = NewRect("Holder", root);
            KeepSafe(holder);
            RectTransform panel = MakePanel("Panel", 700f);
            panel.SetParent(holder, false);

            title = MakeText("Title", panel, 48, TextAnchor.MiddleCenter);
            TopRow(title.rectTransform, PanelTop + 4f, 72f, 100f);
            FitText(title, 32);
            body = MakeText("Body", panel, 36, TextAnchor.MiddleCenter);
            TopRow(body.rectTransform, PanelTop + 88f, 300f, 70f);
            FitText(body, 26);

            no = MakeButton("No", panel, " ", disabledSprite, null, new Vector2(400f, 132f));
            Anchor(no.GetComponent<RectTransform>(), new Vector2(0f, 0f), new Vector2(80f, 60f));
            no.onClick.AddListener(() => { if (onNo != null) onNo(); });
            noText = no.GetComponentInChildren<Text>();
            FitText(noText, 28);
            yes = MakeButton("Yes", panel, " ", buttonSprite, null, new Vector2(400f, 132f));
            yes.onClick.AddListener(() => { if (onYes != null) onYes(); });
            yesText = yes.GetComponentInChildren<Text>();
            FitText(yesText, 28);

            window.SetActive(false);
            TrackWindow(window, OnBack);
        }
    }
}
