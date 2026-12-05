using System;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

public enum CourseNavMode { Classical, RecommendedAi, LearnedAi }

public readonly struct CourseResultSummary
{
    public readonly bool Success;
    public readonly string FailureReason;
    public readonly float TimeSeconds;
    public readonly float Distance;
    public readonly int Collisions;
    public readonly string JumpSummary;
    public readonly string CharacterName;
    public readonly string WalkLabel;
    public readonly string JumpLabel;
    public readonly string NavLabel;
    public readonly string ExtraNote;

    public CourseResultSummary(bool success, string failureReason, float timeSeconds, float distance,
        int collisions, string jumpSummary, string characterName, string walkLabel, string jumpLabel,
        string navLabel, string extraNote = "")
    {
        Success = success;
        FailureReason = failureReason;
        TimeSeconds = timeSeconds;
        Distance = distance;
        Collisions = collisions;
        JumpSummary = jumpSummary;
        CharacterName = characterName;
        WalkLabel = walkLabel;
        JumpLabel = jumpLabel;
        NavLabel = navLabel;
        ExtraNote = extraNote;
    }
}

public readonly struct TrainingResultSummary
{
    public readonly MotorTask Task;
    public readonly bool DemoSuccess;
    public readonly string DemoOutcome;
    public readonly int CompletedEpisodes;
    public readonly int TargetEpisodes;
    public readonly int SuccessEpisodes;
    public readonly int PolicyUpdates;
    public readonly string CharacterName;
    public readonly float DemoTimeSeconds;
    public readonly float DemoDistance;
    public readonly float DemoPeakHeight;
    public readonly int DemoCollisions;
    public readonly bool DemoFell;
    public readonly bool CanSave;
    public readonly bool AlreadySaved;
    public readonly string SaveFileName;
    public readonly bool EarlyStopped;
    public readonly string EarlyStopReason;
    public readonly bool CanContinue;
    public readonly int ContinueEpisodes;

    public TrainingResultSummary(MotorTask task, bool demoSuccess, string demoOutcome,
        int completedEpisodes, int targetEpisodes, int successEpisodes, int policyUpdates, string characterName,
        float demoTimeSeconds, float demoDistance, float demoPeakHeight, int demoCollisions,
        bool demoFell, bool canSave, bool alreadySaved, string saveFileName,
        bool earlyStopped = false, string earlyStopReason = "", bool canContinue = false, int continueEpisodes = 0)
    {
        Task = task;
        DemoSuccess = demoSuccess;
        DemoOutcome = demoOutcome;
        CompletedEpisodes = completedEpisodes;
        TargetEpisodes = targetEpisodes;
        SuccessEpisodes = successEpisodes;
        PolicyUpdates = policyUpdates;
        CharacterName = characterName;
        DemoTimeSeconds = demoTimeSeconds;
        DemoDistance = demoDistance;
        DemoPeakHeight = demoPeakHeight;
        DemoCollisions = demoCollisions;
        DemoFell = demoFell;
        CanSave = canSave;
        AlreadySaved = alreadySaved;
        SaveFileName = saveFileName;
        EarlyStopped = earlyStopped;
        EarlyStopReason = earlyStopReason ?? "";
        CanContinue = canContinue;
        ContinueEpisodes = continueEpisodes;
    }
}

public readonly struct NavigationResultSummary
{
    public readonly bool IsLearning;
    public readonly string MethodName;
    public readonly bool Reached;
    public readonly float Distance;
    public readonly int Moves;
    public readonly double MovementSeconds;
    public readonly string MotionSummary;
    public readonly int CompletedEpisodes;
    public readonly int TargetEpisodes;
    public readonly bool HasSuccessRate;
    public readonly float RecentSuccessRate;
    public readonly double? TrainingSeconds;
    public readonly bool LoadedModel;
    public readonly double? SearchMilliseconds;
    public readonly int? ExpandedNodes;
    public readonly bool CanSave;
    public readonly bool AlreadySaved;
    public readonly bool EarlyStopped;
    public readonly string EarlyStopReason;
    public readonly bool CanContinue;
    public readonly int ContinueEpisodes;

    public NavigationResultSummary(bool isLearning, string methodName, bool reached, float distance,
        int moves, double movementSeconds, string motionSummary, int completedEpisodes, int targetEpisodes,
        bool hasSuccessRate, float recentSuccessRate, double? trainingSeconds, bool loadedModel,
        double? searchMilliseconds, int? expandedNodes, bool canSave, bool alreadySaved,
        bool earlyStopped = false, string earlyStopReason = "", bool canContinue = false, int continueEpisodes = 0)
    {
        IsLearning = isLearning;
        MethodName = methodName;
        Reached = reached;
        Distance = distance;
        Moves = moves;
        MovementSeconds = movementSeconds;
        MotionSummary = motionSummary;
        CompletedEpisodes = completedEpisodes;
        TargetEpisodes = targetEpisodes;
        HasSuccessRate = hasSuccessRate;
        RecentSuccessRate = recentSuccessRate;
        TrainingSeconds = trainingSeconds;
        LoadedModel = loadedModel;
        SearchMilliseconds = searchMilliseconds;
        ExpandedNodes = expandedNodes;
        CanSave = canSave;
        AlreadySaved = alreadySaved;
        EarlyStopped = earlyStopped;
        EarlyStopReason = earlyStopReason ?? "";
        CanContinue = canContinue;
        ContinueEpisodes = continueEpisodes;
    }
}

public sealed partial class SimulationView
{
    static readonly CultureInfo Format = CultureInfo.InvariantCulture;
    public static readonly string[] RecommendedCourseAiNames = { "추천 Q-learning", "추천 DQN", "추천 REINFORCE" };

    RectTransform menu, motorPanel, motorScrollContent,
        motorPractice, motorCourse, motorCourseEditor,
        motorManual, motorRandomGroup, motorRandomPreviewBox, motorJumpSettings, motorWalkGoal, modal,
        modalTwoButtons, modalThreeButtons,
        courseResultModal, trainingResultModal, navigationResultModal;
    RectTransform courseClassicalGroup, courseRecAiGroup;
    RectTransform courseResCard, courseResReasonBox, trainResCard, navResCard;
    ScrollRect motorScrollRect;
    Image courseResTopBar, courseResBorder, courseResReasonBg;
    Image trainResTopBar, trainResBorder, trainResBadgeBg;
    Image navResTopBar, navResBorder, navResBadgeBg;
    Text courseResTitle, courseResSubtitle, courseResReason, courseResStats;
    Text trainResTitle, trainResBadge, trainResTrainStats, trainResDemoStats, trainResNote;
    Text navResTitle, navResBadge, navResCommonStats, navResDetailHeading, navResDetailStats, navResNote;
    Text motorRandomHeader, motorRandomInHid, motorRandomHidBias, motorRandomHidOut, motorRandomOutBias;
    Button courseResRetryBtn, courseResSettingsBtn, courseResMenuBtn;
    Button trainResSaveBtn, trainResReplayBtn, trainResCloseBtn, trainResContinueBtn, trainResNextBtn;
    Button navResSaveBtn, navResReplayBtn, navResCloseBtn, navResContinueBtn, navResNextBtn;
    Button motorRandomToggleBtn;
    MotorTask trainingResultTask;
    float[] motorRandomParameters;
    int motorRandomGeneration;
    bool motorRandomExpanded;

    Button[] motorReturnButtons, motorInitialization, motorPlaybackOptions, motorEarlyStopOptions;
    Button motorStart, motorDemo, motorCourseStart, motorPause, motorStop, pickGoal;
    Button[] motorSources, walkSources, jumpSources, navSources, courseMethods, courseRecAiMethods,
        courseTabs, courseTools, courseKinds;
    Text menuCharacterBadge, motorTitle, motorStatus, motorSpeedText,
        modalMessage, modalAcceptText, modalCancelText,
        modalThreePrimaryText, modalThreeSecondaryText, modalThreeCancelText;
    Slider motorSpeed;
    InputField motorParameters;
    Action modalAccept, modalSecondary;
    MotorTask? previousMotorTask;
    CharacterKind? previousMotorChar;
    bool manualMotor, isMotorCourse, motorBusy;

    public bool ModalOpen => (modal != null && modal.gameObject.activeSelf) ||
                             (nameInputModal != null && nameInputModal.gameObject.activeSelf) ||
                             (modelListModal != null && modelListModal.gameObject.activeSelf) ||
                             (characterSelectOverlayMode && characterSelect != null && characterSelect.gameObject.activeSelf) ||
                             (courseResultModal != null && courseResultModal.gameObject.activeSelf) ||
                             (trainingResultModal != null && trainingResultModal.gameObject.activeSelf) ||
                             (navigationResultModal != null && navigationResultModal.gameObject.activeSelf);
    public bool CourseResultOpen => courseResultModal != null && courseResultModal.gameObject.activeSelf;
    public bool TrainingResultOpen => trainingResultModal != null && trainingResultModal.gameObject.activeSelf;
    public bool NavigationResultOpen => navigationResultModal != null && navigationResultModal.gameObject.activeSelf;
    public bool PickingWalkingGoal { get; private set; }
    public bool EditingCourseMap { get; private set; }
    public MotorSource MotorDemoSource { get; private set; }
    public MotorSource CourseWalkSource { get; private set; }
    public MotorSource CourseJumpSource { get; private set; }
    public CourseNavMode CourseNavigationMode { get; private set; } = CourseNavMode.Classical;
    public bool CourseLearnedNav => CourseNavigationMode == CourseNavMode.LearnedAi;
    public SearchMethod CourseSearch { get; private set; } = SearchMethod.AStar;
    public LearningMethod CourseRecommendedAi { get; private set; } = LearningMethod.Dqn;
    public float MotorSpeed => motorSpeed.value;
    public bool MotorFullPlayback { get; private set; }
    public bool MotorEarlyStopping { get; private set; } = true;
    public int NavigationDrive { get; private set; }

