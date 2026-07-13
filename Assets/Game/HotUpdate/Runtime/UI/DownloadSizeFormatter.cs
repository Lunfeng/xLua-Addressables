namespace Game.HotUpdate
{
    /// <summary>以易读单位显示下载字节数。</summary>
    public static class DownloadSizeFormatter
    {
        private static readonly string[] Units = { "B", "KB", "MB", "GB", "TB" };

        public static string Format(long bytes)
        {
            double value = bytes < 0 ? 0 : bytes;
            int unitIndex = 0;
            while (value >= 1024d && unitIndex < Units.Length - 1)
            {
                value /= 1024d;
                unitIndex++;
            }

            return unitIndex == 0
                ? $"{value:0} {Units[unitIndex]}"
                : $"{value:0.##} {Units[unitIndex]}";
        }
    }
}

