using System;
using System.Collections.Generic;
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

    const int BatchSize = 16;
    const float PolyakTau = .02f;
    readonly Transition[] replay = new Transition[4000];
    readonly Transition[] goalReplay = new Transition[1024];
    readonly List<Transition> episodeBuffer = new List<Transition>();
    readonly QNetwork target;
    readonly float[] gradient = new float[QNetwork.ParameterCount];
    readonly float[] outputGradient = new float[QNetwork.Output];
    readonly int actionCount;
    readonly bool legacy;
    int count, cursor, goalCount, goalCursor, totalSteps, observeSteps, bestGoalSteps = int.MaxValue;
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
        var scores = Network.Predict(state.Features);
        int action = explore
            ? (Random.NextDouble() < Epsilon ? Random.Next(actionCount) : QNetwork.ArgMax(scores, actionCount))
            : QNetwork.ArgMaxValid(scores, state.Features, actionCount);
        float angle = legacy ? ContinuousMap.LegacyAngle(action) : ContinuousMap.RelativeAngle(state.Bearing, action);
        return new Steering(action, angle);
    }

    public override void Observe(PolicyState state, Steering action, float reward, PolicyState next, bool terminal)
    {
        var item = new Transition
        {
            State = state.Features, Action = action.Choice, Next = next.Features, Reward = reward, Terminal = terminal
        };
        replay[cursor] = item;
        cursor = (cursor + 1) % replay.Length;
        if (count < replay.Length) count++;
        episodeBuffer.Add(item);

        if (terminal)
        {
            if (reward > 10f && (bestGoalSteps == int.MaxValue || episodeBuffer.Count <= bestGoalSteps + 12))
            {
                if (episodeBuffer.Count < bestGoalSteps) bestGoalSteps = episodeBuffer.Count;
                for (int i = 0; i < episodeBuffer.Count; i++)
                {
                    goalReplay[goalCursor] = episodeBuffer[i];
                    goalCursor = (goalCursor + 1) % goalReplay.Length;
                    if (goalCount < goalReplay.Length) goalCount++;
                }
            }
            episodeBuffer.Clear();
        }

        observeSteps++;
        if (count < BatchSize || (observeSteps & 1) != 0) return;

        // 경험 재생 + 최단 성공 경로 우선 샘플링 + Double DQN Polyak 소프트 타깃으로 고속·안정 수렴.
        Array.Clear(gradient, 0, gradient.Length);
        int goalMix = goalCount > 0 ? 5 : 0;
        for (int i = 0; i < BatchSize; i++)
        {
            var sample = i < goalMix ? goalReplay[Random.Next(goalCount)] : replay[Random.Next(count)];
            float expected = sample.Reward;
            if (!sample.Terminal)
            {
                int bestNext = QNetwork.ArgMax(Network.Predict(sample.Next), actionCount);
                expected += Discount * target.Predict(sample.Next)[bestNext];
            }
            float current = Network.Predict(sample.State)[sample.Action];
            outputGradient[sample.Action] = Mathf.Clamp(current - expected, -4f, 4f);
            Network.AccumulateGradient(sample.State, outputGradient, gradient);
            outputGradient[sample.Action] = 0f;
        }
        totalSteps++;
        float lr = Settings.LearningRate / (1f + totalSteps * .00008f);
        Network.ApplyGradient(gradient, lr, BatchSize);
        for (int p = 0; p < QNetwork.ParameterCount; p++)
            target.Parameters[p] += PolyakTau * (Network.Parameters[p] - target.Parameters[p]);
    }

    public override void EndEpisode()
    {
        episodeBuffer.Clear();
        base.EndEpisode();
    }
}
