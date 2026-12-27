using System;
using System.Collections.Generic;
using UnityEngine;

public class Slash : MonoBehaviour
{
    [SerializeField]
    private int damage = 1;

    [Header("궤적 애니메이션 연출")]
    [SerializeField] private Sprite[] slashFrames;
    [SerializeField] private float visualDuration = 0.13f;
    [SerializeField] private float hitboxDuration = 0.08f;
    [SerializeField] private float startScaleMultiplier = 0.88f;
    [SerializeField] private float endScaleMultiplier = 1.08f;

    [Header("패링 (돌진해 오는 적과 검격이 맞부딪힘)")]
    [SerializeField] private Sprite[] parryFrames;
    [SerializeField] private AudioClip parrySound;
    [SerializeField] private float parryProtectTime = 0.45f;
    [SerializeField] private float parryKnockback = 2.2f;

    private PlayerMovement movement;
    private PlayerSkill playerSkill;
    private PlayerHealth playerHealth;
    private SpriteRenderer sr;
    private Collider2D hitCollider;

    private Transform followTarget;
    private Vector3 followOffset;
    private float? minWorldY;
    private Vector3 baseScale;
    private Color baseColor = Color.white;
    private float elapsed = 0f;
    private bool hitboxDisabled = false;

    private readonly HashSet<int> hitTargetIds = new HashSet<int>();
    private float knockbackForce = 1.5f;

    public static event Action OnHitSuccess;

    private void Awake()
    {
        sr = GetComponent<SpriteRenderer>();
        hitCollider = GetComponent<Collider2D>();
        baseScale = transform.localScale;
        if (sr != null)
        {
            baseColor = sr.color;
        }
    }

