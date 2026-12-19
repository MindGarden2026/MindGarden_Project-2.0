// =============================================================
// IProgressRepository.cs
// "진행 상황을 저장하고 불러오는 창구"의 약속(인터페이스)입니다.
//
// 지금은 LocalProgressRepository(기기 파일)가 이 약속을 지켜요.
// MVP 이후 서버를 도입할 때는 ServerProgressRepository 를 새로 만들어
// 바꿔 끼우기만 하면 되고, 정원 쪽 스크립트는 고칠 필요가 없습니다.
// =============================================================
namespace MindGarden
{
    public interface IProgressRepository
    {
        /// <summary>저장된 진행 상황을 읽어 옵니다. 저장된 것이 없으면 빈 데이터를 돌려줘요.</summary>
        ProgressData Load();

        /// <summary>진행 상황을 저장합니다.</summary>
        void Save(ProgressData data);
    }
}
