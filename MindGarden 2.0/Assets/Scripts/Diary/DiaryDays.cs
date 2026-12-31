using System;
using UnityEngine;

namespace MindGarden
{
    // 그날의 정원을 저절로 적어 둬요: 동네 날씨(켰을 때만), 거둔 식물, 산책.
    //  - 일기장 꾸민 쪽의 날짜 아래에 한 줄로 보여요. 이 휴대폰에만 잠가서 저장해요.
    //  - 거둔 꽃은 말린 꽃이 돼요 (한 번 거두면 계속 쓸 수 있어요).
    public class DiaryDays : MonoBehaviour
    {
        [SerializeField] private GardenPlants plants;

        private float tick, saveIn;
        private bool dirty;

        private void OnEnable() { plants.Cared += OnCared; }
        private void OnDisable() { plants.Cared -= OnCared; Flush(); }
        private void OnApplicationPause(bool paused) { if (paused) Flush(); }
        private void OnApplicationQuit() { Flush(); }

        private void Start()
        {
            // 말린 꽃이 생기기 전부터 가꾸던 정원: 심어 본 꽃을 모두 넣어 둬요
            ProgressData d = ProgressStore.Data;
            if (d.hasPressed) return;
            foreach (PlantData p in plants.Types) if (p != null && p.kind == PlantKind.Flower && d.metPlants.Contains(p.id) && !d.pressed.Contains(p.id)) d.pressed.Add(p.id);
            d.hasPressed = true;
            ProgressStore.Save();
        }

        private void OnCared(GardenPlants.Care care, PlantData p, bool first)
        {
            if (care != GardenPlants.Care.Harvest || p == null) return;
            ProgressData d = ProgressStore.Data;
            if (p.kind == PlantKind.Flower && !d.pressed.Contains(p.id)) d.pressed.Add(p.id);       // 저장은 거두기가 끝날 때 함께 돼요
            if (!DiaryStore.Ready) return;
            DiaryNote n = DiaryStore.NoteOf(DateTime.Now, true);
            if (n.reaped.Count == 0) n.flower = p.kind == PlantKind.Flower;
            if (!n.reaped.Contains(p.displayName) && n.reaped.Count < 5) n.reaped.Add(p.displayName);
            n.count++;
            Touch();
        }

        private void Touch()
        {
            if (!dirty) saveIn = 10f;
            dirty = true;
        }

        private void Flush()
        {
            if (!dirty) return;
            dirty = false;
            DiaryStore.SaveNotes();
        }

        private void Update()
        {
            if (dirty && (saveIn -= Time.unscaledDeltaTime) <= 0f) Flush();
            tick += Time.unscaledDeltaTime;
            if (tick < 5f) return;
            tick = 0f;
            if (TitleUI.Showing || LoadingScreen.Covering || !DiaryStore.Ready) return;
            string sky = WeatherSettings.Words;
            bool walk = MeadowController.Active, sea = walk && MeadowController.Instance.SeaDistance < 4f;
            if (sky.Length == 0 && !walk) return;
            DiaryNote n = DiaryStore.NoteOf(DateTime.Now, true);
            if ((sky.Length == 0 || n.weather == sky) && (!walk || n.walked) && (!sea || n.sea)) return;
            if (sky.Length > 0) n.weather = sky;
            n.walked |= walk;
            n.sea |= sea;
            Touch();
        }
    }
}
