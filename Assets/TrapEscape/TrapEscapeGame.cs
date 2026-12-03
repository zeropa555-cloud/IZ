// ============================================================================
// İZ · TrapEscapeGame.cs
// Mekanik: İlk prototip (Tuzak Odası): bir oyuncu tuzak kurar, diğeri tuzakları görmeden odadan
//          kaçmaya çalışır.
// Neden:   İZ'den önceki sürüm; temel fikrin ilk denemesi olarak projede referans için duruyor.
// ============================================================================

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class TrapEscapeGame : MonoBehaviour
{
    public enum Phase { StartMenu, PlaceTraps, Handoff, Running, Won, Lost }
    public enum TrapKind { Spike, PressurePlate, SwingBlade }

    [Header("Scene links")]
    [SerializeField] Transform roomRoot;
    [SerializeField] TrapRunnerController runner;
    [SerializeField] Camera gameCamera;
    [Header("Room bounds")]
    [SerializeField] Bounds roomBounds;
    [SerializeField] float floorY;
    [Header("Round settings")]
    [SerializeField] int startingBudget = 10;
    [SerializeField] int startingLives = 3;
    [SerializeField] float roundTimeLimit = 40f;
    [SerializeField] int requiredCards = 3;

    readonly List<PlacedTrap> traps = new List<PlacedTrap>();
    readonly List<EscapeKeyCard> keyCards = new List<EscapeKeyCard>();
    Phase phase = Phase.StartMenu;
    TrapKind selectedTrap = TrapKind.Spike;
    int budget;
    int lives;
    bool invulnerable;
    float invulnerableUntil;
    float runStartedAt;
    string endMessage = "";
    string objectiveHint = "";
    float objectiveHintUntil;
    int collectedCards;
    [SerializeField] Vector3 runnerSpawn;
    [SerializeField] Vector3 exitPosition;
    GUIStyle titleStyle, textStyle, smallStyle, buttonStyle, secondaryButtonStyle;
    GUIStyle panelStyle, cardStyle, selectedCardStyle, cardTitleStyle, badgeStyle;
    Texture2D panelTexture;
    Texture2D hudPanelTexture;
    ExitProgressConsole[] exitConsoles;
    float PlacementPanelWidth => Mathf.Min(330f, Mathf.Max(240f, Screen.width * 0.25f));

    public Phase CurrentPhase => phase;
    public float FloorY => floorY;

    void Awake()
    {
        budget = startingBudget;
        lives = startingLives;
        hudPanelTexture = Resources.Load<Texture2D>("BlindStepHudPanel");
        exitConsoles = FindObjectsByType<ExitProgressConsole>(FindObjectsSortMode.None);
        if (gameCamera == null) gameCamera = Camera.main;
        if (runner != null) runner.SetMovementEnabled(false);
        ConfigurePlacementCamera();
        RefreshExitDisplays();
    }

    void Update()
    {
        if (phase == Phase.Running && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            ReturnToPlacement();

        if (phase == Phase.Running && Time.time - runStartedAt >= roundTimeLimit)
        {
            endMessage = "Süre doldu. Bu turda çıkışa yetişemedin.";
            phase = Phase.Lost;
            if (runner != null) { runner.SetMovementEnabled(false); runner.SetFirstPersonView(false); }
        }

        if (invulnerable && Time.time >= invulnerableUntil) invulnerable = false;
    }

    void ConfigurePlacementCamera()
    {
        if (gameCamera == null) return;
        float panelWidth = PlacementPanelWidth + 20f;
        float viewportLeft = Mathf.Clamp01(panelWidth / Mathf.Max(1f, Screen.width));
        gameCamera.rect = new Rect(viewportLeft, 0f, 1f - viewportLeft, 1f);
        gameCamera.aspect = Mathf.Max(0.5f, Screen.width * (1f - viewportLeft) / Mathf.Max(1f, Screen.height));
        gameCamera.orthographic = true;
        float aspect = Mathf.Max(0.5f, gameCamera.aspect);
        float fitDepth = roomBounds.size.z * 0.48f;
        float fitWidth = roomBounds.size.x / (2f * aspect) * 1.08f;
        gameCamera.orthographicSize = Mathf.Max(fitDepth, fitWidth, 3f);
        float verticalOffset = roomBounds.size.z * 0.9f;
        float backOffset = roomBounds.size.z * 0.29f;
        Vector3 cameraPosition = new Vector3(roomBounds.center.x, floorY + verticalOffset, roomBounds.center.z - backOffset);
        Vector3 lookTarget = new Vector3(roomBounds.center.x, floorY + 0.8f, roomBounds.center.z);
        gameCamera.transform.SetPositionAndRotation(cameraPosition, Quaternion.LookRotation(lookTarget - cameraPosition));
    }

    void TryPlaceAtPointer(Vector2 screenPointer)
    {
        Ray ray = gameCamera.ScreenPointToRay(screenPointer);
        Plane floorPlane = new Plane(Vector3.up, new Vector3(0f, floorY, 0f));
        if (!floorPlane.Raycast(ray, out float distance)) return;
        Vector3 point = ray.GetPoint(distance);
        const float wallMargin = 0.2f;
        if (point.x < roomBounds.min.x + wallMargin || point.x > roomBounds.max.x - wallMargin ||
            point.z < roomBounds.min.z + wallMargin || point.z > roomBounds.max.z - wallMargin) return;
        point.y = floorY;

        if (Vector3.Distance(point, runnerSpawn) < 0.8f || Vector3.Distance(point, exitPosition) < 0.8f) return;
        foreach (PlacedTrap existing in traps)
            if (existing != null && Vector3.Distance(point, existing.transform.position) < 0.85f) return;

        int cost = CostOf(selectedTrap);
        if (budget < cost) return;
        PlacedTrap placed = CreateTrap(selectedTrap, point);
        if (placed == null) return;
        traps.Add(placed);
        budget -= cost;
    }

    int CostOf(TrapKind kind) => kind == TrapKind.SwingBlade ? 4 : 3;

    PlacedTrap CreateTrap(TrapKind kind, Vector3 position)
    {
        GameObject root = new GameObject(kind.ToString());
        root.transform.position = position;
        BoxCollider trigger = root.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        Vector3 visualOffset = Vector3.zero;
        switch (kind)
        {
            case TrapKind.Spike:
                trigger.center = new Vector3(0f, 0.45f, 0f);
                trigger.size = new Vector3(1.25f, 0.9f, 1.25f);
                CreateBox(root.transform, "Spike base", new Vector3(0f, 0.08f, 0f), new Vector3(1.3f, 0.16f, 1.3f), new Color(0.27f, 0.23f, 0.18f));
                for (int x = -1; x <= 1; x++)
                    for (int z = -1; z <= 1; z++) CreateSpike(root.transform, new Vector3(x * 0.38f, 0.28f, z * 0.38f));
                break;
            case TrapKind.PressurePlate:
                trigger.center = new Vector3(0f, 0.18f, 0f);
                trigger.size = new Vector3(1.25f, 0.36f, 1.25f);
                CreateBox(root.transform, "Pressure plate", new Vector3(0f, 0.08f, 0f), new Vector3(1.2f, 0.12f, 1.2f), new Color(0.75f, 0.35f, 0.07f));
                break;
            default:
                trigger.center = new Vector3(0f, 1.25f, 0f);
                trigger.size = new Vector3(1.8f, 2.4f, 0.65f);
                CreateBox(root.transform, "Blade pivot", new Vector3(0f, 2.35f, 0f), new Vector3(0.18f, 0.18f, 0.18f), new Color(0.37f, 0.23f, 0.12f));
                GameObject blade = CreateBox(root.transform, "Swinging blade", new Vector3(0f, 1.35f, 0f), new Vector3(1.5f, 0.25f, 0.25f), new Color(0.55f, 0.57f, 0.6f));
                blade.AddComponent<SwingTrapVisual>();
                break;
        }
        PlacedTrap trap = root.AddComponent<PlacedTrap>();
        trap.Initialize(this, true);
        return trap;
    }

    GameObject CreateBox(Transform parent, string objectName, Vector3 localPosition, Vector3 scale, Color color)
    {
        GameObject item = GameObject.CreatePrimitive(PrimitiveType.Cube);
        item.name = objectName;
        item.transform.SetParent(parent, false);
        item.transform.localPosition = localPosition;
        item.transform.localScale = scale;
        Collider collider = item.GetComponent<Collider>();
        if (collider != null) Destroy(collider);
        ApplyColor(item, color);
        return item;
    }

    void CreateSpike(Transform parent, Vector3 localPosition)
    {
        GameObject spike = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        spike.name = "Spike";
        spike.transform.SetParent(parent, false);
        spike.transform.localPosition = localPosition;
        spike.transform.localScale = new Vector3(0.16f, 0.3f, 0.16f);
        Collider collider = spike.GetComponent<Collider>();
        if (collider != null) Destroy(collider);
        ApplyColor(spike, new Color(0.67f, 0.68f, 0.7f));
    }

    void ApplyColor(GameObject target, Color color)
    {
        Renderer renderer = target.GetComponent<Renderer>();
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (renderer == null || shader == null) return;
        Material material = new Material(shader) { color = color };
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
        renderer.material = material;
    }

    void OnGUI()
    {
        EnsureStyles();
        if (phase == Phase.StartMenu) DrawStartMenu();
        else if (phase == Phase.PlaceTraps)
        {
            Event current = Event.current;
            if (current.type == EventType.MouseDown && current.button == 0)
            {
                Vector2 pointer = new Vector2(current.mousePosition.x,
                    Screen.height - current.mousePosition.y);
                if (gameCamera != null && gameCamera.pixelRect.Contains(pointer))
                {
                    TryPlaceAtPointer(pointer);
                    current.Use();
                }
            }
            DrawPlacementUI();
        }
        else if (phase == Phase.Handoff) DrawHandoffUI();
        else if (phase == Phase.Running) DrawRunHUD();
        else DrawEndScreen();
    }

    void DrawStartMenu()
    {
        DrawBackdrop(new Color(0.025f, 0.045f, 0.065f, 0.88f));
        float panelWidth = Mathf.Min(620f, Screen.width - 36f);
        float panelHeight = Mathf.Min(440f, Screen.height - 36f);
        Rect panel = new Rect((Screen.width - panelWidth) * 0.5f, (Screen.height - panelHeight) * 0.5f, panelWidth, panelHeight);
        DrawPanel(panel);
        DrawHudArtwork(panel, 28f, 50f, 400f);
        DrawAccent(new Rect(panel.x + 26f, panel.y + 24f, panel.width - 52f, 4f));

        GUIStyle eyebrow = new GUIStyle(smallStyle) { alignment = TextAnchor.MiddleCenter, fontSize = 12, fontStyle = FontStyle.Bold };
        GUIStyle logo = new GUIStyle(titleStyle) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.Clamp((int)(panelWidth * 0.105f), 42, 64), fontStyle = FontStyle.Bold };
        GUIStyle intro = new GUIStyle(textStyle) { alignment = TextAnchor.MiddleCenter, fontSize = 16, wordWrap = true };
        GUIStyle instruction = new GUIStyle(smallStyle) { alignment = TextAnchor.MiddleCenter, fontSize = 12, wordWrap = true };
        eyebrow.normal.textColor = new Color(0.39f, 0.89f, 0.82f);
        logo.normal.textColor = new Color(0.91f, 0.95f, 0.93f);
        intro.normal.textColor = new Color(0.77f, 0.84f, 0.85f);
        instruction.normal.textColor = new Color(0.65f, 0.74f, 0.77f);

        GUI.Label(new Rect(panel.x + 28f, panel.y + 28f, panel.width - 56f, 24f), "İKİ OYUNCULU KAÇIŞ OYUNU", eyebrow);
        logo.fontSize = Mathf.Clamp((int)(panelWidth * 0.08f), 42, 52);
        GUI.Label(new Rect(panel.x + 26f, panel.y + 78f, panel.width - 52f, 56f), "BLIND STEP", logo);
        GUI.Label(new Rect(panel.x + 54f, panel.y + 164f, panel.width - 108f, 58f), "Bir oyuncu yolu kurar. Diğeri tuzakları göremeden çıkışı bulur.", intro);

        float infoY = panel.y + panel.height - 150f;
        Rect infoCard = new Rect(panel.x + 34f, infoY, panel.width - 68f, 52f);
        DrawPanel(infoCard, new Color(0.035f, 0.10f, 0.13f, 1f));
        GUI.Label(new Rect(infoCard.x + 12f, infoCard.y + 5f, infoCard.width - 24f, 20f), "OYUNCU 2   Tuzakları yerleştirir", cardTitleStyle);
        GUI.Label(new Rect(infoCard.x + 12f, infoCard.y + 27f, infoCard.width - 24f, 18f), "OYUNCU 1   Kartları topla, çıkışa ulaş", smallStyle);

        Rect startButton = new Rect(panel.x + 34f, panel.y + panel.height - 84f, panel.width - 68f, 48f);
        GUI.color = new Color(0.16f, 0.59f, 0.53f, 1f);
        GUI.DrawTexture(startButton, Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUIStyle startLabel = new GUIStyle(buttonStyle) { alignment = TextAnchor.MiddleCenter, fontSize = 15 };
        startLabel.normal.textColor = Color.white;
        startLabel.hover.textColor = Color.white;
        startLabel.active.textColor = Color.white;
        if (GUI.Button(startButton, GUIContent.none, buttonStyle))
        {
            phase = Phase.PlaceTraps;
            ConfigurePlacementCamera();
        }
        GUI.Label(startButton, "OYUNA BAŞLA    →", startLabel);
        GUI.Label(new Rect(panel.x + 30f, panel.y + panel.height - 30f, panel.width - 60f, 18f), "Aynı bilgisayarda, sırayla oynayın", instruction);
    }

    void DrawPlacementUI()
    {
        GUI.enabled = true;
        float panelHeight = Mathf.Min(Screen.height - 24f, 490f);
        Rect panelRect = new Rect(12f, 12f, PlacementPanelWidth, panelHeight);
        DrawPanel(new Rect(0f, 0f, PlacementPanelWidth + 18f, Screen.height), new Color(0.035f, 0.065f, 0.08f, 1f));
        DrawPanel(panelRect);
        DrawHudArtwork(panelRect, 28f, 4f, 270f);
        DrawAccent(new Rect(panelRect.x, panelRect.y, panelRect.width, 4f));
        float left = panelRect.x + 14f;
        float width = panelRect.width - 28f;
        float y = panelRect.y + 10f;
        GUI.color = Color.white;
        GUIStyle brandStyle = new GUIStyle(smallStyle) { alignment = TextAnchor.MiddleLeft, fontSize = 10, wordWrap = false };
        GUI.Label(new Rect(left, y, width - 18f, 18f), "BLIND STEP   ·   OYUNCU 2", brandStyle);
        GUIStyle sectionTitle = new GUIStyle(titleStyle) { fontSize = 15, wordWrap = false };
        GUI.Label(new Rect(left, y + 72f, width - 58f, 24f), "TUZAK KURULUMU", sectionTitle);
        GUI.Label(new Rect(panelRect.xMax - 56f, y + 72f, 42f, 24f), $"{traps.Count:00}", badgeStyle);
        y += 98f;
        GUIStyle instructionStyle = new GUIStyle(textStyle) { fontSize = 12, alignment = TextAnchor.MiddleLeft, wordWrap = false };
        GUI.Label(new Rect(left, y, width, 22f), "Tuzak seç, zemine tıkla.", instructionStyle);
        y += 23f;
        DrawTrapButton(new Rect(left, y, width, 44f), TrapKind.Spike, "Zemin sivrisi", "Basınca devreye girer", 3);
        y += 47f;
        DrawTrapButton(new Rect(left, y, width, 44f), TrapKind.PressurePlate, "Basınç plakası", "Temasta hasar verir", 3);
        y += 47f;
        DrawTrapButton(new Rect(left, y, width, 44f), TrapKind.SwingBlade, "Sarkaç bıçak", "Geniş alanı süpürür", 4);
        y += 48f;
        GUIStyle budgetCaption = new GUIStyle(smallStyle) { alignment = TextAnchor.MiddleLeft, fontSize = 10, wordWrap = false };
        GUIStyle budgetValue = new GUIStyle(badgeStyle) { alignment = TextAnchor.MiddleRight, fontSize = 10, wordWrap = false };
        GUI.Label(new Rect(left, y, width - 58f, 18f), "KURULUM BÜTÇESİ", budgetCaption);
        GUI.Label(new Rect(panelRect.xMax - 64f, y, 50f, 18f), $"{budget}/{startingBudget}", budgetValue);
        y += 19f;
        Rect progressRect = new Rect(left, y, width, 6f);
        GUI.color = new Color(0.12f, 0.16f, 0.23f, 1f);
        GUI.DrawTexture(progressRect, Texture2D.whiteTexture);
        GUI.color = new Color(1f, 0.68f, 0.24f, 1f);
        float progress = startingBudget <= 0 ? 0f : (float)budget / startingBudget;
        GUI.DrawTexture(new Rect(progressRect.x, progressRect.y, progressRect.width * progress, progressRect.height), Texture2D.whiteTexture);
        GUI.color = Color.white;
        float footerTop = Mathf.Max(progressRect.yMax + 12f, panelRect.yMax - 92f);
        Rect readyRect = new Rect(left, footerTop, width, 42f);
        GUI.color = new Color(0.08f, 0.44f, 0.40f, 1f);
        GUI.DrawTexture(readyRect, Texture2D.whiteTexture);
        GUI.color = Color.white;
        bool readyPressed = GUI.Button(readyRect, GUIContent.none, GUIStyle.none);
        GUIStyle readyLabel = new GUIStyle(buttonStyle) { alignment = TextAnchor.MiddleCenter, fontSize = 12, wordWrap = false };
        readyLabel.normal.textColor = Color.white;
        GUI.Label(readyRect, "TUZAKLARI KİLİTLE  →", readyLabel);
        if (readyPressed)
        {
            if (traps.Count > 0) phase = Phase.Handoff;
        }
        Rect resetRect = new Rect(left, readyRect.yMax + 6f, width, secondaryButtonStyle.fixedHeight);
        GUI.color = new Color(0.055f, 0.12f, 0.15f, 1f);
        GUI.DrawTexture(resetRect, Texture2D.whiteTexture);
        GUI.color = Color.white;
        bool resetPressed = GUI.Button(resetRect, GUIContent.none, GUIStyle.none);
        GUIStyle resetLabel = new GUIStyle(secondaryButtonStyle) { alignment = TextAnchor.MiddleCenter, wordWrap = false };
        resetLabel.normal.textColor = new Color(0.78f, 0.88f, 0.88f);
        GUI.Label(resetRect, "Kurulumu sıfırla", resetLabel);
        if (resetPressed) ResetPlacement();
    }

    void DrawTrapButton(Rect cardRect, TrapKind kind, string label, string description, int cost)
    {
        bool selected = selectedTrap == kind;
        GUI.color = selected ? new Color(0.07f, 0.31f, 0.29f, 1f) : new Color(0.07f, 0.16f, 0.19f, 1f);
        GUI.DrawTexture(cardRect, Texture2D.whiteTexture);
        GUI.color = Color.white;
        if (GUI.Button(cardRect, GUIContent.none, GUIStyle.none)) selectedTrap = kind;
        GUIStyle trapLabelStyle = new GUIStyle(cardTitleStyle) { fontSize = 12, wordWrap = false };
        GUIStyle trapDescriptionStyle = new GUIStyle(smallStyle) { fontSize = 9, wordWrap = false };
        trapLabelStyle.alignment = TextAnchor.MiddleLeft;
        trapDescriptionStyle.alignment = TextAnchor.MiddleLeft;
        float textWidth = Mathf.Max(90f, cardRect.width - 88f);
        GUI.Label(new Rect(cardRect.x + 12f, cardRect.y + 2f, textWidth, 19f), label, trapLabelStyle);
        GUI.Label(new Rect(cardRect.x + 12f, cardRect.y + 21f, textWidth, 17f), description, trapDescriptionStyle);
        GUIStyle costStyle = new GUIStyle(badgeStyle) { alignment = TextAnchor.MiddleCenter, fontSize = 10, wordWrap = false };
        GUI.Label(new Rect(cardRect.xMax - 60f, cardRect.y + 8f, 48f, 26f), $"{cost} P", costStyle);
    }

    void DrawBackdrop(Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    void DrawPanel(Rect rect, Color? overrideColor = null)
    {
        GUI.color = overrideColor ?? new Color(0.025f, 0.065f, 0.085f, 0.98f);
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = new Color(0.16f, 0.48f, 0.47f, 0.8f);
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 1f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.yMax - 1f, rect.width, 1f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y, 1f, rect.height), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(rect.xMax - 1f, rect.y, 1f, rect.height), Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    void DrawAccent(Rect rect)
    {
        GUI.color = new Color(0.24f, 0.83f, 0.75f, 1f);
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    void DrawHudArtwork(Rect panelRect, float horizontalInset, float topOffset, float maxWidth)
    {
        if (hudPanelTexture == null) return;
        float width = Mathf.Min(panelRect.width - horizontalInset * 2f, maxWidth);
        float height = width * (192f / 680f);
        Rect artwork = new Rect(panelRect.center.x - width * 0.5f, panelRect.y + topOffset, width, height);
        GUI.DrawTexture(artwork, hudPanelTexture, ScaleMode.StretchToFill, true);
    }

    void DrawHandoffUI()
    {
        DrawBackdrop(new Color(0.035f, 0.045f, 0.065f, 0.98f));
        Rect panel = new Rect(Screen.width * 0.18f, Screen.height * 0.2f, Screen.width * 0.64f, Screen.height * 0.6f);
        DrawPanel(panel);
        DrawHudArtwork(panel, 28f, 20f, 420f);
        GUIStyle heading = new GUIStyle(titleStyle) { alignment = TextAnchor.MiddleCenter, fontSize = 24 };
        GUI.Label(new Rect(panel.x + 24f, panel.y + 150f, panel.width - 48f, 42f), "EKRANI OYUNCU 1'E DEVRET", heading);
        GUI.Label(new Rect(panel.x + 44f, panel.y + 202f, panel.width - 88f, 48f),
            "Tuzaklar gizlendi. Oyuncu 1 hazır olduğunda kaçış turunu başlatın.", textStyle);
        Rect start = new Rect(panel.x + 42f, panel.y + panel.height - 92f, panel.width - 84f, 44f);
        if (GUI.Button(start, "OYUNCU 1 HAZIR · TURU BAŞLAT", buttonStyle)) StartRun();
        Rect back = new Rect(panel.x + 42f, start.yMax + 8f, panel.width - 84f, 34f);
        if (GUI.Button(back, "Tuzak yerleşimine dön", secondaryButtonStyle)) phase = Phase.PlaceTraps;
    }

    void DrawRunHUD()
    {
        float remaining = Mathf.Max(0f, roundTimeLimit - (Time.time - runStartedAt));
        float hudWidth = Mathf.Min(350f, Screen.width - 24f);
        float hudHeight = hudWidth * (192f / 680f);
        Rect hud = new Rect(12f, 12f, hudWidth, hudHeight);
        if (hudPanelTexture != null)
            GUI.DrawTexture(hud, hudPanelTexture, ScaleMode.StretchToFill, true);
        else
            DrawPanel(hud);

        float scale = hudWidth / 350f;
        GUIStyle hudBrand = new GUIStyle(smallStyle) { fontStyle = FontStyle.Bold, fontSize = Mathf.Clamp(Mathf.RoundToInt(11f * scale), 9, 12) };
        hudBrand.normal.textColor = new Color(0.39f, 0.89f, 0.82f);
        GUI.Label(new Rect(hud.x + 18f * scale, hud.y + 5f * scale, hud.width - 36f * scale, 13f * scale), "BLIND STEP  ·  KAÇIŞ", hudBrand);

        GUIStyle timerStyle = new GUIStyle(titleStyle) { fontSize = Mathf.RoundToInt(23f * scale), fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
        timerStyle.normal.textColor = remaining <= 15f ? new Color(1f, 0.42f, 0.32f) : Color.white;
        GUI.Label(new Rect(hud.x + 18f * scale, hud.y + 28f * scale, hud.width * 0.48f, 30f * scale), $"{Mathf.CeilToInt(remaining) / 60:00}:{Mathf.CeilToInt(remaining) % 60:00}", timerStyle);

        GUIStyle livesStyle = new GUIStyle(cardTitleStyle) { alignment = TextAnchor.MiddleRight, fontSize = Mathf.RoundToInt(13f * scale) };
        livesStyle.normal.textColor = new Color(1f, 0.72f, 0.50f);
        GUI.Label(new Rect(hud.x + hud.width * 0.53f, hud.y + 31f * scale, hud.width * 0.39f, 24f * scale), $"CAN  {lives}/{startingLives}", livesStyle);

        GUIStyle cardsStyle = new GUIStyle(smallStyle) { fontSize = Mathf.RoundToInt(10f * scale), fontStyle = FontStyle.Bold };
        cardsStyle.normal.textColor = new Color(0.77f, 0.85f, 0.85f);
        GUI.Label(new Rect(hud.x + 18f * scale, hud.y + 68f * scale, hud.width * 0.48f, 17f * scale), $"KARTLAR  {collectedCards}/{requiredCards}", cardsStyle);
        GUIStyle controlsStyle = new GUIStyle(smallStyle) { fontSize = Mathf.RoundToInt(9f * scale), wordWrap = false };
        controlsStyle.normal.textColor = new Color(0.77f, 0.85f, 0.85f);
        GUI.Label(new Rect(hud.x + 18f * scale, hud.y + 87f * scale, hud.width - 36f * scale, 13f * scale), "WASD: hareket   ·   Fare: bakış   ·   Esc: geri dön", controlsStyle);
        Rect progress = new Rect(hud.x + hud.width * 0.54f, hud.y + 77f * scale, hud.width * 0.38f, 5f * scale);
        GUI.color = new Color(0.35f, 0.54f, 0.55f, 0.7f);
        GUI.DrawTexture(progress, Texture2D.whiteTexture);
        GUI.color = new Color(0.35f, 0.91f, 0.82f, 1f);
        float fill = requiredCards <= 0 ? 0f : Mathf.Clamp01((float)collectedCards / requiredCards);
        GUI.DrawTexture(new Rect(progress.x, progress.y, progress.width * fill, progress.height), Texture2D.whiteTexture);
        GUI.color = Color.white;
        if (Time.time < objectiveHintUntil)
        {
            GUIStyle hintStyle = new GUIStyle(titleStyle) { alignment = TextAnchor.MiddleCenter };
            Rect hintRect = new Rect(Screen.width * 0.5f - Mathf.Min(360f, Screen.width * 0.38f), hud.yMax + 8f,
                Mathf.Min(720f, Screen.width * 0.76f), 48f);
            DrawPanel(hintRect, new Color(0.055f, 0.085f, 0.105f, 0.97f));
            GUI.Label(hintRect, objectiveHint, hintStyle);
        }
    }

    void DrawEndScreen()
    {
        bool won = phase == Phase.Won;
        DrawBackdrop(won ? new Color(0.02f, 0.045f, 0.055f, 0.84f) : new Color(0.035f, 0.035f, 0.045f, 0.88f));
        float panelWidth = Mathf.Min(680f, Screen.width - 40f);
        float panelHeight = Mathf.Min(480f, Screen.height - 40f);
        Rect panel = new Rect((Screen.width - panelWidth) * 0.5f, (Screen.height - panelHeight) * 0.5f, panelWidth, panelHeight);
        DrawPanel(panel);
        DrawHudArtwork(panel, 24f, 28f, 420f);
        DrawAccent(new Rect(panel.x + 28f, panel.y + 24f, panel.width - 56f, 4f));

        GUIStyle kicker = new GUIStyle(smallStyle) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = 12 };
        kicker.normal.textColor = won ? new Color(0.39f, 0.89f, 0.82f) : new Color(1f, 0.70f, 0.46f);
        GUIStyle heading = new GUIStyle(titleStyle) { alignment = TextAnchor.MiddleCenter, fontSize = Mathf.Clamp((int)(panelWidth * 0.07f), 34, 48), fontStyle = FontStyle.Bold };
        heading.normal.textColor = won ? new Color(0.53f, 0.96f, 0.79f) : new Color(1f, 0.82f, 0.69f);
        GUIStyle subtitle = new GUIStyle(textStyle) { alignment = TextAnchor.MiddleCenter, fontSize = 15, wordWrap = true };
        subtitle.normal.textColor = new Color(0.78f, 0.85f, 0.86f);

        GUI.Label(new Rect(panel.x + 30f, panel.y + 32f, panel.width - 60f, 22f), won ? "GÖREV TAMAMLANDI" : "KAÇIŞ SONLANDI", kicker);
        GUI.Label(new Rect(panel.x + 30f, panel.y + 62f, panel.width - 60f, 54f), won ? "ÇIKIŞA ULAŞTIN" : "TUR BİTTİ", heading);
        GUI.Label(new Rect(panel.x + 52f, panel.y + 142f, panel.width - 104f, 48f), won ? "Tüm erişim kartlarını topladın ve tuzaklı odadan kurtuldun." : endMessage, subtitle);

        float gap = 12f;
        float cardWidth = (panel.width - 72f - gap * 2f) / 3f;
        float cardY = panel.y + 220f;
        float elapsed = Mathf.Clamp(Time.time - runStartedAt, 0f, roundTimeLimit);
        DrawResultCard(new Rect(panel.x + 24f, cardY, cardWidth, 82f), "SÜRE", $"{Mathf.FloorToInt(elapsed / 60f):00}:{Mathf.FloorToInt(elapsed % 60f):00}");
        DrawResultCard(new Rect(panel.x + 24f + cardWidth + gap, cardY, cardWidth, 82f), "KARTLAR", $"{collectedCards} / {requiredCards}");
        DrawResultCard(new Rect(panel.x + 24f + (cardWidth + gap) * 2f, cardY, cardWidth, 82f), "KALAN CAN", $"{lives} / {startingLives}");

        Rect replay = new Rect(panel.x + 44f, panel.y + panel.height - 82f, panel.width - 88f, 48f);
        GUI.color = new Color(0.16f, 0.59f, 0.53f, 1f);
        GUI.DrawTexture(replay, Texture2D.whiteTexture);
        GUI.color = Color.white;
        if (GUI.Button(replay, GUIContent.none, buttonStyle)) ResetPlacement();
        GUIStyle replayLabel = new GUIStyle(buttonStyle) { alignment = TextAnchor.MiddleCenter, fontSize = 14 };
        replayLabel.normal.textColor = Color.white;
        GUI.Label(replay, "YENİ TUR   ·   TUZAKLARI YENİDEN KUR", replayLabel);
    }

    void DrawResultCard(Rect rect, string label, string value)
    {
        DrawPanel(rect, new Color(0.035f, 0.10f, 0.13f, 1f));
        GUIStyle labelStyle = new GUIStyle(smallStyle) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = 11 };
        labelStyle.normal.textColor = new Color(0.65f, 0.77f, 0.78f);
        GUIStyle valueStyle = new GUIStyle(cardTitleStyle) { alignment = TextAnchor.MiddleCenter, fontSize = 20, fontStyle = FontStyle.Bold };
        valueStyle.normal.textColor = new Color(0.94f, 0.79f, 0.53f);
        GUI.Label(new Rect(rect.x + 6f, rect.y + 12f, rect.width - 12f, 18f), label, labelStyle);
        GUI.Label(new Rect(rect.x + 6f, rect.y + 32f, rect.width - 12f, 34f), value, valueStyle);
    }

    void EnsureStyles()
    {
        if (titleStyle != null)
        {
            titleStyle.normal.textColor = Color.white;
            titleStyle.focused.textColor = Color.white;
            textStyle.normal.textColor = Color.white;
            textStyle.focused.textColor = Color.white;
            smallStyle.normal.textColor = Color.white;
            smallStyle.focused.textColor = Color.white;
            cardTitleStyle.normal.textColor = Color.white;
            badgeStyle.normal.textColor = new Color(1f, 0.75f, 0.32f);
            return;
        }
        titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, wordWrap = true };
        textStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true };
        smallStyle = new GUIStyle(GUI.skin.label) { fontSize = 11, wordWrap = true };
        cardTitleStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, wordWrap = true };
        badgeStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        titleStyle.normal.textColor = Color.white;
        titleStyle.focused.textColor = Color.white;
        textStyle.normal.textColor = Color.white;
        textStyle.focused.textColor = textStyle.normal.textColor;
        smallStyle.normal.textColor = Color.white;
        cardTitleStyle.normal.textColor = Color.white;
        badgeStyle.normal.textColor = new Color(1f, 0.75f, 0.32f);
        buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 12, fontStyle = FontStyle.Bold, wordWrap = true, fixedHeight = 40 };
        buttonStyle.normal.textColor = Color.white;
        buttonStyle.hover.textColor = Color.white;
        buttonStyle.active.textColor = Color.white;
        secondaryButtonStyle = new GUIStyle(GUI.skin.button) { fontSize = 11, fixedHeight = 30 };
        secondaryButtonStyle.normal.textColor = new Color(0.74f, 0.79f, 0.85f);
        panelStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(16, 16, 16, 16) };
        panelTexture = new Texture2D(1, 1);
        panelTexture.SetPixel(0, 0, new Color(0.055f, 0.085f, 0.105f, 0.98f));
        panelTexture.Apply();
        panelStyle.normal.background = panelTexture;
        cardStyle = new GUIStyle(GUI.skin.box) { padding = new RectOffset(8, 8, 2, 2), fixedHeight = 36 };
        selectedCardStyle = new GUIStyle(cardStyle);
        SetSolidBackground(cardStyle, new Color(0.035f, 0.10f, 0.13f, 1f));
        SetSolidBackground(selectedCardStyle, new Color(0.055f, 0.25f, 0.24f, 1f));
        SetSolidBackground(buttonStyle, new Color(0.08f, 0.44f, 0.40f, 1f));
        SetSolidBackground(secondaryButtonStyle, new Color(0.045f, 0.105f, 0.13f, 1f));
    }

    void SetSolidBackground(GUIStyle style, Color color)
    {
        Texture2D texture = new Texture2D(1, 1);
        texture.SetPixel(0, 0, color);
        texture.Apply();
        style.normal.background = texture;
        style.hover.background = texture;
        style.active.background = texture;
        style.focused.background = texture;
    }

    void StartRun()
    {
        phase = Phase.Running;
        lives = startingLives;
        invulnerable = false;
        endMessage = "";
        runStartedAt = Time.time;
        collectedCards = 0;
        objectiveHint = "WASD ile ilerle · Fareyle bak · Kartları bul ve çıkışa ulaş";
        objectiveHintUntil = Time.time + 4f;
        SpawnKeyCards();
        RefreshExitDisplays();
        foreach (PlacedTrap trap in traps) if (trap != null) trap.SetVisible(false);
        if (runner != null)
        {
            runner.SetSpawn(runnerSpawn, Quaternion.identity);
            runner.SetFirstPersonView(true);
            runner.SetMovementEnabled(true);
        }
        ConfigureRunCamera();
    }

    void ConfigureRunCamera()
    {
        if (gameCamera == null || runner == null) return;
        gameCamera.rect = new Rect(0f, 0f, 1f, 1f);
        gameCamera.ResetAspect();
        gameCamera.orthographic = false;
        gameCamera.fieldOfView = 74f;
        gameCamera.nearClipPlane = 0.03f;
        gameCamera.transform.SetPositionAndRotation(GetRunCameraPosition(), GetRunCameraRotation());
    }

    void SpawnKeyCards()
    {
        foreach (EscapeKeyCard oldCard in keyCards) if (oldCard != null) Destroy(oldCard.gameObject);
        keyCards.Clear();
        List<Vector3> positions = new List<Vector3>();
        float minX = roomBounds.min.x + 0.7f;
        float maxX = roomBounds.max.x - 0.7f;
        float minZ = roomBounds.min.z + 0.7f;
        float maxZ = roomBounds.max.z - 0.7f;
        float targetSpacing = Mathf.Clamp(Mathf.Min(roomBounds.size.x, roomBounds.size.z) * 0.28f, 1.15f, 2f);
        for (int i = 0; i < requiredCards; i++)
        {
            Vector3 bestPosition = new Vector3(roomBounds.center.x, floorY + 0.7f, roomBounds.center.z);
            float bestClearance = -1f;
            for (int attempt = 0; attempt < 80; attempt++)
            {
                Vector3 candidate = new Vector3(Random.Range(minX, maxX), floorY + 0.7f, Random.Range(minZ, maxZ));
                float clearance = Mathf.Min(Vector3.Distance(candidate, runnerSpawn), Vector3.Distance(candidate, exitPosition));
                foreach (PlacedTrap trap in traps)
                    if (trap != null) clearance = Mathf.Min(clearance, Vector3.Distance(candidate, trap.transform.position));
                foreach (Vector3 placedCard in positions)
                    clearance = Mathf.Min(clearance, Vector3.Distance(candidate, placedCard));

                if (clearance > bestClearance)
                {
                    bestClearance = clearance;
                    bestPosition = candidate;
                }
                if (clearance >= targetSpacing) break;
            }

            Vector3 position = bestPosition;
            positions.Add(position);
            GameObject cardObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cardObject.name = $"AccessCard_{i + 1}";
            cardObject.transform.position = position;
            cardObject.transform.localScale = new Vector3(0.32f, 0.08f, 0.22f);
            Collider pickupCollider = cardObject.GetComponent<Collider>();
            pickupCollider.isTrigger = true;
            Rigidbody body = cardObject.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            ApplyColor(cardObject, new Color(0.15f, 0.95f, 0.83f));
            EscapeKeyCard pickup = cardObject.AddComponent<EscapeKeyCard>();
            pickup.Initialize(this);
            keyCards.Add(pickup);
        }
    }

    public void CollectKeyCard(EscapeKeyCard card)
    {
        if (phase != Phase.Running || card == null) return;
        keyCards.Remove(card);
        Destroy(card.gameObject);
        collectedCards++;
        RefreshExitDisplays();
        objectiveHint = collectedCards >= requiredCards ? "Tüm kartlar bulundu! Çıkışa koş!" : $"Erişim kartı bulundu · {collectedCards}/{requiredCards}";
        objectiveHintUntil = Time.time + 2.5f;
    }

    void LateUpdate()
    {
        if (phase != Phase.Running || gameCamera == null || runner == null) return;
        gameCamera.transform.SetPositionAndRotation(GetRunCameraPosition(), GetRunCameraRotation());
    }

    Vector3 GetRunCameraPosition()
    {
        return runner.transform.position + Vector3.up * 1.55f;
    }

    Quaternion GetRunCameraRotation()
    {
        return runner.ViewRotation;
    }

    public void TriggerTrap(PlacedTrap trap)
    {
        if (phase != Phase.Running || invulnerable || runner == null) return;
        if (trap != null) trap.Disarm();
        lives--;
        if (lives <= 0)
        {
            endMessage = "Canların tükendi. Tuzaklara dikkat ederek tekrar dene.";
            phase = Phase.Lost;
            runner.SetMovementEnabled(false);
            runner.SetFirstPersonView(false);
            return;
        }
        invulnerable = true;
        invulnerableUntil = Time.time + 1.5f;
        runner.TeleportToSpawn();
    }

    public void ReachExit()
    {
        if (phase != Phase.Running) return;
        if (collectedCards < requiredCards)
        {
            objectiveHint = $"Çıkış kilitli · {requiredCards - collectedCards} kart daha bul!";
            objectiveHintUntil = Time.time + 2.5f;
            return;
        }
        phase = Phase.Won;
        runner.SetMovementEnabled(false);
        runner.SetFirstPersonView(false);
    }

    public void ReturnToPlacement()
    {
        if (phase != Phase.Running) return;
        runner.SetMovementEnabled(false);
        runner.SetFirstPersonView(false);
        phase = Phase.PlaceTraps;
        foreach (PlacedTrap trap in traps) if (trap != null) trap.SetVisible(true);
        ConfigurePlacementCamera();
    }

    void ResetPlacement()
    {
        foreach (PlacedTrap trap in traps) if (trap != null) Destroy(trap.gameObject);
        traps.Clear();
        foreach (EscapeKeyCard card in keyCards) if (card != null) Destroy(card.gameObject);
        keyCards.Clear();
        collectedCards = 0;
        budget = startingBudget;
        lives = startingLives;
        invulnerable = false;
        phase = Phase.PlaceTraps;
        RefreshExitDisplays();
        if (runner != null) { runner.SetMovementEnabled(false); runner.SetFirstPersonView(false); }
        ConfigurePlacementCamera();
    }

    public void ConfigureScene(Transform room, TrapRunnerController player, Camera camera, Bounds bounds, float groundY, Vector3 start, Vector3 finish)
    {
        roomRoot = room;
        runner = player;
        gameCamera = camera;
        roomBounds = bounds;
        floorY = groundY;
        runnerSpawn = start;
        exitPosition = finish;
        roundTimeLimit = 40f;
        if (runner != null) { runner.SetSpawn(runnerSpawn, Quaternion.identity); runner.SetMovementEnabled(false); }
        ConfigurePlacementCamera();
    }

    public void ConfigureExit(GameObject exitObject)
    {
        BoxCollider collider = exitObject.GetComponent<BoxCollider>();
        if (collider == null) collider = exitObject.AddComponent<BoxCollider>();
        collider.isTrigger = true;
        ExitGoal goal = exitObject.GetComponent<ExitGoal>();
        if (goal == null) goal = exitObject.AddComponent<ExitGoal>();
        goal.Initialize(this);
    }

    void RefreshExitDisplays()
    {
        if (exitConsoles == null) exitConsoles = FindObjectsByType<ExitProgressConsole>(FindObjectsSortMode.None);
        bool unlocked = collectedCards >= requiredCards;
        foreach (ExitProgressConsole console in exitConsoles)
            if (console != null) console.UpdateStatus(collectedCards, requiredCards, unlocked);
    }
}

