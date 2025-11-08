using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;

public class PlayerContainer : MonoBehaviour
{
    // character container to control animations
    [FormerlySerializedAs("characterContainer")] [SerializeField] private AnimationController animationController;

    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private InputActionAsset actionAsset;
    private InputAction _interactAction;
    private InputAction _moveAction;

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

    private void OnInteractPerformed(InputAction.CallbackContext obj)
    {
        // TODO: add sleep dart logic
    }
    private void FixedUpdate()
    {
        var moveInput = _moveAction.ReadValue<Vector2>();
        moveInput *= moveSpeed;
        _rigidbody2D.linearVelocity = moveInput;
        var position = transform.position;
        if (moveInput.x != 0 || moveInput.y != 0)
        {
            animationController.SetAnimation(AnimationState.Walk);
            animationController.SetCharacterSide(moveInput.x > 0);
            // if (moveInput.x != 0)_wasLastMoveRight = moveInput.x > 0;
        }
        else
        {
            animationController.SetAnimation(AnimationState.Idle);
        }
    }
}