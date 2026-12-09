using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Button))]
public class ButtonHoverSound : MonoBehaviour, IPointerEnterHandler
{
    [SerializeField] private string clipName;

    private Button button;

    private void Awake() => button = GetComponent<Button>();

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (button.isActiveAndEnabled && button.IsInteractable() && !string.IsNullOrWhiteSpace(clipName))
            AudioManager.Instance.PlaySFX(clipName);
    }
}
