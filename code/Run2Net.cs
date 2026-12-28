using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

public class Run2Net
{
	public const byte Joined = 0, Left = 1, Sure = 2, Loose = 3;

	public struct News
	{
		public byte What, Kind;
		public int From;
		public byte[] Data;
		public string Words;
	}

	class Far
	{
		public int Id;
		public string Who = "";
		public byte[] Token;
		public List<IPEndPoint> Tries = new List<IPEndPoint>();
		public IPEndPoint At;
		public bool In;
		public long Born, Heard, NextPunch, NextPing;
		public int Ping = -1;

		public readonly Queue<byte[]> Waiting = new Queue<byte[]>();
		public readonly Dictionary<uint, Sent> Flying = new Dictionary<uint, Sent>();
		public long Queued;
		public uint Next, Want;
		public readonly Dictionary<uint, byte[]> Early = new Dictionary<uint, byte[]>();
		public readonly List<byte> Part = new List<byte>();
		public ushort LooseOut, LooseIn;
		public bool LooseAny;
	}

	class Sent { public byte[] Packet; public long Again; public int Times; }

	const int Piece = 1000, Window = 32, MostMessage = 200000;
	const byte Knock = 0, KnockBack = 1, PingOut = 2, PingBack = 3, LooseData = 4, SureData = 5, Got = 6, Bye = 7;

	public static string[] Stuns = { "stun.cloudflare.com:3478", "stun.l.google.com:19302" };
	public static Func<byte[], int> Trouble;

	public bool IsHost { get; private set; }
	public string Code { get; private set; }
	public int MyId { get; private set; }
	public volatile string State = "";
	public volatile bool Open;
	public volatile bool Ended;
	public volatile string Why = "";

	readonly object gate = new object();
	readonly Dictionary<string, Far> byToken = new Dictionary<string, Far>();
	readonly Dictionary<int, Far> people = new Dictionary<int, Far>();
	readonly HashSet<string> kicked = new HashSet<string>();
	readonly Queue<News> news = new Queue<News>();
	readonly List<Socket> socks = new List<Socket>();
	readonly Dictionary<string, IPEndPoint> outside = new Dictionary<string, IPEndPoint>();
	readonly byte[] stunId = Random(12);
	readonly System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
	readonly string meet, password, me, version;
	readonly int most;
	string key = "";
	int nextId = 2;
	Door door;
	volatile bool closing;

	long Now { get { return watch.ElapsedMilliseconds; } }

	public static Run2Net Host(string meet, string password, string me, string version, int most) { return new Run2Net(meet, null, password, me, version, most); }

	public static Run2Net Join(string meet, string code, string password, string me, string version) { return new Run2Net(meet, code, password, me, version, 2); }

	Run2Net(string meet, string code, string password, string me, string version, int most)
	{
		this.meet = meet;
		this.password = password ?? "";
		this.me = me;
		this.version = version;
		this.most = most;
		IsHost = code == null;
		Code = code ?? "";
		MyId = IsHost ? 1 : 0;
		State = IsHost ? "Opening a room..." : "Looking for the room...";
		new Thread(Start) { IsBackground = true, Name = "Run2 room" }.Start();
	}

	public bool Take(out News n)
	{
		lock (news) { n = news.Count > 0 ? news.Dequeue() : default(News); return n.Data != null || n.Words != null; }
	}

	public int PingOf(int id) { lock (gate) { Far f; return people.TryGetValue(id, out f) ? f.Ping : -1; } }

	public int[] People { get { lock (gate) return people.Values.Where(f => f.In).Select(f => f.Id).ToArray(); } }

	public void SendSure(int to, byte kind, byte[] data, int except = 0)
	{
		lock (gate)
		{
			foreach (var f in people.Values.ToArray())
			{
				if (!f.In || to != 0 && f.Id != to || f.Id == except) continue;
				int at = 0, all = data.Length + 1;
				do
				{
					int n = Math.Min(Piece, all - at);
					var p = new byte[1 + n];
					p[0] = (byte)(at + n >= all ? 1 : 0);
					for (int i = 0; i < n; i++) p[1 + i] = at + i == 0 ? kind : data[at + i - 1];
					f.Waiting.Enqueue(p);
					f.Queued += n;
					at += n;
				}
				while (at < all);
				if (f.Queued > 6000000) Drop(f, "The connection was too slow", true);
				else Pump(f);
			}
		}
	}

