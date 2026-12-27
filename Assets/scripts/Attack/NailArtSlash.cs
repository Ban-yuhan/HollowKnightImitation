using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 할로우 나이트 3대 대못 기술(Great Slash, Cyclone Slash, Dash Slash)의
/// 히트박스 판정 및 궤적 이펙트를 구동하는 공용 컴포넌트.
/// </summary>
public class NailArtSlash : MonoBehaviour
{
    public enum ArtType { GreatSlash, CycloneSlash, DashSlash }

    private ArtType artType;
    private int damage;
    private float duration;
    private float hitInterval;
    private Transform followTarget;
    private Vector3 followOffset;
    private Sprite[] frames;
    private SpriteRenderer sr;
    private Collider2D hitCollider;
    private PlayerSkill playerSkill;

    private float elapsed = 0f;
    private float hitCycleTimer = 0f;
    private Vector3 baseScale;
    private Color baseColor = Color.white;
    private readonly HashSet<int> hitIds = new HashSet<int>();

    public void Initialize(
        ArtType type,
        Transform target,
        Vector3 offset,
        float facingDir,
        Sprite[] animFrames,
        int hitDamage,
        float totalDuration,
        Vector2 boxSize,
        Vector3 scale,
        PlayerSkill skillRef)
    {
        artType = type;
        followTarget = target;
        followOffset = offset;
        frames = animFrames;
        damage = hitDamage;
        duration = Mathf.Max(0.1f, totalDuration);
        hitInterval = type == ArtType.CycloneSlash ? 0.14f : 99f;
        playerSkill = skillRef;

        transform.localScale = new Vector3(facingDir * Mathf.Abs(scale.x), scale.y, 1f);
        baseScale = transform.localScale;

        sr = gameObject.AddComponent<SpriteRenderer>();
        if (frames != null && frames.Length > 0) sr.sprite = frames[0];
        sr.flipX = type != ArtType.DashSlash;
        sr.sortingOrder = 4;
        baseColor = type == ArtType.GreatSlash
            ? new Color(1f, 0.98f, 0.88f, 1f)
            : new Color(0.92f, 0.97f, 1f, 1f);
        sr.color = baseColor;

        BoxCollider2D col = gameObject.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.size = boxSize;
        hitCollider = col;

        if (followTarget != null) transform.position = followTarget.position + followOffset;
        Destroy(gameObject, duration + 0.03f);
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        elapsed += dt;

        if (followTarget != null)
        {
            transform.position = followTarget.position + followOffset;
        }

        if (artType == ArtType.CycloneSlash)
        {
            hitCycleTimer += dt;
            if (hitCycleTimer >= hitInterval)
            {
                hitCycleTimer = 0f;
                hitIds.Clear();
                if (sr != null) sr.flipX = !sr.flipX;
            }
        }
        else if (elapsed >= duration * 0.65f && hitCollider != null)
        {
            hitCollider.enabled = false;
        }

        float t = Mathf.Clamp01(elapsed / duration);

        if (sr != null)
        {
            if (frames != null && frames.Length > 0)
            {
                int idx = artType == ArtType.CycloneSlash
                    ? Mathf.FloorToInt(elapsed * 20f) % frames.Length
                    : Mathf.Clamp(Mathf.FloorToInt(t * frames.Length), 0, frames.Length - 1);
                sr.sprite = frames[idx];
            }

            float alpha = t < 0.65f ? 1f : Mathf.Lerp(1f, 0f, (t - 0.65f) / 0.35f);
            Color c = baseColor;
            c.a = alpha;
            sr.color = c;
        }

        if (artType != ArtType.CycloneSlash)
        {
            float easeOut = 1f - (1f - t) * (1f - t);
            transform.localScale = baseScale * Mathf.Lerp(0.86f, 1.12f, easeOut);
        }
    }

    private void OnTriggerStay2D(Collider2D collision)
    {
        TryDealHit(collision);
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        TryDealHit(collision);
    }

    private void TryDealHit(Collider2D collision)
    {
        if (!collision.CompareTag("Enemy")) return;

        int id = collision.GetInstanceID();
        if (!hitIds.Add(id)) return;

        IDamageable damageable = collision.GetComponent<IDamageable>();
        if (damageable == null) damageable = collision.GetComponentInParent<IDamageable>();
        if (damageable != null)
        {
            damageable.TakeDamage(damage);
            if (playerSkill != null) playerSkill.AddSoul(1);
        }
    }
}
