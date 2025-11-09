using UnityEngine;

namespace FiniteStateMachine
{
    public class NpcController : MonoBehaviour
    {
        [Header("References")]
        public Transform player;
        public Transform eyes;                   // Origin point for vision raycasts
        public Transform[] patrolPoints;         // Waypoints for patrolling

        [Header("Movement Speeds")]
        public float patrolSpeed = 2f;
        public float warnSpeed = 3.5f;
        public float chaseSpeed = 5f;

        [Header("Vision (FOV Cone)")]
        public float viewRadius = 10f;           // Vision distance
        [Range(0f, 360f)]
        public float viewAngle = 90f;            // Full cone angle
        public LayerMask obstacleMask;           // Layers that block vision (walls, terrain, NOT player)

        [Header("Distances")]
        public float suspicionDistance = 8f;     // Distance to trigger warn state
        public float attackDistance = 1.8f;

        [Header("Timers")]
        public float idleDuration = 2f;
        public float timeToConfirmPlayer = 1.5f;
        public float alertDuration = 5f;
        public float loseSightDelay = 0.5f;
        public float defaultSleepDuration = 3f;

        [Header("Warn (Investigate) Settings")]
        public float warnRotationSpeed = 180f;   // Degrees per second for rotation scan

        [Header("Allies (for detecting sleeping guards)")]
        public LayerMask allyMask;               // Layer mask for other NPCs
        public float allyCheckRadius = 6f;       // Radius to check for sleeping allies

        // Internal state variables
        private NpcState currentState = NpcState.Idle;

        private int patrolIndex = 0;
        private float idleTimer = 0f;

        private Vector3 warnPoint;
        private bool warnRotating = false;
        private float remainingWarnRotation = 0f;
        private float playerVisibleTimer = 0f;

        private Vector3 lastSeenPlayerPos;
        private float alertTimer = 0f;
        private float loseSightTimer = 0f;
        private float sleepTimer = 0f;

        public NpcState CurrentState => currentState;

        private void Start()
        {
            if (eyes == null)
                eyes = transform;

            idleTimer = idleDuration;
            EnterState(currentState);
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
                case NpcState.Chase:
                    UpdateChase();
                    break;
                case NpcState.Alert:
                    UpdateAlert();
                    break;
                case NpcState.Attack:
                    UpdateAttack();
                    break;
                case NpcState.Sleep:
                    UpdateSleep();
                    break;
            }
        }

        #region === STATE UPDATES ===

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

