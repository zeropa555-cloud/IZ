// ============================================================================
// İZ · IZAllSetup.cs
// Mekanik: Editör aracı (İZ > Hepsini Kur): sahneler → intro → menü → bağlantı → oyun → modeller
//          sırasıyla kurulur; sadece eksikleri ya da baştan.
// Neden:   Projeyi tek tuşla kurulabilir tutmak; takımdaki herkes aynı sahneyle çalışsın diye.
// ============================================================================

using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// İZ > Hepsini Kur (Tek Tuş): 1. Sahneler → 2. Intro → 3. Menü → 4. Bağlantı → 5. Oyun → 6. Modeller, sırayla.
/// "Sadece eksikleri kur" var olanlara dokunmaz (elle yaptığın ayarlar korunur).
/// "Hepsini baştan kur" her şeyi sıfırdan kurar.
/// Tek bir parçayı yenilemek için numaralı tuşlar hâlâ menüde.
/// </summary>
public static class IZAllSetup
{
    [MenuItem("İZ/Hepsini Kur (Tek Tuş)", priority = 0)]
    public static void BuildAll()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("İZ", "Önce Play modundan çık.", "Tamam");
            return;
        }

        int choice = EditorUtility.DisplayDialogComplex("İZ · Hepsini Kur",
            "Sırayla kurulacak:\n  1. Sahneler (Giriş, Oyun)\n  2. Intro (VARKHUN logosu → film → İZ)\n  3. Menü\n  4. Bağlantı (oda kur / katıl, bağlantı odası)\n  5. Oyun (tuzak kurma, kaçış, nabız)\n  6. Modeller (karakter, oda, tuzaklar, dekor)\n\n" +
            "Daha önce kurulmuş parçalara ne olsun?",
            "Sadece eksikleri kur", "Vazgeç", "Hepsini baştan kur");
        if (choice == 1) return;
        if (choice == 2 && !EditorUtility.DisplayDialog("İZ · Emin misin?",
                "Her şey sıfırdan kurulacak. Sahnelerde elle yaptığın ayarlar (kart noktalarının yeri, yazıların yeri vb.) silinir.",
                "Evet, baştan kur", "Vazgeç"))
            return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        IZBatch.Active = true;
        IZBatch.Overwrite = choice == 2;
        IZBatch.Log.Clear();
        try
        {
            Step(0, "Sahneler", IZSetup.BuildScenes);
            Step(1, "Intro", IZSetup.BuildIntro);
            Step(2, "Menü", IZMenuSetup.BuildMenu);
            Step(3, "Bağlantı", IZNetSetup.BuildNetwork);
            Step(4, "Oyun", IZGameSetup.BuildGame);
            Step(5, "Modeller", IZArtSetup.BuildArt);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            IZBatch.Log.Add("HATA: " + e.Message + " (ayrıntı Console'da)");
        }
        finally
        {
            IZBatch.Active = false;
            EditorUtility.ClearProgressBar();
        }

        EditorSceneManager.OpenScene("Assets/IZ/Scenes/IZ_Giris.unity");
        EditorUtility.DisplayDialog("İZ kurulumu bitti",
            "• " + string.Join("\n• ", IZBatch.Log) + "\n\n" +
            "Giriş sahnesi açık, Play'e basabilirsin.\n\n" +
            "Online oda kodu için: Edit > Project Settings > Services (proje Unity Cloud'a bağlı olmalı).\n" +
            "Tek bilgisayarda iki oyuncu: Window > Multiplayer > Multiplayer Play Mode > Player 2.", "Tamam");
    }

    static void Step(int index, string name, Action action)
    {
        EditorUtility.DisplayProgressBar("İZ · Hepsini Kur", $"{index + 1}/6  {name} kuruluyor...", index / 6f);
        action();
    }
}
