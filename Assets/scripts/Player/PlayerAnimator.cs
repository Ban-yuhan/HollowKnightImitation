using UnityEngine;

public class PlayerAnimator : MonoBehaviour
{
    [SerializeField] private Animator animator;
    [SerializeField] private Rigidbody2D rb;
    [SerializeField] private PlayerMovement movement;

    [Header("애니메이터 파라미터 이름")]
    [SerializeField] private string paramMoveSpeed = "Speed";
    [SerializeField] private string paramJumping = "Jumping";
    [SerializeField] private string paramFalling = "Falling";
    [SerializeField] private string paramAttack1 = "Attack1";
    [SerializeField] private string paramAttack2 = "Attack2";
    [SerializeField] private string paramUpAttack = "UpAttack";
    [SerializeField] private string paramisAttacking = "isAttacking";
    [SerializeField] private string paramUpAttacking = "UpAttacking";
    [SerializeField] private string paramFocusing = "IsFocusing";
    [SerializeField] private string paramDashing = "IsDashing";
    [SerializeField] private string paramFallAttackPhase = "FallAttackPhase";
    [SerializeField] private string paramMotion = "Motion";

    [Header("단발 동작 길이 (클립 길이와 맞춤)")]
    [SerializeField] private float doubleJumpDuration = 0.36f;
    [SerializeField] private float landDuration = 0.2f;
    [SerializeField] private float hurtDuration = 0.32f;

    [Header("공격 및 상태")]
    [SerializeField] private bool isAttacking = false;
    [SerializeField] private bool Jumping = false;
    [SerializeField] private bool Falling = false;
    [SerializeField] private float AttackCooldown = 0.3f;
    [SerializeField] private bool isUpAttacking = false;

    [Header("참조 및 사운드")]
    [SerializeField] private PlayerSkill skill;
    [SerializeField] private AudioSource attackAudioSource;
    [SerializeField] private AudioClip attackSound;

    private readonly KeyCode attackKey = KeyCode.X;
    private int attackIndex = 0;
    private float lastAttackTime = -10f;
    private bool canAttack = true;

    private int hashMoveSpeed;
    private int hashJumping;
    private int hashFalling;
    private int hashAttack1;
    private int hashAttack2;
    private int hashUpAttack;
    private int hashIsAttacking;
    private int hashUpAttacking;
    private int hashFocusing;
    private int hashDashing;
    private int hashFallAttackPhase;
    private int hashMotion;

    // 애니메이터의 Motion 파라미터 값과 순서가 같아야 한다
    private enum Motion { None, WallSlide, DoubleJump, Land, Hurt }
    private Motion timedMotion = Motion.None;
    private float timedMotionUntil;
    private bool wasGrounded = true;

    private PlayerHealth playerHealth;

    private void Awake()
    {
        if (animator == null) animator = GetComponent<Animator>();
        if (rb == null) rb = GetComponent<Rigidbody2D>();
        if (movement == null) movement = GetComponent<PlayerMovement>();
        if (skill == null) skill = GetComponent<PlayerSkill>();
        playerHealth = GetComponent<PlayerHealth>();

        CacheParameterHashes();
    }

    private void CacheParameterHashes()
    {
        hashMoveSpeed = Animator.StringToHash(paramMoveSpeed);
        hashJumping = Animator.StringToHash(paramJumping);
        hashFalling = Animator.StringToHash(paramFalling);
        hashAttack1 = Animator.StringToHash(paramAttack1);
        hashAttack2 = Animator.StringToHash(paramAttack2);
        hashUpAttack = Animator.StringToHash(paramUpAttack);
        hashIsAttacking = Animator.StringToHash(paramisAttacking);
        hashUpAttacking = Animator.StringToHash(paramUpAttacking);
        hashFocusing = Animator.StringToHash(paramFocusing);
        hashDashing = Animator.StringToHash(paramDashing);
        hashFallAttackPhase = Animator.StringToHash(paramFallAttackPhase);
        hashMotion = Animator.StringToHash(paramMotion);
    }

