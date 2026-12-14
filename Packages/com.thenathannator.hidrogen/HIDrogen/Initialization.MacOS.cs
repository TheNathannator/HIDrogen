#if UNITY_STANDALONE_OSX
using HIDrogen.Backend;
using HIDrogen.Backend.USB;

namespace HIDrogen
{
    internal static partial class Initialization
    {
        static partial void PlatformInitialize()
        {
            ServiceManager.TryCreateService<UsbBackend>();
        }

        static partial void PlatformUninitialize()
        {
        }
    }
}
#endif