public sealed class SwingTrapVisual : MonoBehaviour
{
    Vector3 initialRotation;
    void Awake() { initialRotation = transform.localEulerAngles; }
    void Update() { if (transform.parent != null) transform.localEulerAngles = initialRotation + new Vector3(0f, 0f, Mathf.Sin(Time.time * 2.5f) * 28f); }
}

public sealed class ExitGoal : MonoBehaviour
{
    [SerializeField] TrapEscapeGame game;

    void Awake()
    {
        if (game == null) game = FindAnyObjectByType<TrapEscapeGame>();
    }

    public void Initialize(TrapEscapeGame owner) { game = owner; }
    void OnTriggerEnter(Collider other)
    {
        if (game == null) return;
        if (other.GetComponentInParent<TrapRunnerController>() != null) game.ReachExit();
    }
}

public sealed class ExitProgressConsole : MonoBehaviour
{
    bool lockConsole;
    TextMesh display;
    Renderer[] segments;

    void Awake()
    {
        lockConsole = gameObject.name.Contains("Lock");
        if (display == null) display = GetComponentInChildren<TextMesh>(true);
        if (segments == null || segments.Length == 0)
        {
            List<Renderer> found = new List<Renderer>();
            foreach (Renderer item in GetComponentsInChildren<Renderer>(true))
                if (item.name.StartsWith("Status Segment")) found.Add(item);
            segments = found.ToArray();
        }
    }

