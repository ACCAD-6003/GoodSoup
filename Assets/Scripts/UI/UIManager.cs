using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using static Assets.Scripts.UI.UIElements;

namespace Assets.Scripts.UI
{
    internal class UIManager : MonoBehaviour
    {
        [SerializeField] ThoughtBubble bubble;
        [SerializeField] UIElements icons;
        [SerializeField] GameObject primaryUI;
		[SerializeField] AudioSource src;
		private Coroutine bubbleCoroutine;

        private static UIManager instance;
        public static UIManager Instance { get => instance; private set { instance = value; } }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            if (bubble != null) _bubbleRestingScale = bubble.transform.localScale;
            ClearBubble();
            Instance = this;
            DontDestroyOnLoad(gameObject);

			SceneManager.sceneLoaded += OnSceneLoaded;
		}

		private void OnDestroy()
		{
			// Without this the callback outlives the object and throws on every scene load of the next run,
			// which also stops the callbacks registered after it from running.
			if (Instance == this)
			{
				SceneManager.sceneLoaded -= OnSceneLoaded;
				Instance = null;
			}
		}

		private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
		{
			// The Start scene (and its HUD) is already unloaded when an ending scene loads.
			if (primaryUI == null) return;
			if (scene.name == "AtSchool")
			{
				primaryUI.SetActive(false);
				// Don't carry a leftover thought bubble to school and back.
				_clearBubbleOnNextRoom = true;
				StopAndClearBubble();
			}
			else
			{
				primaryUI.SetActive(true);
				if (_clearBubbleOnNextRoom)
				{
					_clearBubbleOnNextRoom = false;
					StopAndClearBubble();
				}
			}
		}

		// ---- Mood feedback ------------------------------------------------------------------------------
		// Whenever one of Amber's moods goes up, the thought bubble bounces (bigger for a bigger change) and her
		// voice clip is pitched up a little with it. If nothing put a bubble up for the change, the matching
		// mood bubble is shown briefly so the player can always see that something they did landed.
		[Header("Mood feedback")]
		[SerializeField] bool bounceBubbleOnMoodChange = true;
		[Tooltip("Show a short mood bubble when a mood goes up and nothing else showed one.")]
		[SerializeField] bool showBubbleForSilentMoodChanges = true;
		[SerializeField] float silentMoodBubbleSeconds = 1.5f;

		// Bubble sizes on each held frame, for a full-strength bounce (1 = resting size).
		private static readonly float[] BounceFrames = { 1.22f, 0.94f, 1.07f };
		private const float BounceFrameTime = 0.05f;
		// A change this big (or bigger) gives the full bounce and the full pitch lift.
		private const float FullStrengthChange = 3f;
		private const float MaxPitchLift = 0.14f;
		private const float BubblePitchVariation = 0.04f;

		private Vector3 _bubbleRestingScale = Vector3.one;
		private Coroutine _bounce;
		private StoryDatastore _watched;
		private float _lastParanoia, _lastAnnoyance, _lastHappiness;
		private float _pitchLiftUntil;
		private int _bubbleShownFrame = -1;

		private void Update()
		{
			var data = StoryDatastore.Instance;
			if (data == null) { _watched = null; return; }
			if (data != _watched)
			{
				// New run or loaded save: start from its numbers rather than reacting to the jump.
				_watched = data;
				_lastParanoia = data.Paranoia.Value;
				_lastAnnoyance = data.Annoyance.Value;
				_lastHappiness = data.Happiness.Value;
				return;
			}
			MoodChanged(ref _lastParanoia, data.Paranoia.Value, BubbleIcon.PARANOID);
			MoodChanged(ref _lastAnnoyance, data.Annoyance.Value, BubbleIcon.ANNOYANCE);
			MoodChanged(ref _lastHappiness, data.Happiness.Value, BubbleIcon.HAPPY);
		}

		private void MoodChanged(ref float last, float now, BubbleIcon icon)
		{
			float change = now - last;
			last = now;
			// Only rises, and nothing as large as a save being loaded.
			if (!bounceBubbleOnMoodChange || change <= 0.01f || change > 6f) return;
			if (primaryUI == null || !primaryUI.activeInHierarchy) return;
			float strength = Mathf.Clamp01(change / FullStrengthChange);
			if (src != null)
			{
				src.pitch = 1f + MaxPitchLift * strength;
				_pitchLiftUntil = Time.unscaledTime + 0.4f;
			}
			StartCoroutine(ReactToMood(icon, Mathf.Lerp(0.45f, 1f, strength)));
		}

