using UnityEngine;

/// <summary>
/// 포커스(A 꾹 누르기) 시 나이트 주변에 할로우나이트 스타일의 소울 기 모으기 이펙트와
/// 회복 완료 버스트 플래시를 연출하는 컴포넌트.
/// 아틀라스(The Knight Soul spells - atlas0) 스프라이트를 다층 레이어로 조합해 구동한다.
/// </summary>
public class PlayerFocusEffect : MonoBehaviour
{
    [Header("참조")]
    [SerializeField] private PlayerSkill skill;
    [SerializeField] private SpriteRenderer playerRenderer;

    [Header("아틀라스 이펙트 스프라이트")]
    [SerializeField] private Sprite glowOrbSprite;        // 부드러운 외곽 오라 글로우 (#50)
    [SerializeField] private Sprite glowCoreSprite;       // 중심 밝은 소울 코어 (#27)
    [SerializeField] private Sprite swirlVortexSprite;    // 회전하는 소울 소용돌이 (#25)
    [SerializeField] private Sprite swirlRingSprite;      // 외곽 소울 링 (#6)
    [SerializeField] private Sprite[] verticalStreakSprites; // 상승하는 수직 소울 기류 (#62, #63, #78)
    [SerializeField] private Sprite[] wispSprites;        // 중심으로 모이는 소울 입자 (#88, #89, #91, #94)
    [SerializeField] private Sprite[] healBurstSprites;   // 회복 완료 버스트 프레임 (#35, #76, #32, #68)

    [Header("배치 및 색감")]
    [SerializeField] private Vector2 effectOffset = new Vector2(0f, 0.05f);
    [SerializeField] private Color soulTint = new Color(0.92f, 0.96f, 1f, 1f);
    [SerializeField] private Color auraTint = new Color(0.84f, 0.92f, 1f, 1f);

    [Header("기 모으기 연출 수치")]
    [SerializeField] private float fadeInSpeed = 7.5f;
    [SerializeField] private float fadeOutSpeed = 10f;
    [SerializeField] private float streakFrameRate = 12f;
    [SerializeField] private float swirlSpeedDeg = 135f;
    [SerializeField] private int wispCount = 8;
    [SerializeField] private float wispSpawnRadiusMin = 1.15f;
    [SerializeField] private float wispSpawnRadiusMax = 1.85f;
    [SerializeField] private float wispDurationMin = 0.36f;
    [SerializeField] private float wispDurationMax = 0.62f;

    [Header("회복 완료 버스트 수치")]
    [SerializeField] private float healBurstDuration = 0.28f;
    [SerializeField] private float healBurstStartScale = 0.85f;
    [SerializeField] private float healBurstEndScale = 2.05f;

    private Transform effectRoot;
    private SpriteRenderer glowOrbRenderer;
    private SpriteRenderer glowCoreRenderer;
    private SpriteRenderer swirlVortexRenderer;
    private SpriteRenderer swirlRingRenderer;
    private SpriteRenderer streakRenderer;
    private SpriteRenderer healBurstRenderer;

    private struct WispState
    {
        public SpriteRenderer renderer;
        public float timer;
        public float duration;
        public float startAngle;
        public float swirlDir;
        public float startRadius;
        public float baseScale;
        public bool active;
    }

    private WispState[] wisps;
    private float focusAlpha = 0f;
    private float focusTime = 0f;
    private float swirlAngle = 0f;
    private float ringAngle = 0f;
    private float healBurstTimer = -1f;
    private bool wasFocusing = false;

    private void Awake()
    {
        if (skill == null) skill = GetComponent<PlayerSkill>();
        if (playerRenderer == null) playerRenderer = GetComponent<SpriteRenderer>();

        BuildEffectLayers();
    }

    private void OnEnable()
    {
        if (skill != null)
        {
            skill.OnFocusHealCompleted += TriggerHealBurst;
        }
    }

    private void OnDisable()
    {
        if (skill != null)
        {
            skill.OnFocusHealCompleted -= TriggerHealBurst;
        }
    }

