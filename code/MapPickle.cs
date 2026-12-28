using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;

// Reads the converted Bhop Pro maps (.m), which are Python pickles holding numpy arrays.
// Data only: a pickle can name code to run, and here every name except the few numpy ones below is refused.
public static class MapPickle
{
	public class Global { public string Name; }

	public class DType { public char Kind; public int Size; }

	// any numpy array, as numbers
	public class Array
	{
		public int[] Shape = new int[0];
		public double[] Data = new double[0];
		public string[] Text; // only for arrays of words

		public int Rows { get { return Shape.Length == 0 ? 0 : Shape[0]; } }

		public int Cols { get { return Shape.Length < 2 ? 1 : Shape[1]; } }

		public double this[int r, int c] { get { return Data[r * Cols + c]; } }
	}

	// a tuple used as a dictionary key has to compare by value
	public class Tuple : List<object>
	{
		public Tuple(IEnumerable<object> items) : base(items) { }

		public override bool Equals(object o)
		{
			var t = o as Tuple;
			if (t == null || t.Count != Count) return false;
			for (int i = 0; i < Count; i++) if (!Equals(this[i], t[i])) return false;
			return true;
		}

		public override int GetHashCode()
		{
			int h = 17;
			foreach (var x in this) h = h * 31 + (x == null ? 0 : x.GetHashCode());
			return h;
		}
	}

	static readonly object Mark = new object();

	// my own plain format, for the maps converted on this PC
	static object Plain(byte[] b, ref int p)
	{
		char k = (char)b[p++];
		switch (k)
		{
		case 'N': return null;
		case 'T': return true;
		case 'F': return false;
		case 'I': p += 8; return BitConverter.ToInt64(b, p - 8);
		case 'D': p += 8; return BitConverter.ToDouble(b, p - 8);
		case 'S': { int n = Next(b, ref p); p += n; return Encoding.UTF8.GetString(b, p - n, n); }
		case 'B': { int n = Next(b, ref p); return Bytes(b, ref p, n); }
		case 'L':
		case 'U':
		{
			int n = Next(b, ref p);
			var l = new List<object>();
			for (int i = 0; i < n; i++) l.Add(Plain(b, ref p));
			return k == 'L' ? l : new Tuple(l);
		}
		case 'M':
		{
			int n = Next(b, ref p);
			var d = new Dictionary<object, object>();
			for (int i = 0; i < n; i++) { var key = Plain(b, ref p); d[key] = Plain(b, ref p); }
			return d;
		}
		case 'A':
		case 'J':
		{
			var a = new Array { Shape = new int[Next(b, ref p)] };
			int n = 1;
			for (int i = 0; i < a.Shape.Length; i++) n *= a.Shape[i] = Next(b, ref p);
			a.Data = new double[n];
			for (int i = 0; i < n; i++, p += 4) a.Data[i] = k == 'A' ? BitConverter.ToSingle(b, p) : BitConverter.ToInt32(b, p);
			return a;
		}
		}
		throw new InvalidDataException("unknown map data " + k + " at " + (p - 1));
	}

	static int Next(byte[] b, ref int p) { p += 4; return BitConverter.ToInt32(b, p - 4); }

