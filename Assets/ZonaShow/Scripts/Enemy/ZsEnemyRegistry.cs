using System;
using System.Collections.Generic;
using UnityEngine;

namespace ZonaShow.Enemy
{
    public enum ZsEnemyCategory
    {
        Enemy = 0,  // E01, E02... (Inimigos comuns / patrulha / perseguidores)
        Boss = 1,   // B01, B02... (Bosses)
        Camera = 2, // C01, C02... (Câmeras / dispositivos de vigilância)
        Npc = 3     // N01, N02... (NPCs neutros / animais selvagens)
    }

    [Serializable]
    public struct ZsEnemyRegistryEntry
    {
        [Tooltip("Categoria do inimigo/entidade (define a letra do ID canônico: E, B, C ou N).")]
        public ZsEnemyCategory category;

        [Min(1)]
        [Tooltip("Número sequencial dentro da categoria (ex.: 1 gera E01).")]
        public int number;

        [Tooltip("ID canônico gerado automaticamente a partir de Category + Number (ex.: E01).")]
        public string id;

        [Tooltip("Nome amigável exibido no chat e ferramentas de debug.")]
        public string displayName;

        [Tooltip("Apelidos opcionais por nome (ex.: 'basico', 'guarda'). Variantes como 1, e1, e01, en01 são resolvidas automaticamente.")]
        public string[] extraAliases;

        [Tooltip("Prefab a ser instanciado pelo comando /enemy <ID>.")]
        public GameObject prefab;

        public string CanonicalId => ZsEnemyRegistry.FormatCanonicalId(category, Mathf.Max(1, number));
    }

    /// <summary>
    /// Single source of truth mapping canonical enemy IDs (E01, B01, C01, N01...) to prefabs.
    /// Automatically normalizes shorthand/variant inputs (1, 01, e1, e01, en01, en_01, enemy1 -> E01)
    /// without needing to maintain manual alias lists for every entry.
    /// </summary>
    [CreateAssetMenu(menuName = "ZonaShow/Enemy/Enemy Registry", fileName = "ZsEnemyRegistry")]
    public sealed class ZsEnemyRegistry : ScriptableObject
    {
        [SerializeField] private List<ZsEnemyRegistryEntry> entries = new();

        private Dictionary<string, ZsEnemyRegistryEntry> canonicalLookup;
        private Dictionary<string, ZsEnemyRegistryEntry> extraAliasLookup;

        public IReadOnlyList<ZsEnemyRegistryEntry> Entries => entries;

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

                entry.id = FormatCanonicalId(entry.category, entry.number);
                entries[i] = entry;

                if (!seenIds.Add(entry.id))
                {
                    Debug.LogWarning($"[ZsEnemyRegistry] ID canônico duplicado detectado: {entry.id}", this);
                }
            }

            RebuildLookup();
        }

        public static string GetCategoryPrefix(ZsEnemyCategory category)
        {
            return category switch
            {
                ZsEnemyCategory.Enemy => "E",
                ZsEnemyCategory.Boss => "B",
                ZsEnemyCategory.Camera => "C",
                ZsEnemyCategory.Npc => "N",
                _ => "E"
            };
        }

        public static string FormatCanonicalId(ZsEnemyCategory category, int number)
        {
            var clamped = Mathf.Max(1, number);
            return $"{GetCategoryPrefix(category)}{clamped:D2}";
        }

        /// <summary>
        /// Normalizes user/debug inputs into the canonical ID format (&lt;Prefix&gt;&lt;2+ digits&gt;).
        /// Examples:
        ///   "1", "01", "e1", "E01", "en1", "en01", "en_01", "enemy-1" -> "E01"
        ///   "b1", "B01", "boss_1" -> "B01"
        ///   "c1", "cam01", "camera-1" -> "C01"
        ///   "n1", "npc01" -> "N01"
        /// </summary>
        public static bool TryNormalizeId(string rawInput, out string canonicalId)
        {
            canonicalId = null;
            if (string.IsNullOrWhiteSpace(rawInput))
            {
                return false;
            }

            // Strip spaces, underscores and hyphens so "en_01", "EN-01" and "en01" behave identically.
            var cleaned = rawInput.Trim().Replace("_", string.Empty).Replace("-", string.Empty).Replace(" ", string.Empty);
            if (cleaned.Length == 0)
            {
                return false;
            }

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

            var prefixPart = cleaned.Substring(0, firstDigitIndex).ToUpperInvariant();
            var numberPart = cleaned.Substring(firstDigitIndex);

            if (!int.TryParse(numberPart, out var parsedNumber) || parsedNumber < 1)
            {
                return false;
            }

            if (!TryMapPrefixToCategory(prefixPart, out var category))
            {
                return false;
            }

            canonicalId = FormatCanonicalId(category, parsedNumber);
            return true;
        }

        private static bool TryMapPrefixToCategory(string prefixUpper, out ZsEnemyCategory category)
        {
            switch (prefixUpper)
            {
                case "":
                case "E":
                case "EN":
                case "ENEMY":
                    category = ZsEnemyCategory.Enemy;
                    return true;

                case "B":
                case "BS":
                case "BOSS":
                    category = ZsEnemyCategory.Boss;
                    return true;

                case "C":
                case "CAM":
                case "CAMERA":
                    category = ZsEnemyCategory.Camera;
                    return true;

                case "N":
                case "NPC":
                    category = ZsEnemyCategory.Npc;
                    return true;

                default:
                    category = ZsEnemyCategory.Enemy;
                    return false;
            }
        }

        public void RebuildLookup()
        {
            canonicalLookup = new Dictionary<string, ZsEnemyRegistryEntry>(StringComparer.OrdinalIgnoreCase);
            extraAliasLookup = new Dictionary<string, ZsEnemyRegistryEntry>(StringComparer.OrdinalIgnoreCase);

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
                    for (var j = 0; j < entry.extraAliases.Length; j++)
                    {
                        var alias = entry.extraAliases[j];
                        if (!string.IsNullOrWhiteSpace(alias))
                        {
                            extraAliasLookup[alias.Trim()] = entry;
                        }
                    }
                }
            }
        }

        public bool TryFind(string queryId, out ZsEnemyRegistryEntry match)
        {
            match = default;
            if (string.IsNullOrWhiteSpace(queryId))
            {
                return false;
            }

            if (canonicalLookup == null || extraAliasLookup == null)
            {
                RebuildLookup();
            }

            // 1. Canonical normalization path: 1, 01, e1, e01, en01, en_01 -> E01
            if (TryNormalizeId(queryId, out var canonicalId) && canonicalLookup.TryGetValue(canonicalId, out match))
            {
                return true;
            }

            // 2. Fallback to optional named aliases (e.g. "basico", "guarda")
            return extraAliasLookup.TryGetValue(queryId.Trim(), out match);
        }

        public string GetAvailableIdsSummary()
        {
            if (entries == null || entries.Count == 0)
            {
                return "(nenhum inimigo registrado)";
            }

            var list = new List<string>(entries.Count);
            for (var i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                if (e.prefab == null) continue;
                var namePart = string.IsNullOrWhiteSpace(e.displayName) ? e.prefab.name : e.displayName;
                list.Add($"{e.CanonicalId} ({namePart})");
            }

            return string.Join(", ", list);
        }
    }
}