    void BuildHub(RectTransform root, SimulationApp app, MotorSimulation motor)
    {
        // ===== 기능 선택 허브 =====
        menu = Box(root, "Feature selection", UiKit.Backdrop);
        Fill(menu);
        var card = CenteredCard(menu, "Feature card", 480, 12, 28, out _);
        Label(card, "어떤 기능을 실행할까요?", 24, 34, ink, TextAnchor.MiddleCenter, bold: true);

        var badgeBar = RoundedBox(card, "CharBadgeBar", UiKit.CardInset);
        UiKit.AddBorder(badgeBar, UiKit.CardBorder);
        var bLe = badgeBar.gameObject.AddComponent<LayoutElement>();
        bLe.minHeight = bLe.preferredHeight = 44f;
        bLe.flexibleHeight = 0f;
        var bLayout = badgeBar.gameObject.AddComponent<HorizontalLayoutGroup>();
        bLayout.padding = new RectOffset(8, 8, 6, 6);
        bLayout.spacing = 10;
        bLayout.childControlWidth = bLayout.childControlHeight = true;
        bLayout.childForceExpandWidth = false;
        bLayout.childForceExpandHeight = true;
        bLayout.childAlignment = TextAnchor.MiddleLeft;
        menuCharacterBadge = UiKit.CreateCrispText(badgeBar, font, "", 14, 0f, ink, TextAnchor.MiddleLeft,
            bold: false, fillParent: false, flexibleWidth: 1f);
        var cfgBtn = MakeButton(badgeBar, "캐릭터 설정", OpenCharacterSettingsModal, false, 30);
        var cfgLe = cfgBtn.GetComponent<LayoutElement>();
        cfgLe.minWidth = cfgLe.preferredWidth = 108f;
        cfgLe.flexibleWidth = 0f;

        UiKit.AddDivider(card);
        MakeButton(card, "걷기 학습", () => app.OpenMotor(MotorTask.Walk), true, 44);
        MakeButton(card, "길찾기 학습 및 알고리즘", app.OpenNavigation, true, 44);
        MakeButton(card, "점프 학습", () => app.OpenMotor(MotorTask.Jump), true, 44);
        MakeButton(card, "최종 장애물 달리기", () => app.OpenMotor(MotorTask.Walk, true), true, 44);
        UiKit.AddSpacer(card, 2);
        MakeButton(card, "시작 화면", app.OpenHome, false, 38);
        menu.gameObject.SetActive(false);

        // ===== 물리 시뮬레이션 패널 (걷기 학습 / 점프 학습 / 최종 장애물 달리기) =====
        motorPanel = Side(root, "Physics lab");
        var header = PanelHeader(motorPanel, "Physics header");
        MakePanelTitleRow(header, "", out motorTitle, nameCollapse: true);
        motorReturnButtons = NavigationButtons(header, app).GetComponentsInChildren<Button>();
        courseTabs = Choices(header, new[] { "주행 설정", "코스 맵 편집" }, index => SelectCourseTab(index == 1), segmented: true);
        var line = Row(header, 6);
        motorPause = MakeButton(line, "일시정지", motor.TogglePause, false, 30);
        motorStop = MakeButton(line, "중지", motor.Stop, false, 30);
        motorSpeedText = Label(header, "", 12, 20, muted, TextAnchor.MiddleCenter);
        motorSpeed = MakeSlider(header, .25f, 8f, 4f);
        motorSpeed.onValueChanged.AddListener(_ => UpdateMotorSpeed());
        UpdateMotorSpeed();
        UiKit.AddDivider(motorPanel);

        var content = PanelScroll(motorPanel, "Physics form");
        motorScrollContent = content;
        motorScrollRect = content.GetComponentInParent<ScrollRect>();

        // ---- 걷기 / 점프 전용 연습 설정 (코스 UI와 완전 분리) ----
        motorPractice = Group(content, "Practice settings");
        var learningDisplay = SectionBlock(motorPractice, "학습 과정 표시", first: true);
        motorPlaybackOptions = TrainingPlaybackOptions(learningDisplay, SetMotorPlayback);
        motorEarlyStopOptions = EarlyStoppingOptions(learningDisplay,
            "최소 6쌍(12회) 이상 학습 후 연속 4쌍 동안 넘어짐 없이 목표에 안정 달성하고 보상 개선이 정체되면 최고 성능 파라미터로 조기 종료합니다. 결과창에서 이어서 더 학습할 수 있습니다.",
            SetMotorEarlyStopping);

        motorWalkGoal = SectionBlock(motorPractice, "걷기 목적지 좌표");
        var goalRow = Row(motorWalkGoal, 8);
        Field(Group(goalRow, "Goal X"), "walkX", "목적지 X", "5",
            "에이전트가 걸어서 도달할 목표 X 좌표(0.6~9.4)입니다.");
        Field(Group(goalRow, "Goal Z"), "walkZ", "목적지 Z", "8",
            "에이전트가 걸어서 도달할 목표 Z 좌표(0.6~9.4)입니다.");
        pickGoal = MakeButton(motorWalkGoal, "맵에서 걷기 목적지 선택", () =>
        {
            PickingWalkingGoal = !PickingWalkingGoal;
            Caption(pickGoal, PickingWalkingGoal ? "목적지 선택 취소" : "맵에서 걷기 목적지 선택");
        });

        var trainBlock = SectionBlock(motorPractice, "Unity 물리 학습 설정");
        var counts = Row(trainBlock, 8);
        Field(Group(counts, "Limit"), "motorEpisodes", "에피소드 (0 = 계속)", "48",
            "물리 환경에서 반복 학습할 에피소드 수입니다. 0을 입력하면 중지할 때까지 학습합니다.");
        Field(Group(counts, "Steps"), "motorSteps", "에피소드당 물리 틱", "1650",
            "한 에피소드의 최대 물리 계산 횟수(1틱=0.01초)입니다. 목표 거리가 멀면 틱을 넉넉히 늘려야 도달할 수 있습니다.");
        var rates = Row(trainBlock, 8);
        Field(Group(rates, "Rate"), "motorRate", "학습률 (0.001~1)", "0.09",
            "에피소드 보상 차이에 따라 신경망 파라미터를 수정하는 폭입니다. 크면 빠르게 변하지만 불안정해질 수 있습니다.");
        Field(Group(rates, "Speed"), "motorSpeed", "화면 재생 배속 (0.25~8)", "4",
            "빠른 학습에서는 기록된 장면의 재생 속도만 조절합니다. 전체 보기에서는 실제 학습 진행 속도를 조절합니다.");
        var positive = Row(trainBlock, 8);
        Field(Group(positive, "Progress"), "motorProgress", "거리 보상", "7.2",
            "목표 방향으로 전진한 거리당 주어지는 보상입니다. 높을수록 앞쪽으로 빠르게 이동하려는 보행을 유도합니다.");
        Field(Group(positive, "Balance"), "motorBalance", "균형 유지 보상", "0.5",
            "상체를 곧게 세우고 서 있는 매 초마다 받는 보상입니다. 높일수록 넘어지지 않는 안정적인 자세를 우선시합니다.");
        var negative = Row(trainBlock, 8);
        Field(Group(negative, "Falls"), "motorFall", "넘어짐 감점", "-7.5",
            "균형을 잃고 바닥에 쓰러졌을 때 부여되는 음수 페널티입니다. 절댓값이 클수록 전도를 강하게 회피합니다.");
        Field(Group(negative, "Effort"), "motorEffort", "관절 움직임 감점", "-0.10",
            "관절 목표 각도와 실제 각도 오차에 대한 에너지 비용입니다. 과도한 떨림이나 불필요한 관절 움직임을 억제합니다.");
        motorJumpSettings = Row(trainBlock, 8);
        Field(Group(motorJumpSettings, "Height"), "motorHeight", "높이 증가 보상", "5",
            "점프 중 몸통의 최고 높이가 올라갈수록 주어지는 보상입니다. 높을수록 더 힘차게 수직 도약하도록 학습합니다.");
        Field(Group(motorJumpSettings, "Landing"), "motorLanding", "구간 통과·착지 보상", "9",
            "허들에 닿지 않고 넘어가 안정적으로 착지했을 때 받는 완료 보상입니다. 성공률 개선에 직접적인 영향을 줍니다.");

        var initBlock = SectionBlock(motorPractice, "신경망 초기값",
            titleTooltip: "물리 잔차 신경망(36→14→10, 668파라미터)의 시작 가중치를 무작위로 초기화할지 직접 입력할지 선택합니다.");
        motorInitialization = Choices(initBlock, new[] { "무작위", "직접 입력" }, OnClickMotorInitialization, segmented: true);

        motorRandomGroup = Group(initBlock, "Motor random parameters");
        motorRandomToggleBtn = MakeButton(motorRandomGroup, "설정된 무작위 초기값 보기", ToggleMotorRandomPreview, false, 30);
        Label(motorRandomGroup, "'무작위'를 다시 누르면 새 값이 생성되며, 학습 시작 시 이 값이 그대로 적용됩니다.", 11, 0, muted);
        motorRandomPreviewBox = CreateRandomPreviewBox(motorRandomGroup, "MotorRandomPreviewBox", 168f,
            out motorRandomHeader, out motorRandomInHid, out motorRandomHidBias, out motorRandomHidOut, out motorRandomOutBias);

        motorManual = Group(initBlock, "Motor initial parameters");
        Label(motorManual, $"{MotorPolicy.Parameters}개 입력 (쉼표·공백 구분, 각 -10~10)\n입력 가중치 → 은닉 편향 → 출력 가중치 → 출력 편향", 12, 0, muted);
        motorParameters = Input(motorManual, "", "소수점은 . 을 사용하세요.", 84, true);
        RegenerateMotorRandomParameters(notifyStatus: false);
        var storage = Row(initBlock, 6);
        MakeButton(storage, "설정 저장", motor.SaveSettings);
        MakeButton(storage, "설정 불러오기", motor.LoadSettings);
        MakeButton(initBlock, "추천값 불러오기", () =>
        {
            MotorTask kind = previousMotorTask ?? MotorTask.Walk;
            Confirm("현재 캐릭터에 맞는 추천 설정값을 적용하시겠습니까?\n현재 입력한 설정값은 추천값으로 변경되며, 추천 신경망 초기값이 '직접 입력' 칸에 자동 채워집니다.",
                "적용", "취소", () =>
                {
                    var rec = MotorSettings.Recommended(kind, app.CurrentCharacter);
                    rec.manual = true;
                    rec.initial = MotorPolicy.CreateRecommendedParameters(kind, app.CurrentCharacter);
                    ApplyMotorSettings(rec);
                    MotorStatus("추천 설정값과 추천 초기값을 '직접 입력'에 적용했습니다.", "");
                });
        });

        var demoBlock = SectionBlock(motorPractice, "시연에서 사용할 버전",
            titleTooltip: "시연 실행 시 내장된 최적화 동작(기본 추천 버전)을 쓸지, 직접 학습해 저장한 AI 모델(사용자 학습 버전)을 쓸지 고릅니다.");
        motorSources = Choices(demoBlock, new[] { "기본 추천 버전", "사용자 학습 버전" }, index =>
        {
            SetMotorDemoSource((MotorSource)index);
        }, segmented: true);
        Paint(motorSources, 0);
        motorSelectedModelLabel = Label(demoBlock, "선택된 걷기 모델: 기본 추천 버전", 12, 0, muted);
        motorPickModelBtn = MakeButton(demoBlock, "저장된 모델 목록에서 불러오기", () => OpenMotorModelPicker(previousMotorTask ?? MotorTask.Walk, forCourse: false), false, 32);
        motorPickModelBtn.gameObject.SetActive(false);
        Label(demoBlock, "기본 추천 버전은 내장 최적화 관절 동작으로 바로 실행되며, 사용자 학습 버전은 직접 학습해 저장한 모델을 사용합니다.", 12, 0, muted);

        // ---- 최종 장애물 달리기 전용 주행 설정 ----
        motorCourse = Group(content, "Course settings");
        var cWalkBlock = SectionBlock(motorCourse, "걷기 · 점프 제어기", first: true);
        Label(cWalkBlock, "걷기 방식", 13, 18, muted);
        walkSources = Choices(cWalkBlock, new[] { "기본 추천 버전", "사용자 학습 버전" }, index =>
        {
            SetCourseWalkSource((MotorSource)index);
        }, segmented: true);
        courseWalkModelLabel = Label(cWalkBlock, "선택된 걷기 모델: 기본 추천 버전", 11, 0, muted);
        courseWalkPickBtn = MakeButton(cWalkBlock, "저장된 걷기 모델 선택", () => OpenMotorModelPicker(MotorTask.Walk, forCourse: true), false, 30);
        courseWalkPickBtn.gameObject.SetActive(false);

        Label(cWalkBlock, "점프 방식", 13, 18, muted);
        jumpSources = Choices(cWalkBlock, new[] { "기본 추천 버전", "사용자 학습 버전" }, index =>
        {
            SetCourseJumpSource((MotorSource)index);
        }, segmented: true);
        courseJumpModelLabel = Label(cWalkBlock, "선택된 점프 모델: 기본 추천 버전", 11, 0, muted);
        courseJumpPickBtn = MakeButton(cWalkBlock, "저장된 점프 모델 선택", () => OpenMotorModelPicker(MotorTask.Jump, forCourse: true), false, 30);
        courseJumpPickBtn.gameObject.SetActive(false);

        var cNavBlock = SectionBlock(motorCourse, "길찾기 방식",
            titleTooltip: "일반 탐색(A* 등), 사전 학습 없이 즉시 실행되는 추천 AI 길찾기, 또는 직접 학습한 사용자 AI 중 선택합니다.");
        navSources = Choices(cNavBlock, new[] { "일반 탐색", "추천 AI", "사용자 AI" }, index =>
        {
            SetCourseNavMode((CourseNavMode)index);
        }, segmented: true);

        courseClassicalGroup = Group(cNavBlock, "ClassicalCourseNav");
        Label(courseClassicalGroup, "일반 탐색 알고리즘", 12, 18, muted);
        courseMethods = Choices(courseClassicalGroup, SearchNames, index =>
        {
            CourseSearch = (SearchMethod)index;
            Paint(courseMethods, index);
        }, segmented: true);

        courseRecAiGroup = Group(cNavBlock, "RecommendedAiCourseNav");
        Label(courseRecAiGroup, "추천 AI 모델 (사전 학습 없이 즉시 경로 생성)", 12, 18, muted);
        courseRecAiMethods = Choices(courseRecAiGroup, RecommendedCourseAiNames, index =>
        {
            CourseRecommendedAi = (LearningMethod)index;
            Paint(courseRecAiMethods, index);
        }, segmented: true);

        courseLearnedAiGroup = Group(cNavBlock, "LearnedAiCourseNav");
        courseNavModelLabel = Label(courseLearnedAiGroup, "선택된 길찾기 모델: 없음", 12, 0, muted);
        MakeButton(courseLearnedAiGroup, "저장된 길찾기 모델 선택", () => OpenNavigationModelPicker(forCourse: true), false, 30);

        Paint(walkSources, 0);
        Paint(jumpSources, 0);
        Paint(navSources, 0);
        Paint(courseMethods, (int)CourseSearch);
        Paint(courseRecAiMethods, (int)CourseRecommendedAi);
        RefreshCourseNavSubControls();

        Label(cNavBlock, "일반 탐색은 가시성 그래프 최단 경로를, 추천 AI는 선택한 강화학습 모델의 경로를 즉시 생성해 허들 구간과 연결합니다.", 12, 0, muted);

        var cQuickPresetBlock = SectionBlock(motorCourse, "추천 코스 프리셋");
        var quickRow = Row(cQuickPresetBlock, 6);
        MakeButton(quickRow, "추천 코스 1 (기본)", () => motor.LoadRecommendedCourse(0));
        MakeButton(quickRow, "추천 코스 2 (갈림길)", () => motor.LoadRecommendedCourse(1));
        Label(cQuickPresetBlock, "상단 '코스 맵 편집' 탭에서 장애물과 낮은 허들을 자유롭게 수정할 수 있습니다.", 12, 0, muted);
        motorCourse.gameObject.SetActive(false);

        // ---- 최종 장애물 달리기 전용 코스 맵 편집 ----
        motorCourseEditor = Group(content, "Course map editor");
        NoticeBanner(motorCourseEditor, "CourseEditAiWarningBanner", MotorSimulation.CourseEditAiWarning, warning: true);
        var cePresetBlock = SectionBlock(motorCourseEditor, "추천 코스 및 크기 설정", first: true);
        var presetRow = Row(cePresetBlock, 6);
        MakeButton(presetRow, "추천 코스 1 (기본)", () => motor.LoadRecommendedCourse(0));
        MakeButton(presetRow, "추천 코스 2 (갈림길)", () => motor.LoadRecommendedCourse(1));
        MakeButton(cePresetBlock, "학습한 길찾기 맵 불러오기", motor.LoadNavigationMap);
        var cDimRow = Row(cePresetBlock, 8);
        Field(Group(cDimRow, "CourseWidth"), "courseWidth", "가로 (6~32)", "10");
        Field(Group(cDimRow, "CourseDepth"), "courseDepth", "세로 (6~32)", "16");
        MakeButton(cePresetBlock, "크기 적용 · 빈 코스 만들기", motor.ApplyCourseMapSize);
        var cFileRow = Row(cePresetBlock, 6);
        MakeButton(cFileRow, "코스 맵 저장", motor.SaveCourseMap);
        MakeButton(cFileRow, "코스 맵 불러오기", motor.LoadCourseMap);

        var ceToolBlock = SectionBlock(motorCourseEditor, "장애물 및 낮은 허들 편집");
        courseTools = Choices(ceToolBlock, new[] { "선택", "배치", "이동", "출발지", "목적지" },
            index => motor.SelectCourseTool((MapTool)index), segmented: true);
        courseKinds = Choices(ceToolBlock, new[] { "벽", "상자", "기둥", "바위", "낮은 허들" },
            index => motor.SelectCourseKind((ObstacleKind)index));
        var cAdjRow = Row(ceToolBlock, 6);
        MakeButton(cAdjRow, "−15°", () => motor.RotateCourseObstacle(-15));
        MakeButton(cAdjRow, "+15°", () => motor.RotateCourseObstacle(15));
        MakeButton(cAdjRow, "삭제", motor.DeleteCourseObstacle);
        var cScaleRow = Row(ceToolBlock, 8);
        var cScaleHlg = cScaleRow.GetComponent<HorizontalLayoutGroup>();
        cScaleHlg.childAlignment = TextAnchor.LowerLeft;
        cScaleHlg.childForceExpandWidth = false;
        var cScaleGroup = Group(cScaleRow, "CourseScale");
        cScaleGroup.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
        Field(cScaleGroup, "courseScale", "선택한 장애물 배율 (0.5~2)", "1");
        var cScaleBtn = MakeButton(cScaleRow, "배율 적용", motor.ResizeCourseObstacle, false, 32);
        var cScaleLe = cScaleBtn.GetComponent<LayoutElement>();
        cScaleLe.minWidth = cScaleLe.preferredWidth = 92f;
        cScaleLe.flexibleWidth = 0f;
        Label(ceToolBlock, "주황색 낮은 허들이 점프 대상입니다. 우클릭 드래그로 회전, 좌클릭 드래그로 화면을 이동합니다.", 12, 0, muted);
        motorCourseEditor.gameObject.SetActive(false);

        var motorFooter = MakeFooterDock(motorPanel, "Physics footer");
        motorStatus = MakeFooterStatus(motorFooter);

        var actions = Row(motorFooter, 8);
        motorStart = MakeButton(actions, "학습 시작", motor.StartTraining, true, 44);
        motorDemo = MakeButton(actions, "시연 실행", motor.Demonstrate, false, 44);
        motorCourseStart = MakeButton(actions, "최종 달리기 실행", motor.StartCourse, true, 44);

        motorPanel.gameObject.SetActive(false);
    }

