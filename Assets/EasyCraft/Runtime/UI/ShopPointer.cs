using UnityEngine;
using UnityEngine.EventSystems;

namespace EasyCraft
{
    public sealed class ShopPointer : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public bool Hovered { get; private set; }

        public void OnPointerEnter(PointerEventData data) => Hovered = true;

        public void OnPointerExit(PointerEventData data) => Hovered = false;

        void OnDisable() => Hovered = false;
    }
}
