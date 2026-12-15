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
    }

    private void Update()
    {
        if (playerHealth != null && !playerHealth.GetisAlive())
        {
            ResetAttackStates();
            ApplyAnimatorParams(0f, false, false, false, false);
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
        Falling = !suppressLocomotion && !animGrounded && !Jumping && velocity.y <= -0.2f;

        ApplyAnimatorParams(horizontalSpeed, Jumping, Falling, isFocusing, isDashing);

        if (Input.GetKeyDown(attackKey) && canAttack && CanTriggerAttack())
        {
            TriggerAttack();
        }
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

    private void ApplyAnimatorParams(float speedAbs, bool isJumping, bool isFalling, bool isFocusing, bool isDashing)
    {
        if (animator == null) return;

        animator.SetFloat(hashMoveSpeed, speedAbs);
        animator.SetBool(hashJumping, isJumping);
        animator.SetBool(hashFalling, isFalling);
        animator.SetBool(hashFocusing, isFocusing);
        animator.SetBool(hashDashing, isDashing);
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
