// ============================================================================
// İZ · IZRoomsSetup.cs
// Mekanik: Editör aracı: ek odalar (Arşiv, Sunucu Odası, Karantina) oyun sahnesinin kopyası olarak
//          kurulur; engeller, geçit noktaları, kart yerleri, ışık.
// Neden:   Farklı level düzenleriyle aynı kuralların farklı oynanmasını sağlamak için.
// ============================================================================

using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using IZ;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Ek odalar: ARŞİV (dolap sıraları), SUNUCU ODASI (kabin adaları), KARANTİNA (cam bölmeler).
/// Her biri oyun sahnesinin (IZ_Oyun) kopyası olarak kurulur; engeller, geçit noktaları (bot için), yeni kart yerleri,
/// ışık rengi ve duvar rengi eklenir, Build Settings'e eklenir. Menüde "ODA" butonuyla seçilir.
/// Yerleşim sahnede elle değiştirilebilir ("IZ Engeller", "IZ Noktalar").
/// </summary>
public static class IZRoomsSetup
{
    const string Root = "Assets/IZ";
    const string GamePath = Root + "/Scenes/IZ_Oyun.unity";
    const float InnerX = 4.88f, InnerZ = 3.87f; // oda iç yarı ölçüleri (ölçekten önce)
    const float W = 99f;                         // "duvara kadar"

    /// <summary>Oda tarifi. z değerleri: + başlangıç tarafı, − çıkış tarafı (metre, oda merkezinden).</summary>
    class RoomDef
    {
        public string title, scene, model, prefab;
        public (float z, float[][] segs)[] rows;
        public Vector2[] nav;     // (x, z)
        public Vector2[] cards;   // A, B, C
        public Color light; public float lightAmount;
        public Color wall;
    }

    static readonly RoomDef[] Rooms =
    {
        new RoomDef
        {
            title = "ARŞİV", scene = "IZ_Oyun_Arsiv", model = "IZ_ArsivDolabi", prefab = "IZ_P_ArsivDolabi",
            rows = new[]
            {
                (1.7f, new[] { new[] { -W, -3.0f }, new[] { -1.8f, 1.8f }, new[] { 3.0f, W } }),
                (-1.5f, new[] { new[] { -W, -0.6f }, new[] { 0.6f, 3.6f }, new[] { 4.8f, W } }),
            },
            nav = new[] { new Vector2(-2.4f, 2.6f), new Vector2(-2.4f, 0.8f), new Vector2(2.4f, 2.6f), new Vector2(2.4f, 0.8f),
                          new Vector2(0f, -0.6f), new Vector2(0f, -2.4f), new Vector2(4.2f, -0.6f), new Vector2(4.2f, -2.4f) },
            cards = new[] { new Vector2(-4.2f, 0.1f), new Vector2(4.2f, 0.1f), new Vector2(-3.6f, -3.3f) },
            light = new Color(1f, 0.74f, 0.5f), lightAmount = 0.6f, wall = new Color(0.55f, 0.47f, 0.39f)
        },
        new RoomDef
        {
            title = "SUNUCU ODASI", scene = "IZ_Oyun_Sunucu", model = "IZ_SunucuKabini", prefab = "IZ_P_SunucuKabini",
            rows = new[]
            {
                (1.4f, new[] { new[] { -4.6f, -2.6f }, new[] { -1.0f, 1.0f }, new[] { 2.6f, 4.6f } }),
                (-1.4f, new[] { new[] { -4.6f, -2.6f }, new[] { -1.0f, 1.0f }, new[] { 2.6f, 4.6f } }),
            },
            nav = Grid(new[] { -5.4f, -1.8f, 1.8f, 5.4f }, new[] { 2.6f, 0f, -2.6f }),
            cards = new[] { new Vector2(-3.6f, 0f), new Vector2(3.6f, 0f), new Vector2(3.6f, -3.1f) },
            light = new Color(0.55f, 0.8f, 1f), lightAmount = 0.6f, wall = new Color(0.26f, 0.30f, 0.34f)
        },
        new RoomDef
        {
            title = "KARANTİNA", scene = "IZ_Oyun_Karantina", model = "IZ_CamBolme", prefab = "IZ_P_CamBolme",
            rows = new[]
            {
                (2.1f, new[] { new[] { -4.85f, 0.8f }, new[] { 2.2f, W } }),
                (0f, new[] { new[] { -W, -2.2f }, new[] { -0.8f, 4.85f } }),
                (-2.1f, new[] { new[] { -4.85f, 0.8f }, new[] { 2.2f, W } }),
            },
            nav = new[] { new Vector2(-5.55f, 2.9f), new Vector2(-5.55f, 1.3f), new Vector2(1.5f, 2.9f), new Vector2(1.5f, 1.3f),
                          new Vector2(-1.5f, 0.8f), new Vector2(-1.5f, -0.8f), new Vector2(5.55f, 0.8f), new Vector2(5.55f, -0.8f),
                          new Vector2(-5.55f, -1.3f), new Vector2(-5.55f, -2.9f), new Vector2(1.5f, -1.3f), new Vector2(1.5f, -2.9f) },
            cards = new[] { new Vector2(-4.0f, 1.05f), new Vector2(4.0f, -1.05f), new Vector2(-3.5f, -3.4f) },
            light = new Color(0.75f, 1f, 0.8f), lightAmount = 0.55f, wall = new Color(0.68f, 0.75f, 0.70f)
        },
    };

