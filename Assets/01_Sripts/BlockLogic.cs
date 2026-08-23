using UnityEngine;

public class BlockLogic : MonoBehaviour
{
    [Header("Movimiento")]
    [SerializeField] private float movementScale = 0.0005f;
    [SerializeField] private float dragSmoothing = 14f;       // Suavizado de posición durante el drag

    [Header("Física al soltar")]
    [SerializeField] private float maxReleaseSpeed = 2.0f;    // Velocidad máxima transferida al bloque al soltar
    [SerializeField] private float releaseSpeedMultiplier = 1.2f; // Amplificador de inercia (>1 = más inestable)

    // ── Estado de drag ────────────────────────────────────────────────────────
    private Camera arCamera;
    private bool isDragging = false;

    private Transform       draggedBlock;
    private Rigidbody       draggedRb;
    private JengaBlock      draggedJengaBlock;
    private BoxCollider     draggedCollider;

    private Vector2 initialTouchPosition;
    private Vector3 initialBlockPosition;
    private Vector3 targetPhysicsPosition;

    // ── Tracking de velocidad del drag ────────────────────────────────────────
    private Vector3 previousTargetPos;
    private Vector3 dragVelocity3D;          // Velocidad 3D calculada frame a frame

    // ─────────────────────────────────────────────────────────────────────────

    void Start()
    {
        arCamera = Camera.main;
    }

    void Update()
    {
        if (Input.touchCount > 0)
        {
            Touch touch = Input.GetTouch(0);
            switch (touch.phase)
            {
                case TouchPhase.Began:
                    StartDragging(touch.position);
                    break;
                case TouchPhase.Moved:
                case TouchPhase.Stationary:
                    if (isDragging) UpdateDragTarget(touch.position);
                    break;
                case TouchPhase.Ended:
                case TouchPhase.Canceled:
                    if (isDragging) StopDragging();
                    break;
            }
        }
        else if (Input.GetMouseButtonDown(0))
        {
            StartDragging(Input.mousePosition);
        }
        else if (Input.GetMouseButton(0) && isDragging)
        {
            UpdateDragTarget(Input.mousePosition);
        }
        else if (Input.GetMouseButtonUp(0) && isDragging)
        {
            StopDragging();
        }
    }

    void FixedUpdate()
    {
        if (!isDragging || draggedRb == null) return;

        // Suavizamos el movimiento para que sea fluido y no teletransporte el bloque
        Vector3 smoothedPos = Vector3.Lerp(
            draggedRb.position,
            targetPhysicsPosition,
            dragSmoothing * Time.fixedDeltaTime
        );

        // Calculamos la velocidad del drag basada en el desplazamiento real del target
        dragVelocity3D = (targetPhysicsPosition - previousTargetPos) / Time.fixedDeltaTime;
        previousTargetPos = targetPhysicsPosition;

        draggedRb.MovePosition(smoothedPos);
    }

    // ─── StartDragging ────────────────────────────────────────────────────────

    void StartDragging(Vector2 screenPosition)
    {
        if (arCamera == null) arCamera = Camera.main;
        if (arCamera == null) return;

        if (JengaGameManager.Instance != null && !JengaGameManager.Instance.CanPlayerInteract())
            return;

        Ray ray = arCamera.ScreenPointToRay(screenPosition);
        if (!Physics.Raycast(ray, out RaycastHit hit)) return;

        JengaBlock block = hit.collider.GetComponentInParent<JengaBlock>();
        if (block == null) return;

        if (JengaGameManager.Instance != null && !JengaGameManager.Instance.CanTouchBlock(block.floorLevel))
            return;

        draggedBlock        = block.transform;
        draggedJengaBlock   = block;
        draggedRb           = block.GetComponent<Rigidbody>();
        draggedCollider     = block.GetComponent<BoxCollider>();

        if (JengaGameManager.Instance != null)
            JengaGameManager.Instance.OnBlockDragStart(block);

        // ── Aislar el bloque: kinematic + trigger → no empuja ni es empujado ──
        if (draggedCollider != null)
            draggedCollider.isTrigger = true;

        if (draggedRb != null)
        {
            draggedRb.linearVelocity    = Vector3.zero;
            draggedRb.angularVelocity   = Vector3.zero;
            draggedRb.isKinematic       = true;
        }

        // ── Congelar la torre para que el drag no la sacuda ───────────────────
        FreezeAllOtherBlocks();

        // ── Inicializar estado ────────────────────────────────────────────────
        initialTouchPosition   = screenPosition;
        initialBlockPosition   = draggedBlock.position;
        targetPhysicsPosition  = initialBlockPosition;
        previousTargetPos      = initialBlockPosition;
        dragVelocity3D         = Vector3.zero;
        isDragging             = true;
    }

