using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;
using ZonaShow.Enemy;
using ZonaShow.Items;
using ZonaShow.Player;
using ZonaShow.Weapons;
using ZsCharacterController.Controller;

public class ChatManager : MonoBehaviour
{
    public static ChatManager Singleton;

    [SerializeField] private ChatMessage chatMessagePrefab;
    [SerializeField] private CanvasGroup chatContent;
    [SerializeField] private TMP_InputField chatInput;
    [SerializeField] private ScrollRect chatScrollRect;

    [Header("Debug Spawner")]
    [SerializeField] private ZsEnemyRegistry enemyRegistry;
    [SerializeField] private ZsItemRegistry itemRegistry;
    [Min(1f)] [SerializeField] private float enemySpawnDistance = 5f;
    [Min(0.5f)] [SerializeField] private float itemSpawnDistance = 2.2f;
    [SerializeField] private LayerMask spawnObstructionLayers = ~((1 << 2) | (1 << 5) | (1 << 15) | (1 << 20) | (1 << 23) | (1 << 30));

    [Header("Controls")]
    [SerializeField] private KeyCode openChatKey = KeyCode.T;
    [SerializeField] private bool lockPlayerInputWhileTyping = true;

    public string playerName = "Player";

    private bool wasInputFocused;
    private int lastSubmitFrame = -1;
    private MAnimal playerAnimal;
    private CursorLockMode previousCursorLock = CursorLockMode.Locked;
    private bool previousCursorVisible;

    private void Awake()
    {
        Singleton = this;

        if (chatScrollRect == null && chatContent != null)
        {
            chatScrollRect = chatContent.GetComponentInParent<ScrollRect>();
        }
    }

    private void OnEnable()
    {
        if (chatInput != null)
        {
            chatInput.onSubmit.AddListener(HandleInputSubmit);
            chatInput.onEndEdit.AddListener(HandleInputEndEdit);
        }
    }

    private void Start()
    {
        if (string.IsNullOrWhiteSpace(playerName))
        {
            playerName = "Player";
        }

        PostSystemMessage("Chat ativo (T digitar, Enter enviar). Comandos: /ammo | /hack health <int> | /enemy <ID> | /item <ID>");
    }

    private void Update()
    {
        if (chatInput == null)
        {
            return;
        }

        var isFocusedNow = chatInput.isFocused;
        var enterPressed = WasEnterPressedThisFrame();
        var escapePressed = WasEscapePressedThisFrame();

        if (!isFocusedNow)
        {
            if (enterPressed && wasInputFocused && lastSubmitFrame != Time.frameCount)
            {
                SubmitCurrentInput(chatInput.text);
            }
            else if (WasOpenChatPressedThisFrame())
            {
                FocusChatInput();
            }
        }
        else
        {
            if (enterPressed && lastSubmitFrame != Time.frameCount)
            {
                SubmitCurrentInput(chatInput.text);
            }
            else if (escapePressed)
            {
                UnfocusChatInput();
            }
        }

        SyncPlayerInputLock(chatInput.isFocused);
    }

    private void OnDisable()
    {
        if (chatInput != null)
        {
            chatInput.onSubmit.RemoveListener(HandleInputSubmit);
            chatInput.onEndEdit.RemoveListener(HandleInputEndEdit);
        }

        SyncPlayerInputLock(false);
    }

    private void HandleInputSubmit(string submittedText)
    {
        if (lastSubmitFrame == Time.frameCount)
        {
            return;
        }

        SubmitCurrentInput(submittedText);
    }

    private void HandleInputEndEdit(string text)
    {
        if (lastSubmitFrame == Time.frameCount)
        {
            return;
        }

        if (WasEnterPressedThisFrame() && !string.IsNullOrWhiteSpace(text))
        {
            SubmitCurrentInput(text);
        }
        else if (chatInput != null && !chatInput.isFocused)
        {
            SyncPlayerInputLock(false);
        }
    }

    private void SubmitCurrentInput(string text)
    {
        lastSubmitFrame = Time.frameCount;

        if (chatInput != null)
        {
            chatInput.text = string.Empty;
        }

        UnfocusChatInput();
        SyncPlayerInputLock(false);

        if (!string.IsNullOrWhiteSpace(text))
        {
            SendChatMessage(text, playerName);
        }
    }

    private bool WasEnterPressedThisFrame()
    {
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            return true;
        }

