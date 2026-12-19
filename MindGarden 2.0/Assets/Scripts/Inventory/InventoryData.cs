// =============================================================
// InventoryData.cs
// 씨앗과 수확물(창고) 보유 수량을 저장하는 데이터입니다.
// ProgressData 안에 들어가서 progress.json 에 함께 저장돼요.
// (감정 기록과는 완전히 분리되어 있습니다.)
// =============================================================
using System;
using System.Collections.Generic;

namespace MindGarden
{
    /// <summary>"무엇이 몇 개" 한 줄</summary>
    [Serializable]
    public class ItemCount
    {
        public string id;     // 씨앗이면 식물 id, 수확물이면 수확물 id
        public int count;
    }

    [Serializable]
    public class InventoryData
    {
        public bool starterGranted;                              // 시작 씨앗을 이미 받았는지
        public List<ItemCount> seeds = new List<ItemCount>();    // 씨앗
        public List<ItemCount> items = new List<ItemCount>();    // 수확물
    }
}
