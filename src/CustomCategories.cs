using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ItemViewer
{
    // A named group the user builds out of the ticked rows. Rows are stored as ids so the
    // category survives a restart and always maps back to the live item rows.
    internal sealed class CustomCategory
    {
        internal string Name { get; set; }
        internal List<string> Ids { get; private set; }

        internal CustomCategory(string name)
        {
            Name = name;
            Ids = new List<string>();
        }
    }

    internal static class CustomCategories
    {
        internal const string FileName = "custom-categories.txt";
        private static readonly List<CustomCategory> groups = new List<CustomCategory>();
        private static string directory;
        private static bool loading;
        private static int index;

        internal static List<CustomCategory> Groups { get { return groups; } }
        internal static int Count { get { return groups.Count; } }
        internal static int SelectedIndex { get { return groups.Count == 0 ? 0 : Math.Max(0, Math.Min(index, groups.Count - 1)); } }

        internal static CustomCategory Selected
        {
            get { return groups.Count == 0 ? null : groups[SelectedIndex]; }
        }

        internal static event EventHandler Changed;

        // True when any saved category already holds this row.
        internal static bool ContainsId(string id)
        {
            if (string.IsNullOrEmpty(id) || groups.Count == 0) return false;
            foreach (CustomCategory group in groups)
                foreach (string stored in group.Ids)
                    if (string.CompareOrdinal(stored, id) == 0) return true;
            return false;
        }

        internal static void Select(int value)
        {
            if (groups.Count == 0) { index = 0; return; }
            index = Math.Max(0, Math.Min(value, groups.Count - 1));
            EventHandler handler = Changed;
            if (handler != null) handler(null, EventArgs.Empty);
        }

        internal static CustomCategory Create(string name, IEnumerable<string> ids)
        {
            string clean = (name ?? "").Trim();
            if (clean.Length == 0) clean = "未命名分类";
            CustomCategory group = new CustomCategory(clean);
            if (ids != null)
                foreach (string id in ids)
                    if (!string.IsNullOrEmpty(id) && !group.Ids.Contains(id)) group.Ids.Add(id);
            groups.Add(group);
            index = groups.Count - 1;
            Raise();
            return group;
        }

        // Merges ids into a saved category and returns its name; duplicates are skipped.
        internal static string AddTo(int target, IEnumerable<string> ids)
        {
            if (target < 0 || target >= groups.Count) return "";
            CustomCategory group = groups[target];
            if (ids != null)
                foreach (string id in ids)
                    if (!string.IsNullOrEmpty(id) && !group.Ids.Contains(id)) group.Ids.Add(id);
            index = target;
            Raise();
            return group.Name;
        }

        internal static void Load(string dataDirectory, IDictionary<string, ItemEntry> lookup)
        {
            directory = dataDirectory;
            groups.Clear();
            index = 0;
            string path = Path.Combine(dataDirectory, FileName);
            if (File.Exists(path))
            {
                loading = true;
                try
                {
                    CustomCategory current = null;
                    foreach (string raw in File.ReadAllLines(path, Encoding.UTF8))
                    {
                        string line = raw ?? "";
                        if (line.StartsWith("cat|")) { current = new CustomCategory(line.Substring(4).Trim()); groups.Add(current); }
                        else if (line.StartsWith("item|") && current != null)
                        {
                            string id = line.Substring(5).Trim();
                            if (id.Length == 0) continue;
                            if (lookup != null && !lookup.ContainsKey(id)) continue;
                            if (!current.Ids.Contains(id)) current.Ids.Add(id);
                        }
                    }
                    // A category whose items all vanished is dropped rather than showing an empty tab.
                    groups.RemoveAll(delegate(CustomCategory group) { return group.Ids.Count == 0; });
                }
                finally { loading = false; }
            }
            index = groups.Count > 0 ? 0 : 0;
            Raise(true);
        }

        internal static void Clear()
        {
            groups.Clear();
            index = 0;
            Raise();
        }

        private static void Save()
        {
            if (loading || directory == null) return;
            try
            {
                Directory.CreateDirectory(directory);
                StringBuilder text = new StringBuilder();
                text.AppendLine("# 物品查看器 自建分类记录");
                foreach (CustomCategory group in groups)
                {
                    text.AppendLine("cat|" + group.Name);
                    foreach (string id in group.Ids) text.AppendLine("item|" + id);
                }
                File.WriteAllText(Path.Combine(directory, FileName), text.ToString(), new UTF8Encoding(false));
            }
            catch { }
        }

        private static void Raise(bool noSave = false)
        {
            if (!noSave) Save();
            EventHandler handler = Changed;
            if (handler != null) handler(null, EventArgs.Empty);
        }
    }
}
