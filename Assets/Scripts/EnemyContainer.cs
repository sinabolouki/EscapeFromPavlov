using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering.Universal;
using UnityEngine.Serialization;

public class EnemyContainer : MonoBehaviour
{
    public int id;
    // character container to control animations
    [SerializeField] private AnimationController animationController;
    [SerializeField] private NavMeshAgent navMeshAgent;
    
    [Header("Light")][SerializeField] private Light2D scanLight;
    [SerializeField] private float detectionRange = 10f;
    [SerializeField] private float detectionAngle = 45f;
    [SerializeField] private float rotationSpeed = 360f; // degrees per second

    private Vector2 _characterDirection;

    private Transform _scanLightTransform;
    private Transform _playerTransform;
    private bool _isSleep;
    
    private int _notPlayerLayer;

    public void Start()
    {
        _playerTransform = GameManager.Instance.playerContainer.transform;
        scanLight.pointLightInnerAngle = detectionAngle;
        scanLight.pointLightOuterAngle = detectionAngle;
        scanLight.pointLightOuterRadius = detectionRange;
        
        _scanLightTransform = scanLight.transform;
        
        //Test
        // navMeshAgent.SetDestination(new Vector3(5f,2f,0f));
        
        var playerLayer = LayerMask.NameToLayer("Player");
        _notPlayerLayer = ~(1 << playerLayer);
        navMeshAgent.obstacleAvoidanceType = ObstacleAvoidanceType.NoObstacleAvoidance;
    }


    private void Update()
    {
        if (_isSleep) return;        
        CheckAnimation();
        CheckPlayerPosition();
    }

    private void CheckAnimation()
    {
        if (navMeshAgent.velocity.magnitude > 0.01f)
        {
            animationController.SetAnimation(AnimationState.Walk);

            var vel = navMeshAgent.velocity;
            if (vel.sqrMagnitude > 0.0001f)
            {
                var targetRot = Quaternion.FromToRotation(Vector3.up, vel.normalized);
                _scanLightTransform.rotation = Quaternion.RotateTowards(
                    _scanLightTransform.rotation,
                    targetRot,
                    rotationSpeed * Time.deltaTime);
            }

        }
        else
            animationController.SetAnimation(AnimationState.Idle);
        animationController.SetCharacterSide(navMeshAgent.velocity.x > 0, navMeshAgent.velocity.x < 0);
    }

    public void Sleep()
    {
        animationController.SetAnimation(AnimationState.Death);
        scanLight.gameObject.SetActive(false);
        _isSleep = true;
    }


    private void CheckPlayerPosition()
    {
        //TODO: perception logic, check if player is within detection range and angle. Then raycast to see if there are obstacles in between.
        var distanceToPlayer = Vector2.Distance(transform.position, _playerTransform.position);
        if (distanceToPlayer > detectionRange) return;
        var directionToPlayer = (_playerTransform.position - transform.position).normalized;
        var angleToPlayer = Vector2.Angle(_scanLightTransform.up, directionToPlayer);
        var lightAngle = scanLight.transform.rotation.eulerAngles.y;
        
        if (angleToPlayer < (lightAngle - detectionAngle / 2) % 360 || angleToPlayer > (lightAngle + detectionAngle / 2) % 360) return;
        if (Physics2D.Raycast(transform.position, directionToPlayer, distanceToPlayer, _notPlayerLayer)) return;
        // TODO: Player detected, change state to HighAlert
    }
}

public enum EnemyState
{
    Patrol,
    HighAlert,
    Investigate,
    Sleep
}