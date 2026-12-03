// ============================================================================
// İZ · IZArtSetup.cs
// Mekanik: Editör aracı: Blender modellerini oyuna yerleştirir; malzemeler, Denek animasyon
//          kontrolcüsü ve prefablar.
// Neden:   Modeller güncellendikçe bağlantıları elle yenilemek zorunda kalmamak için.
// ============================================================================

using System.Collections.Generic;
using System.Linq;
using IZ;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// İZ > 6. Modelleri Kur : Blender'da yapılan modelleri oyuna yerleştirir.
/// • Malzemeler (Assets/IZ/Materials/Model) ve modellere bağlanması
/// • Denek animasyon kontrolcüsü (Idle / Walk / Run / Hit / Win / Caught)
/// • Prefablar (Assets/IZ/Prefabs) — elle düzenleyebilirsin, tekrar kurulumda dokunulmaz
/// • Sahneler: eski TrapRoom gizlenir (silinmez), yerine ARGOS odası + dekor (IZ Dekor) gelir;
///   Denek modeli, kart istasyonları, çıkış kapısı, tuzak modelleri bağlanır.
/// Ağ nesnelerine (IZ Deneme, IZ Denek, IZ Lobi) yenisi eklenmez, kimlikleri değişmez.
/// </summary>
public static class IZArtSetup
{
    const string Root = "Assets/IZ";
    const string Models = Root + "/Models";
    const string Prefabs = Root + "/Prefabs";
    const string MatDir = Root + "/Materials/Model";
    const string GameScene = Root + "/Scenes/IZ_Oyun.unity";
    const string MenuScene = Root + "/Scenes/IZ_Giris.unity";
    const string ControllerPath = Models + "/IZ_Denek.controller";
    const float DefaultRoomScale = 1.28f;
    const int ArtVersion = 2;              // modeller yeniden dışa aktarılınca artır
    const string ArtVersionKey = "IZ_ArtVersion";
    const float InnerX = 4.88f, InnerZ = 3.87f; // oda iç yarı ölçüleri (ölçekten önce)

    struct Pal
    {
        public Color c; public float metal, rough, emit; public bool glass;
        public Pal(float r, float g, float b, float metal, float rough, float emit = 0f, bool glass = false)
        { c = new Color(r, g, b); this.metal = metal; this.rough = rough; this.emit = emit; this.glass = glass; }
    }

    static readonly Dictionary<string, Pal> Palette = new Dictionary<string, Pal>
    {
        { "IZ_MetalKoyu",   new Pal(0.055f, 0.070f, 0.082f, 0.6f, 0.45f) },
        { "IZ_MetalOrta",   new Pal(0.16f, 0.19f, 0.21f, 0.6f, 0.40f) },
        { "IZ_MetalAcik",   new Pal(0.55f, 0.60f, 0.62f, 0.7f, 0.30f) },
        { "IZ_Panel",       new Pal(0.80f, 0.83f, 0.82f, 0.1f, 0.55f) },
        { "IZ_Kaucuk",      new Pal(0.025f, 0.028f, 0.03f, 0.0f, 0.85f) },
        { "IZ_Kumas",       new Pal(0.20f, 0.23f, 0.25f, 0.0f, 0.80f) },
        { "IZ_Takim",       new Pal(0.24f, 0.83f, 0.75f, 0.2f, 0.45f, 0.3f) },
        { "IZ_Vizor",       new Pal(0.24f, 0.83f, 0.75f, 0.0f, 0.10f, 4f) },
        { "IZ_IsikTurkuaz", new Pal(0.24f, 0.83f, 0.75f, 0.0f, 0.30f, 3f) },
        { "IZ_IsikTuruncu", new Pal(1.00f, 0.68f, 0.32f, 0.0f, 0.30f, 3f) },
        { "IZ_IsikKirmizi", new Pal(1.00f, 0.30f, 0.26f, 0.0f, 0.30f, 3f) },
        { "IZ_IsikBeyaz",   new Pal(0.90f, 0.95f, 1.00f, 0.0f, 0.30f, 2.5f) },
        { "IZ_Ekran",       new Pal(0.20f, 0.75f, 0.70f, 0.0f, 0.20f, 2f) },
        { "IZ_Uyari",       new Pal(0.95f, 0.70f, 0.10f, 0.1f, 0.50f) },
        { "IZ_Cam",         new Pal(0.45f, 0.80f, 0.80f, 0.0f, 0.05f, 0.4f, true) },
        { "IZ_Zemin",       new Pal(0.10f, 0.12f, 0.13f, 0.3f, 0.60f) },
        { "IZ_Duvar",       new Pal(0.62f, 0.66f, 0.66f, 0.1f, 0.60f) },
    };

