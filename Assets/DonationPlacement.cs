using UnityEngine;

internal static class DonationPlacement
{
    public static readonly Vector2 DefaultPosition = new Vector2(.5f, .05f);

    private static Vector2 AreaSize(Vector2 windowSize, float scale)
    {
        return new Vector2(Mathf.Min(320f * scale, windowSize.x * .82f),
            Mathf.Min(94f * scale, windowSize.y));
    }

    public static void Apply(RectTransform area, Vector2 position, Vector2 windowSize, float scale)
    {
        Vector2 size = AreaSize(windowSize, scale);
        area.anchorMin = position;
        area.anchorMax = position;
        area.pivot = new Vector2(.5f, .5f);
        area.sizeDelta = size / scale;
        area.anchoredPosition = Vector2.Scale(area.pivot - position, size);
    }

    public static Vector2 Move(Vector2 start, Vector2 delta, Vector2 windowSize, float scale)
    {
        Vector2 travel = windowSize - AreaSize(windowSize, scale);
        return new Vector2(
            travel.x > 0f ? Mathf.Clamp01(start.x + delta.x / travel.x) : start.x,
            travel.y > 0f ? Mathf.Clamp01(start.y + delta.y / travel.y) : start.y);
    }
}
