// =============================================================
// IFriendRepository.cs
// 친구 관련 읽기·쓰기 통로입니다. 지금은 기기 안 파일, MVP 이후에는 서버 버전으로 바꿔 끼워요.
// =============================================================
using System.Collections.Generic;

namespace MindGarden
{
    public interface IFriendRepository
    {
        List<FriendInfo> GetFriends();
        List<FriendRequestInfo> GetIncoming();
        List<FriendRequestInfo> GetOutgoing();

        /// <summary>친구 코드로 요청을 보냅니다.</summary>
        FriendAddResult SendRequest(string code);

        /// <summary>받은 요청을 수락합니다.</summary>
        bool Accept(string userId);

        /// <summary>받은 요청을 거절합니다. 상대에게는 알리지 않아요.</summary>
        void Decline(string userId);

        void RemoveFriend(string userId);
        void SetFavorite(string userId, bool favorite);

        /// <summary>차단: 친구에서 지우고, 방문·인사를 주고받지 못하게 해요.</summary>
        void Block(string userId, string name);
        bool IsBlocked(string userId);

        /// <summary>차단한 사람 목록 (설정 화면용)</summary>
        List<BlockedUser> GetBlocked();

        /// <summary>차단을 풉니다. 친구 사이는 돌아오지 않고, 다시 친구 코드로 추가해야 해요.</summary>
        void Unblock(string userId);

        /// <summary>정해진 사유로 신고합니다. 상대에게는 알리지 않아요.</summary>
        void Report(string userId, string reasonId);
    }
}
