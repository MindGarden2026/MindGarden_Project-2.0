using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace MindGarden
{
    // 반려동물 한 마리. 정원과 방에서 스스로 지내요. 해야 할 일은 없어요.
    //  - 앉아서 쉬다가 → 가끔 걷고 → 졸리면 자요. 친해질수록 내 캐릭터 곁으로 자주 와요.
    //  - 방에 침대나 방석이 있으면 거기서 자고, 털실 공이 있으면 놀아요.
    //  - 정원에 비가 오면 집 문 앞으로 와서 쉬어요.
    //  - 산책에 데려가면 내 캐릭터 왼쪽에서 나란히 걸어요.
    //  - 길을 막지 않아요. 내 캐릭터가 다가오면 살짝 비켜요.
    // PetKeeper가 데려온 만큼 만들어 주므로 직접 붙일 필요는 없어요.
    public class Pet : MonoBehaviour
    {
        private enum State { Sit, Walk, Jump, Sleep, Play }

        private const float JumpSeconds = 0.42f;
        private const float Wander = 3.2f;          // 한 번에 돌아다니는 거리 (미터)

        private PetKeeper keeper;
        private PetEntry entry;
        private PetRig rig;
        private Renderer[] parts;
        private SpriteRenderer bowl;
        private Transform cam;

        private State state = State.Sit;
        private State next = State.Sit;             // 도착하면 할 일
        private float timer, speed, lookTimer;
        private readonly List<Vector3> path = new List<Vector3>();
        private Vector3 jumpFrom, jumpTo;
        private FurnitureField.Piece spot;          // 자고 있는 침대나 갖고 노는 공
        private Vector3 spotAt;
        private bool facing;                        // 프로필을 보는 동안 이쪽을 봐요
        private System.Action gone;                 // 손님이 떠나는 중이면, 다 걸어갔을 때 부를 것
        private Vector3 yard;                       // 손님이 머무는 자리와 벗어나지 않는 거리
        private float yardSize = 1f;
        private bool held;                          // 같이 사진을 찍는 동안
        private bool strolling, chasing;            // 산책에 따라나선 동안 / 따라잡는 중
        private float still, repath;

        public PetDefinition Definition { get; private set; }
        public PetEntry Entry { get { return entry; } }
        public FurnitureField.Piece Spot { get { return spot; } }
        /// <summary>잠깐 들른 정원 손님인지. 정해진 자리 둘레에서만 지내고, 배고파하지 않아요</summary>
        public bool Visitor { get; set; }

        public void Init(PetKeeper owner, PetDefinition def, PetEntry e, Sprite bowlSprite)
        {
            keeper = owner;
            Definition = def;
            entry = e;
            GameObject view = Instantiate(def.model, transform, false);
            parts = view.GetComponentsInChildren<Renderer>(true);
            if (def.coats.Length > 0)
                foreach (Renderer r in parts) r.sharedMaterial = def.coats[Mathf.Clamp(e.color, 0, def.coats.Length - 1)];
            rig = new PetRig(transform, def);

            bowl = new GameObject("Bowl").AddComponent<SpriteRenderer>();
            bowl.transform.SetParent(transform, false);
            bowl.sprite = bowlSprite;
            bowl.gameObject.SetActive(false);
            Rest(Random.Range(0.5f, 3f));
        }

        // ---------- 바깥에서 부르는 것 ----------

        /// <summary>다른 곳으로 바로 옮겨요 (집에 드나들 때)</summary>
        public void Warp(Vector3 point, float yaw)
        {
            LeaveSpot(false);
            path.Clear();
            speed = 0f;
            transform.SetPositionAndRotation(point, Quaternion.Euler(0f, yaw, 0f));
            Rest(Random.Range(1f, 4f));
        }

        /// <summary>손님: 이 자리로 걸어와서 둘레에 머물러요</summary>
        public void Stay(Vector3 at, float size)
        {
            yard = at;
            yardSize = size;
            Begin(keeper.Map, at, State.Sit, 60f);
        }

        /// <summary>손님: 이 자리까지 걸어간 뒤 done을 불러요. 길이 없으면 바로 불러요</summary>
        public void Depart(Vector3 to, System.Action done)
        {
            if (Begin(keeper.Map, to, State.Sit, 60f)) gone = done; else done();
        }

        /// <summary>사진을 찍는 동안 이 자리에 앉아 앞을 봐요</summary>
        public void Hold(Vector3 at, float yaw)
        {
            if (!held) Warp(at, yaw);
            held = true;
            transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
        }

        public void LetGo()
        {
            if (!held) return;
            held = false;
            Rest(4f);
        }

        /// <summary>산책에 따라나서거나(true) 돌아와서 다시 스스로 지내요(false)</summary>
        public void Stroll(bool on, Vector3 point, float yaw)
        {
            Warp(point, yaw);
            strolling = on;
            chasing = false;
            still = 0f;
            if (on) rig.SetPose(PetRig.Pose.Stand);
        }

        // 떠오르던 하트가 남지 않게
        private void OnEnable() { Walkers.Add(transform); }

        private void OnDisable()
        {
            Walkers.Remove(transform);
            for (int i = transform.childCount - 1; i >= 0; i--)
                if (transform.GetChild(i).name == "Heart") Destroy(transform.GetChild(i).gameObject);
        }

        /// <summary>이 자리를 눌렀을 때 이 친구가 눌리는지</summary>
        public bool Hit(Ray ray, out float distance)
        {
            distance = float.MaxValue;
            bool hit = false;
            foreach (Renderer r in parts)
            {
                if (!r.gameObject.activeInHierarchy) continue;
                Bounds b = r.bounds;
                b.Expand(0.08f);        // 작아서 조금 넉넉하게
                float d;
                if (b.IntersectRay(ray, out d) && d < distance) { distance = d; hit = true; }
            }
            return hit;
        }

        /// <summary>쓰다듬기: 폴짝 뛰고 하트가 떠올라요. 자고 있으면 깨우지 않아요.</summary>
        public void Cheer(Sprite heart)
        {
            rig.Cheer();
            for (int i = 0; i < 3; i++) StartCoroutine(Float(heart, i * 0.16f, (i - 1) * 0.10f));
        }

        public void Eat()
        {
            if (state == State.Sleep && spot == null) Rest(4f);
            rig.Eat(1.7f);
        }

        /// <summary>프로필을 보는 동안에는 걷지 않고 이쪽을 봐요</summary>
        public void Face(bool on)
        {
            facing = on;
            if (on && state == State.Walk) Rest(2f);
            if (!on && timer < 2f) timer = 2f;
        }

        // ---------- 매 프레임 ----------

        private void Update()
        {
            float dt = Time.deltaTime;
            WalkMap map = keeper.Map;
            if (held)
            {
                rig.SetPose(PetRig.Pose.Sit);
                rig.LookToward(0f, -6f);
                rig.Tick(dt, 0f, false);
                return;
            }
            if (strolling) { Follow(map, dt); return; }
            bool busy = keeper.Quiet;       // 가구나 밭을 놓는 동안에는 가만히 있어요
            float want = 0f;

            if (spot != null && (spot.view == null || (spot.view.position - spotAt).sqrMagnitude > 0.0004f)) LeaveSpot(true);     // 침대를 옮겼어요

            switch (state)
            {
                case State.Walk:
                    if (busy || facing) { Rest(2f); break; }
                    want = Walk(map, dt);
                    break;
                case State.Jump:
                    Jump(dt);
                    break;
                case State.Play:
                    timer -= dt;
                    Roll();
                    if (timer <= 0f || busy || facing) { LeaveSpot(false); Rest(Random.Range(3f, 8f)); }
                    break;
                default:
                    if (spot == null && map != null && !map.IsFree(transform.position)) { StepOut(map); break; }    // 그 자리에 무언가 놓였어요
                    if (spot == null && map != null && !busy && !facing && !map.CanRest(transform.position) && Begin(map, transform.position, State.Sit, 60f)) break;     // 밭 위에서는 쉬지 않고 내려와요
                    timer -= dt;
                    if (timer <= 0f && !busy && !facing && !rig.Eating) Decide(map);
                    break;
            }

            if (map != null && (state == State.Walk || spot == null && state != State.Jump)) transform.position = map.Settle(transform.position);
            speed = Mathf.MoveTowards(speed, want, dt * 5f);
            LookAround(dt);
            if (facing && state != State.Sleep) TurnTo(Flat(Eye.position - transform.position), 220f * dt);
            if (state == State.Sit || state == State.Walk) MakeWay(map);
            rig.Tick(dt, speed, state == State.Play);
            ShowBowl();
        }

        // ---------- 산책 ----------

        // 내 캐릭터의 왼쪽 앞에서 나란히 걸어요. 멀어지면 뛰어오고, 오래 서 있으면 앉아요
        private void Follow(WalkMap map, float dt)
        {
            Vector3 slot = keeper.StrollSpot;
            if (!map.IsFree(slot)) slot = map.NearestFree(slot);
            float away = Flat(slot - transform.position).magnitude;
            chasing = !facing && away > (chasing ? 0.10f : 0.42f);
            float want = 0f;
            if (chasing)
            {
                Vector3 goal = slot;
                if (!map.Clear(transform.position, slot))
                {
                    if (Time.time >= repath || path.Count == 0)
                    {
                        repath = Time.time + 0.3f;
                        map.FindPath(transform.position, slot, path);
                    }
                    while (path.Count > 1 && Flat(path[0] - transform.position).magnitude < 0.10f) path.RemoveAt(0);
                    if (path.Count > 0) goal = path[0];
                }
                else path.Clear();
                Vector3 to = Flat(goal - transform.position);
                TurnTo(to, 420f * dt);
                want = Mathf.Clamp(away * 2.6f, 0.3f, 3.4f);
                speed = Mathf.MoveTowards(speed, want, dt * 7f);
                float hop = Definition.gait == PetGait.Hop ? 0.35f + rig.Air * 1.7f : 1f;
                float move = Mathf.Min(speed * hop * Mathf.Clamp01(Vector3.Dot(transform.forward, to.normalized) * 1.4f - 0.1f) * dt, to.magnitude);
                Vector3 p = map.Clamp(transform.position + to.normalized * move);
                transform.position = p;
                still = 0f;
                rig.SetPose(PetRig.Pose.Stand);
            }
            else
            {
                speed = Mathf.MoveTowards(speed, 0f, dt * 7f);
                still += dt;
                // 같이 앉아 쉬고 있으면 조금 뒤에 잠들어요
                PetRig.Pose pose = still > 16f && keeper.RestSpot != null && !facing ? PetRig.Pose.Sleep : PetRig.Pose.Sit;
                if (still > 2.5f && rig.Current != pose) rig.SetPose(pose);
                if (facing) TurnTo(Flat(Eye.position - transform.position), 220f * dt);
            }
            LookAround(dt);
            rig.Tick(dt, Mathf.Min(speed / Mathf.Max(0.1f, Definition.walkSpeed) * 0.6f, 2.4f), false);
            ShowBowl();
        }

        private Transform Eye
        {
            get
            {
                if (cam == null) cam = Camera.main.transform;
                return cam;
            }
        }

        // ---------- 무엇을 할지 고르기 ----------

        private void Decide(WalkMap map)
        {
            if (spot != null) { LeaveSpot(true); return; }      // 침대에서 일어났어요
            float r = Random.value;
            if (map == null) { Rest(Random.Range(3f, 8f)); return; }
            if (Visitor)
            {
                if (r > 0.55f || !WanderOff(map)) Rest(Random.Range(5f, 12f));
                return;
            }

            Vector3 door;
            if (keeper.NeedsShelter(out door))
            {
                if (Flat(door - transform.position).magnitude <= 1.7f)
                {
                    if (Random.value < 0.7f) Sleep(Random.Range(10f, 22f)); else Rest(Random.Range(3f, 8f));
                    return;
                }
                for (int i = 0; i < 12; i++)
                {
                    Vector2 c = Random.insideUnitCircle * 1.4f;
                    Vector3 goal = map.Clamp(door + new Vector3(c.x, 0f, -Mathf.Abs(c.y) * 0.8f));
                    if (map.CanRest(goal) && Begin(map, goal, State.Sit, 60f)) return;
                }
            }

            FurnitureField.Piece p;
            if (r < 0.18f && keeper.FindSpot(PetUse.Toy, this, out p) && GoTo(map, p, State.Play)) return;

            // 친해질수록 내 캐릭터 곁으로 자주 와요
            float close = 0.08f + 0.27f * keeper.Closeness(entry);
            if (r < 0.18f + close)
            {
                Vector2 c = Random.insideUnitCircle.normalized * Random.Range(0.45f, 0.8f);
                if (Begin(map, keeper.PlayerAt + new Vector3(c.x, 0f, c.y), State.Sit, 12f)) return;
            }
            if (r < 0.62f && WanderOff(map)) return;
            if (r < 0.82f) { Rest(Random.Range(3f, 8f)); return; }
            if (keeper.FindSpot(PetUse.Bed, this, out p) && GoTo(map, p, State.Sleep)) return;
            Sleep(Random.Range(10f, 22f));
        }

        private bool WanderOff(WalkMap map)
        {
            for (int i = 0; i < 12; i++)
            {
                Vector2 c = Random.insideUnitCircle * (Visitor ? yardSize : Wander);
                Vector3 goal = map.Clamp((Visitor ? yard : transform.position) + new Vector3(c.x, 0f, c.y));
                if (Flat(goal - transform.position).magnitude < (Visitor ? 0.3f : 0.5f) || !map.CanRest(goal)) continue;
                if (Begin(map, goal, State.Sit, Wander * 2.2f)) return true;
            }
            return false;
        }

        private bool GoTo(WalkMap map, FurnitureField.Piece p, State then)
        {
            Vector3 c = p.view.position;
            c.y = 0f;
            Vector3 near = map.NearestFree(c);
            if (Flat(near - c).magnitude > 0.7f || !Begin(map, near, then, 12f)) return false;
            spot = p;
            spotAt = p.view.position;
            return true;
        }

        // 갈 수 있으면 걷기 시작
        private bool Begin(WalkMap map, Vector3 goal, State then, float longest)
        {
            goal = map.Clamp(goal);
            goal = then == State.Sit ? map.NearestRest(goal) : map.NearestFree(goal);
            map.FindPath(transform.position, goal, path);
            if (path.Count == 0 || Flat(path[path.Count - 1] - goal).magnitude > 0.25f) { path.Clear(); return false; }
            float length = 0f;
            Vector3 a = transform.position;
            foreach (Vector3 b in path) { length += Flat(b - a).magnitude; a = b; }
            if (length > longest || (length < 0.05f && then == State.Sit)) { path.Clear(); return false; }
            state = State.Walk;
            next = then;
            rig.SetPose(PetRig.Pose.Stand);
            return true;
        }

        private void Rest(float seconds)
        {
            state = State.Sit;
            timer = seconds;
            path.Clear();
            if (spot != null) LeaveSpot(false);
            rig.SetPose(Random.value < 0.8f ? PetRig.Pose.Sit : PetRig.Pose.Stand);
        }

        private void Sleep(float seconds)
        {
            state = State.Sleep;
            timer = seconds;
            path.Clear();
            rig.SetPose(PetRig.Pose.Sleep);
        }

        // ---------- 걷기 ----------

        private float Walk(WalkMap map, float dt)
        {
            while (path.Count > 0 && Flat(path[0] - transform.position).magnitude < 0.04f) path.RemoveAt(0);
            if (path.Count == 0) { Arrive(); return 0f; }

            Vector3 to = Flat(path[0] - transform.position);
            TurnTo(to, 420f * dt);
            // 몸을 돌린 만큼만 나아가서 미끄러지지 않아요. 토끼는 뛰어오른 동안에만 나아가요
            float ahead = Mathf.Clamp01(Vector3.Dot(transform.forward, to.normalized) * 1.4f - 0.2f);
            float hop = Definition.gait == PetGait.Hop ? 0.25f + rig.Air * 1.9f : 1f;
            float move = Mathf.Min(Definition.walkSpeed * ahead * hop * Mathf.Clamp01(speed + 0.2f) * dt, to.magnitude);
            transform.position += to.normalized * move;
            return 1f;
        }

        private void Arrive()
        {
            if (gone != null)
            {
                System.Action done = gone;
                gone = null;
                Rest(60f);
                done();
                return;
            }
            if (next == State.Sleep && spot != null && spot.view != null) { JumpTo(spot.view.position + Vector3.up * spot.item.petHeight, State.Sleep); return; }
            if (next == State.Play && spot != null) { state = State.Play; timer = Random.Range(4f, 7f); return; }
            Rest(Random.Range(3f, 8f));
        }

        private void JumpTo(Vector3 to, State then)
        {
            state = State.Jump;
            next = then;
            timer = 0f;
            jumpFrom = transform.position;
            jumpTo = to;
            rig.SetPose(PetRig.Pose.Stand);
        }

        private void Jump(float dt)
        {
            timer += dt / JumpSeconds;
            float k = Mathf.Clamp01(timer);
            transform.position = Vector3.Lerp(jumpFrom, jumpTo, k) + Vector3.up * (4f * k * (1f - k) * 0.12f);
            TurnTo(Flat(jumpTo - jumpFrom), 420f * dt);
            if (k < 1f) return;
            if (next == State.Sleep) Sleep(Random.Range(16f, 30f));     // 침대에서는 조금 더 오래 자요
            else Rest(Random.Range(3f, 8f));
        }

        // 가구가 놓인 자리에서 빠져나와요
        private void StepOut(WalkMap map)
        {
            Vector3 to = map.NearestFree(transform.position);
            to.y = map.HeightAt(to);
            JumpTo(to, State.Sit);
        }

        private void LeaveSpot(bool hop)
        {
            bool onBed = spot != null && transform.position.y > 0.01f;
            if (spot != null && spot.view != null && spot.item.petUse == PetUse.Toy && state == State.Play)
                spot.view.SetPositionAndRotation(spotAt, Quaternion.Euler(0f, -90f * spot.entry.turn, 0f));     // 굴리던 공을 제자리에
            spot = null;
            if (!hop) { if (onBed) transform.position = Flat(transform.position); return; }
            WalkMap map = keeper.Map;
            Vector3 down = Flat(transform.position);
            JumpTo(map != null ? map.NearestFree(down) : down, State.Sit);
        }

        // 공 굴리기
        private void Roll()
        {
            if (spot == null || spot.view == null) return;
            Vector3 to = Flat(spotAt - transform.position);
            TurnTo(to, 300f * Time.deltaTime);
            float t = Time.time * 5.2f;
            Vector3 side = Vector3.Cross(Vector3.up, to.normalized);
            spot.view.position = spotAt + side * (Mathf.Sin(t * 0.5f) * 0.012f);     // 조금만 움직여야 "옮긴 것"으로 보지 않아요
            spot.view.rotation = Quaternion.AngleAxis(Mathf.Sin(t * 0.5f) * 40f, to.normalized) * Quaternion.Euler(0f, -90f * spot.entry.turn, 0f);
        }

        // 내 캐릭터가 바로 옆을 지나가면 살짝 비켜요
        private void MakeWay(WalkMap map)
        {
            Vector3 away = Flat(transform.position - keeper.PlayerAt);
            float d = away.magnitude;
            if (d >= 0.30f || d < 0.0001f || map == null) return;
            Vector3 p = map.Clamp(transform.position + away / d * Mathf.Min(0.30f - d, Time.deltaTime * 0.9f));
            if (map.IsFree(p)) transform.position = p;
        }

        // ---------- 몸짓 ----------

        private void TurnTo(Vector3 dir, float degrees)
        {
            if (dir.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir, Vector3.up), degrees);
        }

        // 쉬는 동안 두리번거리고, 내 캐릭터가 가까이 있으면 올려다봐요
        private void LookAround(float dt)
        {
            if (facing) { rig.LookToward(0f, -8f); lookTimer = 0f; return; }
            lookTimer -= dt;
            if (lookTimer > 0f) return;
            lookTimer = Random.Range(1.2f, 3.5f);
            Vector3 to = Flat(keeper.PlayerAt - transform.position);
            if (to.magnitude < 1.4f && Random.value < 0.7f)
                rig.LookToward(Vector3.SignedAngle(transform.forward, to, Vector3.up), -14f);
            else rig.LookToward(Random.Range(-32f, 32f), Random.Range(-6f, 6f));
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v;
        }

        // ---------- 머리 위 그림 ----------

        private float Top { get { return Definition.gait == PetGait.Hop ? 0.50f : 0.42f; } }

        private void ShowBowl()
        {
            bool show = !Visitor && keeper.ShowsHunger(entry);
            if (bowl.gameObject.activeSelf != show) bowl.gameObject.SetActive(show);
            if (!show) return;
            float bob = Accessibility.ReduceMotion ? 0f : Mathf.Sin(Time.time * 2.5f) * 0.012f;
            Place(bowl, Vector3.up * (Top + bob), 0.15f);
        }

        // 언제나 화면을 마주 보게. size는 미터
        private void Place(SpriteRenderer s, Vector3 local, float size)
        {
            float w = s.sprite != null ? s.sprite.bounds.size.x : 1f;
            s.transform.SetPositionAndRotation(transform.position + local, Eye.rotation);
            s.transform.localScale = Vector3.one * (size / Mathf.Max(0.001f, w));
        }

        private IEnumerator Float(Sprite sprite, float delay, float side)
        {
            if (sprite == null) yield break;
            yield return new WaitForSeconds(delay);
            SpriteRenderer h = new GameObject("Heart").AddComponent<SpriteRenderer>();
            h.transform.SetParent(transform, false);
            h.sprite = sprite;
            for (float t = 0f; t < 1f; t += Time.deltaTime / 1.3f)
            {
                Place(h, Vector3.up * (Top - 0.06f + t * 0.24f) + Eye.right * side, Mathf.Lerp(0.05f, 0.095f, Mathf.Sin(t * Mathf.PI)));
                h.color = new Color(1f, 1f, 1f, t < 0.7f ? 1f : (1f - t) / 0.3f);
                yield return null;
            }
            Destroy(h.gameObject);
        }
    }
}
