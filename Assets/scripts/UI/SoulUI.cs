using UnityEngine;
using UnityEngine.UI;

public class SoulUI : MonoBehaviour
{
    [Header("UI 애니메이터 (하위 호환 / 보조용)")]
    [SerializeField] private Animator soulAnimator;

    [Header("소울 단계별 물결 및 얼굴 스프라이트")]
    [SerializeField] private Sprite emptySprite;          // 0 (빈 그릇)
    [SerializeField] private Sprite transLowSprite;       // 1 (바닥 수위)
    [SerializeField] private Sprite[] lowWaveSprites;     // 2-1 ~ 2-4 (낮은 수위 출렁임)
    [SerializeField] private Sprite[] transMidSprites;    // 3-2, 3-1 (낮음 -> 중간 전이)
    [SerializeField] private Sprite[] midWaveSprites;     // 4-1 ~ 4-5 (중간 수위 출렁임)
    [SerializeField] private Sprite transHighSprite;      // 5-1 (중간 -> 높음 전이)
    [SerializeField] private Sprite[] highWaveSprites;    // 5-2 ~ 5-6 (높은 수위 출렁임)
    [SerializeField] private Sprite[] fullOrbSprites;     // Full, F1, F2, F3, Fㄹ (완충 구슬 일렁임)
    [SerializeField] private Sprite faceSprite;           // SoulFace (일정량 이상 찼을 때 뜨는 두 눈 얼굴)

    [Header("소울 게이지 연출 설정")]
    [Tooltip("이 수치 이상 소울이 차면 그릇 안에 얼굴이 나타납니다 (기본값: 12)")]
    [SerializeField] private int faceSoulThreshold = 12;
    [SerializeField] private int maxSoulCapacity = 12;
    [SerializeField] private int skillUsableThreshold = 4;
    [SerializeField] private float fillSmoothTime = 0.14f;
    [SerializeField] private float drainSmoothTime = 0.18f;
    [SerializeField] private float baseWaveFps = 9.0f;
    [SerializeField] private float agitatedWaveFps = 16.0f;
    [SerializeField] private float faceOverlayScaleRatio = 0.92f;

    private Image vesselImage;
    private RectTransform vesselRect;
    private Image faceOverlayImage;
    private RectTransform faceOverlayRect;
    private PlayerSkill playerSkill;

    private Vector2 baseAnchoredPos;
    private Vector3 baseLocalScale = Vector3.one;

    private int targetSoul = 0;
    private float displayedSoul = 0f;
    private float soulVelocity = 0f;

    private float waveTimer = 0f;
    private int waveFrameCursor = 0;
    private float sloshAgitation = 0f;
    private float punchScaleVelocity = 0f;
    private float punchScaleOffset = 0f;

    private float faceAlpha = 0f;
    private float facePopTimer = 1f;
    private bool wasFaceVisible = false;
    private int currentLevel = -1;
    private bool useProceduralSprites = false;

    private void Awake()
    {
        vesselImage = GetComponent<Image>();
        vesselRect = GetComponent<RectTransform>();
        if (soulAnimator == null) soulAnimator = GetComponent<Animator>();

        if (vesselRect != null)
        {
            baseAnchoredPos = vesselRect.anchoredPosition;
            baseLocalScale = vesselRect.localScale;
        }

        if (vesselImage != null)
        {
            vesselImage.raycastTarget = false;
        }

        CheckSpriteAvailability();
        SetupFaceOverlayIfNeeded();
    }

    private void Start()
    {
        playerSkill = FindAnyObjectByType<PlayerSkill>();
        if (playerSkill != null)
        {
            maxSoulCapacity = Mathf.Max(1, playerSkill.GetMaxSoul());
            skillUsableThreshold = Mathf.Max(1, playerSkill.GetSkillSoulCost());
            InitSoulUI(playerSkill.GetCurrentSoul());
        }
    }

    private void CheckSpriteAvailability()
    {
        useProceduralSprites =
            emptySprite != null &&
            lowWaveSprites != null && lowWaveSprites.Length > 0 &&
            midWaveSprites != null && midWaveSprites.Length > 0 &&
            highWaveSprites != null && highWaveSprites.Length > 0;

        // 스프라이트 직접 구동 시 Animator가 매 프레임 Image.sprite를 덮어쓰지 않도록 비활성화
        if (useProceduralSprites && soulAnimator != null)
        {
            soulAnimator.enabled = false;
        }
    }