    static Vector2[] Grid(float[] xs, float[] zs)
    {
        List<Vector2> r = new List<Vector2>();
        foreach (float x in xs) foreach (float z in zs) r.Add(new Vector2(x, z));
        return r.ToArray();
    }

    [MenuItem("İZ/7. Ek Odaları Kur (Arşiv, Sunucu, Karantina)", priority = 27)]
    public static void Build()
    {
        if (EditorApplication.isPlaying) { EditorUtility.DisplayDialog("İZ", "Önce Play modundan çık.", "Tamam"); return; }
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(GamePath) == null)
        {
            EditorUtility.DisplayDialog("İZ", "Oyun sahnesi (IZ_Oyun) yok. Önce \"İZ/Hepsini Kur\" çalıştır.", "Tamam");
            return;
        }
        string missing = string.Join(", ", Rooms.Where(r => AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/Models/{r.model}.fbx") == null).Select(r => r.model));
        if (missing.Length > 0) { EditorUtility.DisplayDialog("İZ", "Modeller bulunamadı: " + missing, "Tamam"); return; }

        bool anyExists = Rooms.Any(r => AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath(r)) != null);
        bool rebuild = false;
        if (anyExists)
        {
            int c = EditorUtility.DisplayDialogComplex("İZ · Ek Odalar",
                "Bazı ek oda sahneleri zaten var.\n\n\"Eksikleri kur\": var olan odalara dokunmaz.\n" +
                "\"Baştan kur\": hepsini IZ_Oyun'un güncel hâlinden yeniden kopyalar (o sahnelerde elle yaptığın değişiklikler gider).",
                "Eksikleri kur", "Vazgeç", "Baştan kur");
            if (c == 1) return;
            rebuild = c == 2;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        // modeller, malzemeler, yeni tuzak prefabları; ana oyun sahnesinin tuzak alanına yeni tuzaklar bağlanır
        IZArtSetup.PrepareModels();
        IZArtSetup.EnsureNewTrapPrefabs();
        Scene game = EditorSceneManager.OpenScene(GamePath, OpenSceneMode.Single);
        IZTrapField gameField = Object.FindAnyObjectByType<IZTrapField>();
        if (gameField != null)
        {
            IZArtSetup.AssignTrapField(gameField);
            EditorSceneManager.MarkSceneDirty(game);
            EditorSceneManager.SaveScene(game);
        }

        List<string> built = new List<string>();
        int hiddenTotal = 0;
        foreach (RoomDef def in Rooms)
        {
            if (!rebuild && AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath(def)) != null) { AddToBuild(def); continue; }
            GameObject module = IZArtSetup.ModulePrefab(def.prefab, def.model);
            if (module == null) { Debug.LogWarning("İZ: modül prefabı kurulamadı: " + def.model); continue; }
            hiddenTotal += BuildRoom(def, module);
            built.Add(def.title);
        }
        EditorSceneManager.OpenScene(GamePath, OpenSceneMode.Single);

        EditorUtility.DisplayDialog("İZ · Ek odalar hazır",
            (built.Count > 0 ? "Kurulan: " + string.Join(", ", built) : "Yeni oda kurulmadı (hepsi zaten vardı).") + "\n\n" +
            "• Her oda IZ_Oyun'un kopyası; Build Settings'e eklendi.\n" +
            "• Yeni tuzaklar (YAPIŞKAN, KARARTMA) oyun sahnesine bağlandı.\n" +
            $"• Engellerle çakışan {hiddenTotal} dekor parçası kapatıldı (silinmedi).\n" +
            "• Menüde sağ üstteki ODA butonuyla oda seçilir (odayı kuranın seçimi geçerli).\n\n" +
            "Yerleşimi değiştirmek için: o odanın sahnesinde \"IZ Engeller\" (dolap/kabin/cam) ve \"IZ Noktalar\" (kartlar). " +
            "Engel eklersen IZRoom › Blockers listesine de ekle.", "Tamam");
    }

