using System;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class SimulationView
{
    static readonly CultureInfo Format = CultureInfo.InvariantCulture;
    RectTransform menu, motorPanel, motorPractice, motorCourse, motorManual, motorJumpSettings, motorWalkGoal, modal;
    Button[] motorReturnButtons, motorInitialization;
    Button motorStart, motorDemo, motorCourseStart, motorPause, motorStop, pickGoal;
    Button[] motorSources, walkSources, jumpSources, navSources, courseMethods;
    Text motorTitle, motorStatus, motorMetrics, motorSpeedText, modalMessage, modalAcceptText, modalCancelText;
    Slider motorSpeed;
    InputField motorParameters;
    Action modalAccept;
    MotorTask? previousMotorTask;
    bool manualMotor, isMotorCourse;
    public bool ModalOpen => modal.gameObject.activeSelf;
    public bool PickingWalkingGoal { get; private set; }
    public MotorSource MotorDemoSource { get; private set; }
    public MotorSource CourseWalkSource { get; private set; }
    public MotorSource CourseJumpSource { get; private set; }
    public bool CourseLearnedNav { get; private set; }
    public SearchMethod CourseSearch { get; private set; } = SearchMethod.AStar;
    public float MotorSpeed => motorSpeed.value;
    public int NavigationDrive { get; private set; }

    void BuildHub(RectTransform root, SimulationApp app, MotorSimulation motor)
    {
        menu = Box(root, "Feature selection", new Color(.05f, .09f, .14f));
        Fill(menu);
        var card = Box(menu, "Feature card", surface);
        Center(card, new Vector2(560, 360));
        Vertical(card, 12, 26);
        Label(card, "어떤 기능을 실행할까요?", 34, 50).alignment = TextAnchor.MiddleCenter;
        MakeButton(card, "걷기 학습", () => app.OpenMotor(MotorTask.Walk), true, 44);
        MakeButton(card, "길찾기 학습 및 알고리즘", app.OpenNavigation, true, 44);
        MakeButton(card, "점프 학습", () => app.OpenMotor(MotorTask.Jump), true, 44);
        MakeButton(card, "최종 장애물 달리기", () => app.OpenMotor(MotorTask.Walk, true), true, 44);
        MakeButton(card, "시작 화면", app.OpenHome);
        menu.gameObject.SetActive(false);

        motorPanel = Side(root, "Physics lab");
        var top = Region(motorPanel, "Physics header", 1, 1, 14, -174, -14, -12);
        Vertical(top, 5);
        motorTitle = Label(top, "", 28, 36);
        motorReturnButtons = NavigationButtons(top, app).GetComponentsInChildren<Button>();
        var line = Row(top);
        motorPause = MakeButton(line, "일시정지", motor.TogglePause);
        motorStop = MakeButton(line, "중지", motor.Stop);
        motorSpeedText = Label(top, "", 15, 20, muted);
        motorSpeed = MakeSlider(top, .25f, 8f, 4f);
        motorSpeed.onValueChanged.AddListener(_ => UpdateMotorSpeed());
        UpdateMotorSpeed();

        var content = Scroll(motorPanel, "Physics form", 228, 176);
        motorPractice = Group(content, "Practice settings");
        motorWalkGoal = Group(motorPractice, "Walk goal");
        var goalRow = Row(motorWalkGoal);
        Field(Group(goalRow, "Goal X"), "walkX", "목적지 X", "5");
        Field(Group(goalRow, "Goal Z"), "walkZ", "목적지 Z", "8");
        pickGoal = MakeButton(motorWalkGoal, "맵에서 걷기 목적지 선택", () =>
        {
            PickingWalkingGoal = !PickingWalkingGoal;
            Caption(pickGoal, PickingWalkingGoal ? "목적지 선택 취소" : "맵에서 걷기 목적지 선택");
        });
        Label(motorPractice, "Unity 물리 학습 설정", 18, 29);
        var counts = Row(motorPractice);
        Field(Group(counts, "Limit"), "motorEpisodes", "에피소드 (0 = 계속)", "40");
        Field(Group(counts, "Steps"), "motorSteps", "에피소드당 물리 틱", "700");
        var rates = Row(motorPractice);
        Field(Group(rates, "Rate"), "motorRate", "학습률 (0.001~1)", "0.08");
        Field(Group(rates, "Speed"), "motorSpeed", "기본 학습 배속 (0.25~8)", "4");
        var positive = Row(motorPractice);
        Field(Group(positive, "Progress"), "motorProgress", "거리 보상", "6");
        Field(Group(positive, "Balance"), "motorBalance", "균형 유지 보상", "0.45");
        var negative = Row(motorPractice);
        Field(Group(negative, "Falls"), "motorFall", "넘어짐 감점", "-8");
        Field(Group(negative, "Effort"), "motorEffort", "관절 움직임 감점", "-0.17");
        motorJumpSettings = Row(motorPractice);
        Field(Group(motorJumpSettings, "Height"), "motorHeight", "높이 증가 보상", "4");
        Field(Group(motorJumpSettings, "Landing"), "motorLanding", "구간 통과·착지 보상", "8");

        Label(motorPractice, "신경망 초기값", 18, 28);
        motorInitialization = Choices(motorPractice, new[] { "무작위", "직접 입력" }, SetMotorInitialization);
        motorManual = Group(motorPractice, "Motor initial parameters");
        Label(motorManual, $"{MotorPolicy.Parameters}개 · 쉼표 또는 공백 · 각 값 -10~10\n입력 가중치 → 은닉 편향 → 출력 가중치 → 출력 편향", 14, 52, muted);
        motorParameters = Input(motorManual, "", "소수점은 . 을 사용하세요.", 100, true);
        var storage = Row(motorPractice);
        MakeButton(storage, "설정 저장", motor.SaveSettings);
        MakeButton(storage, "설정 불러오기", motor.LoadSettings);
        Label(motorPractice, "시연에서 사용할 제어기", 18, 30);
        motorSources = Choices(motorPractice, new[] { "준비 제어기", "학습 정책" }, index =>
        {
            MotorDemoSource = (MotorSource)index;
            Paint(motorSources, index);
        });
        Paint(motorSources, 0);
        Label(motorPractice, "준비 제어기는 미리 학습된 AI 모델이 아닌 수동 관절 동작입니다. 추천 설정값만으로 학습이 완료되지 않으며, 학습 성공은 보장되지 않고 배속은 기기 성능에 따라 낮아질 수 있습니다.", 14, 86, muted);
        MakeButton(motorPractice, "추천값 불러오기", () =>
        {
            MotorTask kind = previousMotorTask.Value;
            Confirm("추천 설정값을 현재 설정에 적용하시겠습니까?\n현재 입력한 설정값은 추천값으로 변경됩니다. 직접 입력한 초기값은 지우고 무작위로 초기화합니다.",
                "적용", "취소", () =>
                {
                    ApplyMotorSettings(MotorSettings.Recommended(kind));
                    MotorStatus("추천 설정값을 적용했습니다. 추천값만으로 학습이 완료된 것은 아니며, 값을 수정한 뒤 학습을 시작할 수 있습니다.", "");
                });
        });

        motorCourse = Group(content, "Course settings");
        Label(motorCourse, "걷기 제어기", 18, 30);
        walkSources = Choices(motorCourse, new[] { "준비 제어기", "학습 정책" }, index =>
        {
            CourseWalkSource = (MotorSource)index;
            Paint(walkSources, index);
        });
        Label(motorCourse, "점프 제어기", 18, 30);
        jumpSources = Choices(motorCourse, new[] { "준비 제어기", "학습 정책" }, index =>
        {
            CourseJumpSource = (MotorSource)index;
            Paint(jumpSources, index);
        });
        Label(motorCourse, "길찾기 결과", 18, 30);
        navSources = Choices(motorCourse, new[] { "일반 탐색", "학습 정책" }, index =>
        {
            CourseLearnedNav = index == 1;
            Paint(navSources, index);
            courseMethods[0].transform.parent.gameObject.SetActive(index == 0);
        });
        courseMethods = Choices(motorCourse, SearchNames, index =>
        {
            CourseSearch = (SearchMethod)index;
            Paint(courseMethods, index);
        });
        Paint(walkSources, 0);
        Paint(jumpSources, 0);
        Paint(navSources, 0);
        Paint(courseMethods, (int)CourseSearch);
        Label(motorCourse, "분홍 경로의 방향을 걷기 제어기에 전달합니다. 주황색 낮은 장애물에서 점프로 전환합니다.", 15, 56, muted);
        Label(motorCourse, "학습 정책을 고르면 이번 세션 또는 저장 파일의 결과를 사용합니다. 준비 제어기도 장애물을 넘는 데 실패할 수 있습니다.", 15, 65, muted);

        var bottom = Region(motorPanel, "Physics results", 0, 0, 14, 8, -14, 224);
        Vertical(bottom, 5);
        var actions = Row(bottom);
        motorStart = MakeButton(actions, "학습 시작", motor.StartTraining, true, 39);
        motorDemo = MakeButton(actions, "시연 실행", motor.Demonstrate, false, 39);
        motorCourseStart = MakeButton(actions, "최종 달리기 실행", motor.StartCourse, true, 39);
        motorStatus = Label(bottom, "", 16, 54);
        motorMetrics = Label(bottom, "", 15, 116, muted);
        motorPanel.gameObject.SetActive(false);
    }

    void BuildConfirmation(RectTransform root)
    {
        modal = Box(root, "Confirmation overlay", new Color(0, 0, 0, .72f));
        Fill(modal);
        var card = Box(modal, "Confirmation", surface);
        Center(card, new Vector2(530, 207));
        Vertical(card, 12, 24);
        modalMessage = Label(card, "", 18, 100);
        var buttons = Row(card);
        modalAcceptText = MakeButton(buttons, "적용", () =>
        {
            var action = modalAccept;
            modalAccept = null;
            modal.gameObject.SetActive(false);
            action?.Invoke();
        }, true, 44).GetComponentInChildren<Text>();
        modalCancelText = MakeButton(buttons, "취소", () =>
        {
            modalAccept = null;
            modal.gameObject.SetActive(false);
        }, false, 44).GetComponentInChildren<Text>();
        modal.gameObject.SetActive(false);
    }

    public void Confirm(string message, string accept, string cancel, Action action)
    {
        modalMessage.text = message;
        modalAcceptText.text = accept;
        modalCancelText.text = cancel;
        modalAccept = action;
        modal.transform.SetAsLastSibling();
        modal.gameObject.SetActive(true);
    }

    static void Center(RectTransform item, Vector2 size)
    {
        item.anchorMin = item.anchorMax = new Vector2(.5f, .5f);
        item.sizeDelta = size;
        item.anchoredPosition = Vector2.zero;
    }

    static void Caption(Button control, string title) => control.GetComponentInChildren<Text>().text = title;

    RectTransform NavigationButtons(RectTransform parent, SimulationApp app)
    {
        var row = Row(parent);
        MakeButton(row, "기능 선택", app.OpenMenu, false, 30);
        MakeButton(row, "시작 화면", app.OpenHome, false, 30);
        return row;
    }

    void SelectScreen(RectTransform active, bool showCamera)
    {
        home.gameObject.SetActive(active == home);
        menu.gameObject.SetActive(active == menu);
        settings.gameObject.SetActive(active == settings);
        run.gameObject.SetActive(active == run);
        motorPanel.gameObject.SetActive(active == motorPanel);
        cameraToolbar.gameObject.SetActive(showCamera);
    }

    public void ShowMenuScreen(bool start) => SelectScreen(start ? home : menu, false);

    public void ShowMotor(MotorTask kind, bool course)
    {
        isMotorCourse = course;
        motorTitle.text = course ? "최종 장애물 달리기" : kind == MotorTask.Walk ? "걷기 학습" : "점프 학습";
        SelectScreen(motorPanel, true);
        motorPractice.gameObject.SetActive(!course);
        motorCourse.gameObject.SetActive(course);
        motorWalkGoal.gameObject.SetActive(!course && kind == MotorTask.Walk);
        motorJumpSettings.gameObject.SetActive(!course && kind == MotorTask.Jump);
        PickingWalkingGoal = false;
        Caption(pickGoal, "맵에서 걷기 목적지 선택");
        if (!course && previousMotorTask != kind)
        {
            previousMotorTask = kind;
            ApplyMotorSettings(MotorSettings.Recommended(kind));
        }
        MotorControls(false, false);
    }

    public void MotorControls(bool busy, bool paused)
    {
        motorStart.gameObject.SetActive(!isMotorCourse);
        motorDemo.gameObject.SetActive(!isMotorCourse);
        motorCourseStart.gameObject.SetActive(isMotorCourse);
        motorStart.interactable = motorDemo.interactable = motorCourseStart.interactable = !busy;
        motorPause.interactable = motorStop.interactable = busy;
        foreach (var item in motorReturnButtons) item.interactable = !busy;
        Caption(motorPause, paused ? "재개" : "일시정지");
    }

    public void MotorStatus(string status, string metrics)
    {
        motorStatus.text = status;
        motorMetrics.text = metrics;
    }

    void UpdateMotorSpeed() => motorSpeedText.text = $"실행 속도 {MotorSpeed:F2}배  ·  물리 간격 0.01초";
    public void SetMotorSpeed(float value) => motorSpeed.value = value;

    public Vector2 WalkTarget => new Vector2(ReadFloat("walkX"), ReadFloat("walkZ"));

    public void SetWalkTarget(Vector2 point)
    {
        Set("walkX", point.x);
        Set("walkZ", point.y);
        PickingWalkingGoal = false;
        Caption(pickGoal, "맵에서 걷기 목적지 선택");
    }

    void Set(string key, float value) => inputs[key].text = value.ToString("G6", Format);
    void Set(string key, int value) => inputs[key].text = value.ToString(Format);
    float ReadFloat(string key) => float.TryParse(Value(key), NumberStyles.Float, Format, out float value) ? value : float.NaN;
    int ReadInt(string key) => int.TryParse(Value(key), NumberStyles.Integer, Format, out int value) ? value : int.MinValue;

    void SetMotorInitialization(int index)
    {
        manualMotor = index == 1;
        motorManual.gameObject.SetActive(manualMotor);
        Paint(motorInitialization, index);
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
        motorParameters.text = settings.initial == null ? "" : string.Join(", ", settings.initial.Select(p => p.ToString("R", Format)));
        SetMotorInitialization(settings.manual ? 1 : 0);
        SetMotorSpeed(settings.speed);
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
            landing = ReadFloat("motorLanding"), manual = manualMotor
        };
        if (!ValidMotorSettings(values, false))
        {
            MotorStatus("정수: 에피소드 0~100000, 틱 40~2400. 학습률 0.001~1, 배속 0.25~8, 보상 0~100, 감점 -100~0입니다.", "");
            return false;
        }
        if (!manualMotor) return true;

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
        public bool usesLearning, manual;
        public LearningMethod learning;
        public SearchMethod search;
        public int drive;
        public string[] values;
        public string parameters;
    }

    static readonly string[] NavigationFields =
        { "goal", "collision", "move", "episodes", "steps", "rate", "epsilon", "minimum", "decay", "speed" };
    Button[] navigationDrive;

    void BuildNavigationFeatures(RectTransform panel, SimulationApp app)
    {
        Label(panel, "경로 실행 방식", 17, 27);
        navigationDrive = Choices(panel, new[] { "경로 미리보기", "준비 관절 걷기", "학습 관절 걷기" }, index =>
        {
            NavigationDrive = index;
            Paint(navigationDrive, index);
        });
        Paint(navigationDrive, 0);
        var files = Row(panel);
        MakeButton(files, "설정 저장", app.SaveNavigationSettings);
        MakeButton(files, "설정 불러오기", app.LoadNavigationSettings);
        Label(panel, "추천 설정값은 참고용 기본값이며, 적용만으로 학습이 완료되지는 않습니다.", 14, 38, muted);
        MakeButton(panel, "추천값 불러오기", () =>
            Confirm("추천 설정값을 현재 설정에 적용하시겠습니까?\n현재 입력한 설정값은 추천값으로 변경됩니다. 신경망 직접 입력값은 지우고 무작위로 초기화합니다.",
                "적용", "취소", ApplyNavigationRecommendations));
    }

    void ApplyNavigationRecommendations()
    {
        Set("goal", 10f); Set("collision", -1f); Set("move", -.05f);
        Set("episodes", 500); Set("steps", 100);
        Set("rate", Learning == LearningMethod.QLearning ? .15f : Learning == LearningMethod.Dqn ? .005f : .02f);
        learningRates[(int)Learning] = inputs["rate"].text;
        Set("epsilon", 1f); Set("minimum", .05f); Set("decay", .995f); Set("speed", 3f);
        Parameters.text = "";
        Manual = false;
        trainingSlider.value = 72f;
        RefreshSettings();
        SettingsStatus("추천 설정값을 적용했습니다. 추천값만으로 학습이 완료된 것은 아니며, 값을 수정한 뒤 학습을 시작할 수 있습니다.");
    }

    public NavigationPreferences CaptureNavigationSettings() => new NavigationPreferences
    {
        usesLearning = UsesLearning, manual = Manual, learning = Learning, search = Search, drive = NavigationDrive,
        values = NavigationFields.Select(Value).ToArray(), parameters = Parameters.text
    };


    public void UseLearningMethod(LearningMethod method)
    {
        if (Learning != method)
        {
            learningRates[(int)Learning] = inputs["rate"].text;
            Learning = method;
            inputs["rate"].text = learningRates[(int)method];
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
        for (int i = 0; i < NavigationFields.Length; i++) inputs[NavigationFields[i]].text = data.values[i];
        learningRates[(int)Learning] = inputs["rate"].text;
        Parameters.text = data.parameters ?? "";
        Paint(navigationDrive, NavigationDrive);
        RefreshSettings();
        return true;
    }
}
