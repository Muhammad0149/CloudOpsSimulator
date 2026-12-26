using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>What the player's money was spent on.</summary>
public enum CostType { Upkeep, Building, Upgrades, Repairs, UsageFees, AutoScaling, Attacks }

/// <summary>What happened in a short stretch of the game. Counts and money are totals of that stretch.</summary>
[Serializable]
public struct MetricSample
{
    public float Time;    // simulation clock at its end
    public float Seconds; // how long it lasted
    public float Budget, Reputation; // at its end
    public float Earned, RunningCost;
    public int Served, Lost;
    public float ResponseSum; // seconds from arrival to completion, over all served requests
    public int Wave;
}

/// <summary>
/// The whole game as a list of samples, for the charts of the metrics panel. Starts with one sample a second.
/// When the list is full, neighbours are merged and samples get twice as long, so it always covers
/// the whole game without growing.
/// </summary>
public class MetricsHistory
{
    public const int MaxSamples = 300;

    private readonly List<MetricSample> _samples = new List<MetricSample>();
    private MetricSample _pending;
    private float _interval = 1f;

    /// <summary>Oldest first.</summary>
    public IReadOnlyList<MetricSample> Samples => _samples;

    public void Add(MetricSample s)
    {
        _pending = _pending.Seconds > 0f ? Merge(_pending, s) : s;
        if (_pending.Seconds >= _interval * 0.95f) Commit();
    }

    /// <summary>Adds the last, shorter sample when the game is over.</summary>
    public void Finish()
    {
        if (_pending.Seconds > 0f) Commit();
    }

    private void Commit()
    {
        _samples.Add(_pending);
        _pending = default;
        if (_samples.Count < MaxSamples) return;

        for (int i = 0; i < MaxSamples / 2; i++) _samples[i] = Merge(_samples[2 * i], _samples[2 * i + 1]);
        _samples.RemoveRange(MaxSamples / 2, MaxSamples - MaxSamples / 2);
        _interval *= 2f;
    }

    public void Clear()
    {
        _samples.Clear();
        _pending = default;
        _interval = 1f;
    }

    public void Restore(List<MetricSample> samples)
    {
        Clear();
        if (samples == null || samples.Count == 0) return;
        _samples.AddRange(samples);
        foreach (MetricSample s in samples) _interval = Mathf.Max(_interval, Mathf.Round(s.Seconds));
    }

    /// <summary>The samples up to and including one, going back at least this many seconds, as one.</summary>
    public MetricSample Window(int end, float seconds)
    {
        MetricSample total = _samples[end];
        for (int i = end - 1; i >= 0 && total.Seconds < seconds - 0.05f; i--) total = Merge(_samples[i], total);
        return total;
    }

    private static MetricSample Merge(MetricSample a, MetricSample b)
    {
        b.Seconds += a.Seconds;
        b.Earned += a.Earned;
        b.RunningCost += a.RunningCost;
        b.Served += a.Served;
        b.Lost += a.Lost;
        b.ResponseSum += a.ResponseSum;
        return b;
    }
}
