using PaintIn3D;
using UnityEngine;
using ZonaShow.Player;
using ZsCharacterController;

namespace ZonaShow.Weapons
{
    /// <summary>
    /// Bouncing cookable sphere grenade (I03 / alias E03) that explodes with the PaintBall
    /// paint-splatter VFX (PaintIn3D + burst droplets) and deals area damage.
    /// Used by both the player (Threat Level 3) and enemies responding to Threat Level 3.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ZsPaintGrenade : MonoBehaviour
    {
        [Header("Explosion")]
        [Min(0.5f)] [SerializeField] private float explosionRadius = 5.0f;
        [Min(0f)] [SerializeField] private float enemyDamage = 100f;
        [Min(0f)] [SerializeField] private float playerDamage = 50f;
        [Min(0f)] [SerializeField] private float defaultFuseDuration = 3.0f;
        [SerializeField] private Color paintColor = new(1f, 0.92f, 0.1f, 1f);
        [SerializeField] private StatID healthStatID;

        [Header("PaintIn3D")]
        [SerializeField] private CwPaintDecal paintDecal;
        [SerializeField] private CwHitCollisions hitCollisions;
        [SerializeField] private LayerMask paintSurfaceLayers = ~((1 << 2) | (1 << 5) | (1 << 15) | (1 << 20) | (1 << 23) | (1 << 30));

        private Rigidbody rb;
        private Renderer sphereRenderer;
        private Material runtimeMat;
        private GameObject owner;
        private float remainingFuse;
        private bool armed;
        private bool exploded;

        public float DefaultFuseDuration => defaultFuseDuration;

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            sphereRenderer = GetComponentInChildren<Renderer>();

            if (paintDecal == null) paintDecal = GetComponent<CwPaintDecal>();
            if (hitCollisions == null) hitCollisions = GetComponent<CwHitCollisions>();
            if (hitCollisions != null) hitCollisions.enabled = false;
        }

        private void OnDestroy()
        {
            if (runtimeMat != null)
            {
                Destroy(runtimeMat);
            }
        }

        /// <summary>Arms the grenade with a remaining fuse time (supports cooking) and launches it.</summary>
        public void ArmAndThrow(Vector3 initialVelocity, float fuseRemaining, GameObject throwOwner)
        {
            owner = throwOwner;
            remainingFuse = Mathf.Max(0.01f, fuseRemaining);
            armed = true;
            exploded = false;

            if (rb != null)
            {
                rb.isKinematic = false;
                rb.useGravity = true;
                rb.linearVelocity = initialVelocity;
                rb.angularVelocity = Random.insideUnitSphere * 8f;
            }

            if (sphereRenderer != null && runtimeMat == null)
            {
                runtimeMat = new Material(sphereRenderer.sharedMaterial);
                sphereRenderer.sharedMaterial = runtimeMat;
            }
        }

        private void Update()
        {
            if (!armed || exploded)
            {
                return;
            }

            remainingFuse -= Time.deltaTime;

            // Pulse brightness faster as detonation approaches.
            if (runtimeMat != null)
            {
                var urgency = 1f - Mathf.Clamp01(remainingFuse / Mathf.Max(0.1f, defaultFuseDuration));
                var freq = Mathf.Lerp(5f, 24f, urgency);
                var pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * freq);
                var col = Color.Lerp(paintColor, Color.white, pulse * 0.75f);
                if (runtimeMat.HasProperty("_BaseColor")) runtimeMat.SetColor("_BaseColor", col);
                if (runtimeMat.HasProperty("_Color")) runtimeMat.SetColor("_Color", col);
            }

