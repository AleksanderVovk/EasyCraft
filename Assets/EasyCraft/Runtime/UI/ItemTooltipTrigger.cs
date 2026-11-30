using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace EasyCraft
{
    public sealed class ItemTooltipTrigger
        : MonoBehaviour,
            IPointerEnterHandler,
            IPointerExitHandler
    {
        GameHud hud;
        Func<string> description;

        public void Bind(GameHud hud, Func<string> description)
        {
            this.hud = hud;
            this.description = description;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (hud)
                hud.ShowTooltip(description?.Invoke());
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            if (hud)
                hud.ShowTooltip(null);
        }

        void OnDisable()
        {
            if (hud)
                hud.ShowTooltip(null);
        }
    }
}
