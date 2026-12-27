using UnityEngine;

public class PlayerMovement : MonoBehaviour
{
    [SerializeField] private float MoveSpeed = 5.0f;
    [SerializeField] private int MaxJumpTimes = 2;
    [SerializeField] private Transform FootPoint;
    [SerializeField] private float JumpPower = 8.0f;
    [SerializeField] private LayerMask groundMask;
    [SerializeField] private KeyCode JumpKey = KeyCode.Z;
    [SerializeField] private GameObject NormalattackEffectPrefab;
    [SerializeField] private GameObject VerticalattackEffectPrefab;
    [SerializeField] private int RemainJumpTimes;

    [SerializeField] private float knockbackdamp = 20f;
    [SerializeField] private float maxFallSpeed = -20f;

    [SerializeField] private PlayerAnimator animator;
    [SerializeField] private PlayerSkill skill;

    [SerializeField] private bool stickWall = false;
    [SerializeField] private bool isWallJumping = false;

    [SerializeField] private float footstepInterval = 0.5f;
    [SerializeField] private AudioSource footstepAudioSource;
    [SerializeField] private AudioClip grassClip;
    [SerializeField] private AudioClip jumpClip;

    [Header("할로우 나이트 점프 / 벽점프 물리 설정")]
    [SerializeField] private float coyoteTime = 0.08f;
    [SerializeField] private float jumpBufferTime = 0.1f;
    [SerializeField] private float fallGravityScale = 2.0f;
    [SerializeField] private float jumpCutMultiplier = 0.48f;
    [SerializeField] private float wallSlideSpeed = -1.6f;
    [SerializeField] private float wallJumpHorizontalSpeed = 6.5f;
    [SerializeField] private float wallJumpVerticalMultiplier = 1.0f;
    [SerializeField] private float wallJumpLockTime = 0.14f;
    [SerializeField] private float wallCoyoteTime = 0.09f;
    [SerializeField] private float wallCheckDistance = 0.48f;

    public bool isKnockbacked = false;
    public bool isDownAttack = false;
    public bool HitSucess = false;

    private SpriteRenderer sr;
    private Rigidbody2D rb;
    private PlayerHealth playerHealth;

    private bool isGrounded;
    private bool lastGrounded;
    private int remainAirJumps;
    private float knockbackVel;
    private float lastDownAttackTime = -10f;
    private const float AttackBufferTime = 0.22f;

    // 벽점프 / 코요테 / 버퍼 타이머
    private int wallDirection = 0;          // -1: 왼쪽 벽, +1: 오른쪽 벽, 0: 없음
    private int lastWallDirection = 0;      // 벽 코요테 타임용 마지막 벽 방향
    private float wallCoyoteTimer = 0f;
    private float wallJumpLockTimer = 0f;
    private float wallStickDisableTimer = 0f;
    private float footstepTimer = 0f;
    private float coyoteTimer = 0f;
    private float jumpBufferTimer = -1f;

