using System;
using UnityEngine;

public class PlayerSkill : MonoBehaviour
{
    [Header("소울 UI 참조")]
    [SerializeField] private SoulUI soulUI;

    [Header("소울 시스템")]
    [SerializeField] private int maxSoul = 12;
    [SerializeField] private int currentSoul = 12;
    [SerializeField] private int skillSoulCost = 4;
    [SerializeField] private bool InfiniteSoulStack = false;

    private static int savedSoul = -1;

    [Header("스킬 해금 여부")]
    [SerializeField] private bool UnlockSpinSlash;
    [SerializeField] private bool UnlockDashAttack;
    [SerializeField] private bool UnlockChargeAttack;
    [SerializeField] private bool UnlockFocus;
    [SerializeField] private bool UnlockFireSpirits;
    [SerializeField] private bool UnlockFallAttack;
    [SerializeField] private bool UnlockExplodeAttack;
    [SerializeField] private bool UnlockDash;
    [SerializeField] private bool UnlockWallJump;
    [SerializeField] private bool UnlockDoubleJump;
    [SerializeField] private bool UnlockCrystalDash = false;

    [Header("컴포넌트 및 트랜스폼")]
    [SerializeField] private PlayerMovement movement;
    [SerializeField] private Rigidbody2D rb;
    [SerializeField] private SpriteRenderer sr;

    [SerializeField] private float JumpPower;

    private bool WithUpArrow;
    private bool WithDownArrow;

    [SerializeField] private float ChargeThreshould = 0.5f;
    [SerializeField] private bool isChargingX;
    private float ChargeTimer = 0f;
    private bool isNailArtReady = false;
    private float lastDashTime = -10f;
    private float cycloneAirTimer = 0f;

    [SerializeField] private GameObject SpinSlashPrefab;
    [Header("대못 기술 (Nail Arts) 이펙트 스프라이트")]
    [SerializeField] private Sprite[] nailArtSlashFrames;
    [SerializeField] private Sprite dashSlashSprite;
    [SerializeField] private Sprite chargeReadySprite;
    private SpriteRenderer chargeAuraRenderer;

    [Header("대시 설정")]
    [SerializeField] private float DashSpeed = 10.0f;
    [SerializeField] private KeyCode DashKey = KeyCode.C;
    public bool isDash = false;
    [SerializeField] private float DashCoolDown = 1f;
    [SerializeField] private bool CanDash;
    private float DashTimer = 0f;

    [Header("스펠 / 특수기 설정")]
    [SerializeField] private GameObject FireSpiritPrefab;
    [SerializeField] private KeyCode SoulKey = KeyCode.A;
    [SerializeField] private float FireCoolDown = 0.5f;
    private float FireTimer;
    private bool canFire = true;
    public bool isFired = false;

    public bool isFallAttacking = false;
    [SerializeField] private GameObject FallAttackPrefab;
    [SerializeField] private float fallSpeed;
    [SerializeField] private float fallAttackHight;
    [SerializeField] private float fallPrepareTime = 0.2f; // 공중에 멈춰 기를 모으는 시간
    [SerializeField] private float fallLandTime = 0.28f;   // 착지 후 경직
    [SerializeField] private Transform FootPoint;
    [SerializeField] private LayerMask groundMask;

    [Header("포커스 (체력 회복) 설정")]
    [SerializeField] private float SoulchargeTime = 1.5f;
    private float SoulChargeTimer = 0f;
    public bool isChargingSoul = false;
    private bool fireOnRelease = false; // 짧게 누른 경우에만 키를 뗄 때 발사

    [SerializeField] private GameObject SouleExplosionPrefab;
    private float SoulExplosionTimer = -10f;
    [SerializeField] private float SoulExplosionCoolDown = 1f;

    [Header("크리스탈 대시")]
    [SerializeField] private float CryDashChargeTime = 2f;
    private float CryDashChargeTimer = 0f;
    [SerializeField] private float CryDashSpeed = 15f;
    public bool isCryDashing = false;
    public bool isChargingCryDash = false;
    private float CrydashDir;

    [Header("사운드")]
    [SerializeField] private AudioSource skillAudioSource;
    [SerializeField] private AudioClip dashSound;
    [SerializeField] private AudioClip fireSpiritSound;

