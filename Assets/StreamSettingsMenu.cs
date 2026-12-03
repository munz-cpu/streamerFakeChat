using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

internal sealed class AiSettingsCallbacks
{
    public Action OpenAiSettings;
    public Action ToggleAiApi;
    public Action<AiProviderKind, string, string, int> StepProvider;
    public Func<AiProviderKind, string, string, string, (bool ok, string baseUrl, string model)> SaveAndConnect;
    public Func<AiProviderKind, bool> DisableAndClearKey;
    public Action<AiProviderKind, string, string, Action<string[], string>> FetchModels;
    public Action CancelModelFetch;
    public Action<AiChatMode> ChangeChatMode;
    public Action<AiScreenSource> ToggleScreenSource;
    public Action<AiCostProfile> SelectCostProfile;
    public Action<int> StepSampleInterval;
}

internal sealed class StreamSettingsMenu
{
    private static readonly Color ButtonColor = new Color32(240, 243, 249, 255);
    private static readonly Color DisabledButtonColor = new Color32(244, 246, 250, 255);
    private static readonly Color LabelColor = new Color32(32, 42, 60, 255);
    private static readonly Color DisabledLabelColor = new Color32(146, 156, 173, 255);
    private static readonly Color PlaceholderColor = new Color32(115, 126, 145, 255);
    private static readonly Color AccentColor = new Color32(40, 79, 175, 255);
    private static readonly Color LiveStartTextColor = new Color32(186, 24, 42, 255);
    private static readonly Color PaleRedButtonColor = new Color32(255, 239, 240, 255);
    private const int SettingsRows = 11;
    private const int BaseAiRows = 11;
    private const int AiScreenSourcesRow = 7;
    private const int AiCostProfilesRow = 8;
    private const int ModelPickerRows = 10;
    private const int ModelsPerPage = 7;
    private static readonly Vector2 SettingsSize = new Vector2(280f, 32f * SettingsRows);
    private static readonly Vector2 AiPanelSize = new Vector2(340f, 356f);
    private static readonly Vector2 ToolbarSize = new Vector2(290f, 73f);
    private static readonly AiScreenSource[] ScreenSources =
        { AiScreenSource.RegisteredGame, AiScreenSource.Browser, AiScreenSource.OtherApp };
    private static readonly AiCostProfile[] CostProfiles =
        { AiCostProfile.Economy, AiCostProfile.Balanced, AiCostProfile.Responsive };

    private readonly Font font;
    private readonly GameObject canvas;
    private readonly Canvas overlay;
    private readonly RectTransform panel;
    private readonly RectTransform aiPanel;
    private readonly RectTransform aiModelPickerPanel;
    private readonly RectTransform chatTextPanel;
    private readonly Text[] chatTextValues = new Text[5];
    private readonly AiSettingsCallbacks aiCallbacks;
    private readonly Text aiPrivacyNotice;
    private readonly Text _aiPowerLabel;
    private readonly Text aiProviderLabel;
    private readonly InputField aiBaseUrlInput;
    private readonly InputField aiModelInput;
    private readonly InputField aiKeyInput;
    private readonly Text aiKeyPlaceholder;
    private readonly Text aiChatModeExistingLabel;
    private readonly Text aiChatModeGenerateLabel;
    private readonly Text aiIntervalLabel;
    private readonly Text[] aiScreenSourceLabels = new Text[ScreenSources.Length];
    private readonly Text[] aiCostProfileLabels = new Text[CostProfiles.Length];
    private readonly Text aiStatus;
    private readonly int aiRows;
    private readonly InputField aiModelSearchInput;
    private readonly Button[] aiModelSlotButtons = new Button[ModelsPerPage];
    private readonly Text[] aiModelSlotLabels = new Text[ModelsPerPage];
    private readonly Text aiModelPageLabel;
    private readonly Text aiModelPickerStatus;
    private readonly List<string> filteredModels = new List<string>();
    private string[] allModels = Array.Empty<string>();
    private int modelPickerPage;
    private AiProviderKind draftProvider = AiProviderKind.Gemini;
    private bool aiConnected;
    private AiChatMode aiChatMode = AiChatMode.SelectExisting;
    private int aiSampleInterval = AiProviderConfig.DefaultSampleIntervalSeconds;
    private string aiConnectionStatus;
    private string aiAnalysisStatus;
    private string aiCostSummary;
    private string aiInlineNotice;
    private readonly RectTransform positionPanel;
    private readonly RectTransform donationPanel;
    private readonly RectTransform donationSelection;
    private readonly RectTransform donationToolbar;
    private readonly ChatAreaEditor areaEditor;
    private readonly Sprite roundedSurface;
    private readonly Text live;
    private readonly Image liveButton;
    private readonly Text position;
    private readonly Text background;
    private readonly Image colorSwatch;
    private readonly Text size;
    private readonly Text uiScale;
    private readonly Text donationScaleLabel;
    private readonly Text lowActivity;
    private readonly Text normalActivity;
    private readonly Text highActivity;
    private readonly Text debugMode;
    private readonly Text notice;
    private Vector2 donationPosition;
    private Vector2 donationDragStart;
    private float donationScale;

    public bool IsOpen
    {
        get => canvas.activeSelf;
        set => canvas.SetActive(value);
    }

