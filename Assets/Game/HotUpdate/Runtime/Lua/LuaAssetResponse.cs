using UnityEngine;

namespace Game.HotUpdate
{
    /// <summary>
    /// 非泛型 Lua 回调结果。Value 的运行时类型由 Kind 决定，成功时 HandleId 必须由 Lua 释放。
    /// </summary>
    public sealed class LuaAssetResponse
    {
        private LuaAssetResponse(
            long requestId,
            long handleId,
            LuaAssetKind kind,
            HotUpdateResult result,
            Object value)
        {
            RequestId = requestId;
            HandleId = handleId;
            Kind = kind;
            IsSuccess = result.IsSuccess && value != null;
            ErrorCode = result.ErrorCode;
            Message = result.Message;
            Value = value;
        }

        public long RequestId { get; }
        public long HandleId { get; }
        public LuaAssetKind Kind { get; }
        public bool IsSuccess { get; }
        public HotUpdateErrorCode ErrorCode { get; }
        public string Message { get; }
        public Object Value { get; }

        public static LuaAssetResponse Succeeded(
            long requestId,
            long handleId,
            LuaAssetKind kind,
            Object value,
            string message)
        {
            return new LuaAssetResponse(
                requestId,
                handleId,
                kind,
                HotUpdateResult.Succeeded(message),
                value);
        }

        public static LuaAssetResponse Failed(
            long requestId,
            LuaAssetKind kind,
            HotUpdateResult result)
        {
            return new LuaAssetResponse(requestId, 0, kind, result, null);
        }
    }
}
