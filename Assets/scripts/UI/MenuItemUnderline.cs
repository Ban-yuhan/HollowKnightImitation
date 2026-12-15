using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

// 메뉴 항목이 선택되면 밑줄을 가리던 마스크를 중앙에서 좌우로 펼치고, 결정하면 빛이 번지는 이펙트를 낸다.
public class MenuItemUnderline : MonoBehaviour, ISelectHandler, IDeselectHandler,
    IPointerEnterHandler, IPointerClickHandler, ISubmitHandler
{
    [SerializeField] private RectTransform underlineMask;
    [SerializeField] private float fullWidth = 420f;
    [SerializeField] private float duration = 0.25f;

    [Header("Confirm Effect")]
    [SerializeField] private CanvasGroup confirmEffect;
    [SerializeField] private float confirmDuration = 0.6f;
    [SerializeField] private float confirmScale = 1.4f;

    private float progress;
    private bool isSelected;
    private Coroutine confirmRoutine;

    private void Awake()
    {
        ApplyWidth();
        confirmEffect.alpha = 0f;
    }

    public void OnSelect(BaseEventData eventData) => isSelected = true;

    public void OnDeselect(BaseEventData eventData) => isSelected = false;

    public void OnPointerEnter(PointerEventData eventData) =>
        EventSystem.current.SetSelectedGameObject(gameObject);

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left) PlayConfirm();
    }

    public void OnSubmit(BaseEventData eventData) => PlayConfirm();

    private void Update()
    {
        float target = isSelected ? 1f : 0f;
        if (progress == target) return;

        progress = Mathf.MoveTowards(progress, target, Time.unscaledDeltaTime / duration);
        ApplyWidth();
    }

    private void ApplyWidth()
    {
        float width = fullWidth * Mathf.SmoothStep(0f, 1f, progress);
        underlineMask.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
    }

    private void PlayConfirm()
    {
        if (confirmRoutine != null) StopCoroutine(confirmRoutine);
        confirmRoutine = StartCoroutine(ConfirmRoutine());
    }

    private IEnumerator ConfirmRoutine()
    {
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / confirmDuration)
        {
            float remain = (1f - t) * (1f - t);
            confirmEffect.alpha = remain;
            confirmEffect.transform.localScale = Vector3.one * Mathf.Lerp(confirmScale, 1f, remain);
            yield return null;
        }
        confirmEffect.alpha = 0f;
    }
}
