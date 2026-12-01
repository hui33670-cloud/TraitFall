#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 제2챕터(신비의 고대숲) 전용 씬 Assets/Scenes/4_ForestGameScene.unity 를 생성/재구성합니다.
/// - 4_GameScene의 핵심 플레이어·카메라·UI·매니저 구성을 그대로 복사한 뒤 성탑 던전 맵을 제거하고
/// - Kenney Nature Kit(CC0) 기반 3D 숲 협곡·절벽·수림·고대 유적과 5개 점프맵 코스를 배치합니다.
/// </summary>
public static class JumpMapForestBuilder
{
    private const string SourceGameScenePath = "Assets/Scenes/4_GameScene.unity";
    private const string TargetForestScenePath = "Assets/Scenes/4_ForestGameScene.unity";
    private const string LayoutJsonPath = "Assets/Editor/JumpMapForestLayouts.json";

    private const string ForestPrefabDir = "Assets/0_Common/1_LocalBundles/Prefabs/Forest/";
    private const string ForestMaterialDir = "Assets/Resources/Materials/Forest/";
    private const string PlatformPrefabDir = "Assets/0_Common/1_LocalBundles/Prefabs/PuzzlePlatforms/";
    private const string HazardPrefabDir = "Assets/0_Common/1_LocalBundles/Prefabs/Hazards/";
    private const string SawbladePrefabPath = "Assets/Gridness Studios/Elementary Dungeon Pack Lite/Prefabs/Sawblade.prefab";

    private const float BoundWest = -12.0f;
    private const float BoundEast = 14.0f;
    private const float BoundSouth = -7.5f;
    private const float BoundNorth = 89.5f;

#pragma warning disable 0649
    [System.Serializable]
    private class ForestItem
    {
        public string kind;
        public string name;
        public float[] center;
        public float[] size;
        public float[] move;
        public float speed;
        public int mobs;
        public float mobLane;
        public float mobRange;
        public bool checkpoint;
        public float height;
        public float width;
        public string dir;
        public float[] patrolAxis;
        public float patrolDistance;
        public float spinSpeed;
        public float[] direction;
        public float pushSpeed;
        public float rangeLength;
        public float laneWidth;
        public float detectRadius;
        public float idleSeconds;
        public float warningSeconds;
        public float activeSeconds;
        public float timeOffset;
    }

    [System.Serializable]
    private class ForestStageLayout
    {
        public int stageNumber;
        public float parTime;
        public float[] startCenter;
        public float[] startSize;
        public float[] goalCenter;
        public float[] goalSize;
        public List<ForestItem> items = new List<ForestItem>();
        public List<ForestItem> extras = new List<ForestItem>();
    }

    [System.Serializable]
    private class ForestLayoutFile
    {
        public List<ForestStageLayout> stages = new List<ForestStageLayout>();
    }
#pragma warning restore 0649

    [MenuItem("Tools/TraitFall/Build 4_ForestGameScene (Stage 2 Biome)")]
    public static void BuildFromMenu()
    {
        Debug.Log(BuildForestScene());
    }

    public static string BuildForestScene()
    {
        var report = new StringBuilder();
        if (!File.Exists(LayoutJsonPath))
            return "[JumpMapForestBuilder] 레이아웃 JSON 없음: " + LayoutJsonPath;

        var layout = JsonUtility.FromJson<ForestLayoutFile>(File.ReadAllText(LayoutJsonPath));
        if (layout == null || layout.stages == null || layout.stages.Count == 0)
            return "[JumpMapForestBuilder] 레이아웃 데이터가 비어 있습니다.";

        string prevScenePath = SceneManager.GetActiveScene().path;
        if (!File.Exists(TargetForestScenePath))
        {
            if (!AssetDatabase.CopyAsset(SourceGameScenePath, TargetForestScenePath))
                return "[JumpMapForestBuilder] 씬 복제 실패: " + SourceGameScenePath;
            AssetDatabase.Refresh();
        }

        Scene scene = EditorSceneManager.OpenScene(TargetForestScenePath, OpenSceneMode.Single);
        try
        {
            StripChapter1DungeonRoots(scene);
            ConfigureForestLighting(scene);
            BuildForestEnvironment(scene);

            var mossMat = LoadMat("M_ForestMossPlatform.mat");
            var woodMat = LoadMat("M_ForestWoodPlatform.mat");
            var stoneMat = LoadMat("M_ForestAncientStone.mat");

            foreach (var stage in layout.stages)
            {
                report.AppendLine(BuildStageCourse(scene, stage, mossMat, woodMat, stoneMat));
            }

            Physics.SyncTransforms();
            ValidateForestCourses(report, layout);

            EditorSceneManager.MarkSceneDirty(scene);
            bool saved = EditorSceneManager.SaveScene(scene);
            report.Insert(0, saved
                ? "[JumpMapForestBuilder] 4_ForestGameScene 구축 및 저장 완료\n"
                : "[JumpMapForestBuilder] 4_ForestGameScene 구축 후 저장 실패\n");

            CaptureForestVerifyShotsFromArgs(scene, report);
        }
        finally
        {
            if (!string.IsNullOrEmpty(prevScenePath) && prevScenePath != TargetForestScenePath && File.Exists(prevScenePath))
                EditorSceneManager.OpenScene(prevScenePath, OpenSceneMode.Single);
        }

        return report.ToString();
    }

    private static void StripChapter1DungeonRoots(Scene scene)
    {
        var removeNames = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase)
        {
            "Environment",
            "[CustomPuzzlePlatforms]",
            "[Stage_1_DungeonMap]",
            "[Forest_Environment]",
            "[Stage_1_Platforms]",
            "[Stage_2_Platforms]",
            "[Stage_3_Platforms]",
            "[Stage_4_Platforms]",
            "[Stage_5_Platforms]",
            "[Stage_6_Platforms]"
        };

