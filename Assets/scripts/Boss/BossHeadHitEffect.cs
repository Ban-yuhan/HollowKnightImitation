using System.Collections;
using UnityEngine;

/// <summary>
/// False Knight 그로기 상태에서 구더기 머리를 타격할 때 발생하는
/// 할로우 나이트 스타일의 주황/백색 스플래시 + 섬광 + 짧은 히트스톱 이펙트.
/// </summary>
public class BossHeadHitEffect : MonoBehaviour
{
    [SerializeField] private Sprite flashSprite;     // 중심 히트 섬광 스프라이트
    [SerializeField] private Sprite dropletSprite;   // 튀는 체액/에너지 입자 스프라이트
    [SerializeField] private Vector2 headLocalOffset = new Vector2(1.05f, -0.35f);
    [SerializeField] private int dropletCount = 10;
    [SerializeField] private float hitStopDuration = 0.045f;

    private Coroutine hitStopRoutine;
    private bool isHitStopping = false;
    private float savedTimeScale = 1f;

    private void OnDisable()
    {
        if (isHitStopping)
        {
            Time.timeScale = savedTimeScale > 0.1f ? savedTimeScale : 1f;
            isHitStopping = false;
        }
    }

    public void PlayHeadHit(float facingSign)
    {
        Vector3 worldPos = transform.position + new Vector3(headLocalOffset.x * facingSign, headLocalOffset.y, 0f);

        SpawnCenterFlash(worldPos);
        SpawnDroplets(worldPos, facingSign);

        if (hitStopRoutine != null) StopCoroutine(hitStopRoutine);
        hitStopRoutine = StartCoroutine(HitStopRoutine());
    }

    private void SpawnCenterFlash(Vector3 pos)
    {
        Sprite s = flashSprite != null ? flashSprite : dropletSprite;
        if (s == null) return;

        GameObject obj = new GameObject("BossHeadHitFlash");
        obj.transform.position = pos;
        obj.transform.localScale = Vector3.one * 0.9f;

        SpriteRenderer sr = obj.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        sr.sortingOrder = 6;
        sr.color = new Color(1f, 0.88f, 0.55f, 0.95f);

        SimpleParticleMover mover = obj.AddComponent<SimpleParticleMover>();
        mover.Launch(Vector2.zero, 0f, 0.16f, 240f);
    }

    private void SpawnDroplets(Vector3 pos, float facingSign)
    {
        Sprite s = dropletSprite != null ? dropletSprite : flashSprite;
        if (s == null) return;

        for (int i = 0; i < dropletCount; i++)
        {
            GameObject drop = new GameObject("BossHeadSplash");
            drop.transform.position = pos + (Vector3)(Random.insideUnitCircle * 0.18f);
            float scale = Random.Range(0.32f, 0.68f);
            drop.transform.localScale = Vector3.one * scale;

            SpriteRenderer sr = drop.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.sortingOrder = 5;
            // 할로우 나이트 구더기/감염체 특유의 연주황 + 밝은 흰빛 혼합
            sr.color = (i % 3 == 0)
                ? new Color(1f, 0.96f, 0.85f, 0.95f)
                : new Color(1f, 0.56f, 0.14f, 0.95f);

            float angle = Random.Range(15f, 165f) * Mathf.Deg2Rad;
            float speed = Random.Range(3.5f, 8.5f);
            Vector2 vel = new Vector2(Mathf.Cos(angle) * speed * (Random.value > 0.35f ? facingSign : -facingSign), Mathf.Sin(angle) * speed);

            SimpleParticleMover mover = drop.AddComponent<SimpleParticleMover>();
            mover.Launch(vel, 18f, Random.Range(0.24f, 0.42f), Random.Range(-300f, 300f));
        }
    }

    private IEnumerator HitStopRoutine()
    {
        if (!isHitStopping)
        {
            savedTimeScale = Time.timeScale > 0.1f ? Time.timeScale : 1f;
            isHitStopping = true;
        }
        Time.timeScale = 0.08f;
        yield return new WaitForSecondsRealtime(hitStopDuration);
        Time.timeScale = savedTimeScale > 0.1f ? savedTimeScale : 1f;
        isHitStopping = false;
        hitStopRoutine = null;
    }
}
