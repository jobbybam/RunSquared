using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Networking;

// Your own music files, added to the end of the radio playlist.
public class Run2Songs : MonoBehaviour
{
	static readonly Dictionary<string, Sound> songs = new Dictionary<string, Sound>(); // by file
	static Run2Songs me;
	bool busy;

	public static string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic), "RunSquared");

	public static string[] Names { get { return songs.Values.Select(s => s.soundName).OrderBy(n => n).ToArray(); } }

	public static string Playing
	{
		get
		{
			var r = RadioSystem.i;
			return r == null || r.activeSource == null || !r.activeSource.isPlaying || r.activeMusicID >= r.listSounds.Length ? "" : r.listSounds[r.activeMusicID].soundName;
		}
	}

	void Awake()
	{
		me = this;
		songs.Clear();
		Scan(null);
	}

	public static void OpenFolder()
	{
		Directory.CreateDirectory(Folder);
		Application.OpenURL(new Uri(Folder).AbsoluteUri);
	}

	public static void Scan(Action done) { if (me != null && !me.busy) me.StartCoroutine(me.Load(done)); }

	IEnumerator Load(Action done)
	{
		busy = true;
		var files = new string[0];
		try { if (Directory.Exists(Folder)) files = Directory.GetFiles(Folder); }
		catch (Exception e) { Debug.LogWarning("[RUN2] music folder: " + e.Message); }
		int added = 0;
		foreach (var f in files.OrderBy(f => f))
		{
			string end = Path.GetExtension(f).ToLowerInvariant();
			if (songs.ContainsKey(f) || end != ".mp3" && end != ".ogg" && end != ".wav") continue;
			var type = end == ".mp3" ? AudioType.MPEG : end == ".ogg" ? AudioType.OGGVORBIS : AudioType.WAV;
			using (var ask = UnityWebRequestMultimedia.GetAudioClip(new Uri(f).AbsoluteUri, type))
			{
				((DownloadHandlerAudioClip)ask.downloadHandler).compressed = type != AudioType.WAV; // stays small in memory
				yield return ask.SendWebRequest();
				AudioClip clip = null;
				if (ask.result == UnityWebRequest.Result.Success) try { clip = DownloadHandlerAudioClip.GetContent(ask); } catch (Exception e) { Debug.LogWarning("[RUN2] " + e.Message); }
				if (clip == null || clip.length <= 0f) { Run2Settings.Say("Could not read " + Path.GetFileName(f)); continue; }
				string name = Path.GetFileNameWithoutExtension(f);
				while (songs.Values.Any(s => s.soundName == name) || RadioSystem.i != null && RadioSystem.i.listSounds.Any(s => s.soundName == name)) name += " (yours)";
				clip.name = name;
				songs[f] = new Sound { soundName = name, soundClip = clip, soundVolume = 1f, soundPitch = 1f };
				added++;
			}
		}
		busy = false;
		Join();
		if (done == null) yield break;
		Run2Settings.Say(added == 0 ? "No new songs" : added == 1 ? "1 song added" : added + " songs added");
		done();
	}

	// puts them in the radio; also called when a new scene brings the radio up
	public static void Join()
	{
		var r = RadioSystem.i;
		if (r == null || r.listSounds == null) return;
		var more = songs.Values.Where(s => !r.listSounds.Contains(s)).OrderBy(s => s.soundName).ToArray();
		if (more.Length == 0) return;
		r.listSounds = r.listSounds.Concat(more).ToArray();
		foreach (var c in FindObjectsOfType<RadioCanvas>(true)) c.Run2Refresh();
	}

	public static void Play(string name)
	{
		var r = RadioSystem.i;
		int at = r == null ? -1 : Array.FindIndex(r.listSounds, s => s.soundName == name);
		if (at < 0) return;
		var prefs = Resources.FindObjectsOfTypeAll<runpro.SO.PrefsSO>().FirstOrDefault();
		if (prefs != null) prefs.isMusicActive = true;
		r.pauseManual = r.loopMusic = false;
		r.activeMusicID = at;
		r.Play(name);
	}
}
