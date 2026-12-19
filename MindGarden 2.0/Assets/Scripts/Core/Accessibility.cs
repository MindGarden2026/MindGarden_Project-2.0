// =============================================================
// Accessibility.cs
// "보기 편하게" 설정입니다. (기기 안에만 저장돼요. 다른 사람에게는 보이지 않아요)
//
//  1) 화면 크기: 글자와 버튼을 크게 보여 줘요. (보통 / 크게 / 아주 크게)
//  2) 움직임 줄이기: 통통 튀거나 흔들리는 움직임, 새, 날씨 입자의 움직임을 줄여요.
//     (캐릭터와 반려동물은 여전히 걸어 다녀요. 위아래로 튀는 것만 없어져요.)
//
//  ※ 정보를 가리지 않아요. 켜고 꺼도 아무 불이익이 없어요.
// =============================================================
using System;
using UnityEngine;

namespace MindGarden
{
    public static class Accessibility
    {
        private const string SizeKey = "a11y_ui_size";
        private const string MotionKey = "a11y_reduce_motion";

        /// <summary>화면 크기 단계별 배율 (보통, 크게, 아주 크게)</summary>
        public static readonly float[] SizeFactors = { 1f, 1.15f, 1.3f };
        public static readonly string[] SizeNames = { "보통", "크게", "아주 크게" };

        /// <summary>설정이 바뀌면 알려 줘요. 화면 크기나 움직임을 바로 고치는 데 써요.</summary>
        public static event Action Changed;

        public static int SizeLevel
        {
            get { return Mathf.Clamp(PlayerPrefs.GetInt(SizeKey, 0), 0, SizeFactors.Length - 1); }
            set
            {
                int v = Mathf.Clamp(value, 0, SizeFactors.Length - 1);
                if (SizeLevel == v) return;
                PlayerPrefs.SetInt(SizeKey, v);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }

        public static float SizeFactor { get { return SizeFactors[SizeLevel]; } }

        public static bool ReduceMotion
        {
            get { return PlayerPrefs.GetInt(MotionKey, 0) == 1; }
            set
            {
                if (ReduceMotion == value) return;
                PlayerPrefs.SetInt(MotionKey, value ? 1 : 0);
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }
    }
}
