using UnityEngine;

public class TextBubbleController : MonoBehaviour
{
    public float textLifeDuration = 7.0f;
    private float textTillInactive = 0.0f;

    void Start()
    {
        this.gameObject.SetActive(false);
    }

    void Update()
    {
        if (textTillInactive > 0.0f)
        {
            textTillInactive -= Time.deltaTime;
            if (textTillInactive <= 0.0f)
            {
                GetComponent<TextMesh>().text = "";
                this.gameObject.SetActive(false);
            }
        }
    }

    public void SetupText(string textToSetup)
    {
        this.gameObject.SetActive(true);
        textTillInactive = textLifeDuration;
        GetComponent<TextMesh>().text = textToSetup;
    }
}
