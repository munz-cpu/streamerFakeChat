using System;

[Serializable]
internal sealed class GeminiSituation
{
    public string id = null;
    public string label = null;
    public string description = null;
    public string[] messages = null;
}

internal sealed class GeminiAssessment
{
    private readonly GeminiSituation[] choices;
    private readonly int[] scores;
    private readonly int total;

    public string Situation { get; }
    public bool HasScores => scores != null;
    public float Strength { get; }

    public GeminiAssessment(string situation)
    {
        Situation = situation;
    }

    public GeminiAssessment(GeminiSituation[] choices, int[] scores)
    {
        this.choices = choices;
        this.scores = scores;
        int maximum = 0;
        foreach (int score in scores)
        {
            total += score;
            maximum = Math.Max(maximum, score);
        }
        Strength = maximum / 100f;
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

    public string ScoreSummary(string separator = " · ")
    {
        var parts = new string[scores.Length];
        for (int i = 0; i < scores.Length; i++)
            parts[i] = $"{choices[i].label ?? choices[i].id} {scores[i]}";
        return string.Join(separator, parts);
    }
}
