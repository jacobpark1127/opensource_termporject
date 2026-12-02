using System;
using System.Collections.Generic;
using UnityEngine;

public enum LearningMethod { QLearning, Dqn, Reinforce }

public sealed class LearningSettings
{
    public float GoalReward, CollisionPenalty, MoveReward, LearningRate, Epsilon, MinEpsilon, EpsilonDecay;
    public int Episodes, MaxSteps;
    public float[] InitialParameters;

    public static LearningSettings Recommended(LearningMethod method)
    {
        switch (method)
        {
            case LearningMethod.QLearning:
                return new LearningSettings
                {
                    GoalReward = 30f,
                    CollisionPenalty = -2.5f,
                    MoveReward = -.04f,
                    Episodes = 700,
                    MaxSteps = 220,
                    LearningRate = .45f,
                    Epsilon = 1f,
                    MinEpsilon = .02f,
                    EpsilonDecay = .993f
                };
            case LearningMethod.Dqn:
                return new LearningSettings
                {
                    GoalReward = 35f,
                    CollisionPenalty = -2.2f,
                    MoveReward = -.03f,
                    Episodes = 800,
                    MaxSteps = 240,
                    LearningRate = .009f,
                    Epsilon = 1f,
                    MinEpsilon = .01f,
                    EpsilonDecay = .994f
                };
            default: // REINFORCE
                return new LearningSettings
                {
                    GoalReward = 40f,
                    CollisionPenalty = -2.0f,
                    MoveReward = -.02f,
                    Episodes = 900,
                    MaxSteps = 240,
                    LearningRate = .009f,
                    Epsilon = 1f,
                    MinEpsilon = .02f,
                    EpsilonDecay = .9945f
                };
        }
    }
}

public readonly struct PolicyState
{
    public readonly int Bin, FineBin;
    public readonly float Bearing;
    public readonly float[] Features;

    public PolicyState(int bin, int fineBin, float bearing, float[] features)
    {
        Bin = bin;
        FineBin = fineBin;
        Bearing = bearing;
        Features = features;
    }
}

public readonly struct Steering
{
    public readonly int Choice;
    public readonly float Angle, Latent;

    public Steering(int choice, float angle, float latent = 0)
    {
        Choice = choice;
        Angle = angle;
        Latent = latent;
    }
}

public abstract class LearningPolicy
{
    public const float Discount = .99f;
    protected readonly System.Random Random;
    protected readonly LearningSettings Settings;

    protected LearningPolicy(LearningSettings settings, System.Random random)
    {
        Settings = settings;
        Random = random;
        Epsilon = settings.Epsilon;
    }

    public float Epsilon { get; protected set; }
    public virtual QNetwork Network => null;
    public abstract Steering Choose(PolicyState state, bool explore);
    public abstract void Observe(PolicyState state, Steering action, float reward, PolicyState next, bool terminal);
    public virtual void EndEpisode() => Epsilon = Mathf.Max(Settings.MinEpsilon, Epsilon * Settings.EpsilonDecay);
    public void EnsureMinimumEpsilon(float minimum)
    {
        if (Epsilon < minimum) Epsilon = Mathf.Clamp01(minimum);
    }

    public static LearningPolicy Create(LearningMethod method, LearningSettings settings, ContinuousMap map,
        System.Random random = null)
    {
        random = random ?? new System.Random();
        switch (method)
        {
            case LearningMethod.QLearning: return new TabularPolicy(settings, random, map.FineBinCount);
            case LearningMethod.Dqn: return new DqnTrainer(settings, random);
            default: return new ReinforcePolicy(settings, random);
        }
    }
}

sealed class TabularPolicy : LearningPolicy
{
    struct StepRecord
    {
        public int StateBin, NextBin, Choice;
        public float Reward;
        public bool Terminal;
    }

    readonly float[][] values;
    readonly int[][] visits;
    readonly List<StepRecord> episode = new List<StepRecord>();
    bool epReached;

    public int Bins => values.Length;

    public TabularPolicy(LearningSettings settings, System.Random random, int bins) : base(settings, random)
    {
        values = new float[bins][];
        visits = new int[bins][];
        for (int i = 0; i < values.Length; i++)
        {
            values[i] = new float[ContinuousMap.ActionCount];
            visits[i] = new int[ContinuousMap.ActionCount];
        }
    }

    public float[] Export()
    {
        var output = new float[values.Length * ContinuousMap.ActionCount];
        for (int i = 0; i < values.Length; i++)
            Array.Copy(values[i], 0, output, i * ContinuousMap.ActionCount, ContinuousMap.ActionCount);
        return output;
    }