    public event Action<int, int> OnSoulChanged;
    public event Action OnFocusHealCompleted;
    public event Action<float> OnDashStarted;
    public event Action OnFireSpiritCast;
    public event Action OnSoulExplosionCast;
    public event Action<NailArtSlash.ArtType> OnNailArtTriggered;
    public event Action<float> OnCrystalDashStarted;
    public event Action<Vector3, float> OnCrystalDashImpact;

    private float soulExplosionHoverTimer = 0f;
    private float cryDashJumpLockTimer = 0f;
    public bool isSoulExploding => soulExplosionHoverTimer > 0f;
    public bool IsCryDashJumpLocked => cryDashJumpLockTimer > 0f;

    public enum FallAttackPhase { None, Prepare, Plunge, Land }
    public FallAttackPhase CurrentFallAttackPhase { get; private set; }
    public event Action<FallAttackPhase> OnFallAttackPhaseChanged;
    private float fallPhaseTimer;

    private PlayerHealth playerHealth;

    private void Awake()
    {
        if (movement == null) movement = GetComponent<PlayerMovement>();
        if (rb == null) rb = GetComponent<Rigidbody2D>();
        if (sr == null) sr = GetComponent<SpriteRenderer>();
        playerHealth = GetComponent<PlayerHealth>();

        if (savedSoul == -1)
        {
            currentSoul = maxSoul;
            savedSoul = currentSoul;
        }
        else
        {
            currentSoul = Mathf.Clamp(savedSoul, 0, maxSoul);
        }
    }

    private void Start()
    {
        UpdateSoulUI();
    }

    public int GetCurrentSoul() => currentSoul;
    public int GetMaxSoul() => maxSoul;
    public int GetSkillSoulCost() => skillSoulCost;
    public float GetFocusChargeProgress() => isChargingSoul && SoulchargeTime > 0f ? Mathf.Clamp01(SoulChargeTimer / SoulchargeTime) : 0f;
    public float GetCrystalDashChargeProgress() => isChargingCryDash && CryDashChargeTime > 0f ? Mathf.Clamp01(CryDashChargeTimer / CryDashChargeTime) : 0f;

    public void CancelChannelingOnHit()
    {
        isChargingSoul = false;
        SoulChargeTimer = 0f;
        isChargingCryDash = false;
        CryDashChargeTimer = 0f;
        isChargingX = false;
        ChargeTimer = 0f;
        isNailArtReady = false;
        UpdateChargeAura(false);

        if (isCryDashing)
        {
            isCryDashing = false;
            if (rb != null) rb.gravityScale = 1f;
        }
        if (soulExplosionHoverTimer > 0f)
        {
            soulExplosionHoverTimer = 0f;
            if (rb != null) rb.gravityScale = 1f;
        }
        cryDashJumpLockTimer = 0f;
    }

    private void Update()
    {
        if (playerHealth != null && !playerHealth.GetisAlive()) return;

        float groundDistance = 100f;
        if (FootPoint != null)
        {
            RaycastHit2D hit = Physics2D.Raycast(FootPoint.position, Vector2.down, 100f, groundMask);
            if (hit.collider != null) groundDistance = hit.distance;
        }

        if (!isFallAttacking) UpdateFocusAndFireInput();

        DashTimer += Time.deltaTime;
        FireTimer += Time.deltaTime;
        if (cryDashJumpLockTimer > 0f) cryDashJumpLockTimer -= Time.deltaTime;

        if (DashTimer > DashCoolDown) CanDash = true;
        if (FireTimer > FireCoolDown) canFire = true;

        if (isFallAttacking) return;

        if (Input.GetKeyDown(DashKey) && CanDash && !isChargingSoul && !isChargingCryDash)
        {
            Dash();
        }

        if (Input.GetKey(KeyCode.DownArrow) && Input.GetKeyDown(SoulKey) && !isDash && !isCryDashing && !isChargingCryDash &&
            movement != null && !movement.GetIsGrounded() && groundDistance > fallAttackHight)
        {
            FallAttack();
        }

        if (Input.GetKey(KeyCode.UpArrow) && Input.GetKeyDown(SoulKey) &&
            Time.time - SoulExplosionTimer > SoulExplosionCoolDown)
        {
            SoulExplosion();
            SoulExplosionTimer = Time.time;
        }

        UpdateCrystalDashInput();
        UpdateNailArtChargeInput();
    }

