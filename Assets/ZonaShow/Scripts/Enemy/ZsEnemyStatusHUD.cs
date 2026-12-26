using UnityEngine;
using UnityEngine.UI;
using ZsCharacterController;

namespace ZonaShow.Enemy
{
    /// <summary>
    /// World-space overhead HUD showing enemy Health (top bar) and Vision/Awareness (bottom bar),
    /// billboarded toward the active camera with distance-compensated scaling so both bars remain
    /// readable from far away.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ZsEnemyStatusHUD : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Stats enemyStats;
        [SerializeField] private ZsEnemyVision enemyVision;
        [SerializeField] private Image healthFillImage;
        [SerializeField] private Image awarenessFillImage;
        [SerializeField] private CanvasGroup canvasGroup;

        [Header("Colors")]
        [SerializeField] private Color healthColor = new(0.88f, 0.18f, 0.18f, 1f);
        [SerializeField] private Color awarenessLowColor = new(1f, 0.84f, 0.15f, 1f);
        [SerializeField] private Color awarenessAlertColor = new(1f, 0.28f, 0.05f, 1f);

        [Header("Distance Visibility")]
        [SerializeField] private bool scaleWithDistance = true;
        [Min(0.0005f)] [SerializeField] private float baseWorldScale = 0.006f;
        [Min(1f)] [SerializeField] private float referenceDistance = 6f;
        [Min(0.2f)] [SerializeField] private float minScaleMultiplier = 0.8f;
        [Min(1f)] [SerializeField] private float maxScaleMultiplier = 3.5f;

        [Header("Death")]
        [Min(0f)] [SerializeField] private float hideAfterDeathDelay = 1.5f;

        private const string HealthStatName = "Health";

        private Stat healthStat;
        private float deadTimer;

        private void Awake()
        {
            ResolveReferences();
        }

        private void OnEnable()
        {
            ResolveReferences();
            deadTimer = 0f;

            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
            }

            if (healthFillImage != null)
            {
                healthFillImage.color = healthColor;
            }

            RefreshBars();
        }

        private void LateUpdate()
        {
            UpdateBillboardAndScale();
            RefreshBars();
        }

        private void ResolveReferences()
        {
            var root = transform.parent != null ? transform.parent : transform;

            if (enemyStats == null)
            {
                enemyStats = root.GetComponentInParent<Stats>();
            }

            if (enemyVision == null)
            {
                enemyVision = root.GetComponentInChildren<ZsEnemyVision>(true);
            }

            if (canvasGroup == null)
            {
                canvasGroup = GetComponent<CanvasGroup>();
            }

            if (enemyStats != null && healthStat == null)
            {
                healthStat = enemyStats.Stat_Get(HealthStatName);
            }
        }

        private void UpdateBillboardAndScale()
        {
            var cam = Camera.main;
            if (cam == null && Camera.allCamerasCount > 0)
            {
                cam = Camera.allCameras[0];
            }

            if (cam == null)
            {
                return;
            }

            transform.rotation = cam.transform.rotation;

            if (scaleWithDistance)
            {
                var distance = Vector3.Distance(cam.transform.position, transform.position);
                var multiplier = Mathf.Clamp(distance / Mathf.Max(0.1f, referenceDistance), minScaleMultiplier, maxScaleMultiplier);
                var uniformScale = baseWorldScale * multiplier;
                transform.localScale = new Vector3(uniformScale, uniformScale, uniformScale);
            }
        }

        private void RefreshBars()
        {
            if (healthStat == null && enemyStats != null)
            {
                healthStat = enemyStats.Stat_Get(HealthStatName);
            }

            var healthNormalized = healthStat != null && healthStat.MaxValue > 0f
                ? Mathf.Clamp01(healthStat.Value / healthStat.MaxValue)
                : 1f;

            if (healthFillImage != null)
            {
                healthFillImage.fillAmount = healthNormalized;
            }

            var awareness = enemyVision != null ? Mathf.Clamp01(enemyVision.Awareness01) : 0f;
            if (awarenessFillImage != null)
            {
                awarenessFillImage.fillAmount = awareness;
                awarenessFillImage.color = Color.Lerp(awarenessLowColor, awarenessAlertColor, awareness);
            }

            var isDead = (healthStat != null && healthStat.IsEmpty) || (enemyVision != null && enemyVision.IsDead);
            if (isDead && canvasGroup != null)
            {
                deadTimer += Time.deltaTime;
                if (deadTimer > hideAfterDeathDelay)
                {
                    canvasGroup.alpha = Mathf.MoveTowards(canvasGroup.alpha, 0f, Time.deltaTime * 2f);
                }
            }
        }
    }
}
