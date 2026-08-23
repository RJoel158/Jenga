using UnityEngine;

public class BlockLogic : MonoBehaviour
{
    [SerializeField] private float movementScale = 0.0005f;
    [SerializeField] private float axisLockDeadzone = 15f;

    private enum DragAxis { None, Horizontal, Vertical }
    private DragAxis lockedAxis = DragAxis.None;

    private Camera arCamera;
    private bool isDragging = false;

    private Transform draggedBlock;
    private Rigidbody draggedRb;
    private JengaBlock draggedJengaBlock;
    private BoxCollider draggedCollider;

    private Vector2 initialTouchPosition;
    private Vector3 initialBlockPosition;
    private Vector3 targetPhysicsPosition;

    private const float FULL_EXTRACTION_DISTANCE = 0.080f;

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
        if (isDragging && draggedRb != null)
        {
            draggedRb.MovePosition(targetPhysicsPosition);
        }
    }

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

        draggedBlock = block.transform;
        draggedJengaBlock = block;
        draggedRb = block.GetComponent<Rigidbody>();
        draggedCollider = block.GetComponent<BoxCollider>();

        if (JengaGameManager.Instance != null)
            JengaGameManager.Instance.OnBlockDragStart(block);

        // Al extraerlo, desactivamos su colisión sólida para que no levante ni empuje los pisos vecinos
        if (draggedCollider != null)
        {
            draggedCollider.isTrigger = true;
        }

        if (draggedRb != null)
        {
            draggedRb.linearVelocity = Vector3.zero;
            draggedRb.angularVelocity = Vector3.zero;
            draggedRb.isKinematic = true;
        }

        // Congelar movimientos innecesarios del resto de la torre para mantenerla firme al sacar la pieza
        JengaBlock[] allBlocks = Object.FindObjectsByType<JengaBlock>(FindObjectsSortMode.None);
        foreach (JengaBlock b in allBlocks)
        {
            if (b != null && b.transform != draggedBlock)
            {
                Rigidbody r = b.GetComponent<Rigidbody>();
                if (r != null && !r.isKinematic)
                {
                    r.constraints = RigidbodyConstraints.FreezePositionX |
                                    RigidbodyConstraints.FreezePositionZ |
                                    RigidbodyConstraints.FreezeRotationX |
                                    RigidbodyConstraints.FreezeRotationZ;
                }
            }
        }

        isDragging = false;
        initialTouchPosition = screenPosition;
        initialBlockPosition = draggedBlock.position;
        targetPhysicsPosition = initialBlockPosition;
        isDragging = true;
    }

    void UpdateDragTarget(Vector2 currentScreenPosition)
    {
        if (draggedBlock == null)
        {
            isDragging = false;
            return;
        }

        Vector2 touchDelta = currentScreenPosition - initialTouchPosition;
        float horizontalMovement = touchDelta.x * movementScale;
        float forwardMovement = touchDelta.y * movementScale;

        Vector3 camRight = arCamera.transform.right;
        Vector3 camForward = arCamera.transform.forward;
        camForward.y = 0; camForward.Normalize();
        camRight.y = 0; camRight.Normalize();

        Vector3 rawMovement =
            camRight * horizontalMovement +
            camForward * forwardMovement;
        rawMovement.y = 0;

        Vector3 slideAxis = draggedBlock.forward;
        float slideAmount = Vector3.Dot(rawMovement, slideAxis);
        Vector3 constrainedMovement = slideAxis * slideAmount;

        Vector3 targetPos = initialBlockPosition + constrainedMovement;

        if (draggedCollider != null)
        {
            draggedCollider.isTrigger = false;
        }

        JengaBlock extracted = draggedJengaBlock;
        ResetDragState();

        if (JengaGameManager.Instance != null && extracted != null)
        {
            JengaGameManager.Instance.RelocateBlockToTop(extracted);
        }
    }

    void StopDragging()
    {
        if (!isDragging || draggedBlock == null)
        {
            ResetDragState();
            return;
        }

        if (draggedCollider != null)
        {
            draggedRb.linearVelocity = Vector3.zero;
            draggedRb.angularVelocity = Vector3.zero;
            draggedRb.isKinematic = false;
            draggedRb.useGravity = true;
            // Forzamos un modo de colisión estable para evitar traspasos bruscos al soltar
            draggedRb.collisionDetectionMode = CollisionDetectionMode.Discrete;
        }

        if (draggedJengaBlock != null)
        {
            draggedJengaBlock.wasTouchedByPlayer = true;
        }

        // Restablecer restricciones de forma controlada en la torre sin golpear la estructura
        JengaBlock[] allBlocks = Object.FindObjectsByType<JengaBlock>(FindObjectsSortMode.None);
        foreach (JengaBlock b in allBlocks)
        {
            if (b != null)
            {
                Rigidbody r = b.GetComponent<Rigidbody>();
                if (r != null)
                {
                    // Liberamos rotaciones pero mantenemos una pequeña restricción de posición horizontal extra 
                    // un instante para que el motor asiente los bloques de forma orgánica
                    r.constraints = RigidbodyConstraints.None;
                }
            }
        }

        isDragging = false;
        lockedAxis = DragAxis.None;
        draggedBlock = null;
        draggedRb = null;
        draggedJengaBlock = null;
        draggedCollider = null;
    }

    void ResetDragState()
    {
        isDragging = false;
        lockedAxis = DragAxis.None;
        draggedBlock = null;
        draggedRb = null;
        draggedJengaBlock = null;
        draggedCollider = null;
    }
}