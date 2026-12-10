using Sirenix.Serialization;
using System;
using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;

public abstract class Interaction : MonoBehaviour
{
	[Tooltip("Optional ID used for some objects for persistence")]
	[SerializeField]
	public int interactionId;

	[Tooltip("Sound that plays when interaction is performed. Requires audiosource.")]
	[SerializeField]
	public AudioClip interactionSound;
	[Range(0.0f, 1f)]
	public float interactionVol = 0.5f;
	public bool toggleSound = false;

	[DoNotSerialize]
	bool toggled = false;

	public event Action OnActionStarted;
	public event Action OnActionEnding;
	[SerializeField]
	public bool singleUse = false;
	[DoNotSerialize]
	public bool usedUp = false;

	[SerializeField]
	public Vector3 AssociatedDirection = Vector3.forward;

	[SerializeField]
	public bool isPlayer = true;

	[SerializeField]
	private bool _isInProgress;

	[NonSerialized]
	private AudioSource _audioSource;

	[SerializeField, Range(0.1f, 5f)]
	private float fadeDuration = 1f;

	private Coroutine fadeCoroutine;

	protected virtual void Start()
	{
		LoadData(StoryDatastore.Instance);
		if (interactionSound)
		{
			_audioSource = gameObject.AddComponent<AudioSource>();
			if (toggleSound)
			{
				_audioSource.loop = true;
				_audioSource.volume = 0; // Start with volume at 0 for toggled state.
			}
		}
	}

	public abstract void LoadData(StoryDatastore data);
	public abstract void SaveData(StoryDatastore data);

	public bool IsInProgress
	{
		get
		{
			return _isInProgress || usedUp;
		}
		private set
		{
			if (value == _isInProgress)
			{
				return;
			}

			if (value)
			{
				OnActionStarted?.Invoke();
			}
			else
			{
				OnActionEnding?.Invoke();
			}

			_isInProgress = value;
		}
	}
	public void PutInProgress()
	{
		if (IsInProgress)
		{
			return;
		}

		IsInProgress = true;
	}

	public void StartAction()
	{
		Debug.Log("Starting action");
		if (IsInProgress)
		{
			Debug.Log("Action already in progress");
			return;
		}

		if (_audioSource)
		{
			if (toggleSound)
			{
				toggled = !toggled;

				if (fadeCoroutine != null)
				{
					StopCoroutine(fadeCoroutine);
				}

				if (toggled)
				{
					_audioSource.clip = interactionSound;
					_audioSource.volume = 0; // Start fade-in from 0 volume.
					_audioSource.Play();
					fadeCoroutine = StartCoroutine(FadeAudioVolume(_audioSource, interactionVol, fadeDuration));
				}
				else
				{
					fadeCoroutine = StartCoroutine(FadeAudioVolume(_audioSource, 0, fadeDuration, () => _audioSource.Stop()));
				}
			}
			else
			{
				_audioSource.PlayOneShot(interactionSound, interactionVol);
			}
		}

		IsInProgress = true;

		// The player's clicks pop the object (ObjectInteraction); give Amber's own uses the same pop.
		if (!isPlayer)
		{
			var used = GetComponentInParent<InteractableObject>();
			InteractionPunch.Play(used != null ? used.transform : transform, this);
		}

		DoAction();
	}

	public abstract void DoAction();

	/// <summary>
	/// Anything about this object's state that can't be seen by looking at the object itself (for example
	/// which of two separate objects is showing). Used to tell whether the player put a thing back the way
	/// Amber last saw it.
	/// </summary>
	public virtual string HiddenState => "";

	public enum CloseCallRule
	{
		/// <summary>She never gets spooked by this one (instant shuffles, subtle changes).</summary>
		Never,
		/// <summary>Only if she sees it while it's actually moving (a bounce, a book falling).</summary>
		SeenMoving,
		/// <summary>An instant swap: only if something pops into or out of view inside her line of sight at that very
		/// moment (a shirt appearing on the bed she's looking at). If nothing changes where she's looking, it's free.</summary>
		AppearsInSight,
		/// <summary>If she sees it moving, or catches it looking different shortly after (writing on the mirror).</summary>
		SeenChanged,
	}

	/// <summary>When Amber catching this interaction gives her a close call. See ObjectInteraction.</summary>
	public virtual CloseCallRule CloseCall => CloseCallRule.SeenMoving;

	/// <summary>True while the object is visibly in motion because of this interaction.</summary>
	[Tooltip("Small icon in her reaction bubble when this sets her off (a file in Resources/Textures/BubbleIcons/Accents). Empty guesses from the object's name.")]
	[SerializeField] string accentKey;
	public string AccentKey => accentKey;

	public virtual bool IsVisiblyMoving => IsInProgress && !usedUp;

	[Tooltip("Loud enough that Amber notices it from anywhere in the room once she is awake (the alarm clock), even if she can't see it.")]
	[SerializeField]
	public bool amberHearsIt = false;

	public void EndAction()
	{
		IsInProgress = false;
		if (singleUse)
		{
			usedUp = true;
		}
	}

	private IEnumerator FadeAudioVolume(AudioSource source, float targetVolume, float duration, Action onComplete = null)
	{
		float startVolume = source.volume;
		float elapsedTime = 0;

		while (elapsedTime < duration)
		{
			elapsedTime += Time.deltaTime;
			source.volume = Mathf.Lerp(startVolume, targetVolume, elapsedTime / duration);
			yield return null;
		}

		source.volume = targetVolume;
		onComplete?.Invoke();
	}
}
