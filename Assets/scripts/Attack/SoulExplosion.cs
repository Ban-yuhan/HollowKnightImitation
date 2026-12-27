using System.Collections.Generic;
using UnityEngine;

public class SoulExplosion : MonoBehaviour
{
    [SerializeField] private int damage = 10;
    [SerializeField] private float duration = 0.42f;

    [Header("울부짖는 영혼(Howling Wraiths) 애니메이션 / 이펙트")]
    [SerializeField] private Sprite[] explosionFrames;
    [SerializeField] private Sprite[] ringFrames;
    [SerializeField] private Sprite[] wispFrames;
    [SerializeField] private int hitTicks = 3;

    private SpriteRenderer sr;
    private Collider2D hitCollider;
    private Vector3 baseScale;
    private Vector3 startPos;
    private float elapsed = 0f;
    private float tickTimer = 0f;
    private int ticksFired = 0;
    private float wispTimer = 0f;
    private readonly List<IDamageable> enemiesInRange = new List<IDamageable>();
    private readonly Dictionary<IDamageable, int> enemyHitCounts = new Dictionary<IDamageable, int>();
    private static readonly Color WraithTint = new Color(0.94f, 0.97f, 1f, 1f);

    private void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        hitCollider = GetComponent<Collider2D>();
        baseScale = transform.localScale;
        if (sr != null) sr.sortingOrder = Mathf.Max(sr.sortingOrder, 5);
    }

    private void Start()
    {
        startPos = transform.position;
        duration = Mathf.Max(duration, 0.38f);

        if (sr != null && explosionFrames != null && explosionFrames.Length > 0)
        {
            sr.sprite = explosionFrames[0];
        }

        int order = sr != null ? sr.sortingOrder + 1 : 6;
        if (ringFrames != null && ringFrames.Length > 0)
        {
            OneShotVfx.Spawn(ringFrames, startPos + Vector3.down * 0.45f, 0f, new Vector2(0.85f, 0.32f), new Vector2(2.6f, 0.85f), 0.28f, WraithTint, order);
        }

        if (Camera.main != null && Camera.main.TryGetComponent(out CameraFollow2D cam))
        {
            cam.TriggerShake(0.22f, 0.2f);
        }

        Destroy(gameObject, duration + 0.03f);
    }

    private void Update()
    {
        float dt = Time.deltaTime;
        elapsed += dt;
        float t = Mathf.Clamp01(elapsed / duration);

        // 위로 솟구치며 팽창하는 울부짖는 영혼 실루엣
        float easeOut = 1f - (1f - t) * (1f - t);
        transform.position = startPos + Vector3.up * Mathf.Lerp(-0.15f, 0.65f, easeOut);
        transform.localScale = new Vector3(
            baseScale.x * Mathf.Lerp(0.72f, 1.38f, easeOut),
            baseScale.y * Mathf.Lerp(0.58f, 1.48f, easeOut),
            baseScale.z);

        if (sr != null)
        {
            if (explosionFrames != null && explosionFrames.Length > 0)
            {
                int frameIdx = Mathf.Clamp(Mathf.FloorToInt(t * explosionFrames.Length), 0, explosionFrames.Length - 1);
                sr.sprite = explosionFrames[frameIdx];
            }

            float alpha = t < 0.65f ? 1f : Mathf.Lerp(1f, 0f, (t - 0.65f) / 0.35f);
            sr.color = new Color(WraithTint.r, WraithTint.g, WraithTint.b, alpha);
        }

        // 상승하는 영혼 입자
        wispTimer += dt;
        if (wispTimer >= 0.035f && wispFrames != null && wispFrames.Length > 0 && t < 0.78f)
        {
            wispTimer = 0f;
            Vector3 p = startPos + new Vector3(Random.Range(-1.35f, 1.35f), Random.Range(-0.25f, 1.15f), 0f);
            Vector2 v = new Vector2(Random.Range(-0.9f, 0.9f), Random.Range(3.5f, 7.0f));
            OneShotVfx.Spawn(wispFrames, p, 0f, Vector2.one * Random.Range(0.2f, 0.42f), Vector2.zero, 0.28f, WraithTint, sr != null ? sr.sortingOrder + 1 : 6, v);
        }

        // 할로우 나이트 고증: 울부짖는 영혼 다단 히트 (첫 진입 타격 포함 최대 hitTicks=3회)
        float tickInterval = (duration * 0.72f) / Mathf.Max(1, hitTicks);
        tickTimer += dt;
        if (ticksFired < hitTicks - 1 && tickTimer >= tickInterval)
        {
            tickTimer -= tickInterval;
            ticksFired++;
            ApplyTickDamage();
        }
    }

    private void ApplyTickDamage()
    {
        int perTickDamage = Mathf.Max(1, Mathf.RoundToInt((float)damage / Mathf.Max(1, hitTicks)));
        for (int i = enemiesInRange.Count - 1; i >= 0; i--)
        {
            IDamageable target = enemiesInRange[i];
            if (target == null || (target is Object unityObj && unityObj == null))
            {
                enemiesInRange.RemoveAt(i);
                continue;
            }
            TryDamageTarget(target, perTickDamage);
        }
    }

    private void TryDamageTarget(IDamageable target, int amount)
    {
        enemyHitCounts.TryGetValue(target, out int count);
        if (count >= hitTicks) return;
        enemyHitCounts[target] = count + 1;
        target.TakeDamage(amount);
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision == null || !collision.CompareTag("Enemy")) return;

        IDamageable damageable = collision.GetComponent<IDamageable>();
        if (damageable != null && !enemiesInRange.Contains(damageable))
        {
            enemiesInRange.Add(damageable);
            int firstHit = Mathf.Max(1, Mathf.RoundToInt((float)damage / Mathf.Max(1, hitTicks)));
            TryDamageTarget(damageable, firstHit);
        }
    }

    private void OnTriggerExit2D(Collider2D collision)
    {
        if (collision == null) return;
        IDamageable damageable = collision.GetComponent<IDamageable>();
        if (damageable != null)
        {
            enemiesInRange.Remove(damageable);
        }
    }
}
