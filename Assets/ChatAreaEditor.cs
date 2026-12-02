using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal sealed class ChatAreaEditor
{
    private const int EdgeHitSize = 8;
    private static readonly Vector2Int MinimumSize = new Vector2Int(160, 90);
    private readonly RectTransform surface;
    private readonly RectTransform selection;
    private readonly TMP_InputField widthInput;
    private readonly TMP_InputField heightInput;
    private Vector2Int viewportSize;
    private RectInt bounds;
    private RectInt dragStartBounds;
    private Vector2Int dragOrigin;
    private Vector2Int resizeEdge;
    private bool drawing;
    private bool dragging;

    public Rect NormalizedBounds => Rect.MinMaxRect(
        (float)bounds.xMin / viewportSize.x, 1f - (float)bounds.yMax / viewportSize.y,
        (float)bounds.xMax / viewportSize.x, 1f - (float)bounds.yMin / viewportSize.y);

    public ChatAreaEditor(RectTransform surface)
    {
        this.surface = surface;
        surface.gameObject.AddComponent<Image>().color = new Color32(12, 21, 37, 255);

        selection = StreamSettingsMenu.CreateRect(surface, "Chat Selection", Vector2.zero, Vector2.one);
        AddFill(selection, new Color32(47, 112, 205, 200));
        AddBorder("Left", Vector2.zero, Vector2.up, Vector2.zero, new Vector2(2, 0));
        AddBorder("Right", Vector2.right, Vector2.one, new Vector2(-2, 0), Vector2.zero);
        AddBorder("Top", Vector2.up, Vector2.one, new Vector2(0, -2), Vector2.zero);
        AddBorder("Bottom", Vector2.zero, Vector2.right, Vector2.zero, new Vector2(0, 2));

        widthInput = AddDimension("Width in pixels", new Vector2(.5f, 1f), new Vector2(.5f, 1f),
            new Vector2(0, -6));
        heightInput = AddDimension("Height in pixels", new Vector2(1f, .5f), new Vector2(1f, .5f),
            new Vector2(-6, 0));
        widthInput.onEndEdit.AddListener(value => ChangeDimension(value, horizontal: true));
        heightInput.onEndEdit.AddListener(value => ChangeDimension(value, horizontal: false));

        var trigger = surface.gameObject.AddComponent<EventTrigger>();
        AddDragEvent(trigger, EventTriggerType.BeginDrag, StartDrag);
        AddDragEvent(trigger, EventTriggerType.Drag, Drag);
        AddDragEvent(trigger, EventTriggerType.EndDrag, pointer =>
        {
            Drag(pointer);
            dragging = false;
        });
    }

    public void Begin(Vector2Int size, RectInt initial)
    {
        viewportSize = size;
        dragging = false;
        SetBounds(initial);
    }

    public void CommitDimensions()
    {
        widthInput.DeactivateInputField();
        heightInput.DeactivateInputField();
    }

    private void StartDrag(PointerEventData pointer)
    {
        dragOrigin = PointerPosition(pointer.pressPosition);
        dragStartBounds = bounds;
        var hitArea = new RectInt(bounds.x - EdgeHitSize, bounds.y - EdgeHitSize,
            bounds.width + 2 * EdgeHitSize + 1, bounds.height + 2 * EdgeHitSize + 1);
        drawing = !hitArea.Contains(dragOrigin);
        resizeEdge = drawing ? Vector2Int.zero : new Vector2Int(
            HitEdge(dragOrigin.x, bounds.xMin, bounds.xMax),
            HitEdge(dragOrigin.y, bounds.yMin, bounds.yMax));
        if (resizeEdge.x != 0 && resizeEdge.y != 0)
            resizeEdge = Vector2Int.zero;
        dragging = true;
    }

    private void Drag(PointerEventData pointer)
    {
        if (!dragging)
            return;

        SetBounds(DragBounds(PointerPosition(pointer.position)));
    }

    private RectInt DragBounds(Vector2Int current)
    {
        Vector2Int delta = current - dragOrigin;
        if (drawing)
        {
            Vector2Int size = new Vector2Int(Mathf.Max(Mathf.Abs(delta.x), MinimumSize.x),
                Mathf.Max(Mathf.Abs(delta.y), MinimumSize.y));
            var start = new Vector2Int(delta.x < 0 ? dragOrigin.x - size.x : dragOrigin.x,
                delta.y < 0 ? dragOrigin.y - size.y : dragOrigin.y);
            return new RectInt(start, size);
        }

        RectInt next = dragStartBounds;
        if (resizeEdge == Vector2Int.zero)
            next.position += delta;
        else
        {
            ResizeAxis(resizeEdge.x, delta.x, MinimumSize.x, viewportSize.x,
                dragStartBounds.xMin, dragStartBounds.xMax, out int left, out int right);
            ResizeAxis(resizeEdge.y, delta.y, MinimumSize.y, viewportSize.y,
                dragStartBounds.yMin, dragStartBounds.yMax, out int top, out int bottom);
            next = new RectInt(left, top, right - left, bottom - top);
        }

        return next;
    }

    private static int HitEdge(int point, int min, int max)
    {
        if (Mathf.Abs(point - min) <= EdgeHitSize)
            return -1;
        return Mathf.Abs(point - max) <= EdgeHitSize ? 1 : 0;
    }

    private static void ResizeAxis(int edge, int delta, int minimumSize, int limit, int start, int end,
        out int min, out int max)
    {
        minimumSize = Mathf.Min(minimumSize, limit);
        min = edge < 0 ? Mathf.Clamp(start + delta, 0, end - minimumSize) : start;
        max = edge > 0 ? Mathf.Clamp(end + delta, start + minimumSize, limit) : end;
    }

    private Vector2Int PointerPosition(Vector2 screenPosition)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(surface, screenPosition, null, out Vector2 point);
        Rect rect = surface.rect;
        return new Vector2Int(
            Mathf.RoundToInt(Mathf.InverseLerp(rect.xMin, rect.xMax, point.x) * viewportSize.x),
            Mathf.RoundToInt(Mathf.InverseLerp(rect.yMax, rect.yMin, point.y) * viewportSize.y));
    }

    private void ChangeDimension(string value, bool horizontal)
    {
        RectInt next = bounds;
        if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int pixels))
        {
            if (horizontal)
                next.width = pixels;
            else
                next.height = pixels;
        }

        SetBounds(next);
    }

    private void SetBounds(RectInt proposed)
    {
        int width = Mathf.Clamp(proposed.width, Mathf.Min(MinimumSize.x, viewportSize.x), viewportSize.x);
        int height = Mathf.Clamp(proposed.height, Mathf.Min(MinimumSize.y, viewportSize.y), viewportSize.y);
        bounds = new RectInt(Mathf.Clamp(proposed.x, 0, viewportSize.x - width),
            Mathf.Clamp(proposed.y, 0, viewportSize.y - height), width, height);
        Rect area = NormalizedBounds;
        selection.anchorMin = area.min;
        selection.anchorMax = area.max;
        selection.offsetMin = Vector2.zero;
        selection.offsetMax = Vector2.zero;
        widthInput.SetTextWithoutNotify(bounds.width.ToString(CultureInfo.InvariantCulture));
        heightInput.SetTextWithoutNotify(bounds.height.ToString(CultureInfo.InvariantCulture));
    }

    private TMP_InputField AddDimension(string name, Vector2 anchor, Vector2 pivot, Vector2 offset)
    {
        RectTransform field = StreamSettingsMenu.CreateRect(selection, name, anchor, anchor);
        field.pivot = pivot;
        field.sizeDelta = new Vector2(62, 25);
        field.anchoredPosition = offset;
        Image background = field.gameObject.AddComponent<Image>();
        background.color = new Color32(250, 252, 255, 255);
        RectTransform viewport = StreamSettingsMenu.CreateRect(field, "Viewport", Vector2.zero, Vector2.one);
        viewport.offsetMin = new Vector2(4, 0);
        viewport.offsetMax = new Vector2(-4, 0);
        viewport.gameObject.AddComponent<RectMask2D>();
        RectTransform textRect = StreamSettingsMenu.CreateRect(viewport, "Value", Vector2.zero, Vector2.one);
        var label = textRect.gameObject.AddComponent<TextMeshProUGUI>();
        label.fontSize = 15;
        label.color = new Color32(20, 41, 72, 255);
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;

        var input = field.gameObject.AddComponent<TMP_InputField>();
        input.targetGraphic = background;
        input.textViewport = viewport;
        input.textComponent = label;
        input.contentType = TMP_InputField.ContentType.IntegerNumber;
        input.characterLimit = 9;
        return input;
    }

    private void AddBorder(string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
    {
        RectTransform edge = StreamSettingsMenu.CreateRect(selection, name, anchorMin, anchorMax);
        edge.offsetMin = offsetMin;
        edge.offsetMax = offsetMax;
        AddFill(edge, new Color32(157, 212, 255, 255));
    }

    private static void AddFill(RectTransform rect, Color color)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
    }

    internal static void AddDragEvent(EventTrigger trigger, EventTriggerType type, System.Action<PointerEventData> handler)
    {
        var entry = new EventTrigger.Entry { eventID = type };
        entry.callback.AddListener(data =>
        {
            if (data is PointerEventData pointer && pointer.button == PointerEventData.InputButton.Left)
                handler(pointer);
        });
        trigger.triggers.Add(entry);
    }
}
