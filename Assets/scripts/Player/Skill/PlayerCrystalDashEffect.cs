using UnityEngine;

/// <summary>
/// 크리스탈 대시(S키 홀드 후 발사)의 충전 오라/결정 수렴, 발사 추진 제트/속도선/잔상,
/// 벽 충돌 시 크리스탈 파편 폭발 및 카메라 셰이크를 연출하는 컴포넌트.
/// </summary>
public class PlayerCrystalDashEffect : MonoBehaviour
{
    [Header("참조")]
    [SerializeField] private PlayerSkill skill;
    [SerializeField] private SpriteRenderer playerRenderer;

    [Header("스프라이트 (Soul Spells 아틀라스 재활용 + 크리스탈 틴트)")]
    [SerializeField] private Sprite[] ringSprite;
    [SerializeField] private Sprite[] glowSprite;
    [SerializeField] private Sprite[] shroudSprites;
    [SerializeField] private Sprite[] streakSprites;
    [SerializeField] private Sprite[] sparkSprites;

    [Header("크리스탈 색상 팔레트")]
    [SerializeField] private Color crystalPink = new Color(1f, 0.42f, 0.85f, 1f);
    [SerializeField] private Color crystalCore = new Color(1f, 0.88f, 0.98f, 1f);
    [SerializeField] private Color crystalDeep = new Color(0.85f, 0.22f, 0.72f, 0.9f);

    private SpriteRenderer chargeAura;
    private SpriteRenderer dashJet;
    private CameraFollow2D cameraFollow;

    private bool wasCharging;
    private bool readyFlashPlayed;
    private float chargeParticleTimer;
    private float dashTime;
    private float streakTimer;
    private float afterimageTimer;
    private float currentDir = 1f;

    private void Awake()
    {
        if (skill == null) skill = GetComponent<PlayerSkill>();
        if (playerRenderer == null) playerRenderer = GetComponent<SpriteRenderer>();

        chargeAura = CreateLayer("CrystalChargeAura", -1);
        dashJet = CreateLayer("CrystalDashJet", 1);
    }

    private void Start()
    {
        if (Camera.main != null) cameraFollow = Camera.main.GetComponent<CameraFollow2D>();
    }

    private void OnEnable()
    {
        if (skill == null) skill = GetComponent<PlayerSkill>();
        if (skill != null)
        {
            skill.OnCrystalDashStarted += HandleDashStarted;
            skill.OnCrystalDashImpact += HandleWallImpact;
        }
    }

    private void OnDisable()
    {
        if (skill != null)
        {
            skill.OnCrystalDashStarted -= HandleDashStarted;
            skill.OnCrystalDashImpact -= HandleWallImpact;
        }
        if (chargeAura != null) chargeAura.enabled = false;
        if (dashJet != null) dashJet.enabled = false;
    }

    private SpriteRenderer CreateLayer(string layerName, int orderOffset)
    {
        GameObject obj = new GameObject(layerName);
        obj.transform.SetParent(transform, false);
        SpriteRenderer layer = obj.AddComponent<SpriteRenderer>();
        if (playerRenderer != null)
        {
            layer.sortingLayerID = playerRenderer.sortingLayerID;
            layer.sortingOrder = playerRenderer.sortingOrder + orderOffset;
        }
        layer.enabled = false;
        return layer;
    }

    private int FrontOrder => playerRenderer != null ? playerRenderer.sortingOrder + 3 : 5;

    private void HandleDashStarted(float dir)
    {
        currentDir = dir >= 0f ? 1f : -1f;
        dashTime = 0f;
        streakTimer = 0f;
        afterimageTimer = 0f;
        readyFlashPlayed = false;
        wasCharging = false;

        if (chargeAura != null) chargeAura.enabled = false;

        Vector3 pos = transform.position;
        // 발사 순간 수직 충격 고리 + 크리스탈 섬광 + 후방 파편
        if (ringSprite != null && ringSprite.Length > 0)
        {
            OneShotVfx.Spawn(ringSprite, pos, 0f, new Vector2(0.35f, 0.9f), new Vector2(0.75f, 2.3f), 0.24f, crystalCore, FrontOrder);
        }
        if (sparkSprites != null && sparkSprites.Length > 0)
        {
            OneShotVfx.Spawn(sparkSprites, pos - new Vector3(currentDir * 0.35f, 0f, 0f), 0f, Vector2.one * 0.65f, Vector2.one * 1.65f, 0.22f, crystalPink, FrontOrder);
        }
        SpawnCrystalShards(pos, -currentDir, 8, 2.5f, 6.5f);

        cameraFollow?.TriggerShake(0.16f, 0.18f);
    }

