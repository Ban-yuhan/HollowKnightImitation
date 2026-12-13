using System.Collections;
using UnityEngine;

public class EnemyHealth : MonoBehaviour, IDamageable
{
    private static readonly int HashIsDead = Animator.StringToHash("IsDead");

    [SerializeField] private int maxHealth = 20;
    [SerializeField] private int currentHealth;

    [Header("피격 및 사망 연출")]
    [SerializeField] private float flashDuration = 0.08f;
    [SerializeField] private float hitKnockbackForce = 4.5f;
    [SerializeField] private float hitStunDuration = 0.12f;
    [SerializeField] private float corpseDestroyDelay = 2.5f;

    private SpriteRenderer sr;
    private Rigidbody2D rb;
    private Animator animator;
    private DumyAttack contactAttack;
    private Transform playerTransform;

    private Color originalColor = Color.white;
    private Coroutine flashRoutine;
    private float hitStunTimer = 0f;

    public bool IsAlive { get; private set; } = true;
    public bool IsHitStunned => hitStunTimer > 0f;

    private void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        rb = GetComponent<Rigidbody2D>();
        animator = GetComponent<Animator>();
        contactAttack = GetComponent<DumyAttack>();

        if (sr != null)
        {
            originalColor = sr.color;
        }
    }

    private void Start()
    {
        currentHealth = maxHealth;
        IsAlive = true;

        GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
        if (playerObj != null)
        {
            playerTransform = playerObj.transform;
        }
    }

    private void Update()
    {
        if (hitStunTimer > 0f)
        {
            hitStunTimer -= Time.deltaTime;
        }

        if (!IsAlive && rb != null)
        {
            // 사망 후 바닥에서 자연스럽게 감속 정지
            rb.linearVelocity = new Vector2(
                Mathf.MoveTowards(rb.linearVelocity.x, 0f, Time.deltaTime * 14f),
                rb.linearVelocity.y);
        }
    }

    public void TakeDamage(int damage)
    {
        if (!IsAlive || damage <= 0) return;

        currentHealth -= damage;
        TriggerFlash();
        ApplyHitRecoil();

        if (currentHealth <= 0)
        {
            Die();
        }
    }

    private void TriggerFlash()
    {
        if (sr == null) return;
        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(FlashWhiteRoutine());
    }

    private IEnumerator FlashWhiteRoutine()
    {
        sr.color = new Color(6f, 6f, 6f, 1f);
        yield return new WaitForSeconds(flashDuration);
        sr.color = originalColor;
        flashRoutine = null;
    }

    private void ApplyHitRecoil()
    {
        if (rb == null) return;

        float pushDir = 1f;
        if (playerTransform != null)
        {
            pushDir = (transform.position.x >= playerTransform.position.x) ? 1f : -1f;
        }

        hitStunTimer = hitStunDuration;
        rb.linearVelocity = new Vector2(pushDir * hitKnockbackForce, Mathf.Max(rb.linearVelocity.y, 1.5f));
    }

    private void Die()
    {
        if (!IsAlive) return;
        IsAlive = false;

        if (contactAttack != null)
        {
            contactAttack.enabled = false;
        }

        if (animator != null)
        {
            animator.SetBool(HashIsDead, true);
        }

        if (rb != null)
        {
            float pushDir = 1f;
            if (playerTransform != null)
            {
                pushDir = (transform.position.x >= playerTransform.position.x) ? 1f : -1f;
            }
            rb.linearVelocity = new Vector2(pushDir * (hitKnockbackForce * 1.15f), 3.2f);
        }

        // 플레이어가 죽은 시체에 막히지 않도록 플레이어와의 물리 충돌만 해제하고 지면 충돌은 유지
        if (playerTransform != null &&
            TryGetComponent<Collider2D>(out Collider2D myCol) &&
            playerTransform.TryGetComponent<Collider2D>(out Collider2D playerCol))
        {
            Physics2D.IgnoreCollision(myCol, playerCol, true);
        }

        Destroy(gameObject, corpseDestroyDelay);
    }
}
