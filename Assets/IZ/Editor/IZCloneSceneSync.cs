// ============================================================================
// İZ · IZCloneSceneSync.cs
// Mekanik: Multiplayer Play Mode'daki sanal oyuncuların eski sahneyle kalma sorununu çözer.
// Neden:   Sahne yeniden kurulunca 'NetworkObject soft synchronization failure' hatası alınıyordu.
// ============================================================================

using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Multiplayer Play Mode'daki sanal oyuncular (Player 2...) açılışta yükledikleri sahneyi hafızada tutuyor.
/// Ana editörde sahne yeniden kurulunca ağ nesnelerinin kimliği değişiyor, Player 2 eski kimlikle kalıyor:
/// "In-Scene placed NetworkObject soft synchronization failure".
/// Çözüm: sanal oyuncu pencerelerinde Play'e her basışta oyun, hafızadaki sahneden değil
/// diskteki kayıtlı ilk sahneden (IZ_Giris) başlar. Ana editöre dokunmaz.
/// </summary>
[InitializeOnLoad]
static class IZCloneSceneSync
{
    static readonly bool IsClone = Application.dataPath.Replace('\\', '/').Contains("/Library/VP/");

    static IZCloneSceneSync()
    {
        if (!IsClone) return;
        EditorApplication.delayCall += Apply;
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.ExitingEditMode) Apply();
        };
    }

    static void Apply()
    {
        foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
        {
            if (!s.enabled) continue;
            SceneAsset first = AssetDatabase.LoadAssetAtPath<SceneAsset>(s.path);
            if (first == null) return;
            if (EditorSceneManager.playModeStartScene != first)
            {
                EditorSceneManager.playModeStartScene = first;
                Debug.Log($"[İZ] Bu pencere Play'de sahneyi diskten açacak: {s.path}");
            }
            return;
        }
    }
}
