using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BlowBooksOffShelf : IFanAction
{
    [SerializeField] Interaction _interaction;
    [SerializeField] List<PullObjectWithPhysics> _books;
    public override void FanAligned()
    {
        foreach (var book in _books)
        {
            if (book != null)
            {
                book.Blow();
            }
        }
        // The fan is normally released when a blown book hits the floor. If the books are
        // already down nothing ever collides, so release it on a timer as a fallback.
        StartCoroutine(ReleaseFanAfterDelay());
    }
    IEnumerator ReleaseFanAfterDelay()
    {
        yield return new WaitForSeconds(2.5f);
        _interaction.EndAction();
    }

    public override void FanUnaligned()
    {
        _interaction.EndAction();
    }
}
