using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(Selectable))]
public class UIAudioFeedback : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler, ISelectHandler, ISubmitHandler
{
    [Header("Nombres en SoundList (Opcional hasta que agregues sonidos UI)")]
    [SerializeField] private string hoverSound = "UI_Hover";
    [SerializeField] private string clickSound = "UI_Click";

    public void OnPointerEnter(PointerEventData eventData) => PlayHover();
    public void OnSelect(BaseEventData eventData) => PlayHover();
    public void OnPointerClick(PointerEventData eventData) => PlayClick();
    public void OnSubmit(BaseEventData eventData) => PlayClick();

    private void PlayHover()
    {
        if (SoundList.Instance != null) SoundList.Instance.PlaySound(hoverSound);
    }

    private void PlayClick()
    {
        if (SoundList.Instance != null) SoundList.Instance.PlaySound(clickSound);
    }
}