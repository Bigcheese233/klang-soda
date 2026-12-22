using Klang_WinUI.Models;
using Klang_WinUI.Services;
using Klang_WinUI.Services.Cloud;

int checks = 0;
void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException(name);
    Console.WriteLine($"PASS {++checks}  {name}");
}

static TrackItem Song(int id, string source = "soda") => new(source, id.ToString());
var snapshot = new OnlineQueueSnapshot();
var pending = new TaskCompletionSource<List<TrackItem>>(TaskCreationOptions.RunContinuationsAsynchronously);
int requests = 0;
var queue = new SodaFeedQueue(new("fresh", "新鲜模式"), (_, history, batch, _) =>
{
    requests++;
    if (batch == 1) return pending.Task;
    Check(history.SequenceEqual(["1"]), "played IDs stay unique");
    return Task.FromResult<List<TrackItem>>([Song(2), Song(3)]);
});
var warm = queue.LoadMoreAsync(default);
var next = queue.LoadMoreAsync(default);
pending.SetResult([Song(1), Song(1), Song(2)]);
Check(await warm && await next && requests == 1, "overlapping warm-up and next share one batch");
var tracks = queue.Tracks;
Check(tracks.Count == 2, "ignore duplicates within batch");
var initial = snapshot.Capture(tracks, tracks[0]);
Check(ReferenceEquals(initial, snapshot.Capture(tracks, tracks[1])), "reuse unchanged snapshot");
queue.MarkPlayed(tracks[0]);
queue.MarkPlayed(tracks[0]);
await queue.LoadMoreAsync(default);
var saved = snapshot.Capture(tracks, tracks[2]);
Check(saved.Select(s => s.CloudId).SequenceEqual(["1", "2", "3"]), "include later batch in playback order");
Check(initial.Count == 2, "previous snapshot unchanged during saves");
var local = new TrackItem("", "");
tracks.Add(local);
tracks.Add(Song(3, "qqmusic"));
saved = snapshot.Capture(tracks, tracks[^1]);
Check(saved.Count == 4 && saved[^1].Source == "qqmusic", "skip local entries, preserve source");
var large = Enumerable.Range(1, 2200).Select(i => Song(i)).ToList();
Check(snapshot.Capture(large, large[0]).Count == 1000, "cap saved songs");
Check(snapshot.Capture(large, large[^1])[^1].CloudId == "2200", "move window to last song");
Check(snapshot.Capture(large, large[0])[0].CloudId == "1", "move window back");
Check(snapshot.Capture(large, Song(4000)) is [{CloudId: "4000"}], "save a song outside queue");
Check(snapshot.Capture(large, local).Count == 0, "clear on local playback");

using var cancel = new CancellationTokenSource();
var interrupted = new SodaFeedQueue(queue.Mode, (_, _, batch, _) =>
{
    Check(batch == 1, "cancelled fetch does not consume batch number");
    cancel.Cancel();
    return Task.FromResult<List<TrackItem>>([Song(7)]);
});
try
{
    await interrupted.LoadMoreAsync(cancel.Token);
    throw new Exception("Expected cancellation");
}
catch (OperationCanceledException) { Check(interrupted.Tracks.Count == 0, "discard cancelled response"); }
Check(await interrupted.LoadMoreAsync(default), "retry after cancellation");
Console.WriteLine($"{checks} checks passed");

// Minimal data contracts for running the queue logic without WinUI or a cloud account.
namespace Klang_WinUI.Models
{
    public record TrackItem(string CloudSource, string CloudId)
    {
        public string SodaId => CloudSource == "soda" ? CloudId : "";
        public bool IsOnline => CloudId.Length > 0;
    }
}

namespace Klang_WinUI.Services.Cloud
{
    internal record OnlineTrackSnapshot(string Source, string CloudId);
    internal static class CloudSources
    {
        public const string NeteaseKey = "netease";
        public static OnlineTrackSnapshot ToSnapshot(TrackItem t) => new(t.CloudSource, t.CloudId);
    }
}
