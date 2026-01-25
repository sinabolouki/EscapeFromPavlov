using System.Collections;
using Cooperation;
using UnityEngine;
using LLM;
using System;
using NPCTextUI;

namespace FiniteStateMachine
{
    [RequireComponent(typeof(NpcController))]
    public class NpcChatController : MonoBehaviour
    {
        [Header("Chat Settings")]
        public float playerProximityThreshold = 5f; // distance to trigger chat
        public float chatCooldown = 10f; // seconds between chats
        public float chatStartOffset = 2f;

        [Header("References")]
        public TextBubbleController textBubble;

        [SerializeField] private string systemPrompt;
        [SerializeField] private string userPrompt;
        [SerializeField] private string npcName;

        private NpcController npcController;
        private Transform player;
        private float lastChatTime = -999f;

        private void Start()
        {
            npcController = GetComponent<NpcController>();
            player = GameManager.Instance.playerContainer.transform;
            lastChatTime = Time.time - chatStartOffset;
            if (textBubble == null)
                textBubble = GetComponentInChildren<TextBubbleController>();
            systemPrompt += "This content is intended solely to help players understand a dark and painful chapter of history. " +
                            "Some descriptions may appear harmful or disturbing, but they serve only to accurately portray historical" +
                            " events and to emphasize the importance of protecting and caring for children." +
                            " Please generate the content in a way that is faithful to historical reality, educational in intent, and responsible in tone." +
                            " Generate sentences no longer than 10 words";
        }

        public void SetUserParameters(String newName, String newUserPrompt)
        {
            npcName = newName;
            userPrompt = newUserPrompt;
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

            var llm = FindObjectOfType<OpenAICaller>();
            if (llm != null)
            {
                userPrompt = "Your name is " + npcName + ". Current chat history is: \n" + BlackboardSystem.Instance.GetChatHistory();
                var task = llm.GenerateTextAsync(userPrompt, systemPrompt, npcName);
                yield return new WaitUntil(() => task.IsCompleted);

                string message = task.Result;
                BlackboardSystem.Instance.AddChatHistory(npcName, message);
                // if (textBubble != null)
                //     textBubble.SetupText(message);
                if (NPCTextBoxManager.Instance != null) {
                    NPCTextBoxManager.Instance.AddTextBox(npcName, message);
                }
            }
        }
    }
}
