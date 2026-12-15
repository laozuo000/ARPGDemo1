using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerInputReader : MonoBehaviour
{
    [SerializeField] private InputActionReference moveAction;
    [SerializeField] private InputActionReference sprintAction;
    [SerializeField] private InputActionReference LookAction;

    [Header("Look sensitivity")]
    [Tooltip("Degrees of camera rotation per pixel of pointer movement.")]
    [SerializeField, Min(0f)] private float mouseDegreesPerPixel = 0.1f;
    [SerializeField] private bool isLockCursorStart = true;

    public Vector2 MoveInput { get; private set; }
    public bool SprintHeld { get; private set; }
    public bool AttackPressed { get; private set; }
    public bool DodgePressed { get; private set; }
    public Vector2 LookDeltaDegrees { get; private set; }
    public bool LockOnPressed { get; private set; }

    private InputAction lockOnAction;
    private InputAction dodgeAction;
    private InputAction attackAction;
    private InputAction openBagAction;
    private InputAction interactAction;
    private bool cursorLocked;
    private CursorLockMode previousCursorMode;
    private bool previousCursorVisible;

    public bool UiOwnsInput => UIManager.Current != null && UIManager.Current.BlocksGameplay;
    public bool TradePressed => !UiOwnsInput && Keyboard.current?.fKey.wasPressedThisFrame == true;
    public bool InventoryOwnsInput => OwnsInput(UIScreen.Inventory);
    public bool DialogueOwnsInput => OwnsInput(UIScreen.Dialogue);
    public bool InventoryTogglePressed => !OwnsInput(UIScreen.Completion) && !OwnsInput(UIScreen.Defeat)
        && openBagAction?.WasPressedThisFrame() == true;
    public bool InteractPressed => interactAction?.WasPressedThisFrame() == true;
    public bool DialogueAdvancePressed => UIManager.Current != null && UIManager.Current.IsOpen(UIScreen.Dialogue)
        && Mouse.current?.leftButton.wasPressedThisFrame == true;

    private static bool OwnsInput(UIScreen screen) => UIManager.Current != null && UIManager.Current.OwnsInput(screen);

    private void OnEnable()
    {
        lockOnAction = LookAction?.action?.actionMap?.FindAction("LockOn");
        dodgeAction = moveAction?.action?.actionMap?.FindAction("Dodge");
        attackAction = moveAction?.action?.actionMap?.FindAction("Attack");
        openBagAction = moveAction?.action?.actionMap?.FindAction("OpenBag");
        interactAction = moveAction?.action?.actionMap?.FindAction("Interact");
        moveAction?.action?.Enable();
        sprintAction?.action?.Enable();
        LookAction?.action?.Enable();
        lockOnAction?.Enable();
        dodgeAction?.Enable();
        attackAction?.Enable();
        openBagAction?.Enable();
        interactAction?.Enable();

        if (Application.isPlaying && isLockCursorStart &&
            (UIManager.Current == null || UIManager.Current.ActiveScreen == UIScreen.None))
        {
            SetCursorLocked(true);
        }
    }
    private void OnDisable()
    {
        moveAction?.action?.Disable();
        sprintAction?.action?.Disable();
        LookAction?.action?.Disable();
        lockOnAction?.Disable();
        dodgeAction?.Disable();
        attackAction?.Disable();
        openBagAction?.Disable();
        interactAction?.Disable();

        ClearGameplayInput();
        SetCursorLocked(false);
    }

    public void Poll()
    {
        if (UiOwnsInput) return;
        if (Keyboard.current?.escapeKey.wasPressedThisFrame == true &&
            UIManager.Instance.TryOpen(UIScreen.Settings, this))
            return;

        MoveInput = ReadVector2(moveAction);
        if (MoveInput.sqrMagnitude > 1f)
            MoveInput = MoveInput.normalized;

        SprintHeld = IsPressed(sprintAction);
        DodgePressed = dodgeAction != null && dodgeAction.WasPressedThisFrame();
        AttackPressed = attackAction != null && attackAction.WasPressedThisFrame();

        bool acceptsLook = cursorLocked && Cursor.lockState == CursorLockMode.Locked;
        LookDeltaDegrees = acceptsLook ? ReadVector2(LookAction) * mouseDegreesPerPixel : Vector2.zero;
        LockOnPressed = acceptsLook && lockOnAction != null && lockOnAction.WasPressedThisFrame();
    }

    public void RestoreGameplayCursor()
    {
        SetCursorLocked(isLockCursorStart);
    }

    internal void BeginUIInput()
    {
        ClearGameplayInput();
        // 编辑器可能先响应 Esc 并释放鼠标，关闭设置时需要恢复玩家原来的操作状态。
        previousCursorMode = cursorLocked ? CursorLockMode.Locked : Cursor.lockState;
        previousCursorVisible = !cursorLocked && Cursor.visible;
        SetCursorLocked(false);
    }

    internal void EndUIInput()
    {
        ClearGameplayInput();
        if (!isActiveAndEnabled || (TryGetComponent(out Combatant fighter) && !fighter.IsAlive))
        {
            SetCursorLocked(false);
            return;
        }
        cursorLocked = previousCursorMode == CursorLockMode.Locked;
        Cursor.lockState = previousCursorMode;
        Cursor.visible = previousCursorVisible;
    }

    private void ClearGameplayInput()
    {
        MoveInput = Vector2.zero;
        SprintHeld = false;
        DodgePressed = false;
        AttackPressed = false;
        LookDeltaDegrees = Vector2.zero;
        LockOnPressed = false;
    }

    private void SetCursorLocked(bool locked)
    {
        cursorLocked = locked;
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    private static Vector2 ReadVector2(InputActionReference reference)
    {
        if (reference == null || reference.action == null)
            return Vector2.zero;

        return reference.action.ReadValue<Vector2>();
    }

    private static bool IsPressed(InputActionReference reference)
    {
        if (reference == null || reference.action == null)
            return false;

        return reference.action.IsPressed();
    }

}
