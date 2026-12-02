using UnityEngine;
using UnityEngine.UI;

internal sealed class ChatActivityGraph : MaskableGraphic
{
    private const int SampleCapacity = 81;
    private const int HorizontalGuides = 2;
    private const float Padding = 3f;
    private const float GuideWidth = .5f;
    private const float GuideDash = 5f;
    private const float GuideGap = 4f;
    private const float AxisWidth = .8f;
    private readonly float[] samples = new float[SampleCapacity];
    private int nextSample;
    private int sampleCount;

    public void Append(float activity)
    {
        samples[nextSample] = Mathf.Clamp01(activity);
        nextSample = (nextSample + 1) % SampleCapacity;
        sampleCount = Mathf.Min(sampleCount + 1, SampleCapacity);
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        Rect rect = rectTransform.rect;
        if (sampleCount == 0 || rect.width <= Padding * 2 || rect.height <= Padding * 2)
            return;

        float left = rect.xMin + Padding;
        float right = rect.xMax - Padding;
        float bottom = rect.yMin + Padding;
        float top = rect.yMax - Padding;
        Color32 stroke = color;
        Color32 guide = stroke;
        guide.a = (byte)(stroke.a / 5);
        for (int i = 1; i <= HorizontalGuides; i++)
        {
            float y = Mathf.Lerp(bottom, top, (float)i / (HorizontalGuides + 1));
            for (float dashX = left + GuideGap; dashX < right; dashX += GuideDash + GuideGap)
            {
                float dashEnd = Mathf.Min(dashX + GuideDash, right);
                AddSegment(mesh, new Vector2(dashX, y), new Vector2(dashEnd, y), GuideWidth, guide);
            }
        }

        Color32 axis = stroke;
        axis.a = (byte)(stroke.a * .65f);
        var origin = new Vector2(left, bottom);
        AddSegment(mesh, origin, new Vector2(right, bottom), AxisWidth, axis);
        AddSegment(mesh, origin, new Vector2(left, top), AxisWidth, axis);

        float step = (right - left) / (SampleCapacity - 1);
        int oldest = (nextSample - sampleCount + SampleCapacity) % SampleCapacity;
        float x = right - step * (sampleCount - 1);
        var previous = new Vector2(x, Mathf.Lerp(bottom, top, samples[oldest]));
        Color32 glow = stroke;
        glow.a = (byte)(stroke.a / 4);
        for (int i = 1; i < sampleCount; i++)
        {
            var point = new Vector2(x + step * i, Mathf.Lerp(bottom, top, samples[(oldest + i) % SampleCapacity]));
            AddSegment(mesh, previous, point, 3.5f, glow);
            previous = point;
        }

        previous = new Vector2(x, Mathf.Lerp(bottom, top, samples[oldest]));
        for (int i = 1; i < sampleCount; i++)
        {
            var point = new Vector2(x + step * i, Mathf.Lerp(bottom, top, samples[(oldest + i) % SampleCapacity]));
            AddSegment(mesh, previous, point, 1.5f, stroke);
            previous = point;
        }
        AddSegment(mesh, previous + Vector2.left * 1.6f, previous + Vector2.right * 1.6f, 3.2f, stroke);
    }

    private static void AddSegment(VertexHelper mesh, Vector2 from, Vector2 to, float thickness, Color32 color)
    {
        Vector2 delta = to - from;
        Vector2 normal = new Vector2(-delta.y, delta.x).normalized * (thickness * .5f);
        int first = mesh.currentVertCount;
        mesh.AddVert(from - normal, color, Vector2.zero);
        mesh.AddVert(from + normal, color, Vector2.zero);
        mesh.AddVert(to + normal, color, Vector2.zero);
        mesh.AddVert(to - normal, color, Vector2.zero);
        mesh.AddTriangle(first, first + 1, first + 2);
        mesh.AddTriangle(first, first + 2, first + 3);
    }
}
