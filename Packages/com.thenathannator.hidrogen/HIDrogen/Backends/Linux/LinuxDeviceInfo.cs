#if UNITY_STANDALONE_LINUX
using HIDrogen.Devices.LowLevel;
using HIDrogen.Imports.Linux;

namespace HIDrogen.Backend.Linux
{
    internal struct LinuxDeviceInfo
    {
        public string manufacturer;
        public string product;
        public string serial;
        public string driver;

        public input_bus_type busType;
        public ushort vendorId;
        public ushort productId;
        public ushort revision;

        public byte xusbSubtype;

        public byte santrollerSubtype;
        public byte santrollerCapabilities;

        public SteamDeviceType steamDeviceType;
    }
}
#endif