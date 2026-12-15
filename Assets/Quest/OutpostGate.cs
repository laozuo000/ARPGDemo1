using UnityEngine;

[DisallowMultipleComponent]
public sealed class OutpostGate : MonoBehaviour
{
    [SerializeField] private Transform gateLeaf;
    [SerializeField, Min(0.1f)] private float liftHeight = 4.1f;
    [SerializeField, Min(0.05f)] private float openingSeconds = 0.75f;
    private Vector3 closedPosition;
    private float openingProgress;
    public bool IsOpen { get; private set; }

    private void Awake()
    {
        if (gateLeaf == null) gateLeaf = transform.Find("GateLeaf");
        if (gateLeaf != null) closedPosition = gateLeaf.localPosition;
    }

    public bool CanReach(Vector3 position)
    {
        Vector3 local = transform.InverseTransformPoint(position);
        return Mathf.Abs(local.x) <= 2.65f && Mathf.Abs(local.y) < 2f &&
               local.z >= -2.8f && local.z <= 1.1f;
    }

    public bool HasPassed(Vector3 position)
    {
        Vector3 local = transform.InverseTransformPoint(position);
        return IsOpen && Mathf.Abs(local.x) <= 3.3f && Mathf.Abs(local.y) < 2.5f &&
               local.z >= 2f && local.z <= 8f;
    }

    public void Open(bool immediate = false)
    {
        if (gateLeaf == null)
        {
            Debug.LogError("驿站出口没有指定门扇。", this);
            return;
        }
        if (!IsOpen)
            foreach (Collider barrier in gateLeaf.GetComponentsInChildren<Collider>())
                barrier.enabled = false;
        IsOpen = true;
        if (immediate) SetLift(1f);
    }

    private void Update()
    {
        if (IsOpen && openingProgress < 1f)
            SetLift(Mathf.Min(1f, openingProgress + Time.deltaTime / openingSeconds));
    }

    private void SetLift(float progress)
    {
        openingProgress = progress;
        gateLeaf.localPosition = closedPosition + Vector3.up * (Mathf.SmoothStep(0f, 1f, progress) * liftHeight);
    }
}