    private void HandleWallImpact(Vector3 hitPoint, float dir)
    {
        if (dashJet != null) dashJet.enabled = false;

        float bounceDir = dir >= 0f ? -1f : 1f;
        // 벽 충돌 중심 섬광 + 세로 충격 고리 + 크리스탈 파편 비산
        if (sparkSprites != null && sparkSprites.Length > 0)
        {
            OneShotVfx.Spawn(sparkSprites, hitPoint, Random.Range(-20f, 20f), Vector2.one * 0.8f, Vector2.one * 2.1f, 0.28f, crystalCore, FrontOrder);
        }
        if (ringSprite != null && ringSprite.Length > 0)
        {
            OneShotVfx.Spawn(ringSprite, hitPoint, 0f, new Vector2(0.35f, 0.7f), new Vector2(1.1f, 2.8f), 0.3f, crystalPink, FrontOrder);
        }
        if (glowSprite != null && glowSprite.Length > 0)
        {
            OneShotVfx.Spawn(glowSprite, hitPoint, 0f, Vector2.one * 1.4f, Vector2.one * 3.8f, 0.26f, new Color(crystalPink.r, crystalPink.g, crystalPink.b, 0.65f), FrontOrder - 1);
        }

        SpawnCrystalShards(hitPoint, bounceDir, 14, 3.0f, 9.0f);
        cameraFollow?.TriggerShake(0.24f, 0.28f);
    }

    private void LateUpdate()
    {
        if (skill == null) return;

        UpdateChargingVfx();
        UpdateDashingVfx();
    }

    private void UpdateChargingVfx()
    {
        bool charging = skill.isChargingCryDash;
        if (!charging)
        {
            if (chargeAura != null) chargeAura.enabled = false;
            wasCharging = false;
            readyFlashPlayed = false;
            return;
        }

        float progress = skill.GetCrystalDashChargeProgress();
        float dt = Time.deltaTime;

        if (!wasCharging)
        {
            wasCharging = true;
            readyFlashPlayed = false;
            chargeParticleTimer = 0f;
            if (ringSprite != null && ringSprite.Length > 0)
            {
                OneShotVfx.Spawn(ringSprite, transform.position, 0f, Vector2.one * 1.4f, Vector2.one * 0.35f, 0.25f, crystalPink, FrontOrder);
            }
        }

        if (chargeAura != null && glowSprite != null && glowSprite.Length > 0)
        {
            chargeAura.enabled = true;
            chargeAura.sprite = glowSprite[0];
            float pulse = Mathf.Lerp(0.8f, 2.2f, progress) * (1f + 0.14f * Mathf.Sin(Time.time * (18f + progress * 24f)));
            chargeAura.transform.localScale = Vector3.one * pulse;
            chargeAura.color = Color.Lerp(new Color(crystalDeep.r, crystalDeep.g, crystalDeep.b, 0.25f), new Color(crystalCore.r, crystalCore.g, crystalCore.b, 0.72f), progress);
        }

        // 기를 모으는 동안 사방에서 크리스탈 결정 조각이 몸으로 빨려 들어옴
        chargeParticleTimer += dt;
        float interval = Mathf.Lerp(0.09f, 0.03f, progress);
        if (chargeParticleTimer >= interval && glowSprite != null && glowSprite.Length > 0)
        {
            chargeParticleTimer = 0f;
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float dist = Random.Range(1.2f, 2.1f);
            Vector3 spawnOffset = new Vector3(Mathf.Cos(angle) * dist, Mathf.Sin(angle) * dist, 0f);
            Vector2 pullVel = new Vector2(-spawnOffset.x, -spawnOffset.y) * Random.Range(3.2f, 4.8f);
            OneShotVfx.Spawn(
                glowSprite,
                transform.position + spawnOffset,
                angle * Mathf.Rad2Deg,
                new Vector2(0.32f, 0.12f),
                Vector2.zero,
                0.28f,
                Color.Lerp(crystalPink, crystalCore, progress),
                FrontOrder,
                pullVel);
        }

        // 완충 순간 1회 강한 크리스탈 섬광
        if (progress >= 1f && !readyFlashPlayed)
        {
            readyFlashPlayed = true;
            if (ringSprite != null && ringSprite.Length > 0)
            {
                OneShotVfx.Spawn(ringSprite, transform.position, 0f, Vector2.one * 0.45f, Vector2.one * 2.1f, 0.22f, crystalCore, FrontOrder);
            }
            if (sparkSprites != null && sparkSprites.Length > 0)
            {
                OneShotVfx.Spawn(sparkSprites, transform.position, 0f, Vector2.one * 0.6f, Vector2.one * 1.4f, 0.2f, crystalPink, FrontOrder);
            }
            cameraFollow?.TriggerShake(0.08f, 0.08f);
        }
    }

