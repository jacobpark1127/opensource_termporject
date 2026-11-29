using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class MotorSimulation : MonoBehaviour
{
    enum RunKind { Idle, Training, TrainingFinalDemo, WalkDemo, JumpDemo, Course }
    const int WalkSize = 10, JumpWidth = 8, JumpDepth = 10;
    const float JumpDemoZ = 4.8f;
    const float BgStepBudgetSeconds = .010f;
    const int MaxBgTicksPerFrame = 220;
    static readonly Vector2 WalkStart = new Vector2(5, 2.3f);
    static Vector2 JumpStartFor(CharacterKind ch) => new Vector2(4f, JumpDemoZ - (ch == CharacterKind.Technyong ? .34f : .52f));
    static readonly Vector2 JumpGoalPoint = new Vector2(4, JumpDemoZ + .55f);
    static readonly float[] NeutralStance = new float[MotorRig.JointCount];
    static readonly float[] RecoverStance = { -10f, 20f, -10f, -10f, 20f, -10f, -8f, -8f };
    readonly MotorModel[,] models = new MotorModel[2, 2];
    readonly MapEditor courseEditor = new MapEditor();

    SimulationApp app;
    SimulationView view;
    GameObject technyongPrefab;
    Shader shader;
    MotorStage stage, bgStage;
    RunKind run;
    MotorTask task;
    MotorSettings settings;
    MotorOptimizer optimizer;
    MotorPolicy walk, jump, bgPolicy;
    bool paused, visible, isCourseMode, externalNavigation, jumped, airborne;
    int episodes, successes, ticks, landingTicks, nextWaypoint, nextCrossingIndex;
    float time, accumulator, reward, distance, peak, renderTimer, jumpStarted, settleStarted, walkResumed;
    Vector2 start, target, previous, jumpCenter, jumpDir, smoothHeading;
    List<Vector2> route;
    List<HurdleCrossing> crossings = new List<HurdleCrossing>();
    string detail, sources, transferNote;
    string courseWalkLabel, courseJumpLabel, courseNavLabel;

    // 백그라운드 고속 학습 + 최대 10회 중간 장면 비동기 재생 상태
    int bgTicks, bgLandingTicks, previewShown, maxPreviews, previewInterval, nextPreviewEpisode, previewEpisodeIndex, pendingPreviewEp;
    float bgTime, bgReward, bgPeak;
    bool bgAirborne, bgJumped, previewPlaying;
    Vector2 bgPrevious;
    float[] pendingPreviewWeights;
    MotorModel pendingFinalModel;

    // 학습 완료 결과 팝업(저장 / 다시 시연)용 최근 학습 모델 상태
    MotorModel lastTrainedModel;
    MotorTask lastTrainedTask;
    CharacterKind lastTrainedChar;
    Vector2 lastTrainedStart, lastTrainedTarget;
    int lastTrainedEpisodes, lastTrainedSuccesses, lastTrainedPairs, lastTrainedSteps;
    bool lastTrainedSaved, replayingTrainedResult;

    public bool Active => visible;
    public int BgEpisodes => episodes;
    public int PreviewShownCount => previewShown;
    public int MaxPreviewCount => maxPreviews;
    public bool IsFinalTrainingDemo => run == RunKind.TrainingFinalDemo;

    public void Initialize(SimulationApp app, SimulationView view, GameObject technyongPrefab, Shader shader)
    {
        this.app = app;
        this.view = view;
        this.technyongPrefab = technyongPrefab;
        this.shader = shader;
        courseEditor.Load(RunningCourse.CreateMap(0));
    }

    CharacterKind CurrentChar => app != null ? app.CurrentCharacter : CharacterKind.Technyong;

    public void Open(MotorTask selected, bool course = false)
    {
        Close();
        visible = true;
        isCourseMode = course;
        task = selected;
        if (course)
        {
            var map = courseEditor.Map;
            PrepareCourseStage(map, true);
            stage.Reset(map.Start, Vector2.up);
            view.SetCourseDimensions(map.Width, map.Depth);
            view.CourseTools(courseEditor.Tool, courseEditor.Kind, null);
        }
        else
        {
            start = task == MotorTask.Walk ? WalkStart : JumpStartFor(CurrentChar);
            target = task == MotorTask.Walk ? new Vector2(5, 8) : JumpGoalPoint;
            PreparePracticeStage();
            stage.Reset(start, Direction(start, target));
        }
        view.ShowMotor(selected, course);
        view.MotorStatus(course
            ? "주행 조합이나 코스 맵을 확인한 뒤 실행하세요."
            : selected == MotorTask.Walk
                ? "걷기 목적지와 설정을 확인한 뒤 학습 또는 시연을 실행하세요."
                : "점프 학습 설정을 확인한 뒤 학습 또는 시연을 실행하세요.", "");
    }

    public void ApplyCharacterKind(CharacterKind kind)
    {
        if (!visible) return;
        view.HideCourseResultModal();
        view.HideTrainingResultModal();
        if (run == RunKind.Training || run == RunKind.TrainingFinalDemo)
            FinishTraining($"캐릭터를 {(kind == CharacterKind.Human ? "사람" : "테크뇽")}(으)로 변경해 학습을 중지했습니다.", false);
        else if (run != RunKind.Idle)
            FinishTrial("캐릭터 변경으로 중지", false, manualStop: true);

        if (isCourseMode)
        {
            PrepareCourseStage(courseEditor.Map, false);
            stage.Reset(courseEditor.Map.Start, Vector2.up);
        }
        else
        {
            start = task == MotorTask.Walk ? WalkStart : JumpStartFor(kind);
            target = task == MotorTask.Walk ? new Vector2(5, 8) : JumpGoalPoint;
            view.ApplyMotorSettings(MotorSettings.Recommended(task, kind));
            PreparePracticeStage();
            stage.Reset(start, Direction(start, target));
        }
        view.MotorStatus($"캐릭터를 {(kind == CharacterKind.Human ? "사람" : "테크뇽")}(으)로 전환하고 전용 최적값을 적용했습니다.", "");
    }

    public void SetFullScreen(bool full) => stage?.Camera?.SetFullScreen(full);

    public void Close()
    {
        if (run == RunKind.Training || run == RunKind.TrainingFinalDemo)
            FinishTraining("화면을 닫아 학습을 중지했습니다.", false);
        DisposeBgStage();
        run = RunKind.Idle;
        visible = paused = isCourseMode = externalNavigation = previewPlaying = false;
        pendingPreviewWeights = null;
        pendingFinalModel = null;
        replayingTrainedResult = false;
        view?.HideTrainingResultModal();
        view?.UpdateMotorTrainingProgress(false, 0, 0, 0, 10, false, "");
        stage?.Dispose();
        stage = null;
    }

    void DisposeBgStage()
    {
        bgStage?.Dispose();
        bgStage = null;
        bgPolicy = null;
    }

    void OnDestroy()
    {
        DisposeBgStage();
        stage?.Dispose();
    }

    void PreparePracticeStage()
    {
        stage?.Dispose();
        stage = new MotorStage(CurrentChar, technyongPrefab, shader,
            task == MotorTask.Walk ? WalkSize : JumpWidth,
            task == MotorTask.Walk ? WalkSize : JumpDepth,
            view != null && view.PanelCollapsed, headless: false);
        stage.Mark(start, false);
        stage.Mark(target, true);
        if (task == MotorTask.Jump) stage.Hurdle(new Vector2(JumpGoalPoint.x, JumpDemoZ), 1.8f);
    }

    void PrepareBackgroundStage()
    {
        DisposeBgStage();
        bgStage = new MotorStage(CurrentChar, technyongPrefab, shader,
            task == MotorTask.Walk ? WalkSize : JumpWidth,
            task == MotorTask.Walk ? WalkSize : JumpDepth,
            true, headless: true);
        if (task == MotorTask.Jump) bgStage.Hurdle(new Vector2(JumpGoalPoint.x, JumpDemoZ), 1.8f);
    }

    void PrepareCourseStage(ContinuousMap map, bool frame = true)
    {
        stage?.Dispose();
        stage = new MotorStage(CurrentChar, technyongPrefab, shader, map.Width, map.Depth,
            view != null && view.PanelCollapsed);
        stage.AddMapObstacles(map);
        stage.Mark(map.Start, false);
        stage.Mark(map.Goal, true);
        stage.Highlight(map, courseEditor.Selected);
        if (!frame) stage.Camera.Reset();
    }

    // --- 최종 장애물 달리기 코스 맵 편집 ---
    public void SelectCourseTool(MapTool tool)
    {
        courseEditor.Tool = tool;
        string msg;
        switch (tool)
        {
            case MapTool.Place: msg = "장애물(또는 낮은 허들) 종류를 고르고 배치할 바닥 위치를 클릭하세요."; break;
            case MapTool.Move: msg = "선택한 장애물을 옮길 바닥 위치를 클릭하세요."; break;
            case MapTool.Start: msg = "출발 위치를 바닥에서 클릭하세요."; break;
            case MapTool.Goal: msg = "목적 위치를 바닥에서 클릭하세요."; break;
            default: msg = "장애물이나 허들을 클릭해 선택하세요."; break;
        }
        UpdateCourseEditor(false, msg);
    }

    public void SelectCourseKind(ObstacleKind kind)
    {
        courseEditor.Kind = kind;
        SelectCourseTool(MapTool.Place);
    }

    public void ApplyCourseMapSize()
    {
        if (run != RunKind.Idle) return;
        if (!view.TryCourseDimensions(out int width, out int depth)) return;
        ReplaceCourseMap(new ContinuousMap(width, depth), "새 크기의 빈 장애물 코스를 만들었습니다.");
    }

    public void LoadRecommendedCourse(int preset)
    {
        if (run != RunKind.Idle) return;
        var map = RunningCourse.CreateMap(preset);
        ReplaceCourseMap(map, preset == 1
            ? "추천 코스 2(갈림길 허들 코스)를 불러왔습니다. 자유롭게 수정할 수 있습니다."
            : "추천 코스 1(기본 장애물 코스)을 불러왔습니다. 자유롭게 수정할 수 있습니다.");
    }

    void ReplaceCourseMap(ContinuousMap map, string status)
    {
        courseEditor.Load(map);
        view.SetCourseDimensions(map.Width, map.Depth);
        view.CourseTools(courseEditor.Tool, courseEditor.Kind, null);
        PrepareCourseStage(map, true);
        stage.Reset(map.Start, Vector2.up);
        view.MotorStatus(status, "");
    }

    public void RotateCourseObstacle(float angle)
    {
        if (run != RunKind.Idle) return;
        UpdateCourseEditor(courseEditor.Rotate(angle, out string error), error);
    }

    public void DeleteCourseObstacle()
    {
        if (run != RunKind.Idle) return;
        UpdateCourseEditor(courseEditor.Delete(out string error), error);
    }

    public void ResizeCourseObstacle()
    {
        if (run != RunKind.Idle) return;
        if (view.TryCourseScale(out float scale))
            UpdateCourseEditor(courseEditor.ResizeObstacle(scale, out string error), error);
    }

    public void SaveCourseMap()
    {
        try
        {
            DataFiles.Save("course-map", MapData.Capture(courseEditor.Map));
            view.MotorStatus("현재 장애물 달리기 코스 맵을 저장했습니다.", "");
        }
        catch (Exception ex) { view.MotorStatus("코스 맵 저장 실패. " + ex.Message, ""); }
    }

    public void LoadCourseMap()
    {
        if (run != RunKind.Idle) return;
        try
        {
            var map = DataFiles.Load<MapData>("course-map").Restore();
            view.Confirm("저장한 코스 맵으로 교체하시겠습니까? 현재 편집 내용은 바뀝니다.", "불러오기", "취소",
                () => ReplaceCourseMap(map, "저장한 코스 맵을 불러왔습니다. 수정 후 실행할 수 있습니다."));
        }
        catch (Exception ex) { view.MotorStatus("코스 맵 불러오기 실패. " + ex.Message, ""); }
    }

    void UpdateCourseEditor(bool changed, string message)
    {
        int selected = courseEditor.Selected;
        var map = courseEditor.Map;
        view.CourseTools(courseEditor.Tool, courseEditor.Kind, selected < 0 ? (float?)null : map.Obstacles[selected].Scale);
        if (changed)
        {
            PrepareCourseStage(map, false);
            stage.Reset(map.Start, Vector2.up);
            message = string.IsNullOrEmpty(message) ? "코스 맵을 수정했습니다. 바로 달리기 실행이 가능합니다." : message;
        }
        else stage?.Highlight(map, selected);
        view.MotorStatus(message, "");
    }

    public bool PickWalkTarget(Vector2 screen)
    {
        if (!visible || run != RunKind.Idle || stage == null || !stage.Camera.TryRay(screen, out var ray) ||
            !stage.TryFloor(ray, out var point)) return false;
        if (!ValidTarget(point)) return false;
        view.SetWalkTarget(point);
        view.MotorStatus("걷기 목적지를 입력란에 반영했습니다.", "");
        return true;
    }

    public void ToggleCamera() => stage?.Camera.ToggleTop();
    public void ResetCamera() => stage?.Camera.Reset();

    public void StartTraining()
    {
        if (run != RunKind.Idle || !view.TryMotorSettings(task, out settings)) return;
        view.HideTrainingResultModal();
        start = task == MotorTask.Walk ? WalkStart : JumpStartFor(CurrentChar);
        target = task == MotorTask.Walk ? view.WalkTarget : JumpGoalPoint;
        if (!CheckTarget()) return;

        PreparePracticeStage();
        PrepareBackgroundStage();
        optimizer = new MotorOptimizer(settings);
        episodes = successes = 0;
        previewShown = 0;
        maxPreviews = settings.episodes > 0 ? Mathf.Min(10, settings.episodes) : 10;
        previewInterval = settings.episodes <= 0
            ? 8
            : (settings.episodes <= 10 ? 1 : Mathf.CeilToInt(settings.episodes / 9f));
        nextPreviewEpisode = 1;
        pendingPreviewWeights = null;
        pendingFinalModel = null;
        lastTrainedSaved = false;
        replayingTrainedResult = false;
        previewPlaying = false;

        run = RunKind.Training;
        sources = $"Unity 물리 백그라운드 학습 · {(CurrentChar == CharacterKind.Human ? "사람" : "테크뇽")}";
        view.SetMotorSpeed(settings.speed);
        view.MotorControls(true, false);
        view.SetPanelCollapsed(true);

        // 첫 번째 에피소드를 백그라운드에서 시작하고, 동시에 화면에 중간 장면 #1을 재생한다.
        var firstWeights = BeginBackgroundEpisode();
        StartPreviewScene(1, firstWeights);
        nextPreviewEpisode = 1 + previewInterval;
        UpdateTrainingProgressUi(false);
        Report($"백그라운드 학습 중 · 중간 장면 {previewShown}/{maxPreviews}");
    }

    float[] BeginBackgroundEpisode()
    {
        var heading = Direction(start, target);
        bgPrevious = start;
        bgStage.Reset(start, heading);
        var weights = optimizer.Candidate();
        bgPolicy = new MotorPolicy(task, CurrentChar, weights);
        bgAirborne = bgJumped = false;
        bgTime = bgReward = 0f;
        bgPeak = bgStage.Rig.StandingHeight;
        bgTicks = bgLandingTicks = 0;
        return weights;
    }

    void StartPreviewScene(int episodeNumber, float[] weights)
    {
        previewEpisodeIndex = episodeNumber;
        previewShown++;
        previewPlaying = true;
        var previewPolicy = new MotorPolicy(task, CurrentChar, (float[])weights.Clone());
        if (task == MotorTask.Walk) walk = previewPolicy;
        else jump = previewPolicy;
        ResetTrial(Direction(start, target));
    }

    void StartTrainingFinalDemo(MotorModel finalModel)
    {
        DisposeBgStage();
        pendingPreviewWeights = null;
        previewPlaying = false;
        pendingFinalModel = finalModel;

        var finalPolicy = new MotorPolicy(task, CurrentChar, (float[])finalModel.weights.Clone());
        if (task == MotorTask.Walk) walk = finalPolicy;
        else jump = finalPolicy;

        run = RunKind.TrainingFinalDemo;
        ResetTrial(Direction(start, target));
        view.SetMotorSpeed(Mathf.Min(view.MotorSpeed, 2f));
        UpdateTrainingProgressUi(true);
        Report("백그라운드 학습 완료 · 최종 모델 결과 시연 중");
    }

    void UpdateTrainingProgressUi(bool finalDemo)
    {
        string badge = task == MotorTask.Walk ? "걷기 백그라운드 학습" : "점프 백그라운드 학습";
        view.UpdateMotorTrainingProgress(true, episodes, settings.episodes, previewShown, maxPreviews, finalDemo, badge);
    }

    bool CheckTarget()
    {
        if (task != MotorTask.Walk || ValidTarget(target)) return true;
        view.MotorStatus("걷기 목적지는 경계에서 떨어지고 출발점과 0.8단위 이상 떨어져야 합니다.", "");
        return false;
    }

    static bool ValidTarget(Vector2 point) =>
        point.x >= .6f && point.x <= WalkSize - .6f && point.y >= .6f && point.y <= WalkSize - .6f &&
        Vector2.Distance(point, WalkStart) >= .8f;

    void ResetTrial(Vector2 heading)
    {
        previous = start;
        smoothHeading = heading.sqrMagnitude > .0001f ? heading.normalized : Vector2.up;
        stage.Reset(start, smoothHeading);
        walk?.Reset();
        jump?.Reset();
        paused = airborne = jumped = false;
        time = distance = reward = accumulator = renderTimer = 0f;
        jumpStarted = settleStarted = -1f;
        walkResumed = 0;
        peak = stage.Rig.StandingHeight;
        ticks = landingTicks = 0;
    }

    public void Demonstrate()
    {
        if (run != RunKind.Idle || !view.TryMotorDemoSteps(out int steps)) return;
        view.HideTrainingResultModal();
        settings = MotorSettings.Recommended(task, CurrentChar);
        settings.steps = steps;
        if (!ChoosePolicy(task, view.MotorDemoSource, out var chosen, out sources)) return;
        start = task == MotorTask.Walk ? WalkStart : JumpStartFor(CurrentChar);
        target = task == MotorTask.Walk ? view.WalkTarget : JumpGoalPoint;
        if (!CheckTarget()) return;
        PreparePracticeStage();
        run = task == MotorTask.Walk ? RunKind.WalkDemo : RunKind.JumpDemo;
        if (task == MotorTask.Walk) walk = chosen;
        else jump = chosen;
        view.SetMotorSpeed(1f);
        view.MotorControls(true, false);
        view.SetPanelCollapsed(true);
        ResetTrial(Direction(start, target));
        Report("물리 시연 중");
    }

    public void ResetCourseToStandby()
    {
        if (run != RunKind.Idle) return;
        view.HideCourseResultModal();
        var map = courseEditor.Map;
        PrepareCourseStage(map, true);
        stage.Reset(map.Start, Vector2.up);
        view.SetPanelCollapsed(false);
        view.MotorStatus("출발지 대기 상태로 초기화했습니다. '최종 달리기 실행' 버튼을 눌러 시작하세요.", "");
    }

    public void StartCourse()
    {
        if (run != RunKind.Idle) return;
        view.HideCourseResultModal();
        view.HideTrainingResultModal();
        if (!ChoosePolicy(MotorTask.Walk, view.CourseWalkSource, out walk, out string walkName) ||
            !ChoosePolicy(MotorTask.Jump, view.CourseJumpSource, out jump, out string jumpName)) return;
        var map = courseEditor.Map;
        string navName;
        try
        {
            switch (view.CourseNavigationMode)
            {
                case CourseNavMode.LearnedAi:
                    if (!app.TryNavigationModel(out var nav, out string message))
                    {
                        view.MotorStatus(message, "");
                        return;
                    }
                    if (!nav.TryRoute(map, out var navPath, out transferNote))
                    {
                        view.MotorStatus(transferNote, "");
                        return;
                    }
                    if (!RunningCourse.WithHurdle(map, navPath, out route, out crossings, CurrentChar))
                    {
                        view.MotorStatus("학습한 길찾기 경로가 코스의 허들 접근·착지 지점과 안전하게 연결되지 않습니다.", transferNote);
                        return;
                    }
                    navName = "사용자 학습 AI (" + SimulationView.LearningNames[(int)nav.method] + ")";
                    break;

                case CourseNavMode.RecommendedAi:
                    transferNote = "";
                    var aiMethod = view.CourseRecommendedAi;
                    if (!RunningCourse.RecommendedAiRoute(map, aiMethod, out route, out crossings, CurrentChar))
                    {
                        view.MotorStatus("현재 코스 맵에서 추천 AI 길찾기 경로를 만들지 못했습니다.", "");
                        return;
                    }
                    navName = "추천 AI (" + SimulationView.LearningNames[(int)aiMethod] + ")";
                    break;

                default:
                    transferNote = "";
                    var method = view.CourseSearch;
                    if (!RunningCourse.PreparedRoute(map, method, out route, out crossings, CurrentChar))
                    {
                        view.MotorStatus("현재 코스 맵에서 목적지까지 통과할 수 있는 경로를 찾지 못했습니다.", "");
                        return;
                    }
                    navName = "일반 탐색 (" + SimulationView.SearchNames[(int)method] + ")";
                    break;
            }
        }
        catch (Exception ex) { view.MotorStatus("길찾기 모델을 읽을 수 없습니다. " + ex.Message, ""); return; }

        courseWalkLabel = walkName;
        courseJumpLabel = jumpName;
        courseNavLabel = navName;
        start = map.Start;
        target = map.Goal;
        nextWaypoint = 1;
        nextCrossingIndex = 0;
        sources = $"모델: {(CurrentChar == CharacterKind.Human ? "사람" : "테크뇽")} | 걷기: {walkName} / 점프: {jumpName}\n길찾기: {navName}";
        PrepareCourseStage(map, true);
        stage.Highlight(map, -1);
        stage.DrawRoute(route);
        run = RunKind.Course;
        ResetTrial(Direction(start, route[1]));
        view.SetMotorSpeed(1f);
        view.MotorControls(true, false);
        view.SetPanelCollapsed(true);
        Report("코스 출발 · 걷기 제어");
    }

    public readonly struct NavigationMotion
    {
        public readonly bool Reached;
        public readonly string Summary;
        public readonly double Seconds;

        public NavigationMotion(bool reached, string summary, double seconds)
        {
            Reached = reached;
            Summary = summary;
            Seconds = seconds;
        }
    }

    public IEnumerator FollowNavigation(ContinuousMap map, IReadOnlyList<Vector2> path, MotorSource source,
        Func<float> speed, Action<NavigationMotion> complete, Action<string> status)
    {
        if (!ChoosePolicy(MotorTask.Walk, source, out var follower, out string name))
        {
            complete(new NavigationMotion(false, name == "" ? "저장한 걷기 AI 모델이 필요합니다." : name, 0));
            yield break;
        }

        Close();
        visible = externalNavigation = true;
        stage = new MotorStage(CurrentChar, technyongPrefab, shader, map.Width, map.Depth, view != null && view.PanelCollapsed);
        stage.AddMapObstacles(map);
        stage.Mark(map.Start, false);
        stage.Mark(map.Goal, true);
        stage.DrawRoute(path);
        stage.Reset(map.Start, Direction(map.Start, path[1]));
        follower.Reset();

        int waypoint = 1;
        float elapsed = 0f, carry = 0f, traveled = 0f;
        Vector2 last = map.Start;
        bool reached = false;
        status($"{name}으로 경로를 걷고 있습니다.");
        while (elapsed < 55f && !stage.Fell && !reached)
        {
            carry = Mathf.Min(.16f, carry + Time.unscaledDeltaTime * Mathf.Clamp(speed() * .5f, .5f, 4f));
            float budget = Time.realtimeSinceStartup;
            int count = 0;
            while (carry >= MotorStage.StepSeconds && count < 18 && Time.realtimeSinceStartup - budget < .008f)
            {
                carry -= MotorStage.StepSeconds;
                count++;
                var at = Horizontal(stage.Rig.Position);
                if (waypoint < path.Count - 1 && Vector2.Distance(at, path[waypoint]) < .34f) waypoint++;
                follower.Drive(stage, Direction(at, path[waypoint]), elapsed, Vector2.Distance(at, path[waypoint]));
                stage.Advance();
                elapsed += MotorStage.StepSeconds;
                at = Horizontal(stage.Rig.Position);
                traveled += Vector2.Distance(last, at);
                last = at;
                reached = Vector2.Distance(at, map.Goal) < ContinuousMap.GoalRadius + .04f;
                if (stage.Fell || reached) break;
            }
            yield return null;
        }

        string outcome = reached ? "도착" : stage.Fell ? "넘어짐" : "시간 초과";
        complete(new NavigationMotion(reached, $"{name} · {outcome} · 실제 이동 {traveled:F2}단위 · 충돌 {stage.Collisions}회", elapsed));
    }

    MotorModel GetModel(MotorTask kind)
    {
        var ch = CurrentChar;
        var model = models[(int)ch, (int)kind] ?? DataFiles.Load<MotorModel>(ModelName(kind, ch));
        if (!model.Compatible(kind, ch))
            throw new InvalidOperationException($"현재 캐릭터({(ch == CharacterKind.Human ? "사람" : "테크뇽")})·관절 구조와 일치하는 모델이 아닙니다.");
        models[(int)ch, (int)kind] = model;
        return model;
    }

    bool ChoosePolicy(MotorTask kind, MotorSource source, out MotorPolicy policy, out string name)
    {
        policy = null;
        name = "";
        if (source == MotorSource.Prepared)
        {
            policy = new MotorPolicy(kind, CurrentChar);
            name = "기본 추천 버전";
            return true;
        }

        try
        {
            var model = GetModel(kind);
            policy = new MotorPolicy(kind, CurrentChar, model.weights);
            name = $"사용자 학습 버전 ({model.completedPairs}쌍)";
            return true;
        }
        catch (Exception ex)
        {
            view.MotorStatus((kind == MotorTask.Walk ? "걷기" : "점프") + " 사용자 학습 버전을 사용할 수 없습니다. " + ex.Message, "");
            return false;
        }
    }

    static string ModelName(MotorTask kind, CharacterKind ch) =>
        (kind == MotorTask.Walk ? "walk-model-" : "jump-model-") + (ch == CharacterKind.Human ? "human" : "technyong");

    public void SaveSettings()
    {
        if (!view.TryMotorSettings(task, out var values)) return;
        try
        {
            DataFiles.Save($"settings-{task}-{CurrentChar}",
                new MotorPreferences { task = task, character = CurrentChar, values = values, target = view.WalkTarget });
            view.MotorStatus("현재 설정을 저장했습니다.", "");
        }
        catch (Exception ex) { view.MotorStatus("설정 저장 실패. " + ex.Message, ""); }
    }

    public void LoadSettings()
    {
        try
        {
            var saved = DataFiles.Load<MotorPreferences>($"settings-{task}-{CurrentChar}");
            if (!saved.Valid(task, CurrentChar)) throw new InvalidOperationException("설정 버전, 캐릭터 또는 입력 범위가 맞지 않습니다.");
            view.ApplyMotorSettings(saved.values);
            if (task == MotorTask.Walk) view.SetWalkTarget(saved.target);
            view.MotorStatus("설정을 불러왔습니다.", "");
        }
        catch (Exception ex) { view.MotorStatus("설정 불러오기 실패. " + ex.Message, ""); }
    }

    [Serializable]
    sealed class MotorPreferences
    {
        public int version = 2;
        public MotorTask task;
        public CharacterKind character;
        public MotorSettings values;
        public Vector2 target;

        public bool Valid(MotorTask expectedTask, CharacterKind expectedChar) =>
            version == 2 && task == expectedTask && character == expectedChar &&
            SimulationView.ValidMotorSettings(values) && (task != MotorTask.Walk || ValidTarget(target));
    }

    public void TogglePause()
    {
        if (run == RunKind.Idle) return;
        paused = !paused;
        view.MotorControls(true, paused);
        view.MotorStatus(paused ? "일시정지" : detail, Metrics());
    }

    public void Stop()
    {
        if (run == RunKind.Training || run == RunKind.TrainingFinalDemo)
        {
            bool hasModel = replayingTrainedResult ? lastTrainedModel != null : (optimizer != null && optimizer.Pairs > 0);
            FinishTraining("학습을 중지했습니다.", showResultModal: hasModel, demoSuccess: false, demoOutcome: "중지");
        }
        else if (run != RunKind.Idle)
            FinishTrial("중지", false, manualStop: true);
    }

    void FinishTraining(string message, bool showResultModal, bool demoSuccess = false, string demoOutcome = "")
    {
        DisposeBgStage();
        pendingPreviewWeights = null;
        previewPlaying = false;
        run = RunKind.Idle;
        paused = false;
        view.UpdateMotorTrainingProgress(false, 0, 0, 0, maxPreviews, false, "");
        view.MotorControls(false, false);

        var ch = CurrentChar;
        MotorModel saved = null;
        if (replayingTrainedResult && lastTrainedModel != null)
        {
            saved = lastTrainedModel;
        }
        else if (optimizer != null && optimizer.Pairs > 0)
        {
            saved = pendingFinalModel ?? BuildTrainedModel(ch);
            lastTrainedModel = saved;
            lastTrainedTask = task;
            lastTrainedChar = ch;
            lastTrainedStart = start;
            lastTrainedTarget = target;
            lastTrainedSteps = settings.steps;
            lastTrainedEpisodes = episodes;
            lastTrainedSuccesses = successes;
            lastTrainedPairs = optimizer.Pairs;
            lastTrainedSaved = false;
        }
        pendingFinalModel = null;
        replayingTrainedResult = false;

        if (saved == null)
        {
            view.MotorStatus(message + " (2회 이상 학습 시 모델 저장 가능)", "");
            return;
        }

        models[(int)ch, (int)task] = saved;
        string taskKo = task == MotorTask.Walk ? "걷기" : "점프";
        view.MotorStatus($"{taskKo} 학습 완료 · 현재 세션에서 사용자 학습 버전을 사용할 수 있습니다.", "");

        if (!showResultModal) return;

        view.ShowTrainingResultModal(new TrainingResultSummary(
            lastTrainedTask,
            demoSuccess,
            string.IsNullOrEmpty(demoOutcome) ? (demoSuccess ? "성공" : "실패") : demoOutcome,
            lastTrainedEpisodes,
            lastTrainedSuccesses,
            lastTrainedPairs,
            lastTrainedChar == CharacterKind.Human ? "사람모델" : "테크뇽",
            time,
            distance,
            peak,
            stage != null ? stage.Collisions : 0,
            stage != null && stage.Fell,
            canSave: true,
            alreadySaved: lastTrainedSaved,
            saveFileName: ModelName(lastTrainedTask, lastTrainedChar)));
    }

    public bool SaveLastTrainedModel(out string message, out bool ok)
    {
        if (lastTrainedModel == null)
        {
            message = "저장할 학습 모델이 없습니다.";
            ok = false;
            return false;
        }
        try
        {
            string file = ModelName(lastTrainedTask, lastTrainedChar);
            DataFiles.Save(file, lastTrainedModel);
            lastTrainedSaved = true;
            message = $"학습 모델을 파일로 저장했습니다. ({file}.json)";
            view.MotorStatus("사용자 학습 버전을 파일로 저장했습니다.", "");
            ok = true;
            return true;
        }
        catch (Exception ex)
        {
            message = "모델 저장 실패: " + ex.Message;
            view.MotorStatus(message, "");
            ok = false;
            return false;
        }
    }

    public void ReplayLastTrainedModel()
    {
        if (run != RunKind.Idle || lastTrainedModel == null) return;
        task = lastTrainedTask;
        start = lastTrainedStart;
        target = lastTrainedTarget;
        if (settings == null) settings = MotorSettings.Recommended(task, lastTrainedChar);
        settings.steps = Mathf.Clamp(lastTrainedSteps, 40, 2400);
        PreparePracticeStage();
        replayingTrainedResult = true;
        pendingFinalModel = lastTrainedModel;

        var finalPolicy = new MotorPolicy(task, lastTrainedChar, (float[])lastTrainedModel.weights.Clone());
        if (task == MotorTask.Walk) walk = finalPolicy;
        else jump = finalPolicy;

        run = RunKind.TrainingFinalDemo;
        view.SetMotorSpeed(Mathf.Min(view.MotorSpeed, 2f));
        view.MotorControls(true, false);
        view.SetPanelCollapsed(true);
        ResetTrial(Direction(start, target));
        UpdateTrainingProgressUi(true);
        Report("최종 학습 모델 다시 시연 중");
    }

    MotorModel BuildTrainedModel(CharacterKind ch)
    {
        var saved = optimizer.Model(task, ch);
        saved.trainingStart = start;
        saved.trainingGoal = target;
        saved.maxEpisodeTicks = settings.steps;
        return saved;
    }

    void Update()
    {
        if (!visible || stage == null) return;
        var mouse = Mouse.current;
        if (mouse != null)
        {
            var cursor = mouse.position.ReadValue();
            bool overControls = view.IsOverCameraControls(cursor) || view.ModalOpen;
            bool pickingWalk = !externalNavigation && run == RunKind.Idle && !isCourseMode &&
                               task == MotorTask.Walk && view.PickingWalkingGoal;
            bool editingCourse = !externalNavigation && run == RunKind.Idle && isCourseMode &&
                                 view.EditingCourseMap && !view.PanelCollapsed;
            bool clickMode = pickingWalk || editingCourse;

            stage.Camera.Update(mouse, !overControls, !clickMode);
            if (!overControls && clickMode && stage.Camera.ConsumeClick(out var clickPos))
            {
                if (pickingWalk) PickWalkTarget(clickPos);
                else if (editingCourse && stage.Camera.TryRay(clickPos, out var ray) && stage.TryFloor(ray, out var point))
                {
                    bool changed = courseEditor.Click(point, stage.PickObstacle(ray), out string message);
                    UpdateCourseEditor(changed, message);
                }
            }
        }
        if (externalNavigation || run == RunKind.Idle || paused) return;

        float frame = Time.unscaledDeltaTime;

        if (run == RunKind.Training)
        {
            // 1) 화면 표시용 중간 장면 재생(최대 10회): 백그라운드 학습과 독립적으로 부드럽게 재생
            if (!previewPlaying && pendingPreviewWeights != null && previewShown < maxPreviews)
            {
                StartPreviewScene(pendingPreviewEp, pendingPreviewWeights);
                pendingPreviewWeights = null;
            }
            if (previewPlaying)
            {
                accumulator = Mathf.Min(.20f, accumulator + frame * view.MotorSpeed);
                float visBudget = Time.realtimeSinceStartup;
                int visSteps = 0;
                while (accumulator >= MotorStage.StepSeconds && previewPlaying && visSteps < 16 && Time.realtimeSinceStartup - visBudget < .004f)
                {
                    accumulator -= MotorStage.StepSeconds;
                    StepPreviewScene();
                    visSteps++;
                }
            }

            // 2) 백그라운드 고속 학습 씬(bgStage): 화면 재생 도중에도 멈추지 않고 계속 다음 에피소드 학습
            float bgBudget = Time.realtimeSinceStartup;
            int bgSteps = 0;
            while (run == RunKind.Training && bgStage != null && bgSteps < MaxBgTicksPerFrame &&
                   Time.realtimeSinceStartup - bgBudget < BgStepBudgetSeconds)
            {
                StepBackgroundTraining();
                bgSteps++;
            }

            renderTimer += frame;
            if (run == RunKind.Training && renderTimer >= .08f)
            {
                renderTimer = 0f;
                UpdateTrainingProgressUi(false);
                Report(previewPlaying
                    ? $"백그라운드 학습 중 ({episodes}/{(settings.episodes == 0 ? "계속" : settings.episodes.ToString())}회) · 중간 장면 {previewShown}/{maxPreviews} (#{previewEpisodeIndex})"
                    : $"백그라운드 고속 학습 중 ({episodes}/{(settings.episodes == 0 ? "계속" : settings.episodes.ToString())}회) · 중간 장면 {previewShown}/{maxPreviews}");
            }
            return;
        }

        // 시연 / 최종 학습 결과 시연 / 최종 장애물 코스
        accumulator = Mathf.Min(.24f, accumulator + frame * view.MotorSpeed);
        float budget = Time.realtimeSinceStartup;
        int simulated = 0;
        while (accumulator >= MotorStage.StepSeconds && run != RunKind.Idle)
        {
            accumulator -= MotorStage.StepSeconds;
            Step();
            simulated++;
            if (simulated >= 22 || Time.realtimeSinceStartup - budget > .009f) break;
        }

        renderTimer += frame;
        if (run != RunKind.Idle && renderTimer >= .10f)
        {
            renderTimer = 0;
            if (run == RunKind.TrainingFinalDemo) UpdateTrainingProgressUi(true);
            Report(detail);
        }
    }

    void StepPreviewScene()
    {
        var rig = stage.Rig;
        var position = Horizontal(rig.Position);
        bool jumpTask = task == MotorTask.Jump;
        Vector2 heading = jumpTask ? Direction(start, target) : Direction(position, target);
        MotorPolicy controller = jumpTask ? jump : walk;
        controller.Drive(stage, heading, time, Vector2.Distance(position, target));

        stage.Advance();
        ticks++;
        time = ticks * MotorStage.StepSeconds;
        position = Horizontal(rig.Position);
        distance += Vector2.Distance(previous, position);
        previous = position;
        peak = Mathf.Max(peak, rig.Position.y);

        if (jumpTask)
        {
            float along = Vector2.Dot(position - new Vector2(JumpGoalPoint.x, JumpDemoZ), Vector2.up);
            float clearanceThreshold = CurrentChar == CharacterKind.Technyong ? .20f : .31f;
            airborne |= (rig.FeetBottom > RunningCourse.HurdleHeight * .55f || rig.Position.y > rig.StandingHeight + .06f) && Mathf.Abs(along) < .65f;
            bool landed = airborne && along > clearanceThreshold && rig.Upright > .64f &&
                (rig.FootGrounded(0, stage) || rig.FootGrounded(1, stage));
            landingTicks = landed ? landingTicks + 1 : 0;
            if (landingTicks >= 6) jumped = true;
        }

        bool success = jumpTask ? jumped : Vector2.Distance(position, target) < .35f;
        if (stage.Fell || ticks >= settings.steps || success)
            previewPlaying = false;
    }

    void StepBackgroundTraining()
    {
        var rig = bgStage.Rig;
        var position = Horizontal(rig.Position);
        bool jumpTask = task == MotorTask.Jump;
        Vector2 heading = jumpTask ? Direction(start, target) : Direction(position, target);
        float remainingBefore = Vector2.Distance(position, target);

        bgPolicy.Drive(bgStage, heading, bgTime, remainingBefore);
        bgStage.Advance();
        bgTicks++;
        bgTime = bgTicks * MotorStage.StepSeconds;
        position = Horizontal(rig.Position);
        bgPrevious = position;
        float newPeak = Mathf.Max(bgPeak, rig.Position.y);

        float forwardSpeed = Vector2.Dot(Horizontal(rig.Torso.linearVelocity), heading);
        bgReward += settings.progress * (remainingBefore - Vector2.Distance(position, target)) +
            Mathf.Max(0f, rig.Upright) * settings.balance * MotorStage.StepSeconds +
            rig.Effort * settings.effort * MotorStage.StepSeconds;
        if (!jumpTask)
        {
            bgReward += Mathf.Max(0f, forwardSpeed) * (settings.progress * .12f) * MotorStage.StepSeconds;
            bgReward -= Mathf.Max(0f, -forwardSpeed) * (settings.progress * .30f) * MotorStage.StepSeconds;
        }
        else
        {
            bgReward += settings.height * (newPeak - bgPeak);
        }
        bgPeak = newPeak;

        if (jumpTask)
        {
            float along = Vector2.Dot(position - new Vector2(JumpGoalPoint.x, JumpDemoZ), Vector2.up);
            float clearanceThreshold = CurrentChar == CharacterKind.Technyong ? .20f : .31f;
            bgAirborne |= (rig.FeetBottom > RunningCourse.HurdleHeight * .55f || rig.Position.y > rig.StandingHeight + .06f) && Mathf.Abs(along) < .65f;
            bool landed = bgAirborne && along > clearanceThreshold && rig.Upright > .64f &&
                (rig.FootGrounded(0, bgStage) || rig.FootGrounded(1, bgStage));
            bgLandingTicks = landed ? bgLandingTicks + 1 : 0;
            if (bgLandingTicks >= 6) bgJumped = true;
        }

        bool success = jumpTask ? bgJumped : Vector2.Distance(position, target) < .35f;
        if (!bgStage.Fell && bgTicks < settings.steps && !success) return;

        bool epSuccess = !bgStage.Fell && success;
        if (bgStage.Fell) bgReward += settings.fall;
        else if (jumpTask && !epSuccess)
        {
            if (bgStage.HurdleContact) bgReward += settings.fall * .25f;
            if (bgAirborne && Horizontal(bgStage.Rig.Position).y > JumpDemoZ + .31f && bgStage.Rig.Upright <= .64f)
                bgReward += settings.fall * .35f;
        }
        if (epSuccess) bgReward += jumpTask ? settings.landing : 5f;

        optimizer.Observe(bgReward);
        reward = bgReward;
        episodes++;
        if (epSuccess) successes++;

        // 백그라운드 학습이 목표 에피소드에 도달하면 남은 중간 장면을 기다리지 않고 즉시 최종 모델 시연으로 전환한다.
        if (settings.episodes > 0 && episodes >= settings.episodes)
        {
            var trained = BuildTrainedModel(CurrentChar);
            models[(int)CurrentChar, (int)task] = trained;
            StartTrainingFinalDemo(trained);
            return;
        }

        var nextWeights = BeginBackgroundEpisode();
        int nextEpNum = episodes + 1;
        if (previewShown < maxPreviews && nextEpNum >= nextPreviewEpisode)
        {
            pendingPreviewWeights = (float[])nextWeights.Clone();
            pendingPreviewEp = nextEpNum;
            nextPreviewEpisode = nextEpNum + previewInterval;
        }
    }

    void Step()
    {
        var rig = stage.Rig;
        var position = Horizontal(rig.Position);
        bool jumpTask = run == RunKind.JumpDemo || (run == RunKind.TrainingFinalDemo && task == MotorTask.Jump);
        Vector2 heading = jumpTask ? Direction(start, target) : Direction(position, target);
        MotorPolicy controller = jumpTask ? jump : walk;
        float localTime = time;
        bool settling = false, postLand = false;
        float targetDistance = Vector2.Distance(position, target);

        bool hasPendingCrossing = run == RunKind.Course && nextCrossingIndex < crossings.Count;
        HurdleCrossing activeCrossing = hasPendingCrossing ? crossings[nextCrossingIndex] : default;

        if (run == RunKind.Course)
        {
            Vector2 waypoint = route[nextWaypoint];
            bool atLaunchWaypoint = hasPendingCrossing && nextWaypoint == activeCrossing.LaunchWaypointIndex;
            float threshold = atLaunchWaypoint ? .035f : .34f;
            if (jumpStarted < 0f && !atLaunchWaypoint && nextWaypoint < route.Count - 1 &&
                Vector2.Distance(position, waypoint) <= threshold)
            {
                nextWaypoint++;
                waypoint = route[nextWaypoint];
                atLaunchWaypoint = hasPendingCrossing && nextWaypoint == activeCrossing.LaunchWaypointIndex;
                threshold = atLaunchWaypoint ? .035f : .28f;
            }
            Vector2 desiredHeading = Direction(position, waypoint);
            float maxTurnDeg = (CurrentChar == CharacterKind.Human ? 140f : 220f) * MotorStage.StepSeconds;
            float angleDelta = Vector2.SignedAngle(smoothHeading, desiredHeading);
            float clampedTurn = Mathf.Clamp(angleDelta, -maxTurnDeg, maxTurnDeg) * Mathf.Deg2Rad;
            float cs = Mathf.Cos(clampedTurn), sn = Mathf.Sin(clampedTurn);
            smoothHeading = new Vector2(smoothHeading.x * cs - smoothHeading.y * sn, smoothHeading.x * sn + smoothHeading.y * cs).normalized;
            heading = smoothHeading;
            targetDistance = Vector2.Distance(position, waypoint);

            bool inLaunchZone = false;
            if (atLaunchWaypoint)
            {
                Vector2 relLaunch = position - activeCrossing.Approach;
                float alongLaunch = Vector2.Dot(relLaunch, activeCrossing.Direction);
                float perpLaunch = Mathf.Abs(Vector2.Dot(relLaunch, new Vector2(-activeCrossing.Direction.y, activeCrossing.Direction.x)));
                float perpMax = CurrentChar == CharacterKind.Human ? .48f : .36f;
                inLaunchZone = targetDistance <= threshold || (alongLaunch >= -.03f && alongLaunch <= .12f && perpLaunch <= perpMax);
            }

            if (hasPendingCrossing && !jumped && settleStarted < 0f && inLaunchZone)
            {
                settleStarted = time;
                jumpCenter = activeCrossing.Center;
                jumpDir = activeCrossing.Direction;
                smoothHeading = jumpDir;
            }
            if (hasPendingCrossing && !jumped && settleStarted >= 0f && jumpStarted < 0f)
            {
                settling = true;
                heading = jumpDir;
                detail = "점프 전 자세 안정화";

                Vector2 bodyFwd = Horizontal(rig.Torso.rotation * Vector3.forward);
                float yawErr = bodyFwd.sqrMagnitude > .001f ? Vector2.Angle(bodyFwd.normalized, jumpDir) : 0f;
                float maxYaw = CurrentChar == CharacterKind.Technyong ? 5f : 8f;
                float maxVel = CurrentChar == CharacterKind.Technyong ? .12f : .16f;
                bool stable = rig.Upright > .92f && yawErr < maxYaw && Horizontal(rig.Torso.linearVelocity).magnitude < maxVel &&
                    rig.FootGrounded(0, stage) && rig.FootGrounded(1, stage);
                if ((time - settleStarted >= .34f && stable) || time - settleStarted >= 1.15f)
                {
                    jumpStarted = time;
                    airborne = false;
                    settling = false;
                }
            }

            if (jumpStarted >= 0f && !jumped)
            {
                detail = "낮은 허들 · 점프 제어";
                controller = jump;
                localTime = time - jumpStarted;
                heading = jumpDir;
            }
            else if (!settling && walkResumed > time)
            {
                settling = true;
                postLand = true;
                heading = jumpDir;
                smoothHeading = jumpDir;
                detail = "착지 후 자세 안정화";
                float speed = Horizontal(rig.Torso.linearVelocity).magnitude;
                if (speed <= .35f && walkResumed - time <= .12f)
                    walkResumed = time;
            }
            else if (!settling)
            {
                if (walkResumed > 0f) localTime = time - walkResumed + .45f;
                detail = walk != null && walk.RunningGait ? "경로를 따라 달리는 중" : "경로를 따라 걷는 중";
            }
        }

        if (settling)
        {
            float fwdVel = Vector2.Dot(Horizontal(rig.Torso.linearVelocity), heading);
            if (postLand)
            {
                float brakeLean = CurrentChar == CharacterKind.Human
                    ? Mathf.Clamp(-.02f - fwdVel * .10f, -.14f, .04f)
                    : .02f;
                rig.Drive(RecoverStance, heading, brakeLean, 1.6f);
            }
            else rig.Drive(NeutralStance, heading, Mathf.Clamp(-fwdVel * .22f, -.12f, .04f));
        }
        else
        {
            float driveDistance = targetDistance;
            if (run == RunKind.Course)
            {
                if (hasPendingCrossing && nextWaypoint == activeCrossing.LaunchWaypointIndex)
                {
                    driveDistance = Mathf.Max(targetDistance, .65f);
                }
                else if (nextWaypoint < route.Count - 1)
                {
                    // 급커브(코너) 진입 전 자동으로 보행 감속해 장애물 모서리 충돌 및 전도를 방지한다.
                    Vector2 nextDir = Direction(route[nextWaypoint], route[nextWaypoint + 1]);
                    float turnDot = Vector2.Dot(Direction(position, route[nextWaypoint]), nextDir);
                    float slowRadius = CurrentChar == CharacterKind.Human ? 2.25f : 1.55f;
                    if (targetDistance < slowRadius && turnDot < .85f)
                        driveDistance = Mathf.Min(targetDistance, Mathf.Lerp(.32f, 1.15f, Mathf.Clamp01((turnDot + .2f) / 1.05f)));
                }
            }
            controller.Drive(stage, heading, localTime, driveDistance);
        }

        stage.Advance();
        ticks++;
        time = ticks * MotorStage.StepSeconds;
        position = Horizontal(rig.Position);
        distance += Vector2.Distance(previous, position);
        previous = position;
        peak = Mathf.Max(peak, rig.Position.y);

        if (jumpTask || (run == RunKind.Course && jumpStarted >= 0f && !jumped))
        {
            Vector2 markCenter = jumpTask ? new Vector2(JumpGoalPoint.x, JumpDemoZ) : jumpCenter;
            Vector2 markDir = jumpTask ? Vector2.up : jumpDir;
            float along = Vector2.Dot(position - markCenter, markDir);
            float clearanceThreshold = CurrentChar == CharacterKind.Technyong ? .20f : .31f;
            airborne |= (rig.FeetBottom > RunningCourse.HurdleHeight * .55f || rig.Position.y > rig.StandingHeight + .06f) && Mathf.Abs(along) < .65f;
            bool landed = airborne && along > clearanceThreshold && rig.Upright > .64f &&
                (rig.FootGrounded(0, stage) || rig.FootGrounded(1, stage));
            landingTicks = landed ? landingTicks + 1 : 0;
            if (landingTicks >= 6)
            {
                if (run == RunKind.Course)
                {
                    nextCrossingIndex++;
                    jumpStarted = settleStarted = -1f;
                    airborne = false;
                    landingTicks = 0;
                    walkResumed = time + (CurrentChar == CharacterKind.Human ? .34f : .22f);
                    walk?.Reset();
                    nextWaypoint = Mathf.Min(activeCrossing.LaunchWaypointIndex + 2, route.Count - 1);
                    if (nextCrossingIndex >= crossings.Count) jumped = true;
                }
                else
                {
                    jumped = true;
                }
            }
        }

        bool allHurdlesCleared = crossings.Count == 0 || (jumped && nextCrossingIndex >= crossings.Count);
        bool success = run == RunKind.Course ? allHurdlesCleared && Vector2.Distance(position, target) < .38f :
            jumpTask ? jumped : Vector2.Distance(position, target) < .35f;
        bool timeout = run == RunKind.Course ? time >= 65f : ticks >= settings.steps;
        bool jumpFailed = (run == RunKind.Course && jumpStarted >= 0f && !jumped && time - jumpStarted > 2.8f);
        if (stage.Fell || timeout || success || jumpFailed)
        {
            string result = stage.Fell ? "넘어짐" : success ? "성공" : jumpFailed ? "점프 구간 실패" : "시간 초과";
            if (run == RunKind.TrainingFinalDemo)
                FinishTraining($"학습 완료 ({episodes}회)", showResultModal: true, demoSuccess: !stage.Fell && success, demoOutcome: result);
            else
                FinishTrial(result, !stage.Fell && success);
        }
    }

    void FinishTrial(string outcome, bool success, bool manualStop = false)
    {
        bool course = run == RunKind.Course;
        bool hadHurdles = crossings.Count > 0;
        run = RunKind.Idle;
        paused = false;
        view.MotorControls(false, false);

        string failDetail = outcome;
        if (course && !success && hadHurdles && nextCrossingIndex == 0 && jumpStarted < 0f && outcome != "넘어짐")
            failDetail = $"{outcome} (점프 지점 미도달)";

        string result = course ? $"목적지 도착 {(success ? "성공" : "실패")} · {failDetail}" : "시연 결과 · " + outcome;
        view.MotorStatus(result, Metrics() + (course && !string.IsNullOrEmpty(transferNote) ? "\n" + transferNote : ""));

        if (course && !manualStop)
        {
            string jumpText = !hadHurdles
                ? "허들 없음"
                : (crossings.Count > 1
                    ? (nextCrossingIndex >= crossings.Count ? $"성공 ({crossings.Count}/{crossings.Count})" : $"미완료 ({nextCrossingIndex}/{crossings.Count})")
                    : (jumped || nextCrossingIndex >= crossings.Count ? "성공" : "실패"));

            view.ShowCourseResultModal(new CourseResultSummary(
                success,
                success ? "" : failDetail,
                time,
                distance,
                stage != null ? stage.Collisions : 0,
                jumpText,
                CurrentChar == CharacterKind.Human ? "사람 (휴머노이드)" : "테크뇽 (SD 드래곤)",
                courseWalkLabel ?? "기본 추천 버전",
                courseJumpLabel ?? "기본 추천 버전",
                courseNavLabel ?? "일반 탐색",
                transferNote));
        }
    }

    string Metrics()
    {
        string score = (run == RunKind.Training || run == RunKind.TrainingFinalDemo ||
                        (optimizer != null && run == RunKind.Idle && sources != null && sources.StartsWith("Unity")))
            ? $"백그라운드 학습: 완료 {episodes} / {(settings.episodes == 0 ? "계속" : settings.episodes.ToString())}회  ·  성공 {successes}회  ·  정책 갱신 {optimizer.Pairs}회\n" +
              $"화면 재생: {(run == RunKind.TrainingFinalDemo ? "최종 모델 결과 시연" : $"중간 장면 {previewShown}/{maxPreviews}회")}  ·  최근 보상 {reward:F2}\n"
            : "";
        string jumpResult = stage != null && stage.HasHurdle
            ? (crossings.Count > 1
                ? $"  ·  점프 {(nextCrossingIndex >= crossings.Count ? "성공" : $"{nextCrossingIndex}/{crossings.Count}")}"
                : $"  ·  점프 {(jumped || (crossings.Count > 0 && nextCrossingIndex >= crossings.Count) ? "성공" : "미완료")}")
            : "";
        string gaitLabel = (walk != null && (run == RunKind.WalkDemo || run == RunKind.Course || run == RunKind.Training || run == RunKind.TrainingFinalDemo))
            ? $"  ·  {(walk.RunningGait ? "달리기" : "걷기")}" : "";
        return $"{score}시간 {time:F2}초  ·  이동 거리 {distance:F2}  ·  최고 몸통 {peak:F2}{gaitLabel}\n" +
            $"장애물 충돌 {(stage != null ? stage.Collisions : 0)}회  ·  넘어짐 {(stage != null && stage.Fell ? 1 : 0)}회{jumpResult}\n{sources}";
    }

    void Report(string status)
    {
        detail = status;
        view.MotorStatus(status, Metrics());
    }

    static Vector2 Horizontal(Vector3 point) => new Vector2(point.x, point.z);

    static Vector2 Direction(Vector2 from, Vector2 to)
    {
        Vector2 delta = to - from;
        return delta.sqrMagnitude < .000001f ? Vector2.up : delta.normalized;
    }
}
