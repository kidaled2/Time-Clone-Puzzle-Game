using System;
using System.Collections.Generic;
using System.IO;
using TimeClone.UI;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>
/// The whole game's UI look: draws the button, panel, chip and icon sprites and lays out the main menu, level select,
/// in-level HUD, pause, settings and result screens. Filled rounded buttons with a raised lower edge, one icon per action
/// and one colour per role, trimmed with light edges, corner brackets, echo stripes and a clock dial. It restyles the objects already in each scene (the code and tests find them by name) and is
/// safe to re-run; a new level copies its canvas from _LevelTemplate.
/// </summary>
public static class UiBuilder
{
    private const string Folder = "Assets/Textures/UI/";
    private const string MainMenuPath = "Assets/Scenes/MainMenu.unity";
    private const string TemplatePath = "Assets/Scenes/_LevelTemplate.unity";
    private const string CloneIconPath = "Assets/Prefabs/UI/CloneIcon.prefab";
    private const string ClickSoundPath = "Assets/Sound Effects/ui_button_click.wav";

    // Colour roles. Cyan leads, magenta is cloning, green is the finished level, navy is everything else.
    private static readonly Color Primary = new Color(0.22f, 0.80f, 0.96f);
    private static readonly Color CloneRole = new Color(0.90f, 0.24f, 0.76f);
    private static readonly Color Success = new Color(0.30f, 0.86f, 0.50f);
    private static readonly Color Secondary = new Color(0.25f, 0.32f, 0.53f);
    private static readonly Color PanelNavy = new Color(0.125f, 0.16f, 0.29f);
    private static readonly Color ChipNavy = new Color(0.07f, 0.09f, 0.19f, 0.94f);
    private static readonly Color SwitchOff = new Color(0.05f, 0.07f, 0.15f);
    private static readonly Color Dim = new Color(0.015f, 0.02f, 0.06f, 0.66f);
    private static readonly Color DarkText = new Color(0.02f, 0.09f, 0.17f);
    private static readonly Color LightText = new Color(0.95f, 0.98f, 1f);
    private static readonly Color MutedText = new Color(0.68f, 0.77f, 0.92f);
    private static readonly Color Fail = new Color(1f, 0.45f, 0.45f);

    private const float Margin = 32f;
    private const float Gap = 16f;
    private const float IconButton = 108f;
    private const float ChipHeight = 100f;

    // Button and panel sprites are drawn at twice their size on a 1080p screen.
    private const float Sharpness = 2f;
    // Bottom padding that centres the content on the button's face, above its lower edge.
    private const int FaceLift = 11;

    private static readonly string[] PageNames = { "LABORATORY", "CITY", "RAINFOREST", "VOLCANO" };

