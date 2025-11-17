using System.Collections;
using UnityEngine;
using LLM;

/// <summary>
/// Simple hybrid test for OpenAICaller. Uses real API if available, otherwise falls back to mock responses.
/// </summary>
public class LLMTestHybrid : MonoBehaviour
{
    private OpenAICaller openAiCaller;
    private bool hasSentRequest = false;

    [System.Obsolete]
    private void Awake()
    {
        // Ensure OpenAICaller exists in the scene
        openAiCaller = FindObjectOfType<OpenAICaller>();
        if (openAiCaller == null)
        {
            GameObject go = new GameObject("OpenAICaller");
            openAiCaller = go.AddComponent<OpenAICaller>();
        }
    }

    private void Start()
    {
        if (!hasSentRequest)
        {
            hasSentRequest = true;
            StartCoroutine(RunTest());
        }
        else
        {
            Debug.Log("[LLMTestHybrid] Skipping request to avoid multiple API calls.");
        }
    }

    private IEnumerator RunTest()
    {
        string prompt = "You are a medieval castle guard. Say a short line as if chatting with another guard while patrolling.";

        string response = null;

        // Try calling the real API
        if (openAiCaller != null)
        {
            var task = openAiCaller.GenerateTextAsync(prompt, "TestGuard");
            yield return new WaitUntil(() => task.IsCompleted);

            response = task.Result;

            // Fallback to mock if API failed
            if (response.Contains("stays silent") || response.Contains("Error"))
            {
                Debug.LogWarning("[LLMTestHybrid] API failed or quota exceeded, falling back to mock response.");
                response = GetMockResponse();
            }
        }
        else
        {
            response = GetMockResponse();
        }

        Debug.Log($"[LLMTestHybrid] Received: {response}");
    }

    private string GetMockResponse()
    {
        // Simulate realistic guard chatter
        string[] mockLines = new string[]
        {
            "All quiet on the eastern wall.",
            "Keep your eyes peeled, lads.",
            "Did you hear something over by the gate?",
            "Stay sharp, the night is long.",
            "Another calm night, thankfully."
        };

        return mockLines[Random.Range(0, mockLines.Length)];
    }
}
