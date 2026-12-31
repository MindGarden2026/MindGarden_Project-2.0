// =============================================================
// IEmotionStore.cs
// "감정 기록을 어딘가에 저장하고 불러오는 창구"의 약속(인터페이스)입니다.
//
// 지금은 EncryptedEmotionStore(암호화 파일)가 이 약속을 지켜요.
// 나중에 저장 방식을 바꾸더라도
// 이 약속만 지키면 다른 스크립트는 고칠 필요가 없습니다.
// =============================================================
using System.Collections.Generic;

namespace MindGarden
{
    public interface IEmotionStore
    {
        /// <summary>지금까지의 모든 기록 (오래된 것이 앞)</summary>
        IReadOnlyList<EmotionEntry> Entries { get; }

        /// <summary>지난 기록을 잠깐 열 수 없는 동안 true. 기록이 사라진 것은 아니에요.</summary>
        bool Waiting { get; }

        /// <summary>저장된 파일을 읽어 옵니다. 앱 시작 때 한 번 호출하세요.</summary>
        void Load();

        /// <summary>기록 1건을 추가하고 바로 저장합니다.</summary>
        void Add(EmotionEntry entry);

        /// <summary>오늘(기기의 현지 날짜) 고른 기분 중 가장 마지막 것. 기분 없이 쓴 일기는 세지 않아요. 없으면 null.</summary>
        EmotionEntry GetLatestToday();

        /// <summary>
        /// 백업에서 불러온 기록을 합쳐요. 이미 있는 기록(같은 시각·같은 감정)은 건너뛰고,
        /// 메모가 비어 있던 기록에는 백업의 메모를 채워 줘요. 새로 추가된 개수를 돌려줘요.
        /// </summary>
        int MergeFrom(IReadOnlyList<EmotionEntry> imported);

        /// <summary>기록 한 건의 메모(일기)를 바꾸고 저장해요. 빈 글자를 넣으면 메모를 지워요.</summary>
        void UpdateMemo(EmotionEntry entry, string memo);

        /// <summary>기록 한 건의 기분과 글, 질문을 바꾸고 저장해요.</summary>
        void Rewrite(EmotionEntry entry, EmotionType type, string memo, string ask);

        /// <summary>기록 한 건을 지우고 저장해요. 지웠으면 true.</summary>
        bool Remove(EmotionEntry entry);

        /// <summary>같은 열쇠로 다른 내용을 잠가요 (꾸민 일기와 사진). Waiting인 동안에는 쓰지 마세요.</summary>
        byte[] Seal(byte[] plain);

        /// <summary>Seal로 잠근 것을 열어요. 열리지 않으면 false.</summary>
        bool Unseal(byte[] file, out byte[] plain);

        /// <summary>모든 기록을 지워요. 예비로 둔 파일까지 비워서 되돌릴 수 없어요.</summary>
        void Clear();
    }
}
