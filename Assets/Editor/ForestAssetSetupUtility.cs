#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Kenney Nature Kit(CC0) FBX 모델과 URP 툰(TraitFall) 머티리얼을 결합해
/// 제2챕터(4_ForestGameScene)와 로비 숲 디오라마에서 재사용할 숲 텍스처·머티리얼·프리팹을 일괄 생성합니다.
/// </summary>
public static class ForestAssetSetupUtility
{
    public const string KenneyModelsDir = "Assets/1_AssetDownloads/KenneyNatureKit/Models/";
    public const string TextureOutputDir = "Assets/Resources/Textures/Forest/";
    public const string MaterialOutputDir = "Assets/Resources/Materials/Forest/";
    public const string PaletteMaterialDir = "Assets/Resources/Materials/Forest/Palette/";
    public const string PrefabOutputDir = "Assets/0_Common/1_LocalBundles/Prefabs/Forest/";
    public const string DioramaPrefabDir = "Assets/Resources/ForestDiorama/";
    public const string CardArtOutputDir = "Assets/Resources/UI/Cards/";
    public const string PassiveMatResourcesDir = "Assets/Resources/Materials/PassivePlatforms/";
    public const string PassiveMatBundlesDir = "Assets/0_Common/1_LocalBundles/Materials/PassivePlatforms/";

    private static readonly string[] DioramaModelNames =
    {
        "tree_oak",
        "tree_pineTallA",
        "tree_pineRoundA",
        "cliff_block_rock",
        "platform_grass",
        "rock_largeA",
        "rock_smallA",
        "bridge_wood",
        "stump_round",
        "mushroom_red",
        "plant_bushLarge",
        "statue_column",
        "statue_ring",
        "statue_obelisk",
        "flower_yellowA"
    };

    private static readonly string[] CuratedPrefabModels =
    {
        "bridge_wood", "bridge_woodNarrow", "bridge_woodRound", "bridge_stone", "bridge_stoneRound",
        "campfire_stones", "campfire_logs",
        "cliff_block_rock", "cliff_blockHalf_rock", "cliff_blockQuarter_rock", "cliff_blockSlope_rock", "cliff_corner_rock",
        "cliff_large_rock", "cliff_rock", "cliff_steps_rock", "cliff_waterfall_rock",
        "flower_purpleA", "flower_redA", "flower_yellowA",
        "grass", "grass_large", "grass_leafsLarge",
        "lily_large", "lily_small", "log", "log_large", "log_stack", "log_stackLarge",
        "mushroom_red", "mushroom_redGroup", "mushroom_redTall", "mushroom_tan", "mushroom_tanGroup", "mushroom_tanTall",
        "path_stone", "path_stoneCircle", "path_wood", "path_woodEnd",
        "plant_bush", "plant_bushDetailed", "plant_bushLarge", "plant_bushSmall",
        "platform_grass", "platform_stone",
        "rock_largeA", "rock_largeB", "rock_largeC", "rock_smallA", "rock_smallFlatA", "rock_tallA", "rock_tallB",
        "sign", "statue_block", "statue_column", "statue_columnDamaged", "statue_obelisk", "statue_ring",
        "stone_largeA", "stone_largeB", "stone_tallA",
        "stump_old", "stump_oldTall", "stump_round", "stump_roundDetailed",
        "tree_default", "tree_detailed", "tree_fat", "tree_oak", "tree_plateau", "tree_simple", "tree_small", "tree_tall",
        "tree_pineDefaultA", "tree_pineGroundA", "tree_pineRoundA", "tree_pineRoundB", "tree_pineSmallA", "tree_pineTallA", "tree_pineTallB", "tree_pineTallC"
    };

