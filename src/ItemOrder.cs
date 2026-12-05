using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace ItemViewer
{
    // Custom arrangement memory. Every save appends one plain text line to item-order.log and the
    // last line is read back on the next start, so the arrangement survives restarts.
    internal sealed class ItemOrder
    {
        internal const string FileName = "item-order.log";
        private readonly string path;
        private readonly Dictionary<string, int> ranks = new Dictionary<string, int>(StringComparer.Ordinal);
        private int saves;

        internal ItemOrder(string directory)
        {
            path = Path.Combine(directory ?? "", FileName);
            Load();
        }

        internal string LogPath { get { return path; } }
        internal int SaveCount { get { return saves; } }
        internal int RankedCount { get { return ranks.Count; } }

        internal void Load()
        {
            ranks.Clear();
            saves = 0;
            if (!File.Exists(path)) return;
            string last = null;
            foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
            {
                if (string.IsNullOrWhiteSpace(line) || line.StartsWith("#", StringComparison.Ordinal)) continue;
                last = line;
                saves++;
            }
            if (last == null) return;
            int bar = last.LastIndexOf('|');
            if (bar < 0) return;
            string[] ids = last.Substring(bar + 1).Split(new char[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < ids.Length; i++)
            {
                string id = ids[i].Trim();
                if (id.Length != 0) ranks[id] = i;
            }
        }

        // Rows without a stored rank keep their natural id order behind the arranged ones.
        internal int RankOf(string id)
        {
            int rank;
            return ranks.TryGetValue(id ?? "", out rank) ? rank : int.MaxValue;
        }

        internal void Save(IEnumerable<ItemEntry> ordered)
        {
            List<string> ids = new List<string>();
            foreach (ItemEntry entry in ordered) ids.Add(entry.Id);
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            StringBuilder text = new StringBuilder();
            if (!File.Exists(path)) text.AppendLine("# 物品查看器 · 自定义排列记录 / custom arrangement log");
            text.AppendLine(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " | " + string.Join(",", ids.ToArray()));
            File.AppendAllText(path, text.ToString(), new UTF8Encoding(false));
            saves++;
            for (int i = 0; i < ids.Count; i++) ranks[ids[i]] = i;
        }
    }
}
