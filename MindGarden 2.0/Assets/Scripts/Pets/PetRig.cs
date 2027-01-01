using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 반려동물의 몸짓. 만들어 둔 애니메이션 없이, 뼈를 코드로 부드럽게 움직여요.
    //  - 자세(서기·앉기·자기)는 뼈마다 돌린 각도, 옮긴 거리, 크기로 적어 두고, 바뀔 때 서서히 넘어가요.
    //  - 그 위에 걷기, 숨쉬기, 꼬리 흔들기, 귀 쫑긋, 눈 깜빡임, 고개 돌리기를 더해요.
    //  - 뼈 이름: Body, Head, EarL, EarR, Tail1, Tail2, FrontL, FrontR, BackL, BackR (오리는 WingL, WingR, LegL, LegR)
    //  - 눈은 EyesOpen(뜬 눈)과 EyesClosed(감은 눈)를 번갈아 켜요.
    public class PetRig
    {
        public enum Pose { Stand, Sit, Sleep }

        private struct Move
        {
            public Vector3 turn, shift, size;
            public static readonly Move None = new Move { size = Vector3.one };

            public static Move Mix(Move a, Move b, float t)
            {
                return new Move { turn = Vector3.Lerp(a.turn, b.turn, t), shift = Vector3.Lerp(a.shift, b.shift, t), size = Vector3.Lerp(a.size, b.size, t) };
            }
        }

        private class Bone
        {
            public string name;
            public Transform t;
            public Quaternion rest, parentRest;     // 처음 각도 (부모 기준), 부모의 처음 각도 (몸 기준)
            public Vector3 restPos, restScale;
            public Vector3 right, up, forward;      // 몸의 오른쪽·위·앞으로 1미터가 부모 뼈에서 얼마인지
            public Vector3 axisX, axisY, axisZ;     // 뼈의 세 축이 몸에서 가리키는 쪽 (크기를 바꿀 때 써요)
            public Move now = Move.None;
            public Move live;                       // 이번 프레임에 더할 움직임
        }

        private readonly Dictionary<string, Bone> bones = new Dictionary<string, Bone>();
        private readonly List<Bone> order = new List<Bone>();
        private readonly Dictionary<string, Move>[] poses = new Dictionary<string, Move>[3];
        private readonly GameObject open, closed;
        private readonly PetDefinition def;
        private readonly float offset;              // 친구마다 숨 쉬는 때가 조금씩 다르게

        private float phase, walk, happy, eat, look, lookPitch, lookGoal, lookPitchGoal;
        private float blinkAt, blinkEnd, earAt, earTime = 1f;
        private string earBone = "EarL";
        private Pose pose = Pose.Stand;

        public Pose Current { get { return pose; } }

        /// <summary>깡충 뛸 때 땅에서 뜬 높이 (0~1). 뜬 동안에만 앞으로 나아가요.</summary>
        public float Air { get; private set; }

        public PetRig(Transform root, PetDefinition definition)
        {
            def = definition;
            offset = Random.value * 10f;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "EyesOpen") open = t.gameObject;
                else if (t.name == "EyesClosed") closed = t.gameObject;
            }
            foreach (string n in new[] { "Body", "Head", "EarL", "EarR", "Tail1", "Tail2", "FrontL", "FrontR", "BackL", "BackR", "WingL", "WingR", "LegL", "LegR" })
                AddBone(root, n);
            BuildPoses();
            blinkAt = Time.time + Random.Range(1f, 5f);
            earAt = Time.time + Random.Range(2f, 7f);
            ShowEyes(true);
        }

        private void AddBone(Transform root, string name)
        {
            Transform t = Find(root, name);
            if (t == null) return;
            Quaternion inv = Quaternion.Inverse(root.rotation);
            Transform p = t.parent;
            Quaternion self = inv * t.rotation;
            Bone b = new Bone
            {
                name = name, t = t, rest = t.localRotation, restPos = t.localPosition, restScale = t.localScale,
                parentRest = inv * p.rotation,
                right = p.InverseTransformVector(root.TransformVector(Vector3.right)),
                up = p.InverseTransformVector(root.TransformVector(Vector3.up)),
                forward = p.InverseTransformVector(root.TransformVector(Vector3.forward)),
                axisX = Abs(self * Vector3.right), axisY = Abs(self * Vector3.up), axisZ = Abs(self * Vector3.forward),
            };
            bones[name] = b;
            order.Add(b);
        }

        private static Transform Find(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        private static Vector3 Abs(Vector3 v) { return new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z)); }

        // ---------- 바깥에서 부르는 것 ----------

        public void SetPose(Pose next) { pose = next; }

        /// <summary>기분 좋게 폴짝 (눌렀을 때, 먹이를 먹고 나서)</summary>
        public void Cheer() { happy = 1f; }

        /// <summary>오물오물 먹기 시작</summary>
        public void Eat(float seconds) { eat = seconds; }
        public bool Eating { get { return eat > 0f; } }

        /// <summary>고개 돌리기 (도, 오른쪽이 +). pitch는 위를 볼 때 -</summary>
        public void LookToward(float yaw, float pitch)
        {
            lookGoal = Mathf.Clamp(yaw, -42f, 42f);
            lookPitchGoal = Mathf.Clamp(pitch, -22f, 14f);
        }

        /// <summary>speed: 지금 걷는 빠르기 (원래 빠르기를 1로), play: 신나게 노는 중</summary>
        public void Tick(float dt, float speed, bool play)
        {
            float t = Time.time + offset;
            bool calm = Accessibility.ReduceMotion;     // 움직임 줄이기: 튀어 오르지 않아요
            bool asleep = pose == Pose.Sleep;
            walk = Mathf.MoveTowards(walk, speed > 0.05f ? 1f : 0f, dt * 6f);
            foreach (Bone b in order) b.live = Move.None;

            // 숨쉬기
            float breath = Mathf.Sin(t * (asleep ? 1.5f : 2.6f)) * (asleep ? 0.030f : 0.013f);
            Size("Body", new Vector3(1f + breath * 0.5f, 1f + breath, 1f + breath * 0.3f));

            Air = 0f;
            if (walk > 0f) Step(dt, speed, calm);
            else phase = 0f;

            // 꼬리: 놀거나 기쁠 때 더 신나게
            float glad = Mathf.Max(happy, play ? 1f : 0f);
            float swing = asleep ? 0f : def.tailSwing * (1f + glad * 0.8f);
            float wag = Mathf.Sin(t * def.tailSpeed * (1f + glad * 0.7f));
            Turn("Tail1", 0f, wag * swing, 0f);
            Turn("Tail2", 0f, Mathf.Sin(t * def.tailSpeed * (1f + glad * 0.7f) - 0.9f) * swing * 0.9f, 0f);

            // 귀 쫑긋
            if (Time.time > earAt)
            {
                earAt = Time.time + Random.Range(2.5f, 8f) * (asleep ? 2f : 1f);
                earBone = Random.value < 0.5f ? "EarL" : "EarR";
                earTime = 0f;
            }
            if (earTime < 1f)
            {
                earTime += dt * 3.2f;
                float k = Mathf.Sin(Mathf.Clamp01(earTime) * Mathf.PI * 2f) * 13f;
                Turn(earBone, k * 0.6f, 0f, earBone == "EarL" ? k : -k);
            }

            // 고개
            look = Mathf.MoveTowards(look, asleep || walk > 0.5f ? 0f : lookGoal, dt * 110f);
            lookPitch = Mathf.MoveTowards(lookPitch, asleep || walk > 0.5f ? 0f : lookPitchGoal, dt * 60f);
            Turn("Head", lookPitch, look, 0f);

            if (eat > 0f)
            {
                eat -= dt;
                float k = Mathf.Clamp01(Mathf.Min(eat, 0.4f) / 0.4f);
                Turn("Head", (24f + Mathf.Sin(t * 17f) * 5f) * k, -look * k, 0f);
                Shift("Head", 0f, -0.020f * k, 0.022f * k);
            }

            if (play && !calm)
            {
                float k = Mathf.Abs(Mathf.Sin(t * 5.2f));
                Lift(k * 0.030f);
                Turn("Body", 10f - k * 16f, 0f, 0f);
                Turn("FrontL", -34f * k, 0f, 0f);
                Turn("FrontR", -24f * (1f - k), 0f, 0f);
                Turn("WingL", 0f, 0f, 38f * k);
                Turn("WingR", 0f, 0f, -38f * k);
            }

            if (happy > 0f)
            {
                happy = Mathf.Max(0f, happy - dt / 0.9f);
                float k = Mathf.Abs(Mathf.Sin((1f - happy) * Mathf.PI * 2f)) * (asleep ? 0f : 1f);
                if (!calm) Lift(k * 0.045f);
                Turn("WingL", 0f, 0f, 55f * k);
                Turn("WingR", 0f, 0f, -55f * k);
            }

            Blink(asleep);

            float mix = 1f - Mathf.Exp(-7f * dt);
            Dictionary<string, Move> goal = poses[(int)pose];
            foreach (Bone b in order)
            {
                Move m;
                b.now = Move.Mix(b.now, goal.TryGetValue(b.name, out m) ? m : Move.None, mix);
                Apply(b);
            }
        }

        // ---------- 걷기 ----------

        private void Step(float dt, float speed, bool calm)
        {
            float w = walk;
            if (def.gait == PetGait.Hop)
            {
                phase += dt * Mathf.LerpUnclamped(7.5f, 9.5f, speed);
                float s = Mathf.Sin(phase), air = Mathf.Max(0f, s);
                Air = air;
                Lift(air * (calm ? 0.018f : 0.052f) * w);
                float pitch = -Mathf.Cos(phase) * 11f * (s > 0f ? 1f : 0.35f) * w;
                Turn("Body", pitch, 0f, 0f);
                Turn("Head", -pitch * 0.7f, 0f, 0f);
                float reach = Mathf.Cos(phase) * w;
                Turn("FrontL", -34f * air * w - 14f * reach, 0f, 0f);
                Turn("FrontR", -40f * air * w - 14f * reach, 0f, 0f);
                Turn("BackL", 40f * air * w + 12f * reach, 0f, 0f);
                Turn("BackR", 40f * air * w + 12f * reach, 0f, 0f);
                Turn("EarL", -20f * air * w, 0f, 0f);
                Turn("EarR", -16f * air * w, 0f, 0f);
                return;
            }

            phase += dt * (def.gait == PetGait.Waddle ? 8.5f : 10f) * Mathf.LerpUnclamped(0.6f, 1f, speed);
            float a = Mathf.Sin(phase), up = Mathf.Max(0f, Mathf.Cos(phase)), down = Mathf.Max(0f, -Mathf.Cos(phase));
            if (def.gait == PetGait.Waddle)
            {
                Turn("Body", 0f, 0f, a * 8f * w);
                Shift("Body", 0f, Mathf.Abs(a) * 0.006f * w, 0f);
                Turn("Head", 0f, 0f, -a * 6f * w);
                Turn("Tail1", 0f, a * 12f * w, 0f);
                Turn("LegL", -a * 30f * w, 0f, 0f);
                Shift("LegL", 0f, up * 0.012f * w, 0f);
                Turn("LegR", a * 30f * w, 0f, 0f);
                Shift("LegR", 0f, down * 0.012f * w, 0f);
                Turn("WingL", 0f, 0f, (10f + Mathf.Abs(a) * 10f) * w);
                Turn("WingR", 0f, 0f, -(10f + Mathf.Abs(a) * 10f) * w);
                return;
            }
            Shift("Body", 0f, Mathf.Abs(a) * 0.006f * w, 0f);
            Turn("Body", 0f, a * 3f * w, a * 1.5f * w);
            Turn("Head", Mathf.Sin(phase * 2f) * 2.5f * w, -a * 3f * w, 0f);
            Turn("FrontL", -a * 27f * w, 0f, 0f);
            Shift("FrontL", 0f, up * 0.007f * w, 0f);
            Turn("BackR", -a * 25f * w, 0f, 0f);
            Shift("BackR", 0f, up * 0.005f * w, 0f);
            Turn("FrontR", a * 27f * w, 0f, 0f);
            Shift("FrontR", 0f, down * 0.007f * w, 0f);
            Turn("BackL", a * 25f * w, 0f, 0f);
            Shift("BackL", 0f, down * 0.005f * w, 0f);
            float flap = Mathf.Abs(a) * 8f * w;
            Turn("EarL", flap * 0.5f, 0f, flap);
            Turn("EarR", flap * 0.5f, 0f, -flap);
        }

        // ---------- 눈 ----------

        private void Blink(bool asleep)
        {
            if (Time.time > blinkAt)
            {
                blinkEnd = Time.time + 0.12f;
                blinkAt = Time.time + (Random.value < 0.2f ? 0.3f : Random.Range(2.2f, 6f));     // 가끔 두 번 깜빡여요
            }
            ShowEyes(!asleep && Time.time > blinkEnd);
        }

        private void ShowEyes(bool isOpen)
        {
            if (open != null && open.activeSelf != isOpen) open.SetActive(isOpen);
            if (closed != null && closed.activeSelf == isOpen) closed.SetActive(!isOpen);
        }

        // ---------- 뼈 움직이기 ----------

        private void Turn(string name, float x, float y, float z)
        {
            Bone b;
            if (bones.TryGetValue(name, out b)) b.live.turn += new Vector3(x, y, z);
        }

        private void Shift(string name, float x, float y, float z)
        {
            Bone b;
            if (bones.TryGetValue(name, out b)) b.live.shift += new Vector3(x, y, z);
        }

        // 몸 전체 띄우기 (오리는 다리가 몸과 따로라서 같이 올려요)
        private void Lift(float y)
        {
            Shift("Body", 0f, y, 0f);
            Shift("LegL", 0f, y, 0f);
            Shift("LegR", 0f, y, 0f);
        }

        private void Size(string name, Vector3 s)
        {
            Bone b;
            if (bones.TryGetValue(name, out b)) b.live.size = Vector3.Scale(b.live.size, s);
        }

        // 각도와 거리는 모두 "서 있는 몸"의 오른쪽(x)·위(y)·앞(z) 기준이라, 뼈가 어느 쪽을 보고 있든 같은 값을 써요
        private static void Apply(Bone b)
        {
            Vector3 r = b.now.turn + b.live.turn, s = b.now.shift + b.live.shift, k = Vector3.Scale(b.now.size, b.live.size);
            Quaternion q = Quaternion.AngleAxis(r.y, Vector3.up) * Quaternion.AngleAxis(r.z, Vector3.forward) * Quaternion.AngleAxis(r.x, Vector3.right);
            b.t.localRotation = Quaternion.Inverse(b.parentRest) * q * b.parentRest * b.rest;
            b.t.localPosition = b.restPos + b.right * s.x + b.up * s.y + b.forward * s.z;
            b.t.localScale = Vector3.Scale(b.restScale, new Vector3(Vector3.Dot(b.axisX, k), Vector3.Dot(b.axisY, k), Vector3.Dot(b.axisZ, k)));
        }

        // ---------- 자세 ----------

        private static Move M(float rx, float ry, float rz, float sx = 0f, float sy = 0f, float sz = 0f, float kx = 1f, float ky = 1f, float kz = 1f)
        {
            return new Move { turn = new Vector3(rx, ry, rz), shift = new Vector3(sx, sy, sz), size = new Vector3(kx, ky, kz) };
        }

        private void BuildPoses()
        {
            Dictionary<string, Move> stand = new Dictionary<string, Move>(), sit = new Dictionary<string, Move>(), sleep = new Dictionary<string, Move>();
            poses[0] = stand;
            poses[1] = sit;
            poses[2] = sleep;

            if (def.gait == PetGait.Waddle)
            {
                sit["Body"] = M(0, 0, 0, 0, -0.030f, 0, 1.05f, 0.95f, 1.04f);
                sit["LegL"] = sit["LegR"] = M(0, 0, 0, 0, -0.004f, 0, 1f, 0.4f, 1f);
                sit["WingL"] = M(0, 0, 6);
                sit["WingR"] = M(0, 0, -6);
                sleep["Body"] = M(0, 0, 0, 0, -0.031f, 0, 1.07f, 0.93f, 1.05f);
                sleep["Head"] = M(10, -14, 9, 0, -0.030f, -0.010f);
                sleep["LegL"] = sleep["LegR"] = M(0, 0, 0, 0, -0.006f, -0.020f, 0.8f, 0.2f, 0.8f);
                sleep["EarL"] = M(0, 0, 14);
                return;
            }

            if (!bones.ContainsKey("FrontL"))       // 새와 개구리: 몸을 낮춰 웅크려요
            {
                bool legs = bones.ContainsKey("LegL");
                float low = legs ? -0.031f : -0.004f;
                sit["Body"] = M(0, 0, 0, 0, low, 0, 1.04f, 0.96f, 1.03f);
                sleep["Body"] = M(0, 0, 0, 0, low, 0, 1.06f, 0.93f, 1.04f);
                sleep["Head"] = M(8, -6, 4, 0, -0.010f, 0);
                if (legs)
                {
                    sit["LegL"] = sit["LegR"] = M(0, 0, 0, 0, -0.002f, 0, 1f, 0.45f, 1f);
                    sleep["LegL"] = sleep["LegR"] = M(0, 0, 0, 0, -0.004f, 0, 1f, 0.35f, 1f);
                }
                return;
            }
            if (def.id == "hedgehog")               // 다리가 짧아서 세우지 않고 배를 깔고 앉아요
            {
                sit["Body"] = M(-2, 0, 0, 0, -0.012f, 0, 1.03f, 0.98f, 1.02f);
                sit["Head"] = M(2, 0, 0, 0, -0.012f, 0);
                sit["FrontL"] = sit["FrontR"] = sit["BackL"] = sit["BackR"] = M(0, 0, 0, 0, 0.003f, 0, 1f, 0.85f, 1f);
                sleep["Body"] = M(0, 0, 0, 0, -0.016f, 0, 1.05f, 0.96f, 1.02f);
                sleep["Head"] = M(10, 0, 0, 0, -0.020f, 0);
                sleep["FrontL"] = sleep["FrontR"] = sleep["BackL"] = sleep["BackR"] = M(0, 0, 0, 0, 0.004f, 0, 1f, 0.8f, 1f);
                return;
            }
            sit["Body"] = M(-34, 0, 0, 0, -0.036f, -0.004f);
            sit["Head"] = M(34, 0, 0, 0, 0.002f, -0.006f);
            sit["FrontL"] = sit["FrontR"] = M(34, 0, 0, 0, 0.006f, 0, 1f, 1.12f, 1f);
            sit["BackL"] = M(-42, -14, 0, -0.014f, 0.010f, 0.006f, 1.1f, 0.95f, 1.15f);
            sit["BackR"] = M(-42, 14, 0, 0.014f, 0.010f, 0.006f, 1.1f, 0.95f, 1.15f);
            sleep["Body"] = M(0, 0, 0, 0, -0.050f, 0, 1.10f, 0.94f, 1.02f);
            sleep["Head"] = M(4, -8, 6, 0, -0.058f, -0.004f);
            sleep["FrontL"] = M(-84, -8, 0, -0.010f, -0.022f, 0.060f, 1.1f, 1f, 1.1f);
            sleep["FrontR"] = M(-84, 8, 0, 0.010f, -0.022f, 0.060f, 1.1f, 1f, 1.1f);
            sleep["BackL"] = M(-40, 0, 0, -0.004f, 0.016f, 0, 1f, 0.5f, 1f);
            sleep["BackR"] = M(-40, 0, 0, 0.004f, 0.016f, 0, 1f, 0.5f, 1f);

            if (def.gait == PetGait.Hop)
            {
                stand["EarR"] = M(-10, 0, -8);
                sit["EarL"] = M(-6, 0, 0);
                sit["EarR"] = M(-16, 0, -10);
                sleep["EarL"] = M(-70, 6, 0, 0, 0.002f, -0.004f);
                sleep["EarR"] = M(-70, -6, 0, 0, 0.002f, -0.004f);
            }
            else if (def.id == "squirrel")           // 꼬리는 늘 등 뒤로 세워요
            {
                sit["Tail1"] = M(30, 0, 0);
                sleep["Tail1"] = M(10, 0, 0, 0, -0.030f, 0);
            }
            else if (def.id == "fox")
            {
                sit["Tail1"] = M(14, -34, 0, 0, -0.012f, 0);
                sit["Tail2"] = M(0, -26, 0);
                sleep["Tail1"] = M(20, -60, 0, 0, -0.030f, 0);
                sleep["Tail2"] = M(6, -45, 0);
            }
            else if (def.id == "dog")
            {
                sit["Tail1"] = M(28, -20, 0);
                sleep["Tail1"] = M(30, -40, 0, 0, -0.012f, 0);
                sleep["Tail2"] = M(30, -55, 0);
                sleep["EarL"] = M(0, 0, -6);
                sleep["EarR"] = M(0, 0, 8);
            }
            else
            {
                sit["Tail1"] = M(52, -38, 0, 0, -0.010f, 0);
                sit["Tail2"] = M(20, -40, 0);
                sleep["Tail1"] = M(66, -78, 0, 0, -0.018f, 0);
                sleep["Tail2"] = M(30, -55, 0);
                sleep["EarL"] = sleep["EarR"] = M(14, 0, 0);
            }
        }
    }
}
