using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;

namespace QuickSheetMtr;

class Program
{
    static string _activationId = "";
    static int _anchorRow, _anchorCol;
    static readonly object _writeLock = new();
    static readonly Dictionary<string, (int row, int col, int width, int height)> _cells = new();

    static void Main()
    {
        string? line;
        while ((line = Console.ReadLine()) != null)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            try
            {
                var msg = JsonNode.Parse(line);
                if (msg == null) continue;
                var type = msg["type"]?.GetValue<string>() ?? "";
                switch (type)
                {
                    case "init":
                        Console.WriteLine(JsonSerializer.Serialize(new { type = "register", prefixes = new[] { "mtr:" } }));
                        break;
                    case "activate":
                        HandleActivate(msg);
                        break;
                    case "deactivate":
                        break;
                }
            }
            catch { }
        }
    }

    static void HandleActivate(JsonNode msg)
    {
        _activationId = msg["id"]?.GetValue<string>() ?? "";
        _anchorRow = msg["anchor"]?["row"]?.GetValue<int>() ?? 0;
        _anchorCol = msg["anchor"]?["col"]?.GetValue<int>() ?? 0;

        // width/height
        int width = msg["width"]?.GetValue<int>() ?? 5;
        int height = msg["height"]?.GetValue<int>() ?? 15;

        // Get cell value (the mtr: prefix cell)
        string cellValue = msg["value"]?.GetValue<string>() ?? "";
        string arg = cellValue.StartsWith("mtr:", StringComparison.OrdinalIgnoreCase)
            ? cellValue[4..].Trim()
            : cellValue.Trim();

        if (string.IsNullOrEmpty(arg))
        {
            WriteStatus("mtr: provide a host. e.g. mtr: 8.8.8.8");
            return;
        }

        // Run in background so we don't block stdin reading
        var thread = new Thread(() => RunMtr(arg, width, height)) { IsBackground = true };
        thread.Start();
    }

    static void RunMtr(string arg, int width, int height)
    {
        // Parse mode
        string mode = "route";
        string host = arg;

        if (arg.StartsWith("ping ", StringComparison.OrdinalIgnoreCase))
        {
            mode = "ping";
            host = arg[5..].Trim();
        }

        // Resolve host
        IPAddress? targetIp = null;
        try
        {
            var addresses = Dns.GetHostAddresses(host);
            foreach (var a in addresses)
            {
                if (a.AddressFamily == AddressFamily.InterNetwork)
                { targetIp = a; break; }
            }
            targetIp ??= addresses.Length > 0 ? addresses[0] : null;
        }
        catch
        {
            WriteStatus($"Cannot resolve: {host}");
            return;
        }

        if (targetIp == null)
        {
            WriteStatus($"No address found for: {host}");
            return;
        }

        if (mode == "ping")
            RunPingStats(host, targetIp, height);
        else
            RunTraceroute(host, targetIp, width, height);
    }

    static void RunPingStats(string host, IPAddress target, int height)
    {
        // Collect up to 10 pings and show stats
        var rtts = new List<long>();
        int sent = 0, received = 0;
        int probes = Math.Min(height - 2, 10);

        WriteRow(0, $"  Pinging {host} ({target})");
        WriteRow(1, $"  RTT(ms)  Loss%  Min/Avg/Max");

        using var ping = new Ping();
        for (int i = 0; i < probes; i++)
        {
            sent++;
            try
            {
                var reply = ping.Send(target, 2000, new byte[32]);
                if (reply.Status == IPStatus.Success)
                {
                    received++;
                    rtts.Add(reply.RoundtripTime);
                }
            }
            catch { }
            Thread.Sleep(500);
        }

        int loss = sent == 0 ? 100 : (sent - received) * 100 / sent;
        string statsLine = rtts.Count > 0
            ? $"  {rtts[^1],6}ms   {loss,3}%   {Min(rtts)}/{Avg(rtts)}/{Max(rtts)}"
            : $"  ----       {loss,3}%   ---/---/---";

        WriteRow(1, statsLine);
        WriteRow(2, $"  Sent: {sent}  Recv: {received}  Loss: {loss}%");
    }

    static void RunTraceroute(string host, IPAddress target, int width, int height)
    {
        const int maxHops = 30;
        const int probesPerHop = 3;
        const int timeout = 2000;

        WriteRow(0, $"  mtr: {host} ({target})");
        WriteRow(1, $"  Hop  Address            Avg    Loss%");

        int rowsAvailable = height - 2;
        var hops = new List<(int hop, IPAddress? addr, List<long> rtts, int sent, bool done)>();

        using var ping = new Ping();
        for (int ttl = 1; ttl <= maxHops && ttl <= rowsAvailable + 1; ttl++)
        {
            var options = new PingOptions(ttl, true);
            var rtts = new List<long>();
            int sent = 0;
            IPAddress? hopAddr = null;
            bool reachedDest = false;

            for (int probe = 0; probe < probesPerHop; probe++)
            {
                sent++;
                try
                {
                    var sw = Stopwatch.StartNew();
                    var reply = ping.Send(target, timeout, new byte[32], options);
                    sw.Stop();

                    if (reply.Address != null && !reply.Address.Equals(IPAddress.Any))
                        hopAddr = reply.Address;

                    if (reply.Status == IPStatus.TtlExpired || reply.Status == IPStatus.Success)
                    {
                        rtts.Add(reply.RoundtripTime > 0 ? reply.RoundtripTime : sw.ElapsedMilliseconds);
                        if (reply.Status == IPStatus.Success)
                        { reachedDest = true; }
                    }
                }
                catch { }
                Thread.Sleep(100);
            }

            hops.Add((ttl, hopAddr, rtts, sent, reachedDest));

            // Render this hop's row
            int loss = sent == 0 ? 100 : (sent - rtts.Count) * 100 / sent;
            string addrStr = hopAddr == null ? "* * *" : hopAddr.ToString();
            if (addrStr.Length > 18) addrStr = addrStr[..18];

            string avgStr = rtts.Count > 0 ? $"{Avg(rtts),5}ms" : "  ---  ";
            string lossStr = $"{loss,3}%";

            WriteRow(ttl, $"  {ttl,2}   {addrStr,-18} {avgStr}  {lossStr}");

            if (reachedDest) break;
        }
    }

    static void WriteRow(int relRow, string text)
    {
        int r = _anchorRow + relRow;
        int c = _anchorCol;

        // Trim to fit typical cell width
        if (text.Length > 40) text = text[..40];

        var cells = new[] { new { r, c, v = text } };
        var msg = new { type = "write", id = _activationId, cells };
        lock (_writeLock)
        {
            Console.WriteLine(JsonSerializer.Serialize(msg));
        }
    }

    static void WriteStatus(string text)
    {
        WriteRow(0, text);
    }

    static long Min(List<long> list) { long m = long.MaxValue; foreach (var v in list) if (v < m) m = v; return m; }
    static long Max(List<long> list) { long m = 0; foreach (var v in list) if (v > m) m = v; return m; }
    static long Avg(List<long> list) { if (list.Count == 0) return 0; long s = 0; foreach (var v in list) s += v; return s / list.Count; }
}
