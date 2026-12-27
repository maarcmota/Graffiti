using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using ZonaShow.Player;
using ZsCharacterController;
using ZsCharacterController.Controller;
using ZsCharacterController.Utilities;
using ZsCharacterController.Weapons;

namespace ZonaShow.Weapons
{
    /// <summary>
    /// Handles equipping, aiming with the exact same MDisplayTrajectory + HitPoint + Aim system as the Bow,
    /// cooking (hold Left Mouse Button), and throwing the single-use PaintBall Grenade (I03).
    /// Suppresses unarmed Attack1 (punch) and Block animations while the grenade is equipped.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ZsPlayerGrenadeController : MonoBehaviour, IThrower
    {
        [Header("Grenade Prefab & Throwing")]
        [SerializeField] private GameObject thrownGrenadePrefab;
        [SerializeField] private Transform throwOrigin;
        [Min(0.5f)] [SerializeField] private float fuseDuration = 3.0f;
        [Min(2f)] [SerializeField] private float throwPower = 18f;
        [SerializeField] private float aimUpwardAngle = 10f;
        [SerializeField] private bool infiniteGrenadesInPrototype = false;

        [Header("Trajectory (IThrower -> MDisplayTrajectory)")]
        [SerializeField] private MDisplayTrajectory trajectoryDisplay;
        [SerializeField] private LayerMask trajectoryHitLayers = ~((1 << 2) | (1 << 5) | (1 << 15) | (1 << 20) | (1 << 30));
        [SerializeField] private QueryTriggerInteraction trajectoryTriggerInteraction = QueryTriggerInteraction.Ignore;
        [Min(1f)] [SerializeField] private float aimTurnSpeed = 12f;

        [Header("Controls")]
        [SerializeField] private KeyCode toggleEquipKey = KeyCode.Alpha3;
        [SerializeField] private KeyCode alternateToggleKey = KeyCode.G;

        private const int Attack1ModeId = 1;
        private const int BlockModeId = 9;

        private MAnimal animal;
        private MWeaponManager weaponManager;
        private Aim playerAim;
        private ZsPlayerCombatStatus combatStatus;
        private Transform rightHandBone;
        private GameObject handVisualGo;
        private Material handVisualMat;

        private int grenadeCount;
        private bool isGrenadeEquipped;
        private bool isAiming;
        private bool isCooking;
        private float cookRemaining;
        private bool predictionActive;
        private bool aimActivatedByGrenade;
        private bool modesSuppressed;

        // IThrower implementation consumed directly by ZsCharacterController's MDisplayTrajectory.
        public Vector3 Gravity => Physics.gravity;
        public float AfterDistance { get; set; } = 0f;
        public Vector3 AimOriginPos => GetThrowOrigin();
        public Transform AimOrigin => throwOrigin != null ? throwOrigin : (rightHandBone != null ? rightHandBone : transform);
        public Vector3 Velocity => ComputeThrowVelocity();
        public Action<bool> Predict { get; set; }
        public LayerMask Layer { get => trajectoryHitLayers; set => trajectoryHitLayers = value; }
        public QueryTriggerInteraction TriggerInteraction { get => trajectoryTriggerInteraction; set => trajectoryTriggerInteraction = value; }
        public GameObject Owner => gameObject;

        public int GrenadeCount => grenadeCount;
        public bool HasGrenade => infiniteGrenadesInPrototype || grenadeCount > 0;
        public bool IsGrenadeEquipped => isGrenadeEquipped;
        public bool IsAiming => isAiming;
        public bool IsCooking => isCooking;
        public bool IsTrajectoryVisible => trajectoryDisplay != null && trajectoryDisplay.ShowTrayectory;
        public bool IsHitPointActive => trajectoryDisplay != null && trajectoryDisplay.HitPoint != null && trajectoryDisplay.HitPoint.activeInHierarchy;
        public float CookNormalizedRemaining => isCooking && fuseDuration > 0f
            ? Mathf.Clamp01(cookRemaining / fuseDuration)
            : 0f;
        public float CookSecondsRemaining => isCooking ? Mathf.Max(0f, cookRemaining) : 0f;

        private void Awake()
        {
            animal = GetComponent<MAnimal>();
            weaponManager = GetComponent<MWeaponManager>();
            playerAim = GetComponent<Aim>();
            combatStatus = GetComponent<ZsPlayerCombatStatus>();
            if (trajectoryDisplay == null) trajectoryDisplay = GetComponent<MDisplayTrajectory>();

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

            SetPredictionAndAim(false);
            SetUnarmedAttackModesSuppressed(false);
        }

        private void OnDestroy()
        {
            if (handVisualMat != null) Destroy(handVisualMat);
        }

        public void SetProjectile(GameObject newProjectile)
        {
            thrownGrenadePrefab = newProjectile;
        }

        public void Fire()
        {
            if (isCooking)
            {
                ThrowCookedGrenade();
            }
            else if (isGrenadeEquipped && HasGrenade)
            {
                StartCooking();
                ThrowCookedGrenade();
            }
        }

        public void GrantGrenades(int count = 1, bool autoEquip = true)
        {
            grenadeCount += Mathf.Max(1, count);

            if (autoEquip)
            {
                EquipGrenade();
            }

            if (ChatManager.Singleton != null)
            {
                ChatManager.Singleton.PostSystemMessage(
                    $"Granada PaintBall (I03) equipada! Uso único (x{grenadeCount}). Botão Direito mira trajeto, Botão Esquerdo cozinha e solta para jogar (3 ou G guarda).");
            }
        }

        public void EquipGrenade()
        {
            if (!HasGrenade)
            {
                return;
            }

            if (weaponManager != null && weaponManager.WeaponIsActive)
            {
                weaponManager.UnEquip_Fast();
            }

            isGrenadeEquipped = true;
            isAiming = false;
            isCooking = false;
            cookRemaining = fuseDuration;

            SetUnarmedAttackModesSuppressed(true);
            EnsureHandVisual();
            if (handVisualGo != null) handVisualGo.SetActive(true);
            SetPredictionAndAim(false);
        }

        public void UnequipGrenade()
        {
            isGrenadeEquipped = false;
            isAiming = false;
            isCooking = false;
            cookRemaining = fuseDuration;

            if (handVisualGo != null) handVisualGo.SetActive(false);
            SetPredictionAndAim(false);
            SetUnarmedAttackModesSuppressed(false);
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
                if (isAiming && !isCooking)
                {
                    isAiming = false;
                    SetPredictionAndAim(false);
                }

                return;
            }

            if (HasGrenade && WasToggleKeyPressed())
            {
                if (isGrenadeEquipped) UnequipGrenade();
                else EquipGrenade();
            }

            if (!isGrenadeEquipped)
            {
                if (predictionActive || aimActivatedByGrenade)
                {
                    SetPredictionAndAim(false);
                }

                return;
            }

            // Keep unarmed Attack1/Block suppressed every frame while grenade is equipped so no punch plays.
            if (!modesSuppressed)
            {
                SetUnarmedAttackModesSuppressed(true);
            }

            isAiming = IsAimButtonHeld();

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
                    DetonateInHand();
                    return;
                }