		private IEnumerator ReactToMood(BubbleIcon icon, float strength)
		{
			// Give whatever caused the change a moment to put its own bubble up first.
			yield return new WaitForSecondsRealtime(0.12f);
			if (bubble == null) yield break;
			if (!bubble.gameObject.activeSelf)
			{
				if (!showBubbleForSilentMoodChanges) yield break;
				DisplaySimpleBubbleForSeconds(icon, silentMoodBubbleSeconds);
				if (!bubble.gameObject.activeSelf) yield break;
			}
			Bounce(strength);
		}

		private void Bounce(float strength)
		{
			if (bubble == null || !isActiveAndEnabled) return;
			if (_bounce != null) StopCoroutine(_bounce);
			_bounce = StartCoroutine(BounceRoutine(strength));
		}

		private IEnumerator BounceRoutine(float strength)
		{
			foreach (float frame in BounceFrames)
			{
				bubble.transform.localScale = _bubbleRestingScale * (1f + (frame - 1f) * strength);
				yield return new WaitForSecondsRealtime(BounceFrameTime);
			}
			bubble.transform.localScale = _bubbleRestingScale;
			_bounce = null;
		}

		private bool _clearBubbleOnNextRoom = false;
		private void StopAndClearBubble()
		{
			if (bubbleCoroutine != null)
			{
				StopCoroutine(bubbleCoroutine);
			}
			ClearBubble();
		}

		public void ClearBubble()
        {
            _hasStanding = false;
            if (bubbleCoroutine != null)
            {
                bubbleCoroutine = null;
            }
            if (_bounce != null) { StopCoroutine(_bounce); _bounce = null; }
            bubble.transform.localScale = _bubbleRestingScale;
            bubble.mainIcon.sprite = null;
            SetAccent(null);
            bubble.gameObject.SetActive(false);
        }

        // ---- Accent: a small icon of whatever caused the reaction, in the bubble's corner ----------------------
        private Sprite _accentForNext;
        private bool _accentPlaced;
        // Badge size and inset from the bubble's bottom-right corner, in the bubble's own units (the icon is 70x63).
        private const float AccentSize = 22f;
        private static readonly Vector2 AccentNudge = new Vector2(-9f, 9f);

        private void SetAccent(Sprite accent)
        {
            if (bubble == null || bubble.secondaryIcon == null) return;
            if (!_accentPlaced && accent != null)
            {
                // The spare slot sits over the main icon at full size; make it a small badge in the corner instead.
                _accentPlaced = true;
                var rt = bubble.secondaryIcon.rectTransform;
                var main = bubble.mainIcon.rectTransform;
                rt.SetParent(main.parent, false);
                rt.SetAsLastSibling();
                rt.anchorMin = rt.anchorMax = main.anchorMin;
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.localScale = Vector3.one;
                rt.sizeDelta = new Vector2(AccentSize, AccentSize);
                rt.anchoredPosition = main.anchoredPosition + new Vector2(main.sizeDelta.x * 0.5f, -main.sizeDelta.y * 0.5f) + AccentNudge;
                bubble.secondaryIcon.raycastTarget = false;
            }
            bubble.secondaryIcon.sprite = accent;
            bubble.secondaryIcon.enabled = accent != null;
            if (accent != null) bubble.secondaryIcon.preserveAspect = true;
        }

        /// <summary>A quick reaction with a small icon of its cause in the corner (see ReactionAccents).</summary>
        public void DisplayQuickReaction(BubbleIcon icon, float seconds, Sprite accent)
        {
            bool repeat = JustReacted(icon);
            _accentForNext = accent;
            DisplayQuickReaction(icon, seconds);
            _accentForNext = null;
            // Same scare again moments later: the bubble stays up, but show what set her off this time.
            if (repeat && accent != null) SetAccent(accent);
        }
        private void DisplayIcon(BubbleIcon icon) {
            if (icons.Bubbles == null || !icons.Bubbles.TryGetValue(icon, out var iconData))
            {
                Debug.LogWarning($"No bubble data for {icon}");
                bubble.gameObject.SetActive(false);
                return;
            }
            bubble.gameObject.SetActive(true);
			bubble.mainIcon.sprite = iconData.icon;
			SetAccent(_accentForNext);
			_accentForNext = null;
			_shownIcon = icon;
			_shownAt = Time.unscaledTime;
			// Every bubble lands with a small pop; her voice varies a touch unless a mood change just set its pitch.
			if (_bubbleShownFrame != Time.frameCount) Bounce(0.45f);
			_bubbleShownFrame = Time.frameCount;
			if (src != null && Time.unscaledTime >= _pitchLiftUntil)
				src.pitch = UnityEngine.Random.Range(1f - BubblePitchVariation, 1f + BubblePitchVariation);
            var clips = iconData.audioClips.Count;
            if (clips > 0) 
            {
				var clip = iconData.audioClips[UnityEngine.Random.Range(0, clips)];
				if (clip != null)
				{
					src.PlayOneShot(clip);
				}
				else
				{
					Debug.LogWarning($"Null audio clip for icon: {icon}");
				}
			}
		}