	public static object Load(byte[] b)
	{
		int p = 0;
		if (b.Length > 4 && b[0] == 'R' && b[1] == '2' && b[2] == 'M' && b[3] == '1') { p = 4; return Plain(b, ref p); }
		var stack = new List<object>();
		var memo = new Dictionary<int, object>();
		while (true)
		{
			byte op = b[p++];
			switch (op)
			{
			case 0x80: p++; break;                                             // protocol
			case 0x95: p += 8; break;                                          // frame
			case (byte)'.': return Pop(stack);
			case (byte)'(': stack.Add(Mark); break;
			case (byte)'0': Pop(stack); break;
			case (byte)'N': stack.Add(null); break;
			case 0x88: stack.Add(true); break;
			case 0x89: stack.Add(false); break;
			case (byte)'K': stack.Add((long)b[p++]); break;
			case (byte)'M': stack.Add((long)BitConverter.ToUInt16(b, p)); p += 2; break;
			case (byte)'J': stack.Add((long)BitConverter.ToInt32(b, p)); p += 4; break;
			case 0x8a:
			{
				int n = b[p++];
				if (n > 8) throw new InvalidDataException("number too long");
				long v = 0;
				for (int i = 0; i < n; i++) v |= (long)b[p + i] << (8 * i);
				if (n > 0 && n < 8 && (b[p + n - 1] & 0x80) != 0) v |= -1L << (8 * n);
				p += n;
				stack.Add(v);
				break;
			}
			case (byte)'G':
			{
				var d = new byte[8];
				for (int i = 0; i < 8; i++) d[i] = b[p + 7 - i];
				p += 8;
				stack.Add(BitConverter.ToDouble(d, 0));
				break;
			}
			case 0x8c: { int n = b[p++]; stack.Add(Encoding.UTF8.GetString(b, p, n)); p += n; break; }
			case (byte)'X': { int n = BitConverter.ToInt32(b, p); p += 4; stack.Add(Encoding.UTF8.GetString(b, p, n)); p += n; break; }
			case (byte)'C': { int n = b[p++]; stack.Add(Bytes(b, ref p, n)); break; }
			case (byte)'B': { int n = BitConverter.ToInt32(b, p); p += 4; stack.Add(Bytes(b, ref p, n)); break; }
			case 0x8e:
			case 0x96: { int n = checked((int)BitConverter.ToInt64(b, p)); p += 8; stack.Add(Bytes(b, ref p, n)); break; }
			case 0x94: memo[memo.Count] = Top(stack); break;
			case (byte)'q': memo[b[p++]] = Top(stack); break;
			case (byte)'r': memo[BitConverter.ToInt32(b, p)] = Top(stack); p += 4; break;
			case (byte)'h': stack.Add(memo[b[p++]]); break;
			case (byte)'j': stack.Add(memo[BitConverter.ToInt32(b, p)]); p += 4; break;
			case (byte)'}': stack.Add(new Dictionary<object, object>()); break;
			case (byte)']': stack.Add(new List<object>()); break;
			case 0x8f: stack.Add(new List<object>()); break;                    // set, kept as a list
			case (byte)')': stack.Add(new Tuple(new object[0])); break;
			case 0x85: { var a = Pop(stack); stack.Add(new Tuple(new[] { a })); break; }
			case 0x86: { var y = Pop(stack); var x = Pop(stack); stack.Add(new Tuple(new[] { x, y })); break; }
			case 0x87: { var z = Pop(stack); var y = Pop(stack); var x = Pop(stack); stack.Add(new Tuple(new[] { x, y, z })); break; }
			case (byte)'t': { var items = ToMark(stack); stack.Add(new Tuple(items)); break; }
			case (byte)'a': { var v = Pop(stack); ((List<object>)Top(stack)).Add(v); break; }
			case (byte)'e':
			case 0x90: { var items = ToMark(stack); ((List<object>)Top(stack)).AddRange(items); break; }
			case (byte)'s': { var v = Pop(stack); var k = Pop(stack); ((Dictionary<object, object>)Top(stack))[k] = v; break; }
			case (byte)'u':
			{
				var items = ToMark(stack);
				var d = (Dictionary<object, object>)Top(stack);
				for (int i = 0; i + 1 < items.Count; i += 2) d[items[i]] = items[i + 1];
				break;
			}
			case (byte)'c': { string m = Line(b, ref p), n = Line(b, ref p); stack.Add(Allowed(m, n)); break; }
			case 0x93: { var n = (string)Pop(stack); var m = (string)Pop(stack); stack.Add(Allowed(m, n)); break; }
			case (byte)'R':
			case 0x81: { var args = (Tuple)Pop(stack); var f = (Global)Pop(stack); stack.Add(Make(f, args)); break; }
			case (byte)'b': { var state = Pop(stack); SetState(Top(stack), state); break; }
			default: throw new InvalidDataException("unknown map data 0x" + op.ToString("x2") + " at " + (p - 1));
			}
		}
	}

	static object Pop(List<object> s) { var o = s[s.Count - 1]; s.RemoveAt(s.Count - 1); return o; }

	static object Top(List<object> s) { return s[s.Count - 1]; }

	static List<object> ToMark(List<object> s)
	{
		int i = s.Count - 1;
		while (!ReferenceEquals(s[i], Mark)) i--;
		var items = s.GetRange(i + 1, s.Count - i - 1);
		s.RemoveRange(i, s.Count - i);
		return items;
	}

