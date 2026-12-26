using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using ZonaShow.Player;
using ZsCharacterController;

namespace ZonaShow.Weapons
{
    /// <summary>
    /// Handles equipping, cooking (hold Left Mouse Button), and throwing the PaintBall Grenade (I03 / alias E03).
    /// Equipping the grenade stows other weapons and raises the player's Threat Level to 3 (Explosive).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ZsPlayerGrenadeController : MonoBehaviour
    {
        [Header("Grenade Prefab & Throwing")]
        [SerializeField] private GameObject thrownGrenadePrefab;
        [Min(0.5f)] [SerializeField] private float fuseDuration = 3.0f;
        [Min(2f)] [SerializeField] private float throwSpeed = 16f;
        [SerializeField] private float upwardArcBoost = 3.2f;
        [SerializeField] private bool infiniteGrenadesInPrototype = true;

        [Header("Controls")]
        [SerializeField] private KeyCode toggleEquipKey = KeyCode.Alpha3;
        [SerializeField] private KeyCode alternateToggleKey = KeyCode.G;

        private MWeaponManager weaponManager;
        private ZsPlayerCombatStatus combatStatus;
        private Transform rightHandBone;
        private GameObject handVisualGo;
        private Material handVisualMat;

        private bool hasGrenadeUnlocked;
        private int grenadeCount;
        private bool isGrenadeEquipped;
        private bool isCooking;
        private float cookRemaining;

        public bool HasGrenade => hasGrenadeUnlocked && (infiniteGrenadesInPrototype || grenadeCount > 0);
        public bool IsGrenadeEquipped => isGrenadeEquipped;
        public bool IsCooking => isCooking;
        public float CookNormalizedRemaining => isCooking && fuseDuration > 0f
            ? Mathf.Clamp01(cookRemaining / fuseDuration)
            : 0f;
        public float CookSecondsRemaining => isCooking ? Mathf.Max(0f, cookRemaining) : 0f;

        private void Awake()
        {
            weaponManager = GetComponent<MWeaponManager>();
            combatStatus = GetComponent<ZsPlayerCombatStatus>();

            var anim = GetComponent<Animator>();
            if (anim != null && anim.isHuman)
            {
                rightHandBone = anim.GetBoneTransform(HumanBodyBones.RightHand);
            }
        }

        private void OnEnable()
        {
            if (weaponManager == null) weaponManager = GetComponent<MWeaponManager>();
            if (weaponManager != null)
            {
                weaponManager.OnEquipWeapon.AddListener(HandleOtherWeaponEquipped);
            }
        }

        private void OnDisable()
        {
            if (weaponManager != null)
            {
                weaponManager.OnEquipWeapon.RemoveListener(HandleOtherWeaponEquipped);
            }
        }

        private void OnDestroy()
        {
            if (handVisualMat != null) Destroy(handVisualMat);
        }

        public void GrantGrenades(int count = 3, bool autoEquip = true)
        {
            hasGrenadeUnlocked = true;
            grenadeCount += Mathf.Max(1, count);

            if (autoEquip)
            {
                EquipGrenade();
            }

            if (ChatManager.Singleton != null)
            {
                ChatManager.Singleton.PostSystemMessage("Granada PaintBall (I03/E03) equipada! Segure Botão Esquerdo para cozinhar e solte para arremessar (3 ou G para guardar).");
            }
        }

        public void EquipGrenade()
        {
            if (!HasGrenade)
            {
                return;
            }

            // Holster/store any currently equipped Malbers weapon so the grenade is cleanly active.
            if (weaponManager != null && weaponManager.WeaponIsActive)
            {
                weaponManager.UnEquip_Fast();
            }

            isGrenadeEquipped = true;
            isCooking = false;
            cookRemaining = fuseDuration;
            EnsureHandVisual();
            if (handVisualGo != null) handVisualGo.SetActive(true);
        }

        public void UnequipGrenade()
        {
            isGrenadeEquipped = false;
            isCooking = false;
            cookRemaining = fuseDuration;

            if (handVisualGo != null) handVisualGo.SetActive(false);
        }

        private void HandleOtherWeaponEquipped(GameObject weaponObject)
        {
            if (weaponObject != null && isGrenadeEquipped)
            {
                UnequipGrenade();
            }
        }

        private void Update()
        {
            if (combatStatus != null && combatStatus.IsDead)
            {
                if (isGrenadeEquipped) UnequipGrenade();
                return;
            }

            if (IsTypingInChatOrUI())
            {
                return;
            }

            if (HasGrenade && WasToggleKeyPressed())
            {
                if (isGrenadeEquipped) UnequipGrenade();
                else EquipGrenade();
            }

            if (!isGrenadeEquipped)
            {
                return;
            }

            // Start cooking when Left Mouse Button is pressed.
            if (!isCooking && WasThrowButtonDown())
            {
                StartCooking();
            }

            if (isCooking)
            {
                cookRemaining -= Time.deltaTime;
                UpdateHandCookPulse();

                if (cookRemaining <= 0f)
                {
                    // Cooked all the way down: explodes right in the player's hand!
                    DetonateInHand();
                }
                else if (WasThrowButtonUp())
                {
                    ThrowCookedGrenade();
                }
            }
        }

        public void StartCooking()
        {
            if (!isGrenadeEquipped || !HasGrenade)
            {
                return;
            }

            isCooking = true;
            cookRemaining = fuseDuration;
        }

        public GameObject ThrowCookedGrenade()
        {
            if (!isCooking)
            {
                return null;
            }

            var remaining = Mathf.Max(0.05f, cookRemaining);
            isCooking = false;
            ConsumeAmmoIfFinite();

            var spawnPos = GetThrowOrigin();
            var throwDir = GetThrowDirection();
            var velocity = throwDir * throwSpeed + Vector3.up * upwardArcBoost;

            var instance = SpawnGrenadeInstance(spawnPos, velocity, remaining);
            ResetHandColor();

            if (!HasGrenade)
            {
                UnequipGrenade();
            }

            return instance;
        }

        private void DetonateInHand()
        {
            isCooking = false;
            ConsumeAmmoIfFinite();
            ResetHandColor();

            var pos = GetThrowOrigin();
            var instance = SpawnGrenadeInstance(pos, Vector3.zero, 0.01f);
            if (instance != null && instance.TryGetComponent<ZsPaintGrenade>(out var g))
            {
                g.Explode();
            }

            if (!HasGrenade)
            {
                UnequipGrenade();
            }
        }

        private GameObject SpawnGrenadeInstance(Vector3 position, Vector3 velocity, float remainingFuse)
        {
            if (thrownGrenadePrefab == null)
            {
                Debug.LogError("[ZsPlayerGrenadeController] thrownGrenadePrefab is not assigned.", this);
                return null;
            }

            var go = Instantiate(thrownGrenadePrefab, position, Quaternion.identity);
            var grenade = go.GetComponent<ZsPaintGrenade>();
            if (grenade != null)
            {
                grenade.ArmAndThrow(velocity, remainingFuse, gameObject);
            }

            return go;
        }

        private void ConsumeAmmoIfFinite()
        {
            if (!infiniteGrenadesInPrototype)
            {
                grenadeCount = Mathf.Max(0, grenadeCount - 1);
            }
        }

        private Vector3 GetThrowOrigin()
        {
            if (rightHandBone != null)
            {
                return rightHandBone.position + transform.forward * 0.35f;
            }

            return transform.position + Vector3.up * 1.45f + transform.forward * 0.55f;
        }

        private Vector3 GetThrowDirection()
        {
            var cam = Camera.main;
            if (cam != null)
            {
                var dir = cam.transform.forward;
                dir.y = Mathf.Clamp(dir.y, -0.35f, 0.65f);
                return dir.normalized;
            }

            return transform.forward;
        }

        private void EnsureHandVisual()
        {
            if (handVisualGo != null)
            {
                return;
            }

            handVisualGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            handVisualGo.name = "Equipped Grenade Visual";
            handVisualGo.layer = 2; // Ignore Raycast
            var handCol = handVisualGo.GetComponent<Collider>();
            if (handCol != null)
            {
                handCol.enabled = false;
                Destroy(handCol);
            }

            var parent = rightHandBone != null ? rightHandBone : transform;
            handVisualGo.transform.SetParent(parent, false);
            handVisualGo.transform.localPosition = rightHandBone != null ? new Vector3(0.04f, 0.06f, 0.02f) : new Vector3(0.35f, 1.3f, 0.45f);
            handVisualGo.transform.localScale = Vector3.one * 0.16f;

            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            if (shader != null)
            {
                handVisualMat = new Material(shader);
                ResetHandColor();
                handVisualGo.GetComponent<MeshRenderer>().sharedMaterial = handVisualMat;
            }
        }

        private void UpdateHandCookPulse()
        {
            if (handVisualMat == null) return;
            var urgency = 1f - CookNormalizedRemaining;
            var freq = Mathf.Lerp(6f, 26f, urgency);
            var pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * freq);
            var col = Color.Lerp(new Color(1f, 0.85f, 0.1f, 1f), new Color(1f, 0.25f, 0.05f, 1f), urgency);
            col = Color.Lerp(col, Color.white, pulse * 0.6f);
            if (handVisualMat.HasProperty("_BaseColor")) handVisualMat.SetColor("_BaseColor", col);
            if (handVisualMat.HasProperty("_Color")) handVisualMat.SetColor("_Color", col);
        }

