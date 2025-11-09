using UnityEngine;
using UnityEngine.AI;
using Cooperation;

namespace FiniteStateMachine
{
    /// <summary>
    /// NPC finite state machine with:
    /// - Idle / Patrol / Warn / Alert / Chase / Attack / Sleep
    /// - FOV-based perception
    /// - Movement using NavMeshAgent
    /// - Integration with BlackboardSystem for shared Alert/Chase
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class NpcController : MonoBehaviour
    {
        [Header("References")]
        public Transform player;
        public Transform eyes;                   // Origin for vision checks
        public Transform[] patrolPoints;         // Waypoints for patrol

        [Header("Movement (NavMeshAgent)")]
        public float patrolSpeed = 2f;
        public float warnSpeed = 3.5f;
        public float chaseSpeed = 5f;

        [Header("Vision (FOV Cone)")]
        public float viewRadius = 10f;           // Maximum detection distance
        [Range(0f, 360f)]
        public float viewAngle = 90f;            // Full cone angle
        public LayerMask obstacleMask;           // Blocks vision (walls, terrain, NOT player)

        [Header("Behavior Distances")]
        public float suspicionDistance = 8f;     // Distance to become suspicious (Warn)
        public float attackDistance = 1.8f;      // Distance to attack

        [Header("Timers")]
        public float idleDuration = 2f;          // Stay idle before patrolling
        public float timeToConfirmPlayer = 1.5f; // Time seeing player in Warn to start chase
        public float alertDuration = 5f;         // How long to remain Alert
        public float loseSightDelay = 0.5f;      // Grace time after losing visual in Chase
        public float defaultSleepDuration = 3f;  // Sleep (stun) duration

        [Header("Warn (Investigate) Settings")]
        public float warnRotationSpeed = 180f;   // Degrees per second when scanning

        private NavMeshAgent agent;
        private NpcState currentState = NpcState.Idle;

        // Patrol
        private int patrolIndex = 0;
        private float idleTimer = 0f;

        // Warn
        private Vector3 warnPoint;
        private bool warnRotating = false;
        private float remainingWarnRotation = 0f;
        private float playerVisibleTimer = 0f;

        // Chase / Alert
        private Vector3 lastSeenPlayerPos;
        private float alertTimer = 0f;
        private float loseSightTimer = 0f;

        // Sleep
        private float sleepTimer = 0f;

        public NpcState CurrentState => currentState;

        private void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
        }

        private void OnEnable()
        {
            BlackboardSystem.Instance?.RegisterNpc(this);
        }

        private void OnDisable()
        {
            BlackboardSystem.Instance?.UnregisterNpc(this);
        }

        private void Start()
        {
            if (eyes == null)
                eyes = transform;

            idleTimer = idleDuration;
            EnterState(currentState, fromBlackboard: false);
        }

        private void Update()
        {
            switch (currentState)
            {
                case NpcState.Idle:
                    UpdateIdle();
                    break;
                case NpcState.Patrol:
                    UpdatePatrol();
                    break;
                case NpcState.Warn:
                    UpdateWarn();
                    break;
                case NpcState.Alert:
                    UpdateAlert();
                    break;
                case NpcState.Chase:
                    UpdateChase();
                    break;
                case NpcState.Attack:
                    UpdateAttack();
                    break;
                case NpcState.Sleep:
                    UpdateSleep();
                    break;
            }
        }

        #region State Updates

        private void UpdateIdle()
        {
            idleTimer -= Time.deltaTime;
            if (idleTimer <= 0f)
            {
                ChangeState(NpcState.Patrol);
                return;
            }

            if (CanSeePlayer())
            {
                warnPoint = player.position;
                ChangeState(NpcState.Warn);
            }
        }

