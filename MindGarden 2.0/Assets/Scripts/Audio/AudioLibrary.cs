// =============================================================
// AudioLibrary.cs
// 게임에서 쓰는 소리를 한 곳에 모아 둔 "소리 목록" 에셋입니다.
//
//  ▶ 고치는 곳: Project 창 > Assets/Data/Audio/AudioLibrary 를 클릭 → Inspector
//     - Bgm        : 배경음 (반복 재생). 디자이너/사운드 담당이 준 파일을 끌어다 놓기
//     - Sfx 목록   : 효과음. Clips에 여러 개를 넣으면 재생할 때마다 무작위로 골라요.
//  ※ 소리를 비워 두면 그냥 조용히 넘어가요. (오류 없음)
// =============================================================
using System;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    /// <summary>효과음 종류. 새 소리가 필요하면 여기에 이름을 추가해요.</summary>
    public enum SfxId
    {
        UiTap,      // 버튼 누르기
        Plant,      // 씨앗 심기
        Water,      // 물주기
        Harvest,    // 수확
        Sunshine,   // 햇살을 얻었을 때
        Expand,     // 밭을 늘렸을 때
        Emotion,    // 오늘의 기분을 골랐을 때
        Success,    // 좋은 일 (구매, 인사 보내기 등 — 나중에 연결)
        PageTurn,   // 일기장 쪽 넘기기 (종이 넘기는 소리)
        BookClose,  // 일기장 덮기 (책 덮는 소리)
        PetTap,     // 반려동물을 눌렀을 때 (하트가 떠오를 때)
        PetFeed,    // 반려동물에게 먹이를 줬을 때
        PetAdopt,   // 반려동물을 새로 데려왔을 때
        ExpandLand, // 정원(땅)을 넓혔을 때 (밭 늘리기는 Expand)
        FurniturePlace, // 가구를 놓거나 옮겼을 때
        FurniturePick,  // 가구를 창고로 거뒀을 때
        Buy,        // 구매를 마쳤을 때 (씨앗·옷·가구)
        Equip,      // 옷·머리 등을 입었을 때
        PlotPlace,  // 밭을 놓거나 옮겼을 때
        Door,       // 집에 들어갈 때
        Discover,   // 도감에 새 식물이 올라갈 때
        Send,       // 방명록 인사를 보냈을 때
        Visit,      // 친구 정원 방문을 시작하거나 끝낼 때
        // ----- 2.0에서 새로 만든 소리 (순서를 바꾸면 소리 목록이 어긋나요. 맨 아래에 더해 주세요) -----
        TreePlant,  // 나무를 정원에 옮겨 심을 때
        Uproot,     // 묘목이나 나무를 뽑을 때
        MongiHop,   // 몽이를 눌러 폴짝 뛸 때
        VoiceCat,   // 반려동물을 눌렀을 때, 종류마다 다른 소리
        VoiceDog,
        VoiceRabbit,
        VoiceDuck,
        StepGrass,  // 발소리: 풀밭 / 마룻바닥 / 쌓인 눈
        StepFloor,
        StepSnow,
        Card,       // 위로 카드를 펼칠 때
        Write,      // 글을 적어 저장할 때 (연필 소리)
        BreathIn,   // 숨 고르기: 들이쉴 때 / 내쉴 때 / 마칠 때의 부드러운 종
        BreathOut,
        BreathEnd,
        StepSand,   // 발소리: 모래사장
        Shutter,    // 사진을 찍을 때
        RareRise,   // 특별한 씨앗의 빛이 떠오를 때
        RareOpen,   // 특별한 씨앗이 나타날 때
        Wish,       // 몽이의 부탁을 다 들어줬을 때
        FishCast,   // 낚시: 찌를 드리울 때
        FishBite,   // 낚시: 찌가 쏙 들어갈 때
        FishReel,   // 낚시: 줄을 감을 때
        FishSplash, // 낚시: 물이 튈 때
        Sizzle,     // 식당: 지글지글 굽거나 튀길 때
        Simmer,     // 식당: 보글보글 끓이거나 찔 때
    }

    [Serializable]
    public class SfxEntry
    {
        public SfxId id;
        [Tooltip("여러 개를 넣으면 재생할 때마다 하나를 무작위로 골라요")]
        public AudioClip[] clips;
        [Range(0f, 1f)] public float volume = 1f;
        [Tooltip("재생할 때마다 음높이를 아주 조금 흔들어 덜 지루하게 해요")]
        [Range(0f, 0.3f)] public float pitchVariation = 0.04f;
    }

    /// <summary>환경(날씨/시간대)마다 깔리는 환경음 한 줄</summary>
    [Serializable]
    public class AmbientEntry
    {
        public EnvironmentId environment;
        [Tooltip("반복 재생되는 환경음 (끊김 없이 이어지는 루프 파일이 좋아요)")]
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 0.5f;
        [Tooltip("밤에는 이 소리 대신 밤 풀벌레 소리로 바꿔요 (새소리가 있는 날씨)")]
        public bool nightSwap;
    }

    /// <summary>기분마다 하나씩 있는 "차분해지는 음악" 한 줄</summary>
    [Serializable]
    public class MoodBgmEntry
    {
        public EmotionType emotion;
        [Tooltip("차분한 음악 첫 번째 곡")]
        public AudioClip clip;
        [Tooltip("두 번째 곡 (비워 두면 첫 곡만 반복해요). 두 곡이 번갈아 흘러요.")]
        public AudioClip clip2;
        [Range(0f, 1f), Tooltip("기본 크기 (설정의 배경음 슬라이더와 곱해져요)")]
        public float volume = 0.5f;
    }

    [CreateAssetMenu(fileName = "AudioLibrary", menuName = "MindGarden/소리 목록")]
    public class AudioLibrary : ScriptableObject
    {
        [Header("배경음")]
        public AudioClip bgm;
        [Tooltip("메인 배경음 두 번째 곡 (비워 두면 첫 곡만 반복해요). 두 곡이 번갈아 흘러요.")]
        public AudioClip bgm2;
        [Range(0f, 1f), Tooltip("배경음의 기본 크기 (설정의 슬라이더와 곱해져요)")]
        public float bgmVolume = 0.5f;

        [Header("집 안(방) 배경음 - 방에 있는 동안 정원 배경음 대신 흘러요 (차분한 음악)")]
        public AudioClip roomBgm;
        [Tooltip("집 안 배경음 두 번째 곡 (있으면 두 곡이 번갈아 흘러요)")]
        public AudioClip roomBgm2;
        [Range(0f, 1f), Tooltip("방 배경음의 기본 크기 (설정의 배경음 슬라이더와 곱해져요)")]
        public float roomBgmVolume = 0.45f;

        [Header("산책 배경음 (초원과 바닷가)")]
        public AudioClip walkBgm;
        [Tooltip("어두워진 뒤에 흐르는 곡 (비워 두면 낮 곡을 계속 틀어요)")]
        public AudioClip walkNightBgm;
        [Range(0f, 1f)] public float walkBgmVolume = 0.5f;

        [Header("기분별 차분한 음악 - 기분을 기록한 뒤 \"차분한 음악 듣기\"를 고르면 흘러요")]
        public List<MoodBgmEntry> moodBgms = new List<MoodBgmEntry>();

        [Header("환경음 (환경이 바뀌면 부드럽게 바뀌어요. 크기는 설정의 '배경음' 슬라이더를 따라가요)")]
        public List<AmbientEntry> ambients = new List<AmbientEntry>();

        [Tooltip("맑은 밤의 풀벌레 소리")]
        public AudioClip nightAmbient;
        [Range(0f, 1f)] public float nightAmbientVolume = 0.2f;

        [Header("숨 고르기 (바람 소리는 숨을 따라 커졌다 작아져요)")]
        public AudioClip breatheMusic;
        [Range(0f, 1f)] public float breatheMusicVolume = 0.7f;
        public AudioClip breatheWind;
        [Range(0f, 1f)] public float breatheWindVolume = 0.5f;

        [Header("효과음")]
        public List<SfxEntry> sfx = new List<SfxEntry>();

        public MoodBgmEntry FindMoodBgm(EmotionType emotion)
        {
            for (int i = 0; i < moodBgms.Count; i++)
                if (moodBgms[i] != null && moodBgms[i].emotion == emotion && moodBgms[i].clip != null) return moodBgms[i];
            return null;
        }

        public AmbientEntry FindAmbient(EnvironmentId id)
        {
            for (int i = 0; i < ambients.Count; i++)
                if (ambients[i] != null && ambients[i].environment == id) return ambients[i];
            return null;
        }

        public SfxEntry Find(SfxId id)
        {
            for (int i = 0; i < sfx.Count; i++)
                if (sfx[i] != null && sfx[i].id == id) return sfx[i];
            return null;
        }
    }
}
