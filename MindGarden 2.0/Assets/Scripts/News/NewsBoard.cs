using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;

namespace MindGarden
{
    /// <summary>정원 소식 하나. 관리자 페이지(server/web/news)가 만들어요</summary>
    [Serializable]
    public class NewsItem
    {
        public string id, kind, title, body, version;
        public long from, until;        // 보이는 때 (초). until이 0이면 끝이 없어요
        public bool popup;
        public bool must;               // 꼭 필요한 업데이트 (안내 창에 [나중에]가 없어요)
        public GiftPart[] gifts;        // 함께 온 선물 (없으면 비어 있어요)
        public int rev;                 // [다시 알리기]를 할 때마다 1씩 커져요

        public string Key { get { return id + "#" + rev; } }
        public bool IsRest { get { return kind == "rest"; } }
        public bool HasGift { get { return gifts != null && gifts.Length > 0; } }
        public bool GiftTaken { get { return HasGift && GiftBox.Taken(GiftBox.NewsKey(id)); } }
        /// <summary>아직 받을 수 있는 기간인지</summary>
        public bool GiftOpen { get { return HasGift && until > DateTimeOffset.UtcNow.ToUnixTimeSeconds(); } }
        public string FirstLine { get { return body.Split('\n')[0].Trim(); } }

        /// <summary>이 소식의 새 버전이 지금 앱보다 높은지</summary>
        public bool NeedsUpdate { get { return kind == "update" && NewsBoard.IsHigher(version, Application.version); } }
    }

    // 정원 소식 (업데이트, 점검, 안내)을 받아 오는 곳
    //  - 서버의 news/board 한 장만 읽어요. 로그인하지 않고, 누구인지도 보내지 않아서 친구 기능이 꺼져 있어도 읽을 수 있어요.
    //  - 켤 때와, 30분 넘게 떠났다가 돌아왔을 때 새로 받아요. 받은 것은 휴대폰에 두어서 인터넷이 없어도 보여요.
    //  - 읽은 기록과 지운 기록은 이 휴대폰에만 있어요. 지운 소식은 관리자가 [다시 알리기]를 했을 때만 다시 보여요.
    public class NewsBoard : MonoBehaviour
    {
        private const string Address = "https://firestore.googleapis.com/v1/projects/mindgarden-b78ca/databases/(default)/documents/news/board";
        private const string StartedKey = "news_started", SeenKey = "news_seen", ReadKey = "news_read", ToldKey = "news_told", GoneKey = "news_gone";
        private const double AgainMinutes = 30, RetryMinutes = 10;

        // JsonUtility가 값을 넣어요
#pragma warning disable 0649
        [Serializable] private class Reply { public Fields fields; }
        [Serializable] private class Fields { public Value json; }
        [Serializable] private class Value { public string stringValue; }
        [Serializable] private class Board { public NewsItem[] items; }
#pragma warning restore 0649

        private static NewsItem[] all = new NewsItem[0];
        private static readonly List<NewsItem> now = new List<NewsItem>();      // 지금 보일 것 (새것부터)
        private static HashSet<string> seen = new HashSet<string>(), read = new HashSet<string>(), told = new HashSet<string>(), gone = new HashSet<string>();

        /// <summary>소식이나 읽은 표시가 바뀌었을 때</summary>
        public static event Action Changed;
        public static List<NewsItem> Items { get { return now; } }
        /// <summary>목록을 아직 보지 않은 새 소식이 있는지</summary>
        public static bool HasNew { get; private set; }
        public static bool Failed { get; private set; }

        /// <summary>지금 앱보다 새로운 버전의 소식 (여럿이면 가장 높은 버전). 없으면 null. 이 휴대폰에서 지운 소식도 봐요</summary>
        public static NewsItem Newer { get; private set; }
        /// <summary>꼭 업데이트해야 하는지. 이번에 켠 뒤로 소식을 받았을 때만 true예요 (인터넷이 없을 때 게임이 막히지 않게)</summary>
        public static bool MustUpdate { get; private set; }
        private static bool fetched;

#if UNITY_EDITOR
        /// <summary>업데이트 안내 창을 PC에서 미리 봐요 (게임을 멈추면 사라져요)</summary>
        public static void Pretend(bool must)
        {
            Newer = new NewsItem { id = "preview", kind = "update", title = "새 버전 0.2.0", body = "밭 위로 지나다닐 수 있어요\n산책할 때 화면이 천천히 돌아요\n나무 아래 벤치에 앉아 쉴 수 있어요", version = "0.2.0", must = must };
            MustUpdate = must;
        }
#endif

