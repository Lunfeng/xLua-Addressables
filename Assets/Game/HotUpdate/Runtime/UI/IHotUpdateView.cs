using System;

namespace Game.HotUpdate
{
    /// <summary>热更新 UI 的最小视图契约，不包含任何 Addressables 或 xLua 类型。</summary>
    public interface IHotUpdateView
    {
        event Action ConfirmClicked;
        event Action CancelClicked;
        event Action RetryClicked;

        void Render(HotUpdateViewModel viewModel);
        void SetVisible(bool visible);
    }
}

