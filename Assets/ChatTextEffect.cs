using System;
using UnityEngine;
using UnityEngine.Pool;
using UnityEngine.UI;

internal enum ChatTextOption { Blur, Horizontal, Vertical, FadeRange, EndOpacity }

[Serializable]
internal struct ChatTextStyle
{
    public int Blur, Horizontal, Vertical, FadeRange, EndOpacity;

    public static ChatTextStyle Default => new ChatTextStyle
    {
        Blur = 1, Horizontal = 1, Vertical = -1, FadeRange = 25, EndOpacity = 20
    };

    public void Adjust(ChatTextOption option, int direction)
    {
        switch (option)
        {
            case ChatTextOption.Blur: Blur += direction; break;
            case ChatTextOption.Horizontal: Horizontal += direction; break;
            case ChatTextOption.Vertical: Vertical += direction; break;
            case ChatTextOption.FadeRange: FadeRange += direction * 5; break;
            case ChatTextOption.EndOpacity: EndOpacity -= direction * 10; break;
        }
        Clamp();
    }

    public void Clamp()
    {
        Blur = Mathf.Clamp(Blur, 0, 4);
        Horizontal = Mathf.Clamp(Horizontal, -8, 8);
        Vertical = Mathf.Clamp(Vertical, -8, 8);
        FadeRange = Mathf.Clamp(FadeRange, 0, 60);
        EndOpacity = Mathf.Clamp(EndOpacity, 0, 100);
    }
}

internal sealed class ChatTextEffect : Shadow
{
    private static readonly Vector2Int[] SampleOffsets =
    {
        Vector2Int.zero, Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down,
        new Vector2Int(-1, -1), new Vector2Int(-1, 1), new Vector2Int(1, -1), new Vector2Int(1, 1)
    };
    private static readonly int DitherFade = Shader.PropertyToID("_DitherFade");
    private ChatTextStyle style;
    private Text label;
    private bool newestAtBottom;
    private Material fadeMaterial;

    protected override void Awake()
    {
        base.Awake();
        label = GetComponent<Text>();
        effectColor = new Color32(18, 20, 30, 220);
        Shader shader = Resources.Load<Shader>("ChatTextFade");
        if (shader != null)
        {
            fadeMaterial = new Material(shader) { hideFlags = HideFlags.DontSave };
            label.material = fadeMaterial;
            label.canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1;
        }
    }

    protected override void OnDestroy()
    {
        if (fadeMaterial != null)
            Destroy(fadeMaterial);
        base.OnDestroy();
    }

    public void Apply(ChatTextStyle value, bool atBottom)
    {
        style = value;
        newestAtBottom = atBottom;
        graphic.SetVerticesDirty();
    }

    public void SetColorKey(bool enabled)
    {
        if (fadeMaterial != null)
            fadeMaterial.SetFloat(DitherFade, enabled ? 1f : 0f);
    }

    public override void ModifyMesh(VertexHelper helper)
    {
        if (!IsActive() || helper.currentVertCount == 0)
            return;

        ApplyFade(helper);
        if (style.Blur == 0 && style.Horizontal == 0 && style.Vertical == 0)
            return;

        // VertexHelper rejects meshes with 65,000 vertices or more.
        int count = helper.currentIndexCount;
        int samples = style.Blur == 0 ? 1 : SampleOffsets.Length;
        if (count * (samples + 1L) >= 65000)
            samples = count * 6L < 65000 ? 5 : 1;
        if (count * (samples + 1L) >= 65000)
            return;

        var vertices = ListPool<UIVertex>.Get();
        try
        {
            helper.GetUIVertexStream(vertices);
            vertices.Capacity = Mathf.Max(vertices.Capacity, count * (samples + 1));
            int denominator = samples == 9 ? 16 : samples == 5 ? 12 : 4;
            for (int i = 0; i < samples; i++)
            {
                int weight = i == 0 ? 4 : i < 5 ? 2 : 1;
                Color32 tint = effectColor;
                tint.a = (byte)Mathf.RoundToInt(255f * (1f - Mathf.Pow(1f - tint.a / 255f,
                    (float)weight / denominator)));
                Vector2Int sample = SampleOffsets[i] * style.Blur;
                ApplyShadowZeroAlloc(vertices, tint, i * count, (i + 1) * count,
                    style.Horizontal + sample.x, style.Vertical + sample.y);
            }
            helper.Clear();
            helper.AddUIVertexTriangleStream(vertices);
        }
        finally
        {
            ListPool<UIVertex>.Release(vertices);
        }
    }

    private void ApplyFade(VertexHelper helper)
    {
        int count = helper.currentVertCount;
        bool fade = style.FadeRange > 0 && style.EndOpacity < 100 && label.cachedTextGenerator.lineCount > 1;
        float bottom = float.PositiveInfinity, top = float.NegativeInfinity;
        UIVertex vertex = default;
        if (fade)
        {
            for (int i = 0; i < count; i++)
            {
                helper.PopulateUIVertex(ref vertex, i);
                bottom = Mathf.Min(bottom, vertex.position.y);
                top = Mathf.Max(top, vertex.position.y);
            }
        }
        float distance = (top - bottom) * (style.FadeRange / 100f);
        for (int i = 0; i < count; i++)
        {
            helper.PopulateUIVertex(ref vertex, i);
            float opacity = 1f;
            if (fade && distance > 0f)
            {
                float fromEdge = newestAtBottom ? top - vertex.position.y : vertex.position.y - bottom;
                float progress = Mathf.Clamp01(fromEdge / distance);
                opacity = Mathf.SmoothStep(style.EndOpacity / 100f, 1f, progress);
            }
            if (fadeMaterial != null)
                vertex.uv1 = new Vector4(opacity, 0, 0, 0);
            else
            {
                Color32 tint = vertex.color;
                tint.a = (byte)Mathf.RoundToInt(tint.a * opacity);
                vertex.color = tint;
            }
            helper.SetUIVertex(vertex, i);
        }
    }
}
