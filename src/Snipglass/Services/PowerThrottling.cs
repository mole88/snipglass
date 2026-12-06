using System.Runtime.InteropServices;
using Snipglass.Interop;

namespace Snipglass.Services;

// EcoQoS (efficiency mode) toggling: idle at low priority, full speed during a capture.
public static class PowerThrottling
{
    public static void EnableEfficiency()
    {
        try
        {
            var state = new NativeMethods.PROCESS_POWER_THROTTLING_STATE
            {
                Version = 1,
                ControlMask = NativeMethods.PowerThrottlingExecutionSpeed,
                StateMask = NativeMethods.PowerThrottlingExecutionSpeed
            };
            NativeMethods.SetProcessInformation(NativeMethods.GetCurrentProcess(),
                NativeMethods.ProcessPowerThrottling, ref state, (uint)Marshal.SizeOf<NativeMethods.PROCESS_POWER_THROTTLING_STATE>());
        }
        catch (Exception ex)
        {
            Log.Error("Failed to enable efficiency mode", ex);
        }
    }

    public static void DisableEfficiency()
    {
        try
        {
            var state = new NativeMethods.PROCESS_POWER_THROTTLING_STATE
            {
                Version = 1,
                ControlMask = NativeMethods.PowerThrottlingExecutionSpeed,
                StateMask = 0
            };
            NativeMethods.SetProcessInformation(NativeMethods.GetCurrentProcess(),
                NativeMethods.ProcessPowerThrottling, ref state, (uint)Marshal.SizeOf<NativeMethods.PROCESS_POWER_THROTTLING_STATE>());
        }
        catch (Exception ex)
        {
            Log.Error("Failed to disable efficiency mode", ex);
        }
    }
}
