using System.Collections.Generic;
using UnityEngine.AddressableAssets.ResourceLocators;

namespace Game.HotUpdate
{
    /// <summary>
    /// 保存 Catalog 更新摘要。Locator 由 Addressables 全局系统持有，不保存操作句柄。
    /// </summary>
    public sealed class CatalogUpdateResult
    {
        public bool UsedExistingCatalog { get; set; }
        public List<string> UpdatedCatalogIds { get; } = new List<string>();
        public List<IResourceLocator> UpdatedLocators { get; } = new List<IResourceLocator>();
    }
}

