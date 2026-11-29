using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public sealed partial class SimulationView
{
    public static readonly string[] LearningNames = { "Q-learning", "DQN", "REINFORCE" };
    public static readonly string[] SearchNames = { "다익스트라", "DFS", "BFS", "A*" };
    readonly Color ink = new Color(.91f, .95f, .99f);
    readonly Color muted = new Color(.67f, .76f, .85f);
    readonly Color surface = new Color(.09f, .13f, .20f);
    readonly Color button = new Color(.16f, .23f, .33f);
    readonly Color accent = new Color(.16f, .52f, .46f);
    readonly Font font;
    readonly RectTransform home, settings, run, mapForm, algorithmForm, cameraToolbar, trainingPanel, resultsScroll;
    readonly Text settingsStatus, runStatus, result, comparison, history, weightsBefore, weightsAfter, speedLabel, algorithmHint;
    readonly Slider speedSlider, trainingSlider;
    readonly Text trainingSpeedLabel;
    readonly Button pause;
    readonly Button[] settingsTabs, mapTools, obstacleKinds, playbackChoices;
    readonly RectTransform ai, search, epsilon, network, manual, aiResult, weights;
    readonly Button[] methods, learning, searches, initialization;
    readonly Button stop, demo, saveNavigation, save, load, historyPrev, historyNext, openModel, showWeights;
    readonly Dictionary<string, InputField> inputs = new Dictionary<string, InputField>();
    readonly string[] learningRates = { "0.15", "0.005", "0.02" };
    public bool UsesLearning { get; private set; } = true;
    public LearningMethod Learning { get; private set; } = LearningMethod.Dqn;
    public SearchMethod Search { get; private set; }
    public bool EditingMap { get; private set; } = true;
    public bool FullPlayback { get; private set; }
    public float TrainingSpeed => trainingSlider.value;
    public bool Manual { get; private set; }
    public float Speed => speedSlider.value;
    public InputField Parameters { get; }

    public SimulationView(SimulationApp app, MotorSimulation motor)
    {
        font = Font.CreateDynamicFontFromOSFont(
            new[] { "Malgun Gothic", "Apple SD Gothic Neo", "Noto Sans CJK KR", "NanumGothic", "Arial" }, 16);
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
        scaler.referenceResolution = new Vector2(1440, 900);
        scaler.matchWidthOrHeight = 0f;

        var root = (RectTransform)canvas.transform;
        home = Box(root, "Start screen", new Color(.05f, .09f, .14f));
        Fill(home);
        var card = Box(home, "Start card", surface);
        card.anchorMin = card.anchorMax = new Vector2(.5f, .5f);
        card.sizeDelta = new Vector2(590, 210);
        Vertical(card, 20, 24);
        Label(card, "테크뇽 AI 학습 시뮬레이터", 38, 62).alignment = TextAnchor.MiddleCenter;
        MakeButton(card, "Start", app.OpenMenu, true, 52);

        settings = Side(root, "Settings");
        var settingsHead = Region(settings, "Settings header", 1f, 1f, 14, -116, -14, -14);
        Vertical(settingsHead, 4);
        Label(settingsHead, "길찾기 학습 및 알고리즘", 27, 34);
        NavigationButtons(settingsHead, app);

        settingsTabs = Choices(settingsHead, new[] { "맵 편집", "알고리즘 설정" }, index => SelectPage(index == 0));
        mapForm = Scroll(settings, "Map editor", 118, 132);
        var dimensions = Row(mapForm);
        Field(Group(dimensions, "Width"), "width", "가로 (6~32)", "8");
        Field(Group(dimensions, "Depth"), "depth", "세로 (6~32)", "8");
        MakeButton(mapForm, "크기 적용 · 빈 맵 만들기", app.ApplyMapSize);
        Label(mapForm, "크기 적용과 예시 맵 열기는 현재 편집을 바꿉니다.", 14, 30, muted);
        var examples = Row(mapForm);
        MakeButton(examples, "갈림길 미로", () => app.LoadExample(false));
        MakeButton(examples, "경로 없는 맵", () => app.LoadExample(true));
        MakeButton(examples, "달리기 코스", app.LoadCourseMap);
        var maps = Row(mapForm);
        MakeButton(maps, "맵 저장", app.SaveMap);
        MakeButton(maps, "맵 불러오기", app.LoadMap);

        Label(mapForm, "장애물 편집", 18, 26);
        mapTools = Choices(mapForm, new[] { "선택", "배치", "이동", "출발지", "목적지" },
            index => app.SelectTool((MapTool)index));
        obstacleKinds = Choices(mapForm, new[] { "벽", "상자", "기둥", "바위" }, index => app.SelectKind((ObstacleKind)index));
        var adjustments = Row(mapForm);
        MakeButton(adjustments, "−15°", () => app.RotateObstacle(-15));
        MakeButton(adjustments, "+15°", () => app.RotateObstacle(15));
        MakeButton(adjustments, "삭제", app.DeleteObstacle);
        var scaleRow = Row(mapForm);
        Field(Group(scaleRow, "Scale"), "scale", "선택한 장애물 배율 (0.5~2)", "1");
        MakeButton(scaleRow, "배율 적용", app.ResizeObstacle);
        Label(mapForm, "초록 원: 출발지  ·  주황 깃발: 목적지", 14, 31, muted);

        algorithmForm = Scroll(settings, "Algorithm settings", 118, 132);
        var form = algorithmForm;
        Label(form, "길찾기 방식", 18, 27);
        methods = Choices(form, new[] { "AI 학습", "일반 알고리즘" }, index => { UsesLearning = index == 0; RefreshSettings(); });
        ai = Group(form, "Learning settings");
        Label(ai, "AI 학습 방식", 18, 27);
        learning = Choices(ai, LearningNames, index =>
        {
            if ((int)Learning == index) return;
            learningRates[(int)Learning] = inputs["rate"].text;
            Learning = (LearningMethod)index;
            inputs["rate"].text = learningRates[index];
            RefreshSettings();
        });
        algorithmHint = Label(ai, "", 16, 48, muted);
        Field(ai, "goal", "목적지 도착 보상", "10");
        Field(ai, "collision", "장애물 충돌 감점", "-1");
        Field(ai, "move", "이동 보상 또는 감점 (거리 1 기준)", "-0.05");
        Field(ai, "episodes", "학습 에피소드 수", "500");
        Field(ai, "steps", "에피소드당 최대 이동 횟수", "100");
        Field(ai, "rate", "학습률", "0.005");
        epsilon = Group(ai, "Epsilon settings");
        Field(epsilon, "epsilon", "초기 탐험률", "1");
        Field(epsilon, "minimum", "최소 탐험률", "0.05");
        Field(epsilon, "decay", "에피소드당 탐험률 감소율", "0.995");
        network = Group(ai, "Network initialization");
        Label(network, "신경망 가중치와 편향 초기값", 17, 27);
        initialization = Choices(network, new[] { "무작위", "직접 입력" }, index => { Manual = index == 1; RefreshSettings(); });
        manual = Group(network, "Manual initialization");
        Label(manual, $"{QNetwork.ParameterCount}개 입력 | 쉼표·공백·줄바꿈으로 구분\n순서: 입력 가중치 → 은닉 편향 → 출력 가중치 → 출력 편향\n각 값은 -10~10, 소수점은 . 입니다. 학습 중 값이 바뀝니다.", 14, 76, muted);
        Parameters = Input(manual, "", "예: 0.12, -0.1, 0, …", 110, true);

        search = Group(form, "Classical methods");
        Label(search, "탐색 알고리즘", 18, 27);
        searches = Choices(search, SearchNames, index => { Search = (SearchMethod)index; Paint(searches, index); });
        openModel = MakeButton(form, "저장된 DQN 시연 열기", app.OpenSavedDqn);
        Field(form, "speed", "길찾기 미리보기 속도 (단위/초, 0.25~10)", "3");
        MakeButton(form, "저장한 길찾기 정책 시연", app.OpenSavedNavigation);
        BuildNavigationFeatures(form, app);


        var settingsFoot = Region(settings, "Settings footer", 0f, 0f, 14, 10, -14, 112);
        Vertical(settingsFoot, 5);
        settingsStatus = Label(settingsFoot, "", 16, 50);
        MakeButton(settingsFoot, "시뮬레이션 시작", app.StartSimulation, true, 44);

        run = Side(root, "Simulation");
        var runHead = Region(run, "Simulation header", 1f, 1f, 14, -338, -14, -12);
        Vertical(runHead, 5);
        Label(runHead, "시뮬레이션 결과", 27, 35);
        NavigationButtons(runHead, app);
        var navigation = Row(runHead);
        MakeButton(navigation, "설정으로 돌아가기", app.BackToSettings);
        stop = MakeButton(navigation, "중지", app.Stop);
        speedLabel = Label(runHead, "", 16, 22, muted);
        speedSlider = MakeSlider(runHead);
        speedSlider.onValueChanged.AddListener(_ => UpdateSpeedLabel());
        UpdateSpeedLabel();

        trainingPanel = Group(runHead, "Training playback");
        var playback = Row(trainingPanel);
        pause = MakeButton(playback, "일시정지", app.TogglePause);
        playbackChoices = Choices(trainingPanel, new[] { "빠른 재생", "전체 재생" }, index =>
        {
            FullPlayback = index == 1;
            Paint(playbackChoices, index);
        });
        Paint(playbackChoices, 0);
        Label(trainingPanel, "빠른 재생: 1·2회, 25회마다, 마지막 회만 표시 (모든 회 학습)", 13, 18, muted);
        trainingSpeedLabel = Label(trainingPanel, "", 15, 21, muted);
        trainingSlider = MakeSlider(trainingPanel, 2, 100, 72);
        trainingSlider.onValueChanged.AddListener(_ => UpdateTrainingSpeed());
        UpdateTrainingSpeed();
        var output = Scroll(run, "Simulation results", 60, 190);
        resultsScroll = (RectTransform)output.parent.parent;
        result = Label(output, "", 17, 0);
        aiResult = Group(output, "Learning results");
        var actions = Row(aiResult);
        demo = MakeButton(actions, "학습된 AI 시연", app.Demonstrate, true);
        MakeButton(actions, "학습 초기화", app.ResetLearning);
        var fileActions = Row(aiResult);
        saveNavigation = MakeButton(fileActions, "길찾기 정책 저장", app.SaveNavigation);
        save = MakeButton(fileActions, "DQN 모델 저장", app.Save);
        load = MakeButton(fileActions, "DQN 모델 불러오기", app.Load);
        var historyActions = Row(aiResult);
        historyPrev = MakeButton(historyActions, "이전 보상 기록", () => app.ChangeHistoryPage(-1));
        historyNext = MakeButton(historyActions, "다음 보상 기록", () => app.ChangeHistoryPage(1));
        history = Label(aiResult, "", 15, 0, muted);
        showWeights = MakeButton(aiResult, "초기·최종 가중치와 편향 보기", ToggleWeights);
        var comparisons = Group(output, "Comparison");
        Label(comparisons, "같은 맵에서 실행한 결과", 18, 29);
        comparison = Label(comparisons, "", 15, 0, muted);
        weights = Group(output, "Network parameters");
        weightsBefore = Label(weights, "", 14, 0, muted);
        weightsAfter = Label(weights, "", 14, 0, muted);
        weights.gameObject.SetActive(false);
        var runFoot = Region(run, "Simulation footer", 0f, 0f, 14, 6, -14, 58);
        Vertical(runFoot, 0);
        runStatus = Label(runFoot, "", 16, 51);

        cameraToolbar = Row(root);
        cameraToolbar.anchorMin = cameraToolbar.anchorMax = Vector2.one;
        cameraToolbar.offsetMin = new Vector2(-356, -53);
        cameraToolbar.offsetMax = new Vector2(-13, -12);
        MakeButton(cameraToolbar, "3D / 위에서 보기", app.ToggleCamera);
        MakeButton(cameraToolbar, "전체 보기", app.ResetCamera);
        cameraToolbar.gameObject.SetActive(false);
        settings.gameObject.SetActive(false);
        run.gameObject.SetActive(false);
        BuildHub(root, app, motor);
        BuildConfirmation(root);
        RefreshSettings();
        SelectPage(true);
        MapTools(MapTool.Select, ObstacleKind.Wall, null);
        TrainingControls(false, false);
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
        epsilon.gameObject.SetActive(Learning != LearningMethod.Reinforce);
        manual.gameObject.SetActive(Manual);
        algorithmHint.text = Learning == LearningMethod.QLearning

            ? "위치를 구간으로 나눠 행동 가치를 표로 학습합니다. 목적지 방향 기준으로 8개 상대 방향을 선택합니다."
            : Learning == LearningMethod.Dqn ? "신경망으로 목적지 방향 기준 8개 행동의 가치를 예측합니다."
            : "신경망이 연속 각도 분포를 학습합니다. 탐험 중에는 이 분포에서 각도를 뽑습니다.";
    }


    void SelectPage(bool map)
    {
        EditingMap = map;
        mapForm.parent.parent.gameObject.SetActive(map);
        algorithmForm.parent.parent.gameObject.SetActive(!map);
        Paint(settingsTabs, map ? 0 : 1);
    }

    public bool IsOverCameraControls(Vector2 screen) => cameraToolbar.gameObject.activeSelf &&
        RectTransformUtility.RectangleContainsScreenPoint(cameraToolbar, screen);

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
            inputs["scale"].text = selectedScale.Value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
    }

    public void TrainingControls(bool training, bool paused)
    {
        trainingPanel.gameObject.SetActive(training);
        pause.GetComponentInChildren<Text>().text = paused ? "재개" : "일시정지";
        resultsScroll.offsetMax = new Vector2(resultsScroll.offsetMax.x, training ? -340f : -190f);
    }

    void UpdateTrainingSpeed() => trainingSpeedLabel.text = $"학습 재생 속도  {TrainingSpeed:F0} 행동/초";

    public void ShowSettings()
    {
        SelectScreen(settings, true);
    }

    public void ShowRun(float speed)
    {
        SelectScreen(run, true);
        speedSlider.value = speed;
        UpdateSpeedLabel();
    }

    public string Value(string key) => inputs[key].text;
    public void SetSpeedInput(float speed) => inputs["speed"].text = speed.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
    public void SettingsStatus(string message) => settingsStatus.text = message;
    public void RunStatus(string message) => runStatus.text = message;
    public void Result(string message) => result.text = message;
    public void History(string message) => history.text = message;
    public void Comparison(string message) => comparison.text = message;
    void ToggleWeights()
    {
        bool visible = !weights.gameObject.activeSelf;
        if (visible) weights.SetSiblingIndex(showWeights.transform.parent.GetSiblingIndex() + 1);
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
        save.gameObject.SetActive(dqn);
        load.gameObject.SetActive(dqn);
        save.interactable = !busy && ready;
        load.interactable = !busy;
    }

    void UpdateSpeedLabel() => speedLabel.text = $"이동 속도  {Speed:F2} 단위/초  ·  이동 중 조절 가능";

    RectTransform Side(RectTransform parent, string name)
    {
        var rect = Box(parent, name, surface);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = new Vector2(MapCamera.PanelWidth, 1f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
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

    static void Fill(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    static RectTransform Region(RectTransform parent, string name, float bottom, float top,
        float left, float bottomOffset, float right, float topOffset)
    {
        var rect = Rect(parent, name);
        rect.anchorMin = new Vector2(0, bottom);
        rect.anchorMax = new Vector2(1, top);
        rect.offsetMin = new Vector2(left, bottomOffset);
        rect.offsetMax = new Vector2(right, topOffset);
        return rect;
    }

    static void Vertical(RectTransform rect, int spacing, int padding = 0)
    {
        var layout = rect.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(padding, padding, padding, padding);
        layout.spacing = spacing;
        layout.childControlHeight = layout.childControlWidth = true;
        layout.childForceExpandHeight = false;
        layout.childForceExpandWidth = true;
    }

    static RectTransform Group(RectTransform parent, string name)
    {
        var group = Rect(parent, name);
        Vertical(group, 5);
        return group;
    }

    static RectTransform Row(RectTransform parent)
    {
        var rect = Rect(parent, "Row");
        var layout = rect.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 6;
        layout.childControlHeight = layout.childControlWidth = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        return rect;
    }

    static RectTransform Scroll(RectTransform parent, string name, float bottom, float top)
    {
        var scroll = Region(parent, name, 0f, 1f, 14, bottom, -14, -top);
        var scrollRect = scroll.gameObject.AddComponent<ScrollRect>();
        var viewport = Rect(scroll, "Viewport");
        Fill(viewport);
        viewport.gameObject.AddComponent<Image>().color = new Color(1f, 1f, 1f, 0f);
        viewport.gameObject.AddComponent<RectMask2D>();
        var content = Group(viewport, "Content");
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
        return content;
    }

    Text Label(Transform parent, string value, int size, float height, Color? color = null)
    {
        var text = Rect(parent, "Text").gameObject.AddComponent<Text>();
        text.text = value;
        text.font = font;
        text.fontSize = size;
        text.color = color ?? ink;
        text.alignment = TextAnchor.MiddleLeft;
        text.supportRichText = false;
        text.raycastTarget = false;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        if (height > 0) text.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
        return text;
    }

    Button MakeButton(Transform parent, string caption, Action action, bool primary = false, int height = 35)
    {
        var rect = Box(parent, caption, primary ? accent : button);
        rect.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
        var control = rect.gameObject.AddComponent<Button>();
        control.targetGraphic = rect.GetComponent<Image>();
        control.onClick.AddListener(() => action());
        var label = Label(rect, caption, 16, 0);
        label.alignment = TextAnchor.MiddleCenter;
        Fill(label.rectTransform);
        return control;
    }

    Button[] Choices(RectTransform parent, string[] labels, Action<int> action)
    {
        var row = Row(parent);
        var choices = new Button[labels.Length];
        for (int i = 0; i < labels.Length; i++)
        {
            int index = i;
            choices[i] = MakeButton(row, labels[i], () => action(index));
        }
        return choices;
    }

    void Paint(Button[] choices, int selection)
    {
        for (int i = 0; i < choices.Length; i++) choices[i].image.color = i == selection ? accent : button;
    }

    void Field(RectTransform parent, string key, string title, string value)
    {
        Label(parent, title, 15, 21, muted);
        inputs.Add(key, Input(parent, value, "", 33));
    }

    InputField Input(RectTransform parent, string value, string hint, float height, bool multiline = false)
    {
        var rect = Box(parent, "Input", new Color(.92f, .95f, .98f));
        rect.gameObject.AddComponent<LayoutElement>().preferredHeight = height;
        rect.gameObject.AddComponent<RectMask2D>();
        var control = rect.gameObject.AddComponent<InputField>();
        control.targetGraphic = rect.GetComponent<Image>();
        var text = Label(rect, "", 16, 0, surface);
        var placeholder = Label(rect, hint, 15, 0, button);
        foreach (var label in new[] { text, placeholder })
        {
            Fill(label.rectTransform);
            label.rectTransform.offsetMin = new Vector2(8, 3);
            label.rectTransform.offsetMax = new Vector2(-8, -3);
            label.verticalOverflow = VerticalWrapMode.Truncate;
            if (multiline) label.alignment = TextAnchor.UpperLeft;
        }
        control.textComponent = text;
        control.placeholder = placeholder;
        if (multiline) control.lineType = InputField.LineType.MultiLineNewline;
        control.text = value;
        return control;
    }

    Slider MakeSlider(Transform parent, float minimum = .25f, float maximum = 10f, float initial = 3f)
    {
        var root = Rect(parent, "Speed slider");
        root.gameObject.AddComponent<LayoutElement>().preferredHeight = 22;
        var track = Box(root, "Track", button);
        track.anchorMin = new Vector2(0, .35f);
        track.anchorMax = new Vector2(1, .65f);
        track.offsetMin = track.offsetMax = Vector2.zero;
        var handleArea = Rect(root, "Handle area");
        Fill(handleArea);
        handleArea.offsetMin = new Vector2(9, 0);
        handleArea.offsetMax = new Vector2(-9, 0);
        var handle = Box(handleArea, "Handle", accent);
        handle.sizeDelta = new Vector2(18, 0);
        var slider = root.gameObject.AddComponent<Slider>();
        slider.handleRect = handle;
        slider.targetGraphic = handle.GetComponent<Image>();
        slider.minValue = minimum;
        slider.maxValue = maximum;
        slider.value = initial;
        return slider;
    }
}
