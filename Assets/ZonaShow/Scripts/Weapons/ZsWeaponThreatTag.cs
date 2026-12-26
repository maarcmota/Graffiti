using UnityEngine;

namespace ZonaShow.Weapons
{
    /// <summary>
    /// Dynamic player threat tiers driven by the currently equipped weapon/gadget.
    /// 0 = Peaceful (unarmed), 1 = Non-Lethal, 2 = Lethal, 3 = Explosive.
    /// </summary>
    public enum ZsThreatTier
    {
        Peaceful = 0,
        NonLethal = 1,
        Lethal = 2,
        Explosive = 3
    }

    /// <summary>
    /// Declares the baseline Threat Tier of a weapon or collectable item prefab.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("ZonaShow/Weapons/ZS Weapon Threat Tag")]
    public sealed class ZsWeaponThreatTag : MonoBehaviour
    {
        [Tooltip("Baseline threat tier when this weapon is actively equipped by the player.")]
        [SerializeField] private ZsThreatTier threatTier = ZsThreatTier.Lethal;

        [Tooltip("If true, switching the bow to '/ammo flash' downgrades this weapon to Non-Lethal (Level 1).")]
        [SerializeField] private bool flashAmmoDowngradesToNonLethal = false;

        public ZsThreatTier ThreatTier => threatTier;
        public bool FlashAmmoDowngradesToNonLethal => flashAmmoDowngradesToNonLethal;

        public void Configure(ZsThreatTier tier, bool downgradeOnFlash)
        {
            threatTier = tier;
            flashAmmoDowngradesToNonLethal = downgradeOnFlash;
        }
    }
}
