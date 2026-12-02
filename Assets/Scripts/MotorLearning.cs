using System;
using System.Globalization;
using System.Text;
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
    public bool earlyStopping = true;

    public static MotorSettings Recommended(MotorTask task, CharacterKind character = CharacterKind.Technyong)
    {
        if (character == CharacterKind.Human)
        {
            return new MotorSettings
            {
                episodes = task == MotorTask.Walk ? 40 : 45,
                steps = task == MotorTask.Walk ? 1100 : 320,
                speed = 4f,
                rate = .075f,
                progress = task == MotorTask.Walk ? 6.5f : 3.2f,
                balance = .60f,
                fall = -9f,
                effort = -.12f,
                height = 4.2f,
                landing = 8.5f
            };
        }

        // 테크뇽: 짧은 다리 전용 물리·보행 최적값
        return new MotorSettings
        {
            episodes = task == MotorTask.Walk ? 48 : 50,
            steps = task == MotorTask.Walk ? 1650 : 360,
            speed = 4f,
            rate = .09f,
            progress = task == MotorTask.Walk ? 7.2f : 3.5f,
            balance = .50f,
            fall = -7.5f,
            effort = -.10f,
            height = 5.0f,
            landing = 9.0f
        };
    }
}

[Serializable]
public sealed class MotorModel
{
    public int version = 3;
    public string technique = "paired-es-gait-v3";
    public CharacterKind character;
    public string rig;
    public string environment;
    public float fixedStep = MotorStage.StepSeconds;
    public Vector2 trainingStart, trainingGoal;
    public int maxEpisodeTicks;
    public MotorTask task;
    public int observations = MotorPolicy.Features, actions = MotorPolicy.Outputs;
    public int completedPairs;
    public float[] weights;

    public bool Compatible(MotorTask expectedTask, CharacterKind expectedCharacter) =>
        version == 3 && technique == "paired-es-gait-v3" &&
        Enum.IsDefined(typeof(CharacterKind), character) && character == expectedCharacter &&
        rig == MotorRig.LayoutFor(expectedCharacter) &&
        environment == EnvironmentFor(expectedTask, expectedCharacter) &&
        Mathf.Abs(fixedStep - MotorStage.StepSeconds) < .000001f &&
        task == expectedTask && completedPairs > 0 &&
        observations == MotorPolicy.Features && actions == MotorPolicy.Outputs &&
        DataFiles.ValidNumbers(weights, MotorPolicy.Parameters, 10f);

    public static string EnvironmentFor(MotorTask task, CharacterKind character) =>
        (task == MotorTask.Walk ? "walk-run-floor-" : "jump-hurdle-018-") +
        (character == CharacterKind.Human ? "human-v1" : "technyong-v1");
}

public sealed class MotorPolicy
{
    public const int Features = 36, Hidden = 14, Outputs = MotorRig.JointCount + 2;
    public const int HiddenBias = Features * Hidden;
    public const int OutputWeights = HiddenBias + Hidden;
    public const int OutputBias = OutputWeights + Hidden * Outputs;
    public const int Parameters = OutputBias + Outputs;

    static readonly object RandomLock = new object();
    static readonly System.Random SharedRandom = new System.Random(Guid.NewGuid().GetHashCode());

