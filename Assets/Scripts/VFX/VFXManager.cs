using System.Collections.Generic;
using UnityEngine;

public class VFXManager : MonoBehaviour
{
    private sealed class PooledInstance
    {
        public ParticleSystem system;
        public ParticleSystem.MinMaxGradient defaultStartColor;
        public float duration;
    }

    private sealed class PooledEffect
    {
        public GameObject prefab;
        public readonly Queue<PooledInstance> available = new Queue<PooledInstance>();
    }

    private struct ActiveEffect
    {
        public PooledEffect pool;
        public PooledInstance instance;
        public float returnTime;
    }

    public static VFXManager Instance { get; private set; }

    [Header("VFX Prefabs")]
    [SerializeField] private GameObject vfxPressurePlateActivate;
    [SerializeField] private GameObject vfxDoorOpen;
    [SerializeField] private GameObject vfxCloneSpawn;
    [SerializeField] private GameObject vfxBoxPush;
    [SerializeField] private GameObject vfxLevelComplete;

    [SerializeField] private Transform pooledRoot;

    private readonly Dictionary<GameObject, PooledEffect> pools = new Dictionary<GameObject, PooledEffect>();
    private readonly List<ActiveEffect> activeEffects = new List<ActiveEffect>(16);

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (pooledRoot == null)
        {
            pooledRoot = transform;
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Update()
    {
        // Return finished effects without per-play coroutines or WaitForSeconds allocations.
        float now = Time.time;
        for (int i = activeEffects.Count - 1; i >= 0; i--)
        {
            ActiveEffect effect = activeEffects[i];
            if (now < effect.returnTime)
            {
                continue;
            }

            int last = activeEffects.Count - 1;
            activeEffects[i] = activeEffects[last];
            activeEffects.RemoveAt(last);
            ReturnToPool(effect);
        }
    }

    public void PlayPressurePlateActivate(Vector3 position)
    {
        PlayEffect(vfxPressurePlateActivate, position, Quaternion.identity, null);
    }

    /// <summary>Plays the plate flash tinted with the plate's mechanic colour.</summary>
    public void PlayPressurePlateActivate(Vector3 position, Color tint)
    {
        PlayEffect(vfxPressurePlateActivate, position, Quaternion.identity, tint);
    }

    /// <summary>Teleport arrival: the pooled spawn ring tinted with the teleporter violet.</summary>
    public void PlayTeleport(Vector3 position)
    {
        PlayEffect(vfxCloneSpawn, position, Quaternion.identity, TeleporterPad.Violet);
    }

    public void PlayDoorOpen(Vector3 position)
    {
        PlayEffect(vfxDoorOpen, position, Quaternion.identity, null);
    }

    /// <summary>Plays the door effect tinted with the door's mechanic colour.</summary>
    public void PlayDoorOpen(Vector3 position, Color tint)
    {
        PlayEffect(vfxDoorOpen, position, Quaternion.identity, tint);
    }

    /// <summary>Plays the door effect aligned with the door panel and tinted with its mechanic colour.</summary>
    public void PlayDoorOpen(Vector3 position, Quaternion rotation, Color tint)
    {
        PlayEffect(vfxDoorOpen, position, rotation, tint);
    }

    public void PlayCloneSpawn(Vector3 position)
    {
        PlayEffect(vfxCloneSpawn, position, Quaternion.identity, null);
    }

    /// <summary>Plays the spawn ring tinted with the clone's own colour.</summary>
    public void PlayCloneSpawn(Vector3 position, Color tint)
    {
        PlayEffect(vfxCloneSpawn, position, Quaternion.identity, tint);
    }

    public void PlayBoxPush(Vector3 position)
    {
        PlayBoxPush(position, Vector3.forward);
    }

    public void PlayBoxPush(Vector3 position, Vector3 pushDirection)
    {
        Quaternion rotation = pushDirection.sqrMagnitude > 0.001f
            ? Quaternion.LookRotation(pushDirection.normalized, Vector3.up)
            : Quaternion.identity;
        PlayEffect(vfxBoxPush, position, rotation, null);
    }

    /// <summary>
    /// Dust puff for a collapsing floor tile at its cell centre. Reuses the pooled box-push dust ring
    /// (16 particles, Mat_VFXParticles), laid flat on the cell and tinted neutral grey.
    /// </summary>
    public void PlayTileCollapse(Vector3 cellPosition, Color tint)
    {
        // The box-push ring sits 0.44 below its origin (a box centre); lift it so the ring lands on the floor.
        PlayEffect(vfxBoxPush, cellPosition + new Vector3(0f, 0.44f, 0f), Quaternion.identity, tint);
    }

    public void PlayLevelComplete(Vector3 position)
    {
        PlayEffect(vfxLevelComplete, position, Quaternion.identity, null);
    }

    private void PlayEffect(GameObject prefab, Vector3 position, Quaternion rotation, Color? tint)
    {
        if (prefab == null)
        {
            return;
        }

        PooledEffect pool = GetOrCreatePool(prefab);
        PooledInstance instance = GetOrCreateInstance(pool);
        if (instance == null)
        {
            return;
        }

        ParticleSystem particleSystem = instance.system;
        GameObject effectObject = particleSystem.gameObject;
        effectObject.transform.SetPositionAndRotation(position, rotation);
        effectObject.transform.SetParent(pooledRoot, true);
        effectObject.SetActive(true);

        ParticleSystem.MainModule main = particleSystem.main;
        if (tint.HasValue)
        {
            Color color = tint.Value;
            color.a = 1f;
            main.startColor = color;
        }
        else
        {
            main.startColor = instance.defaultStartColor;
        }

        particleSystem.Clear(true);
        particleSystem.Play(true);

        activeEffects.Add(new ActiveEffect
        {
            pool = pool,
            instance = instance,
            returnTime = Time.time + instance.duration
        });
    }

    private PooledInstance GetOrCreateInstance(PooledEffect pool)
    {
        while (pool.available.Count > 0)
        {
            PooledInstance pooled = pool.available.Dequeue();
            if (pooled != null && pooled.system != null)
            {
                return pooled;
            }
        }

        GameObject instanceObject = Instantiate(pool.prefab, pooledRoot);
        instanceObject.name = pool.prefab.name;
        instanceObject.SetActive(false);

        ParticleSystem particleSystem = instanceObject.GetComponent<ParticleSystem>();
        if (particleSystem == null)
        {
            particleSystem = instanceObject.GetComponentInChildren<ParticleSystem>(true);
        }

        if (particleSystem == null)
        {
            return null;
        }

        return new PooledInstance
        {
            system = particleSystem,
            defaultStartColor = particleSystem.main.startColor,
            duration = GetEffectDuration(instanceObject)
        };
    }

    private PooledEffect GetOrCreatePool(GameObject prefab)
    {
        if (!pools.TryGetValue(prefab, out PooledEffect pool))
        {
            pool = new PooledEffect { prefab = prefab };
            pools.Add(prefab, pool);
        }

        return pool;
    }

    private void ReturnToPool(ActiveEffect effect)
    {
        ParticleSystem particleSystem = effect.instance.system;
        if (particleSystem == null)
        {
            return;
        }

        particleSystem.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        GameObject effectObject = particleSystem.gameObject;
        effectObject.SetActive(false);
        effectObject.transform.SetParent(pooledRoot, false);
        effect.pool.available.Enqueue(effect.instance);
    }

    private float GetEffectDuration(GameObject effectObject)
    {
        float maxDuration = 0f;
        ParticleSystem[] particleSystems = effectObject.GetComponentsInChildren<ParticleSystem>(true);
        for (int i = 0; i < particleSystems.Length; i++)
        {
            ParticleSystem.MainModule main = particleSystems[i].main;
            float lifetime = GetCurveMax(main.startLifetime);
            maxDuration = Mathf.Max(maxDuration, main.duration + lifetime);
        }

        return maxDuration + 0.1f;
    }

    private static float GetCurveMax(ParticleSystem.MinMaxCurve curve)
    {
        return curve.mode switch
        {
            ParticleSystemCurveMode.Constant => curve.constant,
            ParticleSystemCurveMode.TwoConstants => curve.constantMax,
            ParticleSystemCurveMode.Curve => GetAnimationCurveMax(curve.curveMax, curve.constant),
            ParticleSystemCurveMode.TwoCurves => GetAnimationCurveMax(curve.curveMax, curve.constantMax),
            _ => curve.constantMax,
        };
    }

    private static float GetAnimationCurveMax(AnimationCurve curve, float fallback)
    {
        if (curve == null || curve.length == 0)
        {
            return fallback;
        }

        float maxValue = curve.keys[0].value;
        for (int i = 1; i < curve.length; i++)
        {
            maxValue = Mathf.Max(maxValue, curve.keys[i].value);
        }

        return maxValue;
    }
}
