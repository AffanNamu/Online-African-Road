using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using ARO.Core;
using ARO.NetCore;
using UnityEngine;
using UnityEngine.Networking;

namespace ARO.Game
{
    /// <summary>
    /// The music in the car (docs/CAR_SCREEN.md): the game's own songs (StreamingAssets/Music/manifest.json, each with its licence) and songs the player picks from their own phone or computer. Only this player hears it. The page's audio
    /// element plays (Plugins/WebGL/ARO_Music.jslib), so a song is fetched only when it is played. It stops with the drive and goes on with it.
    /// </summary>
    public sealed class CarMusic : MonoBehaviour
    {
        [Serializable] sealed class Listing { public Entry[] songs; } [Serializable] sealed class Entry { public string file, title, artist, licence, source; public float seconds; }
        [Serializable] sealed class Picked { public bool kept; public PickedSong[] songs; } [Serializable] sealed class PickedSong { public string id, name, url; }
        public sealed class Song { public string Title, Artist, Url, Id; public bool Own; public float Seconds; }

        public readonly List<Song> Songs = new List<Song>(); public int Index { get; private set; } = -1; public bool Playing { get; private set; } public bool Has => Now != null; public int Version { get; private set; }
        public Song Now => Index >= 0 && Index < Songs.Count ? Songs[Index] : null; public string Title => Now != null ? Now.Title : ""; public string Artist => Now != null ? Now.Artist : "";
        /// <summary>False where the phone keeps the volume on its own buttons (iPhone).</summary>
        public bool VolumeWorks { get; private set; } = true; public string Trouble { get; private set; } = "";
        DrivingSession _drive; bool _held; int _settings = -1, _bad; float _next;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void ARO_MusicInit(string who); [DllImport("__Internal")] static extern void ARO_MusicPlay(string url); [DllImport("__Internal")] static extern void ARO_MusicResume(); [DllImport("__Internal")] static extern void ARO_MusicPause();
        [DllImport("__Internal")] static extern int ARO_MusicVolume(float v); [DllImport("__Internal")] static extern float ARO_MusicTime(); [DllImport("__Internal")] static extern float ARO_MusicLength(); [DllImport("__Internal")] static extern int ARO_MusicState(); [DllImport("__Internal")] static extern void ARO_MusicPick(float x, float y, float w, float h); [DllImport("__Internal")] static extern void ARO_MusicForget(string id, string url);
#else
        static void ARO_MusicInit(string who) { } static void ARO_MusicPlay(string url) { } static void ARO_MusicResume() { } static void ARO_MusicPause() { } static int ARO_MusicVolume(float v) => 1; static float ARO_MusicTime() => 0f; static float ARO_MusicLength() => 0f; static int ARO_MusicState() => 1; static void ARO_MusicPick(float x, float y, float w, float h) { } static void ARO_MusicForget(string id, string url) { }
#endif

        public static CarMusic Create(DrivingSession drive) { var m = new GameObject("CarMusic").AddComponent<CarMusic>(); m._drive = drive; ARO_MusicInit(m.gameObject.name); m.StartCoroutine(m.Load()); return m; }

        IEnumerator Load()
        {
            string at = Application.streamingAssetsPath + "/Music/"; using (var q = UnityWebRequest.Get(at + "manifest.json"))
            {
                yield return q.SendWebRequest(); if (q.result != UnityWebRequest.Result.Success) { Debug.Log("[Music] no songs of the game's own in this build"); yield break; }
                Listing l = null; try { l = JsonUtility.FromJson<Listing>(q.downloadHandler.text); } catch (ArgumentException e) { Debug.LogWarning("[Music] unreadable list: " + e.Message); }
                if (l == null || l.songs == null) yield break; int i = 0; foreach (var e in l.songs) if (e != null && SongNames.SafeFile(e.file)) Songs.Insert(i++, new Song { Title = e.title, Artist = e.artist, Url = at + e.file, Seconds = e.seconds }); if (Index >= 0) Index += i; Version++; Debug.Log($"[Music] {i} songs in the car");
            }
        }

