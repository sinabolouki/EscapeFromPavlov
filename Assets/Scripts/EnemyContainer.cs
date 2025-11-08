using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Serialization;

public class EnemyContainer : MonoBehaviour
{
    // character container to control animations
    [FormerlySerializedAs("characterContainer")] [SerializeField]
    private AnimationController animationController;
    
    [Header("Light")][SerializeField] private Light2D scanLight;
    [SerializeField] private float detectionRange = 10f;
    [SerializeField] private float detectionAngle = 45f;
    private Vector2 _characterDirection;

    private Transform _playerTransform;


    public void Start()
    {
        _playerTransform = GameManager.Instance.playerContainer.transform;
        scanLight.pointLightInnerAngle = detectionAngle;
        scanLight.pointLightOuterAngle = detectionAngle;
        scanLight.pointLightOuterRadius = detectionRange;
    }


    private void Update()
    {
        //TODO: implement state machine logic here
    }


    private void CheckPlayerPosition()
    {
        //TODO: perception logic, check if player is within detection range and angle. Then raycast to see if there are obstacles in between.
    }
}

public enum EnemyState
{
    Patrol,
    HighAlert,
    Investigate,
    Sleep
}