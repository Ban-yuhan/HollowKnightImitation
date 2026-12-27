using System.Collections;
using UnityEngine;

public class BossHealth : MonoBehaviour, IDamageable
{
    [SerializeField] private float MaxHP = 100f;
    [SerializeField] private float currentHP;

    [Header("페이즈 및 그로기 (할로우 나이트 원작 구조)")]
    [SerializeField] private int totalPhases = 3;
    [SerializeField] private int currentPhase = 1;
    [SerializeField] private float headHPPerStagger = 20f;
    [SerializeField] private float maxStaggerDuration = 5.5f;
    [SerializeField] private BossHeadHitEffect headHitEffect;

    [SerializeField] private int damage = 2;
    [SerializeField] private float KnockbackForce = 3f;

    [SerializeField] private PlayerMovement playerMovement;
    [SerializeField] private GameObject Boss;
    [SerializeField] private Animator animator;
    [SerializeField] private Rigidbody2D rb;
    [SerializeField] private DoorLock doorLock;
    [SerializeField] private BossPattern bossPattern;
    [SerializeField] private CameraFollow2D cameraFollow;

    [Header("스프라이트 및 피격 플래시 연출")]
    [SerializeField] private SpriteRenderer spriteRenderer;
    [SerializeField] private float flashDuration = 0.08f;
    private Color originalColor = Color.white;
    private Coroutine flashCoroutine;
    private Coroutine staggerTimeoutCoroutine;

    private bool isAlive = true;
    private bool isStaggered = false;
    private bool canHitHead = false;
    private float currentArmorHP;
    private float currentHeadHP;
    private Coroutine staggerOpenCoroutine;
    [SerializeField] private float staggerOpenDelay = 1.2f;

    [Header("애니메이션 파라미터")]
    [SerializeField] private string ParamDie = "Die";
    [SerializeField] private string ParamHeadHit = "HeadHit";
    private int hashDie;
    private int hashHeadHit;

    [Header("씬 전환 설정")]
    [SerializeField] private string clearSceneName = "Clear";
    [SerializeField] private float deathDelay = 3f;

    public int CurrentPhase => currentPhase;
    public bool IsStaggered => isStaggered;

    private void Awake()
    {
        hashDie = Animator.StringToHash(ParamDie);
        hashHeadHit = Animator.StringToHash(ParamHeadHit);
    }

    private void Start()
    {
        if (animator == null) animator = GetComponentInParent<Animator>();
        if (rb == null) rb = GetComponentInParent<Rigidbody2D>();
        if (bossPattern == null) bossPattern = GetComponentInParent<BossPattern>();
        if (headHitEffect == null) headHitEffect = GetComponentInParent<BossHeadHitEffect>();
        if (doorLock == null) doorLock = FindAnyObjectByType<DoorLock>();
        if (cameraFollow == null) cameraFollow = FindAnyObjectByType<CameraFollow2D>();

        if (spriteRenderer == null) spriteRenderer = GetComponentInParent<SpriteRenderer>();
        if (spriteRenderer != null) originalColor = spriteRenderer.color;

        currentPhase = 1;
        currentHP = MaxHP;
        currentArmorHP = GetArmorHPForPhase();
        currentHeadHP = headHPPerStagger;
        isAlive = true;
        isStaggered = false;
    }

    private float GetArmorHPForPhase()
    {
        int phases = Mathf.Max(1, totalPhases);
        return Mathf.Max(15f, MaxHP / phases);
    }

    public void TakeDamage(int incomingDamage)
    {
        if (!isAlive) return;

        if (isStaggered)
        {
            if (canHitHead)
            {
                HandleStaggerHeadHit(incomingDamage);
            }
            return;
        }

        currentArmorHP -= incomingDamage;
        currentHP = Mathf.Max(1f, currentHP - incomingDamage);
        FlashColor(new Color(6f, 6f, 6f, 1f));

        if (currentArmorHP <= 0f)
        {
            EnterStagger();
        }
    }

    private void EnterStagger()
    {
        if (isStaggered || !isAlive) return;

        isStaggered = true;
        canHitHead = false;
        currentHeadHP = headHPPerStagger;

        if (bossPattern != null)
        {
            bossPattern.EnterStagger();
        }

        if (cameraFollow != null)
        {
            cameraFollow.TriggerShake(0.25f, 0.22f);
        }

        if (staggerTimeoutCoroutine != null) StopCoroutine(staggerTimeoutCoroutine);
        if (staggerOpenCoroutine != null) StopCoroutine(staggerOpenCoroutine);
        staggerOpenCoroutine = StartCoroutine(StaggerOpenWaitRoutine());
    }