        public void Toggle() { if (Songs.Count == 0) return; if (Now == null) { Play(0); return; } if (Playing) { Playing = false; ARO_MusicPause(); } else { Playing = true; ARO_MusicResume(); } Version++; }
        public void Play(int i)
        {
            if (Songs.Count == 0) return; Index = (i % Songs.Count + Songs.Count) % Songs.Count; Playing = true; _held = false; Trouble = ""; Loud(); ARO_MusicPlay(Now.Url); Version++; Debug.Log($"[Music] plays {(Now.Own ? "a song of the player's own" : Now.Title)} ({Index + 1} of {Songs.Count})");
        }
        public void Next() => Play(Index + 1);
        public void Back() { if (Seconds > 4f || Songs.Count < 2) Play(Mathf.Max(0, Index)); else Play(Index - 1); }
        public float Seconds => ARO_MusicTime(); public float Length { get { float l = ARO_MusicLength(); return l > 1f ? l : Now != null ? Now.Seconds : 0f; } }

        /// <summary>Lays the device's own file chooser over a button of the game: fractions of the screen from the top left. Width 0 takes it away.</summary>
        public void Chooser(Rect r) => ARO_MusicPick(r.x, r.y, r.width, r.height);

        /// <summary>Called by the page with the files the player has chosen, or, at the start, with those this device has kept from last time.</summary>
        public void OnOwnSongs(string json)
        {
            Picked p = null; try { p = JsonUtility.FromJson<Picked>(json); } catch (ArgumentException) { } if (p == null || p.songs == null || p.songs.Length == 0) { if (p != null && p.kept) return; Trouble = "Those files are not songs"; Version++; return; }
            int first = Songs.Count; foreach (var s in p.songs) if (s != null && s.url != null && s.url.StartsWith("blob:", StringComparison.Ordinal)) { SongNames.Split(s.name, out var title, out var artist); Songs.Add(new Song { Title = title, Artist = artist.Length > 0 ? artist : "Your own song", Url = s.url, Id = s.id ?? "", Own = true }); }
            Debug.Log($"[Music] the player added {Songs.Count - first} songs of their own{(p.kept ? " from last time" : "")}"); Version++; if (Songs.Count > first && !p.kept) Play(first);
        }

        /// <summary>Takes one of the player's own songs out of the list and off this device's shelf. The file itself stays where the player has it.</summary>
        public void Forget(int i)
        {
            if (i < 0 || i >= Songs.Count || !Songs[i].Own) return; var s = Songs[i]; bool on = i == Index; if (on) { Playing = false; ARO_MusicPause(); } Songs.RemoveAt(i); if (on) Index = -1; else if (i < Index) Index--; ARO_MusicForget(s.Id, s.Url); Version++; Debug.Log("[Music] a song of the player's own was taken out");
        }

        void Loud() => VolumeWorks = ARO_MusicVolume(Mathf.Clamp01(RuntimeSettings.MusicVolume * AudioListener.volume)) == 1;

        void Update()
        {
            if (_settings != RuntimeSettings.Version) { _settings = RuntimeSettings.Version; Loud(); }
            bool away = _drive != null && !_drive.Active; if (away != _held && Playing) { _held = away; if (away) ARO_MusicPause(); else ARO_MusicResume(); }
            if (!Playing || _held || Time.unscaledTime < _next) return; _next = Time.unscaledTime + 0.3f; int s = ARO_MusicState();
            if (s == 1) { if (Seconds > 1f) _bad = 0; } else if (s == 2) Next(); else if (s == 3) { Debug.LogWarning("[Music] this song cannot be played: " + (Now.Own ? "the player's own" : Now.Title)); Trouble = Now.Title + " cannot be played here"; string t = Trouble; if (++_bad < Songs.Count && _bad < 4) { Next(); Trouble = t; } else { Playing = false; ARO_MusicPause(); Version++; } }
        }
    }
}