    [MenuItem("Temporal Echo/Art/Build UI (All Scenes)")]
    public static void BuildAll()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorSceneManager.GetActiveScene().isDirty)
        {
            Debug.LogError("Build UI: leave Play mode and save the open scene first.");
            return;
        }

        BuildSprites();
        StyleCloneIcon();
        var paths = new List<string>(BackdropBuilder.LevelScenePaths()) { TemplatePath, MainMenuPath };
        foreach (string path in paths)
        {
            var scene = EditorSceneManager.OpenScene(path);
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name != "GameCanvas")
                {
                    continue;
                }

                if (path == MainMenuPath)
                {
                    StyleMenu(root.transform);
                }
                else
                {
                    StyleLevel(root.transform);
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        AssetDatabase.SaveAssets();
    }

    // ---------------------------------------------------------------- main menu

    private static void StyleMenu(Transform canvas)
    {
        Transform menu = canvas.Find("MainMenuPanel");
        StyleButton(menu.Find("StartButton"), Primary, "Play", 46f);
        PlaceCentred(menu.Find("StartButton"), 0f, 18f, 540f, 132f);
        AddEchoes(menu.Find("StartButton"), Primary);
        StyleButton(menu.Find("SelectLevelButton"), Secondary, "Levels", 36f);
        PlaceCentred(menu.Find("SelectLevelButton"), 0f, -112f, 540f, 112f);
        AddEchoes(menu.Find("SelectLevelButton"), Secondary);
        StyleButton(menu.Find("HowToPlayButton"), Secondary, "Help", 24f);
        PlaceCentred(menu.Find("HowToPlayButton"), -134f, -228f, 272f, 100f);
        StyleButton(menu.Find("SettingsButton"), Secondary, "Settings", 25f);
        PlaceCentred(menu.Find("SettingsButton"), 142f, -228f, 256f, 100f);
        BuildSettings(canvas.Find("SettingsPanel"), menu.Find("SettingsButton"), true);
        StyleLevelSelect(canvas.Find("LevelSelectPanel"));

        foreach (string link in new[] { "PolicyLink", "AdChoicesLink" })
        {
            var text = canvas.Find("PrivacyLinks/" + link).GetComponent<TextMeshProUGUI>();
            text.fontSize = 22f;
            text.fontStyle = FontStyles.Bold;
            text.characterSpacing = 0f;
            text.color = MutedText;
        }
    }

    /// <summary>One environment per page: back button, page name, ten large tiles and an arrow on each side.</summary>
    private static void StyleLevelSelect(Transform panel)
    {
        Image backdrop = EnsureImage(panel);
        backdrop.sprite = null;
        backdrop.color = new Color(0.03f, 0.04f, 0.10f, 0.96f);
        backdrop.raycastTarget = true;
        AddDial(panel, Primary, 0.04f, 980f);

        TextMeshProUGUI title = StyleText(panel.Find("LevelSelectTitle"), 50f, LightText, TextAlignmentOptions.Center);
        Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -48f), new Vector2(800f, 64f));
        AddFlanks(title, Primary);
        TextMeshProUGUI page = StyleText(panel.Find("PageIndicator"), 28f, MutedText, TextAlignmentOptions.Center);
        Place(page.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -116f), new Vector2(800f, 40f));

        StyleIconButton(panel.Find("BackButton"), "Back");
        Place((RectTransform)panel.Find("BackButton"), new Vector2(0f, 1f), new Vector2(110f, -40f), Vector2.one * IconButton);
        StyleIconButton(panel.Find("PrevPageButton"), "Back");
        PlaceCentred(panel.Find("PrevPageButton"), -734f, -52f, IconButton, 150f);
        StyleIconButton(panel.Find("NextPageButton"), "Next");
        PlaceCentred(panel.Find("NextPageButton"), 734f, -52f, IconButton, 150f);

        Transform levels = panel.Find("LevelGrid");
        PlaceCentred(levels, 0f, -52f, 1296f, 464f);
        var grid = levels.GetComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(240f, 220f);
        grid.spacing = new Vector2(24f, 24f);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 5;
        grid.childAlignment = TextAnchor.UpperLeft;
        foreach (LevelSelectButton button in levels.GetComponentsInChildren<LevelSelectButton>(true))
        {
            StyleLevelTile(button);
        }

        var pager = new SerializedObject(panel.GetComponentInParent<Canvas>(true).GetComponentInChildren<LevelSelectPager>(true));
        pager.FindProperty("levelsPerPage").intValue = 10;
        SerializedProperty names = pager.FindProperty("pageNames");
        names.arraySize = PageNames.Length;
        for (int i = 0; i < PageNames.Length; i++)
        {
            names.GetArrayElementAtIndex(i).stringValue = PageNames[i];
        }

        pager.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void StyleLevelTile(LevelSelectButton tile)
    {
        Transform button = tile.transform;
        StyleSurface(button, Secondary);
        string level = button.name.Substring(LevelSelectPager.ButtonPrefix.Length);
        TextMeshProUGUI number = StyleText(button.Find(button.name + "_Label"), 84f, LightText, TextAlignmentOptions.Center);
        number.text = level;
        PlaceCentred(number.transform, 0f, 6f, 200f, 100f);
        TextMeshProUGUI best = StyleText(button.Find("BestTimeLabel"), 27f, Success, TextAlignmentOptions.Center);
        PlaceCentred(best.transform, 0f, -56f, 210f, 36f);
        Image icon = EnsureIcon(button, "Lock", MutedText, 52f);
        PlaceCentred(icon.transform, 0f, -42f, 52f, 52f);
        icon.gameObject.SetActive(false);

        Transform done = EnsureChild(button, "DoneMark");
        Place((RectTransform)done, Vector2.one, new Vector2(-14f, -12f), Vector2.one * 44f);
        SetPill(EnsureImage(done), Success, 44f);
        done.GetComponent<Image>().raycastTarget = false;
        PlaceCentred(EnsureIcon(done, "Check", DarkText, 30f).transform, 0f, 0f, 30f, 30f);
        done.gameObject.SetActive(false);

        var data = new SerializedObject(tile);
        data.FindProperty("doneMark").objectReferenceValue = done.gameObject;
        data.FindProperty("bestTimeLabel").objectReferenceValue = best;
        data.FindProperty("numberLabel").objectReferenceValue = number;
        data.FindProperty("lockIcon").objectReferenceValue = icon.gameObject;
        data.FindProperty("nextColor").colorValue = Primary;
        data.FindProperty("nextTextColor").colorValue = DarkText;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    // ---------------------------------------------------------------- level

    private static void StyleLevel(Transform canvas)
    {
        Transform safeArea = canvas.Find("SafeArea");
        StyleTimer(safeArea.Find("TimerPanel"));
        StyleCloneCounter(safeArea.Find("CloneCounterPanel"));
        StyleIconButton(safeArea.Find("PauseButton"), "Pause");
        Place((RectTransform)safeArea.Find("PauseButton"), Vector2.one, new Vector2(-Margin, -Margin), Vector2.one * IconButton);
        StyleIconButton(safeArea.Find("ResetButton"), "Restart");
        Place((RectTransform)safeArea.Find("ResetButton"), Vector2.one, new Vector2(-Margin - IconButton - Gap, -Margin), Vector2.one * IconButton);
        StyleButton(safeArea.Find("CloneButton"), CloneRole, "Clone", 42f);
        Place((RectTransform)safeArea.Find("CloneButton"), new Vector2(1f, 0f), new Vector2(-Margin, Margin), new Vector2(348f, 140f));

        StylePlanningCard(safeArea.Find("PlanningCard"));
        StyleTutorialCard(safeArea.Find("TutorialHintCard"));
        StyleObjective(safeArea);
        StyleCompleteScreen(canvas.Find("LevelCompletePanel"));
        StyleTimeUpScreen(canvas.Find("TimeUpPanel"));
        StylePauseMenu(canvas.Find("PauseMenuPanel"));
    }

    private static void StyleTimer(Transform panel)
    {
        Place((RectTransform)panel, new Vector2(0f, 1f), new Vector2(Margin, -Margin), new Vector2(206f, ChipHeight));
        StyleChip(panel);
        Image clock = EnsureIcon(panel, "Clock", Primary, 50f);
        Place(clock.rectTransform, new Vector2(0f, 0.5f), new Vector2(26f, 0f), Vector2.one * 50f);
        PlaceChipText(panel.Find("TimerLabel"), 20f, MutedText, 92f, 24f, 26f);
        PlaceChipText(panel.Find("TimerText"), 46f, LightText, 92f, -14f, 52f);
        Transform best = panel.Find("BestTimeText");
        if (best != null)
        {
            TextMeshProUGUI text = StyleText(best, 24f, LightText, TextAlignmentOptions.MidlineLeft);
            Place(text.rectTransform, new Vector2(0f, 0f), new Vector2(26f, -8f), new Vector2(260f, 32f));
            text.rectTransform.pivot = new Vector2(0f, 1f);
            // It has no chip behind it, so it needs its own contrast.
            text.fontSharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(
                "Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF - Drop Shadow.mat");
        }

        // The clock follows the timer's warning colours.
        var data = new SerializedObject(panel.GetComponent<TurnTimerUI>());
        data.FindProperty("frameGraphic").objectReferenceValue = clock;
        data.FindProperty("frameColorNormal").colorValue = Primary;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void StyleCloneCounter(Transform panel)
    {
        var counter = new SerializedObject(panel.GetComponentInParent<Canvas>(true).GetComponentInChildren<CloneCounterUI>(true));
        int slots = counter.FindProperty("maxDisplayIcons").intValue;
        var level = Object.FindFirstObjectByType<LevelResetManager>(FindObjectsInactive.Include);
        var config = level != null ? new SerializedObject(level).FindProperty("levelConfig").objectReferenceValue as LevelConfig : null;
        if (config != null)
        {
            slots = Mathf.Min(slots, config.maxTurns - 1);
        }

        slots = Mathf.Max(2, slots);
        counter.FindProperty("colorAvailable").colorValue = new Color(1f, 0.46f, 0.90f);
        counter.FindProperty("colorUsed").colorValue = new Color(1f, 1f, 1f, 0.2f);
        counter.ApplyModifiedPropertiesWithoutUndo();

        Place((RectTransform)panel, new Vector2(0f, 1f), new Vector2(Margin + 206f + Gap, -Margin), new Vector2(84f + slots * 48f, ChipHeight));
        StyleChip(panel);
        PlaceChipText(panel.Find("CloneLabel"), 20f, MutedText, 32f, 24f, 26f);
        var row = (RectTransform)panel.Find("IconRow");
        Place(row, new Vector2(0f, 0.5f), new Vector2(30f, -13f), new Vector2(slots * 48f, 44f));
        var layout = row.GetComponent<HorizontalLayoutGroup>();
        layout.spacing = 6f;
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.padding = new RectOffset();
    }

    private static void PlaceChipText(Transform target, float size, Color color, float x, float y, float height)
    {
        TextMeshProUGUI text = StyleText(target, size, color, TextAlignmentOptions.MidlineLeft);
        Place(text.rectTransform, new Vector2(0f, 0.5f), new Vector2(x, y), new Vector2(150f, height));
    }

    /// <summary>The line of a level with rings ("Hold two rings together") sits in its own chip, lower left.</summary>
    private static void StyleObjective(Transform safeArea)
    {
        Transform chip = safeArea.Find("ObjectiveChip");
        Transform text = safeArea.Find("ChordScore");
        if (text == null && chip == null)
        {
            return;
        }

        if (chip == null)
        {
            chip = new GameObject("ObjectiveChip", typeof(RectTransform), typeof(Image)).transform;
            chip.gameObject.layer = safeArea.gameObject.layer;
            chip.SetParent(safeArea, false);
            chip.SetSiblingIndex(text.GetSiblingIndex());
            text.SetParent(chip, false);
        }

        // A lock with more than one chord also lists their order on a second line.
        var ringLock = Object.FindFirstObjectByType<ResonanceLock>(FindObjectsInactive.Include);
        bool twoLines = ringLock != null && new SerializedObject(ringLock).FindProperty("sequence").arraySize > 1;
        Vector2 size = twoLines ? new Vector2(624f, 108f) : new Vector2(540f, 76f);
        Place((RectTransform)chip, Vector2.zero, new Vector2(Margin, Margin), size);
        StyleChip(chip);
        Image icon = EnsureIcon(chip, "Ring", new Color(1f, 0.46f, 0.90f), 40f);
        Place(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(24f, 0f), Vector2.one * 40f);
        TextMeshProUGUI label = StyleText(chip.Find("ChordScore"), 27f, LightText, TextAlignmentOptions.MidlineLeft);
        Place(label.rectTransform, new Vector2(0f, 0.5f), new Vector2(80f, 0f), new Vector2(size.x - 110f, size.y - 20f));
    }

    private static void StylePlanningCard(Transform card)
    {
        Place((RectTransform)card, new Vector2(0.5f, 1f), new Vector2(0f, -Margin), new Vector2(520f, ChipHeight));
        StyleChip(card);
        TextMeshProUGUI title = StyleText(card.Find("Title"), 27f, Primary, TextAlignmentOptions.Center);
        PlaceCentred(title.transform, 0f, 18f, 460f, 34f);
        TextMeshProUGUI body = StyleText(card.Find("Body"), 24f, LightText, TextAlignmentOptions.Center);
        body.fontStyle = FontStyles.Normal;
        PlaceCentred(body.transform, 0f, -19f, 460f, 32f);
    }

    /// <summary>TutorialGuide sizes and places this card; only its look and text sizes are set here.</summary>
    private static void StyleTutorialCard(Transform card)
    {
        if (card == null)
        {
            return;
        }

        StylePanel(card, new Color(PanelNavy.r, PanelNavy.g, PanelNavy.b, 0.95f), Primary);
        StyleText(card.Find("StepLabel"), 23f, Primary, TextAlignmentOptions.TopLeft);
        TextMeshProUGUI hint = StyleText(card.Find("HintText"), 32f, LightText, TextAlignmentOptions.TopLeft);
        hint.fontStyle = FontStyles.Normal;
        hint.textWrappingMode = TextWrappingModes.Normal;
        var guide = new SerializedObject(Object.FindFirstObjectByType<TutorialGuide>(FindObjectsInactive.Include));
        guide.FindProperty("textPadding").vector2Value = new Vector2(48f, 40f);
        guide.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void StyleCompleteScreen(Transform screen)
    {
        StyleBackdrop(screen, 0.42f);
        Transform card = screen.Find("Card");
        ((RectTransform)card).sizeDelta = new Vector2(1100f, 400f);
        StylePanel(card, PanelNavy, Success);
        AddDial(card, Success, 0.05f, 340f);
        AddEmblem(card, "Check", Success);
        TextMeshProUGUI title = StyleText(card.Find("Title"), 56f, Success, TextAlignmentOptions.Center);
        PlaceCentred(title.transform, 0f, 98f, 900f, 70f);
        AddFlanks(title, Success);
        TextMeshProUGUI time = StyleText(card.Find("TimeText"), 32f, LightText, TextAlignmentOptions.Center);
        PlaceCentred(time.transform, 0f, 30f, 400f, 44f);
        StyleText(card.Find("NewBestText"), 24f, Success, TextAlignmentOptions.MidlineLeft);
        PlaceCentred(card.Find("NewBestText"), 250f, 30f, 180f, 36f);
        StyleResultButtons(card, true);
    }

    private static void StyleTimeUpScreen(Transform screen)
    {
        StyleBackdrop(screen, Dim.a);
        Transform card = screen.Find("Card");
        ((RectTransform)card).sizeDelta = new Vector2(780f, 400f);
        StylePanel(card, PanelNavy, Fail);
        AddDial(card, Fail, 0.05f, 340f);
        AddEmblem(card, "Clock", Fail);
        TextMeshProUGUI title = StyleText(card.Find("Title"), 56f, Fail, TextAlignmentOptions.Center);
        PlaceCentred(title.transform, 0f, 98f, 680f, 70f);
        AddFlanks(title, Fail);
        TextMeshProUGUI body = StyleText(card.Find("Body"), 30f, LightText, TextAlignmentOptions.Center);
        PlaceCentred(body.transform, 0f, 30f, 680f, 44f);
        StyleResultButtons(card, false);
    }

    /// <summary>The leading button is the widest and sits on the right, under the thumb.</summary>
    private static void StyleResultButtons(Transform card, bool won)
    {
        var row = (RectTransform)card.Find("Buttons");
        PlaceCentred(row, 0f, -94f, 1000f, 116f);
        row.GetComponent<HorizontalLayoutGroup>().spacing = 12f;
        StyleResultButton(row.Find("ResultMenuButton"), Secondary, "Home", 28f, 280f);
        StyleResultButton(row.Find("ReplayButton"), won ? Secondary : Primary, "Restart", won ? 28f : 34f, won ? 290f : 340f);
        if (won)
        {
            StyleResultButton(row.Find("NextLevelButton"), Success, "Next", 34f, 360f);
        }
    }

    private static void StyleResultButton(Transform button, Color color, string icon, float fontSize, float width)
    {
        StyleButton(button, color, icon, fontSize);
        ((RectTransform)button).sizeDelta = new Vector2(width, 116f);
        button.SetAsLastSibling();
    }

    private static void StylePauseMenu(Transform panel)
    {
        panel.GetComponent<Image>().color = Dim;
        Transform card = panel.Find("PauseMenuCard");
        PlaceCentred(card, 0f, -12f, 600f, 596f);
        StylePanel(card, PanelNavy, Primary);
        AddDial(card, Primary, 0.03f, 500f);
        AddEmblem(card, "Pause", Primary);
        TextMeshProUGUI title = StyleText(card.Find("PauseTitle"), 48f, LightText, TextAlignmentOptions.Center);
        PlaceCentred(title.transform, 0f, 192f, 480f, 60f);
        AddFlanks(title, Primary);
        StyleButton(card.Find("ResumeButton"), Primary, "Play", 40f);
        PlaceCentred(card.Find("ResumeButton"), 0f, 78f, 480f, 124f);
        AddEchoes(card.Find("ResumeButton"), Primary);
        StyleButton(card.Find("SettingsButton"), Secondary, "Settings", 34f);
        PlaceCentred(card.Find("SettingsButton"), 0f, -50f, 480f, 112f);
        StyleButton(card.Find("QuitToMainMenuButton"), Secondary, "Home", 34f);
        PlaceCentred(card.Find("QuitToMainMenuButton"), 0f, -170f, 480f, 112f);
        BuildSettings(panel.Find("SettingsPanel"), card.Find("SettingsButton"), false);
    }

    // ---------------------------------------------------------------- settings

    private const float SettingsWidth = 720f;
    private const float RowHeight = 92f;
    private const float RowTextX = 58f;

    /// <summary>
    /// One row per setting on a card in the middle of a dimmed screen, the same in the main menu and the pause menu.
    /// Only the main menu offers to reset the progress.
    /// </summary>
    private static void BuildSettings(Transform panel, Transform openButton, bool inMenu)
    {
        Stretch(panel);
        Image dim = EnsureImage(panel);
        dim.sprite = null;
        dim.color = inMenu ? new Color(Dim.r, Dim.g, Dim.b, 0.8f) : Dim;
        dim.raycastTarget = true;

        float height = inMenu ? 760f : 640f;
        float top = height * 0.5f - 28f;
        Transform card = panel.Find("Card");
        PlaceCentred(card, 0f, 0f, SettingsWidth + 160f, height);
        StylePanel(card, PanelNavy, Primary);
        AddDial(card, Primary, 0.03f, height - 80f);
        AddEmblem(card, "Settings", Primary);
        TextMeshProUGUI title = StyleText(card.Find("Title"), 46f, LightText, TextAlignmentOptions.Center);
        title.text = "SETTINGS";
        PlaceCentred(title.transform, 0f, top - 62f, 500f, 60f);
        AddFlanks(title, Primary);
        StyleIconButton(card.Find("BackButton"), "Close");
        PlaceCentred(card.Find("BackButton"), SettingsWidth * 0.5f + 4f, top - 56f, 92f, 92f);
        PlaceCentred(card.Find("BackButton/Icon"), 0f, FaceLift * 0.5f, 46f, 46f);

        StyleVolumeRow(card, "MusicVolumeSlider", "MusicLabel", "ValueLabel", "Music", top - 172f);
        StyleVolumeRow(card, "EffectsVolumeSlider", "EffectsLabel", "EffectsValueLabel", "Sound", top - 172f - RowHeight);
        Toggle vibration = BuildSwitchRow(card, "VibrationToggle", "VIBRATION", "Vibration", top - 172f - RowHeight * 2f);
        Toggle saver = BuildSwitchRow(card, "BatterySaverToggle", "BATTERY SAVER", "Battery", top - 172f - RowHeight * 3f);
        TextMeshProUGUI version = StyleText(EnsureText(card, "VersionLabel", "VERSION"), 20f, MutedText, TextAlignmentOptions.Center);
        version.fontStyle = FontStyles.Normal;
        PlaceCentred(version.transform, 0f, -height * 0.5f + 62f, 400f, 28f);

        var settings = panel.GetComponent<SettingsPanel>();
        GameObject confirmation = inMenu ? BuildReset(card, settings, height) : null;
        var data = new SerializedObject(settings);
        data.FindProperty("panelRoot").objectReferenceValue = panel.gameObject;
        data.FindProperty("vibrationToggle").objectReferenceValue = vibration;
        data.FindProperty("batterySaverToggle").objectReferenceValue = saver;
        data.FindProperty("versionLabel").objectReferenceValue = version;
        data.FindProperty("resetConfirmation").objectReferenceValue = confirmation;
        data.ApplyModifiedPropertiesWithoutUndo();

        openButton.Find(openButton.name + "_Label").GetComponent<TextMeshProUGUI>().text = "SETTINGS";
        SetClick(openButton, settings.Show);
        SetClick(card.Find("BackButton"), settings.Hide);
        panel.SetAsLastSibling();
        panel.gameObject.SetActive(false);
    }

    /// <summary>The reset button, and the question that covers the card before anything is deleted.</summary>
    private static GameObject BuildReset(Transform card, SettingsPanel settings, float height)
    {
        Transform reset = EnsureButton(card, "ResetProgressButton", "RESET PROGRESS");
        StyleButton(reset, Secondary, "Restart", 26f);
        PlaceCentred(reset, 0f, -height * 0.5f + 138f, 380f, 96f);
        SetClick(reset, settings.OnResetPressed);

        Transform question = EnsureChild(card, "ResetConfirmation");
        PlaceCentred(question, 0f, 0f, SettingsWidth + 160f, height);
        StylePanel(question, PanelNavy, Fail);
        AddDial(question, Fail, 0.035f, height - 80f);
        AddEmblem(question, "Restart", Fail);
        TextMeshProUGUI title = StyleText(EnsureText(question, "Title", "RESET PROGRESS?"), 46f, LightText, TextAlignmentOptions.Center);
        PlaceCentred(title.transform, 0f, 130f, SettingsWidth, 60f);
        AddFlanks(title, Fail);
        TextMeshProUGUI body = StyleText(
            EnsureText(question, "Body", "All completed levels and best times will be deleted.\nThis cannot be undone."),
            28f, MutedText, TextAlignmentOptions.Center);
        body.fontStyle = FontStyles.Normal;
        PlaceCentred(body.transform, 0f, 34f, SettingsWidth + 60f, 90f);
        Transform cancel = EnsureButton(question, "CancelResetButton", "CANCEL");
        StyleButton(cancel, Secondary, null, 32f);
        PlaceCentred(cancel, -176f, -110f, 328f, 116f);
        SetClick(cancel, settings.OnResetCancelled);
        Transform confirm = EnsureButton(question, "ConfirmResetButton", "RESET");
        StyleButton(confirm, Fail, null, 32f);
        PlaceCentred(confirm, 176f, -110f, 328f, 116f);
        SetClick(confirm, settings.OnResetConfirmed);
        question.SetAsLastSibling();
        question.gameObject.SetActive(false);
        return question.gameObject;
    }

    /// <summary>Name left, slider in the middle, percentage right.</summary>
    private static void StyleVolumeRow(Transform card, string sliderName, string labelName, string valueName, string icon, float y)
    {
        const float SliderWidth = 340f;
        const float TouchHeight = 84f;
        TextMeshProUGUI label = StyleText(card.Find(labelName), 30f, LightText, TextAlignmentOptions.MidlineLeft);
        PlaceCentred(label.transform, RowTextX * 0.5f, y, SettingsWidth - RowTextX, 40f);
        AddRowDecor(card, labelName + "Decor", icon, y);
        TextMeshProUGUI value = StyleText(card.Find(valueName), 28f, MutedText, TextAlignmentOptions.MidlineRight);
        PlaceCentred(value.transform, 0f, y, SettingsWidth, 40f);

        Transform slider = card.Find(sliderName);
        PlaceCentred(slider, 80f, y, SliderWidth, TouchHeight);
        StyleTrack(slider.Find("Background"), SwitchOff, 24f);
        StyleTrack(slider.Find("Fill Area/Fill"), Primary, 24f - TouchHeight);
        var knob = slider.Find("Handle Slide Area/Handle").GetComponent<Image>();
        SetKnob(knob);
        ((RectTransform)knob.transform).sizeDelta = new Vector2(72f, -12f);
    }

    /// <summary>Name left and a switch right; the whole row can be tapped.</summary>
    private static Toggle BuildSwitchRow(Transform card, string name, string label, string icon, float y)
    {
        Transform row = EnsureChild(card, name);
        PlaceCentred(row, 0f, y, SettingsWidth, RowHeight - 4f);
        Image touchArea = EnsureImage(row);
        touchArea.color = Color.clear;
        TextMeshProUGUI text = StyleText(EnsureText(row, name + "_Label", label), 30f, LightText, TextAlignmentOptions.MidlineLeft);
        PlaceCentred(text.transform, RowTextX * 0.5f, 0f, SettingsWidth - RowTextX, 40f);
        AddRowDecor(row, "Decor", icon, 0f);

        Transform track = EnsureChild(row, "Track");
        Place((RectTransform)track, new Vector2(1f, 0.5f), Vector2.zero, new Vector2(112f, 60f));
        SetPill(EnsureImage(track), SwitchOff, 60f);
        track.GetComponent<Image>().raycastTarget = false;
        Transform knob = EnsureChild(track, "Knob");
        PlaceCentred(knob, -26f, 0f, 66f, 66f);
        SetKnob(EnsureImage(knob));
        knob.GetComponent<Image>().raycastTarget = false;

        var toggle = Ensure<Toggle>(row);
        toggle.transition = Selectable.Transition.None;
        toggle.targetGraphic = touchArea;
        toggle.graphic = null;
        var data = new SerializedObject(Ensure<ToggleSwitch>(row));
        data.FindProperty("track").objectReferenceValue = track.GetComponent<Image>();
        data.FindProperty("knob").objectReferenceValue = knob;
        data.FindProperty("onColor").colorValue = Primary;
        data.FindProperty("offColor").colorValue = SwitchOff;
        data.FindProperty("knobOffset").floatValue = 26f;
        data.ApplyModifiedPropertiesWithoutUndo();
        return toggle;
    }

    private static void SetKnob(Image knob)
    {
        knob.sprite = Load("UI_Knob");
        knob.type = Image.Type.Simple;
        knob.preserveAspect = true;
        knob.color = Color.white;
    }

    private static void StyleTrack(Transform track, Color color, float heightDelta)
    {
        var image = track.GetComponent<Image>();
        SetPill(image, color, 24f);
        var rect = (RectTransform)track;
        rect.sizeDelta = new Vector2(rect.sizeDelta.x, heightDelta);
    }

    // ---------------------------------------------------------------- shared pieces

    /// <summary>Icon and label side by side in the middle, so the pair stays centred when the label changes.</summary>
    private static void StyleButton(Transform button, Color color, string icon, float fontSize)
    {
        StyleSurface(button, color);
        Color content = ContentColor(color);
        float iconSize = Mathf.Round(fontSize * (icon == "Clone" ? 1.6f : 1.3f));
        if (icon != null)
        {
            Image image = EnsureIcon(button, icon, content, iconSize);
            // An arrow points onwards from the end of the label; every other icon leads it.
            image.transform.SetSiblingIndex(icon == "Next" ? button.childCount - 1 : 0);
            var element = Ensure<LayoutElement>(image.transform);
            element.preferredWidth = element.preferredHeight = iconSize;
        }

        StyleText(button.Find(button.name + "_Label"), fontSize, content, TextAlignmentOptions.Center);

        button.Find("Trim").SetAsFirstSibling();
        var layout = Ensure<HorizontalLayoutGroup>(button);
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.spacing = Mathf.Round(fontSize * 0.45f);
        layout.padding = new RectOffset(0, 0, 0, FaceLift);
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
    }

    private static void StyleIconButton(Transform button, string icon)
    {
        StyleSurface(button, Secondary);
        Transform label = button.Find(button.name + "_Label");
        if (label != null)
        {
            label.gameObject.SetActive(false);
        }

        foreach (string old in new[] { "PauseIcon", "ResetIcon" })
        {
            Transform unused = button.Find(old);
            if (unused != null)
            {
                Object.DestroyImmediate(unused.gameObject);
            }
        }

        Image image = EnsureIcon(button, icon, LightText, 56f);
        PlaceCentred(image.transform, 0f, FaceLift * 0.5f, 56f, 56f);
    }

    /// <summary>The raised button shape in one colour. Pressing darkens it and ButtonPressFeedback shrinks it.</summary>
    private static void StyleSurface(Transform target, Color color)
    {
        RemoveOldLook(target);
        Image image = EnsureImage(target);
        image.sprite = Load("UI_Button");
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = Sharpness;
        image.preserveAspect = false;
        image.color = color;
        image.raycastTarget = true;
        AddTrim(target, "UI_ButtonTrim", Color.Lerp(color, Color.white, 0.62f), Sharpness);

        var button = target.GetComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;
        ColorBlock colors = ColorBlock.defaultColorBlock;
        colors.highlightedColor = colors.selectedColor = Color.white;
        colors.pressedColor = new Color(0.82f, 0.82f, 0.88f);
        colors.disabledColor = new Color(0.5f, 0.5f, 0.58f, 0.75f);
        button.colors = colors;

        var feedback = target.GetComponent<ButtonPressFeedback>();
        if (feedback != null)
        {
            var data = new SerializedObject(feedback);
            data.FindProperty("idlePulse").boolValue = false;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    private static void StylePanel(Transform target, Color color, Color accent)
    {
        RemoveOldLook(target);
        Image image = EnsureImage(target);
        image.sprite = Load("UI_Panel");
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = Sharpness;
        image.color = color;
        AddTrim(target, "UI_PanelTrim", accent, Sharpness);
    }

    private static void StyleChip(Transform target)
    {
        RemoveOldLook(target);
        SetPill(EnsureImage(target), ChipNavy, 64f);
        AddTrim(target, "UI_PillTrim", new Color(Primary.r, Primary.g, Primary.b, 0.5f), PillSize / 64f);
    }

    // ---------------------------------------------------------------- ornaments

    /// <summary>The light edge of a button, panel or chip: a sliced picture over its whole surface, under its content.</summary>
    private static void AddTrim(Transform target, string sprite, Color color, float pixelsPerUnit)
    {
        Image trim = AddOrnament(target, "Trim", sprite, color);
        Stretch(trim.transform);
        trim.type = Image.Type.Sliced;
        trim.pixelsPerUnitMultiplier = pixelsPerUnit;
        trim.transform.SetAsFirstSibling();
    }

    /// <summary>Slanted stripes that fade inwards from both ends of a wide button, like the echoes of a move.</summary>
    private static void AddEchoes(Transform button, Color surface)
    {
        Color color = ContentColor(surface);
        color.a = surface == Secondary ? 0.16f : 0.24f;
        float height = ((RectTransform)button).sizeDelta.y * 0.36f;
        for (int side = -1; side <= 1; side += 2)
        {
            Image echo = AddOrnament(button, side < 0 ? "EchoLeft" : "EchoRight", "UI_Echo", color);
            Place(echo.rectTransform, new Vector2(0.5f, 0.5f),
                new Vector2(side * (((RectTransform)button).sizeDelta.x * 0.5f - 50f), FaceLift * 0.5f), Vector2.one * height);
            echo.transform.localScale = new Vector3(-side, 1f, 1f);
            echo.transform.SetSiblingIndex(1);
        }
    }

    /// <summary>A faint clock dial behind the content.</summary>
    private static void AddDial(Transform target, Color color, float alpha, float size)
    {
        Image dial = AddOrnament(target, "Dial", "UI_Dial", new Color(color.r, color.g, color.b, alpha));
        PlaceCentred(dial.transform, 0f, 0f, size, size);
        dial.transform.SetAsFirstSibling();
    }

    /// <summary>A round badge that sits on the upper edge of a card and names the screen with an icon.</summary>
    private static void AddEmblem(Transform card, string icon, Color color)
    {
        const float Size = 104f;
        Transform emblem = EnsureChild(card, "Emblem");
        PlaceCentred(emblem, 0f, ((RectTransform)card).sizeDelta.y * 0.5f - 12f, Size, Size);
        SetPill(EnsureImage(emblem), color, Size);
        emblem.GetComponent<Image>().raycastTarget = false;
        Image face = EnsureImage(EnsureChild(emblem, "Face"));
        PlaceCentred(face.transform, 0f, 0f, Size - 12f, Size - 12f);
        SetPill(face, new Color(ChipNavy.r, ChipNavy.g, ChipNavy.b, 1f), Size - 12f);
        face.raycastTarget = false;
        Image image = EnsureIcon(emblem, icon, color, 54f);
        PlaceCentred(image.transform, 0f, 0f, 54f, 54f);
        image.transform.SetAsLastSibling();
    }

    /// <summary>A line with a diamond on each side of a title, fading outwards.</summary>
    private static void AddFlanks(TextMeshProUGUI title, Color color)
    {
        float x = TextWidth(title) * 0.5f + 24f;
        for (int side = -1; side <= 1; side += 2)
        {
            Image flank = AddOrnament(title.transform, side < 0 ? "FlankLeft" : "FlankRight", "UI_Flank", color);
            PlaceCentred(flank.transform, side * (x + 56f), 0f, 112f, 14f);
            flank.transform.localScale = new Vector3(-side, 1f, 1f);
        }
    }

    /// <summary>Width of one line from the font's own numbers; TMP cannot measure a text on a closed screen.</summary>
    private static float TextWidth(TextMeshProUGUI text)
    {
        TMP_FontAsset font = text.font;
        float scale = text.fontSize / font.faceInfo.pointSize * font.faceInfo.scale;
        float width = 0f;
        foreach (char letter in text.text)
        {
            TMP_Character character;
            if (font.characterLookupTable.TryGetValue(letter, out character))
            {
                width += character.glyph.metrics.horizontalAdvance * scale;
            }

            width += (font.boldSpacing + text.characterSpacing) * text.fontSize * 0.01f;
        }

        return width;
    }

    /// <summary>The icon in front of a setting and the thin line under its row.</summary>
    private static void AddRowDecor(Transform parent, string name, string icon, float y)
    {
        Transform decor = EnsureChild(parent, name);
        PlaceCentred(decor, 0f, y, SettingsWidth, RowHeight);
        Image image = EnsureIcon(decor, icon, Primary, 40f);
        Place(image.rectTransform, new Vector2(0f, 0.5f), Vector2.zero, Vector2.one * 40f);
        Image line = EnsureImage(EnsureChild(decor, "Line"));
        line.color = new Color(MutedText.r, MutedText.g, MutedText.b, 0.08f);
        line.raycastTarget = false;
        Place(line.rectTransform, new Vector2(0.5f, 0f), Vector2.zero, new Vector2(SettingsWidth, 2f));
        decor.SetSiblingIndex(parent.Find("Trim") != null ? 2 : 0);
    }

    private static Image AddOrnament(Transform parent, string name, string sprite, Color color)
    {
        Transform ornament = EnsureChild(parent, name);
        Ensure<LayoutElement>(ornament).ignoreLayout = true;
        Image image = EnsureImage(ornament);
        image.sprite = Load(sprite);
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    // ---------------------------------------------------------------- shared pieces

    /// <summary>Rounded bar; <paramref name="roundness"/> is the height at which its ends are half circles.</summary>
    private static void SetPill(Image image, Color color, float roundness)
    {
        image.sprite = Load("UI_Pill");
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = PillSize / roundness;
        image.color = color;
    }

    private static void StyleBackdrop(Transform screen, float alpha)
    {
        screen.GetComponent<Image>().color = new Color(Dim.r, Dim.g, Dim.b, alpha);
    }

    private static void RemoveOldLook(Transform target)
    {
        foreach (Outline outline in target.GetComponents<Outline>())
        {
            Object.DestroyImmediate(outline);
        }

        Transform frame = target.Find("Frame");
        if (frame != null)
        {
            Object.DestroyImmediate(frame.gameObject);
        }
    }

    private static Image EnsureIcon(Transform parent, string icon, Color color, float size)
    {
        Image image = EnsureImage(EnsureChild(parent, "Icon"));
        image.sprite = Load("Icon_" + icon);
        image.type = Image.Type.Simple;
        image.preserveAspect = true;
        image.color = color;
        image.raycastTarget = false;
        image.rectTransform.sizeDelta = Vector2.one * size;
        return image;
    }

    private static TextMeshProUGUI StyleText(Transform target, float size, Color color, TextAlignmentOptions alignment)
    {
        var text = target.GetComponent<TextMeshProUGUI>();
        text.enableAutoSizing = false;
        text.fontSize = size;
        text.fontStyle = FontStyles.Bold;
        text.characterSpacing = 1f;
        text.color = color;
        text.alignment = alignment;
        text.margin = Vector4.zero;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        return text;
    }

    private static Color ContentColor(Color surface)
    {
        return surface == Primary || surface == Success || surface == Fail ? DarkText : LightText;
    }

    private static Image EnsureImage(Transform target)
    {
        return Ensure<Image>(target);
    }

    private static T Ensure<T>(Transform target) where T : Component
    {
        var component = target.GetComponent<T>();
        return component != null ? component : target.gameObject.AddComponent<T>();
    }

    private static Transform EnsureChild(Transform parent, string name)
    {
        Transform child = parent.Find(name);
        if (child == null)
        {
            child = new GameObject(name, typeof(RectTransform)).transform;
            child.gameObject.layer = parent.gameObject.layer;
            child.SetParent(parent, false);
        }

        return child;
    }

    private static Transform EnsureText(Transform parent, string name, string text)
    {
        Transform child = EnsureChild(parent, name);
        var label = Ensure<TextMeshProUGUI>(child);
        label.text = text;
        if (label.font == null)
        {
            // A text made on a closed screen does not pick its font by itself.
            label.font = TMP_Settings.defaultFontAsset;
        }

        return child;
    }

    private static Transform EnsureButton(Transform parent, string name, string label)
    {
        Transform button = EnsureChild(parent, name);
        EnsureImage(button);
        Ensure<Button>(button);
        var feedback = new SerializedObject(Ensure<ButtonPressFeedback>(button));
        feedback.FindProperty("clickClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(ClickSoundPath);
        feedback.ApplyModifiedPropertiesWithoutUndo();
        EnsureText(button, name + "_Label", label);
        return button;
    }

    private static void SetClick(Transform target, UnityEngine.Events.UnityAction action)
    {
        var button = target.GetComponent<Button>();
        button.onClick = new Button.ButtonClickedEvent();
        UnityEventTools.AddPersistentListener(button.onClick, action);
        EditorUtility.SetDirty(button);
    }

    private static void Stretch(Transform target)
    {
        var rect = (RectTransform)target;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;
    }

    private static void PlaceCentred(Transform target, float x, float y, float width, float height)
    {
        Place((RectTransform)target, new Vector2(0.5f, 0.5f), new Vector2(x, y), new Vector2(width, height));
    }

    /// <summary>Anchor and pivot share one point of the parent, for example its upper right corner.</summary>
    private static void Place(RectTransform rect, Vector2 corner, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = corner;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        rect.localScale = Vector3.one;
    }

    private static Sprite Load(string name)
    {
        return AssetDatabase.LoadAssetAtPath<Sprite>(Folder + name + ".png");
    }

    private static void StyleCloneIcon()
    {
        GameObject icon = PrefabUtility.LoadPrefabContents(CloneIconPath);
        var image = icon.GetComponent<Image>();
        image.sprite = Load("Icon_Robot");
        image.preserveAspect = true;
        image.raycastTarget = false;
        ((RectTransform)icon.transform).sizeDelta = new Vector2(42f, 42f);
        PrefabUtility.SaveAsPrefabAsset(icon, CloneIconPath);
        PrefabUtility.UnloadPrefabContents(icon);
    }

    // ---------------------------------------------------------------- sprites

    private const int PillSize = 128;
    private const int IconSize = 128;

    private delegate Color Pixel(float x, float y);

    private delegate float Shape(Vector2 p);

    private static void BuildSprites()
    {
        Directory.CreateDirectory(Folder);
        // Grey levels are multiplied by the Image colour: bright upper rim, plain face, darker lower edge, black shadow.
        Write("UI_Button", 180, new Vector4(70f, 84f, 70f, 70f), (x, y) =>
        {
            float body = Box(x, y, 12f, 16f, 168f, 172f, 54f);
            float face = Box(x, y, 12f, 30f, 168f, 172f, 54f);
            float inner = Box(x, y, 12f, 26f, 168f, 168f, 54f);
            float shadow = 0.34f * Smooth(10f, -8f, Box(x, y, 14f, 12f, 166f, 160f, 52f));
            float grey = Mathf.Lerp(0.56f, Mathf.Lerp(0.78f, 1f, Mathf.InverseLerp(30f, 172f, y)), Cover(face));
            grey = Mathf.Lerp(grey, 1f, Cover(face) * (1f - Cover(inner)));
            return Over(grey, Cover(body), shadow);
        });
        Write("UI_Panel", 200, Vector4.one * 92f, (x, y) =>
        {
            float body = Box(x, y, 28f, 28f, 172f, 172f, 52f);
            float shadow = 0.5f * Smooth(26f, -12f, Box(x, y, 30f, 18f, 170f, 162f, 50f));
            return Over(Mathf.Lerp(1f, Mathf.Lerp(0.66f, 0.92f, y / 200f), Cover(body + 4f)), Cover(body), shadow);
        });
        WriteOrnaments();
        Write("UI_Pill", PillSize, Vector4.one * (PillSize * 0.5f - 1f),
            (x, y) => new Color(1f, 1f, 1f, Cover(Box(x, y, 0f, 0f, PillSize, PillSize, PillSize * 0.5f))));
        Write("UI_Knob", 128, Vector4.zero, (x, y) =>
        {
            float body = Vector2.Distance(new Vector2(x, y), new Vector2(64f, 66f)) - 48f;
            float shadow = 0.4f * Smooth(12f, -8f, Vector2.Distance(new Vector2(x, y), new Vector2(64f, 60f)) - 50f);
            return Over(Mathf.Lerp(0.78f, 1f, Cover(body + 8f)), Cover(body), shadow);
        });

        foreach (KeyValuePair<string, Shape> icon in Icons())
        {
            Shape shape = icon.Value;
            Write("Icon_" + icon.Key, IconSize, Vector4.zero,
                (x, y) => new Color(1f, 1f, 1f, Cover(shape(new Vector2(x - IconSize * 0.5f, y - IconSize * 0.5f)))));
        }

        AssetDatabase.Refresh();
    }

    /// <summary>White shapes that only differ in opacity; the Image gives them their colour.</summary>
    private static void WriteOrnaments()
    {
        // A light edge, stronger at the top, and a soft gloss over the upper part of the face.
        Write("UI_ButtonTrim", 180, new Vector4(70f, 84f, 70f, 70f), (x, y) =>
        {
            float face = Box(x, y, 12f, 30f, 168f, 172f, 54f);
            float height = Mathf.InverseLerp(30f, 172f, y);
            float edge = Cover(Mathf.Abs(face + 2.5f) - 1.5f) * Mathf.Lerp(0.2f, 0.95f, height);
            float gloss = 0.2f * Cover(Box(x, y, 22f, 112f, 158f, 163f, 44f)) * Mathf.InverseLerp(106f, 163f, y);
            return Opacity(Mathf.Max(edge, gloss));
        });
        // A thin line inside the edge that turns into a bold bracket at each corner.
        Write("UI_PanelTrim", 200, Vector4.one * 92f, (x, y) =>
        {
            float line = Box(x, y, 40f, 40f, 160f, 160f, 40f);
            float corner = Mathf.Max(100f - Mathf.Abs(x - 100f) - 82f, 100f - Mathf.Abs(y - 100f) - 82f);
            return Opacity(Mathf.Max(0.28f * Cover(Mathf.Abs(line) - 1.2f), Cover(Mathf.Max(Mathf.Abs(line) - 3f, corner))));
        });
        Write("UI_PillTrim", PillSize, Vector4.one * (PillSize * 0.5f - 1f),
            (x, y) => Opacity(Cover(Mathf.Abs(Box(x, y, 0f, 0f, PillSize, PillSize, PillSize * 0.5f) + 3f) - 2f)));
        Write("UI_Echo", 128, Vector4.zero, (x, y) =>
        {
            float alpha = 0f;
            for (int i = 0; i < 3; i++)
            {
                float left = 6f + i * 32f;
                float bar = Box(x - (y - 64f) * 0.3f, y, left + 14f, 10f, left + 32f, 118f, 5f);
                alpha = Mathf.Max(alpha, Cover(bar) * (1f - i * 0.32f));
            }

            return Opacity(alpha);
        });
        Write("UI_Flank", new Vector2Int(224, 28), (x, y) =>
        {
            float diamond = (Mathf.Abs(x - 210f) + Mathf.Abs(y - 14f) - 12f) * 0.707f;
            float line = Mathf.Abs(y - 14f) - 2f;
            return Opacity(Mathf.Max(Cover(diamond), x < 190f ? Cover(line) * x / 190f : 0f));
        });
        Write("UI_Dial", 512, Vector4.zero, (x, y) =>
        {
            Vector2 p = new Vector2(x - 256f, y - 256f);
            float step = Mathf.PI / 30f;
            float angle = Mathf.Atan2(p.x, p.y);
            int tick = Mathf.RoundToInt(angle / step);
            float across = Mathf.Abs(Mathf.Sin(angle - tick * step)) * p.magnitude;
            bool hour = tick % 5 == 0;
            float ticks = Mathf.Max(across - (hour ? 4.5f : 2f), Mathf.Max((hour ? 196f : 212f) - p.magnitude, p.magnitude - 228f));
            float rings = Mathf.Min(Mathf.Abs(p.magnitude - 248f) - 3f, Mathf.Abs(p.magnitude - 176f) - 1.5f);
            return Opacity(Cover(Mathf.Min(ticks, rings)));
        });
    }

    private static Color Opacity(float alpha)
    {
        return new Color(1f, 1f, 1f, alpha);
    }

    /// <summary>Icons as signed distances in pixels around the middle of a 128 px square; y points up.</summary>
    private static Dictionary<string, Shape> Icons()
    {
        return new Dictionary<string, Shape>
        {
            ["Play"] = p => Polygon(p, 7f, new Vector2(-28f, -38f), new Vector2(38f, 0f), new Vector2(-28f, 38f)),
            ["Next"] = p => Line(p, 9f, new Vector2(-16f, 36f), new Vector2(20f, 0f), new Vector2(-16f, -36f)),
            ["Back"] = p => Line(p, 9f, new Vector2(16f, 36f), new Vector2(-20f, 0f), new Vector2(16f, -36f)),
            ["Pause"] = p => Box(Mathf.Abs(p.x), p.y, 10f, -40f, 32f, 40f, 7f),
            ["Levels"] = p => Box(Mathf.Abs(p.x), Mathf.Abs(p.y), 7f, 7f, 44f, 44f, 9f),
            ["Restart"] = p => Mathf.Min(Arc(p, 35f, 8.5f, 62f, 338f),
                Polygon(p, 3f, new Vector2(8f, 54f), new Vector2(8f, 12f), new Vector2(44f, 33f))),
            ["Home"] = p => Mathf.Min(
                Line(p, 8f, new Vector2(-46f, -2f), new Vector2(0f, 40f), new Vector2(46f, -2f)),
                Mathf.Max(Polygon(p, 4f, new Vector2(-28f, -40f), new Vector2(28f, -40f), new Vector2(28f, 2f), new Vector2(0f, 27f), new Vector2(-28f, 2f)),
                    -Box(p.x, p.y, -10f, -60f, 10f, -12f, 5f))),
            ["Close"] = p => Mathf.Min(Line(p, 8.5f, new Vector2(-28f, -28f), new Vector2(28f, 28f)),
                Line(p, 8.5f, new Vector2(-28f, 28f), new Vector2(28f, -28f))),
            ["Settings"] = Gear,
            ["Help"] = p => Mathf.Min(Mathf.Min(
                    Arc(p - new Vector2(0f, 18f), 21f, 8f, -52f, 172f),
                    Line(p, 8f, new Vector2(13f, 1.5f), new Vector2(1f, -9f), new Vector2(0f, -19f))),
                (p - new Vector2(0f, -42f)).magnitude - 9.5f),
            ["Lock"] = p => Mathf.Max(
                Mathf.Min(Box(p.x, p.y, -33f, -44f, 33f, 8f, 10f),
                    Mathf.Min(Arc(p - new Vector2(0f, 22f), 20f, 7f, 0f, 180f),
                        Box(Mathf.Abs(p.x), p.y, 13f, 0f, 27f, 22f, 0f))),
                -Mathf.Min((p - new Vector2(0f, -13f)).magnitude - 7f, Box(p.x, p.y, -3.5f, -30f, 3.5f, -13f, 2f))),
            ["Clock"] = p => Mathf.Min(Mathf.Abs(p.magnitude - 39f) - 7f,
                Line(p, 6f, new Vector2(0f, 22f), new Vector2(0f, 0f), new Vector2(15f, -10f))),
            ["Ring"] = p => Mathf.Min(Mathf.Abs(p.magnitude - 40f) - 7f, p.magnitude - 15f),
            ["Check"] = p => Line(p, 10f, new Vector2(-34f, -2f), new Vector2(-10f, -27f), new Vector2(36f, 25f)),
            ["Music"] = p => Mathf.Min(
                Mathf.Min((p - new Vector2(-24f, -30f)).magnitude - 16f, (p - new Vector2(28f, -20f)).magnitude - 16f),
                Mathf.Min(Line(p, 4.5f, new Vector2(-12.5f, -30f), new Vector2(-12.5f, 30f), new Vector2(39.5f, 40f), new Vector2(39.5f, -20f)),
                    Line(p, 8f, new Vector2(-9f, 26f), new Vector2(36f, 35f)))),
            ["Sound"] = p => Mathf.Min(
                Polygon(p, 4f, new Vector2(-44f, -13f), new Vector2(-26f, -13f), new Vector2(-4f, -34f), new Vector2(-4f, 34f), new Vector2(-26f, 13f), new Vector2(-44f, 13f)),
                Mathf.Min(Arc(p - new Vector2(-4f, 0f), 23f, 5f, -42f, 42f), Arc(p - new Vector2(-4f, 0f), 42f, 5f, -42f, 42f))),
            ["Vibration"] = p => Mathf.Min(
                Mathf.Max(Box(p.x, p.y, -21f, -42f, 21f, 42f, 9f), -Box(p.x, p.y, -13f, -24f, 13f, 32f, 3f)),
                Mathf.Min(Line(new Vector2(Mathf.Abs(p.x), p.y), 4.5f, new Vector2(34f, -20f), new Vector2(34f, 20f)),
                    Line(new Vector2(Mathf.Abs(p.x), p.y), 4.5f, new Vector2(48f, -10f), new Vector2(48f, 10f)))),
            ["Battery"] = p => Mathf.Min(
                Mathf.Min(Mathf.Abs(Box(p.x, p.y, -44f, -24f, 36f, 24f, 9f)) - 4f, Box(p.x, p.y, 42f, -10f, 52f, 10f, 4f)),
                Box(p.x, p.y, -33f, -13f, -4f, 13f, 3f)),
            ["Robot"] = Robot,
            ["Clone"] = CloneShape,
        };
    }

    /// <summary>A ring with eight teeth.</summary>
    private static float Gear(Vector2 p)
    {
        float step = Mathf.PI * 0.25f;
        float angle = Mathf.Repeat(Mathf.Atan2(p.y, p.x) + step * 0.5f, step) - step * 0.5f;
        Vector2 tooth = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * p.magnitude;
        return Mathf.Max(Mathf.Min(p.magnitude - 37f, Box(tooth.x, tooth.y, 20f, -9.5f, 50f, 9.5f, 4f)), 16f - p.magnitude);
    }

    /// <summary>The player's head: a rounded block with an antenna and two eyes.</summary>
    private static float Robot(Vector2 p)
    {
        float head = Box(p.x, p.y, -42f, -44f, 42f, 26f, 14f);
        float antenna = Mathf.Min(Box(p.x, p.y, -4.5f, 20f, 4.5f, 46f, 2f), (p - new Vector2(0f, 48f)).magnitude - 9f);
        float eyes = Box(Mathf.Abs(p.x), p.y, 11f, -20f, 25f, 6f, 6f);
        return Mathf.Max(Mathf.Min(head, antenna), -eyes);
    }

    /// <summary>A robot in front of the outline of its echo.</summary>
    private static float CloneShape(Vector2 p)
    {
        const float Scale = 0.74f;
        Vector2 front = (p - new Vector2(-14f, -10f)) / Scale;
        Vector2 back = (p - new Vector2(18f, 14f)) / Scale;
        float echo = Mathf.Abs(Box(back.x, back.y, -40f, -42f, 40f, 26f, 14f)) - 5f;
        float gap = Box(front.x, front.y, -42f, -44f, 42f, 26f, 14f) - 10f;
        float stem = Box(front.x, front.y, -12f, 20f, 12f, 60f, 8f);
        return Mathf.Min(Robot(front), Mathf.Max(echo, -Mathf.Min(gap, stem))) * Scale;
    }

    private static float Box(float x, float y, float left, float bottom, float right, float top, float radius)
    {
        float qx = Mathf.Abs(x - (left + right) * 0.5f) - (right - left) * 0.5f + radius;
        float qy = Mathf.Abs(y - (bottom + top) * 0.5f) - (top - bottom) * 0.5f + radius;
        return new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
    }

    /// <summary>A stroke with round ends through the points.</summary>
    private static float Line(Vector2 p, float halfWidth, params Vector2[] points)
    {
        float distance = float.MaxValue;
        for (int i = 1; i < points.Length; i++)
        {
            distance = Mathf.Min(distance, Segment(p, points[i - 1], points[i]));
        }

        return distance - halfWidth;
    }

    private static float Segment(Vector2 p, Vector2 a, Vector2 b)
    {
        float t = Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude);
        return (p - a - (b - a) * t).magnitude;
    }

    /// <summary>A stroke with round ends from one angle to another, in degrees against the clock from the right.</summary>
    private static float Arc(Vector2 p, float radius, float halfWidth, float from, float to)
    {
        float angle = Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg;
        while (angle < from)
        {
            angle += 360f;
        }

        if (angle <= to)
        {
            return Mathf.Abs(p.magnitude - radius) - halfWidth;
        }

        Vector2 start = new Vector2(Mathf.Cos(from * Mathf.Deg2Rad), Mathf.Sin(from * Mathf.Deg2Rad)) * radius;
        Vector2 end = new Vector2(Mathf.Cos(to * Mathf.Deg2Rad), Mathf.Sin(to * Mathf.Deg2Rad)) * radius;
        return Mathf.Min((p - start).magnitude, (p - end).magnitude) - halfWidth;
    }

    /// <summary>A filled polygon whose corners are rounded outwards.</summary>
    private static float Polygon(Vector2 p, float rounding, params Vector2[] points)
    {
        float distance = float.MaxValue;
        bool inside = false;
        for (int i = 0, j = points.Length - 1; i < points.Length; j = i++)
        {
            Vector2 a = points[i];
            Vector2 b = points[j];
            distance = Mathf.Min(distance, Segment(p, a, b));
            if (a.y > p.y != b.y > p.y && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x)
            {
                inside = !inside;
            }
        }

        return (inside ? -distance : distance) - rounding;
    }

    private static float Cover(float distance)
    {
        return Mathf.Clamp01(0.5f - distance);
    }

    private static float Smooth(float from, float to, float value)
    {
        return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, value));
    }

    /// <summary>A grey shape over a black shadow.</summary>
    private static Color Over(float grey, float cover, float shadow)
    {
        float alpha = cover + shadow * (1f - cover);
        float value = alpha > 0f ? grey * cover / alpha : 0f;
        return new Color(value, value, value, alpha);
    }

    private static void Write(string name, int size, Vector4 border, Pixel pixel)
    {
        Write(name, new Vector2Int(size, size), pixel, border);
    }

    private static void Write(string name, Vector2Int size, Pixel pixel, Vector4 border = default)
    {
        var texture = new Texture2D(size.x, size.y, TextureFormat.RGBA32, false);
        for (int y = 0; y < size.y; y++)
        {
            for (int x = 0; x < size.x; x++)
            {
                texture.SetPixel(x, y, pixel(x + 0.5f, y + 0.5f));
            }
        }

        string path = Folder + name + ".png";
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        // Icons are drawn from 40 to 60 units high, so they shrink on most phones.
        importer.mipmapEnabled = name.StartsWith("Icon_") || border == Vector4.zero;
        importer.spriteBorder = border;
        importer.SaveAndReimport();
    }
}
