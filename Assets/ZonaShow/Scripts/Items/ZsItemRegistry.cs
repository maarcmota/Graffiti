using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZonaShow.Items
{
    [Serializable]
    public struct ZsItemRegistryEntry
    {
        [Min(1)]
        [Tooltip("Número sequencial do item (ex.: 1 gera I01).")]
        public int number;

        [Tooltip("ID canônico gerado automaticamente (ex.: I01).")]
        public string id;

        [Tooltip("Nome exibido apenas para referência no Inspector e em /item list.")]
        public string displayName;

        [Min(0)]
        [Tooltip("Preço em Níqueis (pode ser 0, conforme GDD).")]
        public int price;

        [Tooltip("Prefab coletável / instanciável do item.")]
        public GameObject prefab;

        [Tooltip("Aliases opcionais aceitos no chat (ex.: e03, granada).")]
        public string[] extraAliases;

        public string CanonicalId => ZsItemRegistry.FormatCanonicalId(Mathf.Max(1, number));
    }

    /// <summary>
    /// Simple ID-only registry for items (I01, I02...).
    /// Normalizes ID variants (1, 01, i1, i01, I01, item1, item_01 -> I01).
    /// </summary>
    [CreateAssetMenu(menuName = "ZonaShow/Items/Item Registry", fileName = "ZsItemRegistry")]
    public sealed class ZsItemRegistry : ScriptableObject
    {
        [SerializeField] private List<ZsItemRegistryEntry> entries = new();

        private Dictionary<string, ZsItemRegistryEntry> canonicalLookup;
        private Dictionary<string, ZsItemRegistryEntry> aliasLookup;

        public IReadOnlyList<ZsItemRegistryEntry> Entries => entries;

        private void OnEnable()
        {
            RebuildLookup();
        }

        private void OnValidate()
        {
            if (entries == null)
            {
                return;
            }

            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (entry.number < 1)
                {
                    entry.number = i + 1;
                }

                entry.id = FormatCanonicalId(entry.number);
                entries[i] = entry;

                if (!seenIds.Add(entry.id))
                {
                    Debug.LogWarning($"[ZsItemRegistry] ID de item duplicado: {entry.id}", this);
                }
            }

            RebuildLookup();
        }

        public static string FormatCanonicalId(int number)
        {
            return $"I{Mathf.Max(1, number):D2}";
        }

        /// <summary>
        /// Normalizes item ID inputs into the canonical format 'I&lt;2+ digits&gt;'.
        /// Examples: "1", "01", "i1", "I01", "it1", "item1", "item_01" -> "I01".
        /// </summary>
        public static bool TryNormalizeId(string rawInput, out string canonicalId)
        {
            canonicalId = null;
            if (string.IsNullOrWhiteSpace(rawInput))
            {
                return false;
            }

            var cleaned = rawInput.Trim().Replace("_", string.Empty).Replace("-", string.Empty).Replace(" ", string.Empty);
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

            if (prefix != "" && prefix != "I" && prefix != "IT" && prefix != "ITEM")
            {
                return false;
            }

            canonicalId = FormatCanonicalId(parsedNumber);
            return true;
        }

        public void RebuildLookup()
        {
            canonicalLookup = new Dictionary<string, ZsItemRegistryEntry>(StringComparer.OrdinalIgnoreCase);
            aliasLookup = new Dictionary<string, ZsItemRegistryEntry>(StringComparer.OrdinalIgnoreCase);
            if (entries == null)
            {
                return;
            }

            for (var i = 0; i < entries.Count; i++)
            {
                var entry = entries[i];
                if (entry.prefab == null)
                {
                    continue;
                }

                var canonical = entry.CanonicalId;
                entry.id = canonical;
                canonicalLookup[canonical] = entry;

                if (entry.extraAliases != null)
                {
                    for (var a = 0; a < entry.extraAliases.Length; a++)
                    {
                        var alias = entry.extraAliases[a];
                        if (!string.IsNullOrWhiteSpace(alias))
                        {
                            aliasLookup[alias.Trim()] = entry;
                        }
                    }
                }
            }
        }

        public bool TryFind(string queryId, out ZsItemRegistryEntry match)
        {
            match = default;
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

            var trimmed = queryId.Trim();
            return aliasLookup.TryGetValue(trimmed, out match);
        }

        public string GetAvailableIdsSummary()
        {
            if (entries == null || entries.Count == 0)
            {
                return "(nenhum item registrado)";
            }

            var list = new List<string>(entries.Count);
            for (var i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (e.prefab == null) continue;
                var label = string.IsNullOrWhiteSpace(e.displayName) ? e.prefab.name : e.displayName;
                list.Add($"{e.CanonicalId} ({label})");
            }

            return string.Join(", ", list);
        }
    }
}
