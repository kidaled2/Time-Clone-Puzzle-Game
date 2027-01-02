using UnityEngine;

namespace TimeClone.UI
{
    /// <summary>
    /// Keeps the menu column and the 3D board side by side: menu left and board right on wide screens; title, board,
    /// then buttons from top to bottom on tall ones. Only moves the camera across its view plane, never turns it.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class MenuLayout : MonoBehaviour
    {
        // Baked scenery ends here, in world units from the middle of the screen (visible_uv in build_backdrops.py).
        private const float SceneryHalfWidth = 14.4f;
        private const float SceneryHalfHeight = 13.2f;
        // Half of the button column with a margin to the screen edge, in canvas units.
        private const float ColumnHalfWidth = 294f;

        [SerializeField] private RectTransform canvasRect;
        [SerializeField] private RectTransform menuPanel;
        [SerializeField] private RectTransform logo;
        [SerializeField] private RectTransform shade;
        [Tooltip("Half of the board's size on screen with a small margin, in world units.")]
        [SerializeField, Min(0f)] private float boardHalfWidth = 4.7f;
        [SerializeField, Min(0f)] private float boardHalfHeight = 3.2f;

        [Header("Wide screens")]
        [SerializeField] private float wideLogoWidth = 760f;
        [SerializeField] private float wideLogoY = 288f;

        [Header("Tall screens")]
        [SerializeField] private float tallLogoWidth = 880f;
        [SerializeField] private float tallLogoY = 700f;
        [Tooltip("Canvas units from the lowest slab down to the middle of the menu panel.")]
        [SerializeField] private float tallButtonsGap = 35f;
        [SerializeField] private float tallBoardRise = 0.6f;

        private Camera menuCamera;
        private Vector3 centredPosition;
        private Vector2 appliedCanvas;
        private float appliedSize;

        private void Awake()
        {
            menuCamera = GetComponent<Camera>();
            centredPosition = transform.position;
        }

        private void LateUpdate()
        {
            Vector2 canvas = canvasRect.rect.size;
            float size = menuCamera.orthographicSize;
            if (canvas != appliedCanvas || !Mathf.Approximately(size, appliedSize))
            {
                appliedCanvas = canvas;
                appliedSize = size;
                Apply(canvas, size);
            }
        }

        private void Apply(Vector2 canvas, float size)
        {
            bool wide = canvas.x > canvas.y;
            Vector2 column;
            float maxLogoWidth;
            if (wide)
            {
                float half = size * menuCamera.aspect;
                float boardX = Mathf.Max(0f, Mathf.Min(half - boardHalfWidth, SceneryHalfWidth - half));
                float columnX = (boardX - boardHalfWidth - half) * 0.5f;
                float unitsToCanvas = canvas.x / (2f * half);
                column = new Vector2(columnX * unitsToCanvas, 0f);
                maxLogoWidth = Mathf.Max(480f, (half + boardX - boardHalfWidth) * unitsToCanvas * 0.92f);
                transform.position = centredPosition - transform.right * boardX;
            }
            else
            {
                float rise = Mathf.Clamp(SceneryHalfHeight - size, 0f, tallBoardRise);
                float boardBottom = (rise - boardHalfHeight) * canvas.y / (2f * size);
                column = new Vector2(0f, boardBottom - tallButtonsGap);
                maxLogoWidth = canvas.x * 0.94f;
                transform.position = centredPosition - transform.up * rise;
            }

            // Nearly square screens leave less room beside the board than the buttons need.
            float scale = Mathf.Min(1f, (canvas.x * 0.5f - Mathf.Abs(column.x)) / ColumnHalfWidth);
            menuPanel.anchoredPosition = column;
            menuPanel.localScale = new Vector3(scale, scale, 1f);
            float width = Mathf.Min(wide ? wideLogoWidth : tallLogoWidth, maxLogoWidth);
            float height = width * logo.sizeDelta.y / logo.sizeDelta.x;
            float top = canvas.y * 0.5f - height * 0.5f - 20f;
            logo.sizeDelta = new Vector2(width, height) / scale;
            logo.anchoredPosition = new Vector2(0f, (Mathf.Min(wide ? wideLogoY : tallLogoY, top) - column.y) / scale);

            // The shade is dark on its left side; tall screens keep the scenery clear.
            shade.gameObject.SetActive(wide);
            shade.anchorMax = new Vector2(Mathf.Clamp01(1f + 1.5f * column.x / canvas.x), 1f);
        }
    }
}
