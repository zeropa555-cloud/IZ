// ============================================================================
// İZ · TrapEscapeSetup.cs
// Mekanik: İlk prototipin kurulum aracı: odayı ve çıkış konsollarını yerleştirir.
// Neden:   Eski sürümü tek tıkla kurmak için.
// ============================================================================

using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

public static class TrapEscapeSetup
{
    const string RoomModelPath = "Assets/TrapRoom.fbx";
    const string CharacterModelPath = "Assets/quaternius_cc0-male-character-1354.glb";
    const string ExitMaterialsPath = "Assets/TrapEscape/Materials";
    const string PortalMaterialPath = ExitMaterialsPath + "/PortalGlow.mat";
    const string FrameMaterialPath = ExitMaterialsPath + "/ExitFrame.mat";
    const string ConsoleMaterialPath = ExitMaterialsPath + "/RelayConsole.mat";

    [MenuItem("Tools/Tuzak Odası/İlk Kurulumu Yap")]
    public static void ConfigureOpenScene()
    {
        if (EditorApplication.isPlaying) return;
        Scene scene = SceneManager.GetActiveScene();
        GameObject room = GameObject.Find("TrapRoom");
        if (room == null)
        {
            EditorUtility.DisplayDialog("Tuzak odası bulunamadı", "Açık sahnede adı TrapRoom olan oda nesnesi bulunamadı. Önce TrapRoom.fbx nesnesini sahneye ekle.", "Tamam");
            return;
        }

        Renderer[] renderers = room.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
        {
            EditorUtility.DisplayDialog("Oda modeli boş", "TrapRoom nesnesinde görünür model bulunamadı.", "Tamam");
            return;
        }

        // Scale the complete imported room as one unit so its furniture and mesh colliders stay aligned.
        Undo.RecordObject(room.transform, "Enlarge trap room");
        room.transform.localScale = Vector3.one * 1.28f;

        EnsureRoomMaterials(renderers);

        Bounds bounds = renderers[0].bounds;
        foreach (Renderer item in renderers) bounds.Encapsulate(item.bounds);
        float floorY = bounds.min.y;
        foreach (Renderer item in renderers)
            if (item.name.ToLowerInvariant().Contains("floor")) { floorY = item.bounds.max.y; break; }

        foreach (Renderer item in renderers)
        {
            if (IsExistingTrap(item.name))
            {
                item.enabled = false;
                Collider oldCollider = item.GetComponent<Collider>();
                if (oldCollider != null) oldCollider.enabled = false;
                continue;
            }
            MeshFilter filter = item.GetComponent<MeshFilter>();
            if (filter != null && filter.sharedMesh != null && item.GetComponent<Collider>() == null)
            {
                MeshCollider meshCollider = item.gameObject.AddComponent<MeshCollider>();
                meshCollider.sharedMesh = filter.sharedMesh;
            }
        }

        AddRoomAtmosphere(bounds, floorY);

        TrapRunnerController runner = Object.FindAnyObjectByType<TrapRunnerController>();
        if (runner == null) runner = CreateRunner(scene, floorY, bounds);
        if (runner == null) return;

        Camera camera = Camera.main;
        if (camera == null)
        {
            GameObject cameraObject = GameObject.Find("Main Camera");
            camera = cameraObject != null ? cameraObject.GetComponent<Camera>() : null;
        }
        if (camera == null)
        {
            GameObject cameraObject = new GameObject("Main Camera");
            camera = cameraObject.AddComponent<Camera>();
            cameraObject.tag = "MainCamera";
        }

        TrapEscapeGame game = Object.FindAnyObjectByType<TrapEscapeGame>();
        if (game == null) game = new GameObject("Trap Escape Game").AddComponent<TrapEscapeGame>();

        Vector3 start = new Vector3(bounds.center.x, floorY + 0.02f, bounds.min.z + 1.1f);
        Vector3 finish = new Vector3(bounds.center.x, floorY + 1f, bounds.max.z - 0.65f);
        runner.SetSpawn(start, Quaternion.identity);
        game.ConfigureScene(room.transform, runner, camera, bounds, floorY, start, finish);
        Undo.RecordObject(camera.transform, "Angle room placement camera");
        Vector3 placementCameraPosition = new Vector3(bounds.center.x, floorY + bounds.size.z * 0.9f, bounds.center.z - bounds.size.z * 0.29f);
        camera.transform.SetPositionAndRotation(placementCameraPosition,
            Quaternion.LookRotation(new Vector3(bounds.center.x, floorY + 0.8f, bounds.center.z) - placementCameraPosition));
        EditorUtility.SetDirty(camera.transform);

        GameObject exit = GameObject.Find("Escape Exit Trigger");
        if (exit == null) exit = new GameObject("Escape Exit Trigger");
        exit.transform.SetPositionAndRotation(finish, Quaternion.identity);
        exit.transform.localScale = Vector3.one;
        BoxCollider exitCollider = exit.GetComponent<BoxCollider>();
        if (exitCollider == null) exitCollider = exit.AddComponent<BoxCollider>();
        exitCollider.size = new Vector3(1.8f, 2f, 1.2f);
        game.ConfigureExit(exit);
        CreateExitPortal(exit.transform);
        TuneSceneColor();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = game.gameObject;
        Debug.Log("Tuzak odası kuruldu. Oyna: oyuncu 2 tuzak kurar, ekran devri yapılır, oyuncu 1 kaçışa başlar.");
        string note = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterModelPath) == null
            ? "Sahneye geçici kapsül karakter eklendi. GLB modeli Unity'de görsel prefab olarak henüz kullanılabilir değil; içe aktardığında Runner Visual yerine ekleyebilirsin."
            : "Karakter modeli sahneye yerleştirildi.";
        EditorUtility.DisplayDialog("Kurulum tamamlandı", note + "\n\nPlay'e bas. İlk ekranda oyuncu 2 tuzakları yerleştirsin; sonra ekranı oyuncu 1'e devredip kaçış turunu başlatın.", "Tamam");
    }

    [MenuItem("Tools/Tuzak Odası/Çıkış Konsollarını Yerleştir")]
    static void AddExitConsolesToOpenScene()
    {
        if (EditorApplication.isPlaying) return;
        GameObject exit = GameObject.Find("Escape Exit Trigger");
        Transform portal = exit != null ? exit.transform.Find("Visible Exit Portal") : null;
        if (portal == null)
        {
            EditorUtility.DisplayDialog("Çıkış bulunamadı", "Önce oda kurulumunu yapıp sahneye görünür çıkışı ekleyin.", "Tamam");
            return;
        }
        Undo.RegisterFullObjectHierarchyUndo(portal.gameObject, "Çıkış konsollarını ekle");
        CreateExitConsoles(portal);
        Scene scene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("Çıkışın yanına kart ilerleme ve kilit durumu konsolları eklendi.");
    }

    static void CreateExitPortal(Transform exit)
    {
        Transform old = exit.Find("Visible Exit Portal");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        GameObject portal = new GameObject("Visible Exit Portal");
        portal.transform.SetParent(exit, false);
        Material glow = GetOrCreateMaterial(PortalMaterialPath, new Color(0.12f, 0.95f, 0.82f), true);
        Material frame = GetOrCreateMaterial(FrameMaterialPath, new Color(1f, 0.62f, 0.2f), true);

        CreatePortalPart(portal.transform, "Left beacon", new Vector3(-0.91f, 0f, 0f), new Vector3(0.16f, 2.15f, 0.16f), frame);
        CreatePortalPart(portal.transform, "Right beacon", new Vector3(0.91f, 0f, 0f), new Vector3(0.16f, 2.15f, 0.16f), frame);
        CreatePortalPart(portal.transform, "Top beam", new Vector3(0f, 1.06f, 0f), new Vector3(1.98f, 0.16f, 0.16f), frame);
        CreatePortalPart(portal.transform, "Threshold", new Vector3(0f, -0.94f, 0f), new Vector3(2.05f, 0.08f, 1.25f), frame);
        CreatePortalPart(portal.transform, "Portal light", new Vector3(0f, 0f, 0.055f), new Vector3(1.55f, 1.82f, 0.035f), glow);
        CreatePortalPart(portal.transform, "Portal center", new Vector3(0f, 0f, 0.085f), new Vector3(0.08f, 1.58f, 0.045f), frame);

        GameObject sign = new GameObject("EXIT sign");
        sign.transform.SetParent(portal.transform, false);
        sign.transform.localPosition = new Vector3(0f, 1.43f, -0.16f);
        sign.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        TextMesh label = sign.AddComponent<TextMesh>();
        label.text = "Ç I K I Ş";
        label.anchor = TextAnchor.MiddleCenter;
        label.alignment = TextAlignment.Center;
        label.fontSize = 64;
        label.characterSize = 0.055f;
        label.color = new Color(1f, 0.82f, 0.42f);
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        GameObject lightObject = new GameObject("Portal glow light");
        lightObject.transform.SetParent(portal.transform, false);
        lightObject.transform.localPosition = new Vector3(0f, 0f, -0.65f);
        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(0.12f, 0.95f, 0.82f);
        light.intensity = 3f;
        light.range = 5f;
        CreateExitConsoles(portal.transform);
    }

    static void CreateExitConsoles(Transform portal)
    {
        Transform old = portal.Find("Exit Relay Consoles");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        GameObject rootObject = new GameObject("Exit Relay Consoles");
        Transform root = rootObject.transform;
        root.SetParent(portal, false);

        Material frame = GetOrCreateMaterial(FrameMaterialPath, new Color(1f, 0.62f, 0.2f), true);
        Material glow = GetOrCreateMaterial(PortalMaterialPath, new Color(0.12f, 0.95f, 0.82f), true);
        Material body = GetOrCreateMaterial(ConsoleMaterialPath, new Color(0.035f, 0.10f, 0.13f), false);
        CreateConsole(root, "Card Relay", new Vector3(-1.62f, -0.30f, -0.48f), false, body, frame, glow);
        CreateConsole(root, "Exit Lock Relay", new Vector3(1.62f, -0.30f, -0.48f), true, body, frame, glow);
    }

    static void CreateConsole(Transform parent, string consoleName, Vector3 position, bool showsLock, Material body, Material frame, Material glow)
    {
        GameObject console = new GameObject(consoleName);
        console.transform.SetParent(parent, false);
        console.transform.localPosition = position;
        CreatePortalPart(console.transform, "Pedestal", new Vector3(0f, -0.40f, 0f), new Vector3(0.60f, 0.12f, 0.42f), frame);
        CreatePortalPart(console.transform, "Housing", new Vector3(0f, 0.03f, 0f), new Vector3(0.54f, 0.78f, 0.30f), body);
        CreatePortalPart(console.transform, "Screen", new Vector3(0f, 0.10f, -0.158f), new Vector3(0.43f, 0.39f, 0.025f), frame);
        GameObject screen = new GameObject("Status Text");
        screen.transform.SetParent(console.transform, false);
        screen.transform.localPosition = new Vector3(0f, 0.10f, -0.177f);
        screen.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        TextMesh label = screen.AddComponent<TextMesh>();
        label.text = showsLock ? "KAPI\nKİLİTLİ" : "KARTLAR\n0 / 3";
        label.anchor = TextAnchor.MiddleCenter;
        label.alignment = TextAlignment.Center;
        label.fontSize = 34;
        label.characterSize = 0.018f;
        label.color = new Color(0.48f, 0.96f, 0.84f);
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        Renderer[] segments = new Renderer[3];
        for (int i = 0; i < segments.Length; i++)
        {
            GameObject segment = CreatePortalPart(console.transform, $"Status Segment {i + 1}", new Vector3((i - 1) * 0.13f, -0.16f, -0.179f), new Vector3(0.075f, 0.045f, 0.018f), glow);
            segments[i] = segment.GetComponent<Renderer>();
            segments[i].enabled = false;
        }
        ExitProgressConsole status = console.AddComponent<ExitProgressConsole>();
        status.Initialize(showsLock, label, segments);
    }

    static Material GetOrCreateMaterial(string path, Color color, bool emissive)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        if (!AssetDatabase.IsValidFolder(ExitMaterialsPath)) AssetDatabase.CreateFolder("Assets/TrapEscape", "Materials");
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        material = new Material(shader) { color = color };
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        if (emissive && material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * 1.8f);
        }
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    static void EnsureRoomMaterials(Renderer[] renderers)
    {
        const string roomMaterialsPath = "Assets/TrapEscape/Materials/Room";
        Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
        if (urpLit == null) return;
        if (!AssetDatabase.IsValidFolder(roomMaterialsPath))
            AssetDatabase.CreateFolder("Assets/TrapEscape/Materials", "Room");

        foreach (Renderer renderer in renderers)
        {
            Material[] current = renderer.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < current.Length; i++)
            {
                Material source = current[i];
                if (source == null || source.shader == urpLit) continue;

                string safeName = string.Concat(renderer.name, "_", source.name)
                    .Replace('/', '_').Replace('\\', '_').Replace(':', '_');
                string path = AssetDatabase.GenerateUniqueAssetPath(roomMaterialsPath + "/" + safeName + ".mat");
                Material converted = new Material(urpLit) { name = safeName };
                Color baseColor = source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor") : source.color;
                converted.SetColor("_BaseColor", baseColor);
                Texture baseMap = source.HasProperty("_BaseMap") ? source.GetTexture("_BaseMap") :
                    source.HasProperty("_MainTex") ? source.GetTexture("_MainTex") : null;
                if (baseMap != null) converted.SetTexture("_BaseMap", baseMap);
                if (source.HasProperty("_Metallic")) converted.SetFloat("_Metallic", source.GetFloat("_Metallic"));
                if (source.HasProperty("_Glossiness")) converted.SetFloat("_Smoothness", source.GetFloat("_Glossiness"));
                Texture normal = source.HasProperty("_BumpMap") ? source.GetTexture("_BumpMap") : null;
                if (normal != null) { converted.SetTexture("_BumpMap", normal); converted.EnableKeyword("_NORMALMAP"); }
                Texture emission = source.HasProperty("_EmissionMap") ? source.GetTexture("_EmissionMap") : null;
                if (emission != null) { converted.SetTexture("_EmissionMap", emission); converted.EnableKeyword("_EMISSION"); }
                if (source.HasProperty("_EmissionColor")) converted.SetColor("_EmissionColor", source.GetColor("_EmissionColor"));
                AssetDatabase.CreateAsset(converted, path);
                current[i] = converted;
                changed = true;
            }
            if (changed) renderer.sharedMaterials = current;
        }
        AssetDatabase.SaveAssets();
    }

    static void AddRoomAtmosphere(Bounds bounds, float floorY)
    {
        const string rootName = "Room Atmosphere Lights";
        GameObject oldRoot = GameObject.Find(rootName);
        if (oldRoot != null) Object.DestroyImmediate(oldRoot);
        GameObject root = new GameObject(rootName);

        float range = Mathf.Max(bounds.size.x, bounds.size.z) * 0.72f;
        AddAccentLight(root.transform, "Warm ceiling light", new Vector3(bounds.center.x - bounds.size.x * 0.28f, floorY + 2.7f, bounds.center.z),
            new Color(1f, 0.64f, 0.34f), 4f, range);
        AddAccentLight(root.transform, "Cool ceiling light", new Vector3(bounds.center.x + bounds.size.x * 0.28f, floorY + 2.7f, bounds.center.z),
            new Color(0.36f, 0.72f, 1f), 3f, range);
    }

    static void AddAccentLight(Transform parent, string lightName, Vector3 position, Color color, float intensity, float range)
    {
        GameObject lightObject = new GameObject(lightName);
        lightObject.transform.SetParent(parent, false);
        lightObject.transform.position = position;
        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        light.shadows = LightShadows.None;
    }

    static void TuneSceneColor()
    {
        VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/SampleSceneProfile.asset");
        if (profile == null) return;
        ColorAdjustments adjustments = null;
        for (int i = profile.components.Count - 1; i >= 0; i--)
        {
            VolumeComponent component = profile.components[i];
            if (component == null)
            {
                profile.components.RemoveAt(i);
                continue;
            }
            if (component is ColorAdjustments colorComponent)
            {
                if (AssetDatabase.Contains(component)) adjustments = colorComponent;
                else
                {
                    profile.components.RemoveAt(i);
                    Object.DestroyImmediate(component);
                }
            }
        }
        if (adjustments == null)
        {
            adjustments = ScriptableObject.CreateInstance<ColorAdjustments>();
            adjustments.name = "Color Adjustments";
            adjustments.hideFlags = HideFlags.HideInHierarchy | HideFlags.HideInInspector;
            AssetDatabase.AddObjectToAsset(adjustments, profile);
            profile.components.Add(adjustments);
        }
        adjustments.active = true;
        adjustments.postExposure.Override(0f);
        adjustments.contrast.Override(16f);
        adjustments.saturation.Override(24f);
        EditorUtility.SetDirty(profile);
        EditorUtility.SetDirty(adjustments);
        AssetDatabase.SaveAssets();
    }

    static GameObject CreatePortalPart(Transform parent, string objectName, Vector3 position, Vector3 scale, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = objectName;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        Collider collider = part.GetComponent<Collider>();
        if (collider != null) Object.DestroyImmediate(collider);
        Renderer renderer = part.GetComponent<Renderer>();
        if (renderer != null) renderer.sharedMaterial = material;
        return part;
    }

    static bool IsExistingTrap(string objectName)
    {
        string lower = objectName.ToLowerInvariant();
        return lower.StartsWith("trap ") || lower.Contains("pressure plate") || lower.Contains("spike tip") || lower.Contains("tripwire") || lower.Contains("hanging blade");
    }

    static TrapRunnerController CreateRunner(Scene scene, float floorY, Bounds roomBounds)
    {
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(CharacterModelPath);
        GameObject root = new GameObject("Runner");
        SceneManager.MoveGameObjectToScene(root, scene);
        root.transform.position = new Vector3(roomBounds.center.x, floorY, roomBounds.min.z + 1.1f);
        if (model != null)
        {
            GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(model, scene);
            visual.name = "Runner Visual";
            visual.transform.SetParent(root.transform, false);
            Bounds modelBounds = GetRendererBounds(visual);
            if (modelBounds.size.y > 0.001f) visual.transform.localScale = Vector3.one * (1.7f / modelBounds.size.y);
            modelBounds = GetRendererBounds(visual);
            visual.transform.position += Vector3.up * (floorY - modelBounds.min.y);
        }
        else
        {
            GameObject visual = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            visual.name = "Runner Visual (replace with character model)";
            visual.transform.SetParent(root.transform, false);
            visual.transform.localPosition = new Vector3(0f, 0.85f, 0f);
            visual.transform.localScale = new Vector3(0.58f, 0.85f, 0.58f);
            Object.DestroyImmediate(visual.GetComponent<Collider>());
        }

        CharacterController character = root.AddComponent<CharacterController>();
        character.height = 1.7f;
        character.radius = 0.3f;
        character.center = new Vector3(0f, 0.85f, 0f);
        character.stepOffset = 0.3f;
        character.slopeLimit = 45f;
        return root.AddComponent<TrapRunnerController>();
    }

    static Bounds GetRendererBounds(GameObject target)
    {
        Renderer[] renderers = target.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return new Bounds(target.transform.position, Vector3.one);
        Bounds result = renderers[0].bounds;
        foreach (Renderer renderer in renderers) result.Encapsulate(renderer.bounds);
        return result;
    }
}
