using UnityEngine;
using ZonaShow.Player;
using ZonaShow.Weapons;
using ZsCharacterController;
using ZsCharacterController.Controller;

namespace ZonaShow.Enemy
{
    /// <summary>
    /// Simple vision and awareness controller for Option A enemies (no NavMesh required).
    /// Fills awareness when the player is visible, activates FollowTarget when alerted,
    /// and decays awareness when line of sight is broken so the player can evade pursuit.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ZsEnemyVision : MonoBehaviour
    {
        [Header("References")]
        [Tooltip("Origin used for vision checks. Defaults to an 'Eyes' child or head height.")]
        [SerializeField] private Transform eyes;

        [Tooltip("Optional explicit player transform. Auto-detected at runtime if left empty.")]
        [SerializeField] private Transform targetPlayer;

        [Tooltip("FollowTarget component driven when alerted.")]
        [SerializeField] private FollowTarget followTarget;

        [Tooltip("Enemy Stats component containing the Health stat.")]
        [SerializeField] private Stats enemyStats;

        [Tooltip("Enemy root MDamageable used to react when damaged.")]
        [SerializeField] private MDamageable rootDamageable;

        [Tooltip("Extra hitboxes (such as Head MDamageable) to disable when the enemy dies.")]
        [SerializeField] private MDamageable[] extraDamageables;

        [Header("Vision")]
        [Min(1f)] [SerializeField] private float viewDistance = 18f;
        [Range(10f, 360f)] [SerializeField] private float viewAngle = 110f;
        [Min(0f)] [SerializeField] private float peripheralDistance = 3f;
        [SerializeField] private float targetChestOffset = 1.15f;
        [SerializeField] private float targetHeadOffset = 1.55f;
        [SerializeField] private LayerMask obstructionLayers = ~((1 << 2) | (1 << 5) | (1 << 15) | (1 << 20) | (1 << 23) | (1 << 30));

        [Header("Awareness & Evasion")]
        [Tooltip("Base awareness gained per second while the player is visible (0 to 1 scale).")]
        [Min(0.05f)] [SerializeField] private float awarenessFillRate = 0.65f;

        [Tooltip("Extra fill speed multiplier when the player is very close.")]
        [Min(0f)] [SerializeField] private float closeRangeFillBonus = 0.75f;

        [Tooltip("Awareness lost per second after breaking line of sight.")]
        [Min(0.05f)] [SerializeField] private float awarenessDecayRate = 0.25f;

        [Tooltip("Seconds the enemy stays fully alerted after losing sight before awareness starts decaying.")]
        [Min(0f)] [SerializeField] private float loseSightGraceTime = 2.0f;

        [Tooltip("Immediately fill awareness and start chasing when hit by the player while alive.")]
        [SerializeField] private bool alertOnDamage = true;

        private const string HealthStatName = "Health";

        private Stat healthStat;
        private MAnimal enemyAnimal;
        private ZsPlayerCombatStatus playerCombat;
        private ZsThreatLevel playerThreat;
        private float timeSinceLostSight;
        private float nextPlayerSearchTime;
        private float blindedUntilTime;
        private bool deathHandled;

        public float Awareness01 { get; private set; }
        public bool IsAlerted { get; private set; }
        public bool CanSeePlayer { get; private set; }
        public bool IsBlinded => Time.time < blindedUntilTime;
        public bool IsDead => deathHandled || (healthStat != null && healthStat.IsEmpty);
        public bool IsPeacefulTowardPlayer => !IsDead && !IsAlerted && !IsBlinded &&
            (playerThreat == null || playerThreat.CurrentTier == ZsThreatTier.Peaceful);
        public Transform TargetPlayer => targetPlayer;

        private void Awake()
        {
            ResolveReferences();
        }

        private void OnEnable()
        {
            ResolveReferences();
            BindEvents();

            if (followTarget != null && !IsAlerted)
            {
                followTarget.enabled = false;
            }
        }

        private void OnDisable()
        {
            UnbindEvents();

            if (followTarget != null)
            {
                followTarget.enabled = false;
            }
        }

        private void Update()
        {
            if (healthStat == null && enemyStats != null)
            {
                healthStat = enemyStats.Stat_Get(HealthStatName);
            }

            if (IsDead)
            {
                HandleDeath();
                return;
            }

            if (targetPlayer == null && Time.time >= nextPlayerSearchTime)
            {
                nextPlayerSearchTime = Time.time + 0.5f;
                targetPlayer = FindPlayerTransform();
                CachePlayerComponents();
            }
            else if (targetPlayer != null && (playerCombat == null || playerThreat == null))
            {
                CachePlayerComponents();
            }

            // 5-second spawn protection: ignore player completely while detection immunity is active.
            if (playerCombat != null && playerCombat.IsDetectionImmune)
            {
                CanSeePlayer = false;
                IsAlerted = false;
                Awareness01 = 0f;
                UpdateFollowState();
                return;
            }

            if (IsBlinded)
            {
                CanSeePlayer = false;
                IsAlerted = false;
                Awareness01 = 0f;
                UpdateFollowState();
                return;
            }

            // Threat Level 0 (Peaceful): ignore unarmed players unless already alerted
            // (must evade to reset back to peaceful).
            var isPeacefulAndUnalerted = !IsAlerted &&
                playerThreat != null &&
                playerThreat.CurrentTier == ZsThreatTier.Peaceful;

            if (isPeacefulAndUnalerted)
            {
                CanSeePlayer = false;
                Awareness01 = Mathf.MoveTowards(Awareness01, 0f, awarenessDecayRate * Time.deltaTime);
                UpdateFollowState();
                return;
            }

            CanSeePlayer = CheckLineOfSight(out var distanceToPlayer);

            if (CanSeePlayer)
            {
                timeSinceLostSight = 0f;
                var distanceFactor = 1f - Mathf.Clamp01(distanceToPlayer / Mathf.Max(0.1f, viewDistance));
                var fillSpeed = awarenessFillRate * (1f + distanceFactor * closeRangeFillBonus);
                Awareness01 = Mathf.MoveTowards(Awareness01, 1f, fillSpeed * Time.deltaTime);

                if (Awareness01 >= 1f)
                {
                    IsAlerted = true;
                }
            }
            else
            {
                timeSinceLostSight += Time.deltaTime;

                if (!IsAlerted || timeSinceLostSight >= loseSightGraceTime)
                {
                    Awareness01 = Mathf.MoveTowards(Awareness01, 0f, awarenessDecayRate * Time.deltaTime);

                    if (IsAlerted && Awareness01 <= 0.01f)
                    {
                        IsAlerted = false;
                        Awareness01 = 0f;
                    }
                }
            }

            UpdateFollowState();
        }

        private void ResolveReferences()
        {
            if (followTarget == null)
            {
                followTarget = GetComponent<FollowTarget>();
            }

            if (enemyAnimal == null)
            {
                enemyAnimal = GetComponentInParent<MAnimal>();
            }

            if (enemyStats == null)
            {
                enemyStats = GetComponentInParent<Stats>();
            }

            if (rootDamageable == null && enemyAnimal != null)
            {
                rootDamageable = enemyAnimal.GetComponent<MDamageable>();
            }

            if (eyes == null && enemyAnimal != null)
            {
                eyes = enemyAnimal.transform.Find("Eyes");
            }

            if (enemyStats != null && healthStat == null)
            {
                healthStat = enemyStats.Stat_Get(HealthStatName);
            }
        }

        private void BindEvents()
        {
            if (rootDamageable != null)
            {
                rootDamageable.events.OnReceivingDamage.AddListener(OnDamageReceived);
            }

            if (healthStat != null)
            {
                healthStat.OnStatEmpty.AddListener(HandleDeath);
            }
        }

        private void UnbindEvents()
        {
            if (rootDamageable != null)
            {
                rootDamageable.events.OnReceivingDamage.RemoveListener(OnDamageReceived);
            }

            if (healthStat != null)
            {
                healthStat.OnStatEmpty.RemoveListener(HandleDeath);
            }
        }

        private void OnDamageReceived(float damageAmount)
        {
            if (!alertOnDamage || IsDead || damageAmount <= 0f)
            {
                return;
            }

            if (targetPlayer == null)
            {
                targetPlayer = FindPlayerTransform();
            }

            Awareness01 = 1f;
            IsAlerted = true;
            timeSinceLostSight = 0f;
            UpdateFollowState();
        }

        private void HandleDeath()
        {
            if (deathHandled)
            {
                return;
            }

            deathHandled = true;
            CanSeePlayer = false;
            IsAlerted = false;
            Awareness01 = 0f;

            if (followTarget != null)
            {
                followTarget.enabled = false;
            }

            if (enemyAnimal != null)
            {
                enemyAnimal.Move(Vector3.zero);
            }

            if (extraDamageables != null)
            {
                for (var i = 0; i < extraDamageables.Length; i++)
                {
                    if (extraDamageables[i] != null)
                    {
                        extraDamageables[i].enabled = false;
                    }
                }
            }
        }

        private void UpdateFollowState()
        {
            if (followTarget == null)
            {
                return;
            }

            if (IsAlerted && targetPlayer != null && !IsDead)
            {
                if (followTarget.target == null || followTarget.target.Value != targetPlayer)
                {
                    followTarget.target = new ZsCharacterController.Scriptables.TransformReference(targetPlayer);
                }

                if (!followTarget.enabled)
                {
                    followTarget.enabled = true;
                }
            }
            else if (followTarget.enabled)
            {
                followTarget.enabled = false;
            }
        }

        private bool CheckLineOfSight(out float distance)
        {
            distance = float.MaxValue;

            if (targetPlayer == null)
            {
                return false;
            }

            var origin = GetEyePosition();
            var chestPoint = targetPlayer.position + Vector3.up * targetChestOffset;
            var toTarget = chestPoint - origin;
            distance = toTarget.magnitude;

            if (distance > viewDistance)
            {
                return false;
            }

            var forward = enemyAnimal != null ? enemyAnimal.transform.forward : transform.forward;
            var flatForward = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
            var flatToTarget = Vector3.ProjectOnPlane(toTarget, Vector3.up).normalized;

            var withinCone = flatForward.sqrMagnitude < 0.001f ||
                             flatToTarget.sqrMagnitude < 0.001f ||
                             Vector3.Angle(flatForward, flatToTarget) <= viewAngle * 0.5f;

            if (!withinCone && distance > peripheralDistance)
            {
                return false;
            }

            if (!Physics.Linecast(origin, chestPoint, obstructionLayers, QueryTriggerInteraction.Ignore))
            {
                return true;
            }

            var headPoint = targetPlayer.position + Vector3.up * targetHeadOffset;
            return !Physics.Linecast(origin, headPoint, obstructionLayers, QueryTriggerInteraction.Ignore);
        }

        private Vector3 GetEyePosition()
        {
            if (eyes != null)
            {
                return eyes.position;
            }

            var root = enemyAnimal != null ? enemyAnimal.transform : transform;
            return root.position + Vector3.up * 1.6f;
        }

        private void CachePlayerComponents()
        {
            if (targetPlayer == null)
            {
                return;
            }

            if (playerCombat == null) playerCombat = targetPlayer.GetComponentInParent<ZsPlayerCombatStatus>();
            if (playerThreat == null) playerThreat = targetPlayer.GetComponentInParent<ZsThreatLevel>();
        }

        private Transform FindPlayerTransform()
        {
            var animals = FindObjectsByType<MAnimal>();
            for (var i = 0; i < animals.Length; i++)
            {
                var candidate = animals[i];
                if (candidate != null && candidate != enemyAnimal && candidate.isActiveAndEnabled && candidate.isPlayer.Value)
                {
                    return candidate.transform;
                }
            }

            var taggedPlayer = GameObject.FindWithTag("Player");
            return taggedPlayer != null ? taggedPlayer.transform : null;
        }

        /// <summary>
        /// Completely resets detection/awareness and briefly blinds enemy vision (used by Flash distraction ammo).
        /// </summary>
        public void FlashDistract(float blindDuration = 4f)
        {
            if (IsDead)
            {
                return;
            }

            Awareness01 = 0f;
            IsAlerted = false;
            CanSeePlayer = false;
            timeSinceLostSight = 0f;
            blindedUntilTime = Mathf.Max(blindedUntilTime, Time.time + Mathf.Max(0f, blindDuration));

            if (followTarget != null)
            {
                followTarget.enabled = false;
            }

            if (enemyAnimal != null)
            {
                enemyAnimal.Move(Vector3.zero);
            }
        }

        public void ForceSetAlert(Transform target, float awareness = 1f)
        {
            if (IsDead)
            {
                return;
            }

            targetPlayer = target;
            Awareness01 = Mathf.Clamp01(awareness);
            IsAlerted = Awareness01 >= 1f;
            timeSinceLostSight = 0f;
            UpdateFollowState();
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            var origin = eyes != null ? eyes.position : transform.position + Vector3.up * 1.6f;
            var forward = transform.root != null ? transform.root.forward : transform.forward;
            var flatForward = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
            if (flatForward.sqrMagnitude < 0.001f)
            {
                flatForward = Vector3.forward;
            }

            var halfAngle = viewAngle * 0.5f;
            var leftDir = Quaternion.AngleAxis(-halfAngle, Vector3.up) * flatForward;
            var rightDir = Quaternion.AngleAxis(halfAngle, Vector3.up) * flatForward;

            var coneColor = IsAlerted ? new Color(1f, 0.25f, 0.1f, 0.25f) : new Color(1f, 0.85f, 0.2f, 0.2f);
            UnityEditor.Handles.color = coneColor;
            UnityEditor.Handles.DrawSolidArc(origin, Vector3.up, leftDir, viewAngle, viewDistance);

            Gizmos.color = IsAlerted ? Color.red : Color.yellow;
            Gizmos.DrawLine(origin, origin + leftDir * viewDistance);
            Gizmos.DrawLine(origin, origin + rightDir * viewDistance);

            if (peripheralDistance > 0f)
            {
                UnityEditor.Handles.color = new Color(0.2f, 0.85f, 1f, 0.35f);
                UnityEditor.Handles.DrawWireDisc(origin, Vector3.up, peripheralDistance);
            }

            if (Application.isPlaying && targetPlayer != null)
            {
                Gizmos.color = CanSeePlayer ? Color.green : Color.gray;
                Gizmos.DrawLine(origin, targetPlayer.position + Vector3.up * targetChestOffset);
            }
        }
#endif
    }
}
