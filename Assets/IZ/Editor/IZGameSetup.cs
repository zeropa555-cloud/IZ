// ============================================================================
// İZ · IZGameSetup.cs
// Mekanik: Editör aracı: oyun sahnesine tur sistemi, Denek gövdesi, oda görselleri, tuzak kurma,
//          HUD, ses ve kamera davranışını kurar.
// Neden:   Oyun sahnesinin tüm parçalarını tek tıkla doğru bağlantılarla kurmak için.
// ============================================================================

using System.Reflection;
using IZ;
using Unity.Netcode;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// İZ > 5. Oyunu Kur : Oyun sahnesine bir denemenin (turun) bütün parçalarını kurar:
/// tur sistemi (IZ Deneme), Denek'in gövdesi (IZ Denek), oda görselleri ve tuzak kurma (IZ Alan),
/// oyun ekranı + nabız (IZ HUD), sesler (IZ Ses) ve kamera davranışı.
/// Odaya ve BAŞLANGIÇ / ÇIKIŞ / KART noktalarına dokunmaz (elle ayarladığın yerler korunur).
/// </summary>
public static class IZGameSetup
{
    const string Root = "Assets/IZ";
    const string GameScenePath = Root + "/Scenes/IZ_Oyun.unity";
    const string BaseMaterialPath = Root + "/Materials/IZ_Taban.mat";
    static readonly string[] Owned = { "IZ Deneme", "IZ Denek", "IZ Alan", "IZ HUD", "IZ Ses", "IZ Bağlantı Testi" };

