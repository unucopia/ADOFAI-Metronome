using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static Metronome.MetronomeMod;
using Object = UnityEngine.Object;

namespace Metronome
{
    internal sealed class MetronomeControl
    {
        private const float IconArtworkCenterX = 60.5f / 128f;
        private static readonly Color OffColor = new Color(36f / 85f, 36f / 85f, 36f / 85f);
        private static readonly FieldInfo AutoplayAudio = AccessTools.Field(typeof(scnEditor), "ottoAudioSrc");
        private readonly Vector3[] corners = new Vector3[4];
        private scnEditor editor;
        private Button button;
        private Button expandButton;
        private RectTransform popup;
        private RectTransform panel;
        private TMP_InputField bpmField;
        private TMP_InputField offsetField;
        private TMP_Text title;
        private TMP_Text meterLabel;
        private TMP_Text bpmLabel;
        private TMP_Text offsetLabel;
        private TMP_Text numerator;
        private TMP_Text denominator;
        private TMP_Text slash;
        private TMP_Text bpmPlaceholder;
        private TMP_Text accentLabel;
        private Toggle accentToggle;
        private GameObject accentMark;
        private TMP_FontAsset latinFont;
        private TMP_FontAsset chineseFont;
        private Texture2D iconTexture;
        private Sprite icon;
        private PracticeLanguage panelLanguage;

        internal void Update(scnEditor currentEditor)
        {
            if (editor != currentEditor)
            {
                RemoveControls();
                editor = currentEditor;
            }
            if (editor == null || editor.ottoCanvas == null || editor.buttonNoFail == null || editor.buttonAuto == null ||
                editor.editorDifficultySelector == null || editor.buttonNew == null)
                return;
            if (button == null)
                CreateControls();

            bool visible = editor.buttonAuto.gameObject.activeInHierarchy && !RDC.noHud;
            bool canConfigure = visible && !editor.playMode;
            button.gameObject.SetActive(visible);
            expandButton.gameObject.SetActive(canConfigure);
            button.interactable = canConfigure && editor.buttonAuto.interactable;
            button.image.raycastTarget = canConfigure;
            button.image.color = Settings.MetronomeEnabled ? Color.white : OffColor;
            if (visible)
                PositionControls();

            if (popup == null || !popup.gameObject.activeSelf)
                return;
            if (!canConfigure || editor.popupBlocker.gameObject.activeSelf ||
                (Input.GetKeyDown(KeyCode.Escape) && !bpmField.isFocused && !offsetField.isFocused))
            {
                ClosePanel();
                return;
            }
            bool canEditBpm = !Settings.MetronomeFollowBpm;
            if (panelLanguage != Settings.Language || bpmField.interactable != canEditBpm)
                RefreshPanelLanguage();
            PositionPanel();
        }

        private void CreateControls()
        {
            if (icon == null)
            {
                iconTexture = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "Metronome icon" };
                string imagePath = Path.Combine(Entry.Path, "Assets", "metronome-icon.png");
                if (!ImageConversion.LoadImage(iconTexture, File.ReadAllBytes(imagePath), true))
                    throw new InvalidDataException("Invalid Assets/metronome-icon.png");
                icon = Sprite.Create(iconTexture, new Rect(0, 0, iconTexture.width, iconTexture.height), new Vector2(0.5f, 0.5f));
            }

            Transform host = editor.ottoCanvas.transform;
            Button template = editor.buttonNoFail;
            button = NewButton("Metronome", host, template);
            button.image.sprite = icon;
            button.image.type = Image.Type.Simple;
            button.image.preserveAspect = true;
            button.onClick.AddListener(ToggleMetronome);
            button.gameObject.AddComponent<MetronomePointerClick>().Right = TogglePanel;

            expandButton = NewButton("Metronome settings", host, template);
            expandButton.image.sprite = editor.editorDifficultySelector.upArrowImage.sprite;
            expandButton.image.type = Image.Type.Simple;
            expandButton.image.preserveAspect = true;
            expandButton.onClick.AddListener(TogglePanel);
        }

