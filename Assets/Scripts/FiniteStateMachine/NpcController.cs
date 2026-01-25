using UnityEngine;
using UnityEngine.AI;
using Cooperation;
using UI;

namespace FiniteStateMachine
{
    [RequireComponent(typeof(NavMeshAgent))]
    public class NpcController : MonoBehaviour
    {
        [Header("References")]
        public Transform player;
        public Transform eyes;
        public Vector3[] patrolPoints;
        public AnimationController animationController;

        [Header("Movement")]
        public float patrolSpeed = 2f;
        public float warnSpeed = 3.5f;
        public float chaseSpeed = 5f;

        [Header("Vision")]
        public float viewRadius = 10f;
        [Range(0f, 360f)] public float viewAngle = 90f;
        public LayerMask obstacleMask;

        [Header("Behavior Distances")]
        // public float suspicionDistance = 8f;
        public float attackDistance = 1.8f;

        [Header("Timers")]
        public float idleDuration = 2f;
        public float confirmDistance = 1.5f;
        public float timeToConfirmPlayer = 0.2f;
        public float timeToConfirmPlayerInRotation = 0.1f;
        public float alertDuration = 5f;
        public float chaseLoseDelay = 3f;
        public float idleRotateDelay = 3f;

        [Header("Warn Settings")]
        public float warnRotationSpeed = 180f;

        [Header("Global Blackboard Settings")]
        [Tooltip("The distance that can be called for global chase")]
        public float chaseDistanceGlobal = 20f;

        [Header("Audio")]
        // public AudioSource npcAudioSource;
        [SerializeField] private float npcStepInterval = 0.45f;
        [SerializeField] private float maxHearDistance = 12f;
        private float _npcStepTimer;

        private NavMeshAgent nav;
        private NpcState currentState = NpcState.Idle;

        // Basic timers
        private float idleTimer;
        private int patrolIndex;
        private float rotateTimer;
        private bool rotateIsRight = true;

        // Warn
        private Vector3 warnPoint;
        private bool warnRotating;
        private float remainingWarnRotation;
        private bool secondWarnPass;
        private float playerVisibleTimer;

        // Chase / Alert
        private Vector3 lastSeenPlayerPos;
        private float localLastKnownPlayerTime;
        private float chaseLoseTimer;
        private float alertTimer;
        private float lastConsumedChaseInfoTime;

        public NpcState CurrentState => currentState;

        public int PatrolIndex
        {
            get => patrolIndex;
            set => patrolIndex = value;
        }

        private void Awake()
        {
            nav = GetComponent<NavMeshAgent>();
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
            if (eyes == null) eyes = transform;
            if (player == null) player = GameManager.Instance.playerContainer.transform;
            idleTimer = idleDuration;
            EnterState(currentState, false);
        }

        private void Update()
        {
            if (currentState == NpcState.Sleep) return;

            switch (currentState)
            {
                case NpcState.Idle: UpdateIdle(); break;
                case NpcState.Patrol: UpdatePatrol(); break;
                case NpcState.Warn: UpdateWarn(); break;
                case NpcState.Alert: UpdateAlert(); break;
                case NpcState.Chase: UpdateChase(); break;
                case NpcState.Attack: UpdateAttack(); break;
            }

            HandleNpcFootsteps(); // Added this
        }

        private void HandleNpcFootsteps()
        {
            if (nav.velocity.magnitude > 0.1f)
            {
                _npcStepTimer -= Time.deltaTime;
                if (_npcStepTimer <= 0f)
                {
                    float distance = Vector3.Distance(transform.position, player.position);
                    float volume = Mathf.Clamp01(1 - (distance / maxHearDistance));
                    // if (volume > 0.05f) 
                    //     AudioManager.Instance.PlayFootstep(npcAudioSource, volume);
                    _npcStepTimer = npcStepInterval;
                }
            }
            else { _npcStepTimer = 0f; }
        }

        #region --- FSM Logic ---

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

