using System.Collections;
using Cooperation;
using UnityEngine;
using LLM;
using System;
using System.Threading;
using System.Threading.Tasks;
using NPCTextUI;
using TTS;
using Random = UnityEngine.Random;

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

        private static int _isPreviousChatFinished = 1;      // 1 = true, 0 = false
        private static int _isPreviousChaseChatFinished = 1; // 1 = true, 0 = false

        public string[] chasingPhrases =
        {
            "You can't escape me!",
            "I'll catch you!",
            "Running won't help you!",
            "You're not getting away!",
            "I see you there!",
            "He’s over there! ",
            "Don’t let him get away! ",
            "Move! ",
            "Catch him!"
        };

        private void Start()
        {
            llm = GameManager.Instance.GetComponent<OpenAICaller>();
            npcController = GetComponent<NpcController>();
            player = GameManager.Instance.playerContainer.transform;
            if (textBubble == null)
                textBubble = GetComponentInChildren<TextBubbleController>();
            systemPrompt += @"
                        This game project uses fictional reconstruction to examine the historical phenomenon of “Internet Addiction Correction Schools” in mainland China, aiming to encourage critical reflection.
                        
                        You are play an role of NPC who is a staff member working at a closed behavioral correction institution for teenagers. Students are sent here by their parents without meaningful consent. The institution emphasizes discipline, isolation, ideological instruction, and behavioral reform.
                        
                        You need chat with other stuff. Your tone is 狂傲的吹嘘闲聊.

                        Discuss the students’ behavior and “management measures” in not vague and not non-graphic terms. Or discuss something more daily life. You can continue previous topic based on chat history or start a new topic randomly and ignore chat history.
                        
                        Imply severity through atmosphere and language rather than explicit acts.
                        
                        Each response must be between 20–30 English words. Never exceed 30 words. Prefer concision when appropriate.

                        Only response the sentences will say, and not add self name prefix.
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
            if (npcController.CurrentState == NpcState.Chase)
            {
                if (_isPreviousChatFinished == 0)
                    return;
                Interlocked.Exchange(ref _isPreviousChatFinished, 0);
                int index = Random.Range(0, chasingPhrases.Length);
                HandleMessageResult(chasingPhrases[index], "请非常生气地说一句话。", 1);
            }
            else if (npcController.CurrentState == NpcState.Patrol)
            {
                if (_isPreviousChatFinished == 0)
                    return;
                    
                float distanceToPlayer = Vector3.Distance(transform.position, player.position);
                if (distanceToPlayer <= playerProximityThreshold)
                {
                    Interlocked.Exchange(ref _isPreviousChatFinished, 0);
                    StartCoroutine(GenerateAndShowChat());
                }
            }
        }

        private IEnumerator GenerateAndShowChat()
        {
            if (llm != null)
            {
                Debug.Log($"{npcName}, {userPrompt}");
                String contextPrompt = $"Your name is {npcName}. {userPrompt}. Current chat history is: \n" + BlackboardSystem.Instance.GetChatHistory();
                var task = llm.GenerateTextAsync(contextPrompt, systemPrompt, npcName, this);
                yield return new WaitUntil(() => task.IsCompleted);
            }
        }

        public void HandleMessageResult(string message, string instruction = "用自然亲切的闲聊风格叙述。", int priority = 0)
        {
            BlackboardSystem.Instance.AddChatHistory(npcName, message);
            if (textBubble != null)
                textBubble.SetupText("...");
            if (NPCTextBoxManager.Instance != null) {
                NPCTextBoxManager.Instance.AddTextBox(npcName, message);
            }
            if (CosyVoiceWsTTS.Instance != null) {
                StartCoroutine(Speak(message, instruction, voiceID, transform, priority));
            }
            else
            {
                Interlocked.Exchange(ref _isPreviousChaseChatFinished, 1);
                Interlocked.Exchange(ref _isPreviousChatFinished, 1);
            }
        }

        public IEnumerator Speak(string text, string instruction, string voiceId, Transform npcTransform, int priority)
        {
            Task task = CosyVoiceWsTTS.Instance.SpeakAsync(text, instruction, voiceId, npcTransform, priority);

            yield return new WaitUntil(() => task.IsCompleted);

            if (task.Exception != null)
            {
                Debug.LogException(task.Exception);
            }
            Interlocked.Exchange(ref _isPreviousChatFinished, 1);
            Interlocked.Exchange(ref _isPreviousChaseChatFinished, 1);
        }
    }
}