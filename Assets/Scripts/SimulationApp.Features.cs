using System;
using System.IO;
using UnityEngine;

public sealed partial class SimulationApp
{
    MotorSimulation motor;
    NavigationModel latestNavigation;
    string selectedNavigationModelName;
    ContinuousMap latestTrainedNavMap;
    int latestTrainedNavVersion;

    public bool HasUnsavedNavigationModel =>
        view != null && view.UsesLearning && ready && !loaded && policy != null && !navModelSaved;
    public ContinuousMap CurrentNavigationMap => MapData.Capture(Map).Restore();
    public ContinuousMap LatestTrainedNavigationMap =>
        latestTrainedNavMap != null ? MapData.Capture(latestTrainedNavMap).Restore() : null;
    public int LatestTrainedNavigationVersion => latestTrainedNavVersion;
    public string SelectedNavigationModelLabel
    {
        get
        {
            if (!string.IsNullOrEmpty(selectedNavigationModelName)) return selectedNavigationModelName;
            if (latestNavigation != null) return $"최근 학습 ({SimulationView.LearningNames[(int)latestNavigation.method]})";
            var saved = ModelLibrary.ListNavigationModels();
            return saved.Count > 0 ? saved[0].name : "없음";
        }
    }

    public void OnSavedNavigationModelDeleted(string deletedName)
    {
        if (string.Equals(selectedNavigationModelName, deletedName, StringComparison.OrdinalIgnoreCase))
        {
            selectedNavigationModelName = null;
            latestNavigation = null;
        }
    }

    public void OpenHome() => ReturnToHub(0);
    public void OpenCharacterSelect() => ReturnToHub(1);
    public void OpenMenu() => ReturnToHub(2);

    public void ChooseCharacterAndOpenMenu(CharacterKind kind)
    {
        SetCharacterKind(kind);
        ReturnToHub(2);
    }

    public void SetCharacterKind(CharacterKind kind)
    {
        bool changed = CurrentCharacter != kind;
        CurrentCharacter = kind;
        if (changed)
        {
            // 길찾기 물리 걷기가 실행 중이었다면 안전하게 중지하고 새 모델로 전환한다.
            if (running != null && motor.Active) Stop();
            world?.SetCharacterKind(kind);
            if (motor.Active) motor.ApplyCharacterKind(kind);
        }
        view?.RefreshCharacterBadge(kind);
        view?.RefreshSelectedModelLabels();
    }

    public void SyncCameraViewport(Rect viewport)
    {
        world?.CameraControl?.SetViewport(viewport);
        motor?.SetViewport(viewport);
    }

    void ReturnToHub(int hubIndex)
    {
        Stop();
        motor.Close();
        editing = cameraEnabled = false;
        world.gameObject.SetActive(false);
        view.ShowHubScreen(hubIndex);
    }

    public void OpenNavigation()
    {
        Stop();
        motor.Close();
        world.gameObject.SetActive(true);
        RepaintMap();
        view.ShowSettings();
        OpenSettings();
    }

    public void OpenMotor(MotorTask task, bool course = false)
    {
        Stop();
        editing = cameraEnabled = false;
        world.gameObject.SetActive(false);
        motor.Open(task, course);
    }

    public void ToggleCamera()
    {
        if (motor.Active) motor.ToggleCamera();
        else world.CameraControl.ToggleTop();
    }

    public void ResetCamera()
    {
        if (motor.Active) motor.ResetCamera();
        else world.CameraControl.Reset();
    }

    public void LoadRecommendedCoursePreset(int preset) =>
        ReplaceMap(RunningCourse.MapWithoutHurdles(RunningCourse.CreateMap(preset)),
            preset == 1
                ? "추천 코스 2(갈림길, 허들 제외)를 길찾기 맵으로 불러왔습니다."
                : "추천 코스 1(기본, 허들 제외)을 길찾기 맵으로 불러왔습니다.");

    public void LoadCourseMap()
    {
        var source = motor != null && motor.CurrentCourseMap != null
            ? motor.CurrentCourseMap
            : RunningCourse.CreateMap(0);
        ReplaceMap(RunningCourse.MapWithoutHurdles(source),
            "현재 최종 장애물 달리기 코스 맵(허들 제외)을 불러왔습니다. 여기서 학습·저장한 AI를 최종 코스에서 바로 사용할 수 있습니다.");
    }

