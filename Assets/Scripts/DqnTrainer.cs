using System;
using UnityEngine;

public sealed class DqnTrainer : LearningPolicy
{
    struct Transition
    {
        public float[] State, Next;
        public int Action;
        public float Reward;
        public bool Terminal;
    }

    const int BatchSize = 32, TargetInterval = 200;
    readonly Transition[] replay = new Transition[10000];
    readonly QNetwork target;
    readonly float[] gradient = new float[QNetwork.ParameterCount];
    readonly float[] outputGradient = new float[QNetwork.Output];
    readonly int actionCount;
    readonly bool legacy;
    int count, cursor, updates;
    public override QNetwork Network { get; }

    public DqnTrainer(LearningSettings settings, System.Random random, bool legacy = false, int actionCount = QNetwork.Output)
        : base(settings, random)
    {
        this.actionCount = actionCount;
        this.legacy = legacy;
        Network = new QNetwork(random, settings.InitialParameters);
        target = new QNetwork(random, Network.Parameters);
    }

    public override Steering Choose(PolicyState state, bool explore)
    {
        int action = explore && Random.NextDouble() < Epsilon
            ? Random.Next(actionCount) : QNetwork.ArgMax(Network.Predict(state.Features), actionCount);
        float angle = legacy ? ContinuousMap.LegacyAngle(action) : ContinuousMap.RelativeAngle(state.Bearing, action);
        return new Steering(action, angle);
    }

    public override void Observe(PolicyState state, Steering action, float reward, PolicyState next, bool terminal)
    {
        replay[cursor] = new Transition { State = state.Features, Action = action.Choice, Next = next.Features,
            Reward = reward, Terminal = terminal };
        cursor = (cursor + 1) % replay.Length;
        if (count < replay.Length) count++;
        if (count < BatchSize) return;

        // 위치마다 관찰값이 다르므로 경험 재생에 실제 관찰을 보관한다.
        Array.Clear(gradient, 0, gradient.Length);
        for (int i = 0; i < BatchSize; i++)
        {
            var sample = replay[Random.Next(count)];
            float expected = sample.Reward;
            if (!sample.Terminal)
            {
                var nextValues = target.Predict(sample.Next);
                expected += Discount * nextValues[QNetwork.ArgMax(nextValues, actionCount)];
            }
            float current = Network.Predict(sample.State)[sample.Action];
            outputGradient[sample.Action] = Mathf.Clamp(current - expected, -1f, 1f);
            Network.AccumulateGradient(sample.State, outputGradient, gradient);
            outputGradient[sample.Action] = 0f;
        }
        Network.ApplyGradient(gradient, Settings.LearningRate, BatchSize);
        if (++updates % TargetInterval == 0) target.SetParameters(Network.Parameters);
    }
}

