// =============================================================
// GuestbookData.cs
// 방명록에 쌓이는 "인사 한 장"과, 파일에 저장되는 묶음입니다.
//
// ★ 자유 텍스트는 어디에도 없어요. 인사는 "정해진 문구 id + 스티커 id"로만 이뤄져요.
//   (그래서 욕설·괴롭힘 글이 들어올 수 없고, 감정 정보가 섞일 일도 없어요.)
// =============================================================
using System;
using System.Collections.Generic;

namespace MindGarden
{
    [Serializable]
    public class GuestbookEntry
    {
        public string id;          // 인사 고유 번호
        public string fromId;      // 남긴 사람 id
        public string fromName;    // 남긴 사람 이름 (닉네임)
        public string phraseId;    // 정해진 문구 id
        public string stickerId;   // 스티커 id (없으면 빈 값)
        public long createdUnix;   // 남긴 시각 (초)
    }

    [Serializable]
    public class GuestbookBook
    {
        public string ownerId;     // 이 방명록의 주인 정원
        public List<GuestbookEntry> entries = new List<GuestbookEntry>();
    }

    [Serializable]
    public class GuestbookStore
    {
        public List<GuestbookBook> books = new List<GuestbookBook>();
    }

    /// <summary>방명록에서 쓰는 고정 id</summary>
    public static class GuestbookIds
    {
        public const string Me = "me";    // 내 정원
    }
}
