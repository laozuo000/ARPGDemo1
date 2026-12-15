using UnityEngine;
using UnityEngine.UI;

/// <summary>uGUI 锁定准星。色环提示敌人蓄力，中心点标出瞄准位置。</summary>
public sealed class BattleLockMarker : MaskableGraphic
{
    protected override void OnPopulateMesh(VertexHelper vertices)
    {
        vertices.Clear();
        const int segments = 24;
        float radius = Mathf.Min(rectTransform.rect.width, rectTransform.rect.height) * .5f;
        Vector2 center = rectTransform.rect.center;
        vertices.AddVert(center, Color.white, Vector2.zero);
        for (int i = 0; i < segments; i++)
        {
            float angle = i * Mathf.PI * 2f / segments;
            Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            vertices.AddVert(center + direction * 2f, Color.white, Vector2.zero);
            vertices.AddVert(center + direction * 2f, new Color32(14, 15, 15, 115), Vector2.zero);
            vertices.AddVert(center + direction * (radius - 2f), new Color32(14, 15, 15, 115), Vector2.zero);
            vertices.AddVert(center + direction * (radius - 2f), color, Vector2.zero);
            vertices.AddVert(center + direction * radius, color, Vector2.zero);
        }

        for (int i = 0; i < segments; i++)
        {
            int first = 1 + i * 5;
            int next = 1 + (i + 1) % segments * 5;
            vertices.AddTriangle(0, next, first);
            AddBand(vertices, first + 1, next + 1);
            AddBand(vertices, first + 3, next + 3);
        }
    }

    private static void AddBand(VertexHelper vertices, int first, int next)
    {
        vertices.AddTriangle(first, next, first + 1);
        vertices.AddTriangle(first + 1, next, next + 1);
    }
}
