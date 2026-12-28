using System;
using System.Collections;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;

public class Run2Custom : MonoBehaviour
{
	const int FaceSize = 256, CapeSize = 512;
	const long MostBytes = 12 * 1024 * 1024;

	public static Rect Shown = new Rect(0f, .08f, .46f, .84f);

	static Run2Custom me;
	static Texture2D cape, face;
	static Sprite faceSprite;
	static bool loaded, busy;

	public static int Version { get; private set; }

	static string Folder { get { return Path.Combine(Application.persistentDataPath, "run2 pictures"); } }
	static string CapeFile { get { return Path.Combine(Folder, "cape.png"); } }
	static string FaceFile { get { return Path.Combine(Folder, "face.png"); } }

	void Awake() { me = this; }

	public static Texture2D CapePicture { get { Load(); return cape; } }
	public static Texture2D FacePicture { get { Load(); return face; } }

	public static Texture2D Cape { get { return Run2Look.OwnCape ? CapePicture : null; } }

	public static Sprite Face
	{
		get
		{
			if (!Run2Look.OwnFace || FacePicture == null) return null;
			if (faceSprite == null) faceSprite = ToSprite(face);
			return faceSprite;
		}
	}

	public static Sprite ToSprite(Texture2D t) { return Sprite.Create(t, new Rect(0f, 0f, t.width, t.height), Mid, 100f, 0, SpriteMeshType.FullRect); }

	static readonly Vector2 Mid = new Vector2(.5f, .5f);

	public static Sprite FaceOf(string nick, int avatar, bool you)
	{
		if (you) return Face != null ? Face : Run2Level.Face(avatar);
		var p = Run2Look.HideCustom ? null : Run2Online.Named(nick);
		return p != null && p.ownFace != null ? p.ownFace : Run2Level.Face(avatar);
	}

	public static void Stamp(UnityEngine.UI.Text nick)
	{
		if (Face == null || nick == null) return;
		var left = new Vector2(0f, .5f);
		var b = Run2Menu.Box("own face", nick.transform, left, left, new Vector2(Mathf.Min(nick.preferredWidth, nick.rectTransform.rect.width) + 14f, 0f), new Vector2(44f, 44f), left, Color.white);
		var i = b.GetComponent<UnityEngine.UI.Image>();
		i.sprite = Face;
		i.raycastTarget = false;
		b.gameObject.AddComponent<UnityEngine.UI.LayoutElement>().ignoreLayout = true;
	}

	static void Load()
	{
		if (loaded) return;
		loaded = true;
		cape = Read(CapeFile);
		face = Read(FaceFile);
	}

	static Texture2D Read(string file)
	{
		try { return File.Exists(file) ? Decode(File.ReadAllBytes(file), CapeSize) : null; }
		catch (Exception e) { Debug.LogWarning("[RUN2] own picture not read: " + e.Message); return null; }
	}

	public static void Remove(bool isCape)
	{
		Load();
		try { File.Delete(isCape ? CapeFile : FaceFile); } catch (Exception) { }
		if (isCape) cape = null; else { face = null; faceSprite = null; }
		Version++;
	}

	public static byte[] ToSend(bool isCape)
	{
		var t = isCape ? Cape : Run2Look.OwnFace ? FacePicture : null;
		if (t == null) return null;
		var small = Fit(t, isCape ? 256 : 128, isCape ? 256 : 128, new Rect(0f, 0f, 1f, 1f));
		var b = small.EncodeToJPG(80);
		Destroy(small);
		return b;
	}

	public static void Choose(bool isCape, Action done)
	{
		if (me != null && !busy) me.StartCoroutine(me.Ask(isCape, done));
	}

	IEnumerator Ask(bool isCape, Action done)
	{
		busy = true;
		string file = null;
		bool ready = false;
		IntPtr window = GetActiveWindow();
		var t = new Thread(() => { try { file = Dialog(window); } catch (Exception) { } ready = true; }) { IsBackground = true };
		t.SetApartmentState(ApartmentState.STA);
		t.Start();
		while (!ready) yield return null;
		busy = false;
		if (string.IsNullOrEmpty(file)) yield break;
		string wrong = Take(file, isCape);
		Run2Settings.Say(wrong ?? (isCape ? "Cape changed" : "Picture changed"));
		if (wrong == null && done != null) done();
	}

	public static string Take(string file, bool isCape)
	{
		Load();
		try
		{
			if (new FileInfo(file).Length > MostBytes) return "That picture is too big (12 MB at most)";
			var big = Decode(File.ReadAllBytes(file), 8192);
			if (big == null) return "Only PNG and JPG pictures work";
			Texture2D made;
			if (isCape)
			{
				made = new Texture2D(CapeSize, CapeSize, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Clamp };
				int x = (int)(Shown.x * CapeSize), y = (int)(Shown.y * CapeSize), w = (int)(Shown.width * CapeSize), h = (int)(Shown.height * CapeSize);
				var part = Fit(big, w, h, Middle(big.width / (float)big.height, w / (float)h));
				var colours = part.GetPixels32();
				var all = new Color32[CapeSize * CapeSize];
				for (int j = 0; j < CapeSize; j++)
					for (int i = 0; i < CapeSize; i++)
						all[j * CapeSize + i] = colours[Mathf.Clamp(j - y, 0, h - 1) * w + Mathf.Clamp(i - x, 0, w - 1)];
				made.SetPixels32(all);
				made.Apply(true);
				Destroy(part);
			}
			else made = Fit(big, FaceSize, FaceSize, Middle(big.width / (float)big.height, 1f));
			Destroy(big);
			Directory.CreateDirectory(Folder);
			File.WriteAllBytes(isCape ? CapeFile : FaceFile, made.EncodeToPNG());
			if (isCape) { cape = made; Run2Look.OwnCape = true; }
			else { face = made; faceSprite = null; Run2Look.OwnFace = true; }
			Run2Look.Save();
			Version++;
			return null;
		}
		catch (Exception e)
		{
			Debug.LogWarning("[RUN2] picture not used: " + e.Message);
			return "That picture could not be opened";
		}
	}

