using UnityEngine;

public class AttackPlayer : MonoBehaviour
{
    private const int AnimIdle = 0;
    private const int AnimWalk = 1;
    private const int AnimAnticipate = 2;
    private const int AnimCharge = 3;

    private static readonly int HashState = Animator.StringToHash("State");

    [Header("기본 컴포넌트")]
    [SerializeField] private SpriteRenderer sr;
    [SerializeField] private Rigidbody2D rb;
    [SerializeField] private Animator animator;
    [SerializeField] private Transform player;
    [SerializeField] private Transform SensorPoint;
    [SerializeField] private LayerMask groundMask;

    [Header("플레이어 감지 설정")]
    [SerializeField] private float detectRadius = 5f;
    [SerializeField] private float fovAngle = 90f;
    [SerializeField] private PlayerHealth playerHealth;

    [Header("공격(돌진) 설정")]
    [SerializeField] private float moveSpeed = 7f;
    [SerializeField] private float attackInterval = 0.55f;
    [SerializeField] private float chargeDuration = 1.25f;
    [SerializeField] private float recoverDuration = 0.45f;
    [SerializeField] private float parryStunDuration = 1.1f;
    [SerializeField] private float parryRecoilSpeed = 6f;

    [Header("패트롤(순찰) 설정")]
    [SerializeField] private float patrolSpeed = 2f;
    [SerializeField] private float patrolDistance = 3f;
    [SerializeField] private float patrolTurnPause = 0.45f;

    private EnemyHealth enemyHealth;
    private Vector2 startPosition;
    private bool movingRight = true;
    private float patrolPauseTimer = 0f;

    private bool isAttackSequence = false;
    private float attackTimer = 0f;
    private float lockedChargeDir = -1f;
    private float parryStunTimer = 0f;

    private void Awake()
    {
        if (sr == null) sr = GetComponent<SpriteRenderer>();
        if (rb == null) rb = GetComponent<Rigidbody2D>();
        if (animator == null) animator = GetComponent<Animator>();
        enemyHealth = GetComponent<EnemyHealth>();
    }

    private void Start()
    {
        if (player == null)
        {
            GameObject objPlayer = GameObject.Find("TheKnight");
            if (objPlayer == null) objPlayer = GameObject.FindGameObjectWithTag("Player");
            if (objPlayer != null) player = objPlayer.transform;
        }

        if (player != null && playerHealth == null)
        {
            playerHealth = player.GetComponent<PlayerHealth>();
        }

        startPosition = transform.position;
        SetAnimState(AnimWalk);
    }

    private void FixedUpdate()
    {
        if (enemyHealth != null && !enemyHealth.IsAlive)
        {
            return;
        }

        if (enemyHealth != null && enemyHealth.IsHitStunned)
        {
            return;
        }

        if (parryStunTimer > 0f)
        {
            parryStunTimer -= Time.fixedDeltaTime;
            float speed = IsLedgeAhead(Mathf.Sign(rb.linearVelocity.x)) ? 0f : Mathf.MoveTowards(rb.linearVelocity.x, 0f, 14f * Time.fixedDeltaTime);
            rb.linearVelocity = new Vector2(speed, rb.linearVelocity.y);
            SetAnimState(AnimIdle);
            return;
        }

        if (isAttackSequence)
        {
            UpdateAttackSequence();
            return;
        }

        if (CanSeePlayer())
        {
            BeginAttackSequence();
            return;
        }

        Patrol();
    }

    private void Patrol()
    {
        if (rb == null) return;

        if (patrolPauseTimer > 0f)
        {
            patrolPauseTimer -= Time.fixedDeltaTime;
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            SetAnimState(AnimIdle);
            return;
        }

        float leftLimit = startPosition.x - patrolDistance;
        float rightLimit = startPosition.x + patrolDistance;

        float dir = movingRight ? 1f : -1f;
        if (sr != null) sr.flipX = movingRight;

        // 앞쪽 벽 또는 낭떠러지 감지 시 자연스럽게 방향 전환
        bool blockedByWall = IsWallAhead(dir) || IsLedgeAhead(dir);

        if (movingRight)
        {
            rb.linearVelocity = new Vector2(patrolSpeed, rb.linearVelocity.y);
            if (transform.position.x >= rightLimit || blockedByWall)
            {
                movingRight = false;
                patrolPauseTimer = patrolTurnPause;
            }
        }
        else
        {
            rb.linearVelocity = new Vector2(-patrolSpeed, rb.linearVelocity.y);
            if (transform.position.x <= leftLimit || blockedByWall)
            {
                movingRight = true;
                patrolPauseTimer = patrolTurnPause;
            }
        }

        SetAnimState(AnimWalk);
    }