    public void Initialize(bool showsLock, TextMesh label, Renderer[] lights)
    {
        lockConsole = showsLock;
        display = label;
        segments = lights;
    }

    public void UpdateStatus(int collected, int required, bool unlocked)
    {
        if (segments == null) return;
        if (display != null)
        {
            display.text = lockConsole ? (unlocked ? "KAPI\nAÇIK" : "KAPI\nKİLİTLİ") : $"KARTLAR\n{collected} / {required}";
            display.color = lockConsole && !unlocked ? new Color(1f, 0.68f, 0.32f) : new Color(0.48f, 0.96f, 0.84f);
        }
        int litCount = lockConsole ? (unlocked ? segments.Length : 0) : Mathf.Clamp(collected, 0, segments.Length);
        for (int i = 0; i < segments.Length; i++)
        {
            Renderer segment = segments[i];
            if (segment == null) continue;
            segment.enabled = i < litCount;
        }
    }
}

public sealed class EscapeKeyCard : MonoBehaviour
{
    TrapEscapeGame game;
    Vector3 startPosition;

    public void Initialize(TrapEscapeGame owner)
    {
        game = owner;
        startPosition = transform.position;
        Renderer renderer = GetComponent<Renderer>();
        if (renderer != null && renderer.material.HasProperty("_Metallic")) renderer.material.SetFloat("_Metallic", 0.65f);
    }

    void Update()
    {
        transform.position = startPosition + Vector3.up * (Mathf.Sin(Time.time * 3.5f) * 0.1f);
        transform.Rotate(0f, 75f * Time.deltaTime, 0f, Space.World);
    }

    void OnTriggerEnter(Collider other)
    {
        if (game != null && other.GetComponentInParent<TrapRunnerController>() != null)
            game.CollectKeyCard(this);
    }
}
