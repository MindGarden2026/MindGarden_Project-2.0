// =============================================================
// FriendData.cs
// 친구 목록·요청·차단·신고를 담는 데이터입니다.
// 이름은 닉네임 조합(예: 졸린 두더지)이라 자유 텍스트가 없어요.
// =============================================================
using System;
using System.Collections.Generic;

namespace MindGarden
{
    [Serializable]
    public class FriendInfo
    {
        public string id;
        public string name;
        public bool favorite;
        public List<PublicAppearanceEntry> appearance = new List<PublicAppearanceEntry>();
    }

    [Serializable]
    public class FriendRequestInfo
    {
        public string id;                 // 요청을 보낸(받는) 사람 id
        public string name;
        public long createdUnix;
        public List<PublicAppearanceEntry> appearance = new List<PublicAppearanceEntry>();
    }

    [Serializable]
    public class BlockedUser
    {
        public string id;
        public string name;
    }

    [Serializable]
    public class FriendReport
    {
        public string targetId;
        public string reasonId;           // 정해진 사유 id
        public long createdUnix;
    }

    [Serializable]
    public class FriendStore
    {
        public bool seeded;                                            // 시험용 가짜 친구를 넣었는지
        public List<FriendInfo> friends = new List<FriendInfo>();
        public List<FriendRequestInfo> incoming = new List<FriendRequestInfo>();   // 받은 요청
        public List<FriendRequestInfo> outgoing = new List<FriendRequestInfo>();   // 보낸 요청 (대기 중)
        public List<string> blocked = new List<string>();                  // 차단한 사람 id (판단용)
        public List<BlockedUser> blockedUsers = new List<BlockedUser>();   // 차단 목록에 보여 줄 이름
        public List<FriendReport> reports = new List<FriendReport>();
    }

    public enum FriendAddResult
    {
        Sent,           // 요청을 보냈어요
        AutoAccepted,   // 상대가 먼저 보낸 요청이 있어서 바로 친구가 됐어요
        NotFound,       // 없는 코드 (차단한 사용자도 같은 결과로 알려요)
        Self,           // 내 코드
        AlreadyFriend,
        AlreadySent,
        Failed,         // 인터넷이나 서버 문제로 보내지 못했어요
    }
}