    [MenuItem("İZ/5. Oyunu Kur", priority = 25)]
    public static void BuildGame()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("İZ", "Önce Play modundan çık.", "Tamam");
            return;
        }
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(GameScenePath) == null)
        {
            EditorUtility.DisplayDialog("İZ", "Oyun sahnesi yok. Önce \"İZ > 1. Sahneleri Kur\" menüsünü çalıştır.", "Tamam");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        Scene scene = EditorSceneManager.OpenScene(GameScenePath);
        if (IZBatch.Active && !IZBatch.Overwrite && GameObject.Find("IZ Deneme") != null)
        {
            IZBatch.Log.Add("Oyun zaten vardı, dokunulmadı.");
            return;
        }
        foreach (string name in Owned)
        {
            GameObject old = GameObject.Find(name);
            if (old != null) Object.DestroyImmediate(old);
        }

        IZRoom room = Object.FindAnyObjectByType<IZRoom>();
        if (room == null)
        {
            EditorUtility.DisplayDialog("İZ", "Oyun sahnesinde oda bilgisi (IZRoom) yok. \"İZ > 1. Sahneleri Kur\" ile oyun sahnesini kur.", "Tamam");
            return;
        }

        IZMenuSetup.LoadAssets();
        Material baseMaterial = EnsureBaseMaterial();

        // tur sistemi
        GameObject roundObject = new GameObject("IZ Deneme");
        NetworkObject roundNet = roundObject.AddComponent<NetworkObject>();
        roundObject.AddComponent<IZRound>();

        // Denek'in gövdesi
        Vector3 spawn = room.spawnPoint != null ? room.spawnPoint.position : room.bounds.center;
        GameObject runnerObject = new GameObject("IZ Denek");
        runnerObject.transform.position = spawn;
        NetworkObject runnerNet = runnerObject.AddComponent<NetworkObject>();
        CharacterController controller = runnerObject.AddComponent<CharacterController>();
        controller.height = 1.7f;
        controller.radius = 0.3f;
        controller.center = new Vector3(0f, 0.85f, 0f);
        controller.stepOffset = 0.3f;
        controller.slopeLimit = 45f;
        IZOwnerTransform netTransform = runnerObject.AddComponent<IZOwnerTransform>();
        netTransform.AuthorityMode = Unity.Netcode.Components.NetworkTransform.AuthorityModes.Owner;
        netTransform.SyncRotAngleX = false;
        netTransform.SyncRotAngleZ = false;
        netTransform.SyncScaleX = false;
        netTransform.SyncScaleY = false;
        netTransform.SyncScaleZ = false;
        runnerObject.AddComponent<IZRunner>();
        if (!IZArtSetup.AttachRunner(runnerObject)) BuildBody(runnerObject.transform, baseMaterial);

        // kamera
        Camera camera = Camera.main;
        IZGameCamera gameCamera = null;
        if (camera != null)
        {
            gameCamera = camera.GetComponent<IZGameCamera>();
            if (gameCamera == null) gameCamera = camera.gameObject.AddComponent<IZGameCamera>();
        }

        // oda görselleri + tuzak kurma
        IZTrapField field = new GameObject("IZ Alan").AddComponent<IZTrapField>();
        field.baseMaterial = baseMaterial;
        field.labelFont = IZMenuSetup.fTitle;
        field.gameCamera = gameCamera;
        IZArtSetup.AssignTrapField(field);

        // sesler
        GameObject sfxObject = new GameObject("IZ Ses");
        IZSfx sfx = sfxObject.AddComponent<IZSfx>();
        sfx.sfxSource = sfxObject.AddComponent<AudioSource>();
        sfx.ambientSource = sfxObject.AddComponent<AudioSource>();
        sfx.sfxSource.playOnAwake = false;
        sfx.ambientSource.playOnAwake = false;

        // oyun ekranı + nabız
        GameObject hudObject = new GameObject("IZ HUD");
        IZGameHud hud = hudObject.AddComponent<IZGameHud>();
        hud.titleFont = IZMenuSetup.fTitle;
        hud.bodyFont = IZMenuSetup.fBody;
        hud.monoFont = IZMenuSetup.fMono;
        hud.panelSprite = IZMenuSetup.sPanel;
        hud.buttonSprite = IZMenuSetup.sButton;
        hud.dotSprite = IZMenuSetup.sDot;
        hudObject.AddComponent<IZHeartbeat>();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        // sahneye yerleşik ağ nesnelerinin kimliği sahne kaydedildikten sonra üretilir
        MethodInfo validate = typeof(NetworkObject).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        foreach (NetworkObject no in new[] { roundNet, runnerNet })
        {
            if (validate != null) validate.Invoke(no, null);
            EditorUtility.SetDirty(no);
        }
        EditorSceneManager.SaveScene(scene);

        IZBatch.Log.Add("Oyun kuruldu.");
        if (IZBatch.Active) return;
        Selection.activeGameObject = roundObject;
        EditorUtility.DisplayDialog("İZ oyun kuruldu",
            "Oyun sahnesine eklendi: IZ Deneme (tur), IZ Denek (gövde), IZ Alan (kartlar, çıkış, tuzaklar), IZ HUD, IZ Ses.\n\n" +
            "Kurallar (süre, bütçe, can) \"IZ Deneme\" üzerinden, hareket hızı \"IZ Denek\" üzerinden ayarlanır.\n" +
            "Gözetmen'in kuşbakışı açısı = sahnedeki Main Camera'nın açısı (elle taşıyabilirsin).\n\n" +
            "Denemek için Giriş sahnesinden Play'e bas, Multiplayer Play Mode ile iki oyuncu bağla.", "Tamam");
    }

    static void BuildBody(Transform parent, Material baseMaterial)
    {
        GameObject body = new GameObject("Görsel");
        body.transform.SetParent(parent, false);
        Part(PrimitiveType.Capsule, "Gövde", body.transform, new Vector3(0, 0.82f, 0), new Vector3(0.56f, 0.72f, 0.56f), new Color(0.07f, 0.10f, 0.12f), 0f, baseMaterial);
        Part(PrimitiveType.Sphere, "Kafa", body.transform, new Vector3(0, 1.58f, 0), new Vector3(0.42f, 0.42f, 0.42f), new Color(0.07f, 0.10f, 0.12f), 0f, baseMaterial);
        Part(PrimitiveType.Cube, "Vizör", body.transform, new Vector3(0, 1.6f, 0.19f), new Vector3(0.3f, 0.07f, 0.08f), new Color(0.24f, 0.83f, 0.75f), 3f, baseMaterial);
        Part(PrimitiveType.Cylinder, "Zemin Halkası", body.transform, new Vector3(0, 0.01f, 0), new Vector3(0.9f, 0.005f, 0.9f), new Color(0.24f, 0.83f, 0.75f), 1.2f, baseMaterial);
    }

    static void Part(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Color color, float glow, Material baseMaterial)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        string path = $"{Root}/Materials/IZ_Denek_{name.Replace(' ', '_')}.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(baseMaterial);
            m.SetColor("_BaseColor", color);
            if (glow > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", color * glow);
            }
            AssetDatabase.CreateAsset(m, path);
        }
        go.GetComponent<Renderer>().sharedMaterial = m;
    }

    static Material EnsureBaseMaterial()
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(BaseMaterialPath);
        if (m != null) return m;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        m = new Material(shader) { name = "IZ_Taban" };
        m.SetFloat("_Smoothness", 0.35f);
        if (!AssetDatabase.IsValidFolder(Root + "/Materials")) AssetDatabase.CreateFolder(Root, "Materials");
        AssetDatabase.CreateAsset(m, BaseMaterialPath);
        return m;
    }
}
