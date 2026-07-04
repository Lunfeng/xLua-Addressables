local Main = {}

function Main.Start()
    print("[HotUpdate][Lua] Main.Start")
end

function Main.Update(deltaTime)
    -- MVP 暂不执行逐帧业务；保留入口用于验证 C# → Lua 生命周期驱动。
end

function Main.Shutdown()
    print("[HotUpdate][Lua] Main.Shutdown")
end

return Main