        private void PositionControls()
        {
            var host = (RectTransform)button.transform.parent;
            Rect autoplay = BoundsInHost((RectTransform)editor.buttonAuto.transform, host);
            float top = autoplay.yMax;
            if (editor.buttonUnlockKeyLimiter != null && editor.buttonUnlockKeyLimiter.gameObject.activeInHierarchy)
            {
                Rect unlock = BoundsInHost((RectTransform)editor.buttonUnlockKeyLimiter.transform, host);
                if (unlock.xMin < autoplay.xMax && unlock.xMax > autoplay.xMin)
                    top = Mathf.Max(top, unlock.yMax);
            }

            float iconSize = Mathf.Max(autoplay.width, autoplay.height);
            var center = new Vector2(autoplay.center.x, top + iconSize * 0.5f + 11);
            Center((RectTransform)button.transform, host, center, new Vector2(iconSize, iconSize));
            float arrowSize = Mathf.Clamp(iconSize * 0.34f, 20, 27);
            // The PNG's transparent padding is wider on the right.
            center.x += iconSize * (IconArtworkCenterX - 0.5f);
            center.y += (iconSize + arrowSize) * 0.5f + 1;
            Center((RectTransform)expandButton.transform, host, center, new Vector2(arrowSize, arrowSize));
        }

        private void ToggleMetronome()
        {
            Settings.MetronomeEnabled = !Settings.MetronomeEnabled;
            Save();
            bool enabled = Settings.MetronomeEnabled;
            if (AutoplayAudio?.GetValue(editor) is AudioSource audioSource && ADOBase.gc != null)
            {
                bool highBpm = editor.customLevel != null && editor.customLevel.highestBPM >= 300;
                int clip = enabled ? (highBpm ? 6 : 5) : 7;
                audioSource.clip = ADOBase.gc.soundEffects[clip];
                audioSource.Play();
            }
            editor.ShowNotification(enabled ? Label("节拍器已开启", "Metronome on") : Label("节拍器已关闭", "Metronome off"));
        }

        private void TogglePanel()
        {
            if (popup != null && popup.gameObject.activeSelf)
            {
                ClosePanel();
                return;
            }
            if (editor == null || editor.playMode || editor.popupBlocker.gameObject.activeSelf)
                return;
            if (popup == null)
                CreatePanel();
            RefreshPanelLanguage();
            SetOffsetText();
            accentToggle.SetIsOnWithoutNotify(Settings.MetronomeAccents);
            accentMark.SetActive(Settings.MetronomeAccents);
            PositionPanel();
            popup.gameObject.SetActive(true);
            scrSfx.instance?.PlaySfx(SfxSound.MenuSquelch, MixerGroup.InterfaceParent);
        }

