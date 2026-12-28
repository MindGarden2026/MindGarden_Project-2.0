using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Firebase.Firestore;
using UnityEngine;

namespace MindGarden
{
    /// <summary>정원지기가 나에게 보낸 선물 하나</summary>
    public class CareGift
    {
        public string id, words;
        public GiftPart[] parts;
        public long createdUnix;
    }

    // 정원지기(운영자)가 한 사람에게 보낸 선물을 우편함으로 받아요.
    //  - 자리: careGifts/{번호} = { to, gifts, words, state, until, createdAt, takenAt }
    //  - 보내는 것은 관리자 페이지에서만 해요. 받는 사람은 state를 waiting에서 taken으로 한 번만 바꿀 수 있어요 (server/firestore.rules).
    //  - 서버에는 받았다고 적었는데 게임이 꺼져서 못 넣은 선물은, 다음에 우편함을 열 때 다시 보여 줘요.
    public partial class GuestbookServer
    {
        private const string OpeningKey = "care_opening";       // 받는 중이던 선물 번호

        // 관리자 페이지의 gifts.js와 같아야 해요
        private static readonly Dictionary<string, string> CareWords = new Dictionary<string, string>
        {
            { "sorry", "불편을 드려 미안해요." }, { "report", "알려 줘서 고마워요." }, { "event", "함께해 줘서 고마워요." }, { "thanks", "늘 들러 줘서 고마워요." },
        };

        private List<CareGift> cares = new List<CareGift>();

        /// <summary>정원지기가 보낸, 아직 받지 않은 선물 (새것부터)</summary>
        public List<CareGift> Cares { get { return new List<CareGift>(cares); } }

        public static string WordsOf(CareGift c)
        {
            string text;
            return c.words != null && CareWords.TryGetValue(c.words, out text) ? text : "작은 마음을 담아 보내요.";
        }

        private static CollectionReference CareAll { get { return FirebaseFirestore.DefaultInstance.Collection("careGifts"); } }
        private static string Opening { get { return PlayerPrefs.GetString(OpeningKey, ""); } }

        private static void SetOpening(string id)
        {
            if (string.IsNullOrEmpty(id)) PlayerPrefs.DeleteKey(OpeningKey); else PlayerPrefs.SetString(OpeningKey, id);
            PlayerPrefs.Save();
        }

        // 못 불러와도 인사와 친구 선물은 그대로 보여 줘요
        private async Task LoadCares(string me)
        {
            try
            {
                QuerySnapshot found = await Answer(CareAll.WhereEqualTo("to", me).WhereEqualTo("state", "waiting").Limit(20).GetSnapshotAsync());
                List<CareGift> list = new List<CareGift>();
                long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                foreach (DocumentSnapshot d in found.Documents)
                {
                    long until;
                    if (!d.TryGetValue("until", out until) || until <= now) continue;
                    AddCare(list, d);
                }
                string half = Opening;
                if (half.Length > 0 && !list.Exists(c => c.id == half))
                {
                    if (GiftBox.Taken(GiftBox.CareKey(half))) SetOpening(null);
                    else
                    {
                        DocumentSnapshot d = await Answer(CareAll.Document(half).GetSnapshotAsync(Source.Server));
                        string state;
                        if (d.Exists && d.TryGetValue("state", out state) && state == "taken") AddCare(list, d);
                        else if (!d.Exists) SetOpening(null);
                    }
                }
                list.Sort((a, b) => b.createdUnix.CompareTo(a.createdUnix));
                cares = list;
            }
            catch (Exception e)
            {
                if (Denied(e)) SetOpening(null);
                Debug.LogWarning("[서버] 정원지기의 선물을 불러오지 못했어요: " + e.Message);
            }
        }

        private static void AddCare(List<CareGift> list, DocumentSnapshot d)
        {
            if (GiftBox.Taken(GiftBox.CareKey(d.Id))) return;
            GiftPart[] parts = PartsOf(d);
            if (parts.Length == 0) return;
            string words;
            d.TryGetValue("words", out words);
            Timestamp at;
            long when = d.TryGetValue("createdAt", out at) ? new DateTimeOffset(at.ToDateTime()).ToUnixTimeSeconds() : 0;
            list.Add(new CareGift { id = d.Id, words = words, parts = parts, createdUnix = when });
        }

        private static GiftPart[] PartsOf(DocumentSnapshot d)
        {
            List<GiftPart> parts = new List<GiftPart>();
            object raw;
            IEnumerable<object> all = d.ToDictionary().TryGetValue("gifts", out raw) ? raw as IEnumerable<object> : null;
            if (all == null) return parts.ToArray();
            foreach (object o in all)
            {
                IDictionary<string, object> g = o as IDictionary<string, object>;
                object type, id, count;
                if (g == null || !g.TryGetValue("type", out type) || !g.TryGetValue("id", out id) || !g.TryGetValue("count", out count)) continue;
                parts.Add(new GiftPart { type = type as string, id = id as string, count = (int)Convert.ToInt64(count) });
            }
            return parts.ToArray();
        }

        /// <summary>선물을 받겠다고 서버에 적어요. 되면 true이고, 정원에 넣은 다음 CareDone을 불러 주세요. 이미 없거나 실패하면 false</summary>
        public async Task<bool> TakeCareAsync(CareGift gift)
        {
            bool again = Opening == gift.id;        // 지난번에 받다가 끊긴 선물
            try
            {
                string me = await ServerSession.EnsureReadyAsync();
                if (me == null) return false;
                SetOpening(gift.id);
                DocumentReference place = CareAll.Document(gift.id);
                bool ok = await FirebaseFirestore.DefaultInstance.RunTransactionAsync(async t =>
                {
                    DocumentSnapshot d = await t.GetSnapshotAsync(place);
                    string state;
                    if (!d.Exists || !d.TryGetValue("state", out state)) return false;
                    if (state == "taken") return again;
                    if (state != "waiting") return false;
                    t.Update(place, new Dictionary<string, object> { { "state", "taken" }, { "takenAt", FieldValue.ServerTimestamp } });
                    return true;
                });
                if (!ok) DropCare(gift.id);
                return ok;
            }
            catch (Exception e)
            {
                if (Denied(e)) DropCare(gift.id);       // 거뒀거나 기간이 끝났어요
                Debug.LogWarning("[서버] 정원지기의 선물을 받지 못했어요: " + e.Message);
                return false;
            }
        }

        /// <summary>정원에 넣고 저장까지 마쳤어요</summary>
        public void CareDone(string id) { DropCare(id); }

        private void DropCare(string id)
        {
            SetOpening(null);
            if (cares.RemoveAll(c => c.id == id) > 0) Tell();
        }

        private void ClearCares()
        {
            cares.Clear();
            SetOpening(null);
        }
    }
}
