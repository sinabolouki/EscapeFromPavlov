using System;
using System.Collections.Generic;
using Microsoft.Unity.VisualStudio.Editor;
using UnityEngine;
using UnityEngine.UI;

namespace NPCTextUI
{
    public class NPCTextBoxManager : MonoBehaviour
    {

        public GameObject npcTextItemPrefab;
        public float verticalSpacing = 3.0f;
        private List<NPCTextBoxItem> textItems = new List<NPCTextBoxItem>();

        private String chatHistory = "";

        public static NPCTextBoxManager Instance;
        public float activeTransparency = 0.02f;

        private void Awake()
        {
            if (Instance)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void Update()
        {
            if (textItems.Count == 0)
            {
                Color noColor = GetComponent<UnityEngine.UI.Image>().color;
                noColor.a = 0;
                GetComponent<UnityEngine.UI.Image>().color = noColor;
                return;
            }
            Color newColor = GetComponent<UnityEngine.UI.Image>().color;
            newColor.a = activeTransparency;
            GetComponent<UnityEngine.UI.Image>().color = newColor;

            if (textItems[0] == null)
            {
                textItems.RemoveAt(0);
            }

            if (textItems.Count >= 5)
            {
                Destroy(textItems[0].gameObject);
                textItems.RemoveAt(0);
            }
        }

        private void UpdateTextItemsDesiredPositions()
        {
            if (textItems.Count < 2)
                return;
            for (int i = 0; i < textItems.Count - 1; i++)
            {
                Vector2 newPosition = textItems[i+1].GetUpperPosition() + new Vector2(0, verticalSpacing);
                textItems[i].SetDesiredPos(newPosition);
            }
        }

        public void AddTextBox(String name, String phrase)
        {
            GameObject newItem = Instantiate(
                npcTextItemPrefab,
                new Vector3(0, 0, 0),
                Quaternion.identity,
                transform
            );
            newItem.GetComponent<NPCTextBoxItem>().SetText(name, phrase);
            chatHistory += $"{name.ToUpper()} : {phrase}\n\n";
            textItems.Add(newItem.GetComponent<NPCTextBoxItem>());
        }
    }
}