    void RefreshCourseNavSubControls()
    {
        courseClassicalGroup.gameObject.SetActive(CourseNavigationMode == CourseNavMode.Classical);
        courseRecAiGroup.gameObject.SetActive(CourseNavigationMode == CourseNavMode.RecommendedAi);
        if (courseLearnedAiGroup != null)
            courseLearnedAiGroup.gameObject.SetActive(CourseNavigationMode == CourseNavMode.LearnedAi);
        RefreshSelectedModelLabels();
        if (motorScrollContent != null) RebuildLayout(motorScrollContent);
    }

    public void SetMotorDemoSource(MotorSource source)
    {
        MotorDemoSource = source;
        Paint(motorSources, (int)source);
        RefreshSelectedModelLabels();
    }

    public void SetCourseWalkSource(MotorSource source)
    {
        CourseWalkSource = source;
        Paint(walkSources, (int)source);
        RefreshSelectedModelLabels();
    }

    public void SetCourseJumpSource(MotorSource source)
    {
        CourseJumpSource = source;
        Paint(jumpSources, (int)source);
        RefreshSelectedModelLabels();
    }

    public void SetCourseNavMode(CourseNavMode mode)
    {
        CourseNavigationMode = mode;
        Paint(navSources, (int)mode);
        RefreshCourseNavSubControls();
    }

    public void SetCourseRecommendedAi(LearningMethod method)
    {
        CourseRecommendedAi = method;
        Paint(courseRecAiMethods, (int)method);
    }

