using System.Collections;
using UnityEngine;
using ZsCharacterController;
using ZsCharacterController.Controller;

namespace ZonaShow.Player
{
    /// <summary>
    /// Manages player combat health (default 100), adjustable knockback on enemy contact,
    /// a temporary invulnerability shield with a procedural visual bubble, and chat health hacks.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ZsPlayerCombatStatus : MonoBehaviour
    {
        [Header("Health")]
        [Min(1f)] [SerializeField] private float baseMaxHealth = 100f;
        [SerializeField] private StatID healthStatID;

        [Header("Spawn Protection")]
        [Tooltip("Duration in seconds of full health and detection invincibility at game start.")]
        [Min(0f)] [SerializeField] private float spawnInvincibilityDuration = 5f;

        [Header("Knockback")]
        [Min(0.05f)] [SerializeField] private float knockbackDuration = 0.28f;
        [SerializeField] private LayerMask knockbackObstructionLayers = ~((1 << 2) | (1 << 5) | (1 << 15) | (1 << 20) | (1 << 23) | (1 << 30));

        [Header("Shield Visual")]
        [SerializeField] private Color shieldColor = new(0.25f, 0.85f, 1f, 0.38f);
        [SerializeField] private Vector3 shieldLocalOffset = new(0f, 1.0f, 0f);
        [Min(0.5f)] [SerializeField] private float shieldVisualScale = 1.65f;

        private const string HealthStatName = "Health";

        private Stats stats;
        private MDamageable damageable;
        private MAnimal animal;
        private Rigidbody rb;
        private Stat healthStat;

        private float shieldEndTime;
        private float shieldDurationTotal;
        private float detectionImmuneEndTime;
        private float maskMaxHealthBonus;
        private float maskIncomingDamageMultiplier = 1f;
        private Coroutine knockbackCoroutine;

        private GameObject shieldVisualGo;
        private Material shieldMaterial;

        public float CurrentHealth => GetHealthStat()?.Value ?? baseMaxHealth;
        public float MaxHealth => GetHealthStat()?.MaxValue ?? baseMaxHealth;
        public float HealthNormalized => MaxHealth > 0f ? Mathf.Clamp01(CurrentHealth / MaxHealth) : 0f;
        public bool IsDead => GetHealthStat()?.IsEmpty ?? false;
        public bool IsShieldActive => Time.time < shieldEndTime;
        public bool IsDetectionImmune => Time.time < detectionImmuneEndTime;
        public float SpawnProtectionRemaining => Mathf.Max(0f, detectionImmuneEndTime - Time.time);
        public float ShieldRemainingNormalized => shieldDurationTotal > 0f
            ? Mathf.Clamp01((shieldEndTime - Time.time) / shieldDurationTotal)
            : 0f;

        private void Awake()
        {
            stats = GetComponent<Stats>();
            damageable = GetComponent<MDamageable>();
            animal = GetComponent<MAnimal>();
            rb = GetComponent<Rigidbody>();
            EnsureHealthInitialized();
        }

        private void Start()
        {
            if (spawnInvincibilityDuration > 0f)
            {
                ActivateSpawnProtection(spawnInvincibilityDuration);
            }
        }

        /// <summary>Grants full health and enemy-detection invincibility for the given duration.</summary>
        public void ActivateSpawnProtection(float duration)
        {
            if (duration <= 0f)
            {
                return;
            }

            detectionImmuneEndTime = Mathf.Max(detectionImmuneEndTime, Time.time + duration);
            ActivateShield(duration);
        }

        /// <summary>Applies ranged or explosive damage to the player while respecting shield/invincibility.</summary>
        public bool ApplyExternalDamage(
            float damage,
            Vector3 hitDirection,
            GameObject attacker,
            float knockbackDistance = 0f,
            float shieldDuration = 0.4f)
        {
            return ApplyContactHit(damage, hitDirection, knockbackDistance, shieldDuration, attacker);
        }

        private void Update()
        {
            UpdateShieldStateAndVisual();
        }

        private void OnDestroy()
        {
            if (shieldMaterial != null)
            {
                Destroy(shieldMaterial);
            }
        }

        private Stat GetHealthStat()
        {
            if (healthStat == null && stats != null)
            {
                healthStat = stats.Stat_Get(HealthStatName);
            }

            return healthStat;
        }

        private void EnsureHealthInitialized()
        {
            var stat = GetHealthStat();
            if (stat == null)
            {
                return;
            }

            if (healthStatID == null)
            {
                healthStatID = stat.ID;
            }

            if (stat.MaxValue <= 0f)
            {
                stat.MaxValue = baseMaxHealth;
            }
        }

        /// <summary>
        /// Applies contact damage from an enemy, launches the player back by knockbackDistance meters,
        /// and activates an invulnerability shield with visual feedback.
        /// </summary>
        public bool ApplyContactHit(
            float damage,
            Vector3 knockbackDirection,
            float knockbackDistance,
            float shieldDuration,
            GameObject attacker)
        {
            if (IsDead || IsShieldActive)
            {
                return false;
            }

            var stat = GetHealthStat();
            if (stat == null)
            {
                return false;
            }

            var flatDir = Vector3.ProjectOnPlane(knockbackDirection, Vector3.up);
            if (flatDir.sqrMagnitude < 0.0001f)
            {
                flatDir = -transform.forward;
            }
            flatDir.Normalize();

            var effectiveDamage = Mathf.Max(0f, damage * maskIncomingDamageMultiplier);

            // Apply damage via MDamageable when available so Malbers hit reactions & events fire cleanly.
            var targetStatID = healthStatID != null ? healthStatID : stat.ID;
            if (damageable != null && damageable.enabled && targetStatID != null)
            {
                var mod = new StatModifier
                {
                    ID = targetStatID,
                    modify = StatOption.SubstractValue,
                    MinValue = new ZsCharacterController.Scriptables.FloatReference(effectiveDamage),
                    MaxValue = new ZsCharacterController.Scriptables.FloatReference(effectiveDamage),
                    enable = new ZsCharacterController.Scriptables.BoolReference(true)
                };
                damageable.ReceiveDamage(flatDir, transform.position + Vector3.up, attacker, mod, false, null, false, null, false);
            }
            else
            {
                stat.Modify(-Mathf.Abs(effectiveDamage));
            }

            if (knockbackDistance > 0.01f)
            {
                StartKnockback(flatDir, knockbackDistance);
            }

            if (!IsDead && shieldDuration > 0f)
            {
                ActivateShield(shieldDuration);
            }

            return true;
        }

        /// <summary>Activates an invulnerability shield for the given duration in seconds.</summary>
        public void ActivateShield(float duration)
        {
            if (duration <= 0f)
            {
                return;
            }

            shieldDurationTotal = duration;
            shieldEndTime = Time.time + duration;

            var stat = GetHealthStat();
            if (stat != null)
            {
                stat.IsImmune = true;
            }

            EnsureShieldVisual();
            if (shieldVisualGo != null)
            {
                shieldVisualGo.SetActive(true);
            }
        }

        /// <summary>Applies or reverts passive health and damage-resistance modifiers from the equipped mask.</summary>
        public void SetMaskPassives(float maxHealthBonus, float incomingDamageMultiplier)
        {
            maskIncomingDamageMultiplier = Mathf.Clamp(incomingDamageMultiplier, 0.1f, 5f);

            var stat = GetHealthStat();
            if (stat == null)
            {
                maskMaxHealthBonus = maxHealthBonus;
                return;
            }

            var delta = maxHealthBonus - maskMaxHealthBonus;
            maskMaxHealthBonus = maxHealthBonus;

            if (Mathf.Abs(delta) < 0.001f)
            {
                return;
            }

            var newMax = Mathf.Max(1f, stat.MaxValue + delta);
            stat.MaxValue = newMax;

            if (!IsDead)
            {
                if (delta > 0f)
                {
                    stat.Value = Mathf.Min(newMax, stat.Value + delta);
                }
                else
                {
                    stat.Value = Mathf.Clamp(stat.Value, 1f, newMax);
                }
            }
        }

        /// <summary>Sets player health from the '/hack health &lt;int&gt;' chat command.</summary>
        public void SetHealthHack(int newHealthValue)
        {
            var stat = GetHealthStat();
            if (stat == null)
            {
                return;
            }

            var clamped = Mathf.Max(0, newHealthValue);
            var targetMax = Mathf.Max(Mathf.Max(1f, baseMaxHealth + maskMaxHealthBonus), clamped);

            stat.IsImmune = false;
            stat.MaxValue = targetMax;
            stat.Value = clamped;

            if (clamped > 0 && damageable != null)
            {
                damageable.enabled = true;
            }
        }

        private void StartKnockback(Vector3 direction, float distance)
        {
            if (knockbackCoroutine != null)
            {
                StopCoroutine(knockbackCoroutine);
            }

            knockbackCoroutine = StartCoroutine(KnockbackRoutine(direction, distance));
        }

        private IEnumerator KnockbackRoutine(Vector3 direction, float totalDistance)
        {
            var waitFixed = new WaitForFixedUpdate();
            var duration = Mathf.Max(0.05f, knockbackDuration);
            var elapsed = 0f;
            var movedSoFar = 0f;

            while (elapsed < duration)
            {
                elapsed += Time.fixedDeltaTime;
                var t = Mathf.Clamp01(elapsed / duration);
                // Smooth ease-out curve so the knockback feels fast and punchy at impact.
                var eased = 1f - (1f - t) * (1f - t);
                var desiredTotal = totalDistance * eased;
                var stepDist = desiredTotal - movedSoFar;

                if (stepDist > 0.0001f)
                {
                    var currentPos = transform.position;
                    var p1 = currentPos + Vector3.up * 0.45f;
                    var p2 = currentPos + Vector3.up * 1.45f;
                    const float probeRadius = 0.28f;

                    // Stop cleanly before solid walls so knockback never pushes the player out of bounds.
                    if (Physics.CapsuleCast(p1, p2, probeRadius, direction, out var wallHit, stepDist + 0.05f, knockbackObstructionLayers, QueryTriggerInteraction.Ignore))
                    {
                        var safeStep = Mathf.Max(0f, wallHit.distance - 0.05f);
                        MovePlayerBy(direction * safeStep);
                        break;
                    }

                    MovePlayerBy(direction * stepDist);
                    movedSoFar = desiredTotal;
                }

                yield return waitFixed;
            }

            knockbackCoroutine = null;
        }

        private void MovePlayerBy(Vector3 delta)
        {
            if (delta.sqrMagnitude <= 0.0000001f)
            {
                return;
            }

            var targetPos = transform.position + delta;
            if (animal != null)
            {
                animal.InertiaPositionSpeed = Vector3.zero;
            }

            if (rb != null && !rb.isKinematic)
            {
                rb.MovePosition(targetPos);
            }

            transform.position = targetPos;
        }

        private void EnsureShieldVisual()
        {
            if (shieldVisualGo != null)
            {
                return;
            }

            shieldVisualGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            shieldVisualGo.name = "Player Shield VFX";
            shieldVisualGo.layer = 2; // Ignore Raycast
            var shieldCol = shieldVisualGo.GetComponent<Collider>();
            if (shieldCol != null)
            {
                shieldCol.enabled = false;
                Destroy(shieldCol);
            }
            shieldVisualGo.transform.SetParent(transform, false);
            shieldVisualGo.transform.localPosition = shieldLocalOffset;
            shieldVisualGo.transform.localScale = Vector3.one * shieldVisualScale;

            var renderer = shieldVisualGo.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            if (shader != null)
            {
                shieldMaterial = new Material(shader);
                // Configure URP Unlit for clean translucent energy bubble rendering.
                if (shieldMaterial.HasProperty("_Surface")) shieldMaterial.SetFloat("_Surface", 1f);
                if (shieldMaterial.HasProperty("_Blend")) shieldMaterial.SetFloat("_Blend", 0f);
                if (shieldMaterial.HasProperty("_SrcBlend")) shieldMaterial.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (shieldMaterial.HasProperty("_DstBlend")) shieldMaterial.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                if (shieldMaterial.HasProperty("_ZWrite")) shieldMaterial.SetFloat("_ZWrite", 0f);
                if (shieldMaterial.HasProperty("_Cull")) shieldMaterial.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Back);
                shieldMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                shieldMaterial.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;

                if (shieldMaterial.HasProperty("_BaseColor")) shieldMaterial.SetColor("_BaseColor", shieldColor);
                if (shieldMaterial.HasProperty("_Color")) shieldMaterial.SetColor("_Color", shieldColor);
                renderer.sharedMaterial = shieldMaterial;
            }

            shieldVisualGo.SetActive(false);
        }

