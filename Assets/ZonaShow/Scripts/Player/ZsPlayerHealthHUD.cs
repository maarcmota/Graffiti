using TMPro;
using UnityEngine;
using UnityEngine.UI;
using ZonaShow.Weapons;

namespace ZonaShow.Player
{
    /// <summary>
    /// Screen-space HUD displaying:
    /// - Player Health bar + numeric HP + Shield / 5s Spawn Protection indicator
    /// - Threat Level indicator (3 circles/stars + tier label, Levels 0..3)
    /// - Grenade Cooking fuse bar (visible while holding/cooking a grenade)
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ZsPlayerHealthHUD : MonoBehaviour
    {
        [Header("Health & Shield References")]
        [SerializeField] private ZsPlayerCombatStatus playerCombat;
        [SerializeField] private Image healthFillImage;
        [SerializeField] private Image shieldFillImage;
        [SerializeField] private TMP_Text healthLabel;

        [Header("Threat Level References")]
        [SerializeField] private ZsThreatLevel playerThreat;
        [SerializeField] private Image[] threatCircles;
        [SerializeField] private TMP_Text threatLabel;

        [Header("Grenade Cook References")]
        [SerializeField] private ZsPlayerGrenadeController grenadeController;
        [SerializeField] private GameObject cookBarRoot;
        [SerializeField] private Image cookFillImage;
        [SerializeField] private TMP_Text cookLabel;

        [Header("Colors")]
        [SerializeField] private Color healthHighColor = new(0.22f, 0.80f, 0.36f, 1f);
        [SerializeField] private Color healthLowColor = new(0.88f, 0.18f, 0.18f, 1f);
        [SerializeField] private Color shieldBarColor = new(0.25f, 0.88f, 1f, 1f);
        [SerializeField] private Color threatInactiveColor = new(0.24f, 0.26f, 0.30f, 0.85f);
        [SerializeField] private Color threatPeacefulColor = new(0.29f, 0.87f, 0.50f, 1f);
        [SerializeField] private Color threatNonLethalColor = new(0.98f, 0.80f, 0.08f, 1f);
        [SerializeField] private Color threatLethalColor = new(0.98f, 0.57f, 0.24f, 1f);
        [SerializeField] private Color threatExplosiveColor = new(0.94f, 0.27f, 0.27f, 1f);

        private float nextSearchTime;

        private void Awake()
        {
            ResolvePlayer();
        }

        private void LateUpdate()
        {
            if ((playerCombat == null || playerThreat == null || grenadeController == null) && Time.time >= nextSearchTime)
            {
                nextSearchTime = Time.time + 0.5f;
                ResolvePlayer();
            }

            RefreshUI();
        }

        private void ResolvePlayer()
        {
            if (playerCombat == null) playerCombat = FindAnyObjectByType<ZsPlayerCombatStatus>();
            if (playerThreat == null) playerThreat = playerCombat != null
                ? playerCombat.GetComponent<ZsThreatLevel>()
                : FindAnyObjectByType<ZsThreatLevel>();
            if (grenadeController == null) grenadeController = playerCombat != null
                ? playerCombat.GetComponent<ZsPlayerGrenadeController>()
                : FindAnyObjectByType<ZsPlayerGrenadeController>();
        }

        private void RefreshUI()
        {
            RefreshHealthAndShield();
            RefreshThreatLevel();
            RefreshGrenadeCook();
        }

        private void RefreshHealthAndShield()
        {
            if (playerCombat == null)
            {
                return;
            }

            var norm = playerCombat.HealthNormalized;
            if (healthFillImage != null)
            {
                healthFillImage.fillAmount = norm;
                healthFillImage.color = Color.Lerp(healthLowColor, healthHighColor, norm);
            }

            if (healthLabel != null)
            {
                var cur = Mathf.RoundToInt(playerCombat.CurrentHealth);
                var max = Mathf.RoundToInt(playerCombat.MaxHealth);

                if (playerCombat.IsDetectionImmune)
                {
                    healthLabel.text = $"HP {cur}/{max}  [INV {playerCombat.SpawnProtectionRemaining:F1}s]";
                }
                else if (playerCombat.IsShieldActive)
                {
                    healthLabel.text = $"HP {cur} / {max}  [ESCUDO]";
                }
                else
                {
                    healthLabel.text = $"HP {cur} / {max}";
                }
            }

            if (shieldFillImage != null)
            {
                shieldFillImage.fillAmount = playerCombat.ShieldRemainingNormalized;
                shieldFillImage.color = shieldBarColor;
            }
        }

        private void RefreshThreatLevel()
        {
            var tier = playerThreat != null ? playerThreat.CurrentTier : ZsThreatTier.Peaceful;
            var levelInt = (int)tier;
            var activeColor = tier switch
            {
                ZsThreatTier.Peaceful => threatPeacefulColor,
                ZsThreatTier.NonLethal => threatNonLethalColor,
                ZsThreatTier.Lethal => threatLethalColor,
                ZsThreatTier.Explosive => threatExplosiveColor,
                _ => threatPeacefulColor
            };

            if (threatCircles != null)
            {
                for (var i = 0; i < threatCircles.Length; i++)
                {
                    if (threatCircles[i] == null) continue;
                    threatCircles[i].color = i < levelInt ? activeColor : threatInactiveColor;
                }
            }

            if (threatLabel != null)
            {
                threatLabel.text = ZsThreatLevel.GetTierLabel(tier);
                threatLabel.color = activeColor;
            }
        }

        private void RefreshGrenadeCook()
        {
            var cooking = grenadeController != null && grenadeController.IsCooking;
            if (cookBarRoot != null && cookBarRoot.activeSelf != cooking)
            {
                cookBarRoot.SetActive(cooking);
            }

            if (!cooking)
            {
                return;
            }

            var remNorm = grenadeController.CookNormalizedRemaining;
            if (cookFillImage != null)
            {
                cookFillImage.fillAmount = remNorm;
                cookFillImage.color = Color.Lerp(threatExplosiveColor, threatNonLethalColor, remNorm);
            }

            if (cookLabel != null)
            {
                cookLabel.text = $"PAVIO: {grenadeController.CookSecondsRemaining:F1}s";
            }
        }
    }
}
