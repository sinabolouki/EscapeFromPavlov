using UnityEngine;

namespace DefaultNamespace
{
    public class HidingSpotContainer : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer hidingSpotSpriteRenderer;
        [SerializeField] private Sprite spotOpenSprite;
        [SerializeField] private Sprite spotCloseSprite;
        [SerializeField] private GameObject hidingSpotIndicator;

        private Vector3 playerLastPosition;
        
        private bool isEmpty = true;

        public bool CanHide()
        {
            return isEmpty;
        }
        
        public void SetHidingSpotOccupied(bool occupied, GameObject playerGameObject)
        {
            isEmpty = !occupied;
            UpdateHidingSpotVisual();
            if (occupied)
            {
                playerLastPosition = playerGameObject.transform.position;
                playerGameObject.transform.position = hidingSpotSpriteRenderer.transform.position;
            }
            else
            {
                playerGameObject.transform.position = playerLastPosition;
            }
        }

        private void UpdateHidingSpotVisual()
        {
            hidingSpotIndicator.SetActive(isEmpty);
            if (isEmpty)
            {
                hidingSpotSpriteRenderer.sprite = spotOpenSprite;
            }
            else
            {
                hidingSpotSpriteRenderer.sprite = spotCloseSprite;
            }
        }
    }
}