        foreach (var go in scene.GetRootGameObjects())
        {
            if (go == null) continue;
            if (removeNames.Contains(go.name) || go.name.EndsWith("_DungeonMap]") || go.name.EndsWith("_Platforms]"))
            {
                Object.DestroyImmediate(go);
            }
            else if (go.name == "GameScene")
            {
                var pcs = go.GetComponent<PuzzleCourseSetup>();
                if (pcs != null) Object.DestroyImmediate(pcs);

                var gs = go.GetComponent<GameScene>();
                if (gs != null)
                {
                    gs.clearTitle = "고대숲 클리어!";
                    gs.clearSummary = "자연의 특성을 살려 신비의 고대숲을 돌파했습니다!";
                    gs.currentStageNumber = 201;
                    EditorUtility.SetDirty(gs);
                }
            }
            else if (go.name == "HPlayer")
            {
                go.transform.position = new Vector3(0f, 1.50f, 0f);
                go.transform.rotation = Quaternion.identity;
                EditorUtility.SetDirty(go);
            }
        }
    }

    private static void ConfigureForestLighting(Scene scene)
    {
        var skyMat = LoadMat("M_ForestCanopySkybox.mat");
        if (skyMat != null) RenderSettings.skybox = skyMat;

        Color fogCol = new Color(0.58f, 0.76f, 0.74f, 1f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = fogCol;
        RenderSettings.fogDensity = 0.0075f;

        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.62f, 0.78f, 0.88f, 1f);
        RenderSettings.ambientEquatorColor = new Color(0.50f, 0.62f, 0.46f, 1f);
        RenderSettings.ambientGroundColor = new Color(0.30f, 0.34f, 0.24f, 1f);
        RenderSettings.ambientIntensity = 0.95f;

        var forestProfile = EnsureForestVolumeProfile();

        foreach (var go in scene.GetRootGameObjects())
        {
            if (go == null) continue;
            if (go.name == "Directional Light")
            {
                var light = go.GetComponent<Light>();
                if (light != null)
                {
                    light.color = new Color(1.0f, 0.93f, 0.78f, 1f);
                    light.intensity = 1.30f;
                    light.shadows = LightShadows.Soft;
                    EditorUtility.SetDirty(light);
                }
                // 카메라 방향(-X,-Z)에서 (+X,+Z) 숲 협곡과 캐릭터 정면을 부드럽게 비추는 지브리풍 순광
                go.transform.rotation = Quaternion.Euler(46f, 38f, 0f);
            }
            else if (forestProfile != null && (go.name == "Global_RenewVolume" || go.name == "Global_ToonVolume"))
            {
                var vol = go.GetComponent<UnityEngine.Rendering.Volume>();
                if (vol != null)
                {
                    vol.sharedProfile = forestProfile;
                    EditorUtility.SetDirty(vol);
                }
            }
            else
            {
                var cam = go.GetComponent<Camera>();
                if (cam != null)
                {
                    cam.clearFlags = skyMat != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
                    cam.backgroundColor = fogCol;
                    EditorUtility.SetDirty(cam);
                }
            }
        }
    }

    private static UnityEngine.Rendering.VolumeProfile EnsureForestVolumeProfile()
    {
        const string stage1Path = "Assets/5_Renew/Materials/VP_R_Stage1.asset";
        const string forestPath = "Assets/5_Renew/Materials/VP_R_Forest.asset";
        if (!File.Exists(forestPath) && File.Exists(stage1Path))
        {
            AssetDatabase.CopyAsset(stage1Path, forestPath);
            AssetDatabase.Refresh();
        }
        var profile = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>(forestPath);
        if (profile == null) return null;

        foreach (var comp in profile.components)
        {
            if (comp is UnityEngine.Rendering.Universal.Bloom bloom)
            {
                bloom.threshold.value = 0.92f;
                bloom.intensity.value = 0.38f;
                bloom.tint.value = new Color(1.0f, 0.93f, 0.78f, 1f);
            }
            else if (comp is UnityEngine.Rendering.Universal.ColorAdjustments adj)
            {
                adj.postExposure.value = 0.10f;
                adj.contrast.value = 14f;
                adj.saturation.value = 16f;
            }
            else if (comp is UnityEngine.Rendering.Universal.SplitToning split)
            {
                split.shadows.value = new Color(0.24f, 0.40f, 0.46f, 1f);
                split.highlights.value = new Color(1.0f, 0.90f, 0.70f, 1f);
                split.balance.value = 12f;
            }
            else if (comp is UnityEngine.Rendering.Universal.Vignette vig)
            {
                vig.color.value = new Color(0.10f, 0.16f, 0.13f, 1f);
                vig.intensity.value = 0.22f;
            }
            else if (comp is UnityEngine.Rendering.Universal.LiftGammaGain lgg)
            {
                lgg.lift.value = new Vector4(0.97f, 1.00f, 0.98f, 0f);
                lgg.gain.value = new Vector4(0.99f, 1.00f, 0.97f, 0f);
            }
            EditorUtility.SetDirty(comp);
        }
        EditorUtility.SetDirty(profile);
        return profile;
    }

    private static readonly string[] CanyonTreePrefabs =
    {
        "tree_pineTallA", "tree_pineTallB", "tree_pineTallC",
        "tree_pineDefaultA", "tree_pineRoundA", "tree_oak", "tree_detailed", "tree_default"
    };

    private static readonly string[] SlenderPinePrefabs =
    {
        "tree_pineTallA", "tree_pineTallB", "tree_pineTallC", "tree_pineDefaultA"
    };

    private static void BuildForestEnvironment(Scene scene)
    {
        var envRoot = new GameObject("[Forest_Environment]");
        SceneManager.MoveGameObjectToScene(envRoot, scene);

        const float waterTopY = -6.30f;

        // 1. 바깥 사각 테두리가 안개 너머로 자연스럽게 녹아들도록 충분히 넓은 수면 & 투명 낙하 데스존 배치
        var swampMat = LoadMat("M_ForestSwampWater.mat");
        if (swampMat != null)
        {
            var waterFloor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            waterFloor.name = "Forest_SwampWaterVisual";
            waterFloor.transform.SetParent(envRoot.transform, false);
            waterFloor.transform.position = new Vector3(2f, waterTopY - 0.20f, 44f);
            waterFloor.transform.localScale = new Vector3(900f, 0.4f, 900f);
            var wCol = waterFloor.GetComponent<Collider>();
            if (wCol != null) Object.DestroyImmediate(wCol);
            var wMr = waterFloor.GetComponent<MeshRenderer>();
            if (wMr != null)
            {
                wMr.sharedMaterial = swampMat;
                wMr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                wMr.receiveShadows = false;
            }
        }

        var fallZone = GameObject.CreatePrimitive(PrimitiveType.Cube);
        fallZone.name = "Forest_AbyssFallZone";
        fallZone.transform.SetParent(envRoot.transform, false);
        fallZone.transform.position = new Vector3(1f, -5.6f, 41f);
        fallZone.transform.localScale = new Vector3(95f, 2.0f, 130f);
        var fallMr = fallZone.GetComponent<MeshRenderer>();
        if (fallMr != null) Object.DestroyImmediate(fallMr);
        var fallMf = fallZone.GetComponent<MeshFilter>();
        if (fallMf != null) Object.DestroyImmediate(fallMf);
        var fallCol = fallZone.GetComponent<BoxCollider>();
        fallCol.isTrigger = true;
        var hazard = fallZone.AddComponent<HJumpMapHazard>();
        hazard.animateLavaFlow = false;

        // 2. RefreshMapBounds 호환 협곡 외곽 차단 벽 (전 높이/전 둘레 이탈 원천 차단)
        float midX = (BoundWest + BoundEast) * 0.5f;
        float midZ = (BoundSouth + BoundNorth) * 0.5f;
        float spanX = (BoundEast - BoundWest) + 4f;
        float spanZ = (BoundNorth - BoundSouth) + 4f;
        var boundsRoot = new GameObject("ForestBoundaries");
        boundsRoot.transform.SetParent(envRoot.transform, false);
        CreateBoundaryWall(boundsRoot.transform, "Wall_West", new Vector3(BoundWest, 16f, midZ), new Vector3(1.2f, 72f, spanZ));
        CreateBoundaryWall(boundsRoot.transform, "Wall_East", new Vector3(BoundEast, 16f, midZ), new Vector3(1.2f, 72f, spanZ));
        CreateBoundaryWall(boundsRoot.transform, "Wall_South", new Vector3(midX, 16f, BoundSouth), new Vector3(spanX, 72f, 1.2f));
        CreateBoundaryWall(boundsRoot.transform, "Wall_North", new Vector3(midX, 16f, BoundNorth), new Vector3(spanX, 72f, 1.2f));

        // 3. 지상 접지형 숲 절벽·나무·덤불·수련 배경 (모든 배경 소품은 콜라이더·그림자 비활성으로 렉/부유 제로)
        BuildGroundedForestCanyonScenery(scene, envRoot.transform, waterTopY);

        // 4. 경량화된 숲속 꽃가루·반딧불 파티클 (그림자 비활성)
        CreateForestPollenParticles(envRoot.transform);
    }

    private struct FloraPlacementRequest
    {
        public GameObject supportRock;
        public string modelName;
        public float centerX;
        public float centerZ;
        public float fallbackTopY;
        public float yawDeg;
        public float uniformScale;
        public float footprintRadius;
        public float maxSlopeDiff;
        public float sinkDepth;
    }

    private static void BuildGroundedForestCanyonScenery(Scene scene, Transform envRoot, float waterTopY)
    {
        var cliffsRoot = new GameObject("ForestCanyonCliffs");
        cliffsRoot.transform.SetParent(envRoot, false);
        var floraRoot = new GameObject("ForestCanopyFlora");
        floraRoot.transform.SetParent(envRoot, false);
        var waterPropsRoot = new GameObject("ForestWaterAccents");
        waterPropsRoot.transform.SetParent(envRoot, false);

        var boundsCache = new Dictionary<string, Bounds>();
        var trunkOffsetCache = new Dictionary<string, Vector2>();
        var floraRequests = new List<FloraPlacementRequest>();
        var rng = new System.Random(20261127);

        // (A) 동쪽(+X) 완만한 수변 바위 단 + 2단 숲 언덕 & 원경 산등성이
        for (float z = -12f; z <= 102f; z += 7.5f)
        {
            float shoreX = BoundEast + 2.8f + (float)(rng.NextDouble() * 2.4f);
            float shoreZ = z + (float)(rng.NextDouble() * 2.4f - 1.2f);
            string shoreModel = rng.Next(2) == 0 ? "rock_largeB" : "rock_largeA";
            float shoreScale = 7.5f + (float)(rng.NextDouble() * 2.5f);
            var shoreRock = SpawnGroundedSceneryProp(scene, cliffsRoot.transform, shoreModel, shoreX, waterTopY, shoreZ,
                (float)(rng.NextDouble() * 360f), shoreScale, boundsCache, out float shoreTopY, sinkDepth: 0.65f, keepTempMeshCollider: true);

            floraRequests.Add(new FloraPlacementRequest
            {
                supportRock = shoreRock,
                modelName = rng.Next(2) == 0 ? "plant_bushLarge" : "mushroom_redGroup",
                centerX = shoreX - 0.6f,
                centerZ = shoreZ + 0.5f,
                fallbackTopY = shoreTopY,
                yawDeg = (float)(rng.NextDouble() * 360f),
                uniformScale = 3.4f + (float)(rng.NextDouble() * 1.1f),
                footprintRadius = 0.65f,
                maxSlopeDiff = 0.75f,
                sinkDepth = 0.55f
            });

            // 2열: 넓은 이끼 바위/언덕 위 울창한 나무 배치 (첨탑 위 소나무는 좁은 바닥 반경·완만 경사 조건을 통과할 때만 배치)
            float hillX = BoundEast + 10.5f + (float)(rng.NextDouble() * 3.8f);
            float hillZ = z + 3.2f + (float)(rng.NextDouble() * 2.2f - 1.1f);
            string hillModel = rng.Next(3) == 0 ? "rock_tallA" : "rock_largeB";
            float hillScale = hillModel == "rock_largeB" ? (11.0f + (float)rng.NextDouble() * 2.5f) : (10.5f + (float)rng.NextDouble() * 2.5f);
            var hillRock = SpawnGroundedSceneryProp(scene, cliffsRoot.transform, hillModel, hillX, waterTopY, hillZ,
                -90f + (float)(rng.NextDouble() * 50 - 25), hillScale, boundsCache, out float hillTopY, sinkDepth: 1.0f, keepTempMeshCollider: true);

            string mainTree = hillModel == "rock_tallA"
                ? SlenderPinePrefabs[rng.Next(SlenderPinePrefabs.Length)]
                : CanyonTreePrefabs[rng.Next(CanyonTreePrefabs.Length)];
            floraRequests.Add(new FloraPlacementRequest
            {
                supportRock = hillRock,
                modelName = mainTree,
                centerX = hillX,
                centerZ = hillZ,
                fallbackTopY = hillTopY,
                yawDeg = (float)(rng.NextDouble() * 360f),
                uniformScale = 5.0f + (float)(rng.NextDouble() * 1.6f),
                footprintRadius = hillModel == "rock_tallA" ? 0.65f : 0.85f,
                maxSlopeDiff = 0.75f,
                sinkDepth = 1.35f
            });

            // 3열: 더 먼 배경 산능선(X=33~42)
            float ridgeX = hillX + 9.5f + (float)(rng.NextDouble() * 4.5f);
            string ridgeModel = rng.Next(2) == 0 ? "rock_largeB" : "rock_tallA";
            float ridgeScale = 12.5f + (float)(rng.NextDouble() * 3.0f);
            var ridgeRock = SpawnGroundedSceneryProp(scene, cliffsRoot.transform, ridgeModel, ridgeX, waterTopY, hillZ + 1.5f,
                (float)(rng.NextDouble() * 360f), ridgeScale, boundsCache, out float ridgeTopY, sinkDepth: 1.2f, keepTempMeshCollider: true);
            string ridgeTree = ridgeModel == "rock_tallA"
                ? SlenderPinePrefabs[rng.Next(SlenderPinePrefabs.Length)]
                : CanyonTreePrefabs[rng.Next(CanyonTreePrefabs.Length)];
            floraRequests.Add(new FloraPlacementRequest
            {
                supportRock = ridgeRock,
                modelName = ridgeTree,
                centerX = ridgeX,
                centerZ = hillZ + 1.5f,
                fallbackTopY = ridgeTopY,
                yawDeg = (float)(rng.NextDouble() * 360f),
                uniformScale = 5.8f + (float)(rng.NextDouble() * 1.6f),
                footprintRadius = ridgeModel == "rock_tallA" ? 0.65f : 0.85f,
                maxSlopeDiff = 0.75f,
                sinkDepth = 1.45f
            });
        }

        // (B) 서쪽(-X) 둥근 이끼 바위 수변 + 좌측 외곽 다층 숲 언덕
        for (float z = -8f; z <= 98f; z += 8.8f)
        {
            float shoreX = BoundWest - 4.0f - (float)(rng.NextDouble() * 3.2f);
            float sz = z + (float)(rng.NextDouble() * 3.0f - 1.5f);
            string wModel = rng.Next(2) == 0 ? "rock_largeA" : "rock_largeB";
            float wScale = 7.2f + (float)(rng.NextDouble() * 2.6f);
            var wRock = SpawnGroundedSceneryProp(scene, cliffsRoot.transform, wModel, shoreX, waterTopY, sz,
                (float)(rng.NextDouble() * 360f), wScale, boundsCache, out float lowTopY, sinkDepth: 0.65f, keepTempMeshCollider: true);

            floraRequests.Add(new FloraPlacementRequest
            {
                supportRock = wRock,
                modelName = rng.Next(2) == 0 ? "plant_bushLarge" : "stump_roundDetailed",
                centerX = shoreX,
                centerZ = sz,
                fallbackTopY = lowTopY,
                yawDeg = (float)(rng.NextDouble() * 360f),
                uniformScale = 3.4f + (float)(rng.NextDouble() * 1.0f),
                footprintRadius = 0.65f,
                maxSlopeDiff = 0.75f,
                sinkDepth = 0.55f
            });

            // 카메라 좌측 시야 외곽 숲 언덕
            float outerX = BoundWest - 13.5f - (float)(rng.NextDouble() * 5.5f);
            string outerModel = rng.Next(3) == 0 ? "rock_tallA" : "rock_largeB";
            float outerScale = outerModel == "rock_largeB" ? (10.5f + (float)rng.NextDouble() * 2.5f) : (9.5f + (float)rng.NextDouble() * 2.5f);
            var outerRock = SpawnGroundedSceneryProp(scene, cliffsRoot.transform, outerModel, outerX, waterTopY, sz + 3.0f,
                (float)(rng.NextDouble() * 360f), outerScale, boundsCache, out float outerTopY, sinkDepth: 1.0f, keepTempMeshCollider: true);
            string outerTree = outerModel == "rock_tallA"
                ? SlenderPinePrefabs[rng.Next(SlenderPinePrefabs.Length)]
                : CanyonTreePrefabs[rng.Next(CanyonTreePrefabs.Length)];
            floraRequests.Add(new FloraPlacementRequest
            {
                supportRock = outerRock,
                modelName = outerTree,
                centerX = outerX,
                centerZ = sz + 3.0f,
                fallbackTopY = outerTopY,
                yawDeg = (float)(rng.NextDouble() * 360f),
                uniformScale = 4.6f + (float)(rng.NextDouble() * 1.5f),
                footprintRadius = outerModel == "rock_tallA" ? 0.65f : 0.85f,
                maxSlopeDiff = 0.75f,
                sinkDepth = 1.35f
            });

            if (rng.Next(2) == 0)
            {
                float farX = outerX - 9.0f;
                var farRock = SpawnGroundedSceneryProp(scene, cliffsRoot.transform, "rock_largeB", farX, waterTopY, sz + 5.0f,
                    (float)(rng.NextDouble() * 360f), 11.5f, boundsCache, out float farTopY, sinkDepth: 0.8f, keepTempMeshCollider: true);
                floraRequests.Add(new FloraPlacementRequest
                {
                    supportRock = farRock,
                    modelName = "tree_oak",
                    centerX = farX,
                    centerZ = sz + 5.0f,
                    fallbackTopY = farTopY,
                    yawDeg = (float)(rng.NextDouble() * 360f),
                    uniformScale = 5.2f,
                    footprintRadius = 0.90f,
                    maxSlopeDiff = 0.75f,
                    sinkDepth = 1.35f
                });
            }
        }

        // (C) 북쪽(+Z) 골 성소 너머 원경 능선 + 세계수/고대 오벨리스크 실루엣
        for (float x = -22f; x <= 32f; x += 8.2f)
        {
            float nz = BoundNorth + 8.5f + (float)(rng.NextDouble() * 5.0f);
            string northModel = rng.Next(3) == 0 ? "rock_tallA" : "rock_largeB";
            float nScale = northModel == "rock_largeB" ? (11.5f + (float)rng.NextDouble() * 2.5f) : (12.0f + (float)rng.NextDouble() * 3.0f);
            var northRock = SpawnGroundedSceneryProp(scene, cliffsRoot.transform, northModel, x, waterTopY, nz,
                (float)(rng.NextDouble() * 360f), nScale, boundsCache, out float northTopY, sinkDepth: 1.2f, keepTempMeshCollider: true);

            string ridgeProp = (Mathf.Abs(x - 4f) < 4.5f) && northModel != "rock_tallA"
                ? "tree_oak"
                : (northModel == "rock_tallA" ? SlenderPinePrefabs[rng.Next(SlenderPinePrefabs.Length)] : CanyonTreePrefabs[rng.Next(CanyonTreePrefabs.Length)]);
            floraRequests.Add(new FloraPlacementRequest
            {
                supportRock = northRock,
                modelName = ridgeProp,
                centerX = x,
                centerZ = nz,
                fallbackTopY = northTopY,
                yawDeg = (float)(rng.NextDouble() * 360f),
                uniformScale = 5.4f + (float)(rng.NextDouble() * 1.6f),
                footprintRadius = northModel == "rock_tallA" ? 0.65f : 0.90f,
                maxSlopeDiff = 0.75f,
                sinkDepth = 1.40f
            });

            if (rng.Next(3) == 0)
            {
                var obRock = SpawnGroundedSceneryProp(scene, cliffsRoot.transform, "rock_largeB",
                    x - 2.6f, waterTopY, nz - 4.2f, (float)(rng.NextDouble() * 360f), 7.5f, boundsCache, out float obBaseTopY, sinkDepth: 0.7f, keepTempMeshCollider: true);
                floraRequests.Add(new FloraPlacementRequest
                {
                    supportRock = obRock,
                    modelName = "statue_obelisk",
                    centerX = x - 2.6f,
                    centerZ = nz - 4.2f,
                    fallbackTopY = obBaseTopY,
                    yawDeg = 0f,
                    uniformScale = 3.6f,
                    footprintRadius = 0.60f,
                    maxSlopeDiff = 0.75f,
                    sinkDepth = 0.85f
                });
            }
        }

        // 모든 협곡 암반이 배치된 뒤 전체 바위 메쉬 표면을 9점 샘플링해 나무/식생을 완전히 안착시키고 접지를 검증
        Physics.SyncTransforms();
        var allCliffCols = cliffsRoot.GetComponentsInChildren<Collider>(true);
        int placedFlora = 0;
        int skippedFlora = 0;
        foreach (var req in floraRequests)
        {
            if (SpawnFloraOnSupportSurface(scene, floraRoot.transform, req.supportRock, allCliffCols,
                req.modelName, req.centerX, req.centerZ, req.fallbackTopY, req.yawDeg, req.uniformScale,
                boundsCache, trunkOffsetCache, req.footprintRadius, req.maxSlopeDiff, req.sinkDepth))
            {
                placedFlora++;
            }
            else
            {
                skippedFlora++;
            }
        }
        Debug.Log($"[JumpMapForestBuilder] 숲 배경 식생 9점 접지 완료: 배치={placedFlora}개, 급경사/절벽 제외={skippedFlora}개");

        // 표면 측정용 임시 바위 콜라이더 일괄 제거 (실행 성능·렌더 최적화)
        StripAllColliders(cliffsRoot);

        // (D) 수면 위 크고 선명한 연꽃잎 & 징검 납작 돌 (콜라이더/그림자 없음)
        for (int i = 0; i < 48; i++)
        {
            float wx = (float)(rng.NextDouble() * 26.0 - 12.0);
            float wz = (float)(rng.NextDouble() * 94.0 - 4.0);
            bool isLily = (i % 3 != 0);
            string prop = isLily ? (i % 2 == 0 ? "lily_large" : "lily_small") : "rock_smallFlatA";
            float sc = isLily ? (5.2f + (float)rng.NextDouble() * 2.4f) : (3.6f + (float)rng.NextDouble() * 1.6f);
            SpawnGroundedSceneryProp(scene, waterPropsRoot.transform, prop,
                wx, waterTopY, wz, (float)(rng.NextDouble() * 360f), sc, boundsCache, out _,
                sinkDepth: isLily ? 0.01f : 0.30f);
        }
    }

    private static GameObject SpawnGroundedSceneryProp(
        Scene scene,
        Transform parent,
        string modelName,
        float worldX,
        float supportTopY,
        float worldZ,
        float yawDeg,
        float uniformScale,
        Dictionary<string, Bounds> boundsCache,
        out float topSurfaceY,
        float sinkDepth = 0.35f,
        bool keepTempMeshCollider = false,
        Vector2? localHorizontalAnchor = null)
    {
        topSurfaceY = supportTopY;
        string cleanName = modelName.StartsWith("PF_Forest_") ? modelName : "PF_Forest_" + modelName;
        string path = ForestPrefabDir + cleanName + ".prefab";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            Debug.LogWarning("[JumpMapForestBuilder] 숲 프리팹 없음: " + path);
            return null;
        }

        if (!boundsCache.TryGetValue(cleanName, out Bounds lb))
        {
            lb = ComputeHierarchyLocalBounds(prefab);
            boundsCache[cleanName] = lb;
        }

        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        StripAllColliders(go);
        SetShadowCasting(go, false);
        go.transform.SetParent(parent, false);

        Quaternion rot = Quaternion.Euler(0f, yawDeg, 0f);
        Vector2 anchor = localHorizontalAnchor ?? new Vector2(lb.center.x, lb.center.z);
        Vector3 rotatedAnchor = rot * (new Vector3(anchor.x, 0f, anchor.y) * uniformScale);
        float worldY = supportTopY - lb.min.y * uniformScale - sinkDepth;
        go.transform.localRotation = rot;
        go.transform.localScale = Vector3.one * uniformScale;
        go.transform.position = new Vector3(worldX - rotatedAnchor.x, worldY, worldZ - rotatedAnchor.z);

        topSurfaceY = worldY + lb.max.y * uniformScale;

        if (keepTempMeshCollider)
        {
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null) continue;
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
            }
        }
        return go;
    }

    private static Vector2 GetFloraTrunkBaseLocalOffset(
        Scene scene,
        string cleanName,
        Bounds lb,
        Dictionary<string, Vector2> cache)
    {
        if (cache.TryGetValue(cleanName, out Vector2 cached))
            return cached;

        Vector2 resolved = Vector2.zero;
        string path = ForestPrefabDir + cleanName + ".prefab";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab != null)
        {
            var probe = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            StripAllColliders(probe);
            probe.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            probe.transform.localScale = Vector3.one;

            var cols = new List<MeshCollider>();
            foreach (var mf in probe.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf == null || mf.sharedMesh == null) continue;
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                cols.Add(mc);
            }
            Physics.SyncTransforms();

            float bottomCeilingY = lb.min.y + Mathf.Max(0.14f, lb.size.y * 0.14f);
            float rayY = lb.min.y - 0.5f;
            Vector3 sum = Vector3.zero;
            int hits = 0;

            const int grid = 9;
            for (int ix = 0; ix < grid; ix++)
            {
                float tx = Mathf.Lerp(lb.min.x + 0.05f, lb.max.x - 0.05f, (ix + 0.5f) / grid);
                for (int iz = 0; iz < grid; iz++)
                {
                    float tz = Mathf.Lerp(lb.min.z + 0.05f, lb.max.z - 0.05f, (iz + 0.5f) / grid);
                    var ray = new Ray(new Vector3(tx, rayY, tz), Vector3.up);
                    for (int k = 0; k < cols.Count; k++)
                    {
                        if (cols[k].Raycast(ray, out RaycastHit h, lb.size.y + 1.0f) && h.point.y <= bottomCeilingY)
                        {
                            sum += h.point;
                            hits++;
                            break;
                        }
                    }
                }
            }

            if (hits > 0)
            {
                Vector3 avg = sum / hits;
                resolved = new Vector2(avg.x, avg.z);
            }
            Object.DestroyImmediate(probe);
        }

        cache[cleanName] = resolved;
        return resolved;
    }

    private static bool SpawnFloraOnSupportSurface(
        Scene scene,
        Transform parent,
        GameObject supportRock,
        Collider[] allCliffCols,
        string modelName,
        float centerX,
        float centerZ,
        float fallbackTopY,
        float yawDeg,
        float uniformScale,
        Dictionary<string, Bounds> boundsCache,
        Dictionary<string, Vector2> trunkOffsetCache,
        float footprintRadius,
        float maxSlopeDiff,
        float sinkDepth)
    {
        string cleanName = modelName.StartsWith("PF_Forest_") ? modelName : "PF_Forest_" + modelName;
        if (!boundsCache.TryGetValue(cleanName, out Bounds lb))
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ForestPrefabDir + cleanName + ".prefab");
            if (prefab == null) return false;
            lb = ComputeHierarchyLocalBounds(prefab);
            boundsCache[cleanName] = lb;
        }

        Vector2 trunkLocalAnchor = GetFloraTrunkBaseLocalOffset(scene, cleanName, lb, trunkOffsetCache);
        float targetX = centerX;
        float targetZ = centerZ;
        float surfaceY = fallbackTopY;
        float effectiveSink = sinkDepth;

        Collider[] primaryCols = supportRock != null ? supportRock.GetComponentsInChildren<Collider>(true) : allCliffCols;
        if (primaryCols == null || primaryCols.Length == 0)
            return false;

        float rayStartY = fallbackTopY + 16f;
        Vector2[] offsets =
        {
            Vector2.zero,
            new Vector2(0.8f, 0f), new Vector2(-0.8f, 0f),
            new Vector2(0f, 0.8f), new Vector2(0f, -0.8f),
            new Vector2(1.4f, 1.4f), new Vector2(-1.4f, 1.4f),
            new Vector2(1.4f, -1.4f), new Vector2(-1.4f, -1.4f),
            new Vector2(2.2f, 0f), new Vector2(-2.2f, 0f),
            new Vector2(0f, 2.2f), new Vector2(0f, -2.2f),
            new Vector2(2.6f, 1.2f), new Vector2(-2.6f, -1.2f),
            new Vector2(1.2f, -2.6f), new Vector2(-1.2f, 2.6f)
        };

        bool foundSolid = false;
        float bestScore = float.MaxValue;
        float bestMinHitY = float.MinValue;
        float bestSlopeDiff = 0f;
        Vector2 bestPos = new Vector2(centerX, centerZ);

        for (int c = 0; c < offsets.Length; c++)
        {
            float px = centerX + offsets[c].x;
            float pz = centerZ + offsets[c].y;
            if (!SampleRockFootprint(allCliffCols ?? primaryCols, primaryCols, px, pz, rayStartY, footprintRadius, out float minY, out float maxY, out float minNormalY))
                continue;

            float slopeDiff = maxY - minY;
            if (slopeDiff > maxSlopeDiff || minNormalY < 0.70f)
                continue;

            // 가장 평탄하면서도(slopeDiff 최소) 중심에서 가깝고 높은 안착면 우선
            float distPenalty = offsets[c].magnitude * 0.12f;
            float score = slopeDiff + distPenalty;
            if (!foundSolid || score < bestScore - 0.001f || (Mathf.Abs(score - bestScore) <= 0.001f && minY > bestMinHitY))
            {
                foundSolid = true;
                bestScore = score;
                bestMinHitY = minY;
                bestSlopeDiff = slopeDiff;
                bestPos = new Vector2(px, pz);
            }
        }

        if (!foundSolid)
            return false;

        targetX = bestPos.x;
        targetZ = bestPos.y;
        surfaceY = bestMinHitY;
        effectiveSink = Mathf.Max(sinkDepth, bestSlopeDiff + 0.65f);

        SpawnGroundedSceneryProp(scene, parent, modelName, targetX, surfaceY, targetZ, yawDeg, uniformScale, boundsCache, out _, effectiveSink, keepTempMeshCollider: false, localHorizontalAnchor: trunkLocalAnchor);
        return true;
    }

    private static bool SampleRockFootprint(
        Collider[] allCliffCols,
        Collider[] primaryCols,
        float wx,
        float wz,
        float rayStartY,
        float r,
        out float minHitY,
        out float maxHitY,
        out float minNormalY)
    {
        minHitY = float.MaxValue;
        maxHitY = float.MinValue;
        minNormalY = 1f;
        if (allCliffCols == null || allCliffCols.Length == 0) return false;

        float d = r * 0.7071f;
        float rInner = r * 0.45f;
        Vector2[] samplePts =
        {
            new Vector2(wx, wz),
            new Vector2(wx + r, wz),
            new Vector2(wx - r, wz),
            new Vector2(wx, wz + r),
            new Vector2(wx, wz - r),
            new Vector2(wx + d, wz + d),
            new Vector2(wx - d, wz + d),
            new Vector2(wx + d, wz - d),
            new Vector2(wx - d, wz - d),
            new Vector2(wx + rInner, wz),
            new Vector2(wx - rInner, wz)
        };

        // 중심점은 반드시 주 지지 바위(supportRock) 위에 있어야 함
        var centerRay = new Ray(new Vector3(wx, rayStartY, wz), Vector3.down);
        bool hitSupport = false;
        if (primaryCols != null)
        {
            for (int k = 0; k < primaryCols.Length; k++)
            {
                if (primaryCols[k] != null && primaryCols[k].Raycast(centerRay, out _, 140f))
                {
                    hitSupport = true;
                    break;
                }
            }
        }
        if (!hitSupport) return false;

        for (int i = 0; i < samplePts.Length; i++)
        {
            var ray = new Ray(new Vector3(samplePts[i].x, rayStartY, samplePts[i].y), Vector3.down);
            bool hitAny = false;
            float highestOnPoint = float.MinValue;
            float normalAtHighest = 1f;
            for (int k = 0; k < allCliffCols.Length; k++)
            {
                if (allCliffCols[k] == null) continue;
                if (allCliffCols[k].Raycast(ray, out RaycastHit hit, 140f))
                {
                    hitAny = true;
                    if (hit.point.y > highestOnPoint)
                    {
                        highestOnPoint = hit.point.y;
                        normalAtHighest = hit.normal.y;
                    }
                }
            }
            if (!hitAny) return false;
            if (highestOnPoint < minHitY) minHitY = highestOnPoint;
            if (highestOnPoint > maxHitY) maxHitY = highestOnPoint;
            if (normalAtHighest < minNormalY) minNormalY = normalAtHighest;
        }

        return minHitY <= maxHitY;
    }

    private static void CaptureForestVerifyShotsFromArgs(Scene scene, StringBuilder report)
    {
        string outDir = null;
        foreach (string arg in System.Environment.GetCommandLineArgs())
        {
            if (arg.StartsWith("-forestVerifyShots="))
            {
                outDir = arg.Substring("-forestVerifyShots=".Length).Trim('"');
                break;
            }
        }
        if (string.IsNullOrEmpty(outDir)) return;

        Directory.CreateDirectory(outDir);
        Camera cam = Object.FindFirstObjectByType<Camera>();
        if (cam == null) return;

        Vector3 origPos = cam.transform.position;
        Quaternion origRot = cam.transform.rotation;
        float origFov = cam.fieldOfView;

        var shots = new (string file, Vector3 pos, Vector3 lookAt, float fov)[]
        {
            ("forest_verify_start.png", new Vector3(-13f, 11f, -8f), new Vector3(4f, 2f, 18f), 58f),
            ("forest_verify_east.png", new Vector3(2f, 10f, 10f), new Vector3(20f, 3f, 32f), 58f),
            ("forest_verify_west.png", new Vector3(6f, 11f, 25f), new Vector3(-20f, 3f, 44f), 58f),
            ("forest_verify_north.png", new Vector3(-12f, 16f, 45f), new Vector3(6f, 7f, 88f), 58f)
        };

        var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32);
        var prevTarget = cam.targetTexture;
        var prevActive = RenderTexture.active;
        try
        {
            cam.targetTexture = rt;
            RenderTexture.active = rt;
            foreach (var s in shots)
            {
                cam.fieldOfView = s.fov;
                cam.transform.position = s.pos;
                cam.transform.LookAt(s.lookAt);
                cam.Render();
                var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                tex.Apply();
                File.WriteAllBytes(Path.Combine(outDir, s.file), tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
            }
            report.AppendLine($"  [검증 스크린샷 저장] {outDir}");
        }
        finally
        {
            cam.targetTexture = prevTarget;
            RenderTexture.active = prevActive;
            cam.transform.SetPositionAndRotation(origPos, origRot);
            cam.fieldOfView = origFov;
            Object.DestroyImmediate(rt);
        }
    }

    private static string BuildStageCourse(Scene scene, ForestStageLayout stage, Material mossMat, Material woodMat, Material stoneMat)
    {
        int n = stage.stageNumber;
        var root = new GameObject($"[Stage_{n}_Platforms]");
        SceneManager.MoveGameObjectToScene(root, scene);
        root.SetActive(n == 1);

        // 시작 발판
        Vector3 startC = ToVec(stage.startCenter, Vector3.zero);
        Vector3 startS = ToVec(stage.startSize, new Vector3(6.5f, 1.0f, 6.5f));
        var startPlat = CreateForestPlatformBox(scene, root.transform, "basic", $"Stage_{n}_Plat_Start", startC, startS, mossMat);
        DecoratePlatformCorners(scene, startPlat.transform, startS, isStartOrHub: true, stageIndex: n);

        int platformCount = 0;
        int mobCount = 0;
        int checkpointCount = 0;
        var afterGoal = new List<Transform>();

        foreach (var item in stage.items)
        {
            GameObject go = CreateForestItem(scene, root.transform, item, mossMat, woodMat, stoneMat);
            if (go == null) continue;
            platformCount++;

            if (item.kind == "pillar") continue;
            float top = item.center[1] + item.size[1] * 0.5f;
            Vector3 c = ToVec(item.center, Vector3.zero);
            Vector3 sz = ToVec(item.size, new Vector3(4f, 0.8f, 4f));

            if (item.checkpoint)
                DecoratePlatformCorners(scene, go.transform, sz, isStartOrHub: true, stageIndex: n);

            if (item.checkpoint)
            {
                var marker = InstantiateAsset(scene, root.transform, PlatformPrefabDir + "PF_StageMarker_Checkpoint.prefab");
                if (marker != null)
                {
                    marker.name = checkpointCount == 0 ? $"Marker_Stage{n}_Checkpoint" : $"Marker_Stage{n}_Checkpoint_{checkpointCount + 1}";
                    marker.transform.position = new Vector3(c.x, top, c.z);
                    var hm = marker.GetComponent<HStageMarker>();
                    if (hm != null)
                    {
                        hm.useForestTheme = true;
                        EditorUtility.SetDirty(hm);
                    }
                    afterGoal.Add(marker.transform);
                }
                checkpointCount++;
            }

            for (int m = 0; m < item.mobs; m++)
            {
                var mob = InstantiateAsset(scene, root.transform, HazardPrefabDir + "PF_Mob_Patrol.prefab");
                if (mob == null) continue;
                mob.name = item.mobs == 1 ? $"{item.name}_Mob_X" : $"{item.name}_Mob{m + 1}_X";
                float lane = item.mobs == 1 ? 0f : (m - (item.mobs - 1) * 0.5f) * item.mobLane;
                mob.transform.SetPositionAndRotation(new Vector3(c.x, top + 0.05f, c.z + lane), Quaternion.identity);
                var patrol = mob.GetComponent<HPatrolMob>();
                if (patrol != null)
                {
                    patrol.patrolRange = item.mobRange;
                    patrol.patrolSpeed = item.speed > 0f ? item.speed : 1.45f;
                    patrol.timeOffset = m * (2f * Mathf.PI * Mathf.Max(0.5f, item.mobRange) / patrol.patrolSpeed) / 3f;
                    patrol.contactRadius = 0.65f;
                    patrol.stompBounce = 13.0f;
                    ApplyForestMobTheme(patrol, n, m);
                    EditorUtility.SetDirty(patrol);
                }
                afterGoal.Add(mob.transform);
                mobCount++;
            }
        }

        // 골 발판 & 드루이드 성소 아치 포탈
        Vector3 goalC = ToVec(stage.goalCenter, new Vector3(0f, 10f, 72f));
        Vector3 goalS = ToVec(stage.goalSize, new Vector3(6.4f, 1.2f, 6.4f));
        var goalPlat = CreateForestPlatformBox(scene, root.transform, "plaza", $"Stage_{n}_Plat_Goal", goalC, goalS, stoneMat);
        BuildForestGoalSanctuary(scene, goalPlat.transform, goalS);

        // 시작 / 골 표식
        var startMarker = InstantiateAsset(scene, root.transform, PlatformPrefabDir + "PF_StageMarker_Start.prefab");
        if (startMarker != null)
        {
            startMarker.name = $"Marker_Stage{n}_Start";
            startMarker.transform.position = new Vector3(startC.x, startC.y + startS.y * 0.5f, startC.z);
            var hm = startMarker.GetComponent<HStageMarker>();
            if (hm != null) { hm.useForestTheme = true; EditorUtility.SetDirty(hm); }
        }

        var goalMarker = InstantiateAsset(scene, root.transform, PlatformPrefabDir + "PF_StageMarker_Goal.prefab");
        if (goalMarker != null)
        {
            goalMarker.name = $"Marker_Stage{n}_Goal";
            goalMarker.transform.position = new Vector3(goalC.x, goalC.y + goalS.y * 0.5f, goalC.z);
            var hm = goalMarker.GetComponent<HStageMarker>();
            if (hm != null) { hm.useForestTheme = true; EditorUtility.SetDirty(hm); }
        }

        // 부가 요소 (사다리 / 가시덤불 / 회전 톱날 / 숲 함정 3종)
        foreach (var extra in stage.extras)
        {
            if (extra.kind == "ladder")
            {
                var ladder = InstantiateAsset(scene, root.transform, PlatformPrefabDir + "PF_Ladder.prefab");
                if (ladder != null)
                {
                    ladder.name = extra.name;
                    ladder.transform.SetPositionAndRotation(ToVec(extra.center, Vector3.zero), Quaternion.Euler(0f, LadderYaw(extra.dir), 0f));
                    var hl = ladder.GetComponent<HLadder>();
                    if (hl != null)
                    {
                        hl.height = extra.height;
                        hl.useForestTheme = true;
                        hl.railModel = null;
                        EditorUtility.SetDirty(hl);
                    }
                    afterGoal.Add(ladder.transform);
                }
            }
            else if (extra.kind == "spikeStrip")
            {
                var spike = InstantiateAsset(scene, root.transform, HazardPrefabDir + "PF_Hazard_SpikeStrip.prefab");
                if (spike != null)
                {
                    spike.name = extra.name;
                    spike.transform.SetPositionAndRotation(ToVec(extra.center, Vector3.zero), Quaternion.identity);
                    var hazard = spike.GetComponent<HSpikeHazard>();
                    if (hazard != null)
                    {
                        hazard.size = new Vector2(extra.width > 0f ? extra.width : 3.4f, extra.height > 0f ? extra.height : 1.0f);
                        hazard.BuildSpikes();
                        EditorUtility.SetDirty(hazard);
                    }
                    afterGoal.Add(spike.transform);
                }
            }
            else if (extra.kind == "sawblade")
            {
                var saw = InstantiateAsset(scene, root.transform, SawbladePrefabPath);
                if (saw != null)
                {
                    saw.name = extra.name;
                    Vector3 axis = (extra.patrolAxis != null && extra.patrolAxis.Length == 3) ? ToVec(extra.patrolAxis, Vector3.right) : Vector3.right;
                    axis.y = 0f;
                    if (axis.sqrMagnitude < 0.0001f) axis = Vector3.right;
                    axis.Normalize();
                    float yawDeg = Mathf.Atan2(-axis.z, axis.x) * Mathf.Rad2Deg;
                    saw.transform.SetPositionAndRotation(ToVec(extra.center, Vector3.zero), Quaternion.Euler(0f, yawDeg, 0f));
                    if (extra.size != null && extra.size.Length == 3) saw.transform.localScale = ToVec(extra.size, Vector3.one);

                    UnpackIfPrefabInstance(saw);
                    foreach (var mc in saw.GetComponentsInChildren<MeshCollider>(true))
                        Object.DestroyImmediate(mc);

                    var triggerCol = saw.GetComponent<SphereCollider>();
                    if (triggerCol == null) triggerCol = saw.AddComponent<SphereCollider>();
                    triggerCol.isTrigger = true;
                    triggerCol.radius = 0.48f;

                    var trap = saw.GetComponent<HDungeonSawbladeTrap>();
                    if (trap == null) trap = saw.AddComponent<HDungeonSawbladeTrap>();
                    trap.spinSpeed = extra.spinSpeed > 0f ? extra.spinSpeed : 500f;
                    trap.spinAxis = new Vector3(0f, 0f, 1f);
                    trap.patrolAxis = axis;
                    trap.patrolDistance = extra.patrolDistance;
                    trap.enablePatrol = extra.patrolDistance > 0.05f;
                    trap.patrolSpeed = extra.speed > 0f ? extra.speed : 2.0f;
                    trap.useForestThornVisual = true;
                    trap.solidMaterial = stoneMat;
                    trap.beamMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Materials/M_TrapFireAdditive.mat");
                    EditorUtility.SetDirty(trap);

                    afterGoal.Add(saw.transform);
                }
            }
            else if (extra.kind == "sporeVent")
            {
                var ventGo = new GameObject(extra.name);
                ventGo.transform.SetParent(root.transform, false);
                ventGo.transform.position = ToVec(extra.center, Vector3.zero);
                var vent = ventGo.AddComponent<HForestSporeVent>();
                vent.idleSeconds = extra.idleSeconds > 0f ? extra.idleSeconds : 1.9f;
                vent.warningSeconds = extra.warningSeconds > 0f ? Mathf.Max(0.65f, extra.warningSeconds) : 0.78f;
                vent.eruptSeconds = extra.activeSeconds > 0f ? extra.activeSeconds : 1.20f;
                vent.timeOffset = extra.timeOffset;
                vent.solidMaterial = LoadMat("Palette/M_Forest_FlowerPurple.mat") ?? stoneMat;
                vent.beamMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Materials/M_TrapFireAdditive.mat");
                EditorUtility.SetDirty(vent);
                afterGoal.Add(ventGo.transform);
            }
            else if (extra.kind == "snapTrap")
            {
                var snapGo = new GameObject(extra.name);
                snapGo.transform.SetParent(root.transform, false);
                snapGo.transform.position = ToVec(extra.center, Vector3.zero);
                var snap = snapGo.AddComponent<HForestSnapTrap>();
                snap.detectRadius = extra.detectRadius > 0f ? extra.detectRadius : 2.25f;
                snap.warningSeconds = extra.warningSeconds > 0f ? Mathf.Max(0.65f, extra.warningSeconds) : 0.72f;
                snap.snapHoldSeconds = extra.activeSeconds > 0f ? extra.activeSeconds : 0.55f;
                snap.solidMaterial = LoadMat("Palette/M_Forest_FlowerYellow.mat") ?? woodMat;
                snap.beamMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Materials/M_TrapFireAdditive.mat");
                EditorUtility.SetDirty(snap);
                afterGoal.Add(snapGo.transform);
            }
            else if (extra.kind == "windGust")
            {
                var windGo = new GameObject(extra.name);
                windGo.transform.SetParent(root.transform, false);
                windGo.transform.position = ToVec(extra.center, Vector3.zero);
                var wind = windGo.AddComponent<HForestWindGust>();
                wind.windDirection = (extra.direction != null && extra.direction.Length == 3) ? ToVec(extra.direction, Vector3.right) : Vector3.right;
                wind.pushSpeed = extra.pushSpeed > 0f ? extra.pushSpeed : 5.8f;
                wind.rangeLength = extra.rangeLength > 0f ? extra.rangeLength : 5.0f;
                wind.laneWidth = extra.laneWidth > 0f ? extra.laneWidth : 3.2f;
                wind.calmSeconds = extra.idleSeconds > 0f ? extra.idleSeconds : 1.6f;
                wind.warningSeconds = extra.warningSeconds > 0f ? Mathf.Max(0.65f, extra.warningSeconds) : 0.72f;
                wind.gustSeconds = extra.activeSeconds > 0f ? extra.activeSeconds : 1.4f;
                wind.timeOffset = extra.timeOffset;
                wind.solidMaterial = LoadMat("Palette/M_Forest_Water.mat") ?? stoneMat;
                wind.beamMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/Materials/M_TrapFireAdditive.mat");
                EditorUtility.SetDirty(wind);
                afterGoal.Add(windGo.transform);
            }
        }

        foreach (var t in afterGoal) t.SetAsLastSibling();

        return $"  숲 {n}층: 발판 {platformCount}개, 몹 {mobCount}마리, 체크포인트 {checkpointCount}개, 부가요소 {stage.extras.Count}개 (parTime {stage.parTime}s)";
    }

    private static GameObject CreateForestItem(
        Scene scene,
        Transform root,
        ForestItem item,
        Material mossMat,
        Material woodMat,
        Material stoneMat)
    {
        if (item.kind == "pillar")
        {
            var pillarGo = InstantiateAsset(scene, root, PlatformPrefabDir + "PF_Pillar.prefab");
            if (pillarGo == null) return null;
            pillarGo.name = item.name;
            pillarGo.transform.SetPositionAndRotation(ToVec(item.center, Vector3.zero), Quaternion.identity);
            var pillar = pillarGo.GetComponent<HPillar>();
            if (pillar != null)
            {
                pillar.width = item.width > 0f ? item.width : 3.4f;
                pillar.height = item.height > 0f ? item.height : 16f;
                pillar.useForestTheme = true;
                pillar.shaftModel = null;
                pillar.solidMaterial = mossMat;
                EditorUtility.SetDirty(pillar);
            }
            return pillarGo;
        }

        string prefabKind = item.kind == "moving" ? "moving" : (item.kind == "sinking" ? "sinking" : (item.kind == "stone" ? "stone" : (item.kind == "wood" ? "wood" : "basic")));
        Material chosenMat = item.kind == "wood" || item.kind == "moving" ? woodMat : (item.kind == "stone" ? stoneMat : mossMat);
        Vector3 c = ToVec(item.center, Vector3.zero);
        Vector3 s = ToVec(item.size, new Vector3(4f, 0.8f, 4f));

        var go = CreateForestPlatformBox(scene, root, prefabKind, item.name, c, s, chosenMat);
        if (item.kind == "moving")
        {
            var mover = go.GetComponent<HMovingBlock>();
            if (mover != null)
            {
                if (item.move != null && item.move.Length == 3) mover.moveOffset = ToVec(item.move, Vector3.zero);
                if (item.speed > 0f) mover.moveSpeed = item.speed;
                EditorUtility.SetDirty(mover);
            }
        }
        return go;
    }

    private static GameObject CreateForestPlatformBox(
        Scene scene,
        Transform root,
        string prefabKind,
        string objectName,
        Vector3 center,
        Vector3 size,
        Material mat)
    {
        string path;
        switch (prefabKind)
        {
            case "moving": path = PlatformPrefabDir + "PF_MovingBlock.prefab"; break;
            case "sinking": path = PlatformPrefabDir + "PF_SinkingBlock.prefab"; break;
            case "stone": path = PlatformPrefabDir + "PF_Platform_StepStone.prefab"; break;
            case "plaza": path = PlatformPrefabDir + "PF_Platform_WidePlaza.prefab"; break;
            default: path = PlatformPrefabDir + "PF_Platform_Basic.prefab"; break;
        }

        var go = InstantiateAsset(scene, root, path);
        UnpackIfPrefabInstance(go);
        go.name = objectName;
        go.transform.SetPositionAndRotation(center, Quaternion.identity);
        go.transform.localScale = size;

        // 루트 BoxCollider는 정확한 히트박스로 유지하되, 던전 단색 큐브 MeshRenderer는 제거하고
        // Child 0에 조작/카드 머티리얼용 상판(ForestTopDeck) + 하단에 조형된 3D 숲 아일랜드/통나무/유적 베이스를 결합합니다.
        var rootMr = go.GetComponent<MeshRenderer>();
        if (rootMr != null) Object.DestroyImmediate(rootMr);
        var rootMf = go.GetComponent<MeshFilter>();
        if (rootMf != null) Object.DestroyImmediate(rootMf);

        var topDeck = GameObject.CreatePrimitive(PrimitiveType.Cube);
        topDeck.name = "ForestTopDeck";
        StripAllColliders(topDeck);
        topDeck.transform.SetParent(go.transform, false);
        topDeck.transform.localPosition = new Vector3(0f, 0.34f, 0f);
        topDeck.transform.localScale = new Vector3(0.95f, 0.32f, 0.95f);
        topDeck.transform.SetAsFirstSibling();

        var topMr = topDeck.GetComponent<MeshRenderer>();
        if (topMr != null && mat != null)
        {
            topMr.sharedMaterial = mat;
            EditorUtility.SetDirty(topMr);
        }

        var pio = go.GetComponent<PuzzleInteractableObject>();
        if (pio != null)
        {
            pio.normalColor = Color.white;
            pio.RefreshRendererCache(topMr);
            EditorUtility.SetDirty(pio);
        }

        AttachFittedForestHull(scene, go.transform, prefabKind, size);
        return go;
    }

    private static void AttachFittedForestHull(Scene scene, Transform parentPlat, string prefabKind, Vector3 size)
    {
        var hullRoot = new GameObject("ForestSculptedHull");
        hullRoot.transform.SetParent(parentPlat, false);
        hullRoot.transform.localPosition = Vector3.zero;
        hullRoot.transform.localScale = new Vector3(1f / size.x, 1f / size.y, 1f / size.z);

        string modelName;
        float widthFactor = 1.08f;
        float heightFactor = 1.15f;
        float depthFactor = 1.08f;

        switch (prefabKind)
        {
            case "wood":
                modelName = "log_stackLarge";
                widthFactor = 1.06f;
                heightFactor = 1.10f;
                depthFactor = 1.06f;
                break;
            case "moving":
                modelName = "log_stack";
                widthFactor = 1.06f;
                heightFactor = 1.08f;
                depthFactor = 1.06f;
                break;
            case "sinking":
                modelName = "lily_large";
                widthFactor = 1.24f;
                heightFactor = 0.85f;
                depthFactor = 1.24f;
                break;
            case "stone":
                modelName = "platform_stone";
                widthFactor = 1.08f;
                heightFactor = 1.15f;
                depthFactor = 1.08f;
                break;
            case "plaza":
                modelName = "platform_stone";
                widthFactor = 1.06f;
                heightFactor = 1.22f;
                depthFactor = 1.06f;
                break;
            default:
                modelName = "platform_grass";
                widthFactor = 1.10f;
                heightFactor = 1.24f;
                depthFactor = 1.10f;
                break;
        }

        SpawnFittedMeshProp(scene, hullRoot.transform, modelName,
            targetWorldSize: new Vector3(size.x * widthFactor, size.y * heightFactor, size.z * depthFactor),
            topAlignWorldY: size.y * 0.44f);

        if (prefabKind == "sinking")
        {
            SpawnFittedMeshProp(scene, hullRoot.transform, "stump_roundDetailed",
                targetWorldSize: new Vector3(size.x * 0.72f, size.y * 0.92f, size.z * 0.72f),
                topAlignWorldY: size.y * 0.25f);
        }
        else if (prefabKind == "moving")
        {
            for (int side = -1; side <= 1; side += 2)
            {
                SpawnForestProp(scene, hullRoot.transform, "stump_round",
                    new Vector3(side * (size.x * 0.40f), -size.y * 0.35f, 0f),
                    Quaternion.identity, Vector3.one * 0.65f, stripCollider: true, castShadows: false);
            }
        }
        else if (prefabKind == "stone" || prefabKind == "plaza")
        {
            float cx = size.x * 0.46f;
            float cz = size.z * 0.46f;
            SpawnForestProp(scene, hullRoot.transform, "statue_block",
                new Vector3(-cx, -size.y * 0.10f, cz), Quaternion.identity, Vector3.one * 0.75f, stripCollider: true, castShadows: false);
            SpawnForestProp(scene, hullRoot.transform, "statue_block",
                new Vector3(cx, -size.y * 0.10f, -cz), Quaternion.Euler(0f, 90f, 0f), Vector3.one * 0.75f, stripCollider: true, castShadows: false);
        }
    }

    private static void SpawnFittedMeshProp(Scene scene, Transform parent, string modelName, Vector3 targetWorldSize, float topAlignWorldY)
    {
        string path = ForestPrefabDir + (modelName.StartsWith("PF_Forest_") ? modelName : "PF_Forest_" + modelName) + ".prefab";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) return;

        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        StripAllColliders(go);
        SetShadowCasting(go, false);
        go.transform.SetParent(parent, false);
        Bounds mb = ComputeHierarchyLocalBounds(go);
        Vector3 meshSize = new Vector3(Mathf.Max(0.1f, mb.size.x), Mathf.Max(0.1f, mb.size.y), Mathf.Max(0.1f, mb.size.z));
        Vector3 fitScale = new Vector3(targetWorldSize.x / meshSize.x, targetWorldSize.y / meshSize.y, targetWorldSize.z / meshSize.z);
        go.transform.localScale = fitScale;
        go.transform.localPosition = new Vector3(
            -mb.center.x * fitScale.x,
            topAlignWorldY - mb.max.y * fitScale.y,
            -mb.center.z * fitScale.z);
    }

    private static void BuildForestGoalSanctuary(Scene scene, Transform goalPlatform, Vector3 platformScale)
    {
        // GoalTrigger (HJumpMapGoal) — HJumpMapGoal.CacheGoalPlatformColliders가 부모 및 성소 기둥/아치 콜라이더를 자동 포함
        var triggerGo = new GameObject("GoalTrigger");
        triggerGo.transform.SetParent(goalPlatform, false);
        triggerGo.transform.localPosition = new Vector3(0f, 1.35f, 0.1f);
        var box = triggerGo.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(0.82f, 1.9f, 0.82f);
        var goalComp = triggerGo.AddComponent<HJumpMapGoal>();
        goalComp.triggerRadius = 4.4f;

        // 성소 시각 그룹 (비례 보정: goalPlatform scale이 (6.4, 1.2, 6.4) 이므로 역스케일로 균일 비율 유지)
        var archRoot = new GameObject("Goal_ForestSanctuaryArch");
        archRoot.transform.SetParent(goalPlatform, false);
        archRoot.transform.localPosition = new Vector3(0f, 0.5f, 0f);
        archRoot.transform.localScale = new Vector3(1f / platformScale.x, 1f / platformScale.y, 1f / platformScale.z);

        SpawnForestProp(scene, archRoot.transform, "statue_column", new Vector3(-2.15f, 0f, 1.55f), Quaternion.identity, Vector3.one * 3.8f);
        SpawnForestProp(scene, archRoot.transform, "statue_column", new Vector3(2.15f, 0f, 1.55f), Quaternion.identity, Vector3.one * 3.8f);
        SpawnForestProp(scene, archRoot.transform, "statue_ring", new Vector3(0f, 3.3f, 1.55f), Quaternion.identity, new Vector3(5.2f, 4.0f, 3.6f));
        SpawnForestProp(scene, archRoot.transform, "statue_obelisk", new Vector3(-2.45f, 0f, -1.6f), Quaternion.identity, Vector3.one * 2.5f);
        SpawnForestProp(scene, archRoot.transform, "statue_obelisk", new Vector3(2.45f, 0f, -1.6f), Quaternion.identity, Vector3.one * 2.5f);
        SpawnForestProp(scene, archRoot.transform, "plant_bushLarge", new Vector3(-2.3f, 0f, 0.0f), Quaternion.identity, Vector3.one * 1.9f, stripCollider: true, castShadows: false);
        SpawnForestProp(scene, archRoot.transform, "plant_bushLarge", new Vector3(2.3f, 0f, 0.0f), Quaternion.identity, Vector3.one * 1.9f, stripCollider: true, castShadows: false);

        // 중앙 에메랄드 수호 크리스탈 코어 (트리거 방해 없도록 콜라이더 제거)
        var crystalPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/0_Common/1_LocalBundles/Prefabs/Environment/PF_Env_Crystal.prefab");
        GameObject crystal = crystalPrefab != null
            ? (GameObject)PrefabUtility.InstantiatePrefab(crystalPrefab, scene)
            : GameObject.CreatePrimitive(PrimitiveType.Cube);
        crystal.name = "ForestSanctuaryCrystal";
        crystal.transform.SetParent(archRoot.transform, false);
        crystal.transform.localPosition = new Vector3(0f, 2.0f, 1.55f);
        crystal.transform.localRotation = crystalPrefab != null ? Quaternion.identity : Quaternion.Euler(45f, 45f, 0f);
        crystal.transform.localScale = crystalPrefab != null ? Vector3.one * 1.15f : new Vector3(0.85f, 1.35f, 0.85f);
        StripAllColliders(crystal);
        var crystalMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/0_Common/1_LocalBundles/Materials/MT_Crystal.mat");
        if (crystalMat != null)
        {
            foreach (var r in crystal.GetComponentsInChildren<Renderer>(true))
                r.sharedMaterial = crystalMat;
        }
    }

    private static void DecoratePlatformCorners(Scene scene, Transform plat, Vector3 platScale, bool isStartOrHub, int stageIndex)
    {
        var deco = new GameObject("VisualForestTrim");
        deco.transform.SetParent(plat, false);
        deco.transform.localPosition = new Vector3(0f, 0.5f, 0f);
        deco.transform.localScale = new Vector3(1f / platScale.x, 1f / platScale.y, 1f / platScale.z);

        float rx = platScale.x * 0.42f;
        float rz = platScale.z * 0.40f;
        SpawnForestProp(scene, deco.transform, "grass", new Vector3(-rx, 0f, -rz), Quaternion.Euler(0f, 25f, 0f), Vector3.one * 1.35f, stripCollider: true, castShadows: false);
        if (isStartOrHub)
        {
            SpawnForestProp(scene, deco.transform, stageIndex % 2 == 0 ? "flower_yellowA" : "flower_purpleA",
                new Vector3(rx, 0f, -rz), Quaternion.Euler(0f, 40f, 0f), Vector3.one * 1.40f, stripCollider: true, castShadows: false);
        }
    }

    private static Bounds ComputeHierarchyLocalBounds(GameObject root)
    {
        var filters = root.GetComponentsInChildren<MeshFilter>(true);
        Bounds b = new Bounds(Vector3.zero, Vector3.one);
        bool init = false;
        Matrix4x4 invRoot = root.transform.worldToLocalMatrix;
        foreach (var mf in filters)
        {
            if (mf == null || mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            Matrix4x4 m = invRoot * mf.transform.localToWorldMatrix;
            for (int ix = -1; ix <= 1; ix += 2)
            for (int iy = -1; iy <= 1; iy += 2)
            for (int iz = -1; iz <= 1; iz += 2)
            {
                Vector3 c = m.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3(ix, iy, iz)));
                if (!init) { b = new Bounds(c, Vector3.zero); init = true; }
                else b.Encapsulate(c);
            }
        }
        return b;
    }

    private static void CreateForestPollenParticles(Transform parent)
    {
        var psGo = new GameObject("ForestPollenFireflies");
        psGo.transform.SetParent(parent, false);
        psGo.transform.position = new Vector3(2f, 6f, 40f);
        var ps = psGo.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.duration = 8f;
        main.loop = true;
        main.startLifetime = 6.5f;
        main.startSpeed = 0.45f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.10f, 0.24f);
        main.maxParticles = 90;
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.68f, 0.88f, 0.62f, 0.55f),
            new Color(0.92f, 0.88f, 0.62f, 0.60f));

        var emission = ps.emission;
        emission.rateOverTime = 13f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(44f, 18f, 92f);

        var renderer = psGo.GetComponent<ParticleSystemRenderer>();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        var softGlow = AssetDatabase.LoadAssetAtPath<Material>("Assets/0_Common/1_LocalBundles/Materials/MT_StageMarkerBeam.mat");
        if (softGlow != null) renderer.sharedMaterial = softGlow;
    }

    private static void ApplyForestMobTheme(HPatrolMob patrol, int stageNumber, int mobIndex)
    {
        if (patrol == null) return;
        patrol.useCustomAccentColors = true;
        switch (stageNumber)
        {
            case 1: // 숲 1층: 세이지 이끼 버섯 몬스터 (ForestShroom)
                patrol.visualStyle = HPatrolMob.E_MobVisualStyle.ForestShroom;
                patrol.bodyColor = new Color(0.76f, 0.72f, 0.60f, 1f);
                patrol.armorColor = new Color(0.32f, 0.54f, 0.33f, 1f);
                patrol.hornColor = new Color(0.74f, 0.80f, 0.56f, 1f);
                patrol.eyeColor = new Color(0.92f, 0.84f, 0.42f, 1f);
                break;
            case 2: // 숲 2층: 청록 나무정령 (ForestSpriggan)
                patrol.visualStyle = HPatrolMob.E_MobVisualStyle.ForestSpriggan;
                patrol.bodyColor = (mobIndex % 2 == 0) ? new Color(0.34f, 0.55f, 0.50f, 1f) : new Color(0.36f, 0.48f, 0.60f, 1f);
                patrol.armorColor = new Color(0.24f, 0.34f, 0.25f, 1f);
                patrol.hornColor = new Color(0.56f, 0.78f, 0.68f, 1f);
                patrol.eyeColor = new Color(0.72f, 0.92f, 0.78f, 1f);
                break;
            case 3: // 숲 3층: 포자 협곡 라벤더 버섯령 (ForestShroom)
                patrol.visualStyle = HPatrolMob.E_MobVisualStyle.ForestShroom;
                patrol.bodyColor = new Color(0.74f, 0.68f, 0.72f, 1f);
                patrol.armorColor = (mobIndex % 2 == 0) ? new Color(0.52f, 0.38f, 0.68f, 1f) : new Color(0.62f, 0.40f, 0.58f, 1f);
                patrol.hornColor = new Color(0.84f, 0.74f, 0.88f, 1f);
                patrol.eyeColor = new Color(0.92f, 0.84f, 0.96f, 1f);
                break;
            case 4: // 숲 4층: 유적 호박 나무정령·수호자 (ForestSpriggan)
                patrol.visualStyle = HPatrolMob.E_MobVisualStyle.ForestSpriggan;
                patrol.bodyColor = (mobIndex % 2 == 0) ? new Color(0.62f, 0.50f, 0.28f, 1f) : new Color(0.52f, 0.42f, 0.24f, 1f);
                patrol.armorColor = new Color(0.28f, 0.26f, 0.20f, 1f);
                patrol.hornColor = new Color(0.84f, 0.72f, 0.42f, 1f);
                patrol.eyeColor = new Color(0.95f, 0.86f, 0.48f, 1f);
                break;
            default: // 숲 5층: 세계수 비취 돌골렘 (ForestGolem)
                patrol.visualStyle = HPatrolMob.E_MobVisualStyle.ForestGolem;
                patrol.bodyColor = (mobIndex % 2 == 0) ? new Color(0.36f, 0.62f, 0.58f, 1f) : new Color(0.42f, 0.60f, 0.40f, 1f);
                patrol.armorColor = new Color(0.26f, 0.32f, 0.30f, 1f);
                patrol.hornColor = new Color(0.64f, 0.86f, 0.78f, 1f);
                patrol.eyeColor = new Color(0.78f, 0.94f, 0.86f, 1f);
                break;
        }
    }

    private static void UnpackIfPrefabInstance(GameObject go)
    {
        if (go != null && PrefabUtility.IsPartOfPrefabInstance(go))
        {
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        }
    }

    private static void StripAllColliders(GameObject go)
    {
        if (go == null) return;
        UnpackIfPrefabInstance(go);
        foreach (var c in go.GetComponentsInChildren<Collider>(true))
        {
            if (c != null) Object.DestroyImmediate(c);
        }
    }

    private static void CreateBoundaryWall(Transform parent, string name, Vector3 pos, Vector3 size)
    {
        var wall = new GameObject(name);
        wall.transform.SetParent(parent, false);
        wall.transform.position = pos;
        var box = wall.AddComponent<BoxCollider>();
        box.size = size;
    }

    private static void SpawnForestProp(
        Scene scene,
        Transform parent,
        string modelName,
        Vector3 pos,
        Quaternion rot,
        Vector3 scale,
        bool stripCollider = false,
        bool castShadows = true)
    {
        string cleanName = modelName.StartsWith("PF_Forest_") ? modelName : "PF_Forest_" + modelName;
        string path = ForestPrefabDir + cleanName + ".prefab";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            Debug.LogWarning("[JumpMapForestBuilder] 숲 프리팹 없음: " + path);
            return;
        }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = rot;
        go.transform.localScale = scale;
        if (stripCollider)
        {
            StripAllColliders(go);
        }
        if (!castShadows)
        {
            SetShadowCasting(go, false);
        }
    }

    private static void SetShadowCasting(GameObject root, bool castShadows)
    {
        if (root == null) return;
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null) continue;
            r.shadowCastingMode = castShadows
                ? UnityEngine.Rendering.ShadowCastingMode.On
                : UnityEngine.Rendering.ShadowCastingMode.Off;
            if (!castShadows) r.receiveShadows = false;
        }
    }

    private static GameObject InstantiateAsset(Scene scene, Transform root, string prefabPath)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab == null)
        {
            Debug.LogError("[JumpMapForestBuilder] 프리팹 없음: " + prefabPath);
            return null;
        }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        go.transform.SetParent(root, true);
        return go;
    }

    private static Material LoadMat(string fileName)
    {
        return AssetDatabase.LoadAssetAtPath<Material>(ForestMaterialDir + fileName);
    }

    private static void ValidateForestCourses(StringBuilder report, ForestLayoutFile layout)
    {
        var rootObjects = SceneManager.GetActiveScene().GetRootGameObjects();
        var player = Object.FindFirstObjectByType<HPlatformerPlayer>();
        float jumpH = player != null ? player.jumpHeight : 2.4f;
        float grav = player != null ? Mathf.Abs(player.gravity) : 22f;
        float speed = player != null ? player.moveSpeed : 8.5f;

        foreach (var stage in layout.stages)
        {
            string groupName = $"[Stage_{stage.stageNumber}_Platforms]";
            foreach (var r in rootObjects)
            {
                if (r.name.StartsWith("[Stage_") && r.name.EndsWith("_Platforms]"))
                    r.SetActive(r.name == groupName);
            }
            Physics.SyncTransforms();

            var goals = Object.FindObjectsByType<HJumpMapGoal>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            var markers = Object.FindObjectsByType<HStageMarker>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            report.AppendLine($"  [검증] 숲 {stage.stageNumber}층: Goal={goals.Length}, Marker={markers.Length}, 점프한계={jumpH:F1}m/{speed:F1}mps");
            if (goals.Length != 1)
                Debug.LogError($"[JumpMapForestBuilder] 숲 {stage.stageNumber}층 Goal 개수 오류: {goals.Length}");
        }

        foreach (var r in rootObjects)
        {
            if (r.name.StartsWith("[Stage_") && r.name.EndsWith("_Platforms]"))
                r.SetActive(r.name == "[Stage_1_Platforms]");
        }
        Physics.SyncTransforms();
    }

    private static Vector3 ToVec(float[] v, Vector3 fallback)
    {
        return v != null && v.Length == 3 ? new Vector3(v[0], v[1], v[2]) : fallback;
    }

    private static float LadderYaw(string dir)
    {
        switch (dir)
        {
            case "+z": return 180f;
            case "-z": return 0f;
            case "+x": return -90f;
            case "-x": return 90f;
            default: return 0f;
        }
    }
}
#endif
