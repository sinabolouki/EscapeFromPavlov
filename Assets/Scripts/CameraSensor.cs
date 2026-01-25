using UnityEngine;
using UnityEngine.Rendering.Universal;
using Cooperation;

/// Static security camera that detects the player and reports to the BlackboardSystem.


public class CameraSensor : MonoBehaviour
{
    [Header("Detection Settings")]
    [SerializeField] private Light2D scanLight;
    [SerializeField] private float detectionRange = 10f;
    [SerializeField] private float detectionAngle = 45f;
    [SerializeField] private LayerMask obstacleMask;
    [SerializeField] private Transform raycastStartPoint;

    [Header("Sweep Settings")]
    [Tooltip("Should the camera rotate automatically back and forth?")]
    [SerializeField] private bool sweep = true;
    [Tooltip("Speed of sweep rotation (degrees per second).")]
    [SerializeField] private float rotationSpeed = 30f;
    [Tooltip("How far left/right (in degrees) the camera can rotate from its start angle.")]
    [SerializeField] private float sweepAngle = 90f;
    private Transform _lightTransform;
    private Transform _player;
    private float _baseRotationZ;
    private bool _rotatingRight = true;
    private float _lastReportTime;

    public void SetPosAndWallRot(Vector2 pos, Vector2 wallDirection)
    {
        var cameraTransform = transform;
        cameraTransform.position = pos;
        var rotZ = wallDirection.normalized switch
        {
            _ when wallDirection.normalized == Vector2.up    => 0f,
            _ when wallDirection.normalized == Vector2.down  => 180f,
            _ when wallDirection.normalized == Vector2.left  => 90f,
            _ when wallDirection.normalized == Vector2.right => -90f,
            _ => 0f
        };
        Debug.Log("positioned camera at " + pos + " with rotation " + rotZ + "wallDir " + wallDirection, gameObject);
        cameraTransform.rotation = Quaternion.Euler(0f, 0f, rotZ);
    }

    private void Start()
    {
        _player = GameManager.Instance.playerContainer.transform;
        _lightTransform = scanLight.transform;
        _baseRotationZ = _lightTransform.eulerAngles.z;

        scanLight.pointLightInnerAngle = detectionAngle;
        scanLight.pointLightOuterAngle = detectionAngle;
        scanLight.pointLightOuterRadius = detectionRange;
    }

    private void Update()
    {
        if (sweep) RotateLight();
        DetectPlayer();
    }

    private void RotateLight()
    {
        float dir = _rotatingRight ? 1f : -1f;
        _lightTransform.Rotate(Vector3.forward, dir * rotationSpeed * Time.deltaTime);

        float delta = Mathf.DeltaAngle(_baseRotationZ, _lightTransform.eulerAngles.z);
        if (Mathf.Abs(delta) >= sweepAngle)
            _rotatingRight = !_rotatingRight;
    }

    private void DetectPlayer()
    {
        if (_player == null) return;

        Vector2 toPlayer = _player.position - transform.position;
        float distance = toPlayer.magnitude;
        if (distance > detectionRange) return;
        Vector2 forward = _lightTransform.up;
        float angle = Vector2.Angle(forward, toPlayer.normalized);
        if (angle > detectionAngle / 2f) return;

        // Raycast to check obstacles
        if (Physics2D.Raycast(raycastStartPoint.position, toPlayer.normalized, distance, obstacleMask))
            return;

        // Throttle so we don't spam BlackboardSystem
        if (Time.time - _lastReportTime > 1f)
        {
            BlackboardSystem.Instance.ReportInitialChase(null, _player.position);
            Debug.Log($"[CameraSensor] Player detected by {name} — alerting guards!");
            _lastReportTime = Time.time;
        }
    }
}