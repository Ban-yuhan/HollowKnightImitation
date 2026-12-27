using UnityEngine;

/// <summary>
/// 거짓 기사(False Knight)의 분노 난타 및 착지 충격 시 천장에서 떨어지는 돌덩이.
/// 플레이어가 대못으로 치면 보스 쪽으로 튕겨 날아가 보스에게 피해를 줄 수 있다.
/// </summary>
public class FallingRock : MonoBehaviour, IDamageable
{
    [SerializeField] private int playerDamage = 1;
    [SerializeField] private int reflectedBossDamage = 10;
    [SerializeField] private float knockbackForce = 2.5f;
    [SerializeField] private float fallGravity = 2.2f;
    [SerializeField] private float spinSpeed = 240f;
    [SerializeField] private LayerMask groundMask;

    private Rigidbody2D rb;
    private SpriteRenderer sr;
    private bool isReflected = false;
    private bool isBroken = false;
    private float spinDir = 1f;
    private PlayerMovement cachedPlayerMovement;

    public void Initialize(Sprite rockSprite, LayerMask groundLayerMask, float scale = 0.65f)
    {
        groundMask = groundLayerMask;
        gameObject.tag = "Enemy";

        sr = gameObject.GetComponent<SpriteRenderer>();
        if (sr == null) sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sprite = rockSprite;
        sr.sortingOrder = 3;

        transform.localScale = Vector3.one * scale;
        spinDir = Random.value > 0.5f ? 1f : -1f;

        CircleCollider2D col = gameObject.GetComponent<CircleCollider2D>();
        if (col == null) col = gameObject.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        col.radius = 0.48f;

        rb = gameObject.GetComponent<Rigidbody2D>();
        if (rb == null) rb = gameObject.AddComponent<Rigidbody2D>();
        rb.bodyType = RigidbodyType2D.Dynamic;
        rb.gravityScale = fallGravity;
        rb.linearVelocity = new Vector2(Random.Range(-0.8f, 0.8f), -1.5f);

        Destroy(gameObject, 5f);
    }

    private void Update()
    {
        if (isBroken) return;
        transform.Rotate(0f, 0f, spinSpeed * spinDir * Time.deltaTime);
    }

    // 플레이어가 대못으로 치면 보스 쪽으로 튕겨 보냄!
    public void TakeDamage(int damage)
    {
        if (isBroken || isReflected) return;
        isReflected = true;

        BossPattern boss = FindAnyObjectByType<BossPattern>();
        Vector2 dir = Vector2.right;
        if (boss != null)
        {
            dir = ((Vector2)boss.transform.position - (Vector2)transform.position).normalized;
            dir.y = Mathf.Clamp(dir.y + 0.25f, 0.1f, 0.7f);
            dir.Normalize();
        }
        else
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                dir = ((Vector2)transform.position - (Vector2)player.transform.position).normalized;
            }
        }

        if (rb != null)
        {
            rb.gravityScale = 0.8f;
            rb.linearVelocity = dir * 16f;
        }
        spinSpeed = 540f;
        if (sr != null) sr.color = new Color(1f, 0.95f, 0.82f, 1f);
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (isBroken) return;

        if (isReflected)
        {
            BossHealth bossHealth = collision.GetComponent<BossHealth>();
            if (bossHealth == null) bossHealth = collision.GetComponentInParent<BossHealth>();
            if (bossHealth != null)
            {
                bossHealth.TakeDamage(reflectedBossDamage);
                Shatter();
                return;
            }
        }
        else if (collision.CompareTag("Player"))
        {
            CombatHitHelper.TryHitPlayer(
                collision.gameObject,
                transform.position,
                playerDamage,
                knockbackForce,
                ref cachedPlayerMovement);
            Shatter();
            return;
        }

        if (((1 << collision.gameObject.layer) & groundMask) != 0)
        {
            Shatter();
        }
    }

    private void Shatter()
    {
        if (isBroken) return;
        isBroken = true;

        SpawnDebris();
        Destroy(gameObject);
    }

    private void SpawnDebris()
    {
        if (sr == null || sr.sprite == null) return;

        for (int i = 0; i < 4; i++)
        {
            GameObject shard = new GameObject("RockDebris");
            shard.transform.position = transform.position;
            shard.transform.localScale = Vector3.one * Random.Range(0.14f, 0.24f);

            SpriteRenderer shardSr = shard.AddComponent<SpriteRenderer>();
            shardSr.sprite = sr.sprite;
            shardSr.sortingOrder = 3;
            shardSr.color = new Color(0.65f, 0.68f, 0.76f, 0.9f);

            SimpleParticleMover mover = shard.AddComponent<SimpleParticleMover>();
            Vector2 vel = new Vector2(Random.Range(-4.5f, 4.5f), Random.Range(2.5f, 6.0f));
            mover.Launch(vel, 14f, 0.35f, Random.Range(-360f, 360f));
        }
    }
}

/// <summary>경량 스프라이트 파편/스플래시 이동 및 페이드아웃 헬퍼.</summary>
public class SimpleParticleMover : MonoBehaviour
{
    private Vector2 velocity;
    private float gravity;
    private float lifetime;
    private float timer;
    private float rotSpeed;
    private SpriteRenderer sr;
    private Color startColor;
    private Vector3 startScale;

    public void Launch(Vector2 vel, float grav, float life, float spin)
    {
        velocity = vel;
        gravity = grav;
        lifetime = Mathf.Max(0.05f, life);
        rotSpeed = spin;
        sr = GetComponent<SpriteRenderer>();
        startColor = sr != null ? sr.color : Color.white;
        startScale = transform.localScale;
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        timer += dt;
        float t = Mathf.Clamp01(timer / lifetime);
        if (t >= 1f)
        {
            Destroy(gameObject);
            return;
        }

        velocity.y -= gravity * dt;
        transform.position += (Vector3)(velocity * dt);
        transform.Rotate(0f, 0f, rotSpeed * dt);
        transform.localScale = Vector3.Lerp(startScale, startScale * 0.35f, t);

        if (sr != null)
        {
            Color c = startColor;
            c.a = startColor.a * (1f - t);
            sr.color = c;
        }
    }
}