    private void BuildEffectLayers()
    {
        GameObject rootObj = new GameObject("FocusEffectRoot");
        rootObj.transform.SetParent(transform, false);
        rootObj.transform.localPosition = new Vector3(effectOffset.x, effectOffset.y, 0f);
        effectRoot = rootObj.transform;

        int baseLayerId = playerRenderer != null ? playerRenderer.sortingLayerID : 0;
        int baseOrder = playerRenderer != null ? playerRenderer.sortingOrder : 0;

        glowOrbRenderer = CreateLayer("FocusGlowOrb", glowOrbSprite, baseLayerId, baseOrder - 2);
        swirlVortexRenderer = CreateLayer("FocusSwirlVortex", swirlVortexSprite, baseLayerId, baseOrder - 1);
        swirlRingRenderer = CreateLayer("FocusSwirlRing", swirlRingSprite, baseLayerId, baseOrder - 1);
        glowCoreRenderer = CreateLayer("FocusGlowCore", glowCoreSprite, baseLayerId, baseOrder + 1);
        streakRenderer = CreateLayer(
            "FocusVerticalStreaks",
            (verticalStreakSprites != null && verticalStreakSprites.Length > 0) ? verticalStreakSprites[0] : null,
            baseLayerId,
            baseOrder + 2
        );
        healBurstRenderer = CreateLayer(
            "FocusHealBurst",
            (healBurstSprites != null && healBurstSprites.Length > 0) ? healBurstSprites[0] : null,
            baseLayerId,
            baseOrder + 4
        );

        int count = Mathf.Clamp(wispCount, 1, 16);
        wisps = new WispState[count];
        for (int i = 0; i < count; i++)
        {
            Sprite wispSprite = (wispSprites != null && wispSprites.Length > 0)
                ? wispSprites[i % wispSprites.Length]
                : glowCoreSprite;

            SpriteRenderer sr = CreateLayer($"FocusWisp_{i}", wispSprite, baseLayerId, baseOrder + 3);
            wisps[i] = new WispState
            {
                renderer = sr,
                timer = 0f,
                duration = 0.5f,
                active = false
            };
        }

        SetAllHidden();
    }

    private SpriteRenderer CreateLayer(string layerName, Sprite sprite, int sortingLayerID, int sortingOrder)
    {
        GameObject obj = new GameObject(layerName);
        obj.transform.SetParent(effectRoot, false);
        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingLayerID = sortingLayerID;
        sr.sortingOrder = sortingOrder;
        sr.enabled = false;
        return sr;
    }

    private void SetAllHidden()
    {
        if (glowOrbRenderer != null) glowOrbRenderer.enabled = false;
        if (swirlVortexRenderer != null) swirlVortexRenderer.enabled = false;
        if (swirlRingRenderer != null) swirlRingRenderer.enabled = false;
        if (glowCoreRenderer != null) glowCoreRenderer.enabled = false;
        if (streakRenderer != null) streakRenderer.enabled = false;
        if (healBurstRenderer != null) healBurstRenderer.enabled = false;

        if (wisps != null)
        {
            for (int i = 0; i < wisps.Length; i++)
            {
                if (wisps[i].renderer != null) wisps[i].renderer.enabled = false;
                wisps[i].active = false;
            }
        }
    }

    public void TriggerHealBurst()
    {
        healBurstTimer = 0f;
        if (healBurstRenderer != null)
        {
            healBurstRenderer.enabled = true;
        }
    }

    private void LateUpdate()
    {
        if (effectRoot == null) return;

        // 플레이어가 스케일 반전되어도 이펙트는 정방향 유지
        effectRoot.localPosition = new Vector3(effectOffset.x, effectOffset.y, 0f);

        bool isFocusing = skill != null && skill.isChargingSoul;
        float progress = skill != null ? skill.GetFocusChargeProgress() : 0f;
        float dt = Time.deltaTime;

        if (isFocusing && !wasFocusing)
        {
            focusTime = 0f;
            PrimeWisps();
        }
        wasFocusing = isFocusing;

        float targetAlpha = isFocusing ? 1f : 0f;
        float rate = isFocusing ? fadeInSpeed : fadeOutSpeed;
        focusAlpha = Mathf.MoveTowards(focusAlpha, targetAlpha, rate * dt);

        if (focusAlpha > 0.005f)
        {
            focusTime += dt;
            UpdateFocusAura(focusAlpha, progress, dt);
            UpdateWisps(isFocusing, focusAlpha, progress, dt);
        }
        else
        {
            DisableFocusLayers();
        }

        UpdateHealBurst(dt);
    }

