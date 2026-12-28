using System.Threading;
using UnityEngine;
using WebSocketSharp;

// The real round trip to the game server you are on, timed with the connection's own ping message.
public class Run2Ping : MonoBehaviour
{
	static volatile int ms = -1;

	volatile bool busy;
	volatile bool missed; // a late answer to the last one must not count as a quick answer to the next
	float next;
	WebSocket was;
	GameNetwork net;

	public static string Words { get { return ms < 0 ? "-- ms" : ms + " ms"; } }

	void Update()
	{
		if (busy || (next -= Time.unscaledDeltaTime) > 0f) return;
		next = 2f;
		WebSocket ws = null;
		if (Run2Maps.Active) ws = Run2Online.Socket;
		else
		{
			if (net == null) net = FindObjectOfType<GameNetwork>();
			if (net != null && net.socket != null) ws = net.socket.socket;
		}
		if (ws == null || ws.ReadyState != WebSocketState.Open) { ms = -1; was = null; return; }
		if (ws != was) { was = ws; ms = -1; missed = false; }
		busy = true;
		ThreadPool.QueueUserWorkItem(_ =>
		{
			try
			{
				if (missed) missed = !ws.Ping();
				else
				{
					var w = System.Diagnostics.Stopwatch.StartNew();
					bool heard = ws.Ping();
					ms = heard ? System.Math.Max(1, (int)w.ElapsedMilliseconds) : -1;
					missed = !heard;
				}
			}
			catch (System.Exception) { ms = -1; }
			busy = false;
		});
	}
}