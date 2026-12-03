using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Random = UnityEngine.Random;

internal sealed class ChatSimulation
{
    private const string NarakReactionId = "narak";
    private const float FallbackNarakChance = .05f;

    private enum Situation { Opening, Idle, GameStarted, Playing, GameBackground, GameEnded }

    [Serializable]
    private sealed class MessageGroups
    {
        public string[] opening = null;
        public string[] idle = null;
        public string[] gameStarted = null;
        public string[] playing = null;
        public string[] gameBackground = null;
        public string[] gameEnded = null;

        public string[] Get(Situation situation) => situation switch
        {
            Situation.Opening => opening,
            Situation.GameStarted => gameStarted,
            Situation.Playing => playing,
            Situation.GameBackground => gameBackground,
            Situation.GameEnded => gameEnded,
            _ => idle
        };

        public void Clean()
        {
            opening = CleanMessages(opening);
            idle = CleanMessages(idle);
            gameStarted = CleanMessages(gameStarted);
            playing = CleanMessages(playing);
            gameBackground = CleanMessages(gameBackground);
            gameEnded = CleanMessages(gameEnded);
        }
    }

    [Serializable]
    private sealed class ViewerConfig
    {
        public string id;
        public bool watching;
        public float[] firstMessageSeconds = null;
        public float[] messageIntervalSeconds = null;
        public MessageGroups messages = null;
    }

    [Serializable]
    private sealed class ViewerFile
    {
        public float[] firstMessageSeconds = null;
        public float[] messageIntervalSeconds = null;
        public ViewerConfig[] viewers = null;
        public string[] items = null;
    }

    [Serializable]
    private sealed class MessageFile
    {
        public string[] gameExecutables = null;
        public ActivityConfig activity = null;
        public MessageGroups situations = null;
        public ReactionGroups reactions = null;
        public GeminiSituation[] geminiSituations = null;
        public string[] items = null;
    }

    [Serializable]
    private sealed class ActivityConfig
    {
        public float[] quietSeconds = null;
        public float[] burstSeconds = null;
        public float[] messageGapSeconds = null;
    }

    [Serializable]
    private sealed class ReactionGroups
    {
        public string[] mocking = null;
        public string[] awe = null;
        public string[] sadness = null;
        public string[] disappointment = null;
        public string[] narak = null;

        public GeminiSituation[] GetChoices()
        {
            return Array.FindAll(new[]
            {
                Choice("mocking", "비웃음", "Playful laughter at a visibly funny mishap or clumsy mistake.", mocking),
                Choice("awe", "감탄", "Surprise or admiration at a clearly extraordinary, skillful, or unexpected moment.", awe),
                Choice("sadness", "슬픔", "Sadness after a clearly upsetting or serious setback or a visibly somber scene.", sadness),
                Choice("disappointment", "아쉬움", "Frustration or regret after a close miss, a wasted chance, or a narrow loss.", disappointment),
                Choice(NarakReactionId, "나락", "Playful live-chat pile-on after a conspicuous blunder or dramatic self-inflicted collapse.", narak)
            }, choice => choice.messages.Length > 0);
        }

        private static GeminiSituation Choice(string id, string label, string description, string[] messages)
        {
            return new GeminiSituation { id = id, label = label, description = description, messages = CleanMessages(messages) };
        }
    }

    private sealed class Viewer
    {
        public string Id;
        public Vector2 FirstMessage;
        public Vector2 Interval;
        public MessageGroups Messages;
        public double NextMessage;
        public string PreviousMessage;
    }

    private readonly Viewer[] viewers;
    private readonly MessageGroups messages;
    private readonly string[] reactions;
    private readonly string[] _narakReactions;
    private readonly string[] gameExecutables;
    private readonly bool hasOpening;
    private readonly ChatTempo tempo;
    private double openingUntil;
    private double gameReactionUntil;
    private double nextGameCheck;
    private ChatGameActivity.State gameState;
    private Situation gameReaction;
    private float intervalMultiplier;
    public string[] GameExecutables => gameExecutables;
    public float Activity => tempo.Activity;
    public GeminiSituation[] GeminiSituations { get; }
    public bool UsesGeminiReactions { get; }
    public AiAssessment DefaultEmotionAssessment { get; }
    public string[] StyleSamples { get; }

