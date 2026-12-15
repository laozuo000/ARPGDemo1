using System;
using UnityEditor;
using UnityEngine;

/// <summary>无需进入 Play Mode，不修改当前场景或玩家设置。</summary>
public static class CameraFeatureChecks
{
    [MenuItem("ARPG/检查相机与锁定")]
    public static void Run()
    {
        Vector2 center = new Vector2(0.5f, 0.5f);
        float Score(float x, float y, Vector2 gesture, float rangeSq = 1f) =>
            CameraRigMath.TargetScore(new Vector2(x, y), 2f, center, gesture, rangeSq);

        Require(Score(.5f, .5f, default) < Score(.7f, .5f, default, .1f), "未优先选择画面中心的敌人");
        Require(Score(.5f, .5f, default, .2f) < Score(.5f, .5f, default), "投影重叠时未优先选择近敌");
        Require(float.IsPositiveInfinity(Score(1.01f, .5f, default)), "锁定了屏幕外目标");
        Require(float.IsPositiveInfinity(Score(.2f, .5f, Vector2.right)), "向右切换选中了左侧目标");
        Require(float.IsPositiveInfinity(Score(.5f, .5f, Vector2.right)), "切换时选中了重合的投影");
        Require(Score(.6f, .5f, Vector2.right) < Score(.8f, .5f, Vector2.right), "没有优先切向相邻目标");
        Require(Score(.6f, .5f, Vector2.right) < Score(.6f, .7f, Vector2.right), "没有区分划动方向");
        Require(Mathf.Approximately(Score(.6f, .5f, default), Score(.5f, .7f, default)), "宽屏投影比例错误");

        float wide = CameraRigMath.NearCornerScale(60f, 16f / 9f);
        Require(wide > CameraRigMath.NearCornerScale(60f, 4f / 3f) && wide * .3f > .45f,
            "探测球没有包围近裁剪面的角点");
        Require(Mathf.Approximately(CameraRigMath.ResolveArm(3f, 3f, 1f, .1f, .2f), .9f), "遇墙未立即收缩");
        Require(CameraRigMath.ResolveArm(3f, 3f, .05f, .1f, .2f) == 0f, "贴墙后相机越过了支点");
        Require(Mathf.Approximately(CameraRigMath.ResolveArm(1f, 3f, 3f, .1f, .2f), 1.2f), "离墙回弹未限速");
        Require(CameraRigMath.ResolveArm(2.9f, 3f, 3f, .1f, .2f) == 3f, "相机未能恢复到设计距离");
        Debug.Log("相机投影评分、切换方向、近裁剪面及镜头收放检查通过。");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}