        // ---- One reaction per scare ----------------------------------------------------------------------
        // Two things can set Amber off almost at once (she spots the fan and the recipe in the same glance).
        // The moods still both count, but she only reacts out loud once: asking for the bubble that is already
        // up, this soon after it appeared, just keeps it up a little longer.
        private const float RepeatReactionWindow = 2.5f;
        private BubbleIcon _shownIcon;
        private float _shownAt = -100f;

        /// <summary>True if this bubble went up moments ago and is still showing.</summary>
        public bool JustReacted(BubbleIcon icon)
        {
            // Only for being spooked. Annoyed and happy moments in quick succession are separate beats
            // the player needs to hear individually.
            if (icon != BubbleIcon.PARANOID) return false;
            return bubble != null && bubble.gameObject.activeSelf && icon == _shownIcon
                && Time.unscaledTime - _shownAt < RepeatReactionWindow;
        }

        /// <summary>True while this bubble is up.</summary>
        public bool IsShowing(BubbleIcon icon)
        {
            return bubble != null && bubble.gameObject.activeSelf && icon == _shownIcon;
        }

        // The open-ended bubble that was up when a quick flinch interrupted it, to put back afterwards.
        // Any other bubble going up (or the bubble being cleared) forgets it, so it never covers a newer reaction.
        private bool _hasStanding;
        private BubbleIcon _standing;

        /// <summary>
        /// A quick flinch: shows the bubble briefly, then puts back whatever open-ended bubble she was showing
        /// before (a "where's my hairbrush" ask, say), so a passing scare doesn't wipe out her actual request.
        /// </summary>
        public void DisplayQuickReaction(BubbleIcon icon, float seconds)
        {
            bool hadStanding = bubble != null && bubble.gameObject.activeSelf && bubbleCoroutine == null && _shownIcon != icon;
            BubbleIcon standing = _shownIcon;
            bool keepEarlier = _hasStanding && JustReacted(icon);
            DisplaySimpleBubbleForSeconds(icon, seconds);
            if (hadStanding) { _hasStanding = true; _standing = standing; }
            else if (!keepEarlier) _hasStanding = false;
        }

        public void DisplaySimpleBubbleTilInterrupted(BubbleIcon icon)
        {
            _hasStanding = false;
            if (JustReacted(icon))
            {
                // Same bubble, now open-ended: drop the timer that would have closed it.
                if (bubbleCoroutine != null) { StopCoroutine(bubbleCoroutine); bubbleCoroutine = null; }
                return;
            }
            if (bubbleCoroutine != null)
            {
                StopCoroutine(bubbleCoroutine);
                bubbleCoroutine = null;
            }
            ClearBubble();
            DisplayIcon(icon);
        }

        public void DisplaySimpleBubbleForSeconds(BubbleIcon icon, float seconds)
        {
            if (JustReacted(icon))
            {
                // Already reacting to this: no second voice clip, just hold the bubble for the new duration.
                // (If it was open-ended, leave it that way.)
                if (bubbleCoroutine != null)
                {
                    StopCoroutine(bubbleCoroutine);
                    bubbleCoroutine = StartCoroutine(DisplayBubbleForSecondsCoroutine(icon, seconds, false));
                }
                return;
            }
            if (bubbleCoroutine != null)
            {
                StopCoroutine(bubbleCoroutine);
                bubbleCoroutine = null;
            }
            ClearBubble();
            _hasStanding = false;

            Debug.Log(icon.ToString() + " ::: " + seconds.ToString());

            bubbleCoroutine = StartCoroutine(DisplayBubbleForSecondsCoroutine(icon, seconds));
        }

        private IEnumerator DisplayBubbleForSecondsCoroutine(BubbleIcon icon, float seconds, bool show = true)
        {
            if (show) DisplayIcon(icon);

            yield return new WaitForSeconds(seconds);

            if (bubbleCoroutine != null)
            {
                bool restore = _hasStanding;
                BubbleIcon standing = _standing;
                ClearBubble();
                bubbleCoroutine = null;
                // Only reached if nothing else used the bubble meanwhile (anything that does stops this timer
                // or forgets the standing bubble), so putting it back can't cover a newer reaction.
                if (restore && icons.Bubbles != null && icons.Bubbles.TryGetValue(standing, out var data))
                {
                    bubble.gameObject.SetActive(true);
                    bubble.mainIcon.sprite = data.icon;
                    _shownIcon = standing;
                    _shownAt = Time.unscaledTime;
                }
            }
        }
    }
}