    static float NextGaussian(System.Random rng)
    {
        double u1 = Math.Max(1e-12, 1.0 - rng.NextDouble());
        double u2 = rng.NextDouble();
        return (float)(Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2));
    }

    public static float[] CreateRandomParameters(System.Random random = null)
    {
        var values = new float[Parameters];
        if (random != null)
        {
            for (int i = 0; i < Parameters; i++)
                values[i] = Mathf.Clamp(NextGaussian(random) * .035f, -10f, 10f);
            return values;
        }
        lock (RandomLock)
        {
            for (int i = 0; i < Parameters; i++)
                values[i] = Mathf.Clamp(NextGaussian(SharedRandom) * .035f, -10f, 10f);
        }
        return values;
    }

    // 캐릭터·과제별 안정적인 물리 잔차 학습 시작을 위한 결정적 추천 초기값(-10~10 범위)
    public static float[] CreateRecommendedParameters(MotorTask task, CharacterKind character)
    {
        int seed = 20260501 + (int)task * 10 + (int)character;
        var rng = new System.Random(seed);
        var values = new float[Parameters];
        for (int i = 0; i < Parameters; i++)
        {
            float v = NextGaussian(rng) * .025f;
            values[i] = Mathf.Clamp(Mathf.Round(v * 10000f) / 10000f, -10f, 10f);
        }
        return values;
    }

    public static string FormatSection(float[] values, int start, int count, string format = "G6")
    {
        if (values == null || count <= 0) return "";
        var sb = new StringBuilder(count * 9);
        var culture = CultureInfo.InvariantCulture;
        for (int i = 0; i < count; i++)
        {
            if (i > 0) sb.Append(", ");
            sb.Append(values[start + i].ToString(format, culture));
        }
        return sb.ToString();
    }

    public static string FormatFlat(float[] values, string format = "0.####") =>
        values == null ? "" : FormatSection(values, 0, values.Length, format);

    readonly float[] state = new float[Features];
    readonly float[] hidden = new float[Hidden];
    readonly float[] rawOut = new float[Outputs];
    readonly float[] targets = new float[MotorRig.JointCount];
    readonly MotorTask task;
    readonly CharacterKind character;
    readonly float[] weights;
    float gaitPhase;
    float pace;

    public float CurrentPace => pace;
    public bool RunningGait => task == MotorTask.Walk && pace >= .52f;

    public MotorPolicy(MotorTask task, CharacterKind character = CharacterKind.Technyong, float[] weights = null)
    {
        this.task = task;
        this.character = character;
        this.weights = weights;
    }

    public void Reset()
    {
        gaitPhase = 0f;
        pace = 0f;
    }

    public void Drive(MotorStage stage, Vector2 heading, float time, float targetDistance)
    {
        var rig = stage.Rig;
        float deltaPace = 0f;
        float deltaLean = 0f;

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
            for (int a = 0; a < Outputs; a++)
            {
                float value = weights[output + Hidden * Outputs + a];
                for (int h = 0; h < Hidden; h++) value += hidden[h] * weights[output + h * Outputs + a];
                rawOut[a] = (float)Math.Tanh(value);
            }
            deltaPace = rawOut[8] * .45f;
            deltaLean = rawOut[9] * .08f;
        }
        else
        {
            Array.Clear(rawOut, 0, rawOut.Length);
        }

        float lean;
        float slewScale;
        if (task == MotorTask.Walk)
        {
            Vector3 planarForward = Vector3.ProjectOnPlane(rig.Torso.rotation * Vector3.forward, Vector3.up);
            float alignment = planarForward.sqrMagnitude > .001f
                ? Vector3.Dot(planarForward.normalized, new Vector3(heading.x, 0f, heading.y))
                : 1f;
            float distFactor = Mathf.Clamp01((targetDistance - .65f) / 1.55f);
            float alignFactor = Mathf.Clamp01((alignment - .68f) / .26f);
            float warmup = Mathf.Clamp01(time / .60f);
            float desiredPace = distFactor * alignFactor * warmup;
            float targetPace = Mathf.Clamp01(desiredPace + deltaPace);
            float paceRate = targetPace < pace ? 3.0f : 1.4f;
            pace = Mathf.MoveTowards(pace, targetPace, MotorStage.StepSeconds * paceRate);

            // 몸통 세계 피치(앞으로 숙임 = +도)를 측정해 고관절 목표를 중력 기준 각도로 보정한다.
            Vector3 torsoForward = rig.Torso.rotation * Vector3.forward;
            float torsoPitch = -Mathf.Asin(Mathf.Clamp(torsoForward.y, -1f, 1f)) * Mathf.Rad2Deg;

            float turnScale = character == CharacterKind.Human
                ? Mathf.Lerp(.55f, 1f, Mathf.Clamp01((alignment - .45f) / .47f))
                : Mathf.Lerp(.70f, 1f, Mathf.Clamp01((alignment - .40f) / .50f));
            float cadence = character == CharacterKind.Human
                ? Mathf.Lerp(2.12f, 2.46f, pace) * Mathf.Lerp(.84f, 1f, turnScale)
                : Mathf.Lerp(2.75f, 3.35f, pace);
            gaitPhase = Mathf.Repeat(gaitPhase + MotorStage.StepSeconds * cadence, 1f);
            WalkRun(targetDistance, torsoPitch, turnScale);
            lean = character == CharacterKind.Human
                ? Mathf.Clamp(Mathf.Lerp(.032f, .052f, pace) * turnScale + deltaLean, -.03f, .14f)
                : Mathf.Clamp(Mathf.Lerp(.03f, .06f, pace) + deltaLean, -.03f, .15f);
            slewScale = character == CharacterKind.Human
                ? Mathf.Lerp(.98f, 1.12f, pace)
                : Mathf.Lerp(1.15f, 1.35f, pace);
        }
        else
        {
            Jump(time, out lean, out slewScale);
            lean = Mathf.Clamp(lean + deltaLean, .06f, .64f);
        }

        if (weights != null)
        {
            for (int a = 0; a < MotorRig.JointCount; a++)
                targets[a] += rawOut[a] * (a < 6 ? 22f : 16f);
        }

        rig.Drive(targets, heading, lean, slewScale);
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
        float phaseAngle = gaitPhase * Mathf.PI * 2f;
        state[29] = Mathf.Sin(phaseAngle); state[30] = Mathf.Cos(phaseAngle);
        state[31] = rig.Position.y - rig.StandingHeight;
        state[32] = Mathf.Clamp01(distance / 6f);
        state[33] = Mathf.Clamp01(time / 8f);
        state[34] = pace;
        float forwardSpeed = Vector2.Dot(new Vector2(rig.Torso.linearVelocity.x, rig.Torso.linearVelocity.z), heading);
        state[35] = Mathf.Clamp(forwardSpeed / 3f, -1f, 1f);
    }

    // 캐릭터 다리 길이에 맞춘 중력 기준 보행·달리기 궤적.
    void WalkRun(float distance, float torsoPitch, float turnScale = 1f)
    {
        float amplitude = Mathf.Clamp(distance * 3.4f, .46f, 1f) * turnScale;
        float stanceRatio = character == CharacterKind.Human ? Mathf.Lerp(.545f, .528f, pace) : Mathf.Lerp(.540f, .515f, pace);
        float hipFront = (character == CharacterKind.Human ? Mathf.Lerp(-30f, -36f, pace) : Mathf.Lerp(-38f, -48f, pace)) * amplitude;
        float hipBack = (character == CharacterKind.Human ? Mathf.Lerp(22f, 26f, pace) : Mathf.Lerp(29f, 36f, pace)) * amplitude;
        float kneeStance = (character == CharacterKind.Human ? Mathf.Lerp(16f, 18f, pace) : Mathf.Lerp(19f, 22f, pace)) * amplitude;
        float kneeSwingLift = (character == CharacterKind.Human ? Mathf.Lerp(74f, 84f, pace) : Mathf.Lerp(82f, 98f, pace)) * amplitude;
        float ankleBias = character == CharacterKind.Human ? Mathf.Lerp(-5f, -6f, pace) : Mathf.Lerp(-6f, -8f, pace);
        float armGain = Mathf.Lerp(.70f, 1.10f, pace);
        float pitchComp = Mathf.Clamp(torsoPitch, -28f, 28f);

        for (int leg = 0; leg < 2; leg++)
        {
            float phase = Mathf.Repeat(gaitPhase + leg * .5f, 1f);
            bool stance = phase < stanceRatio;
            float t = stance ? phase / stanceRatio : (phase - stanceRatio) / (1f - stanceRatio);
            float hipWorld = stance ? Mathf.Lerp(hipFront, hipBack, t) : Mathf.Lerp(hipBack, hipFront, t);
            float hipLocal = hipWorld - pitchComp;
            float knee = stance ? kneeStance : kneeStance + kneeSwingLift * Mathf.Sin(Mathf.PI * t);
            float ankle = -hipWorld - knee + (stance ? ankleBias : ankleBias - 6f * Mathf.Sin(Mathf.PI * t));

            targets[3 * leg] = hipLocal;
            targets[3 * leg + 1] = knee;
            targets[3 * leg + 2] = ankle;
            targets[6 + leg] = -hipWorld * armGain;
        }
    }

    void Jump(float time, out float lean, out float slewScale)
    {
        float hip, knee, ankle, arm;
        if (character == CharacterKind.Technyong)
        {
            // 짧은 다리 전용 도약: 깊게 웅크린 뒤 강하게 차올리고, 공중에서 다리를 배 아래로 바짝 접는다.
            slewScale = 4.0f;
            if (time < .15f)
            {
                hip = -72f; knee = 115f; ankle = -58f; arm = 48f; lean = .58f;
            }
            else if (time < .36f)
            {
                hip = 65f; knee = 0f; ankle = 68f; arm = -70f; lean = .58f;
            }
            else if (time < .80f)
            {
                hip = -72f; knee = 115f; ankle = -50f; arm = -16f; lean = .24f;
            }
            else
            {
                hip = -14f; knee = 24f; ankle = -8f; arm = -12f; lean = .12f;
            }
        }
        else
        {
            slewScale = 1.40f;
            if (time < .215f)
            {
                hip = -50f; knee = 102f; ankle = -46f; arm = 36f; lean = .54f;
            }
            else if (time < .342f)
            {
                hip = 30f; knee = 0f; ankle = 50f; arm = -56f; lean = .24f;
            }
            else if (time < .535f)
            {
                hip = -37f; knee = 78f; ankle = -20f; arm = -18f; lean = .18f;
            }
            else
            {
                hip = -12f; knee = 24f; ankle = -6f; arm = -14f; lean = .14f;
            }
        }
        targets[0] = targets[3] = hip;
        targets[1] = targets[4] = knee;
        targets[2] = targets[5] = ankle;
        targets[6] = targets[7] = arm;
    }
}