    public void SaveMap()
    {
        if (!AppliedDimensions()) return;
        try
        {
            DataFiles.Save("map", MapData.Capture(Map));
            view.SettingsStatus("현재 맵과 장애물 배치를 저장했습니다.");
        }
        catch (Exception ex) { view.SettingsStatus("맵 저장 실패. " + ex.Message); }
    }

    public void LoadMap()
    {
        try
        {
            var map = DataFiles.Load<MapData>("map").Restore();
            view.Confirm("저장한 맵으로 교체하시겠습니까? 현재 편집 내용은 바뀝니다.", "불러오기", "취소",
                () => ReplaceMap(map, "저장한 맵을 불러왔습니다."));
        }
        catch (Exception ex) { view.SettingsStatus("맵 불러오기 실패. " + ex.Message); }
    }

    public void SaveNavigationSettings()
    {
        try
        {
            if (!TryNumber("speed", "이동 속도", .25f, 10f, out _) || (view.UsesLearning && !TrySettings(out _))) return;
            DataFiles.Save("settings-navigation", view.CaptureNavigationSettings());
            view.SettingsStatus("길찾기 설정을 저장했습니다.");
        }
        catch (Exception ex) { view.SettingsStatus("설정 저장 실패. " + ex.Message); }
    }

    public void LoadNavigationSettings()
    {
        try
        {
            if (!view.RestoreNavigationSettings(DataFiles.Load<SimulationView.NavigationPreferences>("settings-navigation")))
                throw new InvalidDataException("저장 설정 형식이 맞지 않습니다.");
            view.SettingsStatus("길찾기 설정을 불러왔습니다.");
        }
        catch (Exception ex) { view.SettingsStatus("설정 불러오기 실패. " + ex.Message); }
    }

    void RememberNavigation()
    {
        latestNavigation = NavigationModel.Capture(policy, view.Learning, Map, learningSettings.MaxSteps,
            legacyAngles, legacyCardinalOnly);
        latestTrainedNavMap = MapData.Capture(Map).Restore();
        latestTrainedNavVersion++;
    }

    public bool TryNavigationModel(out NavigationModel model, out string message)
    {
        try
        {
            model = latestNavigation;
            if (model == null)
            {
                var saved = ModelLibrary.ListNavigationModels();
                if (saved.Count > 0)
                {
                    model = ModelLibrary.LoadNavigationModel(saved[0]);
                    latestNavigation = model;
                    selectedNavigationModelName = saved[0].name;
                }
                else
                {
                    model = DataFiles.Load<NavigationModel>("navigation-model");
                    latestNavigation = model;
                }
            }
            model.Validate();
            message = "";
            return true;
        }
        catch (Exception ex)
        {
            model = null;
            message = "사용할 학습한 AI 길찾기 모델이 없습니다. " + ex.Message;
            return false;
        }
    }

    public string SuggestNavigationModelName() => ModelLibrary.SuggestNavigationName(view.Learning, Map);

    public bool NavigationModelNameExists(string rawName) =>
        ModelLibrary.ModelNameExists(ModelCategory.Navigation, rawName);

    public void SaveNavigation()
    {
        if (!ready || running != null || policy == null)
        {
            view.RunStatus("시연이 끝난 뒤, 학습 또는 불러온 모델을 저장할 수 있습니다.");
            return;
        }
        view.PromptSaveNavigationModel(onSaved: null);
    }

    public bool SaveNavigationInline(out string message) =>
        SaveNavigationNamed(SuggestNavigationModelName(), overwrite: true, out message);

    public bool SaveNavigationNamed(string rawName, bool overwrite, out string message)
    {
        if (!ready || running != null || policy == null)
        {
            message = "시연이 끝난 뒤, 학습 또는 불러온 모델을 저장할 수 있습니다.";
            view.RunStatus(message);
            return false;
        }
        try
        {
            RememberNavigation();
            ModelLibrary.SaveNavigationModel(rawName, latestNavigation, Map, overwrite, out string finalName);
            navModelSaved = true;
            selectedNavigationModelName = finalName;
            message = $"'{finalName}' 길찾기 모델로 저장했습니다.";
            view.RunStatus(message);
            view.RefreshSelectedModelLabels();
            return true;
        }
        catch (Exception ex)
        {
            message = "길찾기 저장 실패: " + ex.Message;
            view.RunStatus(message);
            return false;
        }
    }

    public void OpenSavedNavigation()
    {
        view.OpenNavigationModelPicker(forCourse: false);
    }

