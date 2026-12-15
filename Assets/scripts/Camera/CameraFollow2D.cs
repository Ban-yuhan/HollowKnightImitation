using UnityEngine;

public class CameraFollow2D : MonoBehaviour
{
    public Transform target;
    public float smoothTime = 0.15f;
    [SerializeField] private Vector2 followOffset = Vector2.zero;

    [SerializeField] private Vector2 bossRoomFixedPosition = new Vector2(36.97f, 3.12f);

    private bool isInBossRoom = false;
    private Vector3 velocity = Vector3.zero;

    private float shakeTimer = 0f;
    private float shakeDuration = 0f;
    private float shakeMagnitude = 0f;

    private void LateUpdate()
    {
        if (target == null) return;

        Vector3 targetPosition = !isInBossRoom
            ? new Vector3(target.position.x + followOffset.x, target.position.y + followOffset.y, transform.position.z)
            : new Vector3(bossRoomFixedPosition.x, bossRoomFixedPosition.y, transform.position.z);

        Vector3 basePosition = Vector3.SmoothDamp(transform.position, targetPosition, ref velocity, smoothTime);

        if (shakeTimer > 0f)
        {
            shakeTimer -= Time.unscaledDeltaTime;
            float decay = shakeDuration > 0f ? Mathf.Clamp01(shakeTimer / shakeDuration) : 0f;
            Vector2 offset = Random.insideUnitCircle * (shakeMagnitude * decay);
            basePosition.x += offset.x;
            basePosition.y += offset.y;
        }

        transform.position = basePosition;
    }

    public void TriggerShake(float duration = 0.15f, float magnitude = 0.18f)
    {
        if (magnitude >= shakeMagnitude || shakeTimer <= 0f)
        {
            shakeDuration = Mathf.Max(0.01f, duration);
            shakeTimer = shakeDuration;
            shakeMagnitude = magnitude;
        }
    }

    public bool GetisInBossRoom() => isInBossRoom;

    public void SetisInBossRoom(bool value)
    {
        isInBossRoom = value;
    }
}
