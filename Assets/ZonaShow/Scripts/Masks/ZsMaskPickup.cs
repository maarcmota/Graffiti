using UnityEngine;

namespace ZonaShow.Masks
{
    /// <summary>
    /// World collectable pickup for a Mask item (M01, M02, ...).
    /// Walking close to it collects the item and attaches the mask to the player's head.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ZsMaskPickup : MonoBehaviour
    {
        [SerializeField] private ZsMaskDefinition maskDefinition;
        [Min(0.4f)] [SerializeField] private float pickupRadius = 1.15f;
        [Min(0f)] [SerializeField] private float spawnGraceSeconds = 0.25f;

        private ZsPlayerMaskController cachedPlayer;
        private float nextSearchTime;
        private float readyTime;
        private bool collected;

        public ZsMaskDefinition MaskDefinition => maskDefinition;

        private void OnEnable()
        {
            readyTime = Time.time + spawnGraceSeconds;
        }

        public void Initialize(ZsMaskDefinition definition)
        {
            maskDefinition = definition;
        }

        private void Update()
        {
            if (collected || Time.time < readyTime || maskDefinition == null)
            {
                return;
            }

            if (cachedPlayer == null && Time.time >= nextSearchTime)
            {
                nextSearchTime = Time.time + 0.35f;
                cachedPlayer = FindAnyObjectByType<ZsPlayerMaskController>();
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
            if (collected || Time.time < readyTime || maskDefinition == null || other == null || other.isTrigger)
            {
                return;
            }

            var controller = other.GetComponentInParent<ZsPlayerMaskController>();
            if (controller != null)
            {
                Collect(controller);
            }
        }

        private void Collect(ZsPlayerMaskController controller)
        {
            if (collected || controller == null || maskDefinition == null)
            {
                return;
            }

            collected = true;
            if (controller.EquipMask(maskDefinition, out var feedback) && ChatManager.Singleton != null)
            {
                ChatManager.Singleton.PostSystemMessage(feedback);
            }

            Destroy(gameObject);
        }
    }
}
