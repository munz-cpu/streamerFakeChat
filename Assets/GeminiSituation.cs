using System;
using UnityEngine;

[Serializable]
internal sealed class GeminiSituation
{
    public string id = null;
    public string label = null;
    public string description = null;
    public string[] messages = null;
}

internal sealed class AiAssessment
{
    private readonly GeminiSituation[] choices;
    private readonly int[] scores;
    private readonly int total;
    private readonly string[] generatedMessages;
    private int generatedCursor;

    public string Situation { get; }
    public bool HasScores => scores != null;
    public bool HasGeneratedMessages => generatedMessages != null && generatedMessages.Length > 0;
    public int GeneratedTotal => generatedMessages?.Length ?? 0;
    public int RemainingGenerated => HasGeneratedMessages ? generatedMessages.Length - generatedCursor : 0;
    public int Excitement { get; }
    public float Strength { get; }

    public AiAssessment(string situation)
    {
        Situation = situation;
    }

    public AiAssessment(GeminiSituation[] choices, int[] scores)
    {
        this.choices = choices;
        this.scores = scores;
        int maximum = 0;
        foreach (int score in scores)
        {
            total += score;
            maximum = Math.Max(maximum, score);
        }
        Excitement = Math.Clamp(maximum, 0, 100);
        Strength = maximum / 100f;
    }

    public AiAssessment(string[] messages, int excitement)
    {
        if (messages is { Length: > 0 })
        {
            generatedMessages = new string[messages.Length];
            Array.Copy(messages, generatedMessages, messages.Length);
            for (int i = generatedMessages.Length - 1; i > 0; i--)
            {
                int swap = UnityEngine.Random.Range(0, i + 1);
                (generatedMessages[i], generatedMessages[swap]) = (generatedMessages[swap], generatedMessages[i]);
            }
        }
        Excitement = Math.Clamp(excitement, 0, 100);
        Strength = Excitement / 100f;
    }

    public string[] PickReaction()
    {
        if (total == 0)
            return null;

        int ticket = UnityEngine.Random.Range(0, total);
        for (int i = 0; i < scores.Length; i++)
        {
            ticket -= scores[i];
            if (ticket < 0)
                return choices[i].messages;
        }
        return null;
    }

    public bool TryTakeGeneratedMessage(out string message)
    {
        if (generatedMessages == null || generatedCursor >= generatedMessages.Length)
        {
            message = null;
            return false;
        }

        message = generatedMessages[generatedCursor++];
        return true;
    }

    public string ScoreSummary(string separator = " · ")
    {
        if (scores == null)
            return string.Empty;

        var parts = new string[scores.Length];
        for (int i = 0; i < scores.Length; i++)
            parts[i] = $"{choices[i].label ?? choices[i].id} {scores[i]}";
        return string.Join(separator, parts);
    }

    public string GeneratedSummary()
    {
        return $"AI 채팅 {GeneratedTotal}개 (남음 {RemainingGenerated}) · 흥분도 {Excitement}";
    }
}
