using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace MindGarden
{
    // 낚시 수첩에 적히는 것
    //  - 처음 만난 날과 곳, 가장 큰 크기는 정원과 함께 저장해요 (ProgressData.catches).
    //  - 내가 적은 한 줄과 사진은 이 휴대폰에만 있어요. 서버에도, 휴대폰의 구글 백업에도 넣지 않아요.
    public static class FishLog
    {
        public const int NoteLength = 60;
        private const string NoteKey = "fish_note_";

        private static List<CatchSave> List
        {
            get
            {
                ProgressData d = ProgressStore.Data;
                if (d.catches == null) d.catches = new List<CatchSave>();
                return d.catches;
            }
        }

        public static bool Any { get { return List.Count > 0; } }
        public static CatchSave Of(CatchInfo c) { return List.Find(x => x != null && x.id == c.id); }
        public static bool Met(CatchInfo c) { return Of(c) != null; }

        /// <summary>만난 친구들 (만난 차례대로)</summary>
        public static List<CatchInfo> Friends()
        {
            List<CatchInfo> all = new List<CatchInfo>();
            foreach (CatchSave s in List)
            {
                CatchInfo c = s != null ? CatchBook.Find(s.id) : null;
                if (c != null) all.Add(c);
            }
            return all;
        }

        /// <summary>만난 친구를 적어요. 처음이면 true</summary>
        public static bool Write(CatchInfo c, float cm, bool glow, bool atSea)
        {
            CatchSave s = Of(c);
            bool first = s == null;
            if (first) List.Add(s = new CatchSave { id = c.id, day = DateTime.Now.ToString("yyyy-MM-dd"), scene = CatchBook.Scene(), sea = atSea });
            if (cm > s.size) s.size = cm;
            if (glow) s.glow = true;
            ProgressStore.Save();
            return first;
        }

        // ---------- 한 줄과 사진 ----------

        public static string Note(CatchInfo c) { return PlayerPrefs.GetString(NoteKey + c.id, ""); }

        public static void SetNote(CatchInfo c, string raw)
        {
            StringBuilder sb = new StringBuilder();
            foreach (char k in raw ?? "") if (k == '\n' || !char.IsControl(k) && k != '<' && k != '>') sb.Append(k);
            string text = sb.ToString().Trim();
            if (text.Length == 0) PlayerPrefs.DeleteKey(NoteKey + c.id); else PlayerPrefs.SetString(NoteKey + c.id, text);
            PlayerPrefs.Save();
        }

        public static string PhotoPath(CatchInfo c) { return Path.Combine(Application.persistentDataPath, "fish_" + c.id + ".jpg"); }

        public static bool KeepPhoto(CatchInfo c, byte[] jpg)
        {
            if (jpg == null) return false;
            try { File.WriteAllBytes(PhotoPath(c), jpg); return true; }
            catch (Exception e) { Debug.LogWarning("[낚시 수첩] 사진을 남기지 못했어요: " + e.Message); return false; }
        }

        /// <summary>마음 기록을 모두 지울 때: 적어 둔 한 줄도 같이 지워요</summary>
        public static void ForgetNotes()
        {
            foreach (CatchInfo c in CatchBook.All) PlayerPrefs.DeleteKey(NoteKey + c.id);
            PlayerPrefs.Save();
        }

        /// <summary>시험용: 모두 처음으로</summary>
        public static void Clear()
        {
            ForgetNotes();
            List.Clear();
            foreach (CatchInfo c in CatchBook.All)
            {
                try { if (File.Exists(PhotoPath(c))) File.Delete(PhotoPath(c)); }
                catch (Exception e) { Debug.LogWarning("[낚시 수첩] 사진을 지우지 못했어요: " + e.Message); }
            }
            ProgressStore.Save();
        }
    }
}