        private void ResetHandColor()
        {
            if (handVisualMat == null) return;
            var baseCol = new Color(1f, 0.88f, 0.12f, 1f);
            if (handVisualMat.HasProperty("_BaseColor")) handVisualMat.SetColor("_BaseColor", baseCol);
            if (handVisualMat.HasProperty("_Color")) handVisualMat.SetColor("_Color", baseCol);
        }

        private bool WasToggleKeyPressed()
        {
            if (Input.GetKeyDown(toggleEquipKey) || Input.GetKeyDown(alternateToggleKey))
            {
                return true;
            }

            var kb = Keyboard.current;
            return kb != null && (kb.digit3Key.wasPressedThisFrame || kb.gKey.wasPressedThisFrame);
        }

        private static bool WasThrowButtonDown()
        {
            if (Input.GetMouseButtonDown(0)) return true;
            var mouse = Mouse.current;
            return mouse != null && mouse.leftButton.wasPressedThisFrame;
        }

        private static bool WasThrowButtonUp()
        {
            if (Input.GetMouseButtonUp(0)) return true;
            var mouse = Mouse.current;
            return mouse != null && mouse.leftButton.wasReleasedThisFrame;
        }

        private static bool IsTypingInChatOrUI()
        {
            if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null)
            {
                if (EventSystem.current.currentSelectedGameObject.GetComponent<TMPro.TMP_InputField>() != null)
                {
                    return true;
                }
            }

            return Cursor.lockState == CursorLockMode.None && Cursor.visible;
        }
    }
}