        private void Patrol(float currentPatrolSpeed)
        {
            if (patrolPoints != null && patrolPoints.Length > 0)
            {
                var target = patrolPoints[patrolIndex];
                MoveTo(target, currentPatrolSpeed);

                if (!nav.pathPending &&
                    nav.remainingDistance <= nav.stoppingDistance &&
                    (!nav.hasPath || nav.velocity.sqrMagnitude < 0.01f))
                {
                    patrolIndex = (patrolIndex + 1) % patrolPoints.Length;
                }
            }

            if (patrolPoints!= null && patrolPoints.Length == 1)
            {
                rotateTimer += Time.deltaTime;
                if (rotateTimer >= idleRotateDelay)
                {
                    rotateIsRight = !rotateIsRight;
                    animationController.SetCharacterSide(rotateIsRight, !rotateIsRight);
                    rotateTimer = 0f;
                }
            }
            
        }

        private void UpdatePatrol()
        {
            Patrol(patrolSpeed);

            if (player != null && CanSeePlayer())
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
                if (dist > confirmDistance)
                {
                    MoveTo(warnPoint, warnSpeed);
                    if (CanSeePlayer())
                    {
                        warnPoint = player.position;
                        playerVisibleTimer += Time.deltaTime;
                        if (playerVisibleTimer >= timeToConfirmPlayer)
                        {
                            playerVisibleTimer = 0f;
                            UpdateLastSeenPlayerPos(player.position);
                            ChangeState(NpcState.Chase);
                            return;
                        }
                    }
                }
                else
                {
                    StopMoving();
                    warnRotating = true;
                    remainingWarnRotation = 90f;
                    secondWarnPass = false;
                    playerVisibleTimer = 0f;
                }
            }
            else
            {
                float step = warnRotationSpeed * Time.deltaTime;
                step = Mathf.Min(step, remainingWarnRotation);
                var rotDirectionPosNeg = Vector3.Cross(eyes.forward, (warnPoint - eyes.position).normalized).y < 0f ? 1f : -1f;
                eyes.Rotate(0f,0f, rotDirectionPosNeg * step * (secondWarnPass ? -1f : 1f));
                remainingWarnRotation -= step;

                bool canSee = CanSeePlayer();

                if (canSee)
                {
                    playerVisibleTimer += Time.deltaTime;
                    UpdateLastSeenPlayerPos(player.position);

                    if (playerVisibleTimer >= timeToConfirmPlayerInRotation)
                    {
                        playerVisibleTimer = 0f;
                        ChangeState(NpcState.Chase);
                        return;
                    }
                }
                else
                    playerVisibleTimer = 0f;


                if (remainingWarnRotation <= 0f && !canSee)
                {
                    if (!secondWarnPass)
                    {
                        secondWarnPass = true;
                        remainingWarnRotation = 180f;
                    }
                    else
                    {
                        // Finished warning without seeing player
                        ChangeState(NpcState.Patrol);
                    }
                    // ChangeState(NpcState.Patrol);
                }
            }
        }

        private void UpdateAlert()
        {
            alertTimer -= Time.deltaTime;

            if (CanSeePlayer())
            {
                UpdateLastSeenPlayerPos(player.position);
                ChangeState(NpcState.Chase);
                return;
            }

            BlackboardSystem blackboard = BlackboardSystem.Instance;
            if (blackboard != null && blackboard.HasFreshChaseInfo())
            {
                if (
                    // blackboard.LastKnownPlayerTime > lastConsumedChaseInfoTime &&
                    blackboard.LastKnownPlayerTime > localLastKnownPlayerTime
                )
                {
                    UpdateLastSeenPlayerPos(blackboard.LastKnownPlayerPosition);
                    lastConsumedChaseInfoTime = blackboard.LastKnownPlayerTime;
                    if (Vector3.Distance(transform.position, lastSeenPlayerPos) <= chaseDistanceGlobal)
                        ChangeState(NpcState.Chase, true);
                    return;
                }
            }

            if (Vector3.Distance(transform.position, lastSeenPlayerPos) <= chaseDistanceGlobal)
            {
                MoveTo(lastSeenPlayerPos, warnSpeed);
                UpdateLastSeenPlayerPos(nav.destination);
            }
            else
                Patrol(warnSpeed);
            if (alertTimer <= 0f || Vector3.Distance(transform.position, lastSeenPlayerPos) < 0.1f)
                ChangeState(NpcState.Patrol);
        }

