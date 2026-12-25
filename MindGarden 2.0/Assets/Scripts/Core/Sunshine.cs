using System;
using UnityEngine;

namespace MindGarden
{
    // 햇살(재화). 저장은 ProgressStore가 맡고, 바뀌면 Changed로 화면에 알려요.
    public static class Sunshine
    {
        public static event Action Changed;

        public static int Amount { get { return ProgressStore.Data.sunshine; } }

        /// <summary>햇살을 더해요. 저장은 부른 쪽에서 ProgressStore.Save()로 해 주세요.</summary>
        public static void Add(int amount)
        {
            ProgressStore.Data.sunshine = Mathf.Max(0, ProgressStore.Data.sunshine + amount);
            if (Changed != null) Changed();
        }

        /// <summary>햇살을 써요. 모자라면 쓰지 않고 false.</summary>
        public static bool TrySpend(int amount)
        {
            if (amount < 0 || Amount < amount) return false;
            Add(-amount);
            return true;
        }
    }
}
