// ============================================================================
// İZ · IZSetup.cs
// Mekanik: Editör aracı: Giriş ve Oyun sahnelerini oluşturur, Build Settings'e ekler, intro
//          sırasını kurar.
// Neden:   Sahne iskeletini elle kurmamak için.
// ============================================================================

using System.Collections.Generic;
using IZ;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// İZ sahne kurucu. Unity'nin üst menüsünde "İZ" altında çalışır.
///   İZ > 1. Sahneleri Kur      : Giriş ve Oyun sahnelerini oluşturur, Build Settings'e ekler.
///   İZ > 2. Introyu Kur       : Giriş sahnesine VARKHUN logosu → tanıtım filmi → İZ yazısı sırasını ekler.
///   İZ > Giriş Sahnesini Aç / Oyun Sahnesini Aç
/// Eski BLIND STEP dosyalarına (Assets/TrapEscape, SampleScene) dokunmaz.
/// Sahne zaten varsa üzerine yazmadan önce sorar; elle yaptığın değişiklikler habersiz silinmez.
/// </summary>
/// <summary>"Hepsini Kur" çalışırken ara pencereleri kapatır ve ne yapıldığını toplar.</summary>
public static class IZBatch
{
    public static bool Active;
    public static bool Overwrite;
    public static readonly List<string> Log = new List<string>();
}

public static class IZSetup
{
    const string Root = "Assets/IZ";
    const string ScenesFolder = Root + "/Scenes";
    const string MaterialsFolder = Root + "/Materials";
    const string RoomMaterialsFolder = MaterialsFolder + "/Room";
    const string SettingsFolder = Root + "/Settings";

    const string MenuScenePath = ScenesFolder + "/IZ_Giris.unity";
    const string GameScenePath = ScenesFolder + "/IZ_Oyun.unity";
    const string ProfilePath = SettingsFolder + "/IZ_GorselProfil.asset";
    const string RoomModelPath = "Assets/TrapRoom.fbx";
    const float RoomScale = 1.28f; // BLIND STEP ile aynı oda ölçeği

    [MenuItem("İZ/1. Sahneleri Kur", priority = 21)]
    public static void BuildScenes()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("İZ", "Önce Play modundan çık.", "Tamam");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        GameObject roomModel = AssetDatabase.LoadAssetAtPath<GameObject>(RoomModelPath);
        if (roomModel == null)
        {
            EditorUtility.DisplayDialog("İZ", $"Oda modeli bulunamadı: {RoomModelPath}", "Tamam");
            return;
        }

        EnsureFolders();
        VolumeProfile profile = EnsureProfile();

        List<string> built = new List<string>();
        IZBatch.Log.Add("");
        if (ConfirmOverwrite(MenuScenePath) && BuildMenuScene(roomModel, profile)) built.Add("Giriş");
        if (ConfirmOverwrite(GameScenePath) && BuildGameScene(roomModel, profile)) built.Add("Oyun");

        UpdateBuildSettings();
        AssetDatabase.SaveAssets();