    private ChatSimulation(Viewer[] viewers, MessageGroups messages, string[] gameExecutables,
        GeminiSituation[] geminiSituations, ChatTempo tempo, string[] reactions, string[] narakReactions,
        bool usesGeminiReactions, string[] styleSamples)
    {
        this.viewers = viewers;
        this.messages = messages;
        this.reactions = reactions;
        _narakReactions = narakReactions;
        this.gameExecutables = gameExecutables;
        this.tempo = tempo;
        GeminiSituations = geminiSituations;
        UsesGeminiReactions = usesGeminiReactions;
        if (usesGeminiReactions)
            DefaultEmotionAssessment = new AiAssessment(geminiSituations, new int[geminiSituations.Length]);
        StyleSamples = styleSamples;
        hasOpening = messages.opening.Length > 0 || Array.Exists(viewers, viewer => viewer.Messages?.opening.Length > 0);
    }

    public static ChatSimulation Load(string directory)
    {
        const string viewerFileName = "viewer-ids.json";
        const string messageFileName = "chat-messages.json";
        ViewerFile roster = Read(directory, viewerFileName, new ViewerFile());
        MessageFile text = Read(directory, messageFileName, new MessageFile());
        var viewers = new List<Viewer>();
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Vector2 first = ReadRange(roster.firstMessageSeconds, new Vector2(2, 28), 0, viewerFileName);
        Vector2 interval = ReadRange(roster.messageIntervalSeconds, new Vector2(25, 65), .1f, viewerFileName);
        ViewerConfig[] entries = roster.viewers;
        if ((entries == null || entries.Length == 0) && roster.items is { Length: > 0 })
            entries = Array.ConvertAll(CleanMessages(roster.items), id => new ViewerConfig { id = id, watching = true });
        if (entries == null)
            throw new InvalidDataException($"{viewerFileName}: viewers 배열이 필요합니다.");

        foreach (ViewerConfig entry in entries)
        {
            string id = PlainText(entry?.id).Trim();
            if (id.Length == 0 || !ids.Add(id))
                throw new InvalidDataException($"{viewerFileName}: 비어 있거나 중복된 시청자 ID가 있습니다.");
            Vector2 viewerFirst = ReadRange(entry.firstMessageSeconds, first, 0, $"{viewerFileName} / {id}");
            Vector2 viewerInterval = ReadRange(entry.messageIntervalSeconds, interval, .1f, $"{viewerFileName} / {id}");
            if (!entry.watching)
                continue;

            entry.messages?.Clean();
            viewers.Add(new Viewer { Id = id, FirstMessage = viewerFirst, Interval = viewerInterval, Messages = entry.messages });
        }

        MessageGroups shared = text.items is { Length: > 0 }
            ? new MessageGroups { idle = text.items }
            : text.situations;
        if (shared == null)
            throw new InvalidDataException($"{messageFileName}: situations 항목이 필요합니다.");
        shared.Clean();

        string[] games = CleanMessages(text.gameExecutables);
        for (int i = 0; i < games.Length; i++)
        {
            string executable = games[i];
            if (executable.Contains("/") || executable.Contains("\\") || executable.Contains(":")
                || !executable.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || executable.Length <= 4)
                throw new InvalidDataException($"{messageFileName}: gameExecutables에는 게임의 .exe 파일 이름을 입력하세요.");
            games[i] = executable.Substring(0, executable.Length - 4);
        }

        GeminiSituation[] moods = text.reactions?.GetChoices() ?? Array.Empty<GeminiSituation>();
        GeminiSituation[] scenes = moods.Length > 0 ? moods : text.geminiSituations ?? Array.Empty<GeminiSituation>();
        var reactionMessages = new List<string>();
        string[] narakReactions = Array.Empty<string>();
        foreach (GeminiSituation mood in moods)
        {
            if (mood.id == NarakReactionId)
                narakReactions = mood.messages;
            else
                reactionMessages.AddRange(mood.messages);
        }
        ids.Clear();
        foreach (GeminiSituation scene in scenes)
        {
            if (scene == null || string.IsNullOrWhiteSpace(scene.id) || scene.id == "unknown"
                || !ids.Add(scene.id) || string.IsNullOrWhiteSpace(scene.description))
                throw new InvalidDataException($"{messageFileName}: Gemini 상황에는 고유한 id와 description이 필요합니다.");
            scene.messages = CleanMessages(scene.messages);
        }
        Vector2 quietSeconds = ReadRange(text.activity?.quietSeconds, new Vector2(5, 9), .5f,
            $"{messageFileName} / activity.quietSeconds");
        Vector2 burstSeconds = ReadRange(text.activity?.burstSeconds, new Vector2(2.5f, 4.5f), .5f,
            $"{messageFileName} / activity.burstSeconds");
        Vector2 gaps = ReadRange(text.activity?.messageGapSeconds, new Vector2(.23f, 1.65f), .1f,
            $"{messageFileName} / activity.messageGapSeconds");
        var tempo = new ChatTempo(quietSeconds, burstSeconds, gaps.y, gaps.x);
        string[] styleSamples = BuildStyleSamples(shared, moods);
        return new ChatSimulation(viewers.ToArray(), shared, games, scenes, tempo,
            CleanMessages(reactionMessages.ToArray()), narakReactions, moods.Length > 0, styleSamples);
    }

