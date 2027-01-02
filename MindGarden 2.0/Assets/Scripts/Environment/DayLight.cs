using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 현실 시간을 따라 바뀌는 하늘과 빛
    //  - 새벽 → 낮 → 노을 → 밤. 시각은 TimeOfDay(기기 시계, 계절별 해 뜨고 지는 시각)를 따라가요.
    //  - 등불의 색(#FFCA5A)과 켜지는 때, 창문의 일렁임은 1.0과 같아요.
    //  - 어두워지면 집 창문, 문 앞 등, 가로등, 석등, 방 조명이 켜지고 둘레가 따뜻하게 밝아져요.
    //  - 날씨(GardenWeather)의 하늘과 빛 위에 시간대를 덧칠해요. 안개는 밤에 옅어져요.
    //  - 집 안은 밖보다 덜 어두워요. 캐릭터를 꾸미는 옷방은 색을 고르기 쉽게 늘 낮이에요.
    // 색을 고치려면 인스펙터의 새벽·노을·밤 값을 바꾸세요. (Light: 낮의 색에 곱해요)
    public class DayLight : MonoBehaviour
    {
        [System.Serializable]
        public struct Look
        {
            [Tooltip("낮의 색에 곱하는 빛 (linear)")] public Vector3 light;
            [Tooltip("색을 차분하게 (0 = 그대로)")] [Range(0f, 1f)] public float mute;
            [Tooltip("집 안의 빛 (linear)")] public Vector3 roomLight;
            public Color skyTop, skyMid, skyLow, cloud;
            [Tooltip("집 안에 있을 때 방 바깥 / 방 창문 밖의 색")] public Color roomBack, window;
            [Range(0f, 1f)] public float stars, moon;
        }

        [SerializeField] private HomeController home;
        [SerializeField] private GardenFurniture outdoor;
        [SerializeField] private RoomFurniture indoor;
        [SerializeField] private Transform player;
        [SerializeField] private Transform room;
        [SerializeField] private AvatarUI avatar;
        [SerializeField] private Camera cam;

        [Header("시간대")]
        [SerializeField] private Look dawn = new Look
        {
            light = new Vector3(0.86f, 0.74f, 0.84f), mute = 0.10f, roomLight = new Vector3(0.90f, 0.85f, 0.88f),
            skyTop = Hex(0x7F97D6), skyMid = Hex(0xF0B9C4), skyLow = Hex(0xFFE3C6), cloud = Hex(0xFFF1EC),
            roomBack = Hex(0xCFD2D8), window = Hex(0xF0C4C8), stars = 0.15f, moon = 0f,
        };
        [SerializeField] private Look dusk = new Look
        {
            light = new Vector3(1.12f, 0.66f, 0.60f), mute = 0.12f, roomLight = new Vector3(0.92f, 0.74f, 0.66f),
            skyTop = Hex(0x6A66B0), skyMid = Hex(0xEE957F), skyLow = Hex(0xFFCF90), cloud = Hex(0xFFC9AC),
            roomBack = Hex(0xD9B9A0), window = Hex(0xF0A07C), stars = 0.10f, moon = 0f,
        };
        [SerializeField] private Look night = new Look
        {
            light = new Vector3(0.140f, 0.215f, 0.470f), mute = 0.34f, roomLight = new Vector3(0.40f, 0.40f, 0.52f),
            skyTop = Hex(0x0B1536), skyMid = Hex(0x1B2F63), skyLow = Hex(0x33508C), cloud = Hex(0x7088BD),
            roomBack = Hex(0x1D2745), window = Hex(0x1C2F66), stars = 1f, moon = 1f,
        };

        [Header("등불")]
        [SerializeField] private Color lampTint = Hex(0xFFCA5A);
        [Tooltip("정원 / 방의 등불 세기")]
        [SerializeField] private float gardenLamp = 0.8f;
        [SerializeField] private float roomLamp = 1.1f;

        [Header("산책 초원")]
        [Tooltip("맑은 낮에 먼 언덕이 물드는 색")]
        [SerializeField] private Color farColor = Hex(0xCDEFEA);

        private const int MaxLamps = 6;     // MG_Day.hlsl의 MG_MAX_LAMPS와 같게
        private static readonly int DimId = Shader.PropertyToID("_MG_Dim");
        private static readonly int LampColorId = Shader.PropertyToID("_MG_LampColor");
        private static readonly int LampsId = Shader.PropertyToID("_MG_Lamps");
        private static readonly int LampCountId = Shader.PropertyToID("_MG_LampCount");
        private static readonly int StillId = Shader.PropertyToID("_MG_Still");
        private static readonly int GlowId = Shader.PropertyToID("_MG_Glow");
        private static readonly int WindowId = Shader.PropertyToID("_MG_Window");
        private static readonly int SkyTopId = Shader.PropertyToID("_MG_SkyTop");
        private static readonly int SkyMidId = Shader.PropertyToID("_MG_SkyMid");
        private static readonly int SkyLowId = Shader.PropertyToID("_MG_SkyLow");
        private static readonly int CloudId = Shader.PropertyToID("_MG_CloudColor");
        private static readonly int FogId = Shader.PropertyToID("_MG_Fog");
        private static readonly int HazeId = Shader.PropertyToID("_MG_Haze");
        private static readonly int SnowId = Shader.PropertyToID("_MG_Snow");
        private static readonly int StarsId = Shader.PropertyToID("_MG_Stars");
        private static readonly int MoonId = Shader.PropertyToID("_MG_MoonLight");

        private readonly Vector4[] slots = new Vector4[MaxLamps];
        private readonly List<Vector4> lamps = new List<Vector4>();
        private float lampTimer;
        private bool wasInside, wasWalking;
        private Vector3 near;

        /// <summary>지금 얼마나 밤인지 (0 = 낮, 1 = 한밤)</summary>
        public static float Night { get; private set; }
        /// <summary>등불이 켜진 정도 (0 = 꺼짐)</summary>
        public static float LampPower { get; private set; }
        /// <summary>둘레가 번져 보일 등과 창문 (xyz: 자리, w: 크기)</summary>
        public static readonly List<Vector4> Halos = new List<Vector4>();

        private static Color Hex(int rgb) { return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f); }

        private void OnDisable()
        {
            // 편집 화면이 밤 색으로 남지 않게 낮으로 되돌려요
            Night = LampPower = 0f;
            Halos.Clear();
            TimeOfDay.DebugHour = -1f;
            Shader.SetGlobalVector(DimId, Vector4.zero);
            Shader.SetGlobalVector(LampColorId, Vector4.zero);
            Shader.SetGlobalFloat(LampCountId, 0);
            Shader.SetGlobalFloat(GlowId, 0f);
            Shader.SetGlobalVector(WindowId, Vector4.zero);
            Shader.SetGlobalVector(SkyTopId, Vector4.zero);
            Shader.SetGlobalVector(FogId, Vector4.zero);
            Shader.SetGlobalVector(HazeId, Vector4.zero);
            Shader.SetGlobalFloat(SnowId, 0f);
        }

        // 카메라와 다른 화면이 모두 정해진 다음에 색을 보내요
        private void LateUpdate()
        {
            float n = 0f, du = 0f, da = 0f;
            bool dressing = avatar != null && avatar.IsOpen;
            if (TimeOfDay.Enabled && !dressing) TimeOfDay.Get(out n, out du, out da);
            Night = n;

            bool inside = home != null && home.Inside;
            bool evening = du >= da;
            Look w = evening ? dusk : dawn;
            float warm = Mathf.Max(du, da);

            // 낮 → 노을(새벽) → 밤 순서로 덧칠해요
            Vector3 light = Vector3.Lerp(Vector3.one, inside ? w.roomLight : w.light, warm);
            light = Vector3.Lerp(light, inside ? night.roomLight : night.light, n);
            float mute = Mathf.Lerp(Mathf.Lerp(0f, w.mute, warm), night.mute, n);

            // 날씨의 빛: 밤에는 이미 어두워서 조금만, 집 안에는 창밖 날씨가 살짝만 비쳐요
            GardenWeather.Look sky = GardenWeather.Now;
            if (!dressing)
            {
                light = Vector3.Scale(light, Vector3.Lerp(Vector3.Lerp(sky.light, Vector3.one, n * 0.45f), Vector3.one, inside ? 0.65f : 0f));
                mute = 1f - (1f - mute) * (1f - sky.mute * (1f - 0.5f * n));
            }
            if (inside) mute *= 0.3f;
            bool outside = !inside && !dressing;
            float bright = Mathf.Lerp(1f, 0.20f, n);
            Vector4 fog = Linear(sky.fogColor, 1f) * bright;
            fog.w = outside ? sky.fog * (1f - 0.75f * n) : 0f;
            Shader.SetGlobalVector(FogId, fog);
            Shader.SetGlobalFloat(SnowId, outside ? GardenWeather.Snow * Mathf.Lerp(1f, 0.85f, n) : 0f);
            Shader.SetGlobalVector(DimId, new Vector4(1f - light.x, 1f - light.y, 1f - light.z, mute));

            // 하늘. 새 하늘색을 섞는 정도(a)가 0이면 낮 그림 그대로예요
            float time = 1f - (1f - warm) * (1f - n), blend = 1f - (1f - time) * (1f - sky.sky);
            Shader.SetGlobalVector(SkyTopId, Over(sky.top, Mix(w.skyTop, night.skyTop, warm, n), sky, time, bright, blend));
            Shader.SetGlobalVector(SkyMidId, Over(sky.mid, Mix(w.skyMid, night.skyMid, warm, n), sky, time, bright, 1f));
            Vector4 low = Over(sky.low, Mix(w.skyLow, night.skyLow, warm, n), sky, time, bright, sky.overcast);
            Shader.SetGlobalVector(SkyLowId, low);
            // 새벽의 먼 바다에는 물안개가 껴요
            if (outside && SeaTrip.Mist > fog.w)
            {
                fog = Vector4.Lerp(low, Vector4.one, 0.25f * bright);
                fog.w = SeaTrip.Mist;
                Shader.SetGlobalVector(FogId, fog);
            }
            // 산책 초원: 먼 언덕일수록 하늘 아래쪽 색에 물들어요. 안개 낀 날은 더 가까이부터요
            Vector4 haze = Vector4.zero;
            if (MeadowController.Active && !dressing)
            {
                haze = Vector4.Lerp(Linear(farColor, 1f), low, blend);
                haze.w = 1f / Mathf.Lerp(130f, 26f, Mathf.Max(Mathf.Clamp01(sky.fog * 2f) * (1f - 0.6f * n), SeaTrip.Mist * 3f));
            }
            Shader.SetGlobalVector(HazeId, haze);
            Shader.SetGlobalVector(CloudId, Over(sky.cloud, Mix(w.cloud, night.cloud, warm, n), sky, time, bright, 1f));
            Shader.SetGlobalFloat(StarsId, Mathf.Max(Mathf.Lerp(w.stars * warm, night.stars, n) * (1f - 0.92f * sky.overcast), sky.stars));
            Shader.SetGlobalFloat(MoonId, night.moon * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((n - 0.4f) / 0.6f)) * (1f - sky.overcast));

            // 창문과 등: 노을이 지고 어두워지기 시작하면 천천히 켜져요
            float power = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((n - 0.25f) / 0.45f));
            LampPower = power;
            Shader.SetGlobalVector(LampColorId, Linear(lampTint, 1f) * (power * (inside ? roomLamp : gardenLamp)));
            float flicker = Accessibility.ReduceMotion ? 1f : 0.93f + 0.07f * Mathf.Sin(Time.time * 3f);
            Shader.SetGlobalFloat(GlowId, power * flicker);
            Shader.SetGlobalFloat(StillId, Accessibility.ReduceMotion ? 1f : 0f);     // 모닥불 불꽃을 멈춰요
            Shader.SetGlobalVector(WindowId, dressing ? Vector4.zero : Over(sky.mid, Mix(w.window, night.window, warm, n), sky, time, bright, blend * 0.9f));

            lampTimer -= Time.unscaledDeltaTime;
            if (power <= 0.001f) Shader.SetGlobalFloat(LampCountId, 0);
            else if (lampTimer <= 0f || inside != wasInside || MeadowController.Active != wasWalking)
            {
                lampTimer = 0.2f;
                wasInside = inside;
                wasWalking = MeadowController.Active;
                SendLamps(inside);
            }

            if (inside && !dressing && cam != null)
                cam.backgroundColor = Color.Lerp(home.RoomBackground, Mix(w.roomBack, night.roomBack, warm, n), time);
        }

        // 노을(새벽)과 밤 사이의 색. 낮과 섞는 정도는 따로 정해요
        private static Color Mix(Color warmColor, Color nightColor, float warm, float n)
        {
            float sum = warm * (1f - n) + n;
            return sum <= 0.0001f ? warmColor : Color.Lerp(warmColor, nightColor, n / sum);
        }

        // 날씨 하늘색 위에 시간대 하늘색을 얹어요. 흐린 날은 노을과 밤에도 날씨 색이 배어 나와요
        private static Vector4 Over(Color weather, Color hour, GardenWeather.Look sky, float time, float bright, float a)
        {
            Vector4 under = Linear(weather, 1f), over = Linear(hour, 1f);
            over = Vector4.Lerp(over, under * bright * 0.7f, sky.overcast * sky.sky * 0.5f);
            float shown = (1f - time) * sky.sky, sum = shown + time;
            Vector4 c = sum <= 0.0001f ? under : (under * shown + over * time) / sum;
            c.w = a;
            return c;
        }

        private static Vector4 Linear(Color c, float a)
        {
            Color l = c.linear;
            return new Vector4(l.r, l.g, l.b, a);
        }

        // ---------- 등불 자리 ----------

        private void SendLamps(bool inside)
        {
            lamps.Clear();
            Halos.Clear();
            if (MeadowController.Active)
            {
                foreach (Transform t in MeadowController.Instance.Lamps)
                {
                    lamps.Add(At(t.position + Vector3.up * 1.55f, 5.2f));
                    Halos.Add(At(t.position + Vector3.up * 1.55f, 1.5f));
                }
                lamps.AddRange(PondDream.Lamps);        // 연못의 등불
                Halos.AddRange(PondDream.Halos);
                lamps.AddRange(TeaHouse.Lamps);
                Halos.AddRange(TeaHouse.Halos);
                lamps.AddRange(GreenHouse.Lamps);
                Halos.AddRange(GreenHouse.Halos);
                lamps.AddRange(PierDream.Lamps);
                Halos.AddRange(PierDream.Halos);
                lamps.AddRange(SeaDiner.Lamps);
                Halos.AddRange(SeaDiner.Halos);
                lamps.AddRange(SeaTrip.Lamps);
                Halos.AddRange(SeaTrip.Halos);
                lamps.AddRange(MeadowParty.Lamps);
                Halos.AddRange(MeadowParty.Halos);
                if (MeadowController.Instance.Beacon != null) Halos.Add(At(MeadowController.Instance.Beacon.position, 8f));     // 멀리 있는 등대
            }
            else if (inside)
            {
                lamps.Add(At(room.position + new Vector3(0f, 1.9f, 0f), 2.6f));     // 방 전체를 은은하게
                foreach (FurnitureField.Piece p in indoor.All) 
                {
                    if (!p.item.glowsAtNight) continue;
                    if (p.item.lampHeight > 0f) { AddLamp(p); continue; }
                    lamps.Add(At(p.view.position + Vector3.up * 1.05f, 2.9f));
                    Halos.Add(At(p.view.position + Vector3.up * 1.0f, 1.3f));
                }
            }
            else
            {
                VisitController visit = VisitController.Active ? VisitController.Instance : null;      // 친구 정원에서는 친구의 집과 등
                if (visit != null ? visit.HasHouse : home != null && home.House.Placed)
                {
                    Vector3 c = visit != null ? visit.HouseCenter : home.House.Center;
                    lamps.Add(At(c + new Vector3(-0.30f, 0.95f, -1.75f), 3.0f));    // 문 앞 등
                    lamps.Add(At(c + new Vector3(0.75f, 0.70f, -2.00f), 2.3f));     // 창문에서 새어 나오는 빛
                    Halos.Add(At(c + new Vector3(-0.12f, 0.86f, -1.40f), 0.9f));    // 문 앞 등
                    Halos.Add(At(c + new Vector3(0.58f, 0.90f, -1.25f), 1.3f));     // 큰 창문
                    Halos.Add(At(c + new Vector3(0f, 1.72f, -1.25f), 0.9f));        // 둥근 창문
                }
                foreach (FurnitureField.Piece p in visit != null ? visit.Pieces : outdoor.All)
                {
                    if (!p.item.glowsAtNight) continue;
                    if (p.item.lampHeight > 0f) { AddLamp(p); continue; }       // 모닥불, 텐트
                    float top = 0f;
                    foreach (Renderer r in p.parts) top = Mathf.Max(top, r.bounds.max.y);
                    bool tall = top > 1.2f;         // 가로등은 높이 달려서 멀리, 석등은 발밑만 비춰요
                    lamps.Add(At(p.view.position + Vector3.up * (tall ? 1.55f : 0.5f), tall ? 4.6f : 2.4f));
                    Halos.Add(At(p.view.position + Vector3.up * (tall ? 1.55f : 0.47f), tall ? 1.5f : 0.7f));
                }
            }

            // 많으면 내 캐릭터와 가까운 것부터
            if (lamps.Count > MaxLamps)
            {
                near = player.position;
                lamps.Sort(ByDistance);
            }
            int count = Mathf.Min(lamps.Count, MaxLamps);
            for (int i = 0; i < count; i++) slots[i] = lamps[i];
            Shader.SetGlobalVectorArray(LampsId, slots);
            Shader.SetGlobalFloat(LampCountId, count);
        }

        // 불빛의 자리를 직접 정한 가구 (모닥불, 텐트, 벽난로, 책상)
        private void AddLamp(FurnitureField.Piece p)
        {
            ShopItem k = p.item;
            Vector3 at = p.view.position + p.view.rotation * new Vector3(k.lampSide.x, k.lampHeight, k.lampSide.y);
            lamps.Add(At(at, k.lampRange));
            if (k.haloSize > 0f) Halos.Add(At(at, k.haloSize));
        }

        private int ByDistance(Vector4 a, Vector4 b)
        {
            return ((Vector3)a - near).sqrMagnitude.CompareTo(((Vector3)b - near).sqrMagnitude);
        }

        private static Vector4 At(Vector3 p, float range) { return new Vector4(p.x, p.y, p.z, range); }
    }
}