    public void SetCourseSearch(SearchMethod method)
    {
        CourseSearch = method;
        Paint(courseMethods, (int)method);
    }

    public void UpdateMotorTrainingProgress(bool active, int completedEpisodes, int totalEpisodes,
        int previewShown, int maxPreviews, bool showAll, bool finalDemo, string badgeTitle)
    {
        if (!active)
        {
            UpdateTrainingHud(false, "", "", 0f);
            return;
        }
        float ratio = totalEpisodes > 0 ? Mathf.Clamp01((float)completedEpisodes / totalEpisodes) : (completedEpisodes % 20) / 20f;
        string totalTxt = totalEpisodes > 0 ? totalEpisodes.ToString() : "계속";
        string screenTxt = finalDemo ? "최종 모델 시연 중" :
            showAll ? $"화면 #{previewShown}" : $"화면 {previewShown}/{maxPreviews}회";
        UpdateTrainingHud(true, badgeTitle, $"{completedEpisodes}/{totalTxt}회 · {screenTxt}", finalDemo ? 1f : ratio);
    }

    void BuildConfirmation(RectTransform root)
    {
        modal = Box(root, "Confirmation overlay", new Color(.03f, .035f, .045f, .76f));
        Fill(modal);
        var card = CenteredCard(modal, "Confirmation", 480, 12, 28, out _);
        modalMessage = Label(card, "", 15, 0, ink, TextAnchor.MiddleCenter, lineSpacing: 1.35f);
        UiKit.AddDivider(card);

        modalTwoButtons = Row(card, 10);
        modalAcceptText = MakeButton(modalTwoButtons, "적용", () =>
        {
            var action = modalAccept;
            modalAccept = modalSecondary = null;
            modal.gameObject.SetActive(false);
            action?.Invoke();
        }, true, 42).GetComponentInChildren<Text>();
        modalCancelText = MakeButton(modalTwoButtons, "취소", () =>
        {
            modalAccept = modalSecondary = null;
            modal.gameObject.SetActive(false);
        }, false, 42).GetComponentInChildren<Text>();

        modalThreeButtons = Group(card, "ThreeOptionButtons");
        modalThreePrimaryText = MakeButton(modalThreeButtons, "예 (저장하고 넘어가기)", () =>
        {
            var action = modalAccept;
            modalAccept = modalSecondary = null;
            modal.gameObject.SetActive(false);
            action?.Invoke();
        }, true, 42).GetComponentInChildren<Text>();
        modalThreeSecondaryText = MakeButton(modalThreeButtons, "아니오 (저장 안 하고 넘어가기)", () =>
        {
            var action = modalSecondary;
            modalAccept = modalSecondary = null;
            modal.gameObject.SetActive(false);
            action?.Invoke();
        }, false, 40).GetComponentInChildren<Text>();
        modalThreeCancelText = MakeButton(modalThreeButtons, "취소", () =>
        {
            modalAccept = modalSecondary = null;
            modal.gameObject.SetActive(false);
        }, false, 38).GetComponentInChildren<Text>();
        modalThreeButtons.gameObject.SetActive(false);

        modal.gameObject.SetActive(false);
    }

    void BuildCourseResultModal(RectTransform root, MotorSimulation motor)
    {
        courseResultModal = Box(root, "Course result overlay", new Color(.03f, .035f, .045f, .78f));
        Fill(courseResultModal);
        courseResCard = CenteredCard(courseResultModal, "Course result card", 520, 12, 28, out courseResBorder);

        // 차분한 상단 상태 지시선(3px)
        var barRect = Box(courseResCard, "StatusRule", UiKit.Success);
        var barLe = barRect.gameObject.AddComponent<LayoutElement>();
        barLe.minHeight = barLe.preferredHeight = 3f;
        barLe.flexibleHeight = 0f;
        courseResTopBar = barRect.GetComponent<Image>();

        courseResTitle = Label(courseResCard, "완주 성공!", 26, 0, ink, TextAnchor.MiddleCenter, bold: true);
        courseResSubtitle = Label(courseResCard, "", 14, 0, muted, TextAnchor.MiddleCenter, lineSpacing: 1.25f);

        courseResReasonBox = RoundedBox(courseResCard, "FailureReasonCard", new Color(.78f, .30f, .30f, .16f));
        UiKit.AddBorder(courseResReasonBox, new Color(.78f, .30f, .30f, .55f));
        Vertical(courseResReasonBox, 2, 10, centered: true);
        courseResReasonBg = courseResReasonBox.GetComponent<Image>();
        courseResReason = Label(courseResReasonBox, "", 14, 0, new Color(.97f, .76f, .74f), TextAnchor.MiddleCenter, bold: true);

        var statsCard = RoundedBox(courseResCard, "StatsCard", UiKit.CardInset);
        UiKit.AddBorder(statsCard, UiKit.CardBorder);
        Vertical(statsCard, 4, 16);
        courseResStats = Label(statsCard, "", 13, 0, ink, TextAnchor.UpperLeft, lineSpacing: 1.4f);

        var btns = Row(courseResCard, 8);
        courseResRetryBtn = MakeButton(btns, "다시 달리기", () =>
        {
            HideCourseResultModal();
            motor.ResetCourseToStandby();
        }, true, 42, fontSizeOverride: 13);
        courseResSettingsBtn = MakeButton(btns, "설정으로 돌아가기", () =>
        {
            HideCourseResultModal();
            MotorStatus("코스 설정 또는 맵을 확인한 뒤 다시 실행할 수 있습니다.", "");
            SetPanelCollapsed(false);
        }, false, 42, fontSizeOverride: 13);
        courseResMenuBtn = MakeButton(btns, "학습 선택", () =>
        {
            HideCourseResultModal();
            app.OpenMenu();
        }, false, 42, fontSizeOverride: 13);

        courseResLeaderboardBtn = MakeButton(courseResCard, "리더보드에 저장", () =>
        {
            PromptSaveLeaderboard(savedMsg =>
            {
                Caption(courseResLeaderboardBtn, "리더보드 저장 완료");
                courseResLeaderboardBtn.interactable = false;
                courseResSubtitle.text = savedMsg;
                courseResSubtitle.color = new Color(.98f, .84f, .44f);
                LayoutRebuilder.ForceRebuildLayoutImmediate(courseResCard);
            });
        }, false, 42);
        UiKit.StyleButton(courseResLeaderboardBtn, false, customBase: new Color(.48f, .36f, .14f, 1f));

        courseResultModal.gameObject.SetActive(false);
    }

    public void ShowCourseResultModal(CourseResultSummary summary)
    {
        tooltip?.Hide();
        Color tone = summary.Success ? UiKit.Success : UiKit.Danger;
        courseResTopBar.color = tone;
        courseResBorder.color = new Color(tone.r, tone.g, tone.b, .65f);

        courseResTitle.text = summary.Success ? "완주 성공!" : "완주 실패";
        courseResTitle.color = summary.Success ? new Color(.56f, .90f, .73f) : new Color(.96f, .64f, .62f);
        courseResSubtitle.color = muted;
        courseResSubtitle.text = summary.Success
            ? $"{summary.CharacterName} 모델이 모든 장애물과 허들을 통과해 목적지에 도착했습니다."
            : "실패 원인을 확인한 뒤 다시 도전하거나 주행 설정을 조정해 보세요.";

        courseResReasonBox.gameObject.SetActive(!summary.Success);
        if (!summary.Success)
        {
            courseResReasonBg.color = new Color(UiKit.Danger.r, UiKit.Danger.g, UiKit.Danger.b, .16f);
            courseResReason.text = $"실패 사유: {summary.FailureReason}";
        }

        string extra = string.IsNullOrEmpty(summary.ExtraNote) ? "" : $"\n참고: {summary.ExtraNote}";
        courseResStats.text =
            $"{(summary.Success ? "완주 시간" : "진행 시간")}: {summary.TimeSeconds:F2}초    |    이동 거리: {summary.Distance:F2}단위\n" +
            $"장애물 충돌: {summary.Collisions}회    |    허들 점프: {summary.JumpSummary}\n" +
            $"캐릭터 모델: {summary.CharacterName}\n" +
            $"걷기: {summary.WalkLabel}    |    점프: {summary.JumpLabel}\n" +
            $"길찾기 방식: {summary.NavLabel}{extra}";

        Caption(courseResRetryBtn, summary.Success ? "다시 달리기" : "다시 도전");
        Caption(courseResSettingsBtn, summary.Success ? "설정으로 돌아가기" : "설정 수정");
        UiKit.StyleButton(courseResRetryBtn, true, customBase: summary.Success ? UiKit.Success : UiKit.Accent);

        bool canLb = summary.Success && motor.CanSaveCourseLeaderboard;
        courseResLeaderboardBtn.gameObject.SetActive(summary.Success);
        if (summary.Success)
        {
            Caption(courseResLeaderboardBtn, canLb ? "리더보드에 저장" : "리더보드 저장 완료");
            courseResLeaderboardBtn.interactable = canLb;
            UiKit.StyleButton(courseResLeaderboardBtn, false, customBase: new Color(.48f, .36f, .14f, 1f));
        }

        SyncLayerOrder();
        OpenCard(courseResultModal);
    }

    public void HideCourseResultModal()
    {
        if (courseResultModal != null) courseResultModal.gameObject.SetActive(false);
    }

