using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using ZsCharacterController;
using ZsCharacterController.Weapons;

namespace ZonaShow.Weapons
{
    /// <summary>
    /// PaintBall projectile that reliably hits and penetrates any number of enemies
    /// (applying torso/head damage once per enemy, prioritizing headshots) while still
    /// impacting and painting solid environment surfaces.
    /// </summary>
    [AddComponentMenu("ZonaShow/Weapons/ZS PaintBall Projectile")]
    public class ZsPaintBallProjectile : MProjectile
    {
        [Header("ZonaShow Penetration")]
        [Tooltip("When enabled, the projectile passes through enemies instead of stopping on them.")]
        [SerializeField] private bool penetrateEnemies = true;

        private readonly HashSet<Transform> penetratedRoots = new();

        protected override void Initialize()
        {
            base.Initialize();
            penetratedRoots.Clear();
        }

        public override void Fire()
        {
            penetratedRoots.Clear();

            // Keep the collider as a trigger so Unity physics never bounces the projectile off enemies or the owner.
            if (m_collider != null)
            {
                m_collider.isTrigger = true;
                m_collider.enabled = false;
            }

            base.Fire();
        }

        protected override void OnCollisionEnter(Collision other)
        {
            if (penetrateEnemies && IsEnemyCollider(other.collider))
            {
                return;
            }

            base.OnCollisionEnter(other);
        }

        protected override void OnTriggerEnter(Collider other)
        {
            if (penetrateEnemies && IsEnemyCollider(other))
            {
                return;
            }

            // Swept SphereCastAll in FlyingProjectile handles all impacts deterministically.
        }

        protected override IEnumerator FlyingProjectile()
        {
            var waitFixed = new WaitForFixedUpdate();
            var start = transform.position;
            Prev_pos = start;
            var deltatime = Time.fixedDeltaTime;

            Direction = Velocity.normalized;
            NormalizedDirection = Direction;

            var step = 1;
            var rotationAround = rotation == ProjectileRotation.Random
                ? new Vector3(Random.value, Random.value, Random.value).normalized
                : torqueAxis.normalized;

            var traveledDistance = 0f;
            var noGravityStep = 0;

            while (!HasImpacted && enabled)
            {
                var time = deltatime * step;
                var gravityTime = deltatime * (step - noGravityStep);
                var nextPos = (start + Velocity * time) + (gravityTime * gravityTime * Gravity * 0.5f);

                if (rb == null)
                {
                    transform.position = Prev_pos;
                    if (rotation == ProjectileRotation.Random || rotation == ProjectileRotation.Axis)
                    {
                        transform.Rotate(rotationAround, torque * deltatime, Space.World);
                    }
                }
                else
                {
                    rb.MovePosition(Prev_pos);
                }

                Direction = nextPos - Prev_pos;
                var length = Direction.magnitude;
                var dirNorm = length > 0.0001f ? Direction / length : transform.forward;
                NormalizedDirection = dirNorm;

                if (length > 0.0001f)
                {
                    var hits = Physics.SphereCastAll(Prev_pos, Radius, dirNorm, length, Layer, triggerInteraction);
                    if (hits != null && hits.Length > 0)
                    {
                        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

                        if (ProcessSweepHits(hits, out var solidImpactHit))
                        {
                            yield return waitFixed;
                            OnRayCastHit.Invoke(solidImpactHit);
                            ProjectileImpact(solidImpactHit.rigidbody, solidImpactHit.collider, solidImpactHit.point, solidImpactHit.normal);
                            yield break;
                        }
                    }
                }

                if (FollowTrajectory && dirNorm.sqrMagnitude > 0.0001f)
                {
                    transform.rotation = Quaternion.LookRotation(dirNorm, transform.up);
                    if (TrajectoryRoll != 0f)
                    {
                        transform.Rotate(dirNorm, TrajectoryRoll * deltatime, Space.World);
                    }
                }

                if (traveledDistance < AfterDistance)
                {
                    traveledDistance += length;
                    noGravityStep++;
                }

                Prev_pos = nextPos;
                step++;
                yield return waitFixed;
            }
        }

        private bool ProcessSweepHits(RaycastHit[] sortedHits, out RaycastHit solidImpactHit)
        {
            solidImpactHit = default;

            // Track best hit per enemy root in this sweep so a headshot is never shadowed by a torso hit in the same step.
            var bestEnemyHits = new Dictionary<Transform, (RaycastHit hit, IMDamage damagee, float multiplier)>();
            var enemyOrder = new List<Transform>();

            for (var i = 0; i < sortedHits.Length; i++)
            {
                var hit = sortedHits[i];
                if (hit.collider == null || IsInvalid(hit.collider))
                {
                    continue;
                }

                var damagee = hit.collider.GetComponentInParent<IMDamage>();
                if (penetrateEnemies && (damagee != null || IsEnemyCollider(hit.collider)))
                {
                    var enemyRoot = ResolveDamageRoot(hit.collider, damagee);
                    if (penetratedRoots.Contains(enemyRoot))
                    {
                        continue;
                    }

                    var mult = damagee is MDamageable md ? md.multiplier.Value : 1f;
                    if (!bestEnemyHits.TryGetValue(enemyRoot, out var existing))
                    {
                        bestEnemyHits[enemyRoot] = (hit, damagee, mult);
                        enemyOrder.Add(enemyRoot);
                    }
                    else if (mult > existing.multiplier)
                    {
                        bestEnemyHits[enemyRoot] = (hit, damagee, mult);
                    }

                    continue;
                }

                // Non-enemy solid hit: apply any enemy penetrations encountered before this wall, then stop on the wall.
                ApplyEnemyPenetrations(enemyOrder, bestEnemyHits, hit.distance);
                solidImpactHit = hit;
                return true;
            }

            ApplyEnemyPenetrations(enemyOrder, bestEnemyHits, float.PositiveInfinity);
            return false;
        }

        private void ApplyEnemyPenetrations(
            List<Transform> enemyOrder,
            Dictionary<Transform, (RaycastHit hit, IMDamage damagee, float multiplier)> bestEnemyHits,
            float maxDistance)
        {
            for (var i = 0; i < enemyOrder.Count; i++)
            {
                var root = enemyOrder[i];
                var entry = bestEnemyHits[root];
                if (entry.hit.distance > maxDistance)
                {
                    continue;
                }

                penetratedRoots.Add(root);
                HitPosition = entry.hit.point;

                if (entry.damagee != null)
                {
                    entry.damagee.HitCollider = entry.hit.collider;
                    TryDamage(entry.damagee, statModifier);
                }

                TryHitEffectProjectile(entry.hit.point, entry.hit.normal, entry.hit.collider.transform, entry.damagee);

                OnRayCastHit.Invoke(entry.hit);
                if (Thrower != null) Thrower.OnHit.Invoke(entry.hit.collider.transform);
                OnHit.Invoke(entry.hit.collider.transform);
                OnHitPosition.Invoke(entry.hit.point);
            }
        }

        private static bool IsEnemyCollider(Collider col)
        {
            if (col == null)
            {
                return false;
            }

            return col.gameObject.layer == LayerMask.NameToLayer("Enemy") ||
                   col.GetComponentInParent<IMDamage>() != null;
        }

        private static Transform ResolveDamageRoot(Collider col, IMDamage damagee)
        {
            if (damagee is MDamageable md)
            {
                if (md.Root != null) return md.Root.transform;
                if (md.stats != null) return md.stats.transform;
                return md.transform;
            }

            var stats = col.GetComponentInParent<Stats>();
            return stats != null ? stats.transform : col.transform.root;
        }
    }
}