                if (WasThrowButtonUp())
                {
                    ThrowCookedGrenade();
                    return;
                }
            }

            var wantPredict = isGrenadeEquipped && (isAiming || isCooking);
            SetPredictionAndAim(wantPredict);

            if (wantPredict)
            {
                AlignPlayerWithAimCamera();
            }
        }

        public void SetAimingForTest(bool aiming)
        {
            isAiming = aiming && isGrenadeEquipped;
            SetPredictionAndAim(isAiming || isCooking);
            if (isAiming && trajectoryDisplay != null)
            {
                trajectoryDisplay.DisplayTrajectory(AimOriginPos, Velocity);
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
            SetPredictionAndAim(true);
        }

        public GameObject ThrowCookedGrenade()
        {
            if (!isCooking)
            {
                return null;
            }

            var remaining = Mathf.Max(0.05f, cookRemaining);
            isCooking = false;
            ConsumeSingleUseGrenade();

            var spawnPos = GetThrowOrigin();
            var velocity = ComputeThrowVelocity();

            var instance = SpawnGrenadeInstance(spawnPos, velocity, remaining);
            ResetHandColor();
            SetPredictionAndAim(false);

            if (!HasGrenade)
            {
                UnequipGrenade();
            }

            return instance;
        }

        private void DetonateInHand()
        {
            isCooking = false;
            ConsumeSingleUseGrenade();
            ResetHandColor();
            SetPredictionAndAim(false);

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

        private void ConsumeSingleUseGrenade()
        {
            if (!infiniteGrenadesInPrototype)
            {
                grenadeCount = Mathf.Max(0, grenadeCount - 1);
            }
        }

        private void SetPredictionAndAim(bool active)
        {
            if (playerAim != null)
            {
                if (active && !aimActivatedByGrenade)
                {
                    aimActivatedByGrenade = true;
                    playerAim.Active = true;
                }
                else if (!active && aimActivatedByGrenade)
                {
                    aimActivatedByGrenade = false;
                    playerAim.Active = false;
                }
            }

            if (predictionActive != active)
            {
                predictionActive = active;
                Predict?.Invoke(active);
            }
        }

        private void SetUnarmedAttackModesSuppressed(bool suppress)
        {
            if (animal == null)
            {
                return;
            }

            if (suppress)
            {
                animal.Mode_Disable(Attack1ModeId);
                animal.Mode_Disable(BlockModeId);

                if (animal.IsPlayingMode && (animal.ActiveModeID == Attack1ModeId || animal.ActiveModeID == BlockModeId))
                {
                    animal.Mode_Interrupt();
                }

                modesSuppressed = true;
            }
            else if (modesSuppressed)
            {
                animal.Mode_Enable(Attack1ModeId);
                animal.Mode_Enable(BlockModeId);
                modesSuppressed = false;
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

        private Vector3 GetThrowOrigin()
        {
            if (throwOrigin != null)
            {
                return throwOrigin.position;
            }

            if (rightHandBone != null)
            {
                return rightHandBone.position + transform.forward * 0.25f;
            }

            return transform.position + Vector3.up * 1.45f + transform.forward * 0.45f;
        }

        private Vector3 ComputeThrowVelocity()
        {
            var origin = GetThrowOrigin();
            Vector3 dir;

            if (playerAim != null && playerAim.Active && (playerAim.AimPoint - origin).sqrMagnitude > 0.25f)
            {
                dir = (playerAim.AimPoint - origin).normalized;
            }
            else
            {
                var cam = Camera.main;
                dir = cam != null ? cam.transform.forward : transform.forward;
            }

            if (Mathf.Abs(aimUpwardAngle) > 0.01f)
            {
                var rightV = Vector3.Cross(dir, -Gravity);
                if (rightV.sqrMagnitude > 0.001f)
                {
                    dir = Quaternion.AngleAxis(aimUpwardAngle, rightV.normalized) * dir;
                }
            }

            return dir.normalized * throwPower;
        }

        private void AlignPlayerWithAimCamera()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                return;
            }

            var flatForward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            if (flatForward.sqrMagnitude < 0.001f)
            {
                return;
            }

            var targetRot = Quaternion.LookRotation(flatForward.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, aimTurnSpeed * Time.deltaTime);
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

        private static bool IsAimButtonHeld()
        {
            if (Input.GetMouseButton(1)) return true;
            var mouse = Mouse.current;
            return mouse != null && mouse.rightButton.isPressed;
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