    void BuildTrainingResultModal(RectTransform root, MotorSimulation motor)
    {
        trainingResultModal = Box(root, "Training result overlay", new Color(.03f, .035f, .045f, .78f));
        Fill(trainingResultModal);
        trainResCard = CenteredCard(trainingResultModal, "Training result card", 540, 12, 28, out trainResBorder);

        var barRect = Box(trainResCard, "TrainStatusRule", UiKit.Success);
        var barLe = barRect.gameObject.AddComponent<LayoutElement>();
        barLe.minHeight = barLe.preferredHeight = 3f;
        barLe.flexibleHeight = 0f;
        trainResTopBar = barRect.GetComponent<Image>();

        trainResTitle = Label(trainResCard, "걷기 학습 완료", 25, 0, ink, TextAnchor.MiddleCenter, bold: true);

        var badgeWrap = Rect(trainResCard, "TrainBadgeWrap");
        var badgeHlg = badgeWrap.gameObject.AddComponent<HorizontalLayoutGroup>();
        badgeHlg.childAlignment = TextAnchor.MiddleCenter;
        badgeHlg.childControlWidth = badgeHlg.childControlHeight = true;
        badgeHlg.childForceExpandWidth = badgeHlg.childForceExpandHeight = false;
        var badgeBox = RoundedBox(badgeWrap, "TrainResultBadge", new Color(.204f, .600f, .420f, .20f), pill: true);
        trainResBadgeBg = badgeBox.GetComponent<Image>();
        var badgeInner = badgeBox.gameObject.AddComponent<HorizontalLayoutGroup>();
        badgeInner.padding = new RectOffset(18, 18, 4, 4);
        badgeInner.childAlignment = TextAnchor.MiddleCenter;
        badgeInner.childControlWidth = badgeInner.childControlHeight = true;
        badgeInner.childForceExpandWidth = badgeInner.childForceExpandHeight = false;
        var badgeLe = badgeBox.gameObject.AddComponent<LayoutElement>();
        badgeLe.minWidth = 180f;
        badgeLe.minHeight = badgeLe.preferredHeight = 28f;
        badgeLe.flexibleWidth = badgeLe.flexibleHeight = 0f;
        trainResBadge = UiKit.CreateCrispText(badgeBox, font, "최종 시연 성공", 13, 20f, ink, TextAnchor.MiddleCenter,
            bold: true, fillParent: false, flexibleWidth: 0f, autoWidth: true);

        var summaryCard = RoundedBox(trainResCard, "TrainingSummaryCard", UiKit.CardInset);
        UiKit.AddBorder(summaryCard, UiKit.CardBorder);
        Vertical(summaryCard, 8, 16);

        Label(summaryCard, "학습 요약", 13, 18, ink, TextAnchor.MiddleLeft, bold: true);
        trainResTrainStats = Label(summaryCard, "", 13, 0, muted, TextAnchor.UpperLeft, lineSpacing: 1.4f);
        UiKit.AddDivider(summaryCard);
        Label(summaryCard, "최종 모델 시연 기록", 13, 18, ink, TextAnchor.MiddleLeft, bold: true);
        trainResDemoStats = Label(summaryCard, "", 13, 0, ink, TextAnchor.UpperLeft, lineSpacing: 1.4f);

        trainResNote = Label(trainResCard, "", 13, 0, muted, TextAnchor.MiddleCenter, lineSpacing: 1.3f);

        var btns = Row(trainResCard, 8);
        trainResSaveBtn = MakeButton(btns, "저장", () =>
        {
            PromptSaveMotorModel(saveMsg =>
            {
                trainResNote.text = saveMsg;
                trainResNote.color = new Color(.56f, .90f, .73f);
                Caption(trainResSaveBtn, "저장 완료");
                trainResSaveBtn.interactable = false;
                LayoutRebuilder.ForceRebuildLayoutImmediate(trainResCard);
            });
        }, false, 40);
        trainResReplayBtn = MakeButton(btns, "다시 시연", () =>
        {
            HideTrainingResultModal();
            motor.ReplayLastTrainedModel();
        }, false, 40);
        trainResCloseBtn = MakeButton(btns, "설정으로 돌아가기", () =>
        {
            HideTrainingResultModal();
            SetPanelCollapsed(false);
        }, false, 40);

        trainResContinueBtn = MakeButton(trainResCard, "이어서 더 학습", () =>
        {
            HideTrainingResultModal();
            motor.ContinueTraining();
        }, false, 40, blue: true);

        trainResNextBtn = MakeButton(trainResCard, "길찾기 학습 및 알고리즘으로 가기", () =>
        {
            var completedTask = trainingResultTask;
            Action goNext = () =>
            {
                HideTrainingResultModal();
                if (completedTask == MotorTask.Walk) app.OpenNavigation();
                else app.OpenMotor(MotorTask.Walk, true);
            };
            if (motor.HasUnsavedTrainedModel)
            {
                ConfirmThree(
                    "학습한 모델을 저장하고 넘어갈까요?",
                    "예 (저장하고 넘어가기)",
                    "아니오 (저장 안 하고 넘어가기)",
                    "취소",
                    onPrimary: () => PromptSaveMotorModel(_ => goNext()),
                    onSecondary: goNext);
            }
            else
            {
                goNext();
            }
        }, true, 44);

        trainingResultModal.gameObject.SetActive(false);
    }

    public void ShowTrainingResultModal(TrainingResultSummary summary)
    {
        tooltip?.Hide();
        trainingResultTask = summary.Task;
        Color tone = summary.DemoSuccess ? UiKit.Success : UiKit.Warning;
        trainResTopBar.color = tone;
        trainResBorder.color = new Color(tone.r, tone.g, tone.b, .65f);

        bool stopped = summary.DemoOutcome == "중지";
        string taskLabel = summary.Task == MotorTask.Walk ? "걷기" : "점프";
        trainResTitle.text = $"{taskLabel} 학습 {(stopped ? "중지" : summary.EarlyStopped ? "조기 종료" : "완료")}";
        trainResTitle.color = ink;

        trainResBadgeBg.color = new Color(tone.r, tone.g, tone.b, .20f);
        trainResBadge.text = stopped ? "학습 중지" :
            summary.DemoSuccess ? "최종 시연 · 성공" : $"최종 시연 · 실패 ({summary.DemoOutcome})";
        trainResBadge.color = summary.DemoSuccess ? new Color(.56f, .90f, .73f) : new Color(.97f, .78f, .52f);

        float rate = summary.CompletedEpisodes > 0 ? (summary.SuccessEpisodes * 100f / summary.CompletedEpisodes) : 0f;
        string epLine = summary.EarlyStopped
            ? $"조기 종료 · {summary.CompletedEpisodes} / {summary.TargetEpisodes}회 수렴" +
              (string.IsNullOrEmpty(summary.EarlyStopReason) ? "" : $" ({summary.EarlyStopReason})")
            : summary.TargetEpisodes > 0
                ? $"총 완료 에피소드: {summary.CompletedEpisodes} / {summary.TargetEpisodes}회"
                : $"총 완료 에피소드: {summary.CompletedEpisodes}회";
        trainResTrainStats.text =
            $"{epLine}\n" +
            $"학습 중 성공: {summary.SuccessEpisodes}회 ({rate:F0}%)    |    정책 갱신: {summary.PolicyUpdates}회\n" +
            $"캐릭터 모델: {summary.CharacterName}";

        trainResDemoStats.text =
            $"시연 결과: {summary.DemoOutcome}    |    소요 시간: {summary.DemoTimeSeconds:F2}초\n" +
            $"이동 거리: {summary.DemoDistance:F2}단위    |    최고 몸통 높이: {summary.DemoPeakHeight:F2}m\n" +
            $"장애물 충돌: {summary.DemoCollisions}회    |    넘어짐: {(summary.DemoFell ? 1 : 0)}회";

        if (summary.AlreadySaved)
        {
            trainResNote.text = $"학습 모델이 이미 파일로 저장되어 있습니다. ({summary.SaveFileName}.json)";
            trainResNote.color = new Color(.56f, .90f, .73f);
            Caption(trainResSaveBtn, "저장 완료");
            trainResSaveBtn.interactable = false;
        }
        else if (summary.CanSave)
        {
            trainResNote.text = "현재 세션에서 '사용자 학습 버전'으로 바로 시연하거나 최종 코스에 사용할 수 있습니다.";
            trainResNote.color = muted;
            Caption(trainResSaveBtn, "저장");
            trainResSaveBtn.interactable = true;
        }
        else
        {
            trainResNote.text = "최소 2회 이상의 에피소드가 완료되어야 모델을 저장할 수 있습니다.";
            trainResNote.color = muted;
            Caption(trainResSaveBtn, "저장 불가");
            trainResSaveBtn.interactable = false;
        }
        trainResReplayBtn.interactable = summary.CanSave;
        UiKit.StyleButton(trainResSaveBtn, false);

        trainResContinueBtn.gameObject.SetActive(summary.CanContinue);
        if (summary.CanContinue)
        {
            bool hasRemaining = summary.TargetEpisodes > 0 && summary.CompletedEpisodes < summary.TargetEpisodes;
            Caption(trainResContinueBtn, hasRemaining
                ? $"이어서 더 학습 (남은 {summary.ContinueEpisodes}회)"
                : $"이어서 더 학습 (+{summary.ContinueEpisodes}회)");
            UiKit.StyleButton(trainResContinueBtn, false, customBase: new Color(.19f, .28f, .42f, 1f));
        }

        Caption(trainResNextBtn, summary.Task == MotorTask.Walk
            ? "길찾기 학습 및 알고리즘으로 가기"
            : "최종 장애물 달리기로 가기");
        UiKit.StyleButton(trainResNextBtn, true);

        SyncLayerOrder();
        OpenCard(trainingResultModal);
    }

    public void HideTrainingResultModal()
    {
        if (trainingResultModal != null) trainingResultModal.gameObject.SetActive(false);
    }

