using Klang_WinUI.Models;

namespace Klang_WinUI.Services.Cloud;

/// <summary>保存可恢复的云端队列。汽水模式与私人 FM 会在原 List 上追加歌曲。</summary>
internal sealed class OnlineQueueSnapshot
{
    private const int Limit = 1000;
    private List<TrackItem>? _queue;
    private int _count;
    private List<OnlineTrackSnapshot> _saved = [];

    public List<OnlineTrackSnapshot> Capture(List<TrackItem> queue, TrackItem current)
    {
        if (!current.IsOnline)
        {
            _queue = null;
            if (_saved.Count > 0) _saved = [];
            return _saved;
        }

        // 长队列只保存一段。切到这段以外的歌时，即使列表没换也必须重建。
        var source = string.IsNullOrEmpty(current.CloudSource) ? CloudSources.NeteaseKey : current.CloudSource;
        if (ReferenceEquals(queue, _queue) && queue.Count == _count &&
            _saved.Any(s => s.Source == source && s.CloudId == current.CloudId))
            return _saved;

        var online = queue.Where(t => t.IsOnline).ToList();
        int index = online.IndexOf(current);
        _queue = index < 0 ? null : queue;
        _count = queue.Count;
        if (index < 0) online = [current];
        else if (online.Count > Limit)
        {
            int start = Math.Clamp(index - Limit / 2, 0, online.Count - Limit);
            online = online.GetRange(start, Limit);
        }
        return _saved = online.Select(CloudSources.ToSnapshot).ToList();
    }
}
