using DefaultNamespace;
using UI;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerContainer : MonoBehaviour
{
    [SerializeField] private AnimationController animationController;
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private InputActionAsset actionAsset;
    
    [Header("Audio")]
    [SerializeField] private AudioSource playerAudioSource;
    [SerializeField] private float stepInterval = 0.4f;
    private float _stepTimer;

    [Header("Sleep Dart")]
    [SerializeField] private SleepDartContainer sleepDartPrefab;
    [SerializeField] private float sleepDartDistance;
    [SerializeField] private float sleepDartSpeed;
    [SerializeField] private float sleepDartCooldown;
    
    private bool _canShoot = true;
    private float _sleepDartCooldownTimer = 0f;
    private InputAction _interactAction;
    private InputAction _moveAction;
    private Vector3 _lastMoveDirection;
    private Rigidbody2D _rigidbody2D;

    private void Awake()
    {
        var actionMap = actionAsset.FindActionMap("Player", true);
        _moveAction = actionMap.FindAction("Move", true);
        _interactAction = actionMap.FindAction("Interact", true);
        _rigidbody2D = GetComponent<Rigidbody2D>();
    }
    
    private void OnEnable()
    {
        _moveAction.Enable();
        _interactAction.Enable();
        _interactAction.performed += OnInteractPerformed;
    }
    
    private void OnDisable()
    {
        _moveAction.Disable();
        _interactAction.Disable();
        _interactAction.performed -= OnInteractPerformed;
    }

    private void Update()
    {
        if (!_canShoot)
        {
            _sleepDartCooldownTimer += Time.deltaTime;
            if (_sleepDartCooldownTimer >= sleepDartCooldown)
            {
                _canShoot = true;
                _sleepDartCooldownTimer = 0f;
            }
        }
    }

    private void OnInteractPerformed(InputAction.CallbackContext obj)
    {
        if (!_canShoot) return;
        _canShoot = false;
        var direction = _lastMoveDirection == Vector3.zero ? Vector3.left : _lastMoveDirection;
        var sleepDartDirection = Quaternion.FromToRotation(Vector2.up, direction);
        var sleepDart = Instantiate(sleepDartPrefab, transform.position, sleepDartDirection);
        sleepDart.direction = direction;
        sleepDart.speed = sleepDartSpeed;
        sleepDart.maxDistance = sleepDartDistance;
        // Play Dart Sound
        AudioManager.Instance.PlayGlobalSFX(AudioManager.Instance.dartShotClip);
    }

    private void FixedUpdate()
    {
        var moveInput = _moveAction.ReadValue<Vector2>();
        _rigidbody2D.linearVelocity = moveInput * moveSpeed;

        if (moveInput != Vector2.zero)
        {
            animationController.SetAnimation(AnimationState.Walk);
            animationController.SetCharacterSide(moveInput.x > 0, moveInput.x < 0);
            _lastMoveDirection = moveInput.normalized;

            // Footstep Logic
            _stepTimer -= Time.fixedDeltaTime;
            if (_stepTimer <= 0f)
            {
                AudioManager.Instance.PlayFootstep(playerAudioSource, 0.5f);
                _stepTimer = stepInterval;
            }
        }
        else
        {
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
}
}
}