    void BuildNavigationResultModal(RectTransform root, SimulationApp app)
    {
        navigationResultModal = Box(root, "Navigation result overlay", new Color(.03f, .035f, .045f, .78f));
        Fill(navigationResultModal);
        navResCard = CenteredCard(navigationResultModal, "Navigation result card", 540, 12, 28, out navResBorder);

        var barRect = Box(navResCard, "NavStatusRule", UiKit.Success);
        var barLe = barRect.gameObject.AddComponent<LayoutElement>();
        barLe.minHeight = barLe.preferredHeight = 3f;
        barLe.flexibleHeight = 0f;
        navResTopBar = barRect.GetComponent<Image>();

        navResTitle = Label(navResCard, "길찾기 완료", 25, 0, ink, TextAnchor.MiddleCenter, bold: true);

        var badgeWrap = Rect(navResCard, "NavBadgeWrap");
        var badgeHlg = badgeWrap.gameObject.AddComponent<HorizontalLayoutGroup>();
        badgeHlg.childAlignment = TextAnchor.MiddleCenter;
        badgeHlg.childControlWidth = badgeHlg.childControlHeight = true;
        badgeHlg.childForceExpandWidth = badgeHlg.childForceExpandHeight = false;
        var badgeBox = RoundedBox(badgeWrap, "NavResultBadge", new Color(.204f, .600f, .420f, .20f), pill: true);
        navResBadgeBg = badgeBox.GetComponent<Image>();
        var badgeInner = badgeBox.gameObject.AddComponent<HorizontalLayoutGroup>();
        badgeInner.padding = new RectOffset(18, 18, 4, 4);
        badgeInner.childAlignment = TextAnchor.MiddleCenter;
        badgeInner.childControlWidth = badgeInner.childControlHeight = true;
        badgeInner.childForceExpandWidth = badgeInner.childForceExpandHeight = false;
        var badgeLe = badgeBox.gameObject.AddComponent<LayoutElement>();
        badgeLe.minWidth = 170f;
        badgeLe.minHeight = badgeLe.preferredHeight = 28f;
        badgeLe.flexibleWidth = badgeLe.flexibleHeight = 0f;
        navResBadge = UiKit.CreateCrispText(badgeBox, font, "목적지 도착 성공", 13, 20f, ink, TextAnchor.MiddleCenter,
            bold: true, fillParent: false, flexibleWidth: 0f, autoWidth: true);

        var summaryCard = RoundedBox(navResCard, "NavSummaryCard", UiKit.CardInset);
        UiKit.AddBorder(summaryCard, UiKit.CardBorder);
        Vertical(summaryCard, 8, 16);

        Label(summaryCard, "시연 결과", 13, 18, ink, TextAnchor.MiddleLeft, bold: true);
        navResCommonStats = Label(summaryCard, "", 13, 0, ink, TextAnchor.UpperLeft, lineSpacing: 1.4f);
        UiKit.AddDivider(summaryCard);
        navResDetailHeading = Label(summaryCard, "학습 요약", 13, 18, ink, TextAnchor.MiddleLeft, bold: true);
        navResDetailStats = Label(summaryCard, "", 13, 0, muted, TextAnchor.UpperLeft, lineSpacing: 1.4f);

        navResNote = Label(navResCard, "", 13, 0, muted, TextAnchor.MiddleCenter, lineSpacing: 1.3f);

        var btns = Row(navResCard, 8);
        navResSaveBtn = MakeButton(btns, "저장", () =>
        {
            PromptSaveNavigationModel(saveMsg =>
            {
                navResNote.text = saveMsg;
                navResNote.color = new Color(.56f, .90f, .73f);
                Caption(navResSaveBtn, "저장 완료");
                navResSaveBtn.interactable = false;
                LayoutRebuilder.ForceRebuildLayoutImmediate(navResCard);
            });
        }, false, 40);
        navResReplayBtn = MakeButton(btns, "다시 시연", () =>
        {
            HideNavigationResultModal();
            app.ReplayLastNavigation();
        }, false, 40);
        navResCloseBtn = MakeButton(btns, "설정으로 돌아가기", () =>
        {
            HideNavigationResultModal();
            app.BackToSettings();
        }, false, 40);

        navResContinueBtn = MakeButton(navResCard, "이어서 더 학습", () =>
        {
            HideNavigationResultModal();
            app.ContinueTraining();
        }, false, 40, blue: true);

        navResNextBtn = MakeButton(navResCard, "점프 학습으로 가기", () =>
        {
            Action goNext = () =>
            {
                HideNavigationResultModal();
                app.OpenMotor(MotorTask.Jump, false);
            };
            if (app.HasUnsavedNavigationModel)
            {
                ConfirmThree(
                    "학습한 모델을 저장하고 넘어갈까요?",
                    "예 (저장하고 넘어가기)",
                    "아니오 (저장 안 하고 넘어가기)",
                    "취소",
                    onPrimary: () => PromptSaveNavigationModel(_ => goNext()),
                    onSecondary: goNext);
            }
            else
            {
                goNext();
            }
        }, true, 44);

        navigationResultModal.gameObject.SetActive(false);
    }

    public void ShowNavigationResultModal(NavigationResultSummary summary)
    {
        tooltip?.Hide();
        Color tone = summary.Reached ? UiKit.Success : UiKit.Danger;
        navResTopBar.color = tone;
        navResBorder.color = new Color(tone.r, tone.g, tone.b, .65f);

        navResTitle.text = summary.IsLearning
            ? (summary.EarlyStopped ? $"{summary.MethodName} 길찾기 조기 종료" : $"{summary.MethodName} 길찾기 완료")
            : $"{summary.MethodName} 탐색 완료";
        navResTitle.color = ink;

        navResBadgeBg.color = new Color(tone.r, tone.g, tone.b, .20f);
        navResBadge.text = summary.Reached ? "목적지 도착 성공" : "도착 실패";
        navResBadge.color = summary.Reached ? new Color(.56f, .90f, .73f) : new Color(.96f, .64f, .62f);

        string motionLine = string.IsNullOrEmpty(summary.MotionSummary) ? "" : $"\n물리 주행: {summary.MotionSummary}";
        navResCommonStats.text =
            $"목적지 도착: {(summary.Reached ? "성공" : "실패")}    |    이동 거리: {summary.Distance:F2}단위\n" +
            $"실제 이동 횟수: {summary.Moves}회    |    시연 시간: {summary.MovementSeconds:F2}초{motionLine}";

        if (summary.IsLearning)
        {
            navResDetailHeading.text = "AI 학습 요약";
            if (summary.LoadedModel)
            {
                navResDetailStats.text = "불러온 모델로 시연했습니다. (이번 실행의 학습 기록 없음)";
            }
            else
            {
                string epTxt = summary.EarlyStopped
                    ? $"조기 종료 · {summary.CompletedEpisodes} / {summary.TargetEpisodes}회 수렴" +
                      (string.IsNullOrEmpty(summary.EarlyStopReason) ? "" : $" ({summary.EarlyStopReason})")
                    : summary.TargetEpisodes > 0
                        ? $"{summary.CompletedEpisodes} / {summary.TargetEpisodes}회"
                        : $"{summary.CompletedEpisodes}회";
                string rateTxt = summary.HasSuccessRate ? $"{summary.RecentSuccessRate:F1}%" : "-";
                string trainTimeTxt = summary.TrainingSeconds.HasValue ? $"{summary.TrainingSeconds.Value:F2}초" : "-";
                navResDetailStats.text = summary.EarlyStopped
                    ? $"{epTxt}\n최근 성공률: {rateTxt}    |    누적 학습 시간: {trainTimeTxt}"
                    : $"완료 에피소드: {epTxt}    |    최근 성공률: {rateTxt}\n학습 시간: {trainTimeTxt}";
            }

            navResSaveBtn.gameObject.SetActive(true);
            UiKit.StyleButton(navResSaveBtn, false);
            UiKit.StyleButton(navResReplayBtn, false);
            if (summary.AlreadySaved)
            {
                navResNote.text = "길찾기 정책이 이미 파일로 저장되어 있습니다. (navigation-model.json)";
                navResNote.color = new Color(.56f, .90f, .73f);
                Caption(navResSaveBtn, "저장 완료");
                navResSaveBtn.interactable = false;
            }
            else if (summary.CanSave)
            {
                navResNote.text = "저장한 길찾기 정책은 '최종 장애물 달리기'의 사용자 AI 모드에서도 사용할 수 있습니다.";
                navResNote.color = muted;
                Caption(navResSaveBtn, "저장");
                navResSaveBtn.interactable = true;
            }
            else
            {
                navResNote.text = "저장 가능한 학습 정책이 아직 없습니다.";
                navResNote.color = muted;
                Caption(navResSaveBtn, "저장 불가");
                navResSaveBtn.interactable = false;
            }
        }
        else
        {
            navResDetailHeading.text = "경로 탐색 요약";
            string msTxt = summary.SearchMilliseconds.HasValue ? $"{summary.SearchMilliseconds.Value:F3} ms" : "-";
            string nodeTxt = summary.ExpandedNodes.HasValue ? $"{summary.ExpandedNodes.Value}개" : "-";
            navResDetailStats.text = $"경로 탐색 시간: {msTxt}    |    탐색 노드 수: {nodeTxt}";

            navResSaveBtn.gameObject.SetActive(false);
            UiKit.StyleButton(navResReplayBtn, false);
            navResNote.text = summary.Reached
                ? "가시성 그래프 탐색으로 계산된 경로 시연이 완료되었습니다."
                : "현재 맵 배치에서는 출발지에서 목적지까지 통과 가능한 경로가 없습니다.";
            navResNote.color = muted;
        }

        navResContinueBtn.gameObject.SetActive(summary.CanContinue);
        if (summary.CanContinue)
        {
            bool hasRemaining = summary.TargetEpisodes > 0 && summary.CompletedEpisodes < summary.TargetEpisodes;
            Caption(navResContinueBtn, hasRemaining
                ? $"이어서 더 학습 (남은 {summary.ContinueEpisodes}회)"
                : $"이어서 더 학습 (+{summary.ContinueEpisodes}회)");
            UiKit.StyleButton(navResContinueBtn, false, customBase: new Color(.19f, .28f, .42f, 1f));
        }

        navResReplayBtn.interactable = true;
        UiKit.StyleButton(navResNextBtn, true);
        SyncLayerOrder();
        OpenCard(navigationResultModal);
    }

    public void HideNavigationResultModal()
    {
        if (navigationResultModal != null) navigationResultModal.gameObject.SetActive(false);
    }

    public void OpenCharacterSettingsModal()
    {
        tooltip?.Hide();
        characterSelectOverlayMode = true;
        characterSelectLocked = false;
        if (charSelectBackdrop != null) charSelectBackdrop.color = new Color(.03f, .035f, .045f, .82f);
        if (charSelectBackBtn != null) Caption(charSelectBackBtn, "닫기");
        SyncLayerOrder();
        previewStudio?.SetActive(true);
        OpenCard(characterSelect);
    }

    public void CloseCharacterSelectOverlay()
    {
        characterSelectOverlayMode = false;
        characterSelectLocked = false;
        if (characterSelect != null) characterSelect.gameObject.SetActive(false);
        previewStudio?.SetActive(false);
        SyncLayerOrder();
    }

    public void RefreshCharacterBadge(CharacterKind kind)
    {
        if (menuCharacterBadge != null)
            menuCharacterBadge.text = $"현재 캐릭터: {(kind == CharacterKind.Human ? "사람 (휴머노이드)" : "테크뇽 (SD 드래곤)")}";
        if (hudSettingsBtn != null)
            Caption(hudSettingsBtn, kind == CharacterKind.Human ? "캐릭터: 사람" : "캐릭터: 테크뇽");
    }

    public void Confirm(string message, string accept, string cancel, Action action)
    {
        tooltip?.Hide();
        modalMessage.text = message;
        modalAcceptText.text = accept;
        modalCancelText.text = cancel;
        modalAccept = action;
        modalSecondary = null;
        modalTwoButtons.gameObject.SetActive(true);
        modalThreeButtons.gameObject.SetActive(false);
        SyncLayerOrder();
        OpenCard(modal);
    }

