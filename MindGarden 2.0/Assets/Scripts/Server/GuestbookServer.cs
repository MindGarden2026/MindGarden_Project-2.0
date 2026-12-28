using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Firebase.Firestore;
using UnityEngine;

namespace MindGarden
{
    // 방명록을 서버로 주고받아요.
    //  - 자리: guestbooks/{주인}/entries/{남긴 사람} = { adj, animal, phraseId, stickerId, createdAt }
    //  - 한 사람당 한 장이에요. 다시 남기면 앞의 인사가 바뀌어요.
    //  - 글은 적을 수 없어요. 정해진 문구 번호와 스티커 번호만 오가요.
    //  - 읽고 지우는 것은 주인만, 쓰는 것은 친구만 할 수 있어요 (server/firestore.rules).
    //  - 수확물 선물은 GuestbookGifts.cs에, 정원지기의 선물은 GuestbookCare.cs에 있어요. 우편함 하나에 같이 들어와서 같은 창구를 써요.
    public partial class GuestbookServer
    {
        public enum PostAnswer { Ok, Closed, Failed }

        private const int MostShown = 50, TimeoutMs = 20000;
        private const string SeenKey = "guestbook_seen";

        private static GuestbookServer instance;
        public static GuestbookServer Instance { get { return instance ?? (instance = new GuestbookServer()); } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { instance = null; }

        public event Action Changed;

        private List<GuestbookEntry> entries = new List<GuestbookEntry>();
        private Task refreshing;

        /// <summary>받은 인사 (새것부터)</summary>
        public List<GuestbookEntry> Entries { get { return new List<GuestbookEntry>(entries); } }
        public bool Loaded { get; private set; }
        public bool Failed { get; private set; }

        /// <summary>아직 읽지 않은 인사가 있는지 (개수는 세지 않아요)</summary>
        public bool HasNew
        {
            get { return ServerConfig.UseServer && Newest > Seen; }
        }

        private static long Seen
        {
            get
            {
                long at;
                return long.TryParse(PlayerPrefs.GetString(SeenKey, ""), out at) ? at : 0;
            }
        }

        /// <summary>받은 인사를 모두 읽은 것으로 해요</summary>
        public void MarkSeen()
        {
            if (!HasNew) return;
            PlayerPrefs.SetString(SeenKey, Newest.ToString());
            PlayerPrefs.Save();
            Tell();
        }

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
                QuerySnapshot found = await Answer(Of(me).OrderByDescending("createdAt").Limit(MostShown).GetSnapshotAsync());
                List<GuestbookEntry> list = new List<GuestbookEntry>();
                foreach (DocumentSnapshot d in found.Documents)
                {
                    if (FriendServer.Instance.IsBlocked(d.Id)) continue;
                    int adj, animal;
                    if (!d.TryGetValue("adj", out adj) || !d.TryGetValue("animal", out animal)) adj = animal = -1;
                    string phrase, sticker;
                    d.TryGetValue("phraseId", out phrase);
                    d.TryGetValue("stickerId", out sticker);
                    Timestamp at;
                    long when = d.TryGetValue("createdAt", out at) ? new DateTimeOffset(at.ToDateTime()).ToUnixTimeSeconds() : 0;
                    list.Add(new GuestbookEntry { id = d.Id, fromId = d.Id, fromName = PlayerProfile.NameOf(adj, animal), phraseId = phrase, stickerId = sticker, createdUnix = when });
                }
                entries = list;
                await LoadGifts(me);
                await LoadCares(me);
                Loaded = true;
            }
            catch (Exception e)
            {
                Failed = true;
                Debug.LogWarning("[서버] 받은 인사를 불러오지 못했어요: " + e.Message);
            }
            Tell();
        }

