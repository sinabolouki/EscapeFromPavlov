using FiniteStateMachine;
using UnityEngine;

namespace DefaultNamespace
{
    public class SleepDartContainer : MonoBehaviour
    {
        public Vector3 direction;
        public float speed;
        public float maxDistance;
        
        private float _traveledDistance;

        private void Update()
        {
            transform.position += direction.normalized * (speed * Time.deltaTime);
            _traveledDistance += speed * Time.deltaTime;
            if (maxDistance < _traveledDistance)
            {
                Destroy(gameObject);
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other.CompareTag("Player")) return;
            if (other.CompareTag("Enemy"))
            {
                // TODO: Implement sleep effect on the enemy
                other.GetComponent<NpcController>().ChangeState(NpcState.Sleep);
                other.GetComponent<EnemyContainer>().Sleep();
                Destroy(gameObject);
            }
            else
            {
                Destroy(gameObject);
            }
        }
    }
}