    private int MaxAirJumps => Mathf.Max(0, MaxJumpTimes - 1);

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        sr = GetComponent<SpriteRenderer>();
        playerHealth = GetComponent<PlayerHealth>();
        if (animator == null) animator = GetComponent<PlayerAnimator>();
        if (skill == null) skill = GetComponent<PlayerSkill>();
    }

    private void Start()
    {
        remainAirJumps = MaxAirJumps;
        RemainJumpTimes = MaxJumpTimes;
        if (rb != null)
        {
            rb.gravityScale = 1f;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        }
    }

    private void OnEnable()
    {
        Slash.OnHitSuccess += HandlePogo;
    }

    private void OnDisable()
    {
        Slash.OnHitSuccess -= HandlePogo;
    }

    private void Update()
    {
        if (playerHealth != null && !playerHealth.GetisAlive())
        {
            return;
        }

        UpdateTimers();
        UpdateGroundState();

        if (skill != null && skill.isFallAttacking)
        {
            return;
        }

        if (Input.GetKeyDown(JumpKey))
        {
            jumpBufferTimer = jumpBufferTime;
        }

        if (!isKnockbacked)
        {
            UpdateWallSlide();

            if (jumpBufferTimer > 0f && TryExecuteJump())
            {
                jumpBufferTimer = -1f;
            }

            // 일반 점프, 공중 점프, 벽 점프 모두 키를 일찍 떼면 상승 속도가 감속되어 가변 높이 조절 가능
            if (!isGrounded && Input.GetKeyUp(JumpKey) && rb != null && rb.linearVelocity.y > 0f)
            {
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, rb.linearVelocity.y * jumpCutMultiplier);
            }
        }

        UpdateDynamicGravity();
        SyncRemainJumpDebug();
    }

    private void FixedUpdate()
    {
        Move();
    }

    private void UpdateTimers()
    {
        float dt = Time.deltaTime;

        if (jumpBufferTimer > 0f) jumpBufferTimer -= dt;
        if (wallStickDisableTimer > 0f) wallStickDisableTimer -= dt;
        if (wallCoyoteTimer > 0f) wallCoyoteTimer -= dt;

        if (isWallJumping)
        {
            wallJumpLockTimer -= dt;
            if (wallJumpLockTimer <= 0f)
            {
                isWallJumping = false;
            }
        }
    }

    private void UpdateGroundState()
    {
        if (FootPoint == null || rb == null) return;

        RaycastHit2D hit = Physics2D.BoxCast(
            FootPoint.position,
            new Vector2(0.42f, 0.1f),
            0f,
            Vector2.down,
            0.24f,
            groundMask);

        bool groundedNow = hit.collider != null && rb.linearVelocity.y <= 0.25f;

        if (groundedNow)
        {
            isGrounded = true;
            coyoteTimer = coyoteTime;
            remainAirJumps = MaxAirJumps; // 착지 시 공중 점프 횟수 완전 회복
            if (!lastGrounded)
            {
                isWallJumping = false;
                wallJumpLockTimer = 0f;
            }
        }
        else
        {
            isGrounded = false;
            if (coyoteTimer > 0f)
            {
                coyoteTimer -= Time.deltaTime;
            }
        }

        lastGrounded = isGrounded;
    }

    private void UpdateDynamicGravity()
    {
        if (rb == null) return;

        if (skill != null && (skill.isDash || skill.isFired || skill.isFallAttacking || skill.isCryDashing || skill.isChargingCryDash || skill.isSoulExploding))
        {
            return;
        }

        if (stickWall || isGrounded)
        {
            rb.gravityScale = 1f;
        }
        else if (rb.linearVelocity.y < -0.1f)
        {
            // 상승 정점을 지나 하강할 때(벽점프 포함) 할로우 나이트 특유의 묵직한 낙하 중력 적용
            rb.gravityScale = fallGravityScale;
        }
        else if (!Input.GetKey(JumpKey) && rb.linearVelocity.y > 0.1f)
        {
            // 점프 키를 뗀 상태에서 상승 중이면 중력을 조금 더 강하게 걸어 정점이 짧고 깔끔하게 꺾이도록 처리
            rb.gravityScale = fallGravityScale * 0.85f;
        }
        else
        {
            rb.gravityScale = 1f;
        }
    }

    private void Move()
    {
        if (rb == null) return;

        if (playerHealth != null && !playerHealth.GetisAlive())
        {
            rb.linearVelocity = Vector2.zero;
            rb.gravityScale = 0f;
            return;
        }

        if (skill != null && (skill.isDash || skill.isFired || skill.isFallAttacking || skill.isChargingSoul || skill.isCryDashing || skill.isChargingCryDash || skill.isSoulExploding))
        {
            return;
        }

        if (isKnockbacked || HitSucess)
        {
            Knockback();
            ClampFallVelocity();
            return;
        }

        float x = Input.GetAxisRaw("Horizontal");

        // 벽점프 직후 아주 짧은 구간(wallJumpLockTime) 동안만 수평 킥 속도를 유지하고,
        // 이후에는 자연스럽게 공중 제어(한쪽 벽 연속 등반 포함) 가능
        if (isWallJumping && wallJumpLockTimer > 0f)
        {
            ClampFallVelocity();
            return;
        }

        rb.linearVelocity = new Vector2(MoveSpeed * x, rb.linearVelocity.y);

        UpdateFacingDirection(x);
        ClampFallVelocity();
        UpdateFootstepAudio(x);
    }

    private void ClampFallVelocity()
    {
        float effectiveMaxFall = maxFallSpeed > -6f ? -18f : maxFallSpeed;
        if (rb.linearVelocity.y < effectiveMaxFall)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, effectiveMaxFall);
        }
    }

    private void UpdateFootstepAudio(float horizontalInput)
    {
        if (Mathf.Abs(horizontalInput) > 0.01f && isGrounded)
        {
            footstepTimer += Time.fixedDeltaTime;
            if (footstepTimer >= footstepInterval)
            {
                PlayClipSafe(grassClip);
                footstepTimer = 0f;
            }
        }
        else
        {
            footstepTimer = 0f;
        }
    }

    private void Knockback()
    {
        float damp = Mathf.Exp(-knockbackdamp * Time.fixedDeltaTime);
        knockbackVel *= damp;

        rb.linearVelocity = new Vector2(MoveSpeed * knockbackVel, rb.linearVelocity.y);

        if (Mathf.Abs(knockbackVel) < 0.02f)
        {
            knockbackVel = 0f;
            isKnockbacked = false;
            HitSucess = false;
        }
    }

    /// <summary>
    /// 할로우 나이트 점프 우선순위:
    /// 1) 벽 슬라이드 / 벽 코요테 타임 중 -> 무한 벽점프 (가변 중력 적용 + 공중점프 횟수 회복)
    /// 2) 지상 / 지상 코요테 타임 중 -> 지상 점프 (공중점프 횟수 미소모)
    /// 3) 공중에서 remainAirJumps > 0 -> 공중 점프(이단 점프) 1회 소모
    /// </summary>
    private bool TryExecuteJump()
    {
        if (rb == null) return false;
        if (skill != null && (skill.isFallAttacking || skill.isChargingSoul || skill.isChargingCryDash || skill.isCryDashing || skill.isSoulExploding || skill.IsCryDashJumpLocked))
        {
            return false;
        }

        // 1. 벽점프 (지상이 아닐 때 벽에 붙어있거나 방금 떨어진 벽 코요테 타임 이내)
        if (!isGrounded && (stickWall || wallCoyoteTimer > 0f))
        {
            ExecuteWallJump();
            return true;
        }

        // 2. 지상 점프 (코요테 타임 포함)
        if (isGrounded || coyoteTimer > 0f)
        {
            ExecuteGroundOrAirJump(consumeAirJump: false);
            return true;
        }

        // 3. 공중 점프 (이단 점프)
        if (remainAirJumps > 0)
        {
            ExecuteGroundOrAirJump(consumeAirJump: true);
            return true;
        }

        return false;
    }

    private void ExecuteWallJump()
    {
        isKnockbacked = false;

        int wallDir = stickWall ? wallDirection : lastWallDirection;
        if (wallDir == 0)
        {
            wallDir = (sr != null && sr.flipX) ? 1 : -1;
        }

        // 벽의 정확한 반대 방향으로 킥 + 정상 중력 적용되는 수직 점프 속도 부여
        float jumpDirX = -wallDir;
        rb.gravityScale = 1f;
        rb.linearVelocity = new Vector2(jumpDirX * wallJumpHorizontalSpeed, JumpPower * wallJumpVerticalMultiplier);

        if (sr != null)
        {
            sr.flipX = jumpDirX > 0f;
        }

        stickWall = false;
        wallDirection = 0;
        wallCoyoteTimer = 0f;
        wallStickDisableTimer = 0.08f; // 점프 직후 같은 벽에 즉시 재부착되는 현상 방지

        isWallJumping = true;
        wallJumpLockTimer = wallJumpLockTime;

        // 할로우 나이트 규칙: 벽점프 시 공중 점프(제왕의 날개) 1회 회복
        remainAirJumps = MaxAirJumps;

        PlayClipSafe(jumpClip);
    }

    private void ExecuteGroundOrAirJump(bool consumeAirJump)
    {
        isKnockbacked = false;
        isWallJumping = false;
        wallJumpLockTimer = 0f;
        coyoteTimer = 0f;

        rb.gravityScale = 1f;
        rb.linearVelocity = new Vector2(rb.linearVelocity.x, JumpPower);

        if (consumeAirJump)
        {
            remainAirJumps = Mathf.Max(0, remainAirJumps - 1);
            if (animator != null) animator.PlayDoubleJump();
        }

        PlayClipSafe(jumpClip);
    }

    private void UpdateWallSlide()
    {
        if (rb == null) return;

        if (isGrounded || wallStickDisableTimer > 0f)
        {
            stickWall = false;
            wallDirection = 0;
            if (isGrounded) wallCoyoteTimer = 0f;
            return;
        }

        // 좌우 양쪽 벽을 모두 감지하여 실제 벽 방향을 정확히 판별
        RaycastHit2D rightHit = Physics2D.Raycast(transform.position, Vector2.right, wallCheckDistance, groundMask);
        RaycastHit2D leftHit = Physics2D.Raycast(transform.position, Vector2.left, wallCheckDistance, groundMask);

        int detectedWall = 0;
        float inputX = Input.GetAxisRaw("Horizontal");

        if (rightHit.collider != null && leftHit.collider != null)
        {
            detectedWall = inputX < -0.01f ? -1 : 1;
        }
        else if (rightHit.collider != null)
        {
            detectedWall = 1;
        }
        else if (leftHit.collider != null)
        {
            detectedWall = -1;
        }

        bool pressingTowardWall = detectedWall != 0 && Mathf.Abs(inputX) > 0.01f && Mathf.Sign(inputX) == detectedWall;

        if (detectedWall != 0 && (pressingTowardWall || (stickWall && wallDirection == detectedWall)))
        {
            stickWall = true;
            wallDirection = detectedWall;
            lastWallDirection = detectedWall;
            wallCoyoteTimer = wallCoyoteTime;

            // 할로우 나이트 규칙: 벽에 붙을 때 손과 발이 벽 쪽을 향하고 망토가 바깥으로 펄럭이도록 방향 고정
            if (sr != null)
            {
                sr.flipX = wallDirection == 1;
            }

            // 할로우 나이트 규칙: 벽에 닿아 미끄러지는 순간 공중 점프 횟수 회복
            remainAirJumps = MaxAirJumps;

            // 하강 중일 때만 벽 미끄럼 속도로 부드럽게 제한 (상승 중에는 상승 속도 방해 안 함)
            if (rb.linearVelocity.y < wallSlideSpeed)
            {
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, wallSlideSpeed);
            }
            rb.gravityScale = 1f;
        }
        else
        {
            if (stickWall)
            {
                // 방금 벽에서 떨어졌을 때 짧은 벽 코요테 타임 부여
                wallCoyoteTimer = wallCoyoteTime;
            }
            stickWall = false;
            wallDirection = 0;
        }
    }

    private void SyncRemainJumpDebug()
    {
        RemainJumpTimes = isGrounded ? MaxJumpTimes : remainAirJumps;
    }

    private bool slashFlipToggle = false;

    // Animation Event (Attack1.anim, Attack2.anim, UpperAttack.anim)
    private void Attack()
    {
        if (Input.GetKey(KeyCode.DownArrow) && !isGrounded)
        {
            isDownAttack = true;
            lastDownAttackTime = Time.time;

            if (VerticalattackEffectPrefab != null)
            {
                // 할로우 나이트 기준: 하단 베기 궤적이 바닥 타일을 깊게 뚫지 않도록 지면 거리만큼 클램프 + 착지 중에도 바닥선 유지
                float baseOffsetY = -0.78f;
                float scaleYMul = 1f;
                float? minWorldY = null;
                Vector3 rayOrigin = FootPoint != null ? FootPoint.position : transform.position;
                RaycastHit2D floorHit = Physics2D.Raycast(rayOrigin, Vector2.down, 2.5f, groundMask);
                if (floorHit.collider != null)
                {
                    float halfArcHeight = 0.72f;
                    minWorldY = floorHit.point.y + halfArcHeight * 0.55f;
                    if (floorHit.distance <= 1.35f)
                    {
                        float clampedCenterY = Mathf.Max(transform.position.y + baseOffsetY, minWorldY.Value);
                        baseOffsetY = Mathf.Min(-0.38f, clampedCenterY - transform.position.y);
                        scaleYMul = Mathf.Clamp(floorHit.distance / 1.15f, 0.58f, 1f);
                    }
                }

                Vector3 offset = new Vector3(0f, baseOffsetY, 0f);
                GameObject effect = Instantiate(VerticalattackEffectPrefab, transform.position + offset, Quaternion.Euler(0f, 0f, 90f));
                Vector3 s = effect.transform.localScale;
                effect.transform.localScale = new Vector3(s.x * scaleYMul, s.y, s.z);
                Slash slash = effect.GetComponent<Slash>();
                if (slash != null) slash.Initialize(transform, offset, false, minWorldY);
                else Destroy(effect, 0.13f);
            }
        }
        else if (animator != null && animator.GetIsUpAttacking())
        {
            isDownAttack = false;
            if (VerticalattackEffectPrefab != null)
            {
                Vector3 offset = new Vector3(0f, 0.85f, 0f);
                GameObject effect = Instantiate(VerticalattackEffectPrefab, transform.position + offset, Quaternion.Euler(0f, 0f, -90f));
                Slash slash = effect.GetComponent<Slash>();
                if (slash != null) slash.Initialize(transform, offset, false);
                else Destroy(effect, 0.13f);
            }
        }
        else
        {
            isDownAttack = false;
            if (NormalattackEffectPrefab != null)
            {
                float dirX = (sr != null && sr.flipX) ? 1f : -1f;
                Vector3 offset = new Vector3(0.85f * dirX, -0.05f, 0f);
                GameObject effect = Instantiate(NormalattackEffectPrefab, transform.position + offset, Quaternion.identity);
                Vector3 scale = effect.transform.localScale;
                effect.transform.localScale = new Vector3(dirX * Mathf.Abs(scale.x), scale.y, scale.z);

                Slash slash = effect.GetComponent<Slash>();
                if (slash != null)
                {
                    slash.Initialize(transform, offset, slashFlipToggle);
                }
                else
                {
                    Destroy(effect, 0.13f);
                }
                slashFlipToggle = !slashFlipToggle;
            }
        }
    }

    private void UpdateFacingDirection(float horizontalInput)
    {
        if (sr == null) return;

        if (horizontalInput < -0.01f)
        {
            sr.flipX = false;
        }
        else if (horizontalInput > 0.01f)
        {
            sr.flipX = true;
        }
    }

    private void HandlePogo()
    {
        bool isRecentDownAttack = isDownAttack && (Time.time - lastDownAttackTime) <= AttackBufferTime;
        if (!isGrounded && isRecentDownAttack && rb != null)
        {
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, 0f);
            rb.AddForce(Vector2.up * (JumpPower * 0.68f), ForceMode2D.Impulse);
            // 할로우 나이트 규칙: 포고 성공 시 공중 점프 회복
            remainAirJumps = MaxAirJumps;
        }
    }

    public void ApplyKnockback(float force)
    {
        if (playerHealth != null && !playerHealth.CanBeHit)
        {
            return;
        }

        knockbackVel = force;
    }

    private void PlayClipSafe(AudioClip clip)
    {
        if (footstepAudioSource != null && clip != null)
        {
            footstepAudioSource.PlayOneShot(clip);
        }
    }

    public void ConsumeJumpBuffer() => jumpBufferTimer = -1f;
    public bool GetIsGrounded() => isGrounded;
    public bool IsWithinCoyoteTime() => isGrounded || coyoteTimer > 0f;
    public bool GetIsWallslide() => stickWall;
}
