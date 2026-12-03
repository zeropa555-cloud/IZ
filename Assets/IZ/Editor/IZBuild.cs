// ============================================================================
// İZ · IZBuild.cs
// Mekanik: Editör aracı: tek tıkla Windows ve Mac build'i alır.
// Neden:   Windows'tan Mac build'i alabilmek için Mono kullanılıyor; sınıfta herkesin
//          bilgisayarında açılsın diye.
// ============================================================================

using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// İZ menüsünden tek tıkla Windows ve Mac build'i alır. Çıktı: proje klasöründe Builds/Windows ve Builds/Mac.
/// Mono kullanır (Windows'tan Mac build'i alınabilsin diye; IL2CPP Mac build'i için Mac gerekir).
/// </summary>
public static class IZBuild
{
    const string AppName = "IZ";

    [MenuItem("İZ/Build/Windows (.exe)", priority = 60)]
    static void BuildWindows() => Build(BuildTarget.StandaloneWindows64, true);

    [MenuItem("İZ/Build/Mac (.app)", priority = 61)]
    static void BuildMac() => Build(BuildTarget.StandaloneOSX, true);

    [MenuItem("İZ/Build/İkisi de (Windows + Mac)", priority = 62)]
    static void BuildBoth()
    {
        if (!Build(BuildTarget.StandaloneWindows64, false)) return;
        Build(BuildTarget.StandaloneOSX, true);
    }

    [MenuItem("İZ/Build/Build Klasörünü Aç", priority = 80)]
    static void OpenFolder()
    {
        string dir = Path.Combine(ProjectRoot, "Builds");
        Directory.CreateDirectory(dir);
        EditorUtility.RevealInFinder(dir);
    }

    static string ProjectRoot => Path.GetDirectoryName(Application.dataPath);

    static bool Build(BuildTarget target, bool reveal)
    {
        bool mac = target == BuildTarget.StandaloneOSX;
        string label = mac ? "Mac" : "Windows";

        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, target))
        {
            EditorUtility.DisplayDialog("İZ Build",
                label + " build modülü yüklü değil.\n\nUnity Hub › Installs › 6000.6.3f1 › ⚙ › Add modules › " +
                (mac ? "\"Mac Build Support (Mono)\"" : "\"Windows Build Support (Mono)\"") +
                " kur, Unity'yi yeniden aç ve tekrar dene.", "Tamam");
            return false;
        }

        string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0)
        {
            EditorUtility.DisplayDialog("İZ Build", "Build Settings'te açık sahne yok. Önce \"İZ/Hepsini Kur\" çalıştır.", "Tamam");
            return false;
        }
        if (!scenes.Any(s => s.EndsWith("IZ_Giris.unity")) || !scenes.Any(s => s.EndsWith("IZ_Oyun.unity")))
            Debug.LogWarning("İZ Build: IZ_Giris ya da IZ_Oyun Build Settings'te yok gibi. Sahne sırası: " + string.Join(", ", scenes));

        // ortak ayarlar
        PlayerSettings.productName = AppName;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.runInBackground = true; // iki pencereyle test ederken arkadaki de çalışsın
        if (mac) SetMacUniversal();

        string dir = Path.Combine(ProjectRoot, "Builds", label);
        if (Directory.Exists(dir))
        {
            try { Directory.Delete(dir, true); }
            catch (Exception e) { Debug.LogWarning("İZ Build: eski build silinemedi (açık mı?): " + e.Message); }
        }
        Directory.CreateDirectory(dir);
        string path = mac ? Path.Combine(dir, AppName + ".app") : Path.Combine(dir, AppName + ".exe");

        BuildPlayerOptions options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = path,
            target = target,
            targetGroup = BuildTargetGroup.Standalone,
            options = BuildOptions.None
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary sum = report.summary;
        if (sum.result != BuildResult.Succeeded)
        {
            EditorUtility.DisplayDialog("İZ Build", label + " build'i başarısız: " + sum.result + "\nHata ayrıntısı Console'da.", "Tamam");
            return false;
        }

        if (mac) WriteMacReadme(dir);
        else WriteWindowsReadme(dir);

        Debug.Log($"İZ Build: {label} hazır → {path}  ({sum.totalSize / (1024f * 1024f):0.0} MB, {sum.totalTime.TotalSeconds:0} sn)");
        if (reveal) EditorUtility.RevealInFinder(path);
        return true;
    }

    /// <summary>Mac: hem Intel hem Apple Silicon (M1/M2...) çalışsın. Ayar Mac modülüne ait, yansıma ile kurulur.</summary>
    static void SetMacUniversal()
    {
        try
        {
            Type ubs = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("UnityEditor.OSXStandalone.UserBuildSettings"))
                .FirstOrDefault(t => t != null);
            var prop = ubs?.GetProperty("architecture");
            if (prop == null) return;
            object universal = Enum.GetValues(prop.PropertyType).Cast<object>()
                .FirstOrDefault(v => v.ToString().Contains("ARM64") && v.ToString().Contains("x64"));
            if (universal != null) prop.SetValue(null, universal);
        }
        catch (Exception e)
        {
            Debug.LogWarning("İZ Build: Mac mimarisi ayarlanamadı (varsayılan kalır): " + e.Message);
        }
    }

    static void WriteMacReadme(string dir)
    {
        File.WriteAllText(Path.Combine(dir, "MAC_ICIN_OKU.txt"),
@"İZ — Mac'te açmak

Bu build Windows'ta alındı ve imzasız. Mac ilk açılışta ""hasarlı"" ya da ""açılamıyor"" diyebilir.
Terminal'i aç, IZ.app'in olduğu klasöre gel ve şu iki satırı çalıştır:

  chmod +x IZ.app/Contents/MacOS/*
  xattr -cr IZ.app

Sonra IZ.app'e sağ tıkla › Aç › Aç.

İki bilgisayarda oynamak: biri OYNA › LAN ODA KUR der, diğeri OYNA ekranındaki kod kutusuna ilkinin IP adresini yazıp katılır.
Mac güvenlik duvarı sorarsa ""İzin ver"" de.
", System.Text.Encoding.UTF8);
    }

    static void WriteWindowsReadme(string dir)
    {
        File.WriteAllText(Path.Combine(dir, "WINDOWS_ICIN_OKU.txt"),
@"İZ — Windows'ta açmak

IZ.exe'yi çalıştır. Klasördeki diğer dosyaları (IZ_Data, UnityPlayer.dll ...) silme, exe onlarla çalışır.
Windows Defender ""bilinmeyen uygulama"" derse: Ek bilgi › Yine de çalıştır.
Güvenlik duvarı sorarsa ÖZEL ve ORTAK ağlara izin ver (LAN oyunu için gerekli).

İki bilgisayarda oynamak: biri OYNA › LAN ODA KUR der, diğeri OYNA ekranındaki kod kutusuna ilkinin IP adresini yazıp katılır.
", System.Text.Encoding.UTF8);
    }
}