            if (remainingFuse <= 0f)
            {
                Explode();
            }
        }

        public void Explode()
        {
            if (exploded)
            {
                return;
            }

            exploded = true;
            var center = transform.position;

            ApplyPaintIn3DSplatter(center);
            SpawnPaintExplosionVfx(center, paintColor, explosionRadius);
            ApplyAreaDamage(center);

            Destroy(gameObject);
        }

        private void ApplyPaintIn3DSplatter(Vector3 center)
        {
            if (paintDecal == null || hitCollisions == null)
            {
                return;
            }

            paintDecal.enabled = true;
            var root = hitCollisions.Root != null ? hitCollisions.Root : gameObject;

            // Cast 14 radial rays (6 cardinal + 8 diagonal) so nearby floor and walls get splattered with PaintBall decals.
            Vector3[] dirs =
            {
                Vector3.down, Vector3.up, Vector3.forward, Vector3.back, Vector3.left, Vector3.right,
                new Vector3(1, -1, 1).normalized, new Vector3(-1, -1, 1).normalized,
                new Vector3(1, -1, -1).normalized, new Vector3(-1, -1, -1).normalized,
                new Vector3(1, 0.35f, 1).normalized, new Vector3(-1, 0.35f, 1).normalized,
                new Vector3(1, 0.35f, -1).normalized, new Vector3(-1, 0.35f, -1).normalized
            };

            for (var i = 0; i < dirs.Length; i++)
            {
                if (Physics.Raycast(center, dirs[i], out var hit, explosionRadius, paintSurfaceLayers, QueryTriggerInteraction.Ignore))
                {
                    var pos = hit.point + hit.normal * hitCollisions.Offset;
                    var up = Mathf.Abs(Vector3.Dot(hit.normal, Vector3.up)) > 0.99f ? Vector3.forward : Vector3.up;
                    var rot = Quaternion.LookRotation(-hit.normal, up);
                    hitCollisions.HitCache.InvokePoint(root, hitCollisions.Preview, hitCollisions.Priority, 1.0f, pos, rot);
                }
            }
        }

        private void ApplyAreaDamage(Vector3 center)
        {
            var hits = Physics.OverlapSphere(center, explosionRadius, ~0, QueryTriggerInteraction.Ignore);
            var damagedRoots = new System.Collections.Generic.HashSet<Transform>();

            for (var i = 0; i < hits.Length; i++)
            {
                var col = hits[i];
                if (col == null)
                {
                    continue;
                }

                // Player damage (respects 5s spawn protection & invulnerability shield).
                var playerCombat = col.GetComponentInParent<ZsPlayerCombatStatus>();
                if (playerCombat != null && damagedRoots.Add(playerCombat.transform))
                {
                    var dir = (playerCombat.transform.position - center).normalized;
                    playerCombat.ApplyExternalDamage(playerDamage, dir, owner != null ? owner : gameObject, 3.5f, 1.0f);
                    continue;
                }

                // Enemy damage via MDamageable.
                var damageable = col.GetComponentInParent<MDamageable>();
                if (damageable != null)
                {
                    var rootDmg = damageable.Root != null ? damageable.Root : damageable;
                    var rootTr = rootDmg.stats != null ? rootDmg.stats.transform : rootDmg.transform;
                    if (!damagedRoots.Add(rootTr))
                    {
                        continue;
                    }

                    var targetStat = healthStatID;
                    if (targetStat == null && rootDmg.stats != null)
                    {
                        targetStat = rootDmg.stats.Stat_Get("Health")?.ID;
                    }

                    if (targetStat != null)
                    {
                        var mod = new StatModifier
                        {
                            ID = targetStat,
                            modify = StatOption.SubstractValue,
                            MinValue = new ZsCharacterController.Scriptables.FloatReference(enemyDamage),
                            MaxValue = new ZsCharacterController.Scriptables.FloatReference(enemyDamage),
                            enable = new ZsCharacterController.Scriptables.BoolReference(true)
                        };
                        var dir = (rootTr.position - center).normalized;
                        rootDmg.ReceiveDamage(dir, center, owner != null ? owner : gameObject, mod, false, null, true, null, false);
                    }
                }
            }
        }

        public static void SpawnPaintExplosionVfx(Vector3 position, Color color, float radius)
        {
            var vfxGo = new GameObject("PaintBall Grenade Explosion VFX");
            vfxGo.transform.position = position;
            var fx = vfxGo.AddComponent<ZsPaintExplosionVfx>();
            fx.Play(color, radius);
        }
    }

    /// <summary>Procedural PaintBall splatter burst VFX (expanding core + flying paint droplets + flash light).</summary>
    public sealed class ZsPaintExplosionVfx : MonoBehaviour
    {
        private Light flashLight;
        private Transform coreTransform;
        private Transform[] droplets;
        private Vector3[] dropletVelocities;
        private Material sharedMat;
        private Color baseColor;
        private float maxRadius;
        private float elapsed;
        private const float Duration = 0.65f;

        public void Play(Color color, float effectRadius)
        {
            baseColor = color;
            maxRadius = Mathf.Clamp(effectRadius * 0.55f, 1.5f, 4.5f);

            flashLight = gameObject.AddComponent<Light>();
            flashLight.type = LightType.Point;
            flashLight.color = color;
            flashLight.range = Mathf.Max(8f, effectRadius * 2f);
            flashLight.intensity = 12f;

            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            if (shader != null)
            {
                sharedMat = new Material(shader);
                if (sharedMat.HasProperty("_BaseColor")) sharedMat.SetColor("_BaseColor", color);
                if (sharedMat.HasProperty("_Color")) sharedMat.SetColor("_Color", color);
            }

            var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(core.GetComponent<Collider>());
            core.transform.SetParent(transform, false);
            core.transform.localScale = Vector3.one * 0.35f;
            var coreRend = core.GetComponent<MeshRenderer>();
            if (sharedMat != null) coreRend.sharedMaterial = sharedMat;
            coreRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            coreTransform = core.transform;

            const int count = 12;
            droplets = new Transform[count];
            dropletVelocities = new Vector3[count];
            for (var i = 0; i < count; i++)
            {
                var d = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(d.GetComponent<Collider>());
                d.transform.SetParent(transform, false);
                d.transform.localScale = Vector3.one * Random.Range(0.14f, 0.28f);
                var rend = d.GetComponent<MeshRenderer>();
                if (sharedMat != null) rend.sharedMaterial = sharedMat;
                rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                var dir = Random.onUnitSphere;
                dir.y = Mathf.Abs(dir.y) + 0.35f;
                droplets[i] = d.transform;
                dropletVelocities[i] = dir.normalized * Random.Range(5f, 11f);
            }
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            var t = Mathf.Clamp01(elapsed / Duration);
            var easeOut = 1f - (1f - t) * (1f - t);

            if (coreTransform != null)
            {
                var scale = Mathf.Lerp(0.35f, maxRadius, easeOut) * (1f - t * 0.65f);
                coreTransform.localScale = Vector3.one * Mathf.Max(0.01f, scale);
            }

            if (droplets != null)
            {
                for (var i = 0; i < droplets.Length; i++)
                {
                    if (droplets[i] == null) continue;
                    dropletVelocities[i] += Physics.gravity * Time.deltaTime;
                    droplets[i].position += dropletVelocities[i] * Time.deltaTime;
                    droplets[i].localScale = Vector3.one * Mathf.Lerp(0.24f, 0.02f, t);
                }
            }

            if (flashLight != null)
            {
                flashLight.intensity = Mathf.Lerp(12f, 0f, t);
            }

            if (t >= 1f)
            {
                if (sharedMat != null) Destroy(sharedMat);
                Destroy(gameObject);
            }
        }
    }
}
