using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Game.HotUpdate
{
    public sealed class VersionService : IVersionService
    {
        public string Name => nameof(VersionService);

        public Task<HotUpdateResult> LoadBuiltinManifestAsync(
            HotUpdateContext context,
            CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Cancelled();
            }

            context.BuiltinManifest = CreateStubManifest(context.Config, "builtin");
            context.ActiveManifest = context.BuiltinManifest;
            return Task.FromResult(HotUpdateResult.Succeeded("Stub builtin manifest loaded."));
        }

        public Task<HotUpdateResult> FetchRemoteManifestAsync(
            HotUpdateContext context,
            CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Cancelled();
            }

            context.RemoteManifest = CreateStubManifest(context.Config, context.Config.Environment.ToString().ToLowerInvariant());
            context.ActiveManifest = context.RemoteManifest;
            return Task.FromResult(HotUpdateResult.Succeeded("Stub remote manifest fetched without network access."));
        }

        public Task<HotUpdateResult> CheckCompatibilityAsync(
            HotUpdateContext context,
            CancellationToken cancellationToken)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return Cancelled();
            }

            if (context.ActiveManifest == null)
            {
                return Task.FromResult(HotUpdateResult.Failed(
                    HotUpdateErrorCode.ManifestLoadFailed,
                    "No active manifest is available."));
            }

            return Task.FromResult(HotUpdateResult.Succeeded("Stub manifest compatibility check passed."));
        }

        private static HotUpdateManifest CreateStubManifest(HotUpdateConfig config, string channel)
        {
            return new HotUpdateManifest
            {
                Channel = channel,
                Platform = Application.platform.ToString(),
                CatalogUrl = config.ManifestUrl,
                EntryModule = config.EntryModule,
                RequiredLabels = config.RequiredLabels,
                AllowOffline = config.AllowOffline
            };
        }

        private static Task<HotUpdateResult> Cancelled()
        {
            return Task.FromResult(HotUpdateResult.Failed(HotUpdateErrorCode.Cancelled, "Version operation was cancelled."));
        }
    }
}