            CheckForSleepingAllies();
        }

        // 1. Patrolling - moves between waypoints
        private void UpdatePatrol()
        {
            if (patrolPoints != null && patrolPoints.Length > 0)
            {
                Transform target = patrolPoints[patrolIndex];
                MoveTowards(target.position, patrolSpeed);

                if (Vector3.Distance(transform.position, target.position) < 0.2f)
                {
                    patrolIndex = (patrolIndex + 1) % patrolPoints.Length;
                }
            }

            if (player != null && Vector3.Distance(transform.position, player.position) <= suspicionDistance)
            {
                warnPoint = player.position;
                ChangeState(NpcState.Warn);
            }

            CheckForSleepingAllies();
        }

        // 2. Warn (Investigate)
        private void UpdateWarn()
        {
            if (!warnRotating)
            {
                float dist = Vector3.Distance(transform.position, warnPoint);
                if (dist > 0.3f)
                {
                    MoveTowards(warnPoint, warnSpeed);
                }
                else
                {
                    warnRotating = true;
                    remainingWarnRotation = 360f;
                    playerVisibleTimer = 0f;
                }
            }
            else
            {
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

            CheckForSleepingAllies();
        }

        // 3. Chase - actively pursuing the player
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

            MoveTowards(lastSeenPlayerPos, chaseSpeed);

            float dist = Vector3.Distance(transform.position, player.position);
            if (canSee && dist <= attackDistance)
            {
                ChangeState(NpcState.Attack);
            }
        }

        // 4. Alert - searching for a while after losing the target
        private void UpdateAlert()
        {
            alertTimer -= Time.deltaTime;

            if (CanSeePlayer())
            {
                lastSeenPlayerPos = player.position;
                ChangeState(NpcState.Chase);
                return;
            }

            FaceTowards(lastSeenPlayerPos);

            if (alertTimer <= 0f)
            {
                ChangeState(NpcState.Patrol);
            }

            CheckForSleepingAllies();
        }

        // 5. Attack - perform attack actions
        private void UpdateAttack()
        {
            if (player == null)
            {
                ChangeState(NpcState.Alert);
                return;
            }

            float dist = Vector3.Distance(transform.position, player.position);
            FaceTowards(player.position);

            // TODO: Implement attack animation or damage system here.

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

        // 6. Sleep - stunned for some time
        private void UpdateSleep()
        {
            sleepTimer -= Time.deltaTime;
            if (sleepTimer <= 0f)
            {
                ChangeState(NpcState.Alert);
            }
        }

        #endregion

        #region === PERCEPTION & MOVEMENT HELPERS ===

        private void MoveTowards(Vector3 targetPos, float speed)
        {
            Vector3 dir = targetPos - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return;

            dir.Normalize();
            transform.position += dir * speed * Time.deltaTime;
            transform.rotation = Quaternion.LookRotation(dir);
        }

        private void FaceTowards(Vector3 targetPos)
        {
            Vector3 dir = targetPos - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return;

            transform.rotation = Quaternion.LookRotation(dir);
        }

        /// <summary>
        /// Checks if the player is inside the NPC’s vision cone and not blocked by obstacles.
        /// </summary>
        private bool CanSeePlayer()
        {
            if (player == null || eyes == null) return false;

            Vector3 origin = eyes.position;
            Vector3 toTarget = player.position - origin;
            float distanceToTarget = toTarget.magnitude;

            // 1. Distance check
            if (distanceToTarget > viewRadius)
                return false;

            // 2. Angle check
            Vector3 dirToTarget = toTarget.normalized;
            Vector3 forward = eyes.forward;
            float angleToTarget = Vector3.Angle(forward, dirToTarget);

            if (angleToTarget > viewAngle * 0.5f)
                return false;

            // 3. Raycast for obstacles
            if (Physics.Raycast(origin, dirToTarget, out RaycastHit hit, distanceToTarget, obstacleMask))
                return false;

            return true;
        }

        /// <summary>
        /// Checks if a given position is visible in the FOV (used for detecting sleeping allies).
        /// </summary>
        private bool CanSeePosition(Vector3 worldPos)
        {
            if (eyes == null) return false;

            Vector3 origin = eyes.position;
            Vector3 toTarget = worldPos - origin;
            float distanceToTarget = toTarget.magnitude;

            if (distanceToTarget > viewRadius)
                return false;

            Vector3 dirToTarget = toTarget.normalized;
            Vector3 forward = eyes.forward;
            float angleToTarget = Vector3.Angle(forward, dirToTarget);

            if (angleToTarget > viewAngle * 0.5f)
                return false;

            if (Physics.Raycast(origin, dirToTarget, out RaycastHit hit, distanceToTarget, obstacleMask))
                return false;

            return true;
        }

        /// <summary>
        /// Checks nearby allies to see if any are in Sleep state.
        /// If one is visible, trigger chase or alert.
        /// </summary>
        private void CheckForSleepingAllies()
        {
            Collider[] hits = Physics.OverlapSphere(transform.position, allyCheckRadius, allyMask);
            foreach (var hit in hits)
            {
                if (hit.transform == transform)
                    continue;

                var otherNpc = hit.GetComponent<NpcController>();
                if (otherNpc == null)
                    continue;

                if (otherNpc.CurrentState != NpcState.Sleep)
                    continue;

                Vector3 allyPos = otherNpc.eyes != null ? otherNpc.eyes.position : otherNpc.transform.position;
                if (!CanSeePosition(allyPos))
                    continue;

                OnFoundSleepingGuard(allyPos);
                break;
            }
        }

        #endregion

        #region === STATE MANAGEMENT ===

        private void ChangeState(NpcState newState)
        {
            if (currentState == newState) return;

            ExitState(currentState);
            currentState = newState;
            EnterState(newState);
#if UNITY_EDITOR
            Debug.Log($"[NpcController] State changed to: {currentState}");
#endif
        }

        private void EnterState(NpcState state)
        {
            switch (state)
            {
                case NpcState.Idle:
                    idleTimer = idleDuration;
                    break;
                case NpcState.Warn:
                    warnRotating = false;
                    remainingWarnRotation = 0f;
                    playerVisibleTimer = 0f;
                    break;
                case NpcState.Chase:
                    loseSightTimer = loseSightDelay;
                    break;
                case NpcState.Alert:
                    alertTimer = alertDuration;
                    break;
                case NpcState.Sleep:
                    sleepTimer = defaultSleepDuration;
                    break;
            }
        }

        private void ExitState(NpcState state)
        {
            // Optional: reset animations or stop coroutines
        }

        #endregion

        #region === PUBLIC API ===

        /// <summary>
        /// Stun this NPC for a given duration (Sleep state).
        /// </summary>
        public void Stun(float sleepDuration)
        {
            defaultSleepDuration = sleepDuration;
            ChangeState(NpcState.Sleep);
        }

        /// <summary>
        /// Called when this NPC notices a sleeping ally.
        /// </summary>
        public void OnFoundSleepingGuard(Vector3 suspicionPoint)
        {
            lastSeenPlayerPos = suspicionPoint;
            ChangeState(NpcState.Chase);
        }

        #endregion
    }
}
