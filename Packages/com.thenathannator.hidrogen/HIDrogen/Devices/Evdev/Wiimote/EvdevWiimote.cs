using HIDrogen.Devices.LowLevel;
using HIDrogen.Imports.Linux;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Layouts;

// TODO:
// - real layout
// - glue accelerometer and extensions together

namespace HIDrogen.Devices
{
    // Not platform guarded

    using static ControlNames;
    using static DisplayNames;

    internal static class EvdevWiimote
    {
        internal static void Initialize()
        {
            // Ban accelerometer and IR
            EvdevLayoutFinder.BanDevice(
                new EvdevDeviceMatcher()
                    .WithHardwareIds(0x057E, 0x0306)
                    .WithProduct("Nintendo Wii Remote Accelerometer")
            );
            EvdevLayoutFinder.BanDevice(
                new EvdevDeviceMatcher()
                    .WithHardwareIds(0x057E, 0x0306)
                    .WithProduct("Nintendo Wii Remote IR")
            );
        }
    }
}
