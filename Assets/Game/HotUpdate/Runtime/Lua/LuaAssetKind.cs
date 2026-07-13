namespace Game.HotUpdate
{
    /// <summary>Lua 资源桥接当前允许持有的资源种类。</summary>
    public enum LuaAssetKind
    {
        None = 0,
        Sprite = 1,
        AudioClip = 2,
        PrefabInstance = 3
    }
}
