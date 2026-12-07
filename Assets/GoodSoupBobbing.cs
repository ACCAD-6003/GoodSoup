using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class GoodSoupBobbing : MonoBehaviour
{
    private Vector3 titleSize;
    public List<GameObject> buttons;
    public GameObject soup;
    private Vector3 buttonSize;
    private static Vector3 initialPosition = Vector3.zero;
    public AudioSource src;
    public AudioClip whoosh;
    [SerializeField] Material _amberFaceMaterial;
    /// <summary>True while the logo is still flying in; the letters can't be clicked until it has landed.</summary>
    public bool IntroRunning => _introRunning;
    private void OnEnable()
    {
        // Clickable letters (and Amber falling off her O) need no scene setup.
        if (GetComponent<LogoLetters>() == null) gameObject.AddComponent<LogoLetters>();
        
		Texture2D text = Resources.Load<Texture2D>("Textures/FacialExpressions/" + AmberVisual.faceToTexture[StoryDatastore.Instance.FaceOption.Value]);
        _amberFaceMaterial.SetTexture("_BaseMap", text);

        if (initialPosition == Vector3.zero) {
            initialPosition = transform.localPosition;
        }
        if (Globals.FirstTitleScreen)
        {

            titleSize = transform.localScale;

            transform.localPosition -= new Vector3(0, 150, 0);
            transform.localScale = Vector3.zero;
            foreach (var button in buttons)
            {
                buttonSize = button.transform.localScale;
                button.transform.localScale = Vector3.zero;
            }
            _introRunning = true;
            StartCoroutine(TitleScreenAnimation());
        }
        else
        {
            StartCoroutine(BobbingAnimation());
            StartCoroutine(RotationCoroutine());
        }
    }

    private IEnumerator TitleScreenAnimation()
    {
		yield return new WaitForSeconds(1f);
		StartCoroutine(EndingSetup.EnlargeAndShrinkTransform(transform, titleSize.x * 1.35f, 1f, titleSize.x, 0.5f));
        yield return new WaitForSeconds(0.5f);
        src.PlayOneShot(whoosh);
        yield return new WaitForSeconds(1f);

        float lerpTime = 1.0f;
        float elapsedTime = 0.0f;
        Vector3 startPosition = transform.localPosition;

        while (elapsedTime < lerpTime)
        {
            // Lerp from the lowered position back to the initial position
            transform.localPosition = Vector3.Lerp(startPosition, initialPosition, Mathf.Sin((elapsedTime / lerpTime) * Mathf.PI * 0.5f)); // Using sine curve for easing
            elapsedTime += Time.deltaTime;
            yield return null;
        }

        // Ensure we end up exactly at the initial position
        transform.localPosition = initialPosition;

        StartCoroutine(BobbingAnimation());
        StartCoroutine(RotationCoroutine());

        foreach (var button in buttons)
        {
            StartCoroutine(EndingSetup.EnlargeAndShrinkTransform(button.transform, buttonSize.x * 1.1f, 0.5f, buttonSize.x, 0.25f));
            src.PlayOneShot(whoosh);
            yield return new WaitForSeconds(0.5f);
        }
        _introRunning = false;
    }
    private bool _introRunning = false;
    private void OnDisable()
    {
        // Leaving the title mid-intro (e.g. clicking ENDINGS early) killed the coroutine and
        // left the remaining buttons at scale zero for good. Snap everything to its final state.
        if (!_introRunning) return;
        _introRunning = false;
        transform.localScale = titleSize;
        transform.localPosition = initialPosition;
        foreach (var button in buttons)
        {
            button.transform.localScale = buttonSize;
        }
    }

    IEnumerator BobbingAnimation()
    {
        float bobRange = 10f;
        float bobSpeed = 0.75f;

        while (true)
        {
            // Calculate the vertical offset using a sine function
            float yOffset = Mathf.Sin(Time.time * bobSpeed) * bobRange;

            // Apply the offset to the object's position
            transform.localPosition = initialPosition + new Vector3(0, yOffset, 0);

            yield return null;
        }
    }

    IEnumerator RotationCoroutine()
    {
        float initialAngle = -55f; // Initial angle of the object
        float tiltAngle = 60f; // Angle to tilt from the initial position
        float rotationSpeed = 1f; // Speed of rotation during tilt state
        float quickRotationSpeed = -360f; // Speed of rotation during the quick rotation state

        while (true)
        {
            for (int i = 0; i < 2; i++)
            {
                float startAngle = initialAngle + (i % 2 == 0 ? tiltAngle : -tiltAngle);
                float targetAngle = initialAngle + (i % 2 == 0 ? -tiltAngle : tiltAngle);
                float elapsedTime = 0f;

                while (elapsedTime < Mathf.PI)
                {
                    float t = Mathf.Sin(elapsedTime) * 0.5f + 0.5f;
                    float angle = Mathf.Lerp(startAngle, targetAngle, t);
                    soup.transform.localRotation = Quaternion.Euler(angle, 0f, 0f);
                    elapsedTime += Time.deltaTime * rotationSpeed;
                    yield return null;
                }
            }
            float totalRotation = 0f;
            while (totalRotation > -360f)
            {
                float rotationAmount = quickRotationSpeed * Time.deltaTime;
                soup.transform.Rotate(Vector3.right, rotationAmount, Space.Self);
                totalRotation += rotationAmount;
                yield return null;
            }
        }
    }



}
