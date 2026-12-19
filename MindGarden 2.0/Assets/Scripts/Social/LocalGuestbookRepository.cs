// =============================================================
// LocalGuestbookRepository.cs
// 방명록을 기기 안 파일(guestbook.json)에 저장합니다. 서버가 생기기 전 시험용이에요.
// =============================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

namespace MindGarden
{
    public class LocalGuestbookRepository : IGuestbookRepository
    {
        private const string FileName = "guestbook.json";
        private const int MaxEntriesPerBook = 50;     // 한 정원에 보관하는 인사 수 (넘으면 오래된 것부터 정리)

        private readonly string path;

        public LocalGuestbookRepository(string folder = null)
        {
            if (string.IsNullOrEmpty(folder)) folder = Application.persistentDataPath;
            path = Path.Combine(folder, FileName);
        }

        public Task<List<GuestbookEntry>> GetEntriesAsync(string ownerId) { return Task.FromResult(GetEntries(ownerId)); }
        public Task<bool> PostAsync(string ownerId, GuestbookEntry entry) { return Task.FromResult(Post(ownerId, entry)); }
        public Task DeleteAsync(string ownerId, string entryId) { Delete(ownerId, entryId); return Task.CompletedTask; }

        public List<GuestbookEntry> GetEntries(string ownerId)
        {
            GuestbookBook book = FindBook(Load(), ownerId, false);
            List<GuestbookEntry> result = book != null ? new List<GuestbookEntry>(book.entries) : new List<GuestbookEntry>();
            result.Sort((a, b) => b.createdUnix.CompareTo(a.createdUnix));
            return result;
        }

        public bool Post(string ownerId, GuestbookEntry entry)
        {
            if (string.IsNullOrEmpty(ownerId) || entry == null || string.IsNullOrEmpty(entry.phraseId)) return false;

            GuestbookStore store = Load();
            GuestbookBook book = FindBook(store, ownerId, true);

            if (string.IsNullOrEmpty(entry.id)) entry.id = Guid.NewGuid().ToString("N");
            if (entry.createdUnix <= 0) entry.createdUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

            // 같은 사람이 같은 날 남긴 인사는 하나만 (새 인사가 앞의 것을 바꿔요)
            DateTime day = ToLocalDate(entry.createdUnix);
            book.entries.RemoveAll(e => e.fromId == entry.fromId && ToLocalDate(e.createdUnix) == day);

            book.entries.Add(entry);
            if (book.entries.Count > MaxEntriesPerBook)
            {
                book.entries.Sort((a, b) => a.createdUnix.CompareTo(b.createdUnix));
                book.entries.RemoveRange(0, book.entries.Count - MaxEntriesPerBook);
            }

            Save(store);
            return true;
        }

        public void Delete(string ownerId, string entryId)
        {
            GuestbookStore store = Load();
            GuestbookBook book = FindBook(store, ownerId, false);
            if (book == null) return;
            book.entries.RemoveAll(e => e.id == entryId);
            Save(store);
        }

        // ---------------------------------------------------------
        private static DateTime ToLocalDate(long unix)
        {
            return DateTimeOffset.FromUnixTimeSeconds(unix).LocalDateTime.Date;
        }

        private static GuestbookBook FindBook(GuestbookStore store, string ownerId, bool create)
        {
            foreach (GuestbookBook b in store.books) if (b.ownerId == ownerId) return b;
            if (!create) return null;
            GuestbookBook nb = new GuestbookBook { ownerId = ownerId };
            store.books.Add(nb);
            return nb;
        }

        private GuestbookStore Load()
        {
            try
            {
                if (File.Exists(path))
                {
                    GuestbookStore s = JsonUtility.FromJson<GuestbookStore>(File.ReadAllText(path));
                    if (s != null)
                    {
                        if (s.books == null) s.books = new List<GuestbookBook>();
                        foreach (GuestbookBook b in s.books) if (b.entries == null) b.entries = new List<GuestbookEntry>();
                        return s;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Guestbook] 읽기 실패: " + e.Message);
            }
            return new GuestbookStore();
        }

        private void Save(GuestbookStore store)
        {
            try
            {
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, JsonUtility.ToJson(store));
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
            }
            catch (Exception e)
            {
                Debug.LogError("[Guestbook] 저장 실패: " + e.Message);
            }
        }
    }
}