        private void CreatePanel()
        {
            Canvas host = editor.ottoCanvas;
            var surface = new GameObject("Metronome settings popup", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            surface.SetActive(false);
            popup = (RectTransform)surface.transform;
            popup.SetParent(host.transform, false);
            Stretch(popup);
            Canvas layer = surface.GetComponent<Canvas>();
            layer.overrideSorting = true;
            layer.sortingLayerID = host.sortingLayerID;
            layer.sortingOrder = Mathf.Max(host.sortingOrder, editor.levelEditorCanvas.sortingOrder) + 300;

            // The shield and the panel are siblings on one raycaster, with all controls in front of the shield.
            Image outside = NewImage("Outside the metronome panel", popup, Color.clear);
            Stretch(outside.rectTransform);
            outside.canvasRenderer.cullTransparentMesh = false;
            var close = outside.gameObject.AddComponent<MetronomePointerClick>();
            close.Left = close.Right = ClosePanel;

            Image inside = NewImage("Metronome panel", popup, Color.clear);
            inside.canvasRenderer.cullTransparentMesh = false;
            panel = inside.rectTransform;
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
            panel.pivot = new Vector2(1, 0);
            Image frame = editor.fileActionsPanel.transform.Find("background")?.GetComponent<Image>();
            if (frame != null)
            {
                AddFrameHalf(frame, false);
                AddFrameHalf(frame, true);
            }
            else
                inside.color = new Color(0.1f, 0.1f, 0.1f, 0.96f);

            TMP_Text nativeLabel = editor.buttonNew.GetComponentInChildren<TMP_Text>(true);
            latinFont = nativeLabel.font;
            chineseFont = Resources.Load<TMP_FontAsset>("SourceHanSans/ChineseSimplified/ChineseSimplified-Normal") ?? RDConstants.data.chineseFontTMPro;
            title = NewLabel("Title", panel, 20, Color.white);
            meterLabel = NewLabel("Time signature label", panel, 16, Color.white);
            bpmLabel = NewLabel("BPM label", panel, 16, Color.white);
            offsetLabel = NewLabel("Offset label", panel, 16, Color.white);
            numerator = NewMeterButton("Numerator", () => ChangeNumerator(1), () => ChangeNumerator(-1));
            denominator = NewMeterButton("Denominator", () => ChangeDenominator(1), () => ChangeDenominator(-1));
            slash = NewLabel("Meter separator", panel, 17, Color.white, TextAlignmentOptions.Center);
            slash.text = "/";
            bpmField = NewNumberInput("Metronome BPM", 10, ApplyBpm);
            bpmPlaceholder = NewLabel("Default value", bpmField.textViewport, 16, new Color(0.34f, 0.34f, 0.34f), TextAlignmentOptions.Center);
            Stretch(bpmPlaceholder.rectTransform);
            bpmField.placeholder = bpmPlaceholder;
            offsetField = NewNumberInput("Metronome offset", 11, ApplyOffset);
            CreateAccentOption();
        }

        private void AddFrameHalf(Image source, bool top)
        {
            var clip = new GameObject(top ? "Upper border" : "Lower border", typeof(RectTransform), typeof(RectMask2D));
            var rect = (RectTransform)clip.transform;
            rect.SetParent(panel, false);
            rect.anchorMin = new Vector2(0, top ? 0.5f : 0);
            rect.anchorMax = new Vector2(1, top ? 1 : 0.5f);
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            Image frame = NewImage("Native frame", rect, source.color);
            CopyImage(source, frame);
            frame.raycastTarget = false;
            frame.rectTransform.anchorMin = new Vector2(0, top ? -1 : 0);
            frame.rectTransform.anchorMax = new Vector2(1, top ? 1 : 2);
            frame.rectTransform.offsetMin = frame.rectTransform.offsetMax = Vector2.zero;
            if (top)
                frame.rectTransform.localScale = new Vector3(1, -1, 1);
        }

        private TMP_Text NewMeterButton(string name, Action advance, Action reverse)
        {
            Button field = NewButton(name, panel, editor.buttonNew);
            field.onClick.AddListener(advance.Invoke);
            field.gameObject.AddComponent<MetronomePointerClick>().Right = reverse;
            TMP_Text number = NewLabel("Meter value", field.transform, 16, Color.black, TextAlignmentOptions.Center);
            Stretch(number.rectTransform);
            return number;
        }

        private TMP_InputField NewNumberInput(string name, int maxLength, Action<string> onEndEdit)
        {
            Image background = NewImage(name, panel, Color.white);
            CopyImage(editor.buttonNew.image, background);
            var viewport = new GameObject("Text viewport", typeof(RectTransform), typeof(RectMask2D));
            var area = (RectTransform)viewport.transform;
            area.SetParent(background.transform, false);
            Stretch(area);
            area.offsetMin = new Vector2(5, 0);
            area.offsetMax = new Vector2(-5, 0);
            TMP_Text value = NewLabel("Value", area, 16, Color.black, TextAlignmentOptions.Center);
            Stretch(value.rectTransform);

            var field = background.gameObject.AddComponent<TMP_InputField>();
            field.textViewport = area;
            field.targetGraphic = background;
            field.textComponent = value;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.contentType = TMP_InputField.ContentType.Standard;
            field.characterLimit = maxLength;
            field.onEndEdit.AddListener(onEndEdit.Invoke);
            return field;
        }

        private void CreateAccentOption()
        {
            Image row = NewImage("Beat accents option", panel, Color.clear);
            row.canvasRenderer.cullTransparentMesh = false;
            Image box = NewImage("Check box", row.transform, Color.white);
            CopyImage(editor.buttonNew.image, box);
            box.raycastTarget = false;
            Place(box.rectTransform, 0, 4, 17, 17);

            accentMark = new GameObject("Check mark", typeof(RectTransform));
            var mark = (RectTransform)accentMark.transform;
            mark.SetParent(box.transform, false);
            Stretch(mark);
            AddCheckStroke(mark, new Vector2(3.5f, 9), new Vector2(7, 12.5f));
            AddCheckStroke(mark, new Vector2(7, 12.5f), new Vector2(13.5f, 5.5f));

            accentLabel = NewLabel("Beat accents label", row.transform, 15, Color.white);
            accentToggle = row.gameObject.AddComponent<Toggle>();
            accentToggle.targetGraphic = box;
            accentToggle.colors = editor.buttonNew.colors;
            accentToggle.navigation = new Navigation { mode = Navigation.Mode.None };
            accentToggle.onValueChanged.AddListener(enabled =>
            {
                Settings.MetronomeAccents = enabled;
                accentMark.SetActive(enabled);
                Save();
            });
        }

        private static void AddCheckStroke(RectTransform mark, Vector2 start, Vector2 end)
        {
            Image stroke = NewImage("Check stroke", mark, Color.black);
            stroke.raycastTarget = false;
            var rect = stroke.rectTransform;
            rect.anchorMin = rect.anchorMax = Vector2.up;
            rect.pivot = new Vector2(0, 0.5f);
            rect.anchoredPosition = new Vector2(start.x, -start.y);
            Vector2 direction = end - start;
            rect.sizeDelta = new Vector2(direction.magnitude, 2f);
            rect.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(-direction.y, direction.x) * Mathf.Rad2Deg);
        }

