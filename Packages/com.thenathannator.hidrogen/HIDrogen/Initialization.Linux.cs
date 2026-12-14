#if UNITY_STANDALONE_LINUX
using HIDrogen.Backend;
using HIDrogen.Backend.Linux;
using HIDrogen.Backend.USB;

namespace HIDrogen
{
    internal static partial class Initialization
    {
        static partial void PlatformInitialize()
        {
            // Note: Creation order dictates update order

            // Services go first
            ServiceManager.TryCreateService<LinuxShim>();
            ServiceManager.TryCreateService<LinuxDeviceFilter>();
            ServiceManager.TryCreateService<LinuxSteamManager>();
            ServiceManager.TryCreateService<UdevDeviceMonitor>();

            // Backends go last
            ServiceManager.TryCreateService<EvdevBackend>();
            ServiceManager.TryCreateService<HidRawBackend>();
            // TODO: Temporarily disabled until it can be integrated with UdevDeviceMonitor
            // BackendManager.TryCreateService<USBService>();
        }

        static partial void PlatformUninitialize()
        {
        }
    }
}
#endif