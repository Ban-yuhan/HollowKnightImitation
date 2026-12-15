using UnityEngine;

// 스프라이트 프레임을 한 번 재생하며 커지고 사라지는 일회용 이펙트
public class OneShotVfx : MonoBehaviour
{
    private SpriteRenderer sr;
    private Sprite[] frames;
    private Color color;
    private Vector3 startScale;
    private Vector3 endScale;
    private Vector3 velocity;
    private float duration;
    private float elapsed;

    public static OneShotVfx Spawn(Sprite[] frames, Vector3 position, float angle, Vector2 startScale, Vector2 endScale,
        float duration, Color color, int sortingOrder, Vector2 velocity = default)
    {
        if (frames == null || frames.Length == 0) return null;

        GameObject obj = new GameObject("OneShotVfx");
        obj.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, angle));

        OneShotVfx vfx = obj.AddComponent<OneShotVfx>();
        vfx.sr = obj.AddComponent<SpriteRenderer>();
        vfx.sr.sortingOrder = sortingOrder;
        vfx.frames = frames;
        vfx.color = color;
        vfx.startScale = new Vector3(startScale.x, startScale.y, 1f);
        vfx.endScale = new Vector3(endScale.x, endScale.y, 1f);
        vfx.velocity = velocity;
        vfx.duration = Mathf.Max(0.01f, duration);
        vfx.Apply(0f);
        return vfx;
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        float t = elapsed / duration;
        if (t >= 1f)
        {
            Destroy(gameObject);
            return;
        }

        transform.position += velocity * Time.deltaTime;
        Apply(t);
    }

    private void Apply(float t)
    {
        sr.sprite = frames[Mathf.Min((int)(t * frames.Length), frames.Length - 1)];

        float easeOut = 1f - (1f - t) * (1f - t);
        transform.localScale = Vector3.Lerp(startScale, endScale, easeOut);

        Color c = color;
        c.a *= 1f - t * t;
        sr.color = c;
    }
}
