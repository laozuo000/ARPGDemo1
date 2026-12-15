using UnityEngine;

/// <summary>放入自定义人形模型后，隐藏预制体自带的外观。敌人的逻辑和碰撞体始终留在根物体上。</summary>
[ExecuteAlways, DisallowMultipleComponent]
public sealed class EnemyModelSlot : MonoBehaviour
{
    [Tooltip("预制体自带的人形模型。在 Model 下放入自己的模型即可替换。")]
    [SerializeField] private GameObject defaultModel;

    private void OnEnable() => RefreshModel();
    private void OnTransformChildrenChanged() => RefreshModel();

    private void RefreshModel()
    {
        if (defaultModel == null || defaultModel.transform.parent != transform)
            return;

        bool useDefault = true;
        foreach (Transform child in transform)
        {
            if (child.gameObject == defaultModel || !child.gameObject.activeSelf)
                continue;
            useDefault = false;
            break;
        }
        if (defaultModel.activeSelf != useDefault)
            defaultModel.SetActive(useDefault);
    }
}