    public bool IsEditingPosition => positionPanel.gameObject.activeSelf;
    public bool IsEditingDonation => donationPanel.gameObject.activeSelf;
    public bool IsEditingAi => aiPanel.gameObject.activeSelf;
    public bool IsPickingAiModel => aiModelPickerPanel.gameObject.activeSelf;
    public bool IsEditingChatText => chatTextPanel.gameObject.activeSelf;
    private RectTransform ActiveCard => IsPickingAiModel ? aiModelPickerPanel
        : IsEditingAi ? aiPanel
        : IsEditingChatText ? chatTextPanel : panel;
    public bool IsShowingCard => ActiveCard.gameObject.activeInHierarchy;

    public bool Contains(Vector2 screenPosition)
    {
        return RectTransformUtility.RectangleContainsScreenPoint(ActiveCard, screenPosition);
    }

    public StreamSettingsMenu(Font font, Action toggleLive, Action quit, Action togglePosition, Action toggleBackground,
        Action changeColor, Action<int> changeSize, Action<int> changeUiScale, Action<int> changeDonationScale,
        Action<ChatActivity> changeActivity, Action editPosition, Action reload, Action testDonation,
        Action<Rect> savePosition, Action cancelPosition, Action back, Action editDonation,
        Action<Vector2> saveDonation, Action cancelDonation, AiSettingsCallbacks aiCallbacks, Button aiPowerButton,
        Button[] aiScreenSourceButtons,
        Button[] aiCostProfileButtons, Action<ChatTextOption, int> changeChatTextStyle, Action toggleDebug)
    {
        this.font = font;
        this.aiCallbacks = aiCallbacks;
        roundedSurface = CreateRoundedSurface();
        canvas = new GameObject("Settings Menu", typeof(Canvas), typeof(GraphicRaycaster));
        overlay = canvas.GetComponent<Canvas>();
        overlay.renderMode = RenderMode.ScreenSpaceOverlay;
        overlay.overrideSorting = true;
        overlay.sortingOrder = 10;

        if (EventSystem.current == null)
        {
            var events = new GameObject("Settings Input", typeof(EventSystem), typeof(InputSystemUIInputModule));
            events.transform.SetParent(canvas.transform, false);
        }

        var center = new Vector2(.5f, .5f);
        panel = CreateRect(canvas.transform, "Settings Card", center, center);
        panel.sizeDelta = SettingsSize;
        AddSurface(panel, Color.white, 1f);

        live = AddButton("LIVE 끄기", 0, 0f, .5f, toggleLive, primary: true);
        liveButton = live.transform.parent.GetComponent<Image>();
        Text quitLabel = AddButton("프로그램 종료", 0, .5f, 1f, quit);
        quitLabel.transform.parent.GetComponent<Image>().color = PaleRedButtonColor;
        position = AddButton("채팅 추가", 1, 0f, .5f, togglePosition);
        background = AddButton("배경", 1, .5f, 1f, toggleBackground);
        Text colorLabel = AddButton("글자색", 2, 0f, .42f, changeColor);
        colorLabel.rectTransform.offsetMax = new Vector2(-14f, 0f);
        RectTransform swatch = CreateRect(colorLabel.transform.parent, "Color Preview",
            new Vector2(1f, .5f), new Vector2(1f, .5f));
        swatch.sizeDelta = new Vector2(12f, 12f);
        swatch.anchoredPosition = new Vector2(-13f, 0f);
        AddSurface(swatch, new Color32(96, 107, 125, 255), 3f).raycastTarget = false;
        RectTransform swatchFill = CreateRect(swatch, "Chat Color", Vector2.zero, Vector2.one);
        swatchFill.offsetMin = Vector2.one;
        swatchFill.offsetMax = -Vector2.one;
        colorSwatch = AddSurface(swatchFill, Color.white, 4f);
        colorSwatch.raycastTarget = false;
        AddButton("-", 2, .42f, .56f, () => changeSize(-2));
        size = AddLabel("글자", 2, .56f, .86f, 13, LabelColor);
        AddButton("+", 2, .86f, 1f, () => changeSize(2));
        AddButton("-", 3, 0f, .2f, () => changeUiScale(-25));
        uiScale = AddLabel("UI 크기", 3, .2f, .8f, 13, LabelColor);
        AddButton("+", 3, .8f, 1f, () => changeUiScale(25));
        AddButton("-", 4, 0f, .2f, () => changeDonationScale(-25));
        donationScaleLabel = AddLabel("후원 크기", 4, .2f, .8f, 13, LabelColor);
        AddButton("+", 4, .8f, 1f, () => changeDonationScale(25));
        AddButton("채팅 위치·크기 수정", 5, 0f, .5f, editPosition, primary: true);
        AddButton("후원 위치 수정", 5, .5f, 1f, editDonation, primary: true);
        AddButton("채팅 목록 새로고침", 6, 0f, .5f, reload);
        AddButton("후원 테스트", 6, .5f, 1f, testDonation);
        AddLabel("채팅 빈도", 7, 0f, .34f, 13, LabelColor);
        lowActivity = AddButton("적음", 7, .34f, .56f, () => changeActivity(ChatActivity.Low));
        normalActivity = AddButton("보통", 7, .56f, .78f, () => changeActivity(ChatActivity.Normal));
        highActivity = AddButton("많음", 7, .78f, 1f, () => changeActivity(ChatActivity.High));
        AddButton("채팅 글자 효과", 8, 0f, .5f, () => SetChatTextEditing(true));
        AddButton("AI API 설정", 8, .5f, 1f, () =>
        {
            aiCallbacks?.OpenAiSettings?.Invoke();
            SetAiEditing(true);
        });
        debugMode = AddButton("디버그 모드", 9, 0f, 1f, toggleDebug);
        notice = AddLabel("", 10, 0f, 1f, 12, new Color32(137, 62, 20, 255));

        chatTextPanel = CreateRect(canvas.transform, "Chat Text Effects", center, center);
        chatTextPanel.sizeDelta = new Vector2(280f, 192f);
        AddSurface(chatTextPanel, Color.white, 1f);
        for (int row = 0; row < chatTextValues.Length; row++)
        {
            ChatTextOption option = (ChatTextOption)row;
            CreateButton(CreateCell(chatTextPanel, "Decrease " + option, row, 6, 0f, .2f), "−",
                () => changeChatTextStyle(option, -1));
            chatTextValues[row] = CreateText(CreateCell(chatTextPanel, option.ToString(), row, 6, .2f, .8f),
                "", 13, LabelColor);
            CreateButton(CreateCell(chatTextPanel, "Increase " + option, row, 6, .8f, 1f), "+",
                () => changeChatTextStyle(option, 1));
        }
        CreateButton(CreateCell(chatTextPanel, "Back", 5, 6, 0f, 1f), "돌아가기", () => SetChatTextEditing(false));
        SetChatTextEditing(false);

        bool hasCostProfileRow = HasAnyButton(aiCostProfileButtons);
        int powerRow = hasCostProfileRow ? 9 : 8;
        int powerRows = aiPowerButton != null ? 1 : 0;
        aiRows = BaseAiRows + (hasCostProfileRow ? 1 : 0) + powerRows;
        int actionRow = powerRow + powerRows;
        int statusRow = actionRow + 1;

        aiPanel = CreateRect(canvas.transform, "AI Settings", center, center);
        aiPanel.sizeDelta = AiPanelSize + Vector2.up * ((hasCostProfileRow ? 64f : 32f) + 32f * powerRows);
        AddSurface(aiPanel, Color.white, 1f);

        aiPrivacyNotice = CreateText(CreateCell(aiPanel, "Upload Notice", 0, aiRows, 0f, 1f),
            "허용한 활성 창을 선택한 AI 서버로 전송합니다.", 12, LabelColor);

        CreateButton(CreateCell(aiPanel, "Prev Provider", 1, aiRows, 0f, .16f), "◀",
            () => StepAiProvider(-1));
        aiProviderLabel = CreateText(CreateCell(aiPanel, "Provider Label", 1, aiRows, .16f, .84f),
            "Google Gemini", 13, LabelColor);
        CreateButton(CreateCell(aiPanel, "Next Provider", 1, aiRows, .84f, 1f), "▶",
            () => StepAiProvider(1));

        aiBaseUrlInput = CreateInputField(CreateCell(aiPanel, "Base URL", 2, aiRows, 0f, 1f),
            "API Base URL (예: https://api.openai.com/v1)", password: false, out _);

        aiModelInput = CreateInputField(CreateCell(aiPanel, "Model ID", 3, aiRows, 0f, .72f),
            "모델 ID 입력", password: false, out _);
        CreateButton(CreateCell(aiPanel, "Fetch Models", 3, aiRows, .72f, 1f), "목록 조회", OpenModelPicker);

        aiKeyInput = CreateInputField(CreateCell(aiPanel, "API Key", 4, aiRows, 0f, 1f),
            "API 키", password: true, out aiKeyPlaceholder);

        CreateText(CreateCell(aiPanel, "Chat Mode Label", 5, aiRows, 0f, .28f), "채팅 방식", 12, LabelColor);
        aiChatModeExistingLabel = CreateButton(CreateCell(aiPanel, "Mode Existing", 5, aiRows, .28f, .64f),
            "기존 문구", () => TrySelectChatMode(AiChatMode.SelectExisting));
        aiChatModeGenerateLabel = CreateButton(CreateCell(aiPanel, "Mode Generate", 5, aiRows, .64f, 1f),
            "AI 생성", () => TrySelectChatMode(AiChatMode.GenerateWithAi));

        CreateButton(CreateCell(aiPanel, "Decrease Interval", 6, aiRows, 0f, .18f), "−",
            () => aiCallbacks?.StepSampleInterval?.Invoke(-1));
        aiIntervalLabel = CreateText(CreateCell(aiPanel, "Sample Interval", 6, aiRows, .18f, .82f),
            $"분석 주기 {AiProviderConfig.DefaultSampleIntervalSeconds}초", 13, LabelColor);
        CreateButton(CreateCell(aiPanel, "Increase Interval", 6, aiRows, .82f, 1f), "+",
            () => aiCallbacks?.StepSampleInterval?.Invoke(1));

        BindAiScreenSourceButtons(aiScreenSourceButtons);
        if (hasCostProfileRow)
            BindAiCostProfileButtons(aiCostProfileButtons);

        if (aiPowerButton != null)
        {
            var rect = (RectTransform)aiPowerButton.transform;
            rect.SetParent(aiPanel, false);
            SetCellLayout(rect, powerRow, 1, aiRows, 0f, 1f);
            aiPowerButton.image.sprite = roundedSurface;
            aiPowerButton.image.type = Image.Type.Sliced;
            aiPowerButton.image.pixelsPerUnitMultiplier = 2f;
            _aiPowerLabel = aiPowerButton.GetComponentInChildren<Text>(true);
            aiPowerButton.onClick.AddListener(() =>
            {
                aiInlineNotice = null;
                aiCallbacks?.ToggleAiApi?.Invoke();
                RefreshAiStatusText();
            });
            aiPowerButton.gameObject.SetActive(true);
        }

        CreateButton(CreateCell(aiPanel, "Connect", actionRow, aiRows, 0f, .36f), "저장 및 연결", () =>
        {
            aiInlineNotice = null;
            if (aiCallbacks?.SaveAndConnect == null)
                return;
            var result = aiCallbacks.SaveAndConnect(draftProvider, aiBaseUrlInput.text, aiModelInput.text, aiKeyInput.text);
            if (result.ok)
            {
                aiBaseUrlInput.SetTextWithoutNotify(result.baseUrl ?? string.Empty);
                aiModelInput.SetTextWithoutNotify(result.model ?? string.Empty);
                aiKeyInput.SetTextWithoutNotify(string.Empty);
                UpdateAiKeyPlaceholder(draftProvider, AiKeyStore.HasKey(draftProvider));
            }
            RefreshAiStatusText();
        }, primary: true);
        CreateButton(CreateCell(aiPanel, "Disable", actionRow, aiRows, .36f, .7f), "끄기 · 키 삭제", () =>
        {
            aiInlineNotice = null;
            if (aiCallbacks?.DisableAndClearKey != null && aiCallbacks.DisableAndClearKey(draftProvider))
                aiKeyInput.SetTextWithoutNotify(string.Empty);
            UpdateAiKeyPlaceholder(draftProvider, AiKeyStore.HasKey(draftProvider));
            RefreshAiStatusText();
        });
        CreateButton(CreateCell(aiPanel, "Back", actionRow, aiRows, .7f, 1f), "돌아가기", () => SetAiEditing(false));

        aiStatus = CreateText(CreateCellRange(aiPanel, "AI Status", statusRow, 2, aiRows, 0f, 1f), "", 12, LabelColor);
        RefreshChatModeButtons();

        aiModelPickerPanel = CreateRect(canvas.transform, "AI Model Picker", center, center);
        aiModelPickerPanel.sizeDelta = AiPanelSize;
        AddSurface(aiModelPickerPanel, Color.white, 1f);

        aiModelSearchInput = CreateInputField(CreateCell(aiModelPickerPanel, "Model Search", 0, ModelPickerRows, 0f, 1f),
            "모델 검색 (예: gpt, gemini, claude, vision)", password: false, out _);
        aiModelSearchInput.onValueChanged.AddListener(_ =>
        {
            modelPickerPage = 0;
            RebuildFilteredModels();
            RenderModelPickerPage();
        });

        for (int i = 0; i < ModelsPerPage; i++)
        {
            int slotIndex = i;
            RectTransform cell = CreateCell(aiModelPickerPanel, "Model Slot " + i, 1 + i, ModelPickerRows, 0f, 1f);
            Text label = CreateButton(cell, "", () => SelectModelFromSlot(slotIndex));
            label.alignment = TextAnchor.MiddleLeft;
            label.rectTransform.offsetMin = new Vector2(8f, 0f);
            label.rectTransform.offsetMax = new Vector2(-8f, 0f);
            aiModelSlotLabels[i] = label;
            aiModelSlotButtons[i] = cell.GetComponent<Button>();
        }

        CreateButton(CreateCell(aiModelPickerPanel, "Prev Page", 8, ModelPickerRows, 0f, .18f), "◀",
            () => ChangeModelPickerPage(-1));
        aiModelPageLabel = CreateText(CreateCell(aiModelPickerPanel, "Page Label", 8, ModelPickerRows, .18f, .54f),
            "0 / 0", 12, LabelColor);
        CreateButton(CreateCell(aiModelPickerPanel, "Next Page", 8, ModelPickerRows, .54f, .72f), "▶",
            () => ChangeModelPickerPage(1));
        CreateButton(CreateCell(aiModelPickerPanel, "Close Picker", 8, ModelPickerRows, .72f, 1f), "닫기",
            () => SetAiModelPicking(false));
        aiModelPickerStatus = CreateText(CreateCell(aiModelPickerPanel, "Picker Status", 9, ModelPickerRows, 0f, 1f),
            "", 12, LabelColor);

        SetAiModelPicking(false);
        SetAiEditing(false);

        positionPanel = CreateRect(canvas.transform, "Chat Area Editor", Vector2.zero, Vector2.one);
        areaEditor = new ChatAreaEditor(positionPanel);
        CreateEditorToolbar(positionPanel,
            "안쪽이나 모서리를 끌어 이동 · 빈 곳에 새로 그리기\n변을 끌거나 숫자(px)를 눌러 크기 수정",
            () =>
            {
                areaEditor.CommitDimensions();
                savePosition(areaEditor.NormalizedBounds);
            }, cancelPosition, back);

        donationPanel = CreateRect(canvas.transform, "Donation Position Editor", Vector2.zero, Vector2.one);
        donationPanel.gameObject.AddComponent<Image>().color = new Color32(12, 21, 37, 240);
        donationSelection = CreateRect(donationPanel, "Donation Position", center, center);
        AddSurface(donationSelection, AccentColor, 2f);
        CreateText(CreateRect(donationSelection, "Label", Vector2.zero, Vector2.one),
            "후원 표시 위치", 16, Color.white);
        var drag = donationSelection.gameObject.AddComponent<EventTrigger>();
        ChatAreaEditor.AddDragEvent(drag, EventTriggerType.BeginDrag, _ => donationDragStart = donationPosition);
        ChatAreaEditor.AddDragEvent(drag, EventTriggerType.Drag, DragDonation);
        ChatAreaEditor.AddDragEvent(drag, EventTriggerType.EndDrag, DragDonation);
        donationToolbar = CreateEditorToolbar(donationPanel, "후원 영역을 끌어서 옮기세요",
            () => saveDonation(donationPosition), cancelDonation, () => SetDonationEditing(false));
        SetPositionEditing(false);
        SetDonationEditing(false);
        IsOpen = false;
    }

