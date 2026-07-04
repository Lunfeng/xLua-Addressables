using System;

namespace Game.HotUpdate
{
    /// <summary>
    /// 比较数字版本号，并允许 maxAppVersion 使用 x 通配符，例如 1.2.x。
    /// </summary>
    public sealed class VersionComparer
    {
        private const int ComponentCount = 4;

        public bool IsInRange(string current, string minimum, string maximum, out string error)
        {
            error = string.Empty;
            if (!TryParse(current, false, out int[] currentParts))
            {
                error = $"Invalid current app version: '{current}'.";
                return false;
            }

            if (!TryParse(minimum, false, out int[] minimumParts))
            {
                error = $"Invalid minAppVersion: '{minimum}'.";
                return false;
            }

            if (!TryParse(maximum, true, out int[] maximumParts))
            {
                error = $"Invalid maxAppVersion: '{maximum}'.";
                return false;
            }

            return Compare(currentParts, minimumParts) >= 0 && Compare(currentParts, maximumParts) <= 0;
        }

        public bool IsValidVersion(string value, bool allowWildcard)
        {
            return TryParse(value, allowWildcard, out _);
        }

        private static bool TryParse(string value, bool allowWildcard, out int[] parts)
        {
            parts = null;
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            // 忽略常见的预发布和构建后缀，兼容 1.2.3-beta+10。
            string core = value.Trim().Split('-', '+')[0];
            string[] tokens = core.Split('.');
            if (tokens.Length == 0 || tokens.Length > ComponentCount)
            {
                return false;
            }

            parts = new int[ComponentCount];
            for (int index = 0; index < ComponentCount; index++)
            {
                if (index >= tokens.Length)
                {
                    parts[index] = 0;
                    continue;
                }

                string token = tokens[index];
                if (allowWildcard && string.Equals(token, "x", StringComparison.OrdinalIgnoreCase))
                {
                    parts[index] = int.MaxValue;
                    continue;
                }

                if (!int.TryParse(token, out parts[index]) || parts[index] < 0)
                {
                    parts = null;
                    return false;
                }
            }

            return true;
        }

        private static int Compare(int[] left, int[] right)
        {
            for (int index = 0; index < ComponentCount; index++)
            {
                int comparison = left[index].CompareTo(right[index]);
                if (comparison != 0)
                {
                    return comparison;
                }
            }

            return 0;
        }
    }
}
