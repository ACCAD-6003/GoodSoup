using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class PauseScreen : MonoBehaviour
{
    [SerializeField] Slider volSlider;
	[SerializeField] Canvas pauseCanvas;
	[SerializeField] GameObject mainMenu, confirmReturnMenu;
	// Make sure GameLoader awake is called first in sort order
	private float _timeScale;
	public static bool Paused = false;
    private void Awake()
	{
		AudioListener.volume = Globals.Volume;
		volSlider.value = Globals.Volume;
	}
	public void Update()
	{
		// A teaching moment has its own pause; Escape there just closes it.
		if (TeachingMoment.Showing || TeachingMoment.ClosedFrame == Time.frameCount) return;
		if (Input.GetKeyDown(KeyCode.Escape)) {
			if (Paused) {
				Resume();
			}
			// Escape that just closed (or is about to close) a pop-up should not also open the pause menu.
			else if (!Assets.Scripts.Objects.Interactions.PopUp.IsAnyOpen
				&& Assets.Scripts.Objects.Interactions.PopUp.LastClosedFrame != Time.frameCount)
			{
				Pause();
			}
		}
	}
	private void OnDestroy()
	{
		// Don't touch the menu objects here: during scene teardown they may already be destroyed,
		// and an exception would leave Paused stuck on for the next scene.
		if (Paused) {
			Time.timeScale = _timeScale;
			AudioListener.pause = false;
			Paused = false;
		}
	}
	private void Pause() {
		pauseCanvas.gameObject.SetActive(true);
		_timeScale = Time.timeScale;
		Time.timeScale = 0f;
		Paused = true;
		// Freeze game audio too (voice lines, shower, frying...), but keep menu blips and the music going.
		foreach (var source in GetComponentsInChildren<AudioSource>(true)) source.ignoreListenerPause = true;
		var music = GameObject.Find("Music");
		if (music != null && music.TryGetComponent(out AudioSource musicSource)) musicSource.ignoreListenerPause = true;
		AudioListener.pause = true;
	}
	public void Resume() 
	{ 
		// If the stopwatch was clicked while paused, resume at the speed it now shows.
		Time.timeScale = _timeScale == 0f ? _timeScale : Stopwatch.CurrentSpeed(_timeScale);
		AudioListener.pause = false;
		mainMenu.SetActive(true);
		confirmReturnMenu.SetActive(false);
		pauseCanvas.gameObject.SetActive(false);
		Paused = false;
		// Persist volume changes right away instead of only on a clean quit.
		Globals.SaveGame();
	}
	public static void ReturnToMenu()
	{
		GameObject[] dontDestroyObjects = GameObject.FindGameObjectsWithTag("DontDestroyOnLoad");
		if (StoryDatastore.Instance != null)
		{
			StoryDatastore.Instance.DestroyStoryData();
		}
		foreach (GameObject obj in dontDestroyObjects)
		{
			Destroy(obj);
		}
		Paused = false;
		Time.timeScale = 1f;
		AudioListener.pause = false;
		Globals.SaveGame();
		SceneManager.LoadScene("Title Screen");
	}
	public void UpdateVolume() 
	{ 
		Globals.Volume = volSlider.value;
		AudioListener.volume = Globals.Volume;
	}
	public void QuitGame() {
		Application.Quit();
		// Will trigger save logic in GameSave
	}
}
