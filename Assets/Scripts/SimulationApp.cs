using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System.Runtime.InteropServices;
using System.Text;
#endif
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed partial class SimulationApp : MonoBehaviour
{
    [SerializeField] GameObject characterPrefab;
    [SerializeField] Shader boardShader;

    sealed class Route
    {
        public readonly List<Vector2> Points = new List<Vector2>();
        public int Attempts;
        public float Distance;
        public bool Reached;
    }

    sealed class RunRecord
    {
        public string Name;
        public Route Route;
        public double? TrainingSeconds, SearchMilliseconds;
        public double MovementSeconds;
        public int? Expanded;
        public MotorSimulation.NavigationMotion? Motion;
    }

    [Serializable]
    sealed class ModelFile
    {
        public int version, input, hidden, output;
        public bool cardinalOnly, legacyAngles;
        public float[] parameters;
    }

    const int HistoryPageSize = 25;
    const float TrainingBudgetSeconds = .012f;
    static readonly CultureInfo Culture = CultureInfo.InvariantCulture;
    readonly List<float> rewards = new List<float>();
    readonly Queue<bool> recent = new Queue<bool>();
    readonly Dictionary<string, List<RunRecord>> records = new Dictionary<string, List<RunRecord>>();
    readonly MapEditor mapEditor = new MapEditor();
    ContinuousMap Map => mapEditor.Map;
    SimulationView view;
    SimulationWorld world;
    LearningPolicy policy;
    LearningSettings learningSettings;
    Coroutine running;
    Route before, lastRoute;
    bool editing, ready, isTraining, paused;
    int recentGoals, historyStart, currentEpisode, lastShownEpisode;
    float currentReward;
    string trainingStatus;
    double? trainingSeconds;
    double navAccumulatedTrainingSeconds;
    Stopwatch trainingClock;
    bool navModelSaved;
    NavigationEarlyStopper navEarlyStopper;
    float[] navBestCheckpoint;
    bool navEarlyStopped;
    string navEarlyStopReason = "";
    int navBatchEpisodes;

    const int DefaultWindowWidth = 1440;
    const int DefaultWindowHeight = 900;
    const int MinTrackedWindowWidth = 640;
    const int MinTrackedWindowHeight = 480;
    public const string AppWindowTitle = "테크뇽 AI 학습 시뮬레이터";
    int savedWindowWidth = DefaultWindowWidth;
    int savedWindowHeight = DefaultWindowHeight;
    int lastObservedScreenW, lastObservedScreenH;
    FullScreenMode lastObservedFullScreenMode;
    bool? pendingFullscreenState;
    float pendingFullscreenExpireTime;
    bool editorFullscreenState;

    public bool IsFullscreen => Application.isEditor
        ? editorFullscreenState
        : (pendingFullscreenState ?? (Screen.fullScreenMode != FullScreenMode.Windowed));

    public CharacterKind CurrentCharacter { get; private set; } = CharacterKind.Technyong;
    public GameObject CharacterPrefab => characterPrefab;
    string Name => view.UsesLearning ? SimulationView.LearningNames[(int)view.Learning] : SimulationView.SearchNames[(int)view.Search];
    string ModelPath => Path.Combine(Application.persistentDataPath, "dqn-model.json");

    void Start()
    {
        Application.targetFrameRate = 60;
        InitializeDisplayWindow();
        // 길찾기 초기 기본 맵을 최종 장애물 달리기 기본 코스(추천 코스 1, 허들 제외)와 통일한다.
        mapEditor.Load(RunningCourse.MapWithoutHurdles(RunningCourse.CreateMap(0)));
        // uGUI 레이아웃을 먼저 준비해 시작 화면이 월드 생성 순서에 의존하지 않게 한다.
        motor = gameObject.AddComponent<MotorSimulation>();
        view = new SimulationView(this, motor);
        view.SetDimensions(Map.Width, Map.Depth);
        motor.Initialize(this, view, characterPrefab, boardShader);
        world = new GameObject("Pathfinding board").AddComponent<SimulationWorld>();
        world.transform.SetParent(transform, false);
        world.Build(characterPrefab, boardShader, CurrentCharacter);
        RepaintMap(true);
        world.gameObject.SetActive(false);
    }

    void Update()
    {
        HandleDisplayShortcutsAndResize();
        var mouse = Mouse.current;
        if (mouse == null || world == null || motor.Active || view.ModalOpen || !world.gameObject.activeSelf) return;
        var screen = mouse.position.ReadValue();
        bool overToolbar = view.IsOverCameraControls(screen);
        bool clickMode = editing && view.EditingMap && !view.PanelCollapsed;
        world.CameraControl.Update(mouse, !overToolbar && cameraEnabled, !clickMode);
        if (!clickMode || overToolbar || !world.CameraControl.ConsumeClick(out var clickPos) ||
            !world.CameraControl.TryRay(clickPos, out var ray) || !world.TryFloor(ray, out var point)) return;

        bool changed = mapEditor.Click(point, world.PickObstacle(ray), out string message);
        UpdateMapEditor(changed, message);
    }

    void LateUpdate() => view?.UpdateLayout();

    static void GetNativeDisplaySize(out int width, out int height)
    {
        width = Display.main != null ? Display.main.systemWidth : 0;
        height = Display.main != null ? Display.main.systemHeight : 0;
        if (width < MinTrackedWindowWidth || height < MinTrackedWindowHeight)
        {
            width = Screen.currentResolution.width;
            height = Screen.currentResolution.height;
        }
        if (width < MinTrackedWindowWidth || height < MinTrackedWindowHeight)
        {
            width = 1920;
            height = 1080;
        }
    }

    static bool IsTypingInInputField()
    {
        var es = EventSystem.current;
        if (es == null || es.currentSelectedGameObject == null) return false;
        var input = es.currentSelectedGameObject.GetComponent<InputField>();
        return input != null && input.isFocused;
    }

    void InitializeDisplayWindow()
    {
        ApplyAppWindowTitle();
        GetNativeDisplaySize(out int dispW, out int dispH);
        int maxW = Mathf.Max(800, dispW - 80);
        int maxH = Mathf.Max(600, dispH - 100);
        savedWindowWidth = Mathf.Clamp(DefaultWindowWidth, 800, maxW);
        savedWindowHeight = Mathf.Clamp(DefaultWindowHeight, 600, maxH);

        if (!Application.isEditor && !Application.isBatchMode)
        {
            if (Screen.fullScreenMode != FullScreenMode.Windowed || Screen.width > maxW || Screen.height > maxH)
                Screen.SetResolution(savedWindowWidth, savedWindowHeight, FullScreenMode.Windowed);
            else if (Screen.width >= MinTrackedWindowWidth && Screen.height >= MinTrackedWindowHeight)
            {
                savedWindowWidth = Screen.width;
                savedWindowHeight = Screen.height;
            }
            ApplyAppWindowTitle();
        }

        lastObservedScreenW = Screen.width;
        lastObservedScreenH = Screen.height;
        lastObservedFullScreenMode = Screen.fullScreenMode;
    }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetClassNameW(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetWindowTextW(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool SetWindowTextW(IntPtr hWnd, string lpString);

    [DllImport("kernel32.dll")]
    static extern uint GetCurrentProcessId();
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
    static void ApplyAppWindowTitleOnBoot() => ApplyAppWindowTitle();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void ApplyAppWindowTitleBeforeScene() => ApplyAppWindowTitle();

    static void ApplyAppWindowTitle()
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        if (Application.isBatchMode) return;
        uint pid = GetCurrentProcessId();
        var classBuf = new StringBuilder(64);
        var titleBuf = new StringBuilder(128);
        EnumWindows((hWnd, _) =>
        {
            GetWindowThreadProcessId(hWnd, out uint wndPid);
            if (wndPid != pid) return true;
            classBuf.Clear();
            GetClassNameW(hWnd, classBuf, classBuf.Capacity);
            if (!classBuf.ToString().StartsWith("UnityWndClass", StringComparison.Ordinal)) return true;
            titleBuf.Clear();
            GetWindowTextW(hWnd, titleBuf, titleBuf.Capacity);
            if (titleBuf.ToString() != AppWindowTitle)
                SetWindowTextW(hWnd, AppWindowTitle);
            return true;
        }, IntPtr.Zero);
#endif
    }

    public void ToggleFullscreen() => SetFullscreen(!IsFullscreen);

    public void SetFullscreen(bool fullscreen)
    {
        GetNativeDisplaySize(out int dispW, out int dispH);
        if (fullscreen)
        {
            if (!Application.isEditor && Screen.fullScreenMode == FullScreenMode.Windowed &&
                Screen.width >= MinTrackedWindowWidth && Screen.height >= MinTrackedWindowHeight)
            {
                savedWindowWidth = Screen.width;
                savedWindowHeight = Screen.height;
            }
            if (Application.isEditor)
                editorFullscreenState = true;
            else
            {
                pendingFullscreenState = true;
                pendingFullscreenExpireTime = Time.unscaledTime + 0.5f;
                Screen.SetResolution(dispW, dispH, FullScreenMode.FullScreenWindow);
            }
        }
        else
        {
            int maxW = Mathf.Max(800, dispW - 60);
            int maxH = Mathf.Max(600, dispH - 80);
            int targetW = Mathf.Clamp(savedWindowWidth, 800, maxW);
            int targetH = Mathf.Clamp(savedWindowHeight, 600, maxH);
            if (Application.isEditor)
                editorFullscreenState = false;
            else
            {
                pendingFullscreenState = false;
                pendingFullscreenExpireTime = Time.unscaledTime + 0.5f;
                Screen.SetResolution(targetW, targetH, FullScreenMode.Windowed);
            }
        }

        view?.RefreshFullscreenButtonVisual();
        view?.UpdateLayout(forceSync: true);
        ApplyAppWindowTitle();
    }

    void HandleDisplayShortcutsAndResize()
    {
        if (Time.unscaledTime < 3f)
            ApplyAppWindowTitle();

        if (pendingFullscreenState.HasValue)
        {
            bool actualFull = Screen.fullScreenMode != FullScreenMode.Windowed;
            if (actualFull == pendingFullscreenState.Value || Time.unscaledTime >= pendingFullscreenExpireTime)
            {
                pendingFullscreenState = null;
                view?.RefreshFullscreenButtonVisual();
                ApplyAppWindowTitle();
            }
        }

        if (!Application.isEditor && Screen.fullScreenMode == FullScreenMode.Windowed && !pendingFullscreenState.HasValue &&
            Screen.width >= MinTrackedWindowWidth && Screen.height >= MinTrackedWindowHeight)
        {
            savedWindowWidth = Screen.width;
            savedWindowHeight = Screen.height;
        }

        if (Screen.width != lastObservedScreenW || Screen.height != lastObservedScreenH ||
            Screen.fullScreenMode != lastObservedFullScreenMode)
        {
            lastObservedScreenW = Screen.width;
            lastObservedScreenH = Screen.height;
            lastObservedFullScreenMode = Screen.fullScreenMode;
            view?.RefreshFullscreenButtonVisual();
            view?.UpdateLayout(forceSync: true);
            ApplyAppWindowTitle();
        }

        var kb = Keyboard.current;
        if (kb == null || IsTypingInInputField()) return;
        bool f11 = kb.f11Key.wasPressedThisFrame;
        bool altHeld = kb.leftAltKey.isPressed || kb.rightAltKey.isPressed;
        bool altEnter = altHeld && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame);
        if (f11 || altEnter)
            ToggleFullscreen();
    }

    bool cameraEnabled;

    public void OpenSettings()
    {
        editing = cameraEnabled = true;
        view.SettingsStatus("우클릭 드래그: 회전 · 좌클릭 드래그: 이동 · 휠: 확대/축소");
    }

    public void SelectTool(MapTool tool)
    {
        mapEditor.Tool = tool;
        string message;
        switch (tool)
        {
            case MapTool.Place: message = "장애물 종류를 고른 뒤 놓을 바닥 위치를 클릭하세요."; break;
            case MapTool.Move: message = "선택한 장애물을 옮길 바닥 위치를 클릭하세요."; break;
            case MapTool.Start: message = "출발 위치를 바닥에서 클릭하세요."; break;
            case MapTool.Goal: message = "목적 위치를 바닥에서 클릭하세요."; break;
            default: message = "장애물의 몸체를 클릭해 선택하세요."; break;
        }
        UpdateMapEditor(false, message);
    }

    public void SelectKind(ObstacleKind kind)
    {
        mapEditor.Kind = kind;
        SelectTool(MapTool.Place);
    }

    public void ApplyMapSize()
    {
        if (!ReadMapDimensions(out int width, out int depth)) return;
        ReplaceMap(new ContinuousMap(width, depth), "새 크기의 빈 맵을 만들었습니다.");
    }

    public void LoadExampleMaze() =>
        ReplaceMap(ContinuousMap.ExampleMaze(), "갈림길과 막다른 길이 있는 미로를 열었습니다.");

    void ReplaceMap(ContinuousMap map, string status)
    {
        mapEditor.Load(map);
        ClearPolicy();
        view.SetDimensions(map.Width, map.Depth);
        view.MapTools(mapEditor.Tool, mapEditor.Kind, null);
        RepaintMap(true);
        view.SettingsStatus(status + " 이전 편집은 교체되었습니다.");
    }

    public void RotateObstacle(float angle) =>
        UpdateMapEditor(mapEditor.Rotate(angle, out string error), error);

    public void DeleteObstacle() =>
        UpdateMapEditor(mapEditor.Delete(out string error), error);

    public void ResizeObstacle()
    {
        if (TryNumber("scale", "장애물 배율", .5f, 2f, out float scale))
            UpdateMapEditor(mapEditor.ResizeObstacle(scale, out string error), error);
    }

    void UpdateMapEditor(bool changed, string message)
    {
        int selected = mapEditor.Selected;
        view.MapTools(mapEditor.Tool, mapEditor.Kind, selected < 0 ? (float?)null : Map.Obstacles[selected].Scale);
        if (changed)
        {
            ClearPolicy();
            RepaintMap(false);
            message = "맵이 바뀌었습니다. 새 맵에서 경로 탐색이나 학습을 다시 시작하세요.";
        }
        else world.Highlight(Map, selected);
        view.SettingsStatus(message);
    }

    void RepaintMap(bool frame = false)
    {
        world.DrawMap(Map, mapEditor.Selected, frame);
        world.Place(Map.Start);
        world.DrawPaths(null, null);
    }

    bool ReadMapDimensions(out int width, out int depth)
    {
        depth = 0;
        return TryInteger("width", "맵 가로", ContinuousMap.MaxSize, out width, ContinuousMap.MinSize) &&
            TryInteger("depth", "맵 세로", ContinuousMap.MaxSize, out depth, ContinuousMap.MinSize);
    }

    bool AppliedDimensions()
    {
        if (!ReadMapDimensions(out int width, out int depth)) return false;
        if (width == Map.Width && depth == Map.Depth) return true;
        view.SettingsStatus("맵 편집 탭에서 크기 적용을 눌러 입력한 크기의 바닥을 만드세요.");
        return false;
    }

    public void StartSimulation()
    {
        if (!AppliedDimensions() || !TryNumber("speed", "이동 속도", .25f, 10f, out float speed)) return;
        LearningSettings next = null;
        if (view.UsesLearning)
        {
            if (!TrySettings(out next)) return;
        }

        editing = false;
        ClearPolicy();
        world.Highlight(Map, -1);
        view.ShowRun(speed);
        view.SetPanelCollapsed(!view.UsesLearning || !view.NavigationFullPlayback);
        UpdateComparison();
        if (view.UsesLearning)
        {
            learningSettings = next;
            navBatchEpisodes = next.Episodes;
            navEarlyStopper = new NavigationEarlyStopper(
                enabled: view.NavigationEarlyStopping && next.Episodes >= 20,
                targetEpisodes: next.Episodes,
                optimalDistance: OptimalVisibilityDistance());
            navBestCheckpoint = null;
            navEarlyStopped = false;
            navEarlyStopReason = "";
            navAccumulatedTrainingSeconds = 0;

            policy = LearningPolicy.Create(view.Learning, next, Map);
            before = Evaluate();
            world.DrawPaths(before.Points, null);
            view.InitialValues(ParameterText("초기 가중치와 편향", policy.Network?.Parameters));
            isTraining = true;
            view.TrainingControls(true, false);
            UpdateTrainingView("학습 중");
            UpdateControls(true);
            running = StartCoroutine(Train(1));
        }
        else
        {
            RunSearch();
        }
    }

    bool TryNumber(string key, string label, float minimum, float maximum, out float value)
    {
        if (float.TryParse(view.Value(key), NumberStyles.Float, Culture, out value) &&
            !float.IsNaN(value) && value >= minimum && value <= maximum) return true;
        view.SettingsStatus($"{label}에 {minimum}~{maximum} 사이의 숫자를 입력하세요. 소수점은 . 입니다.");
        return false;
    }

    bool TryInteger(string key, string label, int maximum, out int value, int minimum = 1)
    {
        if (int.TryParse(view.Value(key), NumberStyles.Integer, Culture, out value) &&
            value >= minimum && value <= maximum) return true;
        view.SettingsStatus($"{label}에 {minimum}~{maximum} 사이의 정수를 입력하세요.");
        return false;
    }

    bool TrySettings(out LearningSettings settings)
    {
        settings = new LearningSettings { EpsilonDecay = 1f };
        if (!TryNumber("goal", "목적지 도착 보상", -1000f, 1000f, out settings.GoalReward) ||
            !TryNumber("collision", "충돌 감점", -1000f, 0f, out settings.CollisionPenalty) ||
            !TryNumber("move", "이동 보상 또는 감점", -1000f, 1000f, out settings.MoveReward) ||
            !TryInteger("episodes", "학습 에피소드 수", 100000, out settings.Episodes) ||
            !TryInteger("steps", "최대 이동 횟수", 500, out settings.MaxSteps) ||
            !TryNumber("rate", "학습률", .000001f, view.Learning == LearningMethod.QLearning ? 1f : .1f,
                out settings.LearningRate)) return false;

        if (!TryNumber("epsilon", "초기 탐험률", 0f, 1f, out settings.Epsilon) ||
            !TryNumber("minimum", "최소 탐험률", 0f, settings.Epsilon, out settings.MinEpsilon) ||
            !TryNumber("decay", "탐험률 감소율", .000001f, 1f, out settings.EpsilonDecay)) return false;

        if (view.Learning == LearningMethod.QLearning) return true;
        if (!view.Manual)
        {
            settings.InitialParameters = view.GetNavigationRandomParametersCopy();
            return true;
        }
        string[] parts = view.Parameters.text.Split(new[] { ',', ';', ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != QNetwork.ParameterCount)
        {
            view.SettingsStatus($"초기값은 {QNetwork.ParameterCount}개여야 합니다. 현재 {parts.Length}개입니다.");
            return false;
        }

        settings.InitialParameters = new float[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            if (float.TryParse(parts[i], NumberStyles.Float, Culture, out float value) &&
                !float.IsNaN(value) && value >= -10f && value <= 10f)
            {
                settings.InitialParameters[i] = value;
                continue;
            }
            view.SettingsStatus($"초기값 {i + 1}번째에 -10~10 사이의 숫자를 입력하세요.");
            return false;
        }
        return true;
    }

    public void TogglePause()
    {
        if (!isTraining) return;
        paused = !paused;
        if (paused) trainingClock?.Stop();
        else trainingClock?.Start();
        view.TrainingControls(true, paused);
        view.RunStatus(paused ? "학습 일시정지" : trainingStatus);
    }

    float OptimalVisibilityDistance()
    {
        var found = VisibilitySearch.Find(Map, SearchMethod.AStar);
        if (found.Path.Count < 2) return float.PositiveInfinity;
        float dist = 0f;
        for (int i = 1; i < found.Path.Count; i++)
            dist += Vector2.Distance(found.Path[i - 1], found.Path[i]);
        return dist;
    }

    int NextContinueEpisodes()
    {
        if (int.TryParse(view.Value("episodes"), NumberStyles.Integer, Culture, out int configured) &&
            configured >= 1 && configured <= 100000)
            return configured;
        return Mathf.Max(20, navBatchEpisodes > 0 ? navBatchEpisodes : 200);
    }

    int ComputeNavContinueEpisodes()
    {
        if (learningSettings == null) return 0;
        int completed = rewards.Count;
        return completed < learningSettings.Episodes
            ? learningSettings.Episodes - completed
            : NextContinueEpisodes();
    }

    public void ContinueTraining()
    {
        if (running != null || !view.UsesLearning || loaded || policy == null || learningSettings == null) return;
        view.HideNavigationResultModal();
        motor.Close();
        world.gameObject.SetActive(true);

        int completed = rewards.Count;
        int additional = ComputeNavContinueEpisodes();
        if (completed >= learningSettings.Episodes)
            learningSettings.Episodes = completed + additional;

        // 지역 최적해 탈출을 위해 탐험률을 소폭 보정하고 추가 구간은 조기 종료 없이 끝까지 진행
        policy.EnsureMinimumEpsilon(0.12f);
        if (navEarlyStopper == null)
            navEarlyStopper = new NavigationEarlyStopper(false, learningSettings.Episodes, OptimalVisibilityDistance());
        navEarlyStopper.ResetForContinuation(disableEarlyStop: true);
        navEarlyStopped = false;
        navEarlyStopReason = "";
        navModelSaved = false;

        view.SetPanelCollapsed(!view.NavigationFullPlayback);
        isTraining = true;
        paused = false;
        view.TrainingControls(true, false);
        UpdateTrainingView($"이어서 학습 중 (+{additional}회)");
        UpdateControls(true);
        running = StartCoroutine(Train(completed + 1));
    }

    IEnumerator Train(int startEpisode = 1)
    {
        yield return null;
        trainingClock = new Stopwatch();
        if (!paused) trainingClock.Start();
        float sliceStarted = Time.realtimeSinceStartup;
        float shownAt = 0f;
        float[] geodesic = Map.GeodesicPotential();
        float shapeScale = Mathf.Clamp(learningSettings.GoalReward * .055f, 0f, 1.8f);
        int totalEpisodes = learningSettings.Episodes;
        int segmentEpisodes = Mathf.Max(1, totalEpisodes - startEpisode + 1);
        bool fullMode = view.NavigationFullPlayback;
        int maxShown = Mathf.Min(10, segmentEpisodes);
        int displayInterval = segmentEpisodes <= 10 ? 1 : Mathf.CeilToInt(segmentEpisodes / 8f);
        int evalInterval = Mathf.Clamp(totalEpisodes / 30, 10, 25);
        if (navEarlyStopper == null)
            navEarlyStopper = new NavigationEarlyStopper(false, totalEpisodes, OptimalVisibilityDistance());

        // 비동기 화면 재생 상태 (빠른 재생 시 최대 10회 중간 장면을 재생하는 동안 백그라운드 학습은 멈추지 않는다)
        List<Vector2> animTrace = null, pendingTrace = null;
        int animIdx = 0, animShownCount = 0, pendingEpisode = 0, animEpisode = 0;
        float animSegProgress = 0f;
        bool pendingReached = false, animReached = false;
        var drawnTrace = new List<Vector2>();

        void AdvanceVisualPlayback(float dt)
        {
            if (animTrace == null && pendingTrace != null && animShownCount < maxShown)
            {
                animTrace = pendingTrace;
                animEpisode = pendingEpisode;
                animReached = pendingReached;
                pendingTrace = null;
                animIdx = 0;
                animSegProgress = 0f;
                animShownCount++;
                lastShownEpisode = animEpisode;
                drawnTrace.Clear();
                if (animTrace.Count > 0)
                {
                    drawnTrace.Add(animTrace[0]);
                    world.Place(animTrace[0]);
                    world.DrawPaths(before.Points, drawnTrace);
                }
            }
            if (animTrace == null) return;
            float moveDist = Mathf.Max(1f, view.TrainingSpeed * ContinuousMap.StepLength) * dt;
            while (moveDist > 0f && animIdx < animTrace.Count - 1)
            {
                Vector2 a = animTrace[animIdx], b = animTrace[animIdx + 1];
                float segLen = Mathf.Max(.001f, Vector2.Distance(a, b));
                float remain = (1f - animSegProgress) * segLen;
                if (moveDist >= remain)
                {
                    moveDist -= remain;
                    animIdx++;
                    animSegProgress = 0f;
                    drawnTrace.Add(b);
                    world.PlaceFacing(b, b - a);
                }
                else
                {
                    animSegProgress += moveDist / segLen;
                    moveDist = 0f;
                    world.PlaceFacing(Vector2.Lerp(a, b, animSegProgress), b - a);
                }
            }
            world.DrawPaths(before.Points, drawnTrace);
            if (animIdx >= animTrace.Count - 1)
                animTrace = null;
        }

        for (int episode = startEpisode; episode <= totalEpisodes; episode++)
        {
            while (paused) yield return null;
            currentEpisode = episode;
            currentReward = 0f;
            var position = Map.Start;
            var observations = Observe(position);
            int segStep = episode - startEpisode + 1;
            bool isSnapshotEpisode = !fullMode && (segStep == 1 || segStep % displayInterval == 0 || episode == totalEpisodes);
            var trace = fullMode || isSnapshotEpisode ? new List<Vector2> { position } : null;
            if (fullMode) lastShownEpisode = episode;
            bool reached = false;
            var epVisits = new int[Map.BinCount];
            epVisits[observations.Bin] = 1;

            if (fullMode)
            {
                animTrace = pendingTrace = null;
                world.Place(position);
                world.DrawPaths(before.Points, null);
                ShowHistory();
                view.UpdateNavProgress(episode - 1, totalEpisodes, episode, totalEpisodes, true);
                SetTrainingStatus("출발  ·  새 에피소드를 시작합니다.");
                yield return Hold(.12f);
            }

            for (int attempt = 1; attempt <= learningSettings.MaxSteps; attempt++)
            {
                while (paused) yield return null;
                var action = policy.Choose(observations, true);
                bool moved = Map.Step(position, action.Angle, out var next, out reached);
                float reward = moved ? learningSettings.MoveReward * Vector2.Distance(position, next)
                    : learningSettings.MoveReward + learningSettings.CollisionPenalty;
                if (reached) reward += learningSettings.GoalReward;
                currentReward += reward;
                var nextState = moved ? Observe(next) : observations;
                float shaped = reward;
                if (moved)
                {
                    int visits = ++epVisits[nextState.Bin];
                    float curD = geodesic[observations.Bin];
                    float nextD = geodesic[nextState.Bin];
                    float geoProgress = (!float.IsPositiveInfinity(curD) && !float.IsPositiveInfinity(nextD))
                        ? (curD - nextD) * shapeScale
                        : 0f;
                    shaped += geoProgress;
                    if (visits > 1) shaped -= .18f * Mathf.Min(visits - 1, 3);
                }
                else
                {
                    epVisits[observations.Bin]++;
                    if (view.Learning == LearningMethod.QLearning) shaped -= .15f;
                }
                bool done = reached || attempt == learningSettings.MaxSteps;
                policy.Observe(observations, action, shaped, nextState, done);
                observations = nextState;
                position = next;
                if (moved) trace?.Add(position);

                if (fullMode)
                {
                    if (moved) world.DrawPaths(before.Points, trace);
                    trainingStatus = moved ? $"탐험 중  ·  행동 {attempt} / {learningSettings.MaxSteps}"
                        : $"충돌  ·  행동 {attempt} / {learningSettings.MaxSteps}";
                    if (!moved || Time.realtimeSinceStartup - shownAt > .08f)
                    {
                        SetTrainingStatus(trainingStatus);
                        view.UpdateNavProgress(episode - 1, totalEpisodes, episode, totalEpisodes, true);
                        shownAt = Time.realtimeSinceStartup;
                    }
                    yield return world.Move(position, action.Angle, () => view.TrainingSpeed * ContinuousMap.StepLength,
                        () => paused, moved ? 0f : .085f);
                    sliceStarted = Time.realtimeSinceStartup;
                }
                else if (Time.realtimeSinceStartup - sliceStarted >= TrainingBudgetSeconds)
                {
                    AdvanceVisualPlayback(Time.unscaledDeltaTime);
                    view.UpdateNavProgress(episode - 1, totalEpisodes, animShownCount, maxShown, true);
                    if (Time.realtimeSinceStartup - shownAt > .12f)
                    {
                        SetTrainingStatus($"백그라운드 학습 진행 중 ({episode}/{totalEpisodes}회) · 중간 장면 {animShownCount}/{maxShown}회");
                        shownAt = Time.realtimeSinceStartup;
                    }
                    yield return null;
                    sliceStarted = Time.realtimeSinceStartup;
                }
                if (done) break;
            }

            policy.EndEpisode();
            bool followLatest = historyStart + HistoryPageSize >= rewards.Count;
            rewards.Add(currentReward);
            if (followLatest) historyStart = (rewards.Count - 1) / HistoryPageSize * HistoryPageSize;
            recent.Enqueue(reached);
            if (reached) recentGoals++;
            if (recent.Count > 50 && recent.Dequeue()) recentGoals--;
            ready = true;

            if (isSnapshotEpisode && animShownCount < maxShown)
            {
                pendingTrace = trace;
                pendingEpisode = episode;
                pendingReached = reached;
                if (animTrace == null) AdvanceVisualPlayback(0f);
            }

            bool shouldEval = (reached && navBestCheckpoint == null) ||
                              (episode >= navEarlyStopper.MinEpisodes && episode % evalInterval == 0) ||
                              episode == totalEpisodes;
            if (shouldEval)
            {
                var probe = Evaluate();
                bool stopNow = navEarlyStopper.RecordEvaluation(episode, policy.Epsilon, probe.Reached, probe.Distance,
                    probe.Attempts, out bool isNewBest);
                if (probe.Reached && (isNewBest || navBestCheckpoint == null))
                {
                    navBestCheckpoint = policy.Network != null
                        ? (float[])policy.Network.Parameters.Clone()
                        : (policy as TabularPolicy)?.Export();
                }
                if (stopNow)
                {
                    navEarlyStopped = true;
                    navEarlyStopReason = navEarlyStopper.Reason;
                    if (navBestCheckpoint != null)
                    {
                        if (policy.Network != null) policy.Network.SetParameters(navBestCheckpoint);
                        else (policy as TabularPolicy)?.Import(navBestCheckpoint);
                    }
                    break;
                }
            }

            if (fullMode)
            {
                view.UpdateNavProgress(episode, totalEpisodes, episode, totalEpisodes, true);
                SetTrainingStatus(reached ? "성공  ·  목적지 도착" : "실패  ·  최대 행동 횟수 도달");
                ShowHistory();
                yield return Hold(.36f);
            }
            else if (Time.realtimeSinceStartup - sliceStarted >= TrainingBudgetSeconds)
            {
                AdvanceVisualPlayback(Time.unscaledDeltaTime);
                view.UpdateNavProgress(episode, totalEpisodes, animShownCount, maxShown, true);
                if (Time.realtimeSinceStartup - shownAt > .12f)
                {
                    ShowHistory();
                    SetTrainingStatus($"백그라운드 학습 {episode}/{totalEpisodes}회 · 중간 장면 {animShownCount}/{maxShown}회" +
                        (animEpisode > 0 ? $" (장면 #{animEpisode}: {(animReached ? "도착" : "탐험")})" : ""));
                    shownAt = Time.realtimeSinceStartup;
                }
                yield return null;
                sliceStarted = Time.realtimeSinceStartup;
            }
        }

        for (float left = 1.25f; !fullMode && !navEarlyStopped && (animTrace != null || pendingTrace != null) && left > 0f;)
        {
            while (paused) yield return null;
            AdvanceVisualPlayback(Time.unscaledDeltaTime);
            view.UpdateNavProgress(rewards.Count, totalEpisodes, animShownCount, maxShown, true);
            left -= Time.unscaledDeltaTime;
            yield return null;
        }
        animTrace = pendingTrace = null;
        if (!navEarlyStopped && navBestCheckpoint != null && !Evaluate().Reached)
        {
            if (policy.Network != null) policy.Network.SetParameters(navBestCheckpoint);
            else (policy as TabularPolicy)?.Import(navBestCheckpoint);
        }
        view.UpdateNavProgress(rewards.Count, totalEpisodes, animShownCount, maxShown, false);
        string endMsg = navEarlyStopped
            ? $"조기 종료 ({rewards.Count}/{totalEpisodes}회 수렴) · 최종 모델 시연 시작"
            : "학습 완료 · 최종 모델 시연 시작";
        EndTraining(endMsg);
        yield return PlayPolicy();
    }

    IEnumerator Hold(float duration)
    {
        while (duration > 0f || paused)
        {
            if (!paused) duration -= Time.unscaledDeltaTime;
            yield return null;
        }
    }

    void SetTrainingStatus(string message, bool refresh = true)
    {
        trainingStatus = message;
        if (!refresh) return;
        string displayNote = view.NavigationFullPlayback
            ? $"화면 표시: 전체 ({currentEpisode}회)"
            : $"화면 마지막 표시: {(lastShownEpisode > 0 ? lastShownEpisode + "회" : "대기")}  ·  실제 학습: {currentEpisode}회";
        view.Result($"{Name}   ·   실제 학습 에피소드 {currentEpisode} / {learningSettings.Episodes}\n{displayNote}\n현재 누적 보상 {currentReward:F2}\n{TrainingSummary()}");
        view.RunStatus(message);
    }

    void EndTraining(string status)
    {
        if (trainingClock != null)
        {
            trainingClock.Stop();
            navAccumulatedTrainingSeconds += trainingClock.Elapsed.TotalSeconds;
            trainingSeconds = navAccumulatedTrainingSeconds;
            trainingClock = null;
        }
        isTraining = paused = false;
        if (ready) RememberNavigation();
        view.TrainingControls(false, false);
        UpdateTrainingView(status);
        view.TrainedValues(ParameterText("현재 가중치와 편향", policy.Network?.Parameters));
    }

    PolicyState Observe(Vector2 position) => Map.Observe(position, legacyAngles, policy.Network != null);

    Route Evaluate()
    {
        var route = new Route();
        var position = Map.Start;
        route.Points.Add(position);
        for (int step = 0; step < learningSettings.MaxSteps; step++)
        {
            var action = policy.Choose(Observe(position), false);
            route.Attempts++;
            if (!Map.Step(position, action.Angle, out var next, out bool reached)) continue;
            route.Distance += Vector2.Distance(position, next);
            route.Points.Add(next);
            position = next;
            if (!reached) continue;
            route.Reached = true;
            break;
        }
        return route;
    }

    void RunSearch()
    {
        var timer = Stopwatch.StartNew();
        var found = VisibilitySearch.Find(Map, view.Search);
        timer.Stop();
        var route = new Route { Reached = found.Path.Count > 0, Attempts = Mathf.Max(0, found.Path.Count - 1) };
        route.Points.AddRange(found.Path);
        for (int i = 1; i < found.Path.Count; i++)
            route.Distance += Vector2.Distance(found.Path[i - 1], found.Path[i]);
        var record = new RunRecord
        {
            Name = Name, Route = route, Expanded = found.Expanded, SearchMilliseconds = timer.Elapsed.TotalMilliseconds
        };
        world.DrawPaths(null, route.Points);
        if (!route.Reached)
        {
            Complete(record);
            return;
        }
        running = StartCoroutine(Animate(record));
    }

    public void Demonstrate()
    {
        if (running == null && ready)
        {
            view.HideNavigationResultModal();
            view.SetPanelCollapsed(true);
            running = StartCoroutine(PlayPolicy());
        }
    }

    public void ReplayLastNavigation()
    {
        if (running != null) return;
        view.HideNavigationResultModal();
        if (view.UsesLearning)
        {
            if (ready) Demonstrate();
            return;
        }
        motor.Close();
        world.gameObject.SetActive(true);
        world.Place(Map.Start);
        view.SetPanelCollapsed(true);
        RunSearch();
    }

    IEnumerator PlayPolicy()
    {
        lastRoute = Evaluate();
        world.DrawPaths(before?.Points, lastRoute.Points);
        yield return Animate(new RunRecord { Name = Name, Route = lastRoute, TrainingSeconds = trainingSeconds });
    }

    IEnumerator Animate(RunRecord record)
    {
        UpdateControls(true);
        view.Result(FormatRecord(record, "경로 계산 결과"));
        view.RunStatus(record.Route.Reached ? "경로를 따라 이동 중입니다." : "학습한 AI의 경로를 시연 중입니다.");
        yield return null;
        if (view.NavigationDrive != 0 && record.Route.Points.Count > 1 && record.Route.Reached)
        {
            world.gameObject.SetActive(false);
            yield return motor.FollowNavigation(Map, record.Route.Points,
                view.NavigationDrive == 1 ? MotorSource.Prepared : MotorSource.Learned,
                () => view.Speed, output => record.Motion = output, view.RunStatus);
            if (!motor.Active) world.gameObject.SetActive(true);
            record.MovementSeconds = record.Motion?.Seconds ?? 0;
        }
        else
        {
            motor.Close();
            world.gameObject.SetActive(true);
            var timer = Stopwatch.StartNew();
            yield return world.Follow(record.Route.Points, () => view.Speed);
            timer.Stop();
            record.MovementSeconds = timer.Elapsed.TotalSeconds;
        }
        Complete(record);
    }

    void Complete(RunRecord record)
    {
        running = null;
        view.Result(FormatRecord(record, "실행 결과"));
        view.RunStatus(record.Motion.HasValue ? record.Motion.Value.Summary : record.Route.Reached ? "목적지에 도착했습니다." :
            record.Expanded.HasValue ? "현재 가시성 그래프에서 목적지 경로를 찾지 못했습니다." : "최대 이동 횟수 안에 목적지에 도착하지 못했습니다.");
        UpdateControls(false);

        string key = Map.MapKey();
        if (!records.TryGetValue(key, out var matches))
        {
            matches = new List<RunRecord>();
            records.Add(key, matches);
        }
        if (matches.Count == 30) matches.RemoveAt(0);
        matches.Add(record);
        UpdateComparison();

        bool isLearningRun = !record.Expanded.HasValue;
        float recentRate = recent.Count > 0 ? (100f * recentGoals / recent.Count) : 0f;
        bool canContinue = isLearningRun && !loaded && policy != null && learningSettings != null;
        int continueEp = canContinue ? ComputeNavContinueEpisodes() : 0;
        view.ShowNavigationResultModal(new NavigationResultSummary(
            isLearning: isLearningRun,
            methodName: record.Name,
            reached: record.Route.Reached,
            distance: record.Route.Distance,
            moves: Mathf.Max(0, record.Route.Points.Count - 1),
            movementSeconds: record.MovementSeconds,
            motionSummary: record.Motion.HasValue ? record.Motion.Value.Summary : "",
            completedEpisodes: rewards.Count,
            targetEpisodes: learningSettings != null ? learningSettings.Episodes : 0,
            hasSuccessRate: recent.Count > 0,
            recentSuccessRate: recentRate,
            trainingSeconds: record.TrainingSeconds,
            loadedModel: loaded,
            searchMilliseconds: record.SearchMilliseconds,
            expandedNodes: record.Expanded,
            canSave: isLearningRun && ready && policy != null,
            alreadySaved: navModelSaved,
            earlyStopped: navEarlyStopped,
            earlyStopReason: navEarlyStopReason,
            canContinue: canContinue,
            continueEpisodes: continueEp));
    }

    string FormatRecord(RunRecord record, string heading)
    {
        var route = record.Route;
        string text = $"{heading}  /  {record.Name}\n{(heading == "실행 결과" ? "목적지 도착" : "경로의 목적지 도달 여부")}: {(route.Reached ? "성공" : "실패")}\n" +
            $"이동 거리: {route.Distance:F2}  |  실제 이동: {Mathf.Max(0, route.Points.Count - 1)}회";
        if (!record.Expanded.HasValue)
            text += $"  |  행동: {route.Attempts}회\n" + TrainingSummary();
        if (record.SearchMilliseconds.HasValue)
            text += $"\n경로 탐색: {record.SearchMilliseconds.Value:F3} ms  |  탐색 노드: {record.Expanded.Value}";
        if (heading == "실행 결과") text += $"\n시연 시간: {record.MovementSeconds:F2}초";
        if (record.Motion.HasValue) text += "\n" + record.Motion.Value.Summary;
        if (record.Expanded.HasValue && route.Reached)
            text += "\n경로: " + string.Join(" → ", route.Points.Select(CellText));
        if (record.Expanded.HasValue)
        {
            switch (view.Search)
            {
                case SearchMethod.DepthFirst: text += "\nDFS는 최단 경로를 보장하지 않습니다."; break;
                case SearchMethod.BreadthFirst: text += "\nBFS는 그래프의 최소 구간 수를 찾습니다."; break;
                default: text += "\n가시성 그래프에서 최소 이동 거리를 찾습니다."; break;
            }
        }
        if (before != null && !record.Expanded.HasValue)
            text += $"\n하늘색 학습 전: {(before.Reached ? "성공" : "실패")}, {before.Distance:F2}단위\n분홍색: 현재 AI 경로";
        return text;
    }

    static string CellText(Vector2 cell) => $"({cell.x:F2}, {cell.y:F2})";

    void UpdateComparison()
    {
        if (!records.TryGetValue(Map.MapKey(), out var matches))
        {
            view.Comparison("이 맵에서 완료한 실행이 아직 없습니다.");
            return;
        }
        view.Comparison(string.Join("\n\n", matches.AsEnumerable().Reverse().Select(record =>
        {
            string time = record.SearchMilliseconds.HasValue
                ? $"탐색 {record.SearchMilliseconds.Value:F3} ms  ·  노드 {record.Expanded}"
                : record.TrainingSeconds.HasValue ? $"학습 {record.TrainingSeconds.Value:F2}초" : "불러온 모델";
            return $"{record.Name}  ·  {(record.Route.Reached ? "성공" : "실패")}  ·  {record.Route.Distance:F2}단위  ·  " +
                $"{Mathf.Max(0, record.Route.Points.Count - 1)}회\n{time}  ·  시연 {record.MovementSeconds:F2}초";
        })));
    }

    string TrainingSummary()
    {
        string summary = learningSettings == null ? "" : $"완료 에피소드 {rewards.Count} / {learningSettings.Episodes}";
        if (recent.Count > 0)
            summary += $"  |  최근 {recent.Count}회 성공률 {(100f * recentGoals / recent.Count):F1}%\n최근 누적 보상 {rewards[rewards.Count - 1]:F2}";
        if (policy != null && view.Learning != LearningMethod.Reinforce && !loaded)
            summary += $"  |  탐험률 {policy.Epsilon:F3}";
        if (trainingSeconds.HasValue) summary += $"\n학습 시간 {trainingSeconds.Value:F2}초";
        if (loaded) summary = "불러온 모델  ·  이번 실행의 학습 기록 없음";
        return summary;
    }

    void UpdateTrainingView(string status)
    {
        view.Result($"{Name}\n{TrainingSummary()}");
        view.RunStatus(status);
        ShowHistory();
    }

    public void ChangeHistoryPage(int offset)
    {
        int last = Mathf.Max(0, rewards.Count - 1) / HistoryPageSize * HistoryPageSize;
        historyStart = Mathf.Clamp(historyStart + offset * HistoryPageSize, 0, last);
        ShowHistory();
    }

    void ShowHistory()
    {
        int count = Mathf.Min(HistoryPageSize, rewards.Count - historyStart);
        view.History(count == 0 ? "" : $"에피소드별 누적 보상 ({historyStart + 1}~{historyStart + count})\n" +
            string.Join("  ·  ", rewards.Skip(historyStart).Take(count).Select((reward, i) => $"{historyStart + i + 1}: {reward:F2}")));
        view.HistoryControls(historyStart > 0, historyStart + count < rewards.Count, rewards.Count > 0);
    }

    static string ParameterText(string title, float[] values) => QNetwork.FormatFull(title, values);

    void UpdateControls(bool busy) => view.Controls(view.UsesLearning, view.Learning == LearningMethod.Dqn, busy, ready);

    public void Stop()
    {
        view?.HideNavigationResultModal();
        if (running == null) return;
        StopCoroutine(running);
        running = null;
        if (isTraining)
        {
            EndTraining("학습을 중지했습니다.");
            ready = rewards.Count > 0;
            if (ready)
            {
                lastRoute = Evaluate();
                world.DrawPaths(before.Points, lastRoute.Points);
            }
        }
        else
        {
            view.Result($"{Name}  /  이동 중지" + (view.UsesLearning ? "\n" + TrainingSummary() : ""));
            motor.Close();
            if (cameraEnabled) world.gameObject.SetActive(true);
            view.RunStatus("이동을 중지했습니다. 이 실행은 비교에 기록되지 않습니다.");
        }
        UpdateControls(false);
    }

    public void ResetLearning()
    {
        Stop();
        motor.Close();
        world.gameObject.SetActive(true);
        ClearPolicy();
        world.Place(Map.Start);
        world.DrawPaths(null, null);
        UpdateTrainingView("학습을 초기화했습니다. 설정에서 새 학습을 시작할 수 있습니다.");
        UpdateControls(false);
    }

    void ClearPolicy()
    {
        policy = null;
        learningSettings = null;
        ready = loaded = isTraining = paused = legacyCardinalOnly = legacyAngles = navModelSaved = false;
        before = lastRoute = null;
        trainingSeconds = null;
        navAccumulatedTrainingSeconds = 0;
        navEarlyStopper = null;
        navBestCheckpoint = null;
        navEarlyStopped = false;
        navEarlyStopReason = "";
        rewards.Clear();
        recent.Clear();
        recentGoals = historyStart = currentEpisode = lastShownEpisode = 0;
        ShowHistory();
        view.InitialValues("");
        view.TrainedValues("");
    }

    public void BackToSettings()
    {
        Stop();
        view.SetSpeedInput(view.Speed);
        motor.Close();
        world.gameObject.SetActive(true);
        RepaintMap();
        view.ShowSettings();
        OpenSettings();
    }

    bool loaded, legacyCardinalOnly, legacyAngles;

    public void Save()
    {
        if (running != null || !ready || !(policy is DqnTrainer dqn)) return;
        try
        {
            var model = new ModelFile { version = 3, input = QNetwork.Input, hidden = QNetwork.Hidden, legacyAngles = legacyAngles,
                output = QNetwork.Output, cardinalOnly = legacyCardinalOnly, parameters = dqn.Network.Parameters };
            File.WriteAllText(ModelPath, JsonUtility.ToJson(model, true));
            view.RunStatus("DQN 저장 완료.\n" + ModelPath);
        }
        catch (Exception ex) { view.RunStatus("DQN 저장 실패. " + ex.Message); }
    }

    public void OpenSavedDqn()
    {
        if (!AppliedDimensions() || !TryNumber("speed", "이동 속도", .25f, 10f, out float speed) ||
            !TryInteger("steps", "최대 이동 횟수", 500, out int steps)) return;
        if (!ReadSavedModel(out var model, out var parameters, view.SettingsStatus)) return;
        editing = false;
        world.Highlight(Map, -1);
        view.ShowRun(speed);
        UpdateComparison();
        InstallModel(model, parameters, steps);
    }

    public void Load()
    {
        if (running != null) return;
        if (!TryInteger("steps", "최대 이동 횟수", 500, out int maxSteps))
        {
            view.RunStatus("설정에서 최대 이동 횟수를 1~500 사이로 지정하세요.");
            return;
        }
        if (ReadSavedModel(out var model, out var parameters, view.RunStatus))
            InstallModel(model, parameters, maxSteps);
    }

    bool ReadSavedModel(out ModelFile model, out float[] parameters, Action<string> status)
    {
        model = null;
        parameters = null;
        try
        {
            model = JsonUtility.FromJson<ModelFile>(File.ReadAllText(ModelPath));
            parameters = ReadParameters(model);
            return true;
        }
        catch (Exception ex)
        {
            status("DQN 불러오기 실패. " + ex.Message);
            return false;
        }
    }

    void InstallModel(ModelFile model, float[] parameters, int maxSteps)
    {
        ClearPolicy();
        motor.Close();
        world.gameObject.SetActive(true);
        learningSettings = new LearningSettings { MaxSteps = maxSteps, InitialParameters = parameters };

        legacyCardinalOnly = model.version == 1 || model.cardinalOnly;
        legacyAngles = model.version < 3 || model.legacyAngles || legacyCardinalOnly;
        policy = new DqnTrainer(learningSettings, new System.Random(), legacyAngles,
            legacyCardinalOnly ? 4 : QNetwork.Output);
        ready = loaded = true;
        RememberNavigation();
        lastRoute = Evaluate();
        world.Place(Map.Start);
        world.DrawPaths(null, lastRoute.Points);
        view.TrainedValues(ParameterText("불러온 가중치와 편향", policy.Network.Parameters));
        UpdateTrainingView(legacyAngles
            ? $"이전 DQN의 월드 기준 {(legacyCardinalOnly ? 4 : 8)}방향을 새 공간에서 시연합니다."
            : "DQN을 불러왔습니다. 학습된 AI 시연을 눌러 이동을 확인하세요.");
        UpdateControls(false);
    }

    static float[] ReadParameters(ModelFile model)
    {
        if (model?.parameters == null || model.hidden != QNetwork.Hidden ||
            model.parameters.Any(p => float.IsNaN(p) || float.IsInfinity(p) || Mathf.Abs(p) > 1000000f))
            throw new InvalidDataException("모델 가중치가 유효하지 않습니다.");
        if ((model.version == 2 || model.version == 3) && model.input == QNetwork.Input && model.output == QNetwork.Output &&
            model.parameters.Length == QNetwork.ParameterCount) return model.parameters;
        if (model.version != 1 || model.input != 8 || model.output != 4 || model.parameters.Length != 212)
            throw new InvalidDataException("지원하지 않는 모델 구조입니다.");

        var converted = new float[QNetwork.ParameterCount];
        Array.Copy(model.parameters, converted, 8 * QNetwork.Hidden);
        Array.Copy(model.parameters, 128, converted, QNetwork.HiddenBias, QNetwork.Hidden);
        for (int j = 0; j < QNetwork.Hidden; j++)
            Array.Copy(model.parameters, 144 + j * 4, converted, QNetwork.OutputWeights + j * QNetwork.Output, 4);
        Array.Copy(model.parameters, 208, converted, QNetwork.OutputBias, 4);
        return converted;
    }
}