    public void Import(float[] weights)
    {
        for (int i = 0; i < values.Length; i++)
            Array.Copy(weights, i * ContinuousMap.ActionCount, values[i], 0, ContinuousMap.ActionCount);
    }

    public override Steering Choose(PolicyState state, bool explore)
    {
        int action = explore && Random.NextDouble() < Epsilon
            ? Random.Next(ContinuousMap.ActionCount) : QNetwork.ArgMax(values[state.FineBin]);
        return new Steering(action, ContinuousMap.RelativeAngle(state.Bearing, action));
    }

    public override void Observe(PolicyState state, Steering action, float reward, PolicyState next, bool terminal)
    {
        if (terminal && reward > 10f) epReached = true;
        int visit = ++visits[state.FineBin][action.Choice];
        UpdateCell(state.FineBin, action.Choice, reward, next.FineBin, terminal, 1f, visit);
        episode.Add(new StepRecord
        {
            StateBin = state.FineBin, NextBin = next.FineBin, Choice = action.Choice, Reward = reward, Terminal = terminal
        });
    }

    void UpdateCell(int bin, int choice, float reward, int nextBin, bool terminal, float scale, int visit)
    {
        var current = values[bin];
        float alpha = scale * Mathf.Max(.06f, Settings.LearningRate / (1f + .025f * visit));
        float target = reward + (terminal || (reward < 0f && nextBin == bin) ? 0f : Discount * values[nextBin][QNetwork.ArgMax(values[nextBin])]);
        current[choice] += alpha * (target - current[choice]);
    }

    public override void EndEpisode()
    {
        // 에피소드 역방향 백업으로 목표 도달 보상을 시작 지점까지 빠르게 전파한다.
        float scale = epReached ? 1f : .4f;
        for (int i = episode.Count - 1; i >= 0; i--)
        {
            var step = episode[i];
            UpdateCell(step.StateBin, step.Choice, step.Reward, step.NextBin, step.Terminal, scale, visits[step.StateBin][step.Choice]);
        }
        episode.Clear();
        epReached = false;
        base.EndEpisode();
    }
}

sealed class ReinforcePolicy : LearningPolicy
{
    const int Actions = QNetwork.Output, ReplayCap = 4000, GoalCap = 1024, Batch = 16;
    const float PolyakTau = .02f, PolicyTau = .08f, SilWeight = .15f;
    struct Sample
    {
        public float[] State, Next;
        public int Choice;
        public float Reward;
        public bool Terminal;
    }

    readonly List<Sample> trajectory = new List<Sample>();
    readonly Sample[] replay = new Sample[ReplayCap];
    readonly Sample[] goalReplay = new Sample[GoalCap];
    readonly QNetwork critic, targetCritic;
    readonly float[] probabilities = new float[Actions];
    readonly float[] targetProbs = new float[Actions];
    readonly float[] criticGrad = new float[Actions];
    readonly float[] actorGrad = new float[Actions];
    readonly float[] gradient = new float[QNetwork.ParameterCount];
    readonly float[] actorParamGrad = new float[QNetwork.ParameterCount];
    int replayCount, replayCursor, goalCount, goalCursor, stepCount, observeCount, bestGoalSteps = int.MaxValue;
    public override QNetwork Network { get; }

    public ReinforcePolicy(LearningSettings settings, System.Random random) : base(settings, random)
    {
        Network = new QNetwork(random, settings.InitialParameters);
        critic = new QNetwork(random);
        targetCritic = new QNetwork(random, critic.Parameters);
    }

    int Softmax(float[] scores, float temp = 1f)
    {
        int best = QNetwork.ArgMax(scores, Actions);
        float total = 0f;
        for (int i = 0; i < Actions; i++)
        {
            probabilities[i] = Mathf.Exp(Mathf.Clamp((scores[i] - scores[best]) / temp, -12f, 0f));
            total += probabilities[i];
        }
        for (int i = 0; i < Actions; i++)
            probabilities[i] /= total;
        return best;
    }

    public override Steering Choose(PolicyState state, bool explore)
    {
        var scores = Network.Predict(state.Features);
        int choice;
        if (!explore)
        {
            choice = QNetwork.ArgMaxValid(scores, state.Features, Actions);
        }
        else if (Random.NextDouble() < Epsilon)
        {
            choice = Random.Next(Actions);
        }
        else
        {
            Softmax(scores, .35f);
            double draw = Random.NextDouble();
            for (choice = 0; choice < Actions - 1; choice++)
            {
                draw -= probabilities[choice];
                if (draw < 0) break;
            }
        }
        return new Steering(choice, ContinuousMap.RelativeAngle(state.Bearing, choice));
    }

