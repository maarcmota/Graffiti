using System.Collections;
using PaintIn3D;
using UnityEngine;
using ZsCharacterController;
using ZsCharacterController.Weapons;

/// <summary>Hooks equipped PaintBall bows (start or collected) and restores projectile painting before firing.</summary>
[DefaultExecutionOrder(1000)]
[DisallowMultipleComponent]
public sealed class PaintBallBowStartup : MonoBehaviour
{
    private MWeaponManager weaponManager;
    private MBow configuredBow;

    private void Start()
    {
        weaponManager = GetComponent<MWeaponManager>();
        if (weaponManager == null)
        {
            Debug.LogError("PaintBallBowStartup requires an MWeaponManager component.", this);
            return;
        }

        weaponManager.OnEquipWeapon.AddListener(HandleWeaponEquipped);

        if (TryInitializeStartBow(weaponManager, out var bow))
        {
            ConfigureBow(bow);
            StartCoroutine(EnsureBowIsEquipped(weaponManager));
        }
        else if (weaponManager.Weapon is MBow activeBow)
        {
            ConfigureBow(activeBow);
        }
    }

    private bool TryInitializeStartBow(MWeaponManager manager, out MBow bow)
    {
        bow = null;

        if (manager.StartWeapon == null || manager.StartWeapon.GetComponent<MBow>() == null)
        {
            return false;
        }

        // The manager schedules its own reset on enable; cancel it before the fallback reset to avoid duplicate bows.
        manager.CancelInvoke(nameof(MWeaponManager.ResetWeaponManager));

        if (manager.Weapon == null)
        {
            manager.ResetWeaponManager();
        }

        bow = manager.Weapon as MBow;
        return bow != null;
    }

    private IEnumerator EnsureBowIsEquipped(MWeaponManager manager)
    {
        for (var frame = 0; frame < 10 && manager != null && !manager.WeaponIsActive; frame++)
        {
            yield return null;
        }

        if (manager != null && !manager.WeaponIsActive)
        {
            manager.Equip_Fast();
        }

        if (manager != null && !manager.WeaponIsActive)
        {
            Debug.LogError("MWeaponManager could not equip the PaintBall bow.", this);
        }
    }

    private void HandleWeaponEquipped(GameObject weaponObject)
    {
        if (weaponObject == null)
        {
            return;
        }

        var bow = weaponObject.GetComponent<MBow>();
        if (bow != null)
        {
            ConfigureBow(bow);
        }
    }

    private void ConfigureBow(MBow bow)
    {
        if (configuredBow == bow)
        {
            return;
        }

        if (configuredBow != null)
        {
            configuredBow.OnBeforeFireProjectile.RemoveListener(PreparePaintProjectile);
        }

        configuredBow = bow;
        if (configuredBow != null)
        {
            configuredBow.OnBeforeFireProjectile.AddListener(PreparePaintProjectile);
        }
    }

    private void OnDestroy()
    {
        if (weaponManager != null)
        {
            weaponManager.OnEquipWeapon.RemoveListener(HandleWeaponEquipped);
        }

        if (configuredBow != null)
        {
            configuredBow.OnBeforeFireProjectile.RemoveListener(PreparePaintProjectile);
        }
    }

    // The bow may keep projectile behaviors disabled while it is nocked; restore painting before MProjectile.Fire().
    private void PreparePaintProjectile(GameObject projectileObject)
    {
        if (projectileObject == null)
        {
            Debug.LogError("The PaintBall bow is about to fire a null projectile.", this);
            return;
        }

        var projectile = projectileObject.GetComponent<MProjectile>();
        if (projectile == null)
        {
            Debug.LogError("The equipped bow is about to fire a projectile without an MProjectile component.", projectileObject);
            return;
        }

        projectile.enabled = true;

        var decal = projectileObject.GetComponent<CwPaintDecal>();
        var painter = projectileObject.GetComponent<PaintBallProjectilePainter>();
        var hitCollisions = projectileObject.GetComponent<CwHitCollisions>();

        if (decal != null)
        {
            decal.enabled = true;
        }

        if (hitCollisions != null)
        {
            hitCollisions.enabled = false;
        }

        if (painter != null)
        {
            painter.enabled = true;
        }
    }
}