	public void SendLoose(int to, byte kind, byte[] data, int except = 0)
	{
		lock (gate)
			foreach (var f in people.Values)
			{
				if (!f.In || to != 0 && f.Id != to || f.Id == except) continue;
				var p = new byte[3 + data.Length];
				p[0] = (byte)(++f.LooseOut >> 8);
				p[1] = (byte)f.LooseOut;
				p[2] = kind;
				Buffer.BlockCopy(data, 0, p, 3, data.Length);
				Put(f, f.At, LooseData, p);
			}
	}

	public void Kick(int id)
	{
		lock (gate)
		{
			Far f;
			if (!IsHost || !people.TryGetValue(id, out f)) return;
			kicked.Add(f.Who);
			Drop(f, "The host removed you from the room", true);
		}
	}

	public void Close(string why = null)
	{
		lock (gate)
		{
			if (closing) return;
			foreach (var f in people.Values.ToArray()) if (f.At != null) for (int i = 0; i < 3; i++) Put(f, f.At, Bye, Encoding.UTF8.GetBytes(IsHost ? "The host closed the room" : ""));
			closing = true;
			End(why ?? "");
		}
	}

	void Start()
	{
		try
		{
			Listen(AddressFamily.InterNetwork);
			Listen(AddressFamily.InterNetworkV6);
			if (socks.Count == 0) { End("This PC has no network"); return; }
			new Thread(Beat) { IsBackground = true, Name = "Run2 room beat" }.Start();
			AskOutside();
			long until = Now + 2500;
			while (!closing && Now < until && !KnowOutside()) Thread.Sleep(20);
			if (closing) return;
			door = new Door(this);
			door.Run();
		}
		catch (Exception e) { End("The room stopped: " + e.Message); }
	}

	void Listen(AddressFamily kind)
	{
		Socket s = null;
		try
		{
			s = new Socket(kind, SocketType.Dgram, ProtocolType.Udp);
			if (kind == AddressFamily.InterNetworkV6) try { s.SetSocketOption(SocketOptionLevel.IPv6, SocketOptionName.IPv6Only, true); } catch (Exception) { }
			try { s.IOControl(unchecked((int)0x9800000C), new byte[4], null); } catch (Exception) { }
			s.ReceiveBufferSize = s.SendBufferSize = 1 << 19;
			s.Bind(new IPEndPoint(kind == AddressFamily.InterNetwork ? IPAddress.Any : IPAddress.IPv6Any, 0));
		}
		catch (Exception) { if (s != null) s.Close(); return; }
		socks.Add(s);
		new Thread(() => Hear(s)) { IsBackground = true, Name = "Run2 room ears" }.Start();
	}

	void End(string why)
	{
		if (Ended) return;
		Why = why;
		State = why;
		Open = false;
		Ended = true;
		closing = true;
		if (door != null) door.Shut();
		foreach (var s in socks.ToArray()) try { s.Close(); } catch (Exception) { }
	}

	void AskOutside()
	{
		foreach (var name in Stuns)
		{
			string n = name;
			ThreadPool.QueueUserWorkItem(_ =>
			{
				try
				{
					int cut = n.LastIndexOf(':');
					var all = Dns.GetHostAddresses(n.Substring(0, cut));
					var ask = new byte[20];
					ask[1] = 1;
					ask[4] = 0x21; ask[5] = 0x12; ask[6] = 0xA4; ask[7] = 0x42;
					Buffer.BlockCopy(stunId, 0, ask, 8, 12);
					foreach (var s in socks.ToArray())
					{
						var to = all.FirstOrDefault(a => a.AddressFamily == s.AddressFamily);
						if (to != null) try { s.SendTo(ask, new IPEndPoint(to, int.Parse(n.Substring(cut + 1)))); } catch (Exception) { }
					}
				}
				catch (Exception) { }
			});
		}
	}

