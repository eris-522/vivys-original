using System;
using UnityEngine;

/// <summary>
/// Manages the round countdown timer, integer-second warning ticks, and expiration events.
/// </summary>
public class TimerManager : MonoBehaviour
{
    [Header("Timer Settings")]
    public float roundDuration = 30f;
    public int warningThresholdSeconds = 5;

    public float TimeRemaining { get; private set; }
    public bool IsRunning { get; private set; }

    public event Action<float> OnTimeChanged;
    public event Action OnTimerExpired;

    private int lastWarningSecond = -1;

    void Update()
    {
        if (!IsRunning) return;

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
            AudioManager.Instance?.PlayCountdownTick();
        }

        OnTimeChanged?.Invoke(TimeRemaining);
    }

    /// <summary>
    /// Starts or restarts the countdown from the specified duration (or default roundDuration).
    /// </summary>
    public void StartTimer(float duration = -1f)
    {
        float targetDuration = duration > 0f ? duration : roundDuration;
        TimeRemaining = targetDuration;
        IsRunning = true;
        lastWarningSecond = -1;
        OnTimeChanged?.Invoke(TimeRemaining);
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
        float targetDuration = duration > 0f ? duration : roundDuration;
        TimeRemaining = targetDuration;
        IsRunning = false;
        lastWarningSecond = -1;
        OnTimeChanged?.Invoke(TimeRemaining);
    }
}
