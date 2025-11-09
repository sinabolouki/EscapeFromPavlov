using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using FiniteStateMachine;

namespace Cooperation
{
    /// <summary>
    /// Global blackboard used to share information between NPCs.
    /// - Spreads alert after a delay.
    /// - Broadcasts chase state and last known player position.
    /// </summary>
    public class BlackboardSystem : MonoBehaviour
    {
        public static BlackboardSystem Instance { get; private set; }

        [Header("Alert settings")]
        [Tooltip("Delay before global alert spreads to other NPCs.")]
        public float alertSpreadDelay = 5f;

        [Header("Shared player information")]
        public Vector3 lastKnownPlayerPosition;
        public float lastKnownPlayerTime;
        [Tooltip("How long a last known player position is considered valid.")]
        public float lastKnownPlayerTimeout = 10f;

        private readonly List<NpcController> npcs = new List<NpcController>();

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        #region NPC registration

        public void RegisterNpc(NpcController npc)
        {
            if (npc != null && !npcs.Contains(npc))
            {
                npcs.Add(npc);
            }
        }

        public void UnregisterNpc(NpcController npc)
        {
            if (npc != null)
            {
                npcs.Remove(npc);
            }
        }

        #endregion

        #region Reporting

        /// <summary>
        /// Called by an NPC when it enters Alert state.
        /// This will, after a delay, push other NPCs into Alert,
        /// unless they are already in Alert or Chase.
        /// </summary>
        public void ReportAlert(NpcController source)
        {
            if (!isActiveAndEnabled || source == null)
                return;

            StartCoroutine(SpreadAlertAfterDelay(source));
        }

        private IEnumerator SpreadAlertAfterDelay(NpcController source)
        {
            yield return new WaitForSeconds(alertSpreadDelay);

            foreach (var npc in npcs)
            {
                if (npc == null || npc == source)
                    continue;

                if (npc.CurrentState == NpcState.Alert || npc.CurrentState == NpcState.Chase)
                    continue;

                npc.OnGlobalAlert();
            }
        }

        /// <summary>
        /// Called by an NPC when it enters Chase state.
        /// This immediately forces all other NPCs into Chase,
        /// sharing the last known player position.
        /// </summary>
        public void ReportChase(NpcController source, Vector3 playerPos)
        {
            lastKnownPlayerPosition = playerPos;
            lastKnownPlayerTime = Time.time;

            foreach (var npc in npcs)
            {
                if (npc == null || npc == source)
                    continue;

                npc.OnGlobalChase(playerPos);
            }
        }

        #endregion

        #region Helpers

        public bool HasRecentPlayerPosition()
        {
            return Time.time - lastKnownPlayerTime <= lastKnownPlayerTimeout;
        }

        #endregion
    }
}