	bool Outside(byte[] b, int len, IPEndPoint from)
	{
		if (len < 20 || b[0] != 1 || b[1] != 1 || b[4] != 0x21 || b[5] != 0x12 || b[6] != 0xA4 || b[7] != 0x42) return false;
		for (int i = 0; i < 12; i++) if (b[8 + i] != stunId[i]) return false;
		for (int i = 20; i + 4 <= len;)
		{
			int what = b[i] << 8 | b[i + 1], n = b[i + 2] << 8 | b[i + 3];
			int size = n >= 4 && b[i + 5] == 2 ? 16 : 4;
			if (what == 0x20 && i + 8 + size <= len && n >= 4 + size)
			{
				int port = (b[i + 6] << 8 | b[i + 7]) ^ 0x2112;
				var a = new byte[size];
				for (int k = 0; k < size; k++) a[k] = (byte)(b[i + 8 + k] ^ b[4 + k]);
				lock (gate) outside[from.ToString()] = new IPEndPoint(new IPAddress(a), port);
				return true;
			}
			i += 4 + (n + 3 & ~3);
		}
		return true;
	}

	bool KnowOutside() { lock (gate) return outside.Values.Any(e => e.AddressFamily == AddressFamily.InterNetwork); }

	string Addresses()
	{
		var all = new List<IPEndPoint>();
		lock (gate) all.AddRange(outside.Values);
		foreach (var s in socks.ToArray())
			try
			{
				bool four = s.AddressFamily == AddressFamily.InterNetwork;
				using (var t = new Socket(s.AddressFamily, SocketType.Dgram, ProtocolType.Udp))
				{
					t.Connect(new IPEndPoint(IPAddress.Parse(four ? "1.1.1.1" : "2606:4700:4700::1111"), 53));
					all.Add(new IPEndPoint(((IPEndPoint)t.LocalEndPoint).Address, ((IPEndPoint)s.LocalEndPoint).Port));
				}
			}
			catch (Exception) { }
		return string.Join(",", all.Select(e => e.Address.ToString().Split('%')[0] + "/" + e.Port).Distinct().Take(8).ToArray());
	}

	static List<IPEndPoint> Read(string s)
	{
		var all = new List<IPEndPoint>();
		foreach (var one in s.Split(',').Take(8))
		{
			int cut = one.LastIndexOf('/'), port;
			IPAddress a;
			if (cut < 1 || !IPAddress.TryParse(one.Substring(0, cut), out a) || !int.TryParse(one.Substring(cut + 1), out port) || port < 1024 || port > 65535) continue;
			if (IPAddress.IsLoopback(a) || a.IsIPv6Multicast || a.Equals(IPAddress.Any) || a.Equals(IPAddress.IPv6Any) || a.AddressFamily == AddressFamily.InterNetwork && a.GetAddressBytes()[0] >= 224) continue;
			all.Add(new IPEndPoint(a, port));
		}
		return all;
	}

	void Put(Far f, IPEndPoint to, byte what, byte[] data)
	{
		if (to == null) return;
		var p = new byte[9 + data.Length];
		Buffer.BlockCopy(f.Token, 0, p, 0, 8);
		p[8] = what;
		Buffer.BlockCopy(data, 0, p, 9, data.Length);
		var t = Trouble;
		int hold = t == null ? 0 : t(p);
		if (hold < 0) return;
		if (hold > 0) { Timer later = null; later = new Timer(_ => { Out(p, to); later.Dispose(); }, null, hold, Timeout.Infinite); return; }
		Out(p, to);
	}

	void Out(byte[] p, IPEndPoint to)
	{
		foreach (var s in socks) if (s.AddressFamily == to.AddressFamily) try { s.SendTo(p, to); } catch (Exception) { }
	}

	void Hear(Socket s)
	{
		var b = new byte[4096];
		EndPoint from = new IPEndPoint(s.AddressFamily == AddressFamily.InterNetwork ? IPAddress.Any : IPAddress.IPv6Any, 0);
		int bad = 0;
		while (!closing)
		{
			int n;
			try { n = s.ReceiveFrom(b, ref from); bad = 0; }
			catch (ObjectDisposedException) { return; }
			catch (Exception) { if (closing || ++bad > 1000) return; Thread.Sleep(bad > 20 ? 20 : 0); continue; }
			try
			{
				var at = (IPEndPoint)from;
				if (Outside(b, n, at) || n < 9) continue;
				lock (gate)
				{
					Far f;
					if (closing || !byToken.TryGetValue(Hex(b, 8), out f)) continue;
					var data = new byte[n - 9];
					Buffer.BlockCopy(b, 9, data, 0, data.Length);
					Heard(f, new IPEndPoint(at.Address, at.Port), b[8], data);
				}
			}
			catch (Exception) { }
		}
	}

