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
    [SerializeField] private Sprite[] hurtCrackFrames;   // 흰 섬광 줄기
    [SerializeField] private Sprite[] hurtSpikeFrames;   // 검은 가시
    [SerializeField] private Sprite[] hurtVignetteFrames;
    [SerializeField] private Sprite[] hurtShadeFrames;   // 화면 전체를 덮는 검은 면
    [SerializeField] private float hurtDarkenDuration = 0.5f;
    [SerializeField] private float hurtShadeAlpha = 0.5f;
    [SerializeField] private float hitStopDuration = 0.12f;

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
    private PlayerAnimator playerAnimator;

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
        playerAnimator = GetComponent<PlayerAnimator>();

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

        if (playerAnimator != null) playerAnimator.PlayHurt();
        SpawnHurtEffect();
        StartCoroutine(HitStopRoutine());

        if (currentHealth <= 0)
        {
            Die();
        }
        else
        {
            StartCoroutine(InvulnerabilityRoutine());
        }
    }

    private void SpawnHurtEffect()
    {
        Vector3 pos = transform.position;
        float angle = UnityEngine.Random.Range(-20f, 20f);
        OneShotVfx.Spawn(hurtCrackFrames, pos, angle, Vector2.one * 1.6f, Vector2.one * 2.3f, 0.26f, Color.white, 62);
        OneShotVfx.Spawn(hurtCrackFrames, pos, angle + 115f, Vector2.one * 1.1f, Vector2.one * 1.8f, 0.2f, Color.white, 62);
        OneShotVfx.Spawn(hurtSpikeFrames, pos, angle, Vector2.one * 2.2f, Vector2.one * 3.4f, 0.24f, Color.white, 61);
        OneShotVfx.Spawn(hurtSpikeFrames, pos, angle + 180f, Vector2.one * 2.2f, Vector2.one * 3.4f, 0.24f, Color.white, 61);

        SpawnScreenOverlay(hurtShadeFrames, new Color(1f, 1f, 1f, hurtShadeAlpha), 59);
        SpawnScreenOverlay(hurtVignetteFrames, Color.white, 60);
    }

    private void SpawnScreenOverlay(Sprite[] frames, Color color, int sortingOrder)
    {
        Camera cam = Camera.main;
        if (cam == null || frames == null || frames.Length == 0) return;

        // 카메라 흔들림에도 가장자리가 드러나지 않도록 여유를 둔다
        float height = cam.orthographicSize * 2.4f;
        Vector2 size = frames[0].bounds.size;
        Vector2 scale = new Vector2(height * cam.aspect / size.x, height / size.y);

        Vector3 pos = cam.transform.position;
        pos.z = 0f;
        OneShotVfx overlay = OneShotVfx.Spawn(frames, pos, 0f, scale, scale, hurtDarkenDuration, color, sortingOrder);
        overlay.transform.SetParent(cam.transform, true);
    }

    private IEnumerator HitStopRoutine()
    {
        // 섬광과 어두운 화면 앞에 피격 포즈가 보이도록 잠시 앞으로 올린다
        int order = spriteRenderer != null ? spriteRenderer.sortingOrder : 0;
        if (spriteRenderer != null) spriteRenderer.sortingOrder = 63;

        Time.timeScale = 0f;
        yield return new WaitForSecondsRealtime(hitStopDuration);
        Time.timeScale = 1f;

        yield return new WaitForSeconds(hurtDarkenDuration);
        if (spriteRenderer != null) spriteRenderer.sortingOrder = order;
    }

    private void OnDisable() => Time.timeScale = 1f;

    public IEnumerator InvulnerabilityRoutine()
    {
        isInvulnerable = true;
        float timer = 0f;
        bool dimmed = true; // 첫 프레임은 피격 포즈가 또렷하게 보이도록 원래 색으로 시작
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
