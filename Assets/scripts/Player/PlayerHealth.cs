using System;
using System.Collections;
using UnityEngine;

public class PlayerHealth : MonoBehaviour, IDamageable
{
    [Header("UI 연동")]
    [SerializeField] private HealthUI healthUI;

    [Header("체력 설정")]
    [SerializeField] private int maxHealth = 5;
    [SerializeField] private int currentHealth;

    private static int savedHealth = -1;

    [SerializeField] private PlayerSkill skill;
    [SerializeField] private PlayerMovement movement;

    [Header("무적 및 피격 연출 설정")]
    [SerializeField] private float invulnerabilityDuration = 1.5f;
    [SerializeField] private float flashInterval = 0.09f;
    [SerializeField] private SpriteRenderer spriteRenderer;

    [Header("리턴 히트박스 / 가시 리스폰 설정")]
    [SerializeField] private string returnTag = "ReturnHitBox";
    [SerializeField] private string thornTag = "ReturnThorn";
    [SerializeField] private int hazardDamage = 1;
    [SerializeField] private float respawnFreezeDuration = 0.5f;

    [Header("사망 및 게임오버 설정")]
    [SerializeField] private string gameOverSceneName = "GameOver";
    [SerializeField] private float gameOverDelay = 1.0f;

    public event Action<int, int> OnHealthChanged;

    private Vector3 lastGroundedPosition;
    private Rigidbody2D rb;
    private CameraFollow2D cameraFollow;

    private bool isAlive = true;
    public bool isInvulnerable = false;
    private float protectedUntil = -1f;

    /// <summary>피격 무적, 패링 직후, 낙하공격 중에는 맞지 않는다.</summary>
    public bool CanBeHit => !isInvulnerable && Time.time >= protectedUntil && !(skill != null && skill.isFallAttacking);

    /// <summary>깜빡임 없이 짧게 보호한다 (패링 성공 시).</summary>
    public void ProtectFor(float seconds) => protectedUntil = Mathf.Max(protectedUntil, Time.time + seconds);

    private void Awake()
    {
        if (savedHealth == -1)
        {
            currentHealth = maxHealth;
            savedHealth = currentHealth;
        }
        else
        {
            currentHealth = Mathf.Clamp(savedHealth, 1, maxHealth);
            savedHealth = currentHealth;
        }

        isAlive = true;
    }

    private void Start()
    {
        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
        if (movement == null) movement = GetComponent<PlayerMovement>();
        if (skill == null) skill = GetComponent<PlayerSkill>();
        rb = GetComponent<Rigidbody2D>();

        if (Camera.main != null)
        {
            cameraFollow = Camera.main.GetComponent<CameraFollow2D>();
        }

        lastGroundedPosition = transform.position;
        UpdateHPUI();
    }

    private void Update()
    {
        if (movement != null && movement.GetIsGrounded() && !isInvulnerable && movement.enabled)
        {
            lastGroundedPosition = transform.position;
        }
    }

    public void UpdateHPUI()
    {
        if (healthUI == null) healthUI = FindAnyObjectByType<HealthUI>();
        if (healthUI != null)
        {
            healthUI.UpdateHealthUI(currentHealth);
        }

        OnHealthChanged?.Invoke(currentHealth, maxHealth);
    }

    public void Heal(int amount)
    {
        if (!isAlive || amount <= 0) return;

        currentHealth = Mathf.Min(currentHealth + amount, maxHealth);
        savedHealth = currentHealth;
        UpdateHPUI();
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag(returnTag) || collision.CompareTag(thornTag))
        {
            RespawnAtLastSafePoint();
        }
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (collision.gameObject.CompareTag(returnTag) || collision.gameObject.CompareTag(thornTag))
        {
            RespawnAtLastSafePoint();
        }
    }

    private void RespawnAtLastSafePoint()
    {
        if (!isAlive) return;

        if (skill != null) skill.CancelFallAttack();
        TakeDamage(hazardDamage);
        if (!isAlive) return;

        if (rb != null) rb.linearVelocity = Vector2.zero;
        transform.position = lastGroundedPosition;

        StartCoroutine(RespawnFreezeRoutine());
    }

    private IEnumerator RespawnFreezeRoutine()
    {
        if (movement != null) movement.enabled = false;
        if (rb != null) rb.linearVelocity = Vector2.zero;

        yield return new WaitForSeconds(respawnFreezeDuration);

        if (movement != null && isAlive) movement.enabled = true;
    }

    public void TakeDamage(int damage)
    {
        if (!CanBeHit || !isAlive || damage <= 0) return;

        currentHealth = Mathf.Max(0, currentHealth - damage);
        savedHealth = currentHealth;
        UpdateHPUI();

        cameraFollow?.TriggerShake(0.16f, 0.16f);

        if (skill != null)
        {
            skill.CancelChannelingOnHit();
        }

        if (currentHealth <= 0)
        {
            Die();
        }
        else
        {
            StartCoroutine(InvulnerabilityRoutine());
        }
    }

    public IEnumerator InvulnerabilityRoutine()
    {
        isInvulnerable = true;
        float timer = 0f;
        bool dimmed = false;
        Color dimColor = new Color(0.25f, 0.25f, 0.3f, 0.55f);

        while (timer < invulnerabilityDuration)
        {
            if (spriteRenderer != null)
            {
                spriteRenderer.color = dimmed ? Color.white : dimColor;
                dimmed = !dimmed;
            }

            yield return new WaitForSeconds(flashInterval);
            timer += flashInterval;
        }

        if (spriteRenderer != null) spriteRenderer.color = Color.white;
        isInvulnerable = false;
    }

    private void Die()
    {
        if (!isAlive) return;
        isAlive = false;

        savedHealth = maxHealth;

        if (movement != null) movement.enabled = false;
        if (skill != null) skill.enabled = false;

        MonoBehaviour attackScript = GetComponent("PlayerAttack") as MonoBehaviour;
        if (attackScript != null) attackScript.enabled = false;

        if (rb != null) rb.linearVelocity = Vector2.zero;

        StartCoroutine(GameOverRoutine());
    }

    private IEnumerator GameOverRoutine()
    {
        yield return new WaitForSeconds(gameOverDelay);

        if (FadeManager.Instance != null)
        {
            FadeManager.Instance.LoadSceneWithFade(gameOverSceneName);
        }
        else
        {
            UnityEngine.SceneManagement.SceneManager.LoadScene(gameOverSceneName);
        }
    }

    public bool GetisAlive() => isAlive;
    public int GetCurrentHealth() => currentHealth;
    public int GetMaxHealth() => maxHealth;
}
