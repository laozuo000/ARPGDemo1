using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class CharacterMotor : MonoBehaviour
{
    [SerializeField, Min(0f)] private float gravity = 20f;
    [SerializeField, Min(0f)] private float rotationSpeed = 720f;
    [SerializeField, Min(0.1f)] private float acceleration = 16f;
    [SerializeField, Min(0.1f)] private float braking = 19f;

    private CharacterController characterController;
    private float verticalVelocity;
    private Vector3 requestedDirection;
    private float requestedSpeed;
    private Vector3 requestedFacing;
    private bool actionOwnsMotion;
    private Vector3 actionDisplacement;
    private Quaternion actionRotation = Quaternion.identity;

    public bool IsGrounded => characterController.isGrounded;
    public float CurrentSpeed { get; private set; }
    public bool HasMoveIntent { get; private set; }
    public Vector3 TravelDirection { get; private set; }

    private void Awake()
    {
        characterController = GetComponent<CharacterController>();
    }

    public void RequestMove(Vector3 worldDirection, float speed, bool faceDirection)
    {
        RequestMove(worldDirection, speed, faceDirection ? worldDirection : Vector3.zero);
    }

    public void RequestMove(Vector3 worldDirection, float speed, Vector3 worldFacing)
    {
        requestedDirection = Vector3.ProjectOnPlane(worldDirection, Vector3.up).normalized;
        requestedFacing = Vector3.ProjectOnPlane(worldFacing, Vector3.up).normalized;
        requestedSpeed = Mathf.Max(0f, speed);
    }

    public void Tick(float deltaTime)
    {
        if (characterController.isGrounded && verticalVelocity < 0f)
            verticalVelocity = -2f;

        verticalVelocity -= gravity * deltaTime;

        if (actionOwnsMotion)
            return;

        HasMoveIntent = requestedSpeed > 0f && requestedDirection.sqrMagnitude > 0f;
        if (HasMoveIntent)
            TravelDirection = requestedDirection;

        if (requestedFacing.sqrMagnitude > 0f)
        {
            Quaternion facing = Quaternion.LookRotation(requestedFacing, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, facing, rotationSpeed * deltaTime);
        }

        float targetSpeed = HasMoveIntent ? requestedSpeed : 0f;
        float rate = targetSpeed > CurrentSpeed ? acceleration : braking;
        CurrentSpeed = Mathf.MoveTowards(CurrentSpeed, targetSpeed, rate * deltaTime);
        Vector3 velocity = TravelDirection * CurrentSpeed + Vector3.up * verticalVelocity;
        characterController.Move(velocity * deltaTime);
        ClearMoveRequest();
    }

    private void ClearMoveRequest()
    {
        requestedDirection = Vector3.zero;
        requestedFacing = Vector3.zero;
        requestedSpeed = 0f;
    }

    public void BeginActionMotion()
    {
        actionOwnsMotion = true;
        HasMoveIntent = false;
        CurrentSpeed = 0f;
        ClearMoveRequest();
    }

    // 子模型的 OnAnimatorMove 在 Update 与 LateUpdate 之间交付这一帧的世界空间增量。
    public void ApplyActionRootMotion(Vector3 displacement, Quaternion rotation)
    {
        if (!actionOwnsMotion)
            return;

        actionDisplacement += displacement;
        actionRotation *= rotation;
    }

    public void FinishActionFrame(float deltaTime)
    {
        if (!actionOwnsMotion)
            return;

        // 地面动作的高度由重力、台阶和碰撞决定。根位移与重力合并，只移动胶囊一次。
        actionDisplacement.y = verticalVelocity * deltaTime;
        characterController.Move(actionDisplacement);
        transform.rotation *= actionRotation;
        actionDisplacement = Vector3.zero;
        actionRotation = Quaternion.identity;
    }

    public void EndActionMotion()
    {
        actionOwnsMotion = false;
        actionDisplacement = Vector3.zero;
        actionRotation = Quaternion.identity;
    }

    public void ResetMotion()
    {
        EndActionMotion();
        ClearMoveRequest();
        verticalVelocity = 0f;
        CurrentSpeed = 0f;
        TravelDirection = Vector3.zero;
        HasMoveIntent = false;
    }
}
