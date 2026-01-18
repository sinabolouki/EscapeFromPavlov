using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using FiniteStateMachine;

namespace Cooperation
{
    /// <summary>
    /// Global blackboard used to share information between all NPCs.
    /// Handles:
    /// - Team-wide alert propagation (after delay)
    /// - Team-wide chase start broadcasting
    /// - Shared "last known player position" updates (cooldown-limited)
    /// </summary>
    public class BlackboardSystem : MonoBehaviour
    {
        public static BlackboardSystem Instance { get; private set; }

        [Header("Alert Settings")]
        [Tooltip("Delay before alert spreads to others.")]
        public float alertSpreadDelay = 5f;

        [Header("Chase Info Settings")]
        [Tooltip("Min time between team chase position updates.")]
        public float chaseInfoUpdateCooldown = 5f;

        [Tooltip("How long last-known-player info stays valid.")]
        public float chaseInfoFreshnessDuration = 10f;

        private readonly List<NpcController> npcs = new List<NpcController>();

        private Vector3 lastKnownPlayerPosition;
        private float lastKnownPlayerTime;

        public Vector3 LastKnownPlayerPosition => lastKnownPlayerPosition;
        public float LastKnownPlayerTime => lastKnownPlayerTime;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
        }

        // Add this inside the BlackboardSystem class
    private void Start()
    {
        // Check for music updates every 0.5 seconds to save performance
        InvokeRepeating(nameof(UpdateMusicState), 0.5f, 0.5f);
    }

    private void UpdateMusicState()
    {
        if (AudioManager.Instance == null) return;

        bool anyAggro = false;
        foreach (var npc in npcs)
        {
            if (npc == null) continue;
        
            // If anyone is chasing or attacking, we want combat music
            if (npc.CurrentState == NpcState.Chase || npc.CurrentState == NpcState.Attack)
            {
                anyAggro = true;
                break;
            }
        }

        AudioManager.Instance.SetCombatMusic(anyAggro);
    }

        #region NPC registration

        public void RegisterNpc(NpcController npc)
        {
            if (npc != null && !npcs.Contains(npc))
                npcs.Add(npc);
        }

        public void UnregisterNpc(NpcController npc)
        {
            if (npc != null)
                npcs.Remove(npc);
        }

        #endregion

        #region Alert broadcasting

        public void ReportAlert(NpcController source)
        {
            if (!isActiveAndEnabled || source == null) return;
            StartCoroutine(SpreadAlertAfterDelay(source));
        }

        private IEnumerator SpreadAlertAfterDelay(NpcController source)
        {
            yield return new WaitForSeconds(alertSpreadDelay);

            foreach (var npc in npcs)
            {
                if (npc == null || npc == source || npc.CurrentState == NpcState.Sleep)
                    continue;

                npc.OnGlobalAlert();
            }
        }

        #endregion

        #region Chase info broadcasting

        public void ReportInitialChase(NpcController source, Vector3 playerPos)
        {
            lastKnownPlayerPosition = playerPos;
            lastKnownPlayerTime = Time.time;

            foreach (var npc in npcs)
            {
                if (npc == null || npc == source || npc.CurrentState == NpcState.Sleep)
                    continue;

                npc.OnGlobalChaseStart(playerPos, lastKnownPlayerTime);
            }
        }

        /// <summary>
        /// Called by NPCs that are currently chasing and see the player.
        /// Throttled updates: at most once per cooldown.
        /// </summary>
        public void ReportPlayerSeen(Vector3 playerPos)
        {
            float now = Time.time;
            if (now - lastKnownPlayerTime < chaseInfoUpdateCooldown)
                return;

            lastKnownPlayerPosition = playerPos;
            lastKnownPlayerTime = now;
        }

        public bool HasFreshChaseInfo()
        {
            if (lastKnownPlayerTime <= 0f) return false;
            return Time.time - lastKnownPlayerTime <= chaseInfoFreshnessDuration;
        }

        #endregion
    }
}
