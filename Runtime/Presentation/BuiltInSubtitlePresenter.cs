using CutsceneDirector.Runtime.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CutsceneDirector.Runtime.Presentation
{
    /// <summary>
    /// Built-in uGUI implementation of <see cref="ISubtitlePresenter"/> rendering speaker name,
    /// subtitle body text, and a continue prompt when paused for advance.
    /// </summary>
    public sealed class BuiltInSubtitlePresenter : MonoBehaviour, ISubtitlePresenter
    {
        [SerializeField] private int sortingOrder = 960;
        [SerializeField] private Color panelColor = new Color(0.05f, 0.06f, 0.09f, 0.82f);
        [SerializeField] private Color speakerColor = new Color(0.95f, 0.82f, 0.42f, 1f);
        [SerializeField] private Color bodyColor = Color.white;

        private Canvas _canvas;
        private GameObject _panelRoot;
        private Text _speakerText;
        private Text _bodyText;
        private Text _continueText;

        private void Awake()
        {
            EnsureBuilt();
            HideSubtitle();
        }

        public void ShowSubtitle(SubtitleCue cue)
        {
            EnsureBuilt();
            _panelRoot.SetActive(true);
            _speakerText.gameObject.SetActive(!string.IsNullOrWhiteSpace(cue.speakerName));
            _speakerText.text = cue.speakerName ?? string.Empty;
            _bodyText.text = cue.text ?? string.Empty;
            _continueText.gameObject.SetActive(cue.waitingForAdvance);
        }

        public void HideSubtitle()
        {
            if (_panelRoot != null)
            {
                _panelRoot.SetActive(false);
            }
        }

        private void EnsureBuilt()
        {
            if (_canvas != null)
            {
                return;
            }

            var canvasGo = new GameObject("CutsceneSubtitleCanvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = sortingOrder;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            _panelRoot = new GameObject("SubtitlePanel", typeof(RectTransform), typeof(Image));
            _panelRoot.transform.SetParent(canvasGo.transform, false);
            RectTransform panelRect = _panelRoot.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.15f, 0.05f);
            panelRect.anchorMax = new Vector2(0.85f, 0.22f);
            panelRect.offsetMin = Vector2.zero;
            panelRect.offsetMax = Vector2.zero;
            Image bg = _panelRoot.GetComponent<Image>();
            bg.color = panelColor;
            bg.raycastTarget = false;

            Font defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            _speakerText = CreateText("SpeakerText", _panelRoot.transform, defaultFont, 26, FontStyle.Bold, speakerColor, TextAnchor.UpperLeft);
            RectTransform speakerRect = _speakerText.rectTransform;
            speakerRect.anchorMin = new Vector2(0f, 0.68f);
            speakerRect.anchorMax = new Vector2(1f, 1f);
            speakerRect.offsetMin = new Vector2(24f, 4f);
            speakerRect.offsetMax = new Vector2(-24f, -10f);

            _bodyText = CreateText("BodyText", _panelRoot.transform, defaultFont, 28, FontStyle.Normal, bodyColor, TextAnchor.UpperLeft);
            RectTransform bodyRect = _bodyText.rectTransform;
            bodyRect.anchorMin = new Vector2(0f, 0.18f);
            bodyRect.anchorMax = new Vector2(1f, 0.70f);
            bodyRect.offsetMin = new Vector2(24f, 6f);
            bodyRect.offsetMax = new Vector2(-24f, -4f);

            _continueText = CreateText("ContinuePrompt", _panelRoot.transform, defaultFont, 18, FontStyle.Italic, speakerColor, TextAnchor.LowerRight);
            _continueText.text = "Press Advance to continue...";
            RectTransform contRect = _continueText.rectTransform;
            contRect.anchorMin = new Vector2(0.5f, 0f);
            contRect.anchorMax = new Vector2(1f, 0.22f);
            contRect.offsetMin = new Vector2(12f, 8f);
            contRect.offsetMax = new Vector2(-24f, -4f);
            _continueText.gameObject.SetActive(false);
        }

        private static Text CreateText(string name, Transform parent, Font font, int fontSize, FontStyle style, Color color, TextAnchor align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            Text txt = go.GetComponent<Text>();
            txt.font = font;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.color = color;
            txt.alignment = align;
            txt.raycastTarget = false;
            return txt;
        }
    }
}
