using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds the cartoon lava splash effect (textures, materials, prefab) under Assets/5_Renew.
/// Menu: Tools/TraitFall/Build Lava Splash FX
/// </summary>
public static class TraitFallLavaSplashBuilder
{
    const string Root = "Assets/5_Renew";
    const string TexDir = Root + "/Textures/FX";
    const string MatDir = Root + "/Materials/FX";
    const string PrefabPath = Root + "/Prefabs/PF_R_LavaSplash.prefab";

    [MenuItem("Tools/TraitFall/Build Lava Splash FX")]
    public static void Build()
    {
        EnsureFolder(Root + "/Textures", "FX");
        EnsureFolder(Root + "/Materials", "FX");

        var disc = MakeTexture("T_R_FX_Disc", DiscPixel);
        var ring = MakeTexture("T_R_FX_Ring", RingPixel);
        var puff = MakeTexture("T_R_FX_Puff", PuffPixel);

        var mDisc = MakeMaterial("M_R_FX_Disc", disc, false);
        var mRing = MakeMaterial("M_R_FX_Ring", ring, false);
        var mPuff = MakeMaterial("M_R_FX_Puff", puff, false);
        var mEmber = MakeMaterial("M_R_FX_Ember", disc, true);

        var root = new GameObject("PF_R_LavaSplash");

        // 1) Droplets thrown up (cartoon blobs with dark outline)
        var drops = AddSystem(root, "Droplets", mDisc);
        {
            var main = drops.main;
            main.duration = 1f; main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.45f);
            main.gravityModifier = 2.2f;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.97f, 0.6f), new Color(1f, 0.75f, 0.2f));
            main.maxParticles = 60;
            var em = drops.emission; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 28), new ParticleSystem.Burst(0.08f, 10) });
            var sh = drops.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 28f; sh.radius = 0.35f;
            sh.rotation = new Vector3(-90f, 0, 0);
            var col = drops.colorOverLifetime; col.enabled = true;
            col.color = Grad(new[] { (new Color(1f, 1f, 0.75f), 0f), (new Color(1f, 0.7f, 0.2f), 0.5f), (new Color(0.6f, 0.1f, 0.04f), 1f) },
                             new[] { (1f, 0f), (1f, 0.8f), (0f, 1f) });
            var sz = drops.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, 1, 1, 0.35f));
        }

        // 2) Big molten blobs rising slowly (lava "plop")
        var blobs = AddSystem(root, "Blobs", mDisc);
        {
            var main = blobs.main;
            main.duration = 1f; main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.6f, 1.0f);
            main.gravityModifier = 1.6f;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.1f), new Color(1f, 0.35f, 0.05f));
            var em = blobs.emission; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 5) });
            var sh = blobs.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 12f; sh.radius = 0.2f; sh.rotation = new Vector3(-90f, 0, 0);
            var col = blobs.colorOverLifetime; col.enabled = true;
            col.color = Grad(new[] { (new Color(1f, 0.75f, 0.25f), 0f), (new Color(0.75f, 0.15f, 0.05f), 1f) }, new[] { (1f, 0f), (1f, 0.75f), (0f, 1f) });
            var sz = blobs.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.4f), new Keyframe(0.25f, 1f), new Keyframe(1, 0.2f)));
        }

        // 3) Shock ring on the lava surface (flat, expanding)
        var ringPs = AddSystem(root, "Ring", mRing);
        {
            var main = ringPs.main;
            main.duration = 1f; main.loop = false;
            main.startLifetime = 0.55f; main.startSpeed = 0f; main.startSize = 1.2f;
            main.startColor = new Color(1f, 0.8f, 0.35f);
            var em = ringPs.emission; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 1), new ParticleSystem.Burst(0.12f, 1) });
            var sh = ringPs.shape; sh.enabled = false;
            var sz = ringPs.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0, 0.6f, 1, 3.2f));
            var col = ringPs.colorOverLifetime; col.enabled = true;
            col.color = Grad(new[] { (new Color(1f, 0.85f, 0.4f), 0f), (new Color(1f, 0.4f, 0.1f), 1f) }, new[] { (1f, 0f), (0f, 1f) });
            var r = ringPs.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            ringPs.transform.localPosition = new Vector3(0, 0.03f, 0);
        }

        // 4) Embers (additive sparks)
        var embers = AddSystem(root, "Embers", mEmber);
        {
            var main = embers.main;
            main.duration = 1f; main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
            main.gravityModifier = -0.15f;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.9f, 0.4f), new Color(1f, 0.5f, 0.15f));
            var em = embers.emission; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 22) });
            var sh = embers.shape; sh.shapeType = ParticleSystemShapeType.Hemisphere; sh.radius = 0.4f; sh.rotation = new Vector3(-90f, 0, 0);
            var noise = embers.noise; noise.enabled = true; noise.strength = 0.8f; noise.frequency = 1.5f;
            var col = embers.colorOverLifetime; col.enabled = true;
            col.color = Grad(new[] { (new Color(1f, 0.95f, 0.5f), 0f), (new Color(1f, 0.3f, 0.05f), 1f) }, new[] { (1f, 0f), (1f, 0.6f), (0f, 1f) });
        }

        // 5) Smoke puffs (cartoon, dark grey, rising)
        var smoke = AddSystem(root, "Smoke", mPuff);
        {
            var main = smoke.main;
            main.duration = 1f; main.loop = false;
            main.startDelay = 0.12f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.0f, 1.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.7f, 1.3f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = -0.1f;
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.32f, 0.28f, 0.32f), new Color(0.2f, 0.17f, 0.2f));
            var em = smoke.emission; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 6), new ParticleSystem.Burst(0.2f, 3) });
            var sh = smoke.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 25f; sh.radius = 0.4f; sh.rotation = new Vector3(-90f, 0, 0);
            var sz = smoke.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.5f), new Keyframe(0.3f, 1f), new Keyframe(1, 1.3f)));
            var col = smoke.colorOverLifetime; col.enabled = true;
            col.color = Grad(new[] { (Color.white, 0f), (Color.white, 1f) }, new[] { (0f, 0f), (0.85f, 0.15f), (0.6f, 0.6f), (0f, 1f) });
            var rot = smoke.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);
            smoke.GetComponent<ParticleSystemRenderer>().sortingFudge = 10f;
        }

        // 6) Flash light + auto destroy
        var lightGo = new GameObject("Flash");
        lightGo.transform.SetParent(root.transform, false);
        lightGo.transform.localPosition = new Vector3(0, 0.6f, 0);
        var lt = lightGo.AddComponent<Light>();
        lt.type = LightType.Point; lt.color = new Color(1f, 0.5f, 0.15f); lt.range = 6f; lt.intensity = 6f; lt.shadows = LightShadows.None;

        var ad = root.AddComponent<TraitFallFXAutoDestroy>();
        var so = new SerializedObject(ad);
        so.FindProperty("lifetime").floatValue = 2.6f;
        so.FindProperty("flashLight").objectReferenceValue = lt;
        so.FindProperty("flashDuration").floatValue = 0.45f;
        so.ApplyModifiedPropertiesWithoutUndo();

        root.transform.localScale = Vector3.one * 1.7f;   // particles use Hierarchy scaling
        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Debug.Log("[TraitFall] Lava splash FX built: " + PrefabPath);
    }

    // ---------- helpers ----------
    static ParticleSystem AddSystem(GameObject root, string name, Material mat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root.transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.playOnAwake = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return ps;
    }

    static Gradient Grad((Color c, float t)[] cols, (float a, float t)[] alphas)
    {
        var g = new Gradient();
        var ck = new GradientColorKey[cols.Length];
        for (int i = 0; i < cols.Length; i++) ck[i] = new GradientColorKey(cols[i].c, cols[i].t);
        var ak = new GradientAlphaKey[alphas.Length];
        for (int i = 0; i < alphas.Length; i++) ak[i] = new GradientAlphaKey(alphas[i].a, alphas[i].t);
        g.SetKeys(ck, ak);
        return g;
    }

    static void EnsureFolder(string parent, string name)
    {
        if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
    }

    delegate Color PixelFn(float x, float y); // x,y in -1..1

    static Texture2D MakeTexture(string name, PixelFn fn)
    {
        const int N = 128;
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
        var px = new Color[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
                px[y * N + x] = fn((x + 0.5f) / N * 2f - 1f, (y + 0.5f) / N * 2f - 1f);
        tex.SetPixels(px); tex.Apply();
        string path = TexDir + "/" + name + ".png";
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        ti.textureType = TextureImporterType.Default;
        ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.mipmapEnabled = true;
        ti.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static float Edge(float d, float r, float aa = 0.03f) => Mathf.Clamp01((r - d) / aa); // 1 inside

    // filled blob: white body, dark outline, small top-left highlight
    static Color DiscPixel(float x, float y)
    {
        float d = Mathf.Sqrt(x * x + y * y);
        float a = Edge(d, 0.92f);
        float body = Edge(d, 0.72f);
        Color c = Color.Lerp(new Color(0.28f, 0.05f, 0.03f), Color.white, body);
        float hl = Edge(Mathf.Sqrt((x + 0.3f) * (x + 0.3f) + (y - 0.3f) * (y - 0.3f)), 0.2f);
        c = Color.Lerp(c, new Color(1f, 1f, 0.9f), hl * 0.9f);
        c.a = a;
        return c;
    }

    // thin ring with dark outer edge
    static Color RingPixel(float x, float y)
    {
        float d = Mathf.Sqrt(x * x + y * y);
        float outer = Edge(d, 0.95f), inner = 1f - Edge(d, 0.78f);
        float a = outer * inner;
        Color c = Color.Lerp(new Color(0.35f, 0.07f, 0.03f), Color.white, Edge(d, 0.9f) * (1f - Edge(d, 0.82f)) + 0.0f);
        c.a = a;
        return c;
    }

    // lumpy cartoon smoke puff
    static Color PuffPixel(float x, float y)
    {
        float ang = Mathf.Atan2(y, x);
        float r = 0.78f + 0.1f * Mathf.Sin(ang * 5f) + 0.05f * Mathf.Sin(ang * 9f + 1.3f);
        float d = Mathf.Sqrt(x * x + y * y);
        float a = Edge(d, r);
        float shade = Edge(Mathf.Sqrt((x + 0.15f) * (x + 0.15f) + (y - 0.18f) * (y - 0.18f)), r * 0.75f, 0.05f);
        Color c = Color.Lerp(new Color(0.7f, 0.7f, 0.7f), Color.white, shade);
        c.a = a;
        return c;
    }

    static Material MakeMaterial(string name, Texture2D tex, bool additive)
    {
        string path = MatDir + "/" + name + ".mat";
        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
        else m.shader = shader;
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Surface", 1f);                       // transparent
        m.SetFloat("_Blend", additive ? 2f : 0f);         // 0 alpha, 2 additive
        m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
        return m;
    }
}
