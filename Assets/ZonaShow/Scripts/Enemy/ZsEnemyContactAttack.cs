using UnityEngine;
using ZonaShow.Player;
using ZsCharacterController;
using ZsCharacterController.Controller;

namespace ZonaShow.Enemy
{
    /// <summary>
    /// Deals melee contact damage to the player while triggering the enemy's Malbers Attack1 animation.
    /// Uses distance/vertical overlap rather than solid collision so the player can still pass through enemies.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ZsEnemyContactAttack : MonoBehaviour
    {
        [Header("Contact Damage")]
        [Min(1f)] [SerializeField] private float contactDamage = 50f;
        [Min(0.2f)] [SerializeField] private float contactRadius = 1.05f;
        [Min(0.2f)] [SerializeField] private float maxVerticalDelta = 1.6f;
        [Min(0.1f)] [SerializeField] private float attackCooldown = 1.0f;

        [Header("Player Knockback & Shield")]
        [Tooltip("Distance in meters the player is launched backwards on contact (adjustable).")]
        [Min(0f)] [SerializeField] private float knockbackDistance = 5f;
        [Tooltip("Invulnerability shield duration in seconds granted to the player after being hit.")]
        [Min(0f)] [SerializeField] private float playerShieldDuration = 1f;

        [Header("Attack Animation (Malbers Mode)")]
        [SerializeField] private int attackModeID = 1; // Attack1 on Steve AI Enemy
        [SerializeField] private int[] attackAbilityIndices = { 1, 2, 3 }; // Right Punch, Left Punch, Right Kick

        private MAnimal enemyAnimal;
        private Stats enemyStats;
        private Stat enemyHealth;
        private ZsEnemyVision enemyVision;
        private ZsPlayerCombatStatus cachedPlayer;

        private float nextAttackTime;
        private float nextPlayerSearchTime;

        public float KnockbackDistance
        {
            get => knockbackDistance;
            set => knockbackDistance = Mathf.Max(0f, value);
        }

        private void Awake()
        {
            enemyAnimal = GetComponent<MAnimal>();
            enemyStats = GetComponent<Stats>();
            enemyVision = GetComponentInChildren<ZsEnemyVision>(true);
        }

        private void Update()
        {
            if (IsEnemyIncapacitated())
            {
                return;
            }

            if (Time.time < nextAttackTime)
            {
                return;
            }

            if (cachedPlayer == null && Time.time >= nextPlayerSearchTime)
            {
                nextPlayerSearchTime = Time.time + 0.5f;
                cachedPlayer = FindAnyObjectByType<ZsPlayerCombatStatus>();
            }

            if (cachedPlayer == null || cachedPlayer.IsDead || cachedPlayer.IsShieldActive || cachedPlayer.IsDetectionImmune)
            {
                return;
            }

            // Do not attack while peaceful/unalerted (Threat Level 0).
            if (enemyVision != null && !enemyVision.IsAlerted)
            {
                return;
            }

            var toPlayer = cachedPlayer.transform.position - transform.position;
            if (Mathf.Abs(toPlayer.y) > maxVerticalDelta)
            {
                return;
            }

            var flatOffset = new Vector3(toPlayer.x, 0f, toPlayer.z);
            if (flatOffset.sqrMagnitude > contactRadius * contactRadius)
            {
                return;
            }

            ExecuteContactAttack(cachedPlayer, flatOffset);
        }

        private bool IsEnemyIncapacitated()
        {
            if (enemyHealth == null && enemyStats != null)
            {
                enemyHealth = enemyStats.Stat_Get("Health");
            }

            if (enemyHealth != null && enemyHealth.IsEmpty)
            {
                return true;
            }

            if (enemyVision != null && (enemyVision.IsDead || enemyVision.IsBlinded))
            {
                return true;
            }

            return false;
        }

        public bool ExecuteContactAttack(ZsPlayerCombatStatus targetPlayer, Vector3 flatDirToPlayer)
        {
            if (targetPlayer == null || targetPlayer.IsDead || targetPlayer.IsShieldActive)
            {
                return false;
            }

            nextAttackTime = Time.time + attackCooldown;

            var dir = flatDirToPlayer.sqrMagnitude > 0.0001f ? flatDirToPlayer.normalized : transform.forward;

            // Face player and trigger the Malbers attack animation (Mode Attack1).
            if (enemyAnimal != null)
            {
                enemyAnimal.RotateAtDirection(dir);
                var ability = (attackAbilityIndices != null && attackAbilityIndices.Length > 0)
                    ? attackAbilityIndices[Random.Range(0, attackAbilityIndices.Length)]
                    : 1;
                enemyAnimal.Mode_TryActivate(attackModeID, ability);
            }

            return targetPlayer.ApplyContactHit(contactDamage, dir, knockbackDistance, playerShieldDuration, gameObject);
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            UnityEditor.Handles.color = new Color(1f, 0.25f, 0.2f, 0.6f);
            UnityEditor.Handles.DrawWireDisc(transform.position + Vector3.up * 0.1f, Vector3.up, contactRadius);
        }
#endif
    }
}
