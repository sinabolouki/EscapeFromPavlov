using System;
using UnityEngine;
using TMPro;

namespace NPCTextUI
{
    public class NPCTextBoxItem : MonoBehaviour
    {

        public float fadeOutTime = 7.5f;
        public float fadeOutSpeed = 0.1f;
        private float lifeTime = 0.0f;
        private float shiftingSpeed = 10.0f;
        private Vector2 desiredPosition = new Vector2(0, 0);

        void Update()
        {
            lifeTime += Time.deltaTime;
            if (lifeTime > fadeOutTime)
            {
                if (GetComponent<TMP_Text>().color.a == 1.0f)
                {
                    Debug.Log($"{name} : Start Fading.");
                }
                Color actualColor = GetComponent<TMP_Text>().color;
                actualColor.a = actualColor.a - fadeOutSpeed * Time.deltaTime;
                GetComponent<TMP_Text>().color = actualColor;
                if (actualColor.a <= 0.0f)
                {
                    Debug.Log($"{name} : Isildur, destroy it!");
                    Destroy(gameObject);
                }
            }
        }

        private void Move()
        {
            Vector2 anchPos = GetComponent<RectTransform>().anchoredPosition;
            if (anchPos.y - desiredPosition.y >= 0.01f)
            {
                GetComponent<RectTransform>().anchoredPosition = new Vector2(
                    anchPos.x,
                    anchPos.y - shiftingSpeed * Time.deltaTime
                );
            } else
            {
                GetComponent<RectTransform>().anchoredPosition = desiredPosition;
            }
        }

        public void SetText(String name, string phrase)
        {
            String overallText = $"{name.ToUpper()}: {phrase}";
            GetComponent<TMP_Text>().text = overallText;
        }

        public void MoveHigher(float verticalShift)
        {
            
            Vector2 actualAnchoredPos = GetComponent<RectTransform>().anchoredPosition;
            Vector2 newAnchoredPos = new Vector2(
                actualAnchoredPos.x,
                actualAnchoredPos.y - verticalShift
            );
            GetComponent<RectTransform>().anchoredPosition = newAnchoredPos;
        }

        public void SetDesiredPos(Vector2 newPositionToReach)
        {
            desiredPosition = newPositionToReach;
        }

        public Vector2 GetUpperPosition()
        {
            Vector2 res = GetComponent<RectTransform>().anchoredPosition;
            res += new Vector2(
                0,
                GetComponent<RectTransform>().rect.height
            );
            return res;
        }
    }
}