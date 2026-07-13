using System;
using System.Threading.Tasks;
using UnityEngine;

namespace Game.HotUpdate
{
    /// <summary>
    /// 将 Launcher 事件转换为 ViewModel，并把 UI 意图转回 Launcher。
    /// </summary>
    public sealed class HotUpdateUiController : MonoBehaviour
    {
        [SerializeField] private HotUpdateLauncher launcher;
        [SerializeField] private HotUpdateView view;

        private readonly HotUpdateViewModel viewModel = new HotUpdateViewModel();
        private bool isBound;

        private void OnEnable()
        {
            launcher ??= GetComponent<HotUpdateLauncher>();
            view ??= GetComponent<HotUpdateView>();
            if (view == null)
            {
                view = gameObject.AddComponent<HotUpdateView>();
            }

            if (launcher == null)
            {
                Debug.LogError("[HotUpdate] HotUpdateUiController requires HotUpdateLauncher.");
                enabled = false;
                return;
            }

            Bind();
            view.Render(viewModel);
            view.SetVisible(true);
        }

        private void OnDisable()
        {
            Unbind();
        }

        private void Bind()
        {
            if (isBound)
            {
                return;
            }

            launcher.StageChanged += HandleStageChanged;
            launcher.ProgressChanged += HandleProgressChanged;
            launcher.Failed += HandleFailed;
            launcher.ConfirmationRequired += HandleConfirmationRequired;
            view.ConfirmClicked += HandleConfirmClicked;
            view.CancelClicked += HandleCancelClicked;
            view.RetryClicked += HandleRetryClicked;
            isBound = true;
        }

        private void Unbind()
        {
            if (!isBound)
            {
                return;
            }

            launcher.StageChanged -= HandleStageChanged;
            launcher.ProgressChanged -= HandleProgressChanged;
            launcher.Failed -= HandleFailed;
            launcher.ConfirmationRequired -= HandleConfirmationRequired;
            view.ConfirmClicked -= HandleConfirmClicked;
            view.CancelClicked -= HandleCancelClicked;
            view.RetryClicked -= HandleRetryClicked;
            isBound = false;
        }

        private void HandleStageChanged(HotUpdateStage stage)
        {
            viewModel.Stage = stage;
            viewModel.StageText = GetStageText(stage);
            viewModel.Message = string.Empty;
            if (stage == HotUpdateStage.Running)
            {
                view.SetVisible(false);
            }
            else
            {
                view.SetVisible(true);
                view.Render(viewModel);
            }
        }

        private void HandleProgressChanged(HotUpdateProgress progress)
        {
            viewModel.DownloadedBytes = progress.DownloadedBytes;
            viewModel.TotalBytes = progress.TotalBytes;
            viewModel.Progress = progress.NormalizedProgress;
            viewModel.Message = progress.Message;
            view.Render(viewModel);
        }

        private void HandleConfirmationRequired(ContentDownloadPlan plan)
        {
            viewModel.ShowConfirmation = true;
            viewModel.ShowRetry = false;
            viewModel.TotalBytes = plan.TotalBytes;
            viewModel.Message = $"需要下载 {DownloadSizeFormatter.Format(plan.TotalBytes)}，是否继续？";
            view.SetVisible(true);
            view.Render(viewModel);
        }

        private void HandleFailed(HotUpdateResult result)
        {
            viewModel.ShowConfirmation = false;
            viewModel.IsForceUpdate = result.ErrorCode == HotUpdateErrorCode.IncompatibleVersion;
            // 用户取消大更新后仍允许重试，以便稍后重新选择下载。
            viewModel.ShowRetry = !viewModel.IsForceUpdate;
            viewModel.ErrorText = result.Message;
            viewModel.Message = viewModel.IsForceUpdate ? "当前客户端版本不兼容，请升级 App。" : string.Empty;
            view.SetVisible(true);
            view.Render(viewModel);
        }

        private void HandleConfirmClicked()
        {
            viewModel.ShowConfirmation = false;
            viewModel.Message = "已确认，准备下载。";
            view.Render(viewModel);
            launcher.ResolveDownloadConfirmation(true);
        }

        private void HandleCancelClicked()
        {
            viewModel.ShowConfirmation = false;
            viewModel.Message = "已取消下载。";
            view.Render(viewModel);
            launcher.ResolveDownloadConfirmation(false);
        }

        private async void HandleRetryClicked()
        {
            viewModel.ShowRetry = false;
            viewModel.ErrorText = string.Empty;
            viewModel.Message = "正在重试。";
            view.Render(viewModel);

            try
            {
                await launcher.RunAsync();
            }
            catch (Exception exception)
            {
                // Launcher 正常会把失败转换为 HotUpdateResult；此处只防御意外任务异常。
                Debug.LogException(exception);
            }
        }

        private static string GetStageText(HotUpdateStage stage)
        {
            switch (stage)
            {
                case HotUpdateStage.Initialize: return "正在初始化";
                case HotUpdateStage.LoadBuiltinManifest: return "正在读取内置版本";
                case HotUpdateStage.FetchRemoteManifest: return "正在检查版本";
                case HotUpdateStage.CheckCompatibility: return "正在检查兼容性";
                case HotUpdateStage.InitializeAddressables: return "正在初始化资源系统";
                case HotUpdateStage.CheckCatalog: return "正在检查资源目录";
                case HotUpdateStage.UpdateCatalog: return "正在更新资源目录";
                case HotUpdateStage.CalculateDownload: return "正在计算下载大小";
                case HotUpdateStage.DownloadContent: return "正在下载资源";
                case HotUpdateStage.PrepareLua: return "正在准备脚本";
                case HotUpdateStage.StartLua: return "正在启动游戏";
                case HotUpdateStage.Running: return "启动完成";
                case HotUpdateStage.Failed: return "启动失败";
                default: return "等待启动";
            }
        }
    }
}
