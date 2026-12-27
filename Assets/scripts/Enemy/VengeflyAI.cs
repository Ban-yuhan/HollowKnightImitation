using UnityEngine;

/// <summary>
/// 할로우 나이트 잊혀진 교차로의 기본 비행 몬스터 '벤지플라이(Vengefly)' AI 및 애니메이션.
/// 평소에는 공중에서 부유 순찰하다가 플레이어가 시야 내에 들어오면 날개를 빠르게 펄럭이며 추격한다.
/// </summary>
public class VengeflyAI : MonoBehaviour
{
    [Header("비행 및 추격 설정")]
    [SerializeField] private float hoverAmplitudeX = 1.4f;
    [SerializeField] private float hoverAmplitudeY = 0.55f;
    [SerializeField] private float hoverFrequency = 1.6f;
    [SerializeField] private float detectRadius = 7.5f;
    [SerializeField] private float chaseSpeed = 3.6f;
    [SerializeField] private float chaseAccel = 6.5f;
    [SerializeField] private float maxLeashDistance = 12f;
    [SerializeField] private LayerMask groundMask;

    [Header("스프라이트 애니메이션 (Vengefly 아틀라스)")]
    [SerializeField] private Sprite[] flyFrames;
    [SerializeField] private Sprite[] chaseFrames;
    [SerializeField] private Sprite deathSprite;
    [SerializeField] private float flyFrameRate = 11f;
    [SerializeField] private float chaseFrameRate = 16f;

    private SpriteRenderer sr;
    private Rigidbody2D rb;
    private EnemyHealth health;
    private Transform player;
    private PlayerHealth playerHealth;

    private Vector2 homePos;
    private float hoverTime = 0f;
    private float animTimer = 0f;
    private bool isChasing = false;
    private bool deathApplied = false;

    private void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        rb = GetComponent<Rigidbody2D>();
        health = GetComponent<EnemyHealth>();
    }

    private void Start()
    {
        homePos = transform.position;
        if (rb != null) rb.gravityScale = 0f;

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            player = playerObj.transform;
            playerHealth = playerObj.GetComponent<PlayerHealth>();
        }

        if (sr != null && flyFrames != null && flyFrames.Length > 0)
        {
            sr.sprite = flyFrames[0];
        }
    }

    private void Update()
    {
        if (sr == null) return;

        if (health != null && !health.IsAlive)
        {
            if (!deathApplied)
            {
                deathApplied = true;
                if (deathSprite != null) sr.sprite = deathSprite;
                if (rb != null) rb.gravityScale = 1.8f;
            }
            return;
        }

        Sprite[] activeFrames = (isChasing && chaseFrames != null && chaseFrames.Length > 0) ? chaseFrames : flyFrames;
        float fps = isChasing ? chaseFrameRate : flyFrameRate;
        if (activeFrames != null && activeFrames.Length > 0)
        {
            animTimer += Time.deltaTime;
            int idx = Mathf.FloorToInt(animTimer * fps) % activeFrames.Length;
            sr.sprite = activeFrames[idx];
        }
    }

    private void FixedUpdate()
    {
        if (rb == null) return;
        if (health != null && (!health.IsAlive || health.IsHitStunned)) return;

        hoverTime += Time.fixedDeltaTime;

        bool canChase = false;
        if (player != null && (playerHealth == null || playerHealth.GetisAlive()))
        {
            float distToPlayer = Vector2.Distance(transform.position, player.position);
            float distFromHome = Vector2.Distance(transform.position, homePos);
            if (distToPlayer <= detectRadius && distFromHome <= maxLeashDistance)
            {
                Vector2 dir = ((Vector2)player.position - (Vector2)transform.position).normalized;
                RaycastHit2D wall = Physics2D.Raycast(transform.position, dir, distToPlayer, groundMask);
                if (wall.collider == null) canChase = true;
            }
        }

        isChasing = canChase;

        Vector2 desiredVel;
        if (isChasing && player != null)
        {
            Vector2 target = (Vector2)player.position + Vector2.up * 0.35f;
            Vector2 toTarget = target - (Vector2)transform.position;
            desiredVel = toTarget.magnitude > 0.1f ? toTarget.normalized * chaseSpeed : Vector2.zero;
        }
        else
        {
            Vector2 hoverTarget = homePos + new Vector2(
                Mathf.Sin(hoverTime * hoverFrequency) * hoverAmplitudeX,
                Mathf.Sin(hoverTime * hoverFrequency * 2f) * hoverAmplitudeY);
            Vector2 toHover = hoverTarget - (Vector2)transform.position;
            desiredVel = Vector2.ClampMagnitude(toHover * 2.2f, chaseSpeed * 0.75f);
        }

        rb.linearVelocity = Vector2.MoveTowards(rb.linearVelocity, desiredVel, chaseAccel * Time.fixedDeltaTime);

        if (sr != null && Mathf.Abs(rb.linearVelocity.x) > 0.12f)
        {
            sr.flipX = rb.linearVelocity.x > 0f;
        }
    }
}
