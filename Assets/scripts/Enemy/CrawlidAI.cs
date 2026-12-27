using UnityEngine;

/// <summary>
/// 할로우 나이트 잊혀진 교차로의 기본 몬스터 '크롤리드(Crawlid)' AI 및 스프라이트 애니메이션.
/// 바닥을 따라 순찰하며 벽이나 낭떠러지를 만나면 부드럽게 방향을 전환한다.
/// </summary>
public class CrawlidAI : MonoBehaviour
{
    [Header("이동 및 감지 설정")]
    [SerializeField] private float moveSpeed = 1.85f;
    [SerializeField] private float patrolRange = 4.5f;
    [SerializeField] private LayerMask groundMask;
    [SerializeField] private float wallCheckDist = 0.62f;
    [SerializeField] private float ledgeCheckAhead = 0.58f;
    [SerializeField] private float ledgeCheckDown = 1.15f;

    [Header("스프라이트 애니메이션 (Crawlid 아틀라스)")]
    [SerializeField] private Sprite[] walkFrames;
    [SerializeField] private Sprite[] deathFrames;
    [SerializeField] private float walkFrameRate = 8f;

    private SpriteRenderer sr;
    private Rigidbody2D rb;
    private EnemyHealth health;

    private Vector2 originPos;
    private bool movingRight = false;
    private float animTimer = 0f;
    private bool deathFrameApplied = false;

    private void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        rb = GetComponent<Rigidbody2D>();
        health = GetComponent<EnemyHealth>();
    }

    private void Start()
    {
        originPos = transform.position;
        if (sr != null && walkFrames != null && walkFrames.Length > 0)
        {
            sr.sprite = walkFrames[0];
        }
    }

    private void Update()
    {
        if (sr == null) return;

        if (health != null && !health.IsAlive)
        {
            if (!deathFrameApplied && deathFrames != null && deathFrames.Length > 0)
            {
                deathFrameApplied = true;
                sr.sprite = deathFrames[0];
            }
            return;
        }

        if (walkFrames != null && walkFrames.Length > 0)
        {
            animTimer += Time.deltaTime;
            int idx = Mathf.FloorToInt(animTimer * walkFrameRate) % walkFrames.Length;
            sr.sprite = walkFrames[idx];
        }
    }

    private void FixedUpdate()
    {
        if (rb == null) return;
        if (health != null && (!health.IsAlive || health.IsHitStunned)) return;

        float dir = movingRight ? 1f : -1f;
        if (sr != null) sr.flipX = movingRight;

        bool hitWall = Physics2D.Raycast((Vector2)transform.position + Vector2.up * 0.05f, new Vector2(dir, 0f), wallCheckDist, groundMask).collider != null;
        bool onGround = Physics2D.Raycast(transform.position, Vector2.down, ledgeCheckDown, groundMask).collider != null;
        bool ledgeAhead = onGround && Physics2D.Raycast((Vector2)transform.position + new Vector2(dir * ledgeCheckAhead, 0f), Vector2.down, ledgeCheckDown, groundMask).collider == null;

        if (hitWall || ledgeAhead ||
            (movingRight && transform.position.x >= originPos.x + patrolRange) ||
            (!movingRight && transform.position.x <= originPos.x - patrolRange))
        {
            movingRight = !movingRight;
            dir = movingRight ? 1f : -1f;
            if (sr != null) sr.flipX = movingRight;
        }

        rb.linearVelocity = new Vector2(dir * moveSpeed, rb.linearVelocity.y);
    }
}
