using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Threading;

public class AssetServiceTest : MonoBehaviour
{
    public Game.HotUpdate.HotUpdateLauncher launcher;

    private async void Start()
    {
        while (launcher.Bootstrap == null ||
               launcher.Bootstrap.Stage != Game.HotUpdate.HotUpdateStage.Running)
        {
            await System.Threading.Tasks.Task.Yield();
        }

        var first = await launcher.AssetService.LoadAsync<GameObject>(
            "Sphere", CancellationToken.None);

        var second = await launcher.AssetService.LoadAsync<GameObject>(
            "Sphere", CancellationToken.None);

        Debug.Log($"Load success: {first.IsSuccess}, shared: {first.Asset == second.Asset}");

        Debug.Log(launcher.AssetService.Release<GameObject>("Sphere"));
        Debug.Log(launcher.AssetService.Release<GameObject>("Sphere"));
        Debug.Log(launcher.AssetService.Release<GameObject>("Sphere"));

        var instance = await launcher.AssetService.InstantiateAsync(
            "Cylinder", gameObject.transform, CancellationToken.None);

        Debug.Log($"Instantiate success: {instance.IsSuccess}");

        if (instance.IsSuccess)
        {
            launcher.AssetService.ReleaseInstance(instance.Instance);
        }
    }
}