// 두 번의 물리 롤아웃 쌍(+noise / -noise)으로 에피소드 보상 기울기를 추정해 정책을 갱신한다.
public sealed class MotorOptimizer
{
    const float Sigma = .10f;
    readonly System.Random random = new System.Random();
    readonly float[] initialCenter, center, noise;
    float[] bestCenter;
    readonly float rate;
    float positiveReturn;
    float bestPairReward = float.NegativeInfinity;
    bool bestPairSucceeded;
    bool positive = true;
    public int Pairs { get; private set; }
    public float[] InitialCenter => (float[])initialCenter.Clone();
    public float[] BestCenter => bestCenter != null ? (float[])bestCenter.Clone() : (float[])center.Clone();
    public float BestPairReward => bestPairReward;

    public MotorOptimizer(MotorSettings settings)
    {
        rate = settings.rate;
        center = settings.initial != null ? (float[])settings.initial.Clone() : MotorPolicy.CreateRandomParameters();
        initialCenter = (float[])center.Clone();
        bestCenter = (float[])center.Clone();
        noise = new float[center.Length];
    }

    public void TrackBest(float pairReward, bool pairSucceededWithoutFall)
    {
        if (!DataFiles.Finite(pairReward)) return;
        bool take = (pairSucceededWithoutFall && !bestPairSucceeded) ||
                    (pairSucceededWithoutFall == bestPairSucceeded && pairReward > bestPairReward);
        if (take)
        {
            bestPairReward = pairReward;
            bestPairSucceeded = pairSucceededWithoutFall;
            bestCenter = (float[])center.Clone();
        }
    }