    public bool OpenSavedNavigationEntry(SavedModelEntry entry, out string message)
    {
        if (!AppliedDimensions() || !TryNumber("speed", "이동 속도", .25f, 10f, out float speed))
        {
            message = "맵 크기 또는 이동 속도 입력값을 확인하세요.";
            return false;
        }
        try
        {
            var model = ModelLibrary.LoadNavigationModel(entry);
            OpenLoadedNavigationModel(model, entry.name, speed);
            message = $"'{entry.name}' 길찾기 모델을 불러왔습니다.";
            return true;
        }
        catch (Exception ex)
        {
            message = "길찾기 불러오기 실패. " + ex.Message;
            view.SettingsStatus(message);
            return false;
        }
    }

    public bool SelectSavedNavigationForCourse(SavedModelEntry entry, out string message)
    {
        try
        {
            var model = ModelLibrary.LoadNavigationModel(entry);
            latestNavigation = model;
            selectedNavigationModelName = entry.name;
            message = $"'{entry.name}' 길찾기 AI 모델을 최종 코스에 선택했습니다.";
            view.MotorStatus(message, "");
            view.RefreshSelectedModelLabels();
            return true;
        }
        catch (Exception ex)
        {
            message = "길찾기 모델 선택 실패: " + ex.Message;
            view.MotorStatus(message, "");
            return false;
        }
    }

    void OpenLoadedNavigationModel(NavigationModel model, string label, float speed)
    {
        var restored = model.CreatePolicy(Map);
        ClearPolicy();
        latestNavigation = model;
        selectedNavigationModelName = label;
        view.UseLearningMethod(model.method);
        view.ShowRun(speed);
        editing = false;
        world.Highlight(Map, -1);
        policy = restored;
        learningSettings = new LearningSettings { MaxSteps = model.maxSteps };
        legacyAngles = model.legacyAngles;
        legacyCardinalOnly = model.cardinalOnly;
        loaded = ready = true;
        lastRoute = Evaluate();
        world.DrawPaths(null, lastRoute.Points);
        view.TrainedValues(ParameterText("불러온 가중치와 편향", policy.Network?.Parameters));
        string mapNote = model.mapKey == Map.MapKey()
            ? $"'{label}' 모델을 불러왔습니다. 학습된 AI 시연을 실행하세요."
            : $"'{label}' 모델(다른 맵 학습)을 불러왔습니다. 현재 맵에서의 결과는 달라질 수 있습니다.";
        UpdateTrainingView(mapNote);
        UpdateComparison();
        UpdateControls(false);
        view.RefreshSelectedModelLabels();
    }

