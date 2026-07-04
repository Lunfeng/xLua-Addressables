using System.Collections.Generic;

namespace Game.HotUpdate
{
    /// <summary>
    /// 保存 Catalog 检查结果，使 CheckCatalog 与 UpdateCatalog 两个状态之间无需共享操作句柄。
    /// </summary>
    public sealed class CatalogUpdatePlan
    {
        public bool CheckCompleted { get; set; }
        public bool IsMandatory { get; set; }
        public bool UseExistingCatalog { get; set; }
        public bool UpdateCompleted { get; set; }
        public string FallbackReason { get; set; } = string.Empty;
        public List<string> CatalogIds { get; } = new List<string>();

        public bool RequiresUpdate => CatalogIds.Count > 0 && !UseExistingCatalog;
    }
}
