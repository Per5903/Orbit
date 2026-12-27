using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

// One instance per newly observed Player process. Its log has no PID field:
// keep checking uniqueness until the entire creation interval has passed.
sealed class PlayerEvidence {
    const string Join = "[FLog::GameJoinLoadTime] Report game_join_loadtime: placeid:";
    const string Accept = "[DFLog::NetworkClient] Connection accepted from ";
    const string Disconnect = "Client has been disconnected";
    static readonly Regex PlayerName = new Regex(
        @"^[0-9]+(?:\.[0-9]+){3}_[0-9]{8}T[0-9]{6}Z_Player_(?:[0-9a-fA-F]{5}|[0-9a-fA-F]{8})_last\.log\z");
    static readonly Regex Http429 = new Regex(
        @"\b(?:HTTP(?:/[0-9.]+)?|(?:http[ _-]?)?status(?:[ _-]?code)?)(?:\s*[:=]\s*|\s+)429\b",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    static readonly Regex AuthRequest = new Regex(
        @"(?:^|[\s=(])https://auth\.roblox\.com/", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    readonly string folder, parent, expectedJoin;
    readonly long earliest, latest, deadline;
    string file;
    byte[] buffer;
    long created, offset;
    bool sealedWindow, joined, accepted;
    public bool Connected { get; private set; }
    public bool ConfirmedForStatistics { get {return Connected&&sealedWindow&&!Uncertain&&!Lost&&!RateLimited;} }
    public bool Lost { get; private set; }
    public bool Duplicate { get; private set; }
    public bool RateLimited { get; private set; }
    public bool Uncertain { get; private set; }

    public PlayerEvidence(string processKey, string expectedPlace)
        : this(processKey, expectedPlace, Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roblox", "logs")) {}

    internal PlayerEvidence(string processKey, string expectedPlace, string directory) {
        folder = directory;
        var key = (processKey ?? "").Split('-');
        int pid;
        long start;
        if (key.Length != 2 || !Int32.TryParse(key[0], NumberStyles.None, CultureInfo.InvariantCulture, out pid) || pid <= 0 ||
            !Int64.TryParse(key[1], NumberStyles.None, CultureInfo.InvariantCulture, out start) ||
            start <= 0 || start > DateTime.MaxValue.Ticks || !Path.IsPathRooted(folder) ||
            !Regex.IsMatch(expectedPlace ?? "", @"^[1-9][0-9]{0,18}\z")) {
            Uncertain = true;
            return;
        }
        earliest = start - TimeSpan.TicksPerSecond / 2;
        parent = Path.GetDirectoryName(folder);
        // A later process can start at +25s. Allow a slow file open until +30s,
        // but never attribute the next launch's log to this process.
        latest = start + 15 * TimeSpan.TicksPerSecond;
        deadline = start + 30 * TimeSpan.TicksPerSecond;
        expectedJoin = Join + expectedPlace + ",";
    }

    public void Poll() { Poll(DateTime.UtcNow); }

    internal void Poll(DateTime now) {
        if (Uncertain || Lost || RateLimited) return;
        Connected = false;
        try {
            if ((parent != null && (File.GetAttributes(parent) & FileAttributes.ReparsePoint) != 0) ||
                (File.GetAttributes(folder) & FileAttributes.ReparsePoint) != 0) {
                Uncertain = true;
                return;
            }
            if (!sealedWindow && !SelectFile(now.Ticks)) return;
            var info = new FileInfo(file);
            if (info.CreationTimeUtc.Ticks != created || (info.Attributes & FileAttributes.ReparsePoint) != 0) {
                Uncertain = true;
                return;
            }
            bool caughtUp = true;
            using (var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) {
                if (stream.Length < offset) { Uncertain = true; return; }
                if (stream.Length > offset) {
                    if (buffer == null) buffer = new byte[65536];
                    try { caughtUp = ReadEvents(stream, buffer); }
                    finally { Array.Clear(buffer, 0, buffer.Length); }
                }
            }
            Connected = caughtUp && accepted && !Uncertain && !Lost && !RateLimited;
        } catch (IOException) {
            // A new log may still be locked by the writer or its folder may not exist yet.
            Uncertain = accepted || now.Ticks >= deadline;
        } catch (UnauthorizedAccessException) { Uncertain = true; }
          catch (System.Security.SecurityException) { Uncertain = true; }
    }

    bool SelectFile(long now) {
        FileInfo candidate = null;
        foreach (var item in new DirectoryInfo(folder).EnumerateFiles("*_Player_*_last.log")) {
            long born = item.CreationTimeUtc.Ticks;
            if (born < earliest || born > latest || born > now || !PlayerName.IsMatch(item.Name)) continue;
            if (candidate != null) { Uncertain = true; return false; }
            candidate = item;
        }
        if (candidate == null) {
            Uncertain = file != null || now >= deadline;
            return false;
        }
        if (file != null && (file != candidate.FullName || created != candidate.CreationTimeUtc.Ticks)) {
            Uncertain = true;
            return false;
        }
        file = candidate.FullName;
        created = candidate.CreationTimeUtc.Ticks;
        sealedWindow = now >= latest;
        return true;
    }

    // Keep only the byte offset after the last LF. Incomplete UTF-8 is reread
    // on the next poll. No log records, network addresses or URLs are retained.
    bool ReadEvents(FileStream stream, byte[] bytes) {
        // Bound each pass on the UI timer. Don't publish success with a backlog.
        long limit = Math.Min(stream.Length, offset + 2 * 1024 * 1024);
        while (offset < limit) {
            stream.Position = offset;
            int count = stream.Read(bytes, 0, (int)Math.Min(bytes.Length, limit - offset));
            bool last = offset + count == limit;
            int start = 0;
            while (start < count) {
                int lf = Array.IndexOf(bytes, (byte)'\n', start, count - start);
                if (lf < 0) break;
                Observe(bytes, start, lf);
                if (Uncertain || Lost) return false;
                start = lf + 1;
            }
            offset += start;
            if (start == 0 && count == bytes.Length) { Uncertain = true; return false; }
            if (last) break;
            if (start == 0) return false;
        }
        return stream.Length == limit;
    }

    static bool At(byte[] bytes, int pos, int end, string marker) {
        if (pos + marker.Length > end) return false;
        for (int i = 0; i < marker.Length; i++)
            if (bytes[pos + i] != marker[i]) return false;
        return true;
    }

    static bool ContainsMarker(byte[] bytes, int pos, int end, string marker) {
        while (pos < end) {
            pos = Array.IndexOf(bytes, (byte)marker[0], pos, end - pos);
            if (pos < 0) break;
            if (At(bytes, pos, end, marker)) return true;
            pos++;
        }
        return false;
    }

    void Observe(byte[] bytes, int start, int end) {
        if (ContainsMarker(bytes, start, end, Disconnect)) {
            Lost = true;
            Duplicate = ContainsMarker(bytes, start, end, "joined a game from another device");
            return;
        }
        int tag = Array.IndexOf(bytes, (byte)'[', start, end - start);
        if (tag < 0) return;
        // Only the first channel is authoritative. Output can quote status text.
        if (At(bytes, tag, end, Join)) {
            if (joined || !At(bytes, tag, end, expectedJoin)) Uncertain = true;
            else joined = true;
        } else if (At(bytes, tag, end, Accept)) {
            if (joined) accepted = true;
        } else if ((At(bytes, tag, end, "[FLog::HttpError]") || At(bytes, tag, end, "[FLog::Authentication]")) &&
                   ContainsMarker(bytes, tag, end, "429")) {
            string status = Encoding.UTF8.GetString(bytes, tag, end - tag);
            if (Http429.IsMatch(status) && (At(bytes, tag, end, "[FLog::Authentication]") || AuthRequest.IsMatch(status)))
                RateLimited = true;
        }
    }
}