        /// <summary>친구의 우편함에 인사를 넣어요. 친구가 인사를 받지 않고 있으면 Closed</summary>
        public async Task<PostAnswer> PostAsync(string ownerId, string phraseId, string stickerId)
        {
            try
            {
                string me = await ServerSession.EnsureReadyAsync();
                if (me == null || string.IsNullOrEmpty(ownerId) || ownerId == me || string.IsNullOrEmpty(phraseId)) return PostAnswer.Failed;
                Task write = Of(ownerId).Document(me).SetAsync(new Dictionary<string, object>
                {
                    { "adj", PlayerProfile.AdjIndex }, { "animal", PlayerProfile.AnimalIndex },
                    { "phraseId", phraseId }, { "stickerId", stickerId ?? "" }, { "createdAt", FieldValue.ServerTimestamp },
                });
                if (await Task.WhenAny(write, Task.Delay(TimeoutMs)) != write) return PostAnswer.Failed;
                await write;
                PushMail.Tell(ownerId, false);
                return PostAnswer.Ok;
            }
            catch (FirestoreException e)
            {
                if (e.ErrorCode == FirestoreError.PermissionDenied) return PostAnswer.Closed;
                Debug.LogWarning("[서버] 인사를 남기지 못했어요: " + e.Message);
                return PostAnswer.Failed;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[서버] 인사를 남기지 못했어요: " + e.Message);
                return PostAnswer.Failed;
            }
        }

        /// <summary>받은 인사 하나를 지워요. 상대에게는 알리지 않아요</summary>
        public async void Delete(string fromId)
        {
            Forget(fromId);
            try
            {
                string me = await ServerSession.EnsureReadyAsync();
                if (me != null) await Of(me).Document(fromId).DeleteAsync();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[서버] 인사를 지우지 못해서 다시 불러와요: " + e.Message);
                await RefreshAsync();
            }
        }

        // 이미 본 인사
        private static bool Done(GuestbookEntry e) { return e.createdUnix <= Seen; }

        public bool AnyDone { get { return entries.Exists(Done); } }

        /// <summary>이미 본 인사를 모두 지워요. 보는 사이에 새로 온 인사와 받지 않은 선물은 남겨 둬요</summary>
        public async void DeleteDone()
        {
            List<GuestbookEntry> old = entries.FindAll(Done);
            if (old.Count == 0) return;
            entries.RemoveAll(Done);
            Tell();
            try
            {
                string me = await ServerSession.EnsureReadyAsync();
                if (me == null) throw new Exception("서버에 연결하지 못했어요");
                WriteBatch batch = FirebaseFirestore.DefaultInstance.StartBatch();
                foreach (GuestbookEntry e in old) batch.Delete(Of(me).Document(e.fromId));
                await batch.CommitAsync();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[서버] 인사를 지우지 못해서 다시 불러와요: " + e.Message);
                await RefreshAsync();
            }
        }

        /// <summary>목록에서만 빼요 (차단하면 서버에서는 FriendServer가 지워요)</summary>
        public void Forget(string fromId)
        {
            if (entries.RemoveAll(e => e.fromId == fromId) > 0) Tell();
        }

        /// <summary>서버 정보를 지웠을 때</summary>
        public void Clear()
        {
            entries.Clear();
            ClearGifts();
            ClearCares();
            Loaded = false;
            PlayerPrefs.DeleteKey(SeenKey);
            Tell();
        }

        // 받은 인사와 선물 가운데 가장 새것의 시각
        private long Newest
        {
            get
            {
                long at = entries.Count > 0 ? entries[0].createdUnix : 0;
                foreach (GiftEntry g in gifts) at = Math.Max(at, g.createdUnix);
                foreach (CareGift c in cares) at = Math.Max(at, c.createdUnix);
                return at;
            }
        }

        private void Tell() { if (Changed != null) Changed(); }

        private static CollectionReference Of(string owner) { return FirebaseFirestore.DefaultInstance.Collection("guestbooks").Document(owner).Collection("entries"); }

        private static async Task<T> Answer<T>(Task<T> task)
        {
            if (await Task.WhenAny(task, Task.Delay(TimeoutMs)) != task) throw new TimeoutException("서버가 답하지 않아요");
            return await task;
        }
    }
}
