using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace EasyCraft
{
    public sealed partial class GameHud
    {
        const int MaxVisibleNotifications = 4;
        const int MaxPendingNotifications = 4;
        const float NotificationEnter = .22f;
        const float NotificationHold = 3f;
        const float NotificationExit = .22f;

        sealed class Notification
        {
            public UnityEngine.UI.LayoutElement Row;
            public RectTransform Panel;
            public CanvasGroup Fade;
            public TextMeshProUGUI Text;
            public float Height,
                ShownAt,
                HideAt;
        }

        RectTransform notificationStack;
        readonly List<Notification> notifications = new List<Notification>(MaxVisibleNotifications);
        readonly Stack<Notification> notificationPool = new Stack<Notification>(
            MaxVisibleNotifications
        );
        readonly Queue<string> pendingNotifications = new Queue<string>(MaxPendingNotifications);

        void BuildNotifications()
        {
            var root = new GameObject("Notifications", typeof(RectTransform), typeof(Canvas));
            root.transform.SetParent(transform, false);
            notificationStack = (RectTransform)root.transform;
            Place(
                notificationStack,
                new Vector2(.5f, 1),
                new Vector2(0, -86),
                new Vector2(460, 368)
            );
            var overlay = root.GetComponent<Canvas>();
            overlay.overrideSorting = true;
            overlay.sortingOrder = 1;

            var layout = root.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            player.NotificationRaised += ShowNotification;
        }

        void ShowNotification(string text)
        {
            if (text != GameText.Get(EasyCraftGame.WorldSavedNotice))
                return;
            float now = Time.unscaledTime;
            if (pendingNotifications.Count == 0 && notifications.Count > 0)
            {
                var latest = notifications[notifications.Count - 1];
                if (now < latest.HideAt && latest.Text.text == text)
                {
                    latest.HideAt = now + NotificationHold;
                    return;
                }
            }

            if (notifications.Count < MaxVisibleNotifications && pendingNotifications.Count == 0)
            {
                DisplayNotification(text, now);
                return;
            }

            if (pendingNotifications.Count == MaxPendingNotifications)
                pendingNotifications.Dequeue();
            pendingNotifications.Enqueue(text);
        }

        Notification CreateNotification()
        {
            var row = new GameObject(
                "Notification Row",
                typeof(RectTransform),
                typeof(UnityEngine.UI.LayoutElement)
            );
            row.transform.SetParent(notificationStack, false);
            var background = Flat(row.transform, new Color32(20, 23, 26, 240));
            var panel = background.rectTransform;
            panel.anchorMin = new Vector2(0, 1);
            panel.anchorMax = new Vector2(1, 1);
            panel.pivot = new Vector2(.5f, 1);
            var fade = background.gameObject.AddComponent<CanvasGroup>();
            fade.blocksRaycasts = fade.interactable = false;
            var label = Label(panel, "", 17, cream);
            label.alignment = TextAlignmentOptions.Center;
            label.richText = false;
            label.overflowMode = TextOverflowModes.Ellipsis;
            Stretch(label.rectTransform, 8);
            return new Notification
            {
                Row = row.GetComponent<UnityEngine.UI.LayoutElement>(),
                Panel = panel,
                Fade = fade,
                Text = label,
            };
        }

        void DisplayNotification(string text, float now)
        {
            var notice = notificationPool.Count > 0 ? notificationPool.Pop() : CreateNotification();
            GameText.Set(notice.Text, text);
            notice.ShownAt = now;
            notice.HideAt = now + NotificationEnter + NotificationHold;
            SizeNotification(notice);
            notice.Fade.alpha = 0;
            notice.Panel.anchoredPosition = new Vector2(0, 8);
            notice.Row.preferredHeight = 0;
            notice.Row.transform.SetAsLastSibling();
            notice.Row.gameObject.SetActive(true);
            notifications.Add(notice);
        }

        void SizeNotification(Notification notice)
        {
            float textWidth = Mathf.Max(1, notificationStack.rect.width - 16);
            float height = notice.Text.GetPreferredValues(notice.Text.text, textWidth, 0).y;
            notice.Height = Mathf.Clamp(Mathf.Ceil(height) + 16, 38, 84);
            notice.Panel.sizeDelta = new Vector2(0, notice.Height);
        }

        void UpdateNotifications(float now)
        {
            if (notifications.Count == 0 && pendingNotifications.Count == 0)
                return;

            float width = Mathf.Clamp(((RectTransform)canvas.transform).rect.width - 32, 1, 460);
            if (!Mathf.Approximately(width, notificationStack.sizeDelta.x))
            {
                notificationStack.sizeDelta = new Vector2(width, notificationStack.sizeDelta.y);
                foreach (var notice in notifications)
                    SizeNotification(notice);
            }

            for (int i = notifications.Count - 1; i >= 0; i--)
            {
                var notice = notifications[i];
                float entering = Mathf.Clamp01((now - notice.ShownAt) / NotificationEnter);
                float leaving = Mathf.Clamp01((now - notice.HideAt) / NotificationExit);
                if (leaving >= 1)
                {
                    notice.Row.gameObject.SetActive(false);
                    notificationPool.Push(notice);
                    notifications.RemoveAt(i);
                    continue;
                }

                float visibility = Mathf.SmoothStep(0, 1, Mathf.Min(entering, 1 - leaving));
                notice.Fade.alpha = visibility;
                notice.Panel.anchoredPosition = new Vector2(0, 8 * (1 - visibility));
                notice.Row.preferredHeight = (notice.Height + 6) * visibility;
            }

            while (notifications.Count < MaxVisibleNotifications && pendingNotifications.Count > 0)
                DisplayNotification(pendingNotifications.Dequeue(), now);
        }
    }
}