        private void RefreshPanelLanguage()
        {
            panelLanguage = Settings.Language;
            TMP_FontAsset font = panelLanguage == PracticeLanguage.English ? latinFont : chineseFont;
            title.font = meterLabel.font = offsetLabel.font = bpmPlaceholder.font = accentLabel.font = font ?? latinFont;
            title.text = Label("节拍器", "Metronome");
            meterLabel.text = Label("拍号", "Time signature");
            bpmLabel.text = "BPM";
            bpmField.interactable = !Settings.MetronomeFollowBpm;
            bpmPlaceholder.text = Settings.MetronomeFollowBpm ? Label("谱面", "Chart") : Label("默认", "Default");
            SetBpmText();
            offsetLabel.text = Label("延迟 (ms)", "Manual offset (ms)");
            accentLabel.text = Label("启用强拍提示", "Enable beat accents");
            float left = Mathf.Ceil(Mathf.Max(meterLabel.preferredWidth, bpmLabel.preferredWidth, offsetLabel.preferredWidth));
            float meterWidth = Mathf.Ceil(numerator.GetPreferredValues("32").x) + 15;
            float slashWidth = Mathf.Ceil(slash.preferredWidth) + 9;
            const float padding = 14;
            float inputLeft = padding + left + 16;
            float inputWidth = meterWidth * 2 + slashWidth;
            float accentWidth = Mathf.Ceil(accentLabel.preferredWidth);
            float panelWidth = Mathf.Max(inputLeft + inputWidth + padding, Mathf.Ceil(title.preferredWidth) + padding * 2,
                accentWidth + 24 + padding * 2);
            panel.sizeDelta = new Vector2(panelWidth, 183);

            Place(title.rectTransform, padding, 9, panelWidth - padding * 2, 25);
            Place(meterLabel.rectTransform, padding, 44, left, 25);
            Place((RectTransform)numerator.transform.parent, inputLeft, 44, meterWidth, 25);
            Place(slash.rectTransform, inputLeft + meterWidth, 44, slashWidth, 25);
            Place((RectTransform)denominator.transform.parent, inputLeft + meterWidth + slashWidth, 44, meterWidth, 25);
            Place(bpmLabel.rectTransform, padding, 78, left, 25);
            Place((RectTransform)bpmField.transform, inputLeft, 78, inputWidth, 25);
            Place(offsetLabel.rectTransform, padding, 112, left, 25);
            Place((RectTransform)offsetField.transform, inputLeft, 112, inputWidth, 25);
            Place((RectTransform)accentToggle.transform, padding, 146, accentWidth + 24, 25);
            Place(accentLabel.rectTransform, 24, 0, accentWidth + 1, 25);
            UpdateMeter();
        }

        private void ChangeNumerator(int step)
        {
            Settings.MeterNumerator = (Settings.MeterNumerator - 1 + step + 32) % 32 + 1;
            UpdateMeter();
            Save();
        }

        private void ChangeDenominator(int step)
        {
            int[] values = PracticeSettings.Denominators;
            int current = Array.IndexOf(values, Settings.MeterDenominator);
            Settings.MeterDenominator = values[(current + step + values.Length) % values.Length];
            UpdateMeter();
            Save();
        }

        private void UpdateMeter()
        {
            numerator.text = Settings.MeterNumerator.ToString(CultureInfo.InvariantCulture);
            denominator.text = Settings.MeterDenominator.ToString(CultureInfo.InvariantCulture);
        }

        private void ApplyBpm(string text)
        {
            string input = text.Trim();
            if (input.Length == 0)
                Settings.MetronomeBpm = 0;
            else if (double.TryParse(input.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var bpm) && PracticeSettings.IsBpm(bpm))
                Settings.MetronomeBpm = bpm;
            else
                editor.ShowNotification(Label("请输入 1–2000 BPM，或留空", "Enter 1–2000 BPM or leave it blank"));
            SetBpmText();
            Save();
        }

