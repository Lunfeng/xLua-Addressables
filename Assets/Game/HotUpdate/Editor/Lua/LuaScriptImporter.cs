using System.IO;
using System.Text;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace Game.HotUpdate.Editor
{
    /// <summary>
    /// 将 .lua 源文件导入为 TextAsset，使其可以进入 Addressables AssetBundle。
    /// </summary>
    [ScriptedImporter(1, "lua")]
    public sealed class LuaScriptImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext context)
        {
            // 严格 UTF-8 解码可尽早发现错误编码，避免真机加载后才出现 Lua 语法乱码。
            string script = File.ReadAllText(context.assetPath, new UTF8Encoding(false, true));
            TextAsset textAsset = new TextAsset(script)
            {
                name = Path.GetFileNameWithoutExtension(context.assetPath)
            };

            context.AddObjectToAsset("LuaScript", textAsset);
            context.SetMainObject(textAsset);
        }
    }
}

