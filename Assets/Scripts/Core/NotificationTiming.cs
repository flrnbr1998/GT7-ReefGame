using System;

// How long a notification stays: a minimum, plus reading time per character, up to a maximum.
[Serializable]
public sealed class NotificationTiming
{
    public float fadeInSeconds = 0.25f;
    public float fadeOutSeconds = 0.45f;
    public float minHoldSeconds = 2.5f;
    public float maxHoldSeconds = 7f;
    public float secondsPerCharacter = 0.05f;
    public float savedHintSeconds = 1.5f;

    public float HoldFor(int characters)
    {
        float hold = minHoldSeconds + Math.Max(0, characters - 20) * secondsPerCharacter;
        float max = Math.Max(minHoldSeconds, maxHoldSeconds);
        return Math.Min(Math.Max(hold, minHoldSeconds), max);
    }
}
