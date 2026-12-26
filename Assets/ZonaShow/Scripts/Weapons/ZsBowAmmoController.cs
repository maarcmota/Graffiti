using UnityEngine;
using ZsCharacterController;
using ZsCharacterController.Weapons;

namespace ZonaShow.Weapons
{
    public enum ZsBowAmmoMode
    {
        Regular,
        Flash
    }

    /// <summary>
    /// Switches the player's equipped bow projectile between regular PaintBall ammo
    /// and Flash stun/distraction bomb ammo (driven by ChatManager commands).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ZsBowAmmoController : MonoBehaviour
    {
        [Header("Projectile Prefabs")]
        [SerializeField] private GameObject regularProjectilePrefab;
        [SerializeField] private GameObject flashProjectilePrefab;

        private MWeaponManager weaponManager;
        private ZsBowAmmoMode currentMode = ZsBowAmmoMode.Regular;

        public ZsBowAmmoMode CurrentMode => currentMode;
        public GameObject CurrentProjectilePrefab => GetSelectedPrefab();

        private void Awake()
        {
            weaponManager = GetComponent<MWeaponManager>();
        }

        private void OnEnable()
        {
            if (weaponManager == null)
            {
                weaponManager = GetComponent<MWeaponManager>();
            }

            if (weaponManager != null)
            {
                weaponManager.OnEquipWeapon.AddListener(HandleWeaponEquipped);
                weaponManager.OnDuplicateWeaponCollected += HandleDuplicateWeaponCollected;
            }
        }

        private void Start()
        {
            ApplyToActiveBow();
        }

        private void OnDisable()
        {
            if (weaponManager != null)
            {
                weaponManager.OnEquipWeapon.RemoveListener(HandleWeaponEquipped);
                weaponManager.OnDuplicateWeaponCollected -= HandleDuplicateWeaponCollected;
            }
        }

        private void HandleWeaponEquipped(GameObject weaponObject)
        {
            if (weaponObject == null)
            {
                return;
            }

            var bow = weaponObject.GetComponentInChildren<MBow>(true);
            if (bow != null)
            {
                ApplyToBow(bow);
            }
        }

        private void HandleDuplicateWeaponCollected(MWeapon existingWeapon, MWeapon absorbedDuplicate)
        {
            if (ChatManager.Singleton != null && existingWeapon != null)
            {
                ChatManager.Singleton.PostSystemMessage($"Arma duplicada coletada ({existingWeapon.name}) — absorvida (pronta para recarga de munição).");
            }
        }

        public bool TrySetAmmo(string modeName, out string feedback)
        {
            var normalized = (modeName ?? string.Empty).Trim().ToLowerInvariant();

            switch (normalized)
            {
                case "flash":
                    if (flashProjectilePrefab == null)
                    {
                        feedback = "Erro: prefab da bomba de atordoamento (flash) não configurado.";
                        return false;
                    }

                    currentMode = ZsBowAmmoMode.Flash;
                    ApplyToActiveBow();
                    feedback = "Munição: FLASH (bomba de atordoamento — remove a detecção dos inimigos).";
                    return true;

                case "regular":
                    if (regularProjectilePrefab == null)
                    {
                        feedback = "Erro: prefab de paintball regular não configurado.";
                        return false;
                    }

                    currentMode = ZsBowAmmoMode.Regular;
                    ApplyToActiveBow();
                    feedback = "Munição: REGULAR (paintball).";
                    return true;

                default:
                    feedback = "Uso: /ammo flash | /ammo regular";
                    return false;
            }
        }

        private GameObject GetSelectedPrefab()
        {
            return currentMode == ZsBowAmmoMode.Flash ? flashProjectilePrefab : regularProjectilePrefab;
        }

        private void ApplyToActiveBow()
        {
            var bow = FindActiveBow();
            if (bow != null)
            {
                ApplyToBow(bow);
            }
        }

        public MBow FindActiveBow()
        {
            if (weaponManager != null)
            {
                if (weaponManager.Weapon is MBow equippedBow)
                {
                    return equippedBow;
                }

                if (weaponManager.StartWeapon != null)
                {
                    var startBow = weaponManager.StartWeapon.GetComponentInChildren<MBow>(true);
                    if (startBow != null)
                    {
                        return startBow;
                    }
                }
            }

            return GetComponentInChildren<MBow>(true);
        }

        private void ApplyToBow(MBow bow)
        {
            var targetPrefab = GetSelectedPrefab();
            if (bow == null || targetPrefab == null)
            {
                return;
            }

            bow.m_Projectile.UseConstant = true;
            bow.m_Projectile.ConstantValue = targetPrefab;
            bow.ProjectilePool?.Clear();
            bow.DestroyProjectileInstance();

            // If the player is currently aiming with the bow, immediately nock the new projectile type.
            if (bow.IsAiming)
            {
                bow.EquipProjectile();
            }
        }
    }
}
