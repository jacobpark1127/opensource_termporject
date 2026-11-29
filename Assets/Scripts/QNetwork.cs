using System;
using UnityEngine;

// DQN의 Q값과 REINFORCE의 행동 점수는 같은 망 구조를 사용한다.
public sealed class QNetwork
{
    public const int Input = ContinuousMap.ObservationCount, Hidden = 32, Output = ContinuousMap.ActionCount;
    const float LeakySlope = .05f;
    public const int HiddenBias = Input * Hidden, OutputWeights = HiddenBias + Hidden;
    public const int OutputBias = OutputWeights + Hidden * Output, ParameterCount = OutputBias + Output;

    readonly float[] hidden = new float[Hidden];
    readonly float[] output = new float[Output];
    public readonly float[] Parameters = new float[ParameterCount];

    public QNetwork(System.Random random, float[] initial = null)
    {
        if (initial != null)
        {
            SetParameters(initial);
            return;
        }
        Randomize(random, 0, Input, Hidden);
        Randomize(random, OutputWeights, Hidden, Output);
    }

    void Randomize(System.Random random, int start, int inputs, int outputs)
    {
        double limit = Math.Sqrt(6.0 / (inputs + outputs));
        for (int i = 0; i < inputs * outputs; i++)
            Parameters[start + i] = (float)((2 * random.NextDouble() - 1) * limit);
    }

    public void SetParameters(float[] parameters) => Array.Copy(parameters, Parameters, ParameterCount);

    // 반환 배열은 다음 순전파에서 재사용된다.
    public float[] Predict(float[] state)
    {
        for (int j = 0; j < Hidden; j++)
        {
            float value = Parameters[HiddenBias + j];
            for (int i = 0; i < Input; i++) value += state[i] * Parameters[i * Hidden + j];
            hidden[j] = value >= 0f ? value : LeakySlope * value;
        }
        for (int a = 0; a < Output; a++)
        {
            float value = Parameters[OutputBias + a];
            for (int j = 0; j < Hidden; j++) value += hidden[j] * Parameters[OutputWeights + j * Output + a];
            output[a] = value;
        }
        return output;
    }

    public static int ArgMax(float[] values, int count = Output)
    {
        int best = 0;
        for (int a = 1; a < count; a++)
            if (values[a] > values[best]) best = a;
        return best;
    }

    public static int ArgMaxValid(float[] values, float[] features, int count = Output)
    {
        int best = -1;
        for (int a = 0; a < count; a++)
        {
            if (features != null && features[Input - Output + a] > .5f) continue;
            if (best < 0 || values[a] > values[best]) best = a;
        }
        return best >= 0 ? best : ArgMax(values, count);
    }

    // 직전 순전파의 ReLU 활성값과 출력 기울기로 파라미터 기울기를 누적한다.
    public void AccumulateGradient(float[] state, float[] outputGradient, float[] gradient)
    {
        for (int j = 0; j < Hidden; j++)
        {
            float slope = hidden[j] >= 0f ? 1f : LeakySlope;
            float delta = 0f;
            for (int a = 0; a < Output; a++)
            {
                int weight = OutputWeights + j * Output + a;
                delta += outputGradient[a] * Parameters[weight];
                gradient[weight] += outputGradient[a] * hidden[j];
            }
            delta *= slope;
            gradient[HiddenBias + j] += delta;
            for (int i = 0; i < Input; i++) gradient[i * Hidden + j] += delta * state[i];
        }
        for (int a = 0; a < Output; a++) gradient[OutputBias + a] += outputGradient[a];
    }

    public void ApplyGradient(float[] gradient, float rate, int batchSize)
    {
        for (int i = 0; i < ParameterCount; i++)
            Parameters[i] -= rate * Mathf.Clamp(gradient[i] / batchSize, -2f, 2f);
    }
}

