using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Plays UI hover/click SFX and subtle hover scale feedback for interactive UI buttons.
/// </summary>
public class UIButtonSfx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
{
    public float hoverScale = 1.06f;
    public float scaleSpeed = 14f;
    public AudioClip hoverOverride;
    public AudioClip clickOverride;

    private Vector3 baseScale = Vector3.one;
    private bool isHovered;
    private Button cachedButton;

    void Awake()
    {
        baseScale = transform.localScale;
        cachedButton = GetComponent<Button>();
    }

    void OnDisable()
    {
        isHovered = false;
        transform.localScale = baseScale;
    }

    void Update()
    {
        Vector3 targetScale = isHovered ? baseScale * hoverScale : baseScale;
        transform.localScale = Vector3.Lerp(transform.localScale, targetScale, Time.unscaledDeltaTime * scaleSpeed);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (cachedButton != null && !cachedButton.interactable) return;
        isHovered = true;

        if (hoverOverride != null)
            AudioManager.Instance?.PlayUiClip(hoverOverride, 0.55f);
        else
            AudioManager.Instance?.PlayUiHover();
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        isHovered = false;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (cachedButton != null && !cachedButton.interactable) return;

        if (clickOverride != null)
            AudioManager.Instance?.PlayUiClip(clickOverride, 0.85f);
        else
            AudioManager.Instance?.PlayUiClick();
    }
}
