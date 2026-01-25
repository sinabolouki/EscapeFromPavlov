using NPCTextUI;
using UnityEngine;

public class TESTNPCTextGameManager : MonoBehaviour
{
    
    public NPCTextBoxManager textManager;

    private float resetTime = 4.0f;
    private float actualTime = 0.0f;
    private int counter = 0;

    // Update is called once per frame
    void Update()
    {
        actualTime += Time.deltaTime;
        if (actualTime > resetTime)
        {
            textManager.AddTextBox(
                $"name {counter}", 
                $"Some sample text with some amounth of unnecessary words, index equals {counter}"
            );
            counter += 1;
            actualTime = 0.0f;
        }
    }
}
