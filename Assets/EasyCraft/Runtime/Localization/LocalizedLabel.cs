using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Components;

namespace EasyCraft
{
    [DisallowMultipleComponent]
    public sealed class LocalizedLabel : MonoBehaviour
    {
        LocalizeStringEvent localize;
        TMP_Text target;
        string currentKey;

        internal void SetKey(TMP_Text label, string key, string initial)
        {
            target = label;
            if (!localize)
            {
                localize = gameObject.AddComponent<LocalizeStringEvent>();
                localize.OnUpdateString.AddListener(Apply);
            }
            if (currentKey == key && localize.enabled)
                return;
            currentKey = key;
            localize.StringReference = new LocalizedString(GameText.TableName, key);
            localize.enabled = true;
            target.text = GameText.Get(key);
            localize.RefreshString();
        }

        void Apply(string value)
        {
            if (!target)
                return;
            target.text = value;
            target.SetVerticesDirty();
            if (target.transform.parent is RectTransform parent)
                UnityEngine.UI.LayoutRebuilder.MarkLayoutForRebuild(parent);
        }

        internal void Unbind()
        {
            currentKey = null;
            if (localize)
                localize.enabled = false;
        }

        void OnDestroy()
        {
            if (localize)
                localize.OnUpdateString.RemoveListener(Apply);
        }
    }
}
