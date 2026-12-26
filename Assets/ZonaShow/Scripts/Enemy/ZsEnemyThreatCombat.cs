using UnityEngine;
using ZonaShow.Player;
using ZonaShow.Weapons;
using ZsCharacterController;

namespace ZonaShow.Enemy
{
    /// <summary>
    /// Escalates enemy combat behavior based on the player's Threat Level:
    /// - Level 0 (Peaceful): no attacks.
    /// - Level 1 (Non-Lethal): melee contact only (handled by ZsEnemyContactAttack).
    /// - Level 2 (Lethal): fires ranged lethal shots (50 damage) if the enemy has a ranged weapon.
    /// - Level 3 (Explosive): also throws PaintBall grenades at the player.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ZsEnemyThreatCombat : MonoBehaviour
    {
        [Header("Capabilities")]
        [SerializeField] private bool hasRangedWeapon = true;
        [SerializeField] private bool canThrowGrenades = true;

        [Header("Level 2 — Ranged Attack (Bow / Lethal)")]
        [Min(1f)] [SerializeField] private float rangedDamage = 50f;
        [Min(1f)] [SerializeField] private float rangedMinDistance = 3.0f;
        [Min(3f)] [SerializeField] private float rangedMaxDistance = 18f;
        [Min(0.4f)] [SerializeField] private float rangedCooldown = 2.4f;
        [Min(5f)] [SerializeField] private float rangedProjectileSpeed = 24f;

        [Header("Level 3 — Grenade Throw")]
        [SerializeField] private GameObject enemyGrenadePrefab;
        [Min(2f)] [SerializeField] private float grenadeMinDistance = 4.0f;
        [Min(4f)] [SerializeField] private float grenadeMaxDistance = 16f;
        [Min(1f)] [SerializeField] private float grenadeCooldown = 4.5f;
        [Min(0.5f)] [SerializeField] private float enemyGrenadeFuse = 2.4f;

        [Header("Line of Sight")]
        [SerializeField] private Transform fireOrigin;
        [SerializeField] private LayerMask obstructionLayers = ~((1 << 2) | (1 << 5) | (1 << 15) | (1 << 20) | (1 << 23) | (1 << 30));

        private ZsEnemyVision enemyVision;
        private Stats enemyStats;
        private Stat enemyHealth;
        private ZsPlayerCombatStatus playerCombat;
        private ZsThreatLevel playerThreat;

        private float nextRangedTime;
        private float nextGrenadeTime;
        private float nextPlayerSearchTime;

        private void Awake()
        {
            enemyVision = GetComponentInChildren<ZsEnemyVision>(true);
            enemyStats = GetComponent<Stats>();
            if (fireOrigin == null)
            {
                fireOrigin = transform.Find("Eyes");
            }
        }

        private void Update()
        {
            if (IsIncapacitated())
            {
                return;
            }

            if (enemyVision == null || !enemyVision.IsAlerted)
            {
                return;
            }

            if (playerCombat == null && Time.time >= nextPlayerSearchTime)
            {
                nextPlayerSearchTime = Time.time + 0.5f;
                playerCombat = FindAnyObjectByType<ZsPlayerCombatStatus>();
                playerThreat = playerCombat != null ? playerCombat.GetComponent<ZsThreatLevel>() : null;
            }

            if (playerCombat == null || playerCombat.IsDead || playerCombat.IsDetectionImmune)
            {
                return;
            }

            var tier = playerThreat != null ? playerThreat.CurrentTier : ZsThreatTier.NonLethal;
            if (tier < ZsThreatTier.Lethal)
            {
                return;
            }

            var origin = fireOrigin != null ? fireOrigin.position : transform.position + Vector3.up * 1.5f;
            var targetPos = playerCombat.transform.position + Vector3.up * 1.15f;
            var toTarget = targetPos - origin;
            var distance = toTarget.magnitude;

            if (Physics.Linecast(origin, targetPos, obstructionLayers, QueryTriggerInteraction.Ignore))
            {
                return;
            }

            // Level 3: throw explosive PaintBall grenades.
            if (tier >= ZsThreatTier.Explosive &&
                canThrowGrenades &&
                enemyGrenadePrefab != null &&
                Time.time >= nextGrenadeTime &&
                distance >= grenadeMinDistance &&
                distance <= grenadeMaxDistance)
            {
                ThrowGrenadeAt(origin, playerCombat.transform.position);
                nextGrenadeTime = Time.time + grenadeCooldown;
                nextRangedTime = Mathf.Max(nextRangedTime, Time.time + 1.0f);
                return;
            }

            // Level 2+: fire lethal ranged shot (50 damage).
            if (hasRangedWeapon &&
                Time.time >= nextRangedTime &&
                distance >= rangedMinDistance &&
                distance <= rangedMaxDistance)
            {
                FireRangedBolt(origin, toTarget.normalized);
                nextRangedTime = Time.time + rangedCooldown;
            }
        }

        public void FireRangedBolt(Vector3 origin, Vector3 direction)
        {
            var boltGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            boltGo.name = "Enemy Lethal Shot";
            Destroy(boltGo.GetComponent<Collider>());
            boltGo.transform.position = origin + direction * 0.5f;
            boltGo.transform.localScale = new Vector3(0.14f, 0.14f, 0.38f);
            boltGo.transform.rotation = Quaternion.LookRotation(direction);

            var bolt = boltGo.AddComponent<ZsEnemyRangedBolt>();
            bolt.Launch(direction, rangedProjectileSpeed, rangedDamage, gameObject, obstructionLayers);
        }

        public GameObject ThrowGrenadeAt(Vector3 origin, Vector3 targetPos)
        {
            if (enemyGrenadePrefab == null)
            {
                return null;
            }

            var go = Instantiate(enemyGrenadePrefab, origin + Vector3.up * 0.25f, Quaternion.identity);
            var grenade = go.GetComponent<ZsPaintGrenade>();
            if (grenade != null)
            {
                var flightTime = Mathf.Clamp(Vector3.Distance(origin, targetPos) / 10f, 0.65f, 1.5f);
                var displacement = targetPos - origin;
                var horizontal = new Vector3(displacement.x, 0f, displacement.z);
                var vx = horizontal / flightTime;
                var vy = (displacement.y - 0.5f * Physics.gravity.y * flightTime * flightTime) / flightTime;
                var velocity = vx + Vector3.up * vy;

                grenade.ArmAndThrow(velocity, enemyGrenadeFuse, gameObject);
            }

            return go;
        }

        private bool IsIncapacitated()
        {
            if (enemyHealth == null && enemyStats != null)
            {
                enemyHealth = enemyStats.Stat_Get("Health");
            }

            if (enemyHealth != null && enemyHealth.IsEmpty)
            {
                return true;
            }

            return enemyVision != null && (enemyVision.IsDead || enemyVision.IsBlinded);
        }
    }

