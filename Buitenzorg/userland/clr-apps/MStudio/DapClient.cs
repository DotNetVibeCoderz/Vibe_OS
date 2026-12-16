// A small Debug Adapter Protocol client: the managed-app debugger in Studio
// (on the device, over TCP to an app started with `--clrdap`) and in
// MagicAppGen (on a PC, over TCP to the device or over stdio to
// `rustnet debug --dap`). Plain .NET only -- System.Net.Sockets, threads and
// a little JSON reader/writer of its own -- so the same file builds for
// RustCLR and for .NET (MagicAppGen links it).

#nullable disable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace Buitenzorg.Debugging;

/// <summary>JSON values as Dictionary / List / string / double / bool / null.</summary>
public static class MiniJson
{
    public static object Parse(string s)
    {
        int i = 0;
        object v = Value(s, ref i);
        return v;
    }

    static void Ws(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

    static object Value(string s, ref int i)
    {
        Ws(s, ref i);
        if (i >= s.Length) throw new FormatException("JSON ended early");
        char c = s[i];
        if (c == '{')
        {
            var d = new Dictionary<string, object>();
            i++; Ws(s, ref i);
            if (i < s.Length && s[i] == '}') { i++; return d; }
            while (true)
            {
                Ws(s, ref i);
                string k = Str(s, ref i);
                Ws(s, ref i);
                if (i >= s.Length || s[i] != ':') throw new FormatException("':' expected");
                i++;
                d[k] = Value(s, ref i);
                Ws(s, ref i);
                if (i < s.Length && s[i] == ',') { i++; continue; }
                if (i < s.Length && s[i] == '}') { i++; return d; }
                throw new FormatException("',' or '}' expected");
            }
        }
        if (c == '[')
        {
            var l = new List<object>();
            i++; Ws(s, ref i);
            if (i < s.Length && s[i] == ']') { i++; return l; }
            while (true)
            {
                l.Add(Value(s, ref i));
                Ws(s, ref i);
                if (i < s.Length && s[i] == ',') { i++; continue; }
                if (i < s.Length && s[i] == ']') { i++; return l; }
                throw new FormatException("',' or ']' expected");
            }
        }
        if (c == '"') return Str(s, ref i);
        if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "true", 0, 4) == 0) { i += 4; return true; }
        if (s.Length - i >= 5 && string.CompareOrdinal(s, i, "false", 0, 5) == 0) { i += 5; return false; }
        if (s.Length - i >= 4 && string.CompareOrdinal(s, i, "null", 0, 4) == 0) { i += 4; return null; }
        int st = i;
        while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '-' || s[i] == '+' || s[i] == '.' || s[i] == 'e' || s[i] == 'E')) i++;
        if (st == i) throw new FormatException("unexpected '" + c + "'");
        return double.Parse(s.Substring(st, i - st), NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    static string Str(string s, ref int i)
    {
        if (i >= s.Length || s[i] != '"') throw new FormatException("string expected");
        i++;
        var sb = new StringBuilder();
        while (i < s.Length && s[i] != '"')
        {
            char c = s[i++];
            if (c != '\\') { sb.Append(c); continue; }
            char e = s[i++];
            switch (e)
            {
                case 'n': sb.Append('\n'); break;
                case 'r': sb.Append('\r'); break;
                case 't': sb.Append('\t'); break;
                case 'b': sb.Append('\b'); break;
                case 'f': sb.Append('\f'); break;
                case 'u': sb.Append((char)int.Parse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture)); i += 4; break;
                default: sb.Append(e); break;
            }
        }
        i++;
        return sb.ToString();
    }

    public static string Write(object v)
    {
        var sb = new StringBuilder();
        Write(sb, v);
        return sb.ToString();
    }

    static void Write(StringBuilder sb, object v)
    {
        switch (v)
        {
            case null: sb.Append("null"); break;
            case string s:
                sb.Append('"');
                foreach (char c in s)
                {
                    if (c == '"') sb.Append("\\\"");
                    else if (c == '\\') sb.Append("\\\\");
                    else if (c == '\n') sb.Append("\\n");
                    else if (c == '\r') sb.Append("\\r");
                    else if (c == '\t') sb.Append("\\t");
                    else if (c < ' ') sb.Append("\\u").Append(((int)c).ToString("x4"));
                    else sb.Append(c);
                }
                sb.Append('"');
                break;
            case bool b: sb.Append(b ? "true" : "false"); break;
            case int n: sb.Append(n.ToString(CultureInfo.InvariantCulture)); break;
            case long n: sb.Append(n.ToString(CultureInfo.InvariantCulture)); break;
            case double d: sb.Append(d.ToString("R", CultureInfo.InvariantCulture)); break;
            case Dictionary<string, object> o:
                {
                    sb.Append('{');
                    bool first = true;
                    foreach (var kv in o)
                    {
                        if (!first) sb.Append(',');
                        first = false;
                        Write(sb, kv.Key);
                        sb.Append(':');
                        Write(sb, kv.Value);
                    }
                    sb.Append('}');
                    break;
                }
            case System.Collections.IEnumerable list:
                {
                    sb.Append('[');
                    bool first = true;
                    foreach (var x in list)
                    {
                        if (!first) sb.Append(',');
                        first = false;
                        Write(sb, x);
                    }
                    sb.Append(']');
                    break;
                }
            default: Write(sb, v.ToString()); break;
        }
    }

    public static Dictionary<string, object> Obj(params object[] kv)
    {
        var d = new Dictionary<string, object>();
        for (int i = 0; i + 1 < kv.Length; i += 2) d[(string)kv[i]] = kv[i + 1];
        return d;
    }

    public static Dictionary<string, object> O(this object v, string key) => (v as Dictionary<string, object>) != null && ((Dictionary<string, object>)v).TryGetValue(key, out var r) ? r as Dictionary<string, object> : null;
    public static List<object> L(this object v, string key) => (v as Dictionary<string, object>) != null && ((Dictionary<string, object>)v).TryGetValue(key, out var r) ? r as List<object> : null;
    public static string S(this object v, string key) => (v as Dictionary<string, object>) != null && ((Dictionary<string, object>)v).TryGetValue(key, out var r) ? r?.ToString() : null;
    public static int I(this object v, string key) => (v as Dictionary<string, object>) != null && ((Dictionary<string, object>)v).TryGetValue(key, out var r) && r is double d ? (int)d : 0;
    public static bool B(this object v, string key) => (v as Dictionary<string, object>) != null && ((Dictionary<string, object>)v).TryGetValue(key, out var r) && r is bool b && b;
}

