using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public sealed partial class SimulationView
{
    public static readonly string[] LearningNames = { "Q-learning", "DQN", "REINFORCE" };
    public static readonly string[] SearchNames = { "다익스트라", "DFS", "BFS", "A*" };
    readonly Color ink = UiKit.Ink;
    readonly Color muted = UiKit.Muted;
    readonly Color surface = UiKit.PanelBg;
    readonly Color button = UiKit.ButtonBg;
    readonly Color accent = UiKit.Accent;
    readonly Font font;
    readonly SimulationApp app;
    readonly MotorSimulation motor;
    readonly RectTransform root, home, characterSelect, settings, run, mapForm, algorithmForm, cameraToolbar, trainingPanel;
    readonly RectTransform topHud;
    readonly List<(RectTransform frame, RectTransform content, float width)> centeredCards = new();
    readonly Text hudBadge, hudDetail;
    readonly UiKit.ProgressBar hudProgressBar, navProgressBar;
    readonly Text navProgressLabel;
    readonly Text settingsStatus, runStatus, result, comparison, history, weightsBefore, weightsAfter, speedLabel, algorithmHint;
    readonly Slider speedSlider, trainingSlider;
    readonly Text trainingSpeedLabel;
    readonly Button pause, reopenPanel, hudSettingsBtn;
    readonly Button[] settingsTabs, mapTools, obstacleKinds, navigationPlaybackOptions, navigationEarlyStopOptions;
    readonly RectTransform ai, search, epsilon, network, manual, navRandomGroup, navRandomPreviewBox, aiResult, weights;
    readonly Button[] methods, learning, searches, initialization;
    readonly Button stop, demo, saveNavigation, save, load, historyPrev, historyNext, openModel, showWeights, navRandomToggleBtn;
    readonly Text navRandomHeader, navRandomInHid, navRandomHidBias, navRandomHidOut, navRandomOutBias;
    float[] navRandomParameters;
    int navRandomGeneration;
    bool navRandomExpanded;
    readonly Dictionary<string, InputField> inputs = new Dictionary<string, InputField>();
    readonly LearningSettings[] navPresets = new LearningSettings[3];
    readonly TooltipController tooltip;
    readonly CharacterPreviewStudio previewStudio;
    readonly CharacterSelectCardFx technyongSelectCard, humanSelectCard;
    readonly LayoutElement technyongPreviewSize, humanPreviewSize;
    readonly Image charSelectBackdrop;
    readonly Button charSelectBackBtn;
    bool characterSelectLocked, characterSelectOverlayMode;
    RectTransform activeSidePanel;
    Vector2 layoutSize;
    int lastScreenWidth, lastScreenHeight;
    FullScreenMode lastFullScreenMode;
    public UnityEngine.Rect CameraViewport { get; private set; } = MapCamera.FullViewport;
    public bool UsesLearning { get; private set; } = true;
    public LearningMethod Learning { get; private set; } = LearningMethod.Dqn;
    public SearchMethod Search { get; private set; }
    public bool EditingMap { get; private set; } = true;
    public bool NavigationFullPlayback { get; private set; }
    public bool NavigationEarlyStopping { get; private set; } = true;
    public float TrainingSpeed => trainingSlider.value;
    public bool Manual { get; private set; }
    public float Speed => speedSlider.value;
    public bool PanelCollapsed { get; private set; }
    public InputField Parameters { get; }
    public TooltipController Tooltip => tooltip;

    public SimulationView(SimulationApp app, MotorSimulation motor)
    {
        this.app = app;
        this.motor = motor;
        for (int i = 0; i < navPresets.Length; i++)
            navPresets[i] = LearningSettings.Recommended((LearningMethod)i);

        // 고해상도 동적 폰트(2x SSAA와 결합해 모든 해상도에서 한글·영문·숫자를 선명하게 렌더링)
        font = Font.CreateDynamicFontFromOSFont(
            new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR", "NanumGothic", "Arial" }, 32);
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        if (EventSystem.current == null)
        {
            var events = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.transform.SetParent(app.transform, false);
        }

        var canvas = new GameObject("Simulation UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvas.transform.SetParent(app.transform, false);
        canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(850, 760);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        root = (RectTransform)canvas.transform;
        tooltip = canvas.AddComponent<TooltipController>();
        tooltip.Initialize(root, font);
        previewStudio = canvas.AddComponent<CharacterPreviewStudio>();
        previewStudio.Initialize(app.CharacterPrefab);

        // ===== 1. 시작 화면 =====
        home = Box(root, "Start screen", UiKit.Backdrop);
        Fill(home);
        var card = CenteredCard(home, "Start card", 520, 12, 28, out _);
        Label(card, "테크뇽 AI 학습 시뮬레이터", 30, 0, ink, TextAnchor.MiddleCenter, bold: true);
        Label(card, "강화학습 길찾기, 물리 관절 걷기·점프 학습, 장애물 코스를 Unity 3D 환경에서 직접 실험할 수 있습니다.", 14, 0, muted, TextAnchor.MiddleCenter, lineSpacing: 1.3f);
        UiKit.AddSpacer(card, 2);
        UiKit.AddDivider(card);
        UiKit.AddSpacer(card, 2);
        MakeButton(card, "Start", app.OpenCharacterSelect, true, 46);

        // ===== 2. 캐릭터 선택창 (실시간 3D 회전 프리뷰 + 호버 반짝임 + 클릭 선택 연출) =====
        characterSelect = Box(root, "Character select", UiKit.Backdrop);
        charSelectBackdrop = characterSelect.GetComponent<Image>();
        Fill(characterSelect);
        var charCard = CenteredCard(characterSelect, "Character card", 736, 16, 24, out _);
        Label(charCard, "캐릭터 선택창", 28, 38, ink, TextAnchor.MiddleCenter, bold: true);

        var charRow = Row(charCard, 12, forceExpandHeight: true);
        technyongSelectCard = BuildCharacterSelectCard(charRow, CharacterKind.Technyong, "테크뇽",
            previewStudio.TechnyongTexture, out technyongPreviewSize);
        humanSelectCard = BuildCharacterSelectCard(charRow, CharacterKind.Human, "사람모델",
            previewStudio.HumanTexture, out humanPreviewSize);

        var backRow = Rect(charCard, "BackButtonRow");
        var backHlg = backRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        backHlg.childAlignment = TextAnchor.MiddleCenter;
        backHlg.childControlWidth = backHlg.childControlHeight = true;
        backHlg.childForceExpandWidth = backHlg.childForceExpandHeight = false;
        charSelectBackBtn = MakeButton(backRow, "시작 화면", () =>
        {
            if (characterSelectLocked) return;
            if (characterSelectOverlayMode) CloseCharacterSelectOverlay();
            else app.OpenHome();
        }, false, 38);
        var backLe = charSelectBackBtn.GetComponent<LayoutElement>();
        backLe.minWidth = backLe.preferredWidth = 200f;
        backLe.flexibleWidth = 0f;
        characterSelect.gameObject.SetActive(false);

        // ===== 3. 길찾기 설정 패널 =====
        settings = Side(root, "Settings");
        var settingsHead = PanelHeader(settings, "Settings header");
        MakePanelTitleRow(settingsHead, "길찾기 학습 및 알고리즘", out _);
        NavigationButtons(settingsHead, app);
        settingsTabs = Choices(settingsHead, new[] { "맵 편집", "알고리즘 설정" }, index => SelectPage(index == 0), segmented: true);
        UiKit.AddDivider(settings);

        mapForm = PanelScroll(settings, "Map editor");
        var mapSizeBlock = SectionBlock(mapForm, "맵 크기 및 프리셋", first: true);
        var dimensions = Row(mapSizeBlock, 8);
        Field(Group(dimensions, "Width"), "width", "가로 (6~32)", "10");
        Field(Group(dimensions, "Depth"), "depth", "세로 (6~32)", "16");
        MakeButton(mapSizeBlock, "크기 적용 · 빈 맵 만들기", app.ApplyMapSize);
        Label(mapSizeBlock, "크기 적용과 프리셋 열기는 현재 편집을 대체합니다.", 12, 0, muted);
        var coursePresets = Row(mapSizeBlock, 6);
        MakeButton(coursePresets, "추천 코스 1 (기본)", () => app.LoadRecommendedCoursePreset(0), false, 32, fontSizeOverride: 12);
        MakeButton(coursePresets, "추천 코스 2 (갈림길)", () => app.LoadRecommendedCoursePreset(1), false, 32, fontSizeOverride: 12);
        MakeButton(mapSizeBlock, "최종 코스 맵 불러오기", app.LoadCourseMap);
        MakeButton(mapSizeBlock, "갈림길 미로", app.LoadExampleMaze);
        var maps = Row(mapSizeBlock, 6);
        MakeButton(maps, "맵 저장", app.SaveMap);
        MakeButton(maps, "맵 불러오기", app.LoadMap);

        var mapEditBlock = SectionBlock(mapForm, "장애물 및 지점 편집");
        mapTools = Choices(mapEditBlock, new[] { "선택", "배치", "이동", "출발지", "목적지" },
            index => app.SelectTool((MapTool)index), segmented: true);
        obstacleKinds = Choices(mapEditBlock, new[] { "벽", "상자", "기둥", "바위" }, index => app.SelectKind((ObstacleKind)index));
        var adjustments = Row(mapEditBlock, 6);
        MakeButton(adjustments, "−15°", () => app.RotateObstacle(-15));
        MakeButton(adjustments, "+15°", () => app.RotateObstacle(15));
        MakeButton(adjustments, "삭제", app.DeleteObstacle);
        var scaleRow = Row(mapEditBlock, 8);
        var scaleRowHlg = scaleRow.GetComponent<HorizontalLayoutGroup>();
        scaleRowHlg.childAlignment = TextAnchor.LowerLeft;
        scaleRowHlg.childForceExpandWidth = false;
        var scaleGroup = Group(scaleRow, "Scale");
        scaleGroup.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        Field(scaleGroup, "scale", "선택한 장애물 배율 (0.5~2)", "1");
        var scaleApplyBtn = MakeButton(scaleRow, "배율 적용", app.ResizeObstacle, false, 32);
        var scaleApplyLe = scaleApplyBtn.GetComponent<LayoutElement>();
        scaleApplyLe.minWidth = scaleApplyLe.preferredWidth = 92f;
        scaleApplyLe.flexibleWidth = 0f;
        Label(mapEditBlock, "초록 원은 출발지, 주황 깃발은 목적지입니다. 우클릭 드래그로 회전, 좌클릭 드래그로 화면을 이동합니다.", 12, 0, muted);

        algorithmForm = PanelScroll(settings, "Algorithm settings");
        var form = algorithmForm;

        var modeBlock = SectionBlock(form, "길찾기 방식", first: true);
        methods = Choices(modeBlock, new[] { "AI 학습", "일반 알고리즘" }, index => { UsesLearning = index == 0; RefreshSettings(); }, segmented: true);

        ai = Group(form, "Learning settings");
        var aiChoiceBlock = SectionBlock(ai, "AI 학습 알고리즘");
        learning = Choices(aiChoiceBlock, LearningNames, index =>
        {
            if ((int)Learning == index) return;
            SaveCurrentNavPreset();
            Learning = (LearningMethod)index;
            LoadNavPreset(navPresets[index]);
            RefreshSettings();
        }, segmented: true);
        algorithmHint = Label(aiChoiceBlock, "", 13, 0, muted);
        NoticeBanner(aiChoiceBlock, "NavCourseMatchNotice",
            "최종 장애물 달리기에서 사용자 학습 AI를 사용하려면 길찾기 맵과 최종 코스 맵이 같아야 합니다.",
            warning: false);
        var learningDisplay = SectionBlock(ai, "학습 과정 표시");
        navigationPlaybackOptions = TrainingPlaybackOptions(learningDisplay, SetNavigationPlayback);
        navigationEarlyStopOptions = EarlyStoppingOptions(learningDisplay,
            "최소 25% 이상 학습하고 탐험률이 0.15 이하일 때, 탐욕 평가가 연속 4회 성공하며 최적 경로에 근접하거나 개선이 정체되면 최고 체크포인트를 복원해 조기 종료합니다. 결과창에서 이어서 더 학습할 수 있습니다.",
            SetNavigationEarlyStopping);

        var rewardBlock = SectionBlock(ai, "보상 및 에피소드 설정");
        var rewRow = Row(rewardBlock, 8);
        Field(Group(rewRow, "Goal"), "goal", "목적지 도착 보상", "",
            "목적지에 도달했을 때 받는 큰 보상입니다. 값을 높이면 목표 도달을 더 강하게 추구하며, 너무 크면 학습 초기에 값이 불안정해질 수 있습니다.");
        Field(Group(rewRow, "Collision"), "collision", "장애물 충돌 감점", "",
            "벽이나 장애물에 부딪혔을 때 받는 음수 페널티입니다. 절댓값을 키우면 안전하게 회피하지만, 너무 크면 좁은 통로 진입을 꺼릴 수 있습니다.");
        Field(rewardBlock, "move", "이동 보상 또는 감점 (거리 1 기준)", "",
            "한 걸음 이동할 때마다 적용되는 비용(보통 작은 음수)입니다. 음수가 클수록 최단 경로를 빨리 찾으려 하지만 미로 탐색 의지가 줄어들 수 있습니다.");
        var epRow = Row(rewardBlock, 8);
        Field(Group(epRow, "Episodes"), "episodes", "학습 에피소드 수", "",
            "출발지에서 목적지까지 시도하는 총 학습 횟수입니다. 횟수를 늘리면 복잡한 미로에서 수렴 확률이 높아지지만 학습 시간이 늘어납니다.");
        Field(Group(epRow, "MaxSteps"), "steps", "최대 이동 횟수", "",
            "한 에피소드에서 허용되는 최대 행동 수입니다. 맵이 넓거나 미로가 길면 값을 높여야 목적지까지 도달할 기회가 생깁니다.");
        Field(rewardBlock, "rate", "학습률", "",
            "새 경험을 가치표나 신경망에 얼마나 빠르게 반영할지 정합니다. 너무 높으면 학습이 진동하고, 너무 낮으면 수렴이 매우 느려집니다.");

        epsilon = SectionBlock(ai, "탐험률 (Exploration) 설정");
        var epsRow = Row(epsilon, 8);
        Field(Group(epsRow, "EpsInit"), "epsilon", "초기 탐험률", "",
            "학습 시작 시 무작위 방향으로 탐색할 확률(0~1)입니다. 1에 가까울수록 처음에 다양한 길을 넓게 탐색합니다.");
        Field(Group(epsRow, "EpsMin"), "minimum", "최소 탐험률", "",
            "탐험률이 감소하더라도 유지할 최소 무작위 비율입니다. 작은 값을 유지하면 막다른 길 탈출과 미세 개선에 도움이 됩니다.");
        Field(epsilon, "decay", "에피소드당 탐험률 감소율", "",
            "매 에피소드가 끝날 때마다 탐험률에 곱하는 비율(예: 0.994)입니다. 1에 가까울수록 오래 탐색하고, 작을수록 빠르게 학습된 경로로 수렴합니다.");

        network = SectionBlock(ai, "신경망 가중치 초기값",
            titleTooltip: "DQN과 REINFORCE 신경망의 시작 가중치를 무작위로 생성할지, 직접 숫자로 입력할지 결정합니다.");
        initialization = Choices(network, new[] { "무작위", "직접 입력" }, index =>
        {
            if (index == 0)
            {
                Manual = false;
                RegenerateNavRandomParameters(notifyStatus: true);
            }
            else
            {
                Manual = true;
            }
            RefreshSettings();
        }, segmented: true);

        navRandomGroup = Group(network, "Random initialization");
        navRandomToggleBtn = MakeButton(navRandomGroup, "설정된 무작위 초기값 보기", ToggleNavRandomPreview, false, 30);
        Label(navRandomGroup, "'무작위'를 다시 누르면 새 값이 생성되며, 학습 시작 시 이 값이 그대로 적용됩니다.", 11, 0, muted);
        navRandomPreviewBox = CreateRandomPreviewBox(navRandomGroup, "NavRandomPreviewBox", 168f,
            out navRandomHeader, out navRandomInHid, out navRandomHidBias, out navRandomHidOut, out navRandomOutBias);

        manual = Group(network, "Manual initialization");
        Label(manual, $"{QNetwork.ParameterCount}개 입력 (쉼표·공백·줄바꿈 구분, 각 -10~10)\n입력 가중치 → 은닉 편향 → 출력 가중치 → 출력 편향", 12, 0, muted);
        Parameters = Input(manual, "", "예: 0.12, -0.1, 0, …", 90, true);

        search = SectionBlock(form, "일반 탐색 알고리즘");
        searches = Choices(search, SearchNames, index => { Search = (SearchMethod)index; Paint(searches, index); }, segmented: true);

        var navSettingsActions = Group(form, "Navigation settings actions");
        var navActionsLayout = navSettingsActions.GetComponent<VerticalLayoutGroup>();
        navActionsLayout.spacing = 7;
        navActionsLayout.padding = new RectOffset(0, 0, 0, 4);
        BuildNavigationSettingsActions(navSettingsActions, app);

        var runOptBlock = SectionBlock(form, "실행 및 모델 관리");
        openModel = MakeButton(runOptBlock, "저장된 DQN 시연 열기", app.OpenSavedDqn);
        Field(runOptBlock, "speed", "길찾기 미리보기 속도 (단위/초, 0.25~10)", "3",
            "계산된 최종 경로를 3D 화면에서 캐릭터가 따라가는 시각화 속도입니다. 학습 자체의 정확도에는 영향을 주지 않습니다.");
        MakeButton(runOptBlock, "저장한 AI 길찾기 시연", app.OpenSavedNavigation);
        BuildNavigationFeatures(runOptBlock, app);

        var settingsFoot = MakeFooterDock(settings, "Settings footer");
        settingsStatus = MakeFooterStatus(settingsFoot);
        MakeButton(settingsFoot, "시뮬레이션 시작", app.StartSimulation, true, 44);

        // ===== 4. 길찾기 실행·결과 패널 =====
        run = Side(root, "Simulation");
        var runHead = PanelHeader(run, "Simulation header");
        MakePanelTitleRow(runHead, "시뮬레이션 결과", out _);
        NavigationButtons(runHead, app);
        var navigation = Row(runHead, 6);
        MakeButton(navigation, "설정으로 돌아가기", app.BackToSettings);
        stop = MakeButton(navigation, "중지", app.Stop);
        UiKit.AddDivider(run);
        var output = PanelScroll(run, "Simulation results");
        var playbackControls = Group(output, "Playback controls");
        speedLabel = Label(playbackControls, "", 13, 20, muted, TextAnchor.MiddleCenter);
        speedSlider = MakeSlider(playbackControls);
        speedSlider.onValueChanged.AddListener(_ => UpdateSpeedLabel());
        UpdateSpeedLabel();

        trainingPanel = SectionBlock(runHead, "학습 진행 및 화면 속도");
        navProgressLabel = Label(trainingPanel, "학습 대기 중", 12, 18, muted);
        navProgressBar = UiKit.CreateProgressBar(trainingPanel, 7f);
        pause = MakeButton(trainingPanel, "일시정지", app.TogglePause);
        trainingSpeedLabel = Label(trainingPanel, "", 12, 18, muted);
        trainingSlider = MakeSlider(trainingPanel, 2, 100, 72);
        trainingSlider.onValueChanged.AddListener(_ => UpdateTrainingSpeed());
        UpdateTrainingSpeed();

        var resBlock = SectionBlock(output, "실행 요약");
        result = Label(resBlock, "", 14, 0, ink);
        aiResult = Group(output, "Learning results");
        var aiActionBlock = SectionBlock(aiResult, "학습 모델 관리");
        var actions = Row(aiActionBlock, 6);
        demo = MakeButton(actions, "학습된 AI 시연", app.Demonstrate, true);
        MakeButton(actions, "학습 초기화", app.ResetLearning);
        saveNavigation = MakeButton(aiActionBlock, "길찾기 AI 저장", app.SaveNavigation);
        var fileActions = Row(aiActionBlock, 6);
        save = MakeButton(fileActions, "DQN 모델 저장", app.Save);
        load = MakeButton(fileActions, "DQN 모델 불러오기", app.Load);
        var historyActions = Row(aiActionBlock, 6);
        historyPrev = MakeButton(historyActions, "이전 보상 기록", () => app.ChangeHistoryPage(-1));
        historyNext = MakeButton(historyActions, "다음 보상 기록", () => app.ChangeHistoryPage(1));
        history = Label(aiActionBlock, "", 13, 0, muted);
        showWeights = MakeButton(aiActionBlock, "초기·최종 가중치와 편향 보기", ToggleWeights);

        var comparisons = SectionBlock(output, "같은 맵에서 실행한 결과");
        comparison = Label(comparisons, "", 13, 0, muted);
        weights = SectionBlock(output, "신경망 파라미터");
        weightsBefore = Label(weights, "", 12, 0, muted);
        weightsAfter = Label(weights, "", 12, 0, muted);
        weights.gameObject.SetActive(false);

        var runFoot = MakeFooterDock(run, "Simulation footer");
        runStatus = MakeFooterStatus(runFoot);

        // ===== 5. 상단 플로팅 HUD =====
        topHud = RoundedBox(root, "Top Floating HUD", UiKit.HudGlass);
        UiKit.AddBorder(topHud, UiKit.CardBorder);
        topHud.anchorMin = new Vector2(.5f, 1f);
        topHud.anchorMax = new Vector2(.5f, 1f);
        topHud.pivot = new Vector2(.5f, 1f);
        topHud.anchoredPosition = new Vector2(0f, -60f);
        topHud.sizeDelta = new Vector2(440f, 48f);
        var hudPad = topHud.gameObject.AddComponent<VerticalLayoutGroup>();
        hudPad.padding = new RectOffset(14, 14, 8, 8);
        hudPad.spacing = 5;
        hudPad.childControlWidth = true;
        hudPad.childControlHeight = true;
        hudPad.childForceExpandWidth = true;
        hudPad.childForceExpandHeight = false;

        var hudTopRow = Row(topHud, 8);
        hudTopRow.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
        hudBadge = UiKit.CreateCrispText(hudTopRow, font, "시뮬레이션 준비", 13, 18f, ink, TextAnchor.MiddleLeft,
            bold: true, fillParent: false, flexibleWidth: 0f, autoWidth: true);
        hudDetail = UiKit.CreateCrispText(hudTopRow, font, "", 12, 18f, muted, TextAnchor.MiddleRight,
            bold: false, fillParent: false, flexibleWidth: 1f);
        hudProgressBar = UiKit.CreateProgressBar(topHud, 6f);
        topHud.gameObject.SetActive(false);

        cameraToolbar = RoundedBox(root, "Camera HUD", UiKit.HudGlass);
        UiKit.AddBorder(cameraToolbar, UiKit.CardBorder);
        var camLayout = cameraToolbar.gameObject.AddComponent<HorizontalLayoutGroup>();
        camLayout.padding = new RectOffset(5, 5, 4, 4);
        camLayout.spacing = 5;
        camLayout.childControlWidth = camLayout.childControlHeight = true;
        camLayout.childForceExpandWidth = true;
        camLayout.childForceExpandHeight = true;
        hudSettingsBtn = MakeButton(cameraToolbar, "캐릭터", OpenCharacterSettingsModal, false, 30, fontSizeOverride: 12);
        MakeButton(cameraToolbar, "3D / 위에서 보기", app.ToggleCamera, false, 30, fontSizeOverride: 12);
        MakeButton(cameraToolbar, "카메라 초기화", app.ResetCamera, false, 30, fontSizeOverride: 12);
        cameraToolbar.gameObject.SetActive(false);

        reopenPanel = MakeFloatingButton(root, "창 열기", () => SetPanelCollapsed(false));
        reopenPanel.gameObject.SetActive(false);

        settings.gameObject.SetActive(false);
        run.gameObject.SetActive(false);
        BuildHub(root, app, motor);
        BuildConfirmation(root);
        BuildCourseResultModal(root, motor);
        BuildTrainingResultModal(root, motor);
        BuildNavigationResultModal(root, app);
        BuildLibraryAndLeaderboard(root, app, motor);
        LoadNavPreset(navPresets[(int)Learning]);
        RegenerateNavRandomParameters(notifyStatus: false);
        RefreshSettings();
        SelectPage(true);
        MapTools(MapTool.Select, ObstacleKind.Wall, null);
        TrainingControls(false, false);
        RefreshCharacterBadge(app.CurrentCharacter);
        SyncLayerOrder();
        UpdateLayout();
    }

    Button MakeFloatingButton(RectTransform root, string caption, Action action)
    {
        var rect = RoundedBox(root, caption, Color.white);
        UiKit.AddBorder(rect, UiKit.CardBorder);
        var control = rect.gameObject.AddComponent<Button>();
        control.targetGraphic = rect.GetComponent<Image>();
        UiKit.StyleButton(control, true);
        control.onClick.AddListener(() => action());
        UiKit.CreateCrispText(rect, font, caption, 14, 0f, ink, TextAnchor.MiddleCenter, bold: true, fillParent: true);
        return control;
    }

    public void UpdateTrainingHud(bool active, string badge, string detail, float progress)
    {
        topHud.gameObject.SetActive(active);
        if (!active) return;
        hudBadge.text = badge;
        hudDetail.text = detail;
        hudProgressBar.Set(progress, progress >= .999f ? UiKit.Success : UiKit.Accent);
    }

    public void UpdateNavProgress(int done, int total, int shown, int maxShown, bool active)
    {
        float ratio = total > 0 ? Mathf.Clamp01((float)done / total) : 0f;
        string playbackText = NavigationFullPlayback ? $"화면 #{shown}" : $"화면 {shown}/{maxShown}회";
        navProgressLabel.text = $"학습 완료 {done}/{total}회  ({playbackText})";
        navProgressBar.Set(ratio);
        UpdateTrainingHud(active, "길찾기 학습", $"{done}/{total}회 · {playbackText}", ratio);
    }

    void SaveCurrentNavPreset()
    {
        int idx = (int)Learning;
        var p = navPresets[idx];
        if (float.TryParse(inputs["goal"].text, NumberStyles.Float, CultureInfo.InvariantCulture, out float g)) p.GoalReward = g;
        if (float.TryParse(inputs["collision"].text, NumberStyles.Float, CultureInfo.InvariantCulture, out float c)) p.CollisionPenalty = c;
        if (float.TryParse(inputs["move"].text, NumberStyles.Float, CultureInfo.InvariantCulture, out float m)) p.MoveReward = m;
        if (int.TryParse(inputs["episodes"].text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int ep)) p.Episodes = ep;
        if (int.TryParse(inputs["steps"].text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int st)) p.MaxSteps = st;
        if (float.TryParse(inputs["rate"].text, NumberStyles.Float, CultureInfo.InvariantCulture, out float r)) p.LearningRate = r;
        if (float.TryParse(inputs["epsilon"].text, NumberStyles.Float, CultureInfo.InvariantCulture, out float eps)) p.Epsilon = eps;
        if (float.TryParse(inputs["minimum"].text, NumberStyles.Float, CultureInfo.InvariantCulture, out float mn)) p.MinEpsilon = mn;
        if (float.TryParse(inputs["decay"].text, NumberStyles.Float, CultureInfo.InvariantCulture, out float dec)) p.EpsilonDecay = dec;
    }

    void LoadNavPreset(LearningSettings p)
    {
        Set("goal", p.GoalReward);
        Set("collision", p.CollisionPenalty);
        Set("move", p.MoveReward);
        Set("episodes", p.Episodes);
        Set("steps", p.MaxSteps);
        Set("rate", p.LearningRate);
        Set("epsilon", p.Epsilon);
        Set("minimum", p.MinEpsilon);
        Set("decay", p.EpsilonDecay);
    }

    public float[] GetNavigationRandomParametersCopy()
    {
        if (navRandomParameters == null || navRandomParameters.Length != QNetwork.ParameterCount)
            RegenerateNavRandomParameters(notifyStatus: false);
        return (float[])navRandomParameters.Clone();
    }

    void RegenerateNavRandomParameters(bool notifyStatus)
    {
        navRandomParameters = QNetwork.CreateRandomParameters();
        navRandomGeneration++;
        RefreshNavRandomPreview();
        if (notifyStatus && settingsStatus != null)
            SettingsStatus($"새로운 무작위 신경망 초기값을 생성했습니다. (#{navRandomGeneration})");
    }

    void RefreshNavRandomPreview()
    {
        if (navRandomParameters == null) return;
        navRandomHeader.text = $"생성된 무작위 초기값 ({QNetwork.ParameterCount}개 · #{navRandomGeneration})";
        navRandomInHid.text = QNetwork.FormatSection(navRandomParameters, 0, QNetwork.HiddenBias);
        navRandomHidBias.text = QNetwork.FormatSection(navRandomParameters, QNetwork.HiddenBias, QNetwork.Hidden);
        navRandomHidOut.text = QNetwork.FormatSection(navRandomParameters, QNetwork.OutputWeights, QNetwork.Hidden * QNetwork.Output);
        navRandomOutBias.text = QNetwork.FormatSection(navRandomParameters, QNetwork.OutputBias, QNetwork.Output);
        if (navRandomExpanded && navRandomPreviewBox.gameObject.activeInHierarchy)
            RebuildPreviewScroll(navRandomPreviewBox);
    }

    void ToggleNavRandomPreview()
    {
        navRandomExpanded = !navRandomExpanded;
        navRandomPreviewBox.gameObject.SetActive(navRandomExpanded);
        Caption(navRandomToggleBtn, navRandomExpanded ? "무작위 초기값 접기" : "설정된 무작위 초기값 보기");
        if (navRandomExpanded) RebuildPreviewScroll(navRandomPreviewBox);
        LayoutRebuilder.ForceRebuildLayoutImmediate(algorithmForm);
    }

    RectTransform CreateRandomPreviewBox(RectTransform parent, string name, float height,
        out Text header, out Text inHid, out Text hidBias, out Text hidOut, out Text outBias)
    {
        var box = RoundedBox(parent, name, UiKit.CardInset);
        UiKit.AddBorder(box, UiKit.CardBorder);
        var le = box.gameObject.AddComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = height;
        le.flexibleHeight = 0f;

        var content = ScrollContent(box, 2f);
        Vertical(content, 4);
        content.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(8, 12, 8, 8);

        header = Label(content, "", 12, 0, ink, TextAnchor.UpperLeft, bold: true);
        Label(content, "입력→은닉 가중치", 11, 0, ink, TextAnchor.UpperLeft, bold: true);
        inHid = Label(content, "", 11, 0, muted, TextAnchor.UpperLeft, lineSpacing: 1.2f);
        Label(content, "은닉 편향", 11, 0, ink, TextAnchor.UpperLeft, bold: true);
        hidBias = Label(content, "", 11, 0, muted, TextAnchor.UpperLeft, lineSpacing: 1.2f);
        Label(content, "은닉→출력 가중치", 11, 0, ink, TextAnchor.UpperLeft, bold: true);
        hidOut = Label(content, "", 11, 0, muted, TextAnchor.UpperLeft, lineSpacing: 1.2f);
        Label(content, "출력 편향", 11, 0, ink, TextAnchor.UpperLeft, bold: true);
        outBias = Label(content, "", 11, 0, muted, TextAnchor.UpperLeft, lineSpacing: 1.2f);

        box.gameObject.SetActive(false);
        return box;
    }

    static void RebuildPreviewScroll(RectTransform previewBox)
    {
        var sr = previewBox.GetComponent<ScrollRect>();
        if (sr == null || sr.content == null) return;
        LayoutRebuilder.ForceRebuildLayoutImmediate(sr.content);
        sr.StopMovement();
        sr.content.anchoredPosition = Vector2.zero;
    }

    void RefreshSettings()
    {
        Paint(methods, UsesLearning ? 0 : 1);
        Paint(learning, (int)Learning);
        Paint(searches, (int)Search);
        Paint(initialization, Manual ? 1 : 0);
        ai.gameObject.SetActive(UsesLearning);
        search.gameObject.SetActive(!UsesLearning);
        openModel.gameObject.SetActive(UsesLearning && Learning == LearningMethod.Dqn);
        network.gameObject.SetActive(Learning != LearningMethod.QLearning);
        if (navRecommendBtn != null)
            navRecommendBtn.gameObject.SetActive(UsesLearning);
        epsilon.gameObject.SetActive(true);
        navRandomGroup.gameObject.SetActive(!Manual);
        manual.gameObject.SetActive(Manual);
        algorithmHint.text = Learning == LearningMethod.QLearning
            ? "0.25단위 상태표에 목적지 기준 8방향 가치를 저장하며, 역방향 백업으로 미로를 빠르게 수렴합니다."
            : Learning == LearningMethod.Dqn ? "12→32→8 신경망과 Double DQN·최단 성공 경로 재생으로 8방향 행동 가치를 학습합니다."
            : "크리틱 가치를 8방향 Softmax 정책으로 증류하는 Actor-Critic + Self-Imitation 정책 경사로 학습합니다.";
        if (algorithmForm != null) RebuildLayout(algorithmForm);
    }

    void SelectPage(bool map)
    {
        tooltip?.Hide();
        EditingMap = map;
        mapForm.parent.parent.gameObject.SetActive(map);
        algorithmForm.parent.parent.gameObject.SetActive(!map);
        Paint(settingsTabs, map ? 0 : 1);
        RebuildLayout(map ? mapForm : algorithmForm);
    }

    public bool IsOverCameraControls(Vector2 screen)
    {
        if (cameraToolbar.gameObject.activeSelf &&
            RectTransformUtility.RectangleContainsScreenPoint(cameraToolbar, screen))
            return true;
        if (reopenPanel.gameObject.activeSelf &&
            RectTransformUtility.RectangleContainsScreenPoint((RectTransform)reopenPanel.transform, screen))
            return true;
        if (topHud.gameObject.activeSelf &&
            RectTransformUtility.RectangleContainsScreenPoint(topHud, screen))
            return true;
        if (IsOverLeaderboardUi(screen))
            return true;
        return false;
    }

    public void SetPanelCollapsed(bool collapsed)
    {
        tooltip?.Hide();
        PanelCollapsed = collapsed;
        if (activeSidePanel != null)
        {
            activeSidePanel.gameObject.SetActive(!collapsed);
            reopenPanel.gameObject.SetActive(collapsed);
        }
        else
        {
            reopenPanel.gameObject.SetActive(false);
        }
        PositionCameraControls();
    }

    public void SetDimensions(int width, int depth)
    {
        inputs["width"].text = width.ToString();
        inputs["depth"].text = depth.ToString();
    }

    public void MapTools(MapTool tool, ObstacleKind kind, float? selectedScale)
    {
        Paint(mapTools, (int)tool);
        Paint(obstacleKinds, (int)kind);
        if (selectedScale.HasValue)
            inputs["scale"].text = selectedScale.Value.ToString("0.##", CultureInfo.InvariantCulture);
    }

    public void TrainingControls(bool training, bool paused)
    {
        trainingPanel.gameObject.SetActive(training);
        pause.GetComponentInChildren<Text>().text = paused ? "재개" : "일시정지";
        if (!training) UpdateTrainingHud(false, "", "", 0f);
        if (run != null && run.gameObject.activeInHierarchy) RebuildLayout(run);
    }

    void UpdateTrainingSpeed() => trainingSpeedLabel.text = $"학습 화면 속도  {TrainingSpeed:F0} 행동/초";

    public void ShowSettings()
    {
        UpdateTrainingHud(false, "", "", 0f);
        SelectScreen(settings, true);
    }

    public void ShowRun(float speed)
    {
        SelectScreen(run, true);
        speedSlider.value = speed;
        UpdateSpeedLabel();
    }

    public string Value(string key) => inputs[key].text;
    public void SetSpeedInput(float speed) => inputs["speed"].text = speed.ToString("0.##", CultureInfo.InvariantCulture);
    public void SettingsStatus(string message) => settingsStatus.text = message;
    public void RunStatus(string message) => runStatus.text = message;
    public void Result(string message) => result.text = message;
    public void History(string message) => history.text = message;
    public void Comparison(string message) => comparison.text = message;

    void ToggleWeights()
    {
        bool visible = !weights.gameObject.activeSelf;
        if (visible) weights.SetSiblingIndex(aiResult.GetSiblingIndex() + 1);
        weights.gameObject.SetActive(visible);
        showWeights.GetComponentInChildren<Text>().text = visible ? "가중치와 편향 접기" : "초기·최종 가중치와 편향 보기";
    }

    public void InitialValues(string message)
    {
        weightsBefore.text = message;
        if (weights.gameObject.activeSelf) ToggleWeights();
    }
    public void TrainedValues(string message) => weightsAfter.text = message;

    public void HistoryControls(bool previous, bool next, bool visible)
    {
        historyPrev.transform.parent.gameObject.SetActive(visible);
        historyPrev.interactable = previous;
        historyNext.interactable = next;
    }

    public void Controls(bool aiMode, bool dqn, bool busy, bool ready)
    {
        aiResult.gameObject.SetActive(aiMode);
        showWeights.gameObject.SetActive(aiMode && Learning != LearningMethod.QLearning);
        showWeights.interactable = !string.IsNullOrEmpty(weightsBefore.text) || !string.IsNullOrEmpty(weightsAfter.text);
        stop.interactable = busy;
        demo.interactable = !busy && ready;
        saveNavigation.interactable = !busy && ready;
        save.transform.parent.gameObject.SetActive(dqn);
        save.gameObject.SetActive(dqn);
        load.gameObject.SetActive(dqn);
        save.interactable = !busy && ready;
        load.interactable = !busy;
    }

    void UpdateSpeedLabel() => speedLabel.text = $"이동 속도  {Speed:F2} 단위/초 (실행 중 조절 가능)";

    RectTransform Side(RectTransform parent, string name)
    {
        var rect = Box(parent, name, UiKit.PanelBg);
        Vertical(rect, 0);
        rect.anchorMin = Vector2.zero;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }

    public void UpdateLayout(bool forceSync = false)
    {
        Vector2 size = root.rect.size;
        if (size.x <= 0f || size.y <= 0f) return;

        bool screenChanged = forceSync ||
            Screen.width != lastScreenWidth || Screen.height != lastScreenHeight ||
            Screen.fullScreenMode != lastFullScreenMode;
        if (layoutSize != size || screenChanged)
        {
            layoutSize = size;
            lastScreenWidth = Screen.width;
            lastScreenHeight = Screen.height;
            lastFullScreenMode = Screen.fullScreenMode;

            // 좁은 창에서도 3D 뷰포트 공간을 충분히 확보하면서 좌측 설정 패널 너비를 반응형으로 조정
            float maxPanelW = Mathf.Max(280f, size.x * .62f);
            float panelW = Mathf.Clamp(size.x * .31f, Mathf.Min(396f, maxPanelW), Mathf.Min(500f, maxPanelW));
            var panelEnd = new Vector2(panelW / size.x, 1f);
            settings.anchorMax = run.anchorMax = motorPanel.anchorMax = panelEnd;
            tooltip?.Hide();
            PositionCameraControls(forceViewportSync: screenChanged);
            foreach (var (frame, _, width) in centeredCards)
                frame.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Min(width, size.x - 24f));

            if (activeSidePanel != null && activeSidePanel.gameObject.activeInHierarchy)
                RebuildLayout(activeSidePanel);
            if (IsLeaderboardOpen)
            {
                RebuildLayout(leaderboardWindow);
                RebuildLayout(leaderboardListContent);
            }
            RefreshFullscreenButtonVisual();
        }

        if (characterSelect.gameObject.activeSelf)
        {
            FitCharacterPreview(technyongPreviewSize);
            FitCharacterPreview(humanPreviewSize);
        }

        foreach (var (frame, content, _) in centeredCards)
        {
            if (!frame.gameObject.activeInHierarchy) continue;
            float height = Mathf.Min(content.rect.height, size.y - 24f);
            if (height > 0f && Mathf.Abs(frame.rect.height - height) > .01f)
                frame.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
        }
    }

    static void FitCharacterPreview(LayoutElement previewSize)
    {
        float width = ((RectTransform)previewSize.transform).rect.width;
        if (width < 10f) return;
        var height = Mathf.Round(Mathf.Min(width * 608f / 512f, 332f));
        previewSize.minHeight = previewSize.preferredHeight = height;
    }

    void PositionCameraControls(bool forceViewportSync = false)
    {
        if (layoutSize.x <= 0f) return;
        PositionTopRightButtons();

        var viewport = MapCamera.FullViewport;
        if (activeSidePanel != null && !PanelCollapsed)
        {
            float left = activeSidePanel.anchorMax.x;
            viewport = new UnityEngine.Rect(left, 0f, 1f - left, 1f);
        }
        if (CameraViewport != viewport || forceViewportSync)
        {
            CameraViewport = viewport;
            app.SyncCameraViewport(viewport);
        }

        // 좌측 경계(패널 또는 '창 열기' 버튼)와 우측 상단 버튼 행(전체화면·트로피) 사이 안전 영역 계산
        bool trophyVisible = trophyButton != null && trophyButton.gameObject.activeSelf;
        float topRightReserved = trophyVisible ? 114f : 66f; // 트로피(14+40)+간격(8)+전체화면(40)+여백(12)
        float viewLeftX = viewport.xMin * layoutSize.x;
        float viewCenterX = viewport.center.x * layoutSize.x;
        bool hasReopen = activeSidePanel != null && PanelCollapsed;
        float camSafeLeft = hasReopen ? 140f : (viewLeftX + 12f);
        float camSafeRight = layoutSize.x - topRightReserved;
        float camSafeWidth = Mathf.Max(120f, camSafeRight - camSafeLeft);
        float camW = Mathf.Min(408f, camSafeWidth);
        float camCenterX = Mathf.Clamp(viewCenterX, camSafeLeft + camW * .5f, Mathf.Max(camSafeLeft + camW * .5f, camSafeRight - camW * .5f));
        PlaceTopControlPx(cameraToolbar, camCenterX, camW, 38f, 12f);

        // 상단 진행 HUD는 카메라 툴바 아래(top=60px), 리더보드 창이 열려 있으면 왼쪽으로 자동 회피
        float hudSafeLeft = viewLeftX + 12f;
        float hudSafeRight = IsLeaderboardOpen
            ? (layoutSize.x - 14f - LeaderboardWindowWidth - 12f)
            : (layoutSize.x - 14f);
        if (hudSafeRight - hudSafeLeft < 240f)
            hudSafeRight = layoutSize.x - 14f;
        float hudW = Mathf.Min(440f, Mathf.Max(220f, hudSafeRight - hudSafeLeft));
        float hudCenterX = Mathf.Clamp(viewCenterX, hudSafeLeft + hudW * .5f, Mathf.Max(hudSafeLeft + hudW * .5f, hudSafeRight - hudW * .5f));
        PlaceTopControlPx(topHud, hudCenterX, hudW, 48f, 60f);

        PlaceCameraControl((RectTransform)reopenPanel.transform, 0f, 114f, 38f, 12f, 71f);
        UpdateLeaderboardWindowSize();
    }

    static void PlaceTopControlPx(RectTransform control, float centerX, float width, float height, float top)
    {
        control.anchorMin = control.anchorMax = new Vector2(0f, 1f);
        control.pivot = new Vector2(.5f, 1f);
        control.anchoredPosition = new Vector2(centerX, -top);
        control.sizeDelta = new Vector2(width, height);
    }

    void SyncLayerOrder()
    {
        // 1. 기본 허브 화면 · 좌측 설정 패널
        if (home != null) home.SetAsLastSibling();
        if (!characterSelectOverlayMode && characterSelect != null) characterSelect.SetAsLastSibling();
        if (menu != null) menu.SetAsLastSibling();
        if (settings != null) settings.SetAsLastSibling();
        if (run != null) run.SetAsLastSibling();
        if (motorPanel != null) motorPanel.SetAsLastSibling();

        // 2. 상단 · 모서리 고정 HUD
        if (cameraToolbar != null) cameraToolbar.SetAsLastSibling();
        if (topHud != null) topHud.SetAsLastSibling();
        if (reopenPanel != null) reopenPanel.transform.SetAsLastSibling();

        // 3. 비차단 리더보드 플로팅 창 & 우측 상단 버튼 행(전체화면·트로피)
        if (leaderboardWindow != null) leaderboardWindow.SetAsLastSibling();
        if (fullscreenButton != null) fullscreenButton.transform.SetAsLastSibling();
        if (trophyButton != null) trophyButton.transform.SetAsLastSibling();

        // 4. 학습 · 길찾기 · 코스 결과 모달
        if (courseResultModal != null) courseResultModal.SetAsLastSibling();
        if (trainingResultModal != null) trainingResultModal.SetAsLastSibling();
        if (navigationResultModal != null) navigationResultModal.SetAsLastSibling();

        // 5. 모델 목록 · 캐릭터 오버레이 · 이름 입력 · 저장 확인 모달
        if (modelListModal != null) modelListModal.SetAsLastSibling();
        if (characterSelectOverlayMode && characterSelect != null)
        {
            characterSelect.SetAsLastSibling();
            if (fullscreenButton != null) fullscreenButton.transform.SetAsLastSibling();
        }
        if (nameInputModal != null) nameInputModal.SetAsLastSibling();
        if (modal != null) modal.SetAsLastSibling();

        // 6. 호버 툴팁 (항상 최상단)
        if (tooltip != null && tooltip.BoxRect != null)
            tooltip.BoxRect.SetAsLastSibling();
    }

    static void RebuildLayout(RectTransform target)
    {
        if (target == null) return;
        LayoutRebuilder.ForceRebuildLayoutImmediate(target);
        LayoutRebuilder.ForceRebuildLayoutImmediate(target);
    }

    public void SelectNavigationSearch(SearchMethod method)
    {
        UsesLearning = false;
        Search = method;
        RefreshSettings();
    }

    static void PlaceCameraControl(RectTransform control, float center, float width, float height, float top, float x = 0f)
    {
        control.anchorMin = control.anchorMax = new Vector2(center, 1f);
        control.pivot = new Vector2(.5f, 1f);
        control.anchoredPosition = new Vector2(x, -top);
        control.sizeDelta = new Vector2(width, height);
    }

    static RectTransform Rect(Transform parent, string name)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    static RectTransform Box(Transform parent, string name, Color color)
    {
        var rect = Rect(parent, name);
        rect.gameObject.AddComponent<Image>().color = color;
        return rect;
    }

    static RectTransform RoundedBox(Transform parent, string name, Color color, bool pill = false)
    {
        var rect = Rect(parent, name);
        UiKit.ApplyRounded(rect.gameObject, color, pill);
        return rect;
    }

    RectTransform MakePanelTitleRow(RectTransform header, string title, out Text titleLabel, bool nameCollapse = false)
    {
        var row = Rect(header, "PanelTitleRow");
        var hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 8;
        hlg.childControlWidth = hlg.childControlHeight = true;
        hlg.childForceExpandWidth = hlg.childForceExpandHeight = false;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        var rowLe = row.gameObject.AddComponent<LayoutElement>();
        rowLe.minHeight = rowLe.preferredHeight = 32f;
        rowLe.flexibleHeight = 0f;

        const float actionWidth = 56f;
        var spacer = Rect(row, "Title balance").gameObject.AddComponent<LayoutElement>();
        spacer.minWidth = spacer.preferredWidth = actionWidth;
        titleLabel = UiKit.CreateCrispText(row, font, title, 19, 32f, ink, TextAnchor.MiddleCenter,
            bold: true, fillParent: false, flexibleWidth: 1f, autoWidth: false);

        var collapseBtn = MakeButton(row, "접기", () => SetPanelCollapsed(true), false, 26);
        if (nameCollapse) collapseBtn.gameObject.name = "CollapseButton";
        var colLe = collapseBtn.GetComponent<LayoutElement>();
        colLe.minWidth = colLe.preferredWidth = actionWidth;
        colLe.flexibleWidth = 0f;
        return row;
    }

    static RectTransform PanelHeader(RectTransform panel, string name)
    {
        var header = Rect(panel, name);
        Vertical(header, 8, 14);
        return header;
    }

    RectTransform MakeFooterDock(RectTransform sidePanel, string name)
    {
        var dock = Box(sidePanel, name, UiKit.FooterBg);
        Vertical(dock, 8, 14);

        // 뚜렷한 상단 경계선(1.5px)
        var topLine = Box(dock, "FooterTopBorder", UiKit.FooterBorder);
        topLine.anchorMin = new Vector2(0f, 1f);
        topLine.anchorMax = new Vector2(1f, 1f);
        topLine.offsetMin = new Vector2(0f, -1.5f);
        topLine.offsetMax = Vector2.zero;
        topLine.GetComponent<Image>().raycastTarget = false;
        topLine.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;

        return dock;
    }

    Text MakeFooterStatus(RectTransform dock) => Label(dock, "", 13, 0, muted, TextAnchor.MiddleCenter);

    // 사이드 설정 패널용 플랫 섹션 (과한 카드 중첩 대신 제목 + 1px 구분선으로 간결하게 구획)
    RectTransform SectionBlock(Transform parent, string title = null, bool first = false, string titleTooltip = null)
    {
        var block = Rect(parent, string.IsNullOrEmpty(title) ? "Section" : title + " Section");
        var layout = block.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(0, 0, first ? 2 : 10, 4);
        layout.spacing = 7;
        layout.childControlHeight = layout.childControlWidth = true;
        layout.childForceExpandHeight = false;
        layout.childForceExpandWidth = true;
        if (!string.IsNullOrEmpty(title))
        {
            if (string.IsNullOrEmpty(titleTooltip))
                Label(block, title, 14, 20, ink, TextAnchor.MiddleLeft, bold: true);
            else
                LabelWithHelpRow(block, title, 14, 20, ink, titleTooltip, bold: true);
            UiKit.AddDivider(block);
        }
        return block;
    }

    // 캐릭터 선택창용 인터랙티브 3D 프리뷰 카드(전체 클릭 가능 + 호버 테두리 반짝임 + 클릭 선택 연출)
    CharacterSelectCardFx BuildCharacterSelectCard(RectTransform parent, CharacterKind kind, string displayName,
        RenderTexture previewTexture, out LayoutElement previewSize)
    {
        var card = RoundedBox(parent, kind == CharacterKind.Technyong ? "TechnyongSelectCard" : "HumanSelectCard", UiKit.CardBg);
        var cardImg = card.GetComponent<Image>();
        cardImg.raycastTarget = true;

        var layout = card.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(14, 14, 14, 16);
        layout.spacing = 12;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        layout.childAlignment = TextAnchor.MiddleCenter;

        // 3D 모델 회전 프리뷰 영역
        var stageFrame = RoundedBox(card, "PreviewFrame", new Color(.102f, .112f, .130f, 1f));
        stageFrame.GetComponent<Image>().raycastTarget = false;
        stageFrame.gameObject.AddComponent<RectMask2D>();
        previewSize = stageFrame.gameObject.AddComponent<LayoutElement>();
        previewSize.minHeight = previewSize.preferredHeight = 332f;
        previewSize.flexibleHeight = 0f;

        var rawGo = new GameObject("PreviewRawImage", typeof(RectTransform), typeof(RawImage));
        var rawRt = (RectTransform)rawGo.transform;
        rawRt.SetParent(stageFrame, false);
        Fill(rawRt);
        var raw = rawGo.GetComponent<RawImage>();
        raw.texture = previewTexture;
        raw.color = Color.white;
        raw.raycastTarget = false;
        var previewAspect = rawGo.AddComponent<AspectRatioFitter>();
        previewAspect.aspectRatio = (float)previewTexture.width / previewTexture.height;
        previewAspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;

        var label = Label(card, displayName, 19, 32, ink, TextAnchor.MiddleCenter, bold: true);

        // 기본 테두리 + 호버 발광 테두리 + 클릭 플래시 오버레이
        UiKit.AddBorder(card, UiKit.CardBorder);

        var glowGo = new GameObject("GlowBorder", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        var glowRt = (RectTransform)glowGo.transform;
        glowRt.SetParent(card, false);
        Fill(glowRt);
        glowGo.GetComponent<LayoutElement>().ignoreLayout = true;
        var glowImg = glowGo.GetComponent<Image>();
        glowImg.sprite = UiKit.GlowBorderSprite;
        glowImg.type = Image.Type.Sliced;
        glowImg.color = new Color(.48f, .74f, 1f, 0f);
        glowImg.raycastTarget = false;

        var flashGo = new GameObject("FlashOverlay", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        var flashRt = (RectTransform)flashGo.transform;
        flashRt.SetParent(card, false);
        Fill(flashRt);
        flashGo.GetComponent<LayoutElement>().ignoreLayout = true;
        var flashImg = UiKit.ApplyRounded(flashGo, new Color(.75f, .88f, 1f, 0f));
        flashImg.raycastTarget = false;

        var fx = card.gameObject.AddComponent<CharacterSelectCardFx>();
        fx.Initialize(
            kind,
            previewStudio,
            cardImg,
            glowImg,
            flashImg,
            label,
            canStartSelect: () => !characterSelectLocked,
            onSelectionStarted: () => characterSelectLocked = true,
            onSelectionFinished: chosen =>
            {
                characterSelectLocked = false;
                if (characterSelectOverlayMode)
                {
                    CloseCharacterSelectOverlay();
                    app.SetCharacterKind(chosen);
                }
                else
                {
                    app.ChooseCharacterAndOpenMenu(chosen);
                }
            });
        return fx;
    }

    // 라벨과 완전한 1:1 정원 '?' 도움말 아이콘을 수직 중앙정렬해 배치하는 행
    RectTransform LabelWithHelpRow(RectTransform parent, string title, int fontSize, float rowHeight, Color color,
        string helpTip, bool bold = false)
    {
        var row = Rect(parent, "HelpRow_" + title);
        var hlg = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 6;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        // childForceExpandWidth/Height를 반드시 false로 두어 원형 아이콘이 타원으로 늘어나지 않게 고정한다.
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        var rowLe = row.gameObject.AddComponent<LayoutElement>();
        rowLe.minHeight = Mathf.Max(rowHeight, 22f);
        rowLe.flexibleHeight = 0f;

        UiKit.CreateCrispText(row, font, title, fontSize, 0f, color, TextAnchor.MiddleLeft, bold: bold,
            fillParent: false, flexibleWidth: 1f, lineSpacing: 1.15f);
        AddHelpIcon(row, title, helpTip);
        return row;
    }

    void AddHelpIcon(RectTransform parent, string title, string body)
    {
        const float size = 20f;
        var icon = Rect(parent, "HelpIcon_" + title);
        icon.sizeDelta = new Vector2(size, size);
        var le = icon.gameObject.AddComponent<LayoutElement>();
        le.minWidth = le.preferredWidth = size;
        le.minHeight = le.preferredHeight = size;
        le.flexibleWidth = 0f;
        le.flexibleHeight = 0f;

        var img = icon.gameObject.AddComponent<Image>();
        img.sprite = UiKit.CircleSprite;
        img.type = Image.Type.Simple;
        img.preserveAspect = true;
        img.color = UiKit.HelpBg;
        img.raycastTarget = true;

        UiKit.CreateCrispText(icon, font, "?", 12, 0f, UiKit.Ink, TextAnchor.MiddleCenter, bold: true, fillParent: true);

        var trigger = icon.gameObject.AddComponent<TooltipTrigger>();
        trigger.Bind(tooltip, title, body, img);
    }

    static void Fill(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    static void Vertical(RectTransform rect, int spacing, int padding = 0, bool centered = false)
    {
        var layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(padding, padding, padding, padding);
        layout.spacing = spacing;
        layout.childControlHeight = layout.childControlWidth = true;
        layout.childForceExpandHeight = false;
        layout.childForceExpandWidth = true;
        layout.childAlignment = centered ? TextAnchor.MiddleCenter : TextAnchor.UpperLeft;
    }

    RectTransform NoticeBanner(RectTransform parent, string name, string text, bool warning = false)
    {
        Color bg = warning ? new Color(.68f, .46f, .14f, .18f) : new Color(.22f, .34f, .52f, .24f);
        Color border = warning ? new Color(.88f, .64f, .24f, .55f) : new Color(.42f, .64f, .92f, .55f);
        Color textCol = warning ? new Color(.98f, .86f, .62f) : new Color(.84f, .91f, 1f);
        var box = RoundedBox(parent, name, bg);
        UiKit.AddBorder(box, border);
        var vlg = box.gameObject.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(10, 10, 8, 8);
        vlg.spacing = 0;
        vlg.childControlWidth = vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        Label(box, text, 12, 0, textCol, TextAnchor.UpperLeft, bold: false, lineSpacing: 1.25f);
        return box;
    }

    static RectTransform Group(RectTransform parent, string name)
    {
        var group = Rect(parent, name);
        Vertical(group, 6);
        return group;
    }

    static RectTransform Row(RectTransform parent, int spacing = 6, bool forceExpandHeight = false)
    {
        var rect = Rect(parent, "Row");
        var layout = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = spacing;
        layout.childControlHeight = layout.childControlWidth = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = forceExpandHeight;
        layout.childAlignment = TextAnchor.MiddleLeft;
        return rect;
    }

    RectTransform CenteredCard(RectTransform parent, string name, float width, int spacing, int padding,
        out Image border)
    {
        var frame = RoundedBox(parent, name, UiKit.PanelBg);
        border = UiKit.AddBorder(frame, UiKit.CardBorder);
        frame.anchorMin = frame.anchorMax = frame.pivot = new Vector2(.5f, .5f);
        frame.anchoredPosition = Vector2.zero;
        frame.sizeDelta = new Vector2(width, 1f);
        var content = ScrollContent(frame);
        Vertical(content, spacing, padding, centered: true);
        centeredCards.Add((frame, content, width));
        return content;
    }

    static RectTransform PanelScroll(RectTransform parent, string name)
    {
        var region = Rect(parent, name);
        var layout = region.gameObject.AddComponent<LayoutElement>();
        layout.minHeight = 0f;
        layout.preferredHeight = 0f;
        layout.flexibleHeight = 1f;
        var content = ScrollContent(region, 10f);
        Vertical(content, 8);
        content.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(4, 4, 12, 14);
        return content;
    }

    static RectTransform ScrollContent(RectTransform scroll, float inset = 0f)
    {
        var scrollRect = scroll.gameObject.AddComponent<ScrollRect>();
        var viewport = Rect(scroll, "Viewport");
        Fill(viewport);
        viewport.offsetMin = new Vector2(inset, 0f);
        viewport.offsetMax = new Vector2(-inset, 0f);
        viewport.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0f);
        viewport.gameObject.AddComponent<RectMask2D>();
        var content = Rect(viewport, "Content");
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = Vector2.one;
        content.pivot = new Vector2(.5f, 1f);
        content.offsetMin = content.offsetMax = Vector2.zero;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scrollRect.viewport = viewport;
        scrollRect.content = content;
        scrollRect.horizontal = false;
        scrollRect.movementType = ScrollRect.MovementType.Clamped;
        scrollRect.scrollSensitivity = 36f;

        var track = RoundedBox(scroll, "Scrollbar", UiKit.CardInset, pill: true);
        track.anchorMin = new Vector2(1f, 0f);
        track.anchorMax = Vector2.one;
        track.offsetMin = new Vector2(-9f, 6f);
        track.offsetMax = new Vector2(-3f, -6f);
        var handle = RoundedBox(track, "Handle", UiKit.Muted, pill: true);
        Fill(handle);
        var scrollbar = track.gameObject.AddComponent<Scrollbar>();
        scrollbar.targetGraphic = handle.GetComponent<Image>();
        scrollbar.handleRect = handle;
        scrollbar.direction = Scrollbar.Direction.BottomToTop;
        scrollRect.verticalScrollbar = scrollbar;
        scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        return content;
    }

    void OpenCard(RectTransform overlay)
    {
        overlay.gameObject.SetActive(true);
        var scroll = overlay.GetComponentInChildren<ScrollRect>();
        if (scroll != null && scroll.content != null)
        {
            RebuildLayout(scroll.content);
            scroll.StopMovement();
            scroll.content.anchoredPosition = Vector2.zero;
        }
        UpdateLayout();
    }

    Text Label(Transform parent, string value, int size, float height, Color? color = null,
        TextAnchor alignment = TextAnchor.MiddleLeft, bool bold = false, float lineSpacing = 1.15f)
    {
        return UiKit.CreateCrispText(parent, font, value, size, height, color ?? ink, alignment, bold,
            fillParent: false, flexibleWidth: -1f, lineSpacing: lineSpacing);
    }

    Button MakeButton(Transform parent, string caption, Action action, bool primary = false, int height = 34,
        bool pill = false, bool blue = false, int fontSizeOverride = 0)
    {
        var rect = RoundedBox(parent, caption, Color.white, pill);
        if (!primary) UiKit.AddBorder(rect, UiKit.CardBorder, pill);
        var le = rect.gameObject.AddComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = height;
        le.flexibleHeight = 0f;
        var control = rect.gameObject.AddComponent<Button>();
        control.targetGraphic = rect.GetComponent<Image>();
        UiKit.StyleButton(control, primary, blue);
        control.onClick.AddListener(() => action());
        int fontSize = fontSizeOverride > 0 ? fontSizeOverride : (height >= 42 ? 15 : 13);
        UiKit.CreateCrispText(rect, font, caption, fontSize, 0f, ink, TextAnchor.MiddleCenter,
            bold: primary, fillParent: true, horizontalPadding: 4f);
        return control;
    }

    Button[] Choices(RectTransform parent, string[] labels, Action<int> action, bool segmented = false)
    {
        var container = segmented ? RoundedBox(parent, "SegmentGroup", UiKit.CardInset, true) : Rect(parent, "Row");
        if (segmented) UiKit.AddBorder(container, UiKit.CardBorder, true);
        var layout = container.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = segmented ? 3 : 5;
        layout.padding = segmented ? new RectOffset(3, 3, 3, 3) : new RectOffset(0, 0, 0, 0);
        layout.childControlHeight = layout.childControlWidth = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        int maxLen = 0;
        for (int i = 0; i < labels.Length; i++)
            if (labels[i] != null && labels[i].Length > maxLen) maxLen = labels[i].Length;
        int choiceFontSize = (labels.Length >= 4 || (labels.Length >= 3 && maxLen >= 9)) ? 11
            : labels.Length == 3 ? 12 : 13;
        var choices = new Button[labels.Length];
        for (int i = 0; i < labels.Length; i++)
        {
            int index = i;
            choices[i] = MakeButton(container, labels[i], () => action(index), false, segmented ? 30 : 32,
                pill: false, fontSizeOverride: choiceFontSize);
        }
        return choices;
    }

    Button[] TrainingPlaybackOptions(RectTransform parent, Action<bool> select)
    {
        var options = Row(parent, 12);
        var fast = Row(options);
        var all = Row(options);
        var buttons = new[]
        {
            MakeButton(fast, "빠른 학습", () => select(false)),
            MakeButton(all, "전체 보기", () => select(true))
        };
        fast.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
        all.GetComponent<HorizontalLayoutGroup>().childForceExpandWidth = false;
        foreach (var option in buttons) option.GetComponent<LayoutElement>().flexibleWidth = 1f;
        AddHelpIcon(fast, "빠른 학습", "최대 10개 에피소드의 실제 움직임을 보여줍니다. 화면에 표시하지 않는 에피소드도 학습에 반영됩니다.");
        AddHelpIcon(all, "전체 보기", "모든 에피소드의 실제 학습 움직임을 차례로 보여줍니다. 학습 중에 화면 속도를 조절하거나 일시정지할 수 있습니다.");
        Label(parent, "전체 보기는 에피소드 수가 많을수록 시간이 오래 걸릴 수 있습니다.", 12, 0, muted);
        Paint(buttons, 0);
        return buttons;
    }

    Button[] EarlyStoppingOptions(RectTransform parent, string helpTip, Action<bool> select)
    {
        LabelWithHelpRow(parent, "조기 종료 사용", 13, 20, muted, helpTip);
        var buttons = Choices(parent, new[] { "사용", "끄기" }, index => select(index == 0), segmented: true);
        Paint(buttons, 0);
        return buttons;
    }

    void SetNavigationEarlyStopping(bool enabled)
    {
        NavigationEarlyStopping = enabled;
        Paint(navigationEarlyStopOptions, enabled ? 0 : 1);
    }

    void SetNavigationPlayback(bool showAll)
    {
        NavigationFullPlayback = showAll;
        Paint(navigationPlaybackOptions, showAll ? 1 : 0);
    }

    void Paint(Button[] choices, int selection)
    {
        for (int i = 0; i < choices.Length; i++)
            UiKit.StyleButton(choices[i], i == selection);
    }

    void Field(RectTransform parent, string key, string title, string value, string helpTip = null)
    {
        if (string.IsNullOrEmpty(helpTip))
            Label(parent, title, 13, 0, muted);
        else
            LabelWithHelpRow(parent, title, 13, 20, muted, helpTip);
        inputs.Add(key, Input(parent, value, "", 32));
    }

    InputField Input(RectTransform parent, string value, string hint, float height, bool multiline = false)
    {
        var rect = RoundedBox(parent, "Input", UiKit.InputBg);
        UiKit.AddBorder(rect, UiKit.InputBorder);
        var le = rect.gameObject.AddComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = height;
        le.flexibleHeight = 0f;
        rect.gameObject.AddComponent<RectMask2D>();

        // 입력 텍스트와 캐럿·선택 영역을 모두 2배 해상도 내부 컨테이너에 배치해 고선명 렌더링과 정확한 캐럿 비율을 유지한다.
        var inner = Rect(rect, "InputInner");
        inner.anchorMin = new Vector2(-.5f, -.5f);
        inner.anchorMax = new Vector2(1.5f, 1.5f);
        inner.pivot = new Vector2(.5f, .5f);
        inner.offsetMin = inner.offsetMax = Vector2.zero;
        inner.localScale = new Vector3(1f / UiKit.TextSuperScale, 1f / UiKit.TextSuperScale, 1f);

        var control = inner.gameObject.AddComponent<InputField>();
        control.targetGraphic = rect.GetComponent<Image>();
        control.caretColor = UiKit.AccentHover;
        control.caretWidth = 2;
        control.selectionColor = new Color(.275f, .498f, .824f, .35f);

        var text = MakeRawInputText(inner, "", 14 * UiKit.TextSuperScale, ink, multiline);
        var placeholder = MakeRawInputText(inner, hint, 13 * UiKit.TextSuperScale, UiKit.Subtle, multiline);
        control.textComponent = text;
        control.placeholder = placeholder;
        if (multiline) control.lineType = InputField.LineType.MultiLineNewline;
        control.text = value;
        return control;
    }

    Text MakeRawInputText(RectTransform parent, string value, int rawSize, Color color, bool multiline)
    {
        var go = new GameObject("InputText", typeof(RectTransform), typeof(Text));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        Fill(rt);
        rt.offsetMin = new Vector2(20, 8);
        rt.offsetMax = new Vector2(-20, -8);
        var txt = go.GetComponent<Text>();
        txt.font = font;
        txt.fontSize = rawSize;
        txt.color = color;
        txt.text = value;
        txt.alignment = multiline ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft;
        txt.supportRichText = false;
        txt.horizontalOverflow = multiline ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
        txt.verticalOverflow = VerticalWrapMode.Truncate;
        return txt;
    }

    Slider MakeSlider(Transform parent, float minimum = .25f, float maximum = 10f, float initial = 3f)
    {
        var root = Rect(parent, "ModernSlider");
        var le = root.gameObject.AddComponent<LayoutElement>();
        le.minHeight = le.preferredHeight = 22f;
        le.flexibleHeight = 0f;

        var track = RoundedBox(root, "Track", UiKit.CardInset, true);
        UiKit.AddBorder(track, UiKit.CardBorder, true);
        track.anchorMin = new Vector2(0, .36f);
        track.anchorMax = new Vector2(1, .64f);
        track.offsetMin = track.offsetMax = Vector2.zero;

        var fillArea = Rect(root, "Fill area");
        fillArea.anchorMin = new Vector2(0, .36f);
        fillArea.anchorMax = new Vector2(1, .64f);
        fillArea.offsetMin = new Vector2(2, 0);
        fillArea.offsetMax = new Vector2(-2, 0);
        var fill = RoundedBox(fillArea, "Fill", UiKit.Accent, true);
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = Vector2.one;
        fill.offsetMin = fill.offsetMax = Vector2.zero;

        var handleArea = Rect(root, "Handle area");
        Fill(handleArea);
        handleArea.offsetMin = new Vector2(9, 0);
        handleArea.offsetMax = new Vector2(-9, 0);
        var handle = Rect(handleArea, "Handle");
        handle.sizeDelta = new Vector2(18, 18);
        var hImg = handle.gameObject.AddComponent<Image>();
        hImg.sprite = UiKit.CircleSprite;
        hImg.type = Image.Type.Simple;
        hImg.preserveAspect = true;
        hImg.color = Color.white;

        var slider = root.gameObject.AddComponent<Slider>();
        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = hImg;
        slider.transition = Selectable.Transition.ColorTint;
        slider.colors = new ColorBlock
        {
            normalColor = UiKit.Ink,
            highlightedColor = Color.white,
            pressedColor = UiKit.AccentHover,
            selectedColor = UiKit.Ink,
            disabledColor = UiKit.Subtle,
            colorMultiplier = 1f,
            fadeDuration = .08f
        };
        slider.minValue = minimum;
        slider.maxValue = maximum;
        slider.value = initial;
        return slider;
    }
}
