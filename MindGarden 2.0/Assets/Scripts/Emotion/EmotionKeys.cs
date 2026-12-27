using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using UnityEngine;

namespace MindGarden
{
    // 마음 기록을 잠그는 암호 키를 보관해요.
    //  - 예전: 키를 mg.key 파일에 그대로 두었어요.
    //  - 지금: 키를 휴대폰의 금고(Keystore)로 잠가 mg.key2에 둬요.
    //
    // 옮길 때 기록을 잃지 않으려고 두 번에 나눠서 해요.
    //  1) 처음 켰을 때: mg.key2를 만들고, 다시 열어서 같은지 확인해요. mg.key는 그대로 둬요.
    //  2) 다음에 켰을 때: mg.key2가 열리고 그 키로 기록까지 읽히면, 그때 mg.key를 지워요.
    // 금고가 잠깐 말을 듣지 않으면(Busy) 아무것도 바꾸지 않아요. 그동안의 처리는 EncryptedEmotionStore에 있어요.
    public class EmotionKeys
    {
        public const int KeyBytes = 64;
        private static readonly byte[] Magic = { (byte)'M', (byte)'G', (byte)'K', 1 };

        private readonly string plainPath, boxPath;
        private readonly IKeyVault vault;

        public EmotionKeys(string folder, IKeyVault vault)
        {
            plainPath = Path.Combine(folder, "mg.key");
            boxPath = Path.Combine(folder, "mg.key2");
            this.vault = vault;
        }

        /// <summary>키를 가져와요. 없으면 새로 만들어요. 금고가 지금 열리지 않으면 null이에요 (기록 파일을 건드리면 안 돼요).</summary>
        /// <param name="reads">이 키로 기록이 읽히는지. 기록 파일이 아직 없으면 true를 돌려주세요.</param>
        public byte[] Load(Func<byte[], bool> reads)
        {
            byte[] plain = ReadPlain(plainPath);
            if (!vault.Available) return plain ?? Create();

            if (File.Exists(boxPath))
            {
                byte[] key;
                VaultResult r = OpenBox(out key);
                if (r == VaultResult.Ok)
                {
                    if (plain == null) return key;
                    if (Same(plain, key))
                    {
                        if (reads(key)) Wipe(plainPath);        // 다시 켠 뒤에도 잘 열리니 이제 지워요
                        return key;
                    }
                    if (reads(key)) return key;
                    if (!reads(plain)) return key;
                    PutInBox(plain);
                    return plain;
                }
                if (plain != null)
                {
                    if (r == VaultResult.Lost) PutInBox(plain);
                    return plain;
                }
                if (r == VaultResult.Busy) return null;

                // 다시는 열 수 없어요. 상자는 지우지 않고 이름만 바꿔 두고 새 키로 시작해요
                Debug.LogWarning("[마음 기록] 암호 키를 열 수 없어서 새로 만들어요.");
                Move(boxPath, boxPath + ".lost_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
            }
            else if (plain != null)
            {
                PutInBox(plain);
                return plain;
            }
            return Create();
        }

        // 새 키. 금고 상자가 다음에도 열리는지 볼 때까지는 파일에도 둬요
        private byte[] Create()
        {
            byte[] key = NewKey();
            WritePlain(plainPath, key);
            if (vault.Available) PutInBox(key);
            return key;
        }

        private VaultResult OpenBox(out byte[] key)
        {
            key = null;
            byte[] file;
            try { file = File.ReadAllBytes(boxPath); }
            catch (Exception e) { Debug.LogWarning("[마음 기록] 암호 키 상자를 읽지 못했어요: " + e.Message); return VaultResult.Busy; }
            if (file.Length <= Magic.Length) return VaultResult.Lost;
            for (int i = 0; i < Magic.Length; i++) if (file[i] != Magic[i]) return VaultResult.Lost;
            byte[] box = new byte[file.Length - Magic.Length];
            Buffer.BlockCopy(file, Magic.Length, box, 0, box.Length);

            VaultResult r = VaultResult.Busy;
            for (int i = 0; i < 3; i++)         // 켜자마자는 금고가 늦게 준비되는 휴대폰이 있어요
            {
                if (i > 0) Thread.Sleep(80);
                r = vault.Open(box, out key);
                if (r == VaultResult.Ok) break;
            }
            if (r == VaultResult.Ok && (key == null || key.Length != KeyBytes)) r = VaultResult.Lost;
            if (r != VaultResult.Ok) key = null;
            return r;
        }

        // 금고에 넣고, 다시 꺼내 같은지 본 다음에만 상자 파일로 남겨요. 안 되면 예전 파일을 계속 써요
        private void PutInBox(byte[] key)
        {
            try
            {
                byte[] box, again;
                if (vault.Seal(key, out box) != VaultResult.Ok || vault.Open(box, out again) != VaultResult.Ok || !Same(key, again)) return;
                byte[] file = new byte[Magic.Length + box.Length];
                Buffer.BlockCopy(Magic, 0, file, 0, Magic.Length);
                Buffer.BlockCopy(box, 0, file, Magic.Length, box.Length);
                string temp = boxPath + ".tmp";
                File.WriteAllBytes(temp, file);
                if (File.Exists(boxPath)) File.Delete(boxPath);
                File.Move(temp, boxPath);
            }
            catch (Exception e) { Debug.LogWarning("[마음 기록] 암호 키를 금고로 옮기지 못했어요. 다음에 다시 해요: " + e.Message); }
        }

        // ---------- 도구 (잠깐 쓰는 키에도 같이 써요) ----------

        public static byte[] NewKey()
        {
            byte[] key = new byte[KeyBytes];
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create()) rng.GetBytes(key);
            return key;
        }

        public static byte[] ReadPlain(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                byte[] saved = File.ReadAllBytes(path);
                return saved.Length == KeyBytes ? saved : null;
            }
            catch (Exception e) { Debug.LogWarning("[마음 기록] 키 파일을 읽지 못했어요: " + e.Message); return null; }
        }

        public static void WritePlain(string path, byte[] key)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, key);
            }
            catch (Exception e) { Debug.LogError("[마음 기록] 키 파일을 저장하지 못했어요: " + e.Message); }
        }

        /// <summary>내용을 0으로 덮어쓴 다음 지워요</summary>
        public static void Wipe(string path)
        {
            try
            {
                if (!File.Exists(path)) return;
                File.WriteAllBytes(path, new byte[KeyBytes]);
                File.Delete(path);
            }
            catch (Exception e) { Debug.LogWarning("[마음 기록] 옛 키 파일을 지우지 못했어요: " + e.Message); }
        }

        private static void Move(string from, string to)
        {
            try { File.Move(from, to); }
            catch (Exception e) { Debug.LogWarning("[마음 기록] 이름을 바꾸지 못했어요: " + e.Message); }
        }

        private static bool Same(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }
    }
}
