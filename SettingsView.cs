using System;
using System.Globalization;
using UnityEngine;
using static Metronome.MetronomeMod;
using Object = UnityEngine.Object;

namespace Metronome
{
    internal sealed class SettingsView
    {
        private enum ColorPickerTarget { None, Countdown, Warning }

        private ColorPickerTarget openPicker;
        private Texture2D hueStrip;
        private Texture2D svSquare;
        private float renderedHue = -1f;
        private readonly Color32[] svPixels = new Color32[48 * 48];
        private readonly NumberField lead = new NumberField("Lead beats");
        private readonly NumberField opacity = new NumberField("Ghost opacity");
        private readonly NumberField size = new NumberField("Countdown size");
        private readonly NumberField horizontal = new NumberField("Countdown X");
        private readonly NumberField vertical = new NumberField("Countdown Y");
        private readonly NumberField metronomeVolume = new NumberField("Metronome volume");

        internal void Draw(PracticeSettings settings)
        {
            settings.EnsurePixelCoordinates();
            DrawLanguage(settings);
            GUILayout.Space(8);

            settings.GhostEnabled = Toggle(settings.GhostEnabled, Label("轨道虚影", "Ghost planets"));
            if (settings.GhostEnabled)
                DrawGhostOptions(settings);

            GUILayout.Space(8);
            settings.CountdownEnabled = Toggle(settings.CountdownEnabled, Label("变速倒计时", "Tempo change countdown"));
            if (settings.CountdownEnabled)
                DrawCountdownOptions(settings);
            else
                openPicker = ColorPickerTarget.None;

            GUILayout.Space(8);
            settings.MetronomeVolume = Slider(Label("节拍器音量", "Metronome volume"), metronomeVolume,
                settings.MetronomeVolume * 100, 0, PracticeSettings.MaxMetronomeVolume * 100, "%", indent: 0) / 100;
            settings.TempoBeatCue = Toggle(settings.TempoBeatCue, Label("变速节拍提示", "Tempo change beat cue"));
            settings.LowCbpmOnly = Toggle(settings.LowCbpmOnly,
                Label("CBPM 小于等于初始 BPM 时启用节拍器", "Only play the metronome when CBPM is at or below the initial BPM"));
            settings.MetronomeFollowBpm = Toggle(settings.MetronomeFollowBpm, Label("bpm跟随?", "Follow chart BPM?"));
        }

        private void DrawGhostOptions(PracticeSettings settings)
        {
            using (new GUILayout.HorizontalScope())
            {
                GUILayout.Space(16);
                Caption(Label("提前拍数", "Lead in beats"));
                settings.LeadBeats = lead.Draw(settings.LeadBeats, 0.01f, float.MaxValue, 2);
                Caption(Label("拍", "beats"));
            }
            settings.GhostOpacity = Slider(Label("不透明度", "Opacity"), opacity, settings.GhostOpacity * 100, 0, 100, "%") / 100;
            using (new GUILayout.HorizontalScope())
            {
                GUILayout.Space(16);
                settings.GhostEffects = Toggle(settings.GhostEffects, Label("是否启用虚影特效", "Enable ghost effects"));
            }
        }

        private void DrawCountdownOptions(PracticeSettings settings)
        {
            settings.CountdownSize = Slider(Label("字号", "Font size"), size, settings.CountdownSize, 12, 160, "px");
            DrawPosition(settings);
            DrawColorPicker(Label("颜色", "Color"), ColorPickerTarget.Countdown, 16, ref settings.Hue, ref settings.Saturation, ref settings.Value);
            using (new GUILayout.HorizontalScope())
            {
                GUILayout.Space(16);
                settings.CountdownColorChange = Toggle(settings.CountdownColorChange, Label("倒计时变色?", "Change countdown color?"));
            }
            if (settings.CountdownColorChange)
                DrawColorPicker(Label("变色颜色", "Warning color"), ColorPickerTarget.Warning, 32,
                    ref settings.WarningHue, ref settings.WarningSaturation, ref settings.WarningValue);
            else if (openPicker == ColorPickerTarget.Warning)
                openPicker = ColorPickerTarget.None;
        }