    private void BeginAttackSequence()
    {
        isAttackSequence = true;
        attackTimer = 0f;

        if (player != null)
        {
            lockedChargeDir = (player.position.x >= transform.position.x) ? 1f : -1f;
            movingRight = lockedChargeDir > 0f;
            if (sr != null) sr.flipX = movingRight;
        }

        if (rb != null)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
        }

        SetAnimState(AnimAnticipate);
    }

    private void UpdateAttackSequence()
    {
        if (rb == null) return;

        attackTimer += Time.fixedDeltaTime;

        // 1. 기 모으기 (Anticipate)
        if (attackTimer < attackInterval)
        {
            if (player != null)
            {
                lockedChargeDir = (player.position.x >= transform.position.x) ? 1f : -1f;
                movingRight = lockedChargeDir > 0f;
                if (sr != null) sr.flipX = movingRight;
            }

            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            SetAnimState(AnimAnticipate);
            return;
        }

        // 2. 맹렬히 돌진 (Charge)
        if (attackTimer < attackInterval + chargeDuration)
        {
            if (IsWallAhead(lockedChargeDir) || IsLedgeAhead(lockedChargeDir))
            {
                // 벽이나 낭떠러지에 막히면 돌진을 멈추고 회복 단계로 이행
                attackTimer = attackInterval + chargeDuration;
                rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                SetAnimState(AnimIdle);
                return;
            }

            rb.linearVelocity = new Vector2(lockedChargeDir * moveSpeed, rb.linearVelocity.y);
            SetAnimState(AnimCharge);
            return;
        }

        // 3. 돌진 후 숨 고르기 (Recover -> Idle)
        if (attackTimer < attackInterval + chargeDuration + recoverDuration)
        {
            rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
            SetAnimState(AnimIdle);
            return;
        }

        // 돌진 끝난 현재 위치 주변으로 패트롤 중심을 자연스럽게 클램프하거나 복귀
        isAttackSequence = false;
        attackTimer = 0f;
    }

    private bool IsWallAhead(float dir)
    {
        Vector2 origin = (Vector2)transform.position + new Vector2(0f, 0.1f);
        RaycastHit2D hit = Physics2D.Raycast(origin, new Vector2(dir, 0f), 0.78f, groundMask);
        return hit.collider != null;
    }

    private bool IsLedgeAhead(float dir)
    {
        Vector2 origin = (Vector2)transform.position + new Vector2(dir * 0.8f, 0f);
        bool groundBelow = Physics2D.Raycast(transform.position, Vector2.down, 1.4f, groundMask);
        return groundBelow && !Physics2D.Raycast(origin, Vector2.down, 1.4f, groundMask);
    }

    /// <summary>플레이어를 향해 돌진 중일 때만 성공. 돌진을 끊고 뒤로 튕겨 나가 경직된다.</summary>
    public bool TryParry(Vector3 playerPosition)
    {
        bool charging = isAttackSequence && attackTimer >= attackInterval && attackTimer < attackInterval + chargeDuration;
        bool towardPlayer = Mathf.Sign(playerPosition.x - transform.position.x) == lockedChargeDir;
        if (!charging || !towardPlayer || (enemyHealth != null && !enemyHealth.IsAlive)) return false;

        isAttackSequence = false;
        attackTimer = 0f;
        parryStunTimer = parryStunDuration;
        rb.linearVelocity = new Vector2(-lockedChargeDir * parryRecoilSpeed, 2f);
        return true;
    }

    private bool CanSeePlayer()
    {
        if (player == null || playerHealth == null || !playerHealth.GetisAlive()) return false;

        Vector2 origin = SensorPoint != null ? (Vector2)SensorPoint.position : (Vector2)transform.position;
        Vector2 toPlayer = (Vector2)player.position - origin;
        float distance = toPlayer.magnitude;

        if (distance > detectRadius || distance < 0.05f) return false;

        Vector2 forward = (sr != null && sr.flipX) ? Vector2.right : Vector2.left;
        float angle = Vector2.Angle(forward, toPlayer);
        if (angle > fovAngle * 0.5f) return false;

        RaycastHit2D block = Physics2D.Raycast(origin + toPlayer.normalized * 0.1f, toPlayer.normalized, distance, groundMask);
        return block.collider == null;
    }

    private void SetAnimState(int state)
    {
        if (animator != null)
        {
            animator.SetInteger(HashState, state);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 startPos = Application.isPlaying ? (Vector3)startPosition : transform.position;
        Gizmos.color = Color.cyan;
        Gizmos.DrawLine(
            new Vector3(startPos.x - patrolDistance, startPos.y, startPos.z),
            new Vector3(startPos.x + patrolDistance, startPos.y, startPos.z));

        Transform sensor = SensorPoint != null ? SensorPoint : transform;
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(sensor.position, detectRadius);
    }
}
