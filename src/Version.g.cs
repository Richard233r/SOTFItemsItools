namespace ItemViewer
{
    internal static class AppVersion
    {
        internal const string Number = "15";
        internal static string Label(bool english) { return (english ? "Item Viewer v" : "物品查看器 v") + Number; }
        internal static string Label(string language) { return Label(language == "en-US"); }
    }
}