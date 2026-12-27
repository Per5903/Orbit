using System;
using System.IO;
using System.Text;

partial class Orbit {
    void EvidenceTests() {
        string folder = Path.Combine(Path.GetTempPath(), "Orbit-Evidence-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        const string place = "1537690962";
        const string stamp = "2026-01-02T03:04:05.001Z,0.12,bc1,6 ";
        const string join = stamp + "[FLog::GameJoinLoadTime] Report game_join_loadtime: placeid:" + place + ", join_time:0.1, universeid:0,\r\n";
        const string accept = stamp + "[DFLog::NetworkClient] Connection accepted from example\n";
        const string lost = stamp + "[FLog::Network] Client has been disconnected with reason: ";
        const string prefix = "0.751.0.1234567_20260102T030405Z_Player_";
        string primary = Path.Combine(folder, prefix + "0A000_last.log");
        string second = Path.Combine(folder, prefix + "4567abcd_last.log");
        string extra = Path.Combine(folder, prefix + "0123abcd_4567abcd_last.log");
        DateTime start = new DateTime(2026, 1, 2, 3, 4, 0, DateTimeKind.Utc);
        DateTime now = start.AddSeconds(10), later = start.AddSeconds(45);
        string key = "1234-" + start.Ticks;
        var utf8 = new UTF8Encoding(false);
        Func<PlayerEvidence> fresh = () => new PlayerEvidence(key, place, folder);
        Action<string, string, double> write = (path, data, seconds) => {
            File.WriteAllText(path, data, utf8);
            File.SetCreationTimeUtc(path, start.AddSeconds(seconds));
        };
        try {
            Check(new PlayerEvidence("1234", place, folder).Uncertain && new PlayerEvidence(key, "", folder).Uncertain,
                "Reject a PID without birth time or a missing place");
            var absent = new PlayerEvidence(key, place, Path.Combine(folder, "missing"));
            absent.Poll(now);
            Check(!absent.Connected && !absent.Uncertain, "Wait for the log directory to appear");
            absent.Poll(later);
            Check(!absent.Connected && absent.Uncertain, "Time out if there is no log directory");
            write(extra, join + accept, 5);
            write(primary, join + accept, -0.501);
            write(second, join + accept, 25);
            var e = fresh();
            e.Poll(now);
            Check(!e.Uncertain && !e.Connected, "Wait for a new single-suffix Player log");
            e.Poll(later);
            Check(e.Uncertain && !e.Connected, "No success outside the exact creation interval");
            write(primary, join + accept, 12);
            e = fresh();
            e.Poll(now);
            Check(!e.Connected && !e.Uncertain, "Ignore a future log until its creation time");
            e.Poll(later);
            Check(e.Connected && !e.Uncertain, "Find events written before window observation");
            e = fresh();
            using (var locked = File.Open(primary, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) {
                e.Poll(start.AddSeconds(19));
                Check(!e.Uncertain && !e.Connected, "Wait for a temporarily locked new log");
            }
            e.Poll(start.AddSeconds(21));
            Check(e.Connected, "Read status after the initial lock is released");

            write(primary, accept + join, 5);
            e = fresh();
            e.Poll(now);
            Check(!e.Connected, "An acceptance preceding the join is insufficient");
            byte[] data = utf8.GetBytes("☃\r\n" + accept);
            using (var writer = new FileStream(primary, FileMode.Append, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete)) {
                writer.Write(data, 0, 1);
                writer.Flush();
                e.Poll(now);
                writer.Write(data, 1, data.Length - 2);
                writer.Flush();
                e.Poll(now);
                Check(!e.Connected, "Wait for the complete record across a split UTF-8 character");
                writer.WriteByte(10);
                writer.Flush();
                e.Poll(now);
                e.Poll(now);
                Check(e.Connected && !e.Lost, "Read an actively written file incrementally without replaying the join");
            }
            File.AppendAllText(primary, lost + "This game has been disconnected because you have joined a game from another device\n", utf8);
            e.Poll(later);
            File.AppendAllText(primary, join + accept, utf8);
            e.Poll(later);
            Check(e.Lost && e.Duplicate && !e.Connected, "A duplicate-device disconnect ends the process observation");

            write(primary, join + accept + lost + "network error\n", 5);
            e = fresh();
            e.Poll(now);
            Check(e.Lost && !e.Duplicate && !e.Connected, "Generic disconnection overrides success within a poll");
            write(primary, join + accept, 5);
            using (var large = new StreamWriter(primary, true, utf8)) {
                string filler = new string('x', 8191) + "\n";
                for (int i = 0; i < 256; i++) large.Write(filler);
                large.Write(lost + "test\n");
            }
            e = fresh();
            e.Poll(now);
            Check(!e.Connected && !e.Uncertain, "Do not confirm before reading all pending events");
            e.Poll(now);
            Check(!e.Connected && e.Lost, "Detect disconnection at the end of a large log");
            write(primary, join.Replace(place, place + "1") + accept, 5);
            e = fresh();
            e.Poll(now);
            Check(!e.Connected && e.Uncertain, "Require a complete exact place ID");
            write(primary, join + accept + join + accept, 5);
            e = fresh();
            e.Poll(now);
            Check(!e.Connected && e.Uncertain, "A second join in the same process is ambiguous");
            write(primary, "[FLog::Output] " + join + "[FLog::Output] " + accept, 5);
            e = fresh();
            e.Poll(now);
            Check(!e.Connected, "Output quoting status markers cannot confirm a game");
            write(primary, new string('x', 65512) + "\n" + join + accept, -0.5);
            e = fresh();
            e.Poll(now);
            Check(e.Connected, "Accept the lower bound and read a status spanning two buffers");
            write(second, join + accept, 15);
            e.Poll(later);
            Check(e.Uncertain && !e.Connected, "A later competing file at the upper bound revokes success");
            File.Delete(second);
            e.Poll(later);
            Check(e.Uncertain && !e.Connected, "Ambiguous evidence cannot recover by losing a candidate");
            e = fresh();
            e.Poll(later);
            File.WriteAllText(primary, "", utf8);
            e.Poll(later);
            Check(e.Uncertain && !e.Connected, "A truncated log invalidates a previous connection");
            write(primary, stamp + "[FLog::HttpError] https://cdn.roblox.com/files HTTP 429\n" +
                stamp + "[FLog::HttpError] https://auth.roblox.com/test?id=429 status:200\n", 5);
            e = fresh();
            e.Poll(now);
            Check(!e.RateLimited, "Unrelated HTTP errors and incidental numbers are not authentication limits");
            File.AppendAllText(primary, stamp + "[FLog::HttpError] https://auth.roblox.com/test status:429\n", utf8);
            e.Poll(now);
            Check(e.RateLimited && !e.Connected, "Recognize an explicit authentication HTTP 429");
        } finally {
            File.Delete(primary);
            File.Delete(second);
            File.Delete(extra);
            Directory.Delete(folder);
        }
    }
}