    public override void Observe(PolicyState state, Steering action, float reward, PolicyState next, bool terminal)
    {
        var item = new Sample
        {
            State = state.Features, Next = next.Features, Choice = action.Choice,
            Reward = reward, Terminal = terminal
        };
        trajectory.Add(item);
        replay[replayCursor] = item;
        replayCursor = (replayCursor + 1) % ReplayCap;
        if (replayCount < ReplayCap) replayCount++;

        int goalSlack = goalCount >= 200 ? 6 : 14;
        if (terminal && reward > 10f && (bestGoalSteps == int.MaxValue || trajectory.Count <= bestGoalSteps + goalSlack))
        {
            if (trajectory.Count < bestGoalSteps) bestGoalSteps = trajectory.Count;
            for (int i = 0; i < trajectory.Count; i++)
            {
                goalReplay[goalCursor] = trajectory[i];
                goalCursor = (goalCursor + 1) % GoalCap;
                if (goalCount < GoalCap) goalCount++;
            }
        }

        observeCount++;
        if (replayCount < Batch || (observeCount & 1) != 0) return;

        // Actor-Critic + Self-Imitation 기반 볼츠만 KL 정책 증류.
        stepCount++;
        float lr = Settings.LearningRate / (1f + stepCount * .00006f);
        Array.Clear(gradient, 0, gradient.Length);
        Array.Clear(actorParamGrad, 0, actorParamGrad.Length);
        int goalMix = goalCount > 0 ? 5 : 0;
        for (int k = 0; k < Batch; k++)
        {
            bool fromGoal = k < goalMix;
            var sm = fromGoal ? goalReplay[Random.Next(goalCount)] : replay[Random.Next(replayCount)];
            float expected = sm.Reward;
            if (!sm.Terminal)
            {
                int bestNext = QNetwork.ArgMax(critic.Predict(sm.Next), Actions);
                expected += Discount * targetCritic.Predict(sm.Next)[bestNext];
            }
            var qVals = critic.Predict(sm.State);
            criticGrad[sm.Choice] = Mathf.Clamp(qVals[sm.Choice] - expected, -4f, 4f);
            critic.AccumulateGradient(sm.State, criticGrad, gradient);
            criticGrad[sm.Choice] = 0f;

            var tVals = targetCritic.Predict(sm.State);
            var scores = Network.Predict(sm.State);
            Softmax(scores);
            float maxQ = tVals[QNetwork.ArgMax(tVals, Actions)];
            float sumExp = 0f;
            for (int a = 0; a < Actions; a++)
            {
                targetProbs[a] = Mathf.Exp(Mathf.Clamp((tVals[a] - maxQ) / PolicyTau, -12f, 0f));
                sumExp += targetProbs[a];
            }
            float sil = fromGoal ? SilWeight : 0f;
            for (int a = 0; a < Actions; a++)
            {
                float target = (1f - sil) * (targetProbs[a] / sumExp) + (a == sm.Choice ? sil : 0f);
                actorGrad[a] = probabilities[a] - target;
            }
            Network.AccumulateGradient(sm.State, actorGrad, actorParamGrad);
        }
        critic.ApplyGradient(gradient, lr, Batch);
        for (int p = 0; p < QNetwork.ParameterCount; p++)
            targetCritic.Parameters[p] += PolyakTau * (critic.Parameters[p] - targetCritic.Parameters[p]);
        Network.ApplyGradient(actorParamGrad, lr * 1.5f, Batch);
    }

    public override void EndEpisode()
    {
        if (goalCount > 0)
        {
            float lr = Settings.LearningRate / (1f + stepCount * .00006f);
            for (int pass = 0; pass < 2; pass++)
            {
                Array.Clear(actorParamGrad, 0, actorParamGrad.Length);
                for (int k = 0; k < 16; k++)
                {
                    var sm = goalReplay[Random.Next(goalCount)];
                    var tVals = targetCritic.Predict(sm.State);
                    var scores = Network.Predict(sm.State);
                    Softmax(scores);
                    float maxQ = tVals[QNetwork.ArgMax(tVals, Actions)];
                    float sumExp = 0f;
                    for (int a = 0; a < Actions; a++)
                    {
                        targetProbs[a] = Mathf.Exp(Mathf.Clamp((tVals[a] - maxQ) / .06f, -12f, 0f));
                        sumExp += targetProbs[a];
                    }
                    for (int a = 0; a < Actions; a++)
                    {
                        float target = (1f - SilWeight) * (targetProbs[a] / sumExp) + (a == sm.Choice ? SilWeight : 0f);
                        actorGrad[a] = probabilities[a] - target;
                    }
                    Network.AccumulateGradient(sm.State, actorGrad, actorParamGrad);
                }
                Network.ApplyGradient(actorParamGrad, lr, 16);
            }
        }
        trajectory.Clear();
        base.EndEpisode();
    }
}