	void Heard(Far f, IPEndPoint at, byte what, byte[] d)
	{
		f.Heard = Now;
		if (what == Knock) { Put(f, at, KnockBack, new byte[0]); return; }
		if (what == Bye)
		{
			string why = Clean(Encoding.UTF8.GetString(d));
			Drop(f, IsHost ? "" : why != "" ? why : "The host closed the room", false);
			return;
		}
		if (f.At == null || !f.At.Equals(at) && what != KnockBack) f.At = at;
		if (!f.In)
		{
			f.In = true;
			f.NextPing = 0;
			if (!IsHost) { Open = true; State = "In the room"; door.Shut(); }
			Tell(new News { What = Joined, From = f.Id, Words = f.Who });
		}
		switch (what)
		{
			case PingOut: Put(f, f.At, PingBack, d); break;
			case PingBack:
				if (d.Length != 8) break;
				int ms = (int)Math.Max(1, Math.Min(9999, Now - BitConverter.ToInt64(d, 0)));
				f.Ping = f.Ping < 0 ? ms : (f.Ping * 3 + ms + 2) / 4;
				break;
			case LooseData:
				if (d.Length < 3) break;
				ushort n = (ushort)(d[0] << 8 | d[1]);
				if (f.LooseAny && (short)(n - f.LooseIn) <= 0) break;
				f.LooseAny = true;
				f.LooseIn = n;
				Tell(new News { What = Loose, Kind = d[2], From = f.Id, Data = Cut(d, 3) });
				break;
			case SureData:
				if (d.Length < 6) break;
				uint seq = BitConverter.ToUInt32(d, 0);
				if (seq >= f.Want && seq < f.Want + 256) f.Early[seq] = Cut(d, 4);
				byte[] p;
				while (f.Early.TryGetValue(f.Want, out p))
				{
					f.Early.Remove(f.Want++);
					for (int i = 1; i < p.Length; i++) f.Part.Add(p[i]);
					if (f.Part.Count > MostMessage) { Drop(f, "Too much at once", true); return; }
					if (p[0] == 0) continue;
					var all = f.Part.ToArray();
					f.Part.Clear();
					Tell(new News { What = Sure, Kind = all[0], From = f.Id, Data = Cut(all, 1) });
				}
				uint bits = 0;
				for (int i = 0; i < 32; i++) if (f.Early.ContainsKey(f.Want + 1 + (uint)i)) bits |= 1u << i;
				var back = new byte[8];
				BitConverter.GetBytes(f.Want).CopyTo(back, 0);
				BitConverter.GetBytes(bits).CopyTo(back, 4);
				Put(f, f.At, Got, back);
				break;
			case Got:
				if (d.Length != 8) break;
				uint want = BitConverter.ToUInt32(d, 0), have = BitConverter.ToUInt32(d, 4);
				foreach (var k in f.Flying.Keys.ToArray())
				{
					if (k < want || k > want && k - want - 1 < 32 && (have >> (int)(k - want - 1) & 1) == 1)
					{
						f.Queued -= f.Flying[k].Packet.Length - 5;
						f.Flying.Remove(k);
					}
				}
				Pump(f);
				break;
		}
	}

	void Pump(Far f)
	{
		while (f.Waiting.Count > 0 && (f.Flying.Count == 0 || f.Next - f.Flying.Keys.Min() < Window))
		{
			var p = f.Waiting.Dequeue();
			var full = new byte[4 + p.Length];
			BitConverter.GetBytes(f.Next).CopyTo(full, 0);
			p.CopyTo(full, 4);
			f.Flying[f.Next++] = new Sent { Packet = full, Again = Now + Wait(f, 0) };
			Put(f, f.At, SureData, full);
		}
	}

	static long Wait(Far f, int times) { return Math.Min(1500, Math.Max(80, (f.Ping < 0 ? 200 : f.Ping) * 3 / 2 + 30) << Math.Min(times, 4)); }