    public void RestoreBestCenter()
    {
        if (bestCenter != null)
            Array.Copy(bestCenter, center, center.Length);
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
        if (!DataFiles.Finite(episodeReturn)) episodeReturn = -100f;
        if (positive) positiveReturn = episodeReturn;
        else
        {
            float direction = (positiveReturn - episodeReturn) / (1f + Mathf.Abs(positiveReturn) + Mathf.Abs(episodeReturn));
            if (DataFiles.Finite(direction))
            {
                for (int i = 0; i < center.Length; i++)
                {
                    float next = Mathf.Clamp(center[i] + rate * direction * noise[i], -10f, 10f);
                    if (DataFiles.Finite(next)) center[i] = next;
                }
            }
            Pairs++;
        }
        positive = !positive;
    }

    public MotorModel Model(MotorTask task, CharacterKind character) => new MotorModel
    {
        character = character,
        rig = MotorRig.LayoutFor(character),
        task = task,
        environment = MotorModel.EnvironmentFor(task, character),
        completedPairs = Pairs,
        weights = (float[])center.Clone()
    };
}

/// <summary>
/// 걷기·점프 물리 학습(쌍대 ES)의 연속 성공 및 보상 개선 정체를 추적해 조기 종료를 판정한다.
/// </summary>
public sealed class MotorEarlyStopper
{
    public const int DefaultMinPairs = 6;
    public const int DefaultRequiredSuccessPairs = 4;
    public const float DefaultImprovementRatio = 0.015f;