        IZBatch.Log[IZBatch.Log.Count - 1] = built.Count > 0 ? "Sahneler kuruldu: " + string.Join(", ", built) : "Sahneler zaten vardı, dokunulmadı.";
        if (IZBatch.Active) return;
        if (built.Count == 0)
        {
            EditorUtility.DisplayDialog("İZ", "Hiçbir sahne değişmedi.", "Tamam");
            return;
        }

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(GameScenePath) != null) EditorSceneManager.OpenScene(GameScenePath);
        EditorUtility.DisplayDialog("İZ kurulumu tamam",
            "Kurulan sahneler: " + string.Join(", ", built) + "\n\n" +
            "• Assets/IZ/Scenes içinde IZ_Giris ve IZ_Oyun var.\n" +
            "• Oyun sahnesi açık. Hierarchy'de \"IZ Noktalar\" altındaki BAŞLANGIÇ, ÇIKIŞ ve KART A/B/C nesnelerini " +
            "sürükleyerek yerlerini ayarlayabilirsin.\n" +
            "• Build Settings sırası: IZ_Giris, IZ_Oyun, sonra eski SampleScene.", "Tamam");
    }

    // ───────────────────────── İNTRO ─────────────────────────
    const string IntroFolder = Root + "/Intro";
    const string LogoClipPath = IntroFolder + "/VARKHUN_Logo.mp4";
    const string IntroClipPath = IntroFolder + "/IZ_Intro.mp4";
    const string TitleFontPath = Root + "/Fonts/Poppins-SemiBold.ttf";
    const string BodyFontPath = Root + "/Fonts/Poppins-Medium.ttf";

    [MenuItem("İZ/2. Introyu Kur", priority = 22)]
    public static void BuildIntro()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("İZ", "Önce Play modundan çık.", "Tamam");
            return;
        }
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MenuScenePath) == null)
        {
            EditorUtility.DisplayDialog("İZ", "Giriş sahnesi yok. Önce \"İZ > 1. Sahneleri Kur\" menüsünü çalıştır.", "Tamam");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        Scene scene = EditorSceneManager.OpenScene(MenuScenePath);
        if (IZBatch.Active && !IZBatch.Overwrite && GameObject.Find("IZ Intro") != null)
        {
            IZBatch.Log.Add("Intro zaten vardı, dokunulmadı.");
            return;
        }
        foreach (string old in new[] { "IZ Intro", "IZ Intro Canvas" })
        {
            GameObject existing = GameObject.Find(old);
            if (existing != null) Object.DestroyImmediate(existing);
        }

        VideoClip logo = AssetDatabase.LoadAssetAtPath<VideoClip>(LogoClipPath);
        VideoClip film = AssetDatabase.LoadAssetAtPath<VideoClip>(IntroClipPath);
        Font titleFont = AssetDatabase.LoadAssetAtPath<Font>(TitleFontPath);
        Font bodyFont = AssetDatabase.LoadAssetAtPath<Font>(BodyFontPath);
        Font fallback = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (titleFont == null) titleFont = fallback;
        if (bodyFont == null) bodyFont = fallback;

        // Arayüz: siyah perde, İZ yazısı, "geçmek için" ipucu
        GameObject canvasObject = new GameObject("IZ Intro Canvas", typeof(Canvas), typeof(CanvasScaler));
        canvasObject.layer = 5;
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        RectTransform blackRect = UiRect("Siyah Perde", canvasObject.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        Image black = blackRect.gameObject.AddComponent<Image>();
        black.color = Color.black;
        black.raycastTarget = false;
        CanvasGroup blackout = blackRect.gameObject.AddComponent<CanvasGroup>();
        blackout.blocksRaycasts = false;

        RectTransform titleRoot = UiRect("Başlık", canvasObject.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        CanvasGroup titleGroup = titleRoot.gameObject.AddComponent<CanvasGroup>();
        titleGroup.alpha = 0f;
        titleGroup.blocksRaycasts = false;
        Text title = UiText("İZ", titleRoot, titleFont, "İZ", 260, new Color(0.91f, 0.95f, 0.93f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, 70f), new Vector2(900f, 320f));
        RectTransform accentRect = UiRect("Çizgi", titleRoot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -95f), new Vector2(170f, 5f));
        Image accent = accentRect.gameObject.AddComponent<Image>();
        accent.color = new Color(0.24f, 0.83f, 0.75f, 1f);
        accent.raycastTarget = false;
        Text tagline = UiText("Alt Yazı", titleRoot, bodyFont, "Her adım bir iz bırakır.", 34, new Color(0.78f, 0.85f, 0.86f),
            new Vector2(0.5f, 0.5f), new Vector2(0f, -150f), new Vector2(1000f, 60f));

        Text hint = UiText("Geç İpucu", canvasObject.transform, bodyFont, "Geçmek için bir tuşa bas   ·   Esc: hepsini atla", 20,
            new Color(0.8f, 0.86f, 0.87f, 0f), new Vector2(1f, 0f), new Vector2(-60f, 46f), new Vector2(800f, 40f));
        hint.alignment = TextAnchor.MiddleRight;
        hint.rectTransform.pivot = new Vector2(1f, 0f);

        GameObject introObject = new GameObject("IZ Intro");
        IZIntro intro = introObject.AddComponent<IZIntro>();
        intro.logoClip = logo;
        intro.introClip = film;
        intro.targetCamera = Camera.main;
        intro.blackout = blackout;
        intro.titleGroup = titleGroup;
        intro.titleText = title;
        intro.titleAccent = accent;
        intro.taglineText = tagline;
        intro.skipHint = hint;

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = introObject;

        string missing = "";
        if (logo == null) missing += $"\n• {LogoClipPath} bulunamadı";
        if (film == null) missing += $"\n• {IntroClipPath} bulunamadı";
        IZBatch.Log.Add("Intro kuruldu." + (missing.Length > 0 ? " Eksik video var:" + missing : ""));
        if (IZBatch.Active) return;
        EditorUtility.DisplayDialog("İZ intro kuruldu",
            "Giriş sahnesine eklendi: VARKHUN logosu → İZ tanıtım filmi → İZ yazısı.\n\n" +
            "Play'e basınca başlar. Bir tuş videoyu geçer, Esc hepsini atlar." +
            (missing.Length > 0 ? "\n\nEksik:" + missing : ""), "Tamam");
    }

    static RectTransform UiRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        RectTransform rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    static Text UiText(string name, Transform parent, Font font, string content, int size, Color color,
        Vector2 anchor, Vector2 position, Vector2 boxSize)
    {
        RectTransform rect = UiRect(name, parent, anchor, anchor, position, boxSize);
        Text text = rect.gameObject.AddComponent<Text>();
        text.font = font;
        text.text = content;
        text.fontSize = size;
        text.color = color;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        return text;
    }

    [MenuItem("İZ/Giriş Sahnesini Aç", priority = 41)]
    static void OpenMenuScene() => OpenScene(MenuScenePath);

    [MenuItem("İZ/Oyun Sahnesini Aç", priority = 42)]
    static void OpenGameScene() => OpenScene(GameScenePath);

    static void OpenScene(string path)
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null)
        {
            EditorUtility.DisplayDialog("İZ", "Sahne henüz yok. Önce \"İZ > 1. Sahneleri Kur\" menüsünü çalıştır.", "Tamam");
            return;
        }
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) EditorSceneManager.OpenScene(path);
    }

    // ───────────────────────── SAHNELER ─────────────────────────
    static bool BuildMenuScene(GameObject roomModel, VolumeProfile profile)
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        GameObject room = CreateRoom(roomModel, false);
        RoomInfo info = Measure(room);

        CreateLighting(info);
        Camera camera = CreateCamera(info);
        // Giriş ekranında kamera odaya yukarıdan, hafif açıyla bakar (menü arka planı).
        Vector3 center = new Vector3(info.bounds.center.x, info.floorY, info.bounds.center.z);
        camera.transform.position = center + new Vector3(0f, info.bounds.size.z * 0.82f, -info.bounds.size.z * 0.34f);
        camera.transform.LookAt(center + Vector3.up * 0.4f);

        CreateVolume(profile);
        CreateEventSystem();
        CreateRoomInfo(room, info, false);

        return EditorSceneManager.SaveScene(scene, MenuScenePath);
    }

    static bool BuildGameScene(GameObject roomModel, VolumeProfile profile)
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        GameObject room = CreateRoom(roomModel, true);
        RoomInfo info = Measure(room);

        CreateLighting(info);
        Camera camera = CreateCamera(info);
        // Gözetmen görüşü: BLIND STEP'teki tuzak kurma kamerasıyla aynı açı.
        Vector3 cameraPosition = new Vector3(info.bounds.center.x, info.floorY + info.bounds.size.z * 0.9f,
            info.bounds.center.z - info.bounds.size.z * 0.29f);
        camera.transform.SetPositionAndRotation(cameraPosition,
            Quaternion.LookRotation(new Vector3(info.bounds.center.x, info.floorY + 0.8f, info.bounds.center.z) - cameraPosition));

        CreateVolume(profile);
        CreateEventSystem();
        CreateRoomInfo(room, info, true);

        return EditorSceneManager.SaveScene(scene, GameScenePath);
    }

    // ───────────────────────── ODA ─────────────────────────
    struct RoomInfo
    {
        public Bounds bounds;
        public float floorY;
    }

    static GameObject CreateRoom(GameObject roomModel, bool withColliders)
    {
        GameObject room = (GameObject)PrefabUtility.InstantiatePrefab(roomModel);
        room.name = "TrapRoom";
        room.transform.position = Vector3.zero;
        room.transform.localScale = Vector3.one * RoomScale;

        Renderer[] renderers = room.GetComponentsInChildren<Renderer>(true);
        FixMaterials(renderers);

        foreach (Renderer item in renderers)
        {
            // Modelin içinde gelen hazır tuzak parçalarını gizle; tuzakları oyun kendisi kuracak.
            if (IsBuiltInTrap(item.name))
            {
                item.enabled = false;
                Collider oldCollider = item.GetComponent<Collider>();
                if (oldCollider != null) oldCollider.enabled = false;
                continue;
            }
            if (!withColliders) continue;
            MeshFilter filter = item.GetComponent<MeshFilter>();
            if (filter != null && filter.sharedMesh != null && item.GetComponent<Collider>() == null)
                item.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
        }
        return room;
    }

    static RoomInfo Measure(GameObject room)
    {
        List<Renderer> visible = new List<Renderer>();
        foreach (Renderer r in room.GetComponentsInChildren<Renderer>(true))
            if (r.enabled) visible.Add(r);

        Bounds bounds = visible.Count > 0 ? visible[0].bounds : new Bounds(Vector3.zero, new Vector3(10f, 3f, 10f));
        foreach (Renderer r in visible) bounds.Encapsulate(r.bounds);

        float floorY = bounds.min.y;
        foreach (Renderer r in visible)
            if (r.name.ToLowerInvariant().Contains("floor")) { floorY = r.bounds.max.y; break; }

        return new RoomInfo { bounds = bounds, floorY = floorY };
    }

    static void CreateRoomInfo(GameObject room, RoomInfo info, bool withPoints)
    {
        IZRoom roomData = room.AddComponent<IZRoom>();
        roomData.bounds = info.bounds;
        roomData.floorY = info.floorY;
        if (!withPoints) return;

        Bounds b = info.bounds;
        float y = info.floorY;
        GameObject pointsRoot = new GameObject("IZ Noktalar");

        roomData.spawnPoint = CreatePoint(pointsRoot.transform, "BAŞLANGIÇ", new Vector3(b.center.x, y, b.min.z + 1.1f));
        roomData.exitPoint = CreatePoint(pointsRoot.transform, "ÇIKIŞ", new Vector3(b.center.x, y, b.max.z - 0.65f));

        // Üç kart istasyonu üçgen dizilir: iki yanda birer, uzakta bir tane.
        // Böylece "hangi ikisini alayım" sorusunun üç farklı rotası olur.
        roomData.cardStations = new[]
        {
            CreatePoint(pointsRoot.transform, "KART A", new Vector3(b.min.x + b.size.x * 0.22f, y, b.center.z - b.size.z * 0.08f)),
            CreatePoint(pointsRoot.transform, "KART B", new Vector3(b.max.x - b.size.x * 0.22f, y, b.center.z - b.size.z * 0.08f)),
            CreatePoint(pointsRoot.transform, "KART C", new Vector3(b.center.x, y, b.center.z + b.size.z * 0.18f)),
        };
    }

    static Transform CreatePoint(Transform parent, string name, Vector3 position)
    {
        GameObject point = new GameObject(name);
        point.transform.SetParent(parent, false);
        point.transform.position = position;
        return point.transform;
    }

    static bool IsBuiltInTrap(string objectName)
    {
        string lower = objectName.ToLowerInvariant();
        return lower.StartsWith("trap ") || lower.Contains("pressure plate") || lower.Contains("spike tip")
            || lower.Contains("tripwire") || lower.Contains("hanging blade");
    }

    /// <summary>URP olmayan (pembe görünen) materyalleri URP/Lit kopyalarıyla değiştirir.</summary>
    static void FixMaterials(Renderer[] renderers)
    {
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null) return;
        Dictionary<Material, Material> converted = new Dictionary<Material, Material>();

        foreach (Renderer renderer in renderers)
        {
            Material[] current = renderer.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < current.Length; i++)
            {
                Material source = current[i];
                if (source == null || source.shader == urpLit || source.shader.name.StartsWith("Universal Render Pipeline")) continue;

                if (!converted.TryGetValue(source, out Material copy))
                {
                    string path = $"{RoomMaterialsFolder}/{Safe(source.name)}.mat";
                    copy = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (copy == null)
                    {
                        copy = new Material(urpLit) { name = Safe(source.name) };
                        Color baseColor = source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor")
                            : source.HasProperty("_Color") ? source.GetColor("_Color") : Color.white;
                        copy.SetColor("_BaseColor", baseColor);
                        Texture baseMap = source.HasProperty("_BaseMap") ? source.GetTexture("_BaseMap")
                            : source.HasProperty("_MainTex") ? source.GetTexture("_MainTex") : null;
                        if (baseMap != null) copy.SetTexture("_BaseMap", baseMap);
                        if (source.HasProperty("_Glossiness")) copy.SetFloat("_Smoothness", source.GetFloat("_Glossiness"));
                        Texture normal = source.HasProperty("_BumpMap") ? source.GetTexture("_BumpMap") : null;
                        if (normal != null) { copy.SetTexture("_BumpMap", normal); copy.EnableKeyword("_NORMALMAP"); }
                        AssetDatabase.CreateAsset(copy, path);
                    }
                    converted[source] = copy;
                }
                current[i] = copy;
                changed = true;
            }
            if (changed) renderer.sharedMaterials = current;
        }
    }

    static string Safe(string name)
    {
        foreach (char c in System.IO.Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
        return name;
    }

    // ───────────────────────── IŞIK, KAMERA, EFEKT ─────────────────────────
    static void CreateLighting(RoomInfo info)
    {
        GameObject sun = new GameObject("Directional Light");
        Light sunLight = sun.AddComponent<Light>();
        sunLight.type = LightType.Directional;
        sunLight.color = new Color(0.78f, 0.86f, 1f);
        sunLight.intensity = 0.55f;
        sunLight.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.Euler(55f, -30f, 0f);

        GameObject lightsRoot = new GameObject("Oda Işıkları");
        Bounds b = info.bounds;
        float range = Mathf.Max(b.size.x, b.size.z) * 0.72f;
        AddPointLight(lightsRoot.transform, "Sıcak Tavan Işığı",
            new Vector3(b.center.x - b.size.x * 0.28f, info.floorY + 2.7f, b.center.z), new Color(1f, 0.64f, 0.34f), 4f, range);
        AddPointLight(lightsRoot.transform, "Soğuk Tavan Işığı",
            new Vector3(b.center.x + b.size.x * 0.28f, info.floorY + 2.7f, b.center.z), new Color(0.36f, 0.72f, 1f), 3f, range);

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.10f, 0.13f, 0.16f);
    }

    static void AddPointLight(Transform parent, string name, Vector3 position, Color color, float intensity, float range)
    {
        GameObject lightObject = new GameObject(name);
        lightObject.transform.SetParent(parent, false);
        lightObject.transform.position = position;
        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        light.shadows = LightShadows.None;
    }

    static Camera CreateCamera(RoomInfo info)
    {
        GameObject cameraObject = new GameObject("Main Camera");
        cameraObject.tag = "MainCamera";
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.012f, 0.022f, 0.03f, 1f);
        camera.fieldOfView = 50f;
        camera.nearClipPlane = 0.05f;
        camera.farClipPlane = 200f;
        cameraObject.AddComponent<AudioListener>();
        UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        return camera;
    }

    static void CreateVolume(VolumeProfile profile)
    {
        GameObject volumeObject = new GameObject("Görsel Efektler (Volume)");
        Volume volume = volumeObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 1f;
        volume.sharedProfile = profile;
    }

    static void CreateEventSystem()
    {
        GameObject eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        eventSystem.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
    }

    /// <summary>Kayıt kamerası havası: kenar karartma, hafif parlama, film greni.</summary>
    static VolumeProfile EnsureProfile()
    {
        VolumeProfile existing = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
        if (existing != null) return existing;

        VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, ProfilePath);

        Vignette vignette = profile.Add<Vignette>();
        vignette.intensity.Override(0.4f);
        vignette.smoothness.Override(0.45f);

        Bloom bloom = profile.Add<Bloom>();
        bloom.threshold.Override(0.95f);
        bloom.intensity.Override(0.6f);

        ColorAdjustments color = profile.Add<ColorAdjustments>();
        color.contrast.Override(16f);
        color.saturation.Override(-8f);

        FilmGrain grain = profile.Add<FilmGrain>();
        grain.type.Override(FilmGrainLookup.Thin1);
        grain.intensity.Override(0.22f);

        foreach (VolumeComponent component in profile.components)
        {
            component.name = component.GetType().Name;
            AssetDatabase.AddObjectToAsset(component, profile);
        }
        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        return profile;
    }

    // ───────────────────────── GENEL ─────────────────────────
    static void EnsureFolders()
    {
        CreateFolder("Assets", "IZ");
        CreateFolder(Root, "Scenes");
        CreateFolder(Root, "Materials");
        CreateFolder(MaterialsFolder, "Room");
        CreateFolder(Root, "Settings");
    }

    static void CreateFolder(string parent, string name)
    {
        if (!AssetDatabase.IsValidFolder($"{parent}/{name}")) AssetDatabase.CreateFolder(parent, name);
    }

    static bool ConfirmOverwrite(string path)
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) return true;
        if (IZBatch.Active) return IZBatch.Overwrite;
        return EditorUtility.DisplayDialog("İZ",
            $"{System.IO.Path.GetFileNameWithoutExtension(path)} sahnesi zaten var.\n\n" +
            "Baştan kurulsun mu? Bu sahnede elle yaptığın değişiklikler silinir.",
            "Baştan kur", "Dokunma");
    }

    static void UpdateBuildSettings()
    {
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        scenes.RemoveAll(s => s.path == MenuScenePath || s.path == GameScenePath);
        int insert = 0;
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MenuScenePath) != null)
            scenes.Insert(insert++, new EditorBuildSettingsScene(MenuScenePath, true));
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(GameScenePath) != null)
            scenes.Insert(insert, new EditorBuildSettingsScene(GameScenePath, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }
}