	void Beat()
	{
		long nextAsk = Now + 1000;
		while (!closing)
		{
			Thread.Sleep(10);
			if (Now >= nextAsk) { nextAsk = Now + (IsHost ? 15000 : 4000); if (IsHost || !Open) AskOutside(); }
			lock (gate)
			{
				if (closing) return;
				long now = Now;
				foreach (var f in people.Values.ToArray())
				{
					if (!f.In)
					{
						if (now > f.Born + 12000) { Drop(f, "Could not reach that PC directly. Some mobile and shared networks do not allow it.", false); continue; }
						if (now < f.NextPunch) continue;
						f.NextPunch = now + 100;
						foreach (var t in f.Tries) Put(f, t, Knock, new byte[0]);
						continue;
					}
					if (now > f.Heard + 15000) { Drop(f, "Lost the connection to the room", false); continue; }
					if (now >= f.NextPing) { f.NextPing = now + 1000; Put(f, f.At, PingOut, BitConverter.GetBytes(now)); }
					foreach (var s in f.Flying.Values) if (now >= s.Again) { s.Again = now + Wait(f, ++s.Times); Put(f, f.At, SureData, s.Packet); }
				}
			}
		}
	}

	void Drop(Far f, string why, bool tell)
	{
		if (tell && f.At != null) for (int i = 0; i < 3; i++) Put(f, f.At, Bye, Encoding.UTF8.GetBytes(why));
		byToken.Remove(Hex(f.Token, 8));
		people.Remove(f.Id);
		if (IsHost) { if (f.In) Tell(new News { What = Left, From = f.Id, Words = why }); }
		else End(why);
	}

	void Tell(News n)
	{
		lock (news) { if (news.Count > 5000 && n.What == Loose) return; news.Enqueue(n); }
	}

	string Proof(string nonce, string addresses, string who)
	{
		using (var h = new HMACSHA256(Encoding.UTF8.GetBytes("run2 " + password))) return Hex(h.ComputeHash(Encoding.UTF8.GetBytes(Code + " " + nonce + " " + addresses + " " + who)), 16);
	}

	string Who()
	{
		using (var h = SHA256.Create()) return Hex(h.ComputeHash(Encoding.UTF8.GetBytes(me + " " + Code)), 8);
	}

	string Ask()
	{
		string nonce = Hex(Random(8), 8), at = Addresses(), who = Who();
		return "ask " + version + " " + who + " " + nonce + " " + Proof(nonce, at, who) + " " + at;
	}

	string Answer(string[] w)
	{
		if (w.Length != 6) return "no broken";
		if (w[1] != version) return "no version";
		if (!Same(Proof(w[3], w[5], w[2]), w[4])) return password == "" ? "no broken" : "no password";
		lock (gate)
		{
			if (kicked.Contains(w[2])) return "no kicked";
			var old = people.Values.FirstOrDefault(p => p.Who == w[2]);
			if (old != null) Drop(old, "", false);
			if (people.Count + 1 >= most) return "no full";
			var f = new Far { Id = nextId++, Who = w[2], Token = Random(8), Tries = Read(w[5]), Born = Now, Heard = Now };
			people[f.Id] = f;
			byToken[Hex(f.Token, 8)] = f;
			return "yes " + Hex(f.Token, 8) + " " + f.Id + " " + Addresses();
		}
	}

	void Answered(string[] w)
	{
		if (w[0] == "no")
		{
			string why = w.Length > 1 ? w[1] : "";
			End(why == "password" ? "Wrong password" : why == "full" ? "That room is full" : why == "kicked" ? "The host removed you from that room" : why == "version" ? "That room is on another version of Run²" : "That room said no");
			return;
		}
		if (w[0] != "yes" || w.Length != 4 || w[1].Length != 16) return;
		lock (gate)
		{
			if (people.Count > 0) return;
			MyId = int.Parse(w[2]);
			var f = new Far { Id = 1, Token = Unhex(w[1]), Tries = Read(w[3]), Born = Now, Heard = Now };
			people[1] = f;
			byToken[Hex(f.Token, 8)] = f;
			State = "Connecting...";
		}
	}

