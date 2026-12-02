using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

internal sealed class StreamSettingsMenu
{
    private static readonly Color ButtonColor = new Color32(240, 243, 249, 255);
    private static readonly Color LabelColor = new Color32(32, 42, 60, 255);
    private static readonly Color AccentColor = new Color32(40, 79, 175, 255);
    private static readonly Color LiveStartTextColor = new Color32(186, 24, 42, 255);
    private static readonly Color PaleRedButtonColor = new Color32(255, 239, 240, 255);
    private const int SettingsRows = 11;
    private static readonly Vector2 SettingsSize = new Vector2(280f, 32f * SettingsRows);
    private static readonly Vector2 ToolbarSize = new Vector2(290f, 73f);

    private readonly Font font;
    private readonly GameObject canvas;
    private readonly Canvas overlay;
    private readonly RectTransform panel;
    private readonly RectTransform geminiPanel;
    private readonly RectTransform chatTextPanel;
    private readonly Text[] chatTextValues = new Text[5];
    private readonly InputField geminiInput;
    private readonly Text geminiStatus;
    private string geminiConnectionStatus;
    private string geminiAnalysisStatus;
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
    public bool IsEditingGemini => geminiPanel.gameObject.activeSelf;
    public bool IsEditingChatText => chatTextPanel.gameObject.activeSelf;
    private RectTransform ActiveCard => IsEditingGemini ? geminiPanel : IsEditingChatText ? chatTextPanel : panel;
    public bool IsShowingCard => ActiveCard.gameObject.activeInHierarchy;

    public bool Contains(Vector2 screenPosition)
    {
        return RectTransformUtility.RectangleContainsScreenPoint(ActiveCard, screenPosition);
    }

    public StreamSettingsMenu(Font font, Action toggleLive, Action quit, Action togglePosition, Action toggleBackground,
        Action changeColor, Action<int> changeSize, Action<int> changeUiScale, Action<int> changeDonationScale,
        Action<ChatActivity> changeActivity, Action editPosition, Action reload, Action testDonation,
        Action<Rect> savePosition, Action cancelPosition, Action back, Action editDonation,
        Action<Vector2> saveDonation, Action cancelDonation, Func<string, bool> setGeminiKey,
        Action<ChatTextOption, int> changeChatTextStyle, Action toggleDebug)
    {
        this.font = font;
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
        AddButton("Gemini API 설정", 8, .5f, 1f, () => SetGeminiEditing(true));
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

        geminiPanel = CreateRect(canvas.transform, "Gemini Settings", center, center);
        geminiPanel.sizeDelta = new Vector2(280f, 192f);
        AddSurface(geminiPanel, Color.white, 1f);
        CreateText(CreateCell(geminiPanel, "Upload Notice", 0, 4, 0f, 1f),
            "등록된 게임 화면을 Google에 전송해 분석합니다.", 12, LabelColor);
        RectTransform keyCell = CreateCell(geminiPanel, "Gemini API Key", 1, 4, 0f, 1f);
        geminiInput = keyCell.gameObject.AddComponent<InputField>();
        geminiInput.targetGraphic = AddSurface(keyCell, ButtonColor, 2f);
        RectTransform keyText = CreateRect(keyCell, "Masked Key", Vector2.zero, Vector2.one);
        keyText.offsetMin = new Vector2(8f, 0f);
        keyText.offsetMax = new Vector2(-8f, 0f);
        geminiInput.textComponent = CreateText(keyText, "", 13, LabelColor);
        geminiInput.textComponent.alignment = TextAnchor.MiddleLeft;
        geminiInput.textComponent.resizeTextForBestFit = false;
        geminiInput.placeholder = CreateText(CreateRect(keyCell, "Placeholder", Vector2.zero, Vector2.one),
            "Gemini API 키", 12, LabelColor);
        geminiInput.contentType = InputField.ContentType.Password;
        CreateButton(CreateCell(geminiPanel, "Enable", 2, 4, 0f, 1f / 3f), "저장 및 시작", () =>
        {
            if (!string.IsNullOrWhiteSpace(geminiInput.text) && setGeminiKey(geminiInput.text))
                geminiInput.text = "";
        }, primary: true);
        CreateButton(CreateCell(geminiPanel, "Disable", 2, 4, 1f / 3f, 2f / 3f), "끄기 · 키 삭제", () =>
        {
            if (setGeminiKey(null))
                geminiInput.text = "";
        });
        CreateButton(CreateCell(geminiPanel, "Back", 2, 4, 2f / 3f, 1f), "돌아가기",
            () => SetGeminiEditing(false));
        geminiStatus = CreateText(CreateCell(geminiPanel, "Gemini Status", 3, 4, 0f, 1f), "", 12, LabelColor);
        SetGeminiEditing(false);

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

    public void SetGeminiEditing(bool editing)
    {
        if (!editing)
            geminiInput.text = "";
        panel.gameObject.SetActive(!editing);
        geminiPanel.gameObject.SetActive(editing);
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

    public void SetGeminiStatus(string connection, string analysis)
    {
        if (geminiConnectionStatus == connection && geminiAnalysisStatus == analysis)
            return;

        geminiConnectionStatus = connection;
        geminiAnalysisStatus = analysis;
        geminiStatus.text = string.IsNullOrEmpty(analysis) ? connection : connection + "\n" + analysis;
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
        float fitScale = Mathf.Min((viewport.x - margin) / ToolbarSize.x, (viewport.y - margin) / SettingsSize.y);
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

    private Text AddLabel(string label, int row, float left, float right, int fontSize, Color color)
    {
        return CreateText(CreateCell(panel, label, row, SettingsRows, left, right), label, fontSize, color);
    }

    private static RectTransform CreateCell(RectTransform parent, string label, int row, int rowCount,
        float left, float right)
    {
        RectTransform rect = CreateRect(parent, label, new Vector2(left, 1f - (row + 1f) / rowCount),
            new Vector2(right, 1f - (float)row / rowCount));
        rect.offsetMin = new Vector2(left == 0f ? 8f : 3f, row == rowCount - 1 ? 6f : 3f);
        rect.offsetMax = new Vector2(right == 1f ? -8f : -3f, row == 0 ? -6f : -3f);
        return rect;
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
