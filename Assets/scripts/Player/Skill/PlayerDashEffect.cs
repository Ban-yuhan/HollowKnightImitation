using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 대시(C 키) 시 할로우나이트 스타일의 출발 바람 폭발(Burst), 속도 잔상(Streak),
/// 그리고 나이트의 반투명 잔상(Afterimage)을 연출하는 컴포넌트.
/// </summary>
public class PlayerDashEffect : MonoBehaviour
{
    [Header("참조")]
    [SerializeField] private PlayerSkill skill;
    [SerializeField] private SpriteRenderer playerRenderer;

    [Header("아틀라스 대시 이펙트 스프라이트")]
    [SerializeField] private Sprite[] dashBurstSprites;   // 출발 충격파 (#240, #107, #241)
    [SerializeField] private Sprite[] dashStreakSprites;  // 대시 바람 궤적 (#28, #29, #15)

    [Header("연출 수치")]
    [SerializeField] private float burstDuration = 0.18f;
    [SerializeField] private float burstScale = 0.62f;
    [SerializeField] private float burstBackOffset = 0.55f;
    [SerializeField] private float streakScale = 0.58f;
    [SerializeField] private float streakBackOffset = 0.52f;
    [SerializeField] private float streakFrameRate = 20f;
    [SerializeField] private float afterimageInterval = 0.036f;
    [SerializeField] private float afterimageLifetime = 0.16f;
    [SerializeField] private Color afterimageColor = new Color(0.82f, 0.90f, 1f, 0.45f);

    private SpriteRenderer streakRenderer;
    private float streakTime = 0f;
    private float afterimageTimer = 0f;
    private float currentDashDir = 1f;
    private bool wasDashing = false;

    private sealed class TempVfx
    {
        public GameObject obj;
        public SpriteRenderer sr;
        public Sprite[] frames;
        public float timer;
        public float duration;
        public Vector3 startScale;
        public Vector3 endScale;
        public Color baseColor;
    }

    private readonly List<TempVfx> activeVfx = new List<TempVfx>();

    private void Awake()
    {
        if (skill == null) skill = GetComponent<PlayerSkill>();
        if (playerRenderer == null) playerRenderer = GetComponent<SpriteRenderer>();

        CreateStreakLayer();
    }

    private void OnEnable()
    {
        if (skill != null)
        {
            skill.OnDashStarted += HandleDashStarted;
        }
    }

    private void OnDisable()
    {
        if (skill != null)
        {
            skill.OnDashStarted -= HandleDashStarted;
        }
    }

    private void OnDestroy()
    {
        for (int i = 0; i < activeVfx.Count; i++)
        {
            if (activeVfx[i].obj != null) Destroy(activeVfx[i].obj);
        }
        activeVfx.Clear();
    }

    private void CreateStreakLayer()
    {
        GameObject obj = new GameObject("DashStreakEffect");
        obj.transform.SetParent(transform, false);
        streakRenderer = obj.AddComponent<SpriteRenderer>();
        if (playerRenderer != null)
        {
            streakRenderer.sortingLayerID = playerRenderer.sortingLayerID;
            streakRenderer.sortingOrder = playerRenderer.sortingOrder - 1;
        }
        streakRenderer.enabled = false;
    }

    private void HandleDashStarted(float dir)
    {
        currentDashDir = dir >= 0f ? 1f : -1f;
        streakTime = 0f;
        afterimageTimer = 0f;

        SpawnDashBurst(currentDashDir);
        SpawnAfterimage();
    }

