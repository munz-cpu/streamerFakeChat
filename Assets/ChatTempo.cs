using System;
using UnityEngine;
using Random = UnityEngine.Random;

internal sealed class ChatTempo
{
    private readonly Vector2 quietSeconds;
    private readonly Vector2 burstSeconds;
    private readonly float quietGap;
    private readonly float burstGap;
    private double phaseStart;
    private double phaseEnd;
    private double lastUpdate;
    private double messageProgress;
    private float messageTarget;
    private float quietActivity;
    private float peakActivity;
    private bool bursting;

    public float Activity { get; private set; }

    public ChatTempo(Vector2 quietSeconds, Vector2 burstSeconds, float quietGap, float burstGap)
    {
        this.quietSeconds = quietSeconds;
        this.burstSeconds = burstSeconds;
        this.quietGap = quietGap;
        this.burstGap = burstGap;
    }

    public void Start(double now)
    {
        bursting = false;
        lastUpdate = now;
        messageProgress = 0;
        messageTarget = 0;
        BeginPhase(now);
        Activity = quietActivity;
    }

    public bool CanSend(double now, float intervalMultiplier)
    {
        while (now >= phaseEnd)
        {
            bursting = !bursting;
            BeginPhase(phaseEnd);
        }

        Activity = quietActivity;
        if (bursting)
        {
            float progress = (float)((now - phaseStart) / (phaseEnd - phaseStart));
            float envelope = Mathf.Clamp01(Mathf.Min(progress / .2f, (1f - progress) / .25f));
            Activity = Mathf.SmoothStep(quietActivity, peakActivity, envelope);
        }

        double gap = Mathf.Lerp(quietGap, burstGap, Activity) * intervalMultiplier;
        double elapsed = Math.Max(0, now - lastUpdate);
        lastUpdate = now;
        // Keep at most one message ready while no eligible viewer can speak.
        messageProgress = Math.Min(messageTarget, messageProgress + elapsed / gap);
        return messageProgress >= messageTarget;
    }

    public void RegisterMessage()
    {
        messageProgress = 0;
        messageTarget = Random.Range(.6f, 1.4f);
    }

    private void BeginPhase(double time)
    {
        phaseStart = time;
        Vector2 duration = bursting ? burstSeconds : quietSeconds;
        phaseEnd = time + Random.Range(duration.x, duration.y);
        if (bursting)
            peakActivity = Random.Range(.88f, 1f);
        else
            quietActivity = Random.Range(.06f, .2f);
    }
}
