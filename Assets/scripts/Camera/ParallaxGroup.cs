using UnityEngine;

// 자식 배경들을 카메라 이동에 맞춰 느리게(원경) 또는 빠르게(전경, 음수) 움직인다.
// 각 자식은 카메라가 바로 앞에 왔을 때 배치된 위치에 놓인다.
[DefaultExecutionOrder(100)]
public class ParallaxGroup : MonoBehaviour
{
    [Range(-0.5f, 1f)]
    [SerializeField] private float factor = 0.3f;

    private Transform cam;
    private Transform[] items;
    private Vector3[] homes;

    private void Start()
    {
        cam = Camera.main.transform;
        items = new Transform[transform.childCount];
        homes = new Vector3[items.Length];
        for (int i = 0; i < items.Length; i++)
        {
            items[i] = transform.GetChild(i);
            homes[i] = items[i].position;
        }
    }

    private void LateUpdate()
    {
        Vector3 camPos = cam.position;
        for (int i = 0; i < items.Length; i++)
        {
            Vector3 home = homes[i];
            items[i].position = new Vector3(
                home.x + (camPos.x - home.x) * factor,
                home.y + (camPos.y - home.y) * factor,
                home.z);
        }
    }
}
