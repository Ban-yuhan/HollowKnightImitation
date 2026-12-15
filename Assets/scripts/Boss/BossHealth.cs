using System.Collections;
using UnityEngine;

public class BossHealth : MonoBehaviour, IDamageable
{
    [SerializeField] private float MaxHP = 100f;
    [SerializeField] private float currentHP;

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

    private bool isAlive = true;

    [Header("애니메이션 파라미터")]
    [SerializeField] private string ParamDie = "Die";
    private int hashDie;

    [Header("씬 전환 설정")]
    [SerializeField] private string clearSceneName = "Clear";
    [SerializeField] private float deathDelay = 3f;

    private void Awake()
    {
        hashDie = Animator.StringToHash(ParamDie);
    }

    private void Start()
    {
        if (animator == null) animator = GetComponentInParent<Animator>();
        if (rb == null) rb = GetComponentInParent<Rigidbody2D>();
        if (bossPattern == null) bossPattern = GetComponentInParent<BossPattern>();
        if (doorLock == null) doorLock = FindAnyObjectByType<DoorLock>();
        if (cameraFollow == null) cameraFollow = FindAnyObjectByType<CameraFollow2D>();

        if (spriteRenderer == null) spriteRenderer = GetComponentInParent<SpriteRenderer>();
        if (spriteRenderer != null) originalColor = spriteRenderer.color;

        currentHP = MaxHP;
        isAlive = true;
    }

    public void TakeDamage(int incomingDamage)
    {
        if (!isAlive) return;

        currentHP -= incomingDamage;
        FlashWhite();

        if (currentHP <= 0f)
        {
            Die();
        }
    }

    private void FlashWhite()
    {
        if (spriteRenderer == null) return;

        if (flashCoroutine != null) StopCoroutine(flashCoroutine);
        flashCoroutine = StartCoroutine(FlashWhiteRoutine());
    }

    private IEnumerator FlashWhiteRoutine()
    {
        spriteRenderer.color = new Color(8f, 8f, 8f, 1f);
        yield return new WaitForSeconds(flashDuration);
        spriteRenderer.color = originalColor;
        flashCoroutine = null;
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!isAlive) return;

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
