using TMPro;
using UnityEngine;

public class TextBubbleController : MonoBehaviour
{
    [SerializeField] private TextMeshPro text;
    [SerializeField] private float charSize = 0.3f;
    public float textLifeDuration = 7.0f;

    public float paddingX = 20f;
    public float paddingY = 12f;

    public float maxWidth = 400f; // 气泡最大宽度

    public SpriteRenderer background;
    private float textTillInactive;


    private void Start()
    {
        gameObject.SetActive(false);
    }

    private void Update()
    {
        if (textTillInactive > 0.0f)
        {
            textTillInactive -= Time.deltaTime;
            if (textTillInactive <= 0.0f)
            {
                GetComponent<TextMesh>().text = "";
                gameObject.SetActive(false);
            }
        }
    }

    public void SetupText(string textToSetup)
    {
        gameObject.SetActive(true);
        textTillInactive = textLifeDuration;
        text.text = textToSetup;
        UpdateBubble();
    }

    private void UpdateBubble()
    {
        // 限制文本最大宽度（自动换行）
        text.enableWordWrapping = true;

        // 强制刷新以获得正确 preferred 值
        text.ForceMeshUpdate();

        var textWidth = text.text.Length * charSize * text.fontSize;
        text.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, textWidth);


        // 调整背景大小
        // background.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, textSize.x + paddingX);
        // background.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, textSize.y + paddingY);
        background.drawMode = SpriteDrawMode.Sliced;
        background.size = new Vector2(textWidth + paddingX, charSize * text.fontSize + paddingY);
    }

}