/// <summary>
/// 길찾기 AI 학습의 수렴 여부를 탐욕 평가(Evaluate) 기준으로 추적해 조기 종료를 판정한다.
/// </summary>
public sealed class NavigationEarlyStopper
{
    public const float DefaultEpsilonThreshold = 0.15f;
    public const float DefaultNearOptimalRatio = 1.08f;
    public const int DefaultRequiredSuccessStreak = 4;
    public const int DefaultPatienceEvaluations = 4;
    const float ImprovementMargin = 0.99f;

    bool enabled;
    readonly int minEpisodes;
    readonly float optimalDistance;
    readonly float epsilonThreshold;
    readonly float nearOptimalRatio;
    readonly int requiredSuccessStreak;
    readonly int patienceEvaluations;

    public bool Enabled => enabled;
    public int MinEpisodes => minEpisodes;
    public float BestDistance { get; private set; } = float.PositiveInfinity;
    public int BestAttempts { get; private set; } = int.MaxValue;
    public int ConsecutiveSuccesses { get; private set; }
    public int StaleEvaluations { get; private set; }
    public bool Triggered { get; private set; }
    public string Reason { get; private set; } = "";

    public NavigationEarlyStopper(bool enabled, int targetEpisodes, float optimalDistance,
        float epsilonThreshold = DefaultEpsilonThreshold,
        float nearOptimalRatio = DefaultNearOptimalRatio,
        int requiredSuccessStreak = DefaultRequiredSuccessStreak,
        int patienceEvaluations = DefaultPatienceEvaluations)
    {
        this.enabled = enabled;
        minEpisodes = Mathf.Max(20, Mathf.CeilToInt(targetEpisodes * 0.25f));
        this.optimalDistance = optimalDistance;
        this.epsilonThreshold = epsilonThreshold;
        this.nearOptimalRatio = nearOptimalRatio;
        this.requiredSuccessStreak = Mathf.Max(1, requiredSuccessStreak);
        this.patienceEvaluations = Mathf.Max(1, patienceEvaluations);
    }

    public bool RecordEvaluation(int completedEpisodes, float epsilon, bool reached, float distance, int attempts,
        out bool isNewBest)
    {
        isNewBest = false;
        if (!reached || !DataFiles.Finite(distance))
        {
            ConsecutiveSuccesses = 0;
            StaleEvaluations = 0;
            return false;
        }

        ConsecutiveSuccesses++;
        bool meaningfulImprovement = float.IsPositiveInfinity(BestDistance) || distance < BestDistance * ImprovementMargin;
        if (meaningfulImprovement)
        {
            BestDistance = distance;
            BestAttempts = attempts;
            StaleEvaluations = 0;
            isNewBest = true;
        }
        else
        {
            if (distance < BestDistance || (Mathf.Abs(distance - BestDistance) <= 1e-4f && attempts < BestAttempts))
            {
                BestDistance = distance;
                BestAttempts = attempts;
                isNewBest = true;
            }
            StaleEvaluations++;
        }

        if (!enabled || completedEpisodes < minEpisodes || epsilon > epsilonThreshold)
            return false;

        if (ConsecutiveSuccesses >= requiredSuccessStreak)
        {
            bool nearOptimal = DataFiles.Finite(optimalDistance) && optimalDistance > 0f &&
                               BestDistance <= optimalDistance * nearOptimalRatio;
            bool plateaued = StaleEvaluations >= patienceEvaluations;
            if (nearOptimal || plateaued)
            {
                Triggered = true;
                Reason = nearOptimal ? "최적 경로 근접 수렴" : "성능 개선 정체 수렴";
                return true;
            }
        }
        return false;
    }

    public void ResetForContinuation(bool disableEarlyStop = true)
    {
        ConsecutiveSuccesses = 0;
        StaleEvaluations = 0;
        Triggered = false;
        Reason = "";
        if (disableEarlyStop) enabled = false;
    }
}