    public void BeginPositionEditing(Vector2Int viewport, RectInt initial)
    {
        areaEditor.Begin(viewport, initial);
        SetPositionEditing(true);
    }

    public void SetAiEditing(bool editing)
    {
        if (!editing)
        {
            aiCallbacks?.CancelModelFetch?.Invoke();
            aiModelPickerPanel.gameObject.SetActive(false);
            aiKeyInput.SetTextWithoutNotify(string.Empty);
            aiInlineNotice = null;
        }
        panel.gameObject.SetActive(!editing);
        aiPanel.gameObject.SetActive(editing);
    }

    public void SetAiModelPicking(bool picking)
    {
        if (!picking)
            aiCallbacks?.CancelModelFetch?.Invoke();
        aiModelPickerPanel.gameObject.SetActive(picking);
        if (picking)
            aiPanel.gameObject.SetActive(false);
        else if (IsOpen && !panel.gameObject.activeSelf && !IsEditingPosition && !IsEditingDonation && !IsEditingChatText)
            aiPanel.gameObject.SetActive(true);
    }

    public void LoadAiProviderForm(AiProviderKind provider, string baseUrl, string model, bool hasSavedKey)
    {
        draftProvider = AiProviderConfig.ClampProvider(provider);
        AiProviderPreset preset = AiProviderConfig.GetPreset(draftProvider);
        aiProviderLabel.text = preset.DisplayName;
        aiPrivacyNotice.text = $"허용한 활성 창을 {preset.PrivacyTarget}(으)로 전송합니다.";
        aiBaseUrlInput.SetTextWithoutNotify(baseUrl ?? string.Empty);
        aiModelInput.SetTextWithoutNotify(model ?? string.Empty);
        aiKeyInput.SetTextWithoutNotify(string.Empty);
        aiInlineNotice = null;
        UpdateAiKeyPlaceholder(draftProvider, hasSavedKey);
        RefreshChatModeButtons();
        RefreshAiStatusText();
    }

