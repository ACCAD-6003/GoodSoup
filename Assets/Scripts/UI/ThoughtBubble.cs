using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System.Collections;

public class ThoughtBubble : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{


    public static Vector3 offset;
    public float hoverTransparency = 0.05f; 
    public float transitionDuration = 0.5f;
    public Image mainIcon, secondaryIcon, timerIcon;

    private RectTransform canvasRectTransform;
    private RectTransform imageRectTransform;
    private Image[] images;
    private Color[] originalColors; 

    private void Awake()
    {
        // Get the RectTransform of the canvas and the image
        canvasRectTransform = GetComponentInParent<Canvas>().GetComponent<RectTransform>();
        imageRectTransform = GetComponent<RectTransform>();

        // Get all Image components from the RectTransform and its children
        images = GetComponentsInChildren<Image>();

        // Store original colors of the images
        originalColors = new Color[images.Length];
        for (int i = 0; i < images.Length; i++)
        {
            originalColors[i] = images[i].color;
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        // Change transparency of all images to hoverTransparency value
        FadeTo(hoverTransparency);
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        // Change transparency of all images back to their original values
        FadeTo(1f);
    }

    private Coroutine _fade;
    private void FadeTo(float alpha)
    {
        if (_fade != null)
        {
            StopCoroutine(_fade);
        }
        _fade = StartCoroutine(ChangeTransparency(alpha));
    }

    private void OnDisable()
    {
        // The bubble gets hidden while the mouse is still over it; without this it would
        // come back nearly invisible the next time it is shown.
        _fade = null;
        if (images == null) return;
        for (int i = 0; i < images.Length; i++)
        {
            if (images[i] == null) continue;
            Color c = images[i].color;
            c.a = 1f;
            images[i].color = c;
        }
    }

    private IEnumerator ChangeTransparency(float targetAlpha)
    {
        // Calculate the step value for the transition based on the duration
        float step = Mathf.Abs((targetAlpha - images[0].color.a) / transitionDuration);

        // Transition each image's transparency
        for (float t = 0; t <= transitionDuration; t += Time.deltaTime)
        {
            for (int i = 0; i < images.Length; i++)
            {
                Color newColor = images[i].color;
                newColor.a = Mathf.MoveTowards(images[i].color.a, targetAlpha, step * Time.deltaTime);
                images[i].color = newColor;
            }
            yield return null;
        }

        // Ensure that all images reach exactly the targetAlpha
        for (int i = 0; i < images.Length; i++)
        {
            Color finalColor = images[i].color;
            finalColor.a = targetAlpha;
            images[i].color = finalColor;
        }
    }
}