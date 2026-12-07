using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;

namespace Assets.Scripts.Objects.Interactions
{
    public class PopUp : Interaction
    {
        [SerializeField] GameObject popUp;
        bool poppedUp = false;
        // Lets the pause menu know Escape was meant for a pop-up.
        public static bool IsAnyOpen = false;
        public static int LastClosedFrame = -1;
        ObjectInteraction objInteraction;
        private void Awake()
        {
            objInteraction = FindObjectOfType<ObjectInteraction>();
        }
		private void Update()
		{
            if (Input.GetKeyDown(KeyCode.Escape) && poppedUp && !PauseScreen.Paused) {
                DoAction();
            }
		}
		public override void DoAction()
        {
            if (objInteraction.PopUpOpened && !poppedUp)
            {
                return;
            }
            poppedUp = !poppedUp;
            IsAnyOpen = poppedUp;
            if (!poppedUp)
            {
                LastClosedFrame = Time.frameCount;
            }
            if (_pop != null) { StopCoroutine(_pop); _pop = null; }
            if (poppedUp)
            {
                popUp.SetActive(true);
                FitToScreen();
                _pop = StartCoroutine(PopOpen());
            }
            else
            {
                // The object click already blipped on the way in; closing gets its own, lower.
                if (objInteraction != null) objInteraction.PlayBlip(ClosePitch, 0.8f);
                if (isActiveAndEnabled) _pop = StartCoroutine(PopClosed());
                else popUp.SetActive(false);
            }
            Time.timeScale = poppedUp ? 0 : Stopwatch.TimeIntervals[StoryDatastore.Instance.GameTimeSpeedIndex];
            Debug.Log("Popped up");
            objInteraction.PopUpOpened = poppedUp;
            Debug.Log($"Set pop up opened to {poppedUp}");
            EndAction();
        }
        // ---- Layout ---------------------------------------------------------------------------------
        // Every pop-up is laid out the same way each time it opens, whatever size it was given in the scene
        // and whatever shape the screen is: the picture is made as big as fits, and the close button sits in
        // the same corner of the screen. Sizes are in canvas units (the canvas is 1920 wide).
        const float MaxScreenWidth = 0.86f;   // of the screen the picture may cover
        const float MaxScreenHeight = 0.90f;
        const float CloseButtonSize = 68f;
        const float CloseButtonMargin = 28f;  // gap between the button and the top / right screen edges

        // Sizes the picture steps through as the pop-up opens / closes (1 = full size), a few held frames each,
        // on real time because the game is paused while a pop-up is up.
        static readonly float[] OpenFrames = { 0.90f, 1.04f };
        static readonly float[] CloseFrames = { 0.94f };
        const float PopFrameTime = 0.045f;
        const float ClosePitch = 0.82f;
        Coroutine _pop;
        RectTransform _picture, _closeButton;

        IEnumerator PopOpen()
        {
            foreach (float size in OpenFrames)
            {
                SetPopSize(size);
                yield return new WaitForSecondsRealtime(PopFrameTime);
            }
            SetPopSize(1f);
            _pop = null;
        }
        IEnumerator PopClosed()
        {
            foreach (float size in CloseFrames)
            {
                SetPopSize(size);
                yield return new WaitForSecondsRealtime(PopFrameTime);
            }
            SetPopSize(1f);
            if (popUp != null) popUp.SetActive(false);
            _pop = null;
        }
        void SetPopSize(float size)
        {
            if (_picture != null) _picture.localScale = new Vector3(size, size, 1f);
            // The close button is hidden for these few frames so it appears once the picture has settled.
            if (_closeButton != null && size == 1f) _closeButton.gameObject.SetActive(true);
            else if (_closeButton != null) _closeButton.gameObject.SetActive(false);
        }

        void FitToScreen()
        {
            if (popUp == null) return;
            Canvas canvas = popUp.GetComponentInParent<Canvas>();
            if (canvas == null) return;
            var canvasRect = (RectTransform)canvas.rootCanvas.transform;
            Vector2 screen = canvasRect.rect.size;
            if (screen.x <= 0f || screen.y <= 0f) return;

            Button close = popUp.GetComponentInChildren<Button>(true);
            Image picture = null, dim = null;
            float pictureArea = 0f;
            foreach (Image image in popUp.GetComponentsInChildren<Image>(true))
            {
                if (close != null && image.transform.IsChildOf(close.transform)) continue;
                if (image.sprite == null) { if (dim == null) dim = image; continue; }
                Vector3 size = Vector3.Scale(image.rectTransform.rect.size, image.rectTransform.lossyScale);
                float area = Mathf.Abs(size.x * size.y);
                if (picture == null || area > pictureArea) { picture = image; pictureArea = area; }
            }

            Vector3 centre = canvasRect.TransformPoint(canvasRect.rect.center);

            if (picture != null)
            {
                // Largest size with the picture's own proportions that fits inside the allowed part of the screen.
                Vector2 art = picture.sprite.rect.size;
                float fit = Mathf.Min(screen.x * MaxScreenWidth / art.x, screen.y * MaxScreenHeight / art.y);
                Place(picture.rectTransform, canvasRect, centre, art * fit);
            }
            _picture = picture != null ? picture.rectTransform : null;
            _closeButton = close != null ? (RectTransform)close.transform : null;
            if (dim != null)
            {
                // The darkening behind the picture always covers the whole screen.
                Place(dim.rectTransform, canvasRect, centre, screen * 1.5f);
            }
            if (close != null)
            {
                float inset = CloseButtonMargin + CloseButtonSize * 0.5f;
                Vector2 corner = canvasRect.rect.max - new Vector2(inset, inset);
                Place((RectTransform)close.transform, canvasRect, canvasRect.TransformPoint(corner), new Vector2(CloseButtonSize, CloseButtonSize));
                close.transform.SetAsLastSibling();
            }
        }

        /// <summary>Puts a UI element at a world position with a size given in canvas units, clearing any scale it had.</summary>
        static void Place(RectTransform rect, RectTransform canvasRect, Vector3 worldPosition, Vector2 canvasSize)
        {
            // Parents between the element and the canvas may be scaled; cancel that out.
            Vector3 parentScale = rect.parent != null ? rect.parent.lossyScale : Vector3.one;
            Vector3 canvasScale = canvasRect.lossyScale;
            float sx = Mathf.Approximately(parentScale.x, 0f) ? 1f : canvasScale.x / parentScale.x;
            float sy = Mathf.Approximately(parentScale.y, 0f) ? 1f : canvasScale.y / parentScale.y;
            rect.localRotation = Quaternion.identity;
            rect.localScale = Vector3.one;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(canvasSize.x * sx, canvasSize.y * sy);
            rect.position = worldPosition;
        }

        private void OnDestroy()
        {
            if (poppedUp)
            {
                IsAnyOpen = false;
            }
        }
        public override void LoadData(StoryDatastore data)
        {
        }

        public override void SaveData(StoryDatastore data)
        {

        }
    }
}