    private void Update()
    {
        if (playerHealth != null && !playerHealth.GetisAlive())
        {
            ResetAttackStates();
            ApplyAnimatorParams(0f, false, false, false, false, Motion.None);
            return;
        }

        float elapsedSinceAttack = Time.time - lastAttackTime;
        if (elapsedSinceAttack < AttackCooldown)
        {
            canAttack = false;
        }
        else
        {
            if (movement != null)
            {
                movement.isDownAttack = false;
                movement.HitSucess = false;
            }
            canAttack = true;
        }

        // 애니메이션 이벤트가 대시/피격 인터럽트로 누락되었을 때 상태 고착 방지
        if ((isAttacking || isUpAttacking) && elapsedSinceAttack > Mathf.Max(AttackCooldown, 0.35f))
        {
            ResetAttackStates();
        }

        bool grounded = movement != null && movement.GetIsGrounded();
        bool animGrounded = movement != null && movement.IsWithinCoyoteTime();
        Vector2 velocity = rb != null ? rb.linearVelocity : Vector2.zero;

        bool isFocusing = skill != null && skill.isChargingSoul;
        bool isDashing = skill != null && skill.isDash;
        bool suppressLocomotion = isFocusing || isDashing || (skill != null && skill.isFallAttacking);
        float horizontalSpeed = (!suppressLocomotion && animGrounded) ? Mathf.Abs(velocity.x) : 0f;
        Jumping = !suppressLocomotion && !grounded && velocity.y > 0.2f;
        Falling = !suppressLocomotion && !animGrounded && !Jumping;

        Motion motion = ResolveMotion(animGrounded, horizontalSpeed, velocity.y, suppressLocomotion);
        if (motion == Motion.WallSlide || motion == Motion.DoubleJump || motion == Motion.Hurt)
        {
            Jumping = false;
            Falling = false;
        }

        ApplyAnimatorParams(horizontalSpeed, Jumping, Falling, isFocusing, isDashing && motion != Motion.Hurt, motion);

        if (Input.GetKeyDown(attackKey) && canAttack && CanTriggerAttack())
        {
            TriggerAttack();
        }
    }

    public void PlayDoubleJump() => StartTimedMotion(Motion.DoubleJump, doubleJumpDuration);

    public void PlayHurt()
    {
        ResetAttackStates();
        StartTimedMotion(Motion.Hurt, hurtDuration);
    }

    private void StartTimedMotion(Motion motion, float duration)
    {
        timedMotion = motion;
        timedMotionUntil = Time.time + duration;
    }

    private Motion ResolveMotion(bool grounded, float horizontalSpeed, float velocityY, bool suppressed)
    {
        bool landed = grounded && !wasGrounded;
        wasGrounded = grounded;

        if (Time.time >= timedMotionUntil) timedMotion = Motion.None;
        if (timedMotion == Motion.Hurt) return Motion.Hurt;

        bool wallSliding = !grounded && velocityY <= 0.2f && movement != null && movement.GetIsWallslide();
        if (suppressed || wallSliding
            || (timedMotion == Motion.DoubleJump && landed)
            || (timedMotion == Motion.Land && (!grounded || horizontalSpeed > 0.1f)))
        {
            timedMotion = Motion.None;
        }

        if (suppressed) return Motion.None;
        if (wallSliding) return Motion.WallSlide;
        if (landed && horizontalSpeed <= 0.1f) StartTimedMotion(Motion.Land, landDuration);
        return timedMotion;
    }

    private bool CanTriggerAttack()
    {
        if (skill == null) return true;
        return !skill.isDash && !skill.isChargingSoul && !skill.isFallAttacking && !skill.isCryDashing && !skill.isChargingCryDash;
    }

    private void TriggerAttack()
    {
        isAttacking = true;
        lastAttackTime = Time.time;
        timedMotion = Motion.None;

        if (animator != null)
        {
            animator.SetBool(hashIsAttacking, true);
        }

        if (attackAudioSource != null && attackSound != null)
        {
            attackAudioSource.PlayOneShot(attackSound);
        }

        if (Input.GetKey(KeyCode.UpArrow))
        {
            isUpAttacking = true;
            if (animator != null)
            {
                animator.SetBool(hashUpAttacking, true);
                animator.SetTrigger(hashUpAttack);
            }
        }
        else
        {
            isUpAttacking = false;
            if (animator != null)
            {
                animator.SetBool(hashUpAttacking, false);
                if (attackIndex == 0)
                {
                    animator.SetTrigger(hashAttack1);
                    attackIndex = 1;
                }
                else
                {
                    animator.SetTrigger(hashAttack2);
                    attackIndex = 0;
                }
            }
        }
    }

    private void ApplyAnimatorParams(float speedAbs, bool isJumping, bool isFalling, bool isFocusing, bool isDashing, Motion motion)
    {
        if (animator == null) return;

        animator.SetFloat(hashMoveSpeed, speedAbs);
        animator.SetBool(hashJumping, isJumping);
        animator.SetBool(hashFalling, isFalling);
        animator.SetBool(hashFocusing, isFocusing);
        animator.SetBool(hashDashing, isDashing);
        animator.SetInteger(hashMotion, (int)motion);
        animator.SetInteger(hashFallAttackPhase, skill != null ? (int)skill.CurrentFallAttackPhase : 0);
    }

    private void ResetAttackStates()
    {
        isAttacking = false;
        isUpAttacking = false;
        if (animator != null)
        {
            animator.SetBool(hashIsAttacking, false);
            animator.SetBool(hashUpAttacking, false);
        }
    }

    // Animation Event
    private void OnAttackEnd()
    {
        isAttacking = false;
        if (animator != null)
        {
            animator.SetBool(hashIsAttacking, false);
        }
    }

    public bool GetIsUpAttacking() => isUpAttacking;

    // Animation Event
    private void SetIsUpAttackingFalse()
    {
        isUpAttacking = false;
        if (animator != null)
        {
            animator.SetBool(hashUpAttacking, false);
        }
    }
}