    private static bool HasAnyButton(Button[] buttons)
    {
        if (buttons == null)
            return false;
        foreach (Button button in buttons)
        {
            if (button != null)
                return true;
        }
        return false;
    }

    private void BindAiScreenSourceButtons(Button[] buttons)
    {
        if (buttons == null)
            return;
        int count = Mathf.Min(buttons.Length, ScreenSources.Length);
        for (int i = 0; i < count; i++)
        {
            Button button = buttons[i];
            if (button == null)
                continue;

            AiScreenSource source = ScreenSources[i];
            var rect = (RectTransform)button.transform;
            rect.SetParent(aiPanel, false);
            SetCellLayout(rect, AiScreenSourcesRow, 1, aiRows, (float)i / ScreenSources.Length,
                (float)(i + 1) / ScreenSources.Length);
            button.image.sprite = roundedSurface;
            button.image.type = Image.Type.Sliced;
            button.image.pixelsPerUnitMultiplier = 2f;
            button.onClick.AddListener(() => aiCallbacks?.ToggleScreenSource?.Invoke(source));
            aiScreenSourceLabels[i] = button.GetComponentInChildren<Text>(true);
            button.gameObject.SetActive(true);
        }
    }

    private void BindAiCostProfileButtons(Button[] buttons)
    {
        if (buttons == null)
            return;
        int count = Mathf.Min(buttons.Length, CostProfiles.Length);
        for (int i = 0; i < count; i++)
        {
            Button button = buttons[i];
            if (button == null)
                continue;

            AiCostProfile profile = CostProfiles[i];
            var rect = (RectTransform)button.transform;
            rect.SetParent(aiPanel, false);
            SetCellLayout(rect, AiCostProfilesRow, 1, aiRows, (float)i / CostProfiles.Length,
                (float)(i + 1) / CostProfiles.Length);
            button.image.sprite = roundedSurface;
            button.image.type = Image.Type.Sliced;
            button.image.pixelsPerUnitMultiplier = 2f;
            button.onClick.AddListener(() => aiCallbacks?.SelectCostProfile?.Invoke(profile));
            aiCostProfileLabels[i] = button.GetComponentInChildren<Text>(true);
            button.gameObject.SetActive(true);
        }
    }

