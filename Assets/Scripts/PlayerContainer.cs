using DefaultNamespace;
using UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class PlayerContainer : MonoBehaviour
{
    // character container to control animations
    [SerializeField] private AnimationController animationController;

    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private InputActionAsset actionAsset;
    [SerializeField] private Collider2D playerCollider;
    
    [Header("Audio")]
    [SerializeField] private AudioSource playerAudioSource;
    [SerializeField] private float stepInterval = 0.4f;
    private float _stepTimer;

    [Header("Sleep Dart")]
    [SerializeField] private SleepDartContainer sleepDartPrefab;
    [SerializeField] private float sleepDartDistance;
    [SerializeField] private float sleepDartSpeed;
    [SerializeField] private float sleepDartCooldown;
    [SerializeField] private Image sleepDartCooldownImage;
    [SerializeField] private int maxDarts = 3;
    private int _dartCount;
    
    [Header("Hiding Spot")]
    [SerializeField] private LayerMask hidingSpotLayerMask;
    [SerializeField] private float hidingSpotDistance;
    
    private bool isHiding = false;
    private HidingSpotContainer currentHidingSpot = null;
    private bool _canShoot = true;
    private float _sleepDartCooldownTimer = 0f;
    
    private InputAction _interactAction;
    private InputAction _moveAction;
    private InputAction _hideAction;
    private Vector3 _lastMoveDirection;
    
    private Rigidbody2D _rigidbody2D;

    #region Singleton
    
    public static PlayerContainer Instance;

    #endregion

    private void Awake()
    {
        if (Instance) return;
        Instance = this;
        var actionMap = actionAsset.FindActionMap("Player", true);
        _moveAction = actionMap.FindAction("Move", true);
        _interactAction = actionMap.FindAction("Interact", true);
        _hideAction = actionMap.FindAction("Hide", true);
        _dartCount = maxDarts;
        _rigidbody2D = GetComponent<Rigidbody2D>();
    }

    private void Start()
    {
        GameUIManager.Instance.SetNumberOfDarts(_dartCount);
    }
    
    private void OnEnable()
    {
        _moveAction.Enable();
        _interactAction.Enable();
        _interactAction.performed += OnInteractPerformed;
        _hideAction.performed += OnHidePerformed;
    }
    
    private void OnDisable()
    {
        _moveAction.Disable();
        _interactAction.Disable();
        _interactAction.performed -= OnInteractPerformed;
        _hideAction.performed -= OnHidePerformed;
    }

    private void Update()
    {
        if (_canShoot || _dartCount <= 0) return;
        _sleepDartCooldownTimer += Time.deltaTime;
        sleepDartCooldownImage.fillAmount = _sleepDartCooldownTimer / sleepDartCooldown;
        if (_sleepDartCooldownTimer >= sleepDartCooldown)
        {
            _canShoot = true;
            _sleepDartCooldownTimer = 0f;
            sleepDartCooldownImage.gameObject.SetActive(false);
        }
    }

    private void OnInteractPerformed(InputAction.CallbackContext obj)
    {
        if (!_canShoot || isHiding) return;
        if (_dartCount <= 0) return;
        _canShoot = false;
        var direction = _lastMoveDirection;
        if (direction == Vector3.zero)
        {
            direction = Vector3.left;
        }
        var sleepDartDirection = Quaternion.FromToRotation(Vector2.up, direction);
        var sleepDart = Instantiate(sleepDartPrefab, transform.position, sleepDartDirection);
        sleepDart.direction = direction;
        sleepDart.speed = sleepDartSpeed;
        sleepDart.maxDistance = sleepDartDistance;
        sleepDartCooldownImage.gameObject.SetActive(true);
        sleepDartCooldownImage.fillAmount = 0f;
        _dartCount--;
        GameUIManager.Instance.SetNumberOfDarts(_dartCount);
        // Play Dart Sound
        AudioManager.Instance.PlayGlobalSFX(AudioManager.Instance.dartShotClip);
    }

    private void OnHidePerformed(InputAction.CallbackContext obj)
    {
        if (!isHiding)
        {
            var hits = Physics2D.OverlapCircleAll(transform.position, hidingSpotDistance, hidingSpotLayerMask);
            float bestDist = float.PositiveInfinity;
            print(hits.Length);
            currentHidingSpot = null;
            foreach (var h in hits)
            {
                if (!h.TryGetComponent<HidingSpotContainer>(out var spot)) continue;
                if (!spot.CanHide()) continue;

                float d = (h.transform.position - transform.position).sqrMagnitude;
                if (d < bestDist)
                {
                    bestDist = d;
                    currentHidingSpot = spot;
                }
            }
            
            currentHidingSpot?.SetHidingSpotOccupied(true, gameObject);
            if (currentHidingSpot)
            {
                isHiding = true;
                playerCollider.enabled = false;
            }
        }
        else
        {
            isHiding = false;
            currentHidingSpot.SetHidingSpotOccupied(false, gameObject);
            currentHidingSpot = null;
            playerCollider.enabled = true;
        }
    }
    
    public bool IsHiding()
    {
        return isHiding;
    }
    
    private void FixedUpdate()
    {
        if (isHiding) return;
        var moveInput = _moveAction.ReadValue<Vector2>();
        moveInput *= moveSpeed;
        _rigidbody2D.linearVelocity = moveInput;
        if (moveInput.x != 0 || moveInput.y != 0)
        {
            animationController.SetAnimation(AnimationState.Walk);
            animationController.SetCharacterSide(moveInput.x > 0, moveInput.x < 0);
            _lastMoveDirection = moveInput.normalized;
            // playerAudioSource.Play();
            // Footstep Logic
            _stepTimer -= Time.fixedDeltaTime;
            if (_stepTimer <= 0f)
            {
                // AudioManager.Instance.PlayFootstep(playerAudioSource, 0.5f);
                _stepTimer = stepInterval;
            }
        }
        else
        {
            playerAudioSource.Stop();
            animationController.SetAnimation(AnimationState.Idle);
            _stepTimer = 0f; 
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Win"))
        {
            AudioManager.Instance.StopAllMusic(); // ADD THIS
            AudioManager.Instance.PlayGlobalSFX(AudioManager.Instance.gameWonClip);
            GameUIManager.Instance.TurnGameOverMenu(true, true);
            Time.timeScale = 0;
        }
    }
}