        private void DrawPosition(PracticeSettings settings)
        {
            Vector2 position = settings.CountdownPosition;
            float x = Slider(Label("横坐标", "X position"), horizontal, position.x, 0, Math.Max(Screen.width, position.x), "px");
            float y = Slider(Label("纵坐标", "Y position"), vertical, position.y, 0, Math.Max(Screen.height, position.y), "px");
            if (x != position.x || y != position.y)
            {
                settings.CountdownPlacement = CountdownPositionMode.Custom;
                settings.CountdownX = x;
                settings.CountdownY = y;
            }

            using (new GUILayout.HorizontalScope())
            {
                GUILayout.Space(16);
                if (GUILayout.Button(Label("默认位置", "Default position"), GUILayout.ExpandWidth(false)))
                {
                    settings.CountdownPlacement = CountdownPositionMode.Default;
                    horizontal.AcceptSlider();
                    vertical.AcceptSlider();
                    GUI.FocusControl(null);
                }
            }
        }

        private void DrawLanguage(PracticeSettings settings)
        {
            using (new GUILayout.HorizontalScope())
            {
                Caption(Label("语言", "Language"));
                bool chinese = settings.Language == PracticeLanguage.Chinese;
                bool chooseChinese = GUILayout.Toggle(chinese, "中文", GUI.skin.button, GUILayout.ExpandWidth(false));
                bool chooseEnglish = GUILayout.Toggle(!chinese, "English", GUI.skin.button, GUILayout.ExpandWidth(false));
                if ((chinese && chooseEnglish) || (!chinese && chooseChinese))
                {
                    settings.Language = chinese ? PracticeLanguage.English : PracticeLanguage.Chinese;
                    Save();
                }
            }
        }

        private static void Caption(string text) => GUILayout.Label(text, GUILayout.ExpandWidth(false));

        private static bool Toggle(bool value, string text) => GUILayout.Toggle(value, text, GUILayout.ExpandWidth(false));

        private static float Slider(string name, NumberField field, float value, float min, float max, string units, int decimals = 0, int indent = 16)
        {
            using (new GUILayout.HorizontalScope())
            {
                GUILayout.Space(indent);
                Caption(name);
                float result = GUILayout.HorizontalSlider(value, min, max, GUILayout.Width(112));
                if (!Mathf.Approximately(result, value))
                {
                    value = Mathf.Clamp((float)Math.Round(result, decimals, MidpointRounding.AwayFromZero), min, max);
                    field.AcceptSlider();
                }
                value = field.Draw(value, min, max, decimals);
                Caption(units);
                return value;
            }
        }

        private void DrawColorPicker(string label, ColorPickerTarget target, int indent, ref float hueValue, ref float saturation, ref float value)
        {
            using (new GUILayout.HorizontalScope())
            {
                GUILayout.Space(indent);
                Caption(label);
                var swatch = GUILayoutUtility.GetRect(36, 20, GUILayout.Width(36), GUILayout.Height(20));
                if (GUI.Button(swatch, GUIContent.none))
                    openPicker = openPicker == target ? ColorPickerTarget.None : target;
                if (Event.current.type == EventType.Repaint)
                    DrawFill(new Rect(swatch.x + 4, swatch.y + 4, swatch.width - 8, swatch.height - 8), Color.HSVToRGB(hueValue, saturation, value));
            }
            if (openPicker == target)
                DrawSpectrum(indent, ref hueValue, ref saturation, ref value);
        }

