using System.Collections;
using UnityEngine;
using ZonaShow.Enemy;
using ZsCharacterController.Weapons;

namespace ZonaShow.Weapons
{
    /// <summary>
    /// Non-lethal flash distraction projectile activated via '/ammo flash'.
    /// Detonates on impact, spawning a bright flash burst and completely resetting
    /// awareness/detection on all enemies within radius.
    /// </summary>
    [AddComponentMenu("ZonaShow/Weapons/ZS Flash Distraction Projectile")]
    public class ZsFlashProjectile : MProjectile
    {
        [Header("Flash Distraction")]
        [Min(1f)] [SerializeField] private float flashRadius = 18f;
        [Min(0.5f)] [SerializeField] private float blindDuration = 4f;
        [SerializeField] private Color flashColor = new(0.65f, 0.95f, 1f, 1f);
        [Min(0.1f)] [SerializeField] private float vfxDuration = 0.55f;

        private bool detonated;

        protected override void Initialize()
        {
            base.Initialize();
            detonated = false;
        }

        public override void Fire()
        {
            detonated = false;

            if (m_collider != null)
            {
                m_collider.isTrigger = true;
                m_collider.enabled = false;
            }

            base.Fire();
        }

        protected override void OnCollisionEnter(Collision other)
        {
            if (detonated || !enabled || IsInvalid(other.collider))
            {
                return;
            }

            var point = other.contactCount > 0 ? other.GetContact(0).point : transform.position;
            DetonateFlash(point, other.collider.transform);
        }

        protected override void OnTriggerEnter(Collider other)
        {
            // Swept SphereCastAll in FlyingProjectile handles detonation deterministically.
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
            var traveledDistance = 0f;
            var noGravityStep = 0;

            while (!detonated && !HasImpacted && enabled)
            {
                var time = deltatime * step;
                var gravityTime = deltatime * (step - noGravityStep);
                var nextPos = (start + Velocity * time) + (gravityTime * gravityTime * Gravity * 0.5f);

                if (rb == null)
                {
                    transform.position = Prev_pos;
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
                        for (var i = 0; i < hits.Length; i++)
                        {
                            var hit = hits[i];
                            if (hit.collider == null || IsInvalid(hit.collider))
                            {
                                continue;
                            }

                            yield return waitFixed;
                            OnRayCastHit.Invoke(hit);
                            DetonateFlash(hit.point, hit.collider.transform);
                            yield break;
                        }
                    }
                }

                if (FollowTrajectory && dirNorm.sqrMagnitude > 0.0001f)
                {
                    transform.rotation = Quaternion.LookRotation(dirNorm, transform.up);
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

        public void DetonateFlash(Vector3 position, Transform hitTransform = null)
        {
            if (detonated)
            {
                return;
            }

            detonated = true;
            HasImpacted = true;
            HitPosition = position;
            StopAllCoroutines();

            var enemies = FindObjectsByType<ZsEnemyVision>();
            var distractedCount = 0;
            var sqrRadius = flashRadius * flashRadius;

            for (var i = 0; i < enemies.Length; i++)
            {
                var enemy = enemies[i];
                if (enemy == null || !enemy.isActiveAndEnabled)
                {
                    continue;
                }

                if ((enemy.transform.position - position).sqrMagnitude <= sqrRadius)
                {
                    enemy.FlashDistract(blindDuration);
                    distractedCount++;
                }
            }

            SpawnFlashVfx(position);

            if (Thrower != null && hitTransform != null) Thrower.OnHit.Invoke(hitTransform);
            if (hitTransform != null) OnHit.Invoke(hitTransform);
            OnHitPosition.Invoke(position);

            if (ChatManager.Singleton != null)
            {
                ChatManager.Singleton.PostSystemMessage($"Flash detonada! Inimigos despistados: {distractedCount}");
            }

            Destroy(gameObject);
        }

        private void SpawnFlashVfx(Vector3 position)
        {
            var vfxGo = new GameObject("Flash Distraction Burst");
            vfxGo.transform.position = position;
            var burst = vfxGo.AddComponent<ZsFlashBurstVfx>();
            burst.Play(flashColor, flashRadius, vfxDuration);
        }
    }

    /// <summary>Procedural expanding glowing sphere + dynamic light for the flash distraction bomb.</summary>
    public sealed class ZsFlashBurstVfx : MonoBehaviour
    {
        private Light flashLight;
        private Transform sphereTransform;
        private Material sphereMat;
        private Color baseColor;
        private float maxVisualRadius;
        private float duration;
        private float elapsed;

        public void Play(Color color, float effectRadius, float vfxDuration)
        {
            baseColor = color;
            maxVisualRadius = Mathf.Clamp(effectRadius * 0.45f, 2f, 8f);
            duration = Mathf.Max(0.15f, vfxDuration);

            flashLight = gameObject.AddComponent<Light>();
            flashLight.type = LightType.Point;
            flashLight.color = color;
            flashLight.range = Mathf.Max(10f, effectRadius);
            flashLight.intensity = 16f;

            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(sphere.GetComponent<Collider>());
            sphere.transform.SetParent(transform, false);
            sphere.transform.localScale = Vector3.one * 0.4f;
            sphereTransform = sphere.transform;

            var renderer = sphere.GetComponent<MeshRenderer>();
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            if (shader != null)
            {
                sphereMat = new Material(shader);
                if (sphereMat.HasProperty("_BaseColor")) sphereMat.SetColor("_BaseColor", color);
                if (sphereMat.HasProperty("_Color")) sphereMat.SetColor("_Color", color);
                renderer.sharedMaterial = sphereMat;
            }
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            var t = Mathf.Clamp01(elapsed / duration);
            var easeOut = 1f - (1f - t) * (1f - t);

            if (sphereTransform != null)
            {
                var scale = Mathf.Lerp(0.4f, maxVisualRadius, easeOut);
                sphereTransform.localScale = Vector3.one * scale;
            }

            if (flashLight != null)
            {
                flashLight.intensity = Mathf.Lerp(16f, 0f, t);
            }

            if (sphereMat != null)
            {
                var faded = Color.Lerp(baseColor, Color.black, t);
                if (sphereMat.HasProperty("_BaseColor")) sphereMat.SetColor("_BaseColor", faded);
                if (sphereMat.HasProperty("_Color")) sphereMat.SetColor("_Color", faded);
            }

            if (t >= 1f)
            {
                if (sphereMat != null) Destroy(sphereMat);
                Destroy(gameObject);
            }
        }
    }
}
