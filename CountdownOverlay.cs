using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace Metronome
{
    internal sealed class CountdownOverlay
    {
        private GameObject surface;
        private Text primary;
        private Text secondary;
        private Shadow primaryShadow;
        private Shadow secondaryShadow;

        internal void Draw(Transform owner, PracticeSettings settings, double? remaining, double? interval,
            bool warnRemaining, bool warnInterval)
        {
            if (!settings.CountdownEnabled || !remaining.HasValue)
            {
                if (surface != null)
                    surface.SetActive(false);
                return;
            }
            if (surface == null)
            {
                Font font = RDConstants.data != null ? RDConstants.data.latinFont : null;
                if (font == null)
                    return;
                surface = new GameObject("Metronome Tempo Countdown", typeof(RectTransform), typeof(Canvas));
                surface.transform.SetParent(owner, false);
                Canvas canvas = surface.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 110;
                primary = NewNumber("Next tempo change", surface.transform, font, out primaryShadow);
                secondary = NewNumber("Interval after next tempo change", surface.transform, font, out secondaryShadow);
                secondary.rectTransform.localScale = Vector3.one * 0.5f;
            }
            surface.SetActive(true);
            settings.EnsurePixelCoordinates();
            int fontSize = Mathf.RoundToInt(settings.CountdownSize);
            float lineHeight = fontSize * 1.16f;
            float secondLineOffset = fontSize * 0.50f;
            Vector2 pixel = settings.CountdownPosition;
            var position = new Vector2(pixel.x, -pixel.y);
            Color color = settings.CountdownColor;
            Color warningColor = settings.CountdownColorChange ? settings.WarningColor : color;
            DrawNumber(primary, primaryShadow, remaining.Value, fontSize, lineHeight, position, warnRemaining ? warningColor : color);
            secondary.gameObject.SetActive(interval.HasValue);
            if (interval.HasValue)
            {
                Color intervalColor = warnInterval ? warningColor : color;
                intervalColor.a *= 0.70f;
                DrawNumber(secondary, secondaryShadow, interval.Value, fontSize, lineHeight, position - Vector2.up * secondLineOffset, intervalColor);
            }
        }

        private static Text NewNumber(string name, Transform host, Font font, out Shadow shadow)
        {
            var label = new GameObject(name, typeof(RectTransform), typeof(Text));
            label.transform.SetParent(host, false);
            Text text = label.GetComponent<Text>();
            text.font = font;
            text.alignment = TextAnchor.MiddleCenter;
            text.alignByGeometry = true;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.supportRichText = false;
            text.raycastTarget = false;
            var rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = Vector2.up;
            rect.pivot = new Vector2(0.5f, 0.5f);
            shadow = label.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, 0.9f);
            shadow.useGraphicAlpha = true;
            return text;
        }

        private static void DrawNumber(Text text, Shadow shadow, double value, int fontSize, float height, Vector2 position, Color color)
        {
            var rect = text.rectTransform;
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(fontSize * 16f, height);
            text.fontSize = fontSize;
            text.color = color;
            shadow.effectDistance = new Vector2(fontSize * 0.05f, -fontSize * 0.05f);
            text.text = value.ToString("F2", CultureInfo.InvariantCulture);
        }
    }
}
