// ============================================================================
// İZ · IZModelImport.cs
// Mekanik: İçe aktarma ayarları: Blender modellerinde kamera/ışık alınmaz, Denek için iskelet ve
//          animasyon döngüleri.
// Neden:   Her model güncellemesinde aynı ayarları elle yapmamak için; sonra Inspector'daki
//          değişiklikleri ezmez.
// ============================================================================

using UnityEditor;

/// <summary>
/// Assets/IZ/Models içindeki Blender modellerinin içe aktarma ayarları (sadece ilk içe aktarmada;
/// sonra Inspector'dan değiştirdiğin ayarlara dokunmaz).
/// • Objeler: kamera/ışık alınmaz (eksen dönüşümü Unity'nin varsayılanı).
/// • IZ_Denek: Generic iskelet + animasyonlar; Idle/Walk/Run döngülü, klip adları sadeleşir.
/// </summary>
public class IZModelImport : AssetPostprocessor
{
    const string Folder = "Assets/IZ/Models/";

    static bool IsCharacter(string path) => path.EndsWith("IZ_Denek.fbx");

    void OnPreprocessModel()
    {
        if (!assetPath.StartsWith(Folder) || !assetImporter.importSettingsMissing) return;
        ModelImporter mi = (ModelImporter)assetImporter;
        bool character = IsCharacter(assetPath);
        mi.importCameras = false;
        mi.importLights = false;
        mi.importVisibility = false;
        mi.globalScale = 1f;
        mi.useFileScale = true;
        mi.bakeAxisConversion = false; // gömülü eksen dönüşümü bu modellerde yüzleri ters çeviriyor (görünmez oluyorlar)
        mi.importBlendShapes = false;
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
        mi.animationType = character ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
        mi.importAnimation = character;
        if (character) mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
    }

    void OnPreprocessAnimation()
    {
        if (!assetPath.StartsWith(Folder) || !IsCharacter(assetPath)) return;
        ModelImporter mi = (ModelImporter)assetImporter;
        if (mi.clipAnimations != null && mi.clipAnimations.Length > 0) return; // elle düzenlenmiş
        ModelImporterClipAnimation[] clips = mi.defaultClipAnimations;
        if (clips == null || clips.Length == 0) return;
        foreach (ModelImporterClipAnimation c in clips)
        {
            string n = c.name;
            int bar = n.LastIndexOf('|');
            if (bar >= 0) n = n.Substring(bar + 1);
            c.name = n;
            bool loop = n == "Idle" || n == "Walk" || n == "Run";
            c.loopTime = loop;
            c.loopPose = false;
            if (loop && c.lastFrame - c.firstFrame > 2f) c.lastFrame -= 1f; // son kare = ilk kare, tekrar etmesin
        }
        mi.clipAnimations = clips;
    }
}
