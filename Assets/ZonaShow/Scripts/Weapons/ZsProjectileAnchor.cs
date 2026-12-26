using UnityEngine;

namespace ZonaShow.Weapons
{
    /// <summary>
    /// Keeps a unit-scale (1,1,1) anchor aligned with a weapon's Knot bone so nocked projectiles
    /// maintain identical real-world size across all weapons (even when an FBX rig has 100x or 0.68x bone scale).
    /// </summary>
    [DefaultExecutionOrder(50)]
    [DisallowMultipleComponent]
    public sealed class ZsProjectileAnchor : MonoBehaviour
    {
        [Tooltip("Weapon knot bone whose world position and rotation this anchor follows.")]
        [SerializeField] private Transform targetBone;

        [Tooltip("Optional local position offset applied in weapon root space.")]
        [SerializeField] private Vector3 positionOffset;

        public Transform TargetBone
        {
            get => targetBone;
            set => targetBone = value;
        }

        private void LateUpdate()
        {
            SyncToBone();
        }

        public void SyncToBone()
        {
            if (targetBone == null)
            {
                return;
            }

            transform.position = targetBone.position + (transform.parent != null
                ? transform.parent.TransformVector(positionOffset)
                : positionOffset);
            transform.rotation = targetBone.rotation;
            transform.localScale = Vector3.one;
        }
    }
}
