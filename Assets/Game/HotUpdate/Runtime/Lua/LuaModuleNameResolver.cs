using System;
using System.Collections.Generic;
using System.IO;

namespace Game.HotUpdate
{
    /// <summary>
    /// 将 Addressables 地址转换为稳定 Lua 模块名，例如 lua/framework/event → Framework.Event。
    /// </summary>
    public sealed class LuaModuleNameResolver
    {
        private const string AddressPrefix = "lua/";
        private const string AssetPathPrefix = "Assets/Game/HotUpdate/Lua/";

        public bool TryResolve(string address, out string moduleName, out string error)
        {
            moduleName = string.Empty;
            error = string.Empty;
            if (string.IsNullOrWhiteSpace(address))
            {
                error = "Lua Addressables address is empty.";
                return false;
            }

            string normalized = address.Trim().Replace('\\', '/');
            if (normalized.StartsWith(AddressPrefix, StringComparison.OrdinalIgnoreCase))
            {
                normalized = normalized.Substring(AddressPrefix.Length);
            }
            else if (normalized.StartsWith(AssetPathPrefix, StringComparison.OrdinalIgnoreCase))
            {
                normalized = normalized.Substring(AssetPathPrefix.Length);
            }

            normalized = RemoveKnownExtensions(normalized);
            string[] segments = normalized.Split('/');
            List<string> moduleSegments = new List<string>(segments.Length);
            foreach (string segment in segments)
            {
                if (!IsValidSegment(segment))
                {
                    error = $"Lua address '{address}' contains invalid module segment '{segment}'.";
                    return false;
                }

                moduleSegments.Add(UppercaseFirst(segment));
            }

            moduleName = string.Join(".", moduleSegments);
            return !string.IsNullOrEmpty(moduleName);
        }

        public string NormalizeRequestedModule(string moduleName)
        {
            if (string.IsNullOrWhiteSpace(moduleName))
            {
                return string.Empty;
            }

            string normalized = RemoveKnownExtensions(moduleName.Trim().Replace('\\', '/'));
            string[] segments = normalized.Replace('/', '.').Split('.');
            for (int index = 0; index < segments.Length; index++)
            {
                if (!IsValidSegment(segments[index]))
                {
                    return string.Empty;
                }

                segments[index] = UppercaseFirst(segments[index]);
            }

            return string.Join(".", segments);
        }

        private static string RemoveKnownExtensions(string value)
        {
            string extension = Path.GetExtension(value);
            while (string.Equals(extension, ".lua", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(extension, ".txt", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(extension, ".bytes", StringComparison.OrdinalIgnoreCase))
            {
                value = value.Substring(0, value.Length - extension.Length);
                extension = Path.GetExtension(value);
            }

            return value;
        }

        private static bool IsValidSegment(string segment)
        {
            if (string.IsNullOrWhiteSpace(segment) || segment == "." || segment == "..")
            {
                return false;
            }

            foreach (char character in segment)
            {
                if (!char.IsLetterOrDigit(character) && character != '_')
                {
                    return false;
                }
            }

            return true;
        }

        private static string UppercaseFirst(string value)
        {
            if (string.IsNullOrEmpty(value) || char.IsUpper(value[0]))
            {
                return value;
            }

            return char.ToUpperInvariant(value[0]) + value.Substring(1);
        }
    }
}