    private void PrimeWisps()
    {
        if (wisps == null) return;
        for (int i = 0; i < wisps.Length; i++)
        {
            ResetWisp(ref wisps[i], staggerFraction: (float)i / wisps.Length);
        }
    }

    private void ResetWisp(ref WispState wisp, float staggerFraction)
    {
        wisp.duration = Random.Range(wispDurationMin, wispDurationMax);
        wisp.timer = staggerFraction * wisp.duration;
        wisp.startAngle = Random.Range(0f, Mathf.PI * 2f);
        wisp.swirlDir = Random.value > 0.5f ? 1f : -1f;
        wisp.startRadius = Random.Range(wispSpawnRadiusMin, wispSpawnRadiusMax);
        wisp.baseScale = Random.Range(0.55f, 0.95f);
        wisp.active = true;

        if (wisp.renderer != null && wispSprites != null && wispSprites.Length > 0)
        {
            wisp.renderer.sprite = wispSprites[Random.Range(0, wispSprites.Length)];
        }
    }

    private void UpdateFocusAura(float alpha, float progress, float dt)
    {
        float pulse = 0.5f + 0.5f * Mathf.Sin(focusTime * (9f + progress * 6f));
        float fastFlicker = 0.85f + 0.15f * Mathf.Sin(focusTime * 28f);

        // 1. 외곽 부드러운 소울 오라
        if (glowOrbRenderer != null && glowOrbRenderer.sprite != null)
        {
            glowOrbRenderer.enabled = true;
            float orbScale = Mathf.Lerp(1.15f, 1.55f, progress) + pulse * 0.14f;
            glowOrbRenderer.transform.localScale = Vector3.one * orbScale;
            Color c = auraTint;
            c.a = alpha * Mathf.Lerp(0.32f, 0.58f, progress) * (0.85f + 0.15f * pulse);
            glowOrbRenderer.color = c;
        }

        // 2. 회전하는 소울 소용돌이 (차지가 찰수록 빠르게 안쪽으로 수축)
        if (swirlVortexRenderer != null && swirlVortexRenderer.sprite != null)
        {
            swirlVortexRenderer.enabled = true;
            swirlAngle += swirlSpeedDeg * (1f + progress * 1.2f) * dt;
            swirlVortexRenderer.transform.localRotation = Quaternion.Euler(0f, 0f, swirlAngle);
            float vortexScale = Mathf.Lerp(0.95f, 0.68f, progress) + pulse * 0.08f;
            swirlVortexRenderer.transform.localScale = Vector3.one * vortexScale;
            Color c = auraTint;
            c.a = alpha * Mathf.Lerp(0.38f, 0.72f, progress);
            swirlVortexRenderer.color = c;
        }

        // 3. 역회전 소울 링 (바깥에서 안쪽으로 조여드는 느낌)
        if (swirlRingRenderer != null && swirlRingRenderer.sprite != null)
        {
            swirlRingRenderer.enabled = true;
            ringAngle -= swirlSpeedDeg * 0.65f * dt;
            swirlRingRenderer.transform.localRotation = Quaternion.Euler(0f, 0f, ringAngle);
            float ringWave = 1f - ((focusTime * 1.45f) % 1f);
            float ringScale = Mathf.Lerp(0.55f, 1.25f, ringWave);
            swirlRingRenderer.transform.localScale = Vector3.one * ringScale;
            Color c = soulTint;
            c.a = alpha * Mathf.Sin(ringWave * Mathf.PI) * Mathf.Lerp(0.30f, 0.60f, progress);
            swirlRingRenderer.color = c;
        }

        // 4. 가슴 중심 밝은 코어
        if (glowCoreRenderer != null && glowCoreRenderer.sprite != null)
        {
            glowCoreRenderer.enabled = true;
            float coreScale = Mathf.Lerp(0.45f, 0.92f, progress) + pulse * 0.12f;
            glowCoreRenderer.transform.localScale = Vector3.one * coreScale;
            Color c = soulTint;
            c.a = alpha * Mathf.Lerp(0.40f, 0.85f, progress) * fastFlicker;
            glowCoreRenderer.color = c;
        }

        // 5. 할로우나이트 특유의 상승하는 수직 소울 기류 (#62, #63, #78)
        if (streakRenderer != null && verticalStreakSprites != null && verticalStreakSprites.Length > 0)
        {
            streakRenderer.enabled = true;
            int idx = Mathf.FloorToInt(focusTime * streakFrameRate) % verticalStreakSprites.Length;
            streakRenderer.sprite = verticalStreakSprites[idx];

            float riseY = ((focusTime * 2.2f) % 1f) * 0.18f - 0.04f;
            streakRenderer.transform.localPosition = new Vector3(0f, riseY, 0f);
            float streakScaleX = Mathf.Lerp(1.05f, 1.25f, progress);
            float streakScaleY = Mathf.Lerp(0.95f, 1.20f, progress) + pulse * 0.06f;
            streakRenderer.transform.localScale = new Vector3(streakScaleX, streakScaleY, 1f);

            Color c = soulTint;
            c.a = alpha * Mathf.Lerp(0.58f, 0.95f, progress) * fastFlicker;
            streakRenderer.color = c;
        }
    }

