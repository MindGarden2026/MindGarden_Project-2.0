using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MindGarden
{
    // 앱 아이콘, 켤 때 처음 보이는 그림, 로딩 장면을 맞춰요. 장면 만들기 메뉴가 불러요.
    // 그림을 바꿀 때는 Assets/Art/App 의 파일을 같은 이름으로 덮어쓰고 메뉴를 다시 실행하세요.
    public static class AppLook
    {
        public const string LoadingPath = "Assets/Scenes/Loading.unity";
        private const string Art = "Assets/Art/App/";
        private const string ScenePaint = "Assets/Materials/Prototype/MG_BreathScene.mat";     // 숨 고르기 배경과 같은 셰이더 (풀 흔들림, 물안개)
        private const string FirstKey = "MindGarden.PlayFromLoading";
        private const string FirstMenu = "MindGarden/▶ 누르면 로딩 화면부터 시작";

        public static readonly string[] Needed =
        {
            Art + "MG_App_Icon.png", Art + "MG_App_Round.png", Art + "MG_App_Back.png", Art + "MG_App_Front.png", Art + "MG_App_Mono.png", Art + "MG_Splash.png",
            Art + "MG_Logo_Board.png", Art + "MG_Logo_Plain.png", Art + "MG_Load_Day.jpg", Art + "MG_Load_Night.jpg", Art + "MG_Load_Mask.png",
            Art + "MG_Load_Vine.png", Art + "MG_Load_Bloom.png", Art + "MG_Load_Petal.png", Art + "MG_Load_Glow.png", Art + "MG_Load_Shade.png",
        };

        // ---------- 아이콘과 첫 그림 ----------

        public static void Apply()
        {
            Texture2D icon = Plain(Art + "MG_App_Icon.png"), round = Plain(Art + "MG_App_Round.png");
            Texture2D back = Plain(Art + "MG_App_Back.png"), front = Plain(Art + "MG_App_Front.png"), mono = Plain(Art + "MG_App_Mono.png");
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);

            // 안드로이드: 휴대폰마다 모양이 달라서 배경과 앞그림을 따로 줘요. 셋째 장은 한 가지 색 테마 아이콘이에요
            NamedBuildTarget android = NamedBuildTarget.Android;
            foreach (PlatformIconKind kind in PlayerSettings.GetSupportedIconKinds(android))
            {
                PlatformIcon[] slots = PlayerSettings.GetPlatformIcons(android, kind);
                foreach (PlatformIcon s in slots)
                {
                    if (s.maxLayerCount >= 3) s.SetTextures(back, front, mono);
                    else if (s.maxLayerCount == 2) s.SetTextures(back, front);
                    else s.SetTextures(kind.ToString().Contains("Round") ? round : icon);
                }
                PlayerSettings.SetPlatformIcons(android, kind, slots);
            }

            // 켜자마자: Unity 로고 대신 크림색 바탕의 우리 로고
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.backgroundColor = new Color(1f, 0.965f, 0.89f);
            SerializedObject settings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            SerializedProperty first = settings.FindProperty("androidSplashScreen"), scale = settings.FindProperty("AndroidSplashScreenScale");
            if (first != null) first.objectReferenceValue = Plain(Art + "MG_Splash.png");
            if (scale != null) scale.intValue = 1;      // 화면에 맞춰 크기만 줄이거나 늘려요
            settings.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Texture2D Plain(string path, TextureImporterCompression pack = TextureImporterCompression.Uncompressed, bool color = true)
        {
            TextureImporter t = AssetImporter.GetAtPath(path) as TextureImporter;
            if (t != null && (t.mipmapEnabled || t.textureCompression != pack || t.sRGBTexture != color || t.maxTextureSize < 2560 && pack != TextureImporterCompression.Uncompressed || t.npotScale != TextureImporterNPOTScale.None))
            {
                t.mipmapEnabled = false;
                t.alphaIsTransparency = true;
                t.npotScale = TextureImporterNPOTScale.None;
                t.wrapMode = TextureWrapMode.Clamp;
                t.textureCompression = pack;
                t.sRGBTexture = color;
                if (pack != TextureImporterCompression.Uncompressed) t.maxTextureSize = 4096;       // 세로가 2160이라 2048보다 커요
                t.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Sprite Picture(string path, float border = 0f)
        {
            TextureImporter t = AssetImporter.GetAtPath(path) as TextureImporter;
            Vector4 b = Vector4.one * border;
            if (t != null && (t.textureType != TextureImporterType.Sprite || t.spriteImportMode != SpriteImportMode.Single || t.spriteBorder != b))
            {
                t.textureType = TextureImporterType.Sprite;
                t.spriteImportMode = SpriteImportMode.Single;
                t.alphaIsTransparency = true;
                t.mipmapEnabled = false;
                t.spriteBorder = b;
                t.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        public static Sprite BoardLogo { get { return Picture(Art + "MG_Logo_Board.png"); } }

        // ---------- 로딩 장면 ----------

        /// <summary>로딩 장면을 새로 만들고, 빌드에서 로딩 → 정원 순서로 열리게 해요. 지금 열린 장면은 그대로 둬요.</summary>
        public static void MakeLoadingScene(Font font, string gardenPath)
        {
            Scene before = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene);

            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(1f, 0.965f, 0.89f);
            cam.cullingMask = 0;
            camGo.AddComponent<AudioListener>();

            LoadingScreen screen = new GameObject("LoadingScreen").AddComponent<LoadingScreen>();
            SerializedObject so = new SerializedObject(screen);
            so.FindProperty("nextScene").stringValue = System.IO.Path.GetFileNameWithoutExtension(gardenPath);
            so.FindProperty("font").objectReferenceValue = font;
            so.FindProperty("day").objectReferenceValue = Plain(Art + "MG_Load_Day.jpg", TextureImporterCompression.CompressedHQ);
            so.FindProperty("night").objectReferenceValue = Plain(Art + "MG_Load_Night.jpg", TextureImporterCompression.CompressedHQ);
            so.FindProperty("mask").objectReferenceValue = Plain(Art + "MG_Load_Mask.png", TextureImporterCompression.CompressedHQ, false);
            so.FindProperty("feet").floatValue = 0.243f;
            so.FindProperty("sceneMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(ScenePaint);
            so.FindProperty("blooms").objectReferenceValue = Plain(Art + "MG_Load_Bloom.png");
            so.FindProperty("petal").objectReferenceValue = Plain(Art + "MG_Load_Petal.png");
            so.FindProperty("glow").objectReferenceValue = Plain(Art + "MG_Load_Glow.png");
            so.FindProperty("shade").objectReferenceValue = Plain(Art + "MG_Load_Shade.png");
            so.FindProperty("logo").objectReferenceValue = Picture(Art + "MG_Logo_Plain.png");
            so.FindProperty("vine").objectReferenceValue = Picture(Art + "MG_Load_Vine.png");
            so.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.SaveScene(scene, LoadingPath);
            SceneManager.SetActiveScene(before);
            EditorSceneManager.CloseScene(scene, true);

            // 쓰지 않는 SampleScene은 빌드 목록에서 빼요 (파일은 그대로 있어요)
            List<EditorBuildSettingsScene> list = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(LoadingPath, true), new EditorBuildSettingsScene(gardenPath, true) };
            list.AddRange(EditorBuildSettings.scenes.Where(s => s.path != LoadingPath && s.path != gardenPath && !s.path.EndsWith("SampleScene.unity")));
            EditorBuildSettings.scenes = list.ToArray();
            SetFirst();
        }

        // ---------- ▶를 누르면 로딩 화면부터 ----------

        [InitializeOnLoadMethod]
        private static void Watch()
        {
            EditorApplication.delayCall += SetFirst;
            EditorSceneManager.activeSceneChangedInEditMode += (a, b) => SetFirst();
        }

        // 정원 장면을 열어 두었을 때만 로딩 장면부터 시작해요. 다른 장면은 그 장면 그대로 실행돼요
        private static void SetFirst()
        {
            bool garden = SceneManager.GetActiveScene().name == "Prototype_Garden";
            EditorSceneManager.playModeStartScene = garden && EditorPrefs.GetBool(FirstKey, true) ? AssetDatabase.LoadAssetAtPath<SceneAsset>(LoadingPath) : null;
        }

        [MenuItem(FirstMenu, false, 50)]
        private static void Toggle()
        {
            EditorPrefs.SetBool(FirstKey, !EditorPrefs.GetBool(FirstKey, true));
            SetFirst();
        }

        [MenuItem(FirstMenu, true)]
        private static bool ToggleCheck()
        {
            Menu.SetChecked(FirstMenu, EditorPrefs.GetBool(FirstKey, true));
            return true;
        }
    }
}
