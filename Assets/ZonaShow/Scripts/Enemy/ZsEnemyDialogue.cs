using UnityEngine;
using ZonaShow.Player;
using ZonaShow.Weapons;
using ZsCharacterController;

namespace ZonaShow.Enemy
{
    /// <summary>
    /// Allows peaceful dialogue interaction with an enemy when the player is at Threat Level 0 (unarmed)
    /// and the enemy is not currently alerted.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ZsEnemyDialogue : MonoBehaviour
    {
        [Header("Dialogue")]
        [SerializeField] private string speakerName = "Guarda";
        [TextArea(2, 5)]
        [SerializeField] private string dialogueLine = "Circulando, cidadão. Sem confusão por aqui — essa área está sob vigilância.";
        [Min(1f)] [SerializeField] private float interactDistance = 3.2f;

        private ZsEnemyVision enemyVision;
        private Stats enemyStats;
        private Stat healthStat;

        public string SpeakerName => string.IsNullOrWhiteSpace(speakerName) ? "Guarda" : speakerName;
        public string DialogueLine => dialogueLine;
        public float InteractDistance => interactDistance;

        private void Awake()
        {
            enemyVision = GetComponentInChildren<ZsEnemyVision>(true);
            enemyStats = GetComponent<Stats>();
        }

        public bool CanInteract(Transform playerTransform, ZsThreatLevel playerThreat)
        {
            if (playerTransform == null)
            {
                return false;
            }

            if (healthStat == null && enemyStats != null)
            {
                healthStat = enemyStats.Stat_Get("Health");
            }

            if (healthStat != null && healthStat.IsEmpty)
            {
                return false;
            }

            if (enemyVision != null && (enemyVision.IsDead || enemyVision.IsAlerted || enemyVision.IsBlinded))
            {
                return false;
            }

            if (playerThreat != null && playerThreat.CurrentTier != ZsThreatTier.Peaceful)
            {
                return false;
            }

            var delta = playerTransform.position - transform.position;
            delta.y = 0f;
            return delta.sqrMagnitude <= interactDistance * interactDistance;
        }
    }
}
