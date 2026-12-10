using System.Collections;
using UnityEngine;

public class BouncingObject : Interaction
{
    [Tooltip("Plays the hop this many times slower than real gravity, so Amber has more of a chance to see it move.")]
    [SerializeField] float slowMotion = 1.3f;

    public override void LoadData(StoryDatastore data)
    {

    }

    public override void SaveData(StoryDatastore data)
    {

    }

    // Update is called once per frame
    public override void DoAction()
    {
        StartCoroutine(Bounce());
    }

    IEnumerator Bounce()
    {
        Vector3 initialPosition = transform.position;
        float impulseVelocity = 5f;
        float g = Physics.gravity.y;

        float endTime = impulseVelocity / -g;

        float slow = Mathf.Max(0.1f, slowMotion);
        for (float t = 0; t <= endTime * slow; t += Time.deltaTime)
        {
            float tt = t / slow;
            transform.position = initialPosition 
                + Vector3.up * (impulseVelocity * tt + g * tt * tt);
            yield return new WaitForEndOfFrame();
        }

        transform.position = initialPosition;

        EndAction();
    }
}
