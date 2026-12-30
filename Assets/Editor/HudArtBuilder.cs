using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// In-level HUD in the main menu's neon panel style: generated chamfered frame, panel fill and clone pip
/// sprites, a safe-area container, restyled timer, clone counter and buttons, and the level-complete card.
/// Object names the tests rely on (CloneButton, PauseButton, ResumeButton) are kept. Safe to re-run.
/// </summary>
public static class HudArtBuilder
{
    private const string TextureFolder = "Assets/Textures/UI";
    private const string FramePath = TextureFolder + "/HUD_Frame.png";
    private const string FillPath = TextureFolder + "/HUD_Fill.png";
    private const string PipPath = TextureFolder + "/HUD_Pip.png";
    private const string CloneIconPath = "Assets/Prefabs/UI/CloneIcon.prefab";
    private const string ButtonArtFolder = "Assets/Images/UI_Elements_Updated";
    private const string MainMenuPath = "Assets/Scenes/MainMenu.unity";

    // Panel sprite geometry (pixels in a 128 px texture): glow padding, chamfer, 9-slice border.
    private const int PanelSize = 128;
    private const float Padding = 14f;
    private const float Chamfer = 18f;
    private const int SliceBorder = 40;

    // Top-bar panel height and the inner margin kept clear between content and the neon frame.
    private const float TopBarHeight = 108f;
    private const float ContentMargin = 34f;
    // Frame scale of the text cards: thin enough that two text rows stay clear of the neon line.
    private const float CardFrameScale = 1.2f;

    // Touch sizes: icon buttons fill the top bar, CLONE is the main action. Gap keeps the neon glows apart.
    private const float IconButtonSize = 104f;
    private const float IconSize = 54f;
    private const float ScreenMargin = 32f;
    private const float ButtonGap = 22f;
    private static readonly Vector2 CloneButtonSize = new Vector2(350f, 140f);
    // One audio panel layout for the menu and the pause menu: it covers the buttons behind it.
    private static readonly Vector2 AudioPanelSize = new Vector2(620f, 530f);

    private static readonly Color Navy = new Color(0.02f, 0.03f, 0.08f, 0.84f);
    private static readonly Color Cyan = new Color(0.25f, 0.9f, 1f, 1f);
    private static readonly Color Magenta = new Color(1f, 0.32f, 0.9f, 1f);
    // Popups are fully opaque: with linear-space blending even 5% see-through lets white text show clearly.
    private static readonly Color OpaqueNavy = new Color(0.02f, 0.03f, 0.08f, 1f);
    private static readonly Color Violet = new Color(0.66f, 0.42f, 1f, 1f);
    private static readonly Color ExitGreen = new Color(0.35f, 1f, 0.55f, 1f);
    private static readonly Color LabelCyan = new Color(0.62f, 0.88f, 1f, 0.85f);
    private static readonly Color TextWhite = new Color(0.9f, 0.97f, 1f, 1f);

    private static readonly string[] LevelScenes =
    {
        "Level_1", "Level_2", "Level_3", "Level_4", "Level_5", "Level_6",
        "Level_7", "Level_8", "Level_9", "Level_10", "Level_11", "Level_12", "Level_13", "Level_14", "Level_15", "Level_Tutorial", "_LevelTemplate",
    };

