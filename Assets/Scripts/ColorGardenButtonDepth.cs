using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

internal sealed class ColorGardenButtonDepth : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    private Shadow depth;
    private Button button;

    private void Awake()
    {
        if (depth == null) Bind(GetComponent<Shadow>());
    }

    public void Bind(Shadow shadow)
    {
        depth = shadow;
        button = GetComponent<Button>();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (depth != null && eventData.button == PointerEventData.InputButton.Left && button.IsInteractable())
            depth.effectDistance = new Vector2(0, -2f);
    }

    public void OnPointerUp(PointerEventData eventData) => ResetDepth();
    private void OnDisable() => ResetDepth();

    private void ResetDepth()
    {
        if (depth != null) depth.effectDistance = new Vector2(0, -8f);
    }
}
