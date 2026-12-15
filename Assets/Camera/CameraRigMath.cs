using UnityEngine;

/// <summary>相机的几何计算。不访问场景对象，编辑器自检和实际镜头使用同一套规则。</summary>
public static class CameraRigMath
{
    // 相机到近裁剪面角点的距离 / 近裁剪距离。适用于本项目的对称透视镜头。
    public static float NearCornerScale(float verticalFov, float aspect)
    {
        float tangent = Mathf.Tan(verticalFov * 0.5f * Mathf.Deg2Rad);
        return Mathf.Sqrt(1f + tangent * tangent * (1f + aspect * aspect));
    }

    public static float ResolveArm(float previous, float length, float nearest, float margin, float returnStep)
    {
        float limit = nearest < length ? Mathf.Max(0f, nearest - margin) : length;
        return Mathf.Min(limit, previous + returnStep);
    }

    // 首次锁定从画面中心选取。切换时从当前准星出发，在鼠标指定的一侧找相邻目标。
    // 视口坐标的横纵轴都在 0~1，需要乘宽高比才能比较屏幕上的实际方向与距离。
    public static float TargetScore(Vector2 viewport, float aspect, Vector2 origin, Vector2 gesture,
        float normalizedDistanceSquared)
    {
        if (viewport.x < 0f || viewport.x > 1f || viewport.y < 0f || viewport.y > 1f)
            return float.PositiveInfinity;

        Vector2 offset = new Vector2((viewport.x - origin.x) * aspect, viewport.y - origin.y);
        if (gesture.sqrMagnitude < 0.0001f)
            return offset.sqrMagnitude + 0.02f * normalizedDistanceSquared;

        float alignment = Vector2.Dot(offset.normalized, gesture.normalized);
        if (alignment < 0.35f) return float.PositiveInfinity;
        return offset.sqrMagnitude / (alignment * alignment);
    }
}
