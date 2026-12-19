// =============================================================
// GuestbookCatalog.cs
// 방명록에서 고를 수 있는 "정해진 문구"와 "스티커" 목록입니다. (ScriptableObject)
//  - 문구를 더하거나 고치려면 이 에셋의 Phrases를 수정하세요. (id는 바꾸지 마세요!)
//  - 스티커 그림은 Sprite 칸에 디자이너 PNG를 끌어다 놓으면 바뀌어요.
// 메뉴 [MindGarden > 방명록 한 번에 만들기]가 기본 목록을 채워 줍니다.
// =============================================================
using System;
using UnityEngine;

namespace MindGarden
{
    [Serializable]
    public class GuestbookPhrase
    {
        public string id;      // 저장에 쓰는 이름 (바꾸지 마세요)
        public string text;    // 화면에 보이는 문구
    }

    [Serializable]
    public class GuestbookSticker
    {
        public string id;
        public string displayName;
        public Sprite sprite;
    }

    [CreateAssetMenu(menuName = "MindGarden/방명록 문구·스티커", fileName = "GuestbookCatalog")]
    public class GuestbookCatalog : ScriptableObject
    {
        public GuestbookPhrase[] phrases;
        public GuestbookSticker[] stickers;

        public GuestbookPhrase FindPhrase(string id)
        {
            if (phrases == null || string.IsNullOrEmpty(id)) return null;
            foreach (GuestbookPhrase p in phrases) if (p != null && p.id == id) return p;
            return null;
        }

        public GuestbookSticker FindSticker(string id)
        {
            if (stickers == null || string.IsNullOrEmpty(id)) return null;
            foreach (GuestbookSticker s in stickers) if (s != null && s.id == id) return s;
            return null;
        }
    }
}
