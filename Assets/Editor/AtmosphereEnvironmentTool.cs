using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// 暗色氛围环境一键生成工具。
///
/// 做三件事：
///   1. 暗色天空盒 —— 顶部近黑冷蓝渐变到地平线暗冷灰的渐变天空盒材质，
///      并设为场景天空盒（RenderSettings.skybox）。
///   2. 暗色环境光照 —— 压低环境光、把方向光改成冷白偏蓝，营造「暗暗的」冷调氛围。
///   3. 萤火虫光点 —— 在场景中生成一个漂浮的冷白/冷蓝细小柔和光点粒子系统。
///
/// 用法：菜单栏  GameBridge → 生成暗色氛围环境（天空盒 + 萤火虫）
/// 全部资源会保存到 Assets/Atmosphere/ 目录，可重复点击（幂等，会复用已生成资源）。
/// </summary>
public static class AtmosphereEnvironmentTool
{
    private const string RootFolder = "Assets/Atmosphere";
    private const string SkyboxPath = RootFolder + "/DarkWarmSkybox.mat";
    private const string FireflyPrefabPath = RootFolder + "/Fireflies.prefab";

    private static readonly Color TopColor = new Color(0.01f, 0.012f, 0.03f, 1f);    // 顶部：近黑冷蓝
    private static readonly Color MidColor = new Color(0.025f, 0.03f, 0.045f, 1f);   // 中部：暗冷灰蓝
    private static readonly Color BotColor = new Color(0.05f, 0.06f, 0.08f, 1f);     // 地平线：暗冷灰

    [MenuItem("GameBridge/生成暗色氛围环境（天空盒 + 萤火虫）")]
    public static void CreateAtmosphere()
    {
        EnsureFolder();

        Material skybox = CreateSkyboxMaterial();
        ConfigureSceneLighting(skybox);
        ConfigureSun();
        GameObject fireflies = CreateFireflies();

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = fireflies;

        Debug.Log("[GameBridge] 暗色氛围环境已生成：天空盒 = " + AssetDatabase.GetAssetPath(skybox) +
                  "，萤火虫粒子 = " + AssetDatabase.GetAssetPath(fireflies));
    }

