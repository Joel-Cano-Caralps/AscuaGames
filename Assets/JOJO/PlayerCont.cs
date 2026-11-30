using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Movimiento de personaje 3D para cámara estática.
/// WASD mueve al personaje en relación a la cámara y lo gira hacia donde se mueve.
/// Requiere un CharacterController en el mismo GameObject.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerCont : MonoBehaviour
{
    [Header("Input")]
    [Tooltip("Acción 'Move' de tipo Value / Vector2 (WASD)")]
    [SerializeField] private InputActionReference moveAction;

    [Header("Movimiento")]
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float rotationSpeed = 720f; // grados por segundo
    [SerializeField] private float gravity = -20f;

    [Header("Referencias")]
    [Tooltip("Si se deja vacío se usa Camera.main")]
    [SerializeField] private Transform cameraTransform;

    private CharacterController controller;
    private float verticalVelocity;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();

        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;
    }

    private void OnEnable()
    {
        if (moveAction != null)
            moveAction.action.Enable();
    }

    private void OnDisable()
    {
        if (moveAction != null)
            moveAction.action.Disable();
    }

    private void Update()
    {
        Vector2 input = moveAction != null ? moveAction.action.ReadValue<Vector2>() : Vector2.zero;

        // Direcciones de la cámara aplanadas al plano horizontal
        Vector3 camForward = cameraTransform.forward;
        Vector3 camRight = cameraTransform.right;
        camForward.y = 0f;
        camRight.y = 0f;
        camForward.Normalize();
        camRight.Normalize();

        // W = "arriba" en pantalla, D = "derecha" en pantalla
        Vector3 moveDir = camForward * input.y + camRight * input.x;
        moveDir = Vector3.ClampMagnitude(moveDir, 1f);

        // Girar hacia la dirección de movimiento
        if (moveDir.sqrMagnitude > 0.001f)
        {
            Quaternion targetRotation = Quaternion.LookRotation(moveDir, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);
        }

        // Gravedad
        if (controller.isGrounded && verticalVelocity < 0f)
            verticalVelocity = -2f;
        verticalVelocity += gravity * Time.deltaTime;

        Vector3 velocity = moveDir * moveSpeed;
        velocity.y = verticalVelocity;

        controller.Move(velocity * Time.deltaTime);
    }
}