    public void ConfirmThree(string message, string primary, string secondary, string cancel,
        Action onPrimary, Action onSecondary)
    {
        tooltip?.Hide();
        modalMessage.text = message;
        modalThreePrimaryText.text = primary;
        modalThreeSecondaryText.text = secondary;
        modalThreeCancelText.text = cancel;
        modalAccept = onPrimary;
        modalSecondary = onSecondary;
        modalTwoButtons.gameObject.SetActive(false);
        modalThreeButtons.gameObject.SetActive(true);
        SyncLayerOrder();
        OpenCard(modal);
    }

    static void Caption(Button control, string title) => control.GetComponentInChildren<Text>().text = title;

    RectTransform NavigationButtons(RectTransform parent, SimulationApp app)
    {
        var row = Row(parent, 6);
        MakeButton(row, "학습 선택", app.OpenMenu, false, 30);
        MakeButton(row, "시작 화면", app.OpenHome, false, 30);
        return row;
    }

    void SelectScreen(RectTransform active, bool showCamera)
    {
        tooltip?.Hide();
        HideCourseResultModal();
        HideTrainingResultModal();
        HideNavigationResultModal();
        if (nameInputModal != null) nameInputModal.gameObject.SetActive(false);
        if (modelListModal != null) modelListModal.gameObject.SetActive(false);
        characterSelectOverlayMode = false;
        characterSelectLocked = false;
        bool showCharSelect = active == characterSelect;
        if (showCharSelect)
        {
            if (charSelectBackdrop != null) charSelectBackdrop.color = UiKit.Backdrop;
            if (charSelectBackBtn != null) Caption(charSelectBackBtn, "시작 화면");
        }
        home.gameObject.SetActive(active == home);
        characterSelect.gameObject.SetActive(showCharSelect);
        previewStudio?.SetActive(showCharSelect);
        menu.gameObject.SetActive(active == menu);
        settings.gameObject.SetActive(active == settings);
        run.gameObject.SetActive(active == run);
        motorPanel.gameObject.SetActive(active == motorPanel);
        cameraToolbar.gameObject.SetActive(showCamera);
        if (!showCamera) UpdateTrainingHud(false, "", "", 0f);

        bool allowTrophy = active != home && !showCharSelect;
        if (trophyButton != null)
            trophyButton.gameObject.SetActive(allowTrophy);
        if (fullscreenButton != null)
            fullscreenButton.gameObject.SetActive(true);
        PositionTopRightButtons();
        RefreshFullscreenButtonVisual();
        if (!allowTrophy && leaderboardWindow != null)
        {
            leaderboardOpen = false;
            leaderboardWindow.gameObject.SetActive(false);
        }

        bool hasSide = active == settings || active == run || active == motorPanel;
        activeSidePanel = hasSide ? active : null;
        SetPanelCollapsed(false);
        RefreshSelectedModelLabels();
        SyncLayerOrder();
    }

    public void ShowHubScreen(int hubIndex)
    {
        RectTransform target = hubIndex == 0 ? home : hubIndex == 1 ? characterSelect : menu;
        SelectScreen(target, false);
        RefreshCharacterBadge(app.CurrentCharacter);
        OpenCard(target);
    }

    public void ShowMotor(MotorTask kind, bool course)
    {
        isMotorCourse = course;
        motorTitle.text = course ? "최종 장애물 달리기" : kind == MotorTask.Walk ? "걷기 학습" : "점프 학습";
        SelectScreen(motorPanel, true);

        // 걷기 학습 / 점프 학습 / 최종 장애물 달리기 섹션을 매 전환 시 명시적으로 분리한다.
        courseTabs[0].transform.parent.gameObject.SetActive(course);
        motorPractice.gameObject.SetActive(!course);
        motorWalkGoal.gameObject.SetActive(!course && kind == MotorTask.Walk);
        motorJumpSettings.gameObject.SetActive(!course && kind == MotorTask.Jump);
        motorCourse.gameObject.SetActive(false);
        motorCourseEditor.gameObject.SetActive(false);

        if (course) SelectCourseTab(false);
        else EditingCourseMap = false;

        PickingWalkingGoal = false;
        Caption(pickGoal, "맵에서 걷기 목적지 선택");
        if (!course && (previousMotorTask != kind || previousMotorChar != app.CurrentCharacter))
        {
            previousMotorTask = kind;
            previousMotorChar = app.CurrentCharacter;
            motorRandomExpanded = false;
            if (motorRandomPreviewBox != null) motorRandomPreviewBox.gameObject.SetActive(false);
            if (motorRandomToggleBtn != null) Caption(motorRandomToggleBtn, "설정된 무작위 초기값 보기");
            RegenerateMotorRandomParameters(notifyStatus: false);
            ApplyMotorSettings(MotorSettings.Recommended(kind, app.CurrentCharacter));
        }

        UpdateMotorTrainingProgress(false, 0, 0, 0, 10, false, false, "");
        MotorControls(false, false);
        RefreshSelectedModelLabels();
        RebuildLayout(motorScrollContent);
        if (motorScrollRect != null) motorScrollRect.verticalNormalizedPosition = 1f;
    }

    void SelectCourseTab(bool editMap)
    {
        tooltip?.Hide();
        EditingCourseMap = editMap;
        motorCourse.gameObject.SetActive(isMotorCourse && !editMap);
        motorCourseEditor.gameObject.SetActive(isMotorCourse && editMap);
        Paint(courseTabs, editMap ? 1 : 0);
        if (editMap && isMotorCourse)
            MotorStatus(MotorSimulation.CourseEditAiWarning, "");
        RebuildLayout(motorScrollContent);
        if (motorScrollRect != null) motorScrollRect.verticalNormalizedPosition = 1f;
    }

    public void MotorControls(bool busy, bool paused)
    {
        motorBusy = busy;
        motorStart.gameObject.SetActive(!isMotorCourse);
        motorDemo.gameObject.SetActive(!isMotorCourse);
        motorCourseStart.gameObject.SetActive(isMotorCourse);
        motorStart.interactable = motorDemo.interactable = motorCourseStart.interactable = !busy;
        motorPause.interactable = motorStop.interactable = busy;
        foreach (var item in motorReturnButtons)
        {
            var txt = item.GetComponentInChildren<Text>()?.text;
            if (txt == "학습 선택" || txt == "시작 화면") item.interactable = !busy;
            else item.interactable = true;
        }
        foreach (var tab in courseTabs) tab.interactable = !busy;
        foreach (var option in motorPlaybackOptions) option.interactable = !busy;
        if (motorEarlyStopOptions != null)
            foreach (var option in motorEarlyStopOptions) option.interactable = !busy;
        Caption(motorPause, paused ? "재개" : "일시정지");
    }

    public void MotorStatus(string status, string metrics = "")
    {
        motorStatus.text = string.IsNullOrEmpty(status) ? "" : status.Replace('\n', ' ');
    }

    void UpdateMotorSpeed() => motorSpeedText.text = $"화면 재생 속도  {MotorSpeed:F2}배 (물리 간격 0.01초)";
    public void SetMotorSpeed(float value) => motorSpeed.value = value;

    public void SetMotorPlayback(bool showAll)
    {
        MotorFullPlayback = showAll;
        Paint(motorPlaybackOptions, showAll ? 1 : 0);
    }

    public void SetMotorEarlyStopping(bool enabled)
    {
        MotorEarlyStopping = enabled;
        if (motorEarlyStopOptions != null) Paint(motorEarlyStopOptions, enabled ? 0 : 1);
    }

    public bool TryReadMotorEpisodes(out int episodes)
    {
        episodes = ReadInt("motorEpisodes");
        return episodes >= 0 && episodes <= 100000;
    }

    public Vector2 WalkTarget => new Vector2(ReadFloat("walkX"), ReadFloat("walkZ"));

    public void SetWalkTarget(Vector2 point)
    {
        Set("walkX", point.x);
        Set("walkZ", point.y);
        PickingWalkingGoal = false;
        Caption(pickGoal, "맵에서 걷기 목적지 선택");
    }

    public void SetCourseDimensions(int width, int depth)
    {
        Set("courseWidth", width);
        Set("courseDepth", depth);
    }

    public void CourseTools(MapTool tool, ObstacleKind kind, float? selectedScale)
    {
        Paint(courseTools, (int)tool);
        Paint(courseKinds, (int)kind);
        if (selectedScale.HasValue) Set("courseScale", selectedScale.Value);
    }

    public bool TryCourseDimensions(out int width, out int depth)
    {
        width = ReadInt("courseWidth");
        depth = ReadInt("courseDepth");
        if (width >= ContinuousMap.MinSize && width <= ContinuousMap.MaxSize &&
            depth >= ContinuousMap.MinSize && depth <= ContinuousMap.MaxSize) return true;
        MotorStatus($"코스 맵 크기는 {ContinuousMap.MinSize}~{ContinuousMap.MaxSize} 사이의 정수를 입력하세요.", "");
        return false;
    }

    public bool TryCourseScale(out float scale)
    {
        scale = ReadFloat("courseScale");
        if (Range(scale, .5f, 2f)) return true;
        MotorStatus("장애물 배율에는 0.5~2 사이의 숫자를 입력하세요.", "");
        return false;
    }

    void Set(string key, float value) => inputs[key].text = value.ToString("G6", Format);
    void Set(string key, int value) => inputs[key].text = value.ToString(Format);
    float ReadFloat(string key) => float.TryParse(Value(key), NumberStyles.Float, Format, out float value) ? value : float.NaN;
    int ReadInt(string key) => int.TryParse(Value(key), NumberStyles.Integer, Format, out int value) ? value : int.MinValue;

    void OnClickMotorInitialization(int index)
    {
        if (index == 0)
            RegenerateMotorRandomParameters(notifyStatus: true);
        SetMotorInitialization(index);
    }

    void SetMotorInitialization(int index)
    {
        manualMotor = index == 1;
        if (motorRandomGroup != null) motorRandomGroup.gameObject.SetActive(!manualMotor);
        motorManual.gameObject.SetActive(manualMotor);
        Paint(motorInitialization, index);
        if (motorScrollContent != null) RebuildLayout(motorScrollContent);
    }

    public float[] GetMotorRandomParametersCopy()
    {
        if (motorRandomParameters == null || motorRandomParameters.Length != MotorPolicy.Parameters)
            RegenerateMotorRandomParameters(notifyStatus: false);
        return (float[])motorRandomParameters.Clone();
    }

