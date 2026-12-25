using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GG.Unity.Persistence.Samples
{
    /// <summary>Builds a plain UI in code. Nothing here is about saving.</summary>
    internal static class SampleUIBuilder
    {
        private static readonly Color ButtonColor = new Color(0.25f, 0.35f, 0.5f);
        private static readonly Color FieldColor = new Color(0.2f, 0.2f, 0.25f);

        private static Font font;

        public static Transform CreateScreen(Transform parent)
        {
#if UNITY_2022_2_OR_NEWER
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
#else
            font = Resources.GetBuiltinResource<Font>("Arial.ttf");
#endif
            if (EventSystem.current == null) CreateEventSystem(parent);

            var canvas = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas.transform.SetParent(parent, false);
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;

            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0;
            scaler.referenceResolution = new Vector2(420, 760);

            var screen = (RectTransform)AddColumn(canvas.transform);
            screen.anchorMin = new Vector2(0.5f, 0f);
            screen.anchorMax = new Vector2(0.5f, 1f);
            screen.sizeDelta = new Vector2(400, -80);
            return screen;
        }

        public static Transform AddColumn(Transform parent)
        {
            return AddGroup<VerticalLayoutGroup>("Column", parent);
        }

        public static Transform AddRow(Transform parent)
        {
            return AddGroup<HorizontalLayoutGroup>("Row", parent);
        }

        public static Text AddLabel(Transform parent, int fontSize)
        {
            var label = Create("Label", parent).AddComponent<Text>();
            label.font = font;
            label.fontSize = fontSize;
            label.color = Color.white;
            return label;
        }

        public static Button AddButton(Transform parent, string text, Action onClick)
        {
            GameObject gameObject = Create(text, parent);
            gameObject.AddComponent<LayoutElement>().minHeight = 40;

            var image = gameObject.AddComponent<Image>();
            image.color = ButtonColor;

            var button = gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(() => onClick());

            Text label = AddLabel(gameObject.transform, 14);
            label.text = text;
            label.alignment = TextAnchor.MiddleCenter;
            Fill(label.rectTransform, 2);
            return button;
        }

        public static InputField AddInputField(Transform parent, Action<string> onEndEdit)
        {
            GameObject gameObject = Create("Name", parent);
            gameObject.AddComponent<LayoutElement>().minHeight = 40;

            var image = gameObject.AddComponent<Image>();
            image.color = FieldColor;

            Text text = AddLabel(gameObject.transform, 18);
            text.alignment = TextAnchor.MiddleLeft;
            text.supportRichText = false;
            Fill(text.rectTransform, 8);

            var field = gameObject.AddComponent<InputField>();
            field.targetGraphic = image;
            field.textComponent = text;
            field.characterLimit = 20;
            field.onEndEdit.AddListener(value => onEndEdit(value));
            return field;
        }

        private static void CreateEventSystem(Transform parent)
        {
            var eventSystem = new GameObject("EventSystem", typeof(EventSystem));
            eventSystem.transform.SetParent(parent, false);
#if ENABLE_INPUT_SYSTEM && SAMPLE_HAS_INPUT_SYSTEM
            eventSystem.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
            eventSystem.AddComponent<StandaloneInputModule>();
#endif
        }

        private static Transform AddGroup<T>(string name, Transform parent) where T : HorizontalOrVerticalLayoutGroup
        {
            var group = Create(name, parent).AddComponent<T>();
            group.spacing = 6;
            group.childControlWidth = true;
            group.childControlHeight = true;
            group.childForceExpandWidth = true;
            group.childForceExpandHeight = false;
            return group.transform;
        }

        private static GameObject Create(string name, Transform parent)
        {
            var gameObject = new GameObject(name, typeof(RectTransform));
            gameObject.transform.SetParent(parent, false);
            return gameObject;
        }

        private static void Fill(RectTransform rectTransform, float margin)
        {
            rectTransform.anchorMin = Vector2.zero;
            rectTransform.anchorMax = Vector2.one;
            rectTransform.offsetMin = new Vector2(margin, margin);
            rectTransform.offsetMax = new Vector2(-margin, -margin);
        }
    }
}