    [MenuItem("Tools/TraitFall/Setup Forest Assets (CC0 + URP)")]
    public static void BuildAllForestAssets()
    {
        EnsureDirectories();
        GenerateForestTextures();
        GenerateForestCardIcons();
        AssetDatabase.Refresh();
        ConfigureCardIconImporters();

        var detailTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureOutputDir + "T_ForestDetail.png");
        var palette = BuildPaletteMaterials(detailTex);
        BuildSurfaceAndWorldMaterials();
        BuildForestPassiveMaterials();
        BuildForestPrefabs(palette);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[ForestAssetSetupUtility] 차분한 숲 텍스처 · 카드 아이콘 · 패시브 머티리얼 · CC0 프리팹 생성 완료.");
    }

    private static void EnsureDirectories()
    {
        Directory.CreateDirectory(TextureOutputDir);
        Directory.CreateDirectory(MaterialOutputDir);
        Directory.CreateDirectory(PaletteMaterialDir);
        Directory.CreateDirectory(PrefabOutputDir);
        Directory.CreateDirectory(DioramaPrefabDir);
        Directory.CreateDirectory(CardArtOutputDir);
        Directory.CreateDirectory(PassiveMatResourcesDir);
        Directory.CreateDirectory(PassiveMatBundlesDir);
    }

    private static void GenerateForestTextures()
    {
        WriteTexture(TextureOutputDir + "T_ForestDetail.png", 128, (u, v) =>
        {
            float n = FractalNoise(u * 10f, v * 10f, 3) * 0.12f;
            float val = Mathf.Clamp01(0.5f + (n - 0.06f));
            return new Color(val, val, val, 1f);
        });

        WriteTexture(TextureOutputDir + "T_ForestMoss_Top.png", 256, (u, v) =>
        {
            float broad = FractalNoise(u * 6f, v * 6f, 3);
            float patch = FractalNoise(u * 16f + 4.3f, v * 16f + 1.7f, 2);
            float speck = Hash2(Mathf.FloorToInt(u * 64f), Mathf.FloorToInt(v * 64f));

            // 차분한 지브리풍 세이지·올리브·이끼 톤
            Color deepMoss = new Color(0.24f, 0.36f, 0.22f);
            Color freshGrass = new Color(0.33f, 0.48f, 0.28f);
            Color sunClover = new Color(0.43f, 0.56f, 0.34f);

            Color c = Color.Lerp(deepMoss, freshGrass, Mathf.SmoothStep(0.28f, 0.72f, broad));
            if (patch > 0.64f) c = Color.Lerp(c, sunClover, 0.36f);
            if (speck > 0.94f) c = Color.Lerp(c, new Color(0.64f, 0.69f, 0.48f), 0.28f);
            return c;
        });

        WriteTexture(TextureOutputDir + "T_ForestEarth_Side.png", 256, (u, v) =>
        {
            float strata = FractalNoise(u * 7f, v * 14f, 3);
            float mossHang = 0.78f + 0.12f * Mathf.Sin(u * Mathf.PI * 6f) + 0.08f * FractalNoise(u * 12f, 2.5f, 2);

            Color barkBrown = new Color(0.29f, 0.22f, 0.17f);
            Color stoneEarth = new Color(0.37f, 0.29f, 0.23f);
            Color rootDark = new Color(0.21f, 0.16f, 0.13f);
            Color mossEdge = new Color(0.28f, 0.43f, 0.24f);

            Color baseCol = Color.Lerp(barkBrown, stoneEarth, Mathf.SmoothStep(0.3f, 0.75f, strata));
            if (Mathf.Abs(Mathf.Repeat(u * 5f + strata * 0.6f, 1f) - 0.5f) < 0.08f)
                baseCol = Color.Lerp(baseCol, rootDark, 0.42f);

            if (v > mossHang)
                return Color.Lerp(mossEdge, new Color(0.38f, 0.52f, 0.30f), Mathf.InverseLerp(mossHang, 1f, v) * 0.50f);
            if (v > mossHang - 0.04f)
                return Color.Lerp(rootDark, mossEdge, 0.25f);
            return baseCol;
        });

        WriteTexture(TextureOutputDir + "T_ForestWood_Top.png", 256, (u, v) =>
        {
            float plankId = Mathf.Floor(u * 4f);
            float seam = Mathf.Min(Mathf.Repeat(u * 4f, 1f), 1f - Mathf.Repeat(u * 4f, 1f));
            float grain = FractalNoise(u * 32f + plankId * 3.1f, v * 6f, 2);

            Color warmOak = new Color(0.46f, 0.35f, 0.24f);
            Color lightGrain = new Color(0.56f, 0.44f, 0.31f);
            Color darkSeam = new Color(0.23f, 0.17f, 0.12f);

            Color c = Color.Lerp(warmOak, lightGrain, Mathf.SmoothStep(0.3f, 0.75f, grain));
            if (Hash2((int)plankId, 17) > 0.5f) c *= 0.94f;
            if (seam < 0.055f) c = Color.Lerp(darkSeam, c, seam / 0.055f);
            return c;
        });

        WriteTexture(TextureOutputDir + "T_ForestWood_Side.png", 256, (u, v) =>
        {
            float bark = FractalNoise(u * 22f, v * 5f, 3);
            Color c = Color.Lerp(new Color(0.28f, 0.20f, 0.14f), new Color(0.41f, 0.31f, 0.21f), bark);
            if (v > 0.84f) c = Color.Lerp(c, new Color(0.30f, 0.44f, 0.26f), (v - 0.84f) * 3.2f);
            return c;
        });

        WriteTexture(TextureOutputDir + "T_ForestStone_Top.png", 256, (u, v) =>
        {
            float grain = FractalNoise(u * 9f, v * 9f, 3);
            float moss = FractalNoise(u * 5f + 2.1f, v * 5f + 6.4f, 2);
            Color stone = Color.Lerp(new Color(0.41f, 0.44f, 0.40f), new Color(0.52f, 0.56f, 0.50f), grain);
            if (moss > 0.62f) stone = Color.Lerp(stone, new Color(0.31f, 0.46f, 0.29f), (moss - 0.62f) * 1.9f);
            return stone;
        });

        WriteTexture(TextureOutputDir + "T_ForestStone_Side.png", 256, (u, v) =>
        {
            float brickU = Mathf.Repeat(u * 3f + (Mathf.Floor(v * 3f) % 2f) * 0.5f, 1f);
            float brickV = Mathf.Repeat(v * 3f, 1f);
            float mortar = Mathf.Min(Mathf.Min(brickU, 1f - brickU), Mathf.Min(brickV, 1f - brickV));
            float grain = FractalNoise(u * 10f, v * 10f, 2);

            Color stone = Color.Lerp(new Color(0.36f, 0.40f, 0.36f), new Color(0.47f, 0.51f, 0.47f), grain);
            if (mortar < 0.06f) stone = Color.Lerp(new Color(0.24f, 0.29f, 0.25f), stone, mortar / 0.06f);
            if (v > 0.82f) stone = Color.Lerp(stone, new Color(0.30f, 0.44f, 0.28f), (v - 0.82f) * 3.4f);
            return stone;
        });
    }

    private static Dictionary<string, Material> BuildPaletteMaterials(Texture2D detailTex)
    {
        var specs = new Dictionary<string, (string file, Color baseCol, Color shadowTint, Color rimCol, float detail)>
        {
            { "leafsGreen", ("M_Forest_FoliageBright.mat", new Color(0.31f, 0.50f, 0.29f), new Color(0.18f, 0.31f, 0.22f), new Color(0.47f, 0.64f, 0.40f), 0.10f) },
            { "leafsDark", ("M_Forest_FoliageDeep.mat", new Color(0.21f, 0.37f, 0.24f), new Color(0.13f, 0.22f, 0.18f), new Color(0.34f, 0.50f, 0.32f), 0.12f) },
            { "grass", ("M_Forest_GrassLush.mat", new Color(0.35f, 0.53f, 0.31f), new Color(0.21f, 0.34f, 0.23f), new Color(0.50f, 0.66f, 0.42f), 0.08f) },
            { "woodBark", ("M_Forest_BarkWarm.mat", new Color(0.38f, 0.28f, 0.20f), new Color(0.22f, 0.16f, 0.13f), new Color(0.49f, 0.38f, 0.27f), 0.18f) },
            { "woodBarkDark", ("M_Forest_BarkDark.mat", new Color(0.28f, 0.21f, 0.16f), new Color(0.16f, 0.12f, 0.10f), new Color(0.38f, 0.30f, 0.23f), 0.18f) },
            { "wood", ("M_Forest_WoodPlank.mat", new Color(0.54f, 0.41f, 0.28f), new Color(0.32f, 0.23f, 0.17f), new Color(0.66f, 0.53f, 0.37f), 0.15f) },
            { "woodDark", ("M_Forest_WoodDark.mat", new Color(0.38f, 0.28f, 0.19f), new Color(0.22f, 0.15f, 0.12f), new Color(0.49f, 0.38f, 0.27f), 0.15f) },
            { "woodInner", ("M_Forest_WoodInner.mat", new Color(0.75f, 0.66f, 0.50f), new Color(0.48f, 0.40f, 0.30f), new Color(0.84f, 0.77f, 0.60f), 0.10f) },
            { "dirt", ("M_Forest_DirtRich.mat", new Color(0.42f, 0.33f, 0.25f), new Color(0.25f, 0.28f, 0.24f), new Color(0.50f, 0.43f, 0.33f), 0.14f) },
            { "dirtDark", ("M_Forest_DirtDark.mat", new Color(0.33f, 0.26f, 0.20f), new Color(0.20f, 0.23f, 0.20f), new Color(0.42f, 0.36f, 0.28f), 0.14f) },
            { "stone", ("M_Forest_StoneLight.mat", new Color(0.55f, 0.58f, 0.53f), new Color(0.33f, 0.38f, 0.36f), new Color(0.66f, 0.70f, 0.63f), 0.16f) },
            { "stoneDark", ("M_Forest_StoneDark.mat", new Color(0.41f, 0.45f, 0.41f), new Color(0.25f, 0.30f, 0.29f), new Color(0.52f, 0.57f, 0.51f), 0.16f) },
            { "colorRed", ("M_Forest_FlowerRed.mat", new Color(0.74f, 0.38f, 0.37f), new Color(0.45f, 0.20f, 0.22f), new Color(0.86f, 0.56f, 0.50f), 0.04f) },
            { "colorYellow", ("M_Forest_FlowerYellow.mat", new Color(0.82f, 0.69f, 0.34f), new Color(0.52f, 0.40f, 0.18f), new Color(0.90f, 0.80f, 0.48f), 0.04f) },
            { "colorPurple", ("M_Forest_FlowerPurple.mat", new Color(0.56f, 0.44f, 0.72f), new Color(0.33f, 0.23f, 0.46f), new Color(0.70f, 0.60f, 0.84f), 0.04f) },
            { "colorTan", ("M_Forest_MushroomTan.mat", new Color(0.76f, 0.64f, 0.48f), new Color(0.48f, 0.37f, 0.28f), new Color(0.85f, 0.75f, 0.59f), 0.06f) },
            { "water", ("M_Forest_Water.mat", new Color(0.29f, 0.54f, 0.52f), new Color(0.16f, 0.34f, 0.36f), new Color(0.48f, 0.72f, 0.68f), 0.03f) },
            { "_defaultMat", ("M_Forest_Cream.mat", new Color(0.83f, 0.80f, 0.73f), new Color(0.54f, 0.51f, 0.49f), new Color(0.89f, 0.87f, 0.80f), 0.04f) }
        };

        Shader toonShader = Shader.Find("TraitFall/ToonTextured") ?? Shader.Find("Universal Render Pipeline/Lit");
        var result = new Dictionary<string, Material>(System.StringComparer.OrdinalIgnoreCase);

        foreach (var kv in specs)
        {
            string matPath = PaletteMaterialDir + kv.Value.file;
            var mat = CreateOrLoadMaterial(matPath, toonShader);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", kv.Value.baseCol);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", kv.Value.baseCol);
            if (mat.HasProperty("_ShadowColor")) mat.SetColor("_ShadowColor", kv.Value.shadowTint);
            if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", kv.Value.rimCol);
            if (mat.HasProperty("_RimPower")) mat.SetFloat("_RimPower", 4.2f);
            if (mat.HasProperty("_ShadowThreshold")) mat.SetFloat("_ShadowThreshold", 0.44f);
            if (mat.HasProperty("_ShadowSoftness")) mat.SetFloat("_ShadowSoftness", 0.10f);
            if (mat.HasProperty("_AmbientStrength")) mat.SetFloat("_AmbientStrength", 0.72f);
            if (mat.HasProperty("_DetailTex") && detailTex != null)
            {
                mat.SetTexture("_DetailTex", detailTex);
                mat.SetFloat("_DetailTile", 2.4f);
                mat.SetFloat("_DetailStrength", kv.Value.detail);
            }
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            result[kv.Key] = mat;
        }
        return result;
    }

    private static void BuildSurfaceAndWorldMaterials()
    {
        Shader worldShader = Shader.Find("TraitFall/ToonWorldTexture") ?? Shader.Find("Universal Render Pipeline/Lit");

        CreateWorldPlatformMat(
            MaterialOutputDir + "M_ForestMossPlatform.mat",
            worldShader,
            TextureOutputDir + "T_ForestMoss_Top.png",
            TextureOutputDir + "T_ForestEarth_Side.png",
            3.0f, 1.8f,
            new Color(0.24f, 0.34f, 0.27f),
            new Color(0.32f, 0.45f, 0.30f));

        CreateWorldPlatformMat(
            MaterialOutputDir + "M_ForestWoodPlatform.mat",
            worldShader,
            TextureOutputDir + "T_ForestWood_Top.png",
            TextureOutputDir + "T_ForestWood_Side.png",
            2.6f, 1.8f,
            new Color(0.31f, 0.25f, 0.22f),
            new Color(0.40f, 0.32f, 0.22f));

        CreateWorldPlatformMat(
            MaterialOutputDir + "M_ForestAncientStone.mat",
            worldShader,
            TextureOutputDir + "T_ForestStone_Top.png",
            TextureOutputDir + "T_ForestStone_Side.png",
            3.2f, 2.2f,
            new Color(0.28f, 0.33f, 0.32f),
            new Color(0.35f, 0.45f, 0.36f));

        Shader lavaShader = Shader.Find("TraitFall/ToonLava") ?? Shader.Find("Universal Render Pipeline/Lit");
        var swampMat = CreateOrLoadMaterial(MaterialOutputDir + "M_ForestSwampWater.mat", lavaShader);
        if (swampMat.HasProperty("_DeepColor")) swampMat.SetColor("_DeepColor", new Color(0.06f, 0.13f, 0.14f, 1f));
        if (swampMat.HasProperty("_MidColor")) swampMat.SetColor("_MidColor", new Color(0.09f, 0.18f, 0.18f, 1f));
        if (swampMat.HasProperty("_HotColor")) swampMat.SetColor("_HotColor", new Color(0.12f, 0.23f, 0.21f, 1f));
        if (swampMat.HasProperty("_CrustColor")) swampMat.SetColor("_CrustColor", new Color(0.07f, 0.15f, 0.14f, 1f));
        if (swampMat.HasProperty("_CrustHighlight")) swampMat.SetColor("_CrustHighlight", new Color(0.10f, 0.20f, 0.17f, 1f));
        if (swampMat.HasProperty("_RimColor")) swampMat.SetColor("_RimColor", new Color(0.13f, 0.25f, 0.22f, 1f));
        if (swampMat.HasProperty("_Scale")) swampMat.SetFloat("_Scale", 0.04f);
        if (swampMat.HasProperty("_Warp")) swampMat.SetFloat("_Warp", 1.1f);
        if (swampMat.HasProperty("_Swirl")) swampMat.SetFloat("_Swirl", 0.03f);
        if (swampMat.HasProperty("_FlowSpeed")) swampMat.SetVector("_FlowSpeed", new Vector4(0.018f, 0.008f, 0f, 0f));
        if (swampMat.HasProperty("_Band1")) swampMat.SetFloat("_Band1", 0.38f);
        if (swampMat.HasProperty("_Band2")) swampMat.SetFloat("_Band2", 0.68f);
        if (swampMat.HasProperty("_BandSoft")) swampMat.SetFloat("_BandSoft", 0.10f);
        if (swampMat.HasProperty("_CrustAmount")) swampMat.SetFloat("_CrustAmount", 0.14f);
        if (swampMat.HasProperty("_CrustScale")) swampMat.SetFloat("_CrustScale", 0.05f);
        if (swampMat.HasProperty("_RimWidth")) swampMat.SetFloat("_RimWidth", 0.04f);
        if (swampMat.HasProperty("_BubbleSize")) swampMat.SetFloat("_BubbleSize", 0f);
        if (swampMat.HasProperty("_BubbleSpeed")) swampMat.SetFloat("_BubbleSpeed", 0f);
        swampMat.enableInstancing = true;
        EditorUtility.SetDirty(swampMat);

        Shader skyShader = Shader.Find("Skybox/Procedural");
        if (skyShader != null)
        {
            var skyMat = CreateOrLoadMaterial(MaterialOutputDir + "M_ForestCanopySkybox.mat", skyShader);
            skyMat.SetFloat("_SunDisk", 2f);
            skyMat.SetFloat("_SunSize", 0.035f);
            skyMat.SetFloat("_SunSizeConvergence", 6f);
            skyMat.SetFloat("_AtmosphereThickness", 0.62f);
            skyMat.SetColor("_SkyTint", new Color(0.50f, 0.67f, 0.69f, 1f));
            skyMat.SetColor("_GroundColor", new Color(0.22f, 0.29f, 0.24f, 1f));
            skyMat.SetFloat("_Exposure", 0.88f);
            skyMat.EnableKeyword("_SUNDISK_HIGH_QUALITY");
            EditorUtility.SetDirty(skyMat);
        }

        Shader toonTextured = Shader.Find("TraitFall/ToonTextured") ?? Shader.Find("Universal Render Pipeline/Lit");
        var valleyMat = CreateOrLoadMaterial(MaterialOutputDir + "M_ForestValleyTerrain.mat", toonTextured);
        var mossTex = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureOutputDir + "T_ForestMoss_Top.png");
        if (mossTex != null && valleyMat.HasProperty("_BaseMap"))
        {
            valleyMat.SetTexture("_BaseMap", mossTex);
            valleyMat.SetTextureScale("_BaseMap", new Vector2(18f, 18f));
        }
        if (valleyMat.HasProperty("_BaseColor")) valleyMat.SetColor("_BaseColor", new Color(0.56f, 0.66f, 0.52f, 1f));
        if (valleyMat.HasProperty("_ShadowColor")) valleyMat.SetColor("_ShadowColor", new Color(0.24f, 0.31f, 0.26f, 1f));
        if (valleyMat.HasProperty("_RimColor")) valleyMat.SetColor("_RimColor", new Color(0.34f, 0.46f, 0.34f, 1f));
        if (valleyMat.HasProperty("_AmbientStrength")) valleyMat.SetFloat("_AmbientStrength", 0.65f);
        valleyMat.enableInstancing = true;
        EditorUtility.SetDirty(valleyMat);
    }

    private static void BuildForestPassiveMaterials()
    {
        Material template = AssetDatabase.LoadAssetAtPath<Material>(PassiveMatResourcesDir + "M_Passive_EarthElemental.mat")
            ?? AssetDatabase.LoadAssetAtPath<Material>(PassiveMatResourcesDir + "M_Passive_Harpy.mat");

        if (template == null) return;

        CreateOrUpdatePassiveMaterial("M_Passive_VineZip", template, 9, 0.28f,
            new Color(0.08f, 0.20f, 0.12f, 1f),
            new Color(0.22f, 0.52f, 0.30f, 1f),
            new Color(0.42f, 0.72f, 0.44f, 1f),
            new Color(0.86f, 0.80f, 0.40f, 1f));

        CreateOrUpdatePassiveMaterial("M_Passive_SporeFloat", template, 11, 0.35f,
            new Color(0.14f, 0.18f, 0.30f, 1f),
            new Color(0.32f, 0.52f, 0.64f, 1f),
            new Color(0.56f, 0.78f, 0.82f, 1f),
            new Color(0.82f, 0.70f, 0.92f, 1f));

        CreateOrUpdatePassiveMaterial("M_Passive_PurifyWind", template, 11, 0.42f,
            new Color(0.12f, 0.26f, 0.24f, 1f),
            new Color(0.34f, 0.64f, 0.58f, 1f),
            new Color(0.68f, 0.88f, 0.78f, 1f),
            new Color(0.92f, 0.96f, 0.86f, 1f));

        CreateOrUpdatePassiveMaterial("M_Passive_VineLadder", template, 9, 0.22f,
            new Color(0.14f, 0.22f, 0.11f, 1f),
            new Color(0.32f, 0.50f, 0.26f, 1f),
            new Color(0.54f, 0.72f, 0.40f, 1f),
            new Color(0.84f, 0.86f, 0.54f, 1f));

        CreateOrUpdatePassiveMaterial("M_Passive_AmberShield", template, 9, 0.32f,
            new Color(0.28f, 0.17f, 0.06f, 1f),
            new Color(0.66f, 0.44f, 0.16f, 1f),
            new Color(0.90f, 0.68f, 0.30f, 1f),
            new Color(0.98f, 0.90f, 0.64f, 1f));
    }

    private static void CreateOrUpdatePassiveMaterial(
        string matName,
        Material template,
        int monsterType,
        float flowSpeed,
        Color darkCol,
        Color midCol,
        Color brightCol,
        Color accentCol)
    {
        string[] targetPaths =
        {
            PassiveMatResourcesDir + matName + ".mat",
            PassiveMatBundlesDir + matName + ".mat"
        };

        foreach (string path in targetPaths)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(template) { name = matName };
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.CopyPropertiesFromMaterial(template);
            }

            if (mat.HasProperty("_MonsterType")) mat.SetFloat("_MonsterType", monsterType);
            if (mat.HasProperty("_FlowSpeed")) mat.SetFloat("_FlowSpeed", flowSpeed);
            if (mat.HasProperty("_ColorDark")) mat.SetColor("_ColorDark", darkCol);
            if (mat.HasProperty("_ColorMid")) mat.SetColor("_ColorMid", midCol);
            if (mat.HasProperty("_ColorBright")) mat.SetColor("_ColorBright", brightCol);
            mat.enableInstancing = true;
            if (mat.HasProperty("_ColorAccent")) mat.SetColor("_ColorAccent", accentCol);
            if (mat.HasProperty("_TransparentColor")) mat.SetColor("_TransparentColor", Color.Lerp(brightCol, Color.white, 0.25f));
            EditorUtility.SetDirty(mat);
        }
    }

    private static void GenerateForestCardIcons()
    {
        WriteCardMedallionIcon(
            CardArtOutputDir + "card_art_vinezip.png",
            new Color(0.32f, 0.74f, 0.44f, 1f),
            new Color(0.08f, 0.24f, 0.14f, 1f),
            (nx, ny) =>
            {
                float c = 0f;
                float a = 0f;
                // 대각선 덩굴 줄기 (-0.54,-0.32 -> 0.54,0.36)
                float dLine = DistToSegment(nx, ny, -0.54f, -0.32f, 0.54f, 0.36f);
                if (dLine < 0.045f)
                {
                    float stripe = Mathf.Sin((nx + ny) * 28f) > 0f ? 1f : 0.72f;
                    return (new Color(0.45f, 0.85f, 0.48f, 1f) * stripe, SmoothEdge(0.045f, dLine));
                }
                // 양끝 닻 노드
                float dN1 = Hypot(nx + 0.52f, ny + 0.30f);
                float dN2 = Hypot(nx - 0.52f, ny - 0.34f);
                float dNodes = Mathf.Min(dN1, dN2);
                if (dNodes < 0.12f)
                    return (new Color(0.76f, 0.94f, 0.68f, 1f), SmoothEdge(0.12f, dNodes));

                // 중앙 풀리 & 잎새 활주체
                float dPulley = Hypot(nx - 0.02f, ny - 0.02f);
                if (dPulley < 0.15f && dPulley > 0.06f)
                    return (new Color(0.95f, 0.84f, 0.40f, 1f), SmoothEdge(0.15f, dPulley));
                float dGrip = DistToSegment(nx, ny, 0.02f, 0.02f, 0.02f, -0.30f);
                if (dGrip < 0.032f)
                    return (new Color(0.95f, 0.84f, 0.40f, 1f), SmoothEdge(0.032f, dGrip));

                // 진행 화살표 (우상단)
                float dArrow1 = DistToSegment(nx, ny, 0.18f, 0.36f, 0.34f, 0.24f);
                float dArrow2 = DistToSegment(nx, ny, 0.34f, 0.24f, 0.15f, 0.14f);
                float dArr = Mathf.Min(dArrow1, dArrow2);
                if (dArr < 0.032f)
                    return (new Color(0.96f, 0.90f, 0.52f, 1f), SmoothEdge(0.032f, dArr));

                return (new Color(c, c, c, 0f), a);
            });

        WriteCardMedallionIcon(
            CardArtOutputDir + "card_art_sporefloat.png",
            new Color(0.45f, 0.80f, 0.86f, 1f),
            new Color(0.10f, 0.22f, 0.30f, 1f),
            (nx, ny) =>
            {
                // 하단 발광 버섯 갓 (반원)
                float dx = nx / 0.46f;
                float dy = (ny + 0.36f) / 0.34f;
                float capDist = Mathf.Sqrt(dx * dx + dy * dy);
                if (ny >= -0.36f && capDist < 1f)
                {
                    Color capCol = new Color(0.42f, 0.78f, 0.82f, 1f);
                    float spot1 = Hypot(nx + 0.18f, ny + 0.16f);
                    float spot2 = Hypot(nx - 0.14f, ny + 0.20f);
                    float spot3 = Hypot(nx - 0.02f, ny + 0.08f);
                    if (spot1 < 0.055f || spot2 < 0.048f || spot3 < 0.042f)
                        capCol = new Color(0.88f, 0.96f, 0.98f, 1f);
                    return (capCol, SmoothEdge(1f, capDist));
                }
                // 버섯 대
                float stemDist = DistToSegment(nx, ny, 0f, -0.36f, 0f, -0.58f);
                if (stemDist < 0.095f)
                    return (new Color(0.76f, 0.84f, 0.88f, 1f), SmoothEdge(0.095f, stemDist));

                // 떠오르는 발광 포자 4개 + 아크 궤적
                float[] sx = { -0.26f, 0.04f, 0.30f, -0.08f };
                float[] sy = { 0.06f, 0.26f, 0.10f, 0.48f };
                float[] sr = { 0.075f, 0.092f, 0.068f, 0.062f };
                for (int i = 0; i < 4; i++)
                {
                    float sd = Hypot(nx - sx[i], ny - sy[i]);
                    if (sd < sr[i])
                    {
                        float halo = SmoothEdge(sr[i], sd);
                        return (Color.Lerp(new Color(0.56f, 0.92f, 0.88f, 1f), new Color(0.92f, 0.84f, 0.98f, 1f), i * 0.25f), halo);
                    }
                }
                float wLeft = DistToSegment(nx, ny, -0.52f, -0.02f, -0.34f, -0.18f);
                float wRight = DistToSegment(nx, ny, 0.52f, -0.02f, 0.34f, -0.18f);
                float dWing = Mathf.Min(wLeft, wRight);
                if (dWing < 0.032f)
                    return (new Color(0.78f, 0.94f, 0.96f, 1f), SmoothEdge(0.032f, dWing));

                return (Color.clear, 0f);
            });

        WriteCardMedallionIcon(
            CardArtOutputDir + "card_art_purifywind.png",
            new Color(0.62f, 0.88f, 0.72f, 1f),
            new Color(0.10f, 0.26f, 0.22f, 1f),
            (nx, ny) =>
            {
                // 바람 회오리 원형 링
                float r = Hypot(nx, ny);
                float angle = Mathf.Atan2(ny, nx);
                float ring1 = Mathf.Abs(r - 0.40f);
                if (ring1 < 0.042f && Mathf.Sin(angle * 2f + 0.6f) > -0.35f)
                    return (new Color(0.74f, 0.95f, 0.84f, 1f), SmoothEdge(0.042f, ring1));

                float ring2 = Mathf.Abs(r - 0.24f);
                if (ring2 < 0.035f && Mathf.Cos(angle * 2f) > -0.25f)
                    return (new Color(0.88f, 0.98f, 0.90f, 1f), SmoothEdge(0.035f, ring2));

                // 중앙 정화의 4각 빛별
                float star = Mathf.Abs(nx) * Mathf.Abs(ny);
                if (r < 0.20f && (Mathf.Abs(nx) < 0.04f || Mathf.Abs(ny) < 0.04f || star < 0.003f))
                    return (new Color(0.98f, 0.98f, 0.88f, 1f), Mathf.Clamp01(1f - r / 0.20f));

                // 산산조각난 가시(왼/오른쪽 대각 결정)
                float thornL = DistToSegment(nx, ny, -0.50f, -0.18f, -0.36f, -0.32f);
                float thornR = DistToSegment(nx, ny, 0.38f, 0.34f, 0.50f, 0.20f);
                float dThorn = Mathf.Min(thornL, thornR);
                if (dThorn < 0.035f)
                    return (new Color(0.76f, 0.64f, 0.92f, 1f), SmoothEdge(0.035f, dThorn));

                return (Color.clear, 0f);
            });

        WriteCardMedallionIcon(
            CardArtOutputDir + "card_art_vineladder.png",
            new Color(0.48f, 0.74f, 0.36f, 1f),
            new Color(0.12f, 0.24f, 0.10f, 1f),
            (nx, ny) =>
            {
                // 양쪽 나무 덩굴 줄기 & 가로대 4개
                float rLeft = Mathf.Abs(nx + 0.24f);
                float rRight = Mathf.Abs(nx - 0.24f);
                if ((rLeft < 0.048f || rRight < 0.048f) && Mathf.Abs(ny) < 0.58f)
                    return (new Color(0.56f, 0.40f, 0.24f, 1f), SmoothEdge(0.048f, Mathf.Min(rLeft, rRight)));

                for (int i = 0; i < 4; i++)
                {
                    float ry = -0.36f + i * 0.24f;
                    float dRung = DistToSegment(nx, ny, -0.24f, ry, 0.24f, ry);
                    if (dRung < 0.045f)
                        return (new Color(0.66f, 0.86f, 0.46f, 1f), SmoothEdge(0.045f, dRung));
                }
                float leaf = Hypot(nx - 0.34f, ny - 0.34f);
                if (leaf < 0.09f)
                    return (new Color(0.56f, 0.88f, 0.48f, 1f), SmoothEdge(0.09f, leaf));
                return (Color.clear, 0f);
            });

        WriteCardMedallionIcon(
            CardArtOutputDir + "card_art_ambershield.png",
            new Color(0.90f, 0.70f, 0.30f, 1f),
            new Color(0.26f, 0.16f, 0.06f, 1f),
            (nx, ny) =>
            {
                float dHex = Mathf.Abs(nx) * 0.85f + Mathf.Max(0f, -ny * 0.65f) + Mathf.Max(0f, ny * 0.35f);
                float shield = Mathf.Max(Mathf.Abs(nx) / 0.48f, (ny > 0f ? ny / 0.46f : -ny / 0.62f));
                if (dHex < 0.52f && Mathf.Abs(ny) < 0.55f)
                {
                    Color amber = Color.Lerp(new Color(0.88f, 0.58f, 0.20f, 1f), new Color(0.98f, 0.88f, 0.48f, 1f), (ny + 0.5f));
                    if (dHex > 0.44f) amber = new Color(0.98f, 0.94f, 0.76f, 1f);
                    return (amber, SmoothEdge(0.52f, dHex));
                }
                if (shield < 0.18f)
                    return (new Color(1f, 0.96f, 0.80f, 1f), 0.7f);
                return (Color.clear, 0f);
            });
    }

    private static void ConfigureCardIconImporters()
    {
        string[] iconFiles =
        {
            CardArtOutputDir + "card_art_vinezip.png",
            CardArtOutputDir + "card_art_sporefloat.png",
            CardArtOutputDir + "card_art_purifywind.png",
            CardArtOutputDir + "card_art_vineladder.png",
            CardArtOutputDir + "card_art_ambershield.png"
        };

        foreach (string path in iconFiles)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) continue;
            bool dirty = false;
            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                dirty = true;
            }
            if (Mathf.Abs(importer.spritePixelsPerUnit - 100f) > 0.1f)
            {
                importer.spritePixelsPerUnit = 100f;
                dirty = true;
            }
            if (importer.mipmapEnabled)
            {
                importer.mipmapEnabled = false;
                dirty = true;
            }
            if (dirty) importer.SaveAndReimport();
        }
    }

    private static void WriteCardMedallionIcon(
        string path,
        Color ringColor,
        Color innerGlowColor,
        System.Func<float, float, (Color col, float alpha)> emblemFunc)
    {
        const int Size = 256;
        var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, mipChain: false);
        tex.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color[Size * Size];
        Color darkBg = new Color(0.055f, 0.082f, 0.075f, 1f);

        for (int y = 0; y < Size; y++)
        {
            float ny = (y + 0.5f) / Size * 2f - 1f;
            for (int x = 0; x < Size; x++)
            {
                float nx = (x + 0.5f) / Size * 2f - 1f;
                float r = Mathf.Sqrt(nx * nx + ny * ny);
                if (r > 0.94f)
                {
                    pixels[y * Size + x] = Color.clear;
                    continue;
                }

                float outerAA = SmoothEdge(0.94f, r, 0.025f);
                Color col = darkBg;

                if (r > 0.83f)
                {
                    float highlight = 0.85f + 0.25f * ny;
                    col = ringColor * highlight;
                    if (r < 0.86f) col = Color.Lerp(Color.black, col, (r - 0.83f) / 0.03f);
                }
                else
                {
                    float glowT = Mathf.Clamp01(1f - r / 0.72f);
                    col = Color.Lerp(darkBg, innerGlowColor, glowT * glowT);
                    // 얇은 점선 테두리
                    if (r > 0.76f && r < 0.78f)
                    {
                        float ang = Mathf.Atan2(ny, nx);
                        if (Mathf.Sin(ang * 24f) > 0.1f)
                            col = Color.Lerp(col, ringColor, 0.32f);
                    }
                    var (emCol, emA) = emblemFunc(nx / 0.76f, ny / 0.76f);
                    if (emA > 0f)
                        col = Color.Lerp(col, emCol, Mathf.Clamp01(emA));
                }

                col.a = outerAA;
                pixels[y * Size + x] = col;
            }
        }

        tex.SetPixels(pixels);
        tex.Apply(false);
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    private static float Hypot(float x, float y)
    {
        return Mathf.Sqrt(x * x + y * y);
    }

    private static float SmoothEdge(float edge, float val, float feather = 0.03f)
    {
        return Mathf.Clamp01((edge - val) / Mathf.Max(0.001f, feather));
    }

    private static float DistToSegment(float px, float py, float ax, float ay, float bx, float by)
    {
        float pax = px - ax, pay = py - ay;
        float bax = bx - ax, bay = by - ay;
        float denom = bax * bax + bay * bay;
        float h = denom > 0.00001f ? Mathf.Clamp01((pax * bax + pay * bay) / denom) : 0f;
        float dx = pax - bax * h;
        float dy = pay - bay * h;
        return Mathf.Sqrt(dx * dx + dy * dy);
    }

    private static void CreateWorldPlatformMat(
        string path,
        Shader shader,
        string topTexPath,
        string sideTexPath,
        float topTile,
        float sideTile,
        Color shadowColor,
        Color rimColor)
    {
        var mat = CreateOrLoadMaterial(path, shader);
        var topTex = AssetDatabase.LoadAssetAtPath<Texture2D>(topTexPath);
        var sideTex = AssetDatabase.LoadAssetAtPath<Texture2D>(sideTexPath);
        if (topTex != null && mat.HasProperty("_TopTex")) mat.SetTexture("_TopTex", topTex);
        if (sideTex != null && mat.HasProperty("_SideTex")) mat.SetTexture("_SideTex", sideTex);
        if (mat.HasProperty("_TopTile")) mat.SetFloat("_TopTile", topTile);
        if (mat.HasProperty("_SideTile")) mat.SetFloat("_SideTile", sideTile);
        if (mat.HasProperty("_Tint")) mat.SetColor("_Tint", Color.white);
        if (mat.HasProperty("_ShadowColor")) mat.SetColor("_ShadowColor", shadowColor);
        if (mat.HasProperty("_RimColor")) mat.SetColor("_RimColor", rimColor);
        if (mat.HasProperty("_RimPower")) mat.SetFloat("_RimPower", 3.2f);
        if (mat.HasProperty("_ShadowThreshold")) mat.SetFloat("_ShadowThreshold", 0.45f);
        if (mat.HasProperty("_ShadowSoftness")) mat.SetFloat("_ShadowSoftness", 0.06f);
        if (mat.HasProperty("_AmbientStrength")) mat.SetFloat("_AmbientStrength", 0.68f);
        mat.enableInstancing = true;
        EditorUtility.SetDirty(mat);
    }

    private static void BuildForestPrefabs(Dictionary<string, Material> palette)
    {
        var dioramaSet = new HashSet<string>(DioramaModelNames);
        foreach (string modelName in CuratedPrefabModels)
        {
            string fbxPath = KenneyModelsDir + modelName + ".fbx";
            var sourceFbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (sourceFbx == null)
            {
                Debug.LogWarning("[ForestAssetSetupUtility] FBX 없음: " + fbxPath);
                continue;
            }

            CreatePrefabVariant(sourceFbx, PrefabOutputDir + "PF_Forest_" + modelName + ".prefab", palette, addCollider: NeedsSolidCollider(modelName));
            if (dioramaSet.Contains(modelName))
            {
                CreatePrefabVariant(sourceFbx, DioramaPrefabDir + modelName + ".prefab", palette, addCollider: false);
            }
        }
    }

    private static void CreatePrefabVariant(
        GameObject sourceFbx,
        string outputPrefabPath,
        Dictionary<string, Material> palette,
        bool addCollider)
    {
        var temp = (GameObject)PrefabUtility.InstantiatePrefab(sourceFbx);
        try
        {
            PrefabUtility.UnpackPrefabInstance(temp, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            foreach (var col in temp.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(col);

            foreach (var mr in temp.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mats = mr.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string cleanKey = mats[i].name.Replace(" (Instance)", "").Trim();
                    if (palette.TryGetValue(cleanKey, out var mapped) && mapped != null)
                    {
                        mats[i] = mapped;
                        changed = true;
                    }
                }
                if (changed) mr.sharedMaterials = mats;
            }

            if (addCollider)
            {
                Bounds bounds = ComputeLocalBounds(temp);
                var box = temp.AddComponent<BoxCollider>();
                box.center = bounds.center;
                box.size = new Vector3(
                    Mathf.Max(0.15f, bounds.size.x),
                    Mathf.Max(0.15f, bounds.size.y),
                    Mathf.Max(0.15f, bounds.size.z));
            }

            PrefabUtility.SaveAsPrefabAsset(temp, outputPrefabPath);
        }
        finally
        {
            Object.DestroyImmediate(temp);
        }
    }

    private static Bounds ComputeLocalBounds(GameObject root)
    {
        var filters = root.GetComponentsInChildren<MeshFilter>(true);
        Bounds b = new Bounds(Vector3.zero, Vector3.one * 0.5f);
        bool initialized = false;
        Matrix4x4 invRoot = root.transform.worldToLocalMatrix;

        foreach (var mf in filters)
        {
            if (mf.sharedMesh == null) continue;
            Bounds mb = mf.sharedMesh.bounds;
            Matrix4x4 m = invRoot * mf.transform.localToWorldMatrix;
            for (int ix = -1; ix <= 1; ix += 2)
            for (int iy = -1; iy <= 1; iy += 2)
            for (int iz = -1; iz <= 1; iz += 2)
            {
                Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3(ix, iy, iz));
                Vector3 localCorner = m.MultiplyPoint3x4(corner);
                if (!initialized)
                {
                    b = new Bounds(localCorner, Vector3.zero);
                    initialized = true;
                }
                else
                {
                    b.Encapsulate(localCorner);
                }
            }
        }
        return b;
    }

    private static bool NeedsSolidCollider(string modelName)
    {
        return modelName.StartsWith("cliff_")
            || modelName.StartsWith("rock_large")
            || modelName.StartsWith("rock_tall")
            || modelName.StartsWith("stone_large")
            || modelName.StartsWith("stone_tall")
            || modelName.StartsWith("bridge_")
            || modelName.StartsWith("platform_")
            || modelName.StartsWith("statue_")
            || modelName.StartsWith("log_")
            || modelName.StartsWith("stump_");
    }

    private static Material CreateOrLoadMaterial(string path, Shader shader)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null)
        {
            if (shader != null && existing.shader != shader) existing.shader = shader;
            existing.enableInstancing = true;
            return existing;
        }
        var mat = new Material(shader);
        mat.enableInstancing = true;
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    private static void WriteTexture(string path, int size, System.Func<float, float, Color> pixelFunc)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: true);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Bilinear;
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            float v = (y + 0.5f) / size;
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size;
                pixels[y * size + x] = pixelFunc(u, v);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply(true);
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    private static float FractalNoise(float x, float y, int octaves)
    {
        float sum = 0f, amp = 0.5f, norm = 0f;
        for (int i = 0; i < octaves; i++)
        {
            sum += Mathf.PerlinNoise(x, y) * amp;
            norm += amp;
            x *= 2.03f;
            y *= 2.03f;
            amp *= 0.5f;
        }
        return sum / Mathf.Max(0.0001f, norm);
    }

    private static float Hash2(int x, int y)
    {
        int n = x * 374761393 + y * 668265263;
        n = (n ^ (n >> 13)) * 1274126177;
        return ((n ^ (n >> 16)) & 0x7fffffff) / (float)0x7fffffff;
    }
}
#endif