    void RegenerateMotorRandomParameters(bool notifyStatus)
    {
        SetMotorRandomParameters(MotorPolicy.CreateRandomParameters());
        if (notifyStatus && motorStatus != null)
            MotorStatus($"새로운 무작위 신경망 초기값을 생성했습니다. (#{motorRandomGeneration})", "");
    }

    void SetMotorRandomParameters(float[] values)
    {
        motorRandomParameters = values;
        motorRandomGeneration++;
        RefreshMotorRandomPreview();
    }

    void RefreshMotorRandomPreview()
    {
        if (motorRandomParameters == null || motorRandomHeader == null) return;
        motorRandomHeader.text = $"생성된 무작위 초기값 ({MotorPolicy.Parameters}개 · #{motorRandomGeneration})";
        motorRandomInHid.text = MotorPolicy.FormatSection(motorRandomParameters, 0, MotorPolicy.HiddenBias);
        motorRandomHidBias.text = MotorPolicy.FormatSection(motorRandomParameters, MotorPolicy.HiddenBias, MotorPolicy.Hidden);
        motorRandomHidOut.text = MotorPolicy.FormatSection(motorRandomParameters, MotorPolicy.OutputWeights, MotorPolicy.Hidden * MotorPolicy.Outputs);
        motorRandomOutBias.text = MotorPolicy.FormatSection(motorRandomParameters, MotorPolicy.OutputBias, MotorPolicy.Outputs);
        if (motorRandomExpanded && motorRandomPreviewBox.gameObject.activeInHierarchy)
            RebuildPreviewScroll(motorRandomPreviewBox);
    }

    void ToggleMotorRandomPreview()
    {
        motorRandomExpanded = !motorRandomExpanded;
        motorRandomPreviewBox.gameObject.SetActive(motorRandomExpanded);
        Caption(motorRandomToggleBtn, motorRandomExpanded ? "무작위 초기값 접기" : "설정된 무작위 초기값 보기");
        if (motorRandomExpanded) RebuildPreviewScroll(motorRandomPreviewBox);
        if (motorScrollContent != null) RebuildLayout(motorScrollContent);
    }

    public void ApplyMotorSettings(MotorSettings settings)
    {
        Set("motorEpisodes", settings.episodes);
        Set("motorSteps", settings.steps);
        Set("motorRate", settings.rate);
        Set("motorSpeed", settings.speed);
        Set("motorProgress", settings.progress);
        Set("motorBalance", settings.balance);
        Set("motorFall", settings.fall);
        Set("motorEffort", settings.effort);
        Set("motorHeight", settings.height);
        Set("motorLanding", settings.landing);
        if (settings.manual)
        {
            motorParameters.text = settings.initial == null ? "" : MotorPolicy.FormatFlat(settings.initial);
            SetMotorInitialization(1);
        }
        else
        {
            if (DataFiles.ValidNumbers(settings.initial, MotorPolicy.Parameters, 10))
                SetMotorRandomParameters((float[])settings.initial.Clone());
            else if (motorRandomParameters == null)
                RegenerateMotorRandomParameters(notifyStatus: false);
            motorParameters.text = "";
            SetMotorInitialization(0);
        }
        SetMotorSpeed(settings.speed);
        SetMotorEarlyStopping(settings.earlyStopping);
    }

    public bool TryMotorDemoSteps(out int steps)
    {
        steps = ReadInt("motorSteps");
        if (steps >= 40 && steps <= 2400) return true;
        MotorStatus("시연에 사용할 물리 틱에는 40~2400 사이의 정수를 입력하세요.", "");
        return false;
    }

    public bool TryMotorSettings(MotorTask task, out MotorSettings values)
    {
        values = new MotorSettings
        {
            episodes = ReadInt("motorEpisodes"), steps = ReadInt("motorSteps"), rate = ReadFloat("motorRate"),
            speed = ReadFloat("motorSpeed"), progress = ReadFloat("motorProgress"), balance = ReadFloat("motorBalance"),
            fall = ReadFloat("motorFall"), effort = ReadFloat("motorEffort"), height = ReadFloat("motorHeight"),
            landing = ReadFloat("motorLanding"), manual = manualMotor, earlyStopping = MotorEarlyStopping
        };
        if (!ValidMotorSettings(values, false))
        {
            MotorStatus("정수: 에피소드 0~100000, 틱 40~2400. 학습률 0.001~1, 배속 0.25~8, 보상 0~100, 감점 -100~0입니다.", "");
            return false;
        }
        if (!manualMotor)
        {
            values.initial = GetMotorRandomParametersCopy();
            return true;
        }

        string[] parts = motorParameters.text.Split(new[] { ',', ';', ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != MotorPolicy.Parameters)
        {
            MotorStatus($"초기값은 {MotorPolicy.Parameters}개입니다. 현재 {parts.Length}개를 입력했습니다.", "");
            return false;
        }
        values.initial = new float[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            if (float.TryParse(parts[i], NumberStyles.Float, Format, out float value) && Range(value, -10, 10))
            {
                values.initial[i] = value;
                continue;
            }
            MotorStatus($"초기값 {i + 1}번째에 -10~10 사이 숫자를 입력하세요.", "");
            return false;
        }
        return true;
    }

    static bool Range(float value, float min, float max) => DataFiles.Finite(value) && value >= min && value <= max;

    public static bool ValidMotorSettings(MotorSettings value, bool validateInitial = true) => value != null &&
        value.episodes >= 0 && value.episodes <= 100000 && value.steps >= 40 && value.steps <= 2400 &&
        Range(value.rate, .001f, 1) && Range(value.speed, .25f, 8) &&
        Range(value.progress, 0, 100) && Range(value.balance, 0, 100) &&
        Range(value.height, 0, 100) && Range(value.landing, 0, 100) &&
        Range(value.fall, -100, 0) && Range(value.effort, -100, 0) &&
        (!validateInitial || !value.manual || DataFiles.ValidNumbers(value.initial, MotorPolicy.Parameters, 10));

    [Serializable]
    public sealed class NavigationPreferences
    {
        public int version = 1;
        public bool usesLearning, manual, showAllEpisodes, disableEarlyStopping;
        public LearningMethod learning;
        public SearchMethod search;
        public int drive;
        public string[] values;
        public string parameters;
    }

    static readonly string[] NavigationFields =
        { "goal", "collision", "move", "episodes", "steps", "rate", "epsilon", "minimum", "decay", "speed" };
    Button[] navigationDrive;
    Button navRecommendBtn;

    void BuildNavigationSettingsActions(RectTransform panel, SimulationApp app)
    {
        var files = Row(panel, 6);
        MakeButton(files, "설정 저장", app.SaveNavigationSettings);
        MakeButton(files, "설정 불러오기", app.LoadNavigationSettings);
        navRecommendBtn = MakeButton(panel, "추천값 불러오기", () =>
        {
            string msg = Learning == LearningMethod.QLearning
                ? $"{LearningNames[(int)Learning]} 전용 추천 설정값을 적용하시겠습니까?\n현재 입력한 설정값은 추천값으로 변경됩니다."
                : $"{LearningNames[(int)Learning]} 전용 추천 설정값을 적용하시겠습니까?\n현재 입력한 설정값은 추천값으로 변경되며, 추천 신경망 초기값이 '직접 입력' 칸에 자동 채워집니다.";
            Confirm(msg, "적용", "취소", ApplyNavigationRecommendations);
        });
    }

    void BuildNavigationFeatures(RectTransform panel, SimulationApp app)
    {
        LabelWithHelpRow(panel, "경로 실행 방식", 13, 20, muted,
            "경로만 미리보기는 계산된 선을 빠르게 확인하고, 관절 걷기 옵션은 실제 물리 관절 캐릭터가 해당 경로를 직접 걸어서 추종합니다.");
        navigationDrive = Choices(panel, new[] { "경로만 미리보기", "추천 동작으로 걷기", "학습한 AI로 걷기" }, index =>
        {
            NavigationDrive = index;
            Paint(navigationDrive, index);
        }, segmented: true);
        Paint(navigationDrive, 0);
    }

    void ApplyNavigationRecommendations()
    {
        var rec = LearningSettings.Recommended(Learning);
        navPresets[(int)Learning] = rec;
        LoadNavPreset(rec);
        Set("speed", 3f);
        if (Learning != LearningMethod.QLearning)
        {
            Parameters.text = QNetwork.FormatFlat(QNetwork.CreateRecommendedParameters(Learning));
            Manual = true;
            SettingsStatus($"{LearningNames[(int)Learning]} 추천 설정값과 추천 초기값을 '직접 입력'에 적용했습니다.");
        }
        else
        {
            Parameters.text = "";
            Manual = false;
            SettingsStatus($"{LearningNames[(int)Learning]} 전용 추천 설정값을 적용했습니다.");
        }
        trainingSlider.value = 72f;
        RefreshSettings();
    }

    public NavigationPreferences CaptureNavigationSettings() => new NavigationPreferences
    {
        usesLearning = UsesLearning, manual = Manual, showAllEpisodes = NavigationFullPlayback,
        disableEarlyStopping = !NavigationEarlyStopping,
        learning = Learning, search = Search, drive = NavigationDrive,
        values = NavigationFields.Select(Value).ToArray(), parameters = Parameters.text
    };

    public void UseLearningMethod(LearningMethod method)
    {
        if (Learning != method)
        {
            SaveCurrentNavPreset();
            Learning = method;
            LoadNavPreset(navPresets[(int)method]);
        }
        UsesLearning = true;
        RefreshSettings();
    }

    public bool RestoreNavigationSettings(NavigationPreferences data)
    {
        if (data == null || data.version != 1 || data.values == null || data.values.Length != NavigationFields.Length ||
            data.values.Any(value => value == null || value.Length > 24) || data.drive < 0 || data.drive > 2 ||
            !Enum.IsDefined(typeof(LearningMethod), data.learning) || !Enum.IsDefined(typeof(SearchMethod), data.search) ||
            (data.parameters != null && data.parameters.Length > 24000)) return false;
        UsesLearning = data.usesLearning;
        Manual = data.manual;
        Learning = data.learning;
        Search = data.search;
        NavigationDrive = data.drive;
        SetNavigationPlayback(data.showAllEpisodes);
        SetNavigationEarlyStopping(!data.disableEarlyStopping);
        for (int i = 0; i < NavigationFields.Length; i++) inputs[NavigationFields[i]].text = data.values[i];
        SaveCurrentNavPreset();
        Parameters.text = data.parameters ?? "";
        Paint(navigationDrive, NavigationDrive);
        RefreshSettings();
        return true;
    }
}