    public class Set
    {
        public GameObject runner, room, card, exit, pad, spike, alarm, slow, blind, hatch, cam;
        public GameObject konsol, tank, kasa, varil, raf, bariyer;
    }

    [MenuItem("İZ/6. Modelleri Kur", priority = 26)]
    public static void BuildArt()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("İZ", "Önce Play modundan çık.", "Tamam");
            return;
        }
        if (AssetDatabase.LoadAssetAtPath<GameObject>(Models + "/IZ_Denek.fbx") == null)
        {
            EditorUtility.DisplayDialog("İZ", "Modeller bulunamadı (Assets/IZ/Models). Dosyaların projeye kopyalandığından emin ol.", "Tamam");
            return;
        }
        bool overwrite = IZBatch.Active && IZBatch.Overwrite;
        if (!IZBatch.Active)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "/IZ_P_Denek.prefab") != null)
            {
                int c = EditorUtility.DisplayDialogComplex("İZ · Modeller",
                    "Modeller daha önce kurulmuş.\n\n\"Eksikleri kur\": prefablara, dekorun yerine ve elle yaptığın ayarlara dokunmaz.\n" +
                    "\"Baştan kur\": prefabları ve dekoru sıfırdan kurar (elle yaptığın değişiklikler gider).",
                    "Eksikleri kur", "Vazgeç", "Baştan kur");
                if (c == 1) return;
                overwrite = c == 2;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        }

        EnsureFolder(Root, "Prefabs");
        EnsureFolder(Root, "Materials");
        EnsureFolder(Root + "/Materials", "Model");

        bool reimported = FixImporters();
        Dictionary<string, Material> mats = EnsureMaterials();
        RemapModels(mats);
        // animasyon klipleri ayarlanmamışsa (ilk içe aktarma ayar scriptinden önce olduysa) yeniden içe aktar
        ModelImporter denek = AssetImporter.GetAtPath(Models + "/IZ_Denek.fbx") as ModelImporter;
        if (denek != null && (denek.clipAnimations == null || denek.clipAnimations.Length == 0)) denek.SaveAndReimport();
        AnimatorController controller = EnsureController(overwrite);
        // modeller yeniden dışa aktarıldıysa (sürüm arttıysa) prefablar yeniden kurulur; sahnedeki yerleşime dokunulmaz
        bool stale = EditorPrefs.GetInt(ArtVersionKey, 0) < ArtVersion;
        Set set = EnsurePrefabs(controller, overwrite || reimported || stale);
        EditorPrefs.SetInt(ArtVersionKey, ArtVersion);

        ApplyScene(GameScene, true, set, overwrite);
        ApplyScene(MenuScene, false, set, overwrite);

        IZBatch.Log.Add("Modeller kuruldu.");
        if (IZBatch.Active) return;
        EditorSceneManager.OpenScene(MenuScene);
        EditorUtility.DisplayDialog("İZ modeller kuruldu",
            "• Denek karakteri (iskelet + 6 animasyon), 07 turkuaz / 13 turuncu\n" +
            "• Kart istasyonu, çıkış kapısı (2 kart alınınca açılır), diken ve alarm tuzakları, başlangıç pedi\n" +
            "• ARGOS odası + dekor (konsol, tank, raf, kasa, varil, bariyer, takip eden kameralar)\n\n" +
            "Eski oda (TrapRoom) silinmedi; sadece görüntüsü ve duvarları kapatıldı (oda bilgisi hâlâ onun üstünde).\n" +
            "Dekoru sahnede (IZ Dekor) istediğin gibi taşıyabilirsin; prefablar Assets/IZ/Prefabs içinde.", "Tamam");
    }

    // ───────────────────────── MALZEMELER ─────────────────────────
    static Dictionary<string, Material> EnsureMaterials()
    {
        Dictionary<string, Material> result = new Dictionary<string, Material>();
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        foreach (KeyValuePair<string, Pal> kv in Palette)
        {
            string path = $"{MatDir}/{kv.Key}.mat";
            Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(lit) { name = kv.Key };
                Pal p = kv.Value;
                Color c = p.c.gamma;
                m.SetFloat("_Metallic", p.metal);
                m.SetFloat("_Smoothness", 1f - p.rough);
                if (p.glass)
                {
                    c.a = 0.28f;
                    m.SetFloat("_Surface", 1f);
                    m.SetFloat("_Blend", 0f);
                    m.SetOverrideTag("RenderType", "Transparent");
                    m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                    m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                    m.SetFloat("_ZWrite", 0f);
                    m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    m.renderQueue = (int)RenderQueue.Transparent;
                }
                m.SetColor("_BaseColor", c);
                if (p.emit > 0f)
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", new Color(c.r, c.g, c.b) * p.emit);
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                }
                AssetDatabase.CreateAsset(m, path);
            }
            result[kv.Key] = m;
        }
        AssetDatabase.SaveAssets();
        return result;
    }

    /// <summary>İlk sürümün yanlış içe aktarma ayarlarını düzeltir. Değişen olursa prefablar yeniden kurulur.</summary>
    static bool FixImporters()
    {
        bool changed = false;
        foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { Models }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            ModelImporter mi = AssetImporter.GetAtPath(path) as ModelImporter;
            if (mi == null) continue;
            bool ch = false;
            if (mi.bakeAxisConversion) { mi.bakeAxisConversion = false; ch = true; }
            if (path.EndsWith("IZ_Denek.fbx") && mi.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
            {
                mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                ch = true;
            }
            if (!ch) continue;
            mi.SaveAndReimport();
            changed = true;
        }
        if (changed) IZBatch.Log.Add("Model içe aktarma ayarları düzeltildi, prefablar yenilendi.");
        return changed;
    }

    static void RemapModels(Dictionary<string, Material> mats)
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { Models }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            ModelImporter mi = AssetImporter.GetAtPath(path) as ModelImporter;
            if (mi == null) continue;
            Dictionary<AssetImporter.SourceAssetIdentifier, Object> map = mi.GetExternalObjectMap();
            bool changed = false;
            foreach (Material embedded in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>())
            {
                if (!mats.TryGetValue(embedded.name, out Material target)) continue;
                AssetImporter.SourceAssetIdentifier id = new AssetImporter.SourceAssetIdentifier(typeof(Material), embedded.name);
                if (map.TryGetValue(id, out Object current) && current == target) continue;
                mi.AddRemap(id, target);
                changed = true;
            }
            if (changed) mi.SaveAndReimport();
        }
    }

    // ───────────────────────── ANİMASYON ─────────────────────────
    static AnimatorController EnsureController(bool overwrite)
    {
        AnimatorController existing = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (existing != null && !overwrite) return existing;
        if (existing != null) AssetDatabase.DeleteAsset(ControllerPath);

        AnimationClip[] clips = AssetDatabase.LoadAllAssetsAtPath(Models + "/IZ_Denek.fbx").OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview__")).ToArray();
        AnimationClip Clip(string n) => clips.FirstOrDefault(c => c.name == n || c.name.EndsWith("|" + n));

        AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
        foreach (string t in new[] { "Hit", "Win", "Caught", "Reset" })
            ctrl.AddParameter(t, AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
        AnimatorState move = ctrl.CreateBlendTreeInController("Hareket", out BlendTree tree, 0);
        tree.blendType = BlendTreeType.Simple1D;
        tree.blendParameter = "Speed";
        tree.useAutomaticThresholds = false;
        if (Clip("Idle") != null) tree.AddChild(Clip("Idle"), 0f);
        if (Clip("Walk") != null) tree.AddChild(Clip("Walk"), 3.2f);
        if (Clip("Run") != null) tree.AddChild(Clip("Run"), 5.4f);
        sm.defaultState = move;

        AnimatorState hit = sm.AddState("Darbe");
        hit.motion = Clip("Hit");
        AnimatorState win = sm.AddState("Kacti");
        win.motion = Clip("Win");
        AnimatorState caught = sm.AddState("Yakalandi");
        caught.motion = Clip("Caught");

        Any(sm, hit, "Hit", 0.08f);
        Any(sm, win, "Win", 0.25f);
        Any(sm, caught, "Caught", 0.25f);
        Any(sm, move, "Reset", 0.25f);
        AnimatorStateTransition back = hit.AddTransition(move);
        back.hasExitTime = true;
        back.exitTime = 0.85f;
        back.duration = 0.2f;

        AssetDatabase.SaveAssets();
        return ctrl;
    }

    static void Any(AnimatorStateMachine sm, AnimatorState to, string trigger, float duration)
    {
        AnimatorStateTransition t = sm.AddAnyStateTransition(to);
        t.AddCondition(AnimatorConditionMode.If, 0f, trigger);
        t.hasExitTime = false;
        t.duration = duration;
        t.canTransitionToSelf = false;
    }

    // ───────────────────────── PREFABLAR ─────────────────────────
    enum Col { None, Box, Room }

    static Set EnsurePrefabs(AnimatorController controller, bool overwrite)
    {
        Set s = new Set();
        s.runner = MakePrefab("IZ_P_Denek", "IZ_Denek", overwrite, 1f, Col.None, (root, model) =>
        {
            Animator anim = model.GetComponent<Animator>();
            if (anim == null) anim = model.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(Models + "/IZ_Denek.fbx").OfType<Avatar>().FirstOrDefault();
            if (avatar != null) anim.avatar = avatar;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        });
        // kontrolcü prefaba yazılmamışsa (iç içe prefab üzerine yazma bazen tutmuyor) prefabı açıp düzelt
        if (s.runner != null)
        {
            string rp = AssetDatabase.GetAssetPath(s.runner);
            GameObject contents = PrefabUtility.LoadPrefabContents(rp);
            Animator a = contents.GetComponentInChildren<Animator>();
            if (a != null && a.runtimeAnimatorController != controller)
            {
                a.runtimeAnimatorController = controller;
                a.applyRootMotion = false;
                a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                PrefabUtility.SaveAsPrefabAsset(contents, rp);
            }
            PrefabUtility.UnloadPrefabContents(contents);
        }
        s.room = MakePrefab("IZ_P_Oda", "IZ_Oda", overwrite, 1f, Col.Room);
        s.card = MakePrefab("IZ_P_KartIstasyonu", "IZ_KartIstasyonu", overwrite, 1f, Col.None);
        s.exit = MakePrefab("IZ_P_CikisKapisi", "IZ_CikisKapisi", overwrite, DefaultRoomScale, Col.Box);
        s.pad = MakePrefab("IZ_P_BaslangicPedi", "IZ_BaslangicPedi", overwrite, 1f, Col.None);
        s.spike = MakePrefab("IZ_P_TuzakDiken", "IZ_TuzakDiken", overwrite, 1f, Col.None);
        s.alarm = MakePrefab("IZ_P_TuzakAlarm", "IZ_TuzakAlarm", overwrite, 1f, Col.None);
        s.slow = MakePrefab("IZ_P_TuzakYapiskan", "IZ_TuzakYapiskan", overwrite, 1f, Col.None);
        s.blind = MakePrefab("IZ_P_TuzakKarartma", "IZ_TuzakKarartma", overwrite, 1f, Col.None);
        s.hatch = MakePrefab("IZ_P_GirisKapagi", "IZ_GirisKapagi", overwrite, DefaultRoomScale, Col.Box);
        s.cam = MakePrefab("IZ_P_GozetmenKamera", "IZ_GozetmenKamera", overwrite, 1.2f, Col.None,
            (root, model) => root.AddComponent<IZWatchCam>());
        s.konsol = MakePrefab("IZ_P_Konsol", "IZ_Konsol", overwrite, 1f, Col.Box);
        s.tank = MakePrefab("IZ_P_Tank", "IZ_Tank", overwrite, 1f, Col.Box);
        s.kasa = MakePrefab("IZ_P_Kasa", "IZ_Kasa", overwrite, 1f, Col.Box);
        s.varil = MakePrefab("IZ_P_Varil", "IZ_Varil", overwrite, 1f, Col.Box);
        s.raf = MakePrefab("IZ_P_Raf", "IZ_Raf", overwrite, 1f, Col.Box);
        s.bariyer = MakePrefab("IZ_P_Bariyer", "IZ_Bariyer", overwrite, 1f, Col.Box);
        return s;
    }

    static GameObject MakePrefab(string name, string model, bool overwrite, float scale, Col collider,
        System.Action<GameObject, GameObject> extra = null)
    {
        string path = $"{Prefabs}/{name}.prefab";
        GameObject existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null && !overwrite) return existing;
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/{model}.fbx");
        if (asset == null)
        {
            IZBatch.Log.Add($"Model yok: {model}.fbx");
            return existing;
        }

        GameObject root = new GameObject(name);
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(asset, root.transform);
        inst.name = "Model";
        inst.transform.localPosition = Vector3.zero;
        inst.transform.localScale = Vector3.one * scale;
        Face(root.transform, inst.transform);

        foreach (Renderer r in inst.GetComponentsInChildren<Renderer>(true))
        {
            bool glow = r.name == "Isik" || r.name == "Cam" || r.name == "Halka";
            if (glow) r.shadowCastingMode = ShadowCastingMode.Off;
        }

        if (collider == Col.Box)
        {
            Bounds b = WorldBounds(inst);
            BoxCollider box = root.AddComponent<BoxCollider>();
            box.center = b.center - root.transform.position;
            box.size = b.size;
        }
        else if (collider == Col.Room)
        {
            foreach (MeshFilter mf in inst.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.name != "Duvarlar" && mf.name != "Zemin") continue;
                MeshCollider mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
            }
        }

        extra?.Invoke(root, inst);
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return saved;
    }

    /// <summary>Modeldeki "IZ_Ileri" işareti +Z'yi (ileri) gösterecek şekilde modeli Y ekseninde çevirir.</summary>
    static void Face(Transform root, Transform model)
    {
        Transform marker = Find(model, "IZ_Ileri");
        if (marker == null) return;
        Vector3 dir = marker.position - root.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return;
        float angle = Vector3.SignedAngle(dir, Vector3.forward, Vector3.up);
        model.Rotate(Vector3.up, angle, Space.World);
    }

    static Bounds WorldBounds(GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one * 0.5f);
        Bounds b = rs[0].bounds;
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    // ───────────────────────── SAHNELER ─────────────────────────
    static void ApplyScene(string path, bool game, Set set, bool overwrite)
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) return;
        Scene scene = EditorSceneManager.OpenScene(path);

        GameObject trap = FindInScene(scene, "TrapRoom");
        float s = trap != null ? trap.transform.localScale.x : DefaultRoomScale;
        Vector3 roomPos = trap != null ? trap.transform.position : Vector3.zero;
        Quaternion roomRot = trap != null ? trap.transform.rotation : Quaternion.identity;

        // oda
        GameObject oda = FindInScene(scene, "IZ Oda");
        if (oda != null && overwrite) { Object.DestroyImmediate(oda); oda = null; }
        if (oda == null && set.room != null)
        {
            oda = (GameObject)PrefabUtility.InstantiatePrefab(set.room, scene);
            oda.name = "IZ Oda";
            oda.transform.SetPositionAndRotation(roomPos, roomRot);
            oda.transform.localScale = Vector3.one * s;
        }
        // Eski oda: nesne AÇIK kalır (oda bilgisi IZRoom onun üstünde), sadece görüntüsü ve çarpışması kapanır
        if (oda != null && trap != null) HideOldRoom(trap);

        IZRoom room = Object.FindAnyObjectByType<IZRoom>();
        float floorY = room != null ? room.floorY : roomPos.y;

        if (game)
        {
            GameObject runner = FindInScene(scene, "IZ Denek");
            if (runner != null) AttachRunner(runner, set.runner, overwrite);
            IZTrapField field = Object.FindAnyObjectByType<IZTrapField>();
            if (field != null) AssignTrapField(field, set, overwrite);
        }

        // dekor
        GameObject dekor = FindInScene(scene, "IZ Dekor");
        if (dekor != null && overwrite) { Object.DestroyImmediate(dekor); dekor = null; }
        if (dekor == null)
        {
            dekor = new GameObject("IZ Dekor");
            SceneManager.MoveGameObjectToScene(dekor, scene);
            PlaceDecor(dekor.transform, set, room, roomPos, s, floorY, game);
        }
        else if (!game) PlaceMenuProps(dekor.transform, set, room, roomPos, s, floorY);

        if (!game)
        {
            IZMenuBackground bg = Object.FindAnyObjectByType<IZMenuBackground>();
            if (bg != null)
            {
                if (oda != null) bg.roomRoot = oda.transform;
                if (overwrite || bg.runnerPrefab == null) bg.runnerPrefab = set.runner;
                if (overwrite || bg.trapPrefab == null) bg.trapPrefab = set.spike;
                bg.runnerController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
                EditorUtility.SetDirty(bg);
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static void PlaceDecor(Transform parent, Set set, IZRoom room, Vector3 c, float s, float floorY, bool game)
    {
        float hx = InnerX * s, hz = InnerZ * s;
        float sz = room != null && room.spawnPoint != null ? Mathf.Sign(room.spawnPoint.position.z - c.z) : -1f;
        if (sz == 0f) sz = -1f;
        float ez = -sz; // çıkış tarafı
        Vector3 P(float x, float z, float y = 0f) => new Vector3(c.x + x, floorY + y, c.z + z);
        Vector3 toCenter(float x, float z) => new Vector3(-x, 0f, -z);

        Place(set.tank, parent, "Tank Sol", P(-(hx - 0.8f), ez * (hz - 0.9f)), toCenter(-1, ez));
        Place(set.tank, parent, "Tank Sağ", P(hx - 0.8f, ez * (hz - 0.9f)), toCenter(1, ez));
        Place(set.konsol, parent, "Konsol Sol", P(-(hx - 0.45f), 0f), Vector3.right);
        Place(set.konsol, parent, "Konsol Sağ", P(hx - 0.45f, 0f), Vector3.left);
        Place(set.raf, parent, "Raf", P(-(hx - 0.35f), sz * 0.55f * hz), Vector3.right);
        Place(set.kasa, parent, "Kasa 1", P(-(hx - 0.6f), sz * (hz - 0.6f)), Vector3.right);
        Place(set.kasa, parent, "Kasa 2", P(hx - 0.6f, sz * (hz - 0.6f)), Vector3.left);
        Place(set.kasa, parent, "Kasa 3", P(hx - 1.65f, sz * (hz - 0.5f)), new Vector3(0, 0, -sz));
        Place(set.varil, parent, "Varil 1", P(hx - 0.45f, sz * 0.45f * hz), Vector3.left);
        Place(set.varil, parent, "Varil 2", P(hx - 1.1f, sz * 0.55f * hz), Vector3.left);
        float bx = 1.25f * s + 0.7f;
        Place(set.bariyer, parent, "Bariyer Sol", P(-bx, ez * (hz - 0.55f)), new Vector3(0, 0, -ez));
        Place(set.bariyer, parent, "Bariyer Sağ", P(bx, ez * (hz - 0.55f)), new Vector3(0, 0, -ez));
        Place(set.hatch, parent, "Giriş Kapağı", P(0f, sz * (hz - 0.27f * s)), new Vector3(0, 0, -sz));
        for (int i = 0; i < 4; i++)
        {
            float x = (i % 2 == 0 ? -1f : 1f);
            float z = (i < 2 ? -1f : 1f);
            Place(set.cam, parent, "Kamera " + (i + 1), P(x * (hx - 0.42f), z * (hz - 1.15f), 3.2f * s / DefaultRoomScale), new Vector3(-x, 0, 0));
        }

        if (!game) PlaceMenuProps(parent, set, room, c, s, floorY);
    }

    /// <summary>Menü arka planı: oyundaki gibi çıkış kapısı, kart istasyonları ve başlangıç pedi (sadece görüntü). Eksik olanı ekler.</summary>
    static void PlaceMenuProps(Transform parent, Set set, IZRoom room, Vector3 c, float s, float floorY)
    {
        float hz = InnerZ * s;
        float sz = room != null && room.spawnPoint != null ? Mathf.Sign(room.spawnPoint.position.z - c.z) : -1f;
        if (sz == 0f) sz = -1f;
        float ez = -sz;
        if (parent.Find("Çıkış Kapısı") == null)
        {
            Vector3 exit = room != null && room.exitPoint != null ? room.exitPoint.position : new Vector3(c.x, floorY, c.z + ez * (hz - 0.32f));
            Place(set.exit, parent, "Çıkış Kapısı", exit, new Vector3(0, 0, -ez));
        }
        if (parent.Find("Kart İstasyonu A") == null)
        {
            Vector3[] cards =
            {
                new Vector3(c.x - 0.587f * InnerX * s, floorY, c.z - 0.17f * hz * -sz),
                new Vector3(c.x + 0.587f * InnerX * s, floorY, c.z - 0.17f * hz * -sz),
                new Vector3(c.x, floorY, c.z + 0.38f * hz * -sz),
            };
            if (room != null && room.cardStations != null && room.cardStations.Length == 3 && room.cardStations.All(t => t != null))
                cards = room.cardStations.Select(t => t.position).ToArray();
            for (int i = 0; i < cards.Length; i++)
                Place(set.card, parent, "Kart İstasyonu " + (char)('A' + i), cards[i], Vector3.forward);
        }
        if (parent.Find("Başlangıç Pedi") == null)
        {
            Vector3 start = room != null && room.spawnPoint != null ? room.spawnPoint.position : new Vector3(c.x, floorY, c.z + sz * (hz - 0.77f));
            Place(set.pad, parent, "Başlangıç Pedi", start, Vector3.forward);
        }
    }

    static void HideOldRoom(GameObject trap)
    {
        if (!trap.activeSelf) trap.SetActive(true); // önceki sürüm kapatmıştı; oda bilgisi için açık olmalı
        foreach (Renderer r in trap.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        foreach (Collider col in trap.GetComponentsInChildren<Collider>(true)) col.enabled = false;
        EditorUtility.SetDirty(trap);
    }

    static void Place(GameObject prefab, Transform parent, string name, Vector3 pos, Vector3 face)
    {
        if (prefab == null) return;
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.name = name;
        face.y = 0f;
        go.transform.SetPositionAndRotation(pos, face.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(face.normalized) : Quaternion.identity);
    }

    // ───────────────────────── OYUN PARÇALARI ─────────────────────────
    /// <summary>IZ Denek'in "Görsel" altına modeli koyar. Model yoksa false (eski basit gövde kalır).</summary>
    /// <summary>Ek odalar için: içe aktarma ayarları + malzemeler (bir kez çağır).</summary>
    public static void PrepareModels()
    {
        EnsureFolder(Root, "Prefabs");
        EnsureFolder(Root, "Materials");
        EnsureFolder(Root + "/Materials", "Model");
        FixImporters();
        RemapModels(EnsureMaterials());
    }

    /// <summary>Ek oda modülü prefabı (kutu çarpışmalı). Yoksa kurar.</summary>
    public static GameObject ModulePrefab(string prefab, string model, bool overwrite = false)
        => MakePrefab(prefab, model, overwrite, 1f, Col.Box);

    /// <summary>Yeni tuzak prefablarını kurar ve oyun sahnesindeki tuzak alanına bağlar (sahne açıkken).</summary>
    public static void EnsureNewTrapPrefabs()
    {
        MakePrefab("IZ_P_TuzakYapiskan", "IZ_TuzakYapiskan", false, 1f, Col.None);
        MakePrefab("IZ_P_TuzakKarartma", "IZ_TuzakKarartma", false, 1f, Col.None);
    }

    public static bool AttachRunner(GameObject runner, GameObject prefab = null, bool overwrite = false)
    {
        if (prefab == null) prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "/IZ_P_Denek.prefab");
        if (prefab == null) return false;

        Transform visual = runner.transform.Find("Görsel");
        if (visual == null)
        {
            visual = new GameObject("Görsel").transform;
            visual.SetParent(runner.transform, false);
        }
        Transform model = visual.Find("Denek Modeli");
        if (model != null && overwrite)
        {
            Object.DestroyImmediate(model.gameObject);
            model = null;
        }
        if (model == null)
        {
            for (int i = visual.childCount - 1; i >= 0; i--)
            {
                Transform child = visual.GetChild(i);
                if (child.name != "Zemin Halkası") Object.DestroyImmediate(child.gameObject);
            }
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, visual);
            inst.name = "Denek Modeli";
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            model = inst.transform;
        }

        IZRunnerLook look = runner.GetComponent<IZRunnerLook>();
        if (look == null) look = runner.AddComponent<IZRunnerLook>();
        look.animator = model.GetComponentInChildren<Animator>();
        look.controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
        EditorUtility.SetDirty(runner);
        return true;
    }

    public static void AssignTrapField(IZTrapField field, Set set = null, bool overwrite = false)
    {
        GameObject L(string n) => AssetDatabase.LoadAssetAtPath<GameObject>($"{Prefabs}/{n}.prefab");
        GameObject card = set != null ? set.card : L("IZ_P_KartIstasyonu");
        GameObject exit = set != null ? set.exit : L("IZ_P_CikisKapisi");
        GameObject pad = set != null ? set.pad : L("IZ_P_BaslangicPedi");
        GameObject spike = set != null ? set.spike : L("IZ_P_TuzakDiken");
        GameObject alarm = set != null ? set.alarm : L("IZ_P_TuzakAlarm");
        GameObject slow = set != null ? set.slow : L("IZ_P_TuzakYapiskan");
        GameObject blind = set != null ? set.blind : L("IZ_P_TuzakKarartma");
        if (overwrite || field.cardStationPrefab == null) field.cardStationPrefab = card;
        if (overwrite || field.exitPrefab == null) field.exitPrefab = exit;
        if (overwrite || field.startPadPrefab == null) field.startPadPrefab = pad;
        if (overwrite || field.spikePrefab == null) field.spikePrefab = spike;
        if (overwrite || field.alarmPrefab == null) field.alarmPrefab = alarm;
        if (overwrite || field.slowPrefab == null) field.slowPrefab = slow;
        if (overwrite || field.blindPrefab == null) field.blindPrefab = blind;
        EditorUtility.SetDirty(field);
    }

    // ───────────────────────── YARDIMCILAR ─────────────────────────
    static GameObject FindInScene(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t.gameObject;
        return null;
    }

    static Transform Find(Transform t, string name)
    {
        if (t.name == name) return t;
        foreach (Transform c in t)
        {
            Transform r = Find(c, name);
            if (r != null) return r;
        }
        return null;
    }

    static void EnsureFolder(string parent, string child)
    {
        if (!AssetDatabase.IsValidFolder($"{parent}/{child}")) AssetDatabase.CreateFolder(parent, child);
    }
}
