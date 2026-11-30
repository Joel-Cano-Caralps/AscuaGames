using System.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : NetworkBehaviour
{
    public enum PlayerState { Idle, Walking, Running }
    public PlayerState CurrentState => netState.Value;

    [Header("Input")]
    [SerializeField] InputActionAsset inputActions;

    [Header("Movement Settings")]
    [SerializeField] float walkSpeed = 4f;
    [SerializeField] float runSpeed = 8f;
    [SerializeField] float acceleration = 20f;
    [SerializeField] float rotationSpeed = 10f;
    [SerializeField] float fallForce = 9.81f;
    [SerializeField] float maxSlopeAngle = 45f;

    [Header("Ground Check")]
    [SerializeField] float groundCheckDistance = 0.3f;
    [SerializeField] float groundCheckRadius = 0.25f;
    private Vector3 groundSpherePos;
    [SerializeField] LayerMask groundLayer;
    [SerializeField] private ParticleSystem movementParticles;
    [SerializeField] private GameObject stunBirds;

    // Variables sincronizadas en red para que todos vean el estado y animaciones
    private readonly NetworkVariable<PlayerState> netState = new NetworkVariable<PlayerState>(
        PlayerState.Idle,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Owner
    );

    private readonly NetworkVariable<bool> netStunned = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Owner
    );

    private readonly NetworkVariable<bool> netDizzy = new NetworkVariable<bool>(
        false,
        NetworkVariableReadPermission.Everyone,
        NetworkVariableWritePermission.Owner
    );

    InputAction moveAction;
    InputAction sprintAction;
    Rigidbody rb;
    Transform cam;
    Animator animator;
    private Grab playerGrabScript;
    PlayerState currentState = PlayerState.Idle;
    Vector3 lastMoveDir;
    public bool IsStunned => !controlEnabled;
    Coroutine stunRoutine;
    Vector3 force;
    Vector3 groundNormal = Vector3.up;
    private bool canMove, tooSteep, controlEnabled = true;
    Vector3 groundRayOrigin => transform.position + Vector3.up * 0.2f;
    float groundRayLength => 0.2f + groundCheckDistance;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        animator = GetComponentInChildren<Animator>();
        playerGrabScript = GetComponent<Grab>();

        if (inputActions != null)
        {
            moveAction = inputActions.FindAction("Move");
            sprintAction = inputActions.FindAction("Sprint");
        }

        lastMoveDir = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        groundSpherePos = transform.position;
    }

    public override void OnNetworkSpawn()
    {
        // Suscribir cambios visuales para TODOS los jugadores (local y remotos)
        netState.OnValueChanged += OnStateChanged;
        netStunned.OnValueChanged += OnStunnedChanged;
        netDizzy.OnValueChanged += OnDizzyChanged;

        // Aplicar estado inicial por si el jugador entra con una partida ya empezada
        ApplyStateVisuals(netState.Value);
        ApplyStunVisuals(netStunned.Value);
        ApplyDizzyVisuals(netDizzy.Value);

        if (!IsOwner) return;

        if (Camera.main != null)
            cam = Camera.main.transform;

        if (moveAction != null) moveAction.Enable();
        if (sprintAction != null) sprintAction.Enable();
    }

    public override void OnNetworkDespawn()
    {
        netState.OnValueChanged -= OnStateChanged;
        netStunned.OnValueChanged -= OnStunnedChanged;
        netDizzy.OnValueChanged -= OnDizzyChanged;

        if (!IsOwner) return;

        if (moveAction != null) moveAction.Disable();
        if (sprintAction != null) sprintAction.Disable();
    }

    void FixedUpdate()
    {
        if (!IsSpawned || !IsOwner) return;

        if (cam == null && Camera.main != null)
            cam = Camera.main.transform;

        if (!controlEnabled)
        {
            SetLocalState(PlayerState.Idle);
            Vector3 vel = rb.linearVelocity;
            Vector3 horizontal = Vector3.ProjectOnPlane(vel, Vector3.up);
            Vector3 brake = -horizontal * acceleration;
            rb.AddForce(brake, ForceMode.Acceleration);
            if (!IsGrounded()) rb.AddForce(Vector3.down * fallForce, ForceMode.Acceleration);
            return;
        }

        Vector2 input = moveAction != null
            ? Vector2.ClampMagnitude(moveAction.ReadValue<Vector2>(), 1f)
            : Vector2.zero;

        Vector3 dir = GetMoveDirection(input);
        bool grounded = IsGrounded();

        if (dir.sqrMagnitude > 0.01f) lastMoveDir = dir.normalized;

        Rotate();

        tooSteep = Vector3.Angle(Vector3.up, groundNormal) > maxSlopeAngle;
        canMove = grounded && !tooSteep;

        if (canMove) Move(dir);
        else if (!grounded) rb.AddForce(Vector3.down * fallForce, ForceMode.Acceleration);

        bool isMoving = canMove && dir.sqrMagnitude > 0.01f;

        if (!isMoving)
        {
            SetLocalState(PlayerState.Idle);
        }
        else
        {
            bool running = sprintAction != null && sprintAction.IsPressed();
            SetLocalState(running ? PlayerState.Running : PlayerState.Walking);
        }
    }

    void Update()
    {
        if (!IsSpawned) return;

        // Solo el dueño comprueba si su InputActionAsset cambió a Dizzy
        if (IsOwner)
        {
            bool isDizzy = inputActions != null && inputActions.name == "DizzyPlayerActions";
            if (netDizzy.Value != isDizzy)
                netDizzy.Value = isDizzy;
        }
    }

    void SetLocalState(PlayerState newState)
    {
        currentState = newState;
        if (netState.Value != newState)
            netState.Value = newState;
    }

    // --- CALLBACKS VISUALES (SE EJECUTAN EN TODOS LOS CLIENTES) ---

    void OnStateChanged(PlayerState previous, PlayerState current)
    {
        ApplyStateVisuals(current);
    }

    void ApplyStateVisuals(PlayerState state)
    {
        if (animator != null)
        {
            bool idle = state == PlayerState.Idle;
            animator.SetBool("isMoving", !idle);
            animator.SetBool("isRunning", state == PlayerState.Running);
        }

        if (movementParticles != null)
        {
            if (state == PlayerState.Idle) movementParticles.Stop();
            else if (!movementParticles.isPlaying) movementParticles.Play();
        }
    }

    void OnStunnedChanged(bool previous, bool current)
    {
        ApplyStunVisuals(current);
    }

    void ApplyStunVisuals(bool stunned)
    {
        if (animator != null)
            animator.SetBool("stunned", stunned);

        if (stunBirds != null)
            stunBirds.SetActive(stunned || netDizzy.Value);
    }

    void OnDizzyChanged(bool previous, bool current)
    {
        ApplyDizzyVisuals(current);
    }

    void ApplyDizzyVisuals(bool dizzy)
    {
        if (stunBirds != null)
            stunBirds.SetActive(dizzy || netStunned.Value);
    }

    [Rpc(SendTo.Everyone)]
    void TriggerStunAnimRpc()
    {
        if (animator != null)
            animator.SetTrigger("stun");
    }

    // --- MOVIMIENTO Y FÍSICAS ---

    Vector3 GetMoveDirection(Vector2 input)
    {
        if (cam == null)
            return new Vector3(input.x, 0f, input.y).normalized;

        Vector3 forward = Vector3.ProjectOnPlane(cam.forward, Vector3.up).normalized;
        Vector3 right = Vector3.ProjectOnPlane(cam.right, Vector3.up).normalized;
        return forward * input.y + right * input.x;
    }

    void Rotate()
    {
        Vector3 rawNormal = Vector3.up;
        if (Physics.Raycast(groundRayOrigin, Vector3.down, out RaycastHit hit, groundRayLength))
            rawNormal = hit.normal;

        float t = 1f - Mathf.Exp(-rotationSpeed * Time.fixedDeltaTime);
        groundNormal = Vector3.Slerp(groundNormal, rawNormal, t).normalized;

        Vector3 slopeForward = Vector3.ProjectOnPlane(lastMoveDir, groundNormal);
        if (slopeForward.sqrMagnitude < 0.0001f)
            slopeForward = Vector3.ProjectOnPlane(transform.forward, groundNormal);

        Quaternion target = Quaternion.LookRotation(slopeForward.normalized, groundNormal);
        rb.MoveRotation(Quaternion.Slerp(rb.rotation, target, t));
    }

    void Move(Vector3 dir)
    {
        Vector3 currentSlopeDir = Vector3.ProjectOnPlane(dir, groundNormal).normalized * dir.magnitude;
        Vector3 currentSlopeVel = Vector3.ProjectOnPlane(rb.linearVelocity, groundNormal);
        bool running = sprintAction != null && sprintAction.IsPressed();
        Vector3 finalVel = currentSlopeDir * (running ? runSpeed : walkSpeed);
        Vector3 gravityAlongSlope = Vector3.ProjectOnPlane(Physics.gravity, groundNormal);

        force = (finalVel - currentSlopeVel) * acceleration - gravityAlongSlope;
        rb.AddForce(force, ForceMode.Acceleration);
    }

    public bool IsGrounded()
    {
        return Physics.CheckSphere(transform.position, groundCheckRadius, groundLayer, QueryTriggerInteraction.Ignore);
    }

    // --- STUN E INPUT ---

    public void Stun(float time, bool knockOut = false)
    {
        if (!IsOwner) return;

        if (stunRoutine != null) StopCoroutine(stunRoutine);
        stunRoutine = StartCoroutine(StunPlayer(time, knockOut));

        if (knockOut && playerGrabScript != null)
            StartCoroutine(playerGrabScript.Release(0f, .1f, .1f));
    }

    public IEnumerator StunPlayer(float time, bool animation = false)
    {
        controlEnabled = false;
        if (animation)
        {
            netStunned.Value = true;
            TriggerStunAnimRpc();
        }

        yield return new WaitForSeconds(time);

        if (animation)
        {
            netStunned.Value = false;
        }

        controlEnabled = true;
        if (animation)
            stunRoutine = null;
    }

    public void SetInputAction(InputActionAsset inAct)
    {
        if (moveAction != null) moveAction.Disable();
        if (sprintAction != null) sprintAction.Disable();

        inputActions = inAct;
        if (inputActions != null)
        {
            moveAction = inputActions.FindAction("Move");
            sprintAction = inputActions.FindAction("Sprint");
            if (IsOwner)
            {
                if (moveAction != null) moveAction.Enable();
                if (sprintAction != null) sprintAction.Enable();
            }
        }
    }

    void OnDrawGizmos()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawLine(transform.position, transform.position + force);
        Gizmos.DrawSphere(transform.position + force, 0.05f);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = IsGrounded() ? Color.green : Color.yellow;
        Gizmos.DrawWireSphere(groundSpherePos, groundCheckRadius);
    }
}