	class Door
	{
		readonly Run2Net net;
		volatile ClientWebSocket ws;
		volatile bool shut;
		readonly object sending = new object();

		public Door(Run2Net n) { net = n; }

		public void Shut()
		{
			shut = true;
			var w = ws;
			if (w != null) ThreadPool.QueueUserWorkItem(_ => { try { w.Abort(); w.Dispose(); } catch (Exception) { } });
		}

		void Say(string s)
		{
			lock (sending) try { ws.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(s)), WebSocketMessageType.Text, true, CancellationToken.None).Wait(8000); } catch (Exception) { }
		}

		public void Run()
		{
			int fails = 0;
			while (!shut && !net.closing)
			{
				bool worked = false;
				try
				{
					ws = new ClientWebSocket();
					if (net.IsHost && net.key != "") ws.Options.SetRequestHeader("X-Room-Key", net.key);
					string to = net.meet + (net.IsHost ? "/host" + (net.Code != "" ? "?code=" + net.Code : "") : "/join?code=" + net.Code);
					if (!ws.ConnectAsync(new Uri(to), CancellationToken.None).Wait(12000) || ws.State != WebSocketState.Open) throw new Exception("no answer");
					var mine = ws;
					long heard = net.Now;
					using (new Timer(_ => { if (shut) return; if (net.Now - heard > 75000) try { mine.Abort(); } catch (Exception) { } else Say("ping"); }, null, 25000, 25000))
					{
						if (!net.IsHost) Say(net.Ask());
						var b = new byte[4096];
						int have = 0;
						while (!shut)
						{
							var r = ws.ReceiveAsync(new ArraySegment<byte>(b, have, b.Length - have), CancellationToken.None).Result;
							if (r.MessageType == WebSocketMessageType.Close) break;
							have += r.Count;
							if (!r.EndOfMessage) { if (have >= b.Length) break; continue; }
							heard = net.Now;
							worked = true;
							fails = 0;
							Hear(Encoding.UTF8.GetString(b, 0, have).Split(' '));
							have = 0;
						}
					}
				}
				catch (Exception) { }
				if (shut || net.closing) return;
				lock (net.gate) if (!net.IsHost && net.people.Count > 0) return;
				if (!net.IsHost && worked || ++fails >= (net.Open ? 200 : 3)) { if (!net.Open) net.End("Could not reach the room service"); if (!net.Open) return; }
				for (int i = 0; i < Math.Min(fails, 10) * 10 && !shut && !net.closing; i++) Thread.Sleep(100);
			}
		}

		void Hear(string[] w)
		{
			if (w[0] == "room" && w.Length == 3 && net.IsHost)
			{
				net.Code = w[1];
				net.key = w[2];
				net.State = "Room open";
				net.Open = true;
			}
			else if (w[0] == "from" && w.Length > 3 && net.IsHost) { if (w[2] == "ask") Say("to " + w[1] + " " + net.Answer(w.Skip(2).ToArray())); }
			else if (w[0] == "none" && !net.IsHost) net.End("There is no room " + net.Code);
			else if (w[0] == "busy") net.End("The room service is busy, try again in a minute");
			else if (!net.IsHost) net.Answered(w);
		}
	}

	static byte[] Random(int n) { var b = new byte[n]; using (var r = RandomNumberGenerator.Create()) r.GetBytes(b); return b; }

	static byte[] Cut(byte[] b, int from) { var c = new byte[b.Length - from]; Buffer.BlockCopy(b, from, c, 0, c.Length); return c; }

	static string Hex(byte[] b, int n) { var s = new StringBuilder(n * 2); for (int i = 0; i < n; i++) s.Append(b[i].ToString("x2")); return s.ToString(); }

	static byte[] Unhex(string s) { var b = new byte[s.Length / 2]; for (int i = 0; i < b.Length; i++) b[i] = Convert.ToByte(s.Substring(i * 2, 2), 16); return b; }

	static bool Same(string a, string b) { if (a.Length != b.Length) return false; int d = 0; for (int i = 0; i < a.Length; i++) d |= a[i] ^ b[i]; return d == 0; }

	static string Clean(string s) { s = new string(s.Where(c => c >= ' ' && c != '<' && c != '>').ToArray()); return s.Length > 100 ? s.Substring(0, 100) : s; }
}
