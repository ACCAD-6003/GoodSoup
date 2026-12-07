using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class Stopwatch : MonoBehaviour
{
    public static List<float> TimeIntervals = new List<float>() { 1f, 1.5f, 2f };
	[SerializeField] private List<Sprite> _stopwatchSprites;
	[SerializeField] private Sprite _stopwatchNotUnlocked;
	[SerializeField] private Image _stopwatchImage;
	/// <summary>The speed the game should run at when nothing is freezing it.</summary>
	public static float CurrentSpeed(float fallback)
	{
		if (StoryDatastore.Instance == null || FindObjectOfType<Stopwatch>() == null) return fallback;
		return TimeIntervals[StoryDatastore.Instance.GameTimeSpeedIndex];
	}
	public void ChangeSpeed()
	{
		if (!Globals.StopwatchUnlocked) return;
		StoryDatastore.Instance.GameTimeSpeedIndex = (StoryDatastore.Instance.GameTimeSpeedIndex + 1) % TimeIntervals.Count;
		RefreshStopwatch();
	}
	private void Awake()
	{
		RefreshStopwatch();
		SceneManager.sceneLoaded += OnSceneLoaded;
	}

	private void OnDestroy()
	{
		SceneManager.sceneLoaded -= OnSceneLoaded;
	}

	private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
	{
		RefreshStopwatch();
	}
	public void RefreshStopwatch() {
		if (StoryDatastore.Instance == null) return;
		var timeScale = TimeIntervals[StoryDatastore.Instance.GameTimeSpeedIndex];

		if (Globals.StopwatchUnlocked)
		{
			_stopwatchImage.sprite = _stopwatchSprites[StoryDatastore.Instance.GameTimeSpeedIndex];
		}
		else 
		{ 
			_stopwatchImage.sprite = _stopwatchNotUnlocked;
		}
		// A pop-up, the laptop or the pause menu has frozen time; they restore the speed when they close.
		if (!PauseScreen.Paused && Time.timeScale != 0f) Time.timeScale = timeScale;
	}
}
