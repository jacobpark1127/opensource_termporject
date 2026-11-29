using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class MotorSimulation : MonoBehaviour
{
    enum RunKind { Idle, Training, WalkDemo, JumpDemo, Course }
    const int WalkSize = 10, JumpWidth = 8, JumpDepth = 10;
    const float JumpDemoZ = 4.8f;
    static readonly Vector2 WalkStart = new Vector2(5, 2.3f);
    static readonly Vector2 JumpStartPoint = new Vector2(4, JumpDemoZ - .52f);
    static readonly Vector2 JumpGoalPoint = new Vector2(4, JumpDemoZ + .55f);
    static readonly float[] NeutralStance = new float[MotorRig.JointCount];
    readonly MotorModel[] models = new MotorModel[2];

    SimulationApp app;
    SimulationView view;
    GameObject avatar;
    Shader shader;
    MotorStage stage;
    RunKind run;
    MotorTask task;
    MotorSettings settings;
    MotorOptimizer optimizer;
    MotorPolicy walk, jump;
    bool paused, visible, externalNavigation, jumped, airborne;
    int episodes, successes, ticks, landingTicks, nextWaypoint, launchIndex;
    float time, accumulator, reward, distance, peak, delay, renderTimer, jumpStarted, settleStarted, walkResumed, hurdleZ;
    Vector2 start, target, previous;
    List<Vector2> route;
    string detail, sources, transferNote;
    public bool Active => visible;

    public void Initialize(SimulationApp app, SimulationView view, GameObject avatar, Shader shader)
    {
        this.app = app;
        this.view = view;
        this.avatar = avatar;
        this.shader = shader;
    }

    public void Open(MotorTask selected, bool course = false)
    {
        Close();
        visible = true;
        task = selected;
        if (course)
        {
            var map = RunningCourse.CreateMap();
            PrepareCourseStage(map);
            stage.Reset(map.Start, Vector2.up);
        }
        else
        {
            start = task == MotorTask.Walk ? WalkStart : JumpStartPoint;
            target = task == MotorTask.Walk ? new Vector2(5, 8) : JumpGoalPoint;
            PreparePracticeStage();
            stage.Reset(start, Direction(start, target));
        }
        view.ShowMotor(selected, course);
        view.MotorStatus("설정을 선택하고 실행하세요.", "");
    }

    public void Close()
    {
        if (run == RunKind.Training) FinishTraining("화면을 닫아 학습을 중지했습니다.", false);
        run = RunKind.Idle;
        visible = paused = externalNavigation = false;
        stage?.Dispose();
        stage = null;
    }

    void OnDestroy() => stage?.Dispose();

    void PreparePracticeStage()
    {
        stage?.Dispose();
        stage = new MotorStage(avatar, shader, task == MotorTask.Walk ? WalkSize : JumpWidth,
            task == MotorTask.Walk ? WalkSize : JumpDepth);
        stage.Mark(start, false);
        stage.Mark(target, true);
        if (task == MotorTask.Jump) stage.Hurdle(new Vector2(JumpStartPoint.x, JumpDemoZ), 1.8f);
    }

    void PrepareCourseStage(ContinuousMap map)
    {
        stage?.Dispose();
        stage = new MotorStage(avatar, shader, map.Width, map.Depth);
        stage.AddMapObstacles(map);
        stage.Hurdle(new Vector2(5, RunningCourse.HurdleZ), 3.06f);
        stage.Mark(map.Start, false);
        stage.Mark(map.Goal, true);
    }

    public bool PickWalkTarget(Vector2 screen)
    {
        if (!visible || run != RunKind.Idle || stage == null || !stage.Camera.TryRay(screen, out var ray) ||
            !new Plane(Vector3.up, Vector3.zero).Raycast(ray, out float hit)) return false;
        var point = ray.GetPoint(hit);
        if (!ValidTarget(new Vector2(point.x, point.z))) return false;
        view.SetWalkTarget(new Vector2(point.x, point.z));
        view.MotorStatus("걷기 목적지를 입력란에 반영했습니다.", "");
        return true;
    }

    public void ToggleCamera() => stage?.Camera.ToggleTop();
    public void ResetCamera() => stage?.Camera.Reset();

    public void StartTraining()
    {
        if (run != RunKind.Idle || !view.TryMotorSettings(task, out settings)) return;
        start = task == MotorTask.Walk ? WalkStart : JumpStartPoint;
        target = task == MotorTask.Walk ? view.WalkTarget : JumpGoalPoint;
        if (!CheckTarget()) return;
        PreparePracticeStage();
        optimizer = new MotorOptimizer(settings);
        episodes = successes = 0;
        run = RunKind.Training;
        sources = "Unity 물리 학습 · 연속 관절 정책";
        view.SetMotorSpeed(settings.speed);
        view.MotorControls(true, false);
        BeginEpisode();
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

    void BeginEpisode()
    {
        delay = 0;
        ResetTrial(Direction(start, target));
        var candidate = new MotorPolicy(task, optimizer.Candidate());
        if (task == MotorTask.Walk) walk = candidate;
        else jump = candidate;
        Report("새 에피소드 · 출발");
    }

    void ResetTrial(Vector2 heading)
    {
        previous = start;
        stage.Reset(start, heading);
        paused = airborne = jumped = false;
        time = distance = reward = accumulator = renderTimer = 0f;
        jumpStarted = settleStarted = -1f;
        walkResumed = 0;
        peak = MotorRig.StandingHeight;
        ticks = landingTicks = 0;
    }

    public void Demonstrate()
    {
        if (run != RunKind.Idle || !view.TryMotorDemoSteps(out int steps)) return;
        settings = MotorSettings.Recommended(task);
        settings.steps = steps;
        if (!ChoosePolicy(task, view.MotorDemoSource, out var chosen, out sources)) return;
        start = task == MotorTask.Walk ? WalkStart : JumpStartPoint;
        target = task == MotorTask.Walk ? view.WalkTarget : JumpGoalPoint;
        if (!CheckTarget()) return;
        PreparePracticeStage();
        run = task == MotorTask.Walk ? RunKind.WalkDemo : RunKind.JumpDemo;
        if (task == MotorTask.Walk) walk = chosen;
        else jump = chosen;
        view.SetMotorSpeed(1f);
        view.MotorControls(true, false);
        ResetTrial(Direction(start, target));
        Report("물리 시연 중");
    }

    public void StartCourse()
    {
        if (run != RunKind.Idle) return;
        if (!ChoosePolicy(MotorTask.Walk, view.CourseWalkSource, out walk, out string walkName) ||
            !ChoosePolicy(MotorTask.Jump, view.CourseJumpSource, out jump, out string jumpName)) return;
        var map = RunningCourse.CreateMap();
        string navName;
        try
        {
            if (view.CourseLearnedNav)
            {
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
                if (!RunningCourse.WithHurdle(map, navPath, out route, out launchIndex))
                {
                    view.MotorStatus("학습 경로가 필수 점프 구간의 접근·착지 지점과 안전하게 연결되지 않습니다.", transferNote);
                    return;
                }
                navName = "학습 정책 " + SimulationView.LearningNames[(int)nav.method];
            }
            else
            {
                transferNote = "";
                var method = view.CourseSearch;
                if (!RunningCourse.PreparedRoute(map, method, out route, out launchIndex))
                {
                    view.MotorStatus("선택한 알고리즘으로 점프 구간을 포함하는 경로를 찾지 못했습니다.", "");
                    return;
                }
                navName = "일반 탐색 " + SimulationView.SearchNames[(int)method];
            }
        }
        catch (Exception ex) { view.MotorStatus("길찾기 정책을 읽을 수 없습니다. " + ex.Message, ""); return; }

        start = map.Start;
        target = map.Goal;
        nextWaypoint = 1;
        hurdleZ = RunningCourse.HurdleZ;
        sources = $"걷기: {walkName} / 점프: {jumpName}\n길찾기: {navName}";
        PrepareCourseStage(map);
        stage.DrawRoute(route);
        run = RunKind.Course;
        ResetTrial(Direction(start, route[1]));
        view.SetMotorSpeed(1f);
        view.MotorControls(true, false);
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
        MotorPolicy walker;
        string name;
        try
        {
            var model = source == MotorSource.Learned ? GetModel(MotorTask.Walk) : null;
            walker = new MotorPolicy(MotorTask.Walk, model?.weights);
            name = model == null ? "준비 관절 걷기" : "학습 관절 걷기";
        }
        catch (Exception ex)
        {
            complete(new NavigationMotion(false, "관절 걷기 모델을 사용할 수 없습니다. " + ex.Message, 0));
            yield break;
        }

        Close();
        visible = externalNavigation = true;
        stage = new MotorStage(avatar, shader, map.Width, map.Depth);
        stage.AddMapObstacles(map);
        stage.DrawRoute(path);
        stage.Mark(map.Start, false);
        stage.Mark(map.Goal, true);
        stage.Reset(path[0], Direction(path[0], path[1]));
        int index = 1;
        float elapsed = 0, carry = 0, traveled = 0;
        Vector2 last = path[0];
        bool reached = false;
        status(name + " · 길찾기 지점의 방향을 관절에 전달합니다.");
        while (elapsed < 45f && !stage.Fell && !reached)
        {
            carry = Mathf.Min(.15f, carry + Time.unscaledDeltaTime * Mathf.Clamp(speed() / 3f, .25f, 4f));
            int budget = 14;
            while (budget-- > 0 && carry >= MotorStage.StepSeconds && !stage.Fell && !reached)
            {
                var at = Horizontal(stage.Rig.Position);
                if (Vector2.Distance(at, path[index]) < .31f)
                {
                    if (index == path.Count - 1) { reached = true; break; }
                    index++;
                }
                walker.Drive(stage, Direction(at, path[index]), elapsed, Vector2.Distance(at, path[index]));
                stage.Advance();
                carry -= MotorStage.StepSeconds;
                elapsed += MotorStage.StepSeconds;
                at = Horizontal(stage.Rig.Position);
                traveled += Vector2.Distance(last, at);
                last = at;
            }
            yield return null;
        }

        string outcome = reached ? "도착" : stage.Fell ? "넘어짐" : "시간 초과";
        complete(new NavigationMotion(reached, $"{name} · {outcome} · 실제 이동 {traveled:F2}단위 · 충돌 {stage.Collisions}회", elapsed));
    }

    MotorModel GetModel(MotorTask kind)
    {
        var model = models[(int)kind] ?? DataFiles.Load<MotorModel>(ModelName(kind));
        if (!model.Compatible(kind)) throw new InvalidOperationException("학습 방식 또는 관절 구조가 일치하지 않습니다.");
        models[(int)kind] = model;
        return model;
    }

    bool ChoosePolicy(MotorTask kind, MotorSource source, out MotorPolicy policy, out string name)
    {
        policy = null;
        name = "";
        if (source == MotorSource.Prepared)
        {
            policy = new MotorPolicy(kind);
            name = "준비 제어기";
            return true;
        }

        try
        {
            var model = GetModel(kind);
            policy = new MotorPolicy(kind, model.weights);
            name = $"학습 정책 ({model.completedPairs}쌍)";
            return true;
        }
        catch (Exception ex)
        {
            view.MotorStatus((kind == MotorTask.Walk ? "걷기" : "점프") + " 학습 모델을 사용할 수 없습니다. " + ex.Message, "");
            return false;
        }
    }

    static string ModelName(MotorTask kind) => kind == MotorTask.Walk ? "walk-model" : "jump-model";

    public void SaveSettings()
    {
        if (!view.TryMotorSettings(task, out var values)) return;
        try
        {
            DataFiles.Save("settings-" + task, new MotorPreferences { task = task, values = values, target = view.WalkTarget });
            view.MotorStatus("현재 설정을 저장했습니다.", "");
        }
        catch (Exception ex) { view.MotorStatus("설정 저장 실패. " + ex.Message, ""); }
    }

    public void LoadSettings()
    {
        try
        {
            var saved = DataFiles.Load<MotorPreferences>("settings-" + task);
            if (!saved.Valid(task)) throw new InvalidOperationException("설정 버전 또는 입력 범위가 맞지 않습니다.");
            view.ApplyMotorSettings(saved.values);
            if (task == MotorTask.Walk) view.SetWalkTarget(saved.target);
            view.MotorStatus("설정을 불러왔습니다.", "");
        }
        catch (Exception ex) { view.MotorStatus("설정 불러오기 실패. " + ex.Message, ""); }
    }

    [Serializable]
    sealed class MotorPreferences
    {
        public int version = 1;
        public MotorTask task;
        public MotorSettings values;
        public Vector2 target;

        public bool Valid(MotorTask expected) => version == 1 && task == expected &&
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
        if (run == RunKind.Training) FinishTraining("학습을 중지했습니다.", true);
        else if (run != RunKind.Idle) FinishTrial("중지", false);
    }

    void FinishTraining(string message, bool offerSave)
    {
        run = RunKind.Idle;
        paused = false;
        view.MotorControls(false, false);
        if (optimizer.Pairs == 0)
        {
            view.MotorStatus(message + " 두 에피소드가 완료되면 정책을 저장할 수 있습니다.", Metrics());
            return;
        }

        var saved = optimizer.Model(task);
        saved.trainingStart = start;
        saved.trainingGoal = target;
        saved.maxEpisodeTicks = settings.steps;
        models[(int)task] = saved;
        view.MotorStatus(message + " 현재 세션에서 학습 정책을 선택할 수 있습니다.", Metrics());
        if (!offerSave) return;
        view.Confirm("현재까지 학습한 모델을 파일로 저장하시겠습니까? 같은 종류의 저장 모델은 교체됩니다.",
            "저장", "저장 안 함", () =>
            {
                try
                {
                    DataFiles.Save(ModelName(saved.task), saved);
                    view.MotorStatus("학습 모델을 저장했습니다. 시연 또는 최종 코스에서 선택할 수 있습니다.", Metrics());
                }
                catch (Exception ex) { view.MotorStatus("모델 저장 실패. " + ex.Message, Metrics()); }
            });
    }

    void Update()
    {
        if (!visible || stage == null) return;
        var mouse = Mouse.current;
        if (mouse != null)
        {
            var cursor = mouse.position.ReadValue();
            bool overControls = view.IsOverCameraControls(cursor) || view.ModalOpen;
            stage.Camera.Update(mouse, !overControls);
            if (!externalNavigation && run == RunKind.Idle && task == MotorTask.Walk && view.PickingWalkingGoal &&
                !overControls && mouse.leftButton.wasPressedThisFrame) PickWalkTarget(cursor);
        }
        if (externalNavigation || run == RunKind.Idle || paused) return;

        float frame = Time.unscaledDeltaTime;
        if (delay > 0)
        {
            delay -= frame;
            if (delay <= 0) BeginEpisode();
            return;
        }

        accumulator = Mathf.Min(.24f, accumulator + frame * view.MotorSpeed);
        float budget = Time.realtimeSinceStartup;
        int simulated = 0;
        while (accumulator >= MotorStage.StepSeconds && run != RunKind.Idle && delay <= 0)
        {
            accumulator -= MotorStage.StepSeconds;
            Step();
            simulated++;
            if (simulated >= 22 || Time.realtimeSinceStartup - budget > .009f) break;
        }

        renderTimer += frame;
        if (run != RunKind.Idle && delay <= 0 && renderTimer >= .12f)
        {
            renderTimer = 0;
            Report(detail);
        }
    }

    void Step()
    {
        var rig = stage.Rig;
        var position = Horizontal(rig.Position);
        bool jumpTask = run == RunKind.JumpDemo || (run == RunKind.Training && task == MotorTask.Jump);
        Vector2 heading = jumpTask ? Direction(start, target) : Direction(position, target);
        MotorPolicy controller = (run == RunKind.JumpDemo || (run == RunKind.Training && task == MotorTask.Jump)) ? jump : walk;
        float localTime = time;
        bool settling = false;
        float targetDistance = Vector2.Distance(position, target);
        if (run == RunKind.Course)
        {
            Vector2 waypoint = route[nextWaypoint];
            float threshold = nextWaypoint == launchIndex ? .17f : .29f;
            if (jumpStarted < 0f && nextWaypoint != launchIndex && nextWaypoint < route.Count - 1 &&
                Vector2.Distance(position, waypoint) <= threshold)
            {
                nextWaypoint++;
                waypoint = route[nextWaypoint];
                threshold = nextWaypoint == launchIndex ? .22f : .24f;
            }
            heading = Direction(position, waypoint);
            targetDistance = Vector2.Distance(position, waypoint);
            if (!jumped && settleStarted < 0f && nextWaypoint == launchIndex && targetDistance <= threshold)
                settleStarted = time;
            if (!jumped && settleStarted >= 0f && jumpStarted < 0f)
            {
                settling = true;
                heading = Vector2.up;
                detail = "점프 전 자세 안정화";

                bool stable = rig.Upright > .90f && Horizontal(rig.Torso.linearVelocity).magnitude < .27f &&
                    rig.FootGrounded(0, stage) && rig.FootGrounded(1, stage);
                if ((time - settleStarted >= .24f && stable) || time - settleStarted >= .85f)
                {
                    jumpStarted = time;
                    airborne = false;
                    settling = false;
                }
            }

            if (jumpStarted >= 0f && !jumped)
            {
                detail = "낮은 장애물 · 점프 제어";
                controller = jump;
                localTime = time - jumpStarted;
                heading = Vector2.up;
            }

            else if (!settling)
            {
                if (jumped) localTime = time - walkResumed;
                detail = jumped ? "착지 후 · 걷기 제어" : "경로를 따라 걷는 중";
            }
        }

        float remainingBefore = Vector2.Distance(position, run == RunKind.Course ? route[nextWaypoint] : target);
        if (settling) rig.Drive(NeutralStance, heading, 0f);
        else controller.Drive(stage, heading, localTime, targetDistance);
        stage.Advance();
        ticks++;
        time = ticks * MotorStage.StepSeconds;
        position = Horizontal(rig.Position);
        distance += Vector2.Distance(previous, position);
        previous = position;
        float newPeak = Mathf.Max(peak, rig.Position.y);
        if (run == RunKind.Training)
        {
            reward += settings.progress * (remainingBefore - Vector2.Distance(position, target)) +
                Mathf.Max(0f, rig.Upright) * settings.balance * MotorStage.StepSeconds +
                rig.Effort * settings.effort * MotorStage.StepSeconds;
            if (jumpTask) reward += settings.height * (newPeak - peak);
        }
        peak = newPeak;

        if (jumpTask || (run == RunKind.Course && jumpStarted >= 0f && !jumped))
        {
            float mark = jumpTask ? JumpDemoZ : hurdleZ;
            airborne |= rig.FeetBottom > RunningCourse.HurdleHeight && Mathf.Abs(position.y - mark) < .58f;
            bool landed = airborne && !stage.HurdleContact && position.y > mark + .31f && rig.Upright > .64f &&
                (rig.FootGrounded(0, stage) || rig.FootGrounded(1, stage));
            landingTicks = landed ? landingTicks + 1 : 0;
            if (landingTicks >= 6)
            {
                jumped = true;

                if (run == RunKind.Course)
                {
                    walkResumed = time;
                    nextWaypoint = Mathf.Min(launchIndex + 2, route.Count - 1);
                }
            }
        }

        bool success = run == RunKind.Course ? jumped && Vector2.Distance(position, target) < .37f :
            jumpTask ? jumped : Vector2.Distance(position, target) < .35f;
        bool timeout = run == RunKind.Course ? time >= 52f : ticks >= settings.steps;
        bool jumpFailed = (run == RunKind.Course && jumpStarted >= 0f && !jumped && time - jumpStarted > 2.8f);
        if (stage.Fell || timeout || success || jumpFailed)
        {
            string result = stage.Fell ? "넘어짐" : success ? "성공" : jumpFailed ? "점프 구간 실패" : "시간 초과";
            if (run == RunKind.Training) CompleteEpisode(!stage.Fell && success, result);
            else FinishTrial(result, !stage.Fell && success);
        }
    }

    void CompleteEpisode(bool success, string result)
    {
        if (stage.Fell) reward += settings.fall;
        else if (task == MotorTask.Jump && !success)
        {
            if (stage.HurdleContact) reward += settings.fall * .25f;
            if (airborne && Horizontal(stage.Rig.Position).y > JumpDemoZ + .31f && stage.Rig.Upright <= .64f)
                reward += settings.fall * .35f;
        }
        if (success) reward += task == MotorTask.Jump ? settings.landing : 5f;
        optimizer.Observe(reward);
        episodes++;
        if (success) successes++;
        delay = .34f;
        Report($"에피소드 {episodes} 종료 · {result}");
        if (settings.episodes != 0 && episodes >= settings.episodes)
        {
            FinishTraining("설정한 에피소드 수에 도달했습니다. 마지막 결과: " + result, true);
            return;
        }
    }

    void FinishTrial(string outcome, bool success)
    {
        bool course = run == RunKind.Course;
        run = RunKind.Idle;
        paused = false;
        view.MotorControls(false, false);
        string result = course ? $"목적지 도착 {(success ? "성공" : "실패")} · {outcome}" : "시연 결과 · " + outcome;

        if (course && !jumped && jumpStarted < 0f) result += " · 점프 지점 미도달";
        view.MotorStatus(result, Metrics() + (course && !string.IsNullOrEmpty(transferNote) ? "\n" + transferNote : ""));
    }

    string Metrics()
    {
        string score = run == RunKind.Training || (optimizer != null && (run == RunKind.Idle && sources.StartsWith("Unity")))
            ? $"에피소드 {(delay > 0 || run == RunKind.Idle ? episodes : episodes + 1)} / {(settings.episodes == 0 ? "계속" : settings.episodes.ToString())}   ·   누적 보상 {reward:F2}\n" +
              $"성공 {successes}회 / 완료 {episodes}회   ·   정책 갱신 {optimizer.Pairs}회\n" : "";
        string jumpResult = stage.HasHurdle ? $"  ·  점프 {(jumped ? "성공" : "미완료")}" : "";
        return $"{score}시간 {time:F2}초  ·  이동 거리 {distance:F2}  ·  최고 몸통 {peak:F2}\n" +
            $"장애물 충돌 {stage.Collisions}회  ·  넘어짐 {(stage.Fell ? 1 : 0)}회{jumpResult}\n{sources}";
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
