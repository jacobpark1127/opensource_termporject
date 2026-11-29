using System;
using UnityEngine;

public enum MotorTask { Walk, Jump }
public enum MotorSource { Prepared, Learned }

[Serializable]
public sealed class MotorSettings
{
    public int episodes, steps;
    public float speed, rate, progress, balance, fall, effort, height, landing;
    public float[] initial;
    public bool manual;

    public static MotorSettings Recommended(MotorTask task) => new MotorSettings
    {
        episodes = 40, steps = task == MotorTask.Walk ? 1250 : 340,
        speed = 4f, rate = .08f, progress = task == MotorTask.Walk ? 6f : 3f,
        balance = .45f, fall = -8f, effort = -.17f, height = 4f, landing = 8f
    };
}

[Serializable]
public sealed class MotorModel
{
    public int version = 1;
    public string technique = "paired-es-residual";
    public string rig = MotorRig.Layout;
    public string environment;
    public float fixedStep = MotorStage.StepSeconds;
    public Vector2 trainingStart, trainingGoal;
    public int maxEpisodeTicks;
    public MotorTask task;
    public int observations = MotorPolicy.Features, actions = MotorRig.JointCount;
    public int completedPairs;
    public float[] weights;

    public bool Compatible(MotorTask expected) =>
        version == 1 && technique == "paired-es-residual" && rig == MotorRig.Layout &&
        environment == EnvironmentFor(expected) && Mathf.Abs(fixedStep - MotorStage.StepSeconds) < .000001f &&
        task == expected && completedPairs > 0 &&
        observations == MotorPolicy.Features && actions == MotorRig.JointCount &&
        DataFiles.ValidNumbers(weights, MotorPolicy.Parameters, 10f);

    public static string EnvironmentFor(MotorTask task) =>
        task == MotorTask.Walk ? "walk-floor-v1" : "jump-hurdle-018-v1";
}

public sealed class MotorPolicy
{
    public const int Features = 34, Hidden = 12;
    public const int Parameters = Features * Hidden + Hidden + Hidden * MotorRig.JointCount + MotorRig.JointCount;
    readonly float[] state = new float[Features];
    readonly float[] hidden = new float[Hidden];
    readonly float[] targets = new float[MotorRig.JointCount];
    readonly MotorTask task;
    readonly float[] weights;

    public MotorPolicy(MotorTask task, float[] weights = null)
    {
        this.task = task;
        this.weights = weights;
    }

    public void Drive(MotorStage stage, Vector2 heading, float time, float targetDistance)
    {
        var rig = stage.Rig;
        if (task == MotorTask.Walk) Walk(time, targetDistance);
        else Jump(time);
        if (weights != null)
        {
            Observe(stage, heading, time, targetDistance);
            int bias = Features * Hidden;
            for (int h = 0; h < Hidden; h++)
            {
                float value = weights[bias + h];
                for (int i = 0; i < Features; i++) value += state[i] * weights[i * Hidden + h];
                hidden[h] = (float)Math.Tanh(value);
            }
            int output = bias + Hidden;
            for (int a = 0; a < MotorRig.JointCount; a++)
            {
                float value = weights[output + Hidden * MotorRig.JointCount + a];
                for (int h = 0; h < Hidden; h++) value += hidden[h] * weights[output + h * MotorRig.JointCount + a];
                targets[a] += (float)Math.Tanh(value) * (a < 6 ? 24f : 17f);
            }
        }
        rig.Drive(targets, heading, task == MotorTask.Walk ? .19f : time < .218f ? .56f : .222f);
    }

