using System.Collections;
using UnityEngine;
using LLM;

public class LLMTest : MonoBehaviour
{
    private OpenAICaller openAiCaller;
    private bool hasSentRequest = false; // limiter

    [System.Obsolete]
    private void Awake()
    {
        // Make sure OpenAICaller exists in the scene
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
            StartCoroutine(TestLLM());
        }
        else
        {
            Debug.Log("[LLMTest] Skipping request to avoid multiple API calls.");
        }
    }

    private IEnumerator TestLLM()
    {
        string prompt = "You are a medieval castle guard. Say a short line as if chatting with another guard while patrolling.";

        var task = openAiCaller.GenerateTextAsync(prompt, "TestGuard");

        // Wait until the task completes
        yield return new WaitUntil(() => task.IsCompleted);

        string response = task.Result;

        Debug.Log($"[LLMTest] Received: {response}");
    }
}
