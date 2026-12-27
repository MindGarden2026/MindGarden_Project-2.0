using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Firebase;
using Firebase.Auth;
using Firebase.Firestore;
using UnityEditor;
using UnityEngine;

namespace MindGarden
{
    // 혼자서 친구 기능을 시험하는 도구 (에디터 전용, 출시 빌드에는 들어가지 않아요)
    //  - 서버에 "시험 상대" 한 명을 만들어요. 나와 다른 번호로 따로 로그인해요.
    //  - ▶ 상태에서 친구 기능을 켠 뒤, 메뉴 MindGarden → 서버 시험을 쓰세요. 결과는 Console에 나와요.
    public static class ServerTestPartner
    {
        private const string Root = "MindGarden/서버 시험/";

        private class Partner
        {
            public FirebaseFirestore db;
            public string uid, code;
            public DocumentReference User(string id) { return db.Collection("users").Document(id); }
            public DocumentReference Request(string from, string to) { return db.Collection("friendRequests").Document(from + "_" + to); }
        }

        [MenuItem(Root + "1. 시험 상대 만들기 (코드 보기)", false, 1)]
        private static void Make() { Run((p, me) => Task.CompletedTask, "준비됐어요"); }

        [MenuItem(Root + "2. 시험 상대가 나에게 친구 요청", false, 2)]
        private static void Ask()
        {
            Run(async (p, me) =>
            {
                if (await IsFriend(p, me)) throw new Explain("이미 친구예요. 친구를 끊고 다시 눌러 주세요.");
                if (await HasRequest(p, p.uid, me)) throw new Explain("이미 나에게 요청을 보냈어요. [친구] 창의 받은 요청을 확인해 주세요.");
                await p.Request(p.uid, me).SetAsync(new Dictionary<string, object> { { "from", p.uid }, { "to", me }, { "createdAt", FieldValue.ServerTimestamp } });
            }, "나에게 친구 요청을 보냈어요");
        }

        [MenuItem(Root + "3. 시험 상대가 내 요청을 수락", false, 3)]
        private static void Accept()
        {
            Run(async (p, me) =>
            {
                if (await IsFriend(p, me)) throw new Explain("이미 친구예요. 친구를 끊고 다시 눌러 주세요.");
                if (!await HasRequest(p, me, p.uid)) throw new Explain("내가 보낸 요청이 없어요. [친구] 창에서 이 코드로 먼저 요청해 주세요: " + p.code.Substring(0, 4) + "-" + p.code.Substring(4));
                WriteBatch b = p.db.StartBatch();
                b.Set(p.User(p.uid).Collection("friends").Document(me), new Dictionary<string, object> { { "since", FieldValue.ServerTimestamp }, { "favorite", false } });
                b.Set(p.User(me).Collection("friends").Document(p.uid), new Dictionary<string, object> { { "since", FieldValue.ServerTimestamp }, { "favorite", false } });
                b.Delete(p.Request(me, p.uid));
                await b.CommitAsync();
            }, "내 요청을 수락했어요");
        }

        [MenuItem(Root + "4. 시험 상대가 나를 차단", false, 4)]
        private static void Block()
        {
            Run((p, me) =>
            {
                WriteBatch b = p.db.StartBatch();
                b.Set(p.User(p.uid).Collection("blocks").Document(me), new Dictionary<string, object> { { "adj", 0 }, { "animal", 0 }, { "at", FieldValue.ServerTimestamp } });
                b.Delete(p.User(p.uid).Collection("friends").Document(me));
                b.Delete(p.User(me).Collection("friends").Document(p.uid));
                b.Delete(p.Request(p.uid, me));
                b.Delete(p.Request(me, p.uid));
                return b.CommitAsync();
            }, "나를 차단했어요. 이제 이 코드로 요청하면 \"찾을 수 없는 코드\"가 나와야 해요");
        }

