// =============================================================
// IAsyncFriendRepository.cs
// 서버처럼 "답이 늦게 오는" 친구 저장소가 추가로 지키는 약속이에요.
//  - 화면은 늘 가진 목록(캐시)을 바로 보여 주고, RefreshAsync()가 끝나면 Changed 로 알려 줘요.
//  - 친구 코드로 요청은 서버에 물어봐야 해서 결과를 기다리는 SendRequestAsync 를 써요.
// 기기 저장 버전(LocalFriendRepository)은 이걸 구현하지 않아도 돼요.
// =============================================================
using System;
using System.Threading.Tasks;

namespace MindGarden
{
    public interface IAsyncFriendRepository : IFriendRepository
    {
        /// <summary>목록이 새로 바뀌었을 때 (화면을 다시 그리라는 신호)</summary>
        event Action Changed;

        /// <summary>서버에서 최신 목록을 가져와 캐시를 갱신해요.</summary>
        Task RefreshAsync();

        Task<FriendAddResult> SendRequestAsync(string code);
    }
}
