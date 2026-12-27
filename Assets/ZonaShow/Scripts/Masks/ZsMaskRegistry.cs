using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZonaShow.Masks
{
    /// <summary>
    /// ID-based registry for masks (M01, M02, ...).
    /// Normalizes ID variants (1, 01, m1, m01, M01, mask1, mask_01, mascara01 -> M01).
    /// </summary>
    [CreateAssetMenu(menuName = "ZonaShow/Masks/Mask Registry", fileName = "ZsMaskRegistry")]
    public sealed class ZsMaskRegistry : ScriptableObject
    {
        [SerializeField] private List<ZsMaskDefinition> masks = new();

        private Dictionary<string, ZsMaskDefinition> canonicalLookup;
        private Dictionary<string, ZsMaskDefinition> aliasLookup;

        public IReadOnlyList<ZsMaskDefinition> Masks => masks;

        private void OnEnable()
        {
            RebuildLookup();
        }

        private void OnValidate()
        {
            RebuildLookup();
        }

        public static string FormatCanonicalId(int number)
        {
            return $"M{Mathf.Max(1, number):D2}";
        }

        /// <summary>
        /// Normalizes mask ID inputs into the canonical format 'M&lt;2+ digits&gt;'.
        /// Examples: "1", "01", "m1", "M01", "mask1", "mask_01", "mascara1" -> "M01".
        /// </summary>
        public static bool TryNormalizeId(string rawInput, out string canonicalId)
        {
            canonicalId = null;
            if (string.IsNullOrWhiteSpace(rawInput))
            {
                return false;
            }

            var cleaned = rawInput.Trim()
                .Replace("_", string.Empty)
                .Replace("-", string.Empty)
                .Replace(" ", string.Empty);

            var firstDigitIndex = -1;
            for (var i = 0; i < cleaned.Length; i++)
            {
                if (char.IsDigit(cleaned[i]))
                {
                    firstDigitIndex = i;
                    break;
                }
            }

            if (firstDigitIndex < 0)
            {
                return false;
            }

            var prefix = cleaned.Substring(0, firstDigitIndex).ToUpperInvariant();
            var digits = cleaned.Substring(firstDigitIndex);

            if (!int.TryParse(digits, out var parsedNumber) || parsedNumber < 1)
            {
                return false;
            }

            if (prefix != "" && prefix != "M" && prefix != "MSK" && prefix != "MASK" && prefix != "MASCARA")
            {
                return false;
            }

            canonicalId = FormatCanonicalId(parsedNumber);
            return true;
        }

        public void RebuildLookup()
        {
            canonicalLookup = new Dictionary<string, ZsMaskDefinition>(StringComparer.OrdinalIgnoreCase);
            aliasLookup = new Dictionary<string, ZsMaskDefinition>(StringComparer.OrdinalIgnoreCase);

            if (masks == null)
            {
                return;
            }

            for (var i = 0; i < masks.Count; i++)
            {
                var def = masks[i];
                if (def == null)
                {
                    continue;
                }

                var canonical = def.CanonicalId;
                if (canonicalLookup.ContainsKey(canonical))
                {
                    Debug.LogWarning($"[ZsMaskRegistry] ID de máscara duplicado: {canonical}", this);
                }

                canonicalLookup[canonical] = def;

                if (def.ExtraAliases != null)
                {
                    for (var a = 0; a < def.ExtraAliases.Length; a++)
                    {
                        var alias = def.ExtraAliases[a];
                        if (!string.IsNullOrWhiteSpace(alias))
                        {
                            aliasLookup[alias.Trim()] = def;
                        }
                    }
                }
            }
        }

        public bool TryFind(string queryId, out ZsMaskDefinition match)
        {
            match = null;
            if (string.IsNullOrWhiteSpace(queryId))
            {
                return false;
            }

            if (canonicalLookup == null || aliasLookup == null)
            {
                RebuildLookup();
            }

            if (TryNormalizeId(queryId, out var canonicalId) && canonicalLookup.TryGetValue(canonicalId, out match))
            {
                return true;
            }

            return aliasLookup.TryGetValue(queryId.Trim(), out match);
        }

        public string GetAvailableIdsSummary()
        {
            if (masks == null || masks.Count == 0)
            {
                return "(nenhuma máscara registrada)";
            }

            var list = new List<string>(masks.Count);
            for (var i = 0; i < masks.Count; i++)
            {
                var def = masks[i];
                if (def == null) continue;
                list.Add($"{def.CanonicalId} ({def.DisplayName})");
            }

            return list.Count > 0 ? string.Join(", ", list) : "(nenhuma máscara registrada)";
        }
    }
}
