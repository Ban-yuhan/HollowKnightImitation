using UnityEngine;

/// <summary>
/// 낙하공격(공중 ↓ + A)의 준비 섬광, 낙하 중 영혼 장막/속도선/잔상, 착지 충격파를 연출하는 컴포넌트.
/// </summary>
public class PlayerFallAttackEffect : MonoBehaviour
{
    [Header("참조")]
    [SerializeField] private PlayerSkill skill;
    [SerializeField] private SpriteRenderer playerRenderer;

    [Header("스프라이트")]
    [SerializeField] private Sprite[] prepareSwirl;  // 기를 모으는 소용돌이
    [SerializeField] private Sprite[] ringSprite;    // 퍼지는 고리
    [SerializeField] private Sprite[] glowSprite;    // 부드러운 빛
    [SerializeField] private Sprite[] shroudSprites; // 낙하 중 몸을 감싸는 장막 (오른쪽이 앞)
    [SerializeField] private Sprite[] streakSprites; // 세로 속도선
    [SerializeField] private Sprite[] impactSprites; // 착지 돔 (아래쪽이 지면)
    [SerializeField] private Sprite[] splashSprites; // 튀어 오르는 영혼 (아래로 퍼지는 원본)

    [Header("사운드")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip prepareSound;
    [SerializeField] private AudioClip plungeSound;
    [SerializeField] private AudioClip impactSound;

    [Header("연출 수치")]
    [SerializeField] private Color soulColor = new Color(0.9f, 0.96f, 1f, 1f);
    [SerializeField] private float shroudScale = 0.95f;
    [SerializeField] private float shroudFrameRate = 24f;
    [SerializeField] private float streakInterval = 0.025f;
    [SerializeField] private float afterimageInterval = 0.03f;
    [SerializeField] private float impactScale = 1.25f;

    private SpriteRenderer shroud;
    private SpriteRenderer aura;
    private CameraFollow2D cameraFollow;
    private float plungeTime;
    private float streakTimer;
    private float afterimageTimer;

    private void Awake()
    {
        if (skill == null) skill = GetComponent<PlayerSkill>();
        if (playerRenderer == null) playerRenderer = GetComponent<SpriteRenderer>();
        if (audioSource == null) audioSource = GetComponent<AudioSource>();

        aura = CreateLayer("FallAttackAura", -1);
        shroud = CreateLayer("FallAttackShroud", 1);
        // 원본은 오른쪽으로 날아가는 모양이므로 앞쪽이 아래를 향하게 돌린다
        shroud.transform.localRotation = Quaternion.Euler(0f, 0f, -90f);
    }

    private void Start()
    {
        if (Camera.main != null) cameraFollow = Camera.main.GetComponent<CameraFollow2D>();
    }

    private void OnEnable() => skill.OnFallAttackPhaseChanged += HandlePhaseChanged;

    private void OnDisable() => skill.OnFallAttackPhaseChanged -= HandlePhaseChanged;

    private SpriteRenderer CreateLayer(string layerName, int orderOffset)
    {
        GameObject obj = new GameObject(layerName);
        obj.transform.SetParent(transform, false);
        SpriteRenderer layer = obj.AddComponent<SpriteRenderer>();
        layer.sortingLayerID = playerRenderer.sortingLayerID;
        layer.sortingOrder = playerRenderer.sortingOrder + orderOffset;
        layer.enabled = false;
        return layer;
    }

    private void HandlePhaseChanged(PlayerSkill.FallAttackPhase phase)
    {
        bool plunging = phase == PlayerSkill.FallAttackPhase.Plunge;
        shroud.enabled = plunging && shroudSprites.Length > 0;
        aura.enabled = plunging && glowSprite.Length > 0;

        switch (phase)
        {
            case PlayerSkill.FallAttackPhase.Prepare:
                PlayPrepare();
                break;
            case PlayerSkill.FallAttackPhase.Plunge:
                PlayPlunge();
                break;
            case PlayerSkill.FallAttackPhase.Land:
                PlayImpact();
                break;
        }
    }

    private int FrontOrder => playerRenderer.sortingOrder + 2;

    private void PlayPrepare()
    {
        Vector3 pos = transform.position;
        // 큰 고리가 몸으로 빨려 들어오며 기를 모은다
        OneShotVfx.Spawn(ringSprite, pos, 0f, Vector2.one * 1.5f, Vector2.one * 0.25f, 0.2f, soulColor, FrontOrder);
        OneShotVfx.Spawn(prepareSwirl, pos, 0f, Vector2.one * 1.1f, Vector2.one * 0.6f, 0.22f, soulColor, FrontOrder);
        OneShotVfx.Spawn(glowSprite, pos, 0f, Vector2.one * 0.8f, Vector2.one * 2.4f, 0.24f, Fade(0.6f), FrontOrder);
        Play(prepareSound);
    }

    private void PlayPlunge()
    {
        plungeTime = streakTimer = afterimageTimer = 0f;
        // 출발 지점에 가로로 납작한 충격 고리를 남긴다
        OneShotVfx.Spawn(ringSprite, transform.position, 0f, new Vector2(0.5f, 0.2f), new Vector2(2f, 0.5f), 0.25f, soulColor, FrontOrder);
        Play(plungeSound);
    }

    private void PlayImpact()
    {
        Vector3 ground = skill.GetGroundPoint();

        OneShotVfx.Spawn(impactSprites, ground, 0f, new Vector2(0.8f, 1f) * impactScale, new Vector2(1.25f, 1.05f) * impactScale, 0.38f, soulColor, FrontOrder);
        OneShotVfx.Spawn(glowSprite, ground, 0f, new Vector2(4f, 2f), new Vector2(9f, 3f), 0.3f, Fade(0.55f), FrontOrder);
        OneShotVfx.Spawn(splashSprites, ground + Vector3.up * 0.9f, 180f, Vector2.one * 0.9f, new Vector2(1.5f, 1.7f), 0.32f, soulColor, FrontOrder);

        for (int i = 0; i < 10; i++)
        {
            float side = i % 2 == 0 ? 1f : -1f;
            Vector2 velocity = new Vector2(side * Random.Range(2f, 7f), Random.Range(2f, 6f));
            OneShotVfx.Spawn(glowSprite, ground + Vector3.up * 0.2f, 0f, Vector2.one * Random.Range(0.15f, 0.35f), Vector2.zero,
                Random.Range(0.3f, 0.6f), soulColor, FrontOrder, velocity);
        }

        cameraFollow?.TriggerShake(0.3f, 0.32f);
        Play(impactSound);
    }

    private void LateUpdate()
    {
        if (skill.CurrentFallAttackPhase != PlayerSkill.FallAttackPhase.Plunge) return;

        float dt = Time.deltaTime;
        plungeTime += dt;

        if (shroud.enabled)
        {
            shroud.sprite = shroudSprites[(int)(plungeTime * shroudFrameRate) % shroudSprites.Length];
            // 떨어질수록 장막 꼬리가 길어진다
            float stretch = Mathf.Lerp(0.8f, 1.35f, plungeTime * 4f);
            shroud.transform.localScale = new Vector3(shroudScale * stretch, shroudScale, 1f);
            shroud.transform.localPosition = new Vector3(0f, shroudScale * stretch * 0.75f - 0.35f, 0f);
            shroud.color = Fade(0.8f);
        }

        if (aura.enabled)
        {
            aura.sprite = glowSprite[0];
            aura.transform.localScale = new Vector3(2.2f, 3f, 1f) * (1f + 0.1f * Mathf.Sin(plungeTime * 50f));
            aura.color = Fade(0.5f);
        }

        streakTimer += dt;
        if (streakTimer >= streakInterval && streakSprites.Length > 0)
        {
            streakTimer = 0f;
            Vector3 pos = transform.position + new Vector3(Random.Range(-1.1f, 1.1f), Random.Range(-0.4f, 1.4f), 0f);
            Vector2 scale = new Vector2(Random.Range(0.35f, 0.7f), Random.Range(0.8f, 1.3f));
            Sprite[] streak = { streakSprites[Random.Range(0, streakSprites.Length)] };
            OneShotVfx.Spawn(streak, pos, 0f, scale, new Vector2(scale.x * 0.4f, scale.y * 1.6f), 0.22f, Fade(0.75f), playerRenderer.sortingOrder - 1);
        }

        afterimageTimer += dt;
        if (afterimageTimer >= afterimageInterval && playerRenderer.sprite != null)
        {
            afterimageTimer = 0f;
            Vector2 scale = transform.lossyScale;
            OneShotVfx ghost = OneShotVfx.Spawn(new[] { playerRenderer.sprite }, transform.position, 0f, scale, scale * 0.9f, 0.18f,
                new Color(0.75f, 0.88f, 1f, 0.45f), playerRenderer.sortingOrder - 2);
            ghost.GetComponent<SpriteRenderer>().flipX = playerRenderer.flipX;
        }
    }

    private Color Fade(float alpha) => new Color(soulColor.r, soulColor.g, soulColor.b, alpha);

    private void Play(AudioClip clip)
    {
        if (audioSource != null && clip != null) audioSource.PlayOneShot(clip);
    }
}
