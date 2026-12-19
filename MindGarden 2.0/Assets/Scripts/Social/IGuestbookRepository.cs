// =============================================================
// IGuestbookRepository.cs
// 방명록을 읽고 쓰는 통로입니다. 기기 안 파일 버전과 서버(Firestore) 버전이 있어요.
// 서버는 기다려야 해서 모든 동작이 비동기(await)예요.
// =============================================================
using System.Collections.Generic;
using System.Threading.Tasks;

namespace MindGarden
{
    public interface IGuestbookRepository
    {
        /// <summary>해당 정원에 남겨진 인사 (최신순)</summary>
        Task<List<GuestbookEntry>> GetEntriesAsync(string ownerId);

        /// <summary>인사를 남깁니다. 같은 사람이 다시 남기면 앞의 인사를 바꿔 줘요.</summary>
        Task<bool> PostAsync(string ownerId, GuestbookEntry entry);

        /// <summary>정원 주인이 인사 하나를 지웁니다.</summary>
        Task DeleteAsync(string ownerId, string entryId);
    }
}
