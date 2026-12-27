// =============================================================
// EmotionBackup.cs
// 감정 기록을 "비밀번호로 잠근 백업 코드"로 만들고, 코드에서 다시 풀어 줍니다.
//
// [왜 필요한가요?]
//  감정 기록 파일(emotions.mge)은 이 기기의 금고(Keystore)로 잠근 키로만 풀려요.
//  기기를 바꾸면 그 키가 없어서 기록을 읽을 수 없어요.
//  그래서 "사용자가 정한 비밀번호"로 따로 잠근 백업 코드를 만들어 둬요.
//
// [코드가 만들어지는 과정]
//  기록(JSON) → 압축(GZip) → AES-256 암호화 → HMAC-SHA256 서명 → 글자(Base64)로 바꿈
//  - 비밀번호는 PBKDF2(SHA-256, 10만 번 반복)로 암호 키 두 개(암호화용·서명용)로 바꿔요.
//  - 맨 앞에 "MGB1:" 표식이 붙어서 코드인지 알아볼 수 있어요.
//  - 비밀번호가 틀리거나 코드가 조금이라도 바뀌면 서명이 맞지 않아 열리지 않아요.
//
// ※ 비밀번호는 어디에도 저장하지 않아요. 잊으면 이 코드는 아무도 풀 수 없어요.
// ※ 이 코드는 서버로 보내지 않아요. 사용자가 직접 복사·공유해서 보관해요.
// =============================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace MindGarden
{
    public static class EmotionBackup
    {
        public const string Prefix = "MGB1:";
        public const int MinPasswordLength = 6;

        private const int SaltBytes = 16;
        private const int IvBytes = 16;
        private const int MacBytes = 32;
        private const int KeyBytes = 32;
        private const int Iterations = 100000;
        private const int MaxPlainBytes = 20 * 1024 * 1024;   // 압축을 풀었을 때 허용하는 최대 크기 (이상한 코드 방어)
        private const int MaxMemoLength = 1000;
        private static readonly byte[] Magic = { (byte)'M', (byte)'G', (byte)'B', 1 };

        // =========================================================
        // 백업 코드 만들기
        // =========================================================
        public static string CreateCode(IReadOnlyList<EmotionEntry> entries, string password)
        {
            EmotionLog log = new EmotionLog();
            if (entries != null) foreach (EmotionEntry e in entries) log.entries.Add(e);

            byte[] json = Encoding.UTF8.GetBytes(JsonUtility.ToJson(log));
            byte[] packed = Compress(json);

            byte[] salt = RandomBytes(SaltBytes);
            DeriveKeys(password, salt, out byte[] encKey, out byte[] macKey);

            using (Aes aes = Aes.Create())
            {
                aes.Key = encKey;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                aes.GenerateIV();

                byte[] cipher;
                using (ICryptoTransform enc = aes.CreateEncryptor())
                    cipher = enc.TransformFinalBlock(packed, 0, packed.Length);

                // body = 표식 + salt + IV + 암호문
                byte[] body = new byte[Magic.Length + SaltBytes + IvBytes + cipher.Length];
                int at = 0;
                Buffer.BlockCopy(Magic, 0, body, at, Magic.Length); at += Magic.Length;
                Buffer.BlockCopy(salt, 0, body, at, SaltBytes); at += SaltBytes;
                Buffer.BlockCopy(aes.IV, 0, body, at, IvBytes); at += IvBytes;
                Buffer.BlockCopy(cipher, 0, body, at, cipher.Length);

                byte[] mac;
                using (HMACSHA256 h = new HMACSHA256(macKey)) mac = h.ComputeHash(body);

                byte[] all = new byte[body.Length + MacBytes];
                Buffer.BlockCopy(body, 0, all, 0, body.Length);
                Buffer.BlockCopy(mac, 0, all, body.Length, MacBytes);
                return Prefix + Convert.ToBase64String(all);
            }
        }

        // =========================================================
        // 백업 코드 풀기. 성공하면 true, 실패하면 false + 사용자에게 보여 줄 이유(error)
        // =========================================================
        public static bool TryRestore(string code, string password, out List<EmotionEntry> entries, out string error)
        {
            entries = null;
            error = null;

            string clean = Normalize(code);
            if (string.IsNullOrEmpty(clean) || !clean.StartsWith(Prefix, StringComparison.Ordinal))
            {
                error = "백업 코드가 아니에요. 코드를 처음부터 끝까지 복사했는지 확인해 주세요.";
                return false;
            }

            byte[] all;
            try { all = Convert.FromBase64String(clean.Substring(Prefix.Length)); }
            catch (FormatException)
            {
                error = "코드가 중간에 끊기거나 바뀐 것 같아요. 다시 복사해 주세요.";
                return false;
            }

            int minLength = Magic.Length + SaltBytes + IvBytes + 16 + MacBytes;
            if (all.Length < minLength)
            {
                error = "코드가 너무 짧아요. 처음부터 끝까지 복사했는지 확인해 주세요.";
                return false;
            }
            for (int i = 0; i < Magic.Length; i++)
            {
                if (all[i] != Magic[i])
                {
                    error = "이 앱에서 만든 코드가 아니거나 지원하지 않는 형식이에요.";
                    return false;
                }
            }

            byte[] salt = new byte[SaltBytes];
            Buffer.BlockCopy(all, Magic.Length, salt, 0, SaltBytes);
            DeriveKeys(password, salt, out byte[] encKey, out byte[] macKey);

            // 서명 확인: 비밀번호가 틀렸거나 코드가 바뀌었으면 여기서 걸러져요
            int bodyLength = all.Length - MacBytes;
            byte[] expected;
            using (HMACSHA256 h = new HMACSHA256(macKey)) expected = h.ComputeHash(all, 0, bodyLength);
            byte[] actual = new byte[MacBytes];
            Buffer.BlockCopy(all, bodyLength, actual, 0, MacBytes);
            if (!ConstantTimeEquals(expected, actual))
            {
                Debug.LogError("[Backup] 서명 불일치: 코드 " + clean.Length + "글자, 비밀번호 " + (password ?? "").Length + "글자");   // 비밀번호·코드 내용은 남기지 않아요
                error = "비밀번호가 맞지 않거나 코드가 손상됐어요.";
                return false;
            }

            try
            {
                byte[] iv = new byte[IvBytes];
                Buffer.BlockCopy(all, Magic.Length + SaltBytes, iv, 0, IvBytes);
                int cipherStart = Magic.Length + SaltBytes + IvBytes;

                byte[] packed;
                using (Aes aes = Aes.Create())
                {
                    aes.Key = encKey;
                    aes.IV = iv;
                    aes.Mode = CipherMode.CBC;
                    aes.Padding = PaddingMode.PKCS7;
                    using (ICryptoTransform dec = aes.CreateDecryptor())
                        packed = dec.TransformFinalBlock(all, cipherStart, bodyLength - cipherStart);
                }

                byte[] json = Decompress(packed);
                EmotionLog log = JsonUtility.FromJson<EmotionLog>(Encoding.UTF8.GetString(json));
                if (log == null || log.entries == null)
                {
                    error = "코드 안의 기록을 읽지 못했어요.";
                    return false;
                }

                entries = Sanitize(log.entries);
                return true;
            }
            catch (Exception)
            {
                error = "코드를 여는 중 문제가 생겼어요. 코드가 손상됐을 수 있어요.";
                return false;
            }
        }

        // 바깥에서 온 값이므로, 이상한 기록은 걸러내고 길이를 제한해요
        private static List<EmotionEntry> Sanitize(List<EmotionEntry> source)
        {
            List<EmotionEntry> result = new List<EmotionEntry>(source.Count);
            foreach (EmotionEntry e in source)
            {
                if (e == null || e.createdUnixSeconds <= 0) continue;
                if (!Enum.IsDefined(typeof(EmotionType), e.emotion)) continue;

                string memo = e.memo ?? "";
                if (memo.Length > MaxMemoLength) memo = memo.Substring(0, MaxMemoLength);

                result.Add(new EmotionEntry
                {
                    createdUnixSeconds = e.createdUnixSeconds,
                    emotion = e.emotion,
                    intensity = Math.Max(1, Math.Min(3, e.intensity)),
                    memo = memo
                });
            }
            return result;
        }

        // =========================================================
        // 도우미
        // =========================================================
        // 복사하다 생긴 줄바꿈·공백은 무시해요
        private static string Normalize(string code)
        {
            if (string.IsNullOrEmpty(code)) return "";
            StringBuilder sb = new StringBuilder(code.Length);
            foreach (char c in code)
                if (!char.IsWhiteSpace(c)) sb.Append(c);
            return sb.ToString();
        }

        private static void DeriveKeys(string password, byte[] salt, out byte[] encKey, out byte[] macKey)
        {
            using (Rfc2898DeriveBytes kdf = new Rfc2898DeriveBytes(password ?? "", salt, Iterations, HashAlgorithmName.SHA256))
            {
                byte[] both = kdf.GetBytes(KeyBytes * 2);
                encKey = new byte[KeyBytes];
                macKey = new byte[KeyBytes];
                Buffer.BlockCopy(both, 0, encKey, 0, KeyBytes);
                Buffer.BlockCopy(both, KeyBytes, macKey, 0, KeyBytes);
            }
        }

        private static byte[] RandomBytes(int n)
        {
            byte[] b = new byte[n];
            using (RandomNumberGenerator rng = RandomNumberGenerator.Create()) rng.GetBytes(b);
            return b;
        }

        private static byte[] Compress(byte[] data)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (GZipStream gz = new GZipStream(ms, CompressionMode.Compress, true))
                    gz.Write(data, 0, data.Length);
                return ms.ToArray();
            }
        }

        private static byte[] Decompress(byte[] data)
        {
            using (MemoryStream input = new MemoryStream(data))
            using (GZipStream gz = new GZipStream(input, CompressionMode.Decompress))
            using (MemoryStream output = new MemoryStream())
            {
                byte[] buf = new byte[8192];
                int n;
                while ((n = gz.Read(buf, 0, buf.Length)) > 0)
                {
                    output.Write(buf, 0, n);
                    if (output.Length > MaxPlainBytes) throw new InvalidDataException("too large");
                }
                return output.ToArray();
            }
        }

        private static bool ConstantTimeEquals(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            int diff = 0;
            for (int i = 0; i < a.Length; i++) diff |= a[i] ^ b[i];
            return diff == 0;
        }
    }
}
