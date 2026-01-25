using UnityEngine;
using UnityEngine.UI;
using Utils;

namespace Minimap
{
    public class MiniMapController : MonoBehaviour
    {
        [SerializeField] private RawImage minimapDarkMaskRawImage;
        [SerializeField] private RawImage minimapRawImage;
        [SerializeField] private int width = 31;
        [SerializeField] private int height = 31;
        [SerializeField] private float minimapImageSize = 280f;
        [SerializeField] private int darkMaskScale = 10;
        [SerializeField] private int soulRevealRange = 1;
        [SerializeField] private RectTransform playerParent;
        [SerializeField] private Image playerPrefab;
        [SerializeField] private Vector2 maximizedSizeDelta;
        [SerializeField] private Vector2 maximizedAnchoredPosition;
        [SerializeField] private Vector2 maximizedAnchorMin;
        [SerializeField] private Vector2 maximizedAnchorMax;

        private Texture2D _minimapDarkMaskTexture;
        private PlayerContainer _player;
        private RectTransform _minimapPlayer;
        private RectTransform _minimapTransform;

        private Vector2 _minimizedSizeDelta;
        private Vector2 _minimizedAnchoredPosition;
        private Vector2 _minimizedAnchorMin;
        private Vector2 _minimizedAnchorMax;
        private float _instanceSize;

        #region Singleton

        public static MiniMapController Instance { get; private set; }

        private void Awake()
        {
            if (Instance) return;
            Instance = this;
        }

        #endregion
        
        private void Update()
        {
            if (!_player) return;
            var playerPos = _player.transform.position / Consts.MapScale;
            SetPrefabPos(_minimapPlayer, playerPos);
            UpdateDarkMask(playerPos);

        }

        public void SetMinimapTexture(Texture2D texture)
        {
            minimapRawImage.texture = texture;
        }

        public void InitializeMinimapDarkMask(PlayerContainer player)
        {
            _player = player;

            var playerPos = player.transform.position / Consts.MapScale;
            _minimapPlayer = Instantiate(playerPrefab, playerParent).transform as RectTransform;
            SetPrefabPos(_minimapPlayer, playerPos);
            _minimapDarkMaskTexture = new Texture2D(width * darkMaskScale, height * darkMaskScale);
            for (int x = 0; x < width * darkMaskScale; x++)
                for (int y = 0; y < height * darkMaskScale; y++)
                    _minimapDarkMaskTexture.SetPixel(x, y, new Color(0, 0, 0, 1));

            UpdateDarkMask(playerPos);
            _minimapDarkMaskTexture.filterMode = FilterMode.Point;
            minimapDarkMaskRawImage.texture = _minimapDarkMaskTexture;
            
            //update Texture size
            var rectTransform = transform as RectTransform;
            var scale = rectTransform.sizeDelta.x / Consts.MapWidth;
            rectTransform.sizeDelta = new Vector2(scale * Consts.MapWidth, scale * Consts.MapHeight);
            rectTransform.anchoredPosition = rectTransform.sizeDelta / 2;
            // minimapRawImage.rectTransform.sizeDelta = new Vector2(scale * Consts.MapWidth, scale * Consts.MapHeight);

            _instanceSize = 2f / width;


            _minimapTransform = transform as RectTransform;
            _minimizedSizeDelta = _minimapTransform.sizeDelta;
            _minimizedAnchoredPosition = _minimapTransform.anchoredPosition;
            _minimizedAnchorMin = _minimapTransform.anchorMin;
            _minimizedAnchorMax = _minimapTransform.anchorMax;
        }

        private void SetPrefabPos(RectTransform instanceTransform, Vector2 pos)
        {
            instanceTransform.anchorMin = new Vector2(pos.x / width, pos.y/height) - Vector2.one * _instanceSize;
            instanceTransform.anchorMax = new Vector2(pos.x / width, pos.y/height) + Vector2.one *  _instanceSize;
        }

        private void UpdateDarkMask(Vector2 playerPos)
        {
            for (int x = -soulRevealRange * darkMaskScale; x <= soulRevealRange * darkMaskScale; x++)
            {
                for (int y = -soulRevealRange * darkMaskScale; y <= soulRevealRange * darkMaskScale; y++)
                {
                    int posX = Mathf.RoundToInt(playerPos.x * darkMaskScale) + x;
                    int posY = Mathf.RoundToInt(playerPos.y * darkMaskScale) + y;
                    if (posX >= 0 && posX < width * darkMaskScale && posY >= 0 && posY < height * darkMaskScale)
                    {
                        _minimapDarkMaskTexture.SetPixel(posX, posY, new Color(0, 0, 0, 0));
                    }
                }
            }
            _minimapDarkMaskTexture.Apply();
        }

        public void SetVisibility(bool visible)
        {
            if (visible)
            {
                _minimapTransform.sizeDelta = maximizedSizeDelta;
                _minimapTransform.anchoredPosition = maximizedAnchoredPosition;
                _minimapTransform.anchorMin = maximizedAnchorMin;
                _minimapTransform.anchorMax = maximizedAnchorMax;
            }
            else
            {
                _minimapTransform.sizeDelta = _minimizedSizeDelta;
                _minimapTransform.anchoredPosition = _minimizedAnchoredPosition;
                _minimapTransform.anchorMin = _minimizedAnchorMin;
                _minimapTransform.anchorMax = _minimizedAnchorMax;
            }
        }
    }
}