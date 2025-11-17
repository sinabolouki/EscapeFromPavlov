using System.Collections;
using UnityEngine;
using LLM;

namespace FiniteStateMachine
{
    [RequireComponent(typeof(NpcController))]
    public class NpcChatController : MonoBehaviour
    {
        [Header("Chat Settings")]
        public float playerProximityThreshold = 5f; // distance to trigger chat
        public float chatCooldown = 10f; // seconds between chats

        [Header("References")]
        public TextBubbleController textBubble;

        private NpcController npcController;
        private Transform player;
        private float lastChatTime = -999f;

        private void Start()
        {
            npcController = GetComponent<NpcController>();
            player = GameManager.Instance.playerContainer.transform;

            if (textBubble == null)
                textBubble = GetComponentInChildren<TextBubbleController>();
        }

        [System.Obsolete]
        private void Update()
        {
            if (npcController.CurrentState != NpcState.Patrol) return;
            if (Time.time - lastChatTime < chatCooldown) return;

            float distanceToPlayer = Vector3.Distance(transform.position, player.position);
            if (distanceToPlayer <= playerProximityThreshold)
            {
                // Trigger chat
                lastChatTime = Time.time;
                StartCoroutine(GenerateAndShowChat());
            }
        }

        [System.Obsolete]
        private IEnumerator GenerateAndShowChat()
        {
            string prompt = $"You are {npcController.name}, a guard patrolling the castle. See a player nearby. Say a short line in guard chatter.";

            var llm = FindObjectOfType<OpenAICaller>();
            if (llm != null)
            {
                var task = llm.GenerateTextAsync(prompt, npcController.name);
                yield return new WaitUntil(() => task.IsCompleted);

                string message = task.Result;

                if (textBubble != null)
                    textBubble.SetupText(message);
            }
        }
    }
}
