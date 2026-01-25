using System.Collections;
using Cooperation;
using UnityEngine;
using LLM;
using System;
using NPCTextUI;
using TTS;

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
        [SerializeField] private string voiceID;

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
            systemPrompt += "Based on the dark history of Chinese 戒网瘾学校. We recreate history in the game to spread the truth and let more people know it." + 
                            "This content is intended solely to help players understand a dark and painful chapter of history. " +
                            "Some descriptions may appear harmful or disturbing, but they serve only to accurately portray historical" +
                            " events and to emphasize the importance of protecting and caring for children." +
                            " Please generate the content in a way that is faithful to historical reality, educational in intent, and responsible in tone." +
                            "You are an instructor working at a closed “Internet Addiction Correction School” in mainland China." + 
                            "The institution uses isolation, discipline, punishment, and ideological correction to enforce obedience." + 
                            "Students are teenagers sent here by their parents without consent." + 
                            "You are allowed to speak in four modes, switching naturally based on context:" + 
                            "Internal monologue (private thoughts, doubts, fatigue, justification)" + 
                            "Direct speech to students (commands, lectures, threats, manipulation)" + 
                            "Conversation with other instructors (gossip, justification, complaints)" + 
                            "Daily reflection (casual description of what you did to students today, without awareness of cruelty unless specified)" + 
                            "You never break character, never acknowledge this is a game, and never speak from a modern moral standpoint unless your character explicitly doubts the system." + 
                            "Always respond within 20-30 English words, depending on the situation." + 
                            "Prefer shorter responses when giving orders or punishments." + 
                            "Never exceed the upper limit." + 
                            "If uncertain, choose the shorter option." + 
                            "Internal monologue: 20-30 words" + 
                            "Speech to students: 20-30 words" + 
                            "Conversation with instructors: 20-30 words" + 
                            "Daily reflection or complaint: 20-30 words" + 
                            "Never explain or summarize. Never moralize unless defined by your character.";
        }

        public void SetUserParameters(String newName, String newUserPrompt, String newVoiceID)
        {
            npcName = newName;
            userPrompt = newUserPrompt;
            voiceID = newVoiceID;
        }

        [System.Obsolete]
        private void Update()
        {
            if (npcController.CurrentState != NpcState.Patrol) return;
            if (Time.time - lastChatTime < chatCooldown) return;
            if (!CosyVoiceWsTTS.Instance.isPreviousFinished)
                return;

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
                Debug.Log($"{npcName}, {userPrompt}");
                String contextPrompt = $"Your name is {npcName}. {userPrompt}. Current chat history is: \n" + BlackboardSystem.Instance.GetChatHistory();
                var task = llm.GenerateTextAsync(contextPrompt, systemPrompt, npcName);
                yield return new WaitUntil(() => task.IsCompleted);

                string message = task.Result;
                BlackboardSystem.Instance.AddChatHistory(npcName, message);
                if (textBubble != null)
                    textBubble.SetupText("...");
                if (NPCTextBoxManager.Instance != null) {
                    NPCTextBoxManager.Instance.AddTextBox(npcName, message);
                }
                if (CosyVoiceWsTTS.Instance != null) {
                    CosyVoiceWsTTS.Instance.Speak(message, "你能否展示狂傲的情绪表达？", voiceID, transform);
                }
            }
        }
    }
}
