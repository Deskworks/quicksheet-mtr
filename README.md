# quicksheet-mtr

A [QuickSheet](https://github.com/cemheren/QuickSheet) extension that traces the network route to a host — like `mtr`/`traceroute` — showing per-hop RTT, packet loss, and route details directly on your desktop wallpaper.

## Usage

In any cell, type a `mtr:` prefix:

| Cell value | Output |
|---|---|
| `mtr: 8.8.8.8` | Full route trace to 8.8.8.8 — hop#, IP, avg RTT, loss% |
| `mtr: google.com` | Route trace by hostname (auto-resolves) |
| `mtr: ping 1.1.1.1` | Ping stats only — RTT min/avg/max + loss% |
| `mtr: ping github.com` | Ping stats for github.com |

## Output format

**Route mode** (`mtr: <host>`):
```
  mtr: google.com (142.250.80.46)
  Hop  Address            Avg    Loss%
   1   192.168.1.1        1ms    0%
   2   10.0.0.1           5ms    0%
   3   * * *              ---    100%
   4   142.250.80.46      12ms   0%
```

**Ping mode** (`mtr: ping <host>`):
```
  Pinging 8.8.8.8 (8.8.8.8)
  RTT(ms)  Loss%  Min/Avg/Max
    8ms    0%   6/8/11
  Sent: 10  Recv: 10  Loss: 0%
```

## Installation

```
ext: github:Deskworks/quicksheet-mtr
```

Or manually in QuickSheet: type `ext: github:Deskworks/quicksheet-mtr` in any cell.

## Requirements

- [QuickSheet](https://github.com/cemheren/QuickSheet) v0.20.0+
- .NET 9 SDK
- Network access (ICMP may need elevated permissions on some systems)

## Notes

- Route tracing uses ICMP TTL expiry — may require administrator/root on some systems
- Ping mode uses .NET BCL `System.Net.NetworkInformation.Ping` (cross-platform)
- Results are cached for 30 seconds (controlled by `refresh_interval` in manifest)
- Timeout per hop: 2 seconds; 3 probes per hop

## Related extensions

- [quicksheet-dns](https://github.com/Deskworks/quicksheet-dns) — DNS record lookup
- [quicksheet-ssl](https://github.com/Deskworks/quicksheet-ssl) — SSL certificate expiry checker
- [quicksheet-portck](https://github.com/Deskworks/quicksheet-portck) — TCP port health checker
- [quicksheet-whois](https://github.com/Deskworks/quicksheet-whois) — WHOIS domain/IP lookup
- [quicksheet-ipinfo](https://github.com/Deskworks/quicksheet-ipinfo) — IP geolocation & ISP info

---

Part of the [QuickSheet](https://github.com/cemheren/QuickSheet) extension ecosystem.
