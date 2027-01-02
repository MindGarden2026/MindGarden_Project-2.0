using System;
using UnityEngine;

namespace MindGarden
{
    /// <summary>튜토리얼에서 지금 하고 있는 것</summary>
    public enum TutorialStage { None, Story, Plots, House, Path, Plant, Water, Harvest, Info, Room, Walk, Run }

    // 튜토리얼이 지금 어디쯤인지 다른 화면에 알려 줘요. 진행은 TutorialGuide가 해요.
    public static class TutorialState
    {
        /// <summary>처음에 놓아 보는 밭 수</summary>
        public const int FirstPlots = 4;
        /// <summary>튜토리얼에서 심는 식물</summary>
        public const string FirstPlant = "dandelion";

        public static TutorialStage Stage { get; private set; }
        public static bool Running { get { return Stage != TutorialStage.None; } }
        /// <summary>튜토리얼에서 돌보는 밭</summary>
        public static GardenPlots.Plot Target { get; set; }
        /// <summary>이번 수확에는 덤 씨앗이 꼭 나와요 (처음 하는 튜토리얼)</summary>
        public static bool BonusSeed { get; set; }

        public static event Action Changed;
        /// <summary>밭·집 자리를 정하고 [완료]를 눌렀을 때</summary>
        public static event Action DoneClicked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Stage = TutorialStage.None;
            Target = null;
            BonusSeed = false;
            Changed = null;
            DoneClicked = null;
        }

        public static void Set(TutorialStage stage)
        {
            Stage = stage;
            if (Changed != null) Changed();
        }

        public static void ClickDone() { if (DoneClicked != null) DoneClicked(); }

        /// <summary>처음 튜토리얼을 보여 줘야 하는지. 튜토리얼이 생기기 전부터 가꾸던 정원이면 묻지 않고 넘어가요.</summary>
        public static bool Due
        {
            get
            {
                ProgressData d = ProgressStore.Data;
                if (d.tutorialState == 0 && (d.plotCells.Count > 0 || d.plots.Count > 0 || d.trees.Count > 0 || d.metPlants.Count > 0)) d.tutorialState = 2;
                return d.tutorialState != 2;
            }
        }

        /// <summary>땅을 눌러 마음대로 걷고 뛰어 보는 중인지</summary>
        public static bool Strolling { get { return Stage == TutorialStage.Walk || Stage == TutorialStage.Run; } }

        /// <summary>지금 이 밭을 눌러도 되는지</summary>
        public static bool Allows(GardenPlots.Plot plot, bool planted)
        {
            if (Stage == TutorialStage.Plant) return !planted;
            return (Stage == TutorialStage.Water || Stage == TutorialStage.Harvest) && plot == Target;
        }
    }
}
