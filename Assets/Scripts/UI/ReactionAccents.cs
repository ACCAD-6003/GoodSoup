using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Small icons shown in the corner of Amber's reaction bubble to say what caused it (a shirt, the curtains, a
/// ringing clock...). Sprites live in Resources/Textures/BubbleIcons/Accents, named by key.
/// </summary>
public static class ReactionAccents
{
    public const string Folder = "Textures/BubbleIcons/Accents/";
    static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

    // Object-name keywords to accents, checked in order (first match wins), up through the object's parents.
    static readonly (string word, string key)[] ByName =
    {
        ("heating", "stove"), ("stove", "stove"), ("alarm", "clock"), ("clock", "clock"), ("hanger", "shirt"), ("shirt", "shirt"), ("curtain", "curtains"),
        ("book", "book"), ("mirror", "mirror"), ("cabinet", "cabinet"), ("laundry", "laundry"), ("hamper", "laundry"),
        ("clothes", "laundry"), ("fan", "fan"), ("plate", "plate"), ("dish", "plate"), ("chair", "chair"),
        ("magnet", "magnet"), ("recipe", "recipe"), ("brush", "brush"), ("comb", "brush"), ("key", "key"),
    };

    /// <summary>
    /// The accent for whatever set her off: the interaction's own accent key if it has one, else a guess from the
    /// object's name (and its parents'), else the generic "saw something" eye.
    /// </summary>
    public static Sprite For(Object what)
    {
        Transform t = what is Component c ? c.transform : what is GameObject g ? g.transform : null;
        if (t != null)
        {
            foreach (var i in t.GetComponents<Interaction>())
                if (!string.IsNullOrEmpty(i.AccentKey)) return Get(i.AccentKey);
            for (var p = t; p != null; p = p.parent)
            {
                string n = p.name.ToLowerInvariant();
                foreach (var (word, key) in ByName) if (n.Contains(word)) return Get(key);
            }
        }
        return Get("eye");
    }

    /// <summary>The accent sprite for a key, or null (no accent) if there isn't one.</summary>
    public static Sprite Get(string key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        if (Cache.TryGetValue(key, out var s)) return s;
        s = Resources.Load<Sprite>(Folder + key);
        Cache[key] = s;
        return s;
    }
}
