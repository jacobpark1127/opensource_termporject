using System;
using System.IO;
using UnityEngine;

public sealed partial class SimulationApp
{
    MotorSimulation motor;
    NavigationModel latestNavigation;
    ContinuousMap latestTrainedNavMap;
    int latestTrainedNavVersion;

    public bool HasUnsavedNavigationModel =>
        view != null && view.UsesLearning && ready && !loaded && policy != null && !navModelSaved;
    public ContinuousMap CurrentNavigationMap => MapData.Capture(Map).Restore();
    public ContinuousMap LatestTrainedNavigationMap =>
        latestTrainedNavMap != null ? MapData.Capture(latestTrainedNavMap).Restore() : null;
    public int LatestTrainedNavigationVersion => latestTrainedNavVersion;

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
            model = latestNavigation ?? DataFiles.Load<NavigationModel>("navigation-model");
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

    public void SaveNavigation()
    {
        SaveNavigationInline(out _);
    }

    public bool SaveNavigationInline(out string message)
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
            DataFiles.Save("navigation-model", latestNavigation);
            navModelSaved = true;
            message = "길찾기 AI 정책을 파일로 저장했습니다. (navigation-model.json)";
            view.RunStatus(message);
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
        if (!AppliedDimensions() || !TryNumber("speed", "이동 속도", .25f, 10f, out float speed)) return;
        try
        {
            var model = DataFiles.Load<NavigationModel>("navigation-model");
            var restored = model.CreatePolicy(Map);
            ClearPolicy();
            latestNavigation = model;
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
            UpdateTrainingView(model.mapKey == Map.MapKey() ? "모델을 불러왔습니다. 학습된 AI 시연을 실행하세요."
                : "다른 맵에서 학습한 모델입니다. 현재 맵에서의 결과는 달라질 수 있습니다.");
            UpdateComparison();
            UpdateControls(false);
        }
        catch (Exception ex) { view.SettingsStatus("길찾기 불러오기 실패. " + ex.Message); }
    }
}
