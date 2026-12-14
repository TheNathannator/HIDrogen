#if UNITY_STANDALONE_LINUX
using System;
using HIDrogen.Imports.Linux;

namespace HIDrogen.Backend.Linux
{
    internal interface IUdevProbe
    {
        bool ProbeDeviceAdd(udev_context udev, udev_device device);
        void ProbeDeviceRemove(udev_context udev, udev_device device);
    }


    internal static class UdevProbeExtensions
    {
        public static bool TryProbeAdd(this IUdevProbe probe, udev_context udev, udev_device device)
        {
            try
            {
                if (probe != null)
                {
                    return probe.ProbeDeviceAdd(udev, device);
                }
            }
            catch (Exception ex)
            {
                Logging.Exception($"Failed to probe addition for {probe.GetType().Name}", ex);
            }

            return false;
        }

        public static void TryProbeRemove(this IUdevProbe probe, udev_context udev, udev_device device)
        {
            try
            {
                probe?.ProbeDeviceRemove(udev, device);
            }
            catch (Exception ex)
            {
                Logging.Exception($"Failed to probe removal for {probe.GetType().Name}", ex);
            }
        }
    }
}
#endif