        private static void FindNewer(long at)
        {
            Newer = null;
            MustUpdate = false;
            foreach (NewsItem n in all)
            {
                if (!n.NeedsUpdate || n.from > at || n.until > 0 && n.until <= at) continue;
                if (Newer == null || IsHigher(n.version, Newer.version)) Newer = n;
                MustUpdate |= n.must && fetched;
            }
        }

        /// <summary>업데이트 안내 창으로 이미 보여 줬어요. 소식 창으로는 띄우지 않아요</summary>
        public static void SkipPopup(NewsItem n)
        {
            if (told.Add(n.Key)) Save();
        }

        private DateTime next = DateTime.MinValue;
        private float sortIn;
        private bool busy;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            all = new NewsItem[0];
            now.Clear();
            HasNew = Failed = false;
            Newer = null;
            MustUpdate = fetched = false;
            Changed = null;
        }

        private static string Kept { get { return Path.Combine(Application.persistentDataPath, "news.json"); } }

        private void Awake()
        {
            seen = Load(SeenKey);
            read = Load(ReadKey);
            told = Load(ToldKey);
            gone = Load(GoneKey);
            try { if (File.Exists(Kept)) all = Parse(File.ReadAllText(Kept)) ?? all; }
            catch (Exception) { }           // 못 읽으면 새로 받으면 돼요
            Sort();
        }

        private void Update()
        {
            if (!busy && DateTime.UtcNow >= next) StartCoroutine(Fetch());
            sortIn -= Time.unscaledDeltaTime;
            if (sortIn > 0f) return;
            sortIn = 20f;           // 예약한 시각이 되거나 기간이 끝난 것을 살펴봐요
            Sort();
        }

        private IEnumerator Fetch()
        {
            busy = true;
            next = DateTime.UtcNow.AddMinutes(RetryMinutes);
            using (UnityWebRequest req = UnityWebRequest.Get(Address))
            {
                req.timeout = 12;
                yield return req.SendWebRequest();
                NewsItem[] got = null;
                string text = null;
                if (req.result == UnityWebRequest.Result.Success)
                {
                    try
                    {
                        Reply r = JsonUtility.FromJson<Reply>(req.downloadHandler.text);
                        text = r != null && r.fields != null && r.fields.json != null ? r.fields.json.stringValue : null;
                        got = Parse(text);
                    }
                    catch (Exception) { }
                }
                else if (req.responseCode == 404) { text = "{}"; got = new NewsItem[0]; }      // 아직 한 번도 쓰지 않았어요
                Failed = got == null;
                fetched = got != null;
                if (got == null) Debug.LogWarning("[소식] 받지 못했어요. 잠시 뒤에 다시 해요: " + req.responseCode + " " + req.error);
                else
                {
                    all = got;
                    next = DateTime.UtcNow.AddMinutes(AgainMinutes);
                    try { File.WriteAllText(Kept, text); }
                    catch (Exception e) { Debug.LogWarning("[소식] 휴대폰에 두지 못했어요: " + e.Message); }
                    Begin();
                    Tidy();
                }
            }
            busy = false;
            Sort();
            Tell();
        }

        // 처음 받았을 때: 지난 소식을 새것으로 알리지 않아요. 창으로 띄우기로 한 것만 그대로 둬요
        private static void Begin()
        {
            if (PlayerPrefs.GetInt(StartedKey, 0) == 1) return;
            PlayerPrefs.SetInt(StartedKey, 1);
            long at = Now;
            foreach (NewsItem n in all)
            {
                if (n.popup || n.from > at) continue;
                seen.Add(n.Key);
                read.Add(n.Key);
            }
            Save();
        }

        // 게시판에서 없어진 소식의 기록은 지워요
        private static void Tidy()
        {
            HashSet<string> alive = new HashSet<string>();
            foreach (NewsItem n in all) alive.Add(n.Key);
            int before = seen.Count + read.Count + told.Count + gone.Count;
            seen.IntersectWith(alive);
            read.IntersectWith(alive);
            told.IntersectWith(alive);
            gone.IntersectWith(alive);
            if (seen.Count + read.Count + told.Count + gone.Count != before) Save();
        }

