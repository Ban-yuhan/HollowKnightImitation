using UnityEngine;
using UnityEngine.UI;

public class HealthUI : MonoBehaviour
{
    [Header("체력 칸 UI 이미지 (5개)")]
    [SerializeField] private Image[] maskImages;

    [Header("마스크 스프라이트 에셋")]
    [SerializeField] private Sprite fullMaskSprite;   // 찬 마스크
    [SerializeField] private Sprite brokenMaskSprite; // 부러진 마스크 (세로 타격 섬광 포함)
    [SerializeField] private Sprite emptyMaskSprite;  // 빈 마스크

    [Header("자연스러운 출렁임 및 타격/회복 연출 설정")]
    [SerializeField] private float waveAmplitude = 1.8f;
    [SerializeField] private float waveFrequency = 2.4f;
    [SerializeField] private float wavePhaseOffset = 0.65f;
    [SerializeField] private float breathScaleAmount = 0.025f;
    [SerializeField] private float breakDuration = 0.34f;
    [SerializeField] private float healDuration = 0.38f;

    private enum MaskAnimMode
    {
        Idle,
        Breaking,
        Healing
    }

    private struct MaskSlot
    {
        public Image image;
        public RectTransform rect;
        public Vector2 baseAnchoredPos;
        public Vector2 baseSize;
        public bool isFull;
        public MaskAnimMode mode;
        public float animTimer;
        public float impactRecoil;
    }

    private MaskSlot[] slots;
    private int previousHealth = -1;
    private int currentDisplayedHealth = 0;
    private bool isInitialized = false;

    private void Awake()
    {
        InitializeSlotsIfNeeded();
    }

    private void Start()
    {
        InitializeSlotsIfNeeded();

        PlayerHealth player = FindAnyObjectByType<PlayerHealth>();
        if (player != null)
        {
            InitHealthUI(player.GetCurrentHealth());
        }
    }

    private void InitializeSlotsIfNeeded()
    {
        if (isInitialized || maskImages == null) return;

        slots = new MaskSlot[maskImages.Length];
        for (int i = 0; i < maskImages.Length; i++)
        {
            Image img = maskImages[i];
            RectTransform rt = img != null ? img.rectTransform : null;

            if (img != null)
            {
                img.raycastTarget = false;
            }

            slots[i] = new MaskSlot
            {
                image = img,
                rect = rt,
                baseAnchoredPos = rt != null ? rt.anchoredPosition : Vector2.zero,
                baseSize = rt != null ? rt.sizeDelta : new Vector2(32f, 42f),
                isFull = true,
                mode = MaskAnimMode.Idle,
                animTimer = 0f,
                impactRecoil = 0f
            };
        }

        isInitialized = true;
    }

    public void InitHealthUI(int currentHealth)
    {
        InitializeSlotsIfNeeded();
        if (slots == null) return;

        currentHealth = Mathf.Clamp(currentHealth, 0, slots.Length);
        previousHealth = currentHealth;
        currentDisplayedHealth = currentHealth;

        for (int i = 0; i < slots.Length; i++)
        {
            slots[i].isFull = i < currentHealth;
            slots[i].mode = MaskAnimMode.Idle;
            slots[i].animTimer = 0f;
            slots[i].impactRecoil = 0f;
            ApplyBaseSpriteAndSize(ref slots[i]);
        }
    }

    public void UpdateHealthUI(int currentHealth)
    {
        InitializeSlotsIfNeeded();
        if (slots == null) return;

        currentHealth = Mathf.Clamp(currentHealth, 0, slots.Length);

        if (previousHealth < 0)
        {
            InitHealthUI(currentHealth);
            return;
        }

        if (currentHealth < previousHealth)
        {
            for (int i = currentHealth; i < previousHealth; i++)
            {
                if (i >= 0 && i < slots.Length)
                {
                    slots[i].isFull = false;
                    slots[i].mode = MaskAnimMode.Breaking;
                    slots[i].animTimer = 0f;
                }
            }

            // 남아있는 인접 마스크들에도 피격 충격 반동 전달
            for (int i = 0; i < currentHealth; i++)
            {
                float distanceFactor = 1f / (1f + (currentHealth - 1 - i) * 0.6f);
                slots[i].impactRecoil = Mathf.Max(slots[i].impactRecoil, distanceFactor);
            }
        }
        else if (currentHealth > previousHealth)
        {
            for (int i = previousHealth; i < currentHealth; i++)
            {
                if (i >= 0 && i < slots.Length)
                {
                    slots[i].isFull = true;
                    slots[i].mode = MaskAnimMode.Healing;
                    slots[i].animTimer = 0f;
                }
            }

            // 인접 마스크들에 회복 파동 전달
            for (int i = 0; i < previousHealth; i++)
            {
                float distanceFactor = 0.55f / (1f + (previousHealth - 1 - i) * 0.5f);
                slots[i].impactRecoil = Mathf.Max(slots[i].impactRecoil, distanceFactor);
            }
        }
        else
        {
            // 값 변화가 없을 때는 현재 상태와 스프라이트 동기화만 보장
            for (int i = 0; i < slots.Length; i++)
            {
                bool shouldBeFull = i < currentHealth;
                if (slots[i].isFull != shouldBeFull && slots[i].mode == MaskAnimMode.Idle)
                {
                    slots[i].isFull = shouldBeFull;
                    ApplyBaseSpriteAndSize(ref slots[i]);
                }
            }
        }

        previousHealth = currentHealth;
        currentDisplayedHealth = currentHealth;
    }