    public void Start(double now, float multiplier)
    {
        intervalMultiplier = multiplier;
        openingUntil = now + 14;
        tempo.Start(now);
        if (gameExecutables.Length > 0)
        {
            gameState = ChatGameActivity.Read(gameExecutables);
            nextGameCheck = now + 1;
        }
        foreach (Viewer viewer in viewers)
            viewer.NextMessage = now + Delay(viewer.FirstMessage);
    }

    public void ChangeRate(double now, float multiplier)
    {
        float change = multiplier / intervalMultiplier;
        foreach (Viewer viewer in viewers)
            viewer.NextMessage = now + Math.Max(0, viewer.NextMessage - now) * change;
        intervalMultiplier = multiplier;
    }

    public string PickDonor() => viewers.Length == 0 ? null : viewers[Random.Range(0, viewers.Length)].Id;

    public bool TryNext(double now, AiAssessment visualAssessment, out int viewerIndex, out string id, out string message,
        float aiGeneratedMixRatio = 1f)
    {
        viewerIndex = -1;
        id = message = null;
        if (now >= nextGameCheck && gameExecutables.Length > 0)
        {
            nextGameCheck = now + 1;
            UpdateGame(ChatGameActivity.Read(gameExecutables), now);
        }
        if (!tempo.CanSend(now, intervalMultiplier))
            return false;

        Situation situation = CurrentSituation(now);
        AiAssessment assessment = situation is Situation.Idle or Situation.Playing or Situation.GameBackground
            ? visualAssessment : null;
        string[] commonPool = messages.Get(situation);
        if (situation == Situation.GameBackground && commonPool.Length == 0)
            commonPool = messages.idle;
        bool hasGeneratedPool = assessment != null && assessment.RemainingGenerated > 0;
        bool useGeneratedMessage = hasGeneratedPool
            && (aiGeneratedMixRatio >= 0.999f || commonPool.Length == 0
                || Random.value < Mathf.Clamp01(aiGeneratedMixRatio));
        string[] visualMessages = null;
        if (!useGeneratedMessage && !UsesGeminiReactions && assessment?.Situation != null)
        {
            foreach (GeminiSituation scene in GeminiSituations)
            {
                if (scene.id == assessment.Situation && scene.messages.Length > 0)
                {
                    visualMessages = scene.messages;
                    break;
                }
            }
        }

        string[] candidates = null;
        bool usesCommonPool = false;
        double earliest = double.PositiveInfinity;
        for (int i = 0; i < viewers.Length; i++)
        {
            Viewer viewer = viewers[i];
            if (viewer.NextMessage > now || viewer.NextMessage >= earliest)
                continue;

            string[] personalPool = viewer.Messages?.Get(situation);
            bool usePersonal = personalPool is { Length: > 0 };
            string[] pool = visualMessages ?? (usePersonal ? personalPool : commonPool);
            if (!useGeneratedMessage && pool.Length == 0)
                continue;

            viewerIndex = i;
            earliest = viewer.NextMessage;
            candidates = pool;
            usesCommonPool = !useGeneratedMessage && visualMessages == null && !usePersonal;
        }
        if (viewerIndex < 0)
            return false;

        Viewer sender = viewers[viewerIndex];
        if (useGeneratedMessage && assessment.TryTakeGeneratedMessage(out string generated))
        {
            id = sender.Id;
            message = sender.PreviousMessage = generated;
            sender.NextMessage = now + Delay(sender.Interval);
            tempo.RegisterMessage();
            return true;
        }

        if (candidates == null || candidates.Length == 0)
            return false;

        bool hasScores = assessment?.HasScores == true;
        if (usesCommonPool && (reactions.Length > 0 || _narakReactions.Length > 0)
            && (hasScores || situation is Situation.Idle or Situation.Playing))
        {
            float strength = hasScores ? assessment.Strength : 1f;
            float reactionChance = .72f * strength * Mathf.InverseLerp(.55f, .9f, tempo.Activity);
            if (reactionChance > 0f && Random.value < reactionChance)
            {
                if (hasScores)
                    candidates = assessment.PickReaction();
                else if (_narakReactions.Length > 0 && Random.value < FallbackNarakChance)
                    candidates = _narakReactions;
                else if (reactions.Length > 0)
                    candidates = reactions;
            }
        }

        int previous = Array.IndexOf(candidates, sender.PreviousMessage);
        int index = Random.Range(0, candidates.Length - (previous >= 0 && candidates.Length > 1 ? 1 : 0));
        if (previous >= 0 && candidates.Length > 1 && index >= previous)
            index++;
        id = sender.Id;
        message = sender.PreviousMessage = candidates[index];
        sender.NextMessage = now + Delay(sender.Interval);
        tempo.RegisterMessage();
        return true;
    }

