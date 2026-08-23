using UnityEngine;
using System.Collections;
[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(BoxCollider))]
public class JengaBlock : MonoBehaviour
{
    [Header("Datos de Reglas")]
    public int floorLevel;
    public bool hasFallen = false;
    public bool wasTouchedByPlayer = false;
    public bool isExtracting = false;
    private Rigidbody rb;
    private Vector3 initialPosition;
    private Quaternion initialRotation;
    void Start()
    {
        rb = GetComponent<Rigidbody>();
        initialPosition = transform.position;
        initialRotation = transform.rotation;
        rb.centerOfMass = Vector3.zero;
    }
    public void ExtractBlockSmoothly(Vector3 direction, float distance = 0.75f, float duration = 0.3f)
    {
        if (isExtracting) return;
        StartCoroutine(SmoothExtractionRoutine(direction, distance, duration));
    }
    private IEnumerator SmoothExtractionRoutine(Vector3 direction, float distance, float duration)
    {
        isExtracting = true;
        wasTouchedByPlayer = true;
        if (rb == null) rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;
        Vector3 startPos = transform.position;
        Vector3 targetPos = startPos + (direction.normalized * distance);
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            t = t * t * (3f - 2f * t);
            transform.position = Vector3.Lerp(startPos, targetPos, t);
            yield return null;
        }
        rb.isKinematic = false;
        rb.WakeUp();
        rb.linearVelocity = direction.normalized * 0.8f;
        isExtracting = false;
    }
    private void OnCollisionEnter(Collision collision)
    {
        bool isGround = collision.gameObject.CompareTag("Ground") || collision.gameObject.name.Contains("Plane");
        bool isActiveBlock = JengaGameManager.Instance != null && JengaGameManager.Instance.currentMovedBlock == this;

        if (isGround && isActiveBlock && !hasFallen)
        {
            hasFallen = true;
            Invoke(nameof(TriggerRelocation), 0.4f);
        }
    }
    private void TriggerRelocation()
    {
        if (JengaGameManager.Instance != null)
        {
            JengaGameManager.Instance.RelocateBlockToTop(this);
        }
        wasTouchedByPlayer = false;
        hasFallen = false;
    }
    void OnDisable()
    {
        CancelInvoke();
        StopAllCoroutines();
    }
    public void ResetBlock()
    {
        CancelInvoke();
        StopAllCoroutines();
        if (rb == null) rb = GetComponent<Rigidbody>();
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.Sleep();
        transform.SetPositionAndRotation(initialPosition, initialRotation);
        hasFallen = false;
        wasTouchedByPlayer = false;
        isExtracting = false;
    }
}