    public string LoadModelsFromLeaderboard(LeaderboardEntry entry)
    {
        if (entry == null) return "불러올 기록이 없습니다.";
        var snap = ModelLibrary.LoadLeaderboardSnapshot(entry.id);

        // 1) 걷기 학습 화면 열려 있음
        if (motor.Active && !motor.IsCourseMode && motor.CurrentTask == MotorTask.Walk)
        {
            if (CurrentCharacter != entry.character) SetCharacterKind(entry.character);
            if (snap != null && snap.hasWalkModel && snap.walkModel != null)
            {
                motor.ApplyModelSnapshot(MotorTask.Walk, entry.character, snap.walkModel, $"{entry.recordName} (걷기)");
                view.SetMotorDemoSource(MotorSource.Learned);
                string msg = $"'{entry.recordName}'의 걷기 모델을 불러왔습니다. '시연 실행'으로 바로 확인할 수 있습니다.";
                view.MotorStatus(msg, "");
                return msg;
            }
            view.SetMotorDemoSource(MotorSource.Prepared);
            string prepMsg = $"'{entry.recordName}' 기록은 기본 추천 걷기를 사용했습니다. 기본 추천 버전으로 전환했습니다.";
            view.MotorStatus(prepMsg, "");
            return prepMsg;
        }

        // 2) 점프 학습 화면 열려 있음
        if (motor.Active && !motor.IsCourseMode && motor.CurrentTask == MotorTask.Jump)
        {
            if (CurrentCharacter != entry.character) SetCharacterKind(entry.character);
            if (snap != null && snap.hasJumpModel && snap.jumpModel != null)
            {
                motor.ApplyModelSnapshot(MotorTask.Jump, entry.character, snap.jumpModel, $"{entry.recordName} (점프)");
                view.SetMotorDemoSource(MotorSource.Learned);
                string msg = $"'{entry.recordName}'의 점프 모델을 불러왔습니다. '시연 실행'으로 바로 확인할 수 있습니다.";
                view.MotorStatus(msg, "");
                return msg;
            }
            view.SetMotorDemoSource(MotorSource.Prepared);
            string prepMsg = $"'{entry.recordName}' 기록은 기본 추천 점프를 사용했습니다. 기본 추천 버전으로 전환했습니다.";
            view.MotorStatus(prepMsg, "");
            return prepMsg;
        }

        // 3) 길찾기 화면 열려 있음
        if (!motor.Active && world != null && world.gameObject.activeSelf)
        {
            if (snap != null && snap.hasNavModel && snap.navModel != null)
            {
                try
                {
                    float speed = TryNumber("speed", "이동 속도", .25f, 10f, out float s) ? s : 3f;
                    OpenLoadedNavigationModel(snap.navModel, $"{entry.recordName} (길찾기)", speed);
                    return $"'{entry.recordName}'의 길찾기 AI 모델을 불러왔습니다.";
                }
                catch (Exception ex)
                {
                    string err = "길찾기 모델 불러오기 안내: " + ex.Message;
                    view.SettingsStatus(err);
                    return err;
                }
            }
            if (entry.navMode == CourseNavMode.Classical)
            {
                view.SelectNavigationSearch(entry.courseSearch);
                string msg = $"'{entry.recordName}' 기록은 일반 탐색({SimulationView.SearchNames[(int)entry.courseSearch]})을 사용했습니다. 해당 탐색 방식으로 전환했습니다.";
                view.SettingsStatus(msg);
                return msg;
            }
            view.UseLearningMethod(entry.courseRecommendedAi);
            string recMsg = $"'{entry.recordName}' 기록은 추천 AI({SimulationView.LearningNames[(int)entry.courseRecommendedAi]})를 사용했습니다. 해당 알고리즘으로 전환했습니다.";
            view.SettingsStatus(recMsg);
            return recMsg;
        }

        // 4) 최종 장애물 달리기 화면 (또는 학습 선택 메뉴에서는 최종 장애물 달리기로 이동해 일괄 적용)
        if (!motor.Active || !motor.IsCourseMode)
            OpenMotor(MotorTask.Walk, true);

        if (CurrentCharacter != entry.character) SetCharacterKind(entry.character);

        if (entry.walkSource == MotorSource.Learned && snap != null && snap.hasWalkModel && snap.walkModel != null)
        {
            motor.ApplyModelSnapshot(MotorTask.Walk, entry.character, snap.walkModel, $"{entry.recordName} (걷기)");
            view.SetCourseWalkSource(MotorSource.Learned);
        }
        else view.SetCourseWalkSource(MotorSource.Prepared);

        if (entry.jumpSource == MotorSource.Learned && snap != null && snap.hasJumpModel && snap.jumpModel != null)
        {
            motor.ApplyModelSnapshot(MotorTask.Jump, entry.character, snap.jumpModel, $"{entry.recordName} (점프)");
            view.SetCourseJumpSource(MotorSource.Learned);
        }
        else view.SetCourseJumpSource(MotorSource.Prepared);

        if (entry.navMode == CourseNavMode.LearnedAi && snap != null && snap.hasNavModel && snap.navModel != null)
        {
            latestNavigation = snap.navModel;
            selectedNavigationModelName = $"{entry.recordName} (길찾기)";
            view.SetCourseNavMode(CourseNavMode.LearnedAi);
        }
        else if (entry.navMode == CourseNavMode.RecommendedAi)
        {
            view.SetCourseNavMode(CourseNavMode.RecommendedAi);
            view.SetCourseRecommendedAi(entry.courseRecommendedAi);
        }
        else
        {
            view.SetCourseNavMode(CourseNavMode.Classical);
            view.SetCourseSearch(entry.courseSearch);
        }

        // 추천 코스 1/2 기록이면 해당 코스로 자동 일치
        if (entry.courseName.Contains("추천 코스 1")) motor.LoadRecommendedCourse(0);
        else if (entry.courseName.Contains("추천 코스 2")) motor.LoadRecommendedCourse(1);

        view.RefreshSelectedModelLabels();
        string doneMsg = $"'{entry.recordName}' 조합({entry.courseName})을 불러왔습니다. '최종 달리기 실행'으로 확인하세요.";
        view.MotorStatus(doneMsg, "");
        return doneMsg;
    }
}
