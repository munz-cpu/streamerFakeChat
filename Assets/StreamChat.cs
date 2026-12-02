using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Random = UnityEngine.Random;

internal enum ChatActivity
{
    Normal,
    Low,
    High
}

public sealed class StreamChat : MonoBehaviour
{
    [SerializeField] private Camera backgroundCamera;
    [SerializeField] private Text chat;
    [SerializeField] private Text donation;
    [SerializeField] private Image donationCard;
    [SerializeField] private Sprite donationCheese;
    [SerializeField] private DonationAudio donationAudio;
    [SerializeField] private Text controls;
    [SerializeField] private ChatActivityGraph activityGraph;
    [SerializeField] private ChatEmotionGraph emotionGraph;
    [SerializeField] private Button[] aiScreenSourceButtons = Array.Empty<Button>();
    [SerializeField] private Button[] aiCostProfileButtons = Array.Empty<Button>();

    [Header("Chat")]
    [SerializeField, Min(1)] private int historyLimit = 16;

    private const string ChatAtBottomPreference = "StreamChat.ChatAtBottom";
    private const string OverlaySettingsPreference = "StreamChat.OverlaySettings";
    private const int DefaultScale = 100;
    private const int MinimumScale = 50;
    private const int MaximumScale = 200;
    private const double DebugRefreshSeconds = .25;

    [Serializable]
    private struct OverlaySettings
    {
        public bool ChatAtBottom;
        public bool ChatDebugEnabled;
        public bool TransparentBackground;
        public bool HasBackgroundPreference;
        public int ColorIndex;
        public int FontSize;
        public int UiScalePercent;
        public int DonationScalePercent;
        public bool HasChatTextStyle;
        public ChatTextStyle ChatTextStyle;
        public Rect ChatArea;
        public ChatActivity ChatActivity;
        public bool HasDonationPosition;
        public Vector2 DonationPosition;
        public bool LivePaused;
        public bool HasAiSettings;
        public bool AiEnabled;
        public AiProviderKind AiProvider;
        public string AiBaseUrl;
        public string AiModel;
        public AiChatMode AiChatMode;
        public int AiSampleIntervalSeconds;
        public bool HasAiScreenSources;
        public AiScreenSource AiScreenSources;
        public AiProviderEntry[] AiProviderEntries;
        public bool HasAiCostProfile;
        public AiCostProfile AiCostProfile;
    }

    [Header("Donations")]
    [SerializeField] private string[] donationMessages =
    {
        "오늘 방송도 잘 보고 있어요!", "다음 판도 응원합니다!",
        "간식값 보태고 갑니다.", "덕분에 오늘 많이 웃었어요.", "천천히 해도 돼요, 파이팅!"
    };
    [SerializeField] private int[] donationAmounts = { 1000, 3000, 5000, 10000 };
    [SerializeField] private Vector2 donationInterval = new Vector2(30f, 75f);
    [SerializeField, Min(1)] private float donationDuration = 6f;

    [Header("Appearance")]
    [SerializeField] private bool transparentBackground = true;
    [SerializeField] private Color textColor = new Color32(237, 242, 252, 255);
    [SerializeField] private Color opaqueBackground = new Color32(18, 23, 35, 255);

    private static readonly Color[] TextColors =
    {
        new Color32(237, 242, 252, 255), new Color32(151, 240, 209, 255),
        new Color32(255, 208, 137, 255), new Color32(226, 184, 255, 255)
    };
    private static readonly string[] NameColors = { "8FE8CE", "91BAFF", "FFC18C", "D5ADFA" };
    private readonly List<string> history = new List<string>();
    private readonly OverlayWindow window = new OverlayWindow();
    private ChatSimulation simulation;
    private string loadNotice;
    private double chatTime;
    private double nextDonation;
    private double hideDonation;
    private double donationShownAt;
    private Text donationViewer;
    private Text donationAmount;
    private LayoutElement donationAmountLayout;
    private Vector2 donationPosition = DonationPlacement.DefaultPosition;
    private Vector2 donationWindowSize;
    private RectTransform donationWindow;
    private int colorIndex = -1;
    private int fontSize;
    private int uiScalePercent = DefaultScale;
    private int donationScalePercent = DefaultScale;
    private float DonationScale => donationScalePercent / 100f;
    private bool settingsChordHeld;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    private bool primaryButtonHeld;
#endif
    private Vector2Int uiViewportSize;
    private StreamSettingsMenu settingsMenu;
    private AiGameAnalysis aiAnalysis;
    private readonly Dictionary<AiProviderKind, AiProviderEntry> aiProviderEntries =
        new Dictionary<AiProviderKind, AiProviderEntry>();
    private bool aiEnabled;
    private AiProviderKind aiProvider = AiProviderKind.Gemini;
    private string aiBaseUrl = AiProviderConfig.GetPreset(AiProviderKind.Gemini).DefaultBaseUrl;
    private string aiModel = AiProviderConfig.GetPreset(AiProviderKind.Gemini).DefaultModel;
    private AiChatMode aiChatMode = AiChatMode.SelectExisting;
    private AiCostProfile aiCostProfile = AiCostProfile.Balanced;
    private AiScreenSource aiScreenSources = AiScreenSource.RegisteredGame;
    private int aiSampleIntervalSeconds = AiProviderConfig.DefaultSampleIntervalSeconds;
    private bool chatAtBottom;
    private bool chatDebugEnabled;
    private double nextDebugRefresh;
    private Vector2 activityGraphSize;
    private float activityGraphGap;
    private float emotionGraphHeight;
    private ChatActivity chatActivity;
    private bool isLive = true;
    private Vector2 renderedChatSize;
    private OverlaySettings savedSettings;
    private Canvas chatCanvas;
    private ChatTextEffect chatTextEffect;
    private ChatTextStyle chatTextStyle = ChatTextStyle.Default;