    private void UpdateNailArtChargeInput()
    {
        bool anyNailArtUnlocked = UnlockChargeAttack || UnlockSpinSlash || UnlockDashAttack;
        if (!anyNailArtUnlocked || isChargingSoul || isChargingCryDash || isCryDashing || isFallAttacking)
        {
            if (isChargingX)
            {
                isChargingX = false;
                ChargeTimer = 0f;
                isNailArtReady = false;
                UpdateChargeAura(false);
            }
            return;
        }

        if (Input.GetKey(KeyCode.X))
        {
            isChargingX = true;
            ChargeTimer += Time.deltaTime;
            if (ChargeTimer >= ChargeThreshould)
            {
                isNailArtReady = true;
            }
            UpdateChargeAura(isNailArtReady);
        }
        else if (Input.GetKeyUp(KeyCode.X))
        {
            if (isNailArtReady)
            {
                ReleaseNailArt();
            }

            isChargingX = false;
            ChargeTimer = 0f;
            isNailArtReady = false;
            UpdateChargeAura(false);
        }
    }

    private void UpdateChargeAura(bool visible)
    {
        if (!visible)
        {
            if (chargeAuraRenderer != null) chargeAuraRenderer.enabled = false;
            return;
        }

        if (chargeAuraRenderer == null && chargeReadySprite != null)
        {
            GameObject auraObj = new GameObject("NailArtChargeAura");
            auraObj.transform.SetParent(transform, false);
            auraObj.transform.localPosition = Vector3.zero;
            chargeAuraRenderer = auraObj.AddComponent<SpriteRenderer>();
            chargeAuraRenderer.sprite = chargeReadySprite;
            if (sr != null)
            {
                chargeAuraRenderer.sortingLayerID = sr.sortingLayerID;
                chargeAuraRenderer.sortingOrder = sr.sortingOrder - 1;
            }
        }

        if (chargeAuraRenderer != null)
        {
            chargeAuraRenderer.enabled = true;
            float pulse = 0.72f + 0.14f * Mathf.Sin(Time.time * 16f);
            chargeAuraRenderer.transform.localScale = Vector3.one * pulse;
            chargeAuraRenderer.color = new Color(0.95f, 0.98f, 1f, 0.55f);
        }
    }

