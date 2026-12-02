using System;
using UnityEngine;
using UnityEngine.UI;

internal sealed class ChatEmotionGraph : MaskableGraphic
{
    [SerializeField] private Text[] labels = Array.Empty<Text>();
    [SerializeField, Range(.1f, .6f)] private float labelHeight = .34f;

    private const float BarWidth = .56f;
    private const float MaximumScore = 100f;
    private AiAssessment assessment;
    private int columnCount;

    public void SetAssessment(AiAssessment value)
    {
        if (assessment == value)
            return;

        assessment = value;
        columnCount = Mathf.Min(value.EmotionScoreCount, labels.Length);
        for (int i = 0; i < labels.Length; i++)
        {
            Text label = labels[i];
            label.enabled = i < columnCount;
            if (!label.enabled)
                continue;

            var score = value.GetEmotionScore(i);
            RectTransform labelRect = label.rectTransform;
            labelRect.anchorMin = new Vector2((float)i / columnCount, 0f);
            labelRect.anchorMax = new Vector2((float)(i + 1) / columnCount, labelHeight);
            label.color = EmotionColor(score.Id);
            label.text = $"{score.Label}\n{score.Score}";
        }
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper mesh)
    {
        mesh.Clear();
        if (columnCount == 0)
            return;

        Rect rect = rectTransform.rect;
        float bottom = rect.yMin + rect.height * labelHeight;
        float top = rect.yMax;
        float columnWidth = rect.width / columnCount;
        float halfBarWidth = columnWidth * BarWidth * .5f;
        for (int i = 0; i < columnCount; i++)
        {
            var score = assessment.GetEmotionScore(i);
            Color32 fill = EmotionColor(score.Id);
            Color32 track = fill;
            track.a = 48;
            float center = rect.xMin + columnWidth * (i + .5f);
            float left = center - halfBarWidth;
            float right = center + halfBarWidth;
            AddBar(mesh, left, right, bottom, top, track);
            if (score.Score > 0)
                AddBar(mesh, left, right, bottom, Mathf.Lerp(bottom, top, score.Score / MaximumScore), fill);
        }
    }

    private static Color32 EmotionColor(string id) => id switch
    {
        "mocking" => new Color32(244, 156, 204, 255),
        "awe" => new Color32(116, 229, 186, 255),
        "sadness" => new Color32(133, 183, 255, 255),
        "disappointment" => new Color32(255, 197, 118, 255),
        _ => new Color32(237, 242, 252, 255)
    };

    private static void AddBar(VertexHelper mesh, float left, float right, float bottom, float top, Color32 color)
    {
        int first = mesh.currentVertCount;
        mesh.AddVert(new Vector2(left, bottom), color, Vector2.zero);
        mesh.AddVert(new Vector2(left, top), color, Vector2.zero);
        mesh.AddVert(new Vector2(right, top), color, Vector2.zero);
        mesh.AddVert(new Vector2(right, bottom), color, Vector2.zero);
        mesh.AddTriangle(first, first + 1, first + 2);
        mesh.AddTriangle(first, first + 2, first + 3);
    }
}
