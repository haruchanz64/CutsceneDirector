using CutsceneDirector.Runtime.Core;
using UnityEngine;
using UnityEngine.UI;

namespace CutsceneDirector.Runtime.Presentation
{
    /// <summary>
    /// Built-in uGUI implementation of <see cref="ICutsceneOverlayPresenter"/> rendering full-screen fades,
    /// top/bottom cinematic letterbox bars, and a hold-to-skip progress bar.
    /// </summary>
    public sealed class BuiltInCutsceneOverlay : MonoBehaviour, ICutsceneOverlayPresenter
    {
        [SerializeField] private int sortingOrder = 950;
        [SerializeField] [Range(0.05f, 0.25f)] private float maxLetterboxHeightFraction = 0.12f;

        private Canvas _canvas;
        private Image _fadeImage;
        private RectTransform _topBar;
        private RectTransform _bottomBar;
        private Image _topBarImage;
        private Image _bottomBarImage;
        private GameObject _skipContainer;
        private Image _skipFillImage;

        private void Awake()
        {
            EnsureBuilt();
            ResetOverlay();
        }

        public void SetFade(Color color, float alpha)
        {
            EnsureBuilt();
            color.a = Mathf.Clamp01(alpha);
            _fadeImage.color = color;
            _fadeImage.enabled = color.a > 0.001f;
        }

        public void SetLetterbox(float amount, Color color)
        {
            EnsureBuilt();
            float clamped = Mathf.Clamp01(amount);
            float heightFrac = clamped * maxLetterboxHeightFraction;
            bool visible = heightFrac > 0.0005f;

            _topBar.gameObject.SetActive(visible);
            _bottomBar.gameObject.SetActive(visible);

            if (visible)
            {
                color.a = 1f;
                _topBarImage.color = color;
                _bottomBarImage.color = color;
                _topBar.anchorMin = new Vector2(0f, 1f - heightFrac);
                _topBar.anchorMax = new Vector2(1f, 1f);
                _bottomBar.anchorMin = new Vector2(0f, 0f);
                _bottomBar.anchorMax = new Vector2(1f, heightFrac);
            }
        }

        public void SetSkipProgress(float normalizedProgress)
        {
            EnsureBuilt();
            float clamped = Mathf.Clamp01(normalizedProgress);
            bool visible = clamped > 0.001f;
            _skipContainer.SetActive(visible);
            if (visible)
            {
                _skipFillImage.fillAmount = clamped;
            }
        }

        public void ResetOverlay()
        {
            if (_canvas == null)
            {
                return;
            }

            SetFade(Color.black, 0f);
            SetLetterbox(0f, Color.black);
            SetSkipProgress(0f);
        }

        private void EnsureBuilt()
        {
            if (_canvas != null)
            {
                return;
            }

            var canvasGo = new GameObject("CutsceneOverlayCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = sortingOrder;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            _topBar = CreateStretchedImage("LetterboxTop", canvasGo.transform, Color.black, out _topBarImage);
            _bottomBar = CreateStretchedImage("LetterboxBottom", canvasGo.transform, Color.black, out _bottomBarImage);
            CreateStretchedImage("FadeOverlay", canvasGo.transform, Color.clear, out _fadeImage);

            _skipContainer = new GameObject("SkipProgressContainer", typeof(RectTransform), typeof(Image));
            _skipContainer.transform.SetParent(canvasGo.transform, false);
            RectTransform skipRect = _skipContainer.GetComponent<RectTransform>();
            skipRect.anchorMin = new Vector2(1f, 0f);
            skipRect.anchorMax = new Vector2(1f, 0f);
            skipRect.pivot = new Vector2(1f, 0f);
            skipRect.anchoredPosition = new Vector2(-36f, 32f);
            skipRect.sizeDelta = new Vector2(220f, 16f);
            _skipContainer.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.65f);

            var fillGo = new GameObject("SkipFill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(_skipContainer.transform, false);
            RectTransform fillRect = fillGo.GetComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = new Vector2(2f, 2f);
            fillRect.offsetMax = new Vector2(-2f, -2f);
            _skipFillImage = fillGo.GetComponent<Image>();
            _skipFillImage.color = Color.white;
            _skipFillImage.type = Image.Type.Filled;
            _skipFillImage.fillMethod = Image.FillMethod.Horizontal;
            _skipFillImage.fillAmount = 0f;
            _skipContainer.SetActive(false);
        }

        private static RectTransform CreateStretchedImage(string name, Transform parent, Color color, out Image image)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }
    }
}
