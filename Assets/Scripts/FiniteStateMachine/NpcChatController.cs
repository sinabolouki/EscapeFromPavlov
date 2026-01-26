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

        [Header("References")]
        public TextBubbleController textBubble;

        public string systemPrompt;
        public string userPrompt;
        public string npcName;
        public string voiceID;

        private NpcController npcController;
        private OpenAICaller llm;
        private Transform player;

        private void Start()
        {
            llm = GameManager.Instance.GetComponent<OpenAICaller>();
            npcController = GetComponent<NpcController>();
            player = GameManager.Instance.playerContainer.transform;
            if (textBubble == null)
                textBubble = GetComponentInChildren<TextBubbleController>();
            systemPrompt += @"
                        This project uses fictional reconstruction to examine the historical phenomenon of “Internet Addiction Correction Schools” in mainland China, aiming to encourage critical reflection.
                        
                        You are a staff member working at a closed behavioral correction institution for teenagers. Students are sent here by their parents without meaningful consent. The institution emphasizes discipline, isolation, ideological instruction, and behavioral reform.
                        
                        You need chat with other stuff and reflect your daily work. Your tone is 狂傲的吹嘘闲聊.

                        bureaucratic justification, normalization of institutional practices, discussion of students’ behavior and “management measures” in vague, non-graphic terms.
                        
                        Maintain a restrained, institutional voice. Imply severity through atmosphere and language rather than explicit acts.
                        
                        Each response must be between 20–30 English words. Never exceed 30 words. Prefer concision when appropriate.
                        ";
        }

        public void SetUserParameters(String newName, String newUserPrompt, String newVoiceID)
        {
            npcName = newName;
            userPrompt = newUserPrompt;
            voiceID = newVoiceID;
        }

        private void Update()
        {
            if (npcController.CurrentState != NpcState.Patrol) return;
            // if (Time.time - lastChatTime < chatCooldown) return;
            if (!CosyVoiceWsTTS.Instance.isPreviousFinished)
                return;
            if (!llm.isPreviousFinished) return;
            float distanceToPlayer = Vector3.Distance(transform.position, player.position);
            if (distanceToPlayer <= playerProximityThreshold)
            {
                // Trigger chat
                StartCoroutine(GenerateAndShowChat());
            }
        }

        private IEnumerator GenerateAndShowChat()
        {
            if (llm != null)
            {
                Debug.Log($"{npcName}, {userPrompt}");
                String contextPrompt = $"Your name is {npcName}. {userPrompt}. Current chat history is: \n" + BlackboardSystem.Instance.GetChatHistory();
                llm.isPreviousFinished = false;
                var task = llm.GenerateTextAsync(contextPrompt, systemPrompt, npcName, this);
                yield return new WaitUntil(() => task.IsCompleted);
            }
        }
    }
}