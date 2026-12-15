using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Text;

namespace ItemViewer
{
    // One shared temp list for the whole app. Rows always go in as single items, so adding
    // a whole category lands as N separate lines instead of a collapsed group. The list is
    // written to temp-list.txt after every change and read back on the next start.
    internal static class ItemCart
    {
        internal const string FileName = "temp-list.txt";
        private static readonly ObservableCollection<ItemEntry> rows = new ObservableCollection<ItemEntry>();
        private static string directory;
        private static bool loading;

        internal static ObservableCollection<ItemEntry> Rows { get { return rows; } }

        internal static event EventHandler Changed;

        internal static int Count { get { return rows.Count; } }

        internal static bool Contains(string id)
        {
            if (id == null) return false;
            foreach (ItemEntry row in rows) if (string.CompareOrdinal(row.Id, id) == 0) return true;
            return false;
        }

        // Returns true when a new line was added; an already listed item is left alone.
        internal static bool Add(ItemEntry entry)
        {
            if (entry == null) return false;
            entry.InCart = true;
            if (Contains(entry.Id)) return false;
            rows.Add(entry);
            Raise();
            return true;
        }

        internal static int AddRange(IEnumerable<ItemEntry> entries)
        {
            if (entries == null) return 0;
            int added = 0;
            foreach (ItemEntry entry in entries)
            {
                if (entry == null) continue;
                entry.InCart = true;
                if (Contains(entry.Id)) continue;
                rows.Add(entry);
                added++;
            }
            if (added > 0) Raise();
            return added;
        }

        internal static bool Remove(ItemEntry entry)
        {
            if (entry == null) return false;
            bool removed = rows.Remove(entry);
            entry.InCart = false;
            if (removed) Raise();
            return removed;
        }

        internal static void Clear()
        {
            foreach (ItemEntry row in rows) row.InCart = false;
            rows.Clear();
            Raise();
        }

        // Reads the saved list; ids that no longer exist in the data are skipped.
        internal static void Load(string dataDirectory, IDictionary<string, ItemEntry> lookup)
        {
            directory = dataDirectory;
            rows.Clear();
            string path = Path.Combine(dataDirectory, FileName);
            if (File.Exists(path) && lookup != null)
            {
                loading = true;
                try
                {
                    foreach (string line in File.ReadAllLines(path, Encoding.UTF8))
                    {
                        string id = (line ?? "").Trim();
                        if (id.Length == 0 || id.StartsWith("#")) continue;
                        ItemEntry entry;
                        if (!lookup.TryGetValue(id, out entry) || entry == null) continue;
                        entry.InCart = true;
                        if (!Contains(entry.Id)) rows.Add(entry);
                    }
                }
                finally { loading = false; }
            }
            Raise(true);
        }

        private static void Save()
        {
            if (loading || directory == null) return;
            try
            {
                Directory.CreateDirectory(directory);
                StringBuilder text = new StringBuilder();
                text.AppendLine("# 物品查看器 临时列表记录");
                foreach (ItemEntry entry in rows) text.AppendLine(entry.Id);
                File.WriteAllText(Path.Combine(directory, FileName), text.ToString(), new UTF8Encoding(false));
            }
            catch { /* a read only profile must never break the list itself */ }
        }

        private static void Raise(bool noSave = false)
        {
            if (!noSave) Save();
            EventHandler handler = Changed;
            if (handler != null) handler(null, EventArgs.Empty);
        }
    }
}
