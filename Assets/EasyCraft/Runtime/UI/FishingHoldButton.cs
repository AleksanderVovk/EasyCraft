using UnityEngine;
using UnityEngine.EventSystems;

namespace EasyCraft
{
    public sealed class FishingHoldButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        internal FishingSystem Fishing;

        public void OnPointerDown(PointerEventData e) => Fishing?.Hold(true);

        public void OnPointerUp(PointerEventData e) => Fishing?.Hold(false);

        void OnDisable() => Fishing?.Hold(false);
    }
}