    private void Update()
    {
        if (!isInitialized || slots == null) return;

        float time = Time.unscaledTime;
        float dt = Time.unscaledDeltaTime;
        bool isLowHealthDanger = currentDisplayedHealth == 1;

        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i].image == null || slots[i].rect == null) continue;

            if (slots[i].impactRecoil > 0f)
            {
                slots[i].impactRecoil = Mathf.MoveTowards(slots[i].impactRecoil, 0f, dt * 4.5f);
            }

            switch (slots[i].mode)
            {
                case MaskAnimMode.Breaking:
                    UpdateBreakingSlot(ref slots[i], dt, time, i);
                    break;

                case MaskAnimMode.Healing:
                    UpdateHealingSlot(ref slots[i], dt);
                    break;

                default:
                    UpdateIdleSlot(ref slots[i], time, i, isLowHealthDanger);
                    break;
            }
        }
    }

    private void UpdateIdleSlot(ref MaskSlot slot, float time, int index, bool isLowHealthDanger)
    {
        ApplyBaseSpriteAndSize(ref slot);

        Vector2 posOffset = Vector2.zero;
        Vector3 scale = Vector3.one;
        float rotZ = 0f;

        if (slot.isFull)
        {
            float phase = time * waveFrequency - index * wavePhaseOffset;
            posOffset.y = Mathf.Sin(phase) * waveAmplitude;

            float breath = 1f + Mathf.Sin(phase * 0.85f + 0.5f) * breathScaleAmount;
            scale = new Vector3(breath, 2f - breath * 0.98f, 1f);

            // 마지막 1칸 남았을 때 할로우 나이트 특유의 심장 박동 위기 연출
            if (isLowHealthDanger && index == 0)
            {
                float beatCycle = (time * 1.8f) % 1f;
                float pulse = 0f;
                if (beatCycle < 0.14f)
                    pulse = Mathf.Sin((beatCycle / 0.14f) * Mathf.PI);
                else if (beatCycle > 0.20f && beatCycle < 0.34f)
                    pulse = Mathf.Sin(((beatCycle - 0.20f) / 0.14f) * Mathf.PI) * 0.65f;

                scale *= (1f + pulse * 0.14f);
                posOffset.x += Mathf.Sin(time * 42f) * (0.8f + pulse * 1.2f);
                slot.image.color = Color.Lerp(Color.white, new Color(1f, 0.82f, 0.82f, 1f), pulse * 0.6f);
            }
            else
            {
                slot.image.color = Color.white;
            }
        }
        else
        {
            // 빈 마스크는 잔잔하고 약간 어두운 톤으로 깊이감 유지
            float subtleFloat = Mathf.Sin(time * (waveFrequency * 0.6f) - index * wavePhaseOffset) * (waveAmplitude * 0.35f);
            posOffset.y = subtleFloat;
            slot.image.color = new Color(0.82f, 0.85f, 0.92f, 0.88f);
        }

        if (slot.impactRecoil > 0f)
        {
            float shake = Mathf.Sin(time * 55f + index * 1.7f) * slot.impactRecoil;
            posOffset.x += shake * 3.0f;
            posOffset.y -= slot.impactRecoil * 2.2f;
            rotZ = shake * 6f;
        }

        slot.rect.anchoredPosition = slot.baseAnchoredPos + posOffset;
        slot.rect.localScale = scale;
        slot.rect.localRotation = Quaternion.Euler(0f, 0f, rotZ);
    }

    private void UpdateBreakingSlot(ref MaskSlot slot, float dt, float time, int index)
    {
        slot.animTimer += dt;
        float t = Mathf.Clamp01(slot.animTimer / Mathf.Max(0.1f, breakDuration));

        if (t < 0.58f)
        {
            // 전반부: 세로 타격 섬광이 포함된 brokenMaskSprite의 실제 종횡비를 살려 강렬하게 팝업 + 진동
            float p = t / 0.58f;
            if (brokenMaskSprite != null)
            {
                slot.image.sprite = brokenMaskSprite;
                float aspect = brokenMaskSprite.rect.height / Mathf.Max(1f, brokenMaskSprite.rect.width);
                float width = slot.baseSize.x * 1.15f;
                slot.rect.sizeDelta = new Vector2(width, width * aspect);
            }

            float popScale = p < 0.35f
                ? Mathf.Lerp(1.0f, 1.22f, p / 0.35f)
                : Mathf.Lerp(1.22f, 0.78f, (p - 0.35f) / 0.65f);

            float jitterX = Mathf.Sin(time * 75f + index) * (1f - p) * 4.5f;
            float jitterY = Mathf.Cos(time * 65f + index) * (1f - p) * 3.0f;

            slot.rect.anchoredPosition = slot.baseAnchoredPos + new Vector2(jitterX, jitterY);
            slot.rect.localScale = new Vector3(popScale, popScale, 1f);
            slot.rect.localRotation = Quaternion.Euler(0f, 0f, jitterX * 2.2f);
            slot.image.color = Color.white;
        }
        else
        {
            // 후반부: 빈 마스크로 전환되며 스프링 탄성으로 제자리에 안착
            float p = (t - 0.58f) / 0.42f;
            slot.image.sprite = emptyMaskSprite;
            slot.rect.sizeDelta = slot.baseSize;

            float spring = 1f - Mathf.Exp(-6f * p) * Mathf.Cos(p * Mathf.PI * 2.2f) * 0.26f;
            slot.rect.anchoredPosition = slot.baseAnchoredPos + new Vector2(0f, Mathf.Lerp(-3f, 0f, p));
            slot.rect.localScale = new Vector3(spring, spring, 1f);
            slot.rect.localRotation = Quaternion.identity;
            slot.image.color = Color.Lerp(Color.white, new Color(0.82f, 0.85f, 0.92f, 0.88f), p);
        }

        if (t >= 1f)
        {
            slot.mode = MaskAnimMode.Idle;
            slot.animTimer = 0f;
            ApplyBaseSpriteAndSize(ref slot);
            slot.rect.localScale = Vector3.one;
            slot.rect.localRotation = Quaternion.identity;
        }
    }

    private void UpdateHealingSlot(ref MaskSlot slot, float dt)
    {
        slot.animTimer += dt;
        float t = Mathf.Clamp01(slot.animTimer / Mathf.Max(0.1f, healDuration));

        slot.image.sprite = fullMaskSprite;
        slot.rect.sizeDelta = slot.baseSize;

        // 감쇠 탄성 오버슈트 팝업 (0.35 -> 1.28 -> 0.95 -> 1.0)
        float elastic = 1f - Mathf.Exp(-7.5f * t) * Mathf.Cos(t * Mathf.PI * 2.6f) * 0.65f;
        float liftY = Mathf.Sin(t * Mathf.PI) * 5.5f * (1f - t * 0.5f);

        slot.rect.anchoredPosition = slot.baseAnchoredPos + new Vector2(0f, liftY);
        slot.rect.localScale = new Vector3(elastic, elastic, 1f);
        slot.rect.localRotation = Quaternion.identity;
        slot.image.color = Color.white;

        if (t >= 1f)
        {
            slot.mode = MaskAnimMode.Idle;
            slot.animTimer = 0f;
            slot.rect.localScale = Vector3.one;
        }
    }

    private void ApplyBaseSpriteAndSize(ref MaskSlot slot)
    {
        if (slot.image == null || slot.rect == null) return;

        Sprite targetSprite = slot.isFull ? fullMaskSprite : emptyMaskSprite;
        if (targetSprite != null && slot.image.sprite != targetSprite)
        {
            slot.image.sprite = targetSprite;
        }

        if (slot.rect.sizeDelta != slot.baseSize)
        {
            slot.rect.sizeDelta = slot.baseSize;
        }
    }
}
