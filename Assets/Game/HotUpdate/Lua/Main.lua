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

-- 以下函数用于 Editor 验收，不会在启动时自动加载资源。
-- 成功结果的 HandleId 代表一份资源所有权，使用完毕后必须调用 Assets:Release。
function Main.LoadSpriteExample(address)
    return Assets:LoadSprite(address, function(result)
        if not result.IsSuccess then
            print("[HotUpdate][Lua] Sprite load failed: " .. result.Message)
            return
        end

        print("[HotUpdate][Lua] Sprite loaded, handle=" .. result.HandleId)
        Assets:Release(result.HandleId)
    end)
end

function Main.InstantiateExample(address)
    return Assets:Instantiate(address, function(result)
        if not result.IsSuccess then
            print("[HotUpdate][Lua] Prefab instantiate failed: " .. result.Message)
            return
        end

        print("[HotUpdate][Lua] Prefab instantiated, handle=" .. result.HandleId)
        -- 示例立即释放；业务代码可保存 HandleId，在对象不再使用时释放。
        Assets:Release(result.HandleId)
    end)
end

return Main