        private void UpdateChase()
        {
            BlackboardSystem blackboard = BlackboardSystem.Instance;

            bool sees = CanSeePlayer();
            bool teamHasInfo = blackboard != null && blackboard.HasFreshChaseInfo();

            if (sees)
            {
                UpdateLastSeenPlayerPos(player.position);
                chaseLoseTimer = chaseLoseDelay;
                blackboard?.ReportPlayerSeen(player.position);
            }
            else
            {
                if (teamHasInfo)
                {
                    if (
                        // blackboard.LastKnownPlayerTime > lastConsumedChaseInfoTime &&
                        blackboard.LastKnownPlayerTime > localLastKnownPlayerTime
                    )
                    {
                        UpdateLastSeenPlayerPos(blackboard.LastKnownPlayerPosition);
                        lastConsumedChaseInfoTime = blackboard.LastKnownPlayerTime;
                    }

                    chaseLoseTimer = chaseLoseDelay;
                }
                else
                {
                    chaseLoseTimer -= Time.deltaTime;
                    if (chaseLoseTimer <= 0f)
                    {
                        ChangeState(NpcState.Alert);
                        return;
                    }
                }

                // if (Vector2.Distance(lastSeenPlayerPos, transform.position) < 0.0001f)
                if (nav.remainingDistance < 0.0001f)
                {
                    ChangeState(NpcState.Alert);
                    return;
                }
            }

            MoveTo(lastSeenPlayerPos, chaseSpeed);
            UpdateLastSeenPlayerPos(nav.destination);

            if (sees && player != null)
            {
                float d = Vector3.Distance(transform.position, player.position);
                if (d <= attackDistance)
                {
                    // 1. Stop global music and global SFX
                    AudioManager.Instance.StopAllMusic();

                    // 2. Find all NPCs and stop their footsteps
                    NpcController[] allNpcs = FindObjectsOfType<NpcController>();
                    foreach (NpcController npc in allNpcs)
                    {
                        // if (npc.npcAudioSource != null) npc.npcAudioSource.Stop();
                    }

                    // 3. Play the game over sound
                    AudioManager.Instance.PlayGlobalSFX(AudioManager.Instance.gameOverClip);
                    ChangeState(NpcState.Attack);
                    GameUIManager.Instance.TurnGameOverMenu(true, false);
                    Time.timeScale = 0;
                }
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
            if (dist > attackDistance * 1.1f && CanSeePlayer())
            {
                UpdateLastSeenPlayerPos(player.position);
                ChangeState(NpcState.Chase);
                return;
            }

            if (!CanSeePlayer())
                ChangeState(NpcState.Alert);
        }
        private void UpdateLastSeenPlayerPos(Vector2 newPosition)
        {
            lastSeenPlayerPos = newPosition;
            localLastKnownPlayerTime = Time.time;
        }

        #endregion

        #region --- Helpers ---

        private void MoveTo(Vector3 pos, float speed)
        {
            nav.speed = speed;
            nav.isStopped = false;
            nav.SetDestination(pos);
        }

        private void StopMoving()
        {
            nav.isStopped = true;
            nav.velocity = Vector3.zero;
        }

        private void FaceTowards(Vector3 target)
        {
            Vector3 dir = target - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) return;
        }

        private bool CanSeePlayer()
        {
            if (player == null || eyes == null) return false;
            if (PlayerContainer.Instance && PlayerContainer.Instance.IsHiding()) return false;
            Vector3 origin = eyes.position;
            Vector3 toTarget = player.position - origin;
            float dist = toTarget.magnitude;
            if (dist > viewRadius) return false;

            Vector2 dir = toTarget.normalized;
            if (Vector2.Angle(eyes.up, dir) > viewAngle * 0.5f)
                return false;

            if (Physics2D.Raycast(origin, dir, dist, obstacleMask))
                return false;

            return true;
        }

