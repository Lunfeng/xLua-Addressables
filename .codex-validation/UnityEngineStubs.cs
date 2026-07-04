using System;

namespace UnityEngine
{
    public class MonoBehaviour { }
    [AttributeUsage(AttributeTargets.Field)] public sealed class SerializeField : Attribute { }
    public enum RuntimePlatform { WindowsEditor, Android, IPhonePlayer }
    public static class Application
    {
        public static RuntimePlatform platform => RuntimePlatform.WindowsEditor;
        public static string version => "1.0.0";
        public static string streamingAssetsPath => ".";
        public static string persistentDataPath => ".";
    }
    public static class Debug
    {
        public static void Log(object message) { }
        public static void LogWarning(object message) { }
        public static void LogError(object message) { }
    }
    public static class JsonUtility
    {
        public static T FromJson<T>(string json) => Activator.CreateInstance<T>();
        public static string ToJson(object value, bool prettyPrint) => "{}";
    }
}

namespace UnityEngine.Networking
{
    public class DownloadHandler { public string text => string.Empty; }
    public class UnityWebRequestAsyncOperation { public bool isDone => true; }
    public class UnityWebRequest : IDisposable
    {
        public enum Result { InProgress, Success, ConnectionError, ProtocolError, DataProcessingError }
        public int timeout { get; set; }
        public Result result => Result.Success;
        public long responseCode => 200;
        public string error => string.Empty;
        public DownloadHandler downloadHandler => new DownloadHandler();
        public static UnityWebRequest Get(string uri) => new UnityWebRequest();
        public UnityWebRequestAsyncOperation SendWebRequest() => new UnityWebRequestAsyncOperation();
        public void Abort() { }
        public void Dispose() { }
    }
}
