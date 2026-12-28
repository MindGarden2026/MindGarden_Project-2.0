using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Firebase.Auth;
using Firebase.Firestore;
using UnityEngine;

namespace MindGarden
{
    // 친구 요청, 수락, 목록, 차단, 신고를 서버로 주고받아요.
    //  - 화면은 가진 목록을 바로 보여 주고, 서버의 답이 오면 Changed로 다시 그려요.
    //  - 수락이나 삭제는 화면에 먼저 반영하고 서버에는 뒤에서 보내요. 실패하면 목록을 다시 불러와 맞춰요.
    //  - 이름은 단어 번호로만 오가고, 상대에게 거절·삭제·차단·신고를 알리지 않아요.
    // 저장 위치는 server/README.md에, 누가 읽고 쓸 수 있는지는 server/firestore.rules에 있어요.
    public class FriendServer : IAsyncFriendRepository
    {
        public const string Unknown = "알 수 없는 친구";
        private const int MostFriends = 100, OldRequestDays = 14, TimeoutMs = 20000;
        private const float ProfileMinutes = 5f;

        private class Profile
        {
            public string name;
            public int adj = -1, animal = -1;
            public List<PublicAppearanceEntry> look = new List<PublicAppearanceEntry>();
            public float at;
        }

        private static FriendServer instance;
        public static FriendServer Instance { get { return instance ?? (instance = new FriendServer()); } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { instance = null; }

        public event Action Changed;

        private List<FriendInfo> friends = new List<FriendInfo>();
        private List<FriendRequestInfo> incoming = new List<FriendRequestInfo>(), outgoing = new List<FriendRequestInfo>();
        private List<BlockedUser> blocked = new List<BlockedUser>();
        private readonly Dictionary<string, Profile> profiles = new Dictionary<string, Profile>();
        private Task refreshing;

        private static FirebaseFirestore Db { get { return FirebaseFirestore.DefaultInstance; } }
        private static DocumentReference User(string uid) { return Db.Collection("users").Document(uid); }
        private static DocumentReference Request(string from, string to) { return Db.Collection("friendRequests").Document(from + "_" + to); }

        // ---------- 가진 목록 ----------

        /// <summary>서버에서 한 번이라도 불러왔는지</summary>
        public bool Loaded { get; private set; }
        /// <summary>마지막으로 불러오기에 실패했는지 (인터넷이 끊겼을 때)</summary>
        public bool Failed { get; private set; }

        public List<FriendInfo> GetFriends() { return new List<FriendInfo>(friends); }
        public List<FriendRequestInfo> GetIncoming() { return new List<FriendRequestInfo>(incoming); }
        public List<FriendRequestInfo> GetOutgoing() { return new List<FriendRequestInfo>(outgoing); }
        public List<BlockedUser> GetBlocked() { return new List<BlockedUser>(blocked); }
        public bool IsBlocked(string userId) { return blocked.Exists(b => b.id == userId); }

        // ---------- 불러오기 ----------

        public Task RefreshAsync()
        {
            if (refreshing == null || refreshing.IsCompleted) refreshing = Refresh();
            return refreshing;
        }

        private async Task Refresh()
        {
            Failed = false;
            try
            {
                string me = await ServerSession.EnsureReadyAsync();
                if (me == null) { Failed = ServerConfig.UseServer; Tell(); return; }

                List<BlockedUser> newBlocked = new List<BlockedUser>();
                foreach (DocumentSnapshot d in (await Answer(User(me).Collection("blocks").Limit(MostFriends).GetSnapshotAsync())).Documents)
                    newBlocked.Add(new BlockedUser { id = d.Id, name = NameIn(d) });

                List<FriendInfo> newFriends = new List<FriendInfo>();
                foreach (DocumentSnapshot d in (await Answer(User(me).Collection("friends").Limit(MostFriends).GetSnapshotAsync())).Documents)
                {
                    if (newBlocked.Exists(b => b.id == d.Id)) continue;
                    bool favorite;
                    d.TryGetValue("favorite", out favorite);
                    newFriends.Add(new FriendInfo { id = d.Id, favorite = favorite });
                }
                List<FriendRequestInfo> newIncoming = await Requests("to", "from", me, newBlocked), newOutgoing = await Requests("from", "to", me, newBlocked);

                // 이름과 옷차림은 상대의 공개 프로필에서 (잠깐은 가진 것을 다시 써요)
                List<Task> loads = new List<Task>();
                foreach (FriendInfo f in newFriends) loads.Add(Load(f.id, p => { f.name = p.name; f.appearance = p.look; }));
                foreach (FriendRequestInfo r in newIncoming) loads.Add(Load(r.id, p => { r.name = p.name; r.appearance = p.look; }));
                foreach (FriendRequestInfo r in newOutgoing) loads.Add(Load(r.id, p => { r.name = p.name; r.appearance = p.look; }));
                await Task.WhenAll(loads);

                // 오래된 보낸 요청은 조용히 정리해요
                long old = DateTimeOffset.UtcNow.AddDays(-OldRequestDays).ToUnixTimeSeconds();
                foreach (FriendRequestInfo r in newOutgoing)
                    if (r.createdUnix > 0 && r.createdUnix < old) Later(Request(me, r.id).DeleteAsync());
                newOutgoing.RemoveAll(r => r.createdUnix > 0 && r.createdUnix < old);

                newFriends.Sort((a, b) => a.favorite != b.favorite ? (a.favorite ? -1 : 1) : string.CompareOrdinal(FriendMemoStore.Display(a.id, a.name), FriendMemoStore.Display(b.id, b.name)));
                blocked = newBlocked;
                friends = newFriends;
                incoming = newIncoming;
                outgoing = newOutgoing;
                Loaded = true;
            }
            catch (Exception e)
            {
                Failed = true;
                Debug.LogWarning("[서버] 친구 목록을 불러오지 못했어요: " + e.Message);
            }
            Tell();
        }

        private void Tell() { if (Changed != null) Changed(); }

        private static async Task<List<FriendRequestInfo>> Requests(string mine, string other, string me, List<BlockedUser> except)
        {
            List<FriendRequestInfo> list = new List<FriendRequestInfo>();
            foreach (DocumentSnapshot d in (await Answer(Db.Collection("friendRequests").WhereEqualTo(mine, me).Limit(MostFriends).GetSnapshotAsync())).Documents)
            {
                string id;
                if (!d.TryGetValue(other, out id) || string.IsNullOrEmpty(id) || except.Exists(b => b.id == id)) continue;
                Timestamp at;
                long when = d.TryGetValue("createdAt", out at) ? new DateTimeOffset(at.ToDateTime()).ToUnixTimeSeconds() : 0;
                list.Add(new FriendRequestInfo { id = id, createdUnix = when });
            }
            return list;
        }

        private async Task Load(string uid, Action<Profile> use)
        {
            Profile p;
            if (!profiles.TryGetValue(uid, out p) || Time.realtimeSinceStartup - p.at > ProfileMinutes * 60f)
            {
                p = new Profile { name = Unknown, at = Time.realtimeSinceStartup };
                try
                {
                    DocumentSnapshot d = await Answer(User(uid).GetSnapshotAsync());
                    if (d.Exists)
                    {
                        p.name = NameIn(d);
                        d.TryGetValue("adj", out p.adj);
                        d.TryGetValue("animal", out p.animal);
                        string look;
                        if (d.TryGetValue("look", out look) && !string.IsNullOrEmpty(look))
                        {
                            PublicLook l = JsonUtility.FromJson<PublicLook>(look);
                            if (l != null && l.items != null) p.look = l.items;
                        }
                    }
                    profiles[uid] = p;
                }
                catch (Exception e) { Debug.LogWarning("[서버] 친구의 이름을 불러오지 못했어요: " + e.Message); }
            }
            use(p);
        }

        private static string NameIn(DocumentSnapshot d)
        {
            int adj, animal;
            if (!d.TryGetValue("adj", out adj) || !d.TryGetValue("animal", out animal)) return Unknown;
            return PlayerProfile.NameOf(adj, animal);
        }

        // 답이 없으면 끝없이 기다리지 않아요
        private static async Task<T> Answer<T>(Task<T> task)
        {
            if (await Task.WhenAny(task, Task.Delay(TimeoutMs)) != task) throw new TimeoutException("서버가 답하지 않아요");
            return await task;
        }

        private static async Task Answer(Task task)
        {
            if (await Task.WhenAny(task, Task.Delay(TimeoutMs)) != task) throw new TimeoutException("서버가 답하지 않아요");
            await task;
        }

        // ---------- 친구 요청 ----------

        public FriendAddResult SendRequest(string code) { return FriendAddResult.Failed; }      // 서버는 기다려야 해서 아래 SendRequestAsync를 써요

        public async Task<FriendAddResult> SendRequestAsync(string raw)
        {
            string code = (raw ?? "").Replace("-", "").Replace(" ", "").ToUpperInvariant();
            if (code.Length != 8) return FriendAddResult.NotFound;
            if (code == PlayerProfile.FriendCode) return FriendAddResult.Self;
            try
            {
                string me = await ServerSession.EnsureReadyAsync();
                if (me == null) return FriendAddResult.Failed;
                await RefreshAsync();       // 최신 목록으로 판단해요
                if (Failed) return FriendAddResult.Failed;

                DocumentSnapshot found = await Answer(Db.Collection("friendCodes").Document(code).GetSnapshotAsync());
                string target;
                if (!found.Exists || !found.TryGetValue("uid", out target) || string.IsNullOrEmpty(target)) return FriendAddResult.NotFound;
                if (target == me) return FriendAddResult.Self;
                if (IsBlocked(target)) return FriendAddResult.NotFound;         // 차단한 사람인지 드러내지 않아요
                if (friends.Exists(f => f.id == target)) return FriendAddResult.AlreadyFriend;
                if (outgoing.Exists(r => r.id == target)) return FriendAddResult.AlreadySent;
                if (incoming.Exists(r => r.id == target))                      // 상대가 먼저 보냈으면 바로 친구가 돼요
                {
                    await AcceptAsync(me, target);
                    await RefreshAsync();
                    return FriendAddResult.AutoAccepted;
                }

                try
                {
                    await Answer(Request(me, target).SetAsync(new Dictionary<string, object>
                    {
                        { "from", me }, { "to", target }, { "createdAt", FieldValue.ServerTimestamp },
                    }));
                }
                catch (FirestoreException e)
                {
                    if (e.ErrorCode == FirestoreError.PermissionDenied) return FriendAddResult.NotFound;    // 상대가 나를 차단했을 때도 같은 답이에요
                    throw;
                }
                await RefreshAsync();
                return FriendAddResult.Sent;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[서버] 친구 요청을 보내지 못했어요: " + e.Message);
                return FriendAddResult.Failed;
            }
        }

        public bool Accept(string userId)
        {
            FriendRequestInfo r = incoming.Find(x => x.id == userId);
            if (r == null) return false;
            incoming.Remove(r);
            friends.Add(new FriendInfo { id = r.id, name = r.name, appearance = r.appearance });
            Later(WithMe(me => AcceptAsync(me, userId)), true);
            Tell();
            return true;
        }

        // 서로의 목록에 한 줄씩 적고 요청을 지워요. 셋이 한꺼번에 되거나 모두 안 돼요
        private static Task AcceptAsync(string me, string other)
        {
            WriteBatch batch = Db.StartBatch();
            batch.Set(User(me).Collection("friends").Document(other), new Dictionary<string, object> { { "since", FieldValue.ServerTimestamp }, { "favorite", false } });
            batch.Set(User(other).Collection("friends").Document(me), new Dictionary<string, object> { { "since", FieldValue.ServerTimestamp }, { "favorite", false } });
            batch.Delete(Request(other, me));
            return Answer(batch.CommitAsync());
        }

        public void Decline(string userId)
        {
            incoming.RemoveAll(r => r.id == userId);
            FriendMemoStore.Clear(userId);
            Later(WithMe(me => Request(userId, me).DeleteAsync()));
            Tell();
        }

        /// <summary>보낸 요청을 거둬요</summary>
        public void Cancel(string userId)
        {
            outgoing.RemoveAll(r => r.id == userId);
            FriendMemoStore.Clear(userId);
            Later(WithMe(me => Request(me, userId).DeleteAsync()));
            Tell();
        }

        // ---------- 놀러 가기 ----------

        public enum VisitAnswer { Ok, Closed, Empty, Failed }

        /// <summary>친구 정원의 모습을 가져와요. 친구가 방문을 쉬고 있으면 Closed, 아직 올린 정원이 없으면 Empty.</summary>
        public async Task<KeyValuePair<VisitAnswer, PublicGardenData>> FetchGardenAsync(string userId)
        {
            try
            {
                if (await ServerSession.EnsureReadyAsync() == null) return Reply(VisitAnswer.Failed);
                DocumentSnapshot who = await Answer(User(userId).GetSnapshotAsync());
                bool closed;
                if (!who.Exists) return Reply(VisitAnswer.Empty);
                if (who.TryGetValue("visitClosed", out closed) && closed) return Reply(VisitAnswer.Closed);
                DocumentSnapshot found = await Answer(Db.Collection("gardens").Document(userId).GetSnapshotAsync());
                string text;
                if (!found.Exists || !found.TryGetValue("garden", out text) || string.IsNullOrEmpty(text)) return Reply(VisitAnswer.Empty);
                PublicGardenData garden = JsonUtility.FromJson<PublicGardenData>(text);
                return garden != null ? new KeyValuePair<VisitAnswer, PublicGardenData>(VisitAnswer.Ok, garden) : Reply(VisitAnswer.Empty);
            }
            catch (FirestoreException e)
            {
                if (e.ErrorCode == FirestoreError.PermissionDenied) return Reply(VisitAnswer.Closed);      // 방문을 닫았거나 친구가 아니게 됐어요
                Debug.LogWarning("[서버] 친구 정원을 불러오지 못했어요: " + e.Message);
                return Reply(VisitAnswer.Failed);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[서버] 친구 정원을 불러오지 못했어요: " + e.Message);
                return Reply(VisitAnswer.Failed);
            }
        }

        private static KeyValuePair<VisitAnswer, PublicGardenData> Reply(VisitAnswer a) { return new KeyValuePair<VisitAnswer, PublicGardenData>(a, null); }

        // ---------- 친구 관리 ----------

        public void RemoveFriend(string userId)
        {
            friends.RemoveAll(f => f.id == userId);
            FriendMemoStore.Clear(userId);
            Later(WithMe(me =>
            {
                WriteBatch batch = Db.StartBatch();
                batch.Delete(User(me).Collection("friends").Document(userId));
                batch.Delete(User(userId).Collection("friends").Document(me));
                return batch.CommitAsync();
            }));
            Tell();
        }

        public void SetFavorite(string userId, bool favorite)
        {
            FriendInfo f = friends.Find(x => x.id == userId);
            if (f == null) return;
            f.favorite = favorite;
            Later(WithMe(me => User(me).Collection("friends").Document(userId).UpdateAsync("favorite", favorite)));
            Tell();
        }

        public void Block(string userId, string name)
        {
            friends.RemoveAll(f => f.id == userId);
            incoming.RemoveAll(r => r.id == userId);
            outgoing.RemoveAll(r => r.id == userId);
            FriendMemoStore.Clear(userId);
            if (!IsBlocked(userId)) blocked.Add(new BlockedUser { id = userId, name = string.IsNullOrEmpty(name) ? Unknown : name });
            Profile p;
            int adj = -1, animal = -1;
            if (profiles.TryGetValue(userId, out p)) { adj = p.adj; animal = p.animal; }
            Later(WithMe(me =>
            {
                WriteBatch batch = Db.StartBatch();
                batch.Set(User(me).Collection("blocks").Document(userId), new Dictionary<string, object> { { "adj", adj }, { "animal", animal }, { "at", FieldValue.ServerTimestamp } });
                batch.Delete(User(me).Collection("friends").Document(userId));
                batch.Delete(User(userId).Collection("friends").Document(me));
                batch.Delete(Request(userId, me));
                batch.Delete(Request(me, userId));
                batch.Delete(Db.Collection("guestbooks").Document(me).Collection("entries").Document(userId));      // 그 사람이 남긴 인사도 지워요
                return batch.CommitAsync();
            }));
            GuestbookServer.Instance.DropGift(userId);
            Tell();
        }

        public void Unblock(string userId)
        {
            blocked.RemoveAll(b => b.id == userId);
            Later(WithMe(me => User(me).Collection("blocks").Document(userId).DeleteAsync()));
            Tell();
        }

        public async void Report(string userId, string reasonId)
        {
            try
            {
                string me = await ServerSession.EnsureReadyAsync();
                if (me == null) return;
                await Db.Collection("reports").Document(me + "_" + userId).SetAsync(new Dictionary<string, object>
                {
                    { "reporter", me }, { "target", userId }, { "reason", reasonId }, { "createdAt", FieldValue.ServerTimestamp },
                });
            }
            catch (Exception e) { Debug.Log("[서버] 신고를 새로 남기지 않았어요 (이미 신고한 사람이거나 인터넷 문제): " + e.Message); }
        }

        // ---------- 서버 정보 모두 지우기 ----------

        /// <summary>서버에 있는 내 정보를 모두 지우고 친구 기능을 꺼요. 되돌릴 수 없어요. 끝까지 되면 true.
        /// onlyFriends면 구글 계정을 연결한 사람의 저장된 정원과 로그인은 남겨 둬요.</summary>
        public async Task<bool> EraseAsync(bool onlyFriends = false)
        {
            try
            {
                ServerSession.Closing = true;       // 지우는 동안 다시 올리지 않게
                string me = await ServerSession.SignInAsync();
                if (me == null) return false;
                bool keep = onlyFriends && AccountService.Linked;
                for (int i = 0; i < 100 && GardenPublisher.Busy; i++) await Task.Delay(100);     // 올리던 것이 있으면 끝난 뒤에 지워요
                List<DocumentReference> all = new List<DocumentReference>();
                foreach (DocumentSnapshot d in (await Answer(User(me).Collection("friends").GetSnapshotAsync(Source.Server))).Documents)
                {
                    all.Add(d.Reference);
                    all.Add(User(d.Id).Collection("friends").Document(me));
                    all.Add(Db.Collection("guestbooks").Document(d.Id).Collection("entries").Document(me));
                    all.Add(Db.Collection("gifts").Document(d.Id).Collection("entries").Document(me));
                    FriendMemoStore.Clear(d.Id);
                }
                await Collect(all, User(me).Collection("blocks"));
                await Collect(all, Db.Collection("friendRequests").WhereEqualTo("from", me));
                await Collect(all, Db.Collection("friendRequests").WhereEqualTo("to", me));
                await Collect(all, Db.Collection("guestbooks").Document(me).Collection("entries"));
                await Collect(all, Db.Collection("gifts").Document(me).Collection("entries"));
                await Collect(all, Db.Collection("careGifts").WhereEqualTo("to", me));
                all.Add(Db.Collection("gardens").Document(me));
                all.Add(Db.Collection("pushTokens").Document(me));
                all.Add(User(me));
                if (!keep) all.Add(Db.Collection("saves").Document(me));
                for (int i = 0; i < all.Count; i += 200)
                {
                    WriteBatch batch = Db.StartBatch();
                    for (int k = i; k < Mathf.Min(all.Count, i + 200); k++) batch.Delete(all[k]);
                    await Answer(batch.CommitAsync());
                }
                string code = FriendCodeService.Claimed ?? PlayerProfile.FriendCode;
                DocumentSnapshot c = await Answer(Db.Collection("friendCodes").Document(code).GetSnapshotAsync(Source.Server));
                string owner;
                if (c.Exists && c.TryGetValue("uid", out owner) && owner == me) await Answer(c.Reference.DeleteAsync());

                if (!keep)
                {
                    FirebaseAuth auth = FirebaseAuth.DefaultInstance;
                    try { if (auth.CurrentUser != null) await Answer(auth.CurrentUser.DeleteAsync()); }
                    catch (Exception e) { Debug.LogWarning("[서버] 로그인 번호는 지우지 못했어요. 연결만 끊을게요: " + e.Message); }
                    auth.SignOut();
                }

                FriendCodeService.Forget();
                PlayerProfile.ForgetFriendCode();
                GardenPublisher.Forget();
                friends.Clear();
                incoming.Clear();
                outgoing.Clear();
                blocked.Clear();
                profiles.Clear();
                Loaded = false;
                GuestbookServer.Instance.Clear();
                ServerConfig.UseServer = false;
                Tell();
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[서버] 정보를 다 지우지 못했어요: " + e.Message);
                return false;
            }
            finally { ServerSession.Closing = false; }
        }

        private static async Task Collect(List<DocumentReference> into, Query q)
        {
            foreach (DocumentSnapshot d in (await Answer(q.GetSnapshotAsync(Source.Server))).Documents) into.Add(d.Reference);
        }

        // ---------- 도우미 ----------

        private static async Task WithMe(Func<string, Task> work)
        {
            string me = await ServerSession.EnsureReadyAsync();
            if (me != null) await Answer(work(me));
        }

        // 뒤에서 보내고, 실패하면 목록을 다시 불러와 서버와 맞춰요
        private async void Later(Task task, bool refresh = false)
        {
            try
            {
                await task;
                if (refresh) await RefreshAsync();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[서버] 바꾼 것을 보내지 못해서 목록을 다시 불러와요: " + e.Message);
                await RefreshAsync();
            }
        }
    }
}
