using System;
using UnityEngine;
using ZonaShow.Player;
using ZsCharacterController.Controller;

namespace ZonaShow.Masks
{
    /// <summary>
    /// Attaches/removes mask visual prefabs on the player's head socket and applies/reverts mask passives.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ZsPlayerMaskController : MonoBehaviour
    {
        [Header("Head Socket")]
        [Tooltip("Transform filho do osso da cabeça (R_Head) onde a máscara é acoplada.")]
        [SerializeField] private Transform maskSocket;

        [Tooltip("Opcional: objetos de cabelo ocultados quando a máscara equipada tiver hidePlayerHair ativo.")]
        [SerializeField] private GameObject[] hairObjectsToHide;

        private ZsPlayerCombatStatus combatStatus;
        private MAnimal animal;
        private float baseAnimatorSpeed = 1f;
        private bool capturedBaseAnimatorSpeed;

        public ZsMaskDefinition CurrentMask { get; private set; }
        public GameObject CurrentVisualInstance { get; private set; }
        public bool HasMaskEquipped => CurrentMask != null;
        public Transform MaskSocket => maskSocket;

        public float DetectionRangeMultiplier => CurrentMask != null
            ? Mathf.Clamp(CurrentMask.Passives.detectionRangeMultiplier, 0.1f, 3f)
            : 1f;

        public event Action<ZsMaskDefinition> OnMaskChanged;

        private void Awake()
        {
            combatStatus = GetComponent<ZsPlayerCombatStatus>();
            animal = GetComponent<MAnimal>();

            EnsureMaskSocket();
            EnsureHairObjectsCached();
            CaptureBaseAnimatorSpeed();
        }

        private void OnDestroy()
        {
            if (CurrentVisualInstance != null)
            {
                Destroy(CurrentVisualInstance);
                CurrentVisualInstance = null;
            }
        }

        public bool EquipMask(ZsMaskDefinition mask, out string feedback)
        {
            if (mask == null)
            {
                feedback = "Erro: definição de máscara nula.";
                return false;
            }

            EnsureMaskSocket();
            EnsureHairObjectsCached();
            CaptureBaseAnimatorSpeed();

            if (maskSocket == null)
            {
                feedback = "Erro: MaskSocket / osso da cabeça não encontrado no jogador.";
                return false;
            }

            ClearCurrentVisualAndPassives();

            if (mask.EquippedVisualPrefab != null)
            {
                CurrentVisualInstance = Instantiate(mask.EquippedVisualPrefab, maskSocket, false);
                CurrentVisualInstance.name = $"Mask_{mask.CanonicalId}";
                CurrentVisualInstance.transform.localPosition = mask.SocketLocalPosition;
                CurrentVisualInstance.transform.localRotation = Quaternion.Euler(mask.SocketLocalEulerAngles);
                CurrentVisualInstance.transform.localScale = mask.SocketLocalScale;
                DisableVisualColliders(CurrentVisualInstance);
            }

            CurrentMask = mask;
            ApplyPassives(mask.Passives);
            SetHairHidden(mask.HidePlayerHair);
            OnMaskChanged?.Invoke(CurrentMask);

            feedback = $"Máscara equipada: {mask.CanonicalId} — {mask.DisplayName} ({mask.GetPassiveSummary()}).";
            return true;
        }

        public bool RemoveMask(out string feedback)
        {
            if (CurrentMask == null && CurrentVisualInstance == null)
            {
                feedback = "Nenhuma máscara está equipada no momento.";
                return false;
            }

            var removedLabel = CurrentMask != null
                ? $"{CurrentMask.CanonicalId} — {CurrentMask.DisplayName}"
                : "Máscara atual";

            ClearCurrentVisualAndPassives();
            OnMaskChanged?.Invoke(null);

            feedback = $"Máscara removida: {removedLabel}.";
            return true;
        }

        private void ClearCurrentVisualAndPassives()
        {
            if (CurrentVisualInstance != null)
            {
                Destroy(CurrentVisualInstance);
                CurrentVisualInstance = null;
            }

            CurrentMask = null;
            ApplyPassives(ZsMaskPassiveModifiers.Default);
            SetHairHidden(false);
        }

        private void ApplyPassives(ZsMaskPassiveModifiers passives)
        {
            passives.ClampToSafeRange();

            if (combatStatus != null)
            {
                combatStatus.SetMaskPassives(passives.maxHealthBonus, passives.incomingDamageMultiplier);
            }

            if (animal != null)
            {
                CaptureBaseAnimatorSpeed();
                animal.SetAnimatorSpeed(baseAnimatorSpeed * passives.moveSpeedMultiplier);
            }
        }

        private void CaptureBaseAnimatorSpeed()
        {
            if (capturedBaseAnimatorSpeed || animal == null)
            {
                return;
            }

            baseAnimatorSpeed = animal.AnimatorSpeed.Value > 0.01f ? animal.AnimatorSpeed.Value : 1f;
            capturedBaseAnimatorSpeed = true;
        }

        private void EnsureMaskSocket()
        {
            if (maskSocket != null)
            {
                return;
            }

            // First try finding a pre-wired MaskSocket anywhere in the character hierarchy.
            var transforms = GetComponentsInChildren<Transform>(true);
            for (var i = 0; i < transforms.Length; i++)
            {
                if (transforms[i].name == "MaskSocket")
                {
                    maskSocket = transforms[i];
                    return;
                }
            }

            // Fallback: create MaskSocket under Animator Head bone or R_Head.
            Transform headBone = null;
            var anim = GetComponent<Animator>();
            if (anim != null && anim.isHuman)
            {
                headBone = anim.GetBoneTransform(HumanBodyBones.Head);
            }

            if (headBone == null)
            {
                for (var i = 0; i < transforms.Length; i++)
                {
                    if (transforms[i].name == "R_Head")
                    {
                        headBone = transforms[i];
                        break;
                    }
                }
            }

            if (headBone != null)
            {
                var socketGo = new GameObject("MaskSocket");
                socketGo.transform.SetParent(headBone, false);
                socketGo.transform.position = headBone.position + transform.up * 0.13f;
                socketGo.transform.rotation = transform.rotation;
                maskSocket = socketGo.transform;
            }
        }

        private void EnsureHairObjectsCached()
        {
            if (hairObjectsToHide != null && hairObjectsToHide.Length > 0)
            {
                return;
            }

            var transforms = GetComponentsInChildren<Transform>(true);
            for (var i = 0; i < transforms.Length; i++)
            {
                if (transforms[i].name == "Styles")
                {
                    hairObjectsToHide = new[] { transforms[i].gameObject };
                    return;
                }
            }
        }

        private void SetHairHidden(bool hidden)
        {
            if (hairObjectsToHide == null)
            {
                return;
            }

            for (var i = 0; i < hairObjectsToHide.Length; i++)
            {
                if (hairObjectsToHide[i] != null)
                {
                    hairObjectsToHide[i].SetActive(!hidden);
                }
            }
        }

        private static void DisableVisualColliders(GameObject root)
        {
            if (root == null)
            {
                return;
            }

            var colliders = root.GetComponentsInChildren<Collider>(true);
            for (var i = 0; i < colliders.Length; i++)
            {
                colliders[i].enabled = false;
            }
        }
    }
}
