// ============================================================================
// İZ · IZNetSetup.cs
// Mekanik: Editör aracı: ağ yöneticisi, bağlantı odası ağ nesnesi ve lobi ekranını kurar.
// Neden:   Ağ kurulumunu hatasız tekrarlanabilir yapmak için.
// ============================================================================

using System.Reflection;
using IZ;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using M = IZMenuSetup;

/// <summary>
/// İZ > 4. Bağlantıyı Kur
///   Giriş sahnesine: ağ yöneticisi (IZ Ağ), bağlantı odası ağ nesnesi (IZ Lobi) ve bağlantı odası ekranı (IZ Lobi Canvas).
/// Menüye, intro'ya, odaya ve noktalara dokunmaz.
/// </summary>
public static class IZNetSetup
{
    const string MenuScenePath = "Assets/IZ/Scenes/IZ_Giris.unity";
    const string GameScenePath = "Assets/IZ/Scenes/IZ_Oyun.unity";
    static readonly string[] OwnedMenu = { "IZ Ağ", "IZ Lobi", "IZ Lobi Canvas" };
    const string OwnedGame = "IZ Bağlantı Testi";

    [MenuItem("İZ/4. Bağlantıyı Kur", priority = 24)]
    public static void BuildNetwork()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("İZ", "Önce Play modundan çık.", "Tamam");
            return;
        }
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(MenuScenePath) == null || AssetDatabase.LoadAssetAtPath<SceneAsset>(GameScenePath) == null)
        {
            EditorUtility.DisplayDialog("İZ", "Sahneler yok. Önce \"İZ > 1. Sahneleri Kur\" menüsünü çalıştır.", "Tamam");
            return;
        }
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        M.LoadAssets();

        if (IZBatch.Active && !IZBatch.Overwrite)
        {
            EditorSceneManager.OpenScene(MenuScenePath);
            if (GameObject.Find("IZ Ağ") != null)
            {
                IZBatch.Log.Add("Bağlantı zaten vardı, dokunulmadı.");
                return;
            }
        }

        // ── giriş sahnesi ──
        Scene menu = EditorSceneManager.OpenScene(MenuScenePath);
        foreach (string name in OwnedMenu)
        {
            GameObject old = GameObject.Find(name);
            if (old != null) Object.DestroyImmediate(old);
        }

        // ağ yöneticisi
        GameObject netObject = new GameObject("IZ Ağ");
        NetworkManager nm = netObject.AddComponent<NetworkManager>();
        UnityTransport transport = netObject.AddComponent<UnityTransport>();
        if (nm.NetworkConfig == null) nm.NetworkConfig = new NetworkConfig();
        nm.NetworkConfig.NetworkTransport = transport;
        nm.NetworkConfig.EnableSceneManagement = true;
        nm.NetworkConfig.ConnectionApproval = false;
        netObject.AddComponent<IZNet>();

        // bağlantı odası durumu (sahneye yerleşik ağ nesnesi)
        GameObject lobbyObject = new GameObject("IZ Lobi");
        NetworkObject netObj = lobbyObject.AddComponent<NetworkObject>();
        lobbyObject.AddComponent<IZLobby>();

        IZLobbyUI ui = BuildLobbyCanvas();

        EditorSceneManager.MarkSceneDirty(menu);
        EditorSceneManager.SaveScene(menu);
        // sahneye yerleşik ağ nesnesinin kimliği sahne kaydedildikten sonra üretilir
        MethodInfo validate = typeof(NetworkObject).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        if (validate != null) validate.Invoke(netObj, null);
        EditorUtility.SetDirty(netObj);
        EditorSceneManager.SaveScene(menu);

        Selection.activeGameObject = netObject;
        IZBatch.Log.Add("Bağlantı kuruldu.");
        if (IZBatch.Active) return;
        EditorUtility.DisplayDialog("İZ bağlantı kuruldu",
            "Giriş sahnesine eklendi: IZ Ağ, IZ Lobi, IZ Lobi Canvas.\n\n" +
            "Önemli: Menüdeki Oyna paneli değişti. Bir kere \"İZ > 3. Menüyü Kur\" ile menüyü baştan kur.\n\n" +
            "Online (oda kodu) için proje Unity Cloud'a bağlı olmalı: Edit > Project Settings > Services.\n" +
            "Tek bilgisayarda denemek için: Window > Multiplayer > Multiplayer Play Mode > Player 2'yi aç.", "Tamam");
    }

    static IZLobbyUI BuildLobbyCanvas()
    {
        GameObject canvasObject = new GameObject("IZ Lobi Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.layer = 5;
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 60; // menünün (50) üstünde, intro'nun (100) altında
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        IZLobbyUI ui = canvasObject.AddComponent<IZLobbyUI>();

        RectTransform root = M.Stretch("Bağlantı Odası", canvasObject.transform);
        Image dim = M.Img(root, null, new Color(0, 0, 0, 0.86f), false);
        dim.raycastTarget = true;
        ui.group = root.gameObject.AddComponent<CanvasGroup>();

        RectTransform win = M.Rect("Pencere", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1300, 800));
        M.Img(win, M.sPanel, Color.white, true).raycastTarget = true;
        M.Img(M.Rect("Üst Çizgi", win, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 4)), null, M.Teal, false);
        M.Txt("Kod", win, M.fMono, "ARGOS  ·  EŞLEŞTİRME", 18, M.Teal, TextAnchor.MiddleLeft, M.TL, M.TL, new Vector2(48, -36), new Vector2(600, 28));
        M.Txt("Başlık", win, M.fTitle, "BAĞLANTI ODASI", 42, M.Light, TextAnchor.MiddleLeft, M.TL, M.TL, new Vector2(46, -70), new Vector2(700, 60));

        // oda kodu (sağ üst)
        Vector2 TR = new Vector2(1, 1);
        ui.codeTitle = M.Txt("Kod Başlık", win, M.fMono, "ODA KODU", 16, M.Dim, TextAnchor.MiddleRight, TR, new Vector2(1, 0.5f), new Vector2(-48, -40), new Vector2(500, 24));
        ui.codeValue = M.Txt("Kod Değeri", win, M.fMono, "······", 54, M.Light, TextAnchor.MiddleRight, TR, new Vector2(1, 0.5f), new Vector2(-46, -88), new Vector2(700, 66));
        Button copy = M.MakeButton(win, "KOPYALA", "KOD", TR, new Vector2(-248, -128), new Vector2(200, 46), 18);
        ui.copyButton = copy;
        ui.copyLabel = copy.GetComponent<IZButtonFx>().label;

        // iki denek kartı ve aralarındaki bağlantı çizgisi
        SubjectCard(win, new Vector2(48, -200), M.Teal, "DENEK 07", "ODAYI KURAN  ·  SUNUCU", out ui.status07, out ui.you07, out ui.dot07);
        SubjectCard(win, new Vector2(732, -200), M.Amber, "DENEK 13", "KATILAN  ·  İSTEMCİ", out ui.status13, out ui.you13, out ui.dot13);
        ui.link = M.Img(M.Rect("Bağlantı Çizgisi", win, M.TL, M.TL, new Vector2(0, 0.5f), new Vector2(568, -365), new Vector2(164, 4)), null, M.Dim, false);
        ui.linkLabel = M.Txt("Bağlantı Yazısı", win, M.fMono, "BEKLENİYOR", 15, M.Dim, TextAnchor.MiddleCenter, M.TL, new Vector2(0.5f, 0.5f), new Vector2(650, -340), new Vector2(164, 24));

        // geri sayım
        ui.countdown = M.Txt("Geri Sayım", win, M.fTitle, "", 100, M.Light, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -590), new Vector2(400, 120));
        ui.countdownSub = M.Txt("Geri Sayım Yazısı", win, M.fMono, "", 20, M.Teal, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -652), new Vector2(700, 30));

        // alt satır: AYRIL — açıklama — HAZIR
        Button leave = M.MakeButton(win, "AYRIL", "ESC", new Vector2(0, 0), new Vector2(48, 40), new Vector2(240, 66), 22);
        Bottom(leave, new Vector2(0, 0), new Vector2(48, 40));
        ui.leaveButton = leave;
        Button ready = M.MakeButton(win, "HAZIR", "↵", new Vector2(1, 0), new Vector2(-368, 40), new Vector2(320, 66), 26);
        Bottom(ready, new Vector2(1, 0), new Vector2(-368, 40));
        ui.readyButton = ready;
        ui.readyLabel = ready.GetComponent<IZButtonFx>().label;
        ui.info = M.Txt("Açıklama", win, M.fBody, "", 19, M.Body, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0.5f, 0.5f), new Vector2(0, 73), new Vector2(520, 60), true);

        Navigation navReady = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = leave, selectOnUp = copy };
        ready.navigation = navReady;
        Navigation navLeave = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = ready, selectOnUp = copy };
        leave.navigation = navLeave;
        Navigation navCopy = new Navigation { mode = Navigation.Mode.Explicit, selectOnDown = ready };
        copy.navigation = navCopy;

        root.gameObject.SetActive(false);
        return ui;
    }

    static void Bottom(Button button, Vector2 anchor, Vector2 pos)
    {
        RectTransform rect = (RectTransform)button.transform;
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = new Vector2(0, 0);
        rect.anchoredPosition = pos;
    }

    static void SubjectCard(RectTransform parent, Vector2 pos, Color role, string title, string roleLine,
        out Text status, out Text you, out Image dot)
    {
        RectTransform card = M.Rect("Kart " + title, parent, M.TL, M.TL, new Vector2(0, 1), pos, new Vector2(520, 330));
        M.Img(card, M.sButton, new Color(0.03f, 0.075f, 0.095f, 0.92f), true);
        M.Img(M.Rect("Rol Çizgisi", card, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 5)), null, role, false);
        M.Txt("Ad", card, M.fTitle, title, 52, M.Light, TextAnchor.MiddleLeft, M.TL, M.TL, new Vector2(30, -40), new Vector2(460, 70));
        M.Txt("Rol", card, M.fMono, roleLine, 17, M.Dim, TextAnchor.MiddleLeft, M.TL, M.TL, new Vector2(34, -116), new Vector2(460, 26));
        you = M.Txt("Sen", card, M.fMono, "◆ SEN", 18, role, TextAnchor.MiddleRight, new Vector2(1, 1), new Vector2(1, 0.5f), new Vector2(-28, -34), new Vector2(200, 26));
        M.Img(M.Rect("Ayırıcı", card, M.TL, M.TL, new Vector2(0, 0.5f), new Vector2(34, -180), new Vector2(452, 2)), null, new Color(role.r, role.g, role.b, 0.25f), false);
        dot = M.Img(M.Rect("Durum Işığı", card, M.TL, M.TL, new Vector2(0.5f, 0.5f), new Vector2(44, -250), new Vector2(18, 18)), M.sDot, M.Dim, false);
        status = M.Txt("Durum", card, M.fMono, "BEKLENİYOR", 30, M.Dim, TextAnchor.MiddleLeft, M.TL, new Vector2(0, 0.5f), new Vector2(68, -250), new Vector2(430, 44));
    }
}