    private void UpdateDashingVfx()
    {
        bool dashing = skill.isCryDashing;
        if (!dashing)
        {
            if (dashJet != null) dashJet.enabled = false;
            return;
        }

        float dt = Time.deltaTime;
        dashTime += dt;

        if (dashJet != null && shroudSprites != null && shroudSprites.Length > 0)
        {
            dashJet.enabled = true;
            dashJet.sprite = shroudSprites[(int)(dashTime * 24f) % shroudSprites.Length];
            // shroudSprites 원본은 오른쪽이 앞쪽이므로 진행 방향에 맞춰 스케일 반전
            float stretch = 1.05f + 0.12f * Mathf.Sin(dashTime * 42f);
            dashJet.transform.localScale = new Vector3(currentDir * 1.15f * stretch, 0.85f, 1f);
            dashJet.transform.localPosition = new Vector3(-currentDir * 0.45f, 0f, 0f);
            dashJet.color = new Color(crystalPink.r, crystalPink.g, crystalPink.b, 0.85f);
        }

        streakTimer += dt;
        if (streakTimer >= 0.028f)
        {
            streakTimer = 0f;
            Sprite[] s = (streakSprites != null && streakSprites.Length > 0)
                ? new[] { streakSprites[Random.Range(0, streakSprites.Length)] }
                : glowSprite;

            if (s != null && s.Length > 0)
            {
                Vector3 pos = transform.position + new Vector3(-currentDir * Random.Range(0.2f, 1.0f), Random.Range(-0.55f, 0.55f), 0f);
                Vector2 vel = new Vector2(-currentDir * Random.Range(3f, 6f), Random.Range(-0.4f, 0.4f));
                OneShotVfx.Spawn(
                    s,
                    pos,
                    90f,
                    new Vector2(0.28f, 0.9f),
                    new Vector2(0.12f, 1.55f),
                    0.2f,
                    Color.Lerp(crystalPink, crystalCore, Random.value),
                    playerRenderer != null ? playerRenderer.sortingOrder - 1 : 2,
                    vel);
            }
        }

        afterimageTimer += dt;
        if (afterimageTimer >= 0.032f && playerRenderer != null && playerRenderer.sprite != null)
        {
            afterimageTimer = 0f;
            Vector2 scale = transform.lossyScale;
            OneShotVfx ghost = OneShotVfx.Spawn(
                new[] { playerRenderer.sprite },
                transform.position,
                0f,
                scale,
                scale * 0.94f,
                0.18f,
                new Color(1f, 0.52f, 0.9f, 0.52f),
                playerRenderer.sortingOrder - 2);
            ghost.GetComponent<SpriteRenderer>().flipX = playerRenderer.flipX;
        }
    }

    private void SpawnCrystalShards(Vector3 origin, float horizontalBias, int count, float minSpeed, float maxSpeed)
    {
        if (glowSprite == null || glowSprite.Length == 0) return;

        for (int i = 0; i < count; i++)
        {
            float vx = horizontalBias * Random.Range(minSpeed * 0.6f, maxSpeed) + Random.Range(-2f, 2f);
            float vy = Random.Range(-maxSpeed * 0.65f, maxSpeed * 0.85f);
            float rot = Mathf.Atan2(vy, vx) * Mathf.Rad2Deg;
            Vector2 startScale = new Vector2(Random.Range(0.24f, 0.52f), Random.Range(0.12f, 0.24f));
            OneShotVfx.Spawn(
                glowSprite,
                origin + new Vector3(Random.Range(-0.15f, 0.15f), Random.Range(-0.25f, 0.25f), 0f),
                rot,
                startScale,
                Vector2.zero,
                Random.Range(0.22f, 0.44f),
                Color.Lerp(crystalPink, crystalCore, Random.value),
                FrontOrder,
                new Vector2(vx, vy));
        }
    }
}