        private void SetBpmText() => bpmField.SetTextWithoutNotify(!Settings.MetronomeFollowBpm && Settings.MetronomeBpm > 0
            ? Settings.MetronomeBpm.ToString("0.########", CultureInfo.InvariantCulture) : "");

        private void ApplyOffset(string text)
        {
            string input = text.Trim();
            if (input.Length == 0)
                Settings.MetronomeOffsetMs = 0;
            else if (int.TryParse(input, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int offset))
                Settings.MetronomeOffsetMs = offset;
            else
                editor.ShowNotification(Label("请输入整数毫秒值", "Enter a whole number of milliseconds"));
            SetOffsetText();
            Save();
        }

        private void SetOffsetText() => offsetField.SetTextWithoutNotify(Settings.MetronomeOffsetMs.ToString(CultureInfo.InvariantCulture));

        private void PositionPanel()
        {
            Rect icon = BoundsInHost((RectTransform)button.transform, popup);
            Rect arrow = BoundsInHost((RectTransform)expandButton.transform, popup);
            float x = Mathf.Clamp(icon.xMax, popup.rect.xMin + panel.rect.width + 5, popup.rect.xMax - 5);
            float y = Mathf.Clamp(arrow.yMax + 5, popup.rect.yMin + 5, popup.rect.yMax - panel.rect.height - 5);
            panel.localPosition = new Vector3(x, y, 0);
        }

        private void ClosePanel()
        {
            if (popup == null || !popup.gameObject.activeSelf)
                return;
            if (bpmField.isFocused)
                bpmField.DeactivateInputField();
            if (offsetField.isFocused)
                offsetField.DeactivateInputField();
            popup.gameObject.SetActive(false);
        }

        private TMP_Text NewLabel(string name, Transform parent, float size, Color color, TextAlignmentOptions alignment = TextAlignmentOptions.Left)
        {
            var label = new GameObject(name, typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            label.gameObject.layer = parent.gameObject.layer;
            label.transform.SetParent(parent, false);
            label.font = latinFont;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            return label;
        }

        private static Button NewButton(string name, Transform parent, Button template)
        {
            Image image = NewImage(name, parent, Color.white);
            CopyImage(template.image, image);
            Button created = image.gameObject.AddComponent<Button>();
            created.targetGraphic = image;
            created.colors = template.colors;
            created.transition = template.transition == Selectable.Transition.Animation ? Selectable.Transition.ColorTint : template.transition;
            created.spriteState = template.spriteState;
            created.navigation = new Navigation { mode = Navigation.Mode.None };
            return created;
        }

        private static Image NewImage(string name, Transform parent, Color color)
        {
            var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.gameObject.layer = parent.gameObject.layer;
            image.transform.SetParent(parent, false);
            image.color = color;
            return image;
        }

        private static void CopyImage(Image source, Image target)
        {
            if (source == null)
                return;
            target.sprite = source.sprite;
            target.color = source.color;
            target.type = source.type;
            target.material = source.material;
            target.preserveAspect = source.preserveAspect;
            target.pixelsPerUnitMultiplier = source.pixelsPerUnitMultiplier;
        }

        private Rect BoundsInHost(RectTransform rect, RectTransform host)
        {
            rect.GetWorldCorners(corners);
            Vector3 min = host.InverseTransformPoint(corners[0]);
            Vector3 max = host.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private static void Center(RectTransform rect, RectTransform host, Vector2 center, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = host.pivot;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = center;
            rect.sizeDelta = size;
        }

        private static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = Vector2.up;
            rect.pivot = Vector2.up;
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private void RemoveControls()
        {
            ClosePanel();
            if (popup != null)
                Object.Destroy(popup.gameObject);
            if (button != null)
                Object.Destroy(button.gameObject);
            if (expandButton != null)
                Object.Destroy(expandButton.gameObject);
            popup = panel = null;
            button = expandButton = null;
        }

        internal void Dispose()
        {
            RemoveControls();
            editor = null;
            if (icon != null)
                Object.Destroy(icon);
            if (iconTexture != null)
                Object.Destroy(iconTexture);
        }
    }

    internal sealed class MetronomePointerClick : MonoBehaviour, IPointerClickHandler
    {
        internal Action Left;
        internal Action Right;

        public void OnPointerClick(PointerEventData eventData)
        {
            Button selectable = GetComponent<Button>();
            if (selectable != null && !selectable.IsInteractable())
                return;
            if (eventData.button == PointerEventData.InputButton.Left)
                Left?.Invoke();
            else if (eventData.button == PointerEventData.InputButton.Right)
                Right?.Invoke();
        }
    }
}
