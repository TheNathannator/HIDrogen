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
        public const ushort VendorId = 0x057E;
        public const ushort ProductId = 0x0306;
        public const ushort ProductId2 = 0x0330;

        internal static void Initialize()
        {
            // Ban accelerometer and IR

            // Nintendo Wii Remote
            EvdevLayoutFinder.BanDevice(
                new EvdevDeviceMatcher()
                    .WithHardwareIds(VendorId, ProductId)
                    .WithProduct("Nintendo Wii Remote Accelerometer")
            );
            EvdevLayoutFinder.BanDevice(
                new EvdevDeviceMatcher()
                    .WithHardwareIds(VendorId, ProductId)
                    .WithProduct("Nintendo Wii Remote IR")
            );

            // Nintendo Wii Remote (Wii MotionPlus Inside)
            EvdevLayoutFinder.BanDevice(
                new EvdevDeviceMatcher()
                    .WithHardwareIds(VendorId, ProductId2)
                    .WithProduct("Nintendo Wii Remote Accelerometer")
            );
            EvdevLayoutFinder.BanDevice(
                new EvdevDeviceMatcher()
                    .WithHardwareIds(VendorId, ProductId2)
                    .WithProduct("Nintendo Wii Remote IR")
            );
        }
    }
}
