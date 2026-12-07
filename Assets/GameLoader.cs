using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class GameLoader : MonoBehaviour
{
    // This prefab sits in both the splash and title scenes; only connect to Steam once.
    private static bool _steamInitialised = false;
    void Awake()
    {
        if (Globals.FirstTitleScreen) {
			Globals.LoadGame();
		}
        try {
           if (!_steamInitialised)
            {
                Steamworks.SteamClient.Init(2965780);
                _steamInitialised = true;
                Debug.Log("Steam name is" + Steamworks.SteamClient.Name);
            }
        }  
        catch {
            Debug.Log("Failed to connect to steam");
        }
    }
}