    void Observe(MotorStage stage, Vector2 heading, float time, float distance)
    {
        var rig = stage.Rig;
        rig.ReadJoints(state, 0);
        Quaternion inverse = Quaternion.Inverse(rig.Torso.rotation);
        var up = inverse * Vector3.up;

        state[16] = up.x; state[17] = up.y; state[18] = up.z;
        var velocity = Vector3.ClampMagnitude(inverse * rig.Torso.linearVelocity, 6f) / 6f;
        state[19] = velocity.x; state[20] = velocity.y; state[21] = velocity.z;
        var spin = Vector3.ClampMagnitude(inverse * rig.Torso.angularVelocity, 10f) / 10f;
        state[22] = spin.x; state[23] = spin.y; state[24] = spin.z;
        state[25] = rig.FootGrounded(0, stage) ? 1f : 0f;
        state[26] = rig.FootGrounded(1, stage) ? 1f : 0f;
        var target = inverse * new Vector3(heading.x, 0, heading.y);
        state[27] = target.x; state[28] = target.z;
        state[29] = Mathf.Sin(time * 13f); state[30] = Mathf.Cos(time * 13f);
        state[31] = rig.Position.y - MotorRig.StandingHeight;
        state[32] = Mathf.Clamp01(distance / 6f);
        state[33] = Mathf.Clamp01(time / 8f);
    }

    void Walk(float time, float distance)
    {
        float amplitude = Mathf.Clamp(distance * 3.5f, .37f, 1f);
        for (int leg = 0; leg < 2; leg++)
        {
            float phase = Mathf.Repeat(time * 2.481f + leg * .5f, 1f);
            bool stance = phase < .536f;
            float t = stance ? phase / .536f : (phase - .536f) / .464f;
            float hip = (stance ? Mathf.Lerp(-38.382f, 27.214f, t) : Mathf.Lerp(27.214f, -38.382f, t)) * amplitude;
            float knee = (stance ? 19.096f : 19.096f + 82.75f * Mathf.Sin(Mathf.PI * t)) * amplitude;
            targets[3 * leg] = hip;
            targets[3 * leg + 1] = knee;
            targets[3 * leg + 2] = -hip - knee - 5.746f;
            targets[6 + leg] = -hip * .7f;
        }
    }

    void Jump(float time)
    {
        float hip, knee, ankle, arm;
        if (time < .218f) { hip = -47.335f; knee = 98.593f; ankle = -45.258f; arm = 34f; }
        else if (time < .363f) { hip = 25.795f; knee = .016f; ankle = 47.211f; arm = -53f; }
        else if (time < .487f) { hip = -18.096f; knee = 16.714f; ankle = 7.382f; arm = -15f; }
        else { hip = -12f; knee = 22f; ankle = -4f; arm = -15f; }
        targets[0] = targets[3] = hip;
        targets[1] = targets[4] = knee;
        targets[2] = targets[5] = ankle;
        targets[6] = targets[7] = arm;
    }
}

// Two on-policy physics rollouts estimate how parameter noise affects episode return.
public sealed class MotorOptimizer
{
    const float Sigma = .10f;
    readonly System.Random random = new System.Random();
    readonly float[] center, noise;
    readonly float rate;
    float positiveReturn;
    bool positive = true;
    public int Pairs { get; private set; }

    public MotorOptimizer(MotorSettings settings)
    {
        rate = settings.rate;
        center = settings.initial != null ? (float[])settings.initial.Clone() : new float[MotorPolicy.Parameters];
        noise = new float[center.Length];
        if (settings.initial == null)
            for (int i = 0; i < center.Length; i++) center[i] = Gaussian() * .035f;
    }

    float Gaussian() => (float)(Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) *
        Math.Cos(2 * Math.PI * random.NextDouble()));

    public float[] Candidate()
    {
        var result = new float[center.Length];
        for (int i = 0; i < center.Length; i++)
        {
            if (positive) noise[i] = Gaussian();
            result[i] = Mathf.Clamp(center[i] + (positive ? Sigma : -Sigma) * noise[i], -10f, 10f);
        }
        return result;
    }

    public void Observe(float episodeReturn)
    {
        if (positive) positiveReturn = episodeReturn;
        else
        {
            float direction = (positiveReturn - episodeReturn) / (1f + Mathf.Abs(positiveReturn) + Mathf.Abs(episodeReturn));
            for (int i = 0; i < center.Length; i++)
                center[i] = Mathf.Clamp(center[i] + rate * direction * noise[i], -10f, 10f);
            Pairs++;
        }
        positive = !positive;
    }

    public MotorModel Model(MotorTask task) => new MotorModel
    {
        task = task, environment = MotorModel.EnvironmentFor(task), completedPairs = Pairs, weights = (float[])center.Clone()
    };
}