public sealed class DapFrame
{
    public int Id, Line;
    public string Name = "", Source = "", Path = "";
    public override string ToString() => Name + "  " + (Source.Length > 0 ? Source + ":" + Line : "baris " + Line);
}

public sealed class DapVar
{
    public string Name = "", Value = "", Type = "";
    /// <summary>Opens into <see cref="Children"/> (an object, an array, a struct).</summary>
    public int Ref;
    /// <summary>What it holds, one level down (filled by <c>Variables</c>).</summary>
    public List<DapVar> Children = new List<DapVar>();
    public override string ToString()
    {
        if (Children.Count == 0) return Name + " = " + Value;
        var parts = new List<string>();
        foreach (var c in Children) parts.Add(c.Name + "=" + c.Value);
        string inside = string.Join(", ", parts);
        if (inside.Length > 160) inside = inside.Substring(0, 157) + "...";
        return Name + " = " + Value + " { " + inside + " }";
    }
}

/// <summary>One debug session with an adapter.</summary>
public sealed class DapClient : IDisposable
{
    readonly Stream _in, _out;
    readonly TcpClient _tcp;
    readonly object _lock = new object();
    readonly Queue<Dictionary<string, object>> _events = new Queue<Dictionary<string, object>>();
    readonly Dictionary<int, Dictionary<string, object>> _responses = new Dictionary<int, Dictionary<string, object>>();
    int _seq;
    volatile bool _closed;
    public bool Closed => _closed;
    public Action<string> Trace;

    DapClient(Stream input, Stream output, TcpClient tcp)
    {
        _in = input; _out = output; _tcp = tcp;
        var t = new Thread(ReadLoop) { IsBackground = true, Name = "dap-reader" };
        t.Start();
    }

    /// <summary>Connects to an adapter listening on TCP (`--clrdap`), retrying
    /// until it answers or the time is up (the app may still be loading).</summary>
    /// <summary>Connects and sends `initialize`, retrying until the adapter
    /// answers: a forwarded port (QEMU user networking) accepts a connection
    /// before the app listens and then resets it.</summary>
    public static DapClient Connect(string host, int port, int timeoutMs)
    {
        long end = Environment.TickCount64 + timeoutMs;
        Exception last = null;
        while (Environment.TickCount64 < end)
        {
            DapClient d = null;
            try
            {
                var c = new TcpClient();
                c.Connect(host, port);
                var s = c.GetStream();
                d = new DapClient(s, s, c);
                var r = d.Request("initialize", InitArgs(), 3000);
                if (r != null && !d.Closed) { d._initialized = r; return d; }
                last = new IOException("no answer to initialize");
            }
            catch (Exception e) { last = e; }
            try { d?.Dispose(); } catch { }
            Thread.Sleep(500);
        }
        throw new IOException("debugger at " + host + ":" + port + " did not answer: " + last?.Message);
    }

