using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Threading;
using System.Xml.Serialization;

namespace eDonkeyEgg.Core
{
    /// <summary>一条下载历史：链接、文件位置与完成后的校验信息。</summary>
    public sealed class HistoryEntry
    {
        // 注意：WinUI 的 {Binding} 只认属性，不认字段，所以这里全部用属性。
        public string Name { get; set; } = "";
        public string ProtocolText { get; set; } = "";
        public string Link { get; set; } = "";
        public string InfoHash { get; set; } = "";
        /// <summary>下载时使用的保存目录。</summary>
        public string SavePath { get; set; } = "";
        /// <summary>“打开文件所在的位置”使用的目录。</summary>
        public string Location { get; set; } = "";
        /// <summary>单文件任务的完整路径（用于在资源管理器中选中）；多文件为空。</summary>
        public string FilePath { get; set; } = "";
        public long TotalSize { get; set; }
        public DateTime CompletedAt { get; set; } = DateTime.Now;

        public string Sha1 { get; set; } = "";
        public string Md5 { get; set; } = "";
        public string Md4 { get; set; } = "";
        public bool HasEd2kMatch { get; set; }
        public bool Ed2kMatch { get; set; }

        public List<HashFileEntry> Files { get; set; } = new List<HashFileEntry>();

        /// <summary>去重键：同一个哈希 + 同一个保存目录只保留一条。</summary>
        [XmlIgnore]
        public string Key
        {
            get { return (InfoHash ?? "").ToUpperInvariant() + "|" + (SavePath ?? "").ToLowerInvariant(); }
        }

        [XmlIgnore]
        public string SizeText
        {
            get { return Format.Bytes(TotalSize); }
        }

        [XmlIgnore]
        public string TimeText
        {
            get { return CompletedAt.ToString("yyyy-MM-dd HH:mm"); }
        }

        [XmlIgnore]
        public string MetaText
        {
            get { return ProtocolText + " · " + SizeText + " · 完成于 " + TimeText; }
        }

        [XmlIgnore]
        public string LinkText
        {
            get
            {
                if (string.IsNullOrEmpty(Link)) return "（没有可用的原始链接）";
                return Format.Shorten(Link, 62);
            }
        }

        [XmlIgnore]
        public string HashText
        {
            get
            {
                if (string.IsNullOrEmpty(Sha1) && string.IsNullOrEmpty(Md5)) return "校验信息尚未生成";
                string text = "SHA1 " + Format.Shorten(Sha1, 16);
                if (!string.IsNullOrEmpty(Md5)) text += "  ·  MD5 " + Format.Shorten(Md5, 16);
                if (!string.IsNullOrEmpty(Md4)) text += "  ·  MD4 " + Format.Shorten(Md4, 16);
                return text;
            }
        }

        [XmlIgnore]
        public string FileCountText
        {
            get
            {
                if (Files == null || Files.Count <= 1) return "";
                return Files.Count + " 个文件";
            }
        }
    }

    /// <summary>下载历史仓库：把完成的任务记下来，并持久化到 history.xml。</summary>
    public sealed class HistoryService
    {
        private static readonly object Sync = new object();
        private static HistoryService _current;

        private readonly ObservableCollection<HistoryEntry> _entries = new ObservableCollection<HistoryEntry>();
        private readonly Dictionary<string, HistoryEntry> _byKey = new Dictionary<string, HistoryEntry>(StringComparer.OrdinalIgnoreCase);
        private readonly SynchronizationContext _ui;

        private HistoryService()
        {
            _ui = SynchronizationContext.Current;
            Load();
        }

        public static HistoryService Current
        {
            get
            {
                lock (Sync)
                {
                    if (_current == null) _current = new HistoryService();
                    return _current;
                }
            }
        }

        public ObservableCollection<HistoryEntry> Entries
        {
            get { return _entries; }
        }

        public static string HistoryFile
        {
            get { return Path.Combine(AppPaths.AppData, "history.xml"); }
        }

