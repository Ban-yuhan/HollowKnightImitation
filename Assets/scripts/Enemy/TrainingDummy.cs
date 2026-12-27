using System.Collections;
using UnityEngine;

/// <summary>
/// 회복/소울 튜토리얼 구역에 배치되는 할로우 나이트 스타일 훈련용 허수아비.
/// 죽지 않으며 타격 시 탄성 흔들림, 백색 피격 섬광, 파편 연출을 재생하고
/// Enemy 태그 + IDamageable을 통해 플레이어가 소울을 수급할 수 있게 한다.
/// </summary>
public class TrainingDummy : MonoBehaviour, IDamageable
{
    [Header("흔들림(탄성 스프링) 연출")]
    [SerializeField] private float hitTiltImpulse = 260f;
    [SerializeField] private float springStiffness = 180f;
    [SerializeField] private float springDamping = 11f;
    [SerializeField] private float maxTiltAngle = 28f;
    [SerializeField] private float flashDuration = 0.07f;

    [Header("타격 이펙트 스프라이트")]
    [SerializeField] private Sprite[] hitParticleSprites;

    private SpriteRenderer sr;
    private Transform playerTransform;
    private Color originalColor = Color.white;
    private Coroutine flashRoutine;

    private float tiltAngle = 0f;
    private float tiltVelocity = 0f;

    private void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        if (sr != null) originalColor = sr.color;
    }

    private void Start()
    {
        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null) playerTransform = playerObj.transform;
    }

    private void Update()
    {
        if (Mathf.Abs(tiltAngle) > 0.01f || Mathf.Abs(tiltVelocity) > 0.01f)
        {
            float dt = Time.deltaTime;
            float accel = -springStiffness * tiltAngle - springDamping * tiltVelocity;
            tiltVelocity += accel * dt;
            tiltAngle = Mathf.Clamp(tiltAngle + tiltVelocity * dt, -maxTiltAngle, maxTiltAngle);
            transform.localRotation = Quaternion.Euler(0f, 0f, tiltAngle);
        }
        else
        {
            tiltAngle = 0f;
            tiltVelocity = 0f;
            transform.localRotation = Quaternion.identity;
        }
    }

    public void TakeDamage(int damage)
    {
        if (damage <= 0) return;

        float pushDir = 1f;
        if (playerTransform != null)
        {
            pushDir = transform.position.x >= playerTransform.position.x ? -1f : 1f;
        }

        // 때린 방향 반대로 기울어졌다가 탄성으로 복귀
        tiltVelocity += pushDir * hitTiltImpulse;

        if (sr != null)
        {
            if (flashRoutine != null) StopCoroutine(flashRoutine);
            flashRoutine = StartCoroutine(FlashRoutine());
        }

        SpawnHitDebris(-pushDir);
    }

    private IEnumerator FlashRoutine()
    {
        sr.color = new Color(5f, 5f, 5f, 1f);
        yield return new WaitForSeconds(flashDuration);
        sr.color = originalColor;
        flashRoutine = null;
    }

    private void SpawnHitDebris(float awayDir)
    {
        if (hitParticleSprites == null || hitParticleSprites.Length == 0) return;

        Vector3 center = transform.position + Vector3.up * 0.9f;
        int order = sr != null ? sr.sortingOrder + 2 : 4;
        for (int i = 0; i < 5; i++)
        {
            Vector2 vel = new Vector2(awayDir * Random.Range(1.8f, 4.5f) + Random.Range(-1f, 1f), Random.Range(1.5f, 4.2f));
            OneShotVfx.Spawn(
                hitParticleSprites,
                center + new Vector3(Random.Range(-0.2f, 0.2f), Random.Range(-0.2f, 0.2f), 0f),
                Random.Range(0f, 360f),
                Vector2.one * Random.Range(0.14f, 0.26f),
                Vector2.zero,
                Random.Range(0.22f, 0.38f),
                new Color(0.95f, 0.92f, 0.85f, 0.9f),
                order,
                vel);
        }
    }
}