    private void SpawnDashBurst(float dir)
    {
        if (dashBurstSprites == null || dashBurstSprites.Length == 0) return;

        GameObject obj = new GameObject("DashBurstVFX");
        obj.transform.position = transform.position + new Vector3(-dir * burstBackOffset, -0.05f, 0f);
        // 원본 #240/#107/#241은 오른쪽으로 뻗는 형태이므로 진행 방향 반대로 향하게 정렬
        float flipSign = dir >= 0f ? 1f : -1f;
        Vector3 startScale = new Vector3(flipSign * burstScale * 0.9f, burstScale * 0.9f, 1f);
        Vector3 endScale = new Vector3(flipSign * burstScale * 1.25f, burstScale * 1.08f, 1f);
        obj.transform.localScale = startScale;

        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = dashBurstSprites[0];
        if (playerRenderer != null)
        {
            sr.sortingLayerID = playerRenderer.sortingLayerID;
            sr.sortingOrder = playerRenderer.sortingOrder + 1;
        }

        activeVfx.Add(new TempVfx
        {
            obj = obj,
            sr = sr,
            frames = dashBurstSprites,
            timer = 0f,
            duration = burstDuration,
            startScale = startScale,
            endScale = endScale,
            baseColor = new Color(0.95f, 0.98f, 1f, 0.95f)
        });
    }

    private void SpawnAfterimage()
    {
        if (playerRenderer == null || playerRenderer.sprite == null) return;

        GameObject obj = new GameObject("DashAfterimage");
        obj.transform.position = transform.position;
        obj.transform.localScale = transform.lossyScale;

        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = playerRenderer.sprite;
        sr.flipX = playerRenderer.flipX;
        sr.flipY = playerRenderer.flipY;
        sr.sortingLayerID = playerRenderer.sortingLayerID;
        sr.sortingOrder = playerRenderer.sortingOrder - 2;
        sr.color = afterimageColor;

        activeVfx.Add(new TempVfx
        {
            obj = obj,
            sr = sr,
            frames = null,
            timer = 0f,
            duration = afterimageLifetime,
            startScale = obj.transform.localScale,
            endScale = obj.transform.localScale * 0.96f,
            baseColor = afterimageColor
        });
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        bool isDashing = skill != null && skill.isDash;

        if (isDashing)
        {
            streakTime += dt;
            afterimageTimer += dt;

            if (afterimageTimer >= afterimageInterval)
            {
                afterimageTimer = 0f;
                SpawnAfterimage();
            }

            UpdateStreakLayer(true);
        }
        else if (wasDashing)
        {
            UpdateStreakLayer(false);
        }

        wasDashing = isDashing;
        UpdateTempVfx(dt);
    }

    private void UpdateStreakLayer(bool visible)
    {
        if (streakRenderer == null) return;

        if (!visible || dashStreakSprites == null || dashStreakSprites.Length == 0)
        {
            streakRenderer.enabled = false;
            return;
        }

        streakRenderer.enabled = true;
        int idx = Mathf.FloorToInt(streakTime * streakFrameRate) % dashStreakSprites.Length;
        streakRenderer.sprite = dashStreakSprites[idx];

        streakRenderer.transform.localPosition = new Vector3(-currentDashDir * streakBackOffset, -0.05f, 0f);
        streakRenderer.transform.localScale = new Vector3(currentDashDir * streakScale, streakScale, 1f);

        float fade = Mathf.Clamp01(1f - streakTime * 3.2f);
        streakRenderer.color = new Color(0.92f, 0.96f, 1f, 0.85f * Mathf.Max(0.25f, fade));
    }

    private void UpdateTempVfx(float dt)
    {
        for (int i = activeVfx.Count - 1; i >= 0; i--)
        {
            TempVfx vfx = activeVfx[i];
            if (vfx.obj == null || vfx.sr == null)
            {
                activeVfx.RemoveAt(i);
                continue;
            }

            vfx.timer += dt;
            float t = vfx.duration > 0f ? vfx.timer / vfx.duration : 1f;
            if (t >= 1f)
            {
                Destroy(vfx.obj);
                activeVfx.RemoveAt(i);
                continue;
            }

            if (vfx.frames != null && vfx.frames.Length > 0)
            {
                int idx = Mathf.Clamp(Mathf.FloorToInt(t * vfx.frames.Length), 0, vfx.frames.Length - 1);
                vfx.sr.sprite = vfx.frames[idx];
            }

            float easeOut = 1f - (1f - t) * (1f - t);
            vfx.obj.transform.localScale = Vector3.Lerp(vfx.startScale, vfx.endScale, easeOut);

            Color c = vfx.baseColor;
            c.a = vfx.baseColor.a * (1f - easeOut);
            vfx.sr.color = c;
        }
    }
}
