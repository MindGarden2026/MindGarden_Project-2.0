// =============================================================
// IPublicGardenRepository.cs
// 공개용 정원 정보를 "내보내고(Publish) / 가져오는(Fetch)" 통로입니다.
// 지금은 기기 안 파일, MVP 이후에는 서버 버전으로 바꿔 끼웁니다.
// =============================================================
namespace MindGarden
{
    public interface IPublicGardenRepository
    {
        /// <summary>내 정원 공개 정보를 저장/업로드합니다.</summary>
        void Publish(PublicGardenData data);

        /// <summary>방문할 정원의 공개 정보를 가져옵니다. 없으면 null.</summary>
        /// <param name="ownerId">정원 주인 식별자 (로컬 버전에서는 무시)</param>
        PublicGardenData Fetch(string ownerId);
    }
}
