using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Firebase.Firestore;
using UnityEngine;

namespace MindGarden
{
    /// <summary>우편함에 들어온 수확물 선물 하나</summary>
    public class GiftEntry
    {
        public string fromId, fromName, itemId;
        public int count;
        public long createdUnix;
    }

    // 수확물 선물을 서버로 주고받아요.
    //  - 자리: gifts/{받는 사람}/entries/{보낸 사람} = { adj, animal, itemId, count, createdAt }
    //  - 한 사람이 한 번에 하나만 넣을 수 있어요. 받는 사람이 [받기]를 누르면 서버에서 지워지고, 그다음에 또 넣을 수 있어요.
    //  - 넣고 받는 것은 인터넷이 될 때만 돼요 (트랜잭션). 끊긴 채로 두었다가 나중에 두 번 되는 일이 없어요.
    //  - 하루에 한 번은 이 휴대폰에서 세어요.
    public partial class GuestbookServer
    {
        public enum GiftAnswer { Ok, Pending, Closed, Failed }

        public const int MostGift = 3;
        private const string GiftDayKey = "gift_day", GiftToKey = "gift_to";

        private List<GiftEntry> gifts = new List<GiftEntry>();

        /// <summary>아직 받지 않은 선물 (새것부터)</summary>
        public List<GiftEntry> Gifts { get { return new List<GiftEntry>(gifts); } }

        private static CollectionReference GiftsOf(string owner) { return FirebaseFirestore.DefaultInstance.Collection("gifts").Document(owner).Collection("entries"); }

        // ---------- 불러오기 ----------

        // 선물을 못 불러와도 인사는 그대로 보여 줘요
        private async Task LoadGifts(string me)
        {
            try
            {
                QuerySnapshot found = await Answer(GiftsOf(me).OrderByDescending("createdAt").Limit(MostShown).GetSnapshotAsync());
                List<GiftEntry> list = new List<GiftEntry>();
                foreach (DocumentSnapshot d in found.Documents)
                {
                    if (FriendServer.Instance.IsBlocked(d.Id)) continue;
                    int adj, animal;
                    if (!d.TryGetValue("adj", out adj) || !d.TryGetValue("animal", out animal)) adj = animal = -1;
                    string item;
                    int count;
                    if (!Read(d, out item, out count)) continue;
                    Timestamp at;
                    long when = d.TryGetValue("createdAt", out at) ? new DateTimeOffset(at.ToDateTime()).ToUnixTimeSeconds() : 0;
                    list.Add(new GiftEntry { fromId = d.Id, fromName = PlayerProfile.NameOf(adj, animal), itemId = item, count = count, createdUnix = when });
                }
                gifts = list;
            }
            catch (Exception e) { Debug.LogWarning("[서버] 받은 선물을 불러오지 못했어요: " + e.Message); }
        }

        private static bool Read(DocumentSnapshot d, out string item, out int count)
        {
            count = 0;
            if (!d.TryGetValue("itemId", out item) || string.IsNullOrEmpty(item) || !d.TryGetValue("count", out count)) return false;
            count = Mathf.Clamp(count, 1, MostGift);
            return true;
        }

        // ---------- 보내기 ----------

        /// <summary>오늘 이 친구에게 이미 선물했는지</summary>
        public static bool GaveToday(string friendId)
        {
            return PlayerPrefs.GetString(GiftDayKey, "") == Today && ("|" + PlayerPrefs.GetString(GiftToKey, "") + "|").Contains("|" + friendId + "|");
        }

        private static string Today { get { return DateTime.Now.ToString("yyyy-MM-dd"); } }

        private static void RememberGift(string friendId)
        {
            string to = PlayerPrefs.GetString(GiftDayKey, "") == Today ? PlayerPrefs.GetString(GiftToKey, "") : "";
            PlayerPrefs.SetString(GiftDayKey, Today);
            PlayerPrefs.SetString(GiftToKey, to.Length > 0 ? to + "|" + friendId : friendId);
            PlayerPrefs.Save();
        }

