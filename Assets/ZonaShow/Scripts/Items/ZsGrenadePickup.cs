using UnityEngine;
using ZonaShow.Weapons;

namespace ZonaShow.Items
{
    /// <summary>
    /// Collectable pickup for the PaintBall Grenade (I03 / alias E03).
    /// Walking close to it grants grenades and immediately equips it in the player's hand (Threat Level 3).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ZsGrenadePickup : MonoBehaviour
    {
        [Min(1)] [SerializeField] private int grenadeCount = 3;
        [Min(0.5f)] [SerializeField] private float pickupRadius = 1.35f;

        private ZsPlayerGrenadeController cachedPlayer;
        private float nextSearchTime;
        private bool collected;

        private void Update()
        {
            if (collected)
            {
                return;
            }

            if (cachedPlayer == null && Time.time >= nextSearchTime)
            {
                nextSearchTime = Time.time + 0.4f;
                cachedPlayer = FindAnyObjectByType<ZsPlayerGrenadeController>();
            }

            if (cachedPlayer == null)
            {
                return;
            }

            var delta = cachedPlayer.transform.position - transform.position;
            delta.y = 0f;
            if (delta.sqrMagnitude <= pickupRadius * pickupRadius)
            {
                Collect(cachedPlayer);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (collected || other == null || other.isTrigger)
            {
                return;
            }

            var ctrl = other.GetComponentInParent<ZsPlayerGrenadeController>();
            if (ctrl != null)
            {
                Collect(ctrl);
            }
        }

        private void Collect(ZsPlayerGrenadeController controller)
        {
            if (collected || controller == null)
            {
                return;
            }

            collected = true;
            controller.GrantGrenades(grenadeCount, autoEquip: true);
            Destroy(gameObject);
        }
    }
}
