using UnityEngine;

public class JengaTowerMonitor : MonoBehaviour
{
    [SerializeField] private float gracePeriod = 0.4f;
    [SerializeField] private int fallenBlocksThreshold = 2;
    [SerializeField] private float belowGroundMargin = 0.02f;
    [SerializeField] private float tipDotThreshold = 0.5f;
    [SerializeField] private float missedTableMargin = 0.05f;

    private float checkTimer;
    private JengaGameManager.GameState lastState;

    void Start()
    {
        checkTimer = gracePeriod;
    }

    void Update()
    {
        JengaGameManager gm = JengaGameManager.Instance;
        if (gm == null || gm.isGameOver) return;

        bool shouldCheck = gm.currentState == JengaGameManager.GameState.PLAYER_TURN
                         || gm.currentState == JengaGameManager.GameState.STABILITY_CHECK;

        if (gm.currentState != lastState)
        {
            checkTimer = gracePeriod;
            lastState = gm.currentState;
        }

        if (!shouldCheck) return;

        if (gm.surfacePlane != null && gm.currentMovedBlock != null &&
            gm.currentState == JengaGameManager.GameState.PLAYER_TURN)
        {
            Collider fc = gm.surfacePlane.GetComponent<Collider>();
            float gY = fc != null ? fc.bounds.max.y : gm.surfacePlane.position.y;

            if (gY - gm.currentMovedBlock.transform.position.y > missedTableMargin)
            {
                gm.RelocateBlockToTop(gm.currentMovedBlock);
                return;
            }
        }

        if (checkTimer > 0)
        {
            checkTimer -= Time.deltaTime;
            return;
        }

        if (gm.surfacePlane == null) return;

        Collider floorCollider = gm.surfacePlane.GetComponent<Collider>();
        float groundY = floorCollider != null ? floorCollider.bounds.max.y : gm.surfacePlane.position.y;

        JengaBlock[] blocks = Object.FindObjectsByType<JengaBlock>(FindObjectsSortMode.None);
        int fallenBlocksCount = 0;

        foreach (var block in blocks)
        {
            if (block == null) continue;
            if (gm.currentMovedBlock != null && block == gm.currentMovedBlock) continue;

            bool isBelowGround = block.transform.position.y < groundY - belowGroundMargin;
            bool isTippedOver = Vector3.Dot(block.transform.up, Vector3.up) < tipDotThreshold;

            if (isBelowGround || isTippedOver)
            {
                fallenBlocksCount++;
            }
        }

        if (fallenBlocksCount >= fallenBlocksThreshold)
        {
            gm.TriggerTowerCollapse("La torre se ha desestabilizado y colapsado");
        }
    }
}