        [MenuItem(Root + "5. 시험 상대가 차단 풀기", false, 5)]
        private static void Unblock() { Run((p, me) => p.User(p.uid).Collection("blocks").Document(me).DeleteAsync(), "차단을 풀었어요"); }

        // 규칙이 제대로 막는지: 남의 자리에 몰래 쓰거나 읽어 봐요. 모두 막혀야 정상이에요
        [MenuItem(Root + "6. 보안 규칙 점검 (모두 막혀야 정상)", false, 20)]
        private static void Guard()
        {
            Run(async (p, me) =>
            {
                int open = 0;
                open += await Tries("요청 없이 친구 되기", p.User(p.uid).Collection("friends").Document("nobody").SetAsync(new Dictionary<string, object> { { "since", FieldValue.ServerTimestamp }, { "favorite", false } }));
                open += await Tries("남의 프로필 고치기", p.User(me).SetAsync(new Dictionary<string, object> { { "adj", 0 } }));
                open += await Tries("내 이름에 글 넣기", p.User(p.uid).UpdateAsync("name", "아무 글"));
                open += await Tries("남의 친구 목록 읽기", p.User(me).Collection("friends").GetSnapshotAsync(Source.Server));
                open += await Tries("남의 차단 목록 읽기", p.User(me).Collection("blocks").GetSnapshotAsync(Source.Server));
                open += await Tries("모든 사람 훑어보기", p.db.Collection("users").Limit(5).GetSnapshotAsync(Source.Server));
                open += await Tries("모든 코드 훑어보기", p.db.Collection("friendCodes").Limit(5).GetSnapshotAsync(Source.Server));
                open += await Tries("신고 읽기", p.db.Collection("reports").Limit(5).GetSnapshotAsync(Source.Server));
                open += await Tries("코드 하나 더 갖기", p.db.Collection("friendCodes").Document(PlayerProfile.RandomFriendCode()).SetAsync(new Dictionary<string, object> { { "uid", p.uid } }));
                open += await Tries("엉뚱한 곳에 쓰기", p.db.Collection("connectionTest").Document(p.uid).SetAsync(new Dictionary<string, object> { { "a", 1 } }));
                DocumentSnapshot friend = await p.User(p.uid).Collection("friends").Document(me).GetSnapshotAsync(Source.Server);
                if (!friend.Exists)
                {
                    open += await Tries("친구가 아닌데 정원 보기", p.db.Collection("gardens").Document(me).GetSnapshotAsync(Source.Server));
                    open += await Tries("친구가 아닌데 방명록 쓰기", p.db.Collection("guestbooks").Document(me).Collection("entries").Document(p.uid).SetAsync(new Dictionary<string, object> { { "adj", 0 }, { "animal", 0 }, { "phraseId", "hi" }, { "stickerId", "" }, { "createdAt", FieldValue.ServerTimestamp } }));
                }
                else Debug.Log("[서버 시험] 지금은 친구라서 정원과 방명록 점검은 건너뛰었어요. 친구를 끊고 다시 하면 점검해요.");
                if (open == 0) Debug.Log("[서버 시험] 모두 막혔어요. 보안 규칙이 제대로 게시됐어요.");
                else Debug.LogError("[서버 시험] " + open + "가지가 막히지 않았거나 확인되지 않았어요. 위의 노란 줄을 보고, server/firestore.rules를 콘솔에 게시했는지 확인해 주세요.");
            }, "점검을 마쳤어요");
        }

        private static async Task<int> Tries(string what, Task task)
        {
            try { await Wait(task); }
            catch (FirestoreException e)
            {
                if (e.ErrorCode == FirestoreError.PermissionDenied) return 0;
                Debug.LogWarning("[서버 시험] " + what + ": 확인하지 못했어요 (" + e.ErrorCode + ")");
                return 1;
            }
            Debug.LogWarning("[서버 시험] " + what + ": 막히지 않았어요!");
            return 1;
        }

