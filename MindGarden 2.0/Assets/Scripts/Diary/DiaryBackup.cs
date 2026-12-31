using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace MindGarden
{
    // 백업 파일: 마음 기록과 일기, 꾸민 쪽, 사진을 비밀번호로 잠가 파일 하나에 담아요.
    //  파일 = 표식(4) + salt(16) + IV(16) + 암호문 + 서명(32)
    //  암호문 안 = 묶음의 반복: 종류(4) + 이름 길이(4) + 이름 + 길이(4) + 내용. 종류 0에서 끝나요.
    //  - 사진이 많아도 메모리를 적게 쓰도록 한 장씩 읽고 써요.
    //  - 열 때는 서명을 먼저 확인해요. 비밀번호가 틀리거나 파일이 바뀌었으면 아무것도 읽지 않아요.
    //  - 비밀번호는 저장하지 않아요. 서버로 보내지도 않아요.
    // 아래 함수는 모두 다른 스레드에서 불러도 돼요 (JSON은 미리 만들어서 넘겨요).
    public static class DiaryBackup
    {
        public const string Extension = ".mongi";

        private const int End = 0, Records = 1, Pages = 2, Picture = 3;
        private const int Salt = 16, Iv = 16, Mac = 32, MaxPart = 32 * 1024 * 1024, MaxPhotos = 20000;
        private static readonly byte[] Magic = { (byte)'M', (byte)'G', (byte)'B', 2 };

        /// <summary>백업에 넣을 것. 화면 스레드에서 만들어요</summary>
        public class Source
        {
            public byte[] records, pages;
            public List<string> photos = new List<string>();
            internal DiaryStore.Vault vault;
        }

        public class Content
        {
            public byte[] records, pages;
            public int photos;
        }

        public static Source Collect()
        {
            EmotionLog log = new EmotionLog();
            foreach (EmotionEntry e in EmotionRecords.Store.Entries) log.entries.Add(e);
            Source s = new Source
            {
                records = Encoding.UTF8.GetBytes(JsonUtility.ToJson(log)),
                pages = Encoding.UTF8.GetBytes(JsonUtility.ToJson(DiaryStore.All)),
                vault = new DiaryStore.Vault(),
            };
            foreach (DiaryPage p in DiaryStore.All.pages)
                foreach (DiaryItem i in p.items)
                    if (i.kind == DiaryItem.Photo && !s.photos.Contains(i.id)) s.photos.Add(i.id);
            return s;
        }

        // ---------- 만들기 ----------

        /// <summary>파일을 만들고 정말 열리는지까지 확인해요. 문제가 있으면 예외가 나요. 담은 사진 수를 돌려줘요</summary>
        public static int Make(string path, string password, Source s)
        {
            byte[] salt = EmotionBackup.RandomBytes(Salt), encKey, macKey;
            EmotionBackup.DeriveKeys(password, salt, out encKey, out macKey);
            int count = 0;
            using (FileStream file = new FileStream(path, FileMode.Create, FileAccess.ReadWrite))
            {
                using (Aes aes = MakeAes(encKey))
                {
                    aes.GenerateIV();
                    file.Write(Magic, 0, Magic.Length);
                    file.Write(salt, 0, Salt);
                    file.Write(aes.IV, 0, Iv);
                    using (ICryptoTransform t = aes.CreateEncryptor())
                    {
                        CryptoStream c = new CryptoStream(file, t, CryptoStreamMode.Write);     // 닫으면 file도 닫혀서 따로 끝맺어요
                        Put(c, Records, "", s.records);
                        Put(c, Pages, "", s.pages);
                        foreach (string id in s.photos)
                        {
                            byte[] jpg = s.vault.Read(id);
                            if (jpg == null) continue;          // 이미 읽을 수 없는 사진은 건너뛰어요
                            Put(c, Picture, id, jpg);
                            count++;
                        }
                        Number(c, End);
                        c.FlushFinalBlock();
                    }
                }
                file.Flush();
                file.Position = 0;
                byte[] mac;
                using (HMACSHA256 h = new HMACSHA256(macKey)) mac = h.ComputeHash(file);
                file.Position = file.Length;
                file.Write(mac, 0, Mac);
            }
            Content check = Open(path, password, null);
            if (check.photos != count || check.records == null || check.records.Length != s.records.Length || check.pages == null) throw new InvalidDataException("check");
            return count;
        }

        private static void Put(Stream to, int kind, string name, byte[] data)
        {
            byte[] n = Encoding.UTF8.GetBytes(name);
            Number(to, kind);
            Number(to, n.Length);
            to.Write(n, 0, n.Length);
            Number(to, data.Length);
            to.Write(data, 0, data.Length);
        }

        private static void Number(Stream to, int v) { to.Write(new[] { (byte)v, (byte)(v >> 8), (byte)(v >> 16), (byte)(v >> 24) }, 0, 4); }

        // ---------- 열기 ----------

        public static bool Looks(string path)
        {
            using (FileStream f = File.OpenRead(path))
            {
                byte[] head = new byte[Magic.Length];
                if (f.Length < Magic.Length + Salt + Iv + 16 + Mac || !Fill(f, head)) return false;
                for (int i = 0; i < Magic.Length; i++) if (head[i] != Magic[i]) return false;
                return true;
            }
        }

        /// <summary>파일을 열어요. photo: 사진 하나를 읽을 때마다 (이름, 내용). 비밀번호가 틀리면 CryptographicException</summary>
        public static Content Open(string path, string password, Action<string, byte[]> photo)
        {
            using (FileStream file = File.OpenRead(path))
            {
                byte[] head = new byte[Magic.Length], salt = new byte[Salt], iv = new byte[Iv], encKey, macKey, mac = new byte[Mac];
                long body = file.Length - Mac;
                if (body < Magic.Length + Salt + Iv + 16 || !Fill(file, head) || !Fill(file, salt) || !Fill(file, iv)) throw new InvalidDataException("short");
                EmotionBackup.DeriveKeys(password, salt, out encKey, out macKey);

                file.Position = 0;
                byte[] real;
                using (HMACSHA256 h = new HMACSHA256(macKey)) real = h.ComputeHash(new Part(file, body));
                file.Position = body;
                if (!Fill(file, mac) || !EmotionBackup.ConstantTimeEquals(real, mac)) throw new CryptographicException("mac");

                file.Position = Magic.Length + Salt + Iv;
                Content all = new Content();
                using (Aes aes = MakeAes(encKey))
                {
                    aes.IV = iv;
                    using (ICryptoTransform t = aes.CreateDecryptor())
                    using (CryptoStream c = new CryptoStream(new Part(file, body - file.Position), t, CryptoStreamMode.Read))
                        while (true)
                        {
                            int kind = Number(c);
                            if (kind == End) return all;
                            byte[] name = Take(c, 256), data = Take(c, MaxPart);
                            if (kind == Records) all.records = data;
                            else if (kind == Pages) all.pages = data;
                            else if (kind == Picture)
                            {
                                if (++all.photos > MaxPhotos) throw new InvalidDataException("photos");
                                if (photo != null) photo(Encoding.UTF8.GetString(name), data);
                            }
                        }
                }
            }
        }

        private static Aes MakeAes(byte[] key)
        {
            Aes aes = Aes.Create();
            aes.Key = key;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            return aes;
        }

        private static byte[] Take(Stream from, int most)
        {
            int n = Number(from);
            if (n < 0 || n > most) throw new InvalidDataException("size");
            byte[] b = new byte[n];
            if (!Fill(from, b)) throw new InvalidDataException("end");
            return b;
        }

        private static int Number(Stream from)
        {
            byte[] b = new byte[4];
            if (!Fill(from, b)) throw new InvalidDataException("end");
            return b[0] | (b[1] << 8) | (b[2] << 16) | (b[3] << 24);
        }

        private static bool Fill(Stream from, byte[] b)
        {
            for (int at = 0; at < b.Length;)
            {
                int n = from.Read(b, at, b.Length - at);
                if (n <= 0) return false;
                at += n;
            }
            return true;
        }

        // 파일의 정해진 길이만 읽게 해요 (끝의 서명을 빼려고)
        private class Part : Stream
        {
            private readonly Stream from;
            private long left;

            public Part(Stream from, long length) { this.from = from; left = length; }

            public override int Read(byte[] buffer, int offset, int count)
            {
                if (left <= 0) return 0;
                int n = from.Read(buffer, offset, (int)Math.Min(count, left));
                left -= n;
                return n;
            }

            public override bool CanRead { get { return true; } }
            public override bool CanSeek { get { return false; } }
            public override bool CanWrite { get { return false; } }
            public override long Length { get { throw new NotSupportedException(); } }
            public override long Position { get { throw new NotSupportedException(); } set { throw new NotSupportedException(); } }
            public override void Flush() { }
            public override long Seek(long offset, SeekOrigin origin) { throw new NotSupportedException(); }
            public override void SetLength(long value) { throw new NotSupportedException(); }
            public override void Write(byte[] buffer, int offset, int count) { throw new NotSupportedException(); }
        }
    }
}