    public void UpdateAiScreenSources(AiScreenSource sources)
    {
        for (int i = 0; i < aiScreenSourceLabels.Length; i++)
        {
            Text label = aiScreenSourceLabels[i];
            if (label == null)
                continue;

            AiScreenSource source = ScreenSources[i];
            bool enabled = (sources & source) != 0;
            label.text = $"{AiProviderConfig.GetScreenSourceLabel(source)} · {(enabled ? "켬" : "끔")}";
            SetActivitySelected(label, enabled);
        }
    }

    public void UpdateAiCostProfile(AiCostProfile selected)
    {
        AiCostProfile clamped = AiProviderConfig.ClampCostProfile(selected);
        for (int i = 0; i < aiCostProfileLabels.Length; i++)
        {
            Text label = aiCostProfileLabels[i];
            if (label == null)
                continue;

            AiCostProfile profile = CostProfiles[i];
            label.text = $"비용 · {AiProviderConfig.GetCostProfileLabel(profile)}";
            SetActivitySelected(label, profile == clamped);
        }
    }

    public void UpdateAiLiveState(bool enabled, bool connected, AiChatMode chatMode, int sampleIntervalSeconds,
        string connection, string analysis, string costSummary)
    {
        if (_aiPowerLabel != null)
        {
            string powerText = enabled ? "AI API · 켜짐 (끄기)" : "AI API · 꺼짐 (켜기)";
            if (_aiPowerLabel.text != powerText)
            {
                _aiPowerLabel.text = powerText;
                SetActivitySelected(_aiPowerLabel, enabled);
            }
        }

        bool modeChanged = aiConnected != connected || aiChatMode != chatMode;
        if (aiConnected != connected && connected)
            aiInlineNotice = null;

        aiConnected = connected;
        aiChatMode = chatMode;
        if (modeChanged)
            RefreshChatModeButtons();

        if (aiSampleInterval != sampleIntervalSeconds)
        {
            aiSampleInterval = sampleIntervalSeconds;
            aiIntervalLabel.text = $"분석 주기 {sampleIntervalSeconds}초";
        }

        if (aiConnectionStatus != connection || aiAnalysisStatus != analysis || aiCostSummary != costSummary)
        {
            aiConnectionStatus = connection;
            aiAnalysisStatus = analysis;
            aiCostSummary = costSummary;
            RefreshAiStatusText();
        }
    }