    private static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder(RootFolder))
        {
            string parent = RootFolder.Substring(0, RootFolder.LastIndexOf('/'));
            string leaf = RootFolder.Substring(RootFolder.LastIndexOf('/') + 1);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }

    // ---------------------------------------------------------------------
    // 1. 天空盒材质
    // ---------------------------------------------------------------------
    private static Material CreateSkyboxMaterial()
    {
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(SkyboxPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("GameBridge/DarkGradientSkybox"));
            mat.name = "DarkWarmSkybox";
            AssetDatabase.CreateAsset(mat, SkyboxPath);
        }

        mat.SetColor("_TopColor", TopColor);
        mat.SetColor("_MiddleColor", MidColor);
        mat.SetColor("_BottomColor", BotColor);
        mat.SetFloat("_Exposure", 1.0f);
        mat.SetFloat("_HorizonFade", 0.6f);

        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ---------------------------------------------------------------------
    // 2. 暗色环境光照
    // ---------------------------------------------------------------------
    private static void ConfigureSceneLighting(Material skybox)
    {
        // 天空盒
        RenderSettings.skybox = skybox;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;

        // 环境光压暗，整体偏冷灰蓝黑
        RenderSettings.ambientIntensity = 0.35f;
        RenderSettings.ambientSkyColor = new Color(0.07f, 0.08f, 0.10f, 1f);
        RenderSettings.ambientEquatorColor = new Color(0.05f, 0.055f, 0.07f, 1f);
        RenderSettings.ambientGroundColor = new Color(0.03f, 0.035f, 0.045f, 1f);

        // 柔和暗雾，增加纵深和「暗暗」的氛围
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = 0.01f;
        RenderSettings.fogColor = new Color(0.02f, 0.025f, 0.035f, 1f);
    }

    // ---------------------------------------------------------------------
    // 3. 方向光改为暗暖色
    // ---------------------------------------------------------------------
    private static void ConfigureSun()
    {
        Light sun = FindDirectionalLight();
        if (sun == null)
        {
            Debug.LogWarning("[GameBridge] 场景里没找到 Directional Light，跳过方向光调整。");
            return;
        }

        sun.color = new Color(0.55f, 0.62f, 0.75f, 1f);   // 冷白偏蓝光
        sun.intensity = 0.5f;                             // 压低亮度
        sun.shadows = LightShadows.Soft;
        EditorUtility.SetDirty(sun);
    }

    private static Light FindDirectionalLight()
    {
        foreach (Light l in Object.FindObjectsOfType<Light>())
        {
            if (l.type == LightType.Directional) return l;
        }
        return null;
    }

    // ---------------------------------------------------------------------
    // 4. 萤火虫粒子
    // ---------------------------------------------------------------------
    private static GameObject CreateFireflies()
    {
        // 复用已生成的预制体
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FireflyPrefabPath);
        if (prefab != null)
        {
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            inst.name = "Fireflies";
            return inst;
        }

        GameObject go = new GameObject("Fireflies");
        ParticleSystem ps = go.AddComponent<ParticleSystem>();

        // 主模块
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 12f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.45f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.12f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.75f, 0.85f, 1f, 1f),      // 冷白偏蓝
            new Color(0.5f, 0.7f, 0.95f, 1f));    // 冷蓝
        main.maxParticles = 300;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.loop = true;
        main.playOnAwake = true;

        // 发射器：覆盖场景上方一个较大的球形区域，光点从四周缓缓飘出
        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 30f;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 14f;
        shape.radiusMode = ParticleSystemShapeMultiModeValue.Random;

        // 缓慢漂浮 + 轻微的上下漂移（用 velocity over lifetime 模拟）
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
        vel.y = new ParticleSystem.MinMaxCurve(-0.03f, 0.05f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);

        // 大小随时间脉动，模拟萤火虫忽明忽暗
        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        AnimationCurve sizeCurve = new AnimationCurve(
            new Keyframe(0f, 0.2f),
            new Keyframe(0.5f, 1f),
            new Keyframe(1f, 0.2f));
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

        // 透明度淡入淡出
        var colorOverLife = ps.colorOverLifetime;
        colorOverLife.enabled = true;
        Gradient grad = new Gradient();
        grad.SetKeys(
            new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new GradientAlphaKey[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.9f, 0.2f),
                new GradientAlphaKey(0.6f, 0.6f),
                new GradientAlphaKey(0f, 1f)
            });
        colorOverLife.color = new ParticleSystem.MinMaxGradient(grad);

        // 柔和发光的光点材质（URP Particles/Unlit）
        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.material = CreateFireflyMaterial();

        // 位置：放到场景中心偏上
        go.transform.position = new Vector3(0f, 3f, 0f);

        // 保存为预制体，然后在场景里实例化一份
        PrefabUtility.SaveAsPrefabAsset(go, FireflyPrefabPath);
        GameObject sceneInstance = PrefabUtility.InstantiatePrefab(
            AssetDatabase.LoadAssetAtPath<GameObject>(FireflyPrefabPath)) as GameObject;
        Object.DestroyImmediate(go);
        return sceneInstance;
    }

    private static Material CreateFireflyMaterial()
    {
        const string matPath = RootFolder + "/FireflyGlow.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            mat.name = "FireflyGlow";
            AssetDatabase.CreateAsset(mat, matPath);
        }

        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Surface", 1f);   // transparent
        mat.SetFloat("_Blend", 0f);     // alpha
        mat.SetFloat("_AlphaClip", 0f);
        mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        mat.SetFloat("_ZWrite", 0f);
        mat.renderQueue = 3000;

        EditorUtility.SetDirty(mat);
        return mat;
    }
}
