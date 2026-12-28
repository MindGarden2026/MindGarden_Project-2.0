using System;
using System.Security.Cryptography;
using UnityEngine;

namespace MindGarden
{
    // 앱 잠금 설정과 비밀번호 확인 (이 휴대폰에만 저장돼요)
    //  - 비밀번호는 그대로 적지 않고, 되돌릴 수 없는 값으로 바꿔서 저장해요.
    //  - 옆 사람이 일기장을 여는 것을 막는 잠금이에요. 일기 파일은 이 잠금과 따로 늘 암호로 잠겨 있어요 (KeyVault).
    //  - 다섯 번 틀리면 쉬었다가 다시 해요. 틀려도 기록은 지우지 않아요.
    public static class AppLock
    {
        public const int Length = 4;
        private const int Tries = 5, Rounds = 20000;
        private const string OnKey = "lock_on", GameKey = "lock_game", BioKey = "lock_bio", SaltKey = "lock_salt", HashKey = "lock_hash", FailKey = "lock_fails", UntilKey = "lock_until";

        /// <summary>설정이 바뀌었을 때</summary>
        public static event Action Changed;

        /// <summary>이번에 이미 열었는지. 게임을 끄거나 1분 넘게 나가 있으면 다시 잠겨요</summary>
        public static bool Unlocked { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Unlocked = false;
            Changed = null;
        }

        public static bool On { get { return PlayerPrefs.GetInt(OnKey, 0) == 1 && PlayerPrefs.HasKey(HashKey); } }

        /// <summary>게임 전체를 잠글지. 아니면 일기장만</summary>
        public static bool WholeGame
        {
            get { return PlayerPrefs.GetInt(GameKey, 0) == 1; }
            set { Write(GameKey, value); }
        }

        /// <summary>지문이나 얼굴로도 열지</summary>
        public static bool Bio
        {
            get { return PlayerPrefs.GetInt(BioKey, 0) == 1; }
            set { Write(BioKey, value); }
        }

        private static void Write(string key, bool on)
        {
            PlayerPrefs.SetInt(key, on ? 1 : 0);
            Tell();
        }

        private static void Tell()
        {
            PlayerPrefs.Save();
            if (Changed != null) Changed();
        }

        /// <summary>비밀번호를 정하고 잠금을 켜요</summary>
        public static void SetPin(string pin)
        {
            byte[] salt = new byte[16];
            using (RandomNumberGenerator r = RandomNumberGenerator.Create()) r.GetBytes(salt);
            PlayerPrefs.SetString(SaltKey, Convert.ToBase64String(salt));
            PlayerPrefs.SetString(HashKey, Convert.ToBase64String(Hash(pin, salt)));
            PlayerPrefs.SetInt(OnKey, 1);
            ClearFails();
            Unlocked = true;
            Tell();
        }

        /// <summary>잠금을 끄고 비밀번호를 지워요</summary>
        public static void Off()
        {
            foreach (string k in new[] { OnKey, GameKey, BioKey, SaltKey, HashKey }) PlayerPrefs.DeleteKey(k);
            ClearFails();
            Tell();
        }

        /// <summary>쉬어야 하는 남은 시간(초). 0이면 눌러 볼 수 있어요</summary>
        public static int Wait
        {
            get
            {
                long until;
                if (!long.TryParse(PlayerPrefs.GetString(UntilKey, ""), out until)) return 0;
                long left = until - DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                return left <= 0 ? 0 : (int)Math.Min(left, 300);
            }
        }

        public static bool Check(string pin)
        {
            if (Wait > 0) return false;
            bool same = false;
            try
            {
                byte[] want = Convert.FromBase64String(PlayerPrefs.GetString(HashKey, "")), got = Hash(pin, Convert.FromBase64String(PlayerPrefs.GetString(SaltKey, "")));
                int diff = want.Length ^ got.Length;
                for (int i = 0; i < want.Length && i < got.Length; i++) diff |= want[i] ^ got[i];
                same = diff == 0;
            }
            catch (Exception e) { Debug.LogWarning("[잠금] 비밀번호를 확인하지 못했어요: " + e.Message); }
            if (same)
            {
                ClearFails();
                PlayerPrefs.Save();
                return true;
            }
            int fails = PlayerPrefs.GetInt(FailKey, 0) + 1;
            PlayerPrefs.SetInt(FailKey, fails);
            // 30초, 1분, 2분, 4분, 5분…
            if (fails % Tries == 0) PlayerPrefs.SetString(UntilKey, (DateTimeOffset.UtcNow.ToUnixTimeSeconds() + Math.Min(300, 30 << Math.Min(4, fails / Tries - 1))).ToString());
            PlayerPrefs.Save();
            return false;
        }

        private static void ClearFails()
        {
            PlayerPrefs.DeleteKey(FailKey);
            PlayerPrefs.DeleteKey(UntilKey);
        }

        private static byte[] Hash(string pin, byte[] salt)
        {
            using (Rfc2898DeriveBytes kdf = new Rfc2898DeriveBytes(pin, salt, Rounds, HashAlgorithmName.SHA256)) return kdf.GetBytes(32);
        }
    }
}