    private void Start()
    {
        Application.runInBackground = true;
        Application.targetFrameRate = 30;
        fontSize = chat.fontSize;
        chatCanvas = chat.canvas;
        donationCard.enabled = false;
        donation.alignment = TextAnchor.UpperCenter;
        donationWindow = (RectTransform)donationCard.transform.parent;
        chatTextEffect = chat.gameObject.AddComponent<ChatTextEffect>();
        AddTextShadow(donation);
        CreateDonationHeader();
        chatAtBottom = PlayerPrefs.GetInt(ChatAtBottomPreference, 0) == 1;
        savedSettings = CaptureSettings();
        if (PlayerPrefs.HasKey(OverlaySettingsPreference))
        {
            savedSettings = JsonUtility.FromJson<OverlaySettings>(PlayerPrefs.GetString(OverlaySettingsPreference));
            ApplySettings(savedSettings);
        }
        chatTextEffect.Apply(chatTextStyle, chatAtBottom);
        ApplyDonationPosition();

        controls.alignment = TextAnchor.UpperLeft;
        controls.raycastTarget = false;
        controls.text = "";
        RectTransform debugRect = controls.rectTransform;
        debugRect.anchorMin = debugRect.anchorMax = Vector2.zero;
        debugRect.pivot = new Vector2(0f, 1f);
        if (activityGraph != null)
        {
            activityGraphSize = activityGraph.rectTransform.sizeDelta;
            activityGraphGap = -activityGraph.rectTransform.anchoredPosition.y;
        }
        if (emotionGraph != null)
        {
            emotionGraphHeight = emotionGraph.rectTransform.sizeDelta.y;
            emotionGraph.gameObject.SetActive(false);
        }
        controls.gameObject.SetActive(chatDebugEnabled);
        aiAnalysis = new AiGameAnalysis(this);
        aiAnalysis.SetScreenSources(aiScreenSources);
        aiAnalysis.SetCostProfile(aiCostProfile);
        aiAnalysis.Restore(aiProvider, aiBaseUrl, aiModel, aiChatMode, aiSampleIntervalSeconds,
            savedSettings.HasAiSettings && aiEnabled);
        aiEnabled = aiAnalysis.IsEnabled;
        var aiCallbacks = new AiSettingsCallbacks
        {
            OpenAiSettings = OpenAiSettingsForm,
            StepProvider = StepAiProvider,
            SaveAndConnect = SaveAndConnectAi,
            DisableAndClearKey = DisableAndClearAiKey,
            FetchModels = aiAnalysis.FetchModels,
            CancelModelFetch = aiAnalysis.CancelModelFetch,
            ChangeChatMode = ChangeAiChatMode,
            ToggleScreenSource = ToggleAiScreenSource,
            SelectCostProfile = ChangeAiCostProfile,
            StepSampleInterval = StepAiSampleInterval
        };
        settingsMenu = new StreamSettingsMenu(controls.font, ToggleLive, Application.Quit, ToggleChatPosition,
            ToggleBackground, ChangeTextColor, ChangeFontSize, ChangeUiScale, ChangeDonationScale, ChangeChatActivity,
            EditChatArea, ReloadChat, TestDonation, SaveChatArea, CancelChatArea, ReturnToSettings, EditDonationPosition,
            SaveDonationPosition, CloseDonationEditor, aiCallbacks, aiScreenSourceButtons, aiCostProfileButtons,
            ChangeChatTextStyle, ToggleChatDebug);
        ApplyUiScale();
        ReloadChat();

        nextDonation = Time.unscaledTimeAsDouble + RandomDelay(donationInterval);
        ApplyAppearance();
    }

