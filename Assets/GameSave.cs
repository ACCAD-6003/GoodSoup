using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class GameSave : MonoBehaviour
{
	void OnApplicationQuit()
	{
		Globals.SaveGame();
		// Steam may never have connected (not running, or its library failed to load on this platform).
		try { Steamworks.SteamClient.Shutdown(); }
		catch { }
	}
}
