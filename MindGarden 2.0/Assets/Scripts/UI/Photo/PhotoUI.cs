using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace MindGarden
{
    // 사진 찍기 (정원, 집 안, 산책길, 친구 정원)
    //  - 다른 화면을 모두 감추고, 내 캐릭터 앞에서 낮게 비춰요. 화면을 밀면 돌려 보고 두 손가락으로 가까이 봐요.
    //  - 자세(서기, 손 흔들기, 앉기)와 틀 네 가지를 고르고, 몽이를 옆에 부를 수 있어요.
    //  - 찍은 뒤에는 앨범에 저장하거나, 다른 앱으로 보내거나, 다시 찍어요. 저장하지 않은 사진은 남지 않아요.
    //  - 친구 정원에서는 친구가 몽이의 반대쪽 옆에 서요. 사진에 친구의 이름은 적지 않아요.
    //  - 햇살은 들지 않고, 찍은 횟수도 세지 않아요. 사진은 서버에 올리지 않아요.
    // 찍는 방법: 정원 카메라를 한 프레임만 그림에 그리고, 멀리 떨어진 종이(인화실) 위에 틀과 함께 놓고 한 번 더 찍어요.
    public class PhotoUI : GardenUIBase
    {
        [SerializeField] private PlayerMover3D mover;
        [SerializeField] private PhotoPose pose;
        [SerializeField] private CompanionFollower mongi;
        [SerializeField] private PortraitCameraRig rig;
        [SerializeField] private Camera cam;
        [SerializeField] private HomeController home;
        [SerializeField] private VisitController visit;

        [Header("그림")]
        [SerializeField] private Sprite shutterSprite;
        [Tooltip("즉석사진, 꽃, 몽이 순서")]
        [SerializeField] private Sprite[] frames = new Sprite[0];
        [Tooltip("그냥, 즉석사진, 꽃, 몽이 순서")]
        [SerializeField] private Sprite[] thumbs = new Sprite[0];

        private const string FrameKey = "photo_frame", MongiKey = "photo_mongi";
        private const float ViewWidth = 960f, ViewHeight = 1280f, ControlsHeight = 396f;
        private const float MinDistance = 1.1f, MaxDistance = 5.5f, RoomTurn = 38f;
        private const int PaperLayer = 5;       // UI 층
        private static readonly Color Paper = new Color(0.98f, 0.941f, 0.855f), Light = new Color(1f, 0.98f, 0.925f);

        private GameObject root, shooting, result;
        private RectTransform rootRect, view, controls, title, hintRect;
        private readonly RectTransform[] sheets = new RectTransform[4];        // 사진 자리를 뺀 나머지를 덮는 종이
        private readonly Image[] poseBacks = new Image[3], frameBacks = new Image[4];
        private Image mongiBack, flash;
        private Text mongiText;
        private PhotoFrame previewFrame, paperFrame;
        private RectTransform preview;

        // 인화실
        private GameObject darkroom;
        private Camera paperCam;
        private RawImage paperPhoto;

        private RawImage shown, behind;
        private AspectRatioFitter behindFit;
        private Text resultTitle, saveText;
        private Button saveButton;

        private RenderTexture raw;
        private Texture2D photo;
        private byte[] jpg;
        private string fileName;

        private bool open, busy, withMongi, two;
        private int frame;
        private float yaw, pitch, distance, startYaw, side, pinch = -1f;
        private Vector3 look;
        private Vector2 laid;
        private Rect camRect;

        protected override int SortingOrder { get { return 28; } }

        private bool afloat;        // 배 위에서 찍는 중. 앉은 채로 찍어서 자세는 고르지 않아요

        private string Where { get { return afloat ? "먼 바다에서" : VisitController.Active ? "친구 정원에서" : MeadowController.Active ? "산책길에서" : home.Inside ? "우리 집에서" : "몽이네 정원에서"; } }

        // ---------- 열고 닫기 ----------

        public void Open()
        {
            MeadowController walk = MeadowController.Instance;
            if (open || mover.Busy || home.IsMoving || (WalkRest.Resting && !SeaTrip.Out) || SeaTrip.Busy || TutorialState.Running || visit.IsMoving || (walk != null && walk.IsMoving)) return;
            open = true;
            busy = false;
            afloat = SeaTrip.Out;
            mover.InputLocked = true;
            ShowOthers(false);

            startYaw = yaw = cam.transform.eulerAngles.y;       // 보던 쪽을 배경으로 하고, 캐릭터가 카메라를 돌아봐요
            pitch = home.Inside ? 16f : 12f;
            distance = afloat ? 5f : VisitController.Active ? 2.9f : 2.4f;
            pinch = -1f;
            side = afloat ? 1f : PickSide();
            if (!afloat) pose.Begin(yaw + 180f);
            foreach (Image b in poseBacks) b.gameObject.SetActive(!afloat);
            mongiBack.gameObject.SetActive(!afloat);
            withMongi = PlayerPrefs.GetInt(MongiKey, 1) == 1;
            frame = Mathf.Clamp(PlayerPrefs.GetInt(FrameKey, 0), 0, 3);
            look = LookPoint();

            root.SetActive(true);
            result.SetActive(false);
            shooting.SetActive(true);
            flash.gameObject.SetActive(false);
            camRect = cam.rect;
            Canvas.ForceUpdateCanvases();
            mongiText.text = VisitController.Active ? "모두 함께" : "몽이와 함께";
            Lay();
            Mark();
            Aim(1f);
        }

        private Pet guest;          // 같이 찍는 정원 손님

        /// <summary>정원 손님과 같이 찍어요. 손님이 내 옆에 앉아요</summary>
        public void OpenWith(Pet with)
        {
            Open();
            if (!open) return;
            guest = with;
            guest.Hold(GuestSpot, startYaw + 180f);
            Aim(1f);
        }

        private Vector3 GuestSpot
        {
            get
            {
                Vector3 p = mover.transform.position + Quaternion.Euler(0f, startYaw, 0f) * new Vector3(-0.50f * side, 0f, -0.10f);
                p.y = WalkMap.Current != null ? WalkMap.Current.HeightAt(p) : 0f;
                return p;
            }
        }

        private System.Action<byte[]> taken;        // 일기장에 붙이려고 찍는 중이면, 찍은 사진을 받을 곳

        /// <summary>일기장에 붙일 사진을 찍어요. 그만두면 null을 줘요. 지금 찍을 수 없으면 false</summary>
        public bool OpenFor(System.Action<byte[]> give)
        {
            Open();
            if (!open) return false;
            taken = give;
            return true;
        }

        private void Give()
        {
            if (busy || photo == null) return;
            System.Action<byte[]> give = taken;
            byte[] picture = Jpg();
            taken = null;
            Close();
            give(picture);
        }

        private void Close()
        {
            if (!open || busy) return;
            open = false;
            System.Action<byte[]> give = taken;
            taken = null;
            root.SetActive(false);
            cam.rect = camRect;
            pose.End();
            if (guest != null) guest.LetGo();
            guest = null;
            if (VisitController.Active) visit.Friend.Pose(null, 0f);
            rig.EndPhoto();
            mover.InputLocked = false;
            ShowOthers(true);
            Drop();
            if (give != null) give(null);
        }

        // 뒤로 가기: 찍은 사진을 보는 중이면 찍는 화면으로, 아니면 정원으로
        private void Back()
        {
            if (busy) return;
            if (result.activeSelf) Again(); else Close();
        }

        private void OnDisable()
        {
            // 게임을 끄거나 장면이 바뀔 때예요. 다른 것들이 먼저 사라졌을 수 있어서 카메라만 되돌려요
            if (!open) return;
            open = busy = false;
            if (cam == null) return;
            cam.targetTexture = null;
            cam.rect = camRect;
        }

        private void OnDestroy()
        {
            Drop();
            if (darkroom != null) Destroy(darkroom);
        }

        private void Drop()
        {
            if (raw != null) { raw.Release(); Destroy(raw); raw = null; }
            if (photo != null) { Destroy(photo); photo = null; }
            if (shown != null) shown.texture = null;
            if (behind != null) behind.texture = null;
            if (paperPhoto != null) paperPhoto.texture = null;
            jpg = null;
        }

        // ---------- 자리와 카메라 ----------

        // 몽이가 설 쪽 (화면에서 오른쪽 1, 왼쪽 -1). 산책길의 반려동물은 오른쪽 앞에 서요
        private float PickSide()
        {
            float first = MeadowController.Active ? -1f : 1f;
            WalkMap nav = WalkMap.Current;
            if (nav == null || nav.IsFree(nav.Clamp(SpotOn(first))) || !nav.IsFree(nav.Clamp(SpotOn(-first)))) return first;
            return -first;
        }

        private Vector3 SpotOn(float s)
        {
            return mover.transform.position + Quaternion.Euler(0f, startYaw, 0f) * new Vector3(0.58f * s, 0f, -0.06f);
        }

        private Vector3 LookPoint()
        {
            if (afloat && SeaTrip.Instance != null) return SeaTrip.Instance.Middle + Vector3.up * 0.95f;
            Vector3 p = mover.transform.position + Vector3.up * Mathf.Lerp(0.44f, 0.31f, pose.Sitting);
            if (guest != null) p += Quaternion.Euler(0f, startYaw, 0f) * new Vector3((withMongi ? 0.04f : -0.25f) * side, 0f, 0f);
            else if (withMongi && !VisitController.Active) p += Quaternion.Euler(0f, startYaw, 0f) * new Vector3(0.28f * side, 0f, 0f);
            return p;
        }

        private void Aim(float ease)
        {
            look = Vector3.Lerp(look, LookPoint(), ease);
            Vector3 back = Quaternion.Euler(pitch, yaw, 0f) * Vector3.back;
            float far = distance, d;
            // 카메라가 우리 집 벽 속으로 들어가지 않게
            Ray ray = new Ray(look, back);
            bool wall = false;
            d = 0f;
            if (VisitController.Active) wall = visit.HasHouse && GardenHouse.HitAt(visit.HouseCenter, ray, out d);
            else if (!home.Inside && !MeadowController.Active) wall = home.House.Hit(ray, out d);
            if (wall && d < far + 0.15f) far = Mathf.Max(0.8f, d - 0.15f);
            Vector3 at = look + back * far;
            float ground = WalkMap.Current != null ? WalkMap.Current.HeightAt(at) : 0f;
            at.y = Mathf.Max(at.y, ground + 0.16f);
            rig.Photo(at, Quaternion.LookRotation(look - at));
        }

        private void Turn(Vector2 delta)
        {
            if (busy || pinch > 0f) return;
            yaw += delta.x / Mathf.Max(1, Screen.width) * 170f;
            pitch = Mathf.Clamp(pitch - delta.y / Mathf.Max(1, Screen.height) * 110f, home.Inside ? 4f : -2f, 58f);
            if (home.Inside) yaw = Mathf.Clamp(yaw, startYaw - RoomTurn, startYaw + RoomTurn);      // 벽 뒤로 넘어가지 않게
        }

        private void Zoom(float ratio) { if (!busy) distance = Mathf.Clamp(distance * ratio, afloat ? 2.4f : MinDistance, afloat ? 9f : MaxDistance); }

        private void Pinch()
        {
            Touchscreen ts = Touchscreen.current;
            int count = 0;
            Vector2 a = Vector2.zero, b = Vector2.zero;
            if (ts != null)
                foreach (var t in ts.touches)
                {
                    if (!t.press.isPressed) continue;
                    if (count == 0) a = t.position.ReadValue();
                    else if (count == 1) b = t.position.ReadValue();
                    count++;
                }
            if (count < 2)
            {
                two = false;
                if (count == 0) pinch = -1f;        // 한 손가락이 남아 있는 동안에는 화면이 휙 돌지 않게 기다려요
                return;
            }
            float d = Mathf.Max(1f, Vector2.Distance(a, b));
            if (two) Zoom(pinch / d);
            two = true;
            pinch = d;
        }

        protected override void Update()
        {
            base.Update();
            if (!open) return;
            if (shooting.activeSelf && !busy) Pinch();
            if (!afloat) pose.MongiSpot = withMongi ? SpotOn(side) : (Vector3?)null;
            if (VisitController.Active)
            {
                WalkMap nav = WalkMap.Current;
                visit.Friend.Pose(withMongi ? nav.NearestFree(nav.Clamp(SpotOn(-side))) : (Vector3?)null, startYaw + 180f);
                if (withMongi && pose.Now == PhotoPose.Kind.Wave) visit.Friend.Wave();
            }
            Aim(1f - Mathf.Exp(-6f * Time.unscaledDeltaTime));
            Lay();
        }

        // ---------- 고르기 ----------

        private void SetPose(PhotoPose.Kind kind)
        {
            pose.Now = kind;
            Mark();
        }

        private void SetFrame(int kind)
        {
            frame = kind;
            PlayerPrefs.SetInt(FrameKey, kind);
            Mark();
        }

        private void ToggleMongi()
        {
            withMongi = !withMongi;
            PlayerPrefs.SetInt(MongiKey, withMongi ? 1 : 0);
            Mark();
        }

        private void Mark()
        {
            for (int i = 0; i < poseBacks.Length; i++) SetSliced(poseBacks[i], (int)pose.Now == i ? buttonSprite : disabledSprite, 2.3f);
            for (int i = 0; i < frameBacks.Length; i++) SetSliced(frameBacks[i], frame == i ? buttonSprite : disabledSprite, 2.6f);
            SetSliced(mongiBack, withMongi ? buttonSprite : disabledSprite, 2.3f);
            previewFrame.Show(frame, Where);
            laid = Vector2.zero;
            Lay();
        }

        // ---------- 찍기 ----------

        private void Shoot()
        {
            if (!open || busy || result.activeSelf) return;
            StartCoroutine(Take());
        }

        private IEnumerator Take()
        {
            busy = true;
            AudioManager.Play(SfxId.Shutter);
            WishNotes.Tell("photo");
            if (guest != null && guest.Visitor) WishNotes.Tell("photo_guest");
            if (RareSeeds.IsNight) WishNotes.Tell("photo_night");
            else if (TimeOfDay.Hour >= 17f) WishNotes.Tell("photo_dusk");
            if (MeadowController.Active)
            {
                WishNotes.Tell("photo_walk");
                if (MeadowController.Instance.SeaDistance < 13f) WishNotes.Tell("photo_sea");
            }
            flash.color = Light;
            flash.gameObject.SetActive(true);

            // 1. 정원 카메라를 한 프레임만 그림에 그려요. 그동안 화면은 밝은 빛으로 덮여 있어요
            Drop();
            Rect hole = PhotoFrame.Hole(frame);
            raw = new RenderTexture((int)hole.width, (int)hole.height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            raw.antiAliasing = 4;
            RenderWeight.Sharp(true);
            cam.targetTexture = raw;
            cam.rect = new Rect(0f, 0f, 1f, 1f);
            yield return new WaitForEndOfFrame();
            cam.targetTexture = null;
            RenderWeight.Sharp(false);
            FitCamera();

            // 2. 종이 위에 사진과 틀을 놓고 한 번 더 찍어요
            RenderTexture paper = new RenderTexture(PhotoFrame.Width, PhotoFrame.Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            paperPhoto.texture = raw;
            PhotoFrame.Put(paperPhoto.rectTransform, hole);
            paperFrame.Show(frame, Where);
            paperCam.targetTexture = paper;
            darkroom.SetActive(true);
            yield return null;
            Canvas.ForceUpdateCanvases();
            yield return new WaitForEndOfFrame();

            RenderTexture before = RenderTexture.active;
            RenderTexture.active = paper;
            photo = new Texture2D(PhotoFrame.Width, PhotoFrame.Height, TextureFormat.RGB24, false);
            photo.ReadPixels(new Rect(0f, 0f, PhotoFrame.Width, PhotoFrame.Height), 0, 0);
            photo.Apply(false);
            RenderTexture.active = before;
            paperCam.targetTexture = null;
            darkroom.SetActive(false);
            paper.Release();
            Destroy(paper);

            jpg = null;
            fileName = PhotoStore.NewName();
            shown.texture = photo;
            behind.texture = raw;
            behindFit.aspectRatio = hole.width / hole.height;
            resultTitle.text = "예쁘게 찍혔어요!";
            saveText.text = taken != null ? "일기장에 붙이기" : "휴대폰 앨범에 저장";
            saveButton.interactable = true;
            shooting.SetActive(false);
            result.SetActive(true);
            busy = false;

            // 3. 빛이 걷히면서 사진이 나타나요
            for (float t = 0f; t < 1f && open; t += Time.unscaledDeltaTime / 0.45f)
            {
                flash.color = new Color(Light.r, Light.g, Light.b, 1f - Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            flash.gameObject.SetActive(false);
        }

        private byte[] Jpg()
        {
            if (jpg == null && photo != null) jpg = photo.EncodeToJPG(93);
            return jpg;
        }

        private void Save()
        {
            if (taken != null) { Give(); return; }
            if (busy || photo == null) return;
            busy = true;
            saveButton.interactable = false;
            StartCoroutine(PhotoStore.Save(Jpg(), fileName, r =>
            {
                busy = false;
                if (!open) return;
                bool done = r == PhotoStore.Result.Done;
                saveButton.interactable = !done;
                saveText.text = done ? "저장했어요" : "휴대폰 앨범에 저장";
                resultTitle.text = done ? "앨범에 담아 두었어요!"
                    : r == PhotoStore.Result.NoPermission ? "사진 저장을 허용하면 담을 수 있어요."
                    : "저장하지 못했어요. 잠시 뒤에 다시 눌러 주세요.";
                if (done) AudioManager.Play(SfxId.Success);
            }));
        }

        private void Send()
        {
            if (busy || photo == null) return;
            if (!PhotoStore.Share(Jpg(), fileName))
                resultTitle.text = Application.isEditor ? "보내기는 휴대폰에서 열려요." : "보내기 창을 열지 못했어요.";
        }

        private void Again()
        {
            if (busy) return;
            Drop();
            result.SetActive(false);
            shooting.SetActive(true);
        }

        // ---------- 화면 맞추기 ----------

        private static readonly Vector3[] corners = new Vector3[4];

        // 긴 휴대폰에서는 고르게 벌리고, 짧은 화면에서는 사진 자리를 줄여요
        private void Lay()
        {
            Vector2 size = Safe.rect.size;
            if (size.y > 1f && (laid - size).sqrMagnitude > 0.5f)
            {
                laid = size;
                float k = Mathf.Clamp((size.y - 164f - 74f - ControlsHeight - 16f) / ViewHeight, 0.55f, 1f);
                float spare = Mathf.Max(0f, size.y - (164f + ViewHeight * k + 74f + ControlsHeight + 16f));
                float top = 164f + spare * 0.28f;
                view.sizeDelta = new Vector2(ViewWidth * k, ViewHeight * k);
                view.anchoredPosition = new Vector2(0f, -top);
                preview.localScale = Vector3.one * (ViewWidth * k / PhotoFrame.Width);
                TopRow(title, 26f + spare * 0.14f, 116f, 190f);
                TopRow(hintRect, top + ViewHeight * k + 8f + spare * 0.05f, 58f, 50f);
                controls.anchoredPosition = new Vector2(0f, -(top + ViewHeight * k + 74f + spare * 0.2f));
                Canvas.ForceUpdateCanvases();
            }
            // 사진 자리의 둘레를 종이로 덮어요. 카메라는 그 안에만 그려요
            Vector2 full = rootRect.rect.size, min = rootRect.InverseTransformPoint(WorldCorner(view, 0)), max = rootRect.InverseTransformPoint(WorldCorner(view, 2));
            min += full * 0.5f;
            max += full * 0.5f;
            Sheet(0, 0f, max.y, full.x, full.y);
            Sheet(1, 0f, 0f, full.x, min.y);
            Sheet(2, 0f, min.y, min.x, max.y);
            Sheet(3, max.x, min.y, full.x, max.y);
            if (!busy) FitCamera();
        }

        private static Vector3 WorldCorner(RectTransform r, int i)
        {
            r.GetWorldCorners(corners);
            return corners[i];
        }

        private void Sheet(int i, float x0, float y0, float x1, float y1)
        {
            sheets[i].anchoredPosition = new Vector2(x0, y0);
            sheets[i].sizeDelta = new Vector2(Mathf.Max(0f, x1 - x0), Mathf.Max(0f, y1 - y0));
        }

        private void FitCamera()
        {
            Vector3 a = WorldCorner(view, 0), b = WorldCorner(view, 2);
            Rect h = PhotoFrame.Hole(frame);
            float w = Mathf.Max(1, Screen.width), t = Mathf.Max(1, Screen.height);
            float x0 = Mathf.Lerp(a.x, b.x, h.xMin / PhotoFrame.Width), x1 = Mathf.Lerp(a.x, b.x, h.xMax / PhotoFrame.Width);
            float y0 = Mathf.Lerp(b.y, a.y, h.yMax / PhotoFrame.Height), y1 = Mathf.Lerp(b.y, a.y, h.yMin / PhotoFrame.Height);
            cam.rect = Rect.MinMaxRect(Mathf.Clamp01(x0 / w), Mathf.Clamp01(y0 / t), Mathf.Clamp01(x1 / w), Mathf.Clamp01(y1 / t));
        }

        // ---------- 화면 만들기 ----------

        protected override void Build(RectTransform canvas)
        {
            rootRect = NewRect("Photo", canvas);
            Fill(rootRect);
            root = rootRect.gameObject;

            for (int i = 0; i < sheets.Length; i++)
            {
                sheets[i] = NewRect("Sheet_" + i, rootRect);
                sheets[i].anchorMin = sheets[i].anchorMax = sheets[i].pivot = Vector2.zero;
                sheets[i].gameObject.AddComponent<Image>().color = Paper;
            }
            RectTransform safe = NewRect("Safe", rootRect);
            KeepSafe(safe);
            BuildShooting(safe);
            BuildResult();

            flash = NewRect("Flash", rootRect).gameObject.AddComponent<Image>();
            Fill(flash.rectTransform);
            flash.raycastTarget = false;
            BuildDarkroom();
            root.SetActive(false);
            TrackWindow(root, Back);
        }

        private void BuildShooting(RectTransform safe)
        {
            RectTransform s = NewRect("Shooting", safe);
            Fill(s);
            shooting = s.gameObject;

            Text name = MakeText("Title", s, 50, TextAnchor.MiddleCenter);
            name.text = "사진 찍기";
            title = name.rectTransform;
            Button x = MakeButton("Close", title, null, null, null, new Vector2(116f, 116f));
            x.GetComponent<Image>().sprite = closeSprite;
            RectTransform xr = x.GetComponent<RectTransform>();
            Anchor(xr, new Vector2(0f, 0.5f), new Vector2(-154f, 0f));
            x.onClick.AddListener(Close);

            // 사진 자리: 틀 미리보기와 손가락으로 미는 자리
            view = NewRect("View", s);
            view.anchorMin = view.anchorMax = view.pivot = new Vector2(0.5f, 1f);
            view.gameObject.AddComponent<Image>().color = Color.clear;
            PhotoPad pad = view.gameObject.AddComponent<PhotoPad>();
            pad.Dragged = Turn;
            pad.Scrolled = v => Zoom(Mathf.Pow(0.9f, Mathf.Clamp(v, -3f, 3f)));
            preview = NewRect("Frame", view);
            PhotoFrame.Put(preview, new Rect(0f, 0f, PhotoFrame.Width, PhotoFrame.Height));
            previewFrame = new PhotoFrame(preview, frames, Line);

            Text hint = MakeText("Hint", s, 31, TextAnchor.MiddleCenter);
            hint.text = "화면을 밀면 돌려 보고, 두 손가락으로 가까이 볼 수 있어요.";
            hint.color = TextSoft;
            hintRect = hint.rectTransform;
            FitText(hint, 24);

            controls = NewRect("Controls", s);
            controls.anchorMin = controls.anchorMax = controls.pivot = new Vector2(0.5f, 1f);
            controls.sizeDelta = new Vector2(ViewWidth, ControlsHeight);
            string[] poses = { "그냥 서기", "손 흔들기", "앉기" };
            for (int i = 0; i < 3; i++)
            {
                PhotoPose.Kind kind = (PhotoPose.Kind)i;
                poseBacks[i] = Choice(poses[i], i, () => SetPose(kind));
            }
            mongiBack = Choice("몽이와 함께", 3, ToggleMongi);
            mongiText = mongiBack.GetComponentInChildren<Text>();

            for (int i = 0; i < 4; i++)
            {
                int kind = i;
                Button b = MakeButton("Frame_" + i, controls, null, disabledSprite, null, new Vector2(146f, 230f));
                b.transition = Selectable.Transition.None;
                Anchor(b.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(i * 158f, -132f));
                b.onClick.AddListener(() => SetFrame(kind));
                frameBacks[i] = b.GetComponent<Image>();
                RectTransform pic = NewRect("Picture", b.transform);
                TopRow(pic, 18f, 140f, 20f);
                Image img = pic.gameObject.AddComponent<Image>();
                img.sprite = i < thumbs.Length ? thumbs[i] : null;
                img.preserveAspect = true;
                img.raycastTarget = false;
                Text t = MakeText("Name", b.transform, 30, TextAnchor.MiddleCenter);
                t.text = PhotoFrame.Names[i];
                Row(t.rectTransform, 20f, 46f, 8f);
                FitText(t, 22);
            }

            Button shutter = MakeButton("Shutter", controls, null, shutterSprite, null, new Vector2(232f, 232f));
            Image rim = shutter.GetComponent<Image>();
            rim.type = Image.Type.Simple;
            Anchor(shutter.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(-38f, -131f));
            shutter.onClick.AddListener(Shoot);
        }

        private Image Choice(string label, int index, UnityEngine.Events.UnityAction act)
        {
            Button b = MakeButton("Choice_" + index, controls, label, disabledSprite, null, new Vector2(231f, 104f));
            b.transition = Selectable.Transition.None;      // 단추 색은 "고른 것" 표시로 써요
            Anchor(b.GetComponent<RectTransform>(), new Vector2(0f, 1f), new Vector2(index * 243f, 0f));
            Text t = b.GetComponentInChildren<Text>();
            FontLook.Size(t, 34);
            t.rectTransform.offsetMin = new Vector2(12f, 8f);
            t.rectTransform.offsetMax = new Vector2(-12f, 0f);
            FitText(t, 24);
            b.onClick.AddListener(act);
            return b.GetComponent<Image>();
        }

        private void BuildResult()
        {
            RectTransform r = NewRect("Result", rootRect);
            Fill(r);
            result = r.gameObject;
            r.gameObject.AddComponent<Image>().color = new Color(0.16f, 0.13f, 0.08f);
            RectTransform far = NewRect("Behind", r);
            behind = far.gameObject.AddComponent<RawImage>();
            behind.raycastTarget = false;
            behindFit = far.gameObject.AddComponent<AspectRatioFitter>();
            behindFit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            RectTransform shade = NewRect("Shade", r);
            Fill(shade);
            shade.gameObject.AddComponent<Image>().color = new Color(0.16f, 0.13f, 0.08f, 0.66f);

            RectTransform s = NewRect("Safe", r);
            KeepSafe(s);
            const float bottom = 660f, top = 200f;
            resultTitle = MakeText("Title", s, 56, TextAnchor.MiddleCenter);
            resultTitle.color = Light;
            TopRow(resultTitle.rectTransform, 70f, 116f, 60f);
            FitText(resultTitle, 30);

            RectTransform room = NewRect("Room", s);
            Fill(room);
            room.offsetMin = new Vector2(100f, bottom);
            room.offsetMax = new Vector2(-100f, -top);
            RectTransform card = NewRect("Photo", room);
            AspectRatioFitter fit = card.gameObject.AddComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = (float)PhotoFrame.Width / PhotoFrame.Height;
            card.localRotation = Quaternion.Euler(0f, 0f, 2f);
            shown = card.gameObject.AddComponent<RawImage>();
            shown.raycastTarget = false;
            Shadow shadow = card.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
            shadow.effectDistance = new Vector2(10f, -14f);

            saveButton = MakeButton("Save", s, "휴대폰 앨범에 저장", buttonSprite, disabledSprite, new Vector2(860f, 144f));
            Anchor(saveButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 428f));
            saveButton.onClick.AddListener(Save);
            saveText = saveButton.GetComponentInChildren<Text>();
            FontLook.Size(saveText, 46);
            Button send = MakeButton("Send", s, "보내기", pillSprite, null, new Vector2(420f, 132f));
            Anchor(send.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(-220f, 270f));
            send.onClick.AddListener(Send);
            Button again = MakeButton("Again", s, "다시 찍기", pillSprite, null, new Vector2(420f, 132f));
            Anchor(again.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(220f, 270f));
            again.onClick.AddListener(Again);
            Button leave = MakeButton("Leave", s, "그만 찍기", disabledSprite, null, new Vector2(420f, 108f));
            Anchor(leave.GetComponent<RectTransform>(), new Vector2(0.5f, 0f), new Vector2(0f, 128f));
            FontLook.Size(leave.GetComponentInChildren<Text>(), 36);
            leave.onClick.AddListener(Close);
        }

        private Text Line(string name, Transform parent, int size)
        {
            Text t = MakeText(name, parent, size, TextAnchor.MiddleCenter);
            FitText(t, 24);
            return t;
        }

        // 사진과 틀을 합치는 종이. 정원에서 아주 먼 곳에 있고, 찍는 순간에만 켜요
        private void BuildDarkroom()
        {
            const float unit = 0.01f;
            darkroom = new GameObject("PhotoDarkroom");
            darkroom.transform.position = new Vector3(0f, -3000f, 0f);
            paperCam = new GameObject("PaperCamera").AddComponent<Camera>();
            paperCam.transform.SetParent(darkroom.transform, false);
            paperCam.transform.localPosition = new Vector3(0f, 0f, -5f);
            paperCam.orthographic = true;
            paperCam.orthographicSize = PhotoFrame.Height * unit * 0.5f;
            paperCam.nearClipPlane = 0.1f;
            paperCam.farClipPlane = 10f;
            paperCam.clearFlags = CameraClearFlags.SolidColor;
            paperCam.backgroundColor = Light;
            paperCam.cullingMask = 1 << PaperLayer;
            paperCam.allowMSAA = false;

            GameObject go = new GameObject("Paper", typeof(Canvas));
            go.transform.SetParent(darkroom.transform, false);
            Canvas canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = paperCam;
            RectTransform paper = go.GetComponent<RectTransform>();
            paper.sizeDelta = new Vector2(PhotoFrame.Width, PhotoFrame.Height);
            paper.localScale = Vector3.one * unit;
            paperPhoto = NewRect("Picture", paper).gameObject.AddComponent<RawImage>();
            paperFrame = new PhotoFrame(paper, frames, Line);
            foreach (Transform t in darkroom.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = PaperLayer;
            darkroom.SetActive(false);
        }
    }
}