    private void Update()
    {
        if (window.TryAttach())
            ApplyAppearance();

        ReadControls();
        DismissSettingsOnOutsideClick();
        double now = Time.unscaledTimeAsDouble;
        AiAssessment visualAssessment = aiAnalysis.Tick(isLive ? simulation : null, chatDebugEnabled);
        if (settingsMenu.IsEditingAi)
        {
            settingsMenu.UpdateAiLiveState(aiAnalysis.IsConnected, aiChatMode, aiSampleIntervalSeconds,
                aiAnalysis.ConnectionStatus, aiAnalysis.Status, aiAnalysis.FormatCostSummary());
        }
        if (isLive)
        {
            chatTime += Time.unscaledDeltaTime;
            if (now >= nextDonation)
            {
                nextDonation = now + RandomDelay(donationInterval);
                ShowDonation(now, simulation?.PickDonor());
            }
            if (simulation != null && simulation.TryNext(chatTime, visualAssessment,
                out int index, out string id, out string message, aiAnalysis.AiGeneratedMixRatio))
                AddChat(index, id, message);
        }

        if (now >= nextDebugRefresh)
        {
            nextDebugRefresh = now + DebugRefreshSeconds;
            float activity = isLive ? simulation?.Activity ?? 0f : 0f;
            activityGraph?.Append(activity);
            if (chatDebugEnabled)
                RefreshChatDebug(visualAssessment, activity);
        }

        if (donationCard.gameObject.activeSelf)
        {
            if (now >= hideDonation && (donationAudio == null || !donationAudio.IsPlaying))
                donationCard.gameObject.SetActive(false);
            else
                AnimateDonation(now);
        }
    }

    private void ReadControls()
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        bool held = OverlayWindow.SettingsChordHeld;
#else
        Keyboard keyboard = Keyboard.current;
        bool held = Application.isFocused && keyboard != null && keyboard.f4Key.isPressed && keyboard.f6Key.isPressed;
#endif
        bool pressed = held && !settingsChordHeld;
        settingsChordHeld = held;
        if (!pressed)
            return;