	static Rect Middle(float has, float wants)
	{
		float w = Mathf.Min(1f, wants / has), h = Mathf.Min(1f, has / wants);
		return new Rect((1f - w) / 2f, (1f - h) / 2f, w, h);
	}

	static Texture2D Fit(Texture2D from, int w, int h, Rect part)
	{
		var was = RenderTexture.active;
		Texture at = from;
		RenderTexture held = null;
		int nw = Mathf.RoundToInt(from.width * part.width), nh = Mathf.RoundToInt(from.height * part.height);
		var crop = part;
		do
		{
			nw = Mathf.Max(w, nw / 2);
			nh = Mathf.Max(h, nh / 2);
			var next = RenderTexture.GetTemporary(nw, nh, 0, RenderTextureFormat.ARGB32);
			next.filterMode = FilterMode.Bilinear;
			Graphics.Blit(at, next, new Vector2(crop.width, crop.height), new Vector2(crop.x, crop.y));
			if (held != null) RenderTexture.ReleaseTemporary(held);
			held = next;
			at = next;
			crop = new Rect(0f, 0f, 1f, 1f);
		}
		while (nw > w || nh > h);
		RenderTexture.active = held;
		var made = new Texture2D(w, h, TextureFormat.RGB24, true) { wrapMode = TextureWrapMode.Clamp };
		made.ReadPixels(new Rect(0f, 0f, w, h), 0, 0);
		made.Apply(true);
		RenderTexture.active = was;
		RenderTexture.ReleaseTemporary(held);
		return made;
	}

	public static Texture2D Decode(byte[] b, int most)
	{
		int w, h;
		if (!Size(b, out w, out h) || w < 1 || h < 1 || w > most || h > most || (long)w * h > 40000000L) return null;
		var t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
		if (t.LoadImage(b) && t.width <= most && t.height <= most) return t;
		Destroy(t);
		return null;
	}

	static bool Size(byte[] b, out int w, out int h)
	{
		w = h = 0;
		if (b == null || b.Length < 32) return false;
		if (b[0] == 0x89 && b[1] == 'P' && b[2] == 'N' && b[3] == 'G')
		{
			w = b[16] << 24 | b[17] << 16 | b[18] << 8 | b[19];
			h = b[20] << 24 | b[21] << 16 | b[22] << 8 | b[23];
			return true;
		}
		if (b[0] != 0xFF || b[1] != 0xD8) return false;
		int i = 2;
		while (i + 9 < b.Length)
		{
			if (b[i] != 0xFF) return false;
			int m = b[i + 1];
			if (m == 0xFF) { i++; continue; }
			if (m >= 0xC0 && m <= 0xCF && m != 0xC4 && m != 0xC8 && m != 0xCC)
			{
				h = b[i + 5] << 8 | b[i + 6];
				w = b[i + 7] << 8 | b[i + 8];
				return true;
			}
			i += 2 + (b[i + 2] << 8 | b[i + 3]);
		}
		return false;
	}

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	class OpenName
	{
		public int size = Marshal.SizeOf(typeof(OpenName));
		public IntPtr owner, instance;
		public string filter;
		public IntPtr customFilter;
		public int customMost, filterIndex;
		public IntPtr file;
		public int fileMost;
		public IntPtr title1;
		public int titleMost;
		public string folder, title;
		public int flags;
		public short offset, extension;
		public string defaultExtension;
		public IntPtr data, hook;
		public string template;
		public IntPtr reserved;
		public int reserved2, flags2;
	}

	[DllImport("comdlg32.dll", CharSet = CharSet.Unicode)]
	static extern bool GetOpenFileNameW([In, Out] OpenName o);

	[DllImport("user32.dll")]
	static extern IntPtr GetActiveWindow();

	static string Dialog(IntPtr owner)
	{
		const int Most = 2048;
		var room = Marshal.AllocHGlobal(Most * 2);
		try
		{
			Marshal.WriteInt16(room, 0);
			var o = new OpenName { owner = owner, filter = "Pictures\0*.png;*.jpg;*.jpeg\0\0", file = room, fileMost = Most, title = "Choose a picture",
				flags = 0x80000 | 0x1000 | 0x800 | 0x8 };
			return GetOpenFileNameW(o) ? Marshal.PtrToStringUni(room) : null;
		}
		finally { Marshal.FreeHGlobal(room); }
	}
}
