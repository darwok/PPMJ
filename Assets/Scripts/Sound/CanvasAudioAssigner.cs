using UnityEngine;
using UnityEngine.UI;

public class CanvasAudioAssigner : MonoBehaviour
{
    private void Awake()
    {
        Button[] allButtons = GetComponentsInChildren<Button>(true);
        foreach (var btn in allButtons)
        {
            if (btn.GetComponent<UIAudioFeedback>() == null)
            {
                btn.gameObject.AddComponent<UIAudioFeedback>();
            }
        }
    }
}