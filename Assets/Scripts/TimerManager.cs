using System;
using UnityEngine;

/// <summary>
/// Manages the round countdown timer, integer-second warning ticks, and expiration events.
/// </summary>
public class TimerManager : MonoBehaviour
{
    [Header("Timer Settings")]
    public float roundDuration = 30f;
    public int warningThresholdSeconds = 10;
    public bool isInfiniteTime;

    public float TimeRemaining { get; private set; }
    public bool IsRunning { get; private set; }

    public event Action<float> OnTimeChanged;
    public event Action OnTimerExpired;

    private int lastWarningSecond = -1;

    void Update()
    {
        if (!IsRunning || isInfiniteTime) return;

        TimeRemaining -= Time.deltaTime;
        if (TimeRemaining <= 0f)
        {
            TimeRemaining = 0f;
            IsRunning = false;
            OnTimeChanged?.Invoke(TimeRemaining);
            OnTimerExpired?.Invoke();
            return;
        }

        int currentWholeSecond = Mathf.CeilToInt(TimeRemaining);
        if (currentWholeSecond <= warningThresholdSeconds && currentWholeSecond > 0 && currentWholeSecond != lastWarningSecond)
        {
            lastWarningSecond = currentWholeSecond;
            if (currentWholeSecond == 10)
                AudioManager.Instance?.PlayCountdown10s();
            else
                AudioManager.Instance?.PlayCountdownTick(currentWholeSecond);
        }

        OnTimeChanged?.Invoke(TimeRemaining);
    }

    /// <summary>
    /// Starts or restarts the countdown from the specified duration (or default roundDuration).
    /// </summary>
    public void StartTimer(float duration = -1f)
    {
        isInfiniteTime = false;
        float targetDuration = duration > 0f ? duration : roundDuration;
        TimeRemaining = targetDuration;
        IsRunning = true;
        lastWarningSecond = -1;
        OnTimeChanged?.Invoke(TimeRemaining);
    }

    /// <summary>
    /// Configures the timer for infinite time mode (never expires).
    /// </summary>
    public void StartInfiniteTimer()
    {
        isInfiniteTime = true;
        IsRunning = false;
        TimeRemaining = -1f;
        lastWarningSecond = -1;
        OnTimeChanged?.Invoke(-1f);
    }

    /// <summary>
    /// Pauses or stops the countdown without firing expiration.
    /// </summary>
    public void StopTimer()
    {
        IsRunning = false;
    }

    /// <summary>
    /// Resets the countdown display without starting it.
    /// </summary>
    public void ResetTimer(float duration = -1f)
    {
        isInfiniteTime = false;
        float targetDuration = duration > 0f ? duration : roundDuration;
        TimeRemaining = targetDuration;
        IsRunning = false;
        lastWarningSecond = -1;
        OnTimeChanged?.Invoke(TimeRemaining);
    }
}