        private void UpdateShieldStateAndVisual()
        {
            var active = IsShieldActive;
            var stat = GetHealthStat();

            if (active)
            {
                if (stat != null && !stat.IsImmune)
                {
                    stat.IsImmune = true;
                }

                if (shieldVisualGo != null)
                {
                    if (!shieldVisualGo.activeSelf) shieldVisualGo.SetActive(true);

                    var remaining = ShieldRemainingNormalized;
                    var pulse = 1f + Mathf.Sin(Time.time * 24f) * 0.04f;
                    shieldVisualGo.transform.localScale = Vector3.one * (shieldVisualScale * pulse);

                    if (shieldMaterial != null)
                    {
                        var fade = Mathf.Clamp01(remaining * 3f); // Smooth fade-out during the last third of the shield
                        var c = shieldColor;
                        c.a = shieldColor.a * fade;
                        if (shieldMaterial.HasProperty("_BaseColor")) shieldMaterial.SetColor("_BaseColor", c);
                        if (shieldMaterial.HasProperty("_Color")) shieldMaterial.SetColor("_Color", c);
                    }
                }
            }
            else
            {
                if (shieldVisualGo != null && shieldVisualGo.activeSelf)
                {
                    shieldVisualGo.SetActive(false);
                    if (stat != null)
                    {
                        stat.IsImmune = false;
                    }
                }
            }
        }
    }
}
