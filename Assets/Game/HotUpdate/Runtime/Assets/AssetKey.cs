using System;

namespace Game.HotUpdate
{
    /// <summary>以 Address + Unity 类型唯一标识一个缓存资源。</summary>
    public readonly struct AssetKey : IEquatable<AssetKey>
    {
        public AssetKey(string address, Type assetType)
        {
            Address = address?.Trim() ?? string.Empty;
            AssetType = assetType ?? throw new ArgumentNullException(nameof(assetType));
        }

        public string Address { get; }
        public Type AssetType { get; }

        public bool Equals(AssetKey other)
        {
            return string.Equals(Address, other.Address, StringComparison.Ordinal) && AssetType == other.AssetType;
        }

        public override bool Equals(object obj)
        {
            return obj is AssetKey other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (StringComparer.Ordinal.GetHashCode(Address) * 397) ^ AssetType.GetHashCode();
            }
        }

        public override string ToString()
        {
            return $"{Address} ({AssetType.Name})";
        }
    }
}

