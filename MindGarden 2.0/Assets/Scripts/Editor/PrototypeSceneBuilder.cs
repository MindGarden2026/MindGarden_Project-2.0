using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace MindGarden.EditorTools
{
    // 메뉴 [MindGarden → 1단계 시험판 장면 만들기]
    // 누르면 아래를 자동으로 만들어요. (손으로 배치할 필요 없음)
    //  - 장면 Assets/Scenes/Prototype_Garden.unity
    //  - 8x8m 정원 섬, 바람에 흔들리는 풀밭과 꽃 4색, 나무·바위 (임시 도형)
    //  - 내 캐릭터(임시: 빨간 상의 + 밀짚모자), 몽이(임시: 갈색 + 크림색 배)
    //  - 세로 카메라, 햇빛·하늘색·안개, 바람, 시험용 화면 표시
    //  - 화면 방향을 세로(Portrait)로 고정하고 빌드 장면 목록 맨 앞에 넣어요.
    // 다시 누르면 장면을 새로 만들어요 (머티리얼 색은 유지).
    public static class PrototypeSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/Prototype_Garden.unity";
        private const string MatFolder = "Assets/Materials/Prototype";

        [MenuItem("MindGarden/1단계 시험판 장면 만들기")]
        public static void Build()
        {
            Shader grassShader = Shader.Find("MindGarden/Grass");
            Shader litShader = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (grassShader == null || litShader == null)
            {
                EditorUtility.DisplayDialog("마음 정원", "셰이더를 찾지 못했어요.\nConsole에 빨간 오류가 없는지 먼저 확인해 주세요.", "확인");
                return;
            }

            if (System.IO.File.Exists(ScenePath) &&
                !EditorUtility.DisplayDialog("마음 정원", "Prototype_Garden 장면이 이미 있어요.\n새로 만들까요? (장면 안에서 바꾼 배치는 사라져요)", "새로 만들기", "취소"))
                return;

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EnsureFolder("Assets", "Scenes");
            EnsureFolder("Assets", "Materials");
            EnsureFolder("Assets/Materials", "Prototype");

            // ---------- 머티리얼 ----------
            Material grass = GrassMat("MG_Grass", grassShader, "#8DC452", "#CFE58A", 0.45f);
            Material fWhite = GrassMat("MG_Flower_White", grassShader, "#7DB64A", "#F7F6EC", 0f);
            Material fPink = GrassMat("MG_Flower_Pink", grassShader, "#7DB64A", "#F2B3C6", 0f);
            Material fYellow = GrassMat("MG_Flower_Yellow", grassShader, "#7DB64A", "#F3D667", 0f);
            Material fBlue = GrassMat("MG_Flower_Blue", grassShader, "#7DB64A", "#8FBCE3", 0f);

            Material groundTop = LitMat("MG_GroundTop", litShader, GroundHex);
            Material dirt = LitMat("MG_Dirt", litShader, "#8C6B4B");
            Material shirt = LitMat("MG_Player_Shirt", litShader, "#D9574A");
            Material skin = LitMat("MG_Player_Skin", litShader, "#F1D3B8");
            Material straw = LitMat("MG_Player_Hat", litShader, "#E6C46B");
            Material fur = LitMat("MG_Mongi_Fur", litShader, "#8B7B6F");
            Material belly = LitMat("MG_Mongi_Belly", litShader, "#EAD8BE");
            Material nose = LitMat("MG_Mongi_Nose", litShader, "#E9A3A3");
            Material trunk = LitMat("MG_Tree_Trunk", litShader, "#7A5A3E");
            Material leaves = LitMat("MG_Tree_Leaves", litShader, "#4F8F3A");
            Material rock = LitMat("MG_Rock", litShader, "#A8A39A");
            Material marker = LitMat("MG_TapMarker", litShader, "#FFFFFF");

            // ---------- 장면 ----------
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex("#C3E5F2");
            RenderSettings.ambientEquatorColor = Hex("#D2E8B8");
            RenderSettings.ambientGroundColor = Hex("#8AAE6C");
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Hex("#D8EEF2");
            RenderSettings.fogStartDistance = 20f;
            RenderSettings.fogEndDistance = 45f;

            // 햇빛
            GameObject sunGo = new GameObject("Sun");
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = Hex("#FFF4DE");
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.35f;   // 그림자를 옅게: 부드러운 느낌
            sunGo.transform.rotation = Quaternion.Euler(55f, -30f, 0f);

            // 카메라
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Hex("#7EC6EA");
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 80f;
            camGo.AddComponent<AudioListener>();

            // 정원 섬
            GameObject island = GameObject.CreatePrimitive(PrimitiveType.Cube);
            island.name = "Island";
            island.transform.position = new Vector3(0f, -0.5f, 0f);
            island.transform.localScale = new Vector3(8f, 1f, 8f);
            island.GetComponent<Renderer>().sharedMaterial = dirt;   // BoxCollider는 남겨요 (땅 누르기용)

            GameObject top = GameObject.CreatePrimitive(PrimitiveType.Plane);
            top.name = "GroundTop";
            Object.DestroyImmediate(top.GetComponent<Collider>());
            top.transform.SetParent(island.transform, false);
            top.transform.localPosition = new Vector3(0f, 0.501f, 0f);
            top.transform.localScale = new Vector3(0.1f, 1f, 0.1f);   // 섬 크기(8m)에 맞춘 10m 평면
            top.GetComponent<Renderer>().sharedMaterial = groundTop;

            // 풀밭과 꽃
            GameObject plants = new GameObject("Plants");
            // 풀: 짧고 넓적하게, 빽빽하게 (한 올씩 보이지 않고 덩어리로 보이게)
            Field(plants.transform, "GrassField", GrassField.Shape.Blade, grass, 200f, new Vector2(0.2f, 0.38f), new Vector2(1.2f, 1.8f), 0f, 1);
            // 꽃: 흰 꽃을 주로, 파란 꽃은 무리 지어, 노랑·분홍은 드물게
            Field(plants.transform, "Flowers_White", GrassField.Shape.Flower, fWhite, 6f, new Vector2(0.24f, 0.36f), new Vector2(0.8f, 1.1f), 0.55f, 11);
            Field(plants.transform, "Flowers_Blue", GrassField.Shape.Flower, fBlue, 3f, new Vector2(0.24f, 0.34f), new Vector2(0.8f, 1.1f), 0.72f, 51);
            Field(plants.transform, "Flowers_Yellow", GrassField.Shape.Flower, fYellow, 0.8f, new Vector2(0.26f, 0.38f), new Vector2(0.8f, 1.1f), 0.6f, 37);
            Field(plants.transform, "Flowers_Pink", GrassField.Shape.Flower, fPink, 0.5f, new Vector2(0.26f, 0.38f), new Vector2(0.8f, 1.1f), 0.6f, 23);

            // 나무·바위 (임시)
            GameObject props = new GameObject("Props");
            GameObject tree = new GameObject("Tree");
            tree.transform.SetParent(props.transform, false);
            tree.transform.position = new Vector3(2.6f, 0f, 2.5f);
            Part(tree.transform, PrimitiveType.Cylinder, trunk, new Vector3(0f, 0.9f, 0f), new Vector3(0.35f, 0.9f, 0.35f), "Trunk");
            Part(tree.transform, PrimitiveType.Sphere, leaves, new Vector3(0f, 2.3f, 0f), new Vector3(2.0f, 1.6f, 2.0f), "Leaves");
            Part(props.transform, PrimitiveType.Sphere, rock, new Vector3(-2.8f, 0.15f, 1.6f), new Vector3(0.7f, 0.45f, 0.6f), "Rock_1");
            Part(props.transform, PrimitiveType.Sphere, rock, new Vector3(-2.3f, 0.1f, 2.3f), new Vector3(0.4f, 0.3f, 0.45f), "Rock_2");
            Part(props.transform, PrimitiveType.Sphere, rock, new Vector3(2.9f, 0.12f, -2.7f), new Vector3(0.55f, 0.35f, 0.5f), "Rock_3");

            // 내 캐릭터 (임시: 일반 비율, 키 약 1.6m)
            GameObject player = new GameObject("Player");
            player.transform.position = new Vector3(0f, 0f, -0.5f);
            Transform pv = new GameObject("Visual").transform;
            pv.SetParent(player.transform, false);
            Part(pv, PrimitiveType.Capsule, shirt, new Vector3(0f, 0.62f, 0f), new Vector3(0.42f, 0.62f, 0.34f), "Body");
            Part(pv, PrimitiveType.Sphere, skin, new Vector3(0f, 1.38f, 0f), new Vector3(0.3f, 0.32f, 0.3f), "Head");
            Part(pv, PrimitiveType.Sphere, skin, new Vector3(0f, 1.37f, 0.15f), new Vector3(0.05f, 0.05f, 0.05f), "Nose (앞쪽 표시)");
            Part(pv, PrimitiveType.Cylinder, straw, new Vector3(0f, 1.52f, 0f), new Vector3(0.62f, 0.015f, 0.62f), "Hat_Brim");
            Part(pv, PrimitiveType.Cylinder, straw, new Vector3(0f, 1.6f, 0f), new Vector3(0.3f, 0.08f, 0.3f), "Hat_Crown");

            GameObject markerGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            markerGo.name = "TapMarker";
            Object.DestroyImmediate(markerGo.GetComponent<Collider>());
            markerGo.transform.localScale = new Vector3(0.35f, 0.004f, 0.35f);
            markerGo.GetComponent<Renderer>().sharedMaterial = marker;
            markerGo.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            PlayerMover3D mover = player.AddComponent<PlayerMover3D>();
            Set(mover, "cam", cam);
            Set(mover, "visualRoot", pv);
            Set(mover, "tapMarker", markerGo.transform);

            // 몽이 (임시: 높이 약 0.5m)
            GameObject mongi = new GameObject("Mongi");
            mongi.transform.position = new Vector3(0.6f, 0f, -1.5f);
            Transform mv = new GameObject("Visual").transform;
            mv.SetParent(mongi.transform, false);
            Part(mv, PrimitiveType.Sphere, fur, new Vector3(0f, 0.25f, 0f), new Vector3(0.42f, 0.5f, 0.4f), "Body");
            Part(mv, PrimitiveType.Sphere, belly, new Vector3(0f, 0.22f, 0.15f), new Vector3(0.3f, 0.34f, 0.12f), "Belly");
            Part(mv, PrimitiveType.Sphere, nose, new Vector3(0f, 0.36f, 0.19f), new Vector3(0.07f, 0.06f, 0.06f), "Nose");

            CompanionFollower follower = mongi.AddComponent<CompanionFollower>();
            Set(follower, "target", player.transform);
            Set(follower, "targetMover", mover);
            Set(follower, "visualRoot", mv);

            // 카메라 리그
            GameObject rigGo = new GameObject("CameraRig");
            PortraitCameraRig rig = rigGo.AddComponent<PortraitCameraRig>();
            Set(rig, "cam", cam);
            Set(rig, "target", player.transform);

            // 바람 + 시험용 표시
            GameObject world = new GameObject("World");
            WindController wind = world.AddComponent<WindController>();
            Set(wind, "player", player.transform);
            Set(wind, "companion", mongi.transform);
            world.AddComponent<DevOverlay>();

            // ---------- 저장·설정 ----------
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneFirstInBuild(ScenePath);
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            ApplyRenderQuality();
            AssetDatabase.SaveAssets();

            Selection.activeGameObject = player;
            EditorUtility.DisplayDialog("마음 정원",
                "1단계 시험판 장면을 만들었어요.\n\n" +
                "Game 창 위쪽 해상도를 세로(예: 1080x1920)로 바꾼 뒤 ▶(Play)를 눌러 보세요.\n" +
                "· 땅 클릭: 걷기\n· 길게 누르기: 뛰기\n· 마우스 휠: 확대·축소", "확인");
        }

        // ---------- 도우미 ----------

        private static void Field(Transform parent, string name, GrassField.Shape shape, Material mat, float density,
                                  Vector2 height, Vector2 width, float clumping, int seed)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            GrassField f = go.AddComponent<GrassField>();
            SerializedObject so = new SerializedObject(f);
            so.FindProperty("shape").enumValueIndex = (int)shape;
            so.FindProperty("material").objectReferenceValue = mat;
            so.FindProperty("areaSize").vector2Value = new Vector2(7.8f, 7.8f);
            so.FindProperty("densityPerSquareMeter").floatValue = density;
            so.FindProperty("heightRange").vector2Value = height;
            so.FindProperty("widthRange").vector2Value = width;
            so.FindProperty("clumping").floatValue = clumping;
            so.FindProperty("seed").intValue = seed;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject Part(Transform parent, PrimitiveType type, Material mat, Vector3 localPos, Vector3 localScale, string name)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());   // 땅 누르기를 가리지 않게
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static void Set(Object target, string field, Object value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field);
            if (p == null) { Debug.LogWarning("[마음 정원] 칸을 찾지 못했어요: " + target.GetType().Name + "." + field); return; }
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // 땅 색 = 풀 뿌리 색 (풀 사이로 땅이 비쳐도 튀지 않게)
        private const string GroundHex = "#70A640";

        // 장면을 만들 때마다 기본 색으로 다시 맞춰요. (직접 바꾼 색을 지키려면 이 메뉴를 다시 누르지 마세요)
        private static Material GrassMat(string name, Shader shader, string baseHex, string tipHex, float patchAmount)
        {
            Material m = LoadOrCreate(name, shader, out bool created);
            if (m.shader != shader) m.shader = shader;
            m.SetColor("_GroundColor", Hex(GroundHex));
            m.SetColor("_BaseColor", Hex(baseHex));
            m.SetColor("_TipColor", Hex(tipHex));
            m.SetColor("_PatchColor", Hex("#E3EE9C"));
            m.SetFloat("_PatchAmount", patchAmount);
            m.SetFloat("_Variation", patchAmount > 0f ? 0.06f : 0.03f);
            m.SetColor("_ShadowTint", Hex("#9EC7BD"));
            m.SetFloat("_Softness", 0.6f);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material LitMat(string name, Shader shader, string hex)
        {
            Material m = LoadOrCreate(name, shader, out bool created);
            m.SetColor("_BaseColor", Hex(hex));
            EditorUtility.SetDirty(m);
            return m;
        }

        // 계단 현상(풀 가장자리가 지글지글한 것) 줄이기
        //  - 모바일: 렌더 배율 1.0, MSAA 2배 (1.0에서 정한 값)  /  PC(에디터): MSAA 4배
        private static void ApplyRenderQuality()
        {
            for (int i = 0; i < QualitySettings.count; i++)
            {
                UniversalRenderPipelineAsset urp = QualitySettings.GetRenderPipelineAssetAt(i) as UniversalRenderPipelineAsset;
                if (urp == null) continue;
                bool mobile = urp.name.Contains("Mobile");
                urp.renderScale = 1f;
                urp.msaaSampleCount = mobile ? 2 : 4;
                EditorUtility.SetDirty(urp);
            }
        }

        private static Material LoadOrCreate(string name, Shader shader, out bool created)
        {
            string path = MatFolder + "/" + name + ".mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            created = m == null;
            if (created)
            {
                m = new Material(shader);
                AssetDatabase.CreateAsset(m, path);
            }
            return m;
        }

        private static void AddSceneFirstInBuild(string path)
        {
            List<EditorBuildSettingsScene> list = new List<EditorBuildSettingsScene>();
            list.Add(new EditorBuildSettingsScene(path, true));
            foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
                if (s.path != path) list.Add(s);
            EditorBuildSettings.scenes = list.ToArray();
        }

        private static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
        }

        private static Color Hex(string hex)
        {
            Color c;
            return ColorUtility.TryParseHtmlString(hex, out c) ? c : Color.magenta;
        }
    }
}
