using System;
using System.Collections;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Cooperation;
using FiniteStateMachine;
using Newtonsoft.Json;
using NPCTextUI;
using TTS;
using UnityEngine;

namespace LLM
{
    [Serializable]
    public class ChatCompletionResponse
    {
        public Choice[] choices;
    }

    [Serializable]
    public class Choice
    {
        public Message message;
    }

    [Serializable]
    public class Message
    {
        public string role;
        public string content;
    }

    public class OpenAICaller : MonoBehaviour
    {
        private static readonly HttpClient client = new HttpClient();
        private static string apiKey;
        private const string apiUrl = "https://api.openai.com/v1/chat/completions";
        private const string model = "gpt-5-mini"; // lightweight & fast enough for in-game use
        public bool isPreviousFinished = true;

        private void Awake()
        {
            LoadApiKey();
        }

        private void LoadApiKey()
        {
            if (!string.IsNullOrEmpty(apiKey))
                return;

            try
            {
                // string path = Path.Combine(Application.streamingAssetsPath, "openai_key.txt");
                // read the API key from the root folder
                string path = Path.Combine(Application.dataPath, "../openai_key.txt");
                apiKey = File.ReadAllText(path).Trim();
                client.DefaultRequestHeaders.Clear();
                client.DefaultRequestHeaders.Add("Authorization", $"Bearer {apiKey}");
            }
            catch (Exception e)
            {
                Debug.LogError($"[OpenAICaller] Failed to load API key: {e.Message}");
            }
        }

        /// <summary>
        /// Generates text from the LLM based on a given prompt.
        /// </summary>
        public async Task<string> GenerateTextAsync(string prompt,string systemPrompt, string npcName = "Guard", NpcChatController npcChatController = null)
        {
            try
            {
                var requestBody = new
                {
                    model = model,
                    messages = new object[]
                    {
                        new { role = "system", content = systemPrompt },
                        new { role = "user", content = prompt }
                    }
                };

                string json = JsonConvert.SerializeObject(requestBody);
                var content = new StringContent(json, Encoding.UTF8, "application/json");

                var response = await client.PostAsync(apiUrl, content);
                string responseString = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    Debug.LogError($"[OpenAICaller] API Error: {response.StatusCode}\n{responseString}");
                    return "(...stays silent...)";
                }

                // Deserialize into concrete types instead of dynamic
                ChatCompletionResponse result = JsonConvert.DeserializeObject<ChatCompletionResponse>(responseString);

                if (result?.choices != null && result.choices.Length > 0 && result.choices[0].message != null)
                {
                    string message = result.choices[0].message.content.Trim();
                    Debug.Log($"[LLM] {npcName} says: {message}");
                    HandleMessageResult(message, npcChatController);
                    return message;
                }

                return "(...stays silent...)";
            }
            catch (Exception e)
            {
                Debug.LogError($"[OpenAICaller] Exception: {e.Message}");
                return "(Error getting response)";
            }
        }

        private void HandleMessageResult(string message, NpcChatController npcChatController)
        {
            isPreviousFinished = true;
            BlackboardSystem.Instance.AddChatHistory(npcChatController.npcName, message);
            if (npcChatController.textBubble != null)
                npcChatController.textBubble.SetupText("...");
            if (NPCTextBoxManager.Instance != null) {
                NPCTextBoxManager.Instance.AddTextBox(npcChatController.npcName, message);
            }
            if (CosyVoiceWsTTS.Instance != null) {
                CosyVoiceWsTTS.Instance.Speak(message, "你能否展示狂傲的情绪表达？", npcChatController.voiceID, npcChatController.transform);
            }
        }
    }
}