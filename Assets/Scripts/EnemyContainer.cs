using UnityEngine;
using UnityEngine.Serialization;


public class EnemyContainer : MonoBehaviour
    {
        // character container to control animations
        [FormerlySerializedAs("characterContainer")] [SerializeField] private AnimationController animationController;
        
        [SerializeField] private float detectionRange = 10f;
        [SerializeField] private float detectionAngle = 45f;
        
        private Transform _playerTransform;
        private Vector2 _characterDirection;
        


        public void Start()
        {
            _playerTransform = GameManager.Instance.playerContainer.transform;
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