        #endregion

        #region --- State Management ---

        public void ChangeState(NpcState newState, bool fromBlackboard = false)
        {
            if (currentState == NpcState.Sleep) return;
            if (currentState == newState) return;

            ExitState(currentState);
            currentState = newState;
            EnterState(newState, fromBlackboard);

#if UNITY_EDITOR
            Debug.Log($"[{name}] → {currentState}");
#endif
        }

        private void EnterState(NpcState state, bool fromBlackboard)
        {
            BlackboardSystem blackboard = BlackboardSystem.Instance;

            switch (state)
            {
                case NpcState.Idle:
                    idleTimer = idleDuration;
                    StopMoving();
                    break;

                case NpcState.Patrol:
                    if (patrolPoints?.Length > 0)
                        MoveTo(patrolPoints[patrolIndex], patrolSpeed);
                    break;

                case NpcState.Warn:
                    warnRotating = false;
                    remainingWarnRotation = 0f;
                    playerVisibleTimer = 0f;
                    break;

                case NpcState.Alert:
                    alertTimer = alertDuration;
                    // If this Alert comes from local logic (lost target, woke up, etc.),
                    // report it to the blackboard so it can spread to others after a delay.
                    if (!fromBlackboard && blackboard != null)
                    {
                        blackboard.ReportAlert(this);
#if UNITY_EDITOR
                        Debug.Log($"[{name}] : report global alert");
#endif
                    }

                    // Optionally pull team last-known chase info, if any.
                    if (blackboard != null && blackboard.HasFreshChaseInfo())
                    {
                        if (!CanSeePlayer())
                            UpdateLastSeenPlayerPos(blackboard.LastKnownPlayerPosition);
                        lastConsumedChaseInfoTime = blackboard.LastKnownPlayerTime;
                    }
                    break;

                case NpcState.Chase:
                    chaseLoseTimer = chaseLoseDelay;
                    if (!fromBlackboard)
                    {
                        Vector3 start = player ? player.position : lastSeenPlayerPos;
                        UpdateLastSeenPlayerPos(start);
                        blackboard?.ReportInitialChase(this, start);
                        lastConsumedChaseInfoTime = blackboard?.LastKnownPlayerTime ?? 0f;
                    }
                    MoveTo(lastSeenPlayerPos, chaseSpeed);
                    UpdateLastSeenPlayerPos(nav.destination);
                    break;

                case NpcState.Attack:
                    StopMoving();
                    break;

                case NpcState.Sleep:
                    // Permanent death: unregister and disable movement
                    StopMoving();
                    nav.enabled = false;
                    BlackboardSystem.Instance?.UnregisterNpc(this);
                    break;
            }
        }

        private void ExitState(NpcState state) { }

        #endregion

        #region --- Blackboard Events ---

        public void OnGlobalAlert()
        {
            if (currentState == NpcState.Sleep ||
                currentState == NpcState.Alert ||
                currentState == NpcState.Chase ||
                currentState == NpcState.Attack)
                return;

            ChangeState(NpcState.Alert, true);
#if UNITY_EDITOR
            Debug.Log($"[{name}] : global alert is triggered");
#endif
        }

        public void OnGlobalChaseStart(Vector3 pos, float infoTime)
        {
            if (currentState == NpcState.Sleep || currentState == NpcState.Chase || currentState == NpcState.Attack) return;

            if (!CanSeePlayer())
                UpdateLastSeenPlayerPos(pos);
            lastConsumedChaseInfoTime = infoTime;

            if (Vector3.Distance(transform.position, pos) <= chaseDistanceGlobal)
                if (currentState != NpcState.Chase)
                    ChangeState(NpcState.Chase, true);
        }

        public void Die()
        {
            ChangeState(NpcState.Sleep);
        }

        #endregion
    }
}
