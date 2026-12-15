using UnityEngine;

[CreateAssetMenu(menuName = "ARPG/Combat/Attack Definition", fileName = "NewAttack")]
public sealed class AttackDefinition : ScriptableObject
{
    [Tooltip("Animator 第 0 层状态的完整路径，例如 Base Layer.Attack1。")]
    [SerializeField] private string animatorStatePath;
    [Tooltip("使用本招动画的根位移。角色的攻击根运动总开关也需开启。")]
    [SerializeField] private bool useRootMotion = true;

    [Header("近战命中")]
    [SerializeField, Min(1)] private int damage = 20;
    [Tooltip("命中判定的水平距离（米）。")]
    [SerializeField, Min(0.1f)] private float reach = 2f;
    [Tooltip("从角色正前方往左右各覆盖的角度。")]
    [SerializeField, Range(0f, 180f)] private float halfAngle = 65f;
    [Tooltip("剑刃第一次能够命中时的动画进度。")]
    [SerializeField, Range(0f, 1f)] private float hitStart = 0.15f;
    [SerializeField, Range(0f, 1f)] private float hitEnd = 0.3f;
    [Tooltip("命中窗口关闭后，需再播放多长比例的动画才允许用翻滚取消收招。")]
    [SerializeField, Range(0f, 1f)] private float dodgeCancelDelay = 0.12f;

    [Header("连招（进度 0 到 1）")]
    [Tooltip("接续的招式。留空表示这一招结束连段。")]
    [SerializeField] private AttackDefinition nextAttack;
    [Tooltip("从这个进度起接受下一次攻击输入。0 表示从起手即可缓存。")]
    [Range(0f, 1f)] [SerializeField] private float bufferOpen;
    [Tooltip("已经缓存输入时，到这个进度开始下一招。")]
    [Range(0f, 1f)] [SerializeField] private float comboTransition = 0.4f;
    [Tooltip("允许接招的最后输入进度，晚于此进度的按键会被忽略。")]
    [Range(0f, 1f)] [SerializeField] private float bufferClose = 0.6f;

    public string AnimatorStatePath => animatorStatePath;
    public bool UseRootMotion => useRootMotion;
    public int Damage => damage;
    public float Reach => reach;
    public float HalfAngle => halfAngle;
    public float HitStart => hitStart;
    public float HitEnd => hitEnd;
    public float DodgeCancelStart => Mathf.Clamp01(hitEnd + dodgeCancelDelay);
    public AttackDefinition NextAttack => nextAttack;
    public float ComboTransition => comboTransition;

    public bool CanBufferNext(float progress)
    {
        return nextAttack != null && progress >= bufferOpen && progress <= bufferClose;
    }

    public bool CrossesHitWindow(float previousProgress, float progress)
    {
        // 检查 (上一采样点, 当前采样点] 与命中区间是否重叠。跨过整个窗口也能判定一次。
        return progress > previousProgress && progress >= hitStart && previousProgress < hitEnd;
    }

    private void OnValidate()
    {
        hitEnd = Mathf.Clamp(hitEnd, hitStart, 1f);
        comboTransition = Mathf.Clamp01(comboTransition);
        bufferOpen = Mathf.Clamp(bufferOpen, 0f, comboTransition);
        bufferClose = Mathf.Clamp(bufferClose, comboTransition, 1f);
    }
}