        /// <summary>친구의 우편함에 선물을 넣어요. 앞의 선물을 아직 안 받았으면 Pending, 받지 않고 있으면 Closed</summary>
        public async Task<GiftAnswer> SendGiftAsync(string ownerId, string itemId, int count)
        {
            try
            {
                string me = await ServerSession.EnsureReadyAsync();
                if (me == null || string.IsNullOrEmpty(ownerId) || ownerId == me || string.IsNullOrEmpty(itemId)) return GiftAnswer.Failed;
                DocumentReference place = GiftsOf(ownerId).Document(me);
                Dictionary<string, object> gift = new Dictionary<string, object>
                {
                    { "adj", PlayerProfile.AdjIndex }, { "animal", PlayerProfile.AnimalIndex },
                    { "itemId", itemId }, { "count", Mathf.Clamp(count, 1, MostGift) }, { "createdAt", FieldValue.ServerTimestamp },
                };
                bool put = await FirebaseFirestore.DefaultInstance.RunTransactionAsync(async t =>
                {
                    if ((await t.GetSnapshotAsync(place)).Exists) return false;
                    t.Set(place, gift);
                    return true;
                });
                if (!put) return GiftAnswer.Pending;
                RememberGift(ownerId);
                PushMail.Tell(ownerId, true);
                return GiftAnswer.Ok;
            }
            catch (Exception e)
            {
                if (Denied(e)) return GiftAnswer.Closed;
                Debug.LogWarning("[서버] 선물을 넣지 못했어요: " + e.Message);
                return GiftAnswer.Failed;
            }
        }

        // ---------- 받기 ----------

        /// <summary>선물을 서버에서 꺼내요. 꺼냈으면 그 선물을, 이미 없거나 실패하면 null을 돌려줘요. 바구니에 넣는 것은 부른 쪽에서 해요</summary>
        public async Task<GiftEntry> TakeGiftAsync(GiftEntry gift)
        {
            try
            {
                string me = await ServerSession.EnsureReadyAsync();
                if (me == null) return null;
                DocumentReference place = GiftsOf(me).Document(gift.fromId);
                GiftEntry got = await FirebaseFirestore.DefaultInstance.RunTransactionAsync(async t =>
                {
                    DocumentSnapshot d = await t.GetSnapshotAsync(place);
                    string item;
                    int count;
                    if (!d.Exists || !Read(d, out item, out count)) return null;
                    t.Delete(place);
                    return new GiftEntry { fromId = gift.fromId, fromName = gift.fromName, itemId = item, count = count, createdUnix = gift.createdUnix };
                });
                gifts.RemoveAll(g => g.fromId == gift.fromId);
                Tell();
                return got;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[서버] 선물을 받지 못했어요: " + e.Message);
                return null;
            }
        }

        // ---------- 지우기 ----------

        /// <summary>차단한 사람의 선물을 목록과 서버에서 지워요</summary>
        public async void DropGift(string fromId)
        {
            if (gifts.RemoveAll(g => g.fromId == fromId) > 0) Tell();
            try
            {
                string me = await ServerSession.EnsureReadyAsync();
                if (me != null) await GiftsOf(me).Document(fromId).DeleteAsync();
            }
            catch (Exception e) { Debug.LogWarning("[서버] 선물을 지우지 못했어요: " + e.Message); }
        }

        private void ClearGifts()
        {
            gifts.Clear();
            PlayerPrefs.DeleteKey(GiftDayKey);
            PlayerPrefs.DeleteKey(GiftToKey);
        }

        // 트랜잭션의 오류는 다른 오류 안에 싸여 올 때가 있어요
        private static bool Denied(Exception e)
        {
            for (; e != null; e = e.InnerException)
            {
                FirestoreException f = e as FirestoreException;
                if (f != null && f.ErrorCode == FirestoreError.PermissionDenied) return true;
            }
            return false;
        }
    }
}
