using System;

namespace Game.HotUpdate
{
    /// <summary>
    /// 保存所有环境 Profile，并通过 Environment + RunMode 选择唯一配置。
    /// </summary>
    [Serializable]
    public sealed class EnvironmentProfileCollection
    {
        public HotUpdateEnvironment SelectedEnvironment = HotUpdateEnvironment.Development;
        public HotUpdateRunMode SelectedRunMode = HotUpdateRunMode.Development;
        public HotUpdateEnvironmentProfile[] Profiles = CreateDefaultProfiles();

        public bool TryGetSelected(out HotUpdateEnvironmentProfile profile)
        {
            if (Profiles != null)
            {
                foreach (HotUpdateEnvironmentProfile candidate in Profiles)
                {
                    if (candidate != null && candidate.Environment == SelectedEnvironment &&
                        candidate.RunMode == SelectedRunMode)
                    {
                        profile = candidate;
                        return true;
                    }
                }
            }

            profile = null;
            return false;
        }

        private static HotUpdateEnvironmentProfile[] CreateDefaultProfiles()
        {
            return new[]
            {
                new HotUpdateEnvironmentProfile
                {
                    Name = "Development",
                    Environment = HotUpdateEnvironment.Development,
                    RunMode = HotUpdateRunMode.Development
                },
                new HotUpdateEnvironmentProfile
                {
                    Name = "Local Simulation",
                    Environment = HotUpdateEnvironment.Development,
                    RunMode = HotUpdateRunMode.LocalSimulation
                },
                new HotUpdateEnvironmentProfile
                {
                    Name = "Staging CDN",
                    Environment = HotUpdateEnvironment.Staging,
                    RunMode = HotUpdateRunMode.RemoteCdn,
                    ManifestUrl = "https://staging.example.invalid/manifest.json"
                },
                new HotUpdateEnvironmentProfile
                {
                    Name = "Production CDN",
                    Environment = HotUpdateEnvironment.Production,
                    RunMode = HotUpdateRunMode.RemoteCdn,
                    ManifestUrl = "https://cdn.example.invalid/manifest.json"
                }
            };
        }
    }
}