    public void SetChatTextEditing(bool editing)
    {
        panel.gameObject.SetActive(!editing);
        chatTextPanel.gameObject.SetActive(editing);
    }

    public void UpdateChatTextStyle(ChatTextStyle style)
    {
        chatTextValues[0].text = $"그림자 흐림 {style.Blur}";
        chatTextValues[1].text = $"그림자 좌우 {style.Horizontal:+0;-0;0}";
        chatTextValues[2].text = $"그림자 상하 {style.Vertical:+0;-0;0}";
        chatTextValues[3].text = $"페이드 범위 {style.FadeRange}%";
        chatTextValues[4].text = $"끝 투명도 {100 - style.EndOpacity}%";
    }

    public void SetPositionEditing(bool editing)
    {
        panel.gameObject.SetActive(!editing);
        positionPanel.gameObject.SetActive(editing);
    }

    public void BeginDonationEditing(Vector2 position, float scale)
    {
        donationPosition = position;
        donationScale = scale;
        SetDonationEditing(true);
        UpdateDonationSelection();
    }

    public void SetDonationEditing(bool editing)
    {
        panel.gameObject.SetActive(!editing);
        donationPanel.gameObject.SetActive(editing);
    }

    private void StepAiProvider(int direction)
    {
        aiCallbacks?.StepProvider?.Invoke(draftProvider, aiBaseUrlInput.text, aiModelInput.text, direction);
    }

    private void TrySelectChatMode(AiChatMode mode)
    {
        if (!aiConnected)
        {
            aiInlineNotice = "API가 연결된 상태에서 채팅 방식을 고를 수 있어요.";
            RefreshAiStatusText();
            return;
        }

        aiInlineNotice = null;
        aiCallbacks?.ChangeChatMode?.Invoke(mode);
        RefreshAiStatusText();
    }

    private void OpenModelPicker()
    {
        aiModelSearchInput.SetTextWithoutNotify(string.Empty);
        allModels = Array.Empty<string>();
        filteredModels.Clear();
        modelPickerPage = 0;
        aiModelPickerStatus.text = "모델 목록 불러오는 중…";
        RenderModelPickerPage();
        SetAiModelPicking(true);

        AiProviderKind requestedProvider = draftProvider;
        aiCallbacks?.FetchModels?.Invoke(requestedProvider, aiBaseUrlInput.text, aiKeyInput.text, (models, message) =>
        {
            if (!IsPickingAiModel || draftProvider != requestedProvider)
                return;
            allModels = models ?? Array.Empty<string>();
            modelPickerPage = 0;
            aiModelPickerStatus.text = message ?? string.Empty;
            RebuildFilteredModels();
            RenderModelPickerPage();
        });
    }