        private void DrawSpectrum(int indent, ref float hueValue, ref float saturation, ref float value)
        {
            if (hueStrip == null)
            {
                hueStrip = new Texture2D(128, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int x = 0; x < hueStrip.width; x++)
                    hueStrip.SetPixel(x, 0, Color.HSVToRGB(x / (float)(hueStrip.width - 1), 1, 1));
                hueStrip.Apply();
                svSquare = new Texture2D(48, 48, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            }

            Rect sv;
            Rect hue;
            using (new GUILayout.HorizontalScope())
            {
                GUILayout.Space(indent);
                using (new GUILayout.VerticalScope())
                {
                    sv = GUILayoutUtility.GetRect(204, 112, GUILayout.Width(204), GUILayout.Height(112));
                    hue = GUILayoutUtility.GetRect(204, 15, GUILayout.Width(204), GUILayout.Height(15));
                }
            }
            if (Drag(hue, 1, out var huePoint))
                hueValue = huePoint.x;
            if (Drag(sv, 2, out var svPoint))
            {
                saturation = svPoint.x;
                value = 1 - svPoint.y;
            }

            if (Event.current.type != EventType.Repaint)
                return;
            if (hueValue != renderedHue)
            {
                for (int y = 0; y < svSquare.height; y++)
                    for (int x = 0; x < svSquare.width; x++)
                        svPixels[y * svSquare.width + x] = Color.HSVToRGB(hueValue, x / 47f, y / 47f);
                svSquare.SetPixels32(svPixels);
                svSquare.Apply();
                renderedHue = hueValue;
            }
            GUI.DrawTexture(sv, svSquare);
            GUI.DrawTexture(hue, hueStrip);
            DrawCursor(sv.x + sv.width * saturation, sv.yMax - sv.height * value, 9);
            DrawCursor(hue.x + hue.width * hueValue, hue.center.y, 11);
        }

        private static bool Drag(Rect rect, int hint, out Vector2 point)
        {
            int id = GUIUtility.GetControlID(hint, FocusType.Passive, rect);
            Event evt = Event.current;
            point = Vector2.zero;
            switch (evt.GetTypeForControl(id))
            {
                case EventType.MouseDown when evt.button == 0 && rect.Contains(evt.mousePosition):
                    GUIUtility.hotControl = id;
                    break;
                case EventType.MouseDrag when GUIUtility.hotControl == id:
                    break;
                case EventType.MouseUp when GUIUtility.hotControl == id:
                    GUIUtility.hotControl = 0;
                    break;
                default:
                    return false;
            }
            point = new Vector2(Mathf.Clamp01((evt.mousePosition.x - rect.x) / rect.width),
                Mathf.Clamp01((evt.mousePosition.y - rect.y) / rect.height));
            evt.Use();
            return true;
        }

        private static void DrawCursor(float x, float y, float height)
        {
            DrawFill(new Rect(x - 4, y - height / 2, 8, height), Color.black);
            DrawFill(new Rect(x - 2, y - height / 2 + 2, 4, height - 4), Color.white);
        }

        private static void DrawFill(Rect rect, Color color)
        {
            Color saved = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = saved;
        }

        internal void ReleaseTextures()
        {
            if (hueStrip != null)
                Object.Destroy(hueStrip);
            if (svSquare != null)
                Object.Destroy(svSquare);
            hueStrip = svSquare = null;
            renderedHue = -1f;
        }

        private sealed class NumberField
        {
            private readonly string name;
            private string buffer;
            private bool editing;

            internal NumberField(string name) => this.name = "Metronome " + name;

            internal void AcceptSlider() => editing = false;

            internal float Draw(float value, float min, float max, int decimals)
            {
                string format = decimals == 0 ? "0" : "0.##";
                if (!editing)
                    buffer = value.ToString(format, CultureInfo.InvariantCulture);
                GUI.SetNextControlName(name);
                string previous = buffer;
                buffer = GUILayout.TextField(buffer, 12, GUILayout.Width(66));
                bool focused = GUI.GetNameOfFocusedControl() == name;
                Event evt = Event.current;
                bool confirm = focused && evt.type == EventType.KeyDown && (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter);
                bool valid = float.TryParse(buffer.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
                    CultureInfo.InvariantCulture, out float number) && PracticeSettings.IsFinite(number);

                if (focused && buffer != previous && valid && number >= min && number <= max)
                    value = (float)Math.Round(number, decimals, MidpointRounding.AwayFromZero);
                if (confirm || (editing && !focused))
                {
                    if (valid)
                        value = Mathf.Clamp((float)Math.Round(number, decimals, MidpointRounding.AwayFromZero), min, max);
                    if (confirm)
                    {
                        GUI.FocusControl(null);
                        evt.Use();
                    }
                }
                editing = focused && !confirm;
                return value;
            }
        }
    }
}
