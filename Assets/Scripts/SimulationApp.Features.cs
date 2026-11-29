using System;
using System.IO;
using UnityEngine;

public sealed partial class SimulationApp
{
    MotorSimulation motor;
    NavigationModel latestNavigation;

    public void OpenHome() => ReturnToHub(true);
    public void OpenMenu() => ReturnToHub(false);

    void ReturnToHub(bool start)
    {
        Stop();
        motor.Close();
        editing = cameraEnabled = false;
        world.gameObject.SetActive(false);
        view.ShowMenuScreen(start);
    }

    public void OpenNavigation()
    {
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

    public void LoadCourseMap() =>
        ReplaceMap(RunningCourse.CreateMap(), "달리기 코스의 길찾기 맵을 열었습니다. 낮은 장애물은 최종 코스에서 처리합니다.");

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
            message = "사용할 길찾기 학습 정책이 없습니다. " + ex.Message;
            return false;
        }
    }

    public void SaveNavigation()
    {
        if (!ready || running != null || policy == null)
        {
            view.RunStatus("시연이 끝난 뒤, 학습 또는 불러온 정책을 저장할 수 있습니다.");
            return;
        }
        try
        {
            RememberNavigation();
            DataFiles.Save("navigation-model", latestNavigation);
            view.RunStatus("길찾기 학습 정책을 저장했습니다.");
        }
        catch (Exception ex) { view.RunStatus("길찾기 저장 실패. " + ex.Message); }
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
            UpdateTrainingView(model.mapKey == Map.MapKey() ? "정책을 불러왔습니다. 시연을 실행하세요."
                : "다른 맵에서 학습한 정책입니다. 현재 맵에서의 결과는 달라질 수 있습니다.");
            UpdateComparison();
            UpdateControls(false);
        }
        catch (Exception ex) { view.SettingsStatus("길찾기 불러오기 실패. " + ex.Message); }
    }
}