    /// <summary>Visible enemy lethal projectile fired at Threat Level 2+ (50 damage to player).</summary>
    public sealed class ZsEnemyRangedBolt : MonoBehaviour
    {
        private Vector3 direction;
        private float speed;
        private float damage;
        private GameObject owner;
        private LayerMask wallLayers;
        private Material boltMat;
        private float life = 4f;

        public void Launch(Vector3 dir, float projectileSpeed, float dmg, GameObject attacker, LayerMask obstructionMask)
        {
            direction = dir.normalized;
            speed = projectileSpeed;
            damage = dmg;
            owner = attacker;
            wallLayers = obstructionMask;

            var rend = GetComponent<MeshRenderer>();
            var sh = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            if (rend != null && sh != null)
            {
                boltMat = new Material(sh);
                var col = new Color(1f, 0.38f, 0.1f, 1f);
                if (boltMat.HasProperty("_BaseColor")) boltMat.SetColor("_BaseColor", col);
                if (boltMat.HasProperty("_Color")) boltMat.SetColor("_Color", col);
                rend.sharedMaterial = boltMat;
            }
        }

        private void OnDestroy()
        {
            if (boltMat != null) Destroy(boltMat);
        }

        private void Update()
        {
            life -= Time.deltaTime;
            if (life <= 0f)
            {
                Destroy(gameObject);
                return;
            }

            var step = speed * Time.deltaTime;
            var hitMask = wallLayers | (1 << LayerMask.NameToLayer("Animal"));
            if (Physics.SphereCast(transform.position, 0.14f, direction, out var hit, step, hitMask, QueryTriggerInteraction.Ignore))
            {
                var playerCombat = hit.collider.GetComponentInParent<ZsPlayerCombatStatus>();
                if (playerCombat != null)
                {
                    playerCombat.ApplyExternalDamage(damage, direction, owner, 2.0f, 0.8f);
                }

                Destroy(gameObject);
                return;
            }

            transform.position += direction * step;
        }
    }
}
