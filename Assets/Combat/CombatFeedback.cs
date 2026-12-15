using UnityEngine;

/// <summary>把出招与确认命中的战斗事件转成空间音效和接触火花。</summary>
[DisallowMultipleComponent]
public sealed class CombatFeedback : MonoBehaviour
{
    private const string Folder = "CombatFeedback/";
    private Combatant fighter;
    private CharacterMotor playerMotor;
    private CharacterController capsule;
    private AudioSource source;
    private AudioClip windup, swing, impact, finishingImpact, step;
    private ParticleSystem sparks;
    private Material sparkMaterial;
    private Vector3 previousPosition;
    private float distanceSinceStep;
    private bool leftFoot;

    private void Awake()
    {
        fighter = GetComponent<Combatant>();
        playerMotor = GetComponent<CharacterMotor>();
        capsule = GetComponent<CharacterController>();

        var audioAnchor = new GameObject("Combat Audio");
        audioAnchor.transform.SetParent(transform, false);
        audioAnchor.transform.localPosition = Vector3.up;
        source = audioAnchor.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0.75f;
        source.dopplerLevel = 0f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 4f;
        source.maxDistance = 22f;

        windup = Resources.Load<AudioClip>(Folder + "BladeReady");
        swing = Resources.Load<AudioClip>(Folder + "BladeSwing");
        impact = Resources.Load<AudioClip>(Folder + "ArmorImpact");
        finishingImpact = Resources.Load<AudioClip>(Folder + "FinishingImpact");
        step = Resources.Load<AudioClip>(Folder + "Bootstep");
        sparkMaterial = Resources.Load<Material>(Folder + "ImpactSparks");
    }

    private void OnEnable()
    {
        previousPosition = transform.position;
        if (fighter == null) return;
        EventCenter.Instance.AddEventListener(E_EventType.WindupStarted, PlayWindup, fighter);
        EventCenter.Instance.AddEventListener(E_EventType.SwingStarted, PlaySwing, fighter);
        EventCenter.Instance.AddEventListener<Combatant>(E_EventType.HitReceived, OnHit, fighter);
    }

    private void OnDisable()
    {
        distanceSinceStep = 0f;
        if (fighter is null) return;
        EventCenter.Instance.RemoveEventListener(E_EventType.WindupStarted, PlayWindup, fighter);
        EventCenter.Instance.RemoveEventListener(E_EventType.SwingStarted, PlaySwing, fighter);
        EventCenter.Instance.RemoveEventListener<Combatant>(E_EventType.HitReceived, OnHit, fighter);
    }

    private void PlayWindup() => Play(windup, 0.46f);
    private void PlaySwing() => Play(swing, 0.52f);

    private void Play(AudioClip clip, float volume)
    {
        if (clip != null) source.PlayOneShot(clip, volume);
    }

    private void LateUpdate()
    {
        if (playerMotor == null) return;
        Vector3 displacement = transform.position - previousPosition;
        previousPosition = transform.position;
        displacement.y = 0f;
        float distance = displacement.magnitude;
        float dt = Time.deltaTime;
        if (dt <= 0f || !fighter.IsAlive || !playerMotor.HasMoveIntent ||
            capsule == null || !capsule.isGrounded || distance > 12f * dt)
        {
            distanceSinceStep = 0f;
            return;
        }
        float stride = Mathf.Lerp(1.38f, 1.94f, Mathf.InverseLerp(4f, 7f, playerMotor.CurrentSpeed));
        distanceSinceStep += distance;
        if (distanceSinceStep < stride) return;
        distanceSinceStep %= stride;
        Play(step, leftFoot ? 0.19f : 0.23f);
        leftFoot = !leftFoot;
    }

    private void OnHit(Combatant attacker)
    {
        Play(fighter.IsAlive ? impact : finishingImpact, 0.83f);
        if (sparkMaterial == null) return;
        if (sparks == null) CreateSparks();

        Vector3 outward = Vector3.ProjectOnPlane(attacker.transform.position - transform.position, Vector3.up);
        outward = outward.sqrMagnitude > 0.0001f ? outward.normalized : -transform.forward;
        Vector3 tangent = Vector3.Cross(Vector3.up, outward);
        Vector3 contact = transform.position + Vector3.up * 1.12f + outward * 0.34f;
        int count = fighter.IsAlive ? 11 : 17;
        for (int i = 0; i < count; i++)
        {
            float angle = i * 2.4f + (Time.frameCount % 96) * 0.31f;
            Vector3 fan = tangent * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle);
            var particle = new ParticleSystem.EmitParams
            {
                position = contact,
                velocity = outward * 0.9f + Vector3.up * 0.8f + fan * (1.4f + (i % 4) * 0.48f),
                startLifetime = 0.12f + (i % 5) * 0.032f,
                startSize = 0.04f + (i % 3) * 0.016f,
                startColor = i % 3 == 0 ? new Color32(255, 244, 195, 255) : new Color32(255, 132, 47, 255)
            };
            sparks.Emit(particle, 1);
        }
    }

    private void CreateSparks()
    {
        var host = new GameObject("Armor Sparks");
        host.transform.SetParent(transform, false);
        sparks = host.AddComponent<ParticleSystem>();
        sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = sparks.main;
        main.playOnAwake = false;
        main.loop = true;
        main.maxParticles = 64;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 0.65f;
        var emission = sparks.emission;
        emission.enabled = false;
        var shape = sparks.shape;
        shape.enabled = false;
        var size = sparks.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
        var meshRenderer = host.GetComponent<ParticleSystemRenderer>();
        meshRenderer.sharedMaterial = sparkMaterial;
        meshRenderer.renderMode = ParticleSystemRenderMode.Stretch;
        meshRenderer.velocityScale = 0.07f;
        meshRenderer.lengthScale = 1.7f;
        sparks.Play();
    }
}