    private void RebuildFilteredModels()
    {
        filteredModels.Clear();
        string query = aiModelSearchInput.text?.Trim() ?? string.Empty;
        foreach (string model in allModels)
        {
            if (string.IsNullOrEmpty(query)
                || model.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
            {
                filteredModels.Add(model);
            }
        }
    }

    private void ChangeModelPickerPage(int delta)
    {
        int totalPages = Math.Max(1, (filteredModels.Count + ModelsPerPage - 1) / ModelsPerPage);
        modelPickerPage = Mathf.Clamp(modelPickerPage + delta, 0, totalPages - 1);
        RenderModelPickerPage();
    }

    private void RenderModelPickerPage()
    {
        int total = filteredModels.Count;
        int totalPages = Math.Max(1, (total + ModelsPerPage - 1) / ModelsPerPage);
        modelPickerPage = Mathf.Clamp(modelPickerPage, 0, totalPages - 1);
        aiModelPageLabel.text = total == 0 ? "0 / 0" : $"{modelPickerPage + 1} / {totalPages} ({total})";

        int start = modelPickerPage * ModelsPerPage;
        string currentModel = aiModelInput.text?.Trim();
        for (int i = 0; i < ModelsPerPage; i++)
        {
            int index = start + i;
            bool visible = index < total;
            aiModelSlotButtons[i].gameObject.SetActive(visible);
            if (!visible)
                continue;

            string modelId = filteredModels[index];
            aiModelSlotLabels[i].text = modelId;
            bool selected = string.Equals(modelId, currentModel, StringComparison.OrdinalIgnoreCase);
            SetActivitySelected(aiModelSlotLabels[i], selected);
        }
    }

    private void SelectModelFromSlot(int slotIndex)
    {
        int index = modelPickerPage * ModelsPerPage + slotIndex;
        if (index < 0 || index >= filteredModels.Count)
            return;

        aiModelInput.SetTextWithoutNotify(filteredModels[index]);
        SetAiModelPicking(false);
    }

    private void UpdateAiKeyPlaceholder(AiProviderKind provider, bool hasSavedKey)
    {
        AiProviderPreset preset = AiProviderConfig.GetPreset(provider);
        if (hasSavedKey)
            aiKeyPlaceholder.text = "저장된 키 있음 (변경 시 새 키 입력)";
        else if (!preset.RequiresApiKey)
            aiKeyPlaceholder.text = "API 키 (선택 사항)";
        else
            aiKeyPlaceholder.text = $"{preset.DisplayName} API 키 입력";
    }

    private void RefreshChatModeButtons()
    {
        if (!aiConnected)
        {
            SetButtonDisabled(aiChatModeExistingLabel);
            SetButtonDisabled(aiChatModeGenerateLabel);
            return;
        }

        SetActivitySelected(aiChatModeExistingLabel, aiChatMode == AiChatMode.SelectExisting);
        SetActivitySelected(aiChatModeGenerateLabel, aiChatMode == AiChatMode.GenerateWithAi);
    }

    private void RefreshAiStatusText()
    {
        string baseText = string.IsNullOrEmpty(aiAnalysisStatus)
            ? (aiConnectionStatus ?? string.Empty)
            : aiConnectionStatus + "\n" + aiAnalysisStatus;
        if (!string.IsNullOrEmpty(aiCostSummary))
            baseText = string.IsNullOrEmpty(baseText) ? aiCostSummary : baseText + "\n" + aiCostSummary;
        aiStatus.text = string.IsNullOrEmpty(aiInlineNotice)
            ? baseText
            : string.IsNullOrEmpty(baseText) ? aiInlineNotice : baseText + "\n" + aiInlineNotice;
    }

    private void DragDonation(PointerEventData pointer)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(donationPanel, pointer.pressPosition, null,
            out Vector2 start);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(donationPanel, pointer.position, null,
            out Vector2 current);
        donationPosition = DonationPlacement.Move(donationDragStart, current - start, donationPanel.rect.size,
            donationScale);
        UpdateDonationSelection();
    }

    private void UpdateDonationSelection()
    {
        DonationPlacement.Apply(donationSelection, donationPosition, donationPanel.rect.size, donationScale);
        donationSelection.localScale = new Vector3(donationScale, donationScale, 1f);
        SetToolbarEdge(donationToolbar, top: donationPosition.y < .5f);
    }

    private RectTransform CreateEditorToolbar(RectTransform parent, string instructions,
        Action save, Action cancel, Action back)
    {
        var bottomCenter = new Vector2(.5f, 0f);
        RectTransform toolbar = CreateRect(parent, "Editor Tools", bottomCenter, bottomCenter);
        SetToolbarEdge(toolbar, top: false);
        toolbar.sizeDelta = ToolbarSize;
        AddSurface(toolbar, Color.white, 2f);
        toolbar.gameObject.AddComponent<EventTrigger>();
        CreateText(CreateCell(toolbar, "Instructions", 0, 2, 0f, 1f), instructions, 12, LabelColor);
        CreateButton(CreateCell(toolbar, "Save", 1, 2, 0f, 1f / 3f), "저장", save, primary: true);
        CreateButton(CreateCell(toolbar, "Cancel", 1, 2, 1f / 3f, 2f / 3f), "취소", cancel);
        CreateButton(CreateCell(toolbar, "Back", 1, 2, 2f / 3f, 1f), "돌아가기", back);
        return toolbar;
    }

    private static void SetToolbarEdge(RectTransform toolbar, bool top)
    {
        var anchor = new Vector2(.5f, top ? 1f : 0f);
        toolbar.anchorMin = anchor;
        toolbar.anchorMax = anchor;
        toolbar.pivot = anchor;
        toolbar.anchoredPosition = new Vector2(0f, top ? -8f : 8f);
    }

    public void Destroy()
    {
        UnityEngine.Object.Destroy(canvas);
        UnityEngine.Object.Destroy(roundedSurface.texture);
        UnityEngine.Object.Destroy(roundedSurface);
    }

    public float ApplyScale(float requestedScale, Vector2Int viewport)
    {
        const float margin = 8f;
        float maxWidth = Mathf.Max(ToolbarSize.x, aiPanel.sizeDelta.x);
        float maxHeight = Mathf.Max(SettingsSize.y, aiPanel.sizeDelta.y);
        float fitScale = Mathf.Min((viewport.x - margin) / maxWidth, (viewport.y - margin) / maxHeight);
        overlay.scaleFactor = Mathf.Min(requestedScale, Mathf.Max(.1f, fitScale));
        return overlay.scaleFactor;
    }

    public void UpdateValues(bool isLive, bool chatAtBottom, bool transparentBackground, Color textColor, int fontSize,
        int uiScalePercent, int donationScalePercent, ChatActivity activity, bool debugEnabled, string loadNotice)
    {
        live.text = isLive ? "LIVE 끄기" : "LIVE 켜기";
        live.color = isLive ? Color.white : LiveStartTextColor;
        liveButton.color = isLive ? AccentColor : PaleRedButtonColor;
        position.text = chatAtBottom ? "채팅 추가 · 아래" : "채팅 추가 · 위";
        background.text = transparentBackground ? "배경 · 투명" : "배경 · 불투명";
        colorSwatch.color = textColor;
        size.text = $"글자 {fontSize}";
        uiScale.text = $"UI 크기 {uiScalePercent}%";
        donationScaleLabel.text = $"후원 크기 {donationScalePercent}%";
        SetActivitySelected(lowActivity, activity == ChatActivity.Low);
        SetActivitySelected(normalActivity, activity == ChatActivity.Normal);
        SetActivitySelected(highActivity, activity == ChatActivity.High);
        debugMode.text = debugEnabled ? "디버그 모드 · 켜짐" : "디버그 모드 · 꺼짐";
        SetActivitySelected(debugMode, debugEnabled);
        notice.text = loadNotice ?? "";
    }