    private void SetupFaceOverlayIfNeeded()
    {
        if (faceSprite == null || vesselRect == null) return;

        Transform existing = transform.Find("SoulFaceOverlay");
        if (existing != null)
        {
            faceOverlayImage = existing.GetComponent<Image>();
            faceOverlayRect = existing.GetComponent<RectTransform>();
        }
        else
        {
            GameObject overlayObj = new GameObject("SoulFaceOverlay", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            overlayObj.transform.SetParent(transform, false);
            faceOverlayRect = overlayObj.GetComponent<RectTransform>();
            faceOverlayImage = overlayObj.GetComponent<Image>();
        }

        faceOverlayRect.anchorMin = new Vector2(0.5f, 0.5f);
        faceOverlayRect.anchorMax = new Vector2(0.5f, 0.5f);
        faceOverlayRect.pivot = new Vector2(0.5f, 0.5f);
        faceOverlayRect.anchoredPosition = Vector2.zero;
        faceOverlayRect.sizeDelta = vesselRect.sizeDelta * faceOverlayScaleRatio;

        faceOverlayImage.sprite = faceSprite;
        faceOverlayImage.preserveAspect = true;
        faceOverlayImage.raycastTarget = false;
        faceOverlayImage.color = new Color(1f, 1f, 1f, 0f);
    }

    public void InitSoulUI(int currentSoul)
    {
        CheckSpriteAvailability();
        SetupFaceOverlayIfNeeded();

        targetSoul = Mathf.Clamp(currentSoul, 0, maxSoulCapacity);
        displayedSoul = targetSoul;
        soulVelocity = 0f;
        sloshAgitation = 0f;
        punchScaleOffset = 0f;
        punchScaleVelocity = 0f;

        bool showFace = ShouldShowFace();
        wasFaceVisible = showFace;
        faceAlpha = showFace ? 1f : 0f;
        facePopTimer = 1f;

        if (useProceduralSprites)
        {
            UpdateVesselVisuals(0f, Time.unscaledTime);
        }
        else if (soulAnimator != null)
        {
            soulAnimator.enabled = true;
            currentLevel = GetSoulStateLevel(targetSoul);
            soulAnimator.SetInteger("SoulLevel", currentLevel);
            soulAnimator.Play(GetStateName(currentLevel), 0, 0f);
        }
    }

    public void UpdateSoulUI(int currentSoul)
    {
        int clamped = Mathf.Clamp(currentSoul, 0, maxSoulCapacity);
        int delta = clamped - targetSoul;
        int prevSoul = targetSoul;
        targetSoul = clamped;

        if (delta != 0)
        {
            // 소울 증감 시 물결 출렁임과 유체 탄성 반응 자극
            sloshAgitation = Mathf.Clamp01(sloshAgitation + Mathf.Abs(delta) * 0.35f);
            punchScaleVelocity += delta > 0 ? 1.4f : -1.2f;

            // 스킬 사용 가능 임계치(기본 4) 돌파 시 추가 팝 피드백
            if (prevSoul < skillUsableThreshold && targetSoul >= skillUsableThreshold)
            {
                punchScaleVelocity += 1.6f;
            }
        }

        if (!useProceduralSprites && soulAnimator != null)
        {
            int newLevel = GetSoulStateLevel(targetSoul);
            if (newLevel != currentLevel)
            {
                currentLevel = newLevel;
                soulAnimator.SetInteger("SoulLevel", currentLevel);
            }
        }
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        float time = Time.unscaledTime;

        // 1. 소울 수위를 목표치까지 부드럽게 오르내리게 보간
        float smoothTime = targetSoul >= displayedSoul ? fillSmoothTime : drainSmoothTime;
        displayedSoul = Mathf.SmoothDamp(displayedSoul, targetSoul, ref soulVelocity, smoothTime, 45f, dt);
        if (Mathf.Abs(displayedSoul - targetSoul) < 0.015f)
        {
            displayedSoul = targetSoul;
            soulVelocity = 0f;
        }

        // 2. 출렁임 강도 감쇠 및 스프링 스케일 물리 업데이트
        if (sloshAgitation > 0f)
        {
            sloshAgitation = Mathf.MoveTowards(sloshAgitation, 0f, dt * 1.6f);
        }

        const float springStiffness = 140f;
        const float springDamping = 14f;
        punchScaleVelocity += (-springStiffness * punchScaleOffset - springDamping * punchScaleVelocity) * dt;
        punchScaleOffset += punchScaleVelocity * dt;

        // 3. 스프라이트 및 얼굴 오버레이, 유체 모션 갱신
        if (useProceduralSprites)
        {
            UpdateVesselVisuals(dt, time);
        }

        UpdateFaceOverlay(dt, time);
        UpdateOrganicTransform(time);
    }

    private void UpdateVesselVisuals(float dt, float time)
    {
        if (vesselImage == null) return;

        float currentFps = Mathf.Lerp(baseWaveFps, agitatedWaveFps, sloshAgitation);
        waveTimer += dt * currentFps;
        if (waveTimer >= 1f)
        {
            int steps = Mathf.FloorToInt(waveTimer);
            waveFrameCursor = (waveFrameCursor + steps) % 10000;
            waveTimer -= steps;
        }

        Sprite nextSprite = SelectFluidSpriteForLevel(displayedSoul);
        if (nextSprite != null && vesselImage.sprite != nextSprite)
        {
            vesselImage.sprite = nextSprite;
        }

        // 스킬 사용 불가(< 4) 구간은 차분한 은회색, 사용 가능(>= 4) 구간은 밝은 순백색으로 표현
        float usableBlend = Mathf.Clamp01((displayedSoul - (skillUsableThreshold - 0.8f)) / 0.8f);
        Color unusableTint = new Color(0.68f, 0.72f, 0.80f, 1f);
        Color targetTint = Color.Lerp(unusableTint, Color.white, usableBlend);

        if (displayedSoul <= 0.05f)
        {
            targetTint = Color.white;
        }

        vesselImage.color = Color.Lerp(vesselImage.color, targetTint, dt * 14f);
    }

    private Sprite SelectFluidSpriteForLevel(float soulValue)
    {
        float ratio = maxSoulCapacity > 0 ? Mathf.Clamp01(soulValue / maxSoulCapacity) : 0f;

        if (ratio <= 0.02f)
        {
            return emptySprite;
        }

        // 수위가 실제로 오르내리며 이동 중인 순간에만 1프레임 전이 스프라이트를 스쳐 지나가고,
        // 안착한 모든 소울 수치(1 ~ 11)에서는 항상 찰랑거리는 물결 배열이 끊김 없이 루프되도록 보장
        bool isMovingLevel = Mathf.Abs(displayedSoul - targetSoul) > 0.18f;

        if (isMovingLevel)
        {
            if (ratio < 0.11f && transLowSprite != null)
            {
                return transLowSprite;
            }
            if (ratio >= 0.31f && ratio < 0.40f && transMidSprites != null && transMidSprites.Length > 0)
            {
                int idx = ratio < 0.355f ? 0 : Mathf.Min(1, transMidSprites.Length - 1);
                if (transMidSprites[idx] != null) return transMidSprites[idx];
            }
            if (ratio >= 0.63f && ratio < 0.70f && transHighSprite != null)
            {
                return transHighSprite;
            }
        }

        // 0.02 ~ 0.33 (소울 1 ~ 3): 낮은 수위 물결 무한 루프
        if (ratio < 0.31f)
        {
            return PickLoopFrame(lowWaveSprites);
        }

        // 0.31 ~ 0.64 (소울 4 ~ 7): 중간 수위 물결 무한 루프
        if (ratio < 0.64f)
        {
            return PickLoopFrame(midWaveSprites);
        }

        // 0.64 ~ 0.96 (소울 8 ~ 11): 높은 수위 물결 무한 루프
        if (ratio < 0.96f)
        {
            return PickLoopFrame(highWaveSprites);
        }

        // 0.96 이상 (소울 12): 가득 찬 구슬 광택 무한 루프
        if (fullOrbSprites != null && fullOrbSprites.Length > 0)
        {
            return PickLoopFrame(fullOrbSprites);
        }

        return PickLoopFrame(highWaveSprites);
    }

    private Sprite PickLoopFrame(Sprite[] frames)
    {
        if (frames == null || frames.Length == 0) return emptySprite;
        return frames[waveFrameCursor % frames.Length];
    }

    private Sprite PickPingPongFrame(Sprite[] frames)
    {
        if (frames == null || frames.Length == 0) return emptySprite;
        if (frames.Length == 1) return frames[0];
        int cycle = frames.Length * 2 - 2;
        int pos = waveFrameCursor % cycle;
        int idx = pos < frames.Length ? pos : cycle - pos;
        return frames[idx];
    }

    private bool ShouldShowFace()
    {
        int effectiveThreshold = Mathf.Clamp(faceSoulThreshold, 1, maxSoulCapacity);
        return targetSoul >= effectiveThreshold && displayedSoul >= (effectiveThreshold - 0.35f);
    }

    private void UpdateFaceOverlay(float dt, float time)
    {
        if (faceOverlayImage == null || faceOverlayRect == null) return;

        bool showFace = ShouldShowFace();
        if (showFace && !wasFaceVisible)
        {
            // 일정량 도달하여 얼굴이 처음 등장할 때 탄성 팝업 트리거
            facePopTimer = 0f;
            punchScaleVelocity += 2.2f;
        }
        wasFaceVisible = showFace;

        float targetAlpha = showFace ? 1f : 0f;
        float fadeSpeed = showFace ? 11f : 14f;
        faceAlpha = Mathf.MoveTowards(faceAlpha, targetAlpha, dt * fadeSpeed);

        Color c = faceOverlayImage.color;
        c.a = faceAlpha;
        faceOverlayImage.color = c;

        if (faceAlpha > 0.001f)
        {
            if (facePopTimer < 1f)
            {
                facePopTimer = Mathf.Min(1f, facePopTimer + dt * 3.2f);
            }

            float popElastic = 1f - Mathf.Exp(-6.5f * facePopTimer) * Mathf.Cos(facePopTimer * Mathf.PI * 2.4f) * 0.22f;
            float idleBreath = 1f + Mathf.Sin(time * 2.6f) * 0.016f;
            float finalScale = popElastic * idleBreath;

            float slideY = Mathf.Lerp(-4f, 0f, faceAlpha) + Mathf.Sin(time * 2.2f) * 0.6f;
            faceOverlayRect.anchoredPosition = new Vector2(0f, slideY);
            faceOverlayRect.localScale = new Vector3(finalScale, finalScale, 1f);
        }
    }

    private void UpdateOrganicTransform(float time)
    {
        if (vesselRect == null) return;

        // 평상시 미세 유체 호흡 + 수위 변화 시 찰랑이는 스쿼시 & 스트레치
        float sloshWave = Mathf.Sin(time * 13f) * sloshAgitation * 0.045f;
        float idleWave = (displayedSoul > 0.1f) ? Mathf.Sin(time * 2.3f) * 0.012f : 0f;

        float scaleX = 1f - punchScaleOffset * 0.45f + sloshWave + idleWave;
        float scaleY = 1f + punchScaleOffset * 0.75f - sloshWave - idleWave;

        Vector2 posOffset = Vector2.zero;
        posOffset.y = Mathf.Sin(time * 2.1f) * 0.9f + punchScaleOffset * 10f;

        // 포커스(체력 회복) 차징 중일 때 할로우 나이트 원작처럼 소울 그릇이 부르르 떨리며 기를 모으는 연출
        if (playerSkill != null && playerSkill.isChargingSoul)
        {
            float chargeProgress = playerSkill.GetFocusChargeProgress();
            float tremorAmp = Mathf.Lerp(0.8f, 3.2f, chargeProgress);
            posOffset.x += Mathf.Sin(time * 58f) * tremorAmp;
            posOffset.y += Mathf.Cos(time * 51f) * tremorAmp * 0.8f;

            float chargeSqueeze = chargeProgress * 0.06f;
            scaleX += chargeSqueeze;
            scaleY += chargeSqueeze;
        }

        vesselRect.anchoredPosition = baseAnchoredPos + posOffset;
        vesselRect.localScale = new Vector3(
            baseLocalScale.x * scaleX,
            baseLocalScale.y * scaleY,
            baseLocalScale.z);
    }

    private int GetSoulStateLevel(int soulCount)
    {
        if (soulCount == 0) return 0;
        if (soulCount < 4) return 1;
        if (soulCount < 8) return 2;
        if (soulCount < faceSoulThreshold) return 3;
        return 4;
    }

    private string GetStateName(int level)
    {
        switch (level)
        {
            case 0: return "SoulAnim0";
            case 1: return "SoulAnimIdle1";
            case 2: return "SoulAnimIdle2";
            case 3: return "SoulAnimIdle3";
            case 4: return "SoulAnimFull";
            default: return "SoulAnimFull";
        }
    }
}
