// =============================================================
// EncryptedEmotionStore.cs
// 감정 기록을 "암호화한 파일"로 기기 안에 저장하고 불러옵니다.
//
// [암호화 방식]
//  - AES-256(CBC) 로 내용을 숨기고,
//  - HMAC-SHA256 으로 "누가 파일을 몰래 고치지 않았는지" 확인합니다.
//    (암호화 후 서명하는 방식이라, 파일이 손상되면 열리지 않고 바로 알 수 있어요)
//
// [파일 구조]  emotions.mge = 표식(4바이트) + IV(16) + 암호문 + 서명(32)
//
// [암호 키]
//  EmotionKeys가 휴대폰의 금고(Android Keystore)로 잠가 보관해요. 에디터에서는 mg.key 파일을 써요.
//
// [금고가 잠깐 열리지 않을 때]
//  원래 기록 파일은 건드리지 않고, 새 기록만 옆 파일(emotions.side.mge)에 따로 적어요.
//  다음에 금고가 열리면 옆 파일을 원래 기록에 합치고 지워요. 그동안 Waiting이 true예요.
// =============================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace MindGarden
{
    public class EncryptedEmotionStore : IEmotionStore
    {
        // ---------- 설정값 ----------
        private const string DataFileName = "emotions.mge";
        private const string SideFileName = "emotions.side.mge", SideKeyName = "mg.side.key";
        private const int EncKeyBytes = 32; // AES-256용 키 길이
        private const int MacKeyBytes = 32; // HMAC용 키 길이
        private const int IvBytes = 16;     // AES 블록 크기
        private const int MacBytes = 32;    // HMAC-SHA256 결과 길이

        // 파일 맨 앞에 붙이는 표식: 'M','G','E', 형식 번호 1
        private static readonly byte[] Magic = { (byte)'M', (byte)'G', (byte)'E', 1 };

        // ---------- 내부 상태 ----------
        private readonly string mainPath, sidePath, sideKeyPath;
        private readonly EmotionKeys keys;
        private string dataPath, backupPath;        // 지금 쓰는 파일 (보통은 mainPath)
        private byte[] encKey;
        private byte[] macKey;
        private EmotionLog log = new EmotionLog();

        public IReadOnlyList<EmotionEntry> Entries => log.entries;

        /// <param name="folder">저장 폴더. 비워 두면 앱 전용 폴더(persistentDataPath)를 씁니다.</param>
        /// <param name="vault">암호 키를 잠글 금고. 비워 두면 휴대폰의 금고를 씁니다.</param>
        public EncryptedEmotionStore(string folder = null, IKeyVault vault = null)
        {
            if (string.IsNullOrEmpty(folder))
                folder = Application.persistentDataPath;

            mainPath = Path.Combine(folder, DataFileName);
            sidePath = Path.Combine(folder, SideFileName);
            sideKeyPath = Path.Combine(folder, SideKeyName);
            keys = new EmotionKeys(folder, vault ?? new PhoneKeyVault());
            UseFile(mainPath);
        }

        private void UseFile(string path)
        {
            dataPath = path;
            backupPath = path + ".bak";
        }

        /// <summary>금고가 잠깐 열리지 않아서 지난 기록을 보여 줄 수 없는 동안 true. 기록은 그대로 있어요.</summary>
        public bool Waiting { get; private set; }

        // =========================================================
        // 불러오기
        // =========================================================
        public void Load()
        {
            log = new EmotionLog();
            UseFile(mainPath);
            byte[] key = keys.Load(Reads);
            Waiting = key == null;
            if (Waiting)
            {
                Debug.LogWarning("[마음 기록] 암호 키가 지금 열리지 않아요. 새 기록은 따로 적어 두었다가 나중에 합쳐요.");
                byte[] side = EmotionKeys.ReadPlain(sideKeyPath);
                if (side == null)
                {
                    side = EmotionKeys.NewKey();
                    EmotionKeys.WritePlain(sideKeyPath, side);
                }
                UseKey(side);
                UseFile(sidePath);
                LoadFiles();
                return;
            }
            UseKey(key);
            LoadFiles();
            TakeSide(key);
        }

        // 금고가 열리지 않던 동안 따로 적은 기록을 합쳐요
        private void TakeSide(byte[] key)
        {
            byte[] side = EmotionKeys.ReadPlain(sideKeyPath);
            if (side == null) return;
            EmotionLog extra;
            UseKey(side);
            bool read = TryReadFile(sidePath, out extra) || TryReadFile(sidePath + ".bak", out extra);
            UseKey(key);
            if (!read && (File.Exists(sidePath) || File.Exists(sidePath + ".bak"))) return;      // 읽지 못하면 지우지 않고 둬요
            if (read)
            {
                MergeFrom(extra.entries);
                if (!saved) return;             // 합친 것이 저장된 다음에만 지워요
            }
            DropSide();
        }

        private void DropSide()
        {
            try
            {
                foreach (string f in new[] { sidePath, sidePath + ".bak", sidePath + ".tmp" }) if (File.Exists(f)) File.Delete(f);
                EmotionKeys.Wipe(sideKeyPath);
            }
            catch (Exception e) { Debug.LogWarning("[마음 기록] 따로 적은 파일을 지우지 못했어요: " + e.Message); }
        }

        private void LoadFiles()
        {

            // 저장 파일이 아직 없으면 첫 실행이에요. 빈 기록으로 시작합니다.
            if (!File.Exists(dataPath) && !File.Exists(backupPath))
                return;

            // 1) 본 파일 → 2) 백업 파일 순서로 읽어 봅니다.
            if (TryReadFile(dataPath, out EmotionLog loaded) ||
                TryReadFile(backupPath, out loaded))
            {
                log = loaded;
                return;
            }

            // 둘 다 못 읽으면 파일을 지우지 않고 이름만 바꿔 보관합니다. (복구 가능성 유지)
            Debug.LogWarning("[EmotionStore] 저장 파일을 읽지 못했습니다. 이름을 바꿔 보관하고 새로 시작합니다.");
            try
            {
                string stamp = DateTime.Now.ToString("yyyyMMdd_HHmmss");
                if (File.Exists(dataPath)) File.Move(dataPath, dataPath + ".corrupt_" + stamp);
                if (File.Exists(backupPath)) File.Move(backupPath, dataPath + ".corrupt_" + stamp + ".bak");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[EmotionStore] 손상 파일 보관 실패: " + e.Message);
            }
        }

        private bool TryReadFile(string path, out EmotionLog result)
        {
            result = null;
            if (!File.Exists(path)) return false;

            try
            {
                byte[] fileBytes = File.ReadAllBytes(path);
                if (!TryDecrypt(fileBytes, out byte[] plain)) return false;

                string json = Encoding.UTF8.GetString(plain);
                EmotionLog parsed = JsonUtility.FromJson<EmotionLog>(json);
                if (parsed == null) return false;
                if (parsed.entries == null) parsed.entries = new List<EmotionEntry>();

                result = parsed;
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[EmotionStore] 읽기 실패 (" + Path.GetFileName(path) + "): " + e.Message);
                return false;
            }
        }

        // =========================================================
        // 추가 / 조회
        // =========================================================
        public void Add(EmotionEntry entry)
        {
            if (entry == null) return;

            log.entries.Add(entry); // 메모리에는 먼저 반영 (저장이 실패해도 화면은 정상 동작)
            Save();
        }

        public const int MaxMemoLength = 1000;

        public void UpdateMemo(EmotionEntry entry, string memo)
        {
            if (entry == null || !log.entries.Contains(entry)) return;
            memo = (memo ?? "").Trim();
            if (memo.Length > MaxMemoLength) memo = memo.Substring(0, MaxMemoLength);
            entry.memo = memo;
            Save();
        }

        public void Rewrite(EmotionEntry entry, EmotionType type, string memo, string ask)
        {
            if (entry == null || !log.entries.Contains(entry)) return;
            entry.emotion = (int)type;
            entry.ask = ask ?? "";
            UpdateMemo(entry, memo);
        }

        public bool Remove(EmotionEntry entry)
        {
            if (entry == null) return false;
            bool removed = log.entries.Remove(entry);
            if (removed) Save();
            return removed;
        }

        public void Clear()
        {
            log.entries.Clear();
            Save();
            Save();         // 한 번 더 저장해야 예비 파일(.bak)에도 지난 기록이 남지 않아요
            try
            {
                foreach (string old in Directory.GetFiles(Path.GetDirectoryName(mainPath), DataFileName + ".corrupt_*")) File.Delete(old);
                // 지난 기록을 열지 못하는 동안 지웠다면, 나중에 되살아나지 않게 원래 파일도 지워요
                if (Waiting) foreach (string f in new[] { mainPath, mainPath + ".bak" }) if (File.Exists(f)) File.Delete(f);
            }
            catch (Exception e) { Debug.LogWarning("[마음 기록] 열리지 않던 옛 파일을 지우지 못했어요: " + e.Message); }
        }

        public int MergeFrom(IReadOnlyList<EmotionEntry> imported)
        {
            if (imported == null || imported.Count == 0) return 0;

            // 이미 있는 기록을 (시각, 감정)으로 찾아볼 수 있게 모아 둬요
            Dictionary<string, EmotionEntry> existing = new Dictionary<string, EmotionEntry>();
            foreach (EmotionEntry e in log.entries)
                existing[e.createdUnixSeconds + ":" + e.emotion] = e;

            int added = 0;
            bool changed = false;
            foreach (EmotionEntry src in imported)
            {
                if (src == null) continue;
                string key = src.createdUnixSeconds + ":" + src.emotion;
                if (existing.TryGetValue(key, out EmotionEntry found))
                {
                    // 이미 있는 기록: 메모만 비어 있으면 채워 줘요 (내용을 덮어쓰지는 않아요)
                    if (string.IsNullOrEmpty(found.memo) && !string.IsNullOrEmpty(src.memo))
                    {
                        found.memo = src.memo;
                        changed = true;
                    }
                    continue;
                }

                EmotionEntry copy = new EmotionEntry
                {
                    createdUnixSeconds = src.createdUnixSeconds,
                    emotion = src.emotion,
                    intensity = src.intensity,
                    memo = src.memo ?? "",
                    ask = src.ask ?? ""
                };
                log.entries.Add(copy);
                existing[key] = copy;
                added++;
                changed = true;
            }

            if (changed)
            {
                log.entries.Sort((x, y) => x.createdUnixSeconds.CompareTo(y.createdUnixSeconds));
                Save();
            }
            return added;
        }

        public EmotionEntry GetLatestToday()
        {
            DateTime today = DateTime.Now.Date;

            // 뒤에서부터 찾으면 "가장 최근 기록"이 먼저 걸립니다.
            for (int i = log.entries.Count - 1; i >= 0; i--)
            {
                if (log.entries[i].Emotion != EmotionType.Note && log.entries[i].LocalTime.Date == today)
                    return log.entries[i];
            }
            return null;
        }

        // =========================================================
        // 저장하기
        // =========================================================
        private bool saved = true;      // 마지막 저장이 되었는지

        private void Save()
        {
            saved = false;
            try
            {
                string json = JsonUtility.ToJson(log);
                byte[] fileBytes = Encrypt(Encoding.UTF8.GetBytes(json));

                string tmpPath = dataPath + ".tmp";
                File.WriteAllBytes(tmpPath, fileBytes);          // 1) 임시 파일에 먼저 씀

                if (File.Exists(dataPath))
                {
                    File.Copy(dataPath, backupPath, true);        // 2) 기존 파일을 백업으로 복사
                    File.Delete(dataPath);
                }
                File.Move(tmpPath, dataPath);                     // 3) 임시 파일을 본 파일로 교체
                saved = true;
            }
            catch (Exception e)
            {
                // 저장 실패가 게임을 멈추게 하지는 않습니다.
                Debug.LogError("[EmotionStore] 저장 실패: " + e.Message);
            }
        }

        // =========================================================
        // 암호 키
        // =========================================================
        private void UseKey(byte[] all)
        {
            encKey = new byte[EncKeyBytes];
            macKey = new byte[MacKeyBytes];
            Buffer.BlockCopy(all, 0, encKey, 0, EncKeyBytes);
            Buffer.BlockCopy(all, EncKeyBytes, macKey, 0, MacKeyBytes);
        }

        // 이 키로 기록이 읽히는지. 기록이 아직 없으면 true
        private bool Reads(byte[] key)
        {
            if (!File.Exists(mainPath) && !File.Exists(mainPath + ".bak")) return true;
            UseKey(key);
            EmotionLog ignored;
            return TryReadFile(mainPath, out ignored) || TryReadFile(mainPath + ".bak", out ignored);
        }

        // =========================================================
        // 암호화 / 복호화
        // =========================================================
        public byte[] Seal(byte[] plain) { return Encrypt(plain); }
        public bool Unseal(byte[] file, out byte[] plain) { return TryDecrypt(file, out plain); }

        private byte[] Encrypt(byte[] plain)
        {
            using (Aes aes = Aes.Create())
            {
                aes.Key = encKey;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                aes.GenerateIV(); // 저장할 때마다 새 IV (같은 내용도 매번 다른 암호문)

                byte[] cipher;
                using (ICryptoTransform encryptor = aes.CreateEncryptor())
                {
                    cipher = encryptor.TransformFinalBlock(plain, 0, plain.Length);
                }

                // body = 표식 + IV + 암호문
                byte[] body = new byte[Magic.Length + IvBytes + cipher.Length];
                Buffer.BlockCopy(Magic, 0, body, 0, Magic.Length);
                Buffer.BlockCopy(aes.IV, 0, body, Magic.Length, IvBytes);
                Buffer.BlockCopy(cipher, 0, body, Magic.Length + IvBytes, cipher.Length);

                // 결과 = body + 서명
                byte[] mac = ComputeMac(body, body.Length);
                byte[] result = new byte[body.Length + MacBytes];
                Buffer.BlockCopy(body, 0, result, 0, body.Length);
                Buffer.BlockCopy(mac, 0, result, body.Length, MacBytes);
                return result;
            }
        }

        private bool TryDecrypt(byte[] file, out byte[] plain)
        {
            plain = null;

            // 최소 길이 확인: 표식 + IV + (암호문 최소 1블록 16) + 서명
            if (file == null || file.Length < Magic.Length + IvBytes + 16 + MacBytes)
                return false;

            // 표식 확인
            for (int i = 0; i < Magic.Length; i++)
                if (file[i] != Magic[i]) return false;

            // 서명 확인 (파일이 바뀌었거나 키가 다르면 여기서 걸러집니다)
            int bodyLength = file.Length - MacBytes;
            byte[] expected = ComputeMac(file, bodyLength);
            byte[] actual = new byte[MacBytes];
            Buffer.BlockCopy(file, bodyLength, actual, 0, MacBytes);
            if (!ConstantTimeEquals(expected, actual)) return false;

            // 복호화
            byte[] iv = new byte[IvBytes];
            Buffer.BlockCopy(file, Magic.Length, iv, 0, IvBytes);

            int cipherStart = Magic.Length + IvBytes;
            int cipherLength = bodyLength - cipherStart;

            using (Aes aes = Aes.Create())
            {
                aes.Key = encKey;
                aes.IV = iv;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;

                using (ICryptoTransform decryptor = aes.CreateDecryptor())
                {
                    plain = decryptor.TransformFinalBlock(file, cipherStart, cipherLength);
                }
            }
            return true;
        }

        private byte[] ComputeMac(byte[] data, int length)
        {
            using (HMACSHA256 hmac = new HMACSHA256(macKey))
            {
                return hmac.ComputeHash(data, 0, length);
            }
        }

        // 걸리는 시간으로 값을 짐작하지 못하게, 끝까지 비교하는 방식입니다.
        private static bool ConstantTimeEquals(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }
    }
}
