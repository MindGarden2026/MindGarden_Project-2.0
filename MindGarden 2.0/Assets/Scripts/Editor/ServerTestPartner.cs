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
    //  - 7번으로 시험 상대의 정원을 꾸미면 [놀러 가기]도 시험할 수 있어요.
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

        [MenuItem(Root + "7. 시험 상대 정원 꾸미기 (누를 때마다 달라져요)", false, 7)]
        private static void Decorate() { Run((p, me) => Upload(p, RandomGarden()), "정원을 꾸몄어요. 친구라면 [놀러 가기]로 볼 수 있어요"); }

        [MenuItem(Root + "8. 시험 상대가 방문 닫기", false, 8)]
        private static void Shut() { Run((p, me) => p.User(p.uid).UpdateAsync(new Dictionary<string, object> { { "visitClosed", true }, { "updatedAt", FieldValue.ServerTimestamp } }), "정원 문을 닫았어요. 다시 열려면 7번을 누르세요"); }

        [MenuItem(Root + "9. 시험 상대가 나에게 인사 남기기", false, 9)]
        private static void Greet()
        {
            Run(async (p, me) =>
            {
                if (!await IsFriend(p, me)) throw new Explain("친구만 인사를 남길 수 있어요. 먼저 친구가 되어 주세요.");
                if (GuestbookSettings.Closed) throw new Explain("내가 방명록 받기를 꺼 두었어요. [친구] → [내 정보]에서 켜 주세요.");
                GuestbookCatalog c = AssetDatabase.LoadAssetAtPath<GuestbookCatalog>("Assets/Data/Guestbook/GuestbookCatalog.asset");
                await p.db.Collection("guestbooks").Document(me).Collection("entries").Document(p.uid).SetAsync(new Dictionary<string, object>
                {
                    { "adj", 9 }, { "animal", 10 }, { "phraseId", c.phrases[UnityEngine.Random.Range(0, c.phrases.Length)].id },
                    { "stickerId", c.stickers[UnityEngine.Random.Range(0, c.stickers.Length)].id }, { "createdAt", FieldValue.ServerTimestamp },
                });
                await GuestbookServer.Instance.RefreshAsync();
            }, "인사를 남겼어요. 우편함 깃발이 올라가야 해요");
        }

        [MenuItem(Root + "10. 시험 상대가 나에게 수확물 선물", false, 10)]
        private static void Give()
        {
            Run(async (p, me) =>
            {
                if (!await IsFriend(p, me)) throw new Explain("친구만 선물할 수 있어요. 먼저 친구가 되어 주세요.");
                if (GuestbookSettings.Closed) throw new Explain("내가 방명록 받기를 꺼 두었어요. [친구] → [내 정보]에서 켜 주세요.");
                DocumentReference place = p.db.Collection("gifts").Document(me).Collection("entries").Document(p.uid);
                if ((await place.GetSnapshotAsync(Source.Server)).Exists) throw new Explain("앞에 준 선물이 아직 우편함에 있어요. 먼저 [받기]를 눌러 주세요.");
                List<PlantData> all = new List<PlantData>();
                foreach (PlantData t in UnityEngine.Object.FindAnyObjectByType<GardenPlants>().Types) if (t != null && t.IsHarvestable) all.Add(t);
                await place.SetAsync(new Dictionary<string, object>
                {
                    { "adj", 9 }, { "animal", 10 }, { "itemId", all[UnityEngine.Random.Range(0, all.Count)].harvestItemId }, { "count", UnityEngine.Random.Range(1, 4) }, { "createdAt", FieldValue.ServerTimestamp },
                });
                await GuestbookServer.Instance.RefreshAsync();
            }, "수확물을 선물했어요. 우편함에서 [받기]를 눌러 보세요");
        }

        [MenuItem(Root + "11. 시험 상대가 내 선물 받기", false, 11)]
        private static void TakeMine()
        {
            Run(async (p, me) =>
            {
                DocumentReference place = p.db.Collection("gifts").Document(p.uid).Collection("entries").Document(me);
                DocumentSnapshot d = await place.GetSnapshotAsync(Source.Server);
                if (!d.Exists) throw new Explain("내가 넣은 선물이 없어요. 시험 상대의 정원에서 [수확물 선물]을 먼저 해 주세요.");
                Debug.Log("[서버 시험] 받은 선물: " + d.GetValue<string>("itemId") + " " + d.GetValue<int>("count") + "개");
                await place.DeleteAsync();
            }, "내 선물을 받았어요");
        }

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
                open += await Tries("남의 선물함 훑어보기", p.db.Collection("gifts").Document(me).Collection("entries").GetSnapshotAsync(Source.Server));
                open += await Tries("남의 알림 주소 보기", p.db.Collection("pushTokens").Document(me).GetSnapshotAsync(Source.Server));
                open += await Tries("남의 알림 주소 바꾸기", p.db.Collection("pushTokens").Document(me).SetAsync(new Dictionary<string, object> { { "token", "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaa" }, { "updatedAt", FieldValue.ServerTimestamp } }));
                open += await Tries("선물 네 개 넣기", p.db.Collection("gifts").Document(me).Collection("entries").Document(p.uid).SetAsync(new Dictionary<string, object> { { "adj", 9 }, { "animal", 10 }, { "itemId", "carrot" }, { "count", 4 }, { "createdAt", FieldValue.ServerTimestamp } }));
                open += await Tries("다른 사람 이름으로 선물하기", p.db.Collection("gifts").Document(me).Collection("entries").Document("nobody").SetAsync(new Dictionary<string, object> { { "adj", 9 }, { "animal", 10 }, { "itemId", "carrot" }, { "count", 1 }, { "createdAt", FieldValue.ServerTimestamp } }));
                open += await Tries("정원 소식 고치기", p.db.Collection("news").Document("board").SetAsync(new Dictionary<string, object> { { "json", "{}" }, { "updatedAt", FieldValue.ServerTimestamp } }));
                open += await Tries("써 둔 소식 보기", p.db.Collection("newsPosts").Limit(5).GetSnapshotAsync(Source.Server));
                open += await Tries("소식 새로 쓰기", p.db.Collection("newsPosts").Document("test").SetAsync(new Dictionary<string, object> { { "title", "시험" } }));
                open += await Tries("나를 관리자로 등록하기", p.db.Collection("admins").Document(p.uid).SetAsync(new Dictionary<string, object> { { "note", "owner" } }));
                open += await Tries("나에게 선물 보내기", p.db.Collection("careGifts").Document("test").SetAsync(new Dictionary<string, object>
                {
                    { "to", p.uid }, { "gifts", new List<object> { new Dictionary<string, object> { { "type", "sun" }, { "id", "" }, { "count", 500 } } } },
                    { "words", "gift" }, { "state", "waiting" }, { "until", 4102444800L }, { "createdAt", FieldValue.ServerTimestamp },
                }));
                open += await Tries("남이 받은 운영자 선물 보기", p.db.Collection("careGifts").WhereEqualTo("to", me).GetSnapshotAsync(Source.Server));
                open += await Tries("선물을 보낸 까닭 보기", p.db.Collection("careNotes").Limit(5).GetSnapshotAsync(Source.Server));
                DocumentSnapshot friend = await p.User(p.uid).Collection("friends").Document(me).GetSnapshotAsync(Source.Server);
                if (!friend.Exists)
                {
                    open += await Tries("친구가 아닌데 정원 보기", p.db.Collection("gardens").Document(me).GetSnapshotAsync(Source.Server));
                    open += await Tries("친구가 아닌데 방명록 쓰기", p.db.Collection("guestbooks").Document(me).Collection("entries").Document(p.uid).SetAsync(new Dictionary<string, object> { { "adj", 0 }, { "animal", 0 }, { "phraseId", "hi" }, { "stickerId", "" }, { "createdAt", FieldValue.ServerTimestamp } }));
                    open += await Tries("친구가 아닌데 선물하기", p.db.Collection("gifts").Document(me).Collection("entries").Document(p.uid).SetAsync(new Dictionary<string, object> { { "adj", 9 }, { "animal", 10 }, { "itemId", "carrot" }, { "count", 1 }, { "createdAt", FieldValue.ServerTimestamp } }));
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
        [MenuItem(Root + "7. 시험 상대 정원 꾸미기 (누를 때마다 달라져요)", true)]
        [MenuItem(Root + "8. 시험 상대가 방문 닫기", true)]
        [MenuItem(Root + "9. 시험 상대가 나에게 인사 남기기", true)]
        [MenuItem(Root + "10. 시험 상대가 나에게 수확물 선물", true)]
        [MenuItem(Root + "11. 시험 상대가 내 선물 받기", true)]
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
            p.code = code;
            await Upload(p, new PublicGardenData());
            return p;
        }

        // 시험 상대의 프로필과 정원을 올려요
        private static Task Upload(Partner p, PublicGardenData g)
        {
            WriteBatch b = p.db.StartBatch();
            b.Set(p.User(p.uid), new Dictionary<string, object>
            {
                { "version", PublicGardenData.CurrentVersion }, { "adj", 9 }, { "animal", 10 }, { "friendCode", p.code }, { "look", JsonUtility.ToJson(g.look) },
                { "visitClosed", false }, { "guestbookClosed", false }, { "updatedAt", FieldValue.ServerTimestamp },
            });
            b.Set(p.db.Collection("gardens").Document(p.uid), new Dictionary<string, object> { { "garden", JsonUtility.ToJson(g) }, { "updatedAt", FieldValue.ServerTimestamp } });
            return Wait(b.CommitAsync());
        }

        // 빈칸에 집, 나무, 가구를 아무렇게나 놓은 정원. 누를 때마다 달라져요
        private static PublicGardenData RandomGarden()
        {
            GardenPlots plots = UnityEngine.Object.FindAnyObjectByType<GardenPlots>();
            GardenPlants plants = UnityEngine.Object.FindAnyObjectByType<GardenPlants>();
            ShopCatalog catalog = UnityEngine.Object.FindAnyObjectByType<ShopKeeper>().Catalog;
            PetCatalog animals = UnityEngine.Object.FindAnyObjectByType<PetKeeper>().Catalog;
            PublicGardenData g = new PublicGardenData();
            HashSet<Vector2Int> used = new HashSet<Vector2Int>();
            Func<int, int, bool> free = (x, z) => plots.IsOpenLand(new Vector2Int(x, z)) && !used.Contains(new Vector2Int(x, z));

            for (int i = 0; i < 400 && !g.hasHouse; i++)
            {
                int x = UnityEngine.Random.Range(-6, 6), z = UnityEngine.Random.Range(-3, 6);
                bool ok = free(x - 1, z - 2) && free(x, z - 2);
                for (int k = 0; k < 9; k++) ok &= free(x - 1 + k % 3, z - 1 + k / 3);
                if (!ok) continue;
                g.hasHouse = true;
                g.houseGx = x;
                g.houseGy = z;
                for (int dx = -1; dx <= 1; dx++) for (int dz = -3; dz <= 1; dz++) used.Add(new Vector2Int(x + dx, z + dz));
            }
            string[] kinds = { "maple", "cherry", "apple", "sapling" };
            for (int i = 0; i < 60 && g.trees.Count < 5; i++)
            {
                int x = UnityEngine.Random.Range(-7, 7), z = UnityEngine.Random.Range(-6, 7);
                string id = kinds[UnityEngine.Random.Range(0, kinds.Length)];
                if (!free(x, z) || plants.TypeOf(id) == null) continue;
                used.Add(new Vector2Int(x, z));
                g.trees.Add(new PublicTreeEntry { id = id, gx = x, gy = z });
            }
            foreach (ShopItem item in catalog.GetFurniture())
                for (int i = 0; i < 40; i++)
                {
                    int turn = UnityEngine.Random.Range(0, 4), x = UnityEngine.Random.Range(-6, 6), z = UnityEngine.Random.Range(-6, 6);
                    Vector2Int f = PlayerShop.FootprintOf(item, turn);
                    bool ok = true;
                    for (int k = 0; k < f.x * f.y; k++) ok &= free(x + k % f.x, z + k / f.x);
                    if (!ok) continue;
                    for (int k = 0; k < f.x * f.y; k++) used.Add(new Vector2Int(x + k % f.x, z + k / f.x));
                    g.furniture.Add(new PublicFurnitureEntry { id = item.id, gx = x, gy = z, turn = turn });
                    break;
                }
            foreach (AvatarSlot slot in Enum.GetValues(typeof(AvatarSlot)))
            {
                List<ShopItem> list = catalog.GetAvatarItems(slot);
                if (list.Count > 0) g.look.items.Add(new PublicAppearanceEntry { slot = (int)slot, id = list[UnityEngine.Random.Range(0, list.Count)].id });
            }
            for (int i = 0; i < 2; i++)
            {
                PetDefinition d = animals.pets[UnityEngine.Random.Range(0, animals.pets.Length)];
                if (d != null) g.pets.Add(new PublicPetEntry { defId = d.id, color = UnityEngine.Random.Range(0, Mathf.Max(1, d.coats.Length)) });
            }
            return g;
        }
    }
}