    Dictionary<string, object> _initialized;
    static Dictionary<string, object> InitArgs() => MiniJson.Obj("adapterID", "buitenzorg", "linesStartAt1", true, "columnsStartAt1", true, "pathFormat", "path");

    /// <summary>An adapter on a pair of streams (a child process's stdout / stdin).</summary>
    public static DapClient Over(Stream fromAdapter, Stream toAdapter) => new DapClient(fromAdapter, toAdapter, null);

    void ReadLoop()
    {
        try
        {
            var head = new List<byte>();
            while (!_closed)
            {
                int b = _in.ReadByte();
                if (b < 0) break;
                head.Add((byte)b);
                int n = head.Count;
                if (n < 4 || head[n - 4] != '\r' || head[n - 3] != '\n' || head[n - 2] != '\r' || head[n - 1] != '\n') continue;
                string h = Encoding.ASCII.GetString(head.ToArray());
                head.Clear();
                int len = 0;
                foreach (var line in h.Split('\n'))
                    if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) int.TryParse(line.Substring(15).Trim(), out len);
                var body = new byte[len];
                int got = 0;
                while (got < len) { int r = _in.Read(body, got, len - got); if (r <= 0) { got = -1; break; } got += r; }
                if (got < 0) break;
                string text = Encoding.UTF8.GetString(body);
                Trace?.Invoke("<- " + text);
                if (!(MiniJson.Parse(text) is Dictionary<string, object> msg)) continue;
                lock (_lock)
                {
                    if (msg.S("type") == "response") _responses[msg.I("request_seq")] = msg;
                    else if (msg.S("type") == "event")
                    {
                        // the thread a stop is about: later requests default to it
                        if (msg.S("event") == "stopped" && msg.O("body")?.I("threadId") is int t && t > 0) StoppedThread = t;
                        _events.Enqueue(msg);
                    }
                    Monitor.PulseAll(_lock);
                }
            }
        }
        catch (Exception) { }
        lock (_lock) { _closed = true; Monitor.PulseAll(_lock); }
    }

    public int Send(string command, Dictionary<string, object> args = null)
    {
        int seq;
        lock (_lock) seq = ++_seq;
        var msg = MiniJson.Obj("seq", seq, "type", "request", "command", command);
        if (args != null) msg["arguments"] = args;
        string text = MiniJson.Write(msg);
        Trace?.Invoke("-> " + text);
        byte[] body = Encoding.UTF8.GetBytes(text);
        byte[] head = Encoding.ASCII.GetBytes("Content-Length: " + body.Length + "\r\n\r\n");
        lock (_out)
        {
            _out.Write(head, 0, head.Length);
            _out.Write(body, 0, body.Length);
            _out.Flush();
        }
        return seq;
    }

    /// <summary>Sends a request and waits for its response (null on timeout or close).</summary>
    public Dictionary<string, object> Request(string command, Dictionary<string, object> args = null, int timeoutMs = 10000)
    {
        int seq = Send(command, args);
        long end = Environment.TickCount64 + timeoutMs;
        lock (_lock)
        {
            while (true)
            {
                if (_responses.TryGetValue(seq, out var r)) { _responses.Remove(seq); return r; }
                long left = end - Environment.TickCount64;
                if (_closed || left <= 0) return null;
                Monitor.Wait(_lock, (int)Math.Min(left, 200));
            }
        }
    }

    /// <summary>The next event, waiting up to `timeoutMs` (0 = just look).</summary>
    public Dictionary<string, object> NextEvent(int timeoutMs = 0)
    {
        long end = Environment.TickCount64 + timeoutMs;
        lock (_lock)
        {
            while (true)
            {
                if (_events.Count > 0) return _events.Dequeue();
                long left = end - Environment.TickCount64;
                if (_closed || left <= 0) return null;
                Monitor.Wait(_lock, (int)Math.Min(left, 200));
            }
        }
    }

    /// <summary>Waits for an event named `name` (other events are returned through `skipped`).</summary>
    public Dictionary<string, object> WaitEvent(string name, int timeoutMs, List<Dictionary<string, object>> skipped = null)
    {
        long end = Environment.TickCount64 + timeoutMs;
        while (true)
        {
            long left = end - Environment.TickCount64;
            if (left <= 0) return null;
            var e = NextEvent((int)left);
            if (e == null) return null;
            if (e.S("event") == name) return e;
            skipped?.Add(e);
        }
    }

    // ---- the usual requests ----------------------------------------------

    public Dictionary<string, object> Initialize() => _initialized ??= Request("initialize", InitArgs());
    public Dictionary<string, object> Launch() => Request("launch", MiniJson.Obj("noDebug", false));
    public Dictionary<string, object> ConfigurationDone() => Request("configurationDone");

    /// <summary>Sets the breakpoints of one source file; returns which were verified.</summary>
    public bool[] SetBreakpoints(string path, IList<int> lines)
    {
        var bps = new List<object>();
        foreach (int l in lines) bps.Add(MiniJson.Obj("line", l));
        var r = Request("setBreakpoints", MiniJson.Obj("source", MiniJson.Obj("path", path), "breakpoints", bps));
        var list = r?.O("body").L("breakpoints");
        var ok = new bool[lines.Count];
        for (int i = 0; list != null && i < list.Count && i < ok.Length; i++) ok[i] = list[i].B("verified");
        return ok;
    }

    /// <summary>The thread of the last <c>stopped</c> event (1 = the program's
    /// first): a breakpoint can stop any thread the program started.</summary>
    public int StoppedThread = 1;
    int T(int thread) => thread > 0 ? thread : StoppedThread;

    public bool Continue(int thread = 0) => Request("continue", MiniJson.Obj("threadId", T(thread)))?.B("success") == true;
    public bool Next(int thread = 0) => Request("next", MiniJson.Obj("threadId", T(thread)))?.B("success") == true;
    public bool StepIn(int thread = 0) => Request("stepIn", MiniJson.Obj("threadId", T(thread)))?.B("success") == true;
    public bool StepOut(int thread = 0) => Request("stepOut", MiniJson.Obj("threadId", T(thread)))?.B("success") == true;
    public bool Pause(int thread = 0) => Request("pause", MiniJson.Obj("threadId", T(thread)))?.B("success") == true;

    /// <summary>The program's threads as (id, name).</summary>
    public List<(int Id, string Name)> Threads()
    {
        var list = new List<(int, string)>();
        var r = Request("threads")?.O("body").L("threads");
        if (r != null) foreach (var t in r) list.Add((t.I("id"), t.S("name") ?? ""));
        return list;
    }

    /// <summary>Evaluates a name, <c>a.b</c>, <c>a[i]</c> in a frame of the stopped
    /// thread; the answer's text, or "galat: ..." with the adapter's reason.</summary>
    public string Evaluate(string expression, int frameId = 0)
    {
        var r = Request("evaluate", MiniJson.Obj("expression", expression, "frameId", frameId, "context", "watch"));
        if (r == null) return "galat: tidak ada jawaban";
        if (r.B("success") != true) return "galat: " + (r.S("message") ?? "?");
        return r.O("body").S("result") ?? "";
    }

    /// <summary>What a value holds (its <see cref="DapVar.Ref"/>), one level.</summary>
    public List<DapVar> Expand(int reference)
    {
        var list = new List<DapVar>();
        var vars = Request("variables", MiniJson.Obj("variablesReference", reference))?.O("body").L("variables");
        if (vars != null)
            foreach (var v in vars)
                list.Add(new DapVar { Name = v.S("name") ?? "", Value = v.S("value") ?? "", Type = v.S("type") ?? "", Ref = v.I("variablesReference") });
        return list;
    }

    public List<DapFrame> StackTrace(int thread = 0)
    {
        var r = Request("stackTrace", MiniJson.Obj("threadId", T(thread), "startFrame", 0, "levels", 30));
        var frames = new List<DapFrame>();
        var list = r?.O("body").L("stackFrames");
        if (list == null) return frames;
        foreach (var f in list)
        {
            var src = f.O("source");
            frames.Add(new DapFrame { Id = f.I("id"), Line = f.I("line"), Name = f.S("name") ?? "", Source = src?.S("name") ?? "", Path = src?.S("path") ?? "" });
        }
        return frames;
    }

    /// <summary>The variables of every scope of a frame (arguments, locals).</summary>
    public List<(string Scope, DapVar Var)> Variables(int frameId)
    {
        var all = new List<(string, DapVar)>();
        var scopes = Request("scopes", MiniJson.Obj("frameId", frameId))?.O("body").L("scopes");
        if (scopes == null) return all;
        foreach (var sc in scopes)
        {
            int refId = sc.I("variablesReference");
            if (refId == 0) continue;
            var vars = Request("variables", MiniJson.Obj("variablesReference", refId))?.O("body").L("variables");
            if (vars == null) continue;
            foreach (var v in vars)
            {
                var dv = new DapVar { Name = v.S("name") ?? "", Value = v.S("value") ?? "", Type = v.S("type") ?? "", Ref = v.I("variablesReference") };
                // objects are opened one level, so a stop shows their fields
                if (dv.Ref > 0) dv.Children = Expand(dv.Ref);
                all.Add((sc.S("name") ?? "", dv));
            }
        }
        return all;
    }

    public void Disconnect()
    {
        try { Request("disconnect", MiniJson.Obj("terminateDebuggee", true), 2000); } catch { }
        Dispose();
    }

    public void Dispose()
    {
        _closed = true;
        try { _tcp?.Close(); } catch { }
        try { if (_tcp == null) { _out.Dispose(); } } catch { }
    }
}