        private void UpdatePatrol()
        {
            if (patrolPoints != null && patrolPoints.Length > 0)
            {
                Transform target = patrolPoints[patrolIndex];
                MoveTo(target.position, patrolSpeed);

                if (!agent.pathPending &&
                    agent.remainingDistance <= agent.stoppingDistance &&
                    (!agent.hasPath || agent.velocity.sqrMagnitude < 0.01f))
                {
                    patrolIndex = (patrolIndex + 1) % patrolPoints.Length;
                }
            }

            if (player != null &&
                Vector3.Distance(transform.position, player.position) <= suspicionDistance)
            {
                warnPoint = player.position;
                ChangeState(NpcState.Warn);
            }
        }

        private void UpdateWarn()
        {
            if (!warnRotating)
            {
                float dist = Vector3.Distance(transform.position, warnPoint);
                if (dist > 0.3f)
                {
                    MoveTo(warnPoint, warnSpeed);
                }
                else
                {
                    // Reached the investigation point: stop and rotate
                    StopMoving();
                    warnRotating = true;
                    remainingWarnRotation = 360f;
                    playerVisibleTimer = 0f;
                }
            }
            else
            {
                // Rotate in place to scan the area
                float step = warnRotationSpeed * Time.deltaTime;
                if (step > remainingWarnRotation)
                    step = remainingWarnRotation;

                transform.Rotate(0f, step, 0f);
                remainingWarnRotation -= step;

                bool canSee = CanSeePlayer();

                if (canSee)
                {
                    playerVisibleTimer += Time.deltaTime;
                    lastSeenPlayerPos = player.position;

                    if (playerVisibleTimer >= timeToConfirmPlayer)
                    {
                        ChangeState(NpcState.Chase);
                        return;
                    }
                }
                else
                {
                    playerVisibleTimer = 0f;
                }

                if (remainingWarnRotation <= 0f && !canSee)
                {
                    ChangeState(NpcState.Patrol);
                }
            }
        }

        private void UpdateAlert()
        {
            alertTimer -= Time.deltaTime;

            // Optionally move towards the last known player position
            MoveTo(lastSeenPlayerPos, warnSpeed);

            if (CanSeePlayer())
            {
                lastSeenPlayerPos = player.position;
                ChangeState(NpcState.Chase);
                return;
            }

            if (alertTimer <= 0f)
            {
                ChangeState(NpcState.Patrol);
            }
        }

        private void UpdateChase()
        {
            if (player == null)
            {
                ChangeState(NpcState.Alert);
                return;
            }

            bool canSee = CanSeePlayer();
            if (canSee)
            {
                lastSeenPlayerPos = player.position;
                loseSightTimer = loseSightDelay;
            }
            else
            {
                loseSightTimer -= Time.deltaTime;
                if (loseSightTimer <= 0f)
                {
                    ChangeState(NpcState.Alert);
                    return;
                }
            }

            MoveTo(lastSeenPlayerPos, chaseSpeed);

            float dist = Vector3.Distance(transform.position, player.position);
            if (canSee && dist <= attackDistance)
            {
                ChangeState(NpcState.Attack);
            }
        }

        private void UpdateAttack()
        {
            if (player == null)
            {
                ChangeState(NpcState.Alert);
                return;
            }

            StopMoving();
            FaceTowards(player.position);

            float dist = Vector3.Distance(transform.position, player.position);

            // TODO: Trigger attack animations / damage here.

            if (dist > attackDistance * 1.1f)
            {
                ChangeState(NpcState.Chase);
                return;
            }

            if (!CanSeePlayer())
            {
                ChangeState(NpcState.Alert);
                return;
            }
        }

        private void UpdateSleep()
        {
            sleepTimer -= Time.deltaTime;
            if (sleepTimer <= 0f)
            {
                ChangeState(NpcState.Alert);
            }
        }

        #endregion

        #region Movement & Perception

        private void MoveTo(Vector3 targetPos, float speed)
        {
            if (agent == null) return;

            agent.speed = speed;
            agent.isStopped = false;
            agent.SetDestination(targetPos);
        }

        private void StopMoving()
        {
            if (agent == null) return;

            agent.isStopped = true;
            agent.velocity = Vector3.zero;
        }