    // ─── UpdateDragTarget ────────────────────────────────────────────────────

    void UpdateDragTarget(Vector2 currentScreenPosition)
    {
        if (draggedBlock == null)
        {
            ResetDragState();
            return;
        }

        // Delta en píxeles desde el toque inicial → delta en unidades de mundo
        Vector2 touchDelta       = currentScreenPosition - initialTouchPosition;
        float   horizontalMovement = touchDelta.x * movementScale;
        float   forwardMovement    = touchDelta.y * movementScale;

        // Ejes de la cámara proyectados en el plano horizontal (Y=0)
        Vector3 camRight   = arCamera.transform.right;
        Vector3 camForward = arCamera.transform.forward;
        camRight.y   = 0; camRight.Normalize();
        camForward.y = 0; camForward.Normalize();

        // Movimiento LIBRE en el plano XZ — sin restricción de eje del bloque
        Vector3 rawMovement = camRight   * horizontalMovement
                            + camForward * forwardMovement;
        rawMovement.y = 0;

        // El target en el mundo es: posición inicial + desplazamiento acumulado del dedo
        targetPhysicsPosition = initialBlockPosition + rawMovement;

        // Mantenemos la altura original del bloque (no sube ni baja)
        targetPhysicsPosition.y = initialBlockPosition.y;
    }

    // ─── StopDragging ────────────────────────────────────────────────────────

    void StopDragging()
    {
        if (!isDragging || draggedBlock == null)
        {
            ResetDragState();
            return;
        }

        // Reactivar colisión del bloque antes de soltar
        if (draggedCollider != null)
            draggedCollider.isTrigger = false;

        if (draggedRb != null)
        {
            // Calcular velocidad de salida proporcional al drag — capped por maxReleaseSpeed
            // Un drag lento → poca velocidad; un drag rápido → desestabiliza la torre
            Vector3 releaseVelocity = dragVelocity3D * releaseSpeedMultiplier;
            releaseVelocity.y = 0; // No lanzar el bloque hacia arriba/abajo

            float speed = releaseVelocity.magnitude;
            if (speed > maxReleaseSpeed)
                releaseVelocity = releaseVelocity.normalized * maxReleaseSpeed;

            draggedRb.isKinematic = false;
            draggedRb.useGravity  = true;
            draggedRb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            draggedRb.linearVelocity  = releaseVelocity;
            draggedRb.angularVelocity = Vector3.zero;
        }

        if (draggedJengaBlock != null)
            draggedJengaBlock.wasTouchedByPlayer = true;

        // ── Liberar constraints del resto de la torre ─────────────────────────
        UnfreezeAllBlocks();

        ResetDragState();
    }

    // ─── Helpers ──────────────────────────────────────────────────────────────

    /// <summary>
    /// Congela posición X/Z y rotaciones X/Z de todos los bloques excepto el arrastrado.
    /// Así el drag del bloque no sacude la torre.
    /// </summary>
    private void FreezeAllOtherBlocks()
    {
        JengaBlock[] allBlocks = Object.FindObjectsByType<JengaBlock>(FindObjectsSortMode.None);
        foreach (JengaBlock b in allBlocks)
        {
            if (b == null || b.transform == draggedBlock) continue;
            Rigidbody r = b.GetComponent<Rigidbody>();
            if (r != null && !r.isKinematic)
            {
                r.constraints = RigidbodyConstraints.FreezePositionX
                              | RigidbodyConstraints.FreezePositionZ
                              | RigidbodyConstraints.FreezeRotationX
                              | RigidbodyConstraints.FreezeRotationZ;
            }
        }
    }

    /// <summary>
    /// Libera todos los constraints de la torre al soltar el bloque.
    /// La física natural de Unity se encarga del resto.
    /// </summary>
    private void UnfreezeAllBlocks()
    {
        JengaBlock[] allBlocks = Object.FindObjectsByType<JengaBlock>(FindObjectsSortMode.None);
        foreach (JengaBlock b in allBlocks)
        {
            if (b == null) continue;
            Rigidbody r = b.GetComponent<Rigidbody>();
            if (r != null)
                r.constraints = RigidbodyConstraints.None;
        }
    }

    private void ResetDragState()
    {
        isDragging          = false;
        draggedBlock        = null;
        draggedRb           = null;
        draggedJengaBlock   = null;
        draggedCollider     = null;
        dragVelocity3D      = Vector3.zero;
    }
}