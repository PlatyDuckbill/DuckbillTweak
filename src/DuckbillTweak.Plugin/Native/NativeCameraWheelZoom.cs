using System.Runtime.InteropServices;
using Dalamud;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Control;
using FFXIVClientStructs.FFXIV.Client.System.Input;
using FFXIVClientStructs.FFXIV.Client.UI;

namespace DuckbillTweak.Plugin.Native;

/// <summary>Scales only the game's wheel multiplier. Distance limits and input dispatch remain game-owned.</summary>
internal sealed unsafe class NativeCameraWheelZoom : IDisposable
{
    private delegate float MultiplierDelegate(Camera* camera);
    private readonly IFramework framework;
    private readonly IClientState client;
    private readonly ICondition conditions;
    private readonly IGameInteropProvider interop;
    private readonly Configuration config;
    private readonly IPluginLog log;
    private Hook<MultiplierDelegate>? hook;
    private nint target;
    private bool disposed, failed;
#if DEBUG
    private long lastScaleTrace;
#endif
    public FeatureStatus Status { get; private set; } = new(FeatureState.Off);

    public NativeCameraWheelZoom(IFramework framework, IClientState client, ICondition conditions,
        IGameInteropProvider interop, Configuration config, IPluginLog log)
    {
        this.framework = framework; this.client = client; this.conditions = conditions;
        this.interop = interop; this.config = config; this.log = log;
        framework.Update += Update;
    }

    private void Update(IFramework _)
    {
        if (disposed) return;
        if (!config.CameraWheelZoom || !client.IsLoggedIn || Loading() || failed)
        {
            Disable();
            Status = new(failed ? FeatureState.ContractUnavailable : !config.CameraWheelZoom ? FeatureState.Off
                : !client.IsLoggedIn ? FeatureState.LoginRequired : FeatureState.Loading,
                failed ? "Camera wheel multiplier unavailable" : "");
            return;
        }
        try
        {
            var manager = CameraManager.Instance();
            if (manager == null || manager->Camera == null || !NormalCamera(manager->Camera))
            { Disable(); Status = new(FeatureState.ExcludedArea); return; }
            var camera = manager->Camera;
            if (!Read((nint)camera, out Camera snapshot) || snapshot.VirtualTable == null ||
                !Read((nint)snapshot.VirtualTable, out Camera.CameraVirtualTable table) ||
                table.GetZoomModeToggleSpeedMultiplier == null)
                throw new InvalidOperationException("Normal camera/vtable unreadable");
            var address = (nint)table.GetZoomModeToggleSpeedMultiplier;
            if (hook is null || address != target)
            {
                hook?.Dispose(); hook = null;
                hook = interop.HookFromAddress<MultiplierDelegate>(address, Scale);
                target = address;
                log.Information("Camera wheel multiplier hook created from ClientStructs virtual function; no distance fields changed");
            }
            if (!hook.IsEnabled) hook.Enable();
            Status = new(FeatureState.Ready);
        }
        catch (Exception exception)
        {
            failed = true; Disable(); Status = new(FeatureState.ContractUnavailable, "Camera wheel multiplier initialization failed");
            log.Error(exception, "Camera wheel adjustment stopped; original camera input preserved");
        }
    }

    private bool Loading() => conditions[ConditionFlag.BetweenAreas] || conditions[ConditionFlag.BetweenAreas51];

    private bool NormalCamera(Camera* camera)
    {
        var manager = CameraManager.Instance();
        return camera != null && manager != null && manager->ActiveCameraIndex == 0 && manager->Camera == camera &&
            !conditions[ConditionFlag.OccupiedInCutSceneEvent] && !conditions[ConditionFlag.WatchingCutscene] &&
            !conditions[ConditionFlag.WatchingCutscene78] && !client.IsGPosing &&
            Read((nint)camera, out Camera snapshot) && !snapshot.IsEventCameraAutoControl &&
            snapshot.ControlMode is CameraControlMode.FirstPerson or CameraControlMode.ThirdPersonLegacy or
                CameraControlMode.ThirdPersonFixed or CameraControlMode.LockonThirdPerson &&
            float.IsFinite(snapshot.MinDistance) && float.IsFinite(snapshot.MaxDistance) &&
            snapshot.MinDistance >= 0 && snapshot.MaxDistance > snapshot.MinDistance && snapshot.MaxDistance <= 1000;
    }

    private float Scale(Camera* camera)
    {
        var original = hook!.Original(camera);
        try
        {
            if (disposed || failed || !config.CameraWheelZoom || !client.IsLoggedIn || Loading() ||
                !framework.IsInFrameworkUpdateThread || !NormalCamera(camera) || !float.IsFinite(original) || original <= 0)
                return original;
            var ui = UIModule.Instance();
            var input = ui == null ? null : ui->GetUIInputData();
            if (input == null || !Read((nint)(&input->CursorInputs), out CursorInputData cursor) ||
                !cursor.IsGameWindowFocused || cursor.MouseWheel == 0) return original;
            var percent = Math.Clamp(config.CameraWheelZoomPercent, 5, 100);
            var adjusted = original * (percent / 100f);
#if DEBUG
            var now = Environment.TickCount64;
            if (now - lastScaleTrace >= 5000)
            {
                lastScaleTrace = now;
                log.Information("Camera wheel adjusted: Percent={Percent}; Wheel={Wheel}; Original={Original}; Adjusted={Adjusted}",
                    percent, cursor.MouseWheel, original, adjusted);
            }
#endif
            return adjusted;
        }
        catch (Exception exception)
        {
            failed = true;
            log.Error(exception, "Camera wheel adjustment failed; original multiplier returned");
            return original;
        }
    }

    private static bool Read<T>(nint address, out T value) where T : unmanaged
    {
        if (!SafeMemory.ReadBytes(address, sizeof(T), out var bytes) || bytes is null || bytes.Length != sizeof(T))
        { value = default; return false; }
        value = MemoryMarshal.Read<T>(bytes); return true;
    }

    private void Disable() { if (hook?.IsEnabled == true) hook.Disable(); }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true; framework.Update -= Update;
        hook?.Dispose(); hook = null; target = 0;
    }
}