        if (settingsMenu.IsEditingPosition)
            CancelChatArea();
        else if (settingsMenu.IsEditingDonation)
            CloseDonationEditor();
        else if (settingsMenu.IsOpen)
            CloseSettings();
        else
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            primaryButtonHeld = OverlayWindow.PrimaryButtonHeld;
#endif
            settingsMenu.IsOpen = true;
        }
    }

    private void DismissSettingsOnOutsideClick()
    {
        if (!settingsMenu.IsShowingCard)
            return;

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        // Transparent pixels pass clicks to the window behind the overlay.
        bool held = OverlayWindow.PrimaryButtonHeld;
        bool pressed = held && !primaryButtonHeld;
        primaryButtonHeld = held;
        if (!pressed || !window.TryGetPointerPosition(out Vector2 position))
            return;
#else
        Mouse mouse = Mouse.current;
        if (mouse == null || !mouse.leftButton.wasPressedThisFrame)
            return;
        Vector2 position = mouse.position.ReadValue();
#endif
        if (!settingsMenu.Contains(position))
            CloseSettings();
    }

    private void OnDestroy()
    {
        aiAnalysis?.Stop();
        settingsMenu?.Destroy();
    }

    private void ToggleLive()
    {
        isLive = !isLive;
        if (isLive)
            nextDonation = Time.unscaledTimeAsDouble + RandomDelay(donationInterval);

        SaveSettings();
        RefreshMenu();
    }

    private float ChatIntervalMultiplier => chatActivity switch
    {
        ChatActivity.Low => 2f,
        ChatActivity.High => .5f,
        _ => 1f
    };

    private void ChangeChatActivity(ChatActivity activity)
    {
        if (chatActivity == activity)
            return;

        chatActivity = activity;
        simulation?.ChangeRate(chatTime, ChatIntervalMultiplier);
        SaveSettings();
        RefreshMenu();
    }

    private void ToggleChatPosition()
    {
        chatAtBottom = !chatAtBottom;
        chatTextEffect.Apply(chatTextStyle, chatAtBottom);
        history.Reverse();
        RenderChat();
        SaveSettings();
        RefreshMenu();
    }

    private void ToggleChatDebug()
    {
        chatDebugEnabled = !chatDebugEnabled;
        controls.gameObject.SetActive(chatDebugEnabled);
        SaveSettings();
        RefreshMenu();
    }

    private void RefreshChatDebug(AiAssessment assessment, float activity)
    {
        const float gap = 12f;
        const float preferredWidth = 240f;
        const float preferredHeight = 252f;
        RectTransform chatRect = chat.rectTransform;
        Vector2 viewport = ((RectTransform)chatRect.parent).rect.size;
        float width = Mathf.Min(preferredWidth, viewport.x);
        float left = chatRect.anchorMin.x * viewport.x + chatRect.offsetMin.x;
        float right = chatRect.anchorMax.x * viewport.x + chatRect.offsetMax.x;
        float top = chatRect.anchorMax.y * viewport.y + chatRect.offsetMax.y;

        float x = viewport.x - right >= width + gap ? right + gap
            : left >= width + gap ? left - width - gap : viewport.x - width;
        RectTransform debugRect = controls.rectTransform;
        if (debugRect.sizeDelta.x != width)
            debugRect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
        string activityText = isLive ? $"활성화율 {Mathf.RoundToInt(activity * 100f)}%" : "활성화율 0% · 일시정지";
        string modeLabel = aiChatMode == AiChatMode.GenerateWithAi ? "AI 직접 생성" : "기존 문구 선택";
        string currentStatus = assessment?.HasGeneratedMessages == true ? assessment.GeneratedSummary()
            : assessment?.HasScores == true ? "감정 점수 적용 중"
            : aiAnalysis.Status.Length > 0 ? aiAnalysis.Status : "분석 대기 중";
        AiAssessment graphAssessment = assessment?.HasScores == true ? assessment
            : isLive ? simulation?.DefaultEmotionAssessment : null;
        bool showEmotionGraph = emotionGraph != null && graphAssessment != null;
        if (showEmotionGraph && graphAssessment != assessment)
            currentStatus += "\n기본 감정 점수 표시 중";
        controls.text = $"{activityText} · {modeLabel} ({aiSampleIntervalSeconds}초)\n"
            + $"{aiAnalysis.ConnectionStatus}\n{currentStatus}\n"
            + $"{aiAnalysis.FormatCostSummary()}\n"
            + $"{aiAnalysis.LastRequest}\n{aiAnalysis.LastResponse}";

        float graphSpace = 0f;
        if (activityGraph != null && activityGraphSize.x > 0f && activityGraphSize.y > 0f)
        {
            float scale = Mathf.Min(1f, Mathf.Min(width / activityGraphSize.x, viewport.y * .4f / activityGraphSize.y));
            Vector2 graphSize = activityGraphSize * scale;
            float graphGap = Mathf.Min(activityGraphGap, Mathf.Max(0f, viewport.y - graphSize.y));
            graphSpace = graphSize.y + graphGap;
            RectTransform graphRect = activityGraph.rectTransform;
            graphRect.sizeDelta = graphSize;
            graphRect.anchoredPosition = new Vector2(graphRect.anchoredPosition.x, -graphGap);
        }
        if (emotionGraph != null)
        {
            if (emotionGraph.gameObject.activeSelf != showEmotionGraph)
                emotionGraph.gameObject.SetActive(showEmotionGraph);
            if (showEmotionGraph)
            {
                float chartHeight = Mathf.Min(emotionGraphHeight, viewport.y * .30f);
                float chartGap = Mathf.Min(gap, Mathf.Max(0f, viewport.y - graphSpace - chartHeight));
                RectTransform chartRect = emotionGraph.rectTransform;
                chartRect.sizeDelta = new Vector2(width, chartHeight);
                chartRect.anchoredPosition = new Vector2(0f, -graphSpace - chartGap);
                graphSpace += chartGap + chartHeight;
                emotionGraph.SetAssessment(graphAssessment);
            }
        }
        float height = Mathf.Min(controls.preferredHeight + 2f, preferredHeight, Mathf.Max(0f, viewport.y - graphSpace));
        debugRect.sizeDelta = new Vector2(width, height);
        debugRect.anchoredPosition = new Vector2(Mathf.Clamp(x, 0f, viewport.x - width),
            Mathf.Clamp(top, height + graphSpace, viewport.y));
    }

    private void ChangeChatTextStyle(ChatTextOption option, int direction)
    {
        chatTextStyle.Adjust(option, direction);
        chatTextEffect.Apply(chatTextStyle, chatAtBottom);
        settingsMenu.UpdateChatTextStyle(chatTextStyle);
        SaveSettings();
    }

    private void ToggleBackground()
    {
        transparentBackground = !transparentBackground;
        savedSettings.HasBackgroundPreference = true;
        ApplyAppearance();
        SaveSettings();
        RefreshMenu();
    }

    private void ChangeTextColor()
    {
        colorIndex = (colorIndex + 1) % TextColors.Length;
        ApplyAppearance();
        SaveSettings();
        RefreshMenu();
    }

    private void ChangeFontSize(int delta)
    {
        int newSize = Mathf.Clamp(fontSize + delta, 12, 30);
        if (newSize == fontSize)
            return;

        fontSize = newSize;
        chat.fontSize = fontSize;
        RenderChat();
        SaveSettings();
        RefreshMenu();
    }

    private void ChangeUiScale(int delta)
    {
        int newScale = Mathf.Clamp(uiScalePercent + delta, MinimumScale, MaximumScale);
        if (newScale == uiScalePercent)
            return;

        uiScalePercent = newScale;
        ApplyUiScale();
        SaveSettings();
        RefreshMenu();
    }

    private void ChangeDonationScale(int delta)
    {
        int newScale = Mathf.Clamp(donationScalePercent + delta, MinimumScale, MaximumScale);
        if (newScale == donationScalePercent)
            return;

        donationScalePercent = newScale;
        ApplyDonationPosition();
        AnimateDonation(Time.unscaledTimeAsDouble);
        SaveSettings();
        RefreshMenu();
    }

    private void ApplyUiScale()
    {
        uiViewportSize = new Vector2Int(Screen.width, Screen.height);
        chatCanvas.scaleFactor = settingsMenu.ApplyScale(uiScalePercent / 100f, uiViewportSize);
    }

    private void EditChatArea()
    {
        var viewport = new Vector2Int(Screen.width, Screen.height);
        if (viewport.x <= 0 || viewport.y <= 0)
            return;

        RectTransform transform = chat.rectTransform;
        Rect rect = transform.rect;
        Vector2 min = RectTransformUtility.WorldToScreenPoint(chatCanvas.worldCamera, transform.TransformPoint(rect.min));
        Vector2 max = RectTransformUtility.WorldToScreenPoint(chatCanvas.worldCamera, transform.TransformPoint(rect.max));
        var bounds = new RectInt(Mathf.RoundToInt(min.x), Mathf.RoundToInt(viewport.y - max.y),
            Mathf.RoundToInt(max.x - min.x), Mathf.RoundToInt(max.y - min.y));
        settingsMenu.BeginPositionEditing(viewport, bounds);
    }

    private OverlaySettings CaptureSettings()
    {
        return new OverlaySettings
        {
            ChatAtBottom = chatAtBottom,
            ChatDebugEnabled = chatDebugEnabled,
            TransparentBackground = transparentBackground,
            HasBackgroundPreference = savedSettings.HasBackgroundPreference,
            ColorIndex = colorIndex,
            FontSize = fontSize,
            UiScalePercent = uiScalePercent,
            DonationScalePercent = donationScalePercent,
            HasChatTextStyle = true,
            ChatTextStyle = chatTextStyle,
            ChatArea = savedSettings.ChatArea,
            ChatActivity = chatActivity,
            HasDonationPosition = true,
            DonationPosition = donationPosition,
            LivePaused = !isLive,
            HasAiSettings = true,
            AiEnabled = aiEnabled,
            AiProvider = aiProvider,
            AiBaseUrl = aiBaseUrl,
            AiModel = aiModel,
            AiChatMode = aiChatMode,
            AiSampleIntervalSeconds = aiSampleIntervalSeconds,
            HasAiScreenSources = true,
            AiScreenSources = aiScreenSources,
            AiProviderEntries = ExportAiProviderEntries(),
            HasAiCostProfile = true,
            AiCostProfile = aiCostProfile
        };
    }

    private void ApplySettings(OverlaySettings settings)
    {
        if (chatAtBottom != settings.ChatAtBottom)
            history.Reverse();
        chatAtBottom = settings.ChatAtBottom;
        chatDebugEnabled = settings.ChatDebugEnabled;
        isLive = !settings.LivePaused;
        if (settings.HasBackgroundPreference)
            transparentBackground = settings.TransparentBackground;
        colorIndex = settings.ColorIndex;
        fontSize = Mathf.Clamp(settings.FontSize, 12, 30);
        uiScalePercent = ReadScale(settings.UiScalePercent);
        donationScalePercent = ReadScale(settings.DonationScalePercent);
        if (settings.HasChatTextStyle)
        {
            chatTextStyle = settings.ChatTextStyle;
            chatTextStyle.Clamp();
        }
        chatActivity = settings.ChatActivity is ChatActivity.Low or ChatActivity.High
            ? settings.ChatActivity
            : ChatActivity.Normal;
        chat.fontSize = fontSize;
        if (settings.ChatArea.width > 0f && settings.ChatArea.height > 0f)
            ApplyChatArea(settings.ChatArea);
        if (settings.HasDonationPosition)
            donationPosition = new Vector2(Mathf.Clamp01(settings.DonationPosition.x),
                Mathf.Clamp01(settings.DonationPosition.y));
        if (settings.HasAiSettings)
        {
            aiEnabled = settings.AiEnabled;
            aiProvider = AiProviderConfig.ClampProvider(settings.AiProvider);
            AiProviderPreset preset = AiProviderConfig.GetPreset(aiProvider);
            aiBaseUrl = string.IsNullOrWhiteSpace(settings.AiBaseUrl) ? preset.DefaultBaseUrl : settings.AiBaseUrl.Trim();
            aiModel = string.IsNullOrWhiteSpace(settings.AiModel) ? preset.DefaultModel : settings.AiModel.Trim();
            aiChatMode = AiProviderConfig.ClampChatMode(settings.AiChatMode);
            aiSampleIntervalSeconds = AiProviderConfig.NormalizeSampleInterval(settings.AiSampleIntervalSeconds);
            aiProviderEntries.Clear();
            foreach (AiProviderEntry entry in settings.AiProviderEntries ?? Array.Empty<AiProviderEntry>())
                aiProviderEntries[AiProviderConfig.ClampProvider(entry.Provider)] = entry;
            StoreAiProviderEntry(aiProvider, aiBaseUrl, aiModel);
        }
        aiScreenSources = settings.HasAiScreenSources
            ? settings.AiScreenSources & AiScreenSource.All : AiScreenSource.RegisteredGame;
        aiCostProfile = settings.HasAiCostProfile
            ? AiProviderConfig.ClampCostProfile(settings.AiCostProfile) : AiCostProfile.Balanced;
        ApplyAppearance();
        RenderChat();
    }

    private static int ReadScale(int percent)
    {
        return percent == 0 ? DefaultScale : Mathf.Clamp(percent, MinimumScale, MaximumScale);
    }

    private void SaveSettings()
    {
        savedSettings = CaptureSettings();
        PlayerPrefs.SetString(OverlaySettingsPreference, JsonUtility.ToJson(savedSettings));
        PlayerPrefs.Save();
    }

    private void ApplyChatArea(Rect area)
    {
        RectTransform rect = chat.rectTransform;
        rect.anchorMin = area.min;
        rect.anchorMax = area.max;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private void SaveChatArea(Rect area)
    {
        savedSettings.ChatArea = area;
        ApplyChatArea(area);
        RenderChat();
        SaveSettings();
        CancelChatArea();
    }

    private void CancelChatArea()
    {
        ReturnToSettings();
        CloseSettings();
    }

    private void ReturnToSettings()
    {
        settingsMenu.SetPositionEditing(false);
    }

    private void EditDonationPosition()
    {
        settingsMenu.BeginDonationEditing(donationPosition, DonationScale);
    }

    private void SaveDonationPosition(Vector2 position)
    {
        donationPosition = position;
        ApplyDonationPosition();
        SaveSettings();
        CloseDonationEditor();
    }

    private void CloseDonationEditor()
    {
        settingsMenu.SetDonationEditing(false);
        CloseSettings();
    }

    private void ApplyDonationPosition()
    {
        donationWindowSize = donationWindow.rect.size;
        DonationPlacement.Apply(donationCard.rectTransform, donationPosition, donationWindowSize, DonationScale);
    }

    private void CloseSettings()
    {
        if (settingsMenu.IsPickingAiModel)
            settingsMenu.SetAiModelPicking(false);
        if (settingsMenu.IsEditingAi)
            settingsMenu.SetAiEditing(false);
        if (settingsMenu.IsEditingChatText)
            settingsMenu.SetChatTextEditing(false);
        settingsMenu.IsOpen = false;
    }

    private void OpenAiSettingsForm()
    {
        GetAiProviderEntry(aiProvider, out string baseUrl, out string model);
        settingsMenu.LoadAiProviderForm(aiProvider, baseUrl, model, AiKeyStore.HasKey(aiProvider));
        settingsMenu.UpdateAiScreenSources(aiScreenSources);
        settingsMenu.UpdateAiCostProfile(aiCostProfile);
        settingsMenu.UpdateAiLiveState(aiAnalysis.IsConnected, aiChatMode, aiSampleIntervalSeconds,
            aiAnalysis.ConnectionStatus, aiAnalysis.Status, aiAnalysis.FormatCostSummary());
    }

    private void StepAiProvider(AiProviderKind currentProvider, string currentBaseUrl, string currentModel, int direction)
    {
        StoreAiProviderEntry(currentProvider, currentBaseUrl, currentModel);
        AiProviderKind next = AiProviderConfig.StepProvider(currentProvider, direction);
        GetAiProviderEntry(next, out string baseUrl, out string model);
        settingsMenu.LoadAiProviderForm(next, baseUrl, model, AiKeyStore.HasKey(next));
    }

    private (bool ok, string baseUrl, string model) SaveAndConnectAi(AiProviderKind provider, string baseUrl,
        string model, string apiKey)
    {
        bool ok = aiAnalysis.ConfigureAndConnect(provider, baseUrl, model, apiKey,
            out string resolvedBaseUrl, out string resolvedModel);
        if (ok)
        {
            aiEnabled = true;
            aiProvider = provider;
            aiBaseUrl = resolvedBaseUrl;
            aiModel = resolvedModel;
            StoreAiProviderEntry(provider, resolvedBaseUrl, resolvedModel);
            SaveSettings();
        }
        settingsMenu.UpdateAiLiveState(aiAnalysis.IsConnected, aiChatMode, aiSampleIntervalSeconds,
            aiAnalysis.ConnectionStatus, aiAnalysis.Status, aiAnalysis.FormatCostSummary());
        return (ok, resolvedBaseUrl, resolvedModel);
    }

    private bool DisableAndClearAiKey(AiProviderKind provider)
    {
        bool cleared = aiAnalysis.DisableAndClearKey(provider);
        aiEnabled = false;
        SaveSettings();
        settingsMenu.UpdateAiLiveState(aiAnalysis.IsConnected, aiChatMode, aiSampleIntervalSeconds,
            aiAnalysis.ConnectionStatus, aiAnalysis.Status, aiAnalysis.FormatCostSummary());
        return cleared;
    }

    private void ChangeAiChatMode(AiChatMode mode)
    {
        AiChatMode clamped = AiProviderConfig.ClampChatMode(mode);
        if (aiChatMode == clamped)
            return;

        aiChatMode = clamped;
        aiAnalysis.SetChatMode(aiChatMode);
        SaveSettings();
        settingsMenu.UpdateAiLiveState(aiAnalysis.IsConnected, aiChatMode, aiSampleIntervalSeconds,
            aiAnalysis.ConnectionStatus, aiAnalysis.Status, aiAnalysis.FormatCostSummary());
    }

    private void ToggleAiScreenSource(AiScreenSource source)
    {
        aiScreenSources ^= source;
        aiAnalysis.SetScreenSources(aiScreenSources);
        SaveSettings();
        settingsMenu.UpdateAiScreenSources(aiScreenSources);
    }

    private void ChangeAiCostProfile(AiCostProfile profile)
    {
        AiCostProfile clamped = AiProviderConfig.ClampCostProfile(profile);
        if (aiCostProfile == clamped)
            return;

        aiCostProfile = clamped;
        aiAnalysis.SetCostProfile(aiCostProfile);
        SaveSettings();
        settingsMenu.UpdateAiCostProfile(aiCostProfile);
        settingsMenu.UpdateAiLiveState(aiAnalysis.IsConnected, aiChatMode, aiSampleIntervalSeconds,
            aiAnalysis.ConnectionStatus, aiAnalysis.Status, aiAnalysis.FormatCostSummary());
    }

    private void StepAiSampleInterval(int direction)
    {
        int next = AiProviderConfig.StepSampleInterval(aiSampleIntervalSeconds, direction);
        if (next == aiSampleIntervalSeconds)
            return;

        aiSampleIntervalSeconds = next;
        aiAnalysis.SetSampleInterval(aiSampleIntervalSeconds);
        SaveSettings();
        settingsMenu.UpdateAiLiveState(aiAnalysis.IsConnected, aiChatMode, aiSampleIntervalSeconds,
            aiAnalysis.ConnectionStatus, aiAnalysis.Status, aiAnalysis.FormatCostSummary());
    }

    private void StoreAiProviderEntry(AiProviderKind provider, string baseUrl, string model)
    {
        AiProviderKind key = AiProviderConfig.ClampProvider(provider);
        aiProviderEntries[key] = new AiProviderEntry
        {
            Provider = key,
            BaseUrl = baseUrl?.Trim() ?? string.Empty,
            Model = model?.Trim() ?? string.Empty
        };
    }

    private void GetAiProviderEntry(AiProviderKind provider, out string baseUrl, out string model)
    {
        AiProviderKind key = AiProviderConfig.ClampProvider(provider);
        AiProviderPreset preset = AiProviderConfig.GetPreset(key);
        if (aiProviderEntries.TryGetValue(key, out AiProviderEntry entry))
        {
            baseUrl = string.IsNullOrWhiteSpace(entry.BaseUrl) ? preset.DefaultBaseUrl : entry.BaseUrl;
            model = string.IsNullOrWhiteSpace(entry.Model) ? preset.DefaultModel : entry.Model;
            return;
        }
        baseUrl = preset.DefaultBaseUrl;
        model = preset.DefaultModel;
    }

    private AiProviderEntry[] ExportAiProviderEntries()
    {
        var entries = new AiProviderEntry[aiProviderEntries.Count];
        int i = 0;
        foreach (AiProviderEntry entry in aiProviderEntries.Values)
            entries[i++] = entry;
        return entries;
    }

    private void TestDonation()
    {
        ShowDonation(Time.unscaledTimeAsDouble, simulation?.PickDonor() ?? "테스트 시청자");
    }

    private void ApplyAppearance()
    {
        bool desktopTransparent = window.SetTransparency(transparentBackground);
        chatTextEffect.SetColorKey(desktopTransparent);
        backgroundCamera.backgroundColor = transparentBackground
            ? (desktopTransparent ? Color.black : new Color(0, 0, 0, 0))
            : opaqueBackground;
        chat.color = colorIndex >= 0 ? TextColors[colorIndex] : textColor;
    }

    private void RefreshMenu()
    {
        settingsMenu.UpdateValues(isLive, chatAtBottom, transparentBackground, chat.color, fontSize, uiScalePercent,
            donationScalePercent, chatActivity, chatDebugEnabled, loadNotice);
        settingsMenu.UpdateChatTextStyle(chatTextStyle);
    }

    private void ReloadChat()
    {
        try
        {
            ChatSimulation loaded = ChatSimulation.Load(Application.streamingAssetsPath);
            loaded.Start(chatTime, ChatIntervalMultiplier);
            simulation = loaded;
            history.Clear();
            loadNotice = null;
            RenderChat();
        }
        catch (Exception exception) when (exception is IOException || exception is InvalidDataException)
        {
            loadNotice = "JSON 수정 후 채팅 목록을 새로고침해 주세요.";
            Debug.LogWarning(exception.Message, this);
        }

        RefreshMenu();
    }

    private void AddChat(int viewerIndex, string id, string message)
    {
        string nameColor = NameColors[viewerIndex % NameColors.Length];
        string entry = $"<color=#{nameColor}>{id}</color>  {message}";
        if (chatAtBottom)
            history.Add(entry);
        else
            history.Insert(0, entry);
        if (history.Count > historyLimit)
            history.RemoveAt(chatAtBottom ? 0 : history.Count - 1);
        RenderChat();
    }

    private void LateUpdate()
    {
        if (uiViewportSize.x != Screen.width || uiViewportSize.y != Screen.height)
            ApplyUiScale();
        if (donationWindow.rect.size != donationWindowSize)
            ApplyDonationPosition();
        if (chatAtBottom && renderedChatSize != chat.rectTransform.rect.size)
            RenderChat();
    }

    private void RenderChat()
    {
        renderedChatSize = chat.rectTransform.rect.size;
        chat.text = string.Join("\n", history);
        if (!chatAtBottom)
            return;

        // Text truncates from the end, so drop older messages from the display first.
        for (int firstVisible = 1; firstVisible < history.Count && chat.preferredHeight > renderedChatSize.y; firstVisible++)
            chat.text = string.Join("\n", history.GetRange(firstVisible, history.Count - firstVisible));
    }

    private static void AddTextShadow(Text label)
    {
        var shadow = label.gameObject.AddComponent<Shadow>();
        // Pure black is the Windows overlay's transparent color key.
        shadow.effectColor = new Color32(18, 20, 30, 220);
        shadow.effectDistance = new Vector2(1.25f, -1.25f);
    }

    private void CreateDonationHeader()
    {
        const float height = 24f;
        RectTransform message = donation.rectTransform;
        var content = new GameObject("Donation Content", typeof(RectTransform), typeof(VerticalLayoutGroup));
        var contentRect = (RectTransform)content.transform;
        contentRect.SetParent(message.parent, false);
        contentRect.anchorMin = Vector2.zero;
        contentRect.anchorMax = Vector2.one;
        contentRect.offsetMin = message.offsetMin;
        contentRect.offsetMax = message.offsetMax;

        var contentLayout = content.GetComponent<VerticalLayoutGroup>();
        contentLayout.spacing = 3f;
        contentLayout.childAlignment = TextAnchor.MiddleCenter;
        contentLayout.childControlWidth = true;
        contentLayout.childControlHeight = true;
        contentLayout.childForceExpandWidth = true;
        contentLayout.childForceExpandHeight = false;

        var header = new GameObject("Donation Header", typeof(RectTransform), typeof(HorizontalLayoutGroup),
            typeof(LayoutElement));
        var row = (RectTransform)header.transform;
        row.SetParent(contentRect, false);
        message.SetParent(contentRect, false);
        var headerSize = header.GetComponent<LayoutElement>();
        headerSize.minHeight = height;
        headerSize.preferredHeight = height;

        var layout = header.GetComponent<HorizontalLayoutGroup>();
        layout.spacing = 4f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = true;

        donationViewer = CreateDonationLabel(row, "Donation Viewer");
        if (donationCheese != null)
        {
            var iconObject = new GameObject("Cheese", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            iconObject.transform.SetParent(row, false);
            var icon = iconObject.GetComponent<Image>();
            icon.sprite = donationCheese;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            var iconLayout = iconObject.GetComponent<LayoutElement>();
            iconLayout.minWidth = 18f;
            iconLayout.preferredWidth = 18f;
        }

        donationAmount = CreateDonationLabel(row, "Donation Amount");
        donationAmountLayout = donationAmount.gameObject.AddComponent<LayoutElement>();
    }

    private Text CreateDonationLabel(Transform parent, string labelName)
    {
        Text label = Instantiate(donation, parent);
        label.name = labelName;
        label.fontSize = 16;
        label.alignment = TextAnchor.MiddleLeft;
        label.resizeTextForBestFit = true;
        label.resizeTextMinSize = 9;
        label.resizeTextMaxSize = label.fontSize;
        return label;
    }

    private void ShowDonation(double now, string viewer)
    {
        if (viewer == null || donationMessages.Length == 0 || donationAmounts.Length == 0)
            return;

        string message = ChatSimulation.PlainText(donationMessages[Random.Range(0, donationMessages.Length)]);
        int amount = donationAmounts[Random.Range(0, donationAmounts.Length)];
        donationViewer.text = $"<color=#00FFA3>{viewer}</color>님이";
        donationAmount.text = $"<color=#FFE50E>{amount:N0}</color> 후원!";
        donationAmountLayout.minWidth = Mathf.Ceil(donationAmount.preferredWidth) + 1f;
        donation.text = message;
        donationShownAt = now;
        hideDonation = now + donationDuration;
        donationCard.gameObject.SetActive(true);
        AnimateDonation(now);
        donationAudio?.Play($"{viewer} 님, {amount} 치즈 후원 감사합니다. {message}");
    }

    private void AnimateDonation(double now)
    {
        float progress = Mathf.Clamp01((float)(now - donationShownAt) / 0.25f);
        float scale = DonationScale * Mathf.Lerp(0.88f, 1f, Mathf.SmoothStep(0f, 1f, progress));
        donationCard.rectTransform.localScale = new Vector3(scale, scale, 1f);
    }

    private static float RandomDelay(Vector2 interval)
    {
        float minimum = Mathf.Max(0.1f, interval.x);
        return Random.Range(minimum, Mathf.Max(minimum, interval.y));
    }
}