	static byte[] Bytes(byte[] b, ref int p, int n)
	{
		var r = new byte[n];
		Buffer.BlockCopy(b, p, r, 0, n);
		p += n;
		return r;
	}

	static string Line(byte[] b, ref int p)
	{
		int s = p;
		while (b[p] != '\n') p++;
		return Encoding.UTF8.GetString(b, s, p++ - s);
	}

	static Global Allowed(string module, string name)
	{
		string m = module.Replace("numpy._core", "numpy.core");
		if (m == "numpy" && (name == "ndarray" || name == "dtype")
			|| m == "numpy.core.multiarray" && (name == "_reconstruct" || name == "scalar")
			|| m == "numpy.core.numeric" && name == "_frombuffer"
			|| m == "collections" && (name == "Counter" || name == "OrderedDict"))
			return new Global { Name = name };
		throw new InvalidDataException("refused: the map file asks for " + module + "." + name);
	}

	static object Make(Global f, Tuple a)
	{
		switch (f.Name)
		{
		case "_reconstruct": return new Array();
		case "dtype":
		{
			string s = ((string)a[0]).TrimStart('<', '|', '=');
			if (s[0] == '>') throw new InvalidDataException("byte order");
			return new DType { Kind = s[0], Size = int.Parse(s.Substring(1)) };
		}
		case "scalar": return Numbers((DType)a[0], (byte[])a[1])[0];
		case "_frombuffer": return new Array { Data = Numbers((DType)a[1], (byte[])a[0]), Shape = Ints((Tuple)a[2]) };
		case "Counter":
		case "OrderedDict": return a.Count > 0 && a[0] is Dictionary<object, object> ? a[0] : new Dictionary<object, object>();
		}
		throw new InvalidDataException("cannot make " + f.Name);
	}

	static void SetState(object o, object state)
	{
		var arr = o as Array;
		if (arr == null) return; // dtype: byte order, already little
		var s = (Tuple)state;
		arr.Shape = Ints((Tuple)s[1]);
		var type = (DType)s[2];
		if (type.Kind == 'U') { arr.Text = Words(type, (byte[])s[4]); return; }
		arr.Data = Numbers(type, (byte[])s[4]);
		if (!(s[3] is bool && (bool)s[3]) || arr.Shape.Length != 2) return;
		int r = arr.Shape[0], c = arr.Shape[1]; // stored by column
		var d = new double[arr.Data.Length];
		for (int i = 0; i < r; i++) for (int j = 0; j < c; j++) d[i * c + j] = arr.Data[j * r + i];
		arr.Data = d;
	}

	static int[] Ints(Tuple t)
	{
		var r = new int[t.Count];
		for (int i = 0; i < r.Length; i++) r[i] = Convert.ToInt32(t[i]);
		return r;
	}

	static string[] Words(DType t, byte[] b)
	{
		int n = t.Size * 4;
		var r = new string[b.Length / n];
		for (int i = 0; i < r.Length; i++) r[i] = Encoding.UTF32.GetString(b, i * n, n).TrimEnd('\0');
		return r;
	}

	static double[] Numbers(DType t, byte[] b)
	{
		var r = new double[b.Length / t.Size];
		for (int i = 0, p = 0; i < r.Length; i++, p += t.Size)
			switch (t.Kind)
			{
			case 'f':
				if (t.Size == 8) r[i] = BitConverter.ToDouble(b, p);
				else if (t.Size == 4) r[i] = BitConverter.ToSingle(b, p);
				else throw new InvalidDataException("half numbers");
				break;
			case 'i': r[i] = t.Size == 8 ? BitConverter.ToInt64(b, p) : t.Size == 4 ? BitConverter.ToInt32(b, p) : t.Size == 2 ? BitConverter.ToInt16(b, p) : (sbyte)b[p]; break;
			case 'u': r[i] = t.Size == 8 ? BitConverter.ToUInt64(b, p) : t.Size == 4 ? BitConverter.ToUInt32(b, p) : t.Size == 2 ? BitConverter.ToUInt16(b, p) : b[p]; break;
			case 'b': r[i] = b[p]; break;
			default: throw new InvalidDataException("number type " + t.Kind);
			}
		return r;
	}
}
