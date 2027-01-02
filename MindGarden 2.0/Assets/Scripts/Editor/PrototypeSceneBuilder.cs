using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace MindGarden.EditorTools
{
    // 메뉴 [MindGarden → 1단계 시험판 장면 만들기]
    // Astra의 16m 정원 시험 장면(Assets/MG_Daylight)과 우리 기능을 합쳐요.
    //  - Astra에서 가져오는 것: 16m 섬과 땅 색, 그린 하늘(구름), 나무 그늘 지도, 나무·바위·돌길·벤치 배치, 햇빛 방향과 색
    //  - 우리 쪽: 바람에 흔들리는 풀밭(Astra 풀잎·꽃 메시를 GPU 인스턴싱), 움직이는 내 캐릭터·몽이(애니메이션),
    //            탭 이동, 세로 카메라, 바람, 시험용 표시
    //  - 풀밭은 4m 칸으로 나눠서, 화면 밖 칸은 그리지 않아요 (폰 성능)
    //  - Astra 원본 장면(MG16_Daylight.unity)은 건드리지 않아요.
    //  - 식물: Assets/Art/Garden/Plants 모델로 단계별 프리팹과 Assets/Data/Plants 식물 파일을 만들고 연결해요.
    //         (식물 파일이 이미 있으면 시간·가격은 건드리지 않아요)
    //  - 밭 놓기: [정원 가꾸기] 버튼, 밭 프리팹, 풀이 나지 않는 자리(돌길·바위·벤치·밭)
    // 다시 누르면 장면을 새로 만들어요. (놓은 밭은 저장 파일에 있어서 사라지지 않아요)
    public static class PrototypeSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/Prototype_Garden.unity";
        private const string MatFolder = "Assets/Materials/Prototype";
        private const string Art = "Assets/Art/";
        private const string Day = "Assets/MG_Daylight/";
        // 밭 모양: MG_Plot_Wood(나무 틀) · MG_Plot_Stone(돌 테두리) · MG_Plot_Mound(흙 둔덕) 중 하나.
        // 바꾸면 메뉴를 다시 눌러 주세요.
        private const string PlotModel = "MG_Plot_Wood";
        private const string GardenArt = "Assets/Art/Garden/";
        private const string PlantArt = GardenArt + "Plants/";
        private const string PlantDataFolder = "Assets/Data/Plants";
        private const string FontPath = "Assets/Fonts/NotoSansKR-Regular.ttf";
        private const string NumberFontPath = "Assets/Fonts/MG_Number.ttf";       // [도움받을 곳]의 전화번호 (주아에서 숫자만)
        // 화면 글꼴. 다시 나눠 줄 수 없는 글꼴이라 GitHub에는 올리지 않아요. 파일이 없으면 위의 Noto Sans로 만들어요
        private const string HandFontPath = "Assets/Fonts/Ownglyph_ParkDaHyun.ttf";
        private static Font MainFont
        {
            get
            {
                Font hand = AssetDatabase.LoadAssetAtPath<Font>(HandFontPath);
                if (hand == null) Debug.LogWarning("[몽이네 정원] 온글잎 박다현체가 없어서 Noto Sans로 만들어요: " + HandFontPath);
                return hand != null ? hand : AssetDatabase.LoadAssetAtPath<Font>(FontPath);
            }
        }
        private const string UiKit = "Assets/Art/UI/MG_UI_Kit.png";
        private const string AstraScene = Day + "MG16_Daylight.unity";

        // ---------- Astra 색 기준표 (MG_ColorKey.png) ----------
        private const string GrassRoot = "#70A640", GrassMid = "#8CC44D", GrassTip = "#CFE68A", SunPatch = "#E3ED9C";
        private const string ShadowTint = "#9EC7BD";

        // 16m 섬: 평평한 부분 반지름 8m
        // 내 캐릭터 (키 77cm 꼬마). 걷기·뛰기 동작은 MG_Char_Player.fbx의 것을 새 몸에 맞춰 써요
        private const string Kid = "Assets/Art/Characters/MG_Char_Kid";
        private const string KidArt = "Assets/Art/Characters/Kid/";     // 옷·피부·머리 색 그림과 아이콘
        private const float KidWalk = 1.1f;
        private const float KidRun = 2.6f;

        private const string HomeArt = "Assets/Art/Home/";
        private const string PetArt = "Assets/Art/Pets/";
        private const string AudioArt = "Assets/Audio/";
        private const string WalkArt = "Assets/Art/Walk/";
        private const string DreamArt = "Assets/Art/Dream/";
        private const string CatchArt = DreamArt + "Catch/";
        private const string MongiWearArt = "Assets/Art/Characters/MongiWear/";
        private const string LetterArt = "Assets/Art/UI/Letter/";
        private const string PhotoArt = "Assets/Art/UI/Photo/";
        private const float HomeYaw = 180f;     // Unity가 이 모델들을 읽을 때 반 바퀴 돌려 놓아서, 문이 앞을 보게 다시 돌려요
        private const float GrassRadius = 7.7f;
        private const float WalkRadius = 7.2f;
        private const float Tile = 4f;
        private static readonly Vector3 BenchSize = new Vector3(0.62f, 0.61f, 0.74f);     // 키 77cm인 캐릭터가 앉는 크기. 앉는 자리는 WalkRest의 GardenSeats

        // Astra 장면에서 그대로 옮겨 오는 고정 배치 (이름은 Astra 장면의 오브젝트 이름)
        private static readonly string[] AstraStatics = { "Island_16m", "Canopy", "Moss_and_path", "Bench" };

        [MenuItem("MindGarden/1단계 시험판 장면 만들기")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("마음 정원", "지금은 ▶(Play) 중이라 장면을 만들 수 없어요.\n▶를 눌러 끈 다음 다시 해 주세요.", "확인");
                return;
            }

            Shader grassShader = Shader.Find("MindGarden/Grass");
            Shader litShader = Shader.Find("Universal Render Pipeline/Simple Lit");
            Shader dayShader = Shader.Find("MindGarden/Daylight/Meadow");
            Shader cellShader = Shader.Find("MindGarden/CellOverlay");
            Shader plantShader = Shader.Find("MindGarden/Plant");
            Shader skyShader = Shader.Find("MindGarden/DaySky");
            Shader glowShader = Shader.Find("MindGarden/Glow");
            Shader weatherShader = Shader.Find("MindGarden/Weather");
            if (grassShader == null || litShader == null || dayShader == null || cellShader == null || plantShader == null || skyShader == null || glowShader == null || weatherShader == null)
            {
                EditorUtility.DisplayDialog("마음 정원", "셰이더를 찾지 못했어요.\nConsole에 빨간 오류가 없는지 먼저 확인해 주세요.", "확인");
                return;
            }

            string[] needed =
            {
                "Assets/MG_Daylight/MG16_Daylight.unity", Day + "Sky.mat", Day + "MG_GroundLight.png",
                Day + "Char_PlayerMat.mat", Day + "Pet_MongiMat.mat",
                Art + "Characters/MG_Char_Player.fbx", Kid + ".fbx", KidArt + "MG_Kid_Cloth.png", KidArt + "MG_Kid_Skin_1.png", KidArt + "MG_Kid_Hair_1.png", KidArt + "Icons/MG_Icon_Kid_Top_Coat.png", Art + "Characters/MG_Pet_Mongi.fbx",
                Art + "Flora/MG_Grass_Blade_01.fbx", Art + "Flora/MG_Grass_Blade_02.fbx", Art + "Flora/MG_Grass_Blade_03.fbx",
                Art + "Flora/MG_Flower_White.fbx", Art + "Flora/MG_Flower_Blue.fbx", Art + "Flora/MG_Flower_Yellow.fbx", Art + "Flora/MG_Flower_Pink.fbx",
                Art + "Flora/MG_Flowers.mat",
                GardenArt + PlotModel + ".fbx", GardenArt + "MG_Plot.png", FontPath, NumberFontPath, UiKit, "Assets/Art/UI/Hud/MG_Hud_Bar.png", "Assets/Art/UI/Hud/MG_Hud_Garden.png", "Assets/Art/UI/Hud/MG_Hud_Photo.png", PhotoArt + "MG_Photo_Instant.png", PhotoArt + "MG_Photo_Flower.png", PhotoArt + "MG_Photo_Mongi.png", PhotoArt + "MG_Photo_Thumb_Plain.png",
                PlantArt + "MG_Plants.png", PlantArt + "MG_Plants_Flowers.png", PlantArt + "MG_Plants_Crops.png", PlantArt + "MG_Plants_Trees.png",
                PlantArt + "MG_Plants_Rare.png", PlantArt + "MG_Plants_Flowers_Rare.png", PlantArt + "MG_Plants_Crops_Rare.png", "Assets/Art/UI/Rare/MG_Rare_Rays.png", "Assets/Art/UI/Wish/MG_Wish_Bubble.png", "Assets/Art/UI/Diary/MG_Paper_line.png", "Assets/Art/UI/Diary/MG_Diary_Shadow.png", "Assets/Art/UI/Diary/MG_Diary_Wide.png", "Assets/Art/UI/Diary/MG_Diary_Find.png", "Assets/Art/UI/Diary/MG_Diary_Ink.png", "Assets/Art/UI/Diary/MG_Memo_yellow.png", "Assets/Art/UI/Mood/MG_Mood_Note.png", AudioArt + "Sfx/sfx_rare_open.wav",
                GardenArt + "MG_WateringCan.fbx", GardenArt + "MG_WateringCan.png", GardenArt + "MG_Icon_Sunshine.png",
                HomeArt + "MG_House.fbx", HomeArt + "MG_House.png", HomeArt + "MG_Room.fbx", HomeArt + "MG_Room.png",
                HomeArt + "MG_Room_Bed.fbx", HomeArt + "MG_Room_Nightstand.fbx", HomeArt + "MG_Room_Lamp.fbx", HomeArt + "MG_Room_Rug.fbx", HomeArt + "MG_Room_Basics.png",
                HomeArt + "MG_Room_Plant.fbx", HomeArt + "MG_Room_CoffeeTable.fbx", HomeArt + "MG_Room_Armchair.fbx",
                HomeArt + "MG_Room_Dresser.fbx", HomeArt + "MG_Room_Sofa.fbx", HomeArt + "MG_Room_Bookcase.fbx", HomeArt + "MG_Room_More.png",
                HomeArt + "MG_Room_PetBed.fbx", HomeArt + "MG_Room_PetCushion.fbx", HomeArt + "MG_Room_PetBall.fbx",
                PetArt + "MG_Pet_Cat.fbx", PetArt + "MG_Pet_Dog.fbx", PetArt + "MG_Pet_Rabbit.fbx", PetArt + "MG_Pet_Duck.fbx", PetArt + "MG_Pet_Hedgehog.fbx", PetArt + "MG_Pet_Squirrel.fbx", PetArt + "MG_Pet_Bluebird.fbx", PetArt + "MG_Pet_Frog.fbx", PetArt + "MG_Pet_Fox.fbx", PetArt + "MG_Pet_Fox_1.png", PetArt + "Icons/MG_Icon_Pet_Fox_1.png",
                GardenArt + "Memory/MG_MemoryTree.bytes", GardenArt + "Memory/MG_MemoryTree.png", GardenArt + "Memory/MG_MemorySign.fbx", PetArt + "Icons/MG_Pet_Heart.png", PetArt + "Icons/MG_Pet_Bowl.png",
                GardenArt + "Butterflies/MG_Butterfly.png", GardenArt + "Butterflies/MG_Butterfly_1.fbx",
                MongiWearArt + "MG_Mongi_Wear.fbx", MongiWearArt + "MG_Mongi_Wear.png", MongiWearArt + "Icons/MG_Icon_Mongi_Hat_Straw.png", MongiWearArt + "Icons/MG_Icon_Mongi_Neck_Scarf.png",
                LetterArt + "MG_Letter_Env_1.png", LetterArt + "MG_Letter_Env_4.png",
                DreamArt + "MG_Party.png", DreamArt + "MG_Party_Table.fbx", DreamArt + "MG_Party_Three.fbx", DreamArt + "MG_Party_Birth.fbx", DreamArt + "MG_Party_Flame.fbx", DreamArt + "MG_Small_1.png", DreamArt + "MG_Small_15.png", DreamArt + "MG_Birth_Cake.png", DreamArt + "MG_Party_Draw.png",
                DreamArt + "MG_Pier.png", DreamArt + "MG_Pier_0.fbx", DreamArt + "MG_Pier_1.fbx", DreamArt + "MG_Pier_Base.fbx", DreamArt + "MG_Pier_2.fbx", DreamArt + "MG_Pier_3.fbx", DreamArt + "MG_Pier_Boat.fbx", DreamArt + "MG_Dream_Pier.png", DreamArt + "MG_Dream_Pier_1.png", WalkArt + "MG_Walk_Mark_Pier.png", WalkArt + "MG_Walk_Mark_PierSign.png",
                DreamArt + "MG_Diner.png", DreamArt + "MG_Diner_0.fbx", DreamArt + "MG_Diner_1.fbx", DreamArt + "MG_Diner_Base.fbx", DreamArt + "MG_Diner_2.fbx", DreamArt + "MG_Diner_3.fbx", DreamArt + "MG_Meal.fbx", DreamArt + "MG_Meal.png", DreamArt + "MG_Meal_1.png", DreamArt + "MG_Meal_16.png", DreamArt + "MG_Dream_Diner.png", DreamArt + "MG_Dream_Diner_1.png", WalkArt + "MG_Walk_Mark_Diner.png", WalkArt + "MG_Walk_Mark_DinerSign.png", AudioArt + "Sfx/sfx_sizzle.wav", AudioArt + "Sfx/sfx_simmer.wav",
                DreamArt + "MG_Sea.png", DreamArt + "MG_Sea_Sail.fbx", DreamArt + "MG_Sea_Umbrella.fbx", DreamArt + "MG_Sea_Gull.fbx", DreamArt + "MG_Sea_WingL.fbx", DreamArt + "MG_Sea_WingR.fbx", DreamArt + "MG_Sea_Dolphin.fbx", DreamArt + "MG_Sea_WhaleBack.fbx", DreamArt + "MG_Sea_WhaleTail.fbx", DreamArt + "MG_Sea_Island.fbx",
                CatchArt + "MG_Catch.fbx", CatchArt + "MG_Catch.png", CatchArt + "MG_Catch_Rod.png", CatchArt + "MG_Catch_Book.png", CatchArt + "MG_Catch_Ruler.png", CatchArt + "MG_Catch_Wash_1.png", CatchArt + "Book/MG_Catch_mackerel.png", CatchArt + "Book/MG_Catch_lantern.png", AudioArt + "Sfx/sfx_fish_cast.wav", AudioArt + "Sfx/sfx_fish_splash_2.wav",
                DreamArt + "MG_Green.png", DreamArt + "MG_Green_0.fbx", DreamArt + "MG_Green_Base.fbx", DreamArt + "MG_Green_1.fbx", DreamArt + "MG_Green_Frame.fbx", DreamArt + "MG_Green_2.fbx", DreamArt + "MG_Green_3.fbx", DreamArt + "MG_Green_Glass.fbx", DreamArt + "MG_Green_Plants.fbx", DreamArt + "MG_Dream_Green_1.png", PlantArt + "MG_Plants_Flowers_Mix.png", WalkArt + "MG_Walk_Mark_Green.png", WalkArt + "MG_Walk_Mark_GreenSign.png",
                DreamArt + "MG_Tea.png", DreamArt + "MG_Tea_0.fbx", DreamArt + "MG_Tea_Base.fbx", DreamArt + "MG_Tea_1.fbx", DreamArt + "MG_Tea_2.fbx", DreamArt + "MG_Tea_3.fbx", DreamArt + "MG_Dish_1.png", DreamArt + "MG_Dish_14.png", DreamArt + "MG_Dream_Tea_1.png",
                DreamArt + "MG_Pond.png", DreamArt + "MG_Pond_0.fbx", DreamArt + "MG_Pond_1.fbx", DreamArt + "MG_Pond_2.fbx", DreamArt + "MG_Pond_3.fbx", DreamArt + "MG_Pond_Old.fbx", DreamArt + "MG_Fish.png", DreamArt + "MG_Fish_Gold.fbx", DreamArt + "MG_Fish_Moon.fbx", DreamArt + "MG_Dream_Note.fbx", DreamArt + "MG_Dream_Book.png", DreamArt + "MG_Dream_Pond.png", DreamArt + "MG_Icon_Dream.png",
                WalkArt + "MG_Walk_Ground.fbx", WalkArt + "MG_Walk_Trees.fbx", WalkArt + "MG_Walk_Gate.fbx", WalkArt + "MG_Walk_Map.bytes", WalkArt + "MG_Walk_Sea.fbx", WalkArt + "MG_Walk_Beach.fbx", WalkArt + "MG_Walk_Beach.png", WalkArt + "MG_Walk_Lighthouse.fbx", AudioArt + "Ambient/amb_waves.ogg", AudioArt + "Main/bgm_walk_day.ogg", AudioArt + "Main/bgm_walk_night.ogg", WalkArt + "Finds/MG_Walk_Finds.png", WalkArt + "Finds/MG_Find_Sparkle.png", WalkArt + "Finds/MG_Find_Acorn.fbx", WalkArt + "MG_Walk_Clouds.png", WalkArt + "MG_Icon_Mongi.png", WalkArt + "MG_Walk_Stick_Base.png", WalkArt + "MG_Walk_Stick_Knob.png", WalkArt + "MG_Walk_Card.png", WalkArt + "MG_Walk_Minimap.png", WalkArt + "MG_Walk_Marker.png", WalkArt + "MG_Walk_Mark_Tea.png", WalkArt + "MG_Walk_Mark_TeaSign.png", WalkArt + "MG_Walk_Props.png",
                AudioArt + "Main/bgm_main_1.ogg", AudioArt + "Ambient/amb_night.ogg", AudioArt + "Sfx/sfx_tap.wav", GardenArt + "Mailbox/MG_Mailbox.fbx", GardenArt + "Mailbox/MG_Mailbox.png", "Assets/Art/UI/Stickers/MG_Sticker_Heart.png",
                GardenArt + "Furniture/MG_Garden_Furniture.png", GardenArt + "Furniture/MG_Garden_StreetLamp.fbx", GardenArt + "Furniture/MG_Garden_Pond.fbx",
            };
            List<string> missing = needed.Concat(AppLook.Needed).Where(n => AssetDatabase.LoadMainAssetAtPath(n) == null).ToList();
            if (missing.Count > 0)
            {
                EditorUtility.DisplayDialog("마음 정원", "아래 에셋이 없어요.\n\n" + string.Join("\n", missing), "확인");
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
            Texture2D groundLight = AssetDatabase.LoadAssetAtPath<Texture2D>(Day + "MG_GroundLight.png");
            Material grass = GrassMat("MG_Grass", grassShader, groundLight);
            Material flowers = AssetDatabase.LoadAssetAtPath<Material>(Art + "Flora/MG_Flowers.mat");
            flowers.enableInstancing = true;
            flowers.SetColor("_ShadowTint", Hex(ShadowTint));
            flowers.SetColor("_PatchColor", Hex(SunPatch));
            flowers.SetTexture("_GroundLight", groundLight);
            flowers.SetFloat("_GroundLightSize", 18f);
            EditorUtility.SetDirty(flowers);
            // 캐릭터: 빛 계산은 Astra와 같고, 바닥에 그림자를 드리워요
            UseHumanImport(Kid + ".fbx");
            Material playerMat = PlantMat("MG_Player", plantShader, BakedTexture(KidArt + "MG_Kid_Cloth.png"), groundLight, 0f);
            Material[] skinMats = KidColors("Skin", 3, plantShader, groundLight), hairMats = KidColors("Hair", 6, plantShader, groundLight);
            Material mongiMat = PlantMat("MG_Mongi", plantShader, AssetDatabase.LoadAssetAtPath<Material>(Day + "Pet_MongiMat.mat").GetTexture("_BaseMap") as Texture2D, groundLight, 0f);
            playerMat.SetFloat("_Receive", 0f);
            playerMat.SetFloat("_Warm", 0.5f);      // 해를 등져도 얼굴이 잿빛이 되지 않게
            mongiMat.SetFloat("_Receive", 0f);
            Material mongiWearMat = PlantMat("MG_Mongi_Wear", plantShader, BakedTexture(MongiWearArt + "MG_Mongi_Wear.png"), groundLight, 0f);
            mongiWearMat.SetFloat("_Receive", 0f);
            Material marker = LitMat("MG_TapMarker", litShader, "#FFFFFF");

            // 밭: Astra 땅과 같은 셰이더라 나무 그늘이 밭 위에도 이어져요
            UsePaletteImport(GardenArt + "MG_Plot.png");
            Material plotMat = PlantMat("MG_Plot", plantShader, AssetDatabase.LoadAssetAtPath<Texture2D>(GardenArt + "MG_Plot.png"), groundLight, 1f);
            plotMat.SetFloat("_Contact", 1f);
            plotMat.SetFloat("_SnowTake", 0.8f);    // 밭에는 눈이 조금 덜 쌓여요

            // 식물: 잎 그림의 투명한 부분을 잘라내고 바람에 흔들려요
            Material leafMat = LeafMat("MG_Plants", plantShader, groundLight), flowerMat = LeafMat("MG_Plants_Flowers", plantShader, groundLight);
            Material cropMat = LeafMat("MG_Plants_Crops", plantShader, groundLight), treeMat = LeafMat("MG_Plants_Trees", plantShader, groundLight);
            Material leafRare = LeafMat("MG_Plants_Rare", plantShader, groundLight), flowerRare = LeafMat("MG_Plants_Flowers_Rare", plantShader, groundLight);
            Material cropRare = LeafMat("MG_Plants_Crops_Rare", plantShader, groundLight), nightRare = LeafMat("MG_Plants_Flowers_Rare", plantShader, groundLight, "MG_Plants_Night");
            Material flowerMix = LeafMat("MG_Plants_Flowers_Mix", plantShader, groundLight);      // 온실에서 만나는 꽃
            nightRare.SetFloat("_NightGlow", 0.8f);     // 밤에 은은하게 빛나요
            // 파일, id, 이름, 소개, 새싹·성장·완성 시간, 씨앗 값, 수확물. 처음에 씨앗을 주는 건 민들레·토마토·묘목뿐이에요
            // (이미 만들어진 식물 파일의 시간·값·글은 덮어쓰지 않아요. 고칠 때는 Assets/Data/Plants 에서)
            PlantData[] plantTypes =
            {
                // 꽃
                MakePlant(PlantKind.Flower, "Dandelion", "dandelion", "민들레", "바람에 살랑이는 노란 꽃이에요. 어디서든 씩씩하게 피어나요.", 1f, 4f, 8f, 3, "dandelion_flower", "민들레 꽃", leafMat, 3),
                MakePlant(PlantKind.Flower, "Tulip", "tulip", "튤립", "겨울을 땅속에서 보내고 봄에 피어나요. 해가 지면 꽃잎을 살며시 오므려요.", 0.5f, 2f, 4f, 3, "tulip_flower", "튤립 꽃", flowerMat),
                MakePlant(PlantKind.Flower, "Cosmos", "cosmos", "코스모스", "가느다란 줄기로 바람을 타요. 흔들려도 잘 꺾이지 않아요.", 1f, 4f, 8f, 3, "cosmos_flower", "코스모스 꽃", flowerMat),
                MakePlant(PlantKind.Flower, "Lavender", "lavender", "라벤더", "보랏빛 이삭에서 은은한 향이 나요. 곁에 서면 숨이 천천히 깊어져요.", 2f, 6f, 12f, 4, "lavender_flower", "라벤더 다발", flowerMat),
                MakePlant(PlantKind.Flower, "Hydrangea", "hydrangea", "수국", "작은 꽃들이 모여 둥근 한 송이가 돼요. 흙에 따라 색이 달라지기도 해요.", 2f, 7f, 16f, 5, "hydrangea_flower", "수국 꽃", flowerMat),
                MakePlant(PlantKind.Flower, "Sunflower", "sunflower", "해바라기", "어린 해바라기는 해를 따라 고개를 돌려요. 다 자라면 동쪽을 바라봐요.", 2f, 8f, 18f, 5, "sunflower_flower", "해바라기 꽃", flowerMat),
                MakePlant(PlantKind.Flower, "Rose", "rose", "장미", "꽃잎이 겹겹이 천천히 열려요. 서두르지 않아서 더 고와요.", 3f, 9f, 20f, 6, "rose_flower", "장미 꽃", flowerMat),
                // 채소·열매
                MakePlant(PlantKind.Crop, "Carrot", "carrot", "당근", "보이지 않는 땅속에서 조용히 자라요. 잎이 풍성해지면 거의 다 된 거예요.", 1f, 5f, 10f, 4, "carrot", "당근", cropMat),
                MakePlant(PlantKind.Crop, "Radish", "radish", "무", "자라면서 하얀 어깨가 흙 위로 쏙 올라와요.", 2f, 6f, 14f, 4, "radish", "무", cropMat),
                MakePlant(PlantKind.Crop, "Tomato", "tomato", "토마토", "햇살을 듬뿍 받으면 붉게 익어요. 천천히 기다려도 괜찮아요.", 3f, 10f, 24f, 5, "tomato", "토마토", leafMat, 3),
                MakePlant(PlantKind.Crop, "Strawberry", "strawberry", "딸기", "하얀 꽃이 진 자리에 빨간 열매가 맺혀요. 겉에 콕콕 박힌 것이 씨예요.", 2f, 7f, 16f, 5, "strawberry", "딸기", cropMat),
                MakePlant(PlantKind.Crop, "Corn", "corn", "옥수수", "키가 쑥쑥 커요. 바람이 불면 긴 잎이 사각사각 소리를 내요.", 3f, 10f, 24f, 6, "corn", "옥수수", cropMat),
                MakePlant(PlantKind.Crop, "Blueberry", "blueberry", "블루베리", "종처럼 생긴 하얀 꽃이 피고, 초록 열매가 차츰 푸르게 물들어요.", 3f, 12f, 28f, 7, "blueberry", "블루베리", cropMat),
                MakePlant(PlantKind.Crop, "Pumpkin", "pumpkin", "호박", "덩굴을 뻗고 노란 꽃을 피운 뒤, 느긋하게 둥글어져요.", 4f, 13f, 30f, 7, "pumpkin", "호박", cropMat),
                // 나무: 거두지 않고 정원으로 옮겨 심어요
                MakePlant(PlantKind.Tree, "Sapling", "sapling", "묘목", "오래 걸리지만, 자라면 정원이 한결 든든해져요.", 6f, 24f, 48f, 8, "", "", leafMat, 3),
                MakePlant(PlantKind.Tree, "Maple", "maple", "단풍나무", "씨앗에 날개가 있어 빙글빙글 날아가요. 이 정원에서는 늘 붉게 물들어 있어요.", 6f, 24f, 48f, 8, "", "", treeMat),
                MakePlant(PlantKind.Tree, "Cherry", "cherry", "벚나무", "가지마다 분홍 꽃이 구름처럼 피어요. 떨어진 꽃잎도 예뻐요.", 7f, 28f, 60f, 10, "", "", treeMat),
                MakePlant(PlantKind.Tree, "Apple", "apple", "사과나무", "봄에는 하얀 꽃, 가을에는 빨간 사과. 나무 아래에 한두 알 떨어져 있기도 해요.", 8f, 32f, 72f, 12, "", "", treeMat),
                // 특별한 식물: 가게에서 팔지 않아요. 짝이 되는 식물과 모델이 같고 그림만 달라요 (RareSeeds.cs)
                MakeRare(PlantKind.Flower, "Tulip", "tulip", "sky_tulip", "하늘 튤립", "하늘 한 조각이 꽃이 됐나 봐요. 맑은 날에는 어디까지가 하늘인지 헷갈려요.", 0.5f, 2f, 4f, 4, "하늘 튤립 꽃", flowerRare,
                         RareWhen.Always, "튤립을 거두다 보면\n하늘을 닮은 꽃을 만난대요.", "튤립을 거두다가 찾았어요", "#162860", "#528CF2", "#B2E0FF", "#BFEBFF", 3),
                MakeRare(PlantKind.Flower, "Dandelion", "dandelion", "pink_dandelion", "분홍 민들레", "수줍어서 볼이 물든 민들레예요. 씨앗은 똑같이 하얗게 날아가요.", 1f, 4f, 8f, 5, "분홍 민들레 꽃", leafRare,
                         RareWhen.Always, "민들레 가운데에는\n수줍음이 많은 아이도 있대요.", "민들레를 거두다가 찾았어요", "#5C1E42", "#F27AA8", "#FFC7DB", "#FFD6E6", 1),
                MakeRare(PlantKind.Flower, "Lavender", "lavender", "white_lavender", "하얀 라벤더", "눈이 온 듯 하얀 이삭이에요. 향기는 조금 더 달콤해요.", 2f, 6f, 12f, 7, "하얀 라벤더 다발", flowerRare,
                         RareWhen.Always, "라벤더가 하얗게 피면\n향이 더 달다던데요?", "라벤더를 거두다가 찾았어요", "#403868", "#B8A8E0", "#FFF2DB", "#FFF7E6", 1),
                MakeRare(PlantKind.Crop, "Strawberry", "strawberry", "white_strawberry", "하얀 딸기", "덜 익은 게 아니에요. 다 익어도 하얀 딸기랍니다.", 2f, 7f, 16f, 8, "하얀 딸기", cropRare,
                         RareWhen.Always, "하얘서 안 익은 줄 알았는데\n아주 달콤한 딸기가 있대요.", "딸기를 거두다가 찾았어요", "#68222C", "#F58585", "#FFD6D1", "#FFE6E0", 1),
                MakeRare(PlantKind.Crop, "Carrot", "carrot", "purple_carrot", "보라 당근", "아주 먼 옛날 당근은 보라색이었대요. 옛날 당근이 놀러 왔어요.", 1f, 5f, 10f, 5, "보라 당근", cropRare,
                         RareWhen.Always, "옛날 당근은 보라색이었대요.\n지금도 가끔 나온다던데요?", "당근을 거두다가 찾았어요", "#321254", "#9957DB", "#E6BDFF", "#EDD1FF", 1),
                MakeRare(PlantKind.Crop, "Pumpkin", "pumpkin", "golden_pumpkin", "황금 호박", "햇살을 가장 많이 모은 호박이에요. 두드리면 맑은 소리가 나요.", 4f, 13f, 30f, 16, "황금 호박", cropRare,
                         RareWhen.Always, "햇살을 아주 많이 모은 호박은\n황금빛이 된대요.", "호박을 거두다가 찾았어요", "#5E3008", "#FAAD33", "#FFE080", "#FFEB9E", 1),
                MakeRare(PlantKind.Flower, "Rose", "rose", "moon_rose", "달빛 장미", "달빛을 머금고 피어요. 밤이면 꽃잎이 은은하게 빛나요.", 3f, 9f, 20f, 11, "달빛 장미 꽃", nightRare,
                         RareWhen.Night, "밤에 장미를 거두면\n달빛을 머금은 꽃을 만난대요.", "밤에 핀 장미 사이에서 찾았어요", "#121042", "#7361D9", "#CCD1FF", "#DBE0FF", 2),
                MakeRare(PlantKind.Flower, "Cosmos", "cosmos", "star_cosmos", "별빛 코스모스", "꽃잎마다 별이 박혀 있어요. 밤하늘을 정원에 옮겨 온 것 같아요.", 1f, 4f, 8f, 5, "별빛 코스모스 꽃", nightRare,
                         RareWhen.Night, "밤에 코스모스를 거두면\n별이 박힌 꽃이 나온다던데요?", "밤에 핀 코스모스 사이에서 찾았어요", "#0C0E3A", "#4C5CDB", "#B2C2FF", "#CCD6FF", 2),
                MakeRare(PlantKind.Crop, "Blueberry", "blueberry", "dew_blueberry", "이슬 블루베리", "새벽이슬이 그대로 열매가 됐어요. 입에 넣으면 시원해요.", 3f, 12f, 28f, 14, "이슬 블루베리", cropRare,
                         RareWhen.Dawn, "새벽에 블루베리를 거두면\n이슬을 닮은 열매가 있대요.", "새벽이슬 맺힌 가지에서 찾았어요", "#12385C", "#57B8EB", "#B2F2FF", "#CCFAFF", 2),
                MakeRare(PlantKind.Flower, "Hydrangea", "hydrangea", "drop_hydrangea", "물방울 수국", "빗방울을 모아 둔 꽃이에요. 비가 그쳐도 물방울이 맺혀 있어요.", 2f, 7f, 16f, 8, "물방울 수국 꽃", flowerRare,
                         RareWhen.Rain, "비 오는 날에 수국을 거두면\n빗방울을 닮은 꽃을 만난다던데요?", "비를 맞은 수국에서 찾았어요", "#083454", "#29ADC7", "#8CF2F2", "#B2FFFA", 3),
                MakeRare(PlantKind.Crop, "Radish", "radish", "snow_radish", "눈꽃 무", "눈 속에서 천천히 자란 무예요. 잎에 하얀 서리가 앉았어요.", 2f, 6f, 14f, 8, "눈꽃 무", cropRare,
                         RareWhen.Snow, "눈 오는 날에 무를 거두면\n하얀 서리 옷을 입은 무가 있대요.", "눈 내리는 밭에서 찾았어요", "#223A78", "#8CBDFA", "#D9F2FF", "#EBFAFF", 1),
                MakeRare(PlantKind.Flower, "Sunflower", "sunflower", "sun_sunflower", "햇님 해바라기", "노을처럼 붉은 꽃잎을 둘렀어요. 흐린 날에도 해가 뜬 것 같아요.", 2f, 8f, 18f, 10, "햇님 해바라기 꽃", flowerRare,
                         RareWhen.Sunny, "맑은 낮에 해바라기를 거두면\n해를 쏙 빼닮은 꽃을 만난대요.", "맑은 낮 해바라기에서 찾았어요", "#6C280A", "#FF9433", "#FFD173", "#FFE699", 1),
                // 온실에서 만나는 꽃: 꽃 두 송이를 나란히 심으면 씨앗이 맺혀요. 짝은 GreenBook.cs에 있어요
                MakeMix("Rose", "rose", "apricot_rose", "살구 장미", "잘 익은 살구처럼 포근한 빛이에요. 가까이 가면 향도 달콤해요.", 3f, 9f, 20f, 8, "살구 장미 꽃", flowerMix),
                MakeMix("Tulip", "tulip", "sunset_tulip", "노을 튤립", "꽃잎 끝에 저녁 하늘이 묻어 있어요. 저녁마다 혼자 한 번 더 노을이 져요.", 0.5f, 2f, 4f, 3, "노을 튤립 꽃", flowerMix),
                MakeMix("Cosmos", "cosmos", "lemon_cosmos", "레몬 코스모스", "보기만 해도 상큼해요. 바람이 불면 노란 나비 떼 같아요.", 1f, 4f, 8f, 4, "레몬 코스모스 꽃", flowerMix),
                MakeMix("Sunflower", "sunflower", "cream_sunflower", "크림 해바라기", "한낮보다 아침 해를 닮았어요. 목소리가 작은 해바라기예요.", 2f, 8f, 18f, 7, "크림 해바라기 꽃", flowerMix),
                MakeMix("Lavender", "lavender", "pink_lavender", "분홍 라벤더", "볼이 발그레한 라벤더예요. 잠들기 전에 곁에 두고 싶은 색이에요.", 2f, 6f, 12f, 5, "분홍 라벤더 다발", flowerMix),
                MakeMix("Hydrangea", "hydrangea", "apple_hydrangea", "풋사과 수국", "연두와 분홍이 사이좋게 섞였어요. 아직 덜 익은 사과 같아요.", 2f, 7f, 16f, 6, "풋사과 수국 꽃", flowerMix),
            };
            GameObject plotPrefab = MakePlotPrefab(plotMat);
            Material cellMat = LoadOrCreate("MG_CellOverlay", cellShader, out _);

            // 물뿌리개와 물방울·반짝이
            UsePaletteImport(GardenArt + "MG_WateringCan.png");
            Material canMat = PlantMat("MG_WateringCan", plantShader, AssetDatabase.LoadAssetAtPath<Texture2D>(GardenArt + "MG_WateringCan.png"), groundLight, 0f);
            GameObject canGo = Place(GardenArt + "MG_WateringCan.fbx", null, "MG_WateringCan", Vector3.zero, 0f, canMat);
            GameObject canPrefab = PrefabUtility.SaveAsPrefabAsset(canGo, GardenArt + "MG_WateringCan.prefab");
            Object.DestroyImmediate(canGo);
            Material dotMat = LoadOrCreate("MG_Dot", cellShader, out _);
            dotMat.SetFloat("_Corner", 0.5f);
            dotMat.SetFloat("_Border", 0f);
            EditorUtility.SetDirty(dotMat);

            // ---------- 애니메이션 컨트롤러 ----------
            RuntimeAnimatorController playerAnim = MakeController(Art + "Characters/MG_Char_Player.controller",
                Art + "Characters/MG_Char_Player.fbx", new[] { ("Idle", 0f), ("Walk", KidWalk), ("Run", KidRun) });
            SetClipSpeeds(playerAnim, 1f, 1.9f, 2f);        // 다리가 짧아서 종종걸음으로 걸어요
            RuntimeAnimatorController mongiAnim = MakeController(Art + "Characters/MG_Pet_Mongi.controller",
                Art + "Characters/MG_Pet_Mongi.fbx", new[] { ("Idle", 0f), ("Walk", 1.5f), ("Hop", 4.0f) });

            // ---------- 장면 ----------
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Astra 장면의 하늘·주변광 (안개 없음). 하늘은 같은 그림을 시간대에 맞춰 다시 칠해요
            Material daySky = LoadOrCreate("MG_DaySky", skyShader, out _);
            daySky.SetTexture("_Clouds", AssetDatabase.LoadAssetAtPath<Material>(Day + "Sky.mat").GetTexture("_Clouds"));
            EditorUtility.SetDirty(daySky);
            RenderSettings.skybox = daySky;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.71f, 0.84f, 0.84f);
            RenderSettings.fog = false;

            // Astra 장면에서 섬·나무·돌길·벤치를 복사해 와요 (위치·머티리얼 그대로)
            Scene astra = EditorSceneManager.OpenScene(AstraScene, OpenSceneMode.Additive);
            SceneManager.SetActiveScene(scene);
            Light astraSun = null;
            GameObject statics = new GameObject("Garden_Static");
            foreach (GameObject root in astra.GetRootGameObjects())
            {
                if (root.GetComponent<Light>() != null && root.GetComponent<Light>().type == LightType.Directional) astraSun = root.GetComponent<Light>();
                if (!AstraStatics.Contains(root.name)) continue;
                GameObject copy = Object.Instantiate(root);
                copy.name = root.name;
                SceneManager.MoveGameObjectToScene(copy, scene);
                copy.transform.SetParent(statics.transform, true);
                if (root.name == "Bench") copy.transform.localScale = BenchSize;
                // 그늘은 그늘 지도에 이미 그려져 있어서, 실시간 그림자는 캐릭터만 드리워요
                foreach (Renderer r in copy.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            }

            // 햇빛 (방향·색은 Astra 값, 그림자는 캐릭터용으로 켜요)
            GameObject sunGo = new GameObject("Sun");
            Light sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = astraSun != null ? astraSun.color : new Color(1f, 0.947f, 0.84f);
            sun.intensity = astraSun != null ? astraSun.intensity : 1.15f;
            sunGo.transform.rotation = astraSun != null ? astraSun.transform.rotation : Quaternion.Euler(50f, 120f, 0f);
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.35f;

            EditorSceneManager.CloseScene(astra, true);

            Transform island = statics.transform.Find("Island_16m");
            if (island != null)
            {
                foreach (MeshFilter mf in island.GetComponentsInChildren<MeshFilter>())
                    if (mf.GetComponent<Collider>() == null) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;   // 땅 누르기용
            }
            else
            {
                Debug.LogWarning("[마음 정원] Astra 장면에서 Island_16m을 찾지 못했어요.");
            }

            // 카메라
            GameObject camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 120f;
            camGo.AddComponent<AudioListener>();

            // 바람에 흔들리는 풀밭: 4m 칸으로 나눠서 화면 밖 칸은 건너뛰어요
            GameObject plants = new GameObject("Plants");
            Mesh[] blades = { LoadMesh(Art + "Flora/MG_Grass_Blade_01.fbx"), LoadMesh(Art + "Flora/MG_Grass_Blade_02.fbx"), LoadMesh(Art + "Flora/MG_Grass_Blade_03.fbx") };
            float[] bladeDensity = { 60f, 55f, 45f };
            Vector2[] bladeHeight = { new Vector2(0.2f, 0.36f), new Vector2(0.22f, 0.38f), new Vector2(0.2f, 0.34f) };
            int half = Mathf.CeilToInt(GrassRadius / Tile);
            int seed = 1;
            for (int ix = -half; ix < half; ix++)
                for (int iz = -half; iz < half; iz++)
                {
                    Vector3 c = new Vector3((ix + 0.5f) * Tile, 0f, (iz + 0.5f) * Tile);
                    float nx = Mathf.Max(Mathf.Abs(c.x) - Tile * 0.5f, 0f), nz = Mathf.Max(Mathf.Abs(c.z) - Tile * 0.5f, 0f);
                    if (nx * nx + nz * nz > GrassRadius * GrassRadius) continue;   // 섬 밖 칸
                    GameObject tile = new GameObject("GrassTile_" + ix + "_" + iz);
                    tile.transform.SetParent(plants.transform, false);
                    tile.transform.position = c;
                    for (int b = 0; b < blades.Length; b++)
                        Field(tile.transform, "Grass_0" + (b + 1), blades[b], grass, bladeDensity[b], bladeHeight[b], new Vector2(1.0f, 1.45f), 0f, seed++, Tile);
                }
            // 꽃: 흰 꽃을 주로, 파란 꽃은 무리 지어, 노랑·분홍은 드물게 (개수가 적어서 칸으로 나누지 않아요)
            float area = GrassRadius * 2f;
            Field(plants.transform, "Flowers_White", LoadMesh(Art + "Flora/MG_Flower_White.fbx"), flowers, 4f, new Vector2(0.24f, 0.34f), new Vector2(0.85f, 1.1f), 0.55f, 11, area);
            Field(plants.transform, "Flowers_Blue", LoadMesh(Art + "Flora/MG_Flower_Blue.fbx"), flowers, 2f, new Vector2(0.24f, 0.32f), new Vector2(0.85f, 1.1f), 0.72f, 51, area);
            Field(plants.transform, "Flowers_Yellow", LoadMesh(Art + "Flora/MG_Flower_Yellow.fbx"), flowers, 0.6f, new Vector2(0.24f, 0.34f), new Vector2(0.85f, 1.1f), 0.6f, 37, area);
            Field(plants.transform, "Flowers_Pink", LoadMesh(Art + "Flora/MG_Flower_Pink.fbx"), flowers, 0.5f, new Vector2(0.24f, 0.34f), new Vector2(0.85f, 1.1f), 0.6f, 23, area);

            // 내 캐릭터 (Astra 장면의 자리)
            GameObject player = new GameObject("Player");
            player.transform.position = new Vector3(-0.28f, 0f, -1.2f);
            GameObject pModel = Place(Kid + ".fbx", player.transform, "Visual", Vector3.zero, 0f, playerMat);
            DressKid(pModel, skinMats[0], hairMats[0]);
            Animator pAnim = SetupAnimator(pModel, playerAnim);

            GameObject markerGo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            markerGo.name = "TapMarker";
            Object.DestroyImmediate(markerGo.GetComponent<Collider>());
            markerGo.transform.localScale = new Vector3(0.35f, 0.004f, 0.35f);
            markerGo.GetComponent<Renderer>().sharedMaterial = marker;
            markerGo.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;

            PlayerMover3D mover = player.AddComponent<PlayerMover3D>();
            Set(mover, "cam", cam);
            Set(mover, "visualRoot", pModel.transform);
            Set(mover, "animator", pAnim);
            Set(mover, "tapMarker", markerGo.transform);
            SetFloat(mover, "boundsHalfSize", WalkRadius);
            SetFloat(mover, "walkSpeed", KidWalk);
            SetFloat(mover, "runSpeed", KidRun);

            // 몽이
            GameObject mongi = new GameObject("Mongi");
            mongi.transform.position = new Vector3(0.48f, 0f, -1.26f);
            GameObject mModel = Place(Art + "Characters/MG_Pet_Mongi.fbx", mongi.transform, "Visual", Vector3.zero, 0f, mongiMat);
            DressMongi(mModel, mongiWearMat);
            MongiLook mongiLook = mongi.AddComponent<MongiLook>();
            Animator mAnim = SetupAnimator(mModel, mongiAnim);

            CompanionFollower follower = mongi.AddComponent<CompanionFollower>();
            Set(follower, "target", player.transform);
            Set(follower, "targetMover", mover);
            Set(follower, "visualRoot", mModel.transform);
            Set(follower, "animator", mAnim);
            SetFloat(follower, "boundsHalfSize", WalkRadius);
            SetFloat(follower, "behind", 0.65f);
            SetFloat(follower, "side", 0.42f);
            SetFloat(follower, "personalSpace", 0.4f);
            SetFloat(follower, "walkSpeed", 1.2f);
            SetFloat(follower, "runSpeed", 3f);

            // 카메라 리그 (Astra Play_52와 같은 52도·38도·12m)
            GameObject rigGo = new GameObject("CameraRig");
            PortraitCameraRig rig = rigGo.AddComponent<PortraitCameraRig>();
            Set(rig, "cam", cam);
            Set(rig, "target", player.transform);
            SetFloat(rig, "lookClamp", 6.5f);     // 16m 섬: 가장자리 근처까지 따라가요
            SetFloat(rig, "distance", 9f);        // 캐릭터가 작아져서 조금 더 가까이
            SetFloat(rig, "minDistance", 4f);
            SetFloat(rig, "maxDistance", 30f);    // 멀리 빼면 섬 전체가 보여요

            // 바람 + 시험용 표시
            GameObject world = new GameObject("World");
            WindController wind = world.AddComponent<WindController>();
            Set(wind, "player", player.transform);
            Set(wind, "companion", mongi.transform);
            SetFloat(wind, "pushRadius", 0.45f);
            world.AddComponent<DevOverlay>();

            // 풀이 나지 않는 자리 + 밭 놓기 + 화면 버튼
            byte[] mask = BakeFootprint(statics.transform, -1f, 0.6f);
            GrassMask grassMask = world.AddComponent<GrassMask>();
            SetBytes(grassMask, "baked", mask);

            GameObject gardenGo = new GameObject("GardenPlots");
            GardenPlots plots = gardenGo.AddComponent<GardenPlots>();
            Set(plots, "plotPrefab", plotPrefab);
            SetInts(plots, "blockedCells", BlockedCells(mask));

            // 식물과 길 찾기 (돌길은 밟고 지나가고, 높이 20cm가 넘는 것만 돌아가요)
            GardenPlants plants_ = gardenGo.AddComponent<GardenPlants>();
            Set(plants_, "plots", plots);
            SetObjects(plants_, "plantTypes", plantTypes);
            GardenTrees trees = gardenGo.AddComponent<GardenTrees>();
            Set(trees, "plots", plots);
            Set(trees, "plants", plants_);
            GardenNav nav = gardenGo.AddComponent<GardenNav>();
            Set(nav, "plots", plots);
            Set(nav, "trees", trees);
            SetFloat(nav, "walkRadius", WalkRadius);
            SetBytes(nav, "baked", BakeFootprint(statics.transform, 0.2f, 1.2f));

            GardenPlotEditor plotEditor = gardenGo.AddComponent<GardenPlotEditor>();
            Set(plotEditor, "plots", plots);
            Set(plotEditor, "plants", plants_);
            Set(plotEditor, "trees", trees);
            Set(plotEditor, "mover", mover);
            Set(plotEditor, "rig", rig);
            Set(plotEditor, "cam", cam);
            Set(plotEditor, "overlayMaterial", cellMat);

            GardenEditUI ui = new GameObject("GardenUI").AddComponent<GardenEditUI>();
            Set(ui, "editor", plotEditor);
            SetKit(ui);
            SeedPickerUI picker = new GameObject("SeedPickerUI").AddComponent<SeedPickerUI>();
            Set(picker, "plants", plants_);
            SetKit(picker);

            PlotInteraction touch = gardenGo.AddComponent<PlotInteraction>();
            Set(touch, "plots", plots);
            Set(touch, "plants", plants_);
            Set(touch, "mover", mover);
            Set(touch, "picker", picker);
            SetFloat(touch, "standDistance", 0.72f);

            // 물주기·수확 동작과 햇살 표시
            GardenFx fx = new GameObject("GardenFx").AddComponent<GardenFx>();
            Set(fx, "dotMaterial", dotMat);
            PlayerActions actions = player.AddComponent<PlayerActions>();
            Set(actions, "mover", mover);
            Set(actions, "animator", pAnim);
            Set(actions, "canPrefab", canPrefab);
            SetFloat(actions, "canScale", 0.58f);
            Set(actions, "fx", fx);
            Set(touch, "actions", actions);
            Set(touch, "fx", fx);
            Set(plants_, "fx", fx);
            RareSeedUI rareUi = new GameObject("RareSeedUI").AddComponent<RareSeedUI>();
            SetKit(rareUi);
            Set(rareUi, "plants", plants_);
            Set(rareUi, "messages", picker);
            foreach (string part in new[] { "Rays", "Ring", "Glow", "Star" }) Set(rareUi, part.ToLower(), IconSprite("Assets/Art/UI/Rare/MG_Rare_" + part + ".png"));
            Set(touch, "rare", rareUi);
            ConfirmUI confirm = new GameObject("ConfirmUI").AddComponent<ConfirmUI>();
            SetKit(confirm);
            Set(touch, "confirm", confirm);
            Set(touch, "editor", plotEditor);
            Set(touch, "trees", trees);
            Set(ui, "confirm", confirm);
            PlantInfoUI info = new GameObject("PlantInfoUI").AddComponent<PlantInfoUI>();
            SetKit(info);
            Set(touch, "info", info);
            SunshineUI sunUi = new GameObject("SunshineUI").AddComponent<SunshineUI>();
            SetKit(sunUi);
            Set(sunUi, "sunSprite", IconSprite(GardenArt + "MG_Icon_Sunshine.png"));
            SeedShopUI shop = new GameObject("SeedShopUI").AddComponent<SeedShopUI>();
            SetKit(shop);
            Set(shop, "plants", plants_);
            Set(shop, "sunSprite", IconSprite(GardenArt + "MG_Icon_Sunshine.png"));
            Set(picker, "shop", shop);
            Set(ui, "shop", shop);
            MoodUI mood = new GameObject("MoodUI").AddComponent<MoodUI>();
            SetKit(mood);
            Set(mood, "editor", plotEditor);
            Set(mood, "messages", picker);
            Object[] moodIcons = System.Enum.GetNames(typeof(EmotionType))
                .Select(n => (Object)IconSprite("Assets/Art/UI/Mood/MG_Mood_" + n + ".png")).ToArray();
            SetObjects(mood, "icons", moodIcons);
            NoteUI note = new GameObject("NoteUI").AddComponent<NoteUI>();
            SetKit(note);
            Set(mood, "note", note);
            DiaryBookUI book = new GameObject("DiaryBookUI").AddComponent<DiaryBookUI>();
            SetKit(book);
            SetObjects(book, "icons", moodIcons);
            JournalUI journal = new GameObject("JournalUI").AddComponent<JournalUI>();
            SetKit(journal);
            SetObjects(journal, "icons", moodIcons);
            Set(journal, "note", note);
            Set(journal, "confirm", confirm);
            Set(journal, "book", book);
            Set(journal, "editor", plotEditor);
            Set(journal, "messages", picker);
            // 일기 꾸미기
            const string diaryArt = "Assets/Art/UI/Diary/";
            GameObject diaryGo = new GameObject("Diary");
            DiaryArt dArt = diaryGo.AddComponent<DiaryArt>();
            SetObjects(dArt, "papers", DiaryArt.Papers.Select(n => (Object)IconSprite(diaryArt + "MG_Paper_" + n + ".png")).ToArray());
            SetObjects(dArt, "tapes", DiaryArt.Tapes.Select(n => (Object)IconSprite(diaryArt + "MG_Tape_" + n + ".png")).ToArray());
            SetObjects(dArt, "stickers", DiaryArt.Stickers.Select(n => (Object)IconSprite("Assets/Art/UI/Stickers/MG_Sticker_" + n + ".png")).ToArray());
            SetObjects(dArt, "finds", FindFiles.Select(n => (Object)IconSprite(WalkArt + "Finds/MG_Icon_Find_" + n + ".png")).ToArray());
            SetObjects(dArt, "flowers", DiaryArt.FlowerFiles.Select(n => (Object)IconSprite(diaryArt + "MG_Press_" + n + ".png")).ToArray());
            SetObjects(dArt, "moods", moodIcons);
            Set(dArt, "shadow", IconSprite(diaryArt + "MG_Diary_Shadow.png"));
            Set(dArt, "photoMark", IconSprite(diaryArt + "MG_Diary_Photo.png"));
            Set(dArt, "albumSprite", IconSprite(diaryArt + "MG_Diary_Album.png"));
            Set(dArt, "cameraSprite", IconSprite("Assets/Art/UI/Hud/MG_Hud_Photo.png"));
            SetObjects(dArt, "memos", DiaryArt.Memos.Select(n => (Object)IconSprite(diaryArt + "MG_Memo_" + n + ".png")).ToArray());
            Set(dArt, "mongi", IconSprite(WalkArt + "MG_Icon_Mongi.png"));
            Set(dArt, "slotSprite", IconSprite(diaryArt + "MG_Diary_Slot.png"));
            Set(dArt, "ink", AssetDatabase.LoadAssetAtPath<Texture2D>(diaryArt + "MG_Diary_Ink.png"));
            DiaryDays days = diaryGo.AddComponent<DiaryDays>();
            Set(days, "plants", plants_);
            DiaryEditUI diaryEdit = new GameObject("DiaryEditUI").AddComponent<DiaryEditUI>();
            SetKit(diaryEdit);
            Set(diaryEdit, "art", dArt);
            Set(diaryEdit, "confirm", confirm);
            Set(diaryEdit, "messages", picker);
            Set(diaryEdit, "turnSprite", IconSprite(diaryArt + "MG_Diary_Turn.png"));
            Set(diaryEdit, "wideSprite", IconSprite(diaryArt + "MG_Diary_Wide.png"));
            Set(diaryEdit, "note", note);
            Set(diaryEdit, "dotSprite", IconSprite(diaryArt + "MG_Diary_Dot.png"));
            Set(dArt, "downSprite", IconSprite(diaryArt + "MG_Diary_Down.png"));
            DiaryWriteUI diaryWrite = new GameObject("DiaryWriteUI").AddComponent<DiaryWriteUI>();
            SetKit(diaryWrite);
            SetObjects(diaryWrite, "icons", moodIcons);
            Set(diaryWrite, "confirm", confirm);
            Set(diaryWrite, "messages", picker);
            Set(diaryWrite, "edit", diaryEdit);
            Set(journal, "write", diaryWrite);
            Set(book, "art", dArt);
            DiarySaveUI diarySave = new GameObject("DiarySaveUI").AddComponent<DiarySaveUI>();
            SetKit(diarySave);
            Set(diarySave, "art", dArt);
            Set(diarySave, "messages", picker);
            Set(book, "save", diarySave);
            DiaryFindUI diaryFind = new GameObject("DiaryFindUI").AddComponent<DiaryFindUI>();
            SetKit(diaryFind);
            Set(diaryFind, "art", dArt);
            Set(diaryFind, "book", book);
            Set(diaryFind, "glassSprite", IconSprite(diaryArt + "MG_Diary_Find.png"));
            Set(journal, "find", diaryFind);
            DiaryPastUI diaryPast = new GameObject("DiaryPastUI").AddComponent<DiaryPastUI>();
            SetKit(diaryPast);
            Set(diaryPast, "book", book);
            Set(diaryPast, "messages", picker);
            Set(journal, "past", diaryPast);
            Set(journal, "art", dArt);
            Set(journal, "edit", diaryEdit);
            Set(ui, "journal", journal);
            ComfortCardUI cards = new GameObject("ComfortCardUI").AddComponent<ComfortCardUI>();
            SetKit(cards);
            Set(cards, "library", AssetDatabase.LoadAssetAtPath<ComfortCardLibrary>("Assets/Data/Cards/ComfortCards.asset"));
            Set(ui, "cards", cards);
            BreatheUI breathe = new GameObject("BreatheUI").AddComponent<BreatheUI>();
            SetKit(breathe);
            Set(breathe, "mover", mover);
            Set(breathe, "cam", cam);
            const string breath = "Assets/Art/UI/Breath/";
            foreach (string name in new[] { "Seed", "Core", "Stem", "Glow", "Shade" })
                Set(breathe, char.ToLower(name[0]) + name.Substring(1) + "Sprite", IconSprite(breath + "MG_Breath_" + name + ".png"));
            SetObjects(breathe, "scenes", new[] { "Dawn", "Night", "Rain", "Dusk" }
                .Select(n => (Object)SceneryTexture(breath + "MG_Breath_Scene_" + n + ".jpg", true)).ToArray());
            Material sceneMat = LoadOrCreate("MG_BreathScene", Shader.Find("MindGarden/BreathScene"), out _);
            sceneMat.SetTexture("_Mask", SceneryTexture(breath + "MG_Breath_Mask.png", false));
            EditorUtility.SetDirty(sceneMat);
            Set(breathe, "sceneMaterial", sceneMat);
            Set(ui, "breathe", breathe);

            // 몽이의 말풍선
            MongiTalkUI talk = new GameObject("MongiTalkUI").AddComponent<MongiTalkUI>();
            SetKit(talk);
            Set(talk, "mongi", follower);
            Set(talk, "player", player.transform);
            Set(talk, "plots", plots);
            Set(talk, "plants", plants_);
            Set(talk, "editor", plotEditor);
            Set(talk, "note", note);
            Set(talk, "bubbleSprite", SlicedSprite("Assets/Art/UI/Talk/MG_Bubble.png", 160f));
            Set(talk, "tailSprite", IconSprite("Assets/Art/UI/Talk/MG_Bubble_Tail.png"));
            Set(touch, "mongi", talk);

            // ---------- 집과 방 ----------
            GameObject houseGo = new GameObject("House");
            GameObject houseView = new GameObject("View");
            houseView.transform.SetParent(houseGo.transform, false);
            Material houseMat = PlantMat("MG_House", plantShader, BakedTexture(HomeArt + "MG_House.png"), groundLight, 0f);
            houseMat.SetFloat("_Warm", 0.8f);
            houseMat.SetFloat("_SnowTake", 1f);
            houseMat.SetFloat("_GlowKind", 1f);     // 밤에 창문과 문 앞 등이 켜져요
            houseMat.SetFloat("_Receive", 0f);      // 부드러운 그늘은 그림에 이미 구워져 있어요
            Place(HomeArt + "MG_House.fbx", houseView.transform, "MG_House", Vector3.zero, HomeYaw, houseMat);
            GardenHouse house = houseGo.AddComponent<GardenHouse>();
            Set(house, "plots", plots);
            Set(house, "player", player.transform);
            Set(house, "companion", mongi.transform);
            Set(house, "cam", cam);
            Set(house, "view", houseView.transform);
            Set(nav, "house", house);
            Set(plotEditor, "house", house);

            // 방은 정원에서 멀리 떨어진 곳에 두고, 들어갈 때만 켜요
            GameObject roomGo = new GameObject("Room");
            roomGo.transform.position = new Vector3(200f, 0f, 0f);
            Material roomMat = PlantMat("MG_Room", plantShader, BakedTexture(HomeArt + "MG_Room.png"), groundLight, 0f);
            roomMat.SetFloat("_Warm", 1f);
            GameObject shell = Place(HomeArt + "MG_Room.fbx", roomGo.transform, "MG_Room", Vector3.zero, HomeYaw, roomMat);
            foreach (Renderer wall in shell.GetComponentsInChildren<Renderer>()) wall.shadowCastingMode = ShadowCastingMode.Off;   // 벽이 바닥을 어둡게 덮지 않게
            roomMat.SetFloat("_GlowKind", 2f);      // 창밖으로 지금 하늘색이 보여요
            Material basicsMat = PlantMat("MG_Room_Basics", plantShader, BakedTexture(HomeArt + "MG_Room_Basics.png"), groundLight, 0f);
            basicsMat.SetFloat("_GlowKind", 1f);    // 스탠드 조명
            basicsMat.SetFloat("_Warm", 1f);
            basicsMat.SetFloat("_Receive", 0f);
            Material moreMat = PlantMat("MG_Room_More", plantShader, BakedTexture(HomeArt + "MG_Room_More.png"), groundLight, 0f);
            moreMat.SetFloat("_Warm", 1f);
            moreMat.SetFloat("_Receive", 0f);

            Material outdoorMat = PlantMat("MG_Garden_Furniture", plantShader, BakedTexture(GardenArt + "Furniture/MG_Garden_Furniture.png"), groundLight, 0.6f);
            outdoorMat.SetFloat("_SnowTake", 0.9f);
            outdoorMat.SetFloat("_GlowKind", 1f);   // 가로등과 석등
            outdoorMat.SetFloat("_Warm", 0.45f);
            outdoorMat.SetFloat("_Receive", 0f);

            // 새 정원 가구 10종의 그림과 모닥불 불꽃
            Material outdoorMat2 = PlantMat("MG_Garden_Furniture2", plantShader, BakedTexture(GardenArt + "Furniture/MG_Garden_Furniture2.png"), groundLight, 0.6f);
            outdoorMat2.SetFloat("_SnowTake", 0.9f);
            outdoorMat2.SetFloat("_GlowKind", 1f);  // 텐트의 꼬마전구와 풍차 창문
            outdoorMat2.SetFloat("_Warm", 0.45f);
            outdoorMat2.SetFloat("_Receive", 0f);
            Material flameMat = LoadOrCreate("MG_Flame", Shader.Find("MindGarden/Flame"), out _);

            // 새 방 가구 10종의 그림, 벽난로 불꽃, 어항 물
            Material roomMat3 = PlantMat("MG_Room_Furniture3", plantShader, BakedTexture(HomeArt + "MG_Room_Furniture3.png"), groundLight, 0f);
            roomMat3.SetFloat("_GlowKind", 1f);     // 책상 등과 초
            roomMat3.SetFloat("_Warm", 1f);
            roomMat3.SetFloat("_Receive", 0f);
            Material hearthMat = LoadOrCreate("MG_FlameSmall", Shader.Find("MindGarden/Flame"), out _);
            hearthMat.SetFloat("_Sway", 0.028f);
            EditorUtility.SetDirty(hearthMat);
            // 어항 물은 불꽃 셰이더를 흔들리지 않게 써요. 스스로 빛나서 밤에 은은하게 보여요
            Material waterMat = LoadOrCreate("MG_AquariumWater", Shader.Find("MindGarden/Flame"), out _);
            waterMat.SetColor("_Low", new Color(0.18f, 0.49f, 0.62f));
            waterMat.SetColor("_High", new Color(0.42f, 0.76f, 0.83f));
            waterMat.SetFloat("_Sway", 0f);
            waterMat.SetFloat("_Speed", 0f);
            EditorUtility.SetDirty(waterMat);

            // 방 가구 10종 (1.0과 같은 이름·가격). 앞의 4종은 처음부터 있어요
            ShopCatalog catalog = MakeCatalog(
                RoomItem("room_bed", "침대", "Bed", basicsMat, 0, 0, 2, 2, new Vector2Int(0, 0)),
                RoomItem("room_nightstand", "협탁", "Nightstand", basicsMat, 0, 1, 1, 1, new Vector2Int(2, 0)),
                RoomItem("room_lamp", "스탠드 조명", "Lamp", basicsMat, 0, 2, 1, 1, new Vector2Int(0, 2)),
                RoomItem("room_rug", "러그", "Rug", basicsMat, 0, 3, 2, 2, new Vector2Int(3, 3)),
                RoomItem("room_plant", "작은 화분", "Plant", moreMat, 15, 4, 1, 1, null),
                RoomItem("room_coffee_table", "티 테이블", "CoffeeTable", moreMat, 35, 5, 1, 1, null),
                RoomItem("room_armchair", "암체어", "Armchair", moreMat, 40, 6, 1, 1, null),
                RoomItem("room_dresser", "서랍장", "Dresser", moreMat, 50, 7, 1, 1, null),
                RoomItem("room_sofa", "포근한 소파", "Sofa", moreMat, 70, 8, 2, 1, null),
                RoomItem("room_bookcase", "책장", "Bookcase", moreMat, 80, 9, 1, 1, null),
                PetItem("room_pet_ball", "털실 공", "PetBall", plantShader, groundLight, 10, 10, PetUse.Toy, 0.14f, 0f),
                PetItem("room_pet_cushion", "반려동물 방석", "PetCushion", plantShader, groundLight, 12, 11, PetUse.Bed, 0.4f, 0.075f),
                PetItem("room_pet_bed", "반려동물 침대", "PetBed", plantShader, groundLight, 20, 12, PetUse.Bed, 0.44f, 0.055f),
                // 2.0에서 새로 만든 방 가구 10종
                RoomItem("room_easel", "이젤", "Easel", roomMat3, 40, 13, 1, 1, null),
                RoomItem("room_mirror", "전신거울", "Mirror", roomMat3, 50, 14, 1, 1, null),
                RoomItem("room_mongi_doll", "커다란 몽이 인형", "MongiDoll", roomMat3, 70, 15, 1, 1, null),
                Gramophone(RoomItem("room_gramophone", "축음기", "Gramophone", roomMat3, 80, 16, 1, 1, null), roomMat3),
                Side(Lit(RoomItem("room_desk", "글 쓰는 책상", "Desk", roomMat3, 90, 17, 2, 1, null), 0.62f, 1.7f, 0.8f), -0.36f, 0.10f),
                Tall(RoomItem("room_cupboard", "찻장", "Cupboard", roomMat3, 90, 18, 1, 1, null)),
                Aquarium(RoomItem("room_aquarium", "어항", "Aquarium", roomMat3, 120, 19, 1, 1, null), roomMat3, waterMat),
                Tall(Clock(RoomItem("room_clock", "괘종시계", "Clock", roomMat3, 130, 20, 1, 1, null), roomMat3)),
                Tall(RoomItem("room_piano", "피아노", "Piano", roomMat3, 195, 21, 2, 1, null)),
                Tall(Side(Lit(Fireplace(RoomItem("room_fireplace", "벽난로", "Fireplace", roomMat3, 210, 22, 2, 1, null), hearthMat), 0.36f, 3.2f, 1.2f), 0f, -0.32f)),
                // 벽지와 바닥. 무늬가 없는 것(처음 벽, 처음 마루)은 원래 모습 그대로예요
                SurfaceItem("wall_basic", "처음 벽", ShopItemKind.Wallpaper, null, 0, 0, 0xFFFFFF),
                SurfaceItem("wall_flower", "잔잔한 꽃무늬", ShopItemKind.Wallpaper, "Wall_Flower", 20, 1, 0xB3C69E),
                SurfaceItem("wall_stripe", "하늘색 줄무늬", ShopItemKind.Wallpaper, "Wall_Stripe", 20, 2, 0xF4F0E2),
                SurfaceItem("wall_leaf", "숲속 고사리", ShopItemKind.Wallpaper, "Wall_Leaf", 35, 3, 0x86A478),
                SurfaceItem("wall_brick", "하얀 벽돌", ShopItemKind.Wallpaper, "Wall_Brick", 40, 4, 0xB98659),
                SurfaceItem("wall_night", "별밤", ShopItemKind.Wallpaper, "Wall_Night", 50, 5, 0xEFE4CC),
                SurfaceItem("floor_basic", "처음 마루", ShopItemKind.Floor, null, 0, 0, 0xFFFFFF),
                SurfaceItem("floor_birch", "자작나무 마루", ShopItemKind.Floor, "Floor_Birch", 20, 1, 0xFFFFFF),
                SurfaceItem("floor_tile", "초록 체크 타일", ShopItemKind.Floor, "Floor_Tile", 35, 2, 0xFFFFFF),
                SurfaceItem("floor_herring", "호두나무 헤링본", ShopItemKind.Floor, "Floor_Herring", 40, 3, 0xFFFFFF),
                SurfaceItem("floor_hex", "테라코타 타일", ShopItemKind.Floor, "Floor_Hex", 40, 4, 0xFFFFFF),
                SurfaceItem("floor_carpet", "장미빛 카펫", ShopItemKind.Floor, "Floor_Carpet", 50, 5, 0xFFFFFF),
                // 정원 가구 12종 (1.0과 같은 이름표·가격). 뒤의 두 숫자는 걸을 때 부딪히는 크기(미터)
                GardenItem("furn_pot", "화분", "Pot", outdoorMat, 15, 0, 1, 1, 0.42f, 0.42f, true),
                GardenItem("furn_chair", "나무 의자", "Chair", outdoorMat, 20, 1, 1, 1, 0.5f, 0.5f, true),
                GardenItem("furn_mailbox", "우편함", "Mailbox", outdoorMat, 35, 2, 1, 1, 0.32f, 0.32f, false),
                GardenItem("furn_table", "둥근 탁자", "Table", outdoorMat, 50, 3, 1, 1, 0.66f, 0.66f, false),
                GardenItem("furn_lantern", "돌 등불", "Lantern", outdoorMat, 50, 4, 1, 1, 0.46f, 0.46f, false),
                GardenItem("furn_stonepath", "돌길", "StonePath", outdoorMat, 0, 5, 1, 1, 0f, 0f, false),
                GardenItem("furn_flowerbed", "꽃 화단", "FlowerBed", outdoorMat, 70, 6, 2, 1, 1.96f, 0.94f, false),
                GardenItem("furn_parasol", "파라솔", "Parasol", outdoorMat, 90, 7, 1, 1, 0.36f, 0.36f, false),
                GardenItem("furn_bookshelf", "책 나눔장", "Library", outdoorMat, 120, 8, 2, 1, 1.5f, 0.6f, false),
                GardenItem("furn_sofa", "흔들 그네", "Swing", outdoorMat, 130, 9, 2, 1, 1.86f, 0.78f, false),
                GardenItem("furn_pond", "작은 연못", "Pond", outdoorMat, 210, 10, 2, 2, 1.84f, 1.84f, false),
                GardenItem("furn_streetlamp", "가로등", "StreetLamp", outdoorMat, 80, 11, 1, 1, 0.3f, 0.3f, true),
                // 2.0에서 새로 만든 정원 가구 10종
                GardenItem("furn_fence", "나무 울타리", "Fence", outdoorMat2, 10, 12, 1, 1, 1f, 0.16f, false),
                GardenItem("furn_birdbath", "새 물그릇", "Birdbath", outdoorMat2, 40, 13, 1, 1, 0.46f, 0.46f, false),
                GardenItem("furn_barrow", "꽃 손수레", "Barrow", outdoorMat2, 70, 14, 2, 1, 1.1f, 0.5f, false),
                Lit(Moving(GardenItem("furn_campfire", "모닥불", "Campfire", outdoorMat2, 80, 15, 1, 1, 0.8f, 0.8f, false), "Campfire", "CampfireFlame", flameMat, Vector3.zero, false), 0.42f, 3.8f, 1.7f),
                Moving(GardenItem("furn_windmill", "작은 풍차", "Windmill", outdoorMat2, 120, 16, 1, 1, 0.62f, 0.62f, false), "Windmill", "WindmillBlades", outdoorMat2, new Vector3(0f, 0.95f, -0.30f), true),
                GardenItem("furn_topiary", "몽이 토피어리", "Topiary", outdoorMat2, 120, 17, 1, 1, 0.52f, 0.52f, false),
                Arch(GardenItem("furn_arch", "꽃 아치", "Arch", outdoorMat2, 130, 18, 2, 1, 1.74f, 0.46f, false)),
                GardenItem("furn_hammock", "해먹", "Hammock", outdoorMat2, 145, 19, 2, 1, 1.9f, 0.8f, false),
                GardenItem("furn_well", "우물", "Well", outdoorMat2, 180, 20, 1, 1, 0.88f, 0.88f, false),
                Lit(GardenItem("furn_tent", "작은 텐트", "Tent", outdoorMat2, 220, 21, 2, 2, 1.55f, 1.5f, false), 0.62f, 2.7f, 0f));

            // 캐릭터 꾸미기 (앞의 것은 1.0과 같은 이름·가격, 뒤에 새로 만든 것)
            catalog = MakeCatalog(
                KidItem("top_coat", "빨간 더플코트", AvatarSlot.Top, "Top_Coat", 0, 0, true),
                KidItem("top_tee", "산호색 티셔츠", AvatarSlot.Top, "Top_Tee", 0, 1),
                KidItem("top_apron", "정원사 앞치마", AvatarSlot.Top, "Top_Apron", 0, 2),
                KidItem("top_hoodie", "포근한 후드", AvatarSlot.Top, "Top_Hoodie", 50, 3),
                KidItem("top_overalls", "멜빵바지", AvatarSlot.Top, "Top_Overalls", 70, 4),
                KidItem("top_dress", "꽃무늬 원피스", AvatarSlot.Top, "Top_Dress", 80, 5),
                KidItem("top_raincoat", "노란 비옷", AvatarSlot.Top, "Top_Rain", 80, 6),
                KidItem("top_pajama", "별밤 잠옷", AvatarSlot.Top, "Top_Pajama", 90, 7),
                KidItem("top_sailor", "바다 세일러복", AvatarSlot.Top, "Top_Sailor", 80, 8),
                KidItem("top_knit", "눈꽃 스웨터", AvatarSlot.Top, "Top_Knit", 80, 9),
                KidItem("top_hanbok", "색동 한복", AvatarSlot.Top, "Top_Hanbok", 130, 10),
                KidItem("top_mongi", "몽이 옷", AvatarSlot.Top, "Top_Mongi", 130, 11),
                KidItem("hair_bob", "단발머리", AvatarSlot.Hair, "Hair_Bob", 0, 0, true),
                KidItem("hair_short", "짧은 머리", AvatarSlot.Hair, "Hair_Short", 0, 1),
                KidItem("hair_long", "긴 머리", AvatarSlot.Hair, "Hair_Long", 40, 2),
                KidItem("hair_bun", "올림머리", AvatarSlot.Hair, "Hair_Bun", 40, 3),
                KidItem("hair_ponytail", "하나로 묶은 머리", AvatarSlot.Hair, "Hair_Tail", 40, 4),
                KidItem("hair_braids", "양갈래 땋은 머리", AvatarSlot.Hair, "Hair_Braid", 50, 5),
                KidItem("hair_curly", "곱슬머리", AvatarSlot.Hair, "Hair_Curly", 50, 6),
                KidColor("haircolor_chestnut", "밤색", AvatarSlot.HairColor, hairMats, 0),
                KidColor("haircolor_black", "검정", AvatarSlot.HairColor, hairMats, 1),
                KidColor("haircolor_maple", "단풍", AvatarSlot.HairColor, hairMats, 2),
                KidColor("haircolor_honey", "꿀색", AvatarSlot.HairColor, hairMats, 3),
                KidColor("haircolor_ash", "재색", AvatarSlot.HairColor, hairMats, 4),
                KidColor("haircolor_lavender", "라벤더", AvatarSlot.HairColor, hairMats, 5),
                KidItem("hat_dandelion", "민들레 머리핀", AvatarSlot.Hat, "Hat_Pin", 0, 0, true),
                KidItem("hat_straw", "밀짚모자", AvatarSlot.Hat, "Hat_Straw", 0, 1),
                KidItem("hat_beanie", "털모자", AvatarSlot.Hat, "Hat_Beanie", 35, 2),
                KidItem("hat_ribbon", "리본 머리띠", AvatarSlot.Hat, "Hat_Ribbon", 35, 3),
                KidItem("hat_flower", "꽃관", AvatarSlot.Hat, "Hat_Flower", 50, 4),
                KidItem("hat_mongi", "몽이 모자", AvatarSlot.Hat, "Hat_Mongi", 90, 5),
                KidItem("face_freckles", "주근깨", AvatarSlot.Face, "Face_Freckles", 0, 0),
                KidItem("face_glasses", "동그란 안경", AvatarSlot.Face, "Face_Glasses", 20, 1),
                KidItem("face_bandage", "콧등 반창고", AvatarSlot.Face, "Face_Bandage", 10, 2),
                KidItem("face_star", "반짝 별 스티커", AvatarSlot.Face, "Face_Star", 15, 3),
                KidItem("face_square", "네모 뿔테 안경", AvatarSlot.Face, "Face_Square", 20, 4),
                KidItem("hand_flower", "들꽃 다발", AvatarSlot.Hand, "Hand_Flower", 20, 0),
                KidItem("hand_pinwheel", "바람개비", AvatarSlot.Hand, "Hand_Pinwheel", 35, 1),
                KidItem("hand_can", "물뿌리개", AvatarSlot.Hand, "Hand_Can", 40, 2),
                KidItem("hand_basket", "꽃바구니", AvatarSlot.Hand, "Hand_Basket", 50, 3),
                KidColor("skin_1", "밝은 피부", AvatarSlot.Skin, skinMats, 0),
                KidColor("skin_2", "보통 피부", AvatarSlot.Skin, skinMats, 1),
                KidColor("skin_3", "짙은 피부", AvatarSlot.Skin, skinMats, 2));

            // 몽이 꾸미기
            catalog = MakeCatalog(
                MongiItem("Sprout", "새싹", MongiSlot.Hat, 0, 0),
                MongiItem("Ribbon", "빨간 리본", MongiSlot.Hat, 15, 1),
                MongiItem("Straw", "밀짚모자", MongiSlot.Hat, 25, 2),
                MongiItem("Flower", "꽃 화관", MongiSlot.Hat, 30, 3),
                MongiItem("Beret", "산호 베레모", MongiSlot.Hat, 25, 4),
                MongiItem("Beanie", "방울 털모자", MongiSlot.Hat, 25, 5),
                MongiItem("Party", "고깔모자", MongiSlot.Hat, 20, 6),
                MongiItem("Frog", "개구리 모자", MongiSlot.Hat, 35, 7),
                MongiItem("Mushroom", "버섯 모자", MongiSlot.Hat, 35, 8),
                MongiItem("Night", "별 잠옷 모자", MongiSlot.Hat, 30, 9),
                MongiItem("Sailor", "선원 모자", MongiSlot.Hat, 35, 10),
                MongiItem("Chef", "요리사 모자", MongiSlot.Hat, 35, 11),
                MongiItem("Round", "동그란 안경", MongiSlot.Face, 20, 0),
                MongiItem("Gold", "금빛 안경", MongiSlot.Face, 25, 1),
                MongiItem("Sun", "까만 선글라스", MongiSlot.Face, 25, 2),
                MongiItem("Heart", "하트 안경", MongiSlot.Face, 30, 3),
                MongiItem("Star", "별 스티커", MongiSlot.Face, 15, 4),
                MongiItem("Mustache", "멋쟁이 수염", MongiSlot.Face, 20, 5),
                MongiItem("Scarf", "노란 스카프", MongiSlot.Neck, 0, 0, true),
                MongiItem("Check", "딸기 체크 스카프", MongiSlot.Neck, 15, 1),
                MongiItem("Stripe", "하늘 줄무늬 스카프", MongiSlot.Neck, 15, 2),
                MongiItem("Forest", "숲 물방울 스카프", MongiSlot.Neck, 15, 3),
                MongiItem("Lavender", "라벤더 물방울 스카프", MongiSlot.Neck, 15, 4),
                MongiItem("Knit", "뜨개 목도리", MongiSlot.Neck, 20, 5),
                MongiItem("Bow", "나비넥타이", MongiSlot.Neck, 20, 6),
                MongiItem("Bell", "방울 목걸이", MongiSlot.Neck, 20, 7),
                MongiItem("Lei", "꽃 목걸이", MongiSlot.Neck, 30, 8),
                MongiItem("Pearl", "조개 구슬 목걸이", MongiSlot.Neck, 30, 9),
                MongiItem("Vest", "하트 조끼", MongiSlot.Top, 35, 0),
                MongiItem("Apron", "민트 앞치마", MongiSlot.Top, 35, 1),
                MongiItem("Rain", "노란 우비", MongiSlot.Top, 35, 2),
                MongiItem("Hanbok", "분홍 배자", MongiSlot.Top, 40, 3),
                MongiItem("Sailor", "세일러 깃", MongiSlot.Top, 30, 4),
                MongiItem("Pack", "작은 배낭", MongiSlot.Back, 35, 0),
                MongiItem("Butterfly", "나비 날개", MongiSlot.Back, 45, 1),
                MongiItem("Bee", "꿀벌 날개", MongiSlot.Back, 35, 2),
                MongiItem("Angel", "하얀 날개", MongiSlot.Back, 45, 3),
                MongiItem("Turtle", "거북이 등딱지", MongiSlot.Back, 35, 4),
                MongiItem("Cape", "빨간 망토", MongiSlot.Back, 35, 5),
                MongiItem("Flower", "해바라기", MongiSlot.Hand, 15, 0),
                MongiItem("Balloon", "산호 풍선", MongiSlot.Hand, 20, 1),
                MongiItem("Lolly", "막대 사탕", MongiSlot.Hand, 15, 2),
                MongiItem("Pinwheel", "바람개비", MongiSlot.Hand, 20, 3),
                MongiItem("Leaf", "잎 우산", MongiSlot.Hand, 30, 4),
                MongiItem("Star", "별 지팡이", MongiSlot.Hand, 30, 5));

            GameObject homeGo = new GameObject("Home");
            ShopKeeper keeper = homeGo.AddComponent<ShopKeeper>();
            Set(keeper, "catalog", catalog);
            RoomFurniture furniture = homeGo.AddComponent<RoomFurniture>();
            Set(furniture, "keeper", keeper);
            Set(furniture, "room", roomGo.transform);
            RoomNav roomNav = homeGo.AddComponent<RoomNav>();
            Set(roomNav, "room", roomGo.transform);
            Set(roomNav, "furniture", furniture);
            RoomEditor decor = homeGo.AddComponent<RoomEditor>();
            Set(decor, "furniture", furniture);
            Set(decor, "mover", mover);
            Set(decor, "mongi", follower);
            Set(decor, "rig", rig);
            Set(decor, "cam", cam);
            Set(decor, "overlayMaterial", cellMat);
            Material coverMat = LoadOrCreate("MG_RoomCover", Shader.Find("MindGarden/RoomCover"), out _);
            coverMat.SetTexture("_ShadeMap", BakedTexture(HomeArt + "Covers/MG_Room_CoverShade.png"));
            EditorUtility.SetDirty(coverMat);
            Set(decor, "surfaces", MakeSurfaces(roomGo, keeper, coverMat));
            DecorUI decorUi = new GameObject("RoomDecorUI").AddComponent<DecorUI>();
            SetKit(decorUi);
            Set(decorUi, "editor", decor);
            Set(decorUi, "confirm", confirm);
            Set(decorUi, "sunSprite", IconSprite(GardenArt + "MG_Icon_Sunshine.png"));

            // 정원 가구: 밭과 같은 칸을 써요
            GardenFurniture outdoor = gardenGo.AddComponent<GardenFurniture>();
            Set(outdoor, "keeper", keeper);
            Set(outdoor, "plots", plots);
            Set(outdoor, "house", house);
            Set(nav, "furniture", outdoor);
            GardenDecorEditor outdoorEditor = gardenGo.AddComponent<GardenDecorEditor>();
            Set(outdoorEditor, "furniture", outdoor);

            // ---------- 추억 나무 ----------
            const string memoryArt = GardenArt + "Memory/";
            Texture2D memoryTex = BakedTexture(memoryArt + "MG_MemoryTree.png");
            Material memoryMat = PlantMat("MG_MemoryTree", plantShader, memoryTex, groundLight, 1f);
            memoryMat.SetFloat("_WindAmount", 0.8f);
            memoryMat.SetFloat("_Soft", 0.75f);
            memoryMat.SetFloat("_SnowTake", 0.5f);
            Material signMat = PlantMat("MG_MemorySign", plantShader, memoryTex, groundLight, 0f);       // 나무 그늘에 서 있어도 글이 잘 읽히게, 바닥의 그늘을 받지 않아요
            signMat.SetFloat("_Receive", 0.15f);
            signMat.SetFloat("_Warm", 0.6f);
            signMat.SetColor("_BaseColor", new Color(1.12f, 1.10f, 1.06f, 1f));
            signMat.SetFloat("_SnowTake", 0.3f);
            GameObject signGo = Place(memoryArt + "MG_MemorySign.fbx", null, "MG_MemorySign", Vector3.zero, 180f, signMat);      // 글이 적히는 면이 앞(-Z)을 보게
            GameObject signPrefab = PrefabUtility.SaveAsPrefabAsset(signGo, memoryArt + "MG_MemorySign.prefab");
            Object.DestroyImmediate(signGo);
            MemoryTree memory = new GameObject("MemoryTree").AddComponent<MemoryTree>();
            Set(memory, "skeleton", AssetDatabase.LoadAssetAtPath<TextAsset>(memoryArt + "MG_MemoryTree.bytes"));
            Set(memory, "material", memoryMat);
            Set(memory, "signPrefab", signPrefab);
            Set(memory, "font", MainFont);
            Set(memory, "plots", plots);
            Set(memory, "house", house);
            Set(memory, "trees", trees);
            Set(memory, "player", player.transform);
            Set(memory, "fx", fx);
            Set(memory, "messages", picker);
            Set(nav, "memory", memory);
            Set(plotEditor, "memory", memory);
            Set(outdoorEditor, "mover", mover);
            Set(outdoorEditor, "mongi", follower);
            Set(outdoorEditor, "rig", rig);
            Set(outdoorEditor, "cam", cam);
            Set(outdoorEditor, "overlayMaterial", cellMat);
            Set(outdoorEditor, "plotEditor", plotEditor);
            DecorUI outdoorUi = new GameObject("GardenDecorUI").AddComponent<DecorUI>();
            SetKit(outdoorUi);
            Set(outdoorUi, "editor", outdoorEditor);
            Set(outdoorUi, "confirm", confirm);
            Set(outdoorUi, "sunSprite", IconSprite(GardenArt + "MG_Icon_Sunshine.png"));
            Set(ui, "decor", outdoorEditor);
            Set(talk, "gardenDecor", outdoorEditor);

            HomeController home = homeGo.AddComponent<HomeController>();
            Set(home, "decor", decor);
            HomeUI homeUi = new GameObject("HomeUI").AddComponent<HomeUI>();
            SetKit(homeUi);
            Set(homeUi, "home", home);
            Set(homeUi, "editor", plotEditor);
            Set(homeUi, "note", note);
            Set(home, "house", house);
            Set(home, "mover", mover);
            Set(home, "mongi", follower);
            Set(home, "rig", rig);
            Set(home, "cam", cam);
            Set(home, "gardenMap", nav);
            Set(home, "roomMap", roomNav);
            Set(home, "ui", homeUi);
            Set(home, "confirm", confirm);
            Set(home, "messages", picker);
            Set(home, "room", roomGo.transform);
            Set(touch, "home", home);
            Set(talk, "home", home);
            Set(ui, "home", home);

            // ---------- 캐릭터 꾸미기 ----------
            AvatarLook look = pModel.AddComponent<AvatarLook>();
            Set(look, "keeper", keeper);
            Set(actions, "look", look);

            Set(mongiLook, "keeper", keeper);

            // 옷방: 방 모양을 빌려 쓰고, 꾸미는 동안에만 켜요
            GameObject dressing = new GameObject("DressingRoom");
            dressing.transform.position = new Vector3(260f, 0f, 0f);
            GameObject walls = Place(HomeArt + "MG_Room.fbx", dressing.transform, "MG_Room", Vector3.zero, HomeYaw, roomMat);
            foreach (Renderer wall in walls.GetComponentsInChildren<Renderer>()) wall.shadowCastingMode = ShadowCastingMode.Off;
            MakeSurfaces(dressing, keeper, coverMat);
            Place(HomeArt + "MG_Room_Dresser.fbx", dressing.transform, "Dresser", new Vector3(-0.35f, 0f, 1.62f), HomeYaw, moreMat);
            Place(HomeArt + "MG_Room_Plant.fbx", dressing.transform, "Plant", new Vector3(-1.62f, 0f, 1.62f), HomeYaw, moreMat);
            Place(HomeArt + "MG_Room_Armchair.fbx", dressing.transform, "Armchair", new Vector3(-1.55f, 0f, 0.35f), HomeYaw + 90f, moreMat);
            GameObject dollGo = new GameObject("Doll");
            dollGo.transform.SetParent(dressing.transform, false);
            dollGo.transform.localPosition = new Vector3(0.25f, 0f, -0.25f);
            dollGo.transform.localRotation = Quaternion.Euler(0f, 135f, 0f);
            GameObject dollModel = Place(Kid + ".fbx", dollGo.transform, "Visual", Vector3.zero, 0f, playerMat);
            DressKid(dollModel, skinMats[0], hairMats[0]);
            SetupAnimator(dollModel, playerAnim);
            AvatarLook doll = dollGo.AddComponent<AvatarLook>();
            Set(doll, "keeper", keeper);
            SetBool(doll, "followShop", false);
            GameObject friend = new GameObject("Mongi_Watching");
            friend.transform.SetParent(dressing.transform, false);
            friend.transform.localPosition = new Vector3(0.28f, 0f, 0.36f);
            friend.transform.localRotation = Quaternion.Euler(0f, 150f, 0f);
            GameObject friendModel = Place(Art + "Characters/MG_Pet_Mongi.fbx", friend.transform, "Visual", Vector3.zero, 0f, mongiMat);
            DressMongi(friendModel, mongiWearMat);
            SetupAnimator(friendModel, mongiAnim);
            MongiLook mongiDoll = friend.AddComponent<MongiLook>();
            Set(mongiDoll, "keeper", keeper);
            SetBool(mongiDoll, "followShop", false);
            dressing.SetActive(false);

            AvatarUI avatarUi = new GameObject("AvatarUI").AddComponent<AvatarUI>();
            SetKit(avatarUi);
            Set(avatarUi, "keeper", keeper);
            Set(avatarUi, "mover", mover);
            Set(avatarUi, "rig", rig);
            Set(avatarUi, "cam", cam);
            Set(avatarUi, "home", homeUi);
            Set(avatarUi, "stage", dressing);
            Set(avatarUi, "doll", doll);
            Set(avatarUi, "mongiDoll", mongiDoll);
            Set(avatarUi, "sun", sun);
            Set(avatarUi, "sunSprite", IconSprite(GardenArt + "MG_Icon_Sunshine.png"));
            Set(ui, "avatar", avatarUi);
            Set(talk, "avatar", avatarUi);

            // ---------- 반려동물 ----------
            PetKeeper petKeeper = new GameObject("Pets").AddComponent<PetKeeper>();
            Set(petKeeper, "keeper", keeper);
            Set(petKeeper, "catalog", MakePets(plantShader, groundLight));
            Set(petKeeper, "home", home);
            Set(petKeeper, "editor", plotEditor);
            Set(petKeeper, "gardenMap", nav);
            Set(petKeeper, "roomMap", roomNav);
            Set(petKeeper, "furniture", furniture);
            Set(petKeeper, "player", player.transform);
            Set(petKeeper, "room", roomGo.transform);
            PetUI petUi = new GameObject("PetUI").AddComponent<PetUI>();
            SetKit(petUi);
            Set(petUi, "pets", petKeeper);
            Set(petUi, "messages", picker);
            Set(petUi, "note", note);
            Set(petUi, "sunSprite", IconSprite(GardenArt + "MG_Icon_Sunshine.png"));
            Set(touch, "pets", petKeeper);
            Set(touch, "petUi", petUi);
            Set(ui, "pets", petUi);
            Set(talk, "pets", petKeeper);

            // ---------- 도감 ----------
            CodexUI codex = new GameObject("CodexUI").AddComponent<CodexUI>();
            SetKit(codex);
            Set(codex, "plants", plants_);
            Set(codex, "pets", petKeeper);
            Set(codex, "keeper", keeper);
            Set(codex, "mongiSprite", IconSprite(WalkArt + "MG_Icon_Mongi.png"));
            Set(ui, "codex", codex);

            // ---------- 서버 (친구 기능을 켰을 때만 움직여요) ----------
            GardenPublisher publisher = new GameObject("Server").AddComponent<GardenPublisher>();
            Set(publisher, "keeper", keeper);
            Set(publisher, "house", house);
            Set(publisher, "trees", trees);
            Set(publisher, "pets", petKeeper);
            FriendsUI friendsUi = new GameObject("FriendsUI").AddComponent<FriendsUI>();
            SetKit(friendsUi);
            Set(friendsUi, "keeper", keeper);
            Set(friendsUi, "note", note);
            Set(friendsUi, "confirm", confirm);
            Set(ui, "friends", friendsUi);

            // ---------- 설정 ----------
            BackupUI backupUi = new GameObject("BackupUI").AddComponent<BackupUI>();
            SetKit(backupUi);
            Set(backupUi, "messages", picker);
            SettingsUI settingsUi = new GameObject("SettingsUI").AddComponent<SettingsUI>();
            SetKit(settingsUi);
            Set(settingsUi, "mongi", talk);
            Set(settingsUi, "backup", backupUi);
            Set(settingsUi, "confirm", confirm);
            Set(settingsUi, "messages", picker);
            Set(ui, "settings", settingsUi);

            // 구글 계정 연결과 정원 저장
            CloudSave cloud = publisher.gameObject.AddComponent<CloudSave>();
            AccountUI accountUi = new GameObject("AccountUI").AddComponent<AccountUI>();
            SetKit(accountUi);
            Set(accountUi, "cloud", cloud);
            Set(settingsUi, "account", accountUi);
            const string hud = "Assets/Art/UI/Hud/MG_Hud_";
            Set(ui, "barSprite", BorderSprite(hud + "Bar.png", 115f));
            Set(ui, "badgeSprite", IconSprite(hud + "Badge.png"));
            SetObjects(ui, "icons", new[] { "Garden", "Shop", "Avatar", "Pets", "Codex", "Journal", "Cards", "Breathe", "Walk", "Friends", "Decor", "Out", "Settings", "Basket", "Photo" }
                .Select(n => (Object)IconSprite(hud + n + ".png")).ToArray());      // GardenEditUI의 Pic과 같은 순서

            // ---------- 수확물 바구니 ----------
            BasketUI basket = new GameObject("BasketUI").AddComponent<BasketUI>();
            SetKit(basket);
            Set(basket, "plants", plants_);
            Set(basket, "pets", petKeeper);
            Set(basket, "mongi", talk);
            Set(basket, "messages", picker);
            Set(basket, "mongiSprite", IconSprite(WalkArt + "MG_Icon_Mongi.png"));
            Set(ui, "basket", basket);

            // ---------- 도움받을 곳 ----------
            HelpUI help = new GameObject("HelpUI").AddComponent<HelpUI>();
            SetKit(help);
            Set(help, "numberFont", AssetDatabase.LoadAssetAtPath<Font>(NumberFontPath));
            Set(help, "confirm", confirm);
            Set(mood, "help", help);
            Set(journal, "help", help);
            Set(diaryWrite, "help", help);
            Set(settingsUi, "help", help);

            // ---------- 편의 기능 ----------
            QuickCareUI quick = new GameObject("QuickCareUI").AddComponent<QuickCareUI>();
            SetKit(quick);
            Set(quick, "care", touch);
            PlotMarksUI marks = new GameObject("PlotMarksUI").AddComponent<PlotMarksUI>();
            SetKit(marks);
            Set(marks, "plots", plots);
            Set(marks, "plants", plants_);
            Set(marks, "home", home);
            Set(marks, "editor", plotEditor);
            Set(marks, "treeSprite", IconSprite(hud + "Garden.png"));
            if (System.IO.File.Exists(hud + "Drop.png")) Set(marks, "dropSprite", IconSprite(hud + "Drop.png"));
            // ---------- 앱 잠금 ----------
            LockUI locker = new GameObject("LockUI").AddComponent<LockUI>();
            SetKit(locker);
            Set(locker, "journal", journal);
            Set(journal, "locker", locker);
            Set(settingsUi, "locker", locker);

            // ---------- 휴대폰 알림 ----------
            GardenNotices notices = new GameObject("GardenNotices").AddComponent<GardenNotices>();
            Set(notices, "plants", plants_);
            Set(notices, "mover", mover);
            Set(notices, "confirm", confirm);
            Set(notices, "messages", picker);
            Set(settingsUi, "notices", notices);
            Set(notices.gameObject.AddComponent<PushMail>(), "notices", notices);

            BackKey back = new GameObject("BackKey").AddComponent<BackKey>();
            Set(back, "home", home);
            Set(back, "editor", plotEditor);
            Set(back, "decor", outdoorEditor);
            Set(back, "breathe", breathe);
            Set(back, "confirm", confirm);

            // ---------- 튜토리얼 ----------
            TutorialUI tutorialUi = new GameObject("TutorialUI").AddComponent<TutorialUI>();
            SetKit(tutorialUi);
            Set(tutorialUi, "face", IconSprite(WalkArt + "MG_Icon_Mongi.png"));
            TutorialGuide guide = new GameObject("Tutorial").AddComponent<TutorialGuide>();
            Set(guide, "ui", tutorialUi);
            Set(guide, "editor", plotEditor);
            Set(guide, "plots", plots);
            Set(guide, "plants", plants_);
            Set(guide, "decor", outdoorEditor);
            Set(guide, "picker", picker);
            Set(guide, "home", home);
            Set(guide, "mover", mover);
            Set(guide, "mongi", follower);
            Set(guide, "rig", rig);
            Set(guide, "talk", talk);
            Set(guide, "petUi", petUi);
            Set(guide, "pets", petKeeper);
            Set(settingsUi, "guide", guide);

            // ---------- 추억 나무 들여다보기와 첫 안내 ----------
            MemoryTreeUI memoryUi = new GameObject("MemoryTreeUI").AddComponent<MemoryTreeUI>();
            SetKit(memoryUi);
            MemoryTreeGuide memoryGuide = memoryUi.gameObject.AddComponent<MemoryTreeGuide>();
            Set(memoryGuide, "bubble", tutorialUi);
            Set(memoryGuide, "ui", memoryUi);
            Set(memory, "home", home);
            Set(memoryUi, "tree", memory);
            Set(memoryUi, "guide", memoryGuide);
            Set(memoryUi, "rig", rig);
            Set(memoryUi, "cam", cam);
            Set(memoryUi, "mover", mover);
            Set(memoryUi, "locker", locker);
            Set(memoryUi, "book", book);
            Set(memoryUi, "write", diaryWrite);
            Set(memoryUi, "leafSprite", IconSprite("Assets/Art/UI/Stickers/MG_Sticker_Leaf.png"));
            Set(touch, "memory", memoryUi);
            Set(locker, "memory", memoryUi);
            Set(settingsUi, "memory", memoryUi);

            // ---------- 시작 화면 ----------
            AgeUI ageUi = new GameObject("AgeUI").AddComponent<AgeUI>();
            SetKit(ageUi);
            Set(ageUi, "leafSprite", IconSprite("Assets/Art/UI/Stickers/MG_Sticker_Leaf.png"));
            Set(accountUi, "age", ageUi);
            Set(friendsUi, "age", ageUi);
            new GameObject("NewsBoard").AddComponent<NewsBoard>();
            GiftBox giftBox = new GameObject("GiftBox").AddComponent<GiftBox>();
            Set(giftBox, "keeper", keeper);
            Set(giftBox, "plants", plants_);
            Set(giftBox, "sunSprite", IconSprite(GardenArt + "MG_Icon_Sunshine.png"));
            NewsUI newsUi = new GameObject("NewsUI").AddComponent<NewsUI>();
            SetKit(newsUi);
            Set(newsUi, "home", home);
            Set(newsUi, "box", giftBox);
            Set(newsUi, "editor", plotEditor);
            Set(newsUi, "mover", mover);
            Set(newsUi, "updateSprite", IconSprite("Assets/Art/UI/Stickers/MG_Sticker_Star.png"));
            Set(newsUi, "restSprite", IconSprite("Assets/Art/UI/Stickers/MG_Sticker_Tea.png"));
            Set(newsUi, "infoSprite", IconSprite("Assets/Art/UI/Stickers/MG_Sticker_Letter.png"));
            Set(settingsUi, "news", newsUi);
            UpdateUI updateUi = new GameObject("UpdateUI").AddComponent<UpdateUI>();
            SetKit(updateUi);
            Set(updateUi, "home", home);
            Set(updateUi, "editor", plotEditor);
            Set(updateUi, "mover", mover);
            Set(updateUi, "appSprite", IconSprite("Assets/Art/UI/MG_App_Badge.png"));
            TitleUI title = new GameObject("TitleUI").AddComponent<TitleUI>();
            SetKit(title);
            Set(title, "rig", rig);
            Set(title, "account", accountUi);
            Set(title, "news", newsUi);
            Set(title, "newsSprite", IconSprite("Assets/Art/UI/Stickers/MG_Sticker_Letter.png"));
            Set(title, "logo", AppLook.BoardLogo);

            // ---------- 시간대 하늘과 빛 ----------
            DayLight daylight = world.AddComponent<DayLight>();
            Set(daylight, "home", home);
            Set(daylight, "outdoor", outdoor);
            Set(daylight, "indoor", furniture);
            Set(daylight, "player", player.transform);
            Set(daylight, "room", roomGo.transform);
            Set(daylight, "avatar", avatarUi);
            Set(daylight, "cam", cam);

            // 날씨: 오늘의 마음을 따라 바뀌어요
            world.AddComponent<GardenWeather>();
            world.AddComponent<WeatherService>();       // 우리 동네 날씨 (지역을 골랐을 때만 물어봐요)
            WeatherUI weatherUi = new GameObject("WeatherUI").AddComponent<WeatherUI>();
            SetKit(weatherUi);
            Set(weatherUi, "editor", plotEditor);
            Set(weatherUi, "age", ageUi);
            SetObjects(weatherUi, "icons", new[] { "Sun", "Cloud", "Umbrella", "Cloud" }.Select(n => (Object)IconSprite("Assets/Art/UI/Stickers/MG_Sticker_" + n + ".png")).ToArray());
            WeatherFx weatherFx = new GameObject("WeatherFx").AddComponent<WeatherFx>();
            Set(weatherFx, "home", home);
            Set(weatherFx, "avatar", avatarUi);
            Set(weatherFx, "player", player.transform);
            string[] fallNames = { "snow", "rain", "petal", "splash" };       // MG_Weather 셰이더의 모양 번호 순서
            for (int i = 0; i < fallNames.Length; i++)
            {
                Material fall = LoadOrCreate("MG_Weather_" + fallNames[i], weatherShader, out _);
                fall.SetFloat("_Shape", i);
                EditorUtility.SetDirty(fall);
                Set(weatherFx, fallNames[i] + "Material", fall);
            }

            // 반딧불·꽃가루·불빛 번짐과 화면 분위기
            Material moteMat = LoadOrCreate("MG_Mote", glowShader, out _);
            moteMat.SetFloat("_Core", 0.8f);
            EditorUtility.SetDirty(moteMat);
            Material haloMat = LoadOrCreate("MG_Halo", glowShader, out _);
            haloMat.SetFloat("_Core", 0f);
            EditorUtility.SetDirty(haloMat);
            GardenAmbientFx ambient = new GameObject("GardenAmbientFx").AddComponent<GardenAmbientFx>();
            Set(ambient, "home", home);
            Set(ambient, "avatar", avatarUi);
            Set(ambient, "player", player.transform);
            Set(ambient, "cam", cam);
            Set(ambient, "moteMaterial", moteMat);
            Set(ambient, "haloMaterial", haloMat);
            UseLeafImport(GardenArt + "Butterflies/MG_Butterfly.png");
            Material flyMat = PlantMat("MG_Butterfly", plantShader, AssetDatabase.LoadAssetAtPath<Texture2D>(GardenArt + "Butterflies/MG_Butterfly.png"), groundLight, 0f);
            Holes(flyMat);
            flyMat.SetFloat("_Soft", 1f);
            GardenButterflies butterflies = new GameObject("Butterflies").AddComponent<GardenButterflies>();
            Set(butterflies, "plots", plots);
            Set(butterflies, "plants", plants_);
            Set(butterflies, "home", home);
            Set(butterflies, "avatar", avatarUi);
            SetObjects(butterflies, "models", Enumerable.Range(1, 4).Select(n =>
            {
                string path = GardenArt + "Butterflies/MG_Butterfly_" + n;
                GameObject fly = Place(path + ".fbx", null, "MG_Butterfly_" + n, Vector3.zero, 0f, flyMat);
                Object saved = PrefabUtility.SaveAsPrefabAsset(fly, path + ".prefab");
                Object.DestroyImmediate(fly);
                return saved;
            }).ToArray());
            // ---------- 산책 초원 ----------
            MeadowController walk = new GameObject("Walk").AddComponent<MeadowController>();
            WalkUI walkUi = new GameObject("WalkUI").AddComponent<WalkUI>();
            SetKit(walkUi);
            Set(walkUi, "walk", walk);
            Set(walkUi, "pets", petKeeper);
            Set(walkUi, "messages", picker);
            Set(walkUi, "player", mover.transform);
            Set(walkUi, "cam", cam);
            Set(walkUi, "mapSprite", IconSprite(WalkArt + "MG_Walk_Minimap.png"));
            Set(walkUi, "markerSprite", IconSprite(WalkArt + "MG_Walk_Marker.png"));
            Set(walkUi, "teaSignSprite", IconSprite(WalkArt + "MG_Walk_Mark_TeaSign.png"));
            Set(walkUi, "teaHouseSprite", IconSprite(WalkArt + "MG_Walk_Mark_Tea.png"));
            Set(walkUi, "greenSignSprite", IconSprite(WalkArt + "MG_Walk_Mark_GreenSign.png"));
            Set(walkUi, "greenHouseSprite", IconSprite(WalkArt + "MG_Walk_Mark_Green.png"));
            Set(walkUi, "pierSignSprite", IconSprite(WalkArt + "MG_Walk_Mark_PierSign.png"));
            Set(walkUi, "pierSprite", IconSprite(WalkArt + "MG_Walk_Mark_Pier.png"));
            Set(walkUi, "dinerSignSprite", IconSprite(WalkArt + "MG_Walk_Mark_DinerSign.png"));
            Set(walkUi, "dinerSprite", IconSprite(WalkArt + "MG_Walk_Mark_Diner.png"));
            Set(walkUi, "mongiIcon", IconSprite(WalkArt + "MG_Icon_Mongi.png"));
            Set(walkUi, "stickBase", IconSprite(WalkArt + "MG_Walk_Stick_Base.png"));
            Set(walkUi, "stickKnob", IconSprite(WalkArt + "MG_Walk_Stick_Knob.png"));
            Set(walkUi, "cardSprite", BorderSprite(WalkArt + "MG_Walk_Card.png", 34f));
            GameObject walkRoot = MakeMeadow(walk, plantShader, groundLight, outdoorMat, flowers, mask, mover.transform);
            Set(walk, "gardenMap", nav);
            Set(walk, "home", home);
            Set(walk, "curtain", homeUi);
            Set(walk, "editor", plotEditor);
            Set(walk, "mover", mover);
            Set(walk, "mongi", follower);
            Set(walk, "pets", petKeeper);
            Set(walk, "rig", rig);
            Set(walk, "cam", cam);
            Set(walk, "sun", sun);
            Set(walk, "ui", walkUi);
            Set(walk, "confirm", confirm);
            WalkRest rest = walkRoot.AddComponent<WalkRest>();
            Set(rest, "nav", walkRoot.GetComponent<MeadowNav>());
            Set(rest, "mover", mover);
            Set(rest, "mongi", follower);
            Set(rest, "pets", petKeeper);
            Set(rest, "rig", rig);
            Set(rest, "ui", walkUi);
            Set(rest, "animator", pAnim);
            Set(walk, "rest", rest);
            Transform gardenBench = statics.transform.Find("Bench");
            if (gardenBench != null)
            {
                WalkRest seat = new GameObject("GardenBench").AddComponent<WalkRest>();
                seat.transform.position = gardenBench.position;
                SetBool(seat, "garden", true);
                Set(seat, "nav", nav);
                Set(seat, "mover", mover);
                Set(seat, "mongi", follower);
                Set(seat, "pets", petKeeper);
                Set(seat, "rig", rig);
                Set(seat, "ui", walkUi);
                Set(seat, "animator", pAnim);
                Set(touch, "bench", seat);
            }

            // ---------- 사진 찍기 ----------
            PhotoPose pose = player.AddComponent<PhotoPose>();
            Set(pose, "animator", pAnim);
            Set(pose, "mongi", follower);
            PhotoUI photo = new GameObject("PhotoUI").AddComponent<PhotoUI>();
            SetKit(photo);
            Set(photo, "mover", mover);
            Set(photo, "pose", pose);
            Set(photo, "mongi", follower);
            Set(photo, "rig", rig);
            Set(photo, "cam", cam);
            Set(photo, "home", home);
            Set(photo, "shutterSprite", IconSprite(PhotoArt + "MG_Photo_Shutter.png"));
            SetObjects(photo, "frames", new[] { "Instant", "Flower", "Mongi" }.Select(n => (Object)IconSprite(PhotoArt + "MG_Photo_" + n + ".png")).ToArray());
            SetObjects(photo, "thumbs", new[] { "Plain", "Instant", "Flower", "Mongi" }.Select(n => (Object)IconSprite(PhotoArt + "MG_Photo_Thumb_" + n + ".png")).ToArray());
            Set(ui, "photo", photo);
            Set(diaryEdit, "photos", photo);
            Set(walkUi, "photo", photo);
            Set(walkUi, "photoIcon", IconSprite(hud + "Photo.png"));
            Set(walkUi, "badgeSprite", IconSprite(hud + "Badge.png"));
            Set(walkUi, "rest", rest);

            // ---------- 정원 손님 ----------
            GardenGuests guests = new GameObject("GardenGuests").AddComponent<GardenGuests>();
            SetObjects(guests, "kinds", new Object[]
            {
                MakePet("hedgehog", "고슴도치", "떨어진 열매 냄새를 잘 맡아요", "Hedgehog", PetGait.Walk, 0.34f, 4f, 6f, plantShader, groundLight, "갈색"),
                MakePet("squirrel", "다람쥐", "볼에 무언가를 자꾸 숨겨요", "Squirrel", PetGait.Walk, 0.7f, 3f, 8f, plantShader, groundLight, "밤색"),
                MakePet("bluebird", "파랑새", "높은 꽃 위에서 노래를 불러요", "Bluebird", PetGait.Hop, 0.45f, 5f, 9f, plantShader, groundLight, "하늘색"),
                MakePet("frog", "개구리", "잎 모자를 쓰고 다녀요", "Frog", PetGait.Hop, 0.5f, 3f, 6f, plantShader, groundLight, "초록"),
                MakePet("fox", "여우", "조심스럽지만 향기로운 것을 좋아해요", "Fox", PetGait.Walk, 0.55f, 2f, 14f, plantShader, groundLight, "주황"),
            });
            Set(guests, "pets", petKeeper);
            Set(guests, "plots", plots);
            Set(guests, "plants", plants_);
            Set(guests, "trees", trees);
            Set(guests, "home", home);
            Set(guests, "map", nav);
            Set(guests, "messages", picker);
            GuestUI guestUi = new GameObject("GuestUI").AddComponent<GuestUI>();
            SetKit(guestUi);
            Set(guestUi, "guests", guests);
            Set(guestUi, "photo", photo);
            Set(touch, "guests", guestUi);
            Set(codex, "guests", guests);

            // 산책길의 작은 발견
            FindUI findUi = new GameObject("FindUI").AddComponent<FindUI>();
            SetKit(findUi);
            Material findMat = PlantMat("MG_WalkFinds", plantShader, BakedTexture(WalkArt + "Finds/MG_Walk_Finds.png"), groundLight, 0f);
            findMat.SetFloat("_SnowTake", 0.2f);
            EditorUtility.SetDirty(findMat);
            WalkFinds finds = walkRoot.AddComponent<WalkFinds>();
            Set(finds, "nav", walkRoot.GetComponent<MeadowNav>());
            Set(finds, "mover", mover);
            Set(finds, "actions", actions);
            Set(finds, "plants", plants_);
            Set(finds, "ui", walkUi);
            Set(finds, "card", findUi);
            Set(finds, "cam", cam);
            Set(finds, "sparkle", IconSprite(WalkArt + "Finds/MG_Find_Sparkle.png"));
            SetObjects(finds, "icons", FindFiles.Select(n => (Object)IconSprite(WalkArt + "Finds/MG_Icon_Find_" + n + ".png")).ToArray());
            SetObjects(finds, "models", FindFiles.Select(n =>
            {
                string path = WalkArt + "Finds/MG_Find_" + n;
                GameObject go = Place(path + ".fbx", null, "MG_Find_" + n, Vector3.zero, 0f, findMat);
                Object saved = PrefabUtility.SaveAsPrefabAsset(go, path + ".prefab");
                Object.DestroyImmediate(go);
                return saved;
            }).ToArray());
            Set(walk, "finds", finds);
            Set(walkUi, "finds", finds);
            Set(codex, "finds", finds);

            // ---------- 친구 정원 놀러 가기 ----------
            GameObject visitGo = new GameObject("Visit");
            VisitController visit = visitGo.AddComponent<VisitController>();
            VisitNav visitNav = visitGo.AddComponent<VisitNav>();
            GameObject palGo = new GameObject("VisitFriend");
            GameObject palModel = Place(Kid + ".fbx", palGo.transform, "Visual", Vector3.zero, 0f, playerMat);
            DressKid(palModel, skinMats[0], hairMats[0]);
            Animator palAnim = SetupAnimator(palModel, playerAnim);
            AvatarLook palLook = palGo.AddComponent<AvatarLook>();
            Set(palLook, "keeper", keeper);
            SetBool(palLook, "followShop", false);
            VisitFriend pal = palGo.AddComponent<VisitFriend>();
            Set(pal, "look", palLook);
            Set(pal, "animator", palAnim);
            Set(pal, "player", mover.transform);
            VisitUI visitUi = new GameObject("VisitUI").AddComponent<VisitUI>();
            SetKit(visitUi);
            Set(visitUi, "visit", visit);
            Set(visitUi, "photo", photo);
            Set(photo, "visit", visit);
            Set(visit, "plots", plots);
            Set(visit, "plants", plants_);
            Set(visit, "trees", trees);
            Set(visit, "house", house);
            Set(visit, "furniture", outdoor);
            Set(visit, "gardenMap", nav);
            Set(visit, "nav", visitNav);
            Set(visit, "gate", new SerializedObject(walk).FindProperty("gate").objectReferenceValue);
            Set(visit, "home", home);
            Set(visit, "curtain", homeUi);
            Set(visit, "editor", plotEditor);
            Set(visit, "keeper", keeper);
            Set(visit, "mover", mover);
            Set(visit, "mongi", follower);
            Set(visit, "pets", petKeeper);
            Set(visit, "rig", rig);
            Set(visit, "cam", cam);
            Set(visit, "friend", pal);
            Set(visit, "ui", visitUi);
            Set(visit, "confirm", confirm);
            Set(friendsUi, "visit", visit);

            // ---------- 우편함과 방명록 ----------
            GuestbookUI greetings = new GameObject("GuestbookUI").AddComponent<GuestbookUI>();
            SetKit(greetings);
            Set(greetings, "catalog", MakeGuestbook());
            Set(greetings, "visit", visit);
            Set(greetings, "pets", petKeeper);
            Set(greetings, "confirm", confirm);
            Set(greetings, "messages", picker);
            Set(greetings, "news", newsUi);

            // ---------- 나중의 나에게 쓰는 편지 ----------
            LetterUI letterUi = new GameObject("LetterUI").AddComponent<LetterUI>();
            SetKit(letterUi);
            SetObjects(letterUi, "stickers", new[] { "Flower", "Cloud", "Moon", "Leaf" }.Select(n => (Object)IconSprite("Assets/Art/UI/Stickers/MG_Sticker_" + n + ".png")).ToArray());
            SetObjects(letterUi, "envelopes", Enumerable.Range(1, Letters.Papers).Select(i => (Object)IconSprite(LetterArt + "MG_Letter_Env_" + i + ".png")).ToArray());
            SetObjects(letterUi, "whenIcons", new[] { "Clover", "Moon", "Flower", "Sun", "Leaf", "Cloud", "Heart", "Star" }.Select(n => (Object)IconSprite("Assets/Art/UI/Stickers/MG_Sticker_" + n + ".png"))
                .Concat(new[] { (Object)IconSprite(WalkArt + "MG_Icon_Mongi.png") }).ToArray());
            Set(letterUi, "cardSprite", BorderSprite(WalkArt + "MG_Walk_Card.png", 34f));
            Set(letterUi, "mongiSprite", IconSprite(WalkArt + "MG_Icon_Mongi.png"));
            Set(letterUi, "confirm", confirm);
            Set(letterUi, "messages", picker);
            Set(letterUi, "help", help);
            Set(letterUi, "locker", locker);
            Set(letterUi, "diary", diaryWrite);
            Set(locker, "letters", letterUi);
            Set(greetings, "letters", letterUi);
            Set(walkUi, "letters", letterUi);
            Material mailMat = PlantMat("MG_Mailbox", plantShader, BakedTexture(GardenArt + "Mailbox/MG_Mailbox.png"), groundLight, 0f);
            mailMat.SetFloat("_Warm", 0.45f);
            mailMat.SetFloat("_SnowTake", 0.9f);
            mailMat.SetFloat("_Receive", 0f);
            GameObject mailGo = new GameObject("Mailbox");
            mailGo.transform.SetPositionAndRotation(MailboxAt(mask, GateAngle(mask)), Quaternion.identity);
            // 앞(-Z)이 화면 쪽을 보되, 정원 가운데로 살짝 돌아서요
            Vector3 front = Vector3.back * 1.4f - mailGo.transform.position.normalized;
            mailGo.transform.rotation = Quaternion.LookRotation(-new Vector3(front.x, 0f, Mathf.Min(front.z, -0.5f)));
            Place(GardenArt + "Mailbox/MG_Mailbox.fbx", mailGo.transform, "Box", Vector3.zero, HomeYaw, mailMat);
            GameObject flagGo = new GameObject("Flag");
            flagGo.transform.SetParent(mailGo.transform, false);
            flagGo.transform.localPosition = new Vector3(0.142f, 0.635f, 0.045f);
            Place(GardenArt + "Mailbox/MG_Mailbox_Flag.fbx", flagGo.transform, "MG_Mailbox_Flag", Vector3.zero, HomeYaw, mailMat);
            flagGo.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            Mailbox mailbox = mailGo.AddComponent<Mailbox>();
            Set(mailbox, "flag", flagGo.transform);
            Set(mailbox, "mover", mover);
            Set(mailbox, "book", greetings);
            Set(touch, "mailbox", mailbox);
            MailboxUI mailUi = new GameObject("MailboxUI").AddComponent<MailboxUI>();
            SetKit(mailUi);
            Set(mailUi, "mailbox", mailbox);
            Set(mailUi, "book", greetings);
            Set(mailUi, "home", home);
            Set(mailUi, "editor", plotEditor);
            Set(mailUi, "bubbleSprite", IconSprite(GardenArt + "Mailbox/MG_Mail_Bubble.png"));
            Set(visit, "mailbox", mailbox);
            Set(visit, "book", greetings);
            Set(visitUi, "book", greetings);
            Set(greetings, "plants", plants_);
            GiftUI giftUi = new GameObject("GiftUI").AddComponent<GiftUI>();
            SetKit(giftUi);
            Set(giftUi, "visit", visit);
            Set(giftUi, "plants", plants_);
            Set(giftUi, "book", greetings);
            Set(giftUi, "messages", picker);
            Set(visitUi, "gift", giftUi);
            Set(friendsUi, "book", greetings);

            // ---------- 몽이의 부탁 ----------
            GameObject wishGo = new GameObject("MongiWishes");
            MongiWishes wishes = wishGo.AddComponent<MongiWishes>();
            Set(wishes, "plants", plants_);
            Set(wishes, "pets", petKeeper);
            Set(wishes, "keeper", keeper);
            Set(wishes, "home", home);
            Set(wishes, "gardenDecor", outdoorEditor);
            Set(wishes, "avatar", avatarUi);
            Set(wishes, "book", greetings);
            Set(wishes, "messages", picker);
            WishUI wishUi = new GameObject("WishUI").AddComponent<WishUI>();
            SetKit(wishUi);
            Set(wishUi, "wishes", wishes);
            Set(wishUi, "plants", plants_);
            Set(wishUi, "mongi", follower);
            Set(wishUi, "talk", talk);
            Set(wishUi, "home", home);
            Set(wishUi, "editor", plotEditor);
            Set(wishUi, "avatar", avatarUi);
            Set(wishUi, "photo", photo);
            Set(wishUi, "breathe", breathe);
            Set(wishUi, "cards", cards);
            Set(wishUi, "friends", friendsUi);
            Set(wishUi, "shop", shop);
            Set(wishUi, "rare", rareUi);
            Set(wishUi, "bubbleSprite", IconSprite("Assets/Art/UI/Wish/MG_Wish_Bubble.png"));
            Set(wishUi, "mongiSprite", IconSprite(WalkArt + "MG_Icon_Mongi.png"));
            Set(wishUi, "sunSprite", IconSprite(GardenArt + "MG_Icon_Sunshine.png"));
            SetObjects(wishUi, "icons", WishUI.IconNames.Select(n => (Object)IconSprite(n.StartsWith("Hud_") ? "Assets/Art/UI/Hud/MG_" + n + ".png" : "Assets/Art/UI/Stickers/MG_Sticker_" + n + ".png")).ToArray());
            Set(touch, "visit", visit);
            Set(touch, "walk", walk);

            // ---------- 몽이의 꿈: 꿈 수첩과 연못 ----------
            Material pondMat = PlantMat("MG_Pond", plantShader, BakedTexture(DreamArt + "MG_Pond.png"), groundLight, 0f);
            pondMat.SetFloat("_GlowKind", 1f);      // 밤에 등불이 켜져요
            pondMat.SetFloat("_SnowTake", 0.7f);
            pondMat.SetFloat("_Warm", 0.3f);
            Material fishMat = PlantMat("MG_Fish", plantShader, BakedTexture(DreamArt + "MG_Fish.png"), groundLight, 0f);
            fishMat.SetFloat("_Receive", 0.3f);
            fishMat.SetFloat("_Warm", 0.5f);
            EditorUtility.SetDirty(pondMat);
            EditorUtility.SetDirty(fishMat);
            Material walkProps = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Prototype/MG_WalkProps.mat");

            DreamUI dreamUi = new GameObject("DreamUI").AddComponent<DreamUI>();
            SetKit(dreamUi);
            Set(dreamUi, "plants", plants_);
            Set(dreamUi, "home", home);
            Set(dreamUi, "messages", picker);
            Set(dreamUi, "bookSprite", IconSprite(DreamArt + "MG_Dream_Book.png"));
            Set(dreamUi, "sunSprite", IconSprite(GardenArt + "MG_Icon_Sunshine.png"));
            Set(dreamUi, "flowerSprite", IconSprite("Assets/Art/UI/Stickers/MG_Sticker_Flower.png"));
            Set(dreamUi, "cropSprite", IconSprite(hud + "Basket.png"));
            Set(dreamUi, "cardSprite", BorderSprite(WalkArt + "MG_Walk_Card.png", 34f));
            SetObjects(dreamUi, "drawings", new[] { "Pond", "Tea", "Green", "Pier", "Diner" }.Select(n => (Object)IconSprite(DreamArt + "MG_Dream_" + n + ".png")).ToArray());
            SetObjects(dreamUi, "pondStages", new[] { 1, 2, 3 }.Select(n => (Object)IconSprite(DreamArt + "MG_Dream_Pond_" + n + ".png")).ToArray());

            DreamStory dreamStory = new GameObject("DreamStory").AddComponent<DreamStory>();
            Set(dreamStory, "paper", tutorialUi);
            Set(dreamStory, "curtain", homeUi);
            Set(dreamStory, "home", home);
            Set(dreamStory, "mover", mover);
            Set(dreamStory, "mongi", follower);
            Set(dreamStory, "rig", rig);
            Set(dreamStory, "fx", fx);
            Set(dreamStory, "book", dreamUi);
            GameObject noteHolder = new GameObject("DreamNote");
            Place(DreamArt + "MG_Dream_Note.fbx", noteHolder.transform, "Note", Vector3.zero, HomeYaw, pondMat);
            Set(dreamStory, "note", noteHolder);

            PondFish pondFish = walkRoot.AddComponent<PondFish>();
            Set(pondFish, "ui", dreamUi);
            SetObjects(pondFish, "icons", DreamBook.Fish.Select(f => (Object)IconSprite(DreamArt + "MG_Icon_Fish_" + f.id + ".png")).ToArray());
            SetObjects(pondFish, "models", DreamBook.Fish.Select(f =>
            {
                string path = DreamArt + "MG_Fish_" + f.id;
                GameObject fishHolder = new GameObject("MG_Fish_" + f.id);
                NoShadow(Place(path + ".fbx", fishHolder.transform, "Model", Vector3.zero, 0f, fishMat));
                Object saved = PrefabUtility.SaveAsPrefabAsset(fishHolder, path + ".prefab");
                Object.DestroyImmediate(fishHolder);
                return saved;
            }).ToArray());
            Set(codex, "fish", pondFish);

            PondDream pond = walkRoot.AddComponent<PondDream>();
            Set(pond, "nav", walkRoot.GetComponent<MeadowNav>());
            Set(pond, "rest", rest);
            Set(pond, "fish", pondFish);
            Set(pond, "story", dreamStory);
            Set(pond, "book", dreamUi);
            Set(pond, "curtain", homeUi);
            Set(pond, "mover", mover);
            Set(pond, "mongi", follower);
            Set(pond, "rig", rig);
            Set(pond, "cam", cam);
            Set(pond, "fx", fx);
            Set(pond, "ui", walkUi);
            GameObject[] pondParts = new[] { 0, 1, 2, 3 }.Select(n => Place(DreamArt + "MG_Pond_" + n + ".fbx", walkRoot.transform, "Pond_" + n, Vector3.zero, HomeYaw, pondMat)).ToArray();
            // 데크를 눌러 걸어갈 수 있게. 자리는 MeadowNav.DeckAt과 같아요
            foreach (Vector4 b in new[] { new Vector4(-7.21f, -3.3f, 1.72f, 2.34f), new Vector4(-5.4f, -3.3f, 1.9f, 1.24f) })
            {
                GameObject floor = new GameObject("Floor");
                floor.transform.SetParent(walkRoot.transform, false);
                floor.transform.localPosition = new Vector3(b.x, MeadowNav.DeckTop - 0.05f, b.y);
                floor.AddComponent<BoxCollider>().size = new Vector3(b.z, 0.1f, b.w);
                floor.transform.SetParent(pondParts[2].transform, true);
            }
            SetObjects(pond, "stages", pondParts.Cast<Object>().ToArray());
            Set(pond, "old", Place(DreamArt + "MG_Pond_Old.fbx", walkRoot.transform, "PondPlants_Old", Vector3.zero, HomeYaw, walkProps));
            Set(pond, "water", walkRoot.transform.Find("Water").GetComponentInChildren<Renderer>());
            Set(walk, "pond", pond);

            // ---------- 몽이의 꿈: 몽이네 찻집 ----------
            Material teaMat = PlantMat("MG_Tea", plantShader, BakedTexture(DreamArt + "MG_Tea.png"), groundLight, 0f);
            teaMat.SetFloat("_GlowKind", 1f);       // 밤에 전등과 창문이 켜져요
            teaMat.SetFloat("_SnowTake", 0.7f);
            teaMat.SetFloat("_Warm", 0.45f);
            teaMat.SetFloat("_Receive", 0.8f);
            EditorUtility.SetDirty(teaMat);
            TeaUI teaUi = new GameObject("TeaUI").AddComponent<TeaUI>();
            SetKit(teaUi);
            Set(teaUi, "plants", plants_);
            Set(teaUi, "mongiSprite", IconSprite(WalkArt + "MG_Icon_Mongi.png"));
            Set(teaUi, "letterSprite", IconSprite("Assets/Art/UI/Stickers/MG_Sticker_Letter.png"));
            SetObjects(teaUi, "icons", Enumerable.Range(1, TeaBook.Menu.Length).Select(n => (Object)IconSprite(DreamArt + "MG_Dish_" + n + ".png")).ToArray());
            SetObjects(dreamUi, "teaStages", new[] { 1, 2, 3 }.Select(n => (Object)IconSprite(DreamArt + "MG_Dream_Tea_" + n + ".png")).ToArray());
            Set(codex, "tea", teaUi);
            Set(giftUi, "tea", teaUi);
            Set(greetings, "tea", teaUi);

            TeaHouse teaHouse = walkRoot.AddComponent<TeaHouse>();
            Set(teaHouse, "nav", walkRoot.GetComponent<MeadowNav>());
            Set(teaHouse, "grass", walkRoot.GetComponent<MeadowGrass>());
            Set(teaHouse, "rest", rest);
            Set(teaHouse, "story", dreamStory);
            Set(teaHouse, "book", dreamUi);
            Set(teaHouse, "counter", teaUi);
            Set(teaHouse, "curtain", homeUi);
            Set(teaHouse, "mover", mover);
            Set(teaHouse, "mongi", follower);
            Set(teaHouse, "pets", petKeeper);
            Set(teaHouse, "guests", guests);
            Set(teaHouse, "plants", plants_);
            Set(teaHouse, "rig", rig);
            Set(teaHouse, "cam", cam);
            Set(teaHouse, "fx", fx);
            Set(teaHouse, "ui", walkUi);
            Set(teaHouse, "mongiSprite", IconSprite(WalkArt + "MG_Icon_Mongi.png"));
            Set(teaHouse, "steamMaterial", haloMat);
            GameObject[] teaParts = new[] { "0", "Base", "1", "2", "3" }.Select(n => Place(DreamArt + "MG_Tea_" + n + ".fbx", walkRoot.transform, "Tea_" + n, Vector3.zero, HomeYaw, teaMat)).ToArray();
            GameObject teaFloor = new GameObject("TeaFloor");       // 마루를 눌러 걸어갈 수 있게
            teaFloor.transform.SetParent(walkRoot.transform, false);
            teaFloor.transform.localPosition = TeaHouse.At(0f, TeaHouse.Floor - 0.05f, -1.73f);
            teaFloor.transform.localRotation = Quaternion.Euler(0f, TeaHouse.Yaw, 0f);
            teaFloor.AddComponent<BoxCollider>().size = new Vector3(3f, 0.1f, 1.66f);
            teaFloor.transform.SetParent(teaParts[4].transform, true);
            SetObjects(teaHouse, "parts", teaParts.Cast<Object>().ToArray());
            Set(walk, "tea", teaHouse);

            // ---------- 몽이의 꿈: 유리 온실 ----------
            Material greenMat = PlantMat("MG_Green", plantShader, BakedTexture(DreamArt + "MG_Green.png"), groundLight, 0f);
            greenMat.SetFloat("_GlowKind", 1f);     // 밤에 줄 전구가 켜져요
            greenMat.SetFloat("_SnowTake", 0.6f);
            greenMat.SetFloat("_Warm", 0.45f);
            greenMat.SetFloat("_Receive", 0.8f);
            EditorUtility.SetDirty(greenMat);
            Material glassMat = LoadOrCreate("MG_Glass", Shader.Find("MindGarden/Glass"), out _);
            Material pottedMat = LeafMat("MG_Plants_Flowers", plantShader, groundLight, "MG_Green_Plants");      // 화분의 꽃: 안쪽이라 바람과 눈을 덜 받아요
            pottedMat.SetFloat("_Surface", 0f);
            pottedMat.SetFloat("_WindAmount", 0.12f);
            pottedMat.SetFloat("_SnowTake", 0f);
            EditorUtility.SetDirty(pottedMat);
            GreenUI greenUi = new GameObject("GreenUI").AddComponent<GreenUI>();
            SetKit(greenUi);
            Set(greenUi, "plants", plants_);
            Set(greenUi, "mongiSprite", IconSprite(WalkArt + "MG_Icon_Mongi.png"));
            Set(greenUi, "cardSprite", BorderSprite(WalkArt + "MG_Walk_Card.png", 34f));
            Set(greenUi, "tapeSprite", IconSprite("Assets/Art/UI/Diary/MG_Tape_plain.png"));
            SetObjects(dreamUi, "greenStages", new[] { 1, 2, 3 }.Select(n => (Object)IconSprite(DreamArt + "MG_Dream_Green_" + n + ".png")).ToArray());

            GreenHouse greenHouse = walkRoot.AddComponent<GreenHouse>();
            Set(greenHouse, "nav", walkRoot.GetComponent<MeadowNav>());
            Set(greenHouse, "grass", walkRoot.GetComponent<MeadowGrass>());
            Set(greenHouse, "story", dreamStory);
            Set(greenHouse, "book", dreamUi);
            Set(greenHouse, "table", greenUi);
            Set(greenHouse, "curtain", homeUi);
            Set(greenHouse, "mover", mover);
            Set(greenHouse, "mongi", follower);
            Set(greenHouse, "plants", plants_);
            Set(greenHouse, "rig", rig);
            Set(greenHouse, "cam", cam);
            Set(greenHouse, "fx", fx);
            Set(greenHouse, "ui", walkUi);
            GameObject[] greenParts = new[] { "0", "Base", "1", "Frame", "2", "3", "Glass", "Plants" }.Select(n => Place(DreamArt + "MG_Green_" + n + ".fbx", walkRoot.transform, "Green_" + n, Vector3.zero, HomeYaw, n == "Glass" ? glassMat : n == "Plants" ? pottedMat : greenMat)).ToArray();
            NoShadow(greenParts[6]);
            SetObjects(greenHouse, "parts", greenParts.Cast<Object>().ToArray());
            Set(walk, "green", greenHouse);

            // ---------- 몽이의 꿈: 작은 선착장 ----------
            Material pierMat = PlantMat("MG_Pier", plantShader, BakedTexture(DreamArt + "MG_Pier.png"), groundLight, 0f);
            pierMat.SetFloat("_GlowKind", 1f);      // 밤에 등불이 켜져요
            pierMat.SetFloat("_SnowTake", 0.6f);
            pierMat.SetFloat("_Warm", 0.3f);
            pierMat.SetFloat("_Receive", 0.8f);
            EditorUtility.SetDirty(pierMat);
            SetObjects(dreamUi, "pierStages", new[] { 1, 2, 3 }.Select(n => (Object)IconSprite(DreamArt + "MG_Dream_Pier_" + n + ".png")).ToArray());
            PierDream pierDream = walkRoot.AddComponent<PierDream>();
            Set(pierDream, "nav", walkRoot.GetComponent<MeadowNav>());
            Set(pierDream, "story", dreamStory);
            Set(pierDream, "book", dreamUi);
            Set(pierDream, "curtain", homeUi);
            Set(pierDream, "mover", mover);
            Set(pierDream, "mongi", follower);
            Set(pierDream, "rig", rig);
            Set(pierDream, "cam", cam);
            Set(pierDream, "fx", fx);
            Set(pierDream, "ui", walkUi);
            GameObject[] pierParts = new[] { "0", "1", "Base", "2", "3" }.Select(n => Place(DreamArt + "MG_Pier_" + n + ".fbx", walkRoot.transform, "Pier_" + n, Vector3.zero, HomeYaw, pierMat)).ToArray();
            foreach (Vector4 q in new[] { new Vector4(0f, 1.225f, 1.36f, 8.35f), new Vector4(0f, 6.45f, 2.9f, 2.1f) })       // 마루를 눌러 걸어갈 수 있게
            {
                GameObject floor = new GameObject("PierFloor");
                floor.transform.SetParent(walkRoot.transform, false);
                floor.transform.localPosition = PierDream.At(q.x, PierDream.Top - 0.05f, q.y);
                floor.AddComponent<BoxCollider>().size = new Vector3(q.z, 0.1f, q.w);
                floor.transform.SetParent(pierParts[2].transform, true);
            }
            GameObject pierBoat = new GameObject("PierBoat");       // 물결에 흔들리는 축
            pierBoat.transform.SetParent(walkRoot.transform, false);
            pierBoat.transform.localPosition = PierDream.At(1.62f, -0.17f, 3.05f);
            Material tripMat = PlantMat("MG_Sea", plantShader, BakedTexture(DreamArt + "MG_Sea.png"), groundLight, 0f);      // 배와 바다 친구들
            tripMat.SetFloat("_GlowKind", 1f);      // 밤에 뱃머리 등이 켜져요
            tripMat.SetFloat("_SnowTake", 0.5f);
            tripMat.SetFloat("_Warm", 0.3f);
            tripMat.SetFloat("_Receive", 0.8f);
            EditorUtility.SetDirty(tripMat);
            Place(DreamArt + "MG_Pier_Boat.fbx", pierBoat.transform, "Boat", Vector3.zero, HomeYaw, tripMat);
            SetObjects(pierDream, "parts", pierParts.Cast<Object>().ToArray());
            Set(pierDream, "boat", pierBoat.transform);
            Set(walk, "pier", pierDream);

            // ---------- 배 타고 먼 바다로 ----------
            SeaTrip trip = walkRoot.AddComponent<SeaTrip>();
            Set(trip, "rest", rest);
            Set(trip, "nav", walkRoot.GetComponent<MeadowNav>());
            Set(trip, "curtain", homeUi);
            Set(trip, "confirm", confirm);
            Set(trip, "mover", mover);
            Set(trip, "mongi", follower);
            Set(trip, "rig", rig);
            Set(trip, "cam", cam);
            Set(trip, "boat", pierBoat.transform);
            Set(trip, "sail", SeaHold(tripMat, "SailTurn", pierBoat.transform, new Vector3(0f, 0f, 0.22f), "Sail"));
            Set(trip, "umbrella", SeaHold(tripMat, "UmbrellaHold", pierBoat.transform, new Vector3(0.01f, 0.41f, -0.86f), "Umbrella"));
            Material boatWakeMat = WalkMat("MG_BoatWake", "MindGarden/BoatWake");
            EditorUtility.SetDirty(boatWakeMat);
            Set(trip, "wakeMaterial", boatWakeMat);
            Set(trip, "dotMaterial", dotMat);
            SetObjects(trip, "gulls", Enumerable.Range(0, 3).Select(n =>
            {
                Transform gull = SeaHold(tripMat, "Gull_" + n, walkRoot.transform, Vector3.zero, "Gull");
                SeaHold(tripMat, "WingL", gull, new Vector3(-0.05f, 0.03f, 0.02f), "WingL");
                SeaHold(tripMat, "WingR", gull, new Vector3(0.05f, 0.03f, 0.02f), "WingR");
                foreach (Renderer feather in gull.GetComponentsInChildren<Renderer>()) feather.shadowCastingMode = ShadowCastingMode.Off;
                return (Object)gull;
            }).ToArray());
            SetObjects(trip, "dolphins", new Object[] { SeaHold(tripMat, "Dolphin_0", walkRoot.transform, Vector3.zero, "Dolphin"), SeaHold(tripMat, "Dolphin_1", walkRoot.transform, Vector3.zero, "Dolphin") });
            Transform whaleB = SeaHold(tripMat, "WhaleBack", walkRoot.transform, Vector3.zero, "WhaleBack"), whaleT = SeaHold(tripMat, "WhaleTail", walkRoot.transform, Vector3.zero, "WhaleTail");
            whaleB.localScale = whaleT.localScale = Vector3.one * 1.25f;
            Set(trip, "whaleBack", whaleB);
            Set(trip, "whaleTail", whaleT);
            Transform isle = SeaHold(tripMat, "SeaIsland", walkRoot.transform, Vector3.zero, "Island");
            NoShadow(isle.gameObject);
            Set(trip, "island", isle);

            // ---------- 낚시와 낚시 수첩 ----------
            FishBookUI fishBook = new GameObject("FishBookUI").AddComponent<FishBookUI>();
            SetKit(fishBook);
            Set(fishBook, "notes", note);
            Set(fishBook, "messages", picker);
            Set(fishBook, "bookSprite", IconSprite(CatchArt + "MG_Catch_Book.png"));
            Set(fishBook, "rulerSprite", IconSprite(CatchArt + "MG_Catch_Ruler.png"));
            Set(fishBook, "pointerSprite", IconSprite(CatchArt + "MG_Catch_Pointer.png"));
            Set(fishBook, "cardSprite", BorderSprite(WalkArt + "MG_Walk_Card.png", 34f));
            Set(fishBook, "tapeSprite", IconSprite("Assets/Art/UI/Diary/MG_Tape_plain.png"));
            Set(fishBook, "mongiSprite", IconSprite(WalkArt + "MG_Icon_Mongi.png"));
            SetObjects(fishBook, "washes", new[] { 1, 2 }.Select(n => (Object)IconSprite(CatchArt + "MG_Catch_Wash_" + n + ".png")).ToArray());
            SetObjects(fishBook, "pictures", CatchBook.All.Select(c => (Object)IconSprite(CatchArt + "Book/MG_Catch_" + c.id + ".png")).ToArray());
            Set(dreamUi, "fishBook", fishBook);
            Set(wishUi, "fishBook", fishBook);
            Set(wishUi, "fishSprite", IconSprite(CatchArt + "Book/MG_Catch_seabream.png"));
            Set(basket, "fishBook", fishBook);

            // ---------- 몽이의 꿈: 바닷가 식당 ----------
            Material dinerMat = PlantMat("MG_Diner", plantShader, BakedTexture(DreamArt + "MG_Diner.png"), groundLight, 0f);
            dinerMat.SetFloat("_GlowKind", 1f);     // 밤에 화덕과 줄 전구가 켜져요
            dinerMat.SetFloat("_SnowTake", 0.6f);
            dinerMat.SetFloat("_Warm", 0.35f);
            dinerMat.SetFloat("_Receive", 0.8f);
            EditorUtility.SetDirty(dinerMat);
            Material mealMat = PlantMat("MG_Meal", plantShader, BakedTexture(DreamArt + "MG_Meal.png"), groundLight, 0f);
            mealMat.SetFloat("_SnowTake", 0f);      // 음식에는 눈이 쌓이지 않아요
            mealMat.SetFloat("_Warm", 0.35f);
            mealMat.SetFloat("_Receive", 0f);
            EditorUtility.SetDirty(mealMat);
            DinerUI dinerUi = new GameObject("DinerUI").AddComponent<DinerUI>();
            SetKit(dinerUi);
            Set(dinerUi, "plants", plants_);
            Set(dinerUi, "fishBook", fishBook);
            Set(dinerUi, "mongiSprite", IconSprite(WalkArt + "MG_Icon_Mongi.png"));
            SetObjects(dinerUi, "icons", Enumerable.Range(1, DinerBook.Menu.Length).Select(n => (Object)IconSprite(DreamArt + "MG_Meal_" + n + ".png")).ToArray());
            SetObjects(dreamUi, "dinerStages", new[] { 1, 2, 3 }.Select(n => (Object)IconSprite(DreamArt + "MG_Dream_Diner_" + n + ".png")).ToArray());
            Set(codex, "diner", dinerUi);

            SeaDiner seaDiner = walkRoot.AddComponent<SeaDiner>();
            Set(seaDiner, "nav", walkRoot.GetComponent<MeadowNav>());
            Set(seaDiner, "rest", rest);
            Set(seaDiner, "story", dreamStory);
            Set(seaDiner, "book", dreamUi);
            Set(seaDiner, "kitchen", dinerUi);
            Set(seaDiner, "curtain", homeUi);
            Set(seaDiner, "mover", mover);
            Set(seaDiner, "mongi", follower);
            Set(seaDiner, "pets", petKeeper);
            Set(seaDiner, "guests", guests);
            Set(seaDiner, "rig", rig);
            Set(seaDiner, "cam", cam);
            Set(seaDiner, "fx", fx);
            Set(seaDiner, "ui", walkUi);
            Set(seaDiner, "mongiSprite", IconSprite(WalkArt + "MG_Icon_Mongi.png"));
            Set(seaDiner, "steamMaterial", haloMat);
            GameObject[] dinerParts = new[] { "0", "1", "Base", "2", "3" }.Select(n => Place(DreamArt + "MG_Diner_" + n + ".fbx", walkRoot.transform, "Diner_" + n, Vector3.zero, HomeYaw, dinerMat)).ToArray();
            GameObject dinerFloor = new GameObject("DinerFloor");       // 마루를 눌러 걸어갈 수 있게
            dinerFloor.transform.SetParent(walkRoot.transform, false);
            dinerFloor.transform.localPosition = SeaDiner.At(3.0f, SeaDiner.Floor - 0.05f, 0f);
            dinerFloor.transform.localRotation = Quaternion.Euler(0f, SeaDiner.Yaw, 0f);
            dinerFloor.AddComponent<BoxCollider>().size = new Vector3(2.9f, 0.1f, 2.7f);
            dinerFloor.transform.SetParent(dinerParts[4].transform, true);
            SetObjects(seaDiner, "parts", dinerParts.Cast<Object>().ToArray());
            GameObject meals = Place(DreamArt + "MG_Meal.fbx", walkRoot.transform, "Meals", SeaDiner.At(3.35f, SeaDiner.Floor + 0.458f, 0.55f), HomeYaw + SeaDiner.Yaw, mealMat);      // 식탁 위의 요리. 낸 것만 켜요
            Set(seaDiner, "dishes", meals.transform);
            Set(walk, "diner", seaDiner);

            FishingUI fishingUi = new GameObject("FishingUI").AddComponent<FishingUI>();
            SetKit(fishingUi);
            Set(fishingUi, "book", fishBook);

            Material catchMat = PlantMat("MG_Catch", plantShader, BakedTexture(CatchArt + "MG_Catch.png"), groundLight, 0f);
            catchMat.SetFloat("_GlowKind", 1f);      // 밤에 찌와 별빛·등불 물고기가 빛나요
            catchMat.SetFloat("_Warm", 0.4f);
            catchMat.SetFloat("_Receive", 0f);
            EditorUtility.SetDirty(catchMat);
            Material rodMat = PlantMat("MG_Catch_Rod", plantShader, BakedTexture(CatchArt + "MG_Catch_Rod.png"), groundLight, 0f);
            rodMat.SetFloat("_Warm", 0.3f);
            EditorUtility.SetDirty(rodMat);
            Material thinMat = WalkMat("MG_Catch_Thin", "MindGarden/Catch");
            EditorUtility.SetDirty(thinMat);
            GameObject catchModels = Place(CatchArt + "MG_Catch.fbx", walkRoot.transform, "CatchModels", Vector3.zero, 0f, catchMat);
            catchModels.SetActive(false);
            foreach (CatchInfo c in CatchBook.All) if (catchModels.transform.Find(c.id) == null) Debug.LogWarning("[낚시] MG_Catch.fbx에 이 물고기가 없어요: " + c.id);
            Fishing fishing = walkRoot.AddComponent<Fishing>();
            Set(fishing, "rest", rest);
            Set(fishing, "mover", mover);
            Set(fishing, "rig", rig);
            Set(fishing, "cam", cam);
            Set(fishing, "animator", pAnim);
            Set(fishing, "ui", fishingUi);
            Set(fishing, "walkUi", walkUi);
            Set(fishing, "plants", plants_);
            Set(fishing, "fx", fx);
            Set(fishing, "models", catchModels.transform);
            Set(fishing, "thinMaterial", thinMat);
            Set(fishing, "rodMaterial", rodMat);
            Set(fishing, "dotMaterial", dotMat);

            // ---------- 몽이의 꿈: 작은 꿈, 초원 잔치, 생일 파티 ----------
            Sprite partyPaper = BorderSprite(WalkArt + "MG_Walk_Card.png", 34f), partyTape = IconSprite("Assets/Art/UI/Diary/MG_Tape_plain.png"), cakeDrawing = IconSprite(DreamArt + "MG_Birth_Cake.png");
            SmallDreamUI smallUi = new GameObject("SmallDreamUI").AddComponent<SmallDreamUI>();
            SetKit(smallUi);
            Set(smallUi, "cardSprite", partyPaper);
            SetObjects(smallUi, "drawings", Enumerable.Range(1, SmallBook.All.Length).Select(n => (Object)IconSprite(DreamArt + "MG_Small_" + n + ".png")).ToArray());
            SmallDreams smallDreams = new GameObject("SmallDreams").AddComponent<SmallDreams>();
            Set(smallDreams, "home", home);
            Set(smallDreams, "pets", petKeeper);
            Set(smallDreams, "tree", memory);
            Set(smallDreams, "note", smallUi);
            Set(dreamUi, "small", smallUi);
            Set(dreamUi, "mongiSprite", IconSprite(WalkArt + "MG_Icon_Mongi.png"));
            Set(dreamUi, "cakeSprite", cakeDrawing);
            Set(dreamUi, "tapeSprite", partyTape);

            Material partyMat = PlantMat("MG_Party", plantShader, BakedTexture(DreamArt + "MG_Party.png"), groundLight, 0f);
            partyMat.SetFloat("_GlowKind", 1f);     // 밤에 전구와 촛불이 켜져요
            partyMat.SetFloat("_SnowTake", 0f);
            partyMat.SetFloat("_Warm", 0.45f);
            partyMat.SetFloat("_Receive", 0.8f);
            EditorUtility.SetDirty(partyMat);
            PartyUI partyUi = new GameObject("PartyUI").AddComponent<PartyUI>();
            SetKit(partyUi);
            Set(partyUi, "home", home);
            Set(partyUi, "messages", picker);
            Set(partyUi, "confirm", confirm);
            Set(partyUi, "walk", walk);
            Set(partyUi, "mongiSprite", IconSprite(WalkArt + "MG_Icon_Mongi.png"));
            Set(partyUi, "cardSprite", partyPaper);
            Set(partyUi, "tapeSprite", partyTape);
            Set(partyUi, "cakeSprite", cakeDrawing);
            Set(partyUi, "partySprite", IconSprite(DreamArt + "MG_Party_Draw.png"));
            MeadowParty party = walkRoot.AddComponent<MeadowParty>();
            Set(party, "nav", walkRoot.GetComponent<MeadowNav>());
            Set(party, "grass", walkRoot.GetComponent<MeadowGrass>());
            Set(party, "story", dreamStory);
            Set(party, "ui", partyUi);
            Set(party, "curtain", homeUi);
            Set(party, "mover", mover);
            Set(party, "mongi", follower);
            Set(party, "pets", petKeeper);
            Set(party, "guests", guests);
            Set(party, "rig", rig);
            Set(party, "cam", cam);
            Set(party, "fx", fx);
            Set(party, "petalMaterial", AssetDatabase.LoadAssetAtPath<Material>(MatFolder + "/MG_Weather_petal.mat"));
            GameObject[] partyParts = new[] { "Table", "Three", "Birth", "Flame" }.Select(n => Place(DreamArt + "MG_Party_" + n + ".fbx", walkRoot.transform, "Party_" + n, Vector3.zero, HomeYaw, partyMat)).ToArray();
            NoShadow(partyParts[3]);
            SetObjects(party, "parts", partyParts.Cast<Object>().ToArray());
            Set(partyUi, "party", party);
            Set(walk, "party", party);
            Set(settingsUi, "party", partyUi);
            Set(wishUi, "dreams", dreamUi);
            Set(wishUi, "dreamStory", dreamStory);
            Set(wishUi, "noteSprite", IconSprite(DreamArt + "MG_Icon_Dream.png"));
            Set(ui, "walk", walk);

            GardenPostFx post = new GameObject("GardenPostFx").AddComponent<GardenPostFx>();
            Set(post, "cam", cam);

            // ---------- 소리 ----------
            AudioManager audio = new GameObject("Audio").AddComponent<AudioManager>();
            Set(audio, "library", MakeAudioLibrary());
            Set(audio, "home", home);
            GardenSounds sounds = audio.gameObject.AddComponent<GardenSounds>();
            Set(sounds, "plants", plants_);
            Set(sounds, "editor", plotEditor);
            Set(sounds, "pets", petKeeper);
            Set(sounds, "home", home);
            Set(sounds, "mover", mover);
            Set(sounds, "walker", new SerializedObject(mover).FindProperty("animator").objectReferenceValue);
            MoodMusicAsk moodMusic = audio.gameObject.AddComponent<MoodMusicAsk>();
            Set(moodMusic, "confirm", confirm);
            Set(moodMusic, "note", note);
            Set(moodMusic, "messages", picker);
            Set(moodMusic, "editor", plotEditor);
            Set(moodMusic, "home", home);

            // ---------- 저장·설정 ----------
            EditorSceneManager.SaveScene(scene, ScenePath);
            AppLook.MakeLoadingScene(MainFont, ScenePath);
            AppLook.Apply();
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            ApplyServerSettings();
            ApplyRenderQuality();
            AssetDatabase.SaveAssets();

            Selection.activeGameObject = player;
            EditorUtility.DisplayDialog("마음 정원",
                "Astra 16m 정원과 합친 시험판 장면을 만들었어요.\n\n" +
                "Game 창 위쪽 해상도를 세로(예: 1080x1920)로 바꾼 뒤 ▶(Play)를 눌러 보세요.\n" +
                "· [정원 가꾸기]: 밭 놓기\n· 밭 클릭: 심기·물주기·수확\n· 밭 꾹 누르기: 식물 정보\n· 몽이 클릭: 말 걸기 / 꾹 누르기: 이름 정하기\n· 집 클릭: 들어가기\n· 가장자리 문이나 [산책 가기]: 초원 산책\n· 땅 클릭: 걷기\n· 길게 누르기: 뛰기\n· 마우스 휠: 확대·축소", "확인");
        }

        // ---------- 산책 초원 ----------

        // 초원은 정원에서 멀리 떨어진 곳에 두고, 산책할 때만 켜요. 땅·나무·물건의 자리는 모델 안에 들어 있어요
        private static GameObject MakeMeadow(MeadowController walk, Shader plantShader, Texture2D groundLight, Material lampMat, Material gardenFlowers, byte[] mask, Transform player)
        {
            GameObject root = new GameObject("Meadow");
            root.transform.position = new Vector3(0f, 0f, 400f);
            Texture2D clouds = CloudTexture(WalkArt + "MG_Walk_Clouds.png");
            Material skyMat = WalkMat("MG_WalkSky", "MindGarden/WalkSky"), waterMat = WalkMat("MG_WalkWater", "MindGarden/WalkWater");
            Material seaMat = WalkMat("MG_WalkSea", "MindGarden/WalkSea"), beamMat = WalkMat("MG_WalkBeam", "MindGarden/WalkBeam");
            seaMat.SetTexture("_Clouds", clouds);
            skyMat.SetTexture("_Clouds", clouds);
            waterMat.SetTexture("_Clouds", clouds);
            Material groundMat = WalkMat("MG_WalkGround", "MindGarden/WalkGround"), hillMat = WalkMat("MG_WalkHills", "MindGarden/WalkGround");
            groundMat.SetTexture("_Path", BakedTexture(WalkArt + "MG_Walk_Path.png"));
            hillMat.SetFloat("_PathAmount", 0f);
            hillMat.SetFloat("_Shore", 1f);
            Material grassMat = WalkMat("MG_WalkGrass", "MindGarden/WalkGrass");
            grassMat.enableInstancing = true;

            // 나무: 큰 나무와 가까운 나무는 바람에 흔들리고, 먼 숲은 가만히 있어요
            string leaves = WalkArt + "MG_Walk_Tree.png";
            UseLeafImport(leaves);
            Material treeMat = PlantMat("MG_WalkTrees", plantShader, AssetDatabase.LoadAssetAtPath<Texture2D>(leaves), groundLight, 0f);
            Material forestMat = PlantMat("MG_WalkForest", plantShader, AssetDatabase.LoadAssetAtPath<Texture2D>(leaves), groundLight, 0f);
            foreach (Material m in new[] { treeMat, forestMat })
            {
                Holes(m);
                m.SetFloat("_Soft", 1f);
                m.SetFloat("_SnowTake", 0.8f);
            }
            treeMat.SetFloat("_WindAmount", 0.22f);
            forestMat.SetFloat("_WindAmount", 0f);
            forestMat.SetFloat("_Receive", 0f);
            Material propMat = PlantMat("MG_WalkProps", plantShader, BakedTexture(WalkArt + "MG_Walk_Props.png"), groundLight, 0f);
            propMat.SetFloat("_SnowTake", 0.9f);
            propMat.SetFloat("_Warm", 0.3f);
            Material beachMat = PlantMat("MG_WalkBeach", plantShader, BakedTexture(WalkArt + "MG_Walk_Beach.png"), groundLight, 0f);
            beachMat.SetFloat("_SnowTake", 0.9f);
            beachMat.SetFloat("_Warm", 0.2f);
            Material flowerMat = LoadOrCreate("MG_WalkFlowers", gardenFlowers.shader, out _);
            flowerMat.CopyPropertiesFromMaterial(gardenFlowers);
            flowerMat.SetFloat("_GroundLightAmount", 0f);     // 정원의 그늘 지도는 여기서 쓰지 않아요
            flowerMat.enableInstancing = true;
            foreach (Material m in new[] { skyMat, waterMat, groundMat, hillMat, grassMat, treeMat, forestMat, propMat, flowerMat, seaMat, beamMat, beachMat }) EditorUtility.SetDirty(m);

            Transform t = root.transform;
            GameObject ground = Place(WalkArt + "MG_Walk_Ground.fbx", t, "Ground", Vector3.zero, HomeYaw, groundMat);
            foreach (MeshFilter mf in ground.GetComponentsInChildren<MeshFilter>()) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;      // 땅 누르기용
            NoShadow(ground);
            NoShadow(Place(WalkArt + "MG_Walk_Hills.fbx", t, "Hills", Vector3.zero, HomeYaw, hillMat));
            Place(WalkArt + "MG_Walk_Trees.fbx", t, "Trees", Vector3.zero, HomeYaw, treeMat);
            NoShadow(Place(WalkArt + "MG_Walk_Forest.fbx", t, "Forest", Vector3.zero, HomeYaw, forestMat));
            NoShadow(Place(WalkArt + "MG_Walk_Water.fbx", t, "Water", Vector3.zero, HomeYaw, waterMat));
            Place(WalkArt + "MG_Walk_Fence.fbx", t, "Fence", Vector3.zero, HomeYaw, propMat);
            Place(WalkArt + "MG_Walk_Rocks.fbx", t, "Rocks", Vector3.zero, HomeYaw, propMat);
            NoShadow(Place(WalkArt + "MG_Walk_PondPlants.fbx", t, "PondPlants", Vector3.zero, HomeYaw, propMat));
            Place(WalkArt + "MG_Walk_Gate.fbx", t, "Gate", new Vector3(0f, -0.05f, -19f), HomeYaw, propMat);
            Place(WalkArt + "MG_Walk_Bench.fbx", t, "Bench", new Vector3(1.55f, 1.855f, 6.6f), HomeYaw + 38f, propMat);
            GameObject[] posts =
            {
                Place(GardenArt + "Furniture/MG_Garden_StreetLamp.fbx", t, "Lamp_Gate", new Vector3(1.75f, -0.16f, -17.9f), HomeYaw, lampMat),
                Place(GardenArt + "Furniture/MG_Garden_StreetLamp.fbx", t, "Lamp_Bench", new Vector3(0.15f, 1.77f, 7.6f), HomeYaw, lampMat),
                Place(GardenArt + "Furniture/MG_Garden_StreetLamp.fbx", t, "Lamp_Beach", new Vector3(2.0f, 0.08f, 19.3f), HomeYaw, lampMat),
            };

            // 언덕 너머의 바다
            NoShadow(Place(WalkArt + "MG_Walk_Sea.fbx", t, "Sea", Vector3.zero, HomeYaw, seaMat));
            Place(WalkArt + "MG_Walk_Beach.fbx", t, "Beach", Vector3.zero, HomeYaw, beachMat);
            NoShadow(Place(WalkArt + "MG_Walk_Lighthouse.fbx", t, "Lighthouse", new Vector3(-47f, -0.75f, 47f), HomeYaw, beachMat));
            GameObject beacon = new GameObject("Beacon");
            beacon.transform.SetParent(t, false);
            beacon.transform.localPosition = new Vector3(-47f, 6.65f, 47f);

            MeadowNav map = root.AddComponent<MeadowNav>();
            Set(map, "map", AssetDatabase.LoadAssetAtPath<TextAsset>(WalkArt + "MG_Walk_Map.bytes"));
            MeadowGrass grass = root.AddComponent<MeadowGrass>();
            Set(grass, "nav", map);
            Set(grass, "grass", grassMat);
            Set(grass, "flowerMaterial", flowerMat);
            SetObjects(grass, "flowers", new[] { "White", "Pink", "Yellow", "Blue", "White" }.Select(n => (Object)LoadMesh(Art + "Flora/MG_Flower_" + n + ".fbx")).ToArray());
            WalkSeaside seaside = root.AddComponent<WalkSeaside>();
            Set(seaside, "nav", map);
            Set(seaside, "player", player);
            Set(seaside, "waves", Clip("Ambient/amb_waves.ogg"));
            Set(seaside, "beam", beacon.transform);
            Set(seaside, "beamMaterial", beamMat);
            root.SetActive(false);

            // 정원 가장자리의 문: 바위나 나무가 없는 자리를 찾아 바깥을 보게 세워요
            float angle = GateAngle(mask);
            Vector3 out_ = new Vector3(Mathf.Cos(angle * Mathf.Deg2Rad), 0f, Mathf.Sin(angle * Mathf.Deg2Rad));
            GameObject holder = new GameObject("GardenGate");
            holder.transform.SetPositionAndRotation(out_ * 7.5f, Quaternion.LookRotation(out_));
            holder.transform.localScale = Vector3.one * 0.8f;
            Place(WalkArt + "MG_Walk_Gate.fbx", holder.transform, "Gate", Vector3.zero, HomeYaw, propMat);

            Set(walk, "meadow", root);
            Set(walk, "nav", map);
            Set(walk, "grass", grass);
            Set(walk, "sky", skyMat);
            Set(walk, "beacon", beacon.transform);
            Set(walk, "gate", holder.transform);
            SetObjects(walk, "lamps", posts.Select(p => (Object)p.transform).ToArray());
            return root;
        }

        // 돌길이 이어지는 오른쪽 아래부터 살펴봐요 (0 = 오른쪽, -90 = 앞쪽)
        // 우편함 자리: 문의 왼쪽이나 오른쪽 중에서 바위나 나무와 떨어진 곳 (걸어 다니는 범위 바로 바깥이라 길을 막지 않아요)
        private static Vector3 MailboxAt(byte[] mask, float gate)
        {
            const int res = GrassMask.Resolution;
            Vector3 best = Vector3.zero;
            int fewest = int.MaxValue;
            foreach (float turn in new[] { -9.5f, 9.5f, -12f, 12f, -15f, 15f })
            {
                float a = (gate + turn) * Mathf.Deg2Rad;
                Vector3 p = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 7.32f;
                int hits = 0;
                for (int x = -3; x <= 3; x++)
                    for (int z = -3; z <= 3; z++)
                    {
                        int ix = Mathf.FloorToInt((p.x + x * 0.1f + GrassMask.HalfSize) * GrassMask.CellsPerMeter), iz = Mathf.FloorToInt((p.z + z * 0.1f + GrassMask.HalfSize) * GrassMask.CellsPerMeter);
                        if (ix < 0 || iz < 0 || ix >= res || iz >= res) continue;
                        int k = iz * res + ix;
                        if ((mask[k >> 3] & (1 << (k & 7))) != 0) hits++;
                    }
                if (hits >= fewest) continue;
                fewest = hits;
                best = p;
            }
            return best;
        }

        // 방명록 문구와 스티커 목록. 이미 있는 문구는 고친 글을 지키고, 없는 것만 더해요 (id는 바꾸지 마세요)
        private static GuestbookCatalog MakeGuestbook()
        {
            const string path = "Assets/Data/Guestbook/GuestbookCatalog.asset";
            EnsureFolder("Assets", "Data");
            EnsureFolder("Assets/Data", "Guestbook");
            GuestbookCatalog c = AssetDatabase.LoadAssetAtPath<GuestbookCatalog>(path);
            if (c == null)
            {
                c = ScriptableObject.CreateInstance<GuestbookCatalog>();
                AssetDatabase.CreateAsset(c, path);
            }
            string[,] phrases =
            {
                { "hello", "안녕하세요, 잠깐 들렀어요" }, { "cozy", "정원이 참 포근해요" }, { "rest", "오늘도 수고했어요. 천천히 쉬어 가요" },
                { "pretty", "가구 배치가 예뻐요" }, { "calm", "여기 있으니 마음이 편해져요" }, { "cheer", "늘 응원하고 있어요" },
                { "thanks", "구경시켜 줘서 고마워요" }, { "okay", "쉬어 가도 괜찮아요" }, { "nice", "좋은 하루 보내요" },
                { "breeze", "바람이 좋은 정원이에요" }, { "shade", "나무 그늘에서 잘 쉬었어요" }, { "pets", "반려동물이 반겨 줬어요" },
                { "mongi", "몽이랑 같이 놀러 왔어요" }, { "noreply", "답장은 안 해도 괜찮아요" },
            };
            List<GuestbookPhrase> list = new List<GuestbookPhrase>(c.phrases ?? new GuestbookPhrase[0]);
            for (int i = 0; i < phrases.GetLength(0); i++)
            {
                string id = phrases[i, 0];
                if (!list.Exists(p => p != null && p.id == id)) list.Add(new GuestbookPhrase { id = id, text = phrases[i, 1] });
            }
            c.phrases = list.ToArray();
            string[,] stickers =
            {
                { "heart", "하트" }, { "sun", "해" }, { "leaf", "잎사귀" }, { "flower", "꽃" }, { "star", "별" }, { "cloud", "구름" },
                { "moon", "달" }, { "tea", "차 한 잔" }, { "clover", "네잎클로버" }, { "rainbow", "무지개" }, { "letter", "편지" }, { "umbrella", "우산" },
            };
            c.stickers = new GuestbookSticker[stickers.GetLength(0)];
            for (int i = 0; i < c.stickers.Length; i++)
            {
                string id = stickers[i, 0];
                c.stickers[i] = new GuestbookSticker { id = id, displayName = stickers[i, 1], sprite = IconSprite("Assets/Art/UI/Stickers/MG_Sticker_" + char.ToUpper(id[0]) + id.Substring(1) + ".png") };
            }
            EditorUtility.SetDirty(c);
            return c;
        }

        private static float GateAngle(byte[] mask)
        {
            const int res = GrassMask.Resolution;
            foreach (float angle in new[] { -52f, -62f, -44f, -72f, -36f, -82f, -92f, -102f, -28f, -112f })
            {
                float cx = Mathf.Cos(angle * Mathf.Deg2Rad) * 7.4f, cz = Mathf.Sin(angle * Mathf.Deg2Rad) * 7.4f;
                bool clear = true;
                for (int x = -9; clear && x <= 9; x++)
                    for (int z = -9; clear && z <= 9; z++)
                    {
                        int ix = Mathf.FloorToInt((cx + x * 0.1f + GrassMask.HalfSize) * GrassMask.CellsPerMeter), iz = Mathf.FloorToInt((cz + z * 0.1f + GrassMask.HalfSize) * GrassMask.CellsPerMeter);
                        if (ix < 0 || iz < 0 || ix >= res || iz >= res) continue;
                        int k = iz * res + ix;
                        clear = (mask[k >> 3] & (1 << (k & 7))) == 0;
                    }
                if (clear) return angle;
            }
            return -52f;
        }

        // 먼 바다 모델을 움직일 축에 매달아요
        private static Transform SeaHold(Material mat, string name, Transform parent, Vector3 pos, string model)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            Place(DreamArt + "MG_Sea_" + model + ".fbx", go.transform, model, Vector3.zero, HomeYaw, mat);
            return go.transform;
        }

        private static Material WalkMat(string name, string shader)
        {
            Shader s = Shader.Find(shader);
            Material m = LoadOrCreate(name, s, out _);
            m.shader = s;
            return m;
        }

        private static void NoShadow(GameObject go)
        {
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
        }

        // 구름 그림: 빛의 세기를 담은 그림이라 색 보정을 하지 않고, 가로로 이어 붙여요
        private static Texture2D CloudTexture(string path)
        {
            TextureImporter t = AssetImporter.GetAtPath(path) as TextureImporter;
            if (t != null && (t.sRGBTexture || t.maxTextureSize != 4096 || t.mipmapEnabled || t.wrapMode != TextureWrapMode.Repeat))
            {
                t.sRGBTexture = false;
                t.maxTextureSize = 4096;
                t.mipmapEnabled = false;
                t.wrapMode = TextureWrapMode.Repeat;
                t.alphaIsTransparency = false;
                t.textureCompression = TextureImporterCompression.CompressedHQ;
                t.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // 작은 발견의 모델과 그림 이름. WalkFinds.Book과 같은 순서예요
        private static readonly string[] FindFiles =
        {
            "Feather_Blue", "Feather_White", "Clover", "Acorn", "Pinecone", "Stone_Heart", "Seedbag",
            "Shell", "Conch", "Seaglass", "Stone_Stripe", "Bottle",
        };

        // ---------- 휴대폰 빌드 설정 (Firebase) ----------

        // 앱의 고유 이름. Firebase 콘솔에 등록한 이름과 똑같아야 해요. 스토어에 올린 뒤에는 바꿀 수 없어요
        private const string AppId = "com.mindgarden2026.mindgarden";

        private static void ApplyServerSettings()
        {
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, AppId);
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, AppId);
            // Assets/Plugins/Android의 Gradle 파일을 쓰게 해요 (Firebase 라이브러리가 여기 적혀 있어요)
            Object settings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset").FirstOrDefault();
            if (settings == null) return;
            SerializedObject so = new SerializedObject(settings);
            foreach (string name in new[] { "useCustomMainGradleTemplate", "useCustomGradlePropertiesTemplate", "useCustomGradleSettingsTemplate" })
            {
                SerializedProperty p = so.FindProperty(name);
                if (p != null) p.boolValue = true;
                else Debug.LogWarning("[마음 정원] 빌드 설정 칸을 찾지 못했어요: " + name);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------- 소리 목록 ----------

        // 소리 목록(Assets/Data/Audio/AudioLibrary)을 만들어요. 이미 있는 칸은 건드리지 않아서, 바꿔 둔 파일과 크기는 그대로 남아요.
        private static AudioLibrary MakeAudioLibrary()
        {
            const string path = "Assets/Data/Audio/AudioLibrary.asset";
            EnsureFolder("Assets/Data", "Audio");
            AudioLibrary lib = AssetDatabase.LoadAssetAtPath<AudioLibrary>(path);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<AudioLibrary>();
                AssetDatabase.CreateAsset(lib, path);
            }
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Audio" })) UseAudioImport(AssetDatabase.GUIDToAssetPath(guid));

            if (lib.bgm == null) { lib.bgm = Clip("Main/bgm_main_1.ogg"); lib.bgm2 = Clip("Main/bgm_main_2.ogg"); lib.bgmVolume = 0.5f; }
            if (lib.roomBgm == null) { lib.roomBgm = Clip("Room/bgm_room_1.ogg"); lib.roomBgm2 = Clip("Room/bgm_room_2.ogg"); lib.roomBgmVolume = 0.45f; }
            if (lib.walkBgm == null) { lib.walkBgm = Clip("Main/bgm_walk_day.ogg"); lib.walkNightBgm = Clip("Main/bgm_walk_night.ogg"); lib.walkBgmVolume = 0.5f; }
            if (lib.nightAmbient == null) { lib.nightAmbient = Clip("Ambient/amb_night.ogg"); lib.nightAmbientVolume = 0.22f; }
            if (lib.breatheMusic == null) { lib.breatheMusic = Clip("Breathe/bgm_breathe.ogg"); lib.breatheMusicVolume = 0.8f; }
            if (lib.breatheWind == null) { lib.breatheWind = Clip("Breathe/amb_breeze.ogg"); lib.breatheWindVolume = 0.6f; }

            string[] moods = { "calm", "joy", "tired", "sad", "anxious", "angry", "lonely", "numb" };      // EmotionType 순서
            for (int i = 0; i < moods.Length; i++)
            {
                EmotionType type = (EmotionType)i;
                if (lib.moodBgms.Any(m => m.emotion == type)) continue;
                lib.moodBgms.Add(new MoodBgmEntry { emotion = type, clip = Clip("Mood/bgm_mood_" + moods[i] + ".ogg"), clip2 = Clip("Mood/bgm_mood_" + moods[i] + "_2.ogg"), volume = 0.5f });
            }

            Ambient(lib, EnvironmentId.ClearMorning, "clearmorning", 0.24f, true);
            Ambient(lib, EnvironmentId.FlowerDay, "flowerday", 0.24f, true);
            Ambient(lib, EnvironmentId.LightMist, "lightmist", 0.24f, true);
            Ambient(lib, EnvironmentId.RainyEvening, "rainyevening", 0.32f, false);
            Ambient(lib, EnvironmentId.FireflyForest, "fireflyforest", 0.22f, false);
            Ambient(lib, EnvironmentId.Shower, "shower", 0.36f, false);
            Ambient(lib, EnvironmentId.SunsetStars, "sunsetstars", 0.22f, false);
            Ambient(lib, EnvironmentId.QuietMorning, "quietmorning", 0.22f, true);
            Ambient(lib, EnvironmentId.Snow, "snow", 0.24f, false);
            Ambient(lib, EnvironmentId.Cloudy, "clearmorning", 0.24f, true);
            Ambient(lib, EnvironmentId.Overcast, "quietmorning", 0.22f, true);

            // 1.0에서 온 소리 (크기도 1.0 그대로)
            Sfx(lib, SfxId.UiTap, 0.6f, 0.05f, "tap");
            Sfx(lib, SfxId.Plant, 0.9f, 0.03f, "plant");
            Sfx(lib, SfxId.Water, 0.8f, 0.03f, "water");
            Sfx(lib, SfxId.Harvest, 0.9f, 0.03f, "harvest");
            Sfx(lib, SfxId.Sunshine, 0.7f, 0.03f, "sunshine");
            Sfx(lib, SfxId.Expand, 0.9f, 0.03f, "expand");
            Sfx(lib, SfxId.Emotion, 0.8f, 0.03f, "emotion");
            Sfx(lib, SfxId.Success, 0.8f, 0.03f, "success");
            Sfx(lib, SfxId.PageTurn, 0.8f, 0.03f, "pageturn");
            Sfx(lib, SfxId.BookClose, 0.9f, 0.03f, "bookshut");
            Sfx(lib, SfxId.PetTap, 0.7f, 0.03f, "pettap");
            Sfx(lib, SfxId.PetFeed, 0.8f, 0.03f, "petfeed");
            Sfx(lib, SfxId.PetAdopt, 0.8f, 0.03f, "petadopt");
            Sfx(lib, SfxId.ExpandLand, 0.9f, 0.04f, "expand_land");
            Sfx(lib, SfxId.FurniturePlace, 0.8f, 0.04f, "furniture_place");
            Sfx(lib, SfxId.FurniturePick, 0.7f, 0.04f, "furniture_pick");
            Sfx(lib, SfxId.Buy, 0.8f, 0.04f, "buy");
            Sfx(lib, SfxId.Equip, 0.7f, 0.04f, "equip");
            Sfx(lib, SfxId.PlotPlace, 0.8f, 0.04f, "plot_place");
            Sfx(lib, SfxId.Door, 0.8f, 0.04f, "door");
            Sfx(lib, SfxId.Discover, 0.8f, 0.04f, "discover");
            Sfx(lib, SfxId.Send, 0.7f, 0.04f, "send");
            Sfx(lib, SfxId.Visit, 0.8f, 0.04f, "visit");
            // 2.0에서 새로 만든 소리
            Sfx(lib, SfxId.TreePlant, 0.8f, 0.04f, "tree_plant");
            Sfx(lib, SfxId.Uproot, 0.7f, 0.04f, "uproot");
            Sfx(lib, SfxId.MongiHop, 0.45f, 0.05f, "mongi_1", "mongi_2");
            Sfx(lib, SfxId.VoiceCat, 0.45f, 0.05f, "cat_1", "cat_2");
            Sfx(lib, SfxId.VoiceDog, 0.5f, 0.05f, "dog_1", "dog_2");
            Sfx(lib, SfxId.VoiceRabbit, 0.7f, 0.05f, "rabbit_1", "rabbit_2");
            Sfx(lib, SfxId.VoiceDuck, 0.5f, 0.05f, "duck_1", "duck_2");
            Sfx(lib, SfxId.StepGrass, 0.16f, 0.1f, "step_grass_1", "step_grass_2", "step_grass_3");
            Sfx(lib, SfxId.StepFloor, 0.26f, 0.08f, "step_floor_1", "step_floor_2", "step_floor_3");
            Sfx(lib, SfxId.StepSand, 0.22f, 0.08f, "step_sand_1", "step_sand_2", "step_sand_3");
            Sfx(lib, SfxId.Shutter, 0.8f, 0.02f, "shutter");
            Sfx(lib, SfxId.RareRise, 0.75f, 0f, "rare_rise");
            Sfx(lib, SfxId.RareOpen, 0.85f, 0f, "rare_open");
            Sfx(lib, SfxId.Wish, 0.6f, 0.02f, "wish");
            Sfx(lib, SfxId.FishCast, 0.6f, 0.03f, "fish_cast");
            Sfx(lib, SfxId.FishBite, 0.9f, 0.03f, "fish_bite");
            Sfx(lib, SfxId.FishReel, 0.4f, 0.06f, "fish_reel_1", "fish_reel_2", "fish_reel_3");
            Sfx(lib, SfxId.FishSplash, 0.6f, 0.06f, "fish_splash_1", "fish_splash_2");
            Sfx(lib, SfxId.Sizzle, 0.55f, 0.03f, "sizzle");
            Sfx(lib, SfxId.Simmer, 0.6f, 0.03f, "simmer");
            Sfx(lib, SfxId.StepSnow, 0.22f, 0.08f, "step_snow_1", "step_snow_2", "step_snow_3");
            Sfx(lib, SfxId.Card, 0.8f, 0.02f, "card");
            Sfx(lib, SfxId.Write, 0.7f, 0.05f, "write");
            Sfx(lib, SfxId.BreathIn, 0.5f, 0f, "breath_in");
            Sfx(lib, SfxId.BreathOut, 0.5f, 0f, "breath_out");
            Sfx(lib, SfxId.BreathEnd, 0.6f, 0f, "breath_end");
            EditorUtility.SetDirty(lib);
            return lib;
        }

        private static void Ambient(AudioLibrary lib, EnvironmentId id, string file, float volume, bool nightSwap)
        {
            if (lib.FindAmbient(id) == null)
                lib.ambients.Add(new AmbientEntry { environment = id, clip = Clip("Ambient/amb_" + file + ".ogg"), volume = volume, nightSwap = nightSwap });
        }

        private static void Sfx(AudioLibrary lib, SfxId id, float volume, float pitch, params string[] files)
        {
            if (lib.Find(id) == null)
                lib.sfx.Add(new SfxEntry { id = id, clips = files.Select(f => Clip("Sfx/sfx_" + f + ".wav")).ToArray(), volume = volume, pitchVariation = pitch });
        }

        private static AudioClip Clip(string file)
        {
            AudioClip c = AssetDatabase.LoadAssetAtPath<AudioClip>(AudioArt + file);
            if (c == null) Debug.LogWarning("[마음 정원] 소리 파일을 못 찾았어요: " + file);
            return c;
        }

        // 긴 음악은 조금씩 읽고, 환경음은 압축한 채로, 효과음은 바로 나게 풀어 둬요 (폰 메모리)
        private static void UseAudioImport(string path)
        {
            AudioImporter a = AssetImporter.GetAtPath(path) as AudioImporter;
            if (a == null) return;
            bool sfx = path.Contains("/Sfx/"), song = path.Contains("/bgm_");
            AudioClipLoadType type = sfx ? AudioClipLoadType.DecompressOnLoad : song ? AudioClipLoadType.Streaming : AudioClipLoadType.CompressedInMemory;
            float quality = sfx ? 0.7f : 0.45f;
            AudioImporterSampleSettings s = a.defaultSampleSettings;
            if (s.loadType == type && Mathf.Approximately(s.quality, quality)) return;
            s.loadType = type;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = quality;
            s.preloadAudioData = true;
            a.defaultSampleSettings = s;
            a.SaveAndReimport();
        }

        // ---------- 도우미 ----------

        private static GameObject MakePlotPrefab(Material mat)
        {
            GameObject go = Place(GardenArt + PlotModel + ".fbx", null, "MG_Plot", Vector3.zero, 0f, mat);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, GardenArt + "MG_Plot.prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }

        // 색 띠 그림: 멀리서 옆 색이 번지지 않게 밉맵을 꺼요
        private static void UsePaletteImport(string path)
        {
            TextureImporter t = AssetImporter.GetAtPath(path) as TextureImporter;
            if (t == null || (!t.mipmapEnabled && t.wrapMode == TextureWrapMode.Clamp)) return;
            t.mipmapEnabled = false;
            t.wrapMode = TextureWrapMode.Clamp;
            t.textureCompression = TextureImporterCompression.Uncompressed;
            t.SaveAndReimport();
        }

        private static Sprite KitSprite(string name)
        {
            Sprite s = AssetDatabase.LoadAllAssetsAtPath(UiKit).OfType<Sprite>().FirstOrDefault(x => x.name == name);
            if (s == null) Debug.LogWarning("[마음 정원] UI 키트에서 그림을 못 찾았어요: " + name);
            return s;
        }

        private static void SetKit(GardenUIBase ui)
        {
            Set(ui, "font", MainFont);
            Set(ui, "panelSprite", KitSprite("Panel"));
            Set(ui, "buttonSprite", KitSprite("Button_Normal"));
            Set(ui, "pressedSprite", KitSprite("Button_Pressed"));
            Set(ui, "disabledSprite", KitSprite("Button_Disabled"));
            Set(ui, "pillSprite", KitSprite("Pill"));
            Set(ui, "closeSprite", KitSprite("Close"));
        }

        private static Material PlantMat(string name, Shader shader, Texture2D tex, Texture2D groundLight, float surface)
        {
            Material m = LoadOrCreate(name, shader, out _);
            m.shader = shader;
            m.SetTexture("_BaseMap", tex);
            m.SetTexture("_LightMap", groundLight);
            m.SetFloat("_Surface", surface);
            m.EnableKeyword(RenderWeight.Solid);       // 구멍이 있는 재질은 만든 쪽에서 꺼요 (Holes)
            EditorUtility.SetDirty(m);
            return m;
        }

        // 그림의 투명한 자리를 잘라내는 재질
        private static void Holes(Material m)
        {
            m.SetFloat("_Cutoff", 0.45f);
            m.DisableKeyword(RenderWeight.Solid);
        }

        // 잎 재질: 투명한 부분을 잘라내고 바람에 흔들려요
        private static Material LeafMat(string name, Shader shader, Texture2D groundLight, string save = null)
        {
            string tex = PlantArt + name + ".png";
            UseLeafImport(tex);
            Material m = PlantMat(save ?? name, shader, AssetDatabase.LoadAssetAtPath<Texture2D>(tex), groundLight, 1f);
            Holes(m);
            m.SetFloat("_WindAmount", 1f);
            m.SetFloat("_Soft", 1f);
            m.SetFloat("_SnowTake", 0.75f);     // 눈이 와도 꽃과 열매 색은 보이게
            return m;
        }

        // 잎 그림: 멀리서도 잎이 사라지지 않게 밉맵에서 투명도를 지켜요
        private static void UseLeafImport(string path)
        {
            TextureImporter t = AssetImporter.GetAtPath(path) as TextureImporter;
            if (t == null || t.mipMapsPreserveCoverage) return;
            t.alphaIsTransparency = true;
            t.mipmapEnabled = true;
            t.mipMapsPreserveCoverage = true;
            t.alphaTestReferenceValue = 0.45f;
            t.wrapMode = TextureWrapMode.Clamp;
            t.SaveAndReimport();
        }

        // 화면을 가득 채우는 풍경 그림 (color: 색 그림이면 true, 움직임 지도면 false)
        private static Texture2D SceneryTexture(string path, bool color)
        {
            TextureImporter t = AssetImporter.GetAtPath(path) as TextureImporter;
            if (t != null && (t.maxTextureSize != 4096 || t.mipmapEnabled || t.sRGBTexture != color || t.npotScale != TextureImporterNPOTScale.None))
            {
                t.maxTextureSize = 4096;
                t.mipmapEnabled = false;
                t.sRGBTexture = color;
                t.npotScale = TextureImporterNPOTScale.None;
                t.wrapMode = TextureWrapMode.Clamp;
                t.textureCompression = TextureImporterCompression.CompressedHQ;
                t.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // 모서리는 그대로 두고 가운데만 늘어나는 그림
        private static Sprite SlicedSprite(string path, float border)
        {
            IconSprite(path);
            TextureImporter t = AssetImporter.GetAtPath(path) as TextureImporter;
            Vector4 b = Vector4.one * border;
            if (t != null && t.spriteBorder != b)
            {
                t.spriteBorder = b;
                t.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        private static Sprite IconSprite(string path)
        {
            TextureImporter t = AssetImporter.GetAtPath(path) as TextureImporter;
            if (t != null && (t.textureType != TextureImporterType.Sprite || t.spriteImportMode != SpriteImportMode.Single))
            {
                t.textureType = TextureImporterType.Sprite;
                t.spriteImportMode = SpriteImportMode.Single;
                t.alphaIsTransparency = true;
                t.mipmapEnabled = false;
                t.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // 크기를 늘려도 모서리가 그대로인 칸 그림
        private static Sprite BorderSprite(string path, float border)
        {
            IconSprite(path);
            TextureImporter t = AssetImporter.GetAtPath(path) as TextureImporter;
            Vector4 b = new Vector4(border, border, border, border);
            if (t != null && t.spriteBorder != b)
            {
                t.spriteBorder = b;
                t.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        // 집과 방: 색과 그늘을 한 장에 구워 둔 그림. 멀리서 지글거리지 않게 밉맵을 켜요
        //  - 집과 방, 가구, 꿈 장소, 산책길은 한 단계 더 눌러 담아요 (내려받는 크기가 40MB쯤 줄어요).
        //    가까이서 보는 캐릭터와 반려동물, 그늘과 길을 담은 그림은 선명하게 둬요.
        private static readonly string[] Packed = { "House", "Room", "Room_Basics", "Room_More", "Room_Furniture3", "Garden_Furniture", "Garden_Furniture2",
            "Pond", "Tea", "Green", "Pier", "Sea", "Diner", "Meal", "Party", "Catch", "Walk_Finds", "Walk_Props", "Walk_Beach" };

        private static Texture2D BakedTexture(string path)
        {
            TextureImporter t = AssetImporter.GetAtPath(path) as TextureImporter;
            TextureImporterCompression pack = Packed.Contains(System.IO.Path.GetFileNameWithoutExtension(path).Substring(3))
                ? TextureImporterCompression.Compressed : TextureImporterCompression.CompressedHQ;
            if (t != null && (t.anisoLevel != 4 || t.wrapMode != TextureWrapMode.Clamp || t.textureCompression != pack))
            {
                t.maxTextureSize = 2048;
                t.mipmapEnabled = true;
                t.anisoLevel = 4;
                t.wrapMode = TextureWrapMode.Clamp;
                t.textureCompression = pack;
                t.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // 피부색·머리 색마다 머티리얼 하나씩
        private static Material[] KidColors(string kind, int count, Shader shader, Texture2D groundLight)
        {
            Material[] list = new Material[count];
            for (int i = 0; i < count; i++)
            {
                list[i] = PlantMat("MG_Player_" + kind + "_" + (i + 1), shader, BakedTexture(KidArt + "MG_Kid_" + kind + "_" + (i + 1) + ".png"), groundLight, 0f);
                list[i].SetFloat("_Receive", 0f);
                list[i].SetFloat("_Warm", 0.5f);
            }
            return list;
        }

        // 모델에는 모든 옷과 머리가 들어 있어요. 색을 나눠 입히고, 처음 모습만 켜 둬요
        private static void DressKid(GameObject model, Material skin, Material hair)
        {
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>())
            {
                string n = r.gameObject.name;
                if (n.EndsWith("__Skin")) r.sharedMaterial = skin;
                else if (n.EndsWith("__Hair")) r.sharedMaterial = hair;
                r.gameObject.SetActive(n.StartsWith("Base") || n == "Top_Coat" || n == "Hair_Bob__Hair" || n == "Hat_Pin");
            }
        }

        // 옷·머리·모자 하나. 값이 0이면 처음부터 가지고 있고, wear면 처음에 입고 시작해요
        private static ShopItem KidItem(string id, string displayName, AvatarSlot slot, string part, int price, int order, bool wear = false)
        {
            ShopItem item = MakeItem(id, displayName, price, order);
            item.kind = ShopItemKind.Avatar;
            item.slot = slot;
            item.modelPart = part;
            item.coversHair = part == "Hat_Straw" || part == "Hat_Beanie" || part == "Hat_Mongi";
            item.freeAtStart = price == 0;
            item.equipAtStart = wear;
            item.icon = IconSprite(KidArt + "Icons/MG_Icon_Kid_" + part + ".png");
            EditorUtility.SetDirty(item);
            return item;
        }

        // 몽이의 모자나 옷 하나. 값이 0이면 처음부터 가지고 있고, wear면 처음에 입고 시작해요
        private static ShopItem MongiItem(string file, string displayName, MongiSlot slot, int price, int order, bool wear = false)
        {
            string part = slot + "_" + file;
            ShopItem item = MakeItem("mongi_" + part.ToLowerInvariant(), displayName, price, order);
            item.kind = ShopItemKind.Mongi;
            item.mongiSlot = slot;
            item.modelPart = part;
            item.freeAtStart = price == 0;
            item.equipAtStart = wear;
            item.icon = IconSprite(MongiWearArt + "Icons/MG_Icon_Mongi_" + part + ".png");
            EditorUtility.SetDirty(item);
            return item;
        }

        // 몽이의 옷장을 뼈대에 붙여요. 모자와 안경은 머리, 손에 든 것은 왼팔, 나머지는 몸을 따라 움직여요.
        // 모델이 어떤 자세로 들어와도 맞게, 처음 자세(bindpose)를 기준으로 자리를 계산해요
        private static void DressMongi(GameObject model, Material mat)
        {
            SkinnedMeshRenderer[] skins = model.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            GameObject wear = Place(MongiWearArt + "MG_Mongi_Wear.fbx", model.transform.parent, "Wear", model.transform.localPosition, 0f, mat);
            PrefabUtility.UnpackPrefabInstance(wear, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (MeshRenderer r in wear.GetComponentsInChildren<MeshRenderer>(true))
            {
                string n = r.gameObject.name;
                string bone = n.EndsWith("__Knot") ? "Knot" : n.StartsWith("Hat_") || n.StartsWith("Face_") ? "Head" : n.StartsWith("Hand_") ? "ArmL" : "Body";
                bool found = false;
                foreach (SkinnedMeshRenderer s in skins)
                {
                    Transform[] bones = s.bones;
                    int i = System.Array.FindIndex(bones, b => b != null && b.name == bone);
                    if (i < 0) continue;
                    Matrix4x4 m = s.sharedMesh.bindposes[i] * s.transform.worldToLocalMatrix * r.transform.localToWorldMatrix;
                    Transform t = r.transform;
                    t.SetParent(bones[i], false);
                    t.localPosition = m.GetColumn(3);
                    t.localRotation = m.rotation;
                    t.localScale = m.lossyScale;
                    found = true;
                    break;
                }
                if (!found) Debug.LogWarning("[몽이 옷장] " + n + "을 붙일 뼈(" + bone + ")를 찾지 못했어요.");
                r.gameObject.SetActive(false);
            }
            Object.DestroyImmediate(wear);
        }

        // 피부색·머리 색 하나 (모두 무료)
        private static ShopItem KidColor(string id, string displayName, AvatarSlot slot, Material[] colors, int index)
        {
            ShopItem item = KidItem(id, displayName, slot, "", 0, index, index == 0);
            item.colorMaterial = colors[index];
            item.icon = IconSprite(KidArt + "Icons/MG_Icon_Kid_" + slot + "_" + (index + 1) + ".png");
            EditorUtility.SetDirty(item);
            return item;
        }

        // 정원 가구 하나. free면 처음에 1개를 창고에 받아요
        private static ShopItem GardenItem(string id, string displayName, string file, Material mat, int price, int order, int w, int d, float solidX, float solidZ, bool free)
        {
            ShopItem item = MakeItem(id, displayName, price, order);
            item.kind = ShopItemKind.Furniture;
            item.footprint = new Vector2Int(w, d);
            item.solid = new Vector2(solidX, solidZ);
            item.freeAtStart = free;
            item.walkable = item.unlimited = id == "furn_stonepath";
            item.glowsAtNight = id == "furn_streetlamp" || id == "furn_lantern";
            string art = GardenArt + "Furniture/";
            Dress(item, art + "MG_Garden_" + file, art + "Icons/MG_Icon_Garden_" + file + ".png", mat);
            return item;
        }

        // 벽지나 바닥 하나. file이 없으면 처음 모습이에요. trim: 벽 아래 나무판 색
        private static ShopItem SurfaceItem(string id, string displayName, ShopItemKind kind, string file, int price, int order, int trim)
        {
            ShopItem item = MakeItem(id, displayName, price, order);
            string art = HomeArt + "Covers/MG_";
            item.kind = kind;
            item.surface = file == null ? null : CoverTexture(art + file + ".png", kind == ShopItemKind.Wallpaper);
            item.trim = new Color(((trim >> 16) & 255) / 255f, ((trim >> 8) & 255) / 255f, (trim & 255) / 255f);
            item.icon = IconSprite(HomeArt + "Icons/MG_Icon_" + (file != null ? file : kind == ShopItemKind.Wallpaper ? "Wall_Basic" : "Floor_Basic") + ".png");
            EditorUtility.SetDirty(item);
            return item;
        }

        private static Texture2D CoverTexture(string path, bool repeat)
        {
            TextureImporter t = AssetImporter.GetAtPath(path) as TextureImporter;
            TextureWrapMode wrap = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            if (t != null && (t.anisoLevel != 4 || t.wrapMode != wrap || t.textureCompression != TextureImporterCompression.Compressed))
            {
                t.maxTextureSize = 2048;
                t.mipmapEnabled = true;
                t.anisoLevel = 4;
                t.wrapMode = wrap;
                t.textureCompression = TextureImporterCompression.Compressed;
                t.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // 벽지, 나무판, 바닥을 덮는 면. 무늬는 게임에서 RoomSurfaces가 정해요
        private static RoomSurfaces MakeSurfaces(GameObject room, ShopKeeper keeper, Material mat)
        {
            RoomSurfaces s = room.AddComponent<RoomSurfaces>();
            Set(s, "keeper", keeper);
            foreach (string part in new[] { "Paper", "Panel", "Floor" })
            {
                GameObject go = Place(HomeArt + "Covers/MG_Room_" + part + ".fbx", room.transform, "Cover_" + part, Vector3.zero, HomeYaw, mat);
                Renderer r = go.GetComponentInChildren<Renderer>();
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.enabled = false;
                Set(s, part.ToLowerInvariant(), r);
            }
            return s;
        }

        // 밤에 비추는 빛의 높이, 닿는 거리, 번지는 크기를 직접 정해요
        private static ShopItem Lit(ShopItem item, float height, float range, float halo)
        {
            item.glowsAtNight = true;
            item.lampHeight = height;
            item.lampRange = range;
            item.haloSize = halo;
            EditorUtility.SetDirty(item);
            return item;
        }

        private static ShopItem Side(ShopItem item, float x, float z)
        {
            item.lampSide = new Vector2(x, z);
            EditorUtility.SetDirty(item);
            return item;
        }

        private static ShopItem Arch(ShopItem item)
        {
            item.passUnder = true;
            EditorUtility.SetDirty(item);
            return item;
        }

        // 움직이는 조각이 따로 있는 가구: 몸통과 조각을 한 프리팹으로 묶어요 (풍차 날개, 모닥불 불꽃)
        private static ShopItem Moving(ShopItem item, string file, string part, Material partMat, Vector3 at, bool blades)
        {
            string art = GardenArt + "Furniture/MG_Garden_";
            GameObject root = Bundle(item, "MG_Garden_" + file);
            GameObject turn = AddPart(root, art + part + ".fbx", part, partMat, at, blades);
            if (blades) turn.AddComponent<WindmillBlades>();
            return SaveBundle(item, root, art + file);
        }

        private static GameObject Bundle(ShopItem item, string name)
        {
            GameObject root = new GameObject(name);
            GameObject body = (GameObject)Object.Instantiate(item.model, root.transform);
            body.name = "Body";
            return root;
        }

        // 조각 하나. at은 조각이 도는 가운데 자리예요
        private static GameObject AddPart(GameObject root, string model, string name, Material mat, Vector3 at, bool shadow)
        {
            GameObject turn = new GameObject(name);
            turn.transform.SetParent(root.transform, false);
            turn.transform.localPosition = at;
            GameObject view = Place(model, turn.transform, "View", Vector3.zero, HomeYaw, mat);
            if (!shadow) foreach (Renderer r in view.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            return turn;
        }

        private static ShopItem SaveBundle(ShopItem item, GameObject root, string path)
        {
            item.model = PrefabUtility.SaveAsPrefabAsset(root, path + "_Moving.prefab");
            Object.DestroyImmediate(root);
            EditorUtility.SetDirty(item);
            return item;
        }

        private static ShopItem Tall(ShopItem item)
        {
            item.tall = true;
            EditorUtility.SetDirty(item);
            return item;
        }

        private static ShopItem Fireplace(ShopItem item, Material flame)
        {
            GameObject root = Bundle(item, "MG_Room_Fireplace");
            GameObject fire = AddPart(root, GardenArt + "Furniture/MG_Garden_CampfireFlame.fbx", "Flame", flame, new Vector3(0f, 0.075f, -0.02f), false);
            fire.transform.localScale = new Vector3(0.713f, 0.62f, 0.589f);
            return SaveBundle(item, root, HomeArt + "MG_Room_Fireplace");
        }

        private static ShopItem Clock(ShopItem item, Material mat)
        {
            GameObject root = Bundle(item, "MG_Room_Clock");
            AddPart(root, HomeArt + "MG_Room_ClockPendulum.fbx", "Pendulum", mat, new Vector3(0f, 0.755f, 0f), false)
                .AddComponent<FurnitureMotion>().Set(FurnitureMotion.Kind.Swing, 2f, 6f, Vector3.zero, 0f);
            return SaveBundle(item, root, HomeArt + "MG_Room_Clock");
        }

        private static ShopItem Gramophone(ShopItem item, Material mat)
        {
            GameObject root = Bundle(item, "MG_Room_Gramophone");
            AddPart(root, HomeArt + "MG_Room_GramophoneRecord.fbx", "Record", mat, new Vector3(0f, 0.46f, -0.03f), false)
                .AddComponent<FurnitureMotion>().Set(FurnitureMotion.Kind.Spin, 100f, 0f, Vector3.zero, 0f);
            return SaveBundle(item, root, HomeArt + "MG_Room_Gramophone");
        }

        private static ShopItem Aquarium(ShopItem item, Material mat, Material water)
        {
            GameObject root = Bundle(item, "MG_Room_Aquarium");
            AddPart(root, HomeArt + "MG_Room_AquariumWater.fbx", "Water", water, Vector3.zero, false);
            string gold = HomeArt + "MG_Room_FishGold.fbx", blue = HomeArt + "MG_Room_FishBlue.fbx";
            Fish(root, gold, mat, 0.575f, 0.95f, 11f, 0.10f, 0.105f);
            Fish(root, gold, mat, 0.505f, 0.80f, -14f, 0.55f, 0.095f);
            Fish(root, blue, mat, 0.645f, 0.75f, 9f, 0.35f, 0.115f);
            return SaveBundle(item, root, HomeArt + "MG_Room_Aquarium");
        }

        private static void Fish(GameObject root, string model, Material mat, float height, float size, float pace, float start, float reach)
        {
            GameObject fish = AddPart(root, model, "Fish", mat, new Vector3(0f, height, -0.020f), false);
            fish.transform.localScale = Vector3.one * size;
            fish.AddComponent<FurnitureMotion>().Set(FurnitureMotion.Kind.Swim, pace, 0f, new Vector3(reach, 0.010f, 0.045f), start);
        }

        // 반려동물 침대·방석·장난감. solid: 내 캐릭터가 돌아가는 크기, height: 올라가 눕는 높이 (미터)
        private static ShopItem PetItem(string id, string displayName, string file, Shader shader, Texture2D groundLight, int price, int order, PetUse use, float solid, float height)
        {
            Material mat = PlantMat("MG_Room_" + file, shader, BakedTexture(HomeArt + "MG_Room_" + file + ".png"), groundLight, 0f);
            mat.SetFloat("_Warm", 1f);
            mat.SetFloat("_Receive", 0f);
            ShopItem item = RoomItem(id, displayName, file, mat, price, order, 1, 1, null);
            item.petUse = use;
            item.solid = new Vector2(solid, solid);
            item.petHeight = height;
            EditorUtility.SetDirty(item);
            return item;
        }

        // 반려동물 4종. 이름·가격·빠르기는 처음 만들 때만 정하고, 인스펙터에서 바꾼 값은 지켜요
        private static PetCatalog MakePets(Shader shader, Texture2D groundLight)
        {
            EnsureFolder("Assets", "Data");
            EnsureFolder("Assets/Data", "Pets");
            const string path = "Assets/Data/Pets/PetCatalog.asset";
            PetCatalog c = AssetDatabase.LoadAssetAtPath<PetCatalog>(path);
            if (c == null)
            {
                c = ScriptableObject.CreateInstance<PetCatalog>();
                AssetDatabase.CreateAsset(c, path);
            }
            PetDefinition[] made =
            {
                MakePet("cat", "고양이", "느긋하고 조용한 곳을 좋아해요", "Cat", PetGait.Walk, 0.5f, 1.6f, 11f, shader, groundLight, "치즈", "회색 줄무늬", "삼색"),
                MakePet("dog", "강아지", "꼬리를 흔들며 정원을 구경해요", "Dog", PetGait.Walk, 0.65f, 9f, 22f, shader, groundLight, "갈색", "크림", "초코"),
                MakePet("rabbit", "토끼", "깡충깡충 뛰며 풀 냄새를 맡아요", "Rabbit", PetGait.Hop, 0.6f, 5f, 8f, shader, groundLight, "하양", "갈색", "라벤더"),
                MakePet("duck", "오리", "뒤뚱뒤뚱 천천히 산책해요", "Duck", PetGait.Waddle, 0.36f, 3f, 8f, shader, groundLight, "노랑", "하양", "얼룩"),
            };
            c.pets = made.Concat((c.pets ?? new PetDefinition[0]).Where(x => x != null && !made.Contains(x))).ToArray();
            c.heartSprite = IconSprite(PetArt + "Icons/MG_Pet_Heart.png");
            c.feedIcon = IconSprite(PetArt + "Icons/MG_Pet_Bowl.png");
            EditorUtility.SetDirty(c);
            return c;
        }

        private static PetDefinition MakePet(string id, string displayName, string text, string file, PetGait gait, float speed, float tailSpeed, float tailSwing,
                                             Shader shader, Texture2D groundLight, params string[] colors)
        {
            string path = "Assets/Data/Pets/Pet_" + id + ".asset", model = PetArt + "MG_Pet_" + file;
            PetDefinition d = AssetDatabase.LoadAssetAtPath<PetDefinition>(path);
            if (d == null)
            {
                d = ScriptableObject.CreateInstance<PetDefinition>();
                d.id = id;
                d.displayName = displayName;
                d.profileText = text;
                d.gait = gait;
                d.walkSpeed = speed;
                d.tailSpeed = tailSpeed;
                d.tailSwing = tailSwing;
                d.coatNames = colors;
                AssetDatabase.CreateAsset(d, path);
            }
            d.coats = new Material[colors.Length];
            d.icons = new Sprite[colors.Length];
            for (int i = 0; i < colors.Length; i++)
            {
                string n = file + "_" + (i + 1);
                d.coats[i] = PlantMat("MG_Pet_" + n, shader, BakedTexture(PetArt + "MG_Pet_" + n + ".png"), groundLight, 0f);
                d.coats[i].SetFloat("_Receive", 0f);
                d.coats[i].SetFloat("_Warm", 0.5f);
                d.icons[i] = IconSprite(PetArt + "Icons/MG_Icon_Pet_" + n + ".png");
            }

            ModelImporter m = AssetImporter.GetAtPath(model + ".fbx") as ModelImporter;
            if (m != null && (m.importAnimation || m.materialImportMode != ModelImporterMaterialImportMode.None))
            {
                m.importAnimation = false;
                m.materialImportMode = ModelImporterMaterialImportMode.None;
                m.SaveAndReimport();
            }
            GameObject go = Place(model + ".fbx", null, "MG_Pet_" + file, Vector3.zero, 0f, d.coats[0]);
            foreach (Animator a in go.GetComponentsInChildren<Animator>()) Object.DestroyImmediate(a);     // 몸짓은 PetRig가 만들어요
            d.model = PrefabUtility.SaveAsPrefabAsset(go, model + ".prefab");
            Object.DestroyImmediate(go);
            EditorUtility.SetDirty(d);
            return d;
        }

        // 이름과 가격은 처음 만들 때만 정해요. 나중에 인스펙터에서 바꾼 값은 지켜요
        private static ShopItem MakeItem(string id, string displayName, int price, int order)
        {
            EnsureFolder("Assets", "Data");
            EnsureFolder("Assets/Data", "Shop");
            string path = "Assets/Data/Shop/Item_" + id + ".asset";
            ShopItem item = AssetDatabase.LoadAssetAtPath<ShopItem>(path);
            if (item != null) return item;
            item = ScriptableObject.CreateInstance<ShopItem>();
            item.id = id;
            item.displayName = displayName;
            item.price = price;
            item.sortOrder = order;
            AssetDatabase.CreateAsset(item, path);
            return item;
        }

        // 모델 프리팹과 아이콘 연결
        private static void Dress(ShopItem item, string model, string icon, Material mat)
        {
            GameObject go = Place(model + ".fbx", null, System.IO.Path.GetFileName(model), Vector3.zero, HomeYaw, mat);
            if (item.flat || item.walkable)
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            item.model = PrefabUtility.SaveAsPrefabAsset(go, model + ".prefab");
            Object.DestroyImmediate(go);
            item.icon = IconSprite(icon);
            EditorUtility.SetDirty(item);
        }

        // 방 가구 하나: 모델 프리팹과 상점 정보 파일을 만들어요. start가 있으면 처음부터 그 칸에 놓여 있어요
        private static ShopItem RoomItem(string id, string displayName, string file, Material mat, int price, int order, int w, int d, Vector2Int? start)
        {
            ShopItem item = MakeItem(id, displayName, price, order);
            item.kind = ShopItemKind.RoomFurniture;
            item.footprint = new Vector2Int(w, d);
            item.flat = id == "room_rug";
            item.freeAtStart = start.HasValue;
            item.roomStartCell = start.HasValue ? start.Value : Vector2Int.zero;
            item.glowsAtNight = id == "room_lamp";

            Dress(item, HomeArt + "MG_Room_" + file, HomeArt + "Icons/MG_Icon_Room_" + file + ".png", mat);
            return item;
        }

        // 상점 목록. 여기 없는 물건(나중에 직접 넣은 것)은 그대로 둬요
        private static ShopCatalog MakeCatalog(params ShopItem[] items)
        {
            const string path = "Assets/Data/Shop/ShopCatalog.asset";
            ShopCatalog c = AssetDatabase.LoadAssetAtPath<ShopCatalog>(path);
            if (c == null)
            {
                c = ScriptableObject.CreateInstance<ShopCatalog>();
                AssetDatabase.CreateAsset(c, path);
            }
            c.items = items.Concat((c.items ?? new ShopItem[0]).Where(x => x != null && !items.Contains(x))).ToArray();
            EditorUtility.SetDirty(c);
            return c;
        }

        // 단계별 프리팹 4개를 만들고 식물 파일에 연결해요
        private static PlantData MakePlant(PlantKind kind, string file, string id, string displayName, string description,
                                           float sprout, float growing, float complete, int price,
                                           string harvestId, string harvestName, Material mat, int starterSeeds = 0, string look = "")
        {
            EnsureFolder("Assets", "Data");
            EnsureFolder("Assets/Data", "Plants");
            string path = PlantDataFolder + "/Plant_" + file + look + ".asset";
            PlantData d = AssetDatabase.LoadAssetAtPath<PlantData>(path);
            if (d == null)
            {
                d = ScriptableObject.CreateInstance<PlantData>();
                d.id = id;
                d.displayName = displayName;
                d.description = description;
                d.hoursToSprout = sprout;
                d.hoursToGrowing = growing;
                d.hoursToComplete = complete;
                d.seedPrice = price;
                d.starterSeeds = starterSeeds;
                d.harvestItemId = harvestId;
                d.harvestItemName = harvestName;
                AssetDatabase.CreateAsset(d, path);
            }
            d.kind = kind;
            d.stageModels = new GameObject[PlantData.StageCount];
            for (int i = 0; i < PlantData.StageCount; i++)
            {
                string model = PlantArt + "MG_Plant_" + file + "_" + (i + 1);
                if (AssetDatabase.LoadAssetAtPath<GameObject>(model + ".fbx") == null)
                {
                    Debug.LogWarning("[마음 정원] 식물 모델이 없어요: " + model);
                    continue;
                }
                GameObject go = Place(model + ".fbx", null, "MG_Plant_" + file + "_" + (i + 1), Vector3.zero, 0f, mat);
                d.stageModels[i] = PrefabUtility.SaveAsPrefabAsset(go, model + look + ".prefab");
                Object.DestroyImmediate(go);
            }
            d.seedIcon = IconSprite(PlantArt + "MG_Seed_" + file + look + ".png");
            d.seedPicture = IconSprite(PlantArt + "Codex/MG_SeedPic_" + file + ".png");
            d.stageSprites = Enumerable.Range(1, PlantData.StageCount).Select(n => IconSprite(PlantArt + "Codex/MG_Stage_" + file + look + "_" + n + ".png")).ToArray();
            d.harvestIcon = d.IsHarvestable ? IconSprite(PlantArt + "MG_Harvest_" + file + look + ".png") : null;
            EditorUtility.SetDirty(d);
            return d;
        }

        // 특별한 식물: file 식물의 모델에 다른 재질을 입혀요
        private static PlantData MakeRare(PlantKind kind, string file, string of, string id, string displayName, string description,
                                          float sprout, float growing, float complete, int sunshine, string harvestName, Material mat,
                                          RareWhen when, string hint, string found, string deep, string mid, string ray, string glow, int petals)
        {
            PlantData d = MakePlant(kind, file, id, displayName, description, sprout, growing, complete, 0, id, harvestName, mat, 0, "_Rare");
            d.harvestSunshine = sunshine;
            d.rareOf = of;
            d.rareWhen = when;
            d.rareHint = hint;
            d.rareFound = found;
            d.rareDeep = Hex(deep);
            d.rareMid = Hex(mid);
            d.rareRay = Hex(ray);
            d.rareGlow = Hex(glow);
            d.rarePetals = Enumerable.Range(1, petals).Select(n => IconSprite("Assets/Art/UI/Rare/MG_Rare_" + file + "_P" + n + ".png")).ToArray();
            d.rareWreath = IconSprite("Assets/Art/UI/Rare/MG_Rare_" + file + "_Wreath.png");
            EditorUtility.SetDirty(d);
            return d;
        }

        // 온실에서 만나는 꽃: file 꽃의 모델에 다른 재질을 입혀요
        private static PlantData MakeMix(string file, string of, string id, string displayName, string description,
                                         float sprout, float growing, float complete, int sunshine, string harvestName, Material mat)
        {
            PlantData d = MakePlant(PlantKind.Flower, file, id, displayName, description, sprout, growing, complete, 0, id, harvestName, mat, 0, "_Mix");
            d.harvestSunshine = sunshine;
            d.mixOf = of;
            EditorUtility.SetDirty(d);
            return d;
        }

        private static void SetObjects(Object target, string field, Object[] values)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field);
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // 고정된 물건(나무 밑동·바위·돌길·벤치)에서 높이 yMin~yMax 부분이 덮는 자리를 10cm 칸으로 칠해요
        private static byte[] BakeFootprint(Transform statics, float yMin, float yMax)
        {
            const int res = GrassMask.Resolution;
            byte[] bits = new byte[res * res / 8];
            foreach (string name in new[] { "Canopy", "Moss_and_path", "Bench" })
            {
                Transform root = statics.Find(name);
                if (root == null) { Debug.LogWarning("[마음 정원] 못 찾았어요: " + name); continue; }
                foreach (MeshFilter mf in root.GetComponentsInChildren<MeshFilter>())
                {
                    Matrix4x4 m = mf.transform.localToWorldMatrix;
                    Vector3[] v = mf.sharedMesh.vertices.Select(p => m.MultiplyPoint3x4(p)).ToArray();
                    int[] tris = mf.sharedMesh.triangles;
                    for (int i = 0; i < tris.Length; i += 3)
                    {
                        Vector3 a = v[tris[i]], b = v[tris[i + 1]], c = v[tris[i + 2]];
                        if (Mathf.Min(a.y, Mathf.Min(b.y, c.y)) > yMax || Mathf.Max(a.y, Mathf.Max(b.y, c.y)) < yMin) continue;
                        float longest = Mathf.Max((b - a).magnitude, Mathf.Max((c - a).magnitude, (c - b).magnitude));
                        int n = Mathf.Max(1, Mathf.CeilToInt(longest / 0.05f));
                        for (int s = 0; s <= n; s++)
                            for (int t = 0; t <= n - s; t++)
                            {
                                Vector3 p = a + (b - a) * ((float)s / n) + (c - a) * ((float)t / n);
                                if (p.y < yMin || p.y > yMax) continue;
                                int x = Mathf.FloorToInt((p.x + GrassMask.HalfSize) * GrassMask.CellsPerMeter);
                                int z = Mathf.FloorToInt((p.z + GrassMask.HalfSize) * GrassMask.CellsPerMeter);
                                if (x < 0 || z < 0 || x >= res || z >= res) continue;
                                int k = z * res + x;
                                bits[k >> 3] |= (byte)(1 << (k & 7));
                            }
                    }
                }
            }
            return bits;
        }

        // 물건이 4% 넘게 걸친 1m 칸에는 밭을 놓지 못해요
        private static int[] BlockedCells(byte[] bits)
        {
            const int res = GrassMask.Resolution;
            List<int> list = new List<int>();
            for (int gx = -GardenPlots.HalfCells; gx < GardenPlots.HalfCells; gx++)
                for (int gz = -GardenPlots.HalfCells; gz < GardenPlots.HalfCells; gz++)
                {
                    int count = 0;
                    for (int x = 0; x < 10; x++)
                        for (int z = 0; z < 10; z++)
                        {
                            int k = ((gz + GardenPlots.HalfCells) * 10 + z) * res + (gx + GardenPlots.HalfCells) * 10 + x;
                            if ((bits[k >> 3] & (1 << (k & 7))) != 0) count++;
                        }
                    if (count > 4) list.Add(GardenPlots.Encode(gx, gz));
                }
            return list.ToArray();
        }

        private static void SetBytes(Object target, string field, byte[] values)
        {
            SetInts(target, field, values.Select(b => (int)b).ToArray());
        }

        private static void SetInts(Object target, string field, int[] values)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field);
            p.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).intValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // FBX를 장면에 놓고, 모든 렌더러에 머티리얼을 입혀요.
        private static GameObject Place(string path, Transform parent, string name, Vector3 pos, float yaw, Material mat)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            // FBX 자체에 들어 있는 회전(Blender에서 온 -90도 등)은 지키고, 그 위에 방향만 돌려요.
            // (이걸 덮어쓰면 섬처럼 오브젝트가 하나뿐인 모델이 옆으로 눕거나 뒤집혀요)
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f) * prefab.transform.localRotation;
            if (mat != null)
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
                {
                    Material[] ms = new Material[r.sharedMaterials.Length];
                    for (int i = 0; i < ms.Length; i++) ms[i] = mat;
                    r.sharedMaterials = ms;
                }
            return go;
        }

        // 사람 뼈대로 가져오기: 다른 캐릭터의 걷기·뛰기 동작을 같이 쓸 수 있어요
        private static void UseHumanImport(string path)
        {
            ModelImporter m = AssetImporter.GetAtPath(path) as ModelImporter;
            if (m != null && m.animationType != ModelImporterAnimationType.Human)
            {
                m.animationType = ModelImporterAnimationType.Human;
                m.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                m.importAnimation = false;
                m.materialImportMode = ModelImporterMaterialImportMode.None;
                m.SaveAndReimport();
            }
            Avatar a = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
            if (a == null || !a.isValid || !a.isHuman)
                Debug.LogError("[마음 정원] 캐릭터 뼈대를 사람 모양으로 읽지 못했어요: " + path);
        }

        // 섞는 동작마다 재생 빠르기 정하기 (steps 순서)
        private static void SetClipSpeeds(RuntimeAnimatorController ctrl, params float[] speeds)
        {
            BlendTree tree = ((AnimatorController)ctrl).layers[0].stateMachine.defaultState.motion as BlendTree;
            if (tree == null) return;
            ChildMotion[] c = tree.children;
            for (int i = 0; i < c.Length && i < speeds.Length; i++) c[i].timeScale = speeds[i];
            tree.children = c;
            EditorUtility.SetDirty(tree);
        }

        private static Animator SetupAnimator(GameObject model, RuntimeAnimatorController ctrl)
        {
            Animator a = model.GetComponent<Animator>();
            if (a == null) a = model.AddComponent<Animator>();
            a.runtimeAnimatorController = ctrl;
            a.applyRootMotion = false;   // 이동은 스크립트가 해요
            a.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            return a;
        }

        // Speed 값 하나로 대기 → 걷기 → 뛰기를 섞는 컨트롤러
        private static RuntimeAnimatorController MakeController(string path, string fbxPath, (string clip, float speed)[] steps)
        {
            List<AnimationClip> clips = AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToList();
            if (AssetDatabase.LoadMainAssetAtPath(path) != null) AssetDatabase.DeleteAsset(path);
            AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ctrl.CreateBlendTreeInController("Move", out BlendTree tree, 0);
            tree.blendParameter = "Speed";
            tree.blendType = BlendTreeType.Simple1D;
            tree.useAutomaticThresholds = false;
            foreach ((string clip, float speed) in steps)
            {
                AnimationClip c = clips.FirstOrDefault(x => x.name == clip) ?? clips.FirstOrDefault(x => x.name.EndsWith(clip));
                if (c == null) { Debug.LogWarning("[마음 정원] 애니메이션을 못 찾았어요: " + fbxPath + " / " + clip); continue; }
                tree.AddChild(c, speed);
            }
            EditorUtility.SetDirty(ctrl);
            return ctrl;
        }

        private static Mesh LoadMesh(string fbxPath)
        {
            return AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<Mesh>().FirstOrDefault();
        }

        private static void Field(Transform parent, string name, Mesh mesh, Material mat, float density,
                                  Vector2 height, Vector2 width, float clumping, int seed, float size)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            GrassField f = go.AddComponent<GrassField>();
            SerializedObject so = new SerializedObject(f);
            so.FindProperty("customMesh").objectReferenceValue = mesh;
            so.FindProperty("material").objectReferenceValue = mat;
            so.FindProperty("areaSize").vector2Value = new Vector2(size, size);
            so.FindProperty("clipRadius").floatValue = GrassRadius;   // 섬 가운데(원점) 기준 둥글게
            so.FindProperty("clipCenter").vector3Value = Vector3.zero;
            so.FindProperty("densityPerSquareMeter").floatValue = density;
            so.FindProperty("heightRange").vector2Value = height;
            so.FindProperty("widthRange").vector2Value = width;
            so.FindProperty("clumping").floatValue = clumping;
            so.FindProperty("seed").intValue = seed;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Set(Object target, string field, Object value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field);
            if (p == null) { Debug.LogWarning("[마음 정원] 칸을 찾지 못했어요: " + target.GetType().Name + "." + field); return; }
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetBool(Object target, string field, bool value)
        {
            SerializedObject so = new SerializedObject(target);
            so.FindProperty(field).boolValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetFloat(Object target, string field, float value)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field);
            if (p == null) { Debug.LogWarning("[마음 정원] 칸을 찾지 못했어요: " + target.GetType().Name + "." + field); return; }
            p.floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // 풀 머티리얼: Astra 색 기준표 값으로 맞춰요
        private static Material GrassMat(string name, Shader shader, Texture2D groundLight)
        {
            Material m = LoadOrCreate(name, shader, out _);
            if (m.shader != shader) m.shader = shader;
            m.SetColor("_GroundColor", Hex(GrassRoot));
            m.SetColor("_BaseColor", Hex(GrassMid));
            m.SetColor("_TipColor", Hex(GrassTip));
            m.SetColor("_PatchColor", Hex(SunPatch));
            m.SetFloat("_PatchAmount", 0.2f);   // 햇빛 얼룩은 Astra 그늘 지도가 주로 맡아요
            m.SetTexture("_GroundLight", groundLight);
            m.SetFloat("_GroundLightSize", 18f);
            m.SetFloat("_GroundLightAmount", 1f);
            m.SetFloat("_Variation", 0.06f);
            m.SetColor("_ShadowTint", Hex(ShadowTint));
            m.SetFloat("_Softness", 0.6f);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material LitMat(string name, Shader shader, string hex)
        {
            Material m = LoadOrCreate(name, shader, out _);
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
