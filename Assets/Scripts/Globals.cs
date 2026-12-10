using System.Collections.Generic;
using System;
using System.IO;
using UnityEngine;
using Newtonsoft.Json;

public class Globals {
    public const float HEAT_THRESHOLD = 150;
    public const float PREFERABLE_HEAT = 100;
    public const float SECONDS_BETWEEN_EMAIL_REPLIES = 10f;
    public const float SECONDS_AMBER_NEEDS_TO_SHOWER_IN_WARM_WATER = 6.5f;
    // Upper bound on a warm shower when the player never turns it off themselves.
    public const float MAX_SECONDS_AMBER_SHOWERS_IN_WARM_WATER = 25f;
    public const float FLUSH_SHOWER_TEMP_IMPACT = -30f;
    public const float AMBER_GETS_COLD_TEMP = 70f;
    public const float TEMP_INCREASE_MODIFIER = 8 * 3f;
    public const float TEMP_DECREASE_MODIFIER = 2f;
    public const float AMBER_PREFERABLE_SHOWER_TEMP = 100f;

    public static Dictionary<Ending, int> UnlockedEndings = new();
    public static List<Ending> EndingHintChecked = new();
    // One-time tips already shown (see TeachingMoment), so each only appears on the first run.
    public static List<string> TipsSeen = new();
	public static bool StopwatchUnlocked = false;
	public static float Volume = 0.5f;

    public static Ending LastEnding;
    public static bool FirstTitleScreen = true;
    // Set when an ending was just earned, so the title opens on the endings book.
    public static bool ShowBookOnTitle = false;

	private static string SaveFilePath => Path.Combine(Application.persistentDataPath, "gamedata.json");
	public static void SaveGame()
	{
		GameData data = new GameData
		{
			UnlockedEndings = Globals.UnlockedEndings,
			EndingHintChecked = Globals.EndingHintChecked,
			TipsSeen = Globals.TipsSeen,
			StopwatchUnlocked = Globals.StopwatchUnlocked,
			Volume = Globals.Volume
		};

		try
		{
			string json = JsonConvert.SerializeObject(data);
			// Write to a temp file first so a crash mid-write can't truncate the real save.
			string tmp = SaveFilePath + ".tmp";
			File.WriteAllText(tmp, json);
			if (File.Exists(SaveFilePath))
			{
				File.Replace(tmp, SaveFilePath, SaveFilePath + ".bak");
			}
			else
			{
				File.Move(tmp, SaveFilePath);
			}
		}
		catch (Exception e)
		{
			Debug.LogError($"Failed to save game data: {e}");
		}
	}

	private static bool _loaded = false;

	// Load before the first scene so the splash screen already has the saved volume etc.
	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	private static void LoadOnStartup()
	{
		_loaded = false;
		LoadGame();
		// The project ships with vsync off and no frame cap, so menus ran at thousands of FPS.
		if (QualitySettings.vSyncCount == 0)
		{
			QualitySettings.vSyncCount = 1;
		}
		Application.targetFrameRate = 240; // only matters if a driver forces vsync off
	}

	public static void LoadGame()
	{
		// Only read the file once per launch; re-reading would throw away unsaved changes.
		if (_loaded) return;
		_loaded = true;
		if (File.Exists(SaveFilePath))
		{
			Debug.Log($"Loading file from persistent data path {Application.persistentDataPath}");
			try
			{
				string json = File.ReadAllText(SaveFilePath);
				GameData data = JsonConvert.DeserializeObject<GameData>(json);
				if (data == null) return;

				// Older / partial save files may be missing fields.
				Globals.UnlockedEndings = data.UnlockedEndings ?? new();
				Globals.EndingHintChecked = data.EndingHintChecked ?? new();
				Globals.TipsSeen = data.TipsSeen ?? new();
				Globals.StopwatchUnlocked = data.StopwatchUnlocked;
				Globals.Volume = data.Volume;
			}
			catch (Exception e)
			{
				Debug.LogError($"Failed to load game data, starting fresh: {e}");
				// Keep the unreadable file around instead of letting the next save overwrite it.
				try { File.Copy(SaveFilePath, SaveFilePath + ".corrupt", true); } catch { }
			}
		}
		else
		{
			Debug.Log("No save file found.");
		}
	}

	[Serializable]
	public class GameData
	{
		public Dictionary<Ending, int> UnlockedEndings;
		public List<Ending> EndingHintChecked;
		public List<string> TipsSeen;
		public bool StopwatchUnlocked;
		public float Volume = 0.5f;
	}

}