    private void UpdateWisps(bool isFocusing, float alpha, float progress, float dt)
    {
        if (wisps == null) return;

        float speedMult = 1f + progress * 0.85f;
        for (int i = 0; i < wisps.Length; i++)
        {
            SpriteRenderer sr = wisps[i].renderer;
            if (sr == null) continue;

            if (!wisps[i].active)
            {
                sr.enabled = false;
                continue;
            }

            wisps[i].timer += dt * speedMult;
            if (wisps[i].timer >= wisps[i].duration)
            {
                if (isFocusing)
                {
                    ResetWisp(ref wisps[i], staggerFraction: 0f);
                }
                else
                {
                    wisps[i].active = false;
                    sr.enabled = false;
                    continue;
                }
            }

            float t = Mathf.Clamp01(wisps[i].timer / wisps[i].duration);
            // 바깥에서 천천히 시작해 중심으로 빨려들며 가속
            float easeIn = t * t;
            float radius = Mathf.Lerp(wisps[i].startRadius, 0.04f, easeIn);
            float angle = wisps[i].startAngle + wisps[i].swirlDir * (1.15f * t);

            Vector3 pos = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f);
            sr.transform.localPosition = pos;

            // 진행 방향으로 살짝 길쭉하게
            float facingDeg = Mathf.Atan2(-pos.y, -pos.x) * Mathf.Rad2Deg;
            sr.transform.localRotation = Quaternion.Euler(0f, 0f, facingDeg);

            float scaleFade = Mathf.Sin(t * Mathf.PI);
            float s = wisps[i].baseScale * Mathf.Lerp(0.45f, 1.1f, scaleFade);
            sr.transform.localScale = new Vector3(s * 1.25f, s * 0.85f, 1f);

            Color c = soulTint;
            c.a = alpha * scaleFade * 0.92f;
            sr.color = c;
            sr.enabled = true;
        }
    }

    private void DisableFocusLayers()
    {
        if (glowOrbRenderer != null) glowOrbRenderer.enabled = false;
        if (swirlVortexRenderer != null) swirlVortexRenderer.enabled = false;
        if (swirlRingRenderer != null) swirlRingRenderer.enabled = false;
        if (glowCoreRenderer != null) glowCoreRenderer.enabled = false;
        if (streakRenderer != null) streakRenderer.enabled = false;

        if (wisps != null)
        {
            for (int i = 0; i < wisps.Length; i++)
            {
                if (wisps[i].renderer != null) wisps[i].renderer.enabled = false;
                wisps[i].active = false;
            }
        }
    }

    private void UpdateHealBurst(float dt)
    {
        if (healBurstRenderer == null || healBurstTimer < 0f) return;

        healBurstTimer += dt;
        float t = healBurstDuration > 0f ? healBurstTimer / healBurstDuration : 1f;

        if (t >= 1f)
        {
            healBurstTimer = -1f;
            healBurstRenderer.enabled = false;
            return;
        }

        if (healBurstSprites != null && healBurstSprites.Length > 0)
        {
            int idx = Mathf.Clamp(Mathf.FloorToInt(t * healBurstSprites.Length), 0, healBurstSprites.Length - 1);
            healBurstRenderer.sprite = healBurstSprites[idx];
        }

        float easeOut = 1f - (1f - t) * (1f - t);
        float scale = Mathf.Lerp(healBurstStartScale, healBurstEndScale, easeOut);
        healBurstRenderer.transform.localScale = Vector3.one * scale;

        Color c = Color.white;
        c.a = 1f - easeOut;
        healBurstRenderer.color = c;
        healBurstRenderer.enabled = true;
    }
}
