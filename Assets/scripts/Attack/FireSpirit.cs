using System.Collections.Generic;
using UnityEngine;

public class FireSpirit : MonoBehaviour
{
    [SerializeField] private Rigidbody2D rb;
    [SerializeField] private SpriteRenderer sr;
    [SerializeField] private float moveSpeed = 18.0f;
    [SerializeField] private float duration = 3f;
    [SerializeField] private int damage = 10;

    [Header("소울 발사(Vengeful Spirit) 애니메이션 / 이펙트")]
    [SerializeField] private Sprite[] flightFrames;
    [SerializeField] private Sprite[] castFlashFrames;
    [SerializeField] private Sprite[] ringFrames;
    [SerializeField] private Sprite[] wispFrames;
    [SerializeField] private Sprite[] impactFrames;
    [SerializeField] private float frameRate = 20f;
    [SerializeField] private float trailInterval = 0.032f;

    private float dir = 1f;
    private float elapsed = 0f;
    private float trailTimer = 0f;
    private Vector3 baseScale;
    private readonly HashSet<int> hitEnemyIds = new HashSet<int>();
    private static readonly Color SoulTint = new Color(0.92f, 0.97f, 1f, 1f);

    private void Start()
    {
        if (rb == null) rb = GetComponent<Rigidbody2D>();
        if (sr == null) sr = GetComponent<SpriteRenderer>();
        if (rb != null) rb.gravityScale = 0f;

        baseScale = transform.localScale;
        if (sr != null) sr.sortingOrder = Mathf.Max(sr.sortingOrder, 4);

        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            SpriteRenderer playerSr = player.GetComponent<SpriteRenderer>();
            if (playerSr != null)
            {
                dir = playerSr.flipX ? 1f : -1f;
                if (sr != null) sr.flipX = !playerSr.flipX;
            }
        }

        if (TryGetComponent(out CircleCollider2D circleCol))
        {
            circleCol.offset = new Vector2(Mathf.Abs(circleCol.offset.x) * dir, circleCol.offset.y);
        }

        SpawnCastBurst();
        Destroy(gameObject, duration);
    }

    private void SpawnCastBurst()
    {
        Vector3 origin = transform.position - new Vector3(dir * 0.25f, 0f, 0f);
        int order = sr != null ? sr.sortingOrder + 1 : 5;

        if (castFlashFrames != null && castFlashFrames.Length > 0)
        {
            OneShotVfx.Spawn(castFlashFrames, origin, Random.Range(-15f, 15f), Vector2.one * 0.55f, Vector2.one * 1.45f, 0.18f, SoulTint, order);
        }
        if (ringFrames != null && ringFrames.Length > 0)
        {
            OneShotVfx.Spawn(ringFrames, origin, 0f, new Vector2(0.28f, 0.65f), new Vector2(0.7f, 1.75f), 0.2f, SoulTint, order);
        }

        if (Camera.main != null && Camera.main.TryGetComponent(out CameraFollow2D cam))
        {
            cam.TriggerShake(0.08f, 0.09f);
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        elapsed += dt;

        if (sr != null && flightFrames != null && flightFrames.Length > 0)
        {
            int idx = Mathf.FloorToInt(elapsed * frameRate) % flightFrames.Length;
            sr.sprite = flightFrames[idx];
        }

        // 발사 직후 빠르게 팽창하며 웅장하게 날아가는 펀치 스케일
        float punch = Mathf.Clamp01(elapsed / 0.08f);
        float pulse = 1f + 0.05f * Mathf.Sin(elapsed * 40f);
        transform.localScale = new Vector3(
            baseScale.x * Mathf.Lerp(0.72f, 1.12f, punch) * pulse,
            baseScale.y * Mathf.Lerp(1.25f, 0.96f, punch) * (2f - pulse),
            baseScale.z);

        trailTimer += dt;
        if (trailTimer >= trailInterval)
        {
            trailTimer = 0f;
            Sprite[] trailSprite = (wispFrames != null && wispFrames.Length > 0) ? wispFrames : (sr != null && sr.sprite != null ? new[] { sr.sprite } : null);
            if (trailSprite != null)
            {
                Vector3 trailPos = transform.position + new Vector3(-dir * Random.Range(0.25f, 0.65f), Random.Range(-0.28f, 0.28f), 0f);
                Vector2 trailVel = new Vector2(-dir * Random.Range(1.2f, 3.0f), Random.Range(-0.8f, 0.8f));
                OneShotVfx.Spawn(
                    trailSprite,
                    trailPos,
                    Random.Range(-20f, 20f),
                    Vector2.one * Random.Range(0.18f, 0.34f),
                    Vector2.zero,
                    0.22f,
                    new Color(0.85f, 0.95f, 1f, 0.68f),
                    sr != null ? sr.sortingOrder - 1 : 3,
                    trailVel);
            }
        }
    }

    private void FixedUpdate()
    {
        if (rb != null)
        {
            rb.linearVelocity = new Vector2(dir * moveSpeed, 0f);
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision == null || collision.CompareTag("Player"))
        {
            return;
        }

        if (collision.CompareTag("Enemy"))
        {
            int enemyId = collision.GetInstanceID();
            if (!hitEnemyIds.Add(enemyId)) return;

            IDamageable damageable = collision.GetComponent<IDamageable>();
            if (damageable != null)
            {
                damageable.TakeDamage(damage);
            }

            SpawnImpactBurst(collision.ClosestPoint(transform.position), isWall: false);
            return;
        }

        // 트리거 구역(보스방 트리거, 카메라 경계, 공격 판정 등)은 무시하고 실제 지형 벽에만 소멸
        if (collision.isTrigger)
        {
            return;
        }

        SpawnImpactBurst(collision.ClosestPoint(transform.position), isWall: true);
        Destroy(gameObject);
    }

    private void SpawnImpactBurst(Vector3 point, bool isWall)
    {
        int order = sr != null ? sr.sortingOrder + 1 : 5;
        Sprite[] burst = (impactFrames != null && impactFrames.Length > 0) ? impactFrames : castFlashFrames;

        if (burst != null && burst.Length > 0)
        {
            OneShotVfx.Spawn(burst, point, Random.Range(-25f, 25f), Vector2.one * 0.65f, Vector2.one * (isWall ? 1.55f : 1.35f), 0.22f, SoulTint, order);
        }

        if (wispFrames != null && wispFrames.Length > 0)
        {
            int count = isWall ? 7 : 5;
            for (int i = 0; i < count; i++)
            {
                Vector2 vel = new Vector2(-dir * Random.Range(2.0f, 5.5f), Random.Range(-3.0f, 3.5f));
                OneShotVfx.Spawn(wispFrames, point, 0f, Vector2.one * Random.Range(0.16f, 0.3f), Vector2.zero, 0.25f, SoulTint, order, vel);
            }
        }
    }
}