    private IEnumerator StaggerOpenWaitRoutine()
    {
        // 구르기(0.42s) + 착지(0.33s) + 투구 개방(0.50s) 완료 후 머리 피격 허용
        yield return new WaitForSeconds(staggerOpenDelay);
        if (!isAlive || !isStaggered) yield break;

        canHitHead = true;
        if (currentPhase < totalPhases)
        {
            staggerTimeoutCoroutine = StartCoroutine(StaggerTimeoutRoutine());
        }
    }

    private void HandleStaggerHeadHit(int incomingDamage)
    {
        currentHeadHP -= incomingDamage;
        FlashColor(new Color(1f, 0.72f, 0.35f, 1f));

        if (animator != null)
        {
            animator.SetTrigger(hashHeadHit);
        }

        if (headHitEffect != null)
        {
            Transform bossRoot = bossPattern != null ? bossPattern.transform : transform;
            float facingSign = bossRoot.localScale.x >= 0f ? 1f : -1f;
            headHitEffect.PlayHeadHit(facingSign);
        }

        if (cameraFollow != null)
        {
            cameraFollow.TriggerShake(0.14f, 0.18f);
        }

        if (currentHeadHP <= 0f)
        {
            if (currentPhase >= totalPhases)
            {
                currentHP = 0f;
                Die();
            }
            else
            {
                RecoverFromStagger();
            }
        }
    }

    private IEnumerator StaggerTimeoutRoutine()
    {
        yield return new WaitForSeconds(maxStaggerDuration);
        if (isAlive && isStaggered)
        {
            RecoverFromStagger();
        }
    }

    private void RecoverFromStagger()
    {
        if (!isStaggered || !isAlive) return;

        if (staggerTimeoutCoroutine != null)
        {
            StopCoroutine(staggerTimeoutCoroutine);
            staggerTimeoutCoroutine = null;
        }
        if (staggerOpenCoroutine != null)
        {
            StopCoroutine(staggerOpenCoroutine);
            staggerOpenCoroutine = null;
        }

        isStaggered = false;
        canHitHead = false;
        currentPhase = Mathf.Min(currentPhase + 1, totalPhases);
        currentArmorHP = GetArmorHPForPhase();

        if (bossPattern != null)
        {
            bossPattern.RecoverFromStagger(currentPhase);
        }
    }

    private void FlashColor(Color flashCol)
    {
        if (spriteRenderer == null) return;

        if (flashCoroutine != null) StopCoroutine(flashCoroutine);
        flashCoroutine = StartCoroutine(FlashRoutine(flashCol));
    }

    private IEnumerator FlashRoutine(Color flashCol)
    {
        spriteRenderer.color = flashCol;
        yield return new WaitForSeconds(flashDuration);
        spriteRenderer.color = originalColor;
        flashCoroutine = null;
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        // 그로기 상태에서는 플레이어가 머리를 안전하게 때릴 수 있도록 접촉 데미지 비활성화
        if (!isAlive || isStaggered) return;

        CombatHitHelper.TryHitPlayer(
            collision.gameObject,
            transform.position,
            damage,
            KnockbackForce,
            ref playerMovement);
    }

    private void Die()
    {
        if (!isAlive) return;
        isAlive = false;
        isStaggered = false;
        canHitHead = false;

        if (staggerTimeoutCoroutine != null) StopCoroutine(staggerTimeoutCoroutine);
        if (staggerOpenCoroutine != null) StopCoroutine(staggerOpenCoroutine);

        if (flashCoroutine != null)
        {
            StopCoroutine(flashCoroutine);
            if (spriteRenderer != null) spriteRenderer.color = originalColor;
        }

        if (rb != null) rb.linearVelocity = Vector2.zero;

        Transform rootTarget = Boss != null ? Boss.transform : (bossPattern != null ? bossPattern.transform : transform);
        Collider2D[] colliders = rootTarget.GetComponentsInChildren<Collider2D>();
        foreach (Collider2D col in colliders)
        {
            // 몸통 콜라이더까지 끄면 바닥을 뚫고 떨어지므로 판정용 트리거만 끈다
            if (col.isTrigger) col.enabled = false;
        }

        if (bossPattern != null) bossPattern.OnDie();
        if (animator != null) animator.SetTrigger(hashDie);
        if (doorLock != null) doorLock.GateUp();
        if (cameraFollow != null)
        {
            cameraFollow.TriggerShake(0.35f, 0.28f);
            cameraFollow.SetisInBossRoom(false);
        }

        StartCoroutine(BossDeathAndSceneChangeRoutine());
    }

    private IEnumerator BossDeathAndSceneChangeRoutine()
    {
        yield return new WaitForSeconds(deathDelay);

        if (FadeManager.Instance != null)
        {
            FadeManager.Instance.LoadSceneWithFade(clearSceneName);
        }
        else
        {
            UnityEngine.SceneManagement.SceneManager.LoadScene(clearSceneName);
        }

        if (spriteRenderer != null) spriteRenderer.enabled = false;
    }
}