    bool enabled;
    readonly int minPairs;
    readonly int requiredSuccessPairs;
    readonly float improvementRatio;

    public bool Enabled => enabled;
    public float BestReward { get; private set; } = float.NegativeInfinity;
    public int ConsecutiveStableSuccessPairs { get; private set; }
    public bool Triggered { get; private set; }
    public string Reason { get; private set; } = "";

    public MotorEarlyStopper(bool enabled,
        int minPairs = DefaultMinPairs,
        int requiredSuccessPairs = DefaultRequiredSuccessPairs,
        float improvementRatio = DefaultImprovementRatio)
    {
        this.enabled = enabled;
        this.minPairs = Mathf.Max(1, minPairs);
        this.requiredSuccessPairs = Mathf.Max(1, requiredSuccessPairs);
        this.improvementRatio = Mathf.Clamp(improvementRatio, 0.001f, 0.5f);
    }

    public bool RecordPair(int completedPairs, float pairReward, bool pairSuccessWithoutFall)
    {
        if (!DataFiles.Finite(pairReward))
        {
            ConsecutiveStableSuccessPairs = 0;
            return false;
        }

        if (!pairSuccessWithoutFall)
        {
            ConsecutiveStableSuccessPairs = 0;
            return false;
        }

        float threshold = float.IsNegativeInfinity(BestReward)
            ? float.NegativeInfinity
            : BestReward + Mathf.Max(0.25f, Mathf.Abs(BestReward) * improvementRatio);

        if (float.IsNegativeInfinity(BestReward) || pairReward >= threshold)
        {
            BestReward = pairReward;
            ConsecutiveStableSuccessPairs = 1;
            return false;
        }

        if (pairReward > BestReward) BestReward = pairReward;
        ConsecutiveStableSuccessPairs++;

        if (enabled && completedPairs >= minPairs && ConsecutiveStableSuccessPairs >= requiredSuccessPairs)
        {
            Triggered = true;
            Reason = "연속 안정 성공 · 보상 수렴";
            return true;
        }
        return false;
    }

    public void ResetForContinuation(bool disableEarlyStop = true)
    {
        ConsecutiveStableSuccessPairs = 0;
        Triggered = false;
        Reason = "";
        if (disableEarlyStop) enabled = false;
    }
}