    [MenuItem("Temporal Echo/Art/Build HUD (All Levels)")]
    public static void BuildAll()
    {
        BuildSprites();
        Sprite frame = AssetDatabase.LoadAssetAtPath<Sprite>(FramePath);
        Sprite fill = AssetDatabase.LoadAssetAtPath<Sprite>(FillPath);
        Sprite pip = AssetDatabase.LoadAssetAtPath<Sprite>(PipPath);
        StyleCloneIcon(pip);

        foreach (string name in LevelScenes)
        {
            string path = "Assets/Scenes/" + name + ".unity";
            if (!File.Exists(path))
            {
                continue;
            }

            var scene = EditorSceneManager.OpenScene(path);
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == "GameCanvas")
                {
                    StyleCanvas(root.transform, frame, fill);
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        var menu = EditorSceneManager.OpenScene(MainMenuPath);
        foreach (GameObject root in menu.GetRootGameObjects())
        {
            if (root.name == "GameCanvas")
            {
                StyleAudioPanel(root.transform.Find("AudioSettingsPanel"), frame, fill, pip, MenuAudioPosition);
                RemoveButtonOutlines(root.transform);
            }
        }

        EditorSceneManager.MarkSceneDirty(menu);
        EditorSceneManager.SaveScene(menu);
        AssetDatabase.SaveAssets();
    }

    // ---------------------------------------------------------------- scene

    private static void StyleCanvas(Transform canvas, Sprite frame, Sprite fill)
    {
        RectTransform safeArea = EnsureSafeArea(canvas);
        foreach (string name in new[] { "ChordScore", "TimerPanel", "CloneCounterPanel", "ResetButton", "PauseButton", "CloneButton" })
        {
            Transform child = canvas.Find(name);
            if (child != null)
            {
                child.SetParent(safeArea, false);
            }
        }

        Sprite pip = AssetDatabase.LoadAssetAtPath<Sprite>(PipPath);
        StyleTimer(safeArea.Find("TimerPanel"), frame, fill);
        StyleCloneCounter(safeArea.Find("CloneCounterPanel"), frame, fill);
        StyleTouchButtons(safeArea, frame, fill);
        var tutorialGuide = Object.FindFirstObjectByType<TimeClone.UI.TutorialGuide>(FindObjectsInactive.Include);
        if (tutorialGuide != null)
        {
            BuildTutorialCard(tutorialGuide, safeArea, frame, fill);
        }

        BuildCompleteBanner(canvas, frame, fill);
        BuildPlanningCard(canvas, safeArea, frame, fill);
        BuildTimeUpBanner(canvas, frame, fill);
        StylePauseMenu(canvas.Find("PauseMenuPanel"), frame, fill);
        StyleAudioPanel(canvas.Find("PauseMenuPanel/PauseMenuCard/AudioSettingsPanel"), frame, fill, pip, Vector2.zero);
        RemoveButtonOutlines(canvas);

        // The pause overlay must stay on top of everything.
        Transform pause = canvas.Find("PauseMenuPanel");
        if (pause != null)
        {
            pause.SetAsLastSibling();
        }
    }

    private static RectTransform EnsureSafeArea(Transform canvas)
    {
        Transform existing = canvas.Find("SafeArea");
        RectTransform rect = existing != null
            ? (RectTransform)existing
            : new GameObject("SafeArea", typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(canvas, false);
        rect.SetAsFirstSibling();
        Stretch(rect);
        if (rect.GetComponent<SafeAreaFitter>() == null)
        {
            rect.gameObject.AddComponent<SafeAreaFitter>();
        }

        return rect;
    }

    private static void StyleTimer(Transform panel, Sprite frame, Sprite fill)
    {
        if (panel == null)
        {
            return;
        }

        var rect = (RectTransform)panel;
        Place(rect, new Vector2(0f, 1f), new Vector2(32f, -32f), new Vector2(250f, TopBarHeight));
        Image frameImage = StylePanel(panel, frame, fill, Cyan, 1.2f);

        Transform timerTextTransform = panel.Find("TimerText");
        if (timerTextTransform != null)
        {
            var text = timerTextTransform.GetComponent<TextMeshProUGUI>();
            var textRect = (RectTransform)timerTextTransform;
            Stretch(textRect);
            textRect.offsetMin = new Vector2(ContentMargin, 0f);
            textRect.offsetMax = new Vector2(-ContentMargin, 0f);
            text.text = "90";
            text.enableAutoSizing = false;
            text.fontSize = 48f;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.MidlineRight;
            text.characterSpacing = 2f;
        }

        TextMeshProUGUI label = EnsureText(panel, "TimerLabel", "TIME", 22f, LabelCyan);
        var labelRect = (RectTransform)label.transform;
        Stretch(labelRect);
        labelRect.offsetMin = new Vector2(ContentMargin, 0f);
        labelRect.offsetMax = new Vector2(-ContentMargin, 0f);
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.characterSpacing = 10f;

        Transform best = panel.Find("BestTimeText");
        if (best != null)
        {
            var bestText = best.GetComponent<TextMeshProUGUI>();
            var bestRect = (RectTransform)best;
            bestRect.offsetMin = new Vector2(8f, bestRect.offsetMin.y);
            bestRect.offsetMax = new Vector2(80f, bestRect.offsetMax.y);
            bestText.fontSize = 20f;
            bestText.color = LabelCyan;
            bestText.alignment = TextAlignmentOptions.MidlineLeft;
        }

        var timerUi = panel.GetComponent<TurnTimerUI>();
        if (timerUi != null)
        {
            var serialized = new SerializedObject(timerUi);
            serialized.FindProperty("frameGraphic").objectReferenceValue = frameImage;
            serialized.FindProperty("frameColorNormal").colorValue = Cyan;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private static void StyleCloneCounter(Transform panel, Sprite frame, Sprite fill)
    {
        if (panel == null)
        {
            return;
        }

        Place((RectTransform)panel, new Vector2(1f, 1f), new Vector2(-32f, -32f), new Vector2(270f, TopBarHeight));
        StylePanel(panel, frame, fill, Magenta, 1.2f);

        Transform label = panel.Find("CloneLabel");
        if (label != null)
        {
            var text = label.GetComponent<TextMeshProUGUI>();
            var labelRect = (RectTransform)label;
            // One row like the timer: label on the left, icons on the right, both vertically centred.
            Stretch(labelRect);
            labelRect.offsetMin = new Vector2(ContentMargin, 0f);
            labelRect.offsetMax = new Vector2(-ContentMargin, 0f);
            text.fontSize = 20f;
            text.fontStyle = FontStyles.Bold;
            text.characterSpacing = 4f;
            text.color = new Color(1f, 0.78f, 0.97f, 0.9f);
            text.alignment = TextAlignmentOptions.MidlineLeft;
        }

        Transform row = panel.Find("IconRow");
        if (row != null)
        {
            var rowRect = (RectTransform)row;
            rowRect.anchorMin = new Vector2(1f, 0f);
            rowRect.anchorMax = new Vector2(1f, 1f);
            rowRect.pivot = new Vector2(1f, 0.5f);
            rowRect.anchoredPosition = new Vector2(-ContentMargin, 0f);
            rowRect.sizeDelta = new Vector2(90f, 0f);
            var layout = row.GetComponent<HorizontalLayoutGroup>();
            if (layout != null)
            {
                layout.spacing = 10f;
                layout.childAlignment = TextAnchor.MiddleRight;
            }
        }
    }

    /// <summary>Reset and pause sit left of the clone counter, however wide it is in this level.</summary>
    private static void StyleTouchButtons(Transform safeArea, Sprite frame, Sprite fill)
    {
        float resetX = -(ScreenMargin + ((RectTransform)safeArea.Find("CloneCounterPanel")).sizeDelta.x + ButtonGap);
        StyleIconButton(safeArea.Find("ResetButton"), frame, fill, resetX);
        StyleIconButton(safeArea.Find("PauseButton"), frame, fill, resetX - IconButtonSize - ButtonGap);
        StyleCloneButton(safeArea.Find("CloneButton"));
    }

    private static void StyleIconButton(Transform button, Sprite frame, Sprite fill, float x)
    {
        if (button == null)
        {
            return;
        }

        Place((RectTransform)button, new Vector2(1f, 1f),
            new Vector2(x, -ScreenMargin - (TopBarHeight - IconButtonSize) * 0.5f), Vector2.one * IconButtonSize);
        foreach (Outline outline in button.GetComponents<Outline>())
        {
            Object.DestroyImmediate(outline);
        }

        StylePanel(button, frame, fill, Cyan, 1.7f);
        foreach (Transform child in button)
        {
            if (child.name.EndsWith("Icon"))
            {
                ((RectTransform)child).sizeDelta = Vector2.one * IconSize;
                child.GetComponent<Image>().color = TextWhite;
            }
        }
    }

    private static void StyleCloneButton(Transform button)
    {
        if (button == null)
        {
            return;
        }

        Place((RectTransform)button, new Vector2(1f, 0f), new Vector2(-ScreenMargin, ScreenMargin), CloneButtonSize);
        Transform label = button.Find("CloneButton_Label");
        if (label != null)
        {
            var text = label.GetComponent<TextMeshProUGUI>();
            text.fontSize = 44f;
            text.fontStyle = FontStyles.Bold;
            text.characterSpacing = 8f;
            text.color = TextWhite;
        }
    }

    private static void StylePauseMenu(Transform panel, Sprite frame, Sprite fill)
    {
        if (panel == null)
        {
            return;
        }

        panel.GetComponent<Image>().color = new Color(0.01f, 0.015f, 0.05f, 0.72f);
        Transform card = panel.Find("PauseMenuCard");
        if (card == null)
        {
            return;
        }

        // Taller than before so the buttons clear the neon frame.
        ((RectTransform)card).sizeDelta = new Vector2(600f, 480f);
        ((RectTransform)card).anchoredPosition = Vector2.zero;
        StylePanel(card, frame, fill, Cyan, 0.8f);
        card.GetComponent<Image>().color = OpaqueNavy;
        Transform title = card.Find("PauseTitle");
        if (title != null)
        {
            var text = title.GetComponent<TextMeshProUGUI>();
            text.fontStyle = FontStyles.Bold;
            text.characterSpacing = 14f;
            text.color = new Color(0.75f, 0.95f, 1f, 1f);
        }
    }

    private static void BuildCompleteBanner(Transform canvas, Sprite frame, Sprite fill)
    {
        Transform existing = canvas.Find("LevelCompletePanel");
        RectTransform root = existing != null
            ? (RectTransform)existing
            : new GameObject("LevelCompletePanel", typeof(RectTransform)).GetComponent<RectTransform>();
        root.SetParent(canvas, false);
        Stretch(root);
        StyleResultBackdrop(root, 0.3f);
        CanvasGroup group = EnsureResultGroup(root);

        Transform cardTransform = root.Find("Card");
        RectTransform card = cardTransform != null
            ? (RectTransform)cardTransform
            : new GameObject("Card", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        card.SetParent(root, false);
        // LevelCompleteBanner moves the card to the screen half away from the exit when it is shown.
        card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.24f);
        card.pivot = new Vector2(0.5f, 0.5f);
        card.anchoredPosition = Vector2.zero;
        card.sizeDelta = new Vector2(1120f, 320f);
        card.GetComponent<Image>().raycastTarget = false;
        StylePanel(card, frame, fill, ExitGreen, CardFrameScale);
        card.GetComponent<Image>().color = new Color(Navy.r, Navy.g, Navy.b, 0.92f);

        TextMeshProUGUI title = EnsureText(card, "Title", "LEVEL COMPLETE", 54f, new Color(0.78f, 1f, 0.86f, 1f));
        var titleRect = (RectTransform)title.transform;
        titleRect.anchorMin = new Vector2(0f, 1f);
        titleRect.anchorMax = new Vector2(1f, 1f);
        titleRect.pivot = new Vector2(0.5f, 1f);
        titleRect.anchoredPosition = new Vector2(0f, -30f);
        titleRect.sizeDelta = new Vector2(-40f, 72f);
        title.fontStyle = FontStyles.Bold;
        title.characterSpacing = 10f;
        title.alignment = TextAlignmentOptions.Center;

        TextMeshProUGUI time = EnsureText(card, "TimeText", "TIME  0.0s", 30f, TextWhite);
        var timeRect = (RectTransform)time.transform;
        timeRect.anchorMin = new Vector2(0f, 0f);
        timeRect.anchorMax = new Vector2(1f, 0f);
        timeRect.pivot = new Vector2(0.5f, 0f);
        timeRect.anchoredPosition = new Vector2(0f, 162f);
        timeRect.sizeDelta = new Vector2(-40f, 48f);
        time.characterSpacing = 6f;
        time.alignment = TextAlignmentOptions.Center;

        TextMeshProUGUI best = EnsureText(card, "NewBestText", "NEW BEST", 22f, ExitGreen);
        var bestRect = (RectTransform)best.transform;
        bestRect.anchorMin = bestRect.anchorMax = new Vector2(1f, 0f);
        bestRect.pivot = new Vector2(1f, 0f);
        bestRect.anchoredPosition = new Vector2(-150f, 170f);
        bestRect.sizeDelta = new Vector2(170f, 34f);
        best.fontStyle = FontStyles.Bold;
        best.characterSpacing = 6f;
        best.alignment = TextAlignmentOptions.MidlineRight;

        var banner = root.GetComponent<LevelCompleteBanner>();
        if (banner == null)
        {
            banner = root.gameObject.AddComponent<LevelCompleteBanner>();
        }

        var serialized = new SerializedObject(banner);
        serialized.FindProperty("canvasGroup").objectReferenceValue = group;
        serialized.FindProperty("card").objectReferenceValue = card;
        serialized.FindProperty("timeLabel").objectReferenceValue = time;
        serialized.FindProperty("newBestBadge").objectReferenceValue = best.gameObject;
        serialized.FindProperty("revealDuration").floatValue = 0.25f;
        serialized.FindProperty("startScale").floatValue = 0.86f;
        BuildResultButtons(serialized, canvas, card, true);
        serialized.ApplyModifiedPropertiesWithoutUndo();

        root.gameObject.SetActive(false);
    }

    /// <summary>
    /// Re-applies only the size and spacing of the framed texts in every level of the build, so nothing touches
    /// its neon frame; other serialized HUD values stay untouched.
    /// </summary>
    [MenuItem("Temporal Echo/Art/Fix Text Margins (All Levels)")]
    public static void FixTextMarginsAll()
    {
        Sprite frame = AssetDatabase.LoadAssetAtPath<Sprite>(FramePath);
        Sprite fill = AssetDatabase.LoadAssetAtPath<Sprite>(FillPath);
        foreach (string path in BackdropBuilder.LevelScenePaths())
        {
            var scene = EditorSceneManager.OpenScene(path);
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == "GameCanvas")
                {
                    FixTextMargins(root.transform, frame, fill);
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }

    private static void FixTextMargins(Transform canvas, Sprite frame, Sprite fill)
    {
        Transform safeArea = canvas.Find("SafeArea");
        foreach (string panel in new[] { "TimerPanel/TimerText", "TimerPanel/TimerLabel", "CloneCounterPanel/CloneLabel" })
        {
            var rect = (RectTransform)safeArea.Find(panel);
            rect.offsetMin = new Vector2(ContentMargin, 0f);
            rect.offsetMax = new Vector2(-ContentMargin, 0f);
        }

        var cloneLabel = safeArea.Find("CloneCounterPanel/CloneLabel").GetComponent<TextMeshProUGUI>();
        cloneLabel.fontSize = 20f;
        cloneLabel.characterSpacing = 4f;
        var icons = (RectTransform)safeArea.Find("CloneCounterPanel/IconRow");
        icons.anchoredPosition = new Vector2(-ContentMargin, 0f);

        BuildPlanningCard(canvas, (RectTransform)safeArea, frame, fill);
        SetFrameScale(canvas.Find("LevelCompletePanel/Card"));
        SetFrameScale(canvas.Find("TimeUpPanel/Card"));
        SetFrameScale(safeArea.Find("TutorialHintCard"));

        var guide = Object.FindFirstObjectByType<TimeClone.UI.TutorialGuide>(FindObjectsInactive.Include);
        if (guide != null)
        {
            var serialized = new SerializedObject(guide);
            serialized.FindProperty("textPadding").vector2Value = new Vector2(50f, 36f);
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private static void SetFrameScale(Transform card)
    {
        if (card != null)
        {
            card.GetComponent<Image>().pixelsPerUnitMultiplier = CardFrameScale;
            card.Find("Frame").GetComponent<Image>().pixelsPerUnitMultiplier = CardFrameScale;
        }
    }

    /// <summary>
    /// Adds only the planning card and the time-up banner to every level scene, without restyling the rest
    /// of the HUD (so other serialized HUD values stay untouched).
    /// </summary>
    [MenuItem("Temporal Echo/Art/Build Planning And Time-Up UI (All Levels)")]
    public static void BuildPlanningAndTimeUpAll()
    {
        Sprite frame = AssetDatabase.LoadAssetAtPath<Sprite>(FramePath);
        Sprite fill = AssetDatabase.LoadAssetAtPath<Sprite>(FillPath);
        foreach (string name in LevelScenes)
        {
            string path = "Assets/Scenes/" + name + ".unity";
            if (!File.Exists(path))
            {
                continue;
            }

            var scene = EditorSceneManager.OpenScene(path);
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name != "GameCanvas")
                {
                    continue;
                }

                Transform safeArea = root.transform.Find("SafeArea");
                if (safeArea != null)
                {
                    BuildPlanningCard(root.transform, (RectTransform)safeArea, frame, fill);
                }

                BuildTimeUpBanner(root.transform, frame, fill);
                Transform pause = root.transform.Find("PauseMenuPanel");
                if (pause != null)
                {
                    pause.SetAsLastSibling();
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }

    /// <summary>
    /// Planning-phase card under the top bar: the timer waits for the first move. PlanningPhaseUI fades it
    /// and swaps the timer label to PLAN while the level is in that phase.
    /// </summary>
    private static void BuildPlanningCard(Transform canvas, RectTransform safeArea, Sprite frame, Sprite fill)
    {
        Transform existing = safeArea.Find("PlanningCard");
        RectTransform card = existing != null
            ? (RectTransform)existing
            : new GameObject("PlanningCard", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        card.SetParent(safeArea, false);
        Place(card, new Vector2(0.5f, 1f), new Vector2(0f, -32f - TopBarHeight - 24f), new Vector2(560f, 132f));
        card.pivot = new Vector2(0.5f, 1f);
        card.localScale = Vector3.one;
        card.GetComponent<Image>().raycastTarget = false;
        StylePanel(card, frame, fill, Cyan, CardFrameScale);
        card.GetComponent<Image>().color = new Color(Navy.r, Navy.g, Navy.b, 0.9f);

        var group = card.GetComponent<CanvasGroup>();
        if (group == null)
        {
            group = card.gameObject.AddComponent<CanvasGroup>();
        }

        group.alpha = 0f;
        group.interactable = false;
        group.blocksRaycasts = false;

        TextMeshProUGUI title = EnsureText(card, "Title", "PLANNING PHASE", 28f, Cyan);
        var titleRect = (RectTransform)title.transform;
        titleRect.anchorMin = new Vector2(0f, 1f);
        titleRect.anchorMax = new Vector2(1f, 1f);
        titleRect.pivot = new Vector2(0.5f, 1f);
        titleRect.anchoredPosition = new Vector2(0f, -32f);
        titleRect.sizeDelta = new Vector2(-80f, 34f);
        title.fontStyle = FontStyles.Bold;
        title.characterSpacing = 10f;
        title.alignment = TextAlignmentOptions.Center;

        TextMeshProUGUI body = EnsureText(card, "Body", "Timer starts with your first move", 24f, TextWhite);
        var bodyRect = (RectTransform)body.transform;
        bodyRect.anchorMin = new Vector2(0f, 0f);
        bodyRect.anchorMax = new Vector2(1f, 0f);
        bodyRect.pivot = new Vector2(0.5f, 0f);
        bodyRect.anchoredPosition = new Vector2(0f, 34f);
        bodyRect.sizeDelta = new Vector2(-80f, 30f);
        body.characterSpacing = 2f;
        body.alignment = TextAlignmentOptions.Center;

        var ui = card.GetComponent<PlanningPhaseUI>();
        if (ui == null)
        {
            ui = card.gameObject.AddComponent<PlanningPhaseUI>();
        }

        Transform timerPanel = safeArea.Find("TimerPanel");
        var serialized = new SerializedObject(ui);
        serialized.FindProperty("levelResetManager").objectReferenceValue =
            Object.FindFirstObjectByType<LevelResetManager>(FindObjectsInactive.Include);
        serialized.FindProperty("cardGroup").objectReferenceValue = group;
        serialized.FindProperty("timerLabel").objectReferenceValue =
            timerPanel != null ? timerPanel.Find("TimerLabel")?.GetComponent<TextMeshProUGUI>() : null;
        serialized.FindProperty("timerText").objectReferenceValue =
            timerPanel != null ? timerPanel.Find("TimerText")?.GetComponent<TextMeshProUGUI>() : null;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>Full-screen "time's up" failure card with restart and main menu buttons.</summary>
    private static void BuildTimeUpBanner(Transform canvas, Sprite frame, Sprite fill)
    {
        Color failRed = new Color(1f, 0.3f, 0.3f, 1f);
        Transform existing = canvas.Find("TimeUpPanel");
        RectTransform root = existing != null
            ? (RectTransform)existing
            : new GameObject("TimeUpPanel", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        root.SetParent(canvas, false);
        Stretch(root);
        StyleResultBackdrop(root, 0.6f);
        CanvasGroup group = EnsureResultGroup(root);

        Transform cardTransform = root.Find("Card");
        RectTransform card = cardTransform != null
            ? (RectTransform)cardTransform
            : new GameObject("Card", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        card.SetParent(root, false);
        card.anchorMin = card.anchorMax = new Vector2(0.5f, 0.5f);
        card.pivot = new Vector2(0.5f, 0.5f);
        card.anchoredPosition = Vector2.zero;
        card.sizeDelta = new Vector2(800f, 340f);
        card.GetComponent<Image>().raycastTarget = false;
        StylePanel(card, frame, fill, failRed, CardFrameScale);
        card.GetComponent<Image>().color = new Color(Navy.r, Navy.g, Navy.b, 0.95f);

        TextMeshProUGUI title = EnsureText(card, "Title", "TIME'S UP", 60f, new Color(1f, 0.78f, 0.78f, 1f));
        var titleRect = (RectTransform)title.transform;
        titleRect.anchorMin = new Vector2(0f, 1f);
        titleRect.anchorMax = new Vector2(1f, 1f);
        titleRect.pivot = new Vector2(0.5f, 1f);
        titleRect.anchoredPosition = new Vector2(0f, -30f);
        titleRect.sizeDelta = new Vector2(-40f, 76f);
        title.fontStyle = FontStyles.Bold;
        title.characterSpacing = 10f;
        title.alignment = TextAlignmentOptions.Center;

        TextMeshProUGUI body = EnsureText(card, "Body", "LEVEL FAILED", 28f, failRed);
        var bodyRect = (RectTransform)body.transform;
        bodyRect.anchorMin = new Vector2(0f, 0f);
        bodyRect.anchorMax = new Vector2(1f, 0f);
        bodyRect.pivot = new Vector2(0.5f, 0f);
        bodyRect.anchoredPosition = new Vector2(0f, 170f);
        bodyRect.sizeDelta = new Vector2(-40f, 44f);
        body.fontStyle = FontStyles.Bold;
        body.characterSpacing = 6f;
        body.alignment = TextAlignmentOptions.Center;

        var banner = root.GetComponent<TimeUpBanner>();
        if (banner == null)
        {
            banner = root.gameObject.AddComponent<TimeUpBanner>();
        }

        var serialized = new SerializedObject(banner);
        serialized.FindProperty("canvasGroup").objectReferenceValue = group;
        serialized.FindProperty("card").objectReferenceValue = card;
        serialized.FindProperty("revealDuration").floatValue = 0.3f;
        serialized.FindProperty("startScale").floatValue = 1.2f;
        BuildResultButtons(serialized, canvas, card, false);
        serialized.ApplyModifiedPropertiesWithoutUndo();

        var manager = Object.FindFirstObjectByType<LevelResetManager>(FindObjectsInactive.Include);
        if (manager != null)
        {
            var managerSerialized = new SerializedObject(manager);
            managerSerialized.FindProperty("timeUpBanner").objectReferenceValue = banner;
            managerSerialized.ApplyModifiedPropertiesWithoutUndo();
        }

        root.gameObject.SetActive(false);
    }

    /// <summary>
    /// Rebuilds only the level-complete and time's-up screens of every level, so other serialized HUD values stay
    /// untouched.
    /// </summary>
    [MenuItem("Temporal Echo/Art/Build Result Screens (All Levels)")]
    public static void BuildResultScreensAll()
    {
        Sprite frame = AssetDatabase.LoadAssetAtPath<Sprite>(FramePath);
        Sprite fill = AssetDatabase.LoadAssetAtPath<Sprite>(FillPath);
        var paths = new System.Collections.Generic.List<string>(BackdropBuilder.LevelScenePaths());
        paths.Add("Assets/Scenes/_LevelTemplate.unity");
        foreach (string path in paths)
        {
            var scene = EditorSceneManager.OpenScene(path);
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == "GameCanvas")
                {
                    BuildCompleteBanner(root.transform, frame, fill);
                    BuildTimeUpBanner(root.transform, frame, fill);
                    root.transform.Find("PauseMenuPanel").SetAsLastSibling();
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }

    /// <summary>Dims the board and keeps taps away from the board and the HUD.</summary>
    private static void StyleResultBackdrop(RectTransform root, float alpha)
    {
        var backdrop = root.GetComponent<Image>();
        if (backdrop == null)
        {
            backdrop = root.gameObject.AddComponent<Image>();
        }

        backdrop.sprite = null;
        backdrop.color = new Color(0.01f, 0.01f, 0.04f, alpha);
        backdrop.raycastTarget = true;
    }

    private static CanvasGroup EnsureResultGroup(RectTransform root)
    {
        var group = root.GetComponent<CanvasGroup>();
        if (group == null)
        {
            group = root.gameObject.AddComponent<CanvasGroup>();
        }

        group.alpha = 0f;
        group.interactable = true;
        group.blocksRaycasts = true;
        return group;
    }

    /// <summary>One centred row of copies of the pause menu's buttons; the leading button is the first one.</summary>
    private static void BuildResultButtons(SerializedObject screen, Transform canvas, RectTransform card, bool won)
    {
        const float Height = 92f;
        Transform existing = card.Find("Buttons");
        if (existing != null)
        {
            Object.DestroyImmediate(existing.gameObject);
        }

        var row = new GameObject("Buttons", typeof(RectTransform), typeof(HorizontalLayoutGroup)).GetComponent<RectTransform>();
        row.SetParent(card, false);
        row.anchorMin = new Vector2(0f, 0f);
        row.anchorMax = new Vector2(1f, 0f);
        row.pivot = new Vector2(0.5f, 0f);
        row.anchoredPosition = new Vector2(0f, 46f);
        row.sizeDelta = new Vector2(0f, Height);
        var layout = row.GetComponent<HorizontalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.spacing = 22f;
        layout.childControlWidth = layout.childControlHeight = false;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;

        Transform pauseCard = canvas.Find("PauseMenuPanel/PauseMenuCard");
        var size = new Vector2(320f, Height);
        if (won)
        {
            screen.FindProperty("nextButton").objectReferenceValue =
                CopyButton(pauseCard.Find("ResumeButton"), row, "NextLevelButton", "NEXT LEVEL", size);
        }

        screen.FindProperty("replayButton").objectReferenceValue = CopyButton(
            pauseCard.Find(won ? "AudioButton" : "ResumeButton"), row, "ReplayButton", won ? "PLAY AGAIN" : "RESTART", size);
        screen.FindProperty("menuButton").objectReferenceValue =
            CopyButton(pauseCard.Find("QuitToMainMenuButton"), row, "ResultMenuButton", "MAIN MENU", size);
    }

    /// <summary>Copies a button's look without what it does.</summary>
    private static Button CopyButton(Transform source, Transform parent, string name, string text, Vector2 size)
    {
        var button = Object.Instantiate(source.gameObject, parent, false).GetComponent<Button>();
        button.name = name;
        ((RectTransform)button.transform).sizeDelta = size;
        var volume = button.GetComponent<TimeClone.UI.MusicVolumeControl>();
        if (volume != null)
        {
            Object.DestroyImmediate(volume);
        }

        for (int i = button.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
        {
            UnityEditor.Events.UnityEventTools.RemovePersistentListener(button.onClick, i);
        }

        var label = button.GetComponentInChildren<TextMeshProUGUI>(true);
        label.name = name + "_Label";
        label.text = text;
        label.fontSize = 32f;
        return button;
    }

    /// <summary>
    /// Hint card for the tutorial level, inside the safe area. TutorialGuide sizes and places it at runtime
    /// along the bottom edge, beside or above the CLONE button, so it never covers the board's centre.
    /// </summary>
    private static void BuildTutorialCard(TimeClone.UI.TutorialGuide guide, RectTransform safeArea, Sprite frame, Sprite fill)
    {
        Transform existing = safeArea.Find("TutorialHintCard");
        RectTransform card = existing != null
            ? (RectTransform)existing
            : new GameObject("TutorialHintCard", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        card.SetParent(safeArea, false);
        card.anchorMin = card.anchorMax = new Vector2(0.5f, 0f);
        card.pivot = new Vector2(0.5f, 0f);
        card.anchoredPosition = new Vector2(0f, 16f);
        card.sizeDelta = new Vector2(1000f, 160f);
        card.localScale = Vector3.one;
        card.GetComponent<Image>().raycastTarget = false;
        StylePanel(card, frame, fill, Cyan, CardFrameScale);
        card.GetComponent<Image>().color = new Color(Navy.r, Navy.g, Navy.b, 0.9f);

        var group = card.GetComponent<CanvasGroup>();
        if (group == null)
        {
            group = card.gameObject.AddComponent<CanvasGroup>();
        }

        group.interactable = false;
        group.blocksRaycasts = false;

        TextMeshProUGUI step = EnsureText(card, "StepLabel", "TUTORIAL  1/5", 22f, LabelCyan);
        step.fontStyle = FontStyles.Bold;
        step.characterSpacing = 8f;
        step.alignment = TextAlignmentOptions.TopLeft;

        TextMeshProUGUI body = EnsureText(card, "HintText", "Move one tile at a time.", 32f, TextWhite);
        body.textWrappingMode = TextWrappingModes.Normal;
        body.alignment = TextAlignmentOptions.TopLeft;
        body.lineSpacing = 4f;

        var serialized = new SerializedObject(guide);
        serialized.FindProperty("card").objectReferenceValue = card;
        serialized.FindProperty("canvasGroup").objectReferenceValue = group;
        serialized.FindProperty("stepLabel").objectReferenceValue = step;
        serialized.FindProperty("bodyLabel").objectReferenceValue = body;
        Transform cloneButton = safeArea.Find("CloneButton");
        serialized.FindProperty("cloneButton").objectReferenceValue = cloneButton;
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    // Covers the menu's button column, which runs from START (+65) to AUDIO (-381).
    private static readonly Vector2 MenuAudioPosition = new Vector2(0f, -158f);

    /// <summary>
    /// Applies only the touch button sizes and the audio panel to the menu and every level; other serialized HUD
    /// values stay untouched.
    /// </summary>
    [MenuItem("Temporal Echo/Art/Build Touch Buttons And Audio Panel (All Scenes)")]
    public static void BuildTouchControlsAll()
    {
        Sprite frame = AssetDatabase.LoadAssetAtPath<Sprite>(FramePath);
        Sprite fill = AssetDatabase.LoadAssetAtPath<Sprite>(FillPath);
        Sprite pip = AssetDatabase.LoadAssetAtPath<Sprite>(PipPath);
        var paths = new System.Collections.Generic.List<string>(BackdropBuilder.LevelScenePaths());
        paths.Add("Assets/Scenes/_LevelTemplate.unity");
        paths.Add(MainMenuPath);
        foreach (string path in paths)
        {
            var scene = EditorSceneManager.OpenScene(path);
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name != "GameCanvas")
                {
                    continue;
                }

                Transform canvas = root.transform;
                if (path == MainMenuPath)
                {
                    StyleAudioPanel(canvas.Find("AudioSettingsPanel"), frame, fill, pip, MenuAudioPosition);
                    StyleMenuButtons(canvas.Find("MainMenuPanel"));
                    StyleLevelSelect(canvas.Find("LevelSelectPanel"));
                    var menu = new SerializedObject(root.GetComponent<TimeClone.UI.MainMenuManager>());
                    menu.FindProperty("startLabel").objectReferenceValue =
                        canvas.Find("MainMenuPanel/StartButton/StartButton_Label").GetComponent<TextMeshProUGUI>();
                    menu.ApplyModifiedPropertiesWithoutUndo();
                }
                else
                {
                    StyleTouchButtons(canvas.Find("SafeArea"), frame, fill);
                    Transform card = canvas.Find("PauseMenuPanel/PauseMenuCard");
                    ((RectTransform)card).anchoredPosition = Vector2.zero;
                    StyleMenuButton(card.Find("ResumeButton"), 58f, 420f, 90f, 34f);
                    StyleMenuButton(card.Find("AudioButton"), -44f, 420f, 90f, 34f);
                    StyleMenuButton(card.Find("QuitToMainMenuButton"), -146f, 420f, 90f, 34f);
                    card.Find("QuitToMainMenuButton/QuitToMainMenuButton_Label").GetComponent<TextMeshProUGUI>().text = "MAIN MENU";
                    StyleAudioPanel(canvas.Find("PauseMenuPanel/PauseMenuCard/AudioSettingsPanel"), frame, fill, pip, Vector2.zero);
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
    }

    /// <summary>START leads; the other buttons share one size and one gap.</summary>
    private static void StyleMenuButtons(Transform panel)
    {
        StyleMenuButton(panel.Find("StartButton"), 10f, 500f, 110f, 42f);
        StyleMenuButton(panel.Find("HowToPlayButton"), -112f, 500f, 90f, 34f);
        StyleMenuButton(panel.Find("SelectLevelButton"), -224f, 500f, 90f, 34f);
        StyleMenuButton(panel.Find("AudioButton"), -336f, 500f, 90f, 34f);
    }

    private static void StyleMenuButton(Transform button, float y, float width, float height, float fontSize, float x = 0f)
    {
        PlaceCentred(button, x, y, width, height);
        var label = button.GetComponentInChildren<TextMeshProUGUI>(true);
        label.fontSize = fontSize;
        label.fontStyle = FontStyles.Bold;
        Stretch(label.rectTransform);
    }

    /// <summary>Five wide columns fill a landscape phone, with every page control in one row under them.</summary>
    private static void StyleLevelSelect(Transform panel)
    {
        const float ControlsY = -290f;
        PlaceCentred(panel.Find("LevelSelectTitle"), 0f, 372f, 800f, 80f);
        PlaceCentred(panel.Find("PageIndicator"), 0f, 306f, 240f, 44f);
        Transform levels = panel.Find("LevelGrid");
        PlaceCentred(levels, 0f, 38f, 1600f, 424f);
        var grid = levels.GetComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(300f, 124f);
        grid.spacing = new Vector2(24f, 24f);
        grid.constraintCount = 5;
        StyleMenuButton(panel.Find("PrevPageButton"), ControlsY, 300f, 96f, 32f, -648f);
        StyleMenuButton(panel.Find("BackButton"), ControlsY, 360f, 96f, 34f);
        StyleMenuButton(panel.Find("NextPageButton"), ControlsY, 300f, 96f, 32f, 648f);

        Sprite nextFrame = panel.parent.Find("MainMenuPanel/StartButton").GetComponent<Image>().sprite;
        foreach (var button in levels.GetComponentsInChildren<TimeClone.UI.LevelSelectButton>(true))
        {
            var best = button.transform.Find("BestTimeLabel").GetComponent<TextMeshProUGUI>();
            best.fontSize = 24f;
            best.color = ExitGreen;
            var serialized = new SerializedObject(button);
            serialized.FindProperty("nextLevelFrame").objectReferenceValue = nextFrame;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    /// <summary>
    /// Title, a music row, an effects row and a BACK button. Each row is a name and a value above a wide slider
    /// whose whole height takes touches. Every control that opens this panel gets both sliders.
    /// </summary>
    private static void StyleAudioPanel(Transform panel, Sprite frame, Sprite fill, Sprite pip, Vector2 position)
    {
        if (panel == null)
        {
            return;
        }

        foreach (Outline outline in panel.GetComponents<Outline>())
        {
            Object.DestroyImmediate(outline);
        }

        var panelRect = (RectTransform)panel;
        panelRect.anchoredPosition = position;
        panelRect.sizeDelta = AudioPanelSize;
        panel.SetAsLastSibling();
        StylePanel(panel, frame, fill, Violet, 1f);
        panel.GetComponent<Image>().color = OpaqueNavy;

        TextMeshProUGUI title = EnsureText(panel, "Title", "AUDIO", 38f, new Color(0.86f, 0.8f, 1f, 1f));
        title.fontStyle = FontStyles.Bold;
        title.characterSpacing = 10f;
        title.alignment = TextAlignmentOptions.Center;
        PlaceCentred(title.transform, 0f, 208f, 500f, 50f);

        var slider = (RectTransform)panel.Find("MusicVolumeSlider");
        Transform effects = panel.Find("EffectsVolumeSlider");
        if (effects == null)
        {
            effects = Object.Instantiate(slider.gameObject, panel, false).transform;
            effects.name = "EffectsVolumeSlider";
        }

        TextMeshProUGUI musicValue = StyleVolumeRow(panel, slider, "MusicLabel", "MUSIC", "ValueLabel", 140f, fill, pip, Cyan);
        TextMeshProUGUI effectsValue = StyleVolumeRow(panel, effects, "EffectsLabel", "EFFECTS", "EffectsValueLabel", 0f, fill, pip, Magenta);
        Button back = EnsureBackButton(panel);
        PlaceCentred(back.transform, 0f, -190f, 320f, 88f);

        foreach (TimeClone.UI.MusicVolumeControl control in panel.root.GetComponentsInChildren<TimeClone.UI.MusicVolumeControl>(true))
        {
            var serialized = new SerializedObject(control);
            serialized.FindProperty("panelRoot").objectReferenceValue = panel.gameObject;
            serialized.FindProperty("volumeSlider").objectReferenceValue = slider.GetComponent<Slider>();
            serialized.FindProperty("valueLabel").objectReferenceValue = musicValue;
            serialized.FindProperty("effectsSlider").objectReferenceValue = effects.GetComponent<Slider>();
            serialized.FindProperty("effectsValueLabel").objectReferenceValue = effectsValue;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private static TextMeshProUGUI StyleVolumeRow(Transform panel, Transform slider, string labelName, string label,
        string valueName, float y, Sprite fill, Sprite pip, Color color)
    {
        const float RowWidth = 500f;
        const float SliderHeight = 84f;
        TextMeshProUGUI name = EnsureText(panel, labelName, label, 28f, TextWhite);
        name.fontStyle = FontStyles.Bold;
        name.characterSpacing = 6f;
        name.alignment = TextAlignmentOptions.MidlineLeft;
        PlaceCentred(name.transform, 0f, y, RowWidth, 40f);
        TextMeshProUGUI value = EnsureText(panel, valueName, "100%", 28f, TextWhite);
        value.fontStyle = FontStyles.Bold;
        value.alignment = TextAlignmentOptions.MidlineRight;
        PlaceCentred(value.transform, 0f, y, RowWidth, 40f);

        PlaceCentred(slider, 0f, y - 58f, RowWidth, SliderHeight);
        // Invisible, but it makes the whole slider area touchable instead of only the thin track and the handle.
        Image touchArea = slider.GetComponent<Image>();
        if (touchArea == null)
        {
            touchArea = slider.gameObject.AddComponent<Image>();
        }

        touchArea.color = Color.clear;
        StyleTrack(slider.Find("Background"), fill, new Color(0.08f, 0.1f, 0.2f, 1f), TrackHeight);
        StyleTrack(slider.Find("Fill Area/Fill"), fill, color, TrackHeight - SliderHeight);
        var image = slider.Find("Handle Slide Area/Handle").GetComponent<Image>();
        image.sprite = pip;
        image.type = Image.Type.Simple;
        image.preserveAspect = true;
        image.color = new Color(0.85f, 1f, 1f, 1f);
        ((RectTransform)image.transform).sizeDelta = new Vector2(80f, -4f);
        return value;
    }

    /// <summary>The menu panel has a BACK button already; the pause menu gets a copy of its own RESUME button.</summary>
    private static Button EnsureBackButton(Transform panel)
    {
        Transform existing = panel.Find("BackButton");
        if (existing != null)
        {
            return existing.GetComponent<Button>();
        }

        var button = Object.Instantiate(panel.parent.Find("ResumeButton").gameObject, panel, false).GetComponent<Button>();
        button.name = "BackButton";
        var label = button.GetComponentInChildren<TextMeshProUGUI>(true);
        label.name = "BackButton_Label";
        label.text = "BACK";
        for (int i = button.onClick.GetPersistentEventCount() - 1; i >= 0; i--)
        {
            UnityEditor.Events.UnityEventTools.RemovePersistentListener(button.onClick, i);
        }

        UnityEditor.Events.UnityEventTools.AddPersistentListener(button.onClick,
            panel.parent.Find("AudioButton").GetComponent<TimeClone.UI.MusicVolumeControl>().Hide);
        return button;
    }

    private static void PlaceCentred(Transform target, float x, float y, float width, float height)
    {
        var rect = (RectTransform)target;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
        rect.localScale = Vector3.one;
    }

    private const float TrackHeight = 20f;

    private static void StyleTrack(Transform track, Sprite fill, Color color, float heightDelta)
    {
        if (track == null)
        {
            return;
        }

        var image = track.GetComponent<Image>();
        image.sprite = fill;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 6f;
        image.color = color;
        var rect = (RectTransform)track;
        rect.sizeDelta = new Vector2(rect.sizeDelta.x, heightDelta);
    }

    /// <summary>
    /// The menu button art now has transparent corners; the old dark Outline would only draw offset ghosts.
    /// </summary>
    private static void RemoveButtonOutlines(Transform root)
    {
        foreach (Outline outline in root.GetComponentsInChildren<Outline>(true))
        {
            var image = outline.GetComponent<Image>();
            if (image != null && image.sprite != null && AssetDatabase.GetAssetPath(image.sprite).StartsWith(ButtonArtFolder))
            {
                Object.DestroyImmediate(outline);
            }
        }
    }

    /// <summary>Adds the small privacy links to the main menu's lower right corner.</summary>
    [MenuItem("Temporal Echo/Art/Build Privacy Links (Main Menu)")]
    public static void BuildPrivacyLinks()
    {
        if (EditorApplication.isPlaying || EditorSceneManager.GetActiveScene().isDirty)
        {
            Debug.LogWarning("Save the open scene and leave Play mode first.");
            return;
        }

        var scene = EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");
        Transform canvas = GameObject.Find("GameCanvas").transform;
        Transform root = canvas.Find("PrivacyLinks");
        if (root == null)
        {
            root = new GameObject("PrivacyLinks", typeof(RectTransform)).transform;
            root.SetParent(canvas, false);
        }

        // Below the panels, so the level select screen covers the links.
        root.SetSiblingIndex(canvas.Find("BackgroundDimOverlay").GetSiblingIndex() + 1);
        Stretch((RectTransform)root);
        TimeClone.UI.PrivacyLinks links = root.GetComponent<TimeClone.UI.PrivacyLinks>();
        if (links == null)
        {
            links = root.gameObject.AddComponent<TimeClone.UI.PrivacyLinks>();
        }

        var fields = new SerializedObject(links);
        fields.FindProperty("policyLink").objectReferenceValue =
            BuildLink(root, "PolicyLink", "PRIVACY POLICY", 24f, links.OnPolicyPressed);
        fields.FindProperty("adChoicesLink").objectReferenceValue =
            BuildLink(root, "AdChoicesLink", "AD CHOICES", 88f, links.OnAdChoicesPressed);
        fields.ApplyModifiedPropertiesWithoutUndo();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    private static GameObject BuildLink(Transform root, string name, string label, float y, UnityEngine.Events.UnityAction pressed)
    {
        TextMeshProUGUI text = EnsureText(root, name, label, 24f, LabelCyan);
        text.alignment = TextAlignmentOptions.Right;
        text.raycastTarget = true;
        var rect = (RectTransform)text.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
        rect.anchoredPosition = new Vector2(-110f, y);
        rect.sizeDelta = new Vector2(280f, 60f);
        Button button = text.GetComponent<Button>();
        if (button == null)
        {
            button = text.gameObject.AddComponent<Button>();
        }

        button.targetGraphic = text;
        while (button.onClick.GetPersistentEventCount() > 0)
        {
            UnityEditor.Events.UnityEventTools.RemovePersistentListener(button.onClick, 0);
        }

        UnityEditor.Events.UnityEventTools.AddPersistentListener(button.onClick, pressed);
        return text.gameObject;
    }

    /// <summary>
    /// One-off fix for the menu button art, which was exported fully opaque with dark corners. Flood-fills
    /// the dark surround from the image border up to the bright neon outline and turns it into alpha, so
    /// the outer glow stays soft. The inside of the frame stays opaque. Skips images already processed.
    /// </summary>
    [MenuItem("Temporal Echo/Art/Clear Button Backgrounds")]
    public static void ClearButtonBackgrounds()
    {
        foreach (string path in Directory.GetFiles(ButtonArtFolder, "*_Button.png"))
        {
            string assetPath = path.Replace('\\', '/');
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            texture.LoadImage(File.ReadAllBytes(assetPath));
            Color32[] pixels = texture.GetPixels32();
            int width = texture.width;
            int height = texture.height;
            if (pixels[0].a < 255)
            {
                Object.DestroyImmediate(texture);
                continue;
            }

            var outside = new bool[pixels.Length];
            var stack = new System.Collections.Generic.Stack<int>();
            for (int x = 0; x < width; x++)
            {
                stack.Push(x);
                stack.Push((height - 1) * width + x);
            }

            for (int y = 0; y < height; y++)
            {
                stack.Push(y * width);
                stack.Push(y * width + width - 1);
            }

            while (stack.Count > 0)
            {
                int i = stack.Pop();
                if (outside[i] || Brightness(pixels[i]) >= 0.45f)
                {
                    continue;
                }

                outside[i] = true;
                int px = i % width;
                int py = i / width;
                if (px > 0) stack.Push(i - 1);
                if (px < width - 1) stack.Push(i + 1);
                if (py > 0) stack.Push(i - width);
                if (py < height - 1) stack.Push(i + width);
            }

            for (int i = 0; i < pixels.Length; i++)
            {
                if (!outside[i])
                {
                    continue;
                }

                Color32 p = pixels[i];
                float alpha = Mathf.Clamp01((Brightness(p) - 0.03f) / 0.4f);
                float scale = alpha > 0.001f ? 1f / alpha : 0f;
                pixels[i] = new Color32(
                    (byte)Mathf.Min(255f, p.r * scale),
                    (byte)Mathf.Min(255f, p.g * scale),
                    (byte)Mathf.Min(255f, p.b * scale),
                    (byte)Mathf.RoundToInt(alpha * 255f));
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            File.WriteAllBytes(assetPath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
        }

        AssetDatabase.Refresh();
    }

    private static float Brightness(Color32 c)
    {
        return Mathf.Max(c.r, Mathf.Max(c.g, c.b)) / 255f;
    }

    /// <summary>Navy sliced fill on the element itself plus a tinted neon frame child drawn behind its content.</summary>
    private static Image StylePanel(Transform target, Sprite frame, Sprite fill, Color accent, float pixelsPerUnitMultiplier)
    {
        var image = target.GetComponent<Image>();
        image.sprite = fill;
        image.type = Image.Type.Sliced;
        image.color = Navy;
        image.pixelsPerUnitMultiplier = pixelsPerUnitMultiplier;

        Transform existing = target.Find("Frame");
        Image frameImage = existing != null
            ? existing.GetComponent<Image>()
            : new GameObject("Frame", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        frameImage.transform.SetParent(target, false);
        frameImage.transform.SetAsFirstSibling();
        Stretch((RectTransform)frameImage.transform);
        frameImage.sprite = frame;
        frameImage.type = Image.Type.Sliced;
        frameImage.pixelsPerUnitMultiplier = pixelsPerUnitMultiplier;
        frameImage.color = accent;
        frameImage.raycastTarget = false;
        return frameImage;
    }

    private static TextMeshProUGUI EnsureText(Transform parent, string name, string content, float size, Color color)
    {
        Transform existing = parent.Find(name);
        TextMeshProUGUI text = existing != null
            ? existing.GetComponent<TextMeshProUGUI>()
            : new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        text.transform.SetParent(parent, false);
        text.text = content;
        text.fontSize = size;
        text.color = color;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        return text;
    }

    private static void Place(RectTransform rect, Vector2 corner, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = corner;
        rect.pivot = corner;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        // Some scenes carried an old scale on these panels, which made them crowd their neighbours.
        rect.localScale = Vector3.one;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void StyleCloneIcon(Sprite pip)
    {
        GameObject icon = PrefabUtility.LoadPrefabContents(CloneIconPath);
        var image = icon.GetComponent<Image>();
        image.sprite = pip;
        image.preserveAspect = true;
        image.raycastTarget = false;
        ((RectTransform)icon.transform).sizeDelta = new Vector2(36f, 36f);
        PrefabUtility.SaveAsPrefabAsset(icon, CloneIconPath);
        PrefabUtility.UnloadPrefabContents(icon);
    }

    // ---------------------------------------------------------------- sprites

    private static void BuildSprites()
    {
        Directory.CreateDirectory(TextureFolder);
        WriteTexture(FramePath, PanelSize, FramePixel);
        WriteTexture(FillPath, PanelSize, FillPixel);
        WriteTexture(PipPath, 64, PipPixel);
        AssetDatabase.Refresh();

        ConfigureSprite(FramePath, SliceBorder);
        ConfigureSprite(FillPath, SliceBorder);
        ConfigureSprite(PipPath, 0);
    }

    private delegate float PixelAlpha(float x, float y, int size);

    private static void WriteTexture(string path, int size, PixelAlpha alpha)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha(x + 0.5f, y + 0.5f, size)) * 255f);
                pixels[y * size + x] = new Color32(255, 255, 255, a);
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
    }

    private static void ConfigureSprite(string path, int border)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.filterMode = FilterMode.Bilinear;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.spriteBorder = new Vector4(border, border, border, border);
        importer.SaveAndReimport();
    }

    /// <summary>Signed distance (px) to a rectangle with chamfered corners; negative inside.</summary>
    private static float ChamferedBox(float x, float y, int size)
    {
        float half = size * 0.5f;
        float px = Mathf.Abs(x - half);
        float py = Mathf.Abs(y - half);
        float b = half - Padding;
        float qx = px - b;
        float qy = py - b;
        float box = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f);
        float corner = (px + py - (2f * b - Chamfer)) * 0.70710678f;
        return Mathf.Max(box, corner);
    }

    private static float FramePixel(float x, float y, int size)
    {
        float d = ChamferedBox(x, y, size);
        float line = 1f - Mathf.Clamp01(Mathf.Abs(d + 1.6f) - 1.4f);
        float innerLine = 0.35f * (1f - Mathf.Clamp01(Mathf.Abs(d + 7f) - 0.5f));
        float glow = d > 0f ? 0.55f * Mathf.Exp(-d / 4f) : 0.16f * Mathf.Exp(d / 6f);
        return Mathf.Max(line, Mathf.Max(innerLine, glow));
    }

    private static float FillPixel(float x, float y, int size)
    {
        return Mathf.Clamp01(0.5f - ChamferedBox(x, y, size));
    }

    private static float PipPixel(float x, float y, int size)
    {
        float half = size * 0.5f;
        float d = (Mathf.Abs(x - half) + Mathf.Abs(y - half) - 20f) * 0.70710678f;
        float core = Mathf.Clamp01(0.5f - d);
        float glow = d > 0f ? 0.5f * Mathf.Exp(-d / 3f) : 0f;
        return Mathf.Max(core, glow);
    }
}