        public bool Contains(string link)
        {
            if (string.IsNullOrEmpty(link)) return false;
            string needle = link.Trim();
            foreach (HistoryEntry entry in _entries)
            {
                if (string.Equals(entry.Link, needle, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        /// <summary>任务完成后调用：写入或更新一条历史记录。</summary>
        public void Record(IDownloadTask task, DownloadHashes hashes)
        {
            if (task == null || hashes == null) return;
            HistoryEntry entry = Build(task, hashes);
            if (entry == null) return;
            Post(() => Upsert(entry));
        }

        private HistoryEntry Build(IDownloadTask task, DownloadHashes hashes)
        {
            HistoryEntry entry = new HistoryEntry();
            entry.Name = task.Name ?? "";
            entry.ProtocolText = task.ProtocolText ?? "";
            entry.TotalSize = hashes.TotalSize > 0 ? hashes.TotalSize : task.TotalSize;
            entry.CompletedAt = DateTime.Now;
            entry.Sha1 = hashes.Sha1 ?? "";
            entry.Md5 = hashes.Md5 ?? "";
            entry.Md4 = hashes.Md4 ?? "";
            entry.HasEd2kMatch = hashes.Ed2kMatch.HasValue;
            entry.Ed2kMatch = hashes.Ed2kMatch == true;
            if (hashes.Files != null)
            {
                foreach (HashFileEntry file in hashes.Files)
                {
                    entry.Files.Add(file);
                }
            }

            TorrentTask torrentTask = task as TorrentTask;
            if (torrentTask != null)
            {
                entry.InfoHash = torrentTask.InfoHash ?? "";
                entry.SavePath = torrentTask.SavePath ?? "";
                entry.Link = string.IsNullOrEmpty(torrentTask.MagnetText)
                    ? BuildMagnetLink(entry.InfoHash, entry.Name)
                    : torrentTask.MagnetText;

                if (hashes.Files != null && hashes.Files.Count == 1)
                {
                    // 单文件种子直接落在保存目录里。
                    entry.Location = entry.SavePath;
                    entry.FilePath = Combine(entry.SavePath, hashes.Files[0].RelativePath);
                }
                else
                {
                    // 多文件种子在 <保存目录>\<种子名>\ 下。
                    entry.Location = Combine(entry.SavePath, entry.Name);
                    entry.FilePath = "";
                }
                return entry;
            }

            Ed2k.Ed2kTask ed2kTask = task as Ed2k.Ed2kTask;
            if (ed2kTask != null)
            {
                entry.InfoHash = ed2kTask.Hash ?? "";
                entry.Link = ed2kTask.Link ?? "";
                entry.SavePath = ed2kTask.SavePath ?? "";
                entry.Location = ed2kTask.SavePath ?? "";
                entry.FilePath = Combine(entry.Location, entry.Name);
                return entry;
            }

            return entry;
        }

        public static string BuildMagnetLink(string infoHash, string name)
        {
            if (string.IsNullOrEmpty(infoHash)) return "";
            string link = "magnet:?xt=urn:btih:" + infoHash;
            if (!string.IsNullOrEmpty(name)) link += "&dn=" + Uri.EscapeDataString(name);
            return link;
        }

        private static string Combine(string dir, string relative)
        {
            if (string.IsNullOrEmpty(dir)) return "";
            if (string.IsNullOrEmpty(relative)) return dir;
            try
            {
                return Path.Combine(dir, relative.Replace('/', Path.DirectorySeparatorChar));
            }
            catch
            {
                return dir;
            }
        }

        private void Upsert(HistoryEntry entry)
        {
            HistoryEntry existing;
            if (_byKey.TryGetValue(entry.Key, out existing))
            {
                existing.Name = entry.Name;
                existing.ProtocolText = entry.ProtocolText;
                existing.Link = entry.Link;
                existing.Location = entry.Location;
                existing.FilePath = entry.FilePath;
                existing.TotalSize = entry.TotalSize;
                existing.Sha1 = entry.Sha1;
                existing.Md5 = entry.Md5;
                existing.Md4 = entry.Md4;
                existing.HasEd2kMatch = entry.HasEd2kMatch;
                existing.Ed2kMatch = entry.Ed2kMatch;
                existing.Files = entry.Files;
                existing.Files = entry.Files;
            }
            else
            {
                _byKey[entry.Key] = entry;
                _entries.Insert(0, entry);
            }
            Save();
        }

        public void Remove(HistoryEntry entry)
        {
            if (entry == null) return;
            Post(() =>
            {
                if (_entries.Remove(entry))
                {
                    _byKey.Remove(entry.Key);
                    Save();
                }
            });
        }

        public void Clear()
        {
            Post(() =>
            {
                _entries.Clear();
                _byKey.Clear();
                Save();
            });
        }

        private void Post(Action action)
        {
            SynchronizationContext ui = _ui;
            if (ui == null || SynchronizationContext.Current == ui)
            {
                action();
                return;
            }
            ui.Post(_ => action(), null);
        }

        private void Load()
        {
            HistoryState state = null;
            try
            {
                if (File.Exists(HistoryFile))
                {
                    using (FileStream stream = new FileStream(HistoryFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    {
                        XmlSerializer serializer = new XmlSerializer(typeof(HistoryState));
                        state = serializer.Deserialize(stream) as HistoryState;
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error("读取下载历史失败", ex);
            }
            if (state == null || state.Entries == null) return;
            foreach (HistoryEntry entry in state.Entries)
            {
                if (entry == null) continue;
                if (entry.Files == null) entry.Files = new List<HashFileEntry>();
                if (_byKey.ContainsKey(entry.Key)) continue;
                _byKey[entry.Key] = entry;
                _entries.Add(entry);
            }
        }

        private void Save()
        {
            try
            {
                AppPaths.Ensure();
                HistoryState state = new HistoryState();
                state.Entries.AddRange(_entries);
                string tmp = HistoryFile + ".tmp";
                using (FileStream stream = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    XmlSerializer serializer = new XmlSerializer(typeof(HistoryState));
                    serializer.Serialize(stream, state);
                }
                if (File.Exists(HistoryFile)) File.Delete(HistoryFile);
                File.Move(tmp, HistoryFile);
            }
            catch (Exception ex)
            {
                Log.Error("保存下载历史失败", ex);
            }
        }

        public int Count
        {
            get { return _entries.Count; }
        }
    }

    [XmlRoot("eDonkeyEggHistory")]
    public sealed class HistoryState
    {
        [XmlElement("entry")]
        public List<HistoryEntry> Entries = new List<HistoryEntry>();
    }
}