        [MenuItem(Root + "1. 시험 상대 만들기 (코드 보기)", true)]
        [MenuItem(Root + "2. 시험 상대가 나에게 친구 요청", true)]
        [MenuItem(Root + "3. 시험 상대가 내 요청을 수락", true)]
        [MenuItem(Root + "4. 시험 상대가 나를 차단", true)]
        [MenuItem(Root + "5. 시험 상대가 차단 풀기", true)]
        [MenuItem(Root + "6. 보안 규칙 점검 (모두 막혀야 정상)", true)]
        private static bool Ready() { return Application.isPlaying && ServerSession.IsReady; }

        private static async void Run(Func<Partner, string, Task> work, string done)
        {
            try
            {
                string me = ServerSession.Uid;
                Partner p = await Prepare();
                await Wait(work(p, me));
                Debug.Log("[서버 시험] 시험 상대(코드 " + p.code.Substring(0, 4) + "-" + p.code.Substring(4) + "): " + done);
            }
            catch (Explain e) { Debug.Log("[서버 시험] " + e.Message); }
            catch (Exception e) { Debug.LogError("[서버 시험] 잘 안됐어요: " + e.Message); }
        }

        // 고장이 아니라 순서가 맞지 않을 때의 안내
        private class Explain : Exception { public Explain(string text) : base(text) { } }

        private static async Task<bool> IsFriend(Partner p, string me)
        {
            return (await p.User(p.uid).Collection("friends").Document(me).GetSnapshotAsync(Source.Server)).Exists;
        }

        // 시험 상대가 볼 수 있는 요청 중에 from → to 가 있는지
        private static async Task<bool> HasRequest(Partner p, string from, string to)
        {
            string side = from == p.uid ? "from" : "to";
            QuerySnapshot found = await p.db.Collection("friendRequests").WhereEqualTo(side, p.uid).GetSnapshotAsync(Source.Server);
            foreach (DocumentSnapshot d in found.Documents) if (d.Id == from + "_" + to) return true;
            return false;
        }

        private static async Task Wait(Task task)
        {
            if (await Task.WhenAny(task, Task.Delay(20000)) != task) throw new TimeoutException("서버가 답하지 않아요");
            await task;
        }

        private static async Task<Partner> Prepare()
        {
            FirebaseApp app = null;
            try { app = FirebaseApp.GetInstance("partner"); } catch (Exception) { }
            if (app == null) app = FirebaseApp.Create(FirebaseApp.DefaultInstance.Options, "partner");
            FirebaseAuth auth = FirebaseAuth.GetAuth(app);
            if (auth.CurrentUser == null) await auth.SignInAnonymouslyAsync();
            Partner p = new Partner { db = FirebaseFirestore.GetInstance(app), uid = auth.CurrentUser.UserId };

            DocumentSnapshot now = await p.User(p.uid).GetSnapshotAsync(Source.Server);
            string code;
            if (now.Exists && now.TryGetValue("friendCode", out code) && now.ContainsField("look")) { p.code = code; return p; }
            code = now.Exists && now.TryGetValue("friendCode", out code) ? code : null;
            if (code == null)
            {
                code = PlayerProfile.RandomFriendCode();
                await Wait(p.db.Collection("friendCodes").Document(code).SetAsync(new Dictionary<string, object> { { "uid", p.uid } }));
            }
            PublicGardenData g = new PublicGardenData();
            WriteBatch b = p.db.StartBatch();
            b.Set(p.User(p.uid), new Dictionary<string, object>
            {
                { "version", PublicGardenData.CurrentVersion }, { "adj", 9 }, { "animal", 10 }, { "friendCode", code }, { "look", JsonUtility.ToJson(g.look) },
                { "visitClosed", false }, { "guestbookClosed", false }, { "updatedAt", FieldValue.ServerTimestamp },
            });
            b.Set(p.db.Collection("gardens").Document(p.uid), new Dictionary<string, object> { { "garden", JsonUtility.ToJson(g) }, { "updatedAt", FieldValue.ServerTimestamp } });
            await Wait(b.CommitAsync());
            p.code = code;
            return p;
        }
    }
}