    static string ScenePath(RoomDef def) => $"{Root}/Scenes/{def.scene}.unity";

    /// <summary>Bir odayı kurar. Kapatılan dekor sayısını döndürür.</summary>
    static int BuildRoom(RoomDef def, GameObject module)
    {
        string path = ScenePath(def);
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) != null) AssetDatabase.DeleteAsset(path);
        if (!AssetDatabase.CopyAsset(GamePath, path)) { Debug.LogWarning("İZ: sahne kopyalanamadı: " + path); return 0; }

        Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        RefreshNetworkIds(scene);

        IZRoom room = Object.FindAnyObjectByType<IZRoom>();
        if (room == null) { Debug.LogWarning("İZ: sahnede IZRoom yok: " + path); return 0; }
        GameObject trap = Find(scene, "TrapRoom");
        float s = trap != null ? trap.transform.localScale.x : 1.28f;
        Vector3 c = trap != null ? trap.transform.position : room.bounds.center;
        float floorY = room.floorY;
        float hx = InnerX * s;
        float sz = room.spawnPoint != null ? Mathf.Sign(room.spawnPoint.position.z - c.z) : -1f;
        if (sz == 0f) sz = -1f;
        Vector3 P(float x, float z) => new Vector3(c.x + Mathf.Clamp(x, -hx, hx), floorY, c.z + z * sz);

        // engeller
        GameObject root = new GameObject("IZ Engeller");
        SceneManager.MoveGameObjectToScene(root, scene);
        List<Collider> blockers = new List<Collider>();
        List<Bounds> blockBounds = new List<Bounds>();
        int k = 0;
        foreach (var row in def.rows)
        {
            GameObject rowGo = new GameObject($"Sıra {++k}");
            rowGo.transform.SetParent(root.transform, false);
            int m = 0;
            foreach (float[] seg in row.segs)
            {
                float x0 = Mathf.Clamp(Mathf.Min(seg[0], seg[1]), -hx, hx), x1 = Mathf.Clamp(Mathf.Max(seg[0], seg[1]), -hx, hx);
                float len = x1 - x0;
                if (len < 0.5f) continue;
                int n = Mathf.Max(1, Mathf.RoundToInt(len / 1.0f));
                float w = len / n;
                for (int i = 0; i < n; i++)
                {
                    GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(module, scene);
                    go.transform.SetParent(rowGo.transform, true);
                    go.name = "Modül " + (++m);
                    go.transform.SetPositionAndRotation(P(x0 + w * (i + 0.5f), row.z), Quaternion.identity);
                    go.transform.localScale = new Vector3(w, 1f, 1f);
                    blockers.AddRange(go.GetComponentsInChildren<Collider>(true));
                    blockBounds.Add(WorldBounds(go));
                }
            }
        }
        room.blockers = blockers.ToArray();

        // geçitler (bot yolu)
        GameObject gecit = new GameObject("Geçitler");
        gecit.transform.SetParent(root.transform, false);
        List<Transform> nav = new List<Transform>();
        foreach (Vector2 v in def.nav)
        {
            GameObject g = new GameObject("Geçit " + (nav.Count + 1));
            g.transform.SetParent(gecit.transform, false);
            g.transform.position = P(v.x, v.y);
            nav.Add(g.transform);
        }
        room.navPoints = nav.ToArray();

        // kartlar
        if (room.cardStations != null)
            for (int i = 0; i < room.cardStations.Length && i < def.cards.Length; i++)
                if (room.cardStations[i] != null) room.cardStations[i].position = P(def.cards[i].x, def.cards[i].y);
        EditorUtility.SetDirty(room);

        // dekor: engellere, kartlara ya da geçitlere çakışan kapatılır
        int hidden = 0;
        GameObject dekor = Find(scene, "IZ Dekor");
        if (dekor != null)
        {
            Vector3[] keep = (room.cardStations ?? new Transform[0]).Where(t => t != null).Select(t => t.position)
                .Concat(nav.Select(t => t.position)).ToArray();
            foreach (Transform child in dekor.transform)
            {
                Bounds b = WorldBounds(child.gameObject);
                if (b.min.y > floorY + 2f) continue; // tavandaki kameralar
                Bounds flat = b; flat.center = new Vector3(b.center.x, floorY + 0.5f, b.center.z); flat.size = new Vector3(b.size.x, 1f, b.size.z);
                bool clash = blockBounds.Any(sb => { Bounds e = sb; e.Expand(0.2f); return e.Intersects(b); })
                             || keep.Any(p => flat.SqrDistance(new Vector3(p.x, floorY + 0.5f, p.z)) < 0.7f * 0.7f);
                if (!clash) continue;
                child.gameObject.SetActive(false);
                hidden++;
            }
        }

        // ışık ve duvar
        foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (l.gameObject.scene != scene) continue;
            l.color = Color.Lerp(l.color, def.light, l.type == LightType.Directional ? def.lightAmount * 0.6f : def.lightAmount);
            EditorUtility.SetDirty(l);
        }
        Material wall = WallMaterial(def);
        GameObject oda = Find(scene, "IZ Oda");
        if (oda != null && wall != null)
            foreach (Renderer r in oda.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name != "Duvarlar") continue;
                Material[] mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] != null && mats[i].name.StartsWith("IZ_Duvar")) mats[i] = wall;
                r.sharedMaterials = mats;
                EditorUtility.SetDirty(r);
            }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AddToBuild(def);
        return hidden;
    }

    /// <summary>Kopyalanan sahnedeki ağ nesnelerinin kimliklerini yeni sahneye göre yeniler.</summary>
    static void RefreshNetworkIds(Scene scene)
    {
        MethodInfo validate = typeof(NetworkObject).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        foreach (GameObject r in scene.GetRootGameObjects())
            foreach (NetworkObject no in r.GetComponentsInChildren<NetworkObject>(true))
            {
                try { validate?.Invoke(no, null); }
                catch (System.Exception e) { Debug.LogWarning("İZ: ağ kimliği yenilenemedi: " + e.Message); }
                EditorUtility.SetDirty(no);
            }
    }

    static Material WallMaterial(RoomDef def)
    {
        string path = $"{Root}/Materials/Model/IZ_Duvar_{def.model}.mat";
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;
        Material src = AssetDatabase.LoadAssetAtPath<Material>(Root + "/Materials/Model/IZ_Duvar.mat");
        if (src == null) return null;
        Material m = new Material(src) { name = "IZ_Duvar_" + def.model };
        m.SetColor("_BaseColor", def.wall);
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    static void AddToBuild(RoomDef def)
    {
        string path = ScenePath(def);
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) return;
        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (scenes.Any(x => x.path == path && x.enabled)) return;
        scenes.RemoveAll(x => x.path == path);
        int after = scenes.FindLastIndex(x => x.path.Contains("/IZ_Oyun"));
        scenes.Insert(after >= 0 ? after + 1 : scenes.Count, new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    static GameObject Find(Scene scene, string name)
    {
        foreach (GameObject r in scene.GetRootGameObjects())
        {
            if (r.name == name) return r;
            foreach (Transform t in r.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t.gameObject;
        }
        return null;
    }

    static Bounds WorldBounds(GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one * 0.3f);
        Bounds b = rs[0].bounds;
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        return b;
    }
}
