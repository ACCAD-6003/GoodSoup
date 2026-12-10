using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ChangeRadiatorTemp : Interaction
{
    [SerializeField] Material radiatorMaterial, towelMaterial;
    // The pixel-art shader calls its colour "_BaseColor", so Material.color (which looks for "_Color") does nothing on it.
    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int ColorId = Shader.PropertyToID("_Color");
    static int TintId(Material mat) => mat.HasProperty(BaseColorId) ? BaseColorId : ColorId;
    static Color GetTint(Material mat) => mat.GetColor(TintId(mat));
    static void SetTint(Material mat, Color color) => mat.SetColor(TintId(mat), color);
    void Awake()
    {
        // Match the saved state instead of always starting cold.
        bool hot = StoryDatastore.Instance != null && StoryDatastore.Instance.RadiatorHot.Value;
        SetTint(radiatorMaterial, hot ? new Color(0.7764705882352941f, 0.44313725490196076f, 0.44313725490196076f) : new Color(0.76f, 0.76f, 0.76f));
        SetTint(towelMaterial, hot ? new Color(0.9176470588235294f, 0.4980392156862745f, 0.6078431372549019f) : new Color(0.9764705882352941f, 0.7843137254901961f, 0.8352941176470589f));
    }
    // The colour shift is too subtle for her to notice.
    public override CloseCallRule CloseCall => CloseCallRule.Never;

    public override void DoAction()
    {
        if (StoryDatastore.Instance.RadiatorHot.Value)
        {
            StartCoroutine(CoolDown());
        }
        else
        {
            StartCoroutine(HeatUp());
        }
        StoryDatastore.Instance.RadiatorHot.Value = !StoryDatastore.Instance.RadiatorHot.Value;
    }
    IEnumerator HeatUp() {
        yield return ChangeColor(GetTint(radiatorMaterial), new Color(0.7764705882352941f, 0.44313725490196076f, 0.44313725490196076f), radiatorMaterial);
        yield return ChangeColor(GetTint(towelMaterial), new Color(0.9176470588235294f, 0.4980392156862745f, 0.6078431372549019f), towelMaterial);
        StoryDatastore.Instance.TowelHot.Value = true;
        EndAction();
    }
    IEnumerator CoolDown()
    {
        yield return ChangeColor(GetTint(radiatorMaterial), new Color(0.76f, 0.76f, 0.76f), radiatorMaterial);
        yield return ChangeColor(GetTint(towelMaterial), new Color(0.9764705882352941f, 0.7843137254901961f, 0.8352941176470589f), towelMaterial);
        StoryDatastore.Instance.TowelHot.Value = false;
        EndAction();
    }

    IEnumerator ChangeColor(Color from, Color to, Material mat)
    {
        float duration = 1f; // Duration of the color change
        float elapsedTime = 0f;

        while (elapsedTime < duration)
        {
            elapsedTime += Time.deltaTime;
            SetTint(mat, Color.Lerp(from, to, elapsedTime / duration));
            yield return null;
        }
    }
    public override void LoadData(StoryDatastore data)
    {
        // doesnt save yet
    }

    public override void SaveData(StoryDatastore data)
    {
        // doesnt save yet
    }
}
