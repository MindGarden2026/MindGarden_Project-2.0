using UnityEngine;

namespace MindGarden
{
    // 정원에서 일어난 일에 맞춰 효과음을 내요 (물주기, 수확, 햇살, 반려동물, 발소리 ...)
    // 화면 안에서 나는 소리(쪽 넘기기, 카드 등)는 그 화면의 코드에서 바로 내요.
    public class GardenSounds : MonoBehaviour
    {
        [SerializeField] private GardenPlants plants;
        [SerializeField] private GardenPlotEditor editor;
        [SerializeField] private PetKeeper pets;
        [SerializeField] private HomeController home;
        [SerializeField] private PlayerMover3D mover;
        [Tooltip("내 캐릭터의 Animator. 걷는 동작에 발소리를 맞춰요")]
        [SerializeField] private Animator walker;
        [Tooltip("걷는 동작 한 바퀴에서 소리를 낼 발이 땅에 닿는 때 (0~1). 발소리가 발과 어긋나면 조금씩 바꿔 보세요")]
        [Range(0f, 1f)] [SerializeField] private float stepAt = 0f;

        private int sunshine = -1;     // -1: 아직 시작 전 (처음 받는 햇살에는 소리를 내지 않아요)
        private int step;
        private float stepTime;

        private void OnEnable()
        {
            plants.Planted += OnPlanted;
            plants.Watered += OnWatered;
            plants.Harvested += OnHarvested;
            plants.Completed += OnCompleted;
            editor.Transplanted += OnTransplanted;
            pets.Adopted += OnAdopted;
            pets.Fed += OnFed;
            EmotionRecords.Recorded += OnEmotion;
            Sunshine.Changed += OnSunshine;
        }

        private void OnDisable()
        {
            plants.Planted -= OnPlanted;
            plants.Watered -= OnWatered;
            plants.Harvested -= OnHarvested;
            plants.Completed -= OnCompleted;
            editor.Transplanted -= OnTransplanted;
            pets.Adopted -= OnAdopted;
            pets.Fed -= OnFed;
            EmotionRecords.Recorded -= OnEmotion;
            Sunshine.Changed -= OnSunshine;
        }

        private void Start() { sunshine = Sunshine.Amount; }

        private void OnPlanted(PlantData p) { AudioManager.Play(SfxId.Plant); }
        private void OnWatered(int got) { AudioManager.Play(SfxId.Water); }
        private void OnHarvested(PlantData p) { AudioManager.Play(SfxId.Harvest); }
        private void OnCompleted(PlantData p) { AudioManager.Play(SfxId.Success); }
        private void OnTransplanted(GardenPlants.HarvestResult r, Vector3 at) { AudioManager.Play(SfxId.TreePlant); }
        private void OnEmotion(EmotionEntry e) { AudioManager.Play(SfxId.Emotion); }
        private void OnFed(Pet p) { AudioManager.Play(SfxId.PetFeed); }

        private void OnAdopted(Pet p)
        {
            AudioManager.Play(SfxId.PetAdopt);
            AudioManager.Play(VoiceOf(p), 1.1f, 0.8f);      // 반갑다고 한 번
        }

        // 햇살이 늘었을 때만. 물소리나 수확 소리 바로 뒤에 이어서 나요
        private void OnSunshine()
        {
            int now = Sunshine.Amount;
            if (sunshine >= 0 && now > sunshine) AudioManager.Play(SfxId.Sunshine, 0.25f);
            if (sunshine >= 0) sunshine = now;
        }

        /// <summary>반려동물 종류마다 다른 소리</summary>
        public static SfxId VoiceOf(Pet p)
        {
            switch (p.Definition.id)
            {
                case "cat": return SfxId.VoiceCat;
                case "dog": return SfxId.VoiceDog;
                case "rabbit": return SfxId.VoiceRabbit;
                case "duck": return SfxId.VoiceDuck;
                default: return SfxId.PetTap;       // 새 종류는 소리를 만들기 전까지 이 소리
            }
        }

        // ---------- 발소리 ----------

        private const float GrassLead = 0.14f;      // '사'에서 '박'까지 (초)

        private void Update()
        {
            if (walker == null) return;
            // 다리가 짧아서 종종걸음이에요. 두 발에 모두 소리를 내면 너무 바빠서, 한 바퀴에 한 번(한쪽 발)만 내요.
            // 풀 밟는 소리는 스치는 소리(사)가 먼저 나서, 눌리는 소리(박)가 발에 맞게 그만큼 일찍 시작해요
            AnimatorStateInfo now = walker.GetCurrentAnimatorStateInfo(0);
            float early = now.length > 0.05f ? Mathf.Min(0.4f, GrassLead / now.length) : 0f;
            int turn = Mathf.FloorToInt(now.normalizedTime - stepAt + early);
            if (turn == step || turn == step - 1) return;       // 걷다가 뛸 때 박자가 살짝 뒤로 밀려도 두 번 나지 않게
            step = turn;
            if (Time.time - stepTime < 0.25f) return;
            if (mover.CurrentSpeed < 0.35f || home.IsMoving || (MeadowController.Instance != null && MeadowController.Instance.IsMoving) || (VisitController.Instance != null && VisitController.Instance.IsMoving)) return;
            SfxId id = home.Inside || (MeadowController.Active && MeadowController.Instance.Nav.OnPier(mover.transform.position)) ? SfxId.StepFloor : GardenWeather.Snow > 0.4f ? SfxId.StepSnow : MeadowController.Active && MeadowController.Instance.Nav.OnSand(mover.transform.position) ? SfxId.StepSand : SfxId.StepGrass;
            stepTime = Time.time;
            AudioManager.Play(id, id == SfxId.StepGrass ? 0f : GrassLead, mover.IsRunning ? 1f : 0.7f);
        }
    }
}