        private void FaceTowards(Vector3 targetPos)
        {
            Vector3 dir = targetPos - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return;

            Quaternion targetRot = Quaternion.LookRotation(dir);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * 10f);
        }

        /// <summary>
        /// Check if the player is inside the FOV cone and not blocked by obstacles.
        /// </summary>
        private bool CanSeePlayer()
        {
            if (player == null || eyes == null)
                return false;

            Vector3 origin = eyes.position;
            Vector3 toTarget = player.position - origin;
            float distanceToTarget = toTarget.magnitude;

            // 1) Distance check
            if (distanceToTarget > viewRadius)
                return false;

            // 2) Angle check
            Vector3 dirToTarget = toTarget.normalized;
            Vector3 forward = eyes.forward;
            float angleToTarget = Vector3.Angle(forward, dirToTarget);

            if (angleToTarget > viewAngle * 0.5f)
                return false;

            // 3) Line of sight check
            if (Physics.Raycast(origin, dirToTarget, out RaycastHit hit, distanceToTarget, obstacleMask))
            {
                // Hit an obstacle before reaching player
                return false;
            }

            return true;
        }

        #endregion

        #region State Management

        private void ChangeState(NpcState newState, bool fromBlackboard = false)
        {
            if (currentState == newState)
                return;

            ExitState(currentState);
            currentState = newState;
            EnterState(newState, fromBlackboard);

#if UNITY_EDITOR
            Debug.Log($"[NpcController] State changed to: {currentState}");
#endif
        }

        private void EnterState(NpcState state, bool fromBlackboard)
        {
            switch (state)
            {
                case NpcState.Idle:
                    idleTimer = idleDuration;
                    StopMoving();
                    break;

                case NpcState.Patrol:
                    if (patrolPoints != null && patrolPoints.Length > 0)
                    {
                        agent.stoppingDistance = 0.1f;
                        MoveTo(patrolPoints[patrolIndex].position, patrolSpeed);
                    }
                    break;

                case NpcState.Warn:
                    warnRotating = false;
                    remainingWarnRotation = 0f;
                    playerVisibleTimer = 0f;
                    break;

                case NpcState.Alert:
                    alertTimer = alertDuration;
                    // Spread alert to others only if this was not triggered by the blackboard
                    if (!fromBlackboard)
                    {
                        BlackboardSystem.Instance?.ReportAlert(this);
                    }
                    break;

                case NpcState.Chase:
                    loseSightTimer = loseSightDelay;
                    if (!fromBlackboard)
                    {
                        Vector3 pos = player != null ? player.position : lastSeenPlayerPos;
                        BlackboardSystem.Instance?.ReportChase(this, pos);
                    }
                    break;

                case NpcState.Attack:
                    StopMoving();
                    break;

                case NpcState.Sleep:
                    sleepTimer = defaultSleepDuration;
                    StopMoving();
                    break;
            }
        }

        private void ExitState(NpcState state)
        {
            // Reserved for animation / cleanup logic if needed.
        }

        #endregion

        #region Public API for Blackboard

        /// <summary>
        /// Called by the blackboard when any NPC has entered Alert.
        /// NPC will enter Alert after the configured delay,
        /// unless it is already in Alert or Chase.
        /// </summary>
        public void OnGlobalAlert()
        {
            if (currentState == NpcState.Alert || currentState == NpcState.Chase)
                return;

            ChangeState(NpcState.Alert, fromBlackboard: true);
        }

        /// <summary>
        /// Called by the blackboard when any NPC has entered Chase.
        /// NPC will immediately enter Chase and use the shared last known player position.
        /// </summary>
        public void OnGlobalChase(Vector3 lastKnownPosition)
        {
            if (currentState == NpcState.Sleep)
                return; // Sleeping NPC does not react

            lastSeenPlayerPos = lastKnownPosition;

            if (currentState != NpcState.Chase)
            {
                ChangeState(NpcState.Chase, fromBlackboard: true);
            }
        }

        /// <summary>
        /// Stun this NPC (Sleep state).
        /// </summary>
        public void Stun(float sleepDuration)
        {
            defaultSleepDuration = sleepDuration;
            ChangeState(NpcState.Sleep);
        }

        #endregion
    }
}