    private void ReleaseNailArt()
    {
        float dir = (sr != null && sr.flipX) ? 1f : -1f;
        bool recentDash = isDash || (Time.time - lastDashTime) <= 0.28f;

        if (UnlockDashAttack && recentDash)
        {
            ExecuteDashSlash(dir);
        }
        else if (UnlockSpinSlash && (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.DownArrow)))
        {
            ExecuteSpinSlash(dir);
        }
        else if (UnlockChargeAttack)
        {
            ExecuteGreatSlash(dir);
        }
    }

    private void ExecuteGreatSlash(float dir)
    {
        GameObject obj = new GameObject("GreatSlashVFX");
        NailArtSlash art = obj.AddComponent<NailArtSlash>();
        art.Initialize(
            NailArtSlash.ArtType.GreatSlash,
            transform,
            new Vector3(dir * 1.45f, 0f, 0f),
            dir,
            nailArtSlashFrames,
            15,
            0.24f,
            new Vector2(3.6f, 2.2f),
            new Vector3(0.88f, 0.82f, 1f),
            this);

        if (Camera.main != null && Camera.main.TryGetComponent<CameraFollow2D>(out CameraFollow2D cam))
        {
            cam.TriggerShake(0.14f, 0.16f);
        }

        OnNailArtTriggered?.Invoke(NailArtSlash.ArtType.GreatSlash);
    }

    private void ExecuteSpinSlash(float dir)
    {
        cycloneAirTimer = 0.55f;

        if (SpinSlashPrefab != null)
        {
            GameObject prefabObj = Instantiate(SpinSlashPrefab, transform.position, Quaternion.identity);
            Destroy(prefabObj, 0.55f);
        }

        GameObject obj = new GameObject("CycloneSlashVFX");
        NailArtSlash art = obj.AddComponent<NailArtSlash>();
        art.Initialize(
            NailArtSlash.ArtType.CycloneSlash,
            transform,
            Vector3.zero,
            dir,
            nailArtSlashFrames,
            6,
            0.55f,
            new Vector2(3.8f, 1.8f),
            new Vector3(0.75f, 0.58f, 1f),
            this);

        OnNailArtTriggered?.Invoke(NailArtSlash.ArtType.CycloneSlash);
    }

    private void ExecuteDashSlash(float dir)
    {
        if (rb != null)
        {
            rb.linearVelocity = new Vector2(dir * DashSpeed * 0.75f, 0f);
        }

        Sprite[] dashFrames = dashSlashSprite != null ? new[] { dashSlashSprite } : nailArtSlashFrames;
        GameObject obj = new GameObject("DashSlashVFX");
        NailArtSlash art = obj.AddComponent<NailArtSlash>();
        art.Initialize(
            NailArtSlash.ArtType.DashSlash,
            transform,
            new Vector3(dir * 2.15f, -0.05f, 0f),
            dir,
            dashFrames,
            15,
            0.22f,
            new Vector2(4.6f, 1.35f),
            new Vector3(0.75f, 0.72f, 1f),
            this);

        if (Camera.main != null && Camera.main.TryGetComponent<CameraFollow2D>(out CameraFollow2D cam))
        {
            cam.TriggerShake(0.14f, 0.16f);
        }

        OnNailArtTriggered?.Invoke(NailArtSlash.ArtType.DashSlash);
    }

    private void UpdateCrystalDashInput()
    {
        if (Input.GetKey(KeyCode.S) && !isCryDashing && UnlockCrystalDash)
        {
            if (movement != null && !movement.GetIsGrounded() && !movement.GetIsWallslide())
            {
                if (isChargingCryDash)
                {
                    isChargingCryDash = false;
                    CryDashChargeTimer = 0f;
                    if (rb != null) rb.gravityScale = 1f;
                }
                return;
            }

            isChargingCryDash = true;
            CryDashChargeTimer += Time.deltaTime;

            if (CryDashChargeTimer > 0.2f && rb != null)
            {
                rb.linearVelocity = Vector2.zero;
                rb.gravityScale = 0f;
            }
        }

        if (Input.GetKeyUp(KeyCode.S))
        {
            if (isChargingCryDash && CryDashChargeTimer >= CryDashChargeTime)
            {
                CrystalDash();
            }
            else if (isChargingCryDash && rb != null)
            {
                rb.gravityScale = 1f;
            }

            isChargingCryDash = false;
            CryDashChargeTimer = 0f;
        }

        if (isCryDashing)
        {
            // 할로우 나이트 규칙: 점프(Z) 키로 크리스탈 대시 중도 취소 가능 (같은 프레임 공중 점프 동시 발동 방지)
            if (Input.GetKeyDown(KeyCode.Z))
            {
                isCryDashing = false;
                cryDashJumpLockTimer = 0.14f;
                if (movement != null) movement.ConsumeJumpBuffer();
                if (rb != null)
                {
                    rb.gravityScale = 1f;
                    rb.linearVelocity = new Vector2(CrydashDir * 4f, 0f);
                }
                return;
            }

            RaycastHit2D wallHit = Physics2D.Raycast(transform.position, new Vector2(CrydashDir, 0f), 0.58f, groundMask);
            if (wallHit.collider != null)
            {
                TriggerCrystalDashWallImpact(wallHit.point);
            }
        }
    }

    private void TriggerCrystalDashWallImpact(Vector3 hitPoint)
    {
        if (!isCryDashing) return;

        isCryDashing = false;
        if (rb != null)
        {
            rb.gravityScale = 1f;
            rb.linearVelocity = new Vector2(-CrydashDir * 2.4f, 1.6f);
        }
        OnCrystalDashImpact?.Invoke(hitPoint, CrydashDir);
    }

    private void FixedUpdate()
    {
        if (rb == null) return;

        if (isDash)
        {
            const float damping = 0.82f;
            Vector2 newVel = rb.linearVelocity;
            newVel.x *= damping;
            newVel.y = 0f;
            rb.linearVelocity = newVel;

            if (Mathf.Abs(rb.linearVelocity.x) < 2f) isDash = false;
        }

        if (isFired)
        {
            const float damping = 0.82f;
            Vector2 newVel = rb.linearVelocity;
            newVel.x *= damping;
            newVel.y = 0f;
            rb.linearVelocity = newVel;

            if (Mathf.Abs(rb.linearVelocity.x) < 1f) isFired = false;
        }

        UpdateFallAttack();

        if (isCryDashing)
        {
            rb.linearVelocity = new Vector2(CrydashDir * CryDashSpeed, 0f);
        }

        if (soulExplosionHoverTimer > 0f)
        {
            soulExplosionHoverTimer -= Time.fixedDeltaTime;
            rb.gravityScale = 0f;
            rb.linearVelocity = Vector2.zero;
            if (soulExplosionHoverTimer <= 0f)
            {
                rb.gravityScale = 1f;
            }
        }

        if (cycloneAirTimer > 0f)
        {
            cycloneAirTimer -= Time.fixedDeltaTime;
            if (rb.linearVelocity.y < -1.5f)
            {
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, -1.5f);
            }
        }
    }

    #region 소울 수급 및 스킬 소모 체크

    public void AddSoul(int amount = 1)
    {
        if (amount <= 0) return;

        currentSoul = Mathf.Min(currentSoul + amount, maxSoul);
        savedSoul = currentSoul;
        UpdateSoulUI();
    }

    private bool HasEnoughSoul(int cost)
    {
        if (InfiniteSoulStack) return true;
        return currentSoul >= cost;
    }

    private void ConsumeSoul(int cost)
    {
        if (!InfiniteSoulStack)
        {
            currentSoul = Mathf.Max(0, currentSoul - cost);
            savedSoul = currentSoul;
            UpdateSoulUI();
        }
    }

    public void UpdateSoulUI()
    {
        if (soulUI == null) soulUI = FindAnyObjectByType<SoulUI>();
        if (soulUI != null) soulUI.UpdateSoulUI(currentSoul);
        OnSoulChanged?.Invoke(currentSoul, maxSoul);
    }

    #endregion

    private void UpdateFocusAndFireInput()
    {
        if (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.DownArrow))
        {
            fireOnRelease = false;
            if (isChargingSoul)
            {
                isChargingSoul = false;
                SoulChargeTimer = 0f;
            }
            return;
        }

        if (Input.GetKeyDown(SoulKey))
        {
            SoulChargeTimer = 0f;
            fireOnRelease = true;
        }

        if (Input.GetKey(SoulKey) && movement != null && movement.GetIsGrounded() && UnlockFocus)
        {
            if (!HasEnoughSoul(skillSoulCost))
            {
                isChargingSoul = false;
                return;
            }

            isChargingSoul = true;
            SoulChargeTimer += Time.deltaTime;
            if (SoulChargeTimer >= 0.2f) fireOnRelease = false;
            if (rb != null) rb.linearVelocity = Vector2.zero;

            if (SoulChargeTimer >= SoulchargeTime)
            {
                FocusHeal();
            }
        }
        else if (isChargingSoul)
        {
            isChargingSoul = false;
            SoulChargeTimer = 0f;
        }

        if (Input.GetKeyUp(SoulKey))
        {
            if (fireOnRelease && canFire && HasEnoughSoul(skillSoulCost))
            {
                FireSpirit();
            }

            fireOnRelease = false;
            isChargingSoul = false;
            SoulChargeTimer = 0f;
        }
    }

    private void FocusHeal()
    {
        ConsumeSoul(skillSoulCost);

        if (playerHealth == null) playerHealth = GetComponent<PlayerHealth>();
        if (playerHealth != null) playerHealth.Heal(1);

        SoulChargeTimer = 0f;
        isChargingSoul = false;
        OnFocusHealCompleted?.Invoke();
    }

    private void Dash()
    {
        if (!UnlockDash || rb == null || sr == null) return;

        DashTimer = 0f;
        lastDashTime = Time.time;
        CanDash = false;
        isDash = true;

        float dir = sr.flipX ? 1f : -1f;
        rb.linearVelocity = new Vector2(dir * DashSpeed, 0f);
        OnDashStarted?.Invoke(dir);

        if (skillAudioSource != null && dashSound != null)
        {
            skillAudioSource.PlayOneShot(dashSound);
        }
    }

    private void FireSpirit()
    {
        if (!UnlockFireSpirits || !HasEnoughSoul(skillSoulCost) || rb == null || sr == null) return;

        FireTimer = 0f;
        canFire = false;
        if (movement != null && !movement.GetIsGrounded()) isFired = true;

        float dir = sr.flipX ? 1f : -1f;
        Vector2 spawnPos = new Vector2(rb.transform.position.x + dir * 1f, rb.transform.position.y);

        if (FireSpiritPrefab != null)
        {
            Instantiate(FireSpiritPrefab, spawnPos, Quaternion.identity);
        }

        if (isFired) rb.linearVelocity = new Vector2(-dir * 8f, 0f);

        ConsumeSoul(skillSoulCost);
        OnFireSpiritCast?.Invoke();

        if (skillAudioSource != null && fireSpiritSound != null)
        {
            skillAudioSource.PlayOneShot(fireSpiritSound);
        }
    }

    private void FallAttack()
    {
        if (!UnlockFallAttack || !HasEnoughSoul(skillSoulCost) || rb == null) return;

        isFallAttacking = true;
        isFired = false;
        rb.linearVelocity = Vector2.zero;
        rb.gravityScale = 0f;
        SetFallAttackPhase(FallAttackPhase.Prepare);

        ConsumeSoul(skillSoulCost);
    }

    private void SetFallAttackPhase(FallAttackPhase phase)
    {
        fallPhaseTimer = 0f;
        CurrentFallAttackPhase = phase;
        OnFallAttackPhaseChanged?.Invoke(phase);
    }

    private void UpdateFallAttack()
    {
        if (!isFallAttacking) return;

        fallPhaseTimer += Time.fixedDeltaTime;

        switch (CurrentFallAttackPhase)
        {
            case FallAttackPhase.Prepare:
                rb.linearVelocity = Vector2.zero;
                if (fallPhaseTimer >= fallPrepareTime)
                {
                    rb.linearVelocity = Vector2.down * fallSpeed;
                    SetFallAttackPhase(FallAttackPhase.Plunge);
                }
                break;

            case FallAttackPhase.Plunge:
                // 지면뿐 아니라 적의 몸통 위에 막혀 멈춘 경우에도 착지로 처리한다
                bool blocked = fallPhaseTimer > 0.05f && rb.linearVelocity.y > -fallSpeed * 0.5f;
                if (blocked || (movement != null && movement.GetIsGrounded()))
                {
                    LandFallAttack();
                }
                else
                {
                    rb.linearVelocity = Vector2.down * fallSpeed;
                }
                break;

            case FallAttackPhase.Land:
                rb.linearVelocity = new Vector2(0f, Mathf.Min(rb.linearVelocity.y, 0f));
                if (fallPhaseTimer >= fallLandTime) CancelFallAttack();
                break;
        }
    }

    private void LandFallAttack()
    {
        rb.gravityScale = 1f;
        rb.linearVelocity = Vector2.zero;
        if (movement != null) movement.isKnockbacked = false;

        if (FallAttackPrefab != null)
        {
            Instantiate(FallAttackPrefab, GetGroundPoint() + Vector3.up * 0.6f, Quaternion.identity);
        }

        SetFallAttackPhase(FallAttackPhase.Land);
    }

    public void CancelFallAttack()
    {
        if (!isFallAttacking) return;

        isFallAttacking = false;
        if (rb != null) rb.gravityScale = 1f;
        SetFallAttackPhase(FallAttackPhase.None);
    }

    /// <summary>발밑 지면 위치. 가까운 지면이 없으면(적 위에 착지) 발 위치를 돌려준다.</summary>
    public Vector3 GetGroundPoint()
    {
        Vector3 foot = FootPoint != null ? FootPoint.position : transform.position;
        RaycastHit2D hit = Physics2D.Raycast(foot + Vector3.up * 0.3f, Vector2.down, 1.5f, groundMask);
        return hit.collider != null ? new Vector3(foot.x, hit.point.y, 0f) : foot;
    }

    private void SoulExplosion()
    {
        if (!UnlockExplodeAttack || !HasEnoughSoul(skillSoulCost) || rb == null) return;

        rb.linearVelocity = Vector2.zero;
        rb.gravityScale = 0f;
        soulExplosionHoverTimer = 0.36f;

        if (SouleExplosionPrefab != null)
        {
            Vector2 spawnPos = new Vector2(transform.position.x, transform.position.y + 1.15f);
            Instantiate(SouleExplosionPrefab, spawnPos, Quaternion.identity);
        }

        ConsumeSoul(skillSoulCost);
        OnSoulExplosionCast?.Invoke();
    }

    private void CrystalDash()
    {
        if (rb != null) rb.gravityScale = 0f;
        isChargingCryDash = false;
        isCryDashing = true;
        CryDashChargeTimer = 0f;

        CrydashDir = (sr != null && sr.flipX) ? 1f : -1f;

        if (movement != null && movement.GetIsWallslide())
        {
            CrydashDir *= -1f;
            if (sr != null) sr.flipX = !sr.flipX;
        }

        OnCrystalDashStarted?.Invoke(CrydashDir);
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (isCryDashing && ((1 << collision.gameObject.layer) & groundMask) != 0)
        {
            Vector3 hitPoint = collision.contactCount > 0 ? (Vector3)collision.GetContact(0).point : transform.position + new Vector3(CrydashDir * 0.45f, 0f, 0f);
            TriggerCrystalDashWallImpact(hitPoint);
        }
    }
}