        private static NewsItem[] Parse(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            Board b = JsonUtility.FromJson<Board>(json);
            if (b == null) return null;
            List<NewsItem> list = new List<NewsItem>();
            if (b.items != null)
                foreach (NewsItem n in b.items)
                    if (n != null && !string.IsNullOrEmpty(n.id) && !string.IsNullOrEmpty(n.title) && n.body != null) list.Add(n);
            return list.ToArray();
        }

        private static long Now { get { return DateTimeOffset.UtcNow.ToUnixTimeSeconds(); } }

        private static void Sort()
        {
            long at = Now;
            FindNewer(at);
            List<NewsItem> fresh = new List<NewsItem>();
            foreach (NewsItem n in all) if (!gone.Contains(n.Key) && n.from <= at && (n.until <= 0 || n.until > at)) fresh.Add(n);
            fresh.Sort((a, b) => b.from.CompareTo(a.from));
            bool same = fresh.Count == now.Count;
            for (int i = 0; same && i < fresh.Count; i++) same = fresh[i] == now[i];
            if (same) return;
            now.Clear();
            now.AddRange(fresh);
            Tell();
        }

        private static void Tell()
        {
            HasNew = now.Exists(n => !seen.Contains(n.Key));
            if (Changed != null) Changed();
        }

        // ---------- 읽은 표시 ----------

        public static bool IsRead(NewsItem n) { return read.Contains(n.Key); }

        /// <summary>목록을 봤어요. 우편함의 깃발과 [소식]의 점이 사라져요</summary>
        public static void MarkSeen()
        {
            if (!HasNew) return;
            foreach (NewsItem n in now) seen.Add(n.Key);
            Save();
            Tell();
        }

        public static void MarkRead(NewsItem n)
        {
            seen.Add(n.Key);
            told.Add(n.Key);        // 먼저 읽은 것은 창으로 다시 띄우지 않아요
            if (!read.Add(n.Key)) return;
            Save();
            Tell();
        }

        // ---------- 지우기 ----------

        /// <summary>이 휴대폰에서 소식을 지워요</summary>
        public static void Delete(NewsItem n)
        {
            gone.Add(n.Key);
            Save();
            Sort();
        }

        // 읽었고, 받을 선물이 남지 않은 소식
        private static bool Done(NewsItem n) { return IsRead(n) && (!n.GiftOpen || n.GiftTaken); }

        public static bool AnyDone { get { return now.Exists(Done); } }

        /// <summary>읽은 소식을 모두 지워요. 아직 받지 않은 선물이 있는 소식은 남겨 둬요</summary>
        public static void DeleteDone()
        {
            foreach (NewsItem n in now) if (Done(n)) gone.Add(n.Key);
            Save();
            Sort();
        }

        /// <summary>창으로 띄울 중요한 소식. 없으면 null. restOnly면 점검 소식만 (쉬어 가기)</summary>
        public static NewsItem Urgent(bool restOnly)
        {
            NewsItem found = now.Find(n => n.popup && n.IsRest && !told.Contains(n.Key));
            return found != null || restOnly ? found : now.Find(n => n.popup && !told.Contains(n.Key));
        }

        /// <summary>창으로 띄웠어요. 점검이 아니면 그보다 오래된 창은 건너뛰어요 (오랜만에 온 사람에게 여러 번 뜨지 않게)</summary>
        public static void MarkTold(NewsItem shown)
        {
            if (!shown.IsRest) foreach (NewsItem n in now) if (n.popup && !n.IsRest && n.from <= shown.from) told.Add(n.Key);
            MarkRead(shown);
            Save();
        }

        private static HashSet<string> Load(string key)
        {
            return new HashSet<string>(PlayerPrefs.GetString(key, "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
        }

        private static void Save()
        {
            PlayerPrefs.SetString(SeenKey, string.Join(",", seen));
            PlayerPrefs.SetString(ReadKey, string.Join(",", read));
            PlayerPrefs.SetString(ToldKey, string.Join(",", told));
            PlayerPrefs.SetString(GoneKey, string.Join(",", gone));
            PlayerPrefs.Save();
        }

        /// <summary>1.10.0이 1.9.0보다 높아요</summary>
        public static bool IsHigher(string version, string than)
        {
            if (string.IsNullOrEmpty(version)) return false;
            string[] a = version.Split('.'), b = (than ?? "").Split('.');
            for (int i = 0; i < Mathf.Max(a.Length, b.Length); i++)
            {
                int x = 0, y = 0;
                if (i < a.Length) int.TryParse(a[i], out x);
                if (i < b.Length) int.TryParse(b[i], out y);
                if (x != y) return x > y;
            }
            return false;
        }
    }
}
