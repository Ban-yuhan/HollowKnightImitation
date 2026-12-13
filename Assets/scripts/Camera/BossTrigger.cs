using UnityEngine;

public class BossTrigger : MonoBehaviour
{
    [SerializeField] private DoorLock doorLock;
    [SerializeField] private BossPattern bossPattern;

    private bool isTriggered = false;

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (isTriggered || !collision.CompareTag("Player"))
        {
            return;
        }

        if (Camera.main != null && Camera.main.TryGetComponent<CameraFollow2D>(out CameraFollow2D cameraFollow))
        {
            cameraFollow.SetisInBossRoom(true);
        }

        if (doorLock == null)
        {
            GameObject doorObj = GameObject.Find("DoorLock");
            doorLock = doorObj != null ? doorObj.GetComponent<DoorLock>() : FindAnyObjectByType<DoorLock>();
        }
        if (doorLock != null)
        {
            doorLock.GateDown();
        }

        if (bossPattern == null)
        {
            GameObject bossObj = GameObject.Find("Boss");
            bossPattern = bossObj != null ? bossObj.GetComponent<BossPattern>() : FindAnyObjectByType<BossPattern>();
        }
        if (bossPattern != null)
        {
            bossPattern.ActivateBoss();
        }

        isTriggered = true;
    }
}
