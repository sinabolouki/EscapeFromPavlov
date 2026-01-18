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
    
    [Header("Sleep Dart")]
    [SerializeField] private SleepDartContainer sleepDartPrefab;
    [SerializeField] private float sleepDartDistance;
    [SerializeField] private float sleepDartSpeed;
    [SerializeField] private float sleepDartCooldown;
    [SerializeField] private Image sleepDartCooldownImage;
    [SerializeField] private int maxDarts = 3;
    private int _dartCount;
    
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
    }
    
    private void OnDisable()
    {
        _moveAction.Disable();
        _interactAction.Disable();
        _interactAction.performed -= OnInteractPerformed;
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
        if (!_canShoot) return;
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
    }
    private void FixedUpdate()
    {
        var moveInput = _moveAction.ReadValue<Vector2>();
        moveInput *= moveSpeed;
        _rigidbody2D.linearVelocity = moveInput;
        if (moveInput.x != 0 || moveInput.y != 0)
        {
            animationController.SetAnimation(AnimationState.Walk);
            animationController.SetCharacterSide(moveInput.x > 0, moveInput.x < 0);
            // if (moveInput.x != 0)_wasLastMoveRight = moveInput.x > 0;
        }
        else
        {
            animationController.SetAnimation(AnimationState.Idle);
        }

        if (moveInput != Vector2.zero)
        {
            _lastMoveDirection = moveInput.normalized;
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Win"))
        {
            GameUIManager.Instance.TurnGameOverMenu(true, true);
            Time.timeScale = 0;
        }
    }
}