using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZonaShow.Masks
{
    [Serializable]
    public struct ZsMaskPassiveModifiers
    {
        [Tooltip("Bônus (ou penalidade) fixo na vida máxima do jogador.")]
        public float maxHealthBonus;

        [Range(0.25f, 3f)]
        [Tooltip("Multiplicador na velocidade de animação/movimento (1 = padrão).")]
        public float moveSpeedMultiplier;

        [Range(0.1f, 5f)]
        [Tooltip("Multiplicador no dano recebido pelo jogador (1 = padrão, 0.8 = -20% dano).")]
        public float incomingDamageMultiplier;

        [Range(0.1f, 3f)]
        [Tooltip("Multiplicador no alcance de detecção dos inimigos (1 = padrão, <1 = mais furtivo).")]
        public float detectionRangeMultiplier;

        public static ZsMaskPassiveModifiers Default => new()
        {
            maxHealthBonus = 0f,
            moveSpeedMultiplier = 1f,
            incomingDamageMultiplier = 1f,
            detectionRangeMultiplier = 1f
        };

        public void ClampToSafeRange()
        {
            if (moveSpeedMultiplier <= 0f) moveSpeedMultiplier = 1f;
            if (incomingDamageMultiplier <= 0f) incomingDamageMultiplier = 1f;
            if (detectionRangeMultiplier <= 0f) detectionRangeMultiplier = 1f;

            moveSpeedMultiplier = Mathf.Clamp(moveSpeedMultiplier, 0.25f, 3f);
            incomingDamageMultiplier = Mathf.Clamp(incomingDamageMultiplier, 0.1f, 5f);
            detectionRangeMultiplier = Mathf.Clamp(detectionRangeMultiplier, 0.1f, 3f);
        }

        public string GetSummary()
        {
            var parts = new List<string>(4);

            if (Mathf.Abs(maxHealthBonus) >= 0.01f)
            {
                var sign = maxHealthBonus > 0f ? "+" : string.Empty;
                parts.Add($"{sign}{Mathf.RoundToInt(maxHealthBonus)} Vida Máx");
            }

            if (Mathf.Abs(moveSpeedMultiplier - 1f) >= 0.005f)
            {
                var pct = Mathf.RoundToInt((moveSpeedMultiplier - 1f) * 100f);
                var sign = pct > 0 ? "+" : string.Empty;
                parts.Add($"{sign}{pct}% Velocidade");
            }

            if (Mathf.Abs(incomingDamageMultiplier - 1f) >= 0.005f)
            {
                var pct = Mathf.RoundToInt((incomingDamageMultiplier - 1f) * 100f);
                var sign = pct > 0 ? "+" : string.Empty;
                parts.Add($"{sign}{pct}% Dano Recebido");
            }

            if (Mathf.Abs(detectionRangeMultiplier - 1f) >= 0.005f)
            {
                var pct = Mathf.RoundToInt((detectionRangeMultiplier - 1f) * 100f);
                var sign = pct > 0 ? "+" : string.Empty;
                parts.Add($"{sign}{pct}% Detecção");
            }

            return parts.Count > 0 ? string.Join(", ", parts) : "sem passivas";
        }
    }

    /// <summary>
    /// Data asset describing a single mask (M01, M02, ...): visual prefab attached to the player's head,
    /// world collectable item prefab, socket offsets, and passive stat modifiers.
    /// </summary>
    [CreateAssetMenu(menuName = "ZonaShow/Masks/Mask Definition", fileName = "M01_Mask")]
    public sealed class ZsMaskDefinition : ScriptableObject
    {
        [Header("Identity")]
        [Min(1)]
        [Tooltip("Número sequencial da máscara (ex.: 1 gera M01).")]
        [SerializeField] private int number = 1;

        [Tooltip("ID canônico gerado automaticamente (ex.: M01).")]
        [SerializeField] private string id = "M01";

        [Tooltip("Nome exibido da máscara.")]
        [SerializeField] private string displayName = "Máscara Placeholder";

        [TextArea(2, 4)]
        [SerializeField] private string description;

        [Min(0)]
        [Tooltip("Preço em Níqueis (opcional).")]
        [SerializeField] private int price;

        [Tooltip("Aliases extras aceitos no chat (ex.: cachorro, esfera).")]
        [SerializeField] private string[] extraAliases;

        [Header("Prefabs & Head Attachment")]
        [Tooltip("Prefab visual instanciado dentro do MaskSocket na cabeça do jogador.")]
        [SerializeField] private GameObject equippedVisualPrefab;

        [Tooltip("Prefab coletável do item no mundo (flutuando na PickupSphere).")]
        [SerializeField] private GameObject pickupPrefab;

        [SerializeField] private Vector3 socketLocalPosition = Vector3.zero;
        [SerializeField] private Vector3 socketLocalEulerAngles = Vector3.zero;
        [SerializeField] private Vector3 socketLocalScale = Vector3.one;

        [Tooltip("Oculta o cabelo do personagem enquanto esta máscara estiver equipada.")]
        [SerializeField] private bool hidePlayerHair;

        [Header("Passives")]
        [SerializeField] private ZsMaskPassiveModifiers passives = ZsMaskPassiveModifiers.Default;

        public int Number => Mathf.Max(1, number);
        public string CanonicalId => ZsMaskRegistry.FormatCanonicalId(Number);
        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? CanonicalId : displayName;
        public string Description => description;
        public int Price => Mathf.Max(0, price);
        public string[] ExtraAliases => extraAliases;
        public GameObject EquippedVisualPrefab => equippedVisualPrefab;
        public GameObject PickupPrefab => pickupPrefab;
        public Vector3 SocketLocalPosition => socketLocalPosition;
        public Vector3 SocketLocalEulerAngles => socketLocalEulerAngles;
        public Vector3 SocketLocalScale => socketLocalScale == Vector3.zero ? Vector3.one : socketLocalScale;
        public bool HidePlayerHair => hidePlayerHair;
        public ZsMaskPassiveModifiers Passives => passives;

        private void OnValidate()
        {
            number = Mathf.Max(1, number);
            id = CanonicalId;
            passives.ClampToSafeRange();
            if (socketLocalScale == Vector3.zero)
            {
                socketLocalScale = Vector3.one;
            }
        }

        public string GetPassiveSummary() => passives.GetSummary();
    }
}
