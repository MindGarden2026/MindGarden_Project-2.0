// =============================================================
// Accessibility.cs
// "보기 편하게" 설정입니다. (기기 안에만 저장돼요. 다른 사람에게는 보이지 않아요)
//
//  1) 화면 크기: 글자와 버튼을 크게 보여 줘요. (보통 / 크게 / 아주 크게)
//  2) 움직임 줄이기: 통통 튀거나 흔들리는 움직임, 새, 날씨 입자의 움직임을 줄여요.
//     (캐릭터와 반려동물은 여전히 걸어 다녀요. 위아래로 튀는 것만 없어져요.)
//
//  3) 산책 시점: 걷는 쪽으로 화면이 저절로 도는 정도. (고정 / 천천히 / 빠르게)
//     고정이면 저절로 돌지 않고, 화면을 밀어서만 둘러봐요. 어지러운 분을 위한 거예요.
//
//  4) 편한 낚시: 줄을 꾹 눌러 감지 않아도, 찌가 들어갈 때 톡 한 번이면 만나요.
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
        private const string TurnKey = "a11y_walk_turn";
        private const string FishKey = "a11y_easy_fishing";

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

        public static readonly string[] WalkTurnNames = { "고정", "천천히", "빠르게" };

        /// <summary>산책할 때 화면이 걷는 쪽으로 도는 정도 (0 고정, 1 천천히, 2 빠르게). 고르지 않았으면 천천히, [움직임 줄이기]를 켰으면 고정</summary>
        public static int WalkTurn
        {
            get { return Mathf.Clamp(PlayerPrefs.GetInt(TurnKey, ReduceMotion ? 0 : 1), 0, WalkTurnNames.Length - 1); }
            set
            {
                PlayerPrefs.SetInt(TurnKey, Mathf.Clamp(value, 0, WalkTurnNames.Length - 1));
                PlayerPrefs.Save();
                Changed?.Invoke();
            }
        }

        public static float SizeFactor { get { return SizeFactors[SizeLevel]; } }

        /// <summary>편한 낚시: 누르고 있지 않아도 톡 한 번으로 만나요</summary>
        public static bool EasyFishing
        {
            get { return PlayerPrefs.GetInt(FishKey, 0) == 1; }
            set
            {
                PlayerPrefs.SetInt(FishKey, value ? 1 : 0);
                PlayerPrefs.Save();
            }
        }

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
