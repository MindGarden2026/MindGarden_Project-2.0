using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Firebase.Firestore;
using UnityEngine;

namespace MindGarden
{
    // 친구 코드를 서버에서 겹치지 않게 정해요.
    //  - 서버에 내 코드가 이미 있으면 그대로 쓰고, 없으면 이 기기의 코드를 신청해요. 남이 쓰는 코드면 새로 뽑아요.
    //  - 이미 있는 코드는 보안 규칙이 덮어쓰지 못하게 막아서, 두 사람이 같은 코드를 가질 수 없어요.
    //  - 저장 위치: friendCodes/{코드} = { uid }
    public static class FriendCodeService
    {
        private const int Tries = 8;
        private static string claimed, claimedBy;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() { claimed = claimedBy = null; }

        /// <summary>서버 정보를 지웠을 때</summary>
        public static void Forget() { claimed = claimedBy = null; }

        /// <summary>서버에서 확정된 내 코드. 아직이면 null</summary>
        public static string Claimed { get { return claimed; } }

        /// <summary>내 코드를 확정해서 돌려줘요. 실패하면 null</summary>
        public static async Task<string> EnsureClaimedAsync(string uid)
        {
            if (string.IsNullOrEmpty(uid)) return null;
            if (claimed != null && claimedBy == uid) return claimed;
            try
            {
                FirebaseFirestore db = FirebaseFirestore.DefaultInstance;
                DocumentSnapshot me = await db.Collection("users").Document(uid).GetSnapshotAsync(Source.Server);
                string saved;
                if (me.Exists && me.TryGetValue("friendCode", out saved) && PlayerProfile.SetFriendCode(saved)) return Adopt(uid, saved);

                string code = PlayerProfile.FriendCode;
                for (int i = 0; i < Tries; i++)
                {
                    DocumentReference at = db.Collection("friendCodes").Document(code);
                    DocumentSnapshot found = await at.GetSnapshotAsync(Source.Server);
                    string owner;
                    if (found.Exists && found.TryGetValue("uid", out owner) && owner == uid) return Adopt(uid, code);
                    if (!found.Exists)
                    {
                        try
                        {
                            await at.SetAsync(new Dictionary<string, object> { { "uid", uid } });
                            return Adopt(uid, code);
                        }
                        catch (FirestoreException e)
                        {
                            // 그 사이 남이 먼저 가져갔으면 새 코드로. 인터넷 문제면 나중에 다시 해요
                            if (e.ErrorCode != FirestoreError.PermissionDenied) throw;
                        }
                    }
                    code = PlayerProfile.RandomFriendCode();
                }
                Debug.LogWarning("[서버] 친구 코드를 정하지 못했어요. 보안 규칙이 게시됐는지 확인해 주세요.");
            }
            catch (Exception e)
            {
                Debug.LogWarning("[서버] 친구 코드를 확인하지 못했어요. 나중에 다시 시도해요: " + e.Message);
            }
            return null;
        }

        private static string Adopt(string uid, string code)
        {
            PlayerProfile.SetFriendCode(code);
            claimed = code;
            claimedBy = uid;
            return code;
        }
    }
}
