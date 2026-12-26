using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using ZonaShow.Enemy;
using ZonaShow.Player;
using ZonaShow.Weapons;
using ZsCharacterController.Controller;

namespace ZonaShow.UI
{
    /// <summary>
    /// Simple single-screen dialogue UI for peaceful (Threat Level 0) enemy interactions.
    /// Shows an '[E] Conversar' prompt when near a peaceful enemy, and opens a single text panel
    /// with an interactive close button (also closable via E or Escape).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ZsSimpleDialogueUI : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] private GameObject promptRoot;
        [SerializeField] private TMP_Text promptLabel;
        [SerializeField] private GameObject dialoguePanelRoot;
        [SerializeField] private TMP_Text speakerNameLabel;
        [SerializeField] private TMP_Text dialogueBodyLabel;
        [SerializeField] private Button closeButton;

        [Header("Input")]
        [SerializeField] private KeyCode interactKey = KeyCode.E;

        private MAnimal playerAnimal;
        private ZsThreatLevel playerThreat;
        private ZsEnemyDialogue activeDialogue;
        private ZsEnemyDialogue nearestCandidate;

        private float nextSearchTime;
        private CursorLockMode previousCursorLock = CursorLockMode.Locked;
        private bool previousCursorVisible;

        public bool IsDialogueOpen => activeDialogue != null && dialoguePanelRoot != null && dialoguePanelRoot.activeSelf;

        private void Awake()
        {
            if (closeButton != null)
            {
                closeButton.onClick.AddListener(CloseDialogue);
            }

            if (promptRoot != null) promptRoot.SetActive(false);
            if (dialoguePanelRoot != null) dialoguePanelRoot.SetActive(false);
        }

        private void OnDestroy()
        {
            if (closeButton != null)
            {
                closeButton.onClick.RemoveListener(CloseDialogue);
            }
        }

        private void OnDisable()
        {
            if (IsDialogueOpen)
            {
                CloseDialogue();
            }
        }

        private void Update()
        {
            if (playerAnimal == null && Time.time >= nextSearchTime)
            {
                nextSearchTime = Time.time + 0.5f;
                ResolvePlayer();
            }

            if (playerAnimal == null)
            {
                return;
            }

            if (IsDialogueOpen)
            {
                // Auto-close if player draws a weapon or enemy becomes alerted/dead.
                if (!activeDialogue.CanInteract(playerAnimal.transform, playerThreat) || WasClosePressed())
                {
                    CloseDialogue();
                }

                return;
            }

            // Do not hijack E while typing in Chat.
            if (IsChatFocused())
            {
                if (promptRoot != null && promptRoot.activeSelf) promptRoot.SetActive(false);
                return;
            }

            nearestCandidate = FindNearestPeacefulDialogue();
            var canShowPrompt = nearestCandidate != null;

            if (promptRoot != null && promptRoot.activeSelf != canShowPrompt)
            {
                promptRoot.SetActive(canShowPrompt);
            }

            if (canShowPrompt)
            {
                if (promptLabel != null)
                {
                    promptLabel.text = $"[E] Conversar com {nearestCandidate.SpeakerName}";
                }

                if (WasInteractPressed())
                {
                    OpenDialogue(nearestCandidate);
                }
            }
        }

        public void OpenDialogue(ZsEnemyDialogue dialogue)
        {
            if (dialogue == null)
            {
                return;
            }

            activeDialogue = dialogue;

            if (promptRoot != null) promptRoot.SetActive(false);
            if (speakerNameLabel != null) speakerNameLabel.text = dialogue.SpeakerName;
            if (dialogueBodyLabel != null) dialogueBodyLabel.text = dialogue.DialogueLine;
            if (dialoguePanelRoot != null) dialoguePanelRoot.SetActive(true);

            previousCursorLock = Cursor.lockState;
            previousCursorVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (playerAnimal != null && playerAnimal.InputSource != null)
            {
                playerAnimal.InputSource.Enable(false);
            }
        }

        public void CloseDialogue()
        {
            activeDialogue = null;

            if (dialoguePanelRoot != null) dialoguePanelRoot.SetActive(false);

            Cursor.lockState = previousCursorLock;
            Cursor.visible = previousCursorVisible;

            if (playerAnimal != null && playerAnimal.InputSource != null)
            {
                playerAnimal.InputSource.Enable(true);
            }
        }

        private ZsEnemyDialogue FindNearestPeacefulDialogue()
        {
            if (playerThreat != null && playerThreat.CurrentTier != ZsThreatTier.Peaceful)
            {
                return null;
            }

            var candidates = FindObjectsByType<ZsEnemyDialogue>();
            ZsEnemyDialogue best = null;
            var bestSqrDist = float.MaxValue;

            for (var i = 0; i < candidates.Length; i++)
            {
                var c = candidates[i];
                if (c == null || !c.isActiveAndEnabled || !c.CanInteract(playerAnimal.transform, playerThreat))
                {
                    continue;
                }

                var sqrDist = (c.transform.position - playerAnimal.transform.position).sqrMagnitude;
                if (sqrDist < bestSqrDist)
                {
                    bestSqrDist = sqrDist;
                    best = c;
                }
            }

            return best;
        }

        private void ResolvePlayer()
        {
            var animals = FindObjectsByType<MAnimal>();
            for (var i = 0; i < animals.Length; i++)
            {
                if (animals[i] != null && animals[i].isPlayer.Value)
                {
                    playerAnimal = animals[i];
                    playerThreat = playerAnimal.GetComponent<ZsThreatLevel>();
                    break;
                }
            }
        }

        private bool WasInteractPressed()
        {
            if (Input.GetKeyDown(interactKey))
            {
                return true;
            }

            var kb = Keyboard.current;
            return interactKey == KeyCode.E && kb != null && kb.eKey.wasPressedThisFrame;
        }

        private bool WasClosePressed()
        {
            if (WasInteractPressed() || Input.GetKeyDown(KeyCode.Escape))
            {
                return true;
            }

            var kb = Keyboard.current;
            return kb != null && kb.escapeKey.wasPressedThisFrame;
        }

        private static bool IsChatFocused()
        {
            var chat = ChatManager.Singleton;
            if (chat == null)
            {
                return false;
            }

            var inputField = chat.GetComponentInParent<Transform>()?.root?.GetComponentInChildren<TMP_InputField>(true);
            return inputField != null && inputField.isFocused;
        }
    }
}
