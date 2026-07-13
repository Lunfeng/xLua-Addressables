using System;
using UnityEngine;

namespace Game.HotUpdate
{
    /// <summary>
    /// 基于 IMGUI 的最小更新界面，无需 Canvas、Prefab 或额外 UI 包。
    /// </summary>
    public sealed class HotUpdateView : MonoBehaviour, IHotUpdateView
    {
        private HotUpdateViewModel viewModel = new HotUpdateViewModel();
        private bool isVisible = true;

        public event Action ConfirmClicked;
        public event Action CancelClicked;
        public event Action RetryClicked;

        public void Render(HotUpdateViewModel model)
        {
            viewModel = model ?? new HotUpdateViewModel();
        }

        public void SetVisible(bool visible)
        {
            isVisible = visible;
        }

        private void OnGUI()
        {
            if (!isVisible)
            {
                return;
            }

            const float width = 520f;
            const float height = 230f;
            Rect area = new Rect(20f, 20f, width, height);
            GUI.Box(area, "热更新");

            GUILayout.BeginArea(new Rect(area.x + 16f, area.y + 30f, width - 32f, height - 42f));
            GUILayout.Label($"阶段：{viewModel.StageText}");
            if (!string.IsNullOrEmpty(viewModel.Message))
            {
                GUILayout.Label(viewModel.Message);
            }

            Rect progressRect = GUILayoutUtility.GetRect(width - 40f, 20f);
            GUI.HorizontalSlider(progressRect, Mathf.Clamp01(viewModel.Progress), 0f, 1f);
            GUILayout.Label(
                $"{DownloadSizeFormatter.Format(viewModel.DownloadedBytes)} / " +
                $"{DownloadSizeFormatter.Format(viewModel.TotalBytes)}  " +
                $"({Mathf.Clamp01(viewModel.Progress) * 100f:0.0}%)");

            if (!string.IsNullOrEmpty(viewModel.ErrorText))
            {
                GUILayout.Label($"错误：{viewModel.ErrorText}");
            }

            GUILayout.BeginHorizontal();
            if (viewModel.ShowConfirmation)
            {
                if (GUILayout.Button("确认下载")) ConfirmClicked?.Invoke();
                if (GUILayout.Button("取消")) CancelClicked?.Invoke();
            }
            else if (viewModel.ShowRetry)
            {
                if (GUILayout.Button("重试")) RetryClicked?.Invoke();
            }
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }
    }
}

