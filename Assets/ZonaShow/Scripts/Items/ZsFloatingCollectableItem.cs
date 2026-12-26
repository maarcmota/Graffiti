using UnityEngine;
using ZsCharacterController;
using ZsCharacterController.Controller;
using ZsCharacterController.Weapons;

namespace ZonaShow.Items
{
    /// <summary>
    /// Disables physics simulation on world collectable items, shows the assigned
    /// P_ZS_Item_PickupSphere visual while uncollected, animates a calm sine-wave float
    /// at a consistent height above the floor, and hides the sphere whenever the item is equipped/owned.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ZsFloatingCollectableItem : MonoBehaviour
    {
        public const float DefaultBubbleDiameter = 0.55f;
        public const float DefaultBaseHeightAboveGround = 0.85f;

        [Header("Pickup Sphere")]
        [Tooltip("Nested P_ZS_Item_PickupSphere visual shown while the item is waiting to be collected.")]
        [SerializeField] private GameObject pickupSphereVisual;
        [Tooltip("Leave disabled to let P_ZS_Item_PickupSphere prefab control its own scale.")]
        [SerializeField] private bool enforceStandardBubbleScale = false;
        [Min(0.1f)] [SerializeField] private float standardBubbleDiameter = DefaultBubbleDiameter;

        [Header("Ground Height & Sine Float")]
        [Tooltip("Standard floating center height above the floor surface.")]
        [Min(0.1f)] [SerializeField] private float baseHeightAboveGround = DefaultBaseHeightAboveGround;
        [SerializeField] private LayerMask groundLayers = 1 << 0;
        [Min(0f)] [SerializeField] private float bobAmplitude = 0.10f;
        [Min(0f)] [SerializeField] private float bobFrequency = 1.5f;
        [SerializeField] private float rotateSpeed = 20f;

        private Rigidbody rb;
        private Pickable pickable;
        private MWeapon weapon;
        private Vector3 basePosition;
        private float phaseOffset;
        private bool isFloating = true;

        public bool IsFloating => isFloating;
        public float BaseHeightAboveGround => baseHeightAboveGround;
        public float StandardBubbleDiameter => standardBubbleDiameter;
        public GameObject PickupSphereVisual => pickupSphereVisual;

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            pickable = GetComponent<Pickable>();
            weapon = GetComponent<MWeapon>();
            phaseOffset = Random.Range(0f, Mathf.PI * 2f);
            ApplyStandardBubbleScale();
        }

        private void OnEnable()
        {
            if (rb == null) rb = GetComponent<Rigidbody>();
            if (pickable == null) pickable = GetComponent<Pickable>();
            if (weapon == null) weapon = GetComponent<MWeapon>();

            ApplyStandardBubbleScale();

            if (pickable != null)
            {
                pickable.OnPicked.AddListener(HandlePicked);
                pickable.OnDropped.AddListener(HandleDropped);
            }

            if (IsOwnedOrEquipped())
            {
                EnterCollectedState();
            }
            else
            {
                EnterFloatingState();
            }
        }

        private void OnDisable()
        {
            if (pickable != null)
            {
                pickable.OnPicked.RemoveListener(HandlePicked);
                pickable.OnDropped.RemoveListener(HandleDropped);
            }
        }

        private void OnTransformParentChanged()
        {
            if (IsOwnedOrEquipped())
            {
                EnterCollectedState();
            }
        }

        private void Update()
        {
            if (IsOwnedOrEquipped())
            {
                if (isFloating || (pickupSphereVisual != null && pickupSphereVisual.activeSelf))
                {
                    EnterCollectedState();
                }
                return;
            }

            if (!isFloating)
            {
                EnterFloatingState();
            }

            DisablePhysics();

            var yOffset = Mathf.Sin(Time.time * bobFrequency + phaseOffset) * bobAmplitude;
            transform.position = basePosition + Vector3.up * yOffset;

            if (Mathf.Abs(rotateSpeed) > 0.01f)
            {
                transform.Rotate(Vector3.up, rotateSpeed * Time.deltaTime, Space.World);
            }
        }

        private void LateUpdate()
        {
            if (pickupSphereVisual != null && IsOwnedOrEquipped() && pickupSphereVisual.activeSelf)
            {
                pickupSphereVisual.SetActive(false);
            }
        }

        private void HandlePicked(GameObject picker)
        {
            EnterCollectedState();
        }

        private void HandleDropped(GameObject dropper)
        {
            EnterFloatingState();
        }

        public bool IsOwnedOrEquipped()
        {
            if (pickable != null && pickable.IsPicked)
            {
                return true;
            }

            if (weapon != null && (weapon.IsEquipped || weapon.CurrentOwner != null))
            {
                return true;
            }

            if (transform.parent != null)
            {
                if (transform.parent.GetComponentInParent<MWeaponManager>() != null ||
                    transform.parent.GetComponentInParent<MAnimal>() != null)
                {
                    return true;
                }
            }

            return false;
        }

        private void EnterFloatingState()
        {
            isFloating = true;
            DisablePhysics();
            SnapToStandardGroundHeight();
            basePosition = transform.position;
            ApplyStandardBubbleScale();

            if (pickupSphereVisual != null)
            {
                pickupSphereVisual.SetActive(true);
            }
        }

        private void EnterCollectedState()
        {
            isFloating = false;

            if (pickupSphereVisual != null)
            {
                pickupSphereVisual.SetActive(false);
            }
        }

        private void SnapToStandardGroundHeight()
        {
            var pos = transform.position;
            var rayStart = pos + Vector3.up * 2.5f;
            if (Physics.Raycast(rayStart, Vector3.down, out var hit, 10f, groundLayers, QueryTriggerInteraction.Ignore))
            {
                pos.y = hit.point.y + baseHeightAboveGround;
                transform.position = pos;
            }
        }

        private void ApplyStandardBubbleScale()
        {
            if (!enforceStandardBubbleScale || pickupSphereVisual == null)
            {
                return;
            }

            pickupSphereVisual.transform.localScale = Vector3.one * standardBubbleDiameter;
        }

        private void DisablePhysics()
        {
            if (rb == null)
            {
                return;
            }

            if (!rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.isKinematic = true;
            }

            rb.useGravity = false;
        }
    }
}
