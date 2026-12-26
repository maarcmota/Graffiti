using System;
using UnityEngine;
using ZonaShow.Weapons;
using ZsCharacterController;
using ZsCharacterController.Weapons;

namespace ZonaShow.Player
{
    /// <summary>
    /// Tracks the player's current Threat Level (0 = Peaceful, 1 = Non-Lethal, 2 = Lethal, 3 = Explosive)
    /// based on the actively equipped weapon, ammo mode, or grenade.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ZsThreatLevel : MonoBehaviour
    {
        private MWeaponManager weaponManager;
        private ZsBowAmmoController bowAmmoController;
        private ZsPlayerGrenadeController grenadeController;

        public ZsThreatTier CurrentTier { get; private set; } = ZsThreatTier.Peaceful;
        public int CurrentLevelInt => (int)CurrentTier;
        public event Action<ZsThreatTier> OnThreatLevelChanged;

        public string CurrentLabel => GetTierLabel(CurrentTier);

        private void Awake()
        {
            weaponManager = GetComponent<MWeaponManager>();
            bowAmmoController = GetComponent<ZsBowAmmoController>();
            grenadeController = GetComponent<ZsPlayerGrenadeController>();
        }

        private void Start()
        {
            RefreshThreatTier(forceNotify: true);
        }

        private void Update()
        {
            RefreshThreatTier(forceNotify: false);
        }

        public void RefreshThreatTier(bool forceNotify = false)
        {
            var computed = ComputeCurrentTier();
            if (forceNotify || computed != CurrentTier)
            {
                CurrentTier = computed;
                OnThreatLevelChanged?.Invoke(CurrentTier);
            }
        }

        private ZsThreatTier ComputeCurrentTier()
        {
            if (grenadeController == null)
            {
                grenadeController = GetComponent<ZsPlayerGrenadeController>();
            }

            // Actively holding or cooking a grenade = Level 3 (Explosive).
            if (grenadeController != null && (grenadeController.IsGrenadeEquipped || grenadeController.IsCooking))
            {
                return ZsThreatTier.Explosive;
            }

            if (weaponManager == null)
            {
                weaponManager = GetComponent<MWeaponManager>();
            }

            if (weaponManager == null || !weaponManager.WeaponIsActive || weaponManager.Weapon == null)
            {
                return ZsThreatTier.Peaceful;
            }

            var weaponGo = weaponManager.Weapon.gameObject;
            var tag = weaponGo.GetComponentInChildren<ZsWeaponThreatTag>(true);

            if (tag != null)
            {
                if (tag.FlashAmmoDowngradesToNonLethal &&
                    bowAmmoController != null &&
                    bowAmmoController.CurrentMode == ZsBowAmmoMode.Flash)
                {
                    return ZsThreatTier.NonLethal;
                }

                return tag.ThreatTier;
            }

            // Fallback heuristic if an untagged weapon is equipped.
            var lowerName = weaponGo.name.ToLowerInvariant();
            if (lowerName.Contains("grenade") || lowerName.Contains("granada") || lowerName.Contains("bazooka"))
            {
                return ZsThreatTier.Explosive;
            }

            if (lowerName.Contains("slingshot") || lowerName.Contains("estilingue"))
            {
                return ZsThreatTier.NonLethal;
            }

            if (weaponManager.Weapon is MBow && bowAmmoController != null && bowAmmoController.CurrentMode == ZsBowAmmoMode.Flash)
            {
                return ZsThreatTier.NonLethal;
            }

            return weaponManager.Weapon is MShootable ? ZsThreatTier.Lethal : ZsThreatTier.NonLethal;
        }

        public static string GetTierLabel(ZsThreatTier tier)
        {
            return tier switch
            {
                ZsThreatTier.Peaceful => "AMEAÇA 0 — PACÍFICO",
                ZsThreatTier.NonLethal => "AMEAÇA 1 — NÃO LETAL",
                ZsThreatTier.Lethal => "AMEAÇA 2 — LETAL",
                ZsThreatTier.Explosive => "AMEAÇA 3 — EXPLOSIVO",
                _ => "AMEAÇA 0"
            };
        }
    }
}
