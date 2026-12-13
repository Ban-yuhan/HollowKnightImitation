using System;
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

    [Header("점프 조작감 보정")]
    [SerializeField] private float coyoteTime = 0.08f;
    [SerializeField] private float jumpBufferTime = 0.1f;
    [SerializeField] private float fallGravityScale = 2.0f;
    [SerializeField] private float jumpCutMultiplier = 0.5f;

    public bool isKnockbacked = false;
    public bool isDownAttack = false;
    public bool HitSucess = false;

    private SpriteRenderer sr;
    private Rigidbody2D rb;
    private PlayerHealth playerHealth;

    private bool isGrounded;
    private bool lastGrounded;
    private float knockbackVel;
    private float lastDownAttackTime = -10f;
    private const float AttackBufferTime = 0.22f;

    private const float WallJumpControlLockTime = 0.25f;
    private float walljumpTimer = 0f;
    private float footstepTimer = 0f;
    private float coyoteTimer = 0f;
    private float jumpBufferTimer = -1f;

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
        RemainJumpTimes = MaxJumpTimes;
        if (rb != null)
        {
            rb.gravityScale = 1f;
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

        UpdateWallJumpTimer();
        UpdateGroundState();

        if (skill != null && skill.isFallAttacking)
        {
            return;
        }

        if (Input.GetKeyDown(JumpKey))
        {
            jumpBufferTimer = jumpBufferTime;
        }
        else if (jumpBufferTimer > 0f)
        {
            jumpBufferTimer -= Time.deltaTime;
        }

        if (!isKnockbacked)
        {
            UpdateWallSlide();

            if (jumpBufferTimer > 0f && CanExecuteJump())
            {
                Jump();
                jumpBufferTimer = -1f;
            }

            // 점프 키를 일찍 떼면 상승 속도를 부드럽게 줄여 자연스러운 짧은 점프 포물선 형성
            if (!isGrounded && Input.GetKeyUp(JumpKey) && rb.linearVelocity.y > 0f && !isWallJumping)
            {
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, rb.linearVelocity.y * jumpCutMultiplier);
            }
        }

        UpdateDynamicGravity();
    }

    private void FixedUpdate()
    {
        Move();
    }

    private void UpdateWallJumpTimer()
    {
        if (!isWallJumping) return;

        walljumpTimer += Time.deltaTime;
        if (walljumpTimer >= WallJumpControlLockTime || rb.linearVelocity.y <= 0.01f)
        {
            isWallJumping = false;
        }
    }

    private void UpdateGroundState()
    {
        if (FootPoint == null) return;

        RaycastHit2D hit = Physics2D.BoxCast(
            FootPoint.position,
            new Vector2(0.24f, 0.1f),
            0f,
            Vector2.down,
            0.2f,
            groundMask);

        bool groundedNow = hit.collider != null && rb.linearVelocity.y <= 0.05f;

        if (groundedNow)
        {
            isGrounded = true;
            coyoteTimer = coyoteTime;
            RemainJumpTimes = MaxJumpTimes;
            if (!lastGrounded)
            {
                isWallJumping = false;
            }
        }
        else
        {
            isGrounded = false;
            if (coyoteTimer > 0f)
            {
                coyoteTimer -= Time.deltaTime;
            }
            else if (lastGrounded && rb.linearVelocity.y < 0f && RemainJumpTimes == MaxJumpTimes)
            {
                RemainJumpTimes = Mathf.Max(0, MaxJumpTimes - 1);
            }
        }

        lastGrounded = isGrounded;
    }

    private void UpdateDynamicGravity()
    {
        if (rb == null) return;

        // 특수 스킬 사용 중에는 해당 스킬이 중력을 직접 제어하도록 보존
        if (skill != null && (skill.isDash || skill.isFired || skill.isFallAttacking || skill.isCryDashing || skill.isChargingCryDash))
        {
            return;
        }

        if (stickWall || isGrounded)
        {
            rb.gravityScale = 1f;
        }
        else if (rb.linearVelocity.y < -0.1f)
        {
            rb.gravityScale = fallGravityScale;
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

        if (skill != null && (skill.isDash || skill.isFired || skill.isFallAttacking || skill.isChargingSoul || skill.isCryDashing || skill.isChargingCryDash))
        {
            return;
        }

        if (isKnockbacked || HitSucess)
        {
            Knockback();
            ClampFallVelocity();
            return;
        }

        if (isWallJumping && walljumpTimer < WallJumpControlLockTime)
        {
            ClampFallVelocity();
            return;
        }

        float x = Input.GetAxisRaw("Horizontal");
        rb.linearVelocity = new Vector2(MoveSpeed * x, rb.linearVelocity.y);

        UpdateFacingDirection(x);
        ClampFallVelocity();
        UpdateFootstepAudio(x);
    }

    private void ClampFallVelocity()
    {
        // 인스펙터에 너무 작은 음수(예: -2)가 직렬화되어 낙하가 비정상적으로 느려지는 현상 방지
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
            footstepTimer = footstepInterval * 0.6f;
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

    private bool CanExecuteJump()
    {
        if (skill != null && (skill.isFallAttacking || skill.isChargingSoul || skill.isChargingCryDash || skill.isCryDashing))
        {
            return false;
        }

        return stickWall || coyoteTimer > 0f || RemainJumpTimes >= 1;
    }

    private void Jump()
    {
        if (skill != null && (skill.isFallAttacking || skill.isChargingSoul || skill.isChargingCryDash || skill.isCryDashing))
        {
            return;
        }

        isKnockbacked = false;

        if (stickWall)
        {
            rb.gravityScale = 1f;
            float jumpDir = sr != null && sr.flipX ? -1f : 1f;
            rb.linearVelocity = new Vector2(jumpDir * 5.5f, JumpPower);

            if (sr != null) sr.flipX = !sr.flipX;

            stickWall = false;
            isWallJumping = true;
            walljumpTimer = 0f;
            PlayClipSafe(jumpClip);
            return;
        }

        if (coyoteTimer > 0f || RemainJumpTimes >= 1)
        {
            rb.gravityScale = 1f;
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, 0f);
            rb.AddForce(new Vector2(0f, JumpPower), ForceMode2D.Impulse);

            if (coyoteTimer > 0f && RemainJumpTimes == MaxJumpTimes)
            {
                RemainJumpTimes = MaxJumpTimes - 1;
            }
            else
            {
                RemainJumpTimes = Mathf.Max(0, RemainJumpTimes - 1);
            }

            coyoteTimer = 0f;
            PlayClipSafe(jumpClip);
        }
    }

    // Animation Event (Attack1.anim, Attack2.anim, UpperAttack.anim)
    private void Attack()
    {
        if (Input.GetKey(KeyCode.DownArrow) && !isGrounded)
        {
            isDownAttack = true;
            lastDownAttackTime = Time.time;

            if (VerticalattackEffectPrefab != null)
            {
                Vector2 spawnPos = new Vector2(transform.position.x, transform.position.y - 1.0f);
                GameObject effect = Instantiate(VerticalattackEffectPrefab, spawnPos, Quaternion.Euler(0f, 0f, 90f));
                Destroy(effect, 0.08f);
            }
        }
        else if (animator != null && animator.GetIsUpAttacking())
        {
            isDownAttack = false;
            if (VerticalattackEffectPrefab != null)
            {
                Vector2 spawnPos = new Vector2(transform.position.x, transform.position.y + 0.7f);
                GameObject effect = Instantiate(VerticalattackEffectPrefab, spawnPos, Quaternion.Euler(0f, 0f, -90f));
                Destroy(effect, 0.08f);
            }
        }
        else
        {
            isDownAttack = false;
            if (NormalattackEffectPrefab != null)
            {
                float dirX = (sr != null && sr.flipX) ? 1f : -1f;
                Vector2 spawnPos = new Vector2(transform.position.x + (0.7f * dirX), transform.position.y - 0.2f);
                GameObject effect = Instantiate(NormalattackEffectPrefab, spawnPos, Quaternion.identity);
                Vector3 scale = effect.transform.localScale;
                effect.transform.localScale = new Vector3(dirX * Mathf.Abs(scale.x), scale.y, scale.z);
                Destroy(effect, 0.08f);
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
            RemainJumpTimes = Mathf.Max(RemainJumpTimes, 1);
        }
    }

    public void ApplyKnockback(float force)
    {
        if (playerHealth != null && playerHealth.isInvulnerable)
        {
            return;
        }

        knockbackVel = force;
    }

    private void UpdateWallSlide()
    {
        if (sr == null || rb == null) return;

        float dir = sr.flipX ? 1f : -1f;
        RaycastHit2D hit = Physics2D.Raycast(transform.position, new Vector2(dir, 0f), 0.5f, groundMask);

        float inputX = Input.GetAxisRaw("Horizontal");
        bool pressingTowardWall = Mathf.Abs(inputX) > 0.01f && Mathf.Sign(inputX) == Mathf.Sign(dir);

        if (hit.collider != null && !isGrounded && rb.linearVelocity.y <= 0.1f && (pressingTowardWall || stickWall))
        {
            stickWall = true;
            rb.linearVelocity = new Vector2(rb.linearVelocity.x, Mathf.Max(rb.linearVelocity.y, -1.2f));
            rb.gravityScale = 1f;
            RemainJumpTimes = 1;
        }
        else
        {
            stickWall = false;
        }
    }

    private void PlayClipSafe(AudioClip clip)
    {
        if (footstepAudioSource != null && clip != null)
        {
            footstepAudioSource.PlayOneShot(clip);
        }
    }

    public bool GetIsGrounded() => isGrounded;
    public bool GetIsWallslide() => stickWall;
}