    private void Start()
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            movement = player.GetComponent<PlayerMovement>();
            playerSkill = player.GetComponent<PlayerSkill>();
            playerHealth = player.GetComponent<PlayerHealth>();
        }

        if (sr != null && slashFrames != null && slashFrames.Length > 0)
        {
            sr.sprite = slashFrames[0];
        }

        Destroy(gameObject, Mathf.Max(visualDuration + 0.02f, 0.05f));
    }

    /// <summary>
    /// 플레이어를 따라다니며 궤적이 자연스럽게 이어지도록 초기화한다.
    /// </summary>
    public void Initialize(Transform target, Vector3 worldOffset, bool flipVertical = false, float? minClampWorldY = null)
    {
        followTarget = target;
        followOffset = worldOffset;
        minWorldY = minClampWorldY;
        baseScale = transform.localScale;

        if (flipVertical && sr != null)
        {
            sr.flipY = !sr.flipY;
        }

        if (followTarget != null)
        {
            Vector3 pos = followTarget.position + followOffset;
            if (minWorldY.HasValue) pos.y = Mathf.Max(pos.y, minWorldY.Value);
            transform.position = pos;
        }
    }

    private void LateUpdate()
    {
        elapsed += Time.deltaTime;

        if (followTarget != null)
        {
            Vector3 pos = followTarget.position + followOffset;
            if (minWorldY.HasValue) pos.y = Mathf.Max(pos.y, minWorldY.Value);
            transform.position = pos;
        }

        if (!hitboxDisabled && elapsed >= hitboxDuration)
        {
            hitboxDisabled = true;
            if (hitCollider != null) hitCollider.enabled = false;
        }

        float t = visualDuration > 0f ? Mathf.Clamp01(elapsed / visualDuration) : 1f;

        if (sr != null)
        {
            if (slashFrames != null && slashFrames.Length > 0)
            {
                int frameIdx = Mathf.Clamp(Mathf.FloorToInt(t * slashFrames.Length), 0, slashFrames.Length - 1);
                sr.sprite = slashFrames[frameIdx];
            }

            // 끝부분(60%~100%)에서 빠르게 잔상이 흩어지듯 페이드아웃
            float alpha = t < 0.55f ? 1f : Mathf.Lerp(1f, 0f, (t - 0.55f) / 0.45f);
            Color c = baseColor;
            c.a = baseColor.a * alpha;
            sr.color = c;
        }

        float easeOut = 1f - (1f - t) * (1f - t);
        float scaleMul = Mathf.Lerp(startScaleMultiplier, endScaleMultiplier, easeOut);
        transform.localScale = baseScale * scaleMul;
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        // 적이나 가시가 아니면 무시
        if (!collision.CompareTag("Enemy") && !collision.CompareTag("ReturnThorn"))
        {
            return;
        }

        int targetId = collision.GetInstanceID();
        if (!hitTargetIds.Add(targetId))
        {
            return;
        }

        // 1. 가시(ReturnThorn)를 쳤을 때 -> 소울 충전 안 함, 포고 스파크 연출
        if (collision.CompareTag("ReturnThorn"))
        {
            if (movement != null && movement.isDownAttack)
            {
                SpawnPogoEffect(collision.ClosestPoint(transform.position), isMetallic: true);
            }
            OnHitSuccess?.Invoke();
            return;
        }

        // 2. 돌진 중인 적을 정면으로 쳤을 때 -> 피해 대신 서로 튕겨 나가고 적이 경직됨
        if (movement != null && !movement.isDownAttack &&
            collision.TryGetComponent(out AttackPlayer charger) && charger.TryParry(movement.transform.position))
        {
            PlayParry(collision.transform.position);
            return;
        }

        // 3. 적(Enemy)을 쳤을 때
        IDamageable damageable = collision.GetComponent<IDamageable>();

        if (damageable != null)
        {
            damageable.TakeDamage(damage);

            // 진짜 적을 때렸을 때만 소울 +1
            if (playerSkill != null)
            {
                playerSkill.AddSoul(1);
            }

            if (movement != null && movement.isDownAttack)
            {
                SpawnPogoEffect(collision.ClosestPoint(transform.position), isMetallic: false);
            }
            else if (movement != null)
            {
                movement.HitSucess = true;
                float dirX = collision.transform.position.x - transform.position.x > 0 ? -1 : 1;
                movement.ApplyKnockback(knockbackForce * dirX);
            }

            OnHitSuccess?.Invoke();
        }
    }

    private void SpawnPogoEffect(Vector3 contactPoint, bool isMetallic)
    {
        Color sparkColor = isMetallic
            ? new Color(0.95f, 0.98f, 1f, 1f)
            : new Color(1f, 0.96f, 0.88f, 0.95f);

        if (parryFrames != null && parryFrames.Length > 0)
        {
            // 중심 충격 섬광
            OneShotVfx.Spawn(
                parryFrames,
                contactPoint,
                UnityEngine.Random.Range(-18f, 18f),
                Vector2.one * 0.42f,
                Vector2.one * (isMetallic ? 1.15f : 0.95f),
                0.15f,
                sparkColor,
                6);

            // 할로우 나이트 포고 특유의 대각선 튕김 스파크 2줄기
            for (int i = -1; i <= 1; i += 2)
            {
                Vector2 vel = new Vector2(i * UnityEngine.Random.Range(3.2f, 5.4f), UnityEngine.Random.Range(2.4f, 4.2f));
                OneShotVfx.Spawn(
                    parryFrames,
                    contactPoint,
                    i * 35f,
                    new Vector2(0.32f, 0.14f),
                    new Vector2(0.08f, 0.04f),
                    0.18f,
                    sparkColor,
                    6,
                    vel);
            }
        }
        else if (slashFrames != null && slashFrames.Length > 0)
        {
            OneShotVfx.Spawn(
                new[] { slashFrames[0] },
                contactPoint,
                UnityEngine.Random.Range(-25f, 25f),
                Vector2.one * 0.25f,
                Vector2.one * 0.55f,
                0.12f,
                sparkColor,
                6);
        }

        if (Camera.main != null)
        {
            if (isMetallic && parrySound != null)
            {
                AudioSource.PlayClipAtPoint(parrySound, Camera.main.transform.position, 0.7f);
            }
            if (Camera.main.TryGetComponent(out CameraFollow2D cameraFollow))
            {
                cameraFollow.TriggerShake(0.06f, 0.06f);
            }
        }
    }

    private void PlayParry(Vector3 enemyPosition)
    {
        Vector3 playerPosition = movement.transform.position;
        float dirX = enemyPosition.x >= playerPosition.x ? -1f : 1f;
        movement.HitSucess = true;
        movement.ApplyKnockback(parryKnockback * dirX);
        if (playerHealth != null) playerHealth.ProtectFor(parryProtectTime);

        Vector3 sparkPosition = Vector3.Lerp(playerPosition, enemyPosition, 0.6f);
        OneShotVfx.Spawn(parryFrames, sparkPosition, UnityEngine.Random.Range(-25f, 25f), Vector2.one * 0.7f, Vector2.one * 1.5f, 0.25f, Color.white, 5);

        if (Camera.main != null)
        {
            if (parrySound != null) AudioSource.PlayClipAtPoint(parrySound, Camera.main.transform.position);
            if (Camera.main.TryGetComponent(out CameraFollow2D cameraFollow)) cameraFollow.TriggerShake(0.12f, 0.14f);
        }
    }
}
