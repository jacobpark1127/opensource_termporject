using System;
using System.Collections.Generic;
using UnityEngine;

public enum LearningMethod { QLearning, Dqn, Reinforce }

public sealed class LearningSettings
{
    public float GoalReward, CollisionPenalty, MoveReward, LearningRate, Epsilon, MinEpsilon, EpsilonDecay;
    public int Episodes, MaxSteps;
    public float[] InitialParameters;
}

public readonly struct PolicyState
{
    public readonly int Bin;
    public readonly float Bearing;
    public readonly float[] Features;

    public PolicyState(int bin, float bearing, float[] features)
    {
        Bin = bin;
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

    public static LearningPolicy Create(LearningMethod method, LearningSettings settings, ContinuousMap map,
        System.Random random = null)
    {
        random = random ?? new System.Random();
        switch (method)
        {
            case LearningMethod.QLearning: return new TabularPolicy(settings, random, map.BinCount);
            case LearningMethod.Dqn: return new DqnTrainer(settings, random);
            default: return new ReinforcePolicy(settings, random);
        }
    }
}

sealed class TabularPolicy : LearningPolicy
{
    readonly float[][] values;

    public TabularPolicy(LearningSettings settings, System.Random random, int bins) : base(settings, random)
    {
        values = new float[bins][];
        for (int i = 0; i < values.Length; i++) values[i] = new float[ContinuousMap.ActionCount];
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
            ? Random.Next(ContinuousMap.ActionCount) : QNetwork.ArgMax(values[state.Bin]);
        return new Steering(action, ContinuousMap.RelativeAngle(state.Bearing, action));
    }

    public override void Observe(PolicyState state, Steering action, float reward, PolicyState next, bool terminal)
    {
        var current = values[state.Bin];
        float target = reward + (terminal ? 0f : Discount * values[next.Bin][QNetwork.ArgMax(values[next.Bin])]);
        current[action.Choice] += Settings.LearningRate * (target - current[action.Choice]);
    }
}

sealed class ReinforcePolicy : LearningPolicy
{
    const int Components = QNetwork.Output / 2;
    const float Noise = .45f;
    struct Sample
    {
        public float[] State;
        public Steering Action;
        public float Reward;
    }

    readonly List<Sample> trajectory = new List<Sample>();
    readonly float[] probabilities = new float[Components];
    readonly float[] outputGradient = new float[QNetwork.Output];
    readonly float[] gradient = new float[QNetwork.ParameterCount];
    public override QNetwork Network { get; }

    public ReinforcePolicy(LearningSettings settings, System.Random random) : base(settings, random) =>
        Network = new QNetwork(random, settings.InitialParameters);

    int Softmax(float[] scores)
    {
        int best = QNetwork.ArgMax(scores, Components);
        float total = 0f;
        for (int i = 0; i < Components; i++)
        {
            probabilities[i] = Mathf.Exp(scores[i] - scores[best]);
            total += probabilities[i];
        }
        for (int i = 0; i < Components; i++) probabilities[i] /= total;
        return best;
    }

    static float Mean(int component, float squashed) => component * Mathf.PI * .5f + Mathf.PI * squashed;

    public override Steering Choose(PolicyState state, bool explore)
    {
        var scores = Network.Predict(state.Features);
        int choice = Softmax(scores);
        if (explore)
        {
            double draw = Random.NextDouble();
            for (choice = 0; choice < Components - 1; choice++)
            {
                draw -= probabilities[choice];
                if (draw < 0) break;
            }
        }
        float offset = Mean(choice, (float)Math.Tanh(scores[Components + choice]));
        if (explore)
        {
            // 혼합 정규분포에서 연속 각도를 뽑는다. 잠재 표본은 정책 기울기에 사용한다.
            double magnitude = Math.Sqrt(-2 * Math.Log(1 - Random.NextDouble()));
            offset += Noise * (float)(magnitude * Math.Cos(2 * Math.PI * Random.NextDouble()));
        }
        return new Steering(choice, state.Bearing + offset, offset);
    }

    public override void Observe(PolicyState state, Steering action, float reward, PolicyState next, bool terminal) =>
        trajectory.Add(new Sample { State = state.Features, Action = action, Reward = reward });

    public override void EndEpisode()
    {
        if (trajectory.Count == 0) return;
        Array.Clear(gradient, 0, gradient.Length);
        float returns = 0f;
        float weight = Mathf.Pow(Discount, trajectory.Count - 1);
        for (int i = trajectory.Count - 1; i >= 0; i--)
        {
            var sample = trajectory[i];
            returns = sample.Reward + Discount * returns;
            var scores = Network.Predict(sample.State);
            Softmax(scores);
            int component = sample.Action.Choice;
            float squashed = (float)Math.Tanh(scores[Components + component]);
            for (int a = 0; a < Components; a++)
                outputGradient[a] = (probabilities[a] - (a == component ? 1f : 0f)) * returns * weight;

            int meanOutput = Components + component;
            float error = Mean(component, squashed) - sample.Action.Latent;
            outputGradient[meanOutput] = error * Mathf.PI * (1f - squashed * squashed)
                / (Noise * Noise) * returns * weight;
            Network.AccumulateGradient(sample.State, outputGradient, gradient);
            outputGradient[meanOutput] = 0f;
            weight /= Discount;
        }
        Network.ApplyGradient(gradient, Settings.LearningRate, trajectory.Count);
        trajectory.Clear();
    }
}