    private Situation CurrentSituation(double now)
    {
        if (now < gameReactionUntil)
            return gameReaction;
        if (gameState == ChatGameActivity.State.Foreground)
            return Situation.Playing;
        if (gameState == ChatGameActivity.State.Background)
            return Situation.GameBackground;
        if (now < openingUntil && hasOpening)
            return Situation.Opening;
        return Situation.Idle;
    }

    private void UpdateGame(ChatGameActivity.State state, double now)
    {
        if ((gameState == ChatGameActivity.State.Closed) != (state == ChatGameActivity.State.Closed))
        {
            gameReaction = state == ChatGameActivity.State.Closed ? Situation.GameEnded : Situation.GameStarted;
            gameReactionUntil = now + 7;
        }
        gameState = state;
    }

    private double Delay(Vector2 range)
    {
        float seconds = range.x == range.y ? range.x : Random.Range(range.x, range.y);
        return seconds * intervalMultiplier;
    }

    private static T Read<T>(string directory, string fileName, T document) where T : class
    {
        try
        {
            JsonUtility.FromJsonOverwrite(File.ReadAllText(Path.Combine(directory, fileName)), document);
            return document;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            throw new IOException($"{fileName}: {exception.Message}", exception);
        }
    }

    private static Vector2 ReadRange(float[] values, Vector2 defaults, float minimum, string source)
    {
        if (values == null)
            return defaults;
        if (values.Length != 2 || !(values[0] >= minimum && values[1] >= values[0] && !float.IsInfinity(values[1])))
            throw new InvalidDataException($"{source}: 시간은 [최소 초, 최대 초] 형식이어야 합니다.");
        return new Vector2(values[0], values[1]);
    }

    private static string[] BuildStyleSamples(MessageGroups shared, GeminiSituation[] moods)
    {
        const int maxSamples = 4;
        var samples = new List<string>(maxSamples);
        var seen = new HashSet<string>(StringComparer.Ordinal);

        void AppendUpTo(string[] pool, int limit)
        {
            if (pool == null)
                return;
            int added = 0;
            foreach (string item in pool)
            {
                if (samples.Count >= maxSamples || added >= limit)
                    break;
                if (!string.IsNullOrEmpty(item) && seen.Add(item))
                {
                    samples.Add(item);
                    added++;
                }
            }
        }

        AppendUpTo(shared?.playing, 2);
        foreach (GeminiSituation mood in moods ?? Array.Empty<GeminiSituation>())
            AppendUpTo(mood?.messages, 1);
        AppendUpTo(shared?.idle, 1);
        return samples.ToArray();
    }

    private static string[] CleanMessages(string[] items)
    {
        var clean = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (string item in items ?? Array.Empty<string>())
        {
            string text = PlainText(item).Trim();
            if (text.Length > 0 && seen.Add(text))
                clean.Add(text);
        }
        return clean.ToArray();
    }

    public static string PlainText(string value) =>
        value?.Replace('<', '‹').Replace('>', '›').Replace('\r', ' ').Replace('\n', ' ') ?? string.Empty;
}