    private static void SetActivitySelected(Text label, bool selected)
    {
        label.color = selected ? Color.white : LabelColor;
        label.transform.parent.GetComponent<Image>().color = selected ? AccentColor : ButtonColor;
    }

    private static void SetButtonDisabled(Text label)
    {
        label.color = DisabledLabelColor;
        label.transform.parent.GetComponent<Image>().color = DisabledButtonColor;
    }

    private Text AddButton(string label, int row, float left, float right, Action action, bool primary = false)
    {
        return CreateButton(CreateCell(panel, label, row, SettingsRows, left, right), label, action, primary);
    }

    private Text CreateButton(RectTransform rect, string label, Action action, bool primary = false)
    {
        Image image = AddSurface(rect, primary ? AccentColor : ButtonColor, 2f);
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(() => action());
        RectTransform textRect = CreateRect(rect, "Label", Vector2.zero, Vector2.one);
        return CreateText(textRect, label, 13, primary ? Color.white : LabelColor);
    }

    private InputField CreateInputField(RectTransform cell, string placeholderText, bool password, out Text placeholder)
    {
        InputField input = cell.gameObject.AddComponent<InputField>();
        input.targetGraphic = AddSurface(cell, ButtonColor, 2f);

        RectTransform viewport = CreateRect(cell, "Viewport", Vector2.zero, Vector2.one);
        viewport.offsetMin = new Vector2(8f, 0f);
        viewport.offsetMax = new Vector2(-8f, 0f);
        viewport.gameObject.AddComponent<RectMask2D>();

        Text text = CreateText(CreateRect(viewport, "Value", Vector2.zero, Vector2.one), "", 12, LabelColor);
        text.alignment = TextAnchor.MiddleLeft;
        text.resizeTextForBestFit = false;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        input.textComponent = text;

        placeholder = CreateText(CreateRect(viewport, "Placeholder", Vector2.zero, Vector2.one),
            placeholderText, 12, PlaceholderColor);
        placeholder.alignment = TextAnchor.MiddleLeft;
        placeholder.resizeTextForBestFit = false;
        input.placeholder = placeholder;

        if (password)
            input.contentType = InputField.ContentType.Password;
        return input;
    }

    private Text AddLabel(string label, int row, float left, float right, int fontSize, Color color)
    {
        return CreateText(CreateCell(panel, label, row, SettingsRows, left, right), label, fontSize, color);
    }

    private static RectTransform CreateCell(RectTransform parent, string label, int row, int rowCount,
        float left, float right)
    {
        return CreateCellRange(parent, label, row, 1, rowCount, left, right);
    }

    private static RectTransform CreateCellRange(RectTransform parent, string label, int rowStart, int rowSpan,
        int rowCount, float left, float right)
    {
        RectTransform rect = CreateRect(parent, label, Vector2.zero, Vector2.one);
        SetCellLayout(rect, rowStart, rowSpan, rowCount, left, right);
        return rect;
    }

    private static void SetCellLayout(RectTransform rect, int rowStart, int rowSpan, int rowCount, float left, float right)
    {
        rect.anchorMin = new Vector2(left, 1f - (rowStart + rowSpan) / (float)rowCount);
        rect.anchorMax = new Vector2(right, 1f - (float)rowStart / rowCount);
        rect.offsetMin = new Vector2(left == 0f ? 8f : 3f, rowStart + rowSpan >= rowCount ? 6f : 3f);
        rect.offsetMax = new Vector2(right == 1f ? -8f : -3f, rowStart == 0 ? -6f : -3f);
    }

    private Image AddSurface(RectTransform rect, Color tint, float pixelsPerUnitMultiplier)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = roundedSurface;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = pixelsPerUnitMultiplier;
        image.color = tint;
        return image;
    }

    private static Sprite CreateRoundedSurface()
    {
        const int side = 36;
        const int radius = 14;
        var texture = new Texture2D(side, side, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color32[side * side];
        for (int y = 0; y < side; y++)
        {
            for (int x = 0; x < side; x++)
            {
                float dx = Mathf.Max(0f, radius - Mathf.Min(x + .5f, side - x - .5f));
                float dy = Mathf.Max(0f, radius - Mathf.Min(y + .5f, side - y - .5f));
                float coverage = Mathf.Clamp01(radius + .5f - Mathf.Sqrt(dx * dx + dy * dy));
                pixels[y * side + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(coverage * 255f));
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, side, side), new Vector2(.5f, .5f),
            100f, 0, SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
    }

    private Text CreateText(RectTransform rect, string value, int fontSize, Color color)
    {
        Text text = rect.gameObject.AddComponent<Text>();
        text.font = font;
        text.fontSize = fontSize;
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = 9;
        text.resizeTextMaxSize = fontSize;
        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = false;
        text.color = color;
        text.text = value;
        return text;
    }

    internal static RectTransform CreateRect(Transform parent, string name, Vector2 min, Vector2 max)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect;
    }
}
