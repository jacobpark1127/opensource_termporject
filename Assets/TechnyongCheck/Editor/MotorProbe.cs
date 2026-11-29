using System;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

[InitializeOnLoad]
static class MotorProbe
{
    static MotorProbe()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.EnteredPlayMode) EditorApplication.delayCall += Begin;
        };
    }

    static T Read<T>(object value, string name) =>
        (T)value.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(value);

    static void Begin()
    {
        var app = UnityEngine.Object.FindFirstObjectByType<SimulationApp>();
        if (app != null) app.StartCoroutine(Verify(app));
    }

    static IEnumerator Verify(SimulationApp app)
    {
        yield return null;
        var motor = Read<MotorSimulation>(app, "motor");
        var view = Read<SimulationView>(app, "view");
        var map = RunningCourse.CreateMap();
        var mapRoundTrip = JsonUtility.FromJson<MapData>(JsonUtility.ToJson(MapData.Capture(map))).Restore();
        Debug.Log("MOTORVERIFY map round trip " + (map.MapKey() == mapRoundTrip.MapKey()));
        foreach (LearningMethod method in Enum.GetValues(typeof(LearningMethod)))
        {
            var policy = LearningPolicy.Create(method, new LearningSettings(), map);
            var data = NavigationModel.Capture(policy, method, map, 130);
            var loaded = JsonUtility.FromJson<NavigationModel>(JsonUtility.ToJson(data));
            Debug.Log($"MOTORVERIFY {method} round trip {loaded.CreatePolicy(map) != null}");
        }
        foreach (SearchMethod method in Enum.GetValues(typeof(SearchMethod)))
        {
            bool valid = RunningCourse.PreparedRoute(map, method, out var route, out int jump);
            Debug.Log($"MOTORVERIFY route {method} {valid} segments {route.Count - 1} jump {jump}");
        }

        foreach (MotorTask task in Enum.GetValues(typeof(MotorTask)))
        {
            app.OpenMotor(task);
            motor.Demonstrate();
            view.SetMotorSpeed(8);
            yield return Wait(motor);
            Output(view, task + " prepared demonstration");
        }

        app.OpenMotor(MotorTask.Walk, true);
        motor.StartCourse();
        view.SetMotorSpeed(8);
        float end = Time.realtimeSinceStartup + 28, last = -1;
        string previousStage = "";
        while (Read<object>(motor, "run").ToString() == "Course" && Time.realtimeSinceStartup < end)
        {
            var active = Read<MotorStage>(motor, "stage");
            float elapsed = Read<float>(motor, "time");
            string phase = Read<string>(motor, "detail");
            if (elapsed - last > .95f || previousStage != phase)
            {
                last = elapsed;
                previousStage = phase;
                Debug.Log($"MOTORTRACE {elapsed:F2} {phase} waypoint {Read<int>(motor,"nextWaypoint")} p {active.Rig.Position:F2} hits {active.Collisions} hurdle {active.HurdleContact}");
            }
            yield return null;
        }
        Output(view, "full course");

        app.OpenNavigation();
        var navSettings = view.CaptureNavigationSettings();
        navSettings.usesLearning = false;
        navSettings.search = SearchMethod.AStar;
        navSettings.drive = 1;
        navSettings.values[9] = "10";
        view.RestoreNavigationSettings(navSettings);
        app.StartSimulation();
        float navDeadline = Time.realtimeSinceStartup + 19;
        while (Read<Coroutine>(app, "running") != null && Time.realtimeSinceStartup < navDeadline) yield return null;
        Debug.Log("MOTORVERIFY navigation physics " + Read<Text>(view, "runStatus").text);
        app.Stop();

        app.OpenMotor(MotorTask.Jump);
        var options = MotorSettings.Recommended(MotorTask.Jump);
        options.episodes = 2;
        view.ApplyMotorSettings(options);
        motor.StartTraining();
        motor.TogglePause();
        float time = Read<float>(motor, "time");
        yield return new WaitForSecondsRealtime(.35f);
        Debug.Log("MOTORVERIFY pause " + (time == Read<float>(motor, "time")));
        motor.TogglePause();
        view.SetMotorSpeed(8);
        yield return Wait(motor);
        Output(view, "two training episodes");
        Debug.Log("MOTORVERIFY save prompt " + view.ModalOpen);
        var current = Read<MotorModel[]>(motor, "models")[1];
        var roundTrip = JsonUtility.FromJson<MotorModel>(JsonUtility.ToJson(current));
        Debug.Log($"MOTORVERIFY model round trip {roundTrip != null && roundTrip.Compatible(MotorTask.Jump) && !roundTrip.Compatible(MotorTask.Walk)}");
    }

    static IEnumerator Wait(MotorSimulation motor)
    {
        float deadline = Time.realtimeSinceStartup + 25;
        while (Read<object>(motor, "run").ToString() != "Idle" && Time.realtimeSinceStartup < deadline) yield return null;
    }

    static void Output(SimulationView view, string label) =>
        Debug.Log($"MOTORVERIFY {label}: {Read<Text>(view, "motorStatus").text} | " +
            Read<Text>(view, "motorMetrics").text.Replace("\n", " | "));
}