        var kb = Keyboard.current;
        return kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame);
    }

    private bool WasEscapePressedThisFrame()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            return true;
        }

        var kb = Keyboard.current;
        return kb != null && kb.escapeKey.wasPressedThisFrame;
    }

    private bool WasOpenChatPressedThisFrame()
    {
        if (Input.GetKeyDown(openChatKey))
        {
            return true;
        }

        var kb = Keyboard.current;
        return openChatKey == KeyCode.T && kb != null && kb.tKey.wasPressedThisFrame;
    }

    public void SendChatMessage(string _message, string _fromWho = null)
    {
        if (string.IsNullOrWhiteSpace(_message))
        {
            return;
        }

        var trimmed = _message.Trim();
        var sender = string.IsNullOrWhiteSpace(_fromWho) ? playerName : _fromWho;
        ReceiveChatMessage($"{sender} > {trimmed}");

        TryHandleCommand(trimmed);
    }

    public void PostSystemMessage(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        ReceiveChatMessage($"[Sistema] > {message}");
    }

    private void TryHandleCommand(string message)
    {
        if (!message.StartsWith("/"))
        {
            return;
        }

        var parts = message.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            return;
        }

        var cmd = parts[0];
        var normalizedCmd = cmd.Substring(1);

        if (normalizedCmd.Equals("ammo", System.StringComparison.OrdinalIgnoreCase))
        {
            HandleAmmoCommand(parts);
            return;
        }

        if (normalizedCmd.Equals("hack", System.StringComparison.OrdinalIgnoreCase))
        {
            HandleHackCommand(parts);
            return;
        }

        if (normalizedCmd.Equals("enemy", System.StringComparison.OrdinalIgnoreCase))
        {
            HandleEnemySpawnCommand(parts);
            return;
        }

        if (normalizedCmd.Equals("item", System.StringComparison.OrdinalIgnoreCase))
        {
            HandleItemSpawnCommand(parts);
            return;
        }

        PostSystemMessage($"Comando desconhecido: {cmd}. Use /ammo, /hack health <int>, /enemy <ID> ou /item <ID>.");
    }

    private void HandleAmmoCommand(string[] parts)
    {
        if (parts.Length < 2)
        {
            PostSystemMessage("Uso: /ammo flash | /ammo regular");
            return;
        }

        var controller = FindAnyObjectByType<ZsBowAmmoController>();
        if (controller == null)
        {
            PostSystemMessage("Erro: ZsBowAmmoController não encontrado no jogador.");
            return;
        }

        controller.TrySetAmmo(parts[1], out var feedback);
        PostSystemMessage(feedback);
    }

    private void HandleHackCommand(string[] parts)
    {
        if (parts.Length < 2)
        {
            PostSystemMessage("Uso: /hack health <valor inteiro>");
            return;
        }

        if (parts[1].Equals("health", System.StringComparison.OrdinalIgnoreCase))
        {
            if (parts.Length < 3 || !int.TryParse(parts[2], out var targetHealth))
            {
                PostSystemMessage("Uso: /hack health <valor inteiro> (ex.: /hack health 200)");
                return;
            }

            var playerCombat = FindAnyObjectByType<ZsPlayerCombatStatus>();
            if (playerCombat == null)
            {
                PostSystemMessage("Erro: ZsPlayerCombatStatus não encontrado no jogador.");
                return;
            }

            playerCombat.SetHealthHack(targetHealth);
            PostSystemMessage($"Hack aplicado: vida do jogador = {Mathf.RoundToInt(playerCombat.CurrentHealth)} / {Mathf.RoundToInt(playerCombat.MaxHealth)}.");
            return;
        }

        PostSystemMessage($"Hack desconhecido: {parts[1]}. Disponível: /hack health <valor>");
    }

    private void HandleEnemySpawnCommand(string[] parts)
    {
        if (enemyRegistry == null)
        {
            PostSystemMessage("Erro: ZsEnemyRegistry não configurado no ChatManager.");
            return;
        }

        if (parts.Length < 2 || parts[1].Equals("list", System.StringComparison.OrdinalIgnoreCase))
        {
            PostSystemMessage($"Uso: /enemy <ID>. IDs disponíveis: {enemyRegistry.GetAvailableIdsSummary()}");
            return;
        }

        if (!enemyRegistry.TryFind(parts[1], out var entry))
        {
            PostSystemMessage($"ID '{parts[1]}' não encontrado. Disponíveis: {enemyRegistry.GetAvailableIdsSummary()}");
            return;
        }

        var player = ResolvePlayerAnimal();
        var origin = player != null ? player.transform.position : Vector3.zero;
        var forward = player != null ? Vector3.ProjectOnPlane(player.transform.forward, Vector3.up).normalized : Vector3.forward;
        if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;

        // Avoid spawning inside a wall ahead of the player.
        var desiredDist = enemySpawnDistance;
        var chestOrigin = origin + Vector3.up * 1.1f;
        if (Physics.Raycast(chestOrigin, forward, out var wallHit, desiredDist, spawnObstructionLayers, QueryTriggerInteraction.Ignore))
        {
            desiredDist = Mathf.Max(1.5f, wallHit.distance - 0.8f);
        }

        var spawnPos = origin + forward * desiredDist;
        if (Physics.Raycast(spawnPos + Vector3.up * 3f, Vector3.down, out var groundHit, 10f, spawnObstructionLayers, QueryTriggerInteraction.Ignore))
        {
            spawnPos = groundHit.point;
        }
        else
        {
            spawnPos.y = origin.y;
        }

        var lookBack = origin - spawnPos;
        lookBack.y = 0f;
        var spawnRot = lookBack.sqrMagnitude > 0.01f ? Quaternion.LookRotation(lookBack.normalized, Vector3.up) : Quaternion.identity;

        var charsRoot = GameObject.Find("────────── Characters ──────────");
        var spawned = Instantiate(entry.prefab, spawnPos, spawnRot, charsRoot != null ? charsRoot.transform : null);
        spawned.name = $"{entry.prefab.name} [{entry.id}]";

        var label = string.IsNullOrWhiteSpace(entry.displayName) ? entry.prefab.name : entry.displayName;
        PostSystemMessage($"Inimigo invocado: {entry.CanonicalId} ({label}).");
    }

    private void HandleItemSpawnCommand(string[] parts)
    {
        if (itemRegistry == null)
        {
            PostSystemMessage("Erro: ZsItemRegistry não configurado no ChatManager.");
            return;
        }

        if (parts.Length < 2 || parts[1].Equals("list", System.StringComparison.OrdinalIgnoreCase))
        {
            PostSystemMessage($"Uso: /item <ID>. IDs disponíveis: {itemRegistry.GetAvailableIdsSummary()}");
            return;
        }

        if (!itemRegistry.TryFind(parts[1], out var entry))
        {
            PostSystemMessage($"ID '{parts[1]}' não encontrado. Disponíveis: {itemRegistry.GetAvailableIdsSummary()}");
            return;
        }

        var player = ResolvePlayerAnimal();
        var origin = player != null ? player.transform.position : Vector3.zero;
        var forward = player != null ? Vector3.ProjectOnPlane(player.transform.forward, Vector3.up).normalized : Vector3.forward;
        if (forward.sqrMagnitude < 0.001f) forward = Vector3.forward;

        var desiredDist = itemSpawnDistance;
        var chestOrigin = origin + Vector3.up * 1.1f;
        if (Physics.Raycast(chestOrigin, forward, out var wallHit, desiredDist, spawnObstructionLayers, QueryTriggerInteraction.Ignore))
        {
            desiredDist = Mathf.Max(0.8f, wallHit.distance - 0.5f);
        }

        var spawnPos = origin + forward * desiredDist;
        if (Physics.Raycast(spawnPos + Vector3.up * 3f, Vector3.down, out var groundHit, 10f, spawnObstructionLayers, QueryTriggerInteraction.Ignore))
        {
            spawnPos = groundHit.point + Vector3.up * 0.8f;
        }
        else
        {
            spawnPos.y = origin.y + 0.8f;
        }

        var spawned = Instantiate(entry.prefab, spawnPos, Quaternion.identity);
        spawned.name = $"{entry.prefab.name} [{entry.CanonicalId}]";

        var label = string.IsNullOrWhiteSpace(entry.displayName) ? entry.prefab.name : entry.displayName;
        PostSystemMessage($"Item invocado: {entry.CanonicalId} — {label}.");
    }

    private MAnimal ResolvePlayerAnimal()
    {
        if (playerAnimal != null)
        {
            return playerAnimal;
        }

        var animals = FindObjectsByType<MAnimal>();
        for (var i = 0; i < animals.Length; i++)
        {
            if (animals[i] != null && animals[i].isPlayer.Value)
            {
                playerAnimal = animals[i];
                break;
            }
        }

        return playerAnimal;
    }

    private void FocusChatInput()
    {
        if (chatInput == null)
        {
            return;
        }

        previousCursorLock = Cursor.lockState;
        previousCursorVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        chatInput.ActivateInputField();
        chatInput.Select();
        SyncPlayerInputLock(true);
    }

    private void UnfocusChatInput()
    {
        if (chatInput != null)
        {
            chatInput.DeactivateInputField();
        }

        if (EventSystem.current != null && chatInput != null && EventSystem.current.currentSelectedGameObject == chatInput.gameObject)
        {
            EventSystem.current.SetSelectedGameObject(null);
        }

        Cursor.lockState = previousCursorLock;
        Cursor.visible = previousCursorVisible;
    }

    private void SyncPlayerInputLock(bool isFocused)
    {
        if (!lockPlayerInputWhileTyping || isFocused == wasInputFocused)
        {
            return;
        }

        wasInputFocused = isFocused;

        var animal = ResolvePlayerAnimal();
        if (animal != null && animal.InputSource != null)
        {
            animal.InputSource.Enable(!isFocused);
        }
    }

    private void AddMessage(string msg)
    {
        if (chatMessagePrefab == null || chatContent == null)
        {
            Debug.Log(msg);
            return;
        }

        var cm = Instantiate(chatMessagePrefab, chatContent.transform);
        cm.SetText(msg);

        Canvas.ForceUpdateCanvases();
        if (chatContent.transform is RectTransform contentRt)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(contentRt);
        }

        if (chatScrollRect != null)
        {
            chatScrollRect.verticalNormalizedPosition = 0f;
        }
    }

    private void ReceiveChatMessage(string message)
    {
        var target = Singleton != null ? Singleton : this;
        target.